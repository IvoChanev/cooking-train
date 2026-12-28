using UnityEngine;
using Unity.Netcode;

namespace CookingTrain
{
    /// <summary>Runs only for the local player: movement, camera, interaction and weapons.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : NetworkBehaviour
    {
        public static PlayerController Local { get; private set; }

        /// <summary>High enough to hop a bench, too low to land on a counter, where the curved ceiling would hold you.</summary>
        public const float Gravity = -17f, JumpSpeed = 4.8f, StepUp = .35f;
        const float Walk = 3.3f, Run = 5.1f, EyeHeight = 1.62f, UseRange = 2.5f;

        public Interactable Target { get; private set; }
        public InteractInfo TargetInfo { get; private set; }
        public float HoldProgress { get; private set; }
        public bool Armed { get; private set; }
        public float Heat { get; private set; }
        public bool Overheated { get; private set; }
        public float ReloadLeft { get; private set; }
        public bool Reloading => ReloadLeft > 0;
        public float HitFlash { get; private set; }
        public float Yaw => yaw;
        public float Pitch => pitch;
        public float Recoil { get; private set; }
        public float SwingT { get; private set; } = 1f;
        public float PlanarSpeed { get; private set; }
        /// <summary>True when outdoors, used by audio and the frost overlay.</summary>
        public static bool Outdoors { get; private set; } = true;

        /// <summary>0 at the hip, 1 on the sights.</summary>
        public float AimBlend => aimBlend;
        /// <summary>Seconds since the last shot, which drives the bolt and the muzzle smoke.</summary>
        public float SinceShot { get; private set; } = 9f;
        public float ReloadTotal { get; private set; } = 1f;
        /// <summary>Counts shots so the view model can kick once for each.</summary>
        public int Shots { get; private set; }
        public float WallNear { get; private set; }
        public Vector2 LookVelocity { get; private set; }

        // Timing dial
        public bool Checking => check.HasValue;
        public SkillCheck? ActiveCheck => check; public float CheckAt { get; private set; }
        SkillCheck? check; System.Action<float> onCheck; float checkGrace;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Automated runs answer every timing dial with this score instead of playing it. Below 0 plays it for real.</summary>
        public static float TestSkill = -1f;
#endif
        /// <summary>How often this player had to be freed.</summary>
        public static int Rescues;

        // Lever being held, and how long the drop key has been down
        public Interactable Gripped { get; private set; }
        public float PlaceHold { get; private set; }
        /// <summary>Where a carefully placed item would go, while the drop key is held.</summary>
        public Vector3? PlaceSpot { get; private set; }
        float gripTime, gripMoved, dropClock = -1f, workBlend, walkOut; Vector3 workPos; Quaternion workRot; Vector2 kick, kickVel; float fovPunch; WorkStation lastWork; int checkedFrame = -1;

        PlayerCharacter me; CharacterController cc; Camera cam;
        float yaw = 180f, pitch, vy, fireClock, sendClock, holdClock, stepClock, bob, sway, aimBlend;
        bool holdConsumed, grounded, wasSeated; int spectate; Interactable holding;
        readonly RaycastHit[] hits = new RaycastHit[24];
        Pose sent; Footing footing; float freeClock;

        public override void OnNetworkSpawn()
        {
            me = GetComponent<PlayerCharacter>(); cc = GetComponent<CharacterController>();
            if (!IsOwner) { cc.enabled = false; enabled = false; return; }
            Local = this; cam = RetroCamera.I.Cam; footing = new Footing(transform);
            me.Hurt += d => { FxManager.LocalHurt(d); kickVel += new Vector2(Random.Range(20f, 45f), Random.Range(-40f, 40f)); if (WorkStation.Current != null) WorkStation.Current.Leave(); };
        }

        public override void OnNetworkDespawn() { if (Local == this) Local = null; }

        public void Teleport(Vector3 pos, float newYaw)
        {
            if (cc != null) cc.enabled = false;
            transform.position = pos; yaw = newYaw; pitch = 0; vy = 0;
            if (cc != null && !me.Busy) cc.enabled = true;
            footing?.Moved(); Push(true);
        }

        /// <summary>The way out for anyone who is wedged: back to the last place they could walk.</summary>
        public void FreeMe() { if (me.Busy || Time.time < freeClock) return; freeClock = Time.time + 3f; footing.Out(out var p); Teleport(p, yaw); }

        /// <summary>Turns the view toward a point. Used by automated checks.</summary>
        public void LookAt(Vector3 p)
        {
            var d = p - (transform.position + Vector3.up * EyeHeight);
            yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        }

        void Update()
        {
            if (!IsSpawned || me == null || GameManager.I == null) return;
            float dt = Mathf.Min(Time.deltaTime, .05f);
            bool input = UIManager.GameplayInput; var work = WorkStation.Current; SinceShot += dt;
            LookInput(input && Gripped == null && work == null);
            Recoil = Mathf.MoveTowards(Recoil, 0, dt * (1.6f + Recoil * 7f)); fovPunch = Mathf.MoveTowards(fovPunch, 0, dt * (6f + fovPunch * 9f));
            // The view is kicked and settles like something with mass behind it.
            for (int s = 0; s < 2; s++) { float h = dt * .5f; kickVel += (-kick * 190f - kickVel * 17f) * h; kick += kickVel * h; }
            TickCheck(input, dt);
            HitFlash = Mathf.MoveTowards(HitFlash, 0, dt * 5f); SwingT = Mathf.Min(1f, SwingT + dt * 2.4f);

            bool seated = me.BunkIndex.Value >= 0 || me.OnGun;
            cc.enabled = !me.Busy && me.Life.Value == LifeState.Alive;
            if (me.IsOut) CarryWithGround(dt);
            else if (seated)
            {
                if (!wasSeated) { yaw = me.OnGun ? 180f : 0f; pitch = me.OnGun ? -8f : -6f; }
                transform.position = me.OnGun ? TrainLayout.GunSeat - Vector3.up * 1.2f : BunkPoint();
                if (input && (GameInput.Use.WasPressedThisFrame() || GameInput.Jump.WasPressedThisFrame())) me.LeaveSeatRpc();
            }
            else Move(dt, input && work == null);
            wasSeated = seated;

            if (work != null && !me.IsOut) UpdateWork(work, input, dt);
            else if (!me.IsOut) { UpdateTarget(); if (!seated) UpdateUse(input, dt); else { EndGrip(false); Target = null; TargetInfo = default; } UpdateWeapon(input, dt); }
            else { EndGrip(false); Target = null; TargetInfo = default; HoldProgress = 0; }

            Outdoors = TrainLayout.CarAt(ViewPoint()) < 0;
            sendClock += dt; if (sendClock > 1f / 24f) { sendClock = 0; Push(false); }
        }

        Vector3 BunkPoint() { var b = Bunk.All.Find(x => x.Index == me.BunkIndex.Value); return b != null ? b.LiePoint : transform.position; }

        void Push(bool force)
        {
            var p = new Pose { Pos = transform.position, Yaw = Mathf.Repeat(yaw, 360f), Pitch = pitch, Armed = Armed, Grounded = grounded };
            if (!force && p.Equals(sent)) return;
            sent = p; if (IsSpawned) me.NetPose.Value = p;
        }

        void LookInput(bool input)
        {
            if (!input) { LookVelocity = Vector2.zero; return; }
            float s = .085f * SaveData.Current.sensitivity * Mathf.Lerp(1f, .45f, aimBlend);
            var d = GameInput.Look.ReadValue<Vector2>() * s + GameInput.PadLook.ReadValue<Vector2>() * (150f * Time.deltaTime * SaveData.Current.sensitivity);
            yaw += d.x; pitch = Mathf.Clamp(pitch - d.y, -88f, 86f); LookVelocity = d;
        }

        /// <summary>Mouse movement in pixels, or the right stick made to feel like it.</summary>
        static Vector2 Hands() => GameInput.Look.ReadValue<Vector2>() * SaveData.Current.sensitivity + GameInput.PadLook.ReadValue<Vector2>() * (900f * Time.deltaTime);

        // ---- Timing dial, levers and close work ----------------------------------------------------------------

        public void StartCheck(SkillCheck c, System.Action<float> result)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (TestSkill >= 0) { result(TestSkill); return; }
#endif
            check = c; onCheck = result; CheckAt = 0; checkGrace = .12f;
        }

        void TickCheck(bool input, float dt)
        {
            if (check == null) return; var c = check.Value; CheckAt += dt / c.Time; checkGrace -= dt;
            bool press = input && checkGrace <= 0 && (GameInput.Use.WasPressedThisFrame() || GameInput.Fire.WasPressedThisFrame());
            if (!press && CheckAt < 1f && !me.IsOut) return;
            float q = press ? c.Score(CheckAt) : 0; var f = onCheck; check = null; onCheck = null; holdConsumed = true; checkedFrame = Time.frameCount; UIManager.JobResult(q); f(q);
        }

        void UpdateWork(WorkStation w, bool input, float dt)
        {
            EndGrip(false); Target = null; TargetInfo = default; HoldProgress = 0; Armed = false; if (w != lastWork) { lastWork = w; walkOut = 0; holdConsumed = true; }
            if (!input) return; bool answering = Checking || CheckAt > 0 && checkGrace > -.2f && holdConsumed && GameInput.Use.IsPressed();
            var m = GameInput.Move.ReadValue<Vector2>(); walkOut = m.magnitude > .5f ? walkOut + dt : 0;
            if (walkOut > .12f || !answering && GameInput.Use.WasPressedThisFrame() || GameInput.Aim.WasPressedThisFrame() || GameInput.Drop.WasPressedThisFrame()) { holdConsumed = true; w.Leave(); return; }
            w.WorkTick(me, new WorkInput { Mouse = Hands(), Click = !Checking && GameInput.Fire.WasPressedThisFrame() }, dt);
        }

        void EndGrip(bool tapped) { if (Gripped == null) return; var g = Gripped; Gripped = null; g.LocalGripEnd(me, tapped); }

        void CarryWithGround(float dt)
        {
            // A body on the ground is left behind by the train.
            if (!TrainLayout.OnTrain(transform.position) && transform.position.y < 1.6f)
                transform.position += Vector3.back * (GameManager.I.ViewSpeed * dt);
        }

        void Move(float dt, bool input)
        {
            var m = input ? Vector2.ClampMagnitude(GameInput.Move.ReadValue<Vector2>(), 1f) : Vector2.zero;
            bool run = input && GameInput.Sprint.IsPressed() && m.y > .2f;
            float speed = (run ? Run : Walk) * (1f + Mods.For(me, Stat.MoveSpeed));
            if (me.Warmth.Value < 30f) speed *= Mathf.Lerp(.6f, 1f, me.Warmth.Value / 30f);
            if (me.Held.Value.Id is ItemId.CoalSack or ItemId.SupplyCrate) speed *= .78f;
            speed *= Mathf.Lerp(1f, .5f, aimBlend); if (Armed && me.Weapon.Value is WeaponId.Rifle or WeaponId.Faust) speed *= .92f;
            if (transform.position.y < TrainLayout.PlatformTopY - .4f) speed *= .72f; // knee-deep snow
            var dir = Quaternion.Euler(0, yaw, 0) * new Vector3(m.x, 0, m.y) * speed;

            grounded = cc.isGrounded; cc.stepOffset = grounded ? StepUp : .02f;
            if (grounded && vy < 0) vy = -2f;
            if ((grounded || footing.Hanging) && input && GameInput.Jump.WasPressedThisFrame()) vy = JumpSpeed;
            vy += Gravity * dt;
            var v = dir + Vector3.up * vy;
            // Anything not on the train is standing on a world that rushes backwards.
            bool drifting = !TrainLayout.OnTrain(transform.position) && transform.position.y < TrainLayout.FloorY + .4f && GameManager.I.ViewSpeed > .05f; if (drifting) v += Vector3.back * GameManager.I.ViewSpeed;
            cc.Move(v * dt);
            if (footing.Tick(dt, cc.isGrounded, dir, drifting, out var way)) { float y = yaw, look = pitch; Teleport(way, y); pitch = look; Rescues++; }
            PlanarSpeed = grounded ? dir.magnitude : 0f;

            if (PlanarSpeed > .5f)
            {
                stepClock += dt * PlanarSpeed; bob += dt * PlanarSpeed * 2.6f;
                if (stepClock > 1.75f) { stepClock = 0; AudioManager.Play(Outdoors ? Sfx.StepSnow : Sfx.Step, transform.position, .35f, Random.Range(.9f, 1.1f)); }
            }
        }

        Vector3 ViewPoint() => me.OnGun ? TrainLayout.GunSeat + Vector3.up * .45f : me.BunkIndex.Value >= 0 ? transform.position + Vector3.up * .35f : transform.position + Vector3.up * EyeHeight;

        // ---- Interaction ---------------------------------------------------------------------------------------

        void UpdateTarget()
        {
            Target = null; TargetInfo = default;
            if (me.Busy) return;
            var eye = ViewPoint(); var fwd = Quaternion.Euler(pitch, yaw, 0) * Vector3.forward;
            int n = Physics.RaycastNonAlloc(eye, fwd, hits, UseRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            float best = float.MaxValue; Interactable found = null; float wall = float.MaxValue; WallNear = 3f;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.collider.transform.IsChildOf(transform)) continue;
                var it = h.collider.GetComponentInParent<Interactable>();
                if (!h.collider.isTrigger) WallNear = Mathf.Min(WallNear, h.distance);
                if (it == null) { if (!h.collider.isTrigger) wall = Mathf.Min(wall, h.distance); continue; }
                if (h.distance < best && (it.Query(me).Text != null)) { best = h.distance; found = it; }
            }
            if (found == null || best > wall + .14f)
            {
                // Forgiving aim for small things such as dropped items.
                if (Physics.SphereCast(eye, .16f, fwd, out var s, Mathf.Min(UseRange, wall), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
                { var it = s.collider.GetComponentInParent<Interactable>(); found = it != null && !it.transform.IsChildOf(transform) && it.Query(me).Text != null ? it : null; }
                else found = null;
            }
            Target = found;
            if (found != null) TargetInfo = found.Query(me);
        }

        void UpdateUse(bool input, float dt)
        {
            bool pressed = input && GameInput.Use.IsPressed();
            if (Gripped != null)
            {
                // A lever stays in the hand as long as E is down, wherever the eyes go.
                gripTime += dt; if (!pressed || (Gripped.UsePoint - ViewPoint()).magnitude > Gripped.Reach + 1f) { EndGrip(gripTime < .28f && gripMoved < 25f); holdConsumed = pressed; return; }
                var mv = Hands(); gripMoved += mv.magnitude; Gripped.LocalGrip(me, mv, dt); Target = Gripped; TargetInfo = Gripped.Query(me); return;
            }
            UpdateDrop(input, dt); if (Checking) { HoldProgress = 0; return; }
            if (pressed && !holdConsumed && Target != null && TargetInfo.Grip) { Gripped = Target; gripTime = gripMoved = 0; holdConsumed = true; if (Target.NeedsHands) Armed = false; return; }
            if (!pressed) { holdConsumed = false; holdClock = 0; HoldProgress = 0; holding = null; }
            else if (Target != null && TargetInfo.Can && !holdConsumed)
            {
                if (holding != Target) { holding = Target; holdClock = 0; }
                holdClock += dt;
                HoldProgress = TargetInfo.Hold <= 0 ? 1f : Mathf.Clamp01(holdClock / TargetInfo.Hold);
                if (TargetInfo.Hold > 0) Target.LocalHoldTick(me, dt);
                if (HoldProgress >= 1f) { holdConsumed = true; HoldProgress = 0; Use(Target); }
            }
            else { HoldProgress = 0; holdClock = 0; }

        }

        /// <summary>Tap to let go of whatever is in hand at once. Hold to choose the spot and set it down there.</summary>
        void UpdateDrop(bool input, float dt)
        {
            PlaceSpot = null; if (!input || me.Held.Value.Empty) { dropClock = -1; PlaceHold = 0; return; }
            if (GameInput.Drop.WasPressedThisFrame()) dropClock = 0;
            if (dropClock < 0) return; const float Careful = .22f;
            if (GameInput.Drop.IsPressed()) { dropClock += dt; PlaceHold = Mathf.Clamp01(dropClock / Careful); if (dropClock > Careful) PlaceSpot = WorldItem.RestingPoint(AimSpot()); return; }
            bool place = dropClock > Careful; dropClock = -1; PlaceHold = 0; Armed = Armed && !place;
            var at = place ? AimSpot() : transform.position + Vector3.up * .5f + Quaternion.Euler(0, yaw, 0) * Vector3.forward * .55f;
            if (!place) { var to = Quaternion.Euler(0, yaw, 0) * Vector3.forward; if (Physics.Raycast(transform.position + Vector3.up * .9f, to, out var w, .75f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) at = transform.position + Vector3.up * .5f + to * Mathf.Max(0, w.distance - .22f); }
            me.DropRpc(at); AudioManager.Play(Sfx.Pickup, transform.position, .5f, .8f); SwingT = .55f;
        }

        Vector3 AimSpot()
        {
            {
                var eye = ViewPoint(); var fwd = Quaternion.Euler(pitch, yaw, 0) * Vector3.forward;
                // The nearest solid thing ahead, looking past players (this one included) and items already lying there.
                float near = 2.4f; bool hit = false;
                for (int i = 0, n = Physics.RaycastNonAlloc(eye, fwd, hits, 2.4f, ~0, QueryTriggerInteraction.Ignore); i < n; i++)
                {
                    var c = hits[i].collider;
                    if (hits[i].distance >= near || c.name == Footing.KeepOff || c.GetComponentInParent<PlayerCharacter>() || c.GetComponentInParent<WorldItem>()) continue;
                    near = hits[i].distance; hit = true;
                }
                return hit ? eye + fwd * (near - .12f) + Vector3.up * .1f : eye + fwd * 1.3f;
            }
        }

        public void Use(Interactable t)
        {
            if (Armed && t.NeedsHands) Armed = false;
            if (t.Check(me, out var c)) { StartCheck(c, q => { SwingT = 0f; me.InteractRpc(t, q); }); return; }
            SwingT = .55f;
            me.InteractRpc(t);
        }

        // ---- Weapons -------------------------------------------------------------------------------------------

        void UpdateWeapon(bool input, float dt)
        {
            fireClock -= dt;
            Heat = Mathf.Max(0, Heat - dt * (Overheated ? .3f : .22f)); if (Overheated && Heat <= .02f) Overheated = false;
            if (ReloadLeft > 0) { ReloadLeft -= dt; if (ReloadLeft <= 0) me.ReloadRpc(); }
            bool aim = input && GameInput.Aim.IsPressed() && (me.OnGun || (Armed && me.Weapon.Value != WeaponId.Ladle));
            aimBlend = Mathf.MoveTowards(aimBlend, aim && !Reloading ? 1f : 0f, dt * (me.OnGun || me.Weapon.Value == WeaponId.Smg ? 5.5f : 3.6f));
            if (!input || me.BunkIndex.Value >= 0) return;

            if (GameInput.Swap.WasPressedThisFrame() && !me.OnGun) { Armed = !Armed; ReloadLeft = 0; AudioManager.Play(Sfx.Pickup, transform.position, .4f, 1.2f); }

            var w = me.OnGun ? WeaponInfo.Mg : WeaponInfo.Get(me.Weapon.Value);
            if (!me.OnGun && !Armed) return;
            if (!me.OnGun && w.Mag > 1 && !Reloading && me.Mag.Value < w.Mag && me.Reserve.Value > 0 && (GameInput.Reload.WasPressedThisFrame() || me.Mag.Value == 0))
            { ReloadLeft = ReloadTotal = w.Reload; }

            if (Checking || Gripped != null || checkedFrame == Time.frameCount) return;
            bool trigger = w.Auto ? GameInput.Fire.IsPressed() : GameInput.Fire.WasPressedThisFrame();
            if (trigger) TryFire();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void TestReload() => ReloadLeft = ReloadTotal = WeaponInfo.Get(me.Weapon.Value).Reload;
        public void TestArm() => Armed = true;
#endif

        /// <summary>Fires whatever is in hand if it is ready.</summary>
        public void TryFire()
        {
            var w = me.OnGun ? WeaponInfo.Mg : WeaponInfo.Get(me.Weapon.Value);
            if (fireClock > 0 || Reloading) return;
            if (me.OnGun && Overheated) return;
            if (!me.OnGun && w.Mag > 0 && me.Mag.Value <= 0) { fireClock = .4f; AudioManager.Play(Sfx.DryFire, transform.position, .6f); return; }
            fireClock = w.Interval; SinceShot = 0; Shots++;

            float shake = me.Warmth.Value < 40 && !me.OnGun ? Mathf.Lerp(2.2f, 0, me.Warmth.Value / 40f) : 0;
            float spread = Mathf.Lerp(w.Spread * (w.Auto && !me.OnGun ? 1.5f : 6f), w.Spread * .4f, aimBlend) * (1f + PlanarSpeed * .15f) + shake;
            var rnd = Random.insideUnitCircle * spread;
            var fwd = Quaternion.Euler(pitch + rnd.y, yaw + rnd.x, 0) * Vector3.forward; var eye = ViewPoint();
            Enemy enemy = null; var end = eye + fwd * w.Range; bool hit = false; float best = w.Range;
            bool melee = !me.OnGun && w.Mag == 0;
            int n = melee ? Physics.SphereCastNonAlloc(eye, .35f, fwd, hits, w.Range) : Physics.RaycastNonAlloc(eye, fwd, hits, w.Range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider.GetComponentInParent<PlayerCharacter>() != null || hits[i].collider.isTrigger || hits[i].distance >= best) continue;
                best = hits[i].distance; hit = true; enemy = hits[i].collider.GetComponentInParent<Enemy>();
                end = hits[i].distance > 0 ? hits[i].point : eye + fwd;
            }
            if (enemy != null) { HitFlash = 1f; AudioManager.Play(Sfx.HitMark, transform.position, .5f); }
            if (melee) { SwingT = 0; if (enemy != null) { kickVel += new Vector2(30, Random.Range(-30f, 30f)); FxManager.LocalKick(.3f); } AudioManager.Play(enemy != null ? Sfx.Clang : Sfx.Swing, transform.position, .8f); }
            else
            {
                var muzzle = me.OnGun ? MountedGun.MuzzlePoint : ViewModel.Muzzle(eye + Quaternion.Euler(pitch, yaw, 0) * new Vector3(.16f, -.12f, .7f));
                FxManager.Shot(muzzle, end, hit, me.OnGun ? (byte)255 : (byte)me.Weapon.Value);
                bool big = me.Weapon.Value is WeaponId.Rifle or WeaponId.Faust && !me.OnGun; float hold = Mathf.Lerp(1f, .72f, aimBlend);
                Recoil = Mathf.Min(2.4f, Recoil + (me.OnGun ? .16f : big ? 1.6f : .3f));
                kickVel += (me.OnGun ? new Vector2(Random.Range(5f, 11f), Random.Range(-9f, 9f)) : big ? new Vector2(Random.Range(74f, 92f), Random.Range(-26f, 34f)) : new Vector2(Random.Range(15f, 24f), Random.Range(-15f, 17f))) * hold;
                fovPunch = Mathf.Min(7f, fovPunch + (me.OnGun ? .5f : big ? 5.5f : 1.1f)); if (!me.OnGun) pitch = Mathf.Clamp(pitch - (big ? .9f : .22f) * hold, -88, 86); FxManager.LocalKick(me.OnGun ? .13f : big ? .5f : .2f);
                if (me.OnGun)
                {
                    Heat += .021f * Mods.Reduce(Mods.Crew(Stat.MgCooling) * 2f);
                    if (Heat >= 1f) { Overheated = true; AudioManager.Play(Sfx.Steam, transform.position, .6f); }
                }
            }
            if (!melee || enemy != null)
                me.FireRpc(eye, end, enemy != null ? new NetworkBehaviourReference(enemy) : default, enemy != null);
        }

        // ---- Camera --------------------------------------------------------------------------------------------

        void LateUpdate()
        {
            if (!IsSpawned || cam == null || UIManager.CameraTaken) return;
            float dt = Time.deltaTime;
            var gm = GameManager.I; if (gm == null) return;
            if (me.Life.Value == LifeState.Dead) { SpectateCamera(); return; }
            // The carriage rocks gently, more at speed.
            float rock = Mathf.Clamp01(gm.Speed.Value / 14f) * (TrainLayout.OnTrain(transform.position) ? 1f : 0f);
            sway += dt;
            float roll = Mathf.Sin(sway * 1.7f) * .35f * rock + (Mathf.PerlinNoise(sway * 5f, 0) - .5f) * .25f * rock;
            float clack = Mathf.Max(0, Mathf.Sin(gm.ViewDistance * .52f)); clack = clack * clack * clack * clack * .012f * rock;
            float shiver = me.Warmth.Value < 35 ? Mathf.Sin(sway * 47f) * Mathf.Lerp(.35f, 0, me.Warmth.Value / 35f) : 0;
            var pos = ViewPoint() + Vector3.up * (Mathf.Sin(bob * 2f) * .022f * Mathf.Clamp01(PlanarSpeed / 3f) + clack);
            roll += Bend(gm) + Mathf.Sin(bob) * .32f * Mathf.Clamp01(PlanarSpeed / 3f);
            var rot = Quaternion.Euler(pitch - kick.x, yaw + kick.y + shiver * .3f, roll + shiver + kick.y * .35f);
            if (me.Life.Value == LifeState.Downed) { pos = transform.position + Vector3.up * .35f; rot = Quaternion.Euler(pitch, yaw, 62f); }
            if (me.BunkIndex.Value >= 0) rot = Quaternion.Euler(Mathf.Clamp(pitch, -60, 40) - 18f, yaw, roll);
            var work = WorkStation.Current; if (work != null && work.view != null) { workPos = work.view.position; workRot = work.view.rotation; }
            workBlend = Mathf.MoveTowards(workBlend, work != null && work.view != null ? 1 : 0, dt * 3.2f); float wb = Mathf.SmoothStep(0, 1, workBlend);
            if (wb > 0) { var breathe = new Vector3(Mathf.Sin(sway * 1.1f) * .003f, Mathf.Sin(sway * 1.7f) * .004f, 0); pos = Vector3.Lerp(pos, workPos + breathe, wb); rot = Quaternion.Slerp(rot, workRot * Quaternion.Euler(-kick.x * .3f, 0, roll), wb); }
            cam.transform.SetPositionAndRotation(pos + FxManager.ShakeOffset, rot);
            cam.fieldOfView = Mathf.Lerp(Mathf.Lerp(70f, me.OnGun ? 45f : me.Weapon.Value == WeaponId.Rifle ? 38f : 48f, Mathf.SmoothStep(0, 1, aimBlend)), 52f, wb) + fovPunch;
        }

        float bend;
        /// <summary>The carriage leans when the train takes a curve, a lot more when it takes it too fast.</summary>
        float Bend(GameManager gm)
        {
            var s = gm.CurrentStretch; float want = 0; if (s.HasValue && s.Value.Curve && TrainLayout.OnTrain(transform.position)) want = s.Value.Bend * Mathf.Lerp(.6f, 5.5f, Mathf.InverseLerp(.7f, 1.7f, gm.Speed.Value / s.Value.Limit));
            bend = Mathf.Lerp(bend, want, Time.deltaTime * 1.4f); return bend;
        }

        void SpectateCamera()
        {
            if (GameInput.Fire.WasPressedThisFrame()) spectate++;
            var others = PlayerCharacter.All.FindAll(p => p != me && !p.IsOut);
            if (others.Count > 0)
            {
                var p = others[spectate % others.Count];
                var back = Quaternion.Euler(18f, p.NetPose.Value.Yaw, 0) * Vector3.back * 1.6f;
                cam.transform.position = Vector3.Lerp(cam.transform.position, p.Position + Vector3.up * 1.9f + back, Time.deltaTime * 6f);
                cam.transform.LookAt(p.Position + Vector3.up * 1.5f);
            }
            else { cam.transform.position = new Vector3(7f, 5f, -4f); cam.transform.LookAt(new Vector3(0, 2f, 4f)); }
            cam.fieldOfView = 65f;
        }
    }
}
