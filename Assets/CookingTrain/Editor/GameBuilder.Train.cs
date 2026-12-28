using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CookingTrain.EditorTools
{
    public static partial class GameBuilder
    {
        const float FY = TrainLayout.FloorY, HW = TrainLayout.HalfW, RoomH = TrainLayout.CeilY - TrainLayout.FloorY;
        static Transform train, solids;

        static T Station<T>(string name, Vector3 pos, Vector3 colCenter, Vector3 colSize, bool trigger = false) where T : Interactable
        {
            var g = Obj(name, train, pos); Col(g, colCenter, colSize, trigger); var s = g.AddComponent<T>(); var u = Obj("UsePoint", g.transform, colCenter); s.usePoint = u.transform; return s;
        }
        static void Solid(Vector3 c, Vector3 s) => Col(solids.gameObject, c, s);

        /// <summary>Colliders matching MeshKit.Wall, so bullets and snow pass through the window openings.</summary>
        static void WallSolid(Vector3 o, Vector3 a, float height, float thick, params Rect[] holes)
        {
            float len = a.magnitude; var dir = a / len; var nrm = Vector3.Cross(Vector3.up, dir); var xs = new SortedSet<float> { 0, len }; foreach (var h in holes) { xs.Add(h.xMin); xs.Add(h.xMax); } var X = xs.ToArray();
            for (int i = 0; i < X.Length - 1; i++)
            {
                float mid = (X[i] + X[i + 1]) / 2, w = X[i + 1] - X[i]; var over = holes.Where(h => mid > h.xMin && mid < h.xMax).ToArray();
                void Part(float y0, float y1) { if (y1 - y0 < .01f) return; var c = o + dir * mid + nrm * (thick / 2) + Vector3.up * ((y0 + y1) / 2); Solid(c, new Vector3(Mathf.Abs(dir.x) * w + Mathf.Abs(nrm.x) * thick, y1 - y0, Mathf.Abs(dir.z) * w + Mathf.Abs(nrm.z) * thick)); }
                if (over.Length == 0) Part(0, height); else { Part(0, over[0].yMin); Part(over[0].yMax, height); }
            }
        }

        static void CarBody(MeshKit k, MeshKit glass, int car, string outside, string inside, string floor, float[] left, float[] right, bool frontDoor, bool rearDoor, Rect[] frontHoles = null, float winW = 1.1f, bool glazed = true)
        {
            float z0 = TrainLayout.CarZ0[car], z1 = TrainLayout.CarZ1[car], len = z1 - z0, zc = (z0 + z1) / 2; const float T = .1f; Material mo = M(outside), mi = M(inside);
            Rect Win(float along) => new(along - winW / 2, .95f, winW, .9f); var door = new Rect(1.15f, 0, 1.1f, 2.1f);
            void Side(Vector3 o, Vector3 a, Rect[] holes) { k.Wall(o, a, RoomH, T, mo, mi, holes); WallSolid(o, a, RoomH, T, holes); }
            Side(new Vector3(HW, FY, z0), new Vector3(0, 0, len), right.Select(z => Win(z - z0)).ToArray()); Side(new Vector3(-HW, FY, z1), new Vector3(0, 0, -len), left.Select(z => Win(z1 - z)).ToArray());
            Side(new Vector3(HW, FY, z1), new Vector3(-2 * HW, 0, 0), frontDoor ? new[] { door } : frontHoles ?? Array.Empty<Rect>()); Side(new Vector3(-HW, FY, z0), new Vector3(2 * HW, 0, 0), rearDoor ? new[] { door } : Array.Empty<Rect>());
            foreach (var x in new[] { -1, 1 }) foreach (var z in new[] { z0 - T / 2, z1 + T / 2 }) k.Box(new Vector3(x * (HW + T / 2), FY + RoomH / 2, z), new Vector3(T, RoomH, T), mo);
            k.Quad(new Vector3(-HW, FY, z0), new Vector3(2 * HW, 0, 0), new Vector3(0, 0, len), M(floor)); k.Quad(new Vector3(-HW, FY + RoomH, z1), new Vector3(2 * HW, 0, 0), new Vector3(0, 0, -len), mi);
            k.Box(new Vector3(0, FY - .2f, zc), new Vector3(3.6f, .4f, len + .2f), M("iron"), "LRFBD"); k.Box(new Vector3(0, .72f, zc), new Vector3(2.2f, .3f, len - 1), M("iron"));
            k.Box(new Vector3(0, FY + RoomH + .11f, zc), new Vector3(3.85f, .16f, len + .5f), mo); k.Box(new Vector3(0, FY + RoomH + .24f, zc), new Vector3(2.7f, .18f, len + .3f), mo);
            foreach (var x in new[] { -1, 1 }) { k.Box(new Vector3(x * (HW + T + .02f), FY + .82f, zc), new Vector3(.05f, .07f, len), M("brass")); for (float z = z0 + 1.2f; z < z1; z += 1.6f) k.Box(new Vector3(x * .95f, FY + RoomH - .04f, z), new Vector3(1.45f, .08f, .08f), mi); }
            foreach (var (zs, x) in left.Select(z => (z, -1f)).Concat(right.Select(z => (z, 1f))))
            {
                float cx = x * (HW + .05f), cy = FY + 1.4f; foreach (var y in new[] { -.45f, .45f, 0f }) k.Box(new Vector3(cx, cy + y, zs), new Vector3(y == 0 ? .04f : .15f, y == 0 ? .04f : .06f, winW + .06f), M("crate")); foreach (var zz in new[] { -winW / 2, winW / 2, 0 }) k.Box(new Vector3(cx, cy, zs + zz), new Vector3(zz == 0 ? .04f : .15f, .9f, zz == 0 ? .04f : .06f), M("crate"));
                if (glazed) glass.Quad(new Vector3(cx, cy - .45f, zs - winW / 2), new Vector3(0, 0, winW), new Vector3(0, .9f, 0), M("glass"), true);
            }
            Solid(new Vector3(0, FY - .3f, zc), new Vector3(3.6f, .6f, len + .2f)); Solid(new Vector3(0, FY + RoomH + .15f, zc), new Vector3(3.8f, .3f, len + .4f));
        }

        static readonly List<Transform> wheels = new(), rods = new(); static readonly List<float> radii = new();
        static void Wheel(float x, float z, float r, bool spokes)
        {
            var w = Model("Wheel", train, k => { k.Tube(new Vector3(-.06f, 0, 0), r, r, .12f, 14, M("iron_in"), new Vector3(0, 0, -90)); k.Tube(new Vector3(x > 0 ? -.1f : .02f, 0, 0), r + .05f, r + .05f, .07f, 14, M("steel_dark"), new Vector3(0, 0, -90)); if (spokes) { for (int i = 0; i < 6; i++) k.At(new Vector3(x > 0 ? .07f : -.07f, 0, 0), new Vector3(i * 30, 0, 0)).Box(Vector3.zero, new Vector3(.04f, r * 1.8f, .07f), M("red")); k.Home(); k.Tube(new Vector3(-.12f, 0, 0), .12f, .12f, .24f, 8, M("steel"), new Vector3(0, 0, -90)); } else k.Box(Vector3.zero, new Vector3(.16f, r * 1.2f, .08f), M("rust")); }, new Vector3(x, .16f + r, z));
            wheels.Add(w.transform); radii.Add(r);
        }

        static void DoorAt(float z, int car, bool outwardForward)
        {
            float o = outwardForward ? 1 : -1; var d = Obj("Door " + TrainLayout.CarNames[car] + (outwardForward ? " front" : " rear"), train, new Vector3(0, FY, z)); var door = d.AddComponent<Door>(); door.car = car;
            var block = Col(d, new Vector3(0, 1.05f, o * .06f), new Vector3(1.1f, 2.1f, .1f)); door.blocker = block; door.usePoint = Obj("UsePoint", d.transform, new Vector3(0, 1.1f, 0)).transform;
            var p = Obj("Panel", d.transform); Model("PanelMesh", p.transform, k => { foreach (var x in new[] { -.39f, .39f }) k.Box(new Vector3(x, 1.06f, 0), new Vector3(.38f, 2.12f, .05f), M("paint_green")); k.Box(new Vector3(0, .62f, 0), new Vector3(.42f, 1.24f, .05f), M("paint_green")); k.Box(new Vector3(0, 1.98f, 0), new Vector3(.42f, .3f, .05f), M("paint_green")); k.Box(new Vector3(-.44f, 1.05f, 0), new Vector3(.05f, .26f, .13f), M("brass")); k.Quad(new Vector3(-.2f, 1.22f, 0), new Vector3(.4f, 0, 0), new Vector3(0, .63f, 0), M("glass"), true); }, new Vector3(0, 0, o * .14f)); Col(p, new Vector3(0, 1.05f, o * .14f), new Vector3(1.16f, 2.1f, .06f), true); door.panel = p.transform;
            // Handle plates on both sides of the wall, so an open door can be closed from inside.
            foreach (var s in new[] { -1f, 1f }) { float hz = s > 0 ? (o > 0 ? .13f : .03f) : (o > 0 ? -.03f : -.13f); var h = Model("Handle", d.transform, k => { k.Box(Vector3.zero, new Vector3(.17f, .3f, .04f), M("red")); k.Box(new Vector3(0, 0, s * .04f), new Vector3(.05f, .2f, .05f), M("brass")); }, new Vector3(-.75f, 1.2f, hz)); Col(h, Vector3.zero, new Vector3(.3f, .45f, .16f), true); }
        }

        static void BreachAt(int car, Vector3 pos, float side)
        {
            var g = Obj("Breach " + TrainLayout.CarNames[car], train, pos, new Vector3(0, side > 0 ? -90 : 90, 0)); var b = g.AddComponent<Breach>(); b.car = car; Col(g, new Vector3(0, 0, .1f), new Vector3(.95f, .95f, .35f), true); b.usePoint = g.transform;
            b.hole = Model("Hole", g.transform, k => { k.Quad(new Vector3(.5f, -.5f, .015f), new Vector3(-1, 0, 0), new Vector3(0, 1, 0), M("hole"), true); k.Quad(new Vector3(-.5f, -.5f, -.12f), new Vector3(1, 0, 0), new Vector3(0, 1, 0), M("hole"), true); });
            b.patch = Model("Patch", g.transform, k => { foreach (var (y, a) in new[] { (-.26f, 7f), (0f, -5f), (.25f, 4f) }) k.At(new Vector3(0, y, .03f), new Vector3(0, 0, a)).Box(Vector3.zero, new Vector3(1.02f, .2f, .035f), M("crate")); k.At(new Vector3(0, 0, .055f), new Vector3(0, 0, 62)).Box(Vector3.zero, new Vector3(.9f, .1f, .03f), M("crate")); k.Home(); });
            b.snow = Particles("Blown snow", g.transform, new Vector3(0, 0, .1f), M("fx_alpha"), 45, .9f, .1f, new Vector3(-side * 3.4f, -1.6f, -1), new Vector3(-side * 1.4f, .3f, 1), new Color(.95f, .97f, 1f, .9f), 1f, .25f); var e = b.snow.emission; e.enabled = false; b.hole.SetActive(false); b.patch.SetActive(false);
        }

        static Cooker CookerAt(string name, CookerKind kind, Vector3 pos, Vector3 cc, Vector3 cs)
        {
            var c = Station<Cooker>(name, pos, cc, cs); c.kind = kind; var t = c.transform;
            if (kind == CookerKind.Pot)
            {
                Model("Pot", t, k => { k.Tube(Vector3.zero, .24f, .25f, .3f, 12, M("copper"), default, false); k.Tube(new Vector3(0, .012f, 0), .23f, .235f, .285f, 12, M("steel_dark"), default, false); k.Disc(new Vector3(0, .015f, 0), .24f, 12, M("steel_dark"), true); foreach (var x in new[] { -.27f, .27f }) k.Box(new Vector3(x, .22f, 0), new Vector3(.06f, .03f, .12f), M("brass")); });
                c.waterVisual = Model("Water", t, k => k.Disc(new Vector3(0, .12f, 0), .235f, 12, M("water"), true)); var fill = Obj("Fill", t, new Vector3(0, .02f, 0)); c.fillLevel = fill.transform;
                c.foodVisual = Model("Food", fill.transform, k => { k.Lump(new Vector3(-.07f, .04f, .03f), Vector3.one * .06f, M("potato_cut"), 1, .2f, 5, 3); k.Lump(new Vector3(.08f, .05f, .05f), Vector3.one * .06f, M("beet"), 2, .2f, 5, 3); k.Lump(new Vector3(.02f, .04f, -.09f), Vector3.one * .07f, M("cabbage"), 3, .2f, 5, 3); });
                c.doneVisual = Model("Soup", t, k => k.Disc(new Vector3(0, .24f, 0), .245f, 12, M("soup"), true)); c.burntVisual = Model("Burnt", t, k => k.Lump(new Vector3(0, .16f, 0), new Vector3(.235f, .06f, .235f), M("slop"), 4, .15f, 10, 3, true)); c.steam = Particles("Steam", t, new Vector3(0, .35f, 0), M("fx_alpha"), 9, 1.3f, .38f, new Vector3(-.12f, .3f, -.12f), new Vector3(.12f, .75f, .12f), new Color(.9f, .9f, .88f, .34f)); c.smoke = Particles("Smoke", t, new Vector3(0, .35f, 0), M("fx_alpha"), 16, 1.6f, .5f, new Vector3(-.15f, .4f, -.15f), new Vector3(.15f, .9f, .15f), new Color(.1f, .09f, .09f, .7f));
            }
            else if (kind == CookerKind.Pan)
            {
                Model("Pan", t, k => { k.Tube(Vector3.zero, .17f, .21f, .055f, 11, M("steel_dark"), default, false); k.Disc(new Vector3(0, .01f, 0), .18f, 11, M("steel_dark"), true); k.Box(new Vector3(-.33f, .05f, 0), new Vector3(.28f, .025f, .04f), M("steel_dark")); });
                void Slices(MeshKit k, string m) { for (int i = 0; i < 4; i++) k.At(new Vector3((i % 2) * .14f - .07f, .03f, i / 2 * .14f - .07f), new Vector3(0, i * 31, 0)).Box(Vector3.zero, new Vector3(.12f, .025f, .1f), M(m)); k.Home(); }
                c.foodVisual = Model("Food", t, k => Slices(k, "meat")); c.doneVisual = Model("Done", t, k => Slices(k, "bread")); c.burntVisual = Model("Burnt", t, k => Slices(k, "slop")); c.steam = Particles("Steam", t, new Vector3(0, .1f, 0), M("fx_alpha"), 9, .9f, .28f, new Vector3(-.1f, .3f, -.1f), new Vector3(.1f, .8f, .1f), new Color(.9f, .88f, .8f, .34f)); c.smoke = Particles("Smoke", t, new Vector3(0, .1f, 0), M("fx_alpha"), 16, 1.5f, .45f, new Vector3(-.15f, .4f, -.15f), new Vector3(.15f, .9f, .15f), new Color(.1f, .09f, .09f, .7f));
            }
            else
            {
                Model("Oven", t, k => { k.Box(new Vector3(0, .75f, 0), new Vector3(.68f, 1.5f, 1.1f), M("iron_in")); k.Box(new Vector3(.35f, .98f, 0), new Vector3(.03f, .46f, .76f), M("steel_dark")); k.Box(new Vector3(.385f, 1.12f, 0), new Vector3(.04f, .035f, .6f), M("brass")); k.Box(new Vector3(.35f, .38f, 0), new Vector3(.03f, .3f, .5f), M("steel_dark")); k.Box(new Vector3(.37f, .3f, 0), new Vector3(.01f, .05f, .4f), M("ember")); k.Tube(new Vector3(-.1f, 1.5f, 0), .09f, .09f, 1.2f, 8, M("iron_in")); });
                void Loaves(MeshKit k, string m) { for (int i = 0; i < 3; i++) k.Lump(new Vector3(.1f, 1.5f, -.3f + i * .3f), new Vector3(.12f, .1f, .13f), M(m), 40 + i, .05f, 8, 3, true); }
                c.foodVisual = Model("Food", t, k => Loaves(k, "flour")); c.doneVisual = Model("Done", t, k => Loaves(k, "bread")); c.burntVisual = Model("Burnt", t, k => Loaves(k, "slop")); c.steam = Particles("Steam", t, new Vector3(.36f, 1.2f, 0), M("fx_alpha"), 5, 1.2f, .3f, new Vector3(0, .3f, -.1f), new Vector3(.2f, .7f, .1f), new Color(.9f, .88f, .8f, .28f)); c.smoke = Particles("Smoke", t, new Vector3(.36f, 1.2f, 0), M("fx_alpha"), 16, 1.6f, .5f, new Vector3(0, .3f, -.15f), new Vector3(.3f, .9f, .15f), new Color(.1f, .09f, .09f, .7f));
            }
            foreach (var v in new[] { c.waterVisual, c.foodVisual, c.doneVisual, c.burntVisual }) if (v) v.SetActive(false); foreach (var ps in new[] { c.steam, c.smoke }) { var e = ps.emission; e.enabled = false; }
            return c;
        }

        static void Board(string name, Vector3 pos, bool knead)
        {
            var b = Station<PrepBoard>(name, pos, new Vector3(0, .12f, 0), new Vector3(.62f, .3f, .8f)); b.knead = knead;
            Model("Board", b.transform, k => { k.Box(new Vector3(0, .02f, 0), new Vector3(.46f, .04f, .66f), M(knead ? "flour" : "crate")); if (knead) k.Lump(new Vector3(.02f, .04f, -.14f), new Vector3(.12f, .06f, .12f), M("flour"), 3, .06f, 8, 3, true); });
            var tool = Obj("Tool", b.transform, new Vector3(-.02f, .055f, .2f)); Model("ToolMesh", tool.transform, k => { if (knead) { k.Tube(new Vector3(0, .035f, -.22f), .035f, .035f, .3f, 8, M("crate"), new Vector3(90, 0, 0)); foreach (var z in new[] { -.3f, .08f }) k.Tube(new Vector3(0, .035f, z), .015f, .015f, .08f, 6, M("leather"), new Vector3(90, 0, 0)); } else { k.Box(new Vector3(0, .03f, -.26f), new Vector3(.012f, .07f, .24f), M("steel")); k.Box(new Vector3(0, .045f, -.07f), new Vector3(.025f, .035f, .14f), M("leather")); } }); b.tool = tool.transform;
        }

        static void BuildTrain(Transform game)
        {
            train = Obj("Train", game).transform; solids = Obj("Colliders", train).transform; wheels.Clear(); rods.Clear(); radii.Clear(); var glass = new MeshKit();
            BuildEngine(glass); BuildKitchen(glass); BuildSleeper(glass); BuildGaps();
            var g = Obj("Glass", train); var mesh = glass.Build("Train_Glass", out var ms); string p = Meshes + "Train_Glass.asset"; var old = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(p); if (old) { UnityEditor.EditorUtility.CopySerialized(mesh, old); mesh = old; } else UnityEditor.AssetDatabase.CreateAsset(mesh, p); g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterials = ms;
            foreach (var z in new[] { -15.4f, -8.6f, -3.4f, 3.4f, 8.4f, 10.4f }) foreach (var x in new[] { -.72f, .72f }) { Wheel(x, z - .5f, .42f, false); Wheel(x, z + .5f, .42f, false); }
            foreach (var x in new[] { -.8f, .8f }) { foreach (var z in new[] { 13f, 14.75f, 16.5f }) Wheel(x, z, .75f, true); Wheel(x, 18.2f, .4f, false); rods.Add(Model("Rod", train, k => { k.Box(Vector3.zero, new Vector3(.06f, .13f, 3.7f), M("steel")); foreach (var z in new[] { -1.75f, 0, 1.75f }) k.Tube(new Vector3(-.05f, 0, z), .11f, .11f, .1f, 8, M("steel"), new Vector3(0, 0, -90)); }, new Vector3(x * 1.23f, .91f, 14.75f)).transform); }
            var fx = train.gameObject.AddComponent<TrainFx>(); fx.wheels = wheels.ToArray(); fx.radii = radii.ToArray(); fx.rods = rods.ToArray(); fx.chimney = Particles("Chimney smoke", train, new Vector3(0, 4.5f, 18.9f), M("fx_smoke_out"), 26, 3.4f, 2.6f, new Vector3(-.4f, 1.6f, -11), new Vector3(.4f, 3f, -9), new Color(.17f, .16f, .17f, .72f), 2.4f, .22f, true, true, 260);
        }

        static void BuildEngine(MeshKit glass)
        {
            const int C = TrainLayout.Engine; int layer = 0; _ = layer;
            Model("Engine body", train, k =>
            {
                CarBody(k, glass, C, "iron", "iron_in", "steel_dark", new[] { 10.6f }, new[] { 10.6f }, false, true, new[] { new Rect(.15f, 1.35f, .6f, .75f), new Rect(2.65f, 1.35f, .6f, .75f) }, 1.3f, false);
                // Boiler, smokebox and front end
                k.Tube(new Vector3(0, 2.5f, 12.1f), 1.06f, 1.02f, 6.5f, 14, M("iron"), new Vector3(90, 0, 0)); for (int i = 0; i < 4; i++) k.Tube(new Vector3(0, 2.5f, 12.8f + i * 1.7f), 1.09f, 1.09f, .1f, 14, M("brass"), new Vector3(90, 0, 0)); k.Tube(new Vector3(0, 2.5f, 18.6f), 1.13f, 1.13f, 1.1f, 14, M("iron"), new Vector3(90, 0, 0)); k.Tube(new Vector3(0, 2.5f, 19.7f), .82f, .7f, .1f, 12, M("steel_dark"), new Vector3(90, 0, 0)); k.Box(new Vector3(0, 2.5f, 19.84f), new Vector3(.62f, .06f, .06f), M("steel"));
                k.Tube(new Vector3(0, 3.5f, 18.9f), .26f, .26f, .75f, 10, M("iron")); k.Tube(new Vector3(0, 4.2f, 18.9f), .34f, .38f, .22f, 10, M("iron")); k.Lump(new Vector3(0, 3.45f, 15.4f), new Vector3(.45f, .6f, .5f), M("brass"), 1, 0, 10, 4, true); k.Lump(new Vector3(0, 3.45f, 13.6f), new Vector3(.38f, .45f, .42f), M("iron"), 1, 0, 10, 4, true); k.Tube(new Vector3(.45f, 3.4f, 14.4f), .06f, .06f, .5f, 6, M("brass"));
                foreach (var x in new[] { -1f, 1f }) { k.Box(new Vector3(x * 1.4f, 1.5f, 16f), new Vector3(.75f, .09f, 8f), M("iron")); k.Tube(new Vector3(x * 1.18f, 2.95f, 12.1f), .035f, .035f, 7f, 5, M("brass"), new Vector3(90, 0, 0)); k.Box(new Vector3(x * 1.2f, .95f, 18.4f), new Vector3(.7f, .75f, 1.3f), M("iron")); k.Box(new Vector3(x * 1.5f, 2.3f, 19.2f), new Vector3(.06f, 1.7f, 1.5f), M("iron")); }
                k.Box(new Vector3(0, .85f, 16f), new Vector3(1.1f, .5f, 8f), M("iron")); k.Box(new Vector3(0, 1f, 20.05f), new Vector3(3f, .5f, .25f), M("red")); k.At(new Vector3(-.75f, .62f, 20.6f), new Vector3(0, -38, 0)).Box(Vector3.zero, new Vector3(2f, .95f, .09f), M("rust")); k.At(new Vector3(.75f, .62f, 20.6f), new Vector3(0, 38, 0)).Box(Vector3.zero, new Vector3(2f, .95f, .09f), M("rust")); k.Home();
                k.Tube(new Vector3(0, 3.62f, 19.4f), .24f, .27f, .3f, 10, M("brass"), new Vector3(90, 0, 0)); k.Tube(new Vector3(0, 3.62f, 19.69f), .22f, .22f, .03f, 10, M("lamp"), new Vector3(90, 0, 0));
                // Cab interior: backhead, pipes, bunker walls
                k.Box(new Vector3(0, FY + 1.05f, 11.72f), new Vector3(1.7f, 2.1f, .56f), M("iron_in")); foreach (var x in new[] { -.95f, -.72f, .72f, .95f }) k.Tube(new Vector3(x, FY + .2f, 11.55f), .035f, .035f, 2.4f, 6, M("copper")); k.Tube(new Vector3(-1.1f, FY + 2.35f, 11.5f), .04f, .04f, 2.2f, 6, M("copper"), new Vector3(0, 0, -90));
                k.Box(new Vector3(-.78f, FY + .36f, 8.6f), new Vector3(.08f, .72f, 2.4f), M("rust")); k.Box(new Vector3(-1.25f, FY + .5f, 9.8f), new Vector3(1f, 1f, .08f), M("rust")); k.Box(new Vector3(-1.25f, FY + .5f, 7.4f), new Vector3(1f, 1f, .08f), M("rust"));
                k.Box(new Vector3(1.4f, FY + .42f, 8.7f), new Vector3(.5f, .08f, 1.3f), M("leather")); k.Box(new Vector3(1.45f, FY + .2f, 8.7f), new Vector3(.4f, .4f, 1.2f), M("crate")); k.At(new Vector3(.95f, FY, 7.6f), new Vector3(0, 0, -9)).Tube(Vector3.zero, .02f, .02f, 1.1f, 6, M("crate")); k.At(new Vector3(.95f, FY + .05f, 7.6f), new Vector3(0, 0, -9)).Box(new Vector3(0, .1f, 0), new Vector3(.26f, .3f, .04f), M("steel")); k.Home();
            });
            Solid(new Vector3(0, 2.2f, 16.2f), new Vector3(2.9f, 2.9f, 8.2f)); Solid(new Vector3(0, FY + 1.1f, 11.72f), new Vector3(1.75f, 2.2f, .56f)); Solid(new Vector3(1.42f, FY + .24f, 8.7f), new Vector3(.52f, .5f, 1.3f)); Solid(new Vector3(0, .5f, 20.6f), new Vector3(2.8f, 1f, 1f));
            var f = Station<Firebox>("Firebox", new Vector3(0, FY + .72f, 11.44f), new Vector3(0, .05f, -.06f), new Vector3(.95f, .85f, .3f)); f.embers = Model("Embers", f.transform, k => k.Box(new Vector3(0, 0, .02f), new Vector3(.56f, .4f, .04f), M("ember"))).GetComponent<Renderer>(); Model("Frame", f.transform, k => { foreach (var y in new[] { -.25f, .25f }) k.Box(new Vector3(0, y, -.02f), new Vector3(.74f, .1f, .1f), M("steel_dark")); foreach (var x in new[] { -.33f, .33f }) k.Box(new Vector3(x, 0, -.02f), new Vector3(.1f, .5f, .1f), M("steel_dark")); });
            var hinge = Obj("Hinge", f.transform, new Vector3(-.32f, 0, -.09f)); Model("FireDoor", hinge.transform, k => { k.Box(new Vector3(.32f, 0, 0), new Vector3(.62f, .46f, .05f), M("rust")); k.Box(new Vector3(.54f, 0, -.05f), new Vector3(.04f, .2f, .05f), M("brass")); }); f.door = hinge.transform;
            f.glow = Lamp(f.transform, new Vector3(0, .15f, -.55f), new Color(1f, .45f, .14f), 2.4f, 5f, C, .25f); f.flames = Particles("Flames", f.transform, new Vector3(0, -.12f, -.02f), M("fx_add"), 14, .5f, .22f, new Vector3(-.05f, .3f, -.25f), new Vector3(.05f, .9f, 0), new Color(1f, .5f, .15f, .8f), .3f, .16f); f.gameObject.AddComponent<HeatSource>().power = 5;
            var dials = new[] { (Gauge.Shows.Fire, -.52f), (Gauge.Shows.Pressure, 0f), (Gauge.Shows.Speed, .52f) };
            foreach (var (what, x) in dials) { var d = Obj("Gauge " + what, train, new Vector3(x, FY + 1.72f + (x == 0 ? .1f : 0), 11.42f)); float r = x == 0 ? .23f : .17f; Model("Dial", d.transform, k => { k.Quad(new Vector3(-r, -r, 0), new Vector3(2 * r, 0, 0), new Vector3(0, 2 * r, 0), M("dial"), true); }); var n = Obj("Needle", d.transform, new Vector3(0, 0, -.012f)); Model("NeedleMesh", n.transform, k => k.Box(new Vector3(0, r * .33f, 0), new Vector3(.018f, r * .85f, .008f), M(x == 0 ? "red" : "needle"))); var ga2 = d.AddComponent<Gauge>(); ga2.shows = what; ga2.needle = n.transform; }
            var b = Station<CoalBunker>("Coal bunker", new Vector3(-1.25f, FY, 8.6f), new Vector3(0, .45f, 0), new Vector3(1f, .9f, 2.5f)); var heap = Obj("Heap", b.transform, new Vector3(0, .05f, 0)); Model("HeapMesh", heap.transform, k => { k.Lump(Vector3.zero, new Vector3(.44f, .98f, 1.15f), M("coal"), 9, .1f, 12, 5, true); }); b.heap = heap.transform;
            var v = Station<VentValve>("Vent valve", new Vector3(-1.2f, FY + 1.25f, 11.75f), new Vector3(0, 0, -.12f), new Vector3(.55f, .55f, .4f)); var wheel = Obj("Wheel", v.transform, new Vector3(0, 0, -.15f)); Model("WheelMesh", wheel.transform, k => { for (int i = 0; i < 8; i++) k.At(new Vector3(Mathf.Cos(i * Mathf.PI / 4) * .17f, Mathf.Sin(i * Mathf.PI / 4) * .17f, 0), new Vector3(0, 0, i * 45)).Box(Vector3.zero, new Vector3(.04f, .15f, .04f), M("red")); k.Home(); k.Box(Vector3.zero, new Vector3(.32f, .03f, .03f), M("red")); k.Box(Vector3.zero, new Vector3(.03f, .32f, .03f), M("red")); }); Model("Stem", v.transform, k => k.Tube(new Vector3(0, 0, -.16f), .03f, .03f, .4f, 6, M("brass"), new Vector3(90, 0, 0))); v.wheel = wheel.transform;
            var l = Station<DepartLever>("Departure lever", new Vector3(1.2f, FY + .75f, 11.6f), new Vector3(0, .35f, 0), new Vector3(.45f, 1f, .5f)); var hd = Obj("Handle", l.transform); Model("HandleMesh", hd.transform, k => { k.Box(new Vector3(0, .33f, 0), new Vector3(.05f, .66f, .06f), M("brass")); k.Tube(new Vector3(0, .62f, 0), .045f, .045f, .18f, 8, M("red")); }); Model("Base", l.transform, k => { k.Box(new Vector3(0, -.35f, 0), new Vector3(.3f, .8f, .34f), M("iron_in")); k.Box(new Vector3(0, .06f, 0), new Vector3(.34f, .04f, .38f), M("brass")); }); l.handle = hd.transform; Solid(new Vector3(1.2f, FY + .38f, 11.6f), new Vector3(.3f, .8f, .34f));
            Station<WhistleCord>("Whistle cord", new Vector3(.98f, FY + 1.95f, 10.95f), Vector3.zero, new Vector3(.22f, .7f, .22f), true); Model("Cord", train, k => { k.Tube(new Vector3(.98f, FY + 1.75f, 10.95f), .009f, .009f, .95f, 4, M("burlap")); k.Tube(new Vector3(.98f, FY + 1.68f, 10.95f), .03f, .03f, .1f, 6, M("red")); });
            Model("Cab lamp", train, k => { k.Tube(new Vector3(0, FY + 2.52f, 9.2f), .1f, .05f, .14f, 8, M("brass")); k.Lump(new Vector3(0, FY + 2.5f, 9.2f), Vector3.one * .06f, M("lamp"), 1, 0, 6, 4); }); Lamp(train, new Vector3(0, FY + 2.3f, 9.2f), new Color(1f, .68f, .36f), 1.15f, 5f, C);
            Lamp(train, new Vector3(0, 3.3f, 21.6f), new Color(1f, .85f, .6f), 2.4f, 26f, -1, .04f); DoorAt(7f, C, false); BreachAt(C, new Vector3(-HW, FY + 1.75f, 8.4f), -1); BreachAt(C, new Vector3(HW, FY + 1.5f, 8.4f), 1);
        }

        static void BuildKitchen(MeshKit glass)
        {
            const int C = TrainLayout.Kitchen; const float top = .9f;
            Model("Kitchen body", train, k =>
            {
                CarBody(k, glass, C, "paint_green", "paint_cream", "lino", new[] { 3.2f, -1f, -3.1f }, new[] { 3f, 1f, -3.2f }, true, true);
                void Counter(float x, float z0, float z1) { float zc = (z0 + z1) / 2, L = z1 - z0; k.Box(new Vector3(x * 1.38f, FY + top - .03f, zc), new Vector3(.68f, .06f, L), M("steel")); k.Box(new Vector3(x * 1.41f, FY + top / 2 - .03f, zc), new Vector3(.58f, top - .06f, L), M("wall_wood")); for (float z = z0 + .35f; z < z1; z += .7f) k.Box(new Vector3(x * 1.11f, FY + .55f, z), new Vector3(.03f, .05f, .16f), M("brass")); Solid(new Vector3(x * 1.38f, FY + top / 2, zc), new Vector3(.68f, top, L)); }
                void Range(float x, float z0, float z1) { float zc = (z0 + z1) / 2, L = z1 - z0; k.Box(new Vector3(x * 1.38f, FY + top / 2, zc), new Vector3(.68f, top, L), M("iron_in")); for (float z = z0 + .5f; z < z1; z += 1f) { k.Box(new Vector3(x * 1.035f, FY + .48f, z), new Vector3(.03f, .34f, .5f), M("steel_dark")); k.Box(new Vector3(x * 1.02f, FY + .36f, z), new Vector3(.02f, .05f, .36f), M("ember")); k.Box(new Vector3(x * 1.01f, FY + .58f, z), new Vector3(.03f, .03f, .3f), M("brass")); } Solid(new Vector3(x * 1.38f, FY + top / 2, zc), new Vector3(.68f, top, L)); }
                Range(-1, 2f, 4.4f); Counter(-1, -4.4f, .65f); Range(1, 2.4f, 4.4f); Counter(1, -.55f, 2.35f); Counter(1, -4.4f, -2f);
                // Clutter: hanging pans, shelf of jars, sacks
                foreach (var x in new[] { -1f, 1f }) { k.Box(new Vector3(x * 1.5f, FY + 2.18f, -1.6f), new Vector3(.32f, .04f, 4.6f), M("crate")); for (int i = 0; i < 11; i++) if ((i * 7 + (x > 0 ? 3 : 0)) % 4 != 0) k.Tube(new Vector3(x * 1.5f, FY + 2.2f, -3.7f + i * .4f), .07f, .065f, .17f, 7, M(i % 3 == 0 ? "tin" : i % 3 == 1 ? "copper" : "steel")); }
                k.Tube(new Vector3(-1.05f, FY + 2.35f, 2.2f), .015f, .015f, 2.2f, 5, M("steel"), new Vector3(90, 0, 0)); for (int i = 0; i < 4; i++) { float z = 2.4f + i * .5f; k.Box(new Vector3(-1.05f, FY + 2.2f, z), new Vector3(.015f, .3f, .02f), M("steel")); k.Tube(new Vector3(-1.07f, FY + 1.98f, z), .1f, .1f, .03f, 8, M(i % 2 == 0 ? "copper" : "steel_dark"), new Vector3(0, 0, 90)); }
                k.Box(new Vector3(-.98f, FY + 1.6f, -4.975f), new Vector3(.6f, .8f, .02f), M("poster_bowl"), "F", true); k.Box(new Vector3(-1.05f, FY + 1.62f, 4.975f), new Vector3(.6f, .8f, .02f), M("poster_coal"), "B", true);
                foreach (var z in new[] { 2.5f, -2.5f }) { k.Tube(new Vector3(0, FY + 2.45f, z), .012f, .012f, .25f, 4, M("steel")); k.Tube(new Vector3(0, FY + 2.32f, z), .19f, .06f, .14f, 9, M("iron_in"), default, false); k.Lump(new Vector3(0, FY + 2.33f, z), Vector3.one * .06f, M("lamp"), 1, 0, 6, 4); }
            });
            foreach (var z in new[] { 2.5f, -2.5f }) Lamp(train, new Vector3(0, FY + 2.15f, z), new Color(1f, .74f, .42f), 1.7f, 5.6f, C); Lamp(train, new Vector3(-.75f, FY + .5f, 3.2f), new Color(1f, .4f, .12f), .9f, 2.4f, C, .25f);
            var vec = new Vector3(0, .17f, 0); var size = new Vector3(.6f, .4f, .62f); CookerAt("Soup pot 1", CookerKind.Pot, new Vector3(-1.36f, FY + top, 3.75f), vec, size); CookerAt("Soup pot 2", CookerKind.Pot, new Vector3(-1.36f, FY + top, 2.7f), vec, size); CookerAt("Bread oven", CookerKind.Oven, new Vector3(-1.36f, FY, 1.33f), new Vector3(0, .8f, 0), new Vector3(.7f, 1.6f, 1.15f)); CookerAt("Frying pan 1", CookerKind.Pan, new Vector3(1.36f, FY + top, 3.85f), new Vector3(0, .1f, 0), new Vector3(.6f, .3f, .6f)); CookerAt("Frying pan 2", CookerKind.Pan, new Vector3(1.36f, FY + top, 2.95f), new Vector3(0, .1f, 0), new Vector3(.6f, .3f, .6f));
            Board("Kneading board", new Vector3(-1.36f, FY + top, .1f), true); Board("Cutting board 1", new Vector3(-1.36f, FY + top, -1.05f), false); Board("Cutting board 2", new Vector3(1.36f, FY + top, 1.7f), false); Board("Cutting board 3", new Vector3(-1.36f, FY + top, -2.4f), false);
            var h = Station<HotBox>("Hot box", new Vector3(1.36f, FY, -1.27f), new Vector3(0, .8f, 0), new Vector3(.7f, 1.6f, 1.35f)); Model("Cabinet", h.transform, k => { k.Box(new Vector3(.3f, .78f, 0), new Vector3(.08f, 1.56f, 1.3f), M("steel")); foreach (var z in new[] { -.63f, .63f }) k.Box(new Vector3(0, .78f, z), new Vector3(.68f, 1.56f, .05f), M("steel")); foreach (var y in new[] { .05f, .55f, 1.05f, 1.54f }) k.Box(new Vector3(0, y, 0), new Vector3(.68f, .05f, 1.3f), M("steel_dark")); k.Box(new Vector3(-.33f, 1.6f, 0), new Vector3(.03f, .09f, 1.3f), M("red")); k.Tube(new Vector3(.1f, 1.56f, .4f), .05f, .05f, 1.1f, 6, M("copper")); });
            h.fillVisuals = Enumerable.Range(0, 12).Select(i => { var m = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(ga.itemModels[(int)ItemId.Meal], h.transform); m.transform.localPosition = new Vector3(-.12f, .08f + i / 4 * .5f, -.42f + i % 4 * .28f); m.SetActive(false); return m; }).ToArray(); var hs = Obj("Stove heat", train, new Vector3(-1f, FY + .7f, 3f)).AddComponent<HeatSource>(); hs.radius = 2.2f; hs.power = 2.5f;
            DoorAt(5f, C, true); DoorAt(-5f, C, false); BreachAt(C, new Vector3(-HW, FY + 1.5f, -2.05f), -1); BreachAt(C, new Vector3(HW, FY + 1.5f, 2f), 1); BreachAt(C, new Vector3(HW, FY + 1.55f, -2.3f), 1);
        }

        static void BuildSleeper(MeshKit glass)
        {
            const int C = TrainLayout.Sleeper;
            Model("Sleeper body", train, k =>
            {
                CarBody(k, glass, C, "paint_green", "wall_wood", "floor", new[] { -8.6f, -10.5f }, new[] { -8.6f, -15.7f }, true, true);
                foreach (var x in new[] { -1f, 1f })
                {
                    foreach (var z in new[] { -12.55f, -14.65f }) foreach (var xx in new[] { .98f, 1.64f }) k.Box(new Vector3(x * xx, FY + 1.05f, z), new Vector3(.07f, 2.1f, .07f), M("crate"));
                    foreach (var y in new[] { .38f, 1.42f }) { k.Box(new Vector3(x * 1.31f, FY + y, -13.6f), new Vector3(.72f, .08f, 2.1f), M("crate")); k.Box(new Vector3(x * 1.31f, FY + y + .1f, -13.6f), new Vector3(.66f, .14f, 2f), M("blanket")); k.Box(new Vector3(x * 1.31f, FY + y + .2f, -14.35f), new Vector3(.5f, .1f, .34f), M("cloth")); k.Box(new Vector3(x * .96f, FY + y + .16f, -13.5f), new Vector3(.03f, .12f, 1.2f), M("crate")); Solid(new Vector3(x * 1.31f, FY + y + .06f, -13.6f), new Vector3(.72f, .22f, 2.1f)); }
                    k.Box(new Vector3(x * 1.5f, FY + 2.12f, -9.2f), new Vector3(.36f, .04f, 3.3f), M("crate")); for (int i = 0; i < 8; i++) if ((i * 5 + (x > 0 ? 1 : 0)) % 3 != 0) k.Tube(new Vector3(x * 1.5f, FY + 2.14f, -10.6f + i * .4f), .07f, .07f, .16f, 7, M(i % 2 == 0 ? "tin" : "steel"));
                }
                // Ladder up to the gun, pot-bellied stove, rug
                foreach (var z in new[] { -12.05f, -11.65f }) k.Box(new Vector3(-1.5f, FY + 1.35f, z), new Vector3(.05f, 2.7f, .05f), M("steel_dark")); for (int i = 0; i < 8; i++) k.Box(new Vector3(-1.5f, FY + .3f + i * .32f, -11.85f), new Vector3(.04f, .04f, .4f), M("steel")); k.Box(new Vector3(-1.2f, FY + 2.68f, -11.85f), new Vector3(.8f, .05f, .8f), M("steel_dark"));
                k.Tube(new Vector3(1.32f, FY + .1f, -11.95f), .2f, .24f, .35f, 9, M("iron_in")); k.Tube(new Vector3(1.32f, FY + .45f, -11.95f), .24f, .15f, .3f, 9, M("iron_in")); k.Tube(new Vector3(1.32f, FY + .75f, -11.95f), .07f, .07f, 2f, 7, M("iron_in")); k.Box(new Vector3(1.09f, FY + .3f, -11.95f), new Vector3(.03f, .12f, .16f), M("ember"));
                k.Box(new Vector3(0, FY + .008f, -13.6f), new Vector3(1.2f, .012f, 2.4f), M("blanket"), "U"); k.Box(new Vector3(-1.685f, FY + 1.5f, -15.9f), new Vector3(.03f, 1.5f, 1.7f), M("crate")); k.Box(new Vector3(1.35f, FY + .35f, -10.55f), new Vector3(.5f, .7f, .6f), M("crate")); k.Box(new Vector3(1.0f, FY + 1.6f, -16.975f), new Vector3(.6f, .8f, .02f), M("poster_coal"), "F", true);
                foreach (var z in new[] { -9.2f, -14.8f }) { k.Tube(new Vector3(0, FY + 2.45f, z), .012f, .012f, .25f, 4, M("steel")); k.Tube(new Vector3(0, FY + 2.3f, z), .1f, .07f, .16f, 8, M("brass")); k.Lump(new Vector3(0, FY + 2.28f, z), Vector3.one * .06f, M("lamp"), 1, 0, 6, 4); }
            });
            Solid(new Vector3(1.32f, FY + .5f, -11.95f), new Vector3(.5f, 1f, .5f)); Lamp(train, new Vector3(0, FY + 2.1f, -9.2f), new Color(1f, .74f, .42f), 1.5f, 5f, C); Lamp(train, new Vector3(0, FY + 2.05f, -14.8f), new Color(1f, .62f, .32f), 1.15f, 4.6f, C, .2f); Lamp(train, new Vector3(.95f, FY + .4f, -11.95f), new Color(1f, .4f, .12f), 1.2f, 2.8f, C, .3f); var hs = Obj("Heater", train, new Vector3(1.2f, FY + .5f, -11.95f)).AddComponent<HeatSource>(); hs.radius = 2.2f; hs.power = 3f;
            var spots = new[] { (ItemId.Potato, -1f, -8f), (ItemId.Cabbage, -1f, -9.2f), (ItemId.Beet, -1f, -10.4f), (ItemId.Meat, 1f, -8f), (ItemId.Flour, 1f, -9.2f) };
            foreach (var (item, x, z) in spots)
            {
                var d = Station<Dispenser>("Crate " + item, new Vector3(x * 1.32f, FY, z), new Vector3(0, .42f, 0), new Vector3(.76f, .84f, 1f)); d.item = item; Model("Crate", d.transform, k => { k.Box(new Vector3(0, .05f, 0), new Vector3(.72f, .06f, .96f), M("crate")); foreach (var y in new[] { .16f, .36f, .56f }) { foreach (var s in new[] { -1f, 1f }) { k.Box(new Vector3(s * .35f, y, 0), new Vector3(.03f, .16f, .98f), M("crate")); k.Box(new Vector3(0, y, s * .47f), new Vector3(.72f, .16f, .03f), M("crate")); } } k.Box(new Vector3(0, .4f, 0), new Vector3(.66f, .02f, .9f), M("burlap")); });
                d.fillVisuals = Enumerable.Range(0, 8).Select(i => { var m = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(ga.itemModels[(int)item], d.transform); m.transform.localPosition = new Vector3(-.17f + i % 2 * .32f, .42f + (i >= 6 ? .12f : 0), -.33f + (i / 2 % 3) * .31f + (i >= 6 ? .15f : 0)); m.transform.localRotation = Quaternion.Euler(0, i * 61, item == ItemId.Meat ? 0 : i * 13); return m; }).ToArray();
            }
            int n = 0; foreach (var x in new[] { -1f, 1f }) foreach (var y in new[] { .38f, 1.42f }) { var b = Station<Bunk>("Bunk " + n, new Vector3(x * 1.31f, FY + y, -13.6f), new Vector3(0, .35f, 0), new Vector3(.74f, .6f, 2f), true); b.Index = n++; b.lie = Obj("Lie", b.transform, new Vector3(0, .1f, 0)).transform; b.stand = Obj("Stand", train, new Vector3(x * .3f, FY + .05f, -13.2f - n * .25f)).transform; }
            void Rack(WeaponId w, Vector3 p, Vector3 e, Vector3 cc, Vector3 cs) { var r = Station<WeaponRack>("Rack " + w, p, cc, cs, true); r.weapon = w; r.visual = Model("Weapon", r.transform, k => WeaponMesh(k, w), default, e); }
            Rack(WeaponId.Rifle, new Vector3(-1.6f, FY + 1.85f, -16.2f), new Vector3(0, 0, 90), new Vector3(.05f, 0, .25f), new Vector3(.25f, .34f, 1.5f)); Rack(WeaponId.Smg, new Vector3(-1.6f, FY + 1.4f, -16f), new Vector3(0, 0, 90), new Vector3(.05f, 0, .1f), new Vector3(.25f, .34f, 1.2f)); Rack(WeaponId.Faust, new Vector3(-1.6f, FY + .95f, -16.1f), new Vector3(0, 0, 90), new Vector3(.05f, 0, .15f), new Vector3(.25f, .34f, 1.4f));
            var am = Station<AmmoChest>("Ammunition", new Vector3(-1.38f, FY, -15.9f), new Vector3(0, .25f, 0), new Vector3(.55f, .5f, 1f)); Model("Chest", am.transform, k => { k.Box(new Vector3(0, .23f, 0), new Vector3(.5f, .46f, .95f), M("armor")); k.Box(new Vector3(0, .47f, 0), new Vector3(.53f, .05f, .98f), M("steel_dark")); k.Box(new Vector3(.26f, .3f, 0), new Vector3(.02f, .12f, .3f), M("brass")); });
            var lad = Station<GunLadder>("Roof ladder", new Vector3(-1.45f, FY, -11.85f), new Vector3(0, 1.3f, 0), new Vector3(.35f, 2.6f, .6f)); lad.stand = Obj("Stand", train, new Vector3(-.5f, FY + .05f, -11.85f)).transform;
            Station<RadioSet>("Radio", new Vector3(1.38f, FY + .7f, -10.55f), new Vector3(0, .17f, 0), new Vector3(.5f, .4f, .6f)); Model("Radio set", train, k => { k.Box(Vector3.zero, new Vector3(.34f, .32f, .5f), M("floor")); k.Box(new Vector3(-.172f, .05f, .08f), new Vector3(.01f, .1f, .24f), M("lamp")); foreach (var z in new[] { -.14f, .02f, .16f }) k.Tube(new Vector3(-.17f, -.08f, z), .025f, .025f, .03f, 6, M("brass"), new Vector3(0, 0, 90)); }, new Vector3(1.4f, FY + .87f, -10.55f));
            // Roof gun in a ring of sandbags
            Model("Gun nest", train, k => { for (int i = 0; i < 11; i++) { float a = i / 11f * Mathf.PI * 2; for (int j = 0; j < 2; j++) k.At(new Vector3(Mathf.Cos(a + j * .28f) * 1.12f, 4.42f + j * .2f, -12 + Mathf.Sin(a + j * .28f) * 1.12f), new Vector3(0, -a * Mathf.Rad2Deg, 0)).Lump(Vector3.zero, new Vector3(.2f, .13f, .34f), M("burlap_out"), i + j * 20, .07f, 7, 4); } k.Home(); });
            var gun = Obj("Roof gun", train, new Vector3(0, 4.62f, -12f)); var yaw = Obj("Yaw", gun.transform); var pit = Obj("Pitch", yaw.transform); Model("Guns", pit.transform, k => { foreach (var x in new[] { -.13f, .13f }) { k.Box(new Vector3(x, 0, .5f), new Vector3(.09f, .12f, .6f), M("steel_dark")); k.Tube(new Vector3(x, .01f, .8f), .042f, .042f, .55f, 8, M("iron_in"), new Vector3(90, 0, 0)); k.Tube(new Vector3(x, .01f, 1.35f), .02f, .02f, .22f, 6, M("steel"), new Vector3(90, 0, 0)); k.Box(new Vector3(x * 2.1f, -.03f, .5f), new Vector3(.14f, .18f, .26f), M("armor")); } k.Box(new Vector3(0, .12f, 1.2f), new Vector3(.008f, .1f, .008f), M("brass")); for (int i = 0; i < 12; i++) k.At(new Vector3(Mathf.Cos(i * Mathf.PI / 6) * .075f, .245f + Mathf.Sin(i * Mathf.PI / 6) * .075f, 1.2f), new Vector3(0, 0, i * 30)).Box(Vector3.zero, new Vector3(.005f, .042f, .005f), M("brass")); k.Home(); }, new Vector3(0, .04f, 0)); var mg = gun.AddComponent<MountedGun>(); mg.yawPivot = yaw.transform; mg.pitchPivot = pit.transform; mg.muzzle = Obj("Muzzle", pit.transform, new Vector3(0, .05f, 1.65f)).transform;
            DoorAt(-7f, C, true); DoorAt(-17f, C, false); BreachAt(C, new Vector3(-HW, FY + 1.5f, -9.55f), -1); BreachAt(C, new Vector3(HW, FY + 1.5f, -9.75f), 1); BreachAt(C, new Vector3(HW, FY + 1.45f, -11.3f), 1);
        }

        static void BuildGaps()
        {
            Model("Platforms", train, k =>
            {
                foreach (var z in new[] { TrainLayout.GapA, TrainLayout.GapB, TrainLayout.GapRear })
                {
                    k.Box(new Vector3(0, FY - .06f, z), new Vector3(3.7f, .12f, 1.82f), M("grate")); k.Box(new Vector3(0, FY - .3f, z), new Vector3(.4f, .3f, 2f), M("rust"));
                    foreach (var x in new[] { -1.78f, 1.78f }) { foreach (var s in new[] { -1f, 1f }) { foreach (var y in new[] { .5f, 1f }) k.Box(new Vector3(x, FY + y, z + s * .69f), new Vector3(.05f, .05f, .42f), M("rust")); foreach (var zz in new[] { .5f, .88f }) k.Box(new Vector3(x, FY + .5f, z + s * zz), new Vector3(.05f, 1f, .05f), M("rust")); } for (int i = 0; i < 3; i++) k.Box(new Vector3(x + Mathf.Sign(x) * .1f, .3f + i * .32f, z), new Vector3(.24f, .05f, .8f), M("steel_dark")); }
                }
                foreach (var y in new[] { .5f, 1f }) k.Box(new Vector3(0, FY + y, -18.9f), new Vector3(3.6f, .05f, .05f), M("rust")); for (int i = 0; i < 7; i++) k.Box(new Vector3(-1.75f + i * .58f, FY + .5f, -18.9f), new Vector3(.04f, 1f, .04f), M("rust")); foreach (var x in new[] { -1.3f, 1.3f }) k.Tube(new Vector3(x, FY + .15f, -18.98f), .09f, .09f, .08f, 8, M("red"), new Vector3(90, 0, 0));
            });
            foreach (var z in new[] { TrainLayout.GapA, TrainLayout.GapB, TrainLayout.GapRear })
            {
                Solid(new Vector3(0, FY - .3f, z), new Vector3(3.7f, .6f, 2f)); foreach (var x in new[] { -1.78f, 1.78f }) { foreach (var s in new[] { -1f, 1f }) Solid(new Vector3(x, FY + .55f, z + s * .7f), new Vector3(.08f, 1.1f, .5f)); var c = Station<ClimbPoint>("Climb", new Vector3(x + Mathf.Sign(x) * .2f, .7f, z), Vector3.zero, new Vector3(.6f, 1.4f, 1.2f), true); c.top = Obj("Top", train, new Vector3(Mathf.Sign(x) * .7f, FY + .05f, z)).transform; }
            }
            Solid(new Vector3(0, FY + .55f, -18.92f), new Vector3(3.6f, 1.1f, .08f));
            foreach (var (x, z) in new[] { (-1.25f, TrainLayout.GapA), (-1.25f, TrainLayout.GapB) }) { var s = Station<SnowBin>("Snow drift", new Vector3(x, FY, z + .55f), new Vector3(0, .25f, 0), new Vector3(.8f, .6f, .62f)); Model("Drift", s.transform, k => { k.Box(new Vector3(0, .15f, 0), new Vector3(.76f, .3f, .56f), M("rust")); k.Lump(new Vector3(0, .28f, 0), new Vector3(.36f, .2f, .26f), M("snow"), 5, .1f, 9, 4, true); }); }
        }
    }
}
