using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>
    /// Cutting board, or kneading board when knead is set. Chopping: line the knife up with the chalk mark and click.
    /// Kneading: push the dough away and pull it back in a steady rhythm. Straight cuts and good rhythm make better food.
    /// </summary>
    public class PrepBoard : WorkStation
    {
        public bool knead;
        /// <summary>The knife, or the rolling pin.</summary>
        public Transform tool, mark;
        public readonly NetworkVariable<ItemStack> On = new();
        public readonly NetworkVariable<byte> Steps = new();
        readonly NetworkVariable<float> score = new();
        readonly NetworkVariable<byte> salt = new();     // changes the marks for every batch

        const int CutsEach = 3; const float FoodY = .045f;
        public int Needed => knead ? 3 + 2 * On.Value.Count : CutsEach * On.Value.Count;
        bool Finished => !On.Value.Empty && Items.IsMade(On.Value.Id);
        public override WorkPose Pose => knead ? WorkPose.Knead : WorkPose.Chop;
        public override float Done01 => Finished ? 1 : Needed == 0 ? 0 : Steps.Value / (float)Needed;
        public override string Hint => knead ? "Push the mouse forward, pull it back. Keep a steady rhythm." : "Slide the knife to the chalk mark. Click to cut.";
        public override Transform HandHold => null;

        // ---- Rules -------------------------------------------------------------------------------------------

        bool Raw(ItemId id) => knead ? id == ItemId.Flour : Items.Chopped(id) != ItemId.None;
        public override InteractInfo Query(PlayerCharacter p)
        {
            if (TakenByOther(p, out var taken)) return taken;
            var h = p.Held.Value; var on = On.Value;
            if (Finished) return p.RoomFor(on.Id) > 0 ? InteractInfo.Do($"Take {on.ToString().ToLower()}  ({Items.Grade(on.Q)})") : InteractInfo.Say($"{on}. Hands full");
            if (!on.Empty) return h.Empty ? InteractInfo.Do(knead ? "Go on kneading" : "Go on chopping") : InteractInfo.Say("Empty your hands to go on");
            return Raw(h.Id) ? InteractInfo.Do($"{(knead ? "Knead" : "Chop")} {h.ToString().ToLower()}") : InteractInfo.Say(knead ? "Kneading board. Bring flour" : "Cutting board. Bring raw food");
        }

        public override void ServerUse(PlayerCharacter p)
        {
            if (Finished) { var s = On.Value; On.Value = s.Minus(p.ServerGive(s.Id, s.Count, s.Q)); Steps.Value = 0; return; }
            if (On.Value.Empty) { On.Value = p.Held.Value; p.Held.Value = ItemStack.None; Steps.Value = 0; score.Value = 0; salt.Value++; }
            Worker.Value = p.OwnerClientId;
        }

        public override void ServerReset() { base.ServerReset(); On.Value = ItemStack.None; Steps.Value = 0; }

        [Rpc(SendTo.Server)]
        void StepRpc(float quality, RpcParams r = default) { if (From(r)) ServerStep(quality); }

        /// <summary>One cut or one push of the dough.</summary>
        public void ServerStep(float quality)
        {
            if (On.Value.Empty || Finished) return;
            score.Value += Mathf.Clamp01(quality); Steps.Value++;
            if (Steps.Value < Needed) return;
            int q = Mathf.RoundToInt(On.Value.Q * .2f + 80f * score.Value / Needed); var made = new ItemStack(knead ? ItemId.Dough : Items.Chopped(On.Value.Id), On.Value.Count, q);
            var p = WorkerPlayer; Worker.Value = Nobody; On.Value = made;
            if (p != null && p.RoomFor(made.Id) >= made.Count) { p.ServerGive(made.Id, made.Count, made.Q); On.Value = ItemStack.None; Steps.Value = 0; }
        }

        // ---- The player's hands ------------------------------------------------------------------------------

        float x, y, lockout, chop = 1f, lastPush, tremble, flash; bool back; int ahead;

        protected override void WorkBegin(PlayerCharacter me) { x = -.1f; y = 0; back = false; lastPush = Time.time; ahead = Steps.Value; chop = 1; }

        public override void WorkTick(PlayerCharacter me, WorkInput input, float dt)
        {
            lockout -= dt; if (Steps.Value > ahead) ahead = Steps.Value;
            if (knead) { KneadTick(me, input, dt); return; }
            // Cold hands shake.
            tremble = Mathf.InverseLerp(55, 10, me.Warmth.Value) * .012f; float wob = (Mathf.PerlinNoise(Time.time * 9f, 1) - .5f) * tremble * 2f;
            x = Mathf.Clamp(x + input.Mouse.x * .0009f, -.19f, .19f); float at = x + wob; chop = Mathf.Min(1f, chop + dt * 5.5f);
            if (input.Click && lockout <= 0 && ahead < Needed)
            {
                float skill = 1f + Mods.For(me, Stat.ChopSpeed), off = Mathf.Abs(at - MarkX(ahead)) / (.011f * skill); lockout = .24f / skill; chop = 0;
                float q = off <= 1 ? 1f : off <= 2.6f ? .7f : off <= 5f ? .35f : .05f; ahead++; StepRpc(q); Struck(q);
                FxManager.Chips(transform.TransformPoint(at, FoodY + .03f, 0), ChipColor(On.Value.Id), q > .9f ? 7 : 4); UIManager.JobResult(q);
            }
            float dip = Mathf.Sin(Mathf.Clamp01(chop) * Mathf.PI); dip = chop < .5f ? 1 - Mathf.Pow(1 - chop * 2, 2) : 1 - (chop - .5f) * 2;
            float h = FoodY + Mathf.Lerp(.115f, .0f, dip); Place(tool, new Vector3(at, h, -.015f), Quaternion.Euler(Mathf.Lerp(-17, 0, dip), 0, Mathf.Lerp(-46, -18, dip)), 1f);
            HandR = World(new Vector3(at + .004f, h + .032f, -.185f), Quaternion.Euler(-6 - 12 * (1 - dip), 4, -86)); ShapeR = HandShape.Grip; ShowR = true;
            HandL = World(new Vector3(-.185f + Mathf.Min(0, at + .02f) * .3f, FoodY + .06f, -.06f), Quaternion.Euler(24, 50, 12)); ShapeL = HandShape.Cup; ShowL = true;
        }

        void KneadTick(PlayerCharacter me, WorkInput input, float dt)
        {
            y = Mathf.Clamp(y + input.Mouse.y * .0065f, -1, 1);
            if (y < -.55f) back = true;
            if (back && y > .55f && ahead < Needed)
            {
                back = false; float t = Time.time - lastPush, skill = 1f + Mods.For(me, Stat.ChopSpeed); lastPush = Time.time; float q = t < .3f / skill ? .35f : t < 1.15f * skill ? 1f : t < 2f ? .7f : .45f;
                ahead++; StepRpc(q); AudioManager.Play(Sfx.Knead, transform.position, .8f, Random.Range(.9f, 1.15f)); FxManager.Chips(transform.TransformPoint(0, .1f, .05f), new Color(.95f, .92f, .84f), 6); UIManager.JobResult(q);
            }
            float press = y * .5f + .5f; var p = new Vector3(0, .1f - .03f * Mathf.Sin(press * Mathf.PI), -.09f + press * .13f);
            HandL = World(p + new Vector3(-.065f, .015f, -.04f), Quaternion.Euler(28 - press * 14, 14, -8)); HandR = World(p + new Vector3(.065f, .015f, -.04f), Quaternion.Euler(28 - press * 14, -14, 8)); ShapeL = ShapeR = HandShape.Flat; ShowL = ShowR = true;
        }

        void Struck(float q) { AudioManager.Play(Sfx.Chop, transform.position, .85f, Random.Range(.92f, 1.08f)); flash = q; }
        static Color ChipColor(ItemId id) => id switch { ItemId.Potato => new Color(.9f, .8f, .5f), ItemId.Cabbage => new Color(.7f, .85f, .5f), ItemId.Beet => new Color(.6f, .1f, .28f), _ => new Color(.6f, .28f, .24f) };

        // ---- What everybody sees -----------------------------------------------------------------------------

        /// <summary>Where the marks fall on the food, along the board. A little different for every piece.</summary>
        float MarkX(int step)
        {
            int piece = step / CutsEach, k = step % CutsEach; var r = new System.Random((int)NetworkObjectId * 131 + salt.Value * 977 + piece * 31 + k); float len = Length;
            return (-.25f + k * .25f + ((float)r.NextDouble() - .5f) * .11f) * len;
        }
        float Length => On.Value.Id == ItemId.Cabbage || On.Value.Id == ItemId.CabbageCut ? .2f : On.Value.Id == ItemId.Meat ? .13f : .15f;

        readonly List<Transform[]> pieces = new(); ItemId shownId; int shownCount = -1, seenSteps, shownSalt; Transform dough; float swing = 1f; GameObject made;

        protected override void Update()
        {
            base.Update(); if (!IsSpawned) return; float dt = Time.deltaTime, k = 1f - Mathf.Exp(-14f * dt); bool mine = Current == this; int steps = mine ? Mathf.Max(ahead, Steps.Value) : Steps.Value;
            if (shownId != On.Value.Id || shownCount != On.Value.Count || shownSalt != salt.Value) Rebuild();
            if (Steps.Value != seenSteps) { if (!mine && Steps.Value > seenSteps && Worker.Value != Nobody) { swing = 0; AudioManager.Play(knead ? Sfx.Knead : Sfx.Chop, transform.position, .7f, Random.Range(.92f, 1.08f)); } seenSteps = Steps.Value; }
            swing = Mathf.Min(1, swing + dt * 5f);
            if (dough != null)
            {
                float f = Needed > 0 ? steps / (float)Needed : 1, press = mine ? y * .5f + .5f : Mathf.Sin(swing * Mathf.PI);
                dough.localRotation = Quaternion.Slerp(dough.localRotation, Quaternion.Euler(0, steps * 74f, 0), k); float s = .8f + .1f * On.Value.Count; dough.localScale = new Vector3(s * (1.06f - .1f * press), s * (1 - .28f * press) * Mathf.Lerp(.55f, 1f, f), s * (.94f + .26f * press)); dough.localPosition = new Vector3(0, .04f, (press - .5f) * .05f);
            }
            for (int i = 0; i < pieces.Count; i++)
            {
                int cuts = Mathf.Clamp(steps - i * CutsEach, 0, CutsEach); bool done = cuts >= CutsEach, now = !done && (i == 0 || steps >= i * CutsEach); var part = pieces[i]; float len = Length;
                for (int c = 0; c < 4; c++)
                {
                    float a = c == 0 ? -.5f * len : MarkX(i * CutsEach + c - 1), b = c == 3 ? .5f * len : MarkX(i * CutsEach + c), mid = (a + b) / 2; var t = part[c]; t.localScale = new Vector3((b - a) / (.25f * len), 1, 1);
                    Vector3 at; Quaternion rot = Quaternion.identity; var r = new System.Random(i * 17 + c * 5 + 3); float R() => (float)r.NextDouble() - .5f;
                    if (done) { at = new Vector3(.235f + R() * .07f, .052f + (i % 2) * .022f + c % 2 * .012f, .02f + i * .035f - .05f + R() * .07f); rot = Quaternion.Euler(R() * 50, R() * 160, 70 + R() * 40); }
                    else if (now) { int split = 0; for (int q = 0; q < cuts; q++) if (c > q) split++; at = new Vector3(mid + split * .008f, FoodY, 0); if (c < cuts) { at.x -= .012f * (cuts - c); rot = Quaternion.Euler(0, 0, 9f * (cuts - c)); } }
                    else { at = new Vector3(mid * .9f - .25f, FoodY, .04f + (i - 1) * .06f); rot = Quaternion.Euler(0, 24 * i, 0); }
                    Place(t, at, rot, k);
                }
            }
            if (mark) { bool show = !knead && Worker.Value != Nobody && !Finished && steps < Needed && pieces.Count > 0; if (mark.gameObject.activeSelf != show) mark.gameObject.SetActive(show); if (show) { mark.localPosition = new Vector3(MarkX(steps), FoodY, 0); float s = 1 + Mathf.Sin(Time.time * 9f) * .12f; mark.localScale = new Vector3(s, 1, 1); } }
            if (tool && !(mine && !knead)) { bool busy = !knead && Worker.Value != Nobody; float d = Mathf.Sin(swing * Mathf.PI); Place(tool, busy ? new Vector3(steps < Needed && pieces.Count > 0 ? MarkX(steps) : 0, FoodY + .11f * (1 - d), -.015f) : knead ? new Vector3(.27f, .04f, .02f) : new Vector3(.17f, .045f, -.1f), busy ? Quaternion.Euler(-14 * (1 - d), 0, -16) : knead ? Quaternion.identity : Quaternion.Euler(0, 18, 90), k); }
        }

        void Rebuild()
        {
            shownId = On.Value.Id; shownCount = On.Value.Count; shownSalt = salt.Value; seenSteps = Steps.Value; foreach (var p in pieces) foreach (var t in p) Destroy(t.gameObject); pieces.Clear(); if (dough) Destroy(dough.gameObject); dough = null; if (made) Destroy(made); made = null;
            if (On.Value.Empty) return; var a = GameAssets.I;
            if (Finished) { made = a.MakeItem(On.Value.Id, transform); made.transform.localPosition = new Vector3(0, .035f, 0); return; }
            if (knead) { dough = Instantiate(a.doughModel, transform).transform; dough.localPosition = new Vector3(0, .04f, 0); return; }
            for (int i = 0; i < On.Value.Count; i++) { var g = Instantiate(a.sliceModels[On.Value.Id - ItemId.Potato], transform); var t = new Transform[4]; for (int c = 0; c < 4; c++) t[c] = g.transform.GetChild(c); foreach (var q in t) { q.SetParent(transform, false); q.localPosition = new Vector3(-.3f, .05f, .1f); } Destroy(g); pieces.Add(t); }
        }
    }
}
