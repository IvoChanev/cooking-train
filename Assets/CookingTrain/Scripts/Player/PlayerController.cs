using UnityEngine;
using Unity.Netcode;

namespace CookingTrain
{
    /// <summary>Runs only for the local player: movement, camera, interaction and weapons.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : NetworkBehaviour
    {
        public static PlayerController Local { get; private set; }

        const float Walk = 3.3f, Run = 5.1f, Gravity = -17f, JumpSpeed = 5.2f, EyeHeight = 1.62f, UseRange = 2.5f;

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

        PlayerCharacter me; CharacterController cc; Camera cam;
        float yaw = 180f, pitch, vy, fireClock, sendClock, holdClock, stepClock, bob, sway, aimBlend;
        bool holdConsumed, grounded, wasSeated; int spectate; Interactable holding;
        readonly RaycastHit[] hits = new RaycastHit[24];
        Pose sent;

        public override void OnNetworkSpawn()
        {
            me = GetComponent<PlayerCharacter>(); cc = GetComponent<CharacterController>();
            if (!IsOwner) { cc.enabled = false; enabled = false; return; }
            Local = this; cam = RetroCamera.I.Cam;
            me.Hurt += d => { FxManager.LocalHurt(d); Recoil += .4f; };
        }

        public override void OnNetworkDespawn() { if (Local == this) Local = null; }

        public void Teleport(Vector3 pos, float newYaw)
        {
            if (cc != null) cc.enabled = false;
            transform.position = pos; yaw = newYaw; pitch = 0; vy = 0;
            if (cc != null && !me.Busy) cc.enabled = true;
            Push(true);
        }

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
            bool input = UIManager.GameplayInput;
            LookInput(input);
            Recoil = Mathf.MoveTowards(Recoil, 0, dt * (2f + Recoil * 8f));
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
            else Move(dt, input);
            wasSeated = seated;

            if (!me.IsOut) { UpdateTarget(); if (!seated) UpdateUse(input, dt); else { Target = null; TargetInfo = default; } UpdateWeapon(input, dt); }
            else { Target = null; TargetInfo = default; HoldProgress = 0; }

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
            if (!input) return;
            float s = .085f * SaveData.Current.sensitivity * Mathf.Lerp(1f, .45f, aimBlend);
            var d = GameInput.Look.ReadValue<Vector2>() * s + GameInput.PadLook.ReadValue<Vector2>() * (150f * Time.deltaTime * SaveData.Current.sensitivity);
            yaw += d.x; pitch = Mathf.Clamp(pitch - d.y, -88f, 86f);
        }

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
            var dir = Quaternion.Euler(0, yaw, 0) * new Vector3(m.x, 0, m.y) * speed;

            grounded = cc.isGrounded;
            if (grounded && vy < 0) vy = -2f;
            if (grounded && input && GameInput.Jump.WasPressedThisFrame()) vy = JumpSpeed;
            vy += Gravity * dt;
            var v = dir + Vector3.up * vy;
            // Anything not on the train is standing on a world that rushes backwards.
            if (!TrainLayout.OnTrain(transform.position) && transform.position.y < TrainLayout.FloorY + .4f) v += Vector3.back * GameManager.I.ViewSpeed;
            cc.Move(v * dt);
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
            int n = Physics.RaycastNonAlloc(eye, fwd, hits, UseRange, ~0, QueryTriggerInteraction.Collide);
            float best = float.MaxValue; Interactable found = null; float wall = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.collider.transform.IsChildOf(transform)) continue;
                var it = h.collider.GetComponentInParent<Interactable>();
                if (it == null) { if (!h.collider.isTrigger) wall = Mathf.Min(wall, h.distance); continue; }
                if (h.distance < best && (it.Query(me).Text != null)) { best = h.distance; found = it; }
            }
            if (found == null || best > wall + .05f)
            {
                // Forgiving aim for small things such as dropped items.
                if (Physics.SphereCast(eye, .16f, fwd, out var s, Mathf.Min(UseRange, wall), ~0, QueryTriggerInteraction.Collide))
                { var it = s.collider.GetComponentInParent<Interactable>(); found = it != null && !it.transform.IsChildOf(transform) && it.Query(me).Text != null ? it : null; }
                else found = null;
            }
            Target = found;
            if (found != null) TargetInfo = found.Query(me);
        }

        void UpdateUse(bool input, float dt)
        {
            bool pressed = input && GameInput.Use.IsPressed();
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

            if (input && GameInput.Drop.WasPressedThisFrame() && !me.Held.Value.Empty)
            {
                var eye = ViewPoint(); var fwd = Quaternion.Euler(pitch, yaw, 0) * Vector3.forward;
                // The nearest solid thing ahead, looking past players (this one included) and items already lying there.
                float near = 2.4f; bool hit = false;
                for (int i = 0, n = Physics.RaycastNonAlloc(eye, fwd, hits, 2.4f, ~0, QueryTriggerInteraction.Ignore); i < n; i++)
                {
                    var c = hits[i].collider;
                    if (hits[i].distance >= near || c.GetComponentInParent<PlayerCharacter>() || c.GetComponentInParent<WorldItem>()) continue;
                    near = hits[i].distance; hit = true;
                }
                var at = hit ? eye + fwd * (near - .12f) + Vector3.up * .1f : eye + fwd * 1.3f;
                me.DropRpc(at); AudioManager.Play(Sfx.Pickup, transform.position, .5f, .8f);
            }
        }

        public void Use(Interactable t)
        {
            if (Armed && t.NeedsHands) Armed = false;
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
            aimBlend = Mathf.MoveTowards(aimBlend, aim ? 1f : 0f, dt * 6f);
            if (!input || me.BunkIndex.Value >= 0) return;

            if (GameInput.Swap.WasPressedThisFrame() && !me.OnGun) { Armed = !Armed; ReloadLeft = 0; AudioManager.Play(Sfx.Pickup, transform.position, .4f, 1.2f); }

            var w = me.OnGun ? WeaponInfo.Mg : WeaponInfo.Get(me.Weapon.Value);
            if (!me.OnGun && !Armed) return;
            if (!me.OnGun && w.Mag > 1 && !Reloading && me.Mag.Value < w.Mag && me.Reserve.Value > 0 && (GameInput.Reload.WasPressedThisFrame() || me.Mag.Value == 0))
            { ReloadLeft = w.Reload; AudioManager.Play(Sfx.Reload, transform.position, .7f); }

            bool trigger = w.Auto ? GameInput.Fire.IsPressed() : GameInput.Fire.WasPressedThisFrame();
            if (trigger) TryFire();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void TestArm() => Armed = true;
#endif

        /// <summary>Fires whatever is in hand if it is ready.</summary>
        public void TryFire()
        {
            var w = me.OnGun ? WeaponInfo.Mg : WeaponInfo.Get(me.Weapon.Value);
            if (fireClock > 0 || Reloading) return;
            if (me.OnGun && Overheated) return;
            if (!me.OnGun && w.Mag > 0 && me.Mag.Value <= 0) { fireClock = .4f; AudioManager.Play(Sfx.DryFire, transform.position, .6f); return; }
            fireClock = w.Interval;

            float shake = me.Warmth.Value < 40 && !me.OnGun ? Mathf.Lerp(2.2f, 0, me.Warmth.Value / 40f) : 0;
            float spread = Mathf.Lerp(w.Spread, w.Spread * .35f, aimBlend) + shake;
            var rnd = Random.insideUnitCircle * spread;
            var fwd = Quaternion.Euler(pitch + rnd.y, yaw + rnd.x, 0) * Vector3.forward; var eye = ViewPoint();
            Enemy enemy = null; var end = eye + fwd * w.Range; bool hit = false; float best = w.Range;
            bool melee = !me.OnGun && w.Mag == 0;
            int n = melee ? Physics.SphereCastNonAlloc(eye, .35f, fwd, hits, w.Range) : Physics.RaycastNonAlloc(eye, fwd, hits, w.Range, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider.GetComponentInParent<PlayerCharacter>() != null || hits[i].collider.isTrigger || hits[i].distance >= best) continue;
                best = hits[i].distance; hit = true; enemy = hits[i].collider.GetComponentInParent<Enemy>();
                end = hits[i].distance > 0 ? hits[i].point : eye + fwd;
            }
            if (enemy != null) { HitFlash = 1f; AudioManager.Play(Sfx.HitMark, transform.position, .5f); }
            if (melee) { SwingT = 0; AudioManager.Play(enemy != null ? Sfx.Clang : Sfx.Swing, transform.position, .8f); }
            else
            {
                var muzzle = me.OnGun ? MountedGun.MuzzlePoint : eye + Quaternion.Euler(pitch, yaw, 0) * new Vector3(.16f, -.12f, .7f);
                FxManager.Shot(muzzle, end, hit, me.OnGun ? (byte)255 : (byte)me.Weapon.Value);
                Recoil = Mathf.Min(2f, Recoil + (me.OnGun ? .18f : me.Weapon.Value == WeaponId.Rifle ? 1f : .25f));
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
            var rot = Quaternion.Euler(pitch - Recoil * 1.6f, yaw + shiver * .3f, roll + shiver);
            if (me.Life.Value == LifeState.Downed) { pos = transform.position + Vector3.up * .35f; rot = Quaternion.Euler(pitch, yaw, 62f); }
            if (me.BunkIndex.Value >= 0) rot = Quaternion.Euler(Mathf.Clamp(pitch, -60, 40) - 18f, yaw, roll);
            cam.transform.SetPositionAndRotation(pos + FxManager.ShakeOffset, rot);
            cam.fieldOfView = Mathf.Lerp(70f, me.OnGun ? 45f : 42f, aimBlend);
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
