using System.Collections.Generic;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>
    /// Hands, held item and weapon seen by the local player. Everything rides on springs, so guns have to be brought up,
    /// swing wide of a quick turn, and shove back when they fire.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public class ViewModel : MonoBehaviour
    {
        class HandView
        {
            public Transform root; readonly Renderer[] shapes = new Renderer[5]; readonly int[] skin = new int[5]; HandShape? shown; public Vector3 pos; public Quaternion rot; public bool on; float show;
            public HandView(Transform parent, bool left)
            {
                root = new GameObject(left ? "Left hand" : "Right hand").transform; root.SetParent(parent, false);
                for (int i = 0; i < 5; i++) { var g = Instantiate(GameAssets.I.handModels[i], root); g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; g.transform.localScale = new Vector3(left ? -1 : 1, 1, 1); shapes[i] = g.GetComponent<Renderer>(); var m = shapes[i].sharedMaterials; for (int k = 0; k < m.Length; k++) if (m[k].name.StartsWith("h_skin")) skin[i] = k; g.SetActive(false); }
                root.gameObject.SetActive(false);
            }
            public void Set(HandShape s) { if (shown == s) return; if (shown.HasValue) shapes[(int)shown.Value].gameObject.SetActive(false); shown = s; shapes[(int)s].gameObject.SetActive(true); }
            public void Tint(Color c) { if (shown.HasValue) PsxProps.SetTint(shapes[(int)shown.Value], c, skin[(int)shown.Value]); }
            public void Move(Transform cam, float dt, float stiff)
            {
                show = Mathf.MoveTowards(show, on ? 1 : 0, dt * 6f); bool vis = show > .01f; if (root.gameObject.activeSelf != vis) { root.gameObject.SetActive(vis); if (vis) { root.position = pos - cam.up * .25f; root.rotation = rot; } }
                if (!vis) return; float k = 1 - Mathf.Exp(-stiff * dt); var p = on ? pos : root.position - cam.up * (dt * 1.6f); root.position = Vector3.Lerp(root.position, p, on ? k : 1); if (on) root.rotation = Quaternion.Slerp(root.rotation, rot, k);
            }
        }

        HandView left, right; Transform root, bolt, mag, clip; Vector3 boltHome, magHome; GameObject model; ItemId item; int weapon = -2, shots; float raise, lower, boltT = 9f; bool ejected, r1, r2, r3;
        Vector3 pos, posVel, rot, rotVel, sway, lastCam; float breath;

        static ViewModel me0; Vector3 tip;
        /// <summary>The end of the barrel as the player sees it.</summary>
        public static Vector3 Muzzle(Vector3 otherwise) => me0 && me0.weapon > 0 && me0.model ? me0.root.TransformPoint(me0.tip) : otherwise;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Nudges for finding hand poses: right hand place and turn, left hand place and turn.</summary>
        public static Vector3 TestRp, TestRr, TestLp, TestLr;
#endif

        void Awake() { me0 = this; root = new GameObject("Held").transform; root.SetParent(transform, false); left = new HandView(transform, true); right = new HandView(transform, false); }

        static Vector3 Smooth(Vector3 a, Vector3 b, float t) => Vector3.Lerp(a, b, Mathf.SmoothStep(0, 1, t));
        static float Ramp(float t, float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

        void LateUpdate()
        {
            var me = PlayerCharacter.Local; var c = PlayerController.Local; float dt = Mathf.Min(Time.deltaTime, .05f); var work = WorkStation.Current;
            bool show = me != null && c != null && !UIManager.CameraTaken && !me.IsOut && me.BunkIndex.Value < 0 && !me.OnGun;
            if (!show) { root.gameObject.SetActive(false); left.on = right.on = false; left.root.gameObject.SetActive(false); right.root.gameObject.SetActive(false); weapon = -2; item = ItemId.None; if (model) Destroy(model); return; }
            root.gameObject.SetActive(work == null); left.on = right.on = false; float stiff = 40f;

            var wantItem = c.Armed ? ItemId.None : me.Held.Value.Id; int wantWeapon = c.Armed ? (int)me.Weapon.Value : -1;
            if (wantItem != item || wantWeapon != weapon) Swap(wantItem, wantWeapon);
            raise = Mathf.MoveTowards(raise, 1, dt * (weapon is (int)WeaponId.Rifle or (int)WeaponId.Faust ? 2.1f : 3.4f));

            // Springs: kicked by shots, dragged by turning and by the body's own movement.
            var look = c.LookVelocity; sway = Vector3.Lerp(sway, new Vector3(-look.x, look.y, 0), dt * 7f);
            var drift = transform.InverseTransformVector(transform.position - lastCam) / Mathf.Max(dt, .001f); lastCam = transform.position; if (drift.sqrMagnitude > 200) drift = default;
            if (shots != c.Shots) { if (weapon >= 0 && weapon != (int)WeaponId.Ladle) Kick((WeaponId)weapon); shots = c.Shots; }
            for (int s = 0; s < 2; s++) { float h = dt * .5f; posVel += (-pos * 260f - posVel * 21f) * h; pos += posVel * h; rotVel += (-rot * 210f - rotVel * 17f) * h; rot += rotVel * h; }

            float t = Time.time, walk = Mathf.Clamp01(c.PlanarSpeed / 3.3f), run = Mathf.InverseLerp(3.8f, 5f, c.PlanarSpeed), cold = Mathf.InverseLerp(50, 5, me.Warmth.Value);
            var bob = new Vector3(Mathf.Sin(t * 6.6f) * .011f, -Mathf.Abs(Mathf.Cos(t * 6.6f)) * .015f, 0) * walk + new Vector3(Mathf.Sin(t * 1.3f) * .0016f, Mathf.Sin(t * 1.9f) * .003f, 0);
            bob += new Vector3(Mathf.PerlinNoise(t * 17f, 0) - .5f, Mathf.PerlinNoise(0, t * 19f) - .5f, 0) * (.017f * cold);
            var lag = Vector3.ClampMagnitude(new Vector3(sway.x * .0035f, sway.y * .003f, 0), .06f) - Vector3.ClampMagnitude(drift * .006f, .03f);

            if (work != null) { WorkHands(work); stiff = 30f; }
            else if (weapon >= 0) Weapon(me, c, dt, bob, lag, run, cold);
            else if (item != ItemId.None) Item(c, dt, bob, lag);
            else Empty(c, bob, lag, cold);

            var blue = Color.Lerp(Color.white, new Color(.72f, .80f, 1.0f), cold); left.Move(transform, dt, stiff); right.Move(transform, dt, stiff); left.Tint(blue); right.Tint(blue);
        }

        void Swap(ItemId i, int w)
        {
            item = i; weapon = w; raise = 0; if (model) Destroy(model); model = null; bolt = mag = clip = null; boltT = 9; shots = PlayerController.Local.Shots; pos = posVel = rot = rotVel = default;
            if (item != ItemId.None) { model = GameAssets.I.MakeItem(item, root); AudioManager.Play(Sfx.Cloth, transform.position, .3f); }
            else if (weapon >= 0) { model = Instantiate(GameAssets.I.weaponModels[weapon], root); model.transform.localPosition = Vector3.zero; bolt = model.transform.Find("Bolt"); mag = model.transform.Find("Mag"); clip = model.transform.Find("Clip"); if (bolt) boltHome = bolt.localPosition; if (mag) magHome = mag.localPosition; if (clip) clip.gameObject.SetActive(false); float z = .3f; foreach (var f in model.GetComponentsInChildren<MeshFilter>(true)) if (f.transform != clip) z = Mathf.Max(z, f.transform.localPosition.z + f.sharedMesh.bounds.max.z); tip = new Vector3(0, weapon == (int)WeaponId.Smg ? .018f : weapon == (int)WeaponId.Rifle ? .045f : 0, z + .02f); AudioManager.Play(Sfx.Cloth, transform.position, .5f); }
        }

        void Kick(WeaponId w)
        {
            bool big = w is WeaponId.Rifle or WeaponId.Faust; boltT = 0; ejected = false;
            posVel += big ? new Vector3(Random.Range(-.25f, .25f), .35f, -3.4f) : new Vector3(Random.Range(-.18f, .18f), .1f, -1.25f);
            rotVel += big ? new Vector3(-260f, Random.Range(-50f, 50f), Random.Range(-90f, 90f)) : new Vector3(-70f, Random.Range(-45f, 45f), Random.Range(-60f, 60f));
        }

        void Weapon(PlayerCharacter me, PlayerController c, float dt, Vector3 bob, Vector3 lag, float run, float cold)
        {
            var w = (WeaponId)weapon; bool ladle = w == WeaponId.Ladle, tube = w == WeaponId.Faust, rifle = w == WeaponId.Rifle, smg = w == WeaponId.Smg; float aim = Mathf.SmoothStep(0, 1, ladle ? 0 : c.AimBlend);
            var hip = ladle ? new Vector3(.24f, -.2f, .42f) : tube ? new Vector3(.19f, -.1f, .3f) : rifle ? new Vector3(.15f, -.165f, .30f) : new Vector3(.15f, -.17f, .33f);
            var sight = rifle ? new Vector3(0, -.0785f, .2f) : tube ? new Vector3(.07f, -.09f, .24f) : new Vector3(0, -.078f, .24f);
            var at = Vector3.Lerp(hip, sight, aim) + pos * Mathf.Lerp(1, .75f, aim) + (bob + lag) * Mathf.Lerp(1, .22f, aim); var e = rot * Mathf.Lerp(1, .55f, aim) + new Vector3(sway.y * -.35f, sway.x * .5f, sway.x * .6f) * Mathf.Lerp(1, .25f, aim);
            // Carried across the body when running, or when there is a wall in the way.
            lower = Mathf.Lerp(lower, !ladle && aim < .2f && !c.Reloading ? Mathf.Max(run, Mathf.InverseLerp(.95f, .5f, c.WallNear)) : 0, dt * 6f); at += new Vector3(-.05f, -.05f, -.05f) * lower; e += new Vector3(24, -34, 14) * lower;
            float up = Mathf.SmoothStep(0, 1, raise); at += new Vector3(.03f, -.3f, -.06f) * (1 - up); e += new Vector3(48, -12, 20) * (1 - up);
            Vector3 lh = rifle ? new Vector3(.005f, -.065f, .28f) : tube ? new Vector3(-.01f, -.03f, .24f) : new Vector3(0, -.14f, .165f), rh = tube ? new Vector3(.04f, -.01f, -.08f) : rifle ? new Vector3(.068f, .018f, -.115f) : new Vector3(.042f, -.075f, -.115f);
            var lr = smg ? Quaternion.Euler(-6, 24, 96) : Quaternion.Euler(-24, 44, 172); var rr = Quaternion.Euler(rifle ? 14 : 4, -8, rifle ? -84 : tube ? -59 : -104); var ls = smg ? HandShape.Grip : HandShape.Cup; var rs = HandShape.Trigger;

            if (rifle) Bolt(c, dt, ref rh, ref rr, ref rs, ref e, ref at, aim);
            if (c.Reloading) Reload(c, rifle, smg, ref lh, ref lr, ref ls, ref rh, ref rr, ref rs, ref at, ref e); else { r1 = r2 = r3 = false; if (clip) clip.gameObject.SetActive(false); if (mag) mag.localPosition = Vector3.Lerp(mag.localPosition, magHome, dt * 18f); }
            if (ladle) { float s = Mathf.Clamp01(c.SwingT), wind = Ramp(s, 0, .16f) - Ramp(s, .16f, .4f) * 1.9f + Ramp(s, .4f, 1f) * .9f; at += new Vector3(.07f * wind, .13f * wind, -.05f * wind); e += new Vector3(-22 - 62 * wind, -16 + 18 * wind, 12 - 24 * wind); rh = new Vector3(.005f, -.01f, -.03f); rr = Quaternion.Euler(4, 0, -88); rs = HandShape.Grip; }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            rh += TestRp; rr *= Quaternion.Euler(TestRr); lh += TestLp; lr *= Quaternion.Euler(TestLr);
#endif
            root.localPosition = at; root.localRotation = Quaternion.Euler(e);
            Put(right, rh, rr, rs); if (!ladle) Put(left, lh, lr, ls);
        }

        /// <summary>After each shot the hand leaves the grip, throws the bolt and comes back.</summary>
        void Bolt(PlayerController c, float dt, ref Vector3 rh, ref Quaternion rr, ref HandShape rs, ref Vector3 e, ref Vector3 at, float aim)
        {
            boltT += dt; if (bolt == null || c.Reloading) return; const float A = .30f, B = .47f, C = .74f, D = .92f, E = 1.12f;
            float reach = Ramp(boltT, A - .13f, A) - Ramp(boltT, E - .12f, E + .04f), lift = Ramp(boltT, A, A + .08f) - Ramp(boltT, D - .08f, D), back = Ramp(boltT, A + .07f, B) - Ramp(boltT, C - .13f, C);
            if (boltT > E + .1f) { bolt.localPosition = boltHome; bolt.localRotation = Quaternion.identity; return; }
            bolt.localPosition = boltHome + new Vector3(0, 0, -.085f * back); bolt.localRotation = Quaternion.Euler(0, 0, 62f * lift);
            var knob = new Vector3(.055f - .02f * lift, .052f + .035f * lift, -.0f - .085f * back); rh = Vector3.Lerp(rh, knob + new Vector3(.02f, -.0f, -.075f), reach); rr = Quaternion.Slerp(rr, Quaternion.Euler(6, -22, -60), reach); if (reach > .5f) rs = HandShape.Cup;
            e += new Vector3(3 * lift, 0, 7 * lift + 3f * back); at += new Vector3(0, -.012f * lift, -.02f * back) * (1 - aim * .5f);
            if (!ejected && boltT > B - .07f) { ejected = true; AudioManager.Play(Sfx.BoltOpen, transform.position, .8f); FxManager.Shell(root.TransformPoint(.03f, .07f, .0f), transform.right * 1.5f + transform.up * 1.6f - transform.forward * .3f, 1.35f); posVel += new Vector3(0, 0, -.35f); }
            if (boltT > C - .06f && boltT - dt <= C - .06f) { AudioManager.Play(Sfx.BoltClose, transform.position, .8f); posVel += new Vector3(0, 0, .4f); }
        }

        void Reload(PlayerController c, bool rifle, bool smg, ref Vector3 lh, ref Quaternion lr, ref HandShape ls, ref Vector3 rh, ref Quaternion rr, ref HandShape rs, ref Vector3 at, ref Vector3 e)
        {
            float t = 1 - c.ReloadLeft / Mathf.Max(.1f, c.ReloadTotal), tilt = Ramp(t, 0, .13f) - Ramp(t, .87f, 1f); boltT = 9;
            at += new Vector3(-.05f, .03f, .08f) * tilt; e += new Vector3(-16, -12, rifle ? 24 : -26) * tilt;
            if (rifle && bolt)
            {
                float open = Ramp(t, .13f, .24f) - Ramp(t, .78f, .87f), load = Ramp(t, .36f, .45f), push = Ramp(t, .5f, .66f); bolt.localPosition = boltHome + new Vector3(0, 0, -.085f * open); bolt.localRotation = Quaternion.Euler(0, 0, 62f * Mathf.Clamp01(open * 3));
                bool atBolt = t < .28f || t > .74f; float reach = t < .28f ? Ramp(t, .04f, .13f) : t > .74f ? 1 - Ramp(t, .88f, .97f) : 1; var knob = new Vector3(.055f, .07f, -.075f - .085f * open); var over = new Vector3(.10f, .15f - .05f * push - .02f * load, -.09f);
                rh = Vector3.Lerp(rh, atBolt ? knob : over, reach); rr = Quaternion.Slerp(rr, atBolt ? Quaternion.Euler(6, -22, -60) : Quaternion.Euler(26, -40, -52), reach); if (reach > .4f) rs = HandShape.Cup;
                if (clip) { bool show = t > .3f && t < .72f; clip.gameObject.SetActive(show); clip.localPosition = new Vector3(0, .115f + .09f * (1 - load) - .06f * push, .01f); }
                Cue(ref r1, t > .15f, Sfx.BoltOpen); Cue(ref r2, t > .5f, Sfx.ClipIn); Cue(ref r3, t > .8f, Sfx.BoltClose);
            }
            else if (smg && mag)
            {
                float outT = Ramp(t, .14f, .28f), inT = Ramp(t, .44f, .58f); var off = new Vector3(0, -.34f, -.06f) * (outT - inT); mag.localPosition = magHome + off; lh += off; float pull = Ramp(t, .68f, .74f) - Ramp(t, .78f, .82f);
                if (t > .64f && t < .86f) { lh = new Vector3(-.075f, -.03f, .02f - .09f * pull); lr = Quaternion.Euler(-24, 26, 112); } if (bolt) bolt.localPosition = boltHome + new Vector3(0, 0, -.1f * pull);
                Cue(ref r1, t > .15f, Sfx.MagOut); Cue(ref r2, t > .54f, Sfx.MagIn); Cue(ref r3, t > .72f, Sfx.BoltClose);
            }
        }
        void Cue(ref bool done, bool now, Sfx s) { if (done || !now) return; done = true; AudioManager.Play(s, transform.position, .85f, Random.Range(.96f, 1.04f)); posVel += new Vector3(0, -.35f, 0); rotVel += new Vector3(Random.Range(-25f, 25f), 0, Random.Range(-35f, 35f)); }

        void Item(PlayerController c, float dt, Vector3 bob, Vector3 lag)
        {
            bool big = item is ItemId.CoalSack or ItemId.SupplyCrate or ItemId.AmmoBox, bucket = item is ItemId.SnowBucket or ItemId.Slop, heavy = big || bucket; float up = Mathf.SmoothStep(0, 1, raise);
            var at = heavy ? new Vector3(0, big ? -.47f : -.5f, .60f) : new Vector3(0, -.29f, .46f); var s = Mathf.Clamp01(c.SwingT); float toss = c.SwingT < .5f ? Mathf.Sin(s * 2 * Mathf.PI) : 0;
            if (c.Checking && c.ActiveCheck.Value.Text == "Swing") at += new Vector3(.04f, -.05f, -.14f * Mathf.Sin(Mathf.Clamp01(c.CheckAt * 1.5f) * Mathf.PI * .5f)); at += new Vector3(0, .05f, .3f) * toss;
            if (c.PlaceHold > .9f) at += new Vector3(0, .03f, .12f);
            root.localPosition = at + bob * (heavy ? 1.4f : 1) + lag * (heavy ? 1.5f : 1) + Vector3.down * (.3f * (1 - up)) + pos; root.localRotation = Quaternion.Euler(sway.y * -.4f, 16f + sway.x * .5f, sway.x * .7f);
            float w = big ? .24f : bucket ? .17f : item is ItemId.Meal ? .12f : .095f, y = big ? .14f : bucket ? .16f : .03f; var side = HandShape.Cup;
            right.on = left.on = true; right.Set(side); left.Set(side); right.pos = transform.TransformPoint(root.localPosition + new Vector3(w, y, -.05f)); left.pos = transform.TransformPoint(root.localPosition + new Vector3(-w, y, -.05f)); right.rot = transform.rotation * Quaternion.Euler(-16, -26, -98); left.rot = transform.rotation * Quaternion.Euler(-16, 26, 98);
        }

        void Empty(PlayerController c, Vector3 bob, Vector3 lag, float cold)
        {
            root.localPosition = Vector3.zero; var hold = c.Gripped != null ? c.Gripped.HandHold : c.HoldProgress > 0 && c.Target != null ? c.Target.HandHold : null; float t = Time.time;
            if (hold != null)
            {
                var to = (hold.position - transform.position).normalized; var r = Quaternion.LookRotation(to, transform.right + transform.up * .5f); right.on = true; right.Set(HandShape.Grip); right.rot = r; right.pos = hold.position - to * .07f; return;
            }
            float work = c.HoldProgress > 0 ? 1 : 0, reach = work > 0 ? .1f + Mathf.Sin(t * 12f) * .035f : c.SwingT < 1 ? Mathf.Sin(Mathf.Clamp01(c.SwingT) * Mathf.PI) * .17f : 0;
            if (reach > .015f || work > 0) { right.on = true; right.Set(work > 0 ? HandShape.Grip : HandShape.Open); right.pos = transform.TransformPoint(new Vector3(.16f, -.2f, .34f + reach) + bob + lag); right.rot = transform.rotation * Quaternion.Euler(-14, -10, -40); if (work > 0) { left.on = true; left.Set(HandShape.Cup); left.pos = transform.TransformPoint(new Vector3(-.15f, -.2f, .4f) + bob + lag); left.rot = transform.rotation * Quaternion.Euler(-14, 14, 70); } }
            else if (cold > .25f)
            {
                // Rubbing the hands together in front of the face.
                float rub = Mathf.Sin(t * 13f) * .022f; right.on = left.on = true; right.Set(HandShape.Flat); left.Set(HandShape.Flat);
                right.pos = transform.TransformPoint(new Vector3(.035f, -.21f, .33f + rub) + bob + lag); left.pos = transform.TransformPoint(new Vector3(-.03f, -.21f, .33f - rub) + bob + lag); right.rot = transform.rotation * Quaternion.Euler(-46, -14, -88); left.rot = transform.rotation * Quaternion.Euler(-46, 14, 88);
            }
        }

        void WorkHands(WorkStation w)
        {
            if (w.ShowL) { left.on = true; left.Set(w.ShapeL); left.pos = w.HandL.position; left.rot = w.HandL.rotation; }
            if (w.ShowR) { right.on = true; right.Set(w.ShapeR); right.pos = w.HandR.position; right.rot = w.HandR.rotation; }
        }

        void Put(HandView h, Vector3 local, Quaternion r, HandShape s) { h.on = true; h.Set(s); h.pos = root.TransformPoint(local); h.rot = root.rotation * r; }
    }
}
