using System;
using System.IO;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CookingTrain.EditorTools
{
    public static partial class GameBuilder
    {
        public const string ScenePath = Root + "Scenes/CookingTrain.unity";

        // ---- Scenery -------------------------------------------------------------------------------------------

        static SceneryProp Prop(string name, float minX, float maxX, float weight, float town, Action<MeshKit> build, bool face = false, float s0 = .85f, float s1 = 1.25f) =>
            new() { prefab = SavePrefab(Model(name, null, build, default, default, 2f), "Scenery/" + name), minX = minX, maxX = maxX, weight = weight, town = town, faceTrack = face, minScale = s0, maxScale = s1 };

        static void Tree(MeshKit k, int seed, float h)
        {
            var g = new System.Random(seed); float R(float a, float b) => Mathf.Lerp(a, b, (float)g.NextDouble()); k.Tube(Vector3.zero, .24f, .1f, h, 5, M("bark"), new Vector3(R(-5, 5), 0, R(-5, 5)), false);
            for (int i = 0; i < 9; i++) { float y = R(.35f, .95f) * h, yaw = i * 137f; k.At(new Vector3(0, y, 0), new Vector3(0, yaw, R(38, 66))).Tube(Vector3.zero, .08f, .02f, R(1.2f, 2.6f) * (1.2f - y / h * .6f), 4, M("bark"), default, false); }
            k.Home(); k.Lump(Vector3.zero, new Vector3(.8f, .25f, .8f), M("snow"), seed, .15f, 7, 2, true);
        }

        /// <summary>Burnt-out house: four walls with ragged tops, empty windows and rubble inside.</summary>
        static void House(MeshKit k, int seed, float w, float d, int floors, string mat)
        {
            var g = new System.Random(seed); float R(float a, float b) => Mathf.Lerp(a, b, (float)g.NextDouble()); const float fh = 3f;
            void Side(Vector3 o, Vector3 dir, float len)
            {
                int cols = Mathf.Max(2, Mathf.RoundToInt(len / 2.2f)); float cw = len / cols;
                for (int c = 0; c < cols; c++) { float h = Mathf.Max(1.2f, floors * fh - R(0, 1) * R(0, 1) * floors * fh * .95f); var holes = Enumerable.Range(0, floors).Where(f => f * fh + 2.5f < h).Select(f => new Rect(cw * .28f, f * fh + 1f, cw * .44f, 1.45f)).ToArray(); k.Wall(o + dir * (c * cw), dir * cw, h, .32f, M(mat), M("brick"), holes); k.Box(o + dir * ((c + .5f) * cw) + Vector3.Cross(Vector3.up, dir) * .16f + Vector3.up * (h + .06f), new Vector3(Mathf.Abs(dir.x) * cw + Mathf.Abs(dir.z) * .4f, .14f, Mathf.Abs(dir.z) * cw + Mathf.Abs(dir.x) * .4f), M("snow")); }
            }
            Side(new Vector3(w / 2, 0, -d / 2), Vector3.forward, d); Side(new Vector3(-w / 2, 0, d / 2), Vector3.back, d); Side(new Vector3(w / 2, 0, d / 2), Vector3.left, w); Side(new Vector3(-w / 2, 0, -d / 2), Vector3.right, w);
            for (int i = 0; i < 8; i++) k.At(new Vector3(R(-w, w) * .6f, 0, R(-d, d) * .62f), new Vector3(0, R(0, 90), 0)).Lump(Vector3.zero, new Vector3(R(.7f, 1.7f), R(.3f, 1f), R(.7f, 1.7f)), M(i % 2 == 0 ? "snow" : mat), seed + i, .25f, 6, 3, true); k.Home();
            for (int i = 0; i < 3; i++) k.At(new Vector3(R(-w, w) * .3f, R(1, floors * 2.4f), R(-d, d) * .3f), new Vector3(R(-35, 35), R(0, 180), R(-30, 30))).Box(Vector3.zero, new Vector3(.22f, .22f, w * .8f), M("bark")); k.Home();
        }

        static void BuildScenery()
        {
            ga.scenery = new[]
            {
                Prop("TreeA", 9, 70, 5, 0, k => Tree(k, 3, 6.5f)), Prop("TreeB", 9, 70, 5, 0, k => Tree(k, 8, 8.5f)), Prop("TreeC", 8, 60, 3, .2f, k => Tree(k, 21, 4.6f)),
                Prop("Drift", 7, 60, 4, .2f, k => { k.Lump(Vector3.zero, new Vector3(3.4f, .9f, 2.2f), M("snow"), 4, .14f, 9, 3, true); k.Lump(new Vector3(1.6f, 0, .5f), new Vector3(.8f, .9f, .7f), M("concrete"), 6, .25f, 6, 3, true); }),
                Prop("Stumps", 7, 40, 2, 0, k => { for (int i = 0; i < 4; i++) k.Tube(new Vector3(i * 1.4f - 2, 0, (i * 37 % 5) * .5f), .28f, .2f, .5f + i % 3 * .4f, 6, M("bark")); k.Tube(new Vector3(-1, .25f, -1.5f), .24f, .18f, 4.5f, 6, M("bark"), new Vector3(0, 24, 88)); }),
                Prop("HouseA", 31, 70, 4, 1, k => House(k, 11, 9, 7, 3, "plaster"), true), Prop("HouseB", 30, 66, 4, 1, k => House(k, 29, 7, 6, 2, "brick"), true), Prop("HouseC", 33, 75, 4, 1, k => House(k, 47, 13, 7, 4, "plaster"), true), Prop("Barn", 30, 60, 1, .3f, k => House(k, 61, 8, 6, 1, "brick"), true),
                Prop("Church", 42, 80, .8f, .9f, k => { House(k, 71, 8, 15, 2, "brick"); k.At(new Vector3(0, 0, -9)); k.Wall(new Vector3(2, 0, -2), Vector3.forward * 4, 17, .4f, M("brick"), M("brick"), new Rect(1.4f, 12, 1.2f, 2.6f)); k.Home(); foreach (var (a, b) in new[] { (new Vector3(2.4f, 0, -11.2f), Vector3.forward), (new Vector3(-2.4f, 0, -6.8f), Vector3.back), (new Vector3(2.4f, 0, -6.8f), Vector3.left), (new Vector3(-2.4f, 0, -11.2f), Vector3.right) }) k.Wall(a, b * (Mathf.Abs(b.z) > 0 ? 4.4f : 4.8f), 18, .4f, M("brick"), M("brick"), new Rect(1.5f, 13, 1.4f, 3f)); k.Tube(new Vector3(0, 18, -9), 3.2f, .1f, 7, 4, M("steel_dark"), new Vector3(0, 45, 0), false); }, true, .9f, 1.1f),
                Prop("Chimney", 28, 60, 1.6f, .8f, k => { k.Tube(Vector3.zero, .9f, .6f, 12, 8, M("brick"), default, false); k.Lump(Vector3.zero, new Vector3(3, 1, 2.6f), M("brick"), 5, .3f, 8, 3, true); k.Lump(new Vector3(1, .3f, 0), new Vector3(2, .9f, 1.8f), M("snow"), 9, .2f, 8, 3, true); }),
                Prop("Hedgehogs", 6.5f, 26, 2.4f, .5f, k => { for (int i = 0; i < 3; i++) { var c = new Vector3(i * 2.6f - 2.6f, .75f, (i % 2) * 1.2f); foreach (var e in new[] { new Vector3(45, 30, 0), new Vector3(-45, 30, 0), new Vector3(0, 30, 50) }) k.At(c, e).Box(Vector3.zero, new Vector3(.16f, 2.2f, .16f), M("rust")); } k.Home(); }),
                Prop("Wire", 6.5f, 30, 2f, .4f, k => { for (int i = 0; i < 5; i++) { k.At(new Vector3(i * 2 - 4, .6f, 0), new Vector3(0, 0, i % 2 * 10 - 5)).Box(Vector3.zero, new Vector3(.09f, 1.5f, .09f), M("bark")); } k.Home(); foreach (var y in new[] { .4f, .8f, 1.15f }) k.Box(new Vector3(0, y, 0), new Vector3(8, .025f, .025f), M("rust")); }),
                Prop("DeadTank", 9, 34, 1.3f, .4f, k => { k.At(new Vector3(0, -.3f, 0), new Vector3(6, 0, 9)); k.Box(new Vector3(0, 1.05f, 0), new Vector3(2.9f, 1.1f, 5.6f), M("rust")); k.Box(new Vector3(.2f, 1.95f, -.3f), new Vector3(1.9f, .75f, 2.3f), M("rust")); k.Tube(new Vector3(.4f, 1.85f, .7f), .1f, .08f, 3.4f, 7, M("rust"), new Vector3(101, 14, 0)); foreach (var x in new[] { -1.35f, 1.35f }) for (int i = 0; i < 5; i++) k.Tube(new Vector3(x - .24f, .5f, -2 + i), .42f, .42f, .48f, 8, M("iron"), new Vector3(0, 0, -90)); k.Home(); k.Lump(new Vector3(1, 0, 1), new Vector3(3, .8f, 3.4f), M("snow"), 3, .15f, 8, 3, true); }),
                Prop("PlaneWreck", 14, 50, .9f, .1f, k => { k.At(new Vector3(0, -.2f, 0), new Vector3(17, 0, 12)); k.Tube(new Vector3(0, 0, -2), .6f, .22f, 6, 9, M("armor"), new Vector3(-90, 0, 0)); k.Box(new Vector3(0, .2f, -7), new Vector3(3.6f, .1f, 1), M("armor")); k.Box(new Vector3(0, 1, -7.2f), new Vector3(.1f, 1.9f, 1.2f), M("armor")); k.Home(); k.At(new Vector3(4, .2f, 1), new Vector3(0, 40, 5)).Box(Vector3.zero, new Vector3(6, .14f, 1.7f), M("armor")); k.Home(); k.Lump(Vector3.zero, new Vector3(2.6f, .7f, 2.4f), M("snow"), 7, .15f, 8, 3, true); }),
                Prop("Graves", 7, 30, 1.6f, .3f, k => { for (int i = 0; i < 9; i++) { var p = new Vector3(i % 3 * 1.7f - 1.7f, 0, i / 3 * 2.1f - 2); k.At(p, new Vector3((i * 7 % 5) - 2, 0, (i * 5 % 9) - 4)); k.Box(new Vector3(0, .55f, 0), new Vector3(.1f, 1.2f, .08f), M("bark")); k.Box(new Vector3(0, .8f, 0), new Vector3(.6f, .1f, .07f), M("bark")); k.Lump(new Vector3(0, 0, .75f), new Vector3(.45f, .22f, .85f), M("snow"), i, .1f, 7, 2, true); } k.Home(); k.Lump(new Vector3(0, 1.25f, .1f), new Vector3(.17f, .13f, .18f), M("armor"), 2, 0, 7, 2, true); }),
                Prop("Crater", 9, 45, 1.6f, .5f, k => { for (int i = 0; i < 10; i++) { float a = i * .628f; k.Lump(new Vector3(Mathf.Cos(a) * 3, 0, Mathf.Sin(a) * 3), new Vector3(1.3f, .55f, 1.3f), M(i % 3 == 0 ? "gravel" : "snow"), i, .2f, 6, 2, true); } }),
                Prop("Truck", 7.5f, 24, 1.2f, .7f, k => { k.At(new Vector3(0, .1f, 0), new Vector3(0, 0, 4)); k.Box(new Vector3(0, .95f, -.8f), new Vector3(2, .2f, 3.6f), M("rust")); k.Box(new Vector3(0, 1.5f, 1.5f), new Vector3(1.9f, 1.3f, 1.2f), M("tarp")); k.Box(new Vector3(0, 1.2f, 2.6f), new Vector3(1.3f, .8f, 1.1f), M("rust")); foreach (var s in new[] { -.95f, .95f }) { k.Box(new Vector3(s, 1.35f, -.8f), new Vector3(.08f, .6f, 3.6f), M("tarp")); foreach (var z in new[] { -1.8f, 2.4f }) k.Tube(new Vector3(s - .1f, .45f, z), .45f, .45f, .2f, 8, M("leather"), new Vector3(0, 0, -90)); } k.Home(); k.Lump(new Vector3(0, 1.05f, -.8f), new Vector3(.9f, .4f, 1.6f), M("snow"), 3, .1f, 7, 2, true); }, true),
            };
            ga.groundChunks = Enumerable.Range(0, 3).Select(i => SavePrefab(GroundChunk(i), "Scenery/Ground" + i)).ToArray();
        }

        static GameObject GroundChunk(int seed)
        {
            var g = Obj("Ground" + seed); float[] xs = { -160, -105, -72, -50, -36, -26, -18, -11, -6, -2.4f, 2.4f, 6, 11, 18, 26, 36, 50, 72, 105, 160 }; const int nz = 10; const float L = 40f; var rng = new System.Random(seed * 91 + 4);
            var v = new Vector3[xs.Length * (nz + 1)]; var uv = new Vector2[v.Length]; var tri = new System.Collections.Generic.List<int>();
            for (int z = 0; z <= nz; z++) for (int x = 0; x < xs.Length; x++)
            {
                float edge = z == 0 || z == nz ? 0 : 1, far = Mathf.Clamp01((Mathf.Abs(xs[x]) - 7) / 20f), bump = (float)(rng.NextDouble() * 2 - .8) * far * Mathf.Lerp(.22f, 3.6f, Mathf.Clamp01((Mathf.Abs(xs[x]) - 38f) / 90f)) * edge;
                v[z * xs.Length + x] = new Vector3(xs[x], WorldView.GroundHeight(xs[x]) + bump - .02f, z * L / nz); uv[z * xs.Length + x] = new Vector2(xs[x] * .1f, z * L / nz * .1f);
                if (z < nz && x < xs.Length - 1) { int i = z * xs.Length + x; tri.AddRange(new[] { i, i + xs.Length, i + 1, i + 1, i + xs.Length, i + xs.Length + 1 }); }
            }
            var m = new Mesh { name = "GroundMesh" + seed, vertices = v, uv = uv, colors = Enumerable.Repeat(Color.white, v.Length).ToArray() }; m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); string p = Meshes + m.name + ".asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(p); if (old) { EditorUtility.CopySerialized(m, old); m = old; } else AssetDatabase.CreateAsset(m, p);
            g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = M("ground");
            Model("Track", g.transform, k =>
            {
                k.Quad(new Vector3(-2.3f, .0f, 0), new Vector3(.8f, .07f, 0), new Vector3(0, 0, L), M("gravel")); k.Quad(new Vector3(-1.5f, .07f, 0), new Vector3(3, 0, 0), new Vector3(0, 0, L), M("gravel")); k.Quad(new Vector3(1.5f, .07f, 0), new Vector3(.8f, -.07f, 0), new Vector3(0, 0, L), M("gravel"));
                for (int i = 0; i < 50; i++) k.Box(new Vector3(0, .08f, .4f + i * .8f), new Vector3(2.5f, .09f, .24f), M("sleeper"), "LRUFB"); foreach (var x in new[] { -.72f, .72f }) k.Box(new Vector3(x, .14f, L / 2), new Vector3(.08f, .09f, L), M("rail"), "LRU");
                k.Tube(new Vector3(-5.2f, -.2f, 20), .13f, .1f, 7f, 6, M("bark"), new Vector3(0, 0, seed * 3 - 3)); foreach (var y in new[] { 5.9f, 6.4f }) k.Box(new Vector3(-5.2f, y, 20), new Vector3(1.7f, .11f, .11f), M("bark")); // telegraph pole
                foreach (var x in new[] { -5.9f, -4.5f }) for (int i = 0; i < 8; i++) { float Y(int n) => 6.5f - .9f * (1 - Mathf.Pow((n / 8f) * 2 - 1, 2)); var a = new Vector3(x, Y(i), -20 + i * 5); k.Quad(a, new Vector3(0, .035f, 0), new Vector3(0, Y(i + 1) - Y(i), 5), M("steel_dark")); k.Quad(a + Vector3.up * .035f, new Vector3(0, -.035f, 0), new Vector3(0, Y(i + 1) - Y(i), 5), M("steel_dark")); }
            }, default, default, 4f); return g;
        }

        // ---- Station -------------------------------------------------------------------------------------------

        static Transform BuildPlatform(Transform game)
        {
            var s = Obj("Station", game).transform; var keep = (train, solids); float top = TrainLayout.PlatformTopY;
            Model("Platform", s, k =>
            {
                k.Box(new Vector3(6.4f, top / 2, -5), new Vector3(8.9f, top, 38), M("concrete")); k.Box(new Vector3(2.1f, top + .012f, -5), new Vector3(.26f, .03f, 38), M("cloth")); for (int i = 0; i < 12; i++) k.Lump(new Vector3(4.5f + (i * 37 % 11) * .55f, top - .02f, -22 + i * 3f), new Vector3(1.4f, .09f, 1f), M("snow"), i, .2f, 8, 2, true);
                for (int i = 0; i < 6; i++) { float z = -21 + i * 6.4f; k.Tube(new Vector3(8.9f, top, z), .11f, .11f, 3.6f, 7, M("iron_in")); k.Box(new Vector3(8.9f, top + 3.6f, z), new Vector3(3.2f, .14f, .14f), M("bark")); } k.At(new Vector3(9f, top + 3.85f, -5), new Vector3(0, 0, 7)).Box(Vector3.zero, new Vector3(4f, .12f, 34), M("crate_out")); k.Home();
                // Station house, half standing
                k.Wall(new Vector3(11f, 0, 12), Vector3.back * 26, 7, .4f, M("plaster"), M("plaster"), Enumerable.Range(0, 6).SelectMany(i => new[] { new Rect(1.6f + i * 4.1f, 2f, 1.5f, 2f), new Rect(1.6f + i * 4.1f, 4.9f, 1.5f, 1.5f) }).ToArray()); for (int i = 0; i < 6; i++) { k.Box(new Vector3(11.2f, 3f, 12 - 2.35f - i * 4.1f), new Vector3(.05f, 2, 1.5f), M(i % 3 == 1 ? "lit_window" : "window_ruin"), "L", true); k.Box(new Vector3(11.2f, 5.65f, 12 - 2.35f - i * 4.1f), new Vector3(.05f, 1.5f, 1.5f), M("window_ruin"), "L", true); }
                k.At(new Vector3(12.8f, 7.9f, -1), new Vector3(0, 0, 32)).Box(Vector3.zero, new Vector3(5f, .2f, 27), M("steel_dark")); k.Home(); k.Box(new Vector3(6f, top + 3.1f, 12.6f), new Vector3(3.2f, .75f, .08f), M("cloth")); foreach (var x in new[] { 4.6f, 7.4f }) k.Box(new Vector3(x, top + 1.7f, 12.6f), new Vector3(.12f, 3.4f, .12f), M("bark")); k.Box(new Vector3(6f, top + 3.1f, 12.55f), new Vector3(2.6f, .3f, .02f), M("needle"));
                foreach (var z in new[] { 5f, -12f }) { k.Box(new Vector3(9.6f, top + .45f, z), new Vector3(.5f, .08f, 2f), M("crate")); foreach (var e in new[] { -.8f, .8f }) k.Box(new Vector3(9.6f, top + .2f, z + e), new Vector3(.4f, .42f, .08f), M("iron_in")); } for (int i = 0; i < 6; i++) k.At(new Vector3(9.8f - i % 2 * .5f, top + .2f + i / 3 * .38f, 8.5f + i % 3 * .62f), new Vector3(0, i * 23, 0)).Box(Vector3.zero, new Vector3(.36f, .38f, .55f), M(i % 2 == 0 ? "leather" : "coat_brown")); k.Home();
                foreach (var z in new[] { 0f, -4.6f }) { k.Tube(new Vector3(7.2f, top, z), .3f, .3f, .8f, 10, M("rust"), default, false); k.Disc(new Vector3(7.2f, top + .7f, z), .29f, 10, M("ember"), true); }
                foreach (var z in new[] { 9f, -9.5f }) { k.Tube(new Vector3(3.2f, top, z), .07f, .05f, 3.4f, 6, M("iron_in")); k.Tube(new Vector3(3.2f, top + 3.35f, z), .22f, .06f, .2f, 8, M("iron_in"), default, false); k.Lump(new Vector3(3.2f, top + 3.36f, z), Vector3.one * .1f, M("lamp"), 1, 0, 6, 4); }
            }, default, default, 2f);
            var sol = Obj("Colliders", s).transform; solids = sol; Solid(new Vector3(6.4f, top / 2, -5), new Vector3(8.9f, top, 38)); Solid(new Vector3(11.2f, 4, -1), new Vector3(.5f, 8, 40)); Solid(new Vector3(9.6f, top + .3f, 5), new Vector3(.5f, .6f, 2)); Solid(new Vector3(9.6f, top + .3f, -12), new Vector3(.5f, .6f, 2)); Solid(new Vector3(6.4f, top + 1, 14.1f), new Vector3(9, 2, .2f)); Solid(new Vector3(6.4f, top + 1, -24.1f), new Vector3(9, 2, .2f)); foreach (var z in new[] { 0f, -4.6f }) Solid(new Vector3(7.2f, top + .4f, z), new Vector3(.55f, .8f, .55f));
            foreach (var z in new[] { 0f, -4.6f }) { Particles("Barrel fire", s, new Vector3(7.2f, top + .85f, z), M("fx_add"), 22, .7f, .5f, new Vector3(-.2f, .8f, -.2f), new Vector3(.2f, 1.9f, .2f), new Color(1f, .5f, .15f, .85f), .2f, .16f, false); Lamp(s, new Vector3(7.2f, top + 1.4f, z), new Color(1f, .58f, .28f), 1.35f, 6.5f, -1, .3f); var h = Obj("Barrel heat", s, new Vector3(7.2f, top + .6f, z)).AddComponent<HeatSource>(); h.radius = 3.6f; h.power = 7f; }
            foreach (var z in new[] { 9f, -9.5f }) Lamp(s, new Vector3(3.2f, top + 3.1f, z), new Color(1f, .86f, .66f), 1.1f, 8f, -1, .12f);
            train = s; var t = Station<ServingTable>("Serving table", new Vector3(3.55f, top, -6.5f), new Vector3(0, .5f, 0), new Vector3(1.1f, 1.1f, 2.2f)); Model("Table", t.transform, k => { k.Box(new Vector3(0, .84f, 0), new Vector3(.9f, .07f, 2f), M("crate")); foreach (var x in new[] { -.38f, .38f }) foreach (var z in new[] { -.9f, .9f }) k.Box(new Vector3(x, .4f, z), new Vector3(.09f, .82f, .09f), M("bark")); k.Box(new Vector3(-.46f, .68f, 0), new Vector3(.02f, .34f, 1.9f), M("red")); });
            t.bowls = Enumerable.Range(0, 14).Select(i => { var b = (GameObject)PrefabUtility.InstantiatePrefab(ga.itemModels[(int)ItemId.Meal], t.transform); b.transform.localPosition = new Vector3(-.22f + i % 2 * .42f, .88f, -.84f + i / 2 * .28f); b.SetActive(false); return b; }).ToArray();
            Obj("Crowd", s).AddComponent<CrowdView>(); (train, solids) = keep; return s;
        }

        // ---- Scene ---------------------------------------------------------------------------------------------

        static void BuildScene()
        {
            // The scene has to be in the build list before its network ids are generated.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); Directory.CreateDirectory(Root + "Scenes"); EditorSceneManager.SaveScene(scene, ScenePath); ProjectSetup.AddSceneToBuild();
            ga.skyMaterial = M("sky"); ga.backdropMaterial = M("backdrop"); ga.particleAlpha = M("fx_flake"); ga.particleAdd = M("fx_add"); ga.retroUi = M("retro_ui"); EditorUtility.SetDirty(ga);

            var listPath = Root + "Resources/NetworkPrefabs.asset"; var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(listPath); if (list == null) { list = ScriptableObject.CreateInstance<NetworkPrefabsList>(); AssetDatabase.CreateAsset(list, listPath); }
            foreach (var old in list.PrefabList.ToArray()) list.Remove(old); foreach (var p in new[] { ga.playerPrefab, ga.worldItemPrefab }.Concat(ga.enemyPrefabs)) list.Add(new NetworkPrefab { Prefab = p }); EditorUtility.SetDirty(list);
            foreach (var p in new[] { ga.playerPrefab, ga.worldItemPrefab }.Concat(ga.enemyPrefabs)) StampNetworkId(p);
            var net = Obj("Network"); var nm = net.AddComponent<NetworkManager>(); var utp = net.AddComponent<UnityTransport>(); nm.NetworkConfig = new NetworkConfig { NetworkTransport = utp, PlayerPrefab = ga.playerPrefab, ConnectionApproval = true, TickRate = 30, EnableSceneManagement = true }; nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list); nm.RunInBackground = true; net.AddComponent<Session>();

            var view = Obj("View"); var camGo = Obj("Camera", view.transform); camGo.tag = "MainCamera"; var cam = camGo.AddComponent<Camera>(); cam.nearClipPlane = .05f; cam.farClipPlane = 600; cam.fieldOfView = 70; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.gray; cam.allowMSAA = false; camGo.AddComponent<AudioListener>(); var data = camGo.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = false; data.renderShadows = false; data.requiresColorOption = CameraOverrideOption.Off; data.requiresDepthOption = CameraOverrideOption.Off; camGo.AddComponent<RetroCamera>();
            var vm = camGo.AddComponent<ViewModel>(); GameObject Hand(string n, float s) => Model(n, camGo.transform, k => { k.Box(Vector3.zero, new Vector3(.062f, .055f, .09f), M("skin")); for (int i = 0; i < 4; i++) k.Box(new Vector3(-.022f + i * .015f, .012f, .06f), new Vector3(.013f, .03f, .05f), M("skin")); k.At(new Vector3(s * .05f, -.055f, -.17f), new Vector3(-16, s * -16, 0)).Box(Vector3.zero, new Vector3(.085f, .085f, .3f), M("coat")); k.At(new Vector3(s * .012f, -.012f, -.055f), new Vector3(-16, s * -16, 0)).Box(Vector3.zero, new Vector3(.09f, .09f, .05f), M("rag")); k.Home(); });
            vm.handL = Hand("HandL", -1).transform; vm.handR = Hand("HandR", 1).transform; vm.handL.gameObject.SetActive(false); vm.handR.gameObject.SetActive(false);
            var blank = Obj("Screen camera", view.transform).AddComponent<Camera>(); blank.cullingMask = 0; blank.clearFlags = CameraClearFlags.SolidColor; blank.backgroundColor = Color.black; blank.depth = 10; blank.gameObject.AddComponent<UniversalAdditionalCameraData>();

            var game = Obj("Game"); game.AddComponent<NetworkObject>(); game.AddComponent<GameManager>(); BuildTrain(game.transform); var station = BuildPlatform(game.transform);
            var bar = Obj("Barricade", game.transform); var bc = bar.AddComponent<Barricade>(); bc.visual = Model("Logs", bar.transform, k => { for (int i = 0; i < 6; i++) k.Tube(new Vector3(-2.6f, .35f + i / 3 * .55f, -.6f + i % 3 * .6f + i / 3 * .2f), .28f, .24f, 5.2f, 7, M("bark"), new Vector3(0, i * 5 - 12, -90)); foreach (var x in new[] { -1.6f, 1.7f }) foreach (var e in new[] { new Vector3(45, 20, 0), new Vector3(-45, 20, 0), new Vector3(0, 20, 50) }) k.At(new Vector3(x, 1.1f, -.8f), e).Box(Vector3.zero, new Vector3(.14f, 2.1f, .14f), M("rust")); k.Home(); }); bc.blocker = Col(bar, new Vector3(0, .8f, 0), new Vector3(5f, 1.7f, 2.2f)); bc.usePoint = Obj("UsePoint", bar.transform, new Vector3(0, .8f, -1f)).transform; bc.visual.SetActive(false);
            var ground = Obj("Ground collider"); Col(ground, new Vector3(0, -.5f, 0), new Vector3(400, 1, 700));
            var world = Obj("World"); world.AddComponent<WorldView>().station = station; Obj("Effects").AddComponent<FxManager>(); Obj("Audio").AddComponent<AudioManager>(); Obj("Interface").AddComponent<UIManager>();
            RenderSettings.fog = false; RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.skybox = null;

            // Network ids depend on the saved file, so save, reload, let them validate, and save again.
            EditorSceneManager.SaveScene(scene, ScenePath); AssetDatabase.SaveAssets(); scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var o in UnityEngine.Object.FindObjectsByType<NetworkObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { typeof(NetworkObject).GetMethod("OnValidate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(o, null); EditorUtility.SetDirty(o); }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene, ScenePath);
        }

        /// <summary>Netcode only assigns prefab ids when an asset is validated in the editor, so do it explicitly and save the result.</summary>
        static void StampNetworkId(GameObject prefab)
        {
            var o = prefab.GetComponent<NetworkObject>(); typeof(NetworkObject).GetMethod("OnValidate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(o, null);
            EditorUtility.SetDirty(o); PrefabUtility.SavePrefabAsset(prefab);
            if (new SerializedObject(o).FindProperty("GlobalObjectIdHash").uintValue == 0) throw new Exception("No network id for " + prefab.name);
        }

        // ---- Icons ---------------------------------------------------------------------------------------------

        /// <summary>Photographs each item model for the upgrade cards.</summary>
        static void RenderIcons()
        {
            ga.itemIcons = new Texture2D[Items.Count]; if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) { for (int i = 1; i < Items.Count; i++) ga.itemIcons[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(TexGen.Dir + "icon_" + (ItemId)i + ".png"); return; }
            const int S = 64; var rt = new RenderTexture(S, S, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var cg = Obj("IconCam", null, new Vector3(0, 3000, 0)); var cam = cg.AddComponent<Camera>(); cam.targetTexture = rt; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.clear; cam.nearClipPlane = .01f; cam.farClipPlane = 20; cam.orthographic = true;
            Shader.SetGlobalVector("_PsxSnapRes", new Vector4(S, S, 0, 0)); Shader.SetGlobalVector("_PsxFogParams", new Vector4(1000, 2000, 0, 0)); Shader.SetGlobalVector("_PsxSkyAmbient", Vector4.one * .75f); Shader.SetGlobalVector("_PsxGroundAmbient", Vector4.one * .3f); Shader.SetGlobalVector("_PsxSunColor", Vector4.one * .7f); Shader.SetGlobalVector("_PsxSunDir", new Vector3(-.4f, .6f, -.6f).normalized); Shader.SetGlobalFloat("_PsxLightCount", 0); Shader.SetGlobalVectorArray("_PsxCarMin", new Vector4[3]); Shader.SetGlobalVectorArray("_PsxCarMax", new Vector4[3]);
            for (int i = 1; i < Items.Count; i++)
            {
                var o = UnityEngine.Object.Instantiate(ga.itemModels[i], new Vector3(0, 3000, 0), Quaternion.Euler(0, 25, 0)); var b = o.GetComponentInChildren<Renderer>().bounds; cg.transform.rotation = Quaternion.Euler(24, 0, 0); cg.transform.position = b.center - cg.transform.forward * 5; cam.orthographicSize = b.extents.magnitude * .82f; cam.Render();
                RenderTexture.active = rt; var t = new Texture2D(S, S, TextureFormat.RGBA32, false); t.ReadPixels(new Rect(0, 0, S, S), 0, 0); RenderTexture.active = null; File.WriteAllBytes(TexGen.Dir + "icon_" + (ItemId)i + ".png", t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t); UnityEngine.Object.DestroyImmediate(o);
            }
            UnityEngine.Object.DestroyImmediate(cg); rt.Release(); AssetDatabase.Refresh(); for (int i = 1; i < Items.Count; i++) ga.itemIcons[i] = Tex("icon_" + (ItemId)i);
        }
    }
}
