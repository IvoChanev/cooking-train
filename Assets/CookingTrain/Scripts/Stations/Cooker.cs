using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    public enum CookerKind : byte { Pot, Oven, Pan }

    /// <summary>
    /// Soup pot, bread oven or frying pan. Soup wants stirring and salt, meat wants flipping, loaves want turning
    /// and taking out while they are golden. Food left alone still cooks, badly, and burns if nobody comes back.
    /// </summary>
    public class Cooker : WorkStation
    {
        public static readonly List<Cooker> AllCookers = new();
        public CookerKind kind;
        public GameObject waterVisual, foodVisual, doneVisual, burntVisual;
        /// <summary>Fill: rises with the pot. Swirl: turns with the spoon. Flips: pieces in the pan or loaves in the oven.</summary>
        public Transform fillLevel, swirl, spoon, door; public Transform[] flips;
        public Renderer[] browning; public PsxLight glow;
        public ParticleSystem steam, smoke;

        public readonly NetworkVariable<uint> Contents = new();   // one byte per ingredient
        public readonly NetworkVariable<bool> Water = new();
        public readonly NetworkVariable<float> Progress = new();  // 0..1 cooking, 1..2 on the way to burnt
        public readonly NetworkVariable<byte> Servings = new();
        public readonly NetworkVariable<float> Stick = new();     // 0..1, soup catching on the bottom
        public readonly NetworkVariable<byte> Turns = new();      // times stirred, flipped or turned
        readonly NetworkVariable<float> ingredients = new(ItemStack.Plain), care = new(), season = new();

        const float FlipLo = .42f, FlipHi = .6f; const int TurnsWanted = 8;
        public int Capacity => kind == CookerKind.Pan ? 2 : 4;
        float CookTime => kind switch { CookerKind.Pot => 24f, CookerKind.Oven => 28f, _ => 13f };
        float BurnTime => (kind switch { CookerKind.Pot => 34f, CookerKind.Oven => 28f, _ => 15f }) + Mods.Crew(Stat.BurnGrace);
        public int Count => (int)((Contents.Value & 255) + (Contents.Value >> 8 & 255) + (Contents.Value >> 16 & 255) + (Contents.Value >> 24 & 255));
        public int Kinds { get { int n = 0; for (int i = 0; i < 4; i++) if ((Contents.Value >> (i * 8) & 255) > 0) n++; return n; } }
        public bool Done => Progress.Value >= 1f && Progress.Value < 2f;
        public bool Burnt => Progress.Value >= 2f;
        public bool Cooking => Count > 0 && (kind != CookerKind.Pot || Water.Value) && Progress.Value < 1f;
        public string Label => kind switch { CookerKind.Pot => "Soup pot", CookerKind.Oven => "Bread oven", _ => "Frying pan" };
        bool NeedsTurn => kind != CookerKind.Pot && Cooking && Turns.Value == 0 && Progress.Value > .12f;

        /// <summary>How good the food is as it stands, 0 to 100.</summary>
        public int Quality
        {
            get
            {
                float q = ingredients.Value * .5f + 6f;
                if (kind == CookerKind.Pot) q += 28f * care.Value + 16f * season.Value - 30f * Mathf.InverseLerp(.6f, 1f, Stick.Value);
                else q += 30f * care.Value + (Done ? 14f * (1 - Mathf.InverseLerp(1.3f, 1.8f, Progress.Value)) - 14f * Mathf.InverseLerp(1.5f, 2f, Progress.Value) : 0);
                return Mathf.Clamp(Mathf.RoundToInt(q), 0, 100);
            }
        }

        public bool Accepts(ItemId id) => kind switch { CookerKind.Pot => Items.GoesInPot(id), CookerKind.Oven => id == ItemId.Dough, _ => id == ItemId.MeatCut };
        /// <summary>A pot gives a meal per ingredient, plus more for a varied soup and for a well kept one.</summary>
        public int Yield => (kind == CookerKind.Pot ? Count + (Kinds >= 3 ? 2 : Kinds == 2 ? 1 : 0) + (int)Mods.Crew(Stat.PotYield) : Count * 2) + (Quality >= 75 ? 1 : 0);

        public override WorkPose Pose => WorkPose.Stir;
        public override float Done01 => Mathf.Clamp01(Progress.Value);
        public override string Hint => "Move the mouse in circles to stir. Click when the needle is in the gold to season it.";

        public override void OnNetworkSpawn() { base.OnNetworkSpawn(); AllCookers.Add(this); Turns.OnValueChanged += (a, b) => { if (b > a && kind != CookerKind.Pot) flipClock = 0; }; Contents.OnValueChanged += (a, b) => { if (b > a) Splash(); }; }
        public override void OnNetworkDespawn() { base.OnNetworkDespawn(); AllCookers.Remove(this); }
        public override void ServerReset() { base.ServerReset(); Contents.Value = 0; Water.Value = false; Progress.Value = 0; Servings.Value = 0; Stick.Value = 0; Turns.Value = 0; care.Value = season.Value = 0; ingredients.Value = ItemStack.Plain; }

        public override InteractInfo Query(PlayerCharacter p)
        {
            var h = p.Held.Value; float at = Progress.Value;
            if (Burnt) return h.Empty ? InteractInfo.Do("Scrape out the burnt slop", .8f) : InteractInfo.Say($"{Label}: burnt. Empty your hands to clear it");
            if (Done)
            {
                if (p.RoomFor(ItemId.Meal) <= 0) return InteractInfo.Say($"{Label}: ready! Empty your hands");
                var take = InteractInfo.Do($"{(kind == CookerKind.Oven ? "Take out" : "Take")} {Servings.Value} hot meals  ({Items.Grade(Quality)})"); return kind == CookerKind.Pot ? take : take.WithDial(at - 1f, 0, .35f);
            }
            if (kind == CookerKind.Pot && h.Id == ItemId.SnowBucket) return Water.Value ? InteractInfo.Say("Soup pot: already has water") : InteractInfo.Do("Melt the snow into the pot");
            if (Accepts(h.Id)) return Count < Capacity ? InteractInfo.Do($"Add {Items.Name(h.Id).ToLower()}  ({Count}/{Capacity})") : InteractInfo.Say($"{Label}: full");
            if (NeedsTurn) return InteractInfo.Do(kind == CookerKind.Pan ? "Flip the meat" : "Turn the loaves").WithDial(at, FlipLo, FlipHi);
            if (Cooking && kind == CookerKind.Pot) { if (TakenByOther(p, out var t)) return t; return h.Empty ? InteractInfo.Do(Stick.Value > .55f ? "Stir! It is catching on the bottom" : "Stir and season the soup") : InteractInfo.Say($"Soup pot: cooking {Mathf.RoundToInt(at * 100)}%. Empty hands to stir"); }
            if (Cooking) return InteractInfo.Say($"{Label}: cooking").WithDial(at, .94f, 1f);
            return InteractInfo.Say(kind switch
            {
                CookerKind.Pot => Count > 0 ? "Soup pot: needs a bucket of snow" : Water.Value ? "Soup pot: needs chopped food" : "Soup pot: needs snow and chopped food",
                CookerKind.Oven => "Bread oven: bring dough", _ => "Frying pan: bring sliced meat"
            });
        }

        public override void ServerUse(PlayerCharacter p)
        {
            var h = p.Held.Value;
            if (Burnt) { p.ServerGive(ItemId.Slop, 1); ServerReset(); return; }
            if (Done) { Servings.Value -= (byte)p.ServerGive(ItemId.Meal, Servings.Value, Quality); if (Servings.Value == 0) ServerReset(); return; }
            if (h.Id == ItemId.SnowBucket) { Water.Value = true; p.Held.Value = ItemStack.None; return; }
            if (Accepts(h.Id) && Count < Capacity)
            {
                int n = Mathf.Min(h.Count, Capacity - Count), slot = h.Id == ItemId.Dough ? 0 : h.Id - ItemId.PotatoCut;
                ingredients.Value = (ingredients.Value * Count + h.Q * n) / (Count + n); Contents.Value += (uint)n << (slot * 8);
                Progress.Value *= .55f; if (kind != CookerKind.Pot) { Turns.Value = 0; care.Value = 0; } // cold food slows the pot
                p.Held.Value = h.Minus(n); return;
            }
            if (NeedsTurn) { ServerTurn(new SkillCheck("", FlipLo, FlipHi, 1).Score(Progress.Value)); return; }
            if (Cooking && kind == CookerKind.Pot && h.Empty) Worker.Value = p.OwnerClientId;
        }

        /// <summary>One turn of the spoon, or the single flip of pan and oven.</summary>
        public void ServerTurn(float quality)
        {
            Turns.Value++;
            if (kind == CookerKind.Pot) { Stick.Value = Mathf.Max(0, Stick.Value - .3f); care.Value = Mathf.Min(1, care.Value + quality / TurnsWanted); } else care.Value = quality;
        }
        [Rpc(SendTo.Server)] void TurnRpc(float quality, RpcParams r = default) { if (From(r) && kind == CookerKind.Pot) ServerTurn(Mathf.Clamp01(quality)); }
        [Rpc(SendTo.Server)] void SeasonRpc(float quality, RpcParams r = default) { if (From(r)) ServerSeason(quality); }
        public void ServerSeason(float quality) => season.Value = Mathf.Clamp01(season.Value + (quality > .5f ? .5f : -.25f));

        // ---- Stirring ------------------------------------------------------------------------------------------

        float angle, turned, speed, saltClock; Vector2 lastDir;
        protected override void WorkBegin(PlayerCharacter me) { turned = 0; saltClock = 2.2f; lastDir = default; UIManager.JobResult(-1); }
        public override void WorkTick(PlayerCharacter me, WorkInput input, float dt)
        {
            if (!Cooking) { Leave(); return; }
            // Turning the direction the mouse moves in is what turns the spoon, so any size of circle works.
            float want = 0; if (input.Mouse.magnitude > 1.2f) { var d = input.Mouse.normalized; if (lastDir != default) want = Mathf.Clamp(Vector2.SignedAngle(lastDir, d), -60, 60) / Mathf.Max(dt, .001f); lastDir = Vector2.Lerp(lastDir, d, .6f).normalized; }
            speed = Mathf.Lerp(speed, Mathf.Clamp(want, -620, 620), dt * 6f); angle -= speed * dt; turned += Mathf.Abs(speed) * dt;
            if (turned > 360f) { turned -= 360f; float s = Mathf.Abs(speed); TurnRpc(s < 520 ? 1f : .5f); AudioManager.Play(Sfx.Stir, transform.position, .55f, Random.Range(.9f, 1.1f)); }
            var c = PlayerController.Local; saltClock -= dt;
            if (saltClock <= 0 && c != null && !c.Checking && season.Value < 1f && Progress.Value < .97f) { saltClock = 4.5f; float lo = Random.Range(.35f, .72f); c.StartCheck(new SkillCheck("Salt", lo, lo + .17f + .05f * Mods.For(me, Stat.ChopSpeed), 1.7f), q => { SeasonRpc(q); AudioManager.Play(q > .5f ? Sfx.Ding : Sfx.DryFire, transform.position, .5f, 1.2f); if (q > .5f) FxManager.Chips(transform.TransformPoint(.08f, .42f, 0), Color.white, 12); }); }
            var tip = SpoonTop(); HandR = new UnityEngine.Pose(tip, transform.rotation * Quaternion.Euler(-24, -28, -62)); ShapeR = HandShape.Grip; ShowR = true;
            ShowL = c != null && c.Checking; HandL = World(new Vector3(-.17f, .42f + Mathf.Sin(Time.time * 22f) * .008f, -.02f), Quaternion.Euler(30, 46, 10)); ShapeL = HandShape.Cup;
        }
        Vector3 SpoonTop() => spoon != null ? spoon.TransformPoint(0, .33f, 0) : transform.position;

        // ---- Simulation and looks ------------------------------------------------------------------------------

        float flipClock = 1f, doorOpen, bubble; Color shownTint = Color.clear;

        void Splash() { if (kind == CookerKind.Pot) { AudioManager.Play(Sfx.Splash, transform.position, .7f, Random.Range(.9f, 1.1f)); FxManager.Chips(transform.position + Vector3.up * .3f, new Color(.7f, .75f, .8f), 10); } else { AudioManager.Play(kind == CookerKind.Pan ? Sfx.Sizzle : Sfx.Door, transform.position, .6f, 1.1f); doorOpen = 1.2f; } }

        protected override void Update()
        {
            base.Update(); if (!IsSpawned) return; float dt = Time.deltaTime;
            if (IsServer && Count > 0 && (Cooking || Done) && GameManager.I.CurPhase.Value != Phase.Reward) Simulate();
            if (waterVisual) waterVisual.SetActive(Water.Value && !Burnt);
            if (foodVisual) foodVisual.SetActive(Count > 0 && Progress.Value < (kind == CookerKind.Pot ? 1f : 2f));
            if (doneVisual) doneVisual.SetActive(kind == CookerKind.Pot && (Done || Cooking && Progress.Value > .55f));
            if (burntVisual) burntVisual.SetActive(Burnt);
            if (fillLevel) { var s = fillLevel.localPosition; s.y = Mathf.Lerp(.02f, .2f, Count / 4f); fillLevel.localPosition = s; }
            Emit(steam, Cooking || Done); Emit(smoke, Burnt || Progress.Value > 1.6f || Stick.Value > .75f);
            if (kind == CookerKind.Pot) PotLooks(dt); else TrayLooks(dt);
        }

        void Simulate()
        {
            float before = Progress.Value, dt = GameManager.SimDt; if (kind == CookerKind.Pot) Stick.Value = Mathf.Min(1, Stick.Value + dt * (Worker.Value != Nobody ? .0f : before < 1 ? .034f : .05f));
            float after = before < 1f ? Mathf.Min(1f, before + dt * (1f + Mods.Crew(Stat.CookSpeed)) / CookTime) : Mathf.Min(2f, before + dt * (Stick.Value > .8f ? 1.4f : 1f) / BurnTime);
            Progress.Value = after;
            if (before < 1f && after >= 1f) { Servings.Value = (byte)Yield; Worker.Value = Nobody; GameManager.I.FxRpc(Fx.CookDone, transform.position, default); }
            if (after >= 2f) { Servings.Value = 0; GameManager.I.FxRpc(Fx.Burnt, transform.position, default); GameManager.I.Announce($"{Label} burnt!", false); }
        }

        void PotLooks(float dt)
        {
            if (Current != this) { speed = Mathf.Lerp(speed, Worker.Value != Nobody ? 330f : 0, dt * 3f); angle -= speed * dt; }
            if (swirl) swirl.localRotation = Quaternion.Euler(0, angle * .8f, 0);
            if (spoon)
            {
                bool busy = Worker.Value != Nobody; float a = angle * Mathf.Deg2Rad; var at = busy ? new Vector3(Mathf.Cos(a) * .085f, .13f, Mathf.Sin(a) * .085f) : new Vector3(.03f, .1f, .04f);
                Place(spoon, at, busy ? Quaternion.Euler(Mathf.Sin(a) * -13f - 8f, 0, Mathf.Cos(a) * -13f) : Quaternion.Euler(20, 0, -28), 1 - Mathf.Exp(-18 * dt));
            }
            if (Cooking && Progress.Value > .15f && (bubble -= dt) < 0) { bubble = Random.Range(.05f, .16f); var o = Random.insideUnitCircle * .15f; FxManager.Bubble(transform.position + new Vector3(o.x, .25f, o.y)); }
        }

        void TrayLooks(float dt)
        {
            // Raw to golden to black, on every surface that is cooking.
            float p = Progress.Value; var c = p < 1 ? Color.Lerp(Color.white, new Color(.80f, .60f, .38f), Mathf.SmoothStep(0, 1, p * (kind == CookerKind.Pan ? 1.1f : 1f))) : Color.Lerp(new Color(.80f, .60f, .38f), new Color(.16f, .12f, .10f), Mathf.SmoothStep(0, 1, (p - 1f) * 1.15f));
            if (c != shownTint) { shownTint = c; foreach (var r in browning) if (r) PsxProps.SetTint(r, c, 0); }
            flipClock = Mathf.Min(1, flipClock + dt * 1.9f); float f = Mathf.SmoothStep(0, 1, flipClock);
            if (flips != null) for (int i = 0; i < flips.Length; i++)
            {
                bool on = Count > i; if (flips[i].gameObject.activeSelf != on) flips[i].gameObject.SetActive(on); if (!on) continue; var home = flips[i].localPosition; float baseY = home.y - lift(i);
                lifts[i] = kind == CookerKind.Pan ? Mathf.Sin(Mathf.Clamp01(flipClock * 1.15f - i * .1f) * Mathf.PI) * .24f : 0; home.y = baseY + lifts[i]; flips[i].localPosition = home;
                bool turned = Turns.Value > 0; flips[i].localRotation = kind == CookerKind.Pan ? Quaternion.Euler(turned ? 180f * f : 0, i * 40, 0) : Quaternion.Euler(0, turned ? 180f * f : 0, 0);
            }
            if (kind == CookerKind.Pan && flipClock > .84f && !landed) { landed = true; AudioManager.Play(Sfx.Sizzle, transform.position, .8f); if (Turns.Value > 0) FxManager.Chips(transform.position + Vector3.up * .06f, new Color(1f, .8f, .4f), 8); }
            if (flipClock < .5f) landed = false;
            if (kind == CookerKind.Oven && door)
            {
                var me = PlayerController.Local; bool peek = me != null && me.Target == this && (Count > 0); doorOpen = Mathf.MoveTowards(doorOpen, peek || flipClock < 1 ? 1 : 0, dt * 2.6f);
                door.localRotation = Quaternion.Euler(0, 0, -88f * Mathf.SmoothStep(0, 1, doorOpen)); if (glow) glow.intensity = Mathf.Lerp(.25f, 1.9f, doorOpen);
            }
        }
        bool landed = true; readonly float[] lifts = new float[8]; float lift(int i) => lifts[i];

        static void Emit(ParticleSystem ps, bool on) { if (ps == null) return; var e = ps.emission; if (e.enabled != on) e.enabled = on; }
    }
}
