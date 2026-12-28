using System;
using System.Collections.Generic;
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

        /// <summary>A bare tree: every limb is a bent, tapering pipe that forks.</summary>
        static void Tree(MeshKit k, int seed, float h)
        {
            var g = new System.Random(seed); float R(float a, float b) => Mathf.Lerp(a, b, (float)g.NextDouble()); var bark = M("p_bark");
            void Limb(Vector3 from, Vector3 dir, float len, float r, int depth)
            {
                int n = depth == 0 ? 6 : 3, sides = depth == 0 ? 7 : depth == 1 ? 5 : 3; var pts = new List<Vector3> { from }; var rs = new List<float> { r }; var d = dir; for (int i = 1; i <= n; i++) { d = (d + V(R(-.22f, .22f), depth == 0 ? .1f : R(-.05f, .18f), R(-.22f, .22f))).normalized; pts.Add(pts[^1] + d * (len / n)); rs.Add(r * Mathf.Lerp(1, depth == 0 ? .3f : .2f, i / (float)n)); }
                var rows = new List<Vector3[]>(); for (int i = 0; i < pts.Count; i++) { var ax = (i < n ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]).normalized; var u = Vector3.Cross(ax, Mathf.Abs(ax.y) > .9f ? Vector3.right : Vector3.up).normalized; var w = Vector3.Cross(ax, u); rows.Add(Enumerable.Range(0, sides).Select(q => { float a = -q / (float)sides * 6.283f; return pts[i] + (u * Mathf.Cos(a) + w * Mathf.Sin(a)) * rs[i]; }).ToArray()); } k.Loft(rows, bark, true, true);
                if (depth >= 3) return; int forks = depth == 0 ? 9 : depth == 1 ? 4 : 2; for (int i = 0; i < forks; i++) { float f = depth == 0 ? R(.34f, .98f) : R(.3f, .95f); int s = Mathf.Min(n - 1, (int)(f * n)); var p = Vector3.Lerp(pts[s], pts[s + 1], f * n - s); float yaw = i * 137.5f + R(-20, 20); var side = Quaternion.AngleAxis(yaw, d) * Vector3.Cross(d, Mathf.Abs(d.x) > .8f ? Vector3.forward : Vector3.right).normalized; Limb(p, (d * R(.5f, .9f) + side * R(.7f, 1.1f)).normalized, len * R(.34f, .5f) * (depth == 0 ? 1.25f - f * .5f : 1), Mathf.Lerp(r, r * .3f, f) * .62f, depth + 1); }
            }
            Limb(V(0, -.2f, 0), V(R(-.08f, .08f), 1, R(-.08f, .08f)).normalized, h, h * .032f, 0); k.Lump(V(0, .06f, 0), V(h * .13f, .2f, h * .13f), M("p_snow"), seed, .12f, 10, 3, true);
        }

        /// <summary>A snow-laden fir built from drooping branches.</summary>
        static void Fir(MeshKit k, int seed, float h)
        {
            var g = new System.Random(seed); float R(float a, float b) => Mathf.Lerp(a, b, (float)g.NextDouble()); k.Tube(V(0, -.2f, 0), h * .025f, .02f, h * .98f, 6, M("p_bark"), default, false); int layers = 9; var fir = M("p_fir");
            for (int l = 0; l < layers; l++) { float f = l / (float)(layers - 1), y = Mathf.Lerp(.1f, .9f, f) * h, len = Mathf.Lerp(.34f, .07f, Mathf.Pow(f, .85f)) * h; int n = l < 6 ? 6 : 5; for (int i = 0; i < n; i++) { float yaw = i * 360f / n + l * 31 + R(-9, 9), L = len * R(.85f, 1.12f), w = L * .92f; k.At(V(0, y, 0), V(0, yaw, 0)); float d1 = L * R(.1f, .22f), d2 = L * R(.42f, .62f); Vector3[] Row(float z, float yy, float drop) => new[] { V(-w / 2, yy - drop, z), V(0, yy, z), V(w / 2, yy - drop, z) }; Leaf(k, fir, Row(0, L * .1f, 0), Row(L * .5f, -d1 + L * .08f, w * .1f), Row(L, -d2, w * .16f)); } }
            k.Home(); foreach (var a in new[] { 0f, 90f }) { k.At(V(0, h * .84f, 0), V(0, a, 0)); k.Quad(V(-h * .06f, 0, 0), V(h * .12f, 0, 0), V(0, h * .2f, 0), fir, true); } k.Home(); k.Lump(V(0, 0, 0), V(h * .2f, .28f, h * .2f), M("p_snow"), seed, .12f, 11, 3, true);
        }
        /// <summary>A strip of the branch picture, bent over three rows.</summary>
        static void Leaf(MeshKit k, Material m, params Vector3[][] rows) { for (int r = 0; r < rows.Length - 1; r++) for (int c = 0; c < 2; c++) k.Patch(rows[r][c], rows[r][c + 1], rows[r + 1][c], rows[r + 1][c + 1], new Rect(c * .5f, r / (rows.Length - 1f), .5f, 1f / (rows.Length - 1)), m); }

        /// <summary>Burnt-out house: walls with broken tops, empty windows with sills, floors fallen in, rubble and snow.</summary>
        static void House(MeshKit k, int seed, float w, float d, int floors, string mat)
        {
            var g = new System.Random(seed); float R(float a, float b) => Mathf.Lerp(a, b, (float)g.NextDouble()); const float fh = 3.2f; var stone = Sn("p_concrete", .9f);
            void Side(Vector3 o, Vector3 dir, float len)
            {
                int cols = Mathf.Max(2, Mathf.RoundToInt(len / 2.2f)); float cw = len / cols; var nrm = Vector3.Cross(Vector3.up, dir); float last = floors * fh * R(.5f, 1);
                for (int c = 0; c < cols; c++)
                {
                    float h = Mathf.Clamp(last + R(-.38f, .34f) * floors * fh * .7f, 1.2f, floors * fh); if (R(0, 1) < .4f) h = floors * fh; last = h; var win = Enumerable.Range(0, floors).Where(f => f * fh + 2.7f < h).ToArray(); var holes = win.Select(f => new Rect(cw * .27f, f * fh + .95f, cw * .46f, 1.6f)).ToArray(); k.Wall(o + dir * (c * cw), dir * cw, h, .34f, M(mat), M("p_brick"), holes);
                    foreach (var q in holes) { var p = o + dir * (c * cw + q.center.x) + nrm * .37f; Slabby(k, stone, p + Vector3.up * (q.yMin - .06f), dir, q.width + .3f, .12f, .2f); Slabby(k, stone, p + Vector3.up * (q.yMax + .1f), dir, q.width + .24f, .2f, .1f); if (R(0, 1) < .45f) { var a = o + dir * (c * cw + q.xMin) + nrm * .12f + Vector3.up * q.yMin; k.Quad(a, dir * q.width, Vector3.up * q.height, M("window_ruin"), true); } }
                    // Broken courses along the top
                    int teeth = 5; for (int i = 0; i < teeth; i++) { float th = R(.05f, .7f) * (h < floors * fh ? 1 : .15f), tw = cw / teeth; k.Wall(o + dir * (c * cw + i * tw) + Vector3.up * h, dir * tw, th, .34f, M(mat), M("p_brick")); Slabby(k, M("p_snow"), o + dir * (c * cw + (i + .5f) * tw) + nrm * .17f + Vector3.up * (h + th + .04f), dir, tw * .98f, .09f, .36f); }
                }
                for (int f = 1; f <= floors; f++) if (R(0, 1) < .7f) Slabby(k, stone, o + dir * (len * .5f) + nrm * .36f + Vector3.up * (f * fh - .1f), dir, 0, 0, 0);
            }
            Side(V(w / 2, 0, -d / 2), Vector3.forward, d); Side(V(-w / 2, 0, d / 2), Vector3.back, d); Side(V(w / 2, 0, d / 2), Vector3.left, w); Side(V(-w / 2, 0, -d / 2), Vector3.right, w);
            for (int i = 0; i < 14; i++) k.At(V(R(-w, w) * .62f, 0, R(-d, d) * .66f), V(0, R(0, 90), 0)).Lump(Vector3.zero, V(R(.5f, 1.6f), R(.25f, .9f), R(.5f, 1.6f)), i % 3 == 0 ? M("p_snow") : Sn(mat == "p_brick" ? "p_brick" : "p_concrete", .9f), seed + i, .2f, 8, 4, true); k.Home();
            for (int i = 0; i < 6; i++) k.At(V(R(-w, w) * .3f, R(1, floors * 2.4f), R(-d, d) * .3f), V(R(-40, 40), R(0, 180), R(-30, 30))).Box(Vector3.zero, V(.2f, .24f, w * R(.4f, .9f)), Sn("p_bark", .9f)); k.Home();
        }
        static void Slabby(MeshKit k, Material m, Vector3 c, Vector3 dir, float len, float h, float depth) { if (len <= 0) return; k.Box(c, V(Mathf.Abs(dir.x) * len + Mathf.Abs(dir.z) * depth, h, Mathf.Abs(dir.z) * len + Mathf.Abs(dir.x) * depth), m); }

        static void BuildScenery()
        {
            Material snow = M("p_snow"), rust = M("wreck"), bark = M("p_bark"), brick = M("p_brick");
            ga.scenery = new[]
            {
                Prop("TreeA", 9, 70, 3.4f, 0, k => Tree(k, 3, 7.5f)), Prop("TreeB", 9, 70, 3.4f, 0, k => Tree(k, 8, 9.5f)), Prop("TreeC", 8, 60, 2.4f, .2f, k => Tree(k, 21, 5.2f)), Prop("FirA", 9, 60, 3.4f, 0, k => Fir(k, 5, 7.5f), false, .8f, 1.5f), Prop("FirB", 9, 70, 3f, 0, k => Fir(k, 12, 9.5f), false, .8f, 1.4f),
                Prop("Drift", 7, 60, 3.4f, .2f, k => { k.Lump(Vector3.zero, V(3.4f, .8f, 2.2f), snow, 4, .1f, 14, 5, true); k.Lump(V(1.6f, 0, .5f), V(.8f, .9f, .7f), Sn("p_concrete", .9f), 6, .2f, 9, 5, true); }),
                Prop("Stumps", 7, 40, 1.6f, 0, k => { for (int i = 0; i < 4; i++) k.Lathe(V(i * 1.4f - 2, -.1f, (i * 37 % 5) * .5f), 8, Sn("p_bark", .9f), default, V(.36f, 0), V(.26f, .2f), V(.22f, .55f + i % 3 * .4f), V(.001f, .6f + i % 3 * .4f)); k.At(V(-1, .22f, -1.5f), V(0, 24, 88)); k.Tube(Vector3.zero, .24f, .16f, 4.5f, 8, Sn("p_bark", .9f)); k.Home(); }),
                Prop("HouseA", 31, 70, 4, 1, k => House(k, 11, 9, 7, 3, "p_plaster"), true), Prop("HouseB", 30, 66, 4, 1, k => House(k, 29, 7, 6, 2, "p_brick"), true), Prop("HouseC", 33, 75, 4, 1, k => House(k, 47, 13, 7, 4, "p_plaster"), true), Prop("Barn", 30, 60, 1, .3f, k => House(k, 61, 8, 6, 1, "p_brick"), true),
                Prop("Church", 42, 80, .8f, .9f, k => { House(k, 71, 8, 15, 2, "p_brick"); foreach (var (a, b) in new[] { (V(2.4f, 0, -11.2f), Vector3.forward), (V(-2.4f, 0, -6.8f), Vector3.back), (V(2.4f, 0, -6.8f), Vector3.left), (V(-2.4f, 0, -11.2f), Vector3.right) }) { float L = Mathf.Abs(b.z) > 0 ? 4.4f : 4.8f; k.Wall(a, b * L, 18, .4f, brick, brick, new Rect(1.5f, 13, 1.4f, 3f), new Rect(1.8f, 6, .8f, 1.8f)); var n = Vector3.Cross(Vector3.up, b); foreach (var y in new[] { 5f, 12f, 17.9f }) Slabby(k, Sn("p_concrete", .9f), a + b * (L / 2) + n * .45f + Vector3.up * y, b, L + .9f, .25f, .22f); } k.At(V(0, 18, -9), V(0, 45, 0)); k.Lathe(Vector3.zero, 4, Sn("p_blacksteel", .6f), default, V(3.7f, 0), V(1.7f, 2f), V(.9f, 5f), V(.05f, 9f)); k.Home(); }, true, .9f, 1.1f),
                Prop("Chimney", 28, 60, 1.6f, .8f, k => { k.Lathe(Vector3.zero, 14, brick, default, V(1f, 0), V(.62f, 12), V(.72f, 12.1f), V(.72f, 12.6f), V(.5f, 12.6f), V(.48f, 11)); k.Lump(Vector3.zero, V(3, 1, 2.6f), brick, 5, .22f, 11, 5, true); k.Lump(V(1, .3f, 0), V(2, .8f, 1.8f), snow, 9, .15f, 11, 4, true); }),
                Prop("Hedgehogs", 6.5f, 26, 2.4f, .5f, k => { for (int i = 0; i < 3; i++) { var c = V(i * 2.6f - 2.6f, .75f, (i % 2) * 1.2f); foreach (var e in new[] { V(45, 30, 0), V(-45, 30, 0), V(0, 30, 50) }) { k.At(c, e); foreach (var s in Both) k.Box(V(s * .07f, 0, 0), V(.02f, 2.2f, .15f), rust); k.Box(Vector3.zero, V(.13f, 2.2f, .02f), rust); } } k.Home(); for (int i = 0; i < 3; i++) k.Lump(V(i * 2.6f - 2.6f, 0, (i % 2) * 1.2f), V(.8f, .22f, .7f), snow, i, .1f, 9, 3, true); }),
                Prop("Wire", 6.5f, 30, 2f, .4f, k => { for (int i = 0; i < 5; i++) k.Tube(V(i * 2 - 4, -.2f, 0), .06f, .045f, 1.5f, 6, bark, V(0, 0, i % 2 * 10 - 5)); foreach (var y in new[] { .4f, .8f, 1.15f }) for (int i = 0; i < 4; i++) { Rope(k, rust, .012f, V(i * 2 - 4, y, 0), V(i * 2 - 2, y + (i % 2 - .5f) * .06f, 0), .08f); for (int q = 1; q < 6; q++) k.At(V(i * 2 - 4 + q * .34f, y - .07f, 0), V(q * 40, 0, 45)).Box(Vector3.zero, V(.012f, .11f, .012f), rust); k.Home(); } k.Lump(Vector3.zero, V(4.4f, .25f, .8f), snow, 2, .15f, 14, 3, true); }),
                Prop("DeadTank", 9, 34, 1.3f, .4f, k => { k.At(V(0, -.3f, 0), V(6, 0, 9)); Slab(k, rust, -1.02f, 1.02f, V(-2.75f, .6f), V(-2.9f, 1.2f), V(-2.7f, 1.68f), V(1.4f, 1.68f), V(2.9f, 1f), V(2.5f, .5f)); Slab(k, rust, -1.6f, 1.6f, V(-2.7f, 1.2f), V(-2.6f, 1.66f), V(1.4f, 1.66f), V(1.8f, 1.2f)); foreach (var s in Both) { for (int i = 0; i < 6; i++) k.Lathe(V(s * 1.34f - .18f, .46f, -2.05f + i * .82f), 11, rust, AlongX, V(.001f, 0), V(.38f, 0), V(.4f, .06f), V(.4f, .36f), V(.001f, .36f)); if (s < 0) Track(k, rust, s * 1.34f, .5f); } k.At(V(.3f, 1.5f, -.3f), V(8, 24, 13)); Plan(k, rust, 0, .74f, .8f, V(-.75f, 1.15f), V(.75f, 1.15f), V(1.12f, .3f), V(1.02f, -1f), V(.6f, -1.55f), V(-.6f, -1.55f), V(-1.02f, -1f), V(-1.12f, .3f)); k.Lathe(V(0, .38f, 1.1f), 9, rust, V(97, 0, 0), V(.2f, 0), V(.16f, .4f), V(.1f, .5f), V(.085f, 3.2f), V(.13f, 3.3f), V(.13f, 3.6f), V(.001f, 3.6f)); k.Home(); k.Lump(V(1, 0, 1), V(3, .8f, 3.4f), snow, 3, .1f, 13, 5, true); k.Lump(V(.2f, 1.3f, -1.6f), V(1.2f, .35f, 1f), snow, 5, .1f, 10, 4, true); }),
                Prop("PlaneWreck", 14, 50, .9f, .1f, k => { k.At(V(0, .2f, 0), V(17, 0, 12)); var sk = Sn("p_armor", .9f); Hull(k, sk, 11, (2.4f, 0, .55f, .6f), (1f, 0, .62f, .68f), (-1f, .05f, .55f, .62f), (-3.5f, .1f, .34f, .4f), (-6.4f, .16f, .1f, .16f)); foreach (var s in Both) Wing(k, sk, false, (s * .1f, .3f, -5.4f, 1f, .05f), (s * 1.8f, .3f, -5.6f, .7f, .03f)); Wing(k, sk, true, (.2f, 0, -5.2f, 1.3f, .05f), (1.8f, 0, -5.8f, .8f, .03f)); Wing(k, sk, false, (-.4f, -.3f, .9f, 2f, .14f), (-3.2f, -.5f, .7f, 1.6f, .1f)); k.At(V(4, .3f, 1), V(0, 40, 5)); Wing(k, sk, false, (-2.6f, 0, .9f, 1.9f, .13f), (2.8f, 0, .5f, .9f, .05f)); k.Home(); k.Lump(Vector3.zero, V(2.6f, .7f, 2.4f), snow, 7, .1f, 13, 5, true); }),
                Prop("Graves", 7, 30, 1.6f, .3f, k => { for (int i = 0; i < 9; i++) { var p = V(i % 3 * 1.7f - 1.7f, 0, i / 3 * 2.1f - 2); k.At(p, V((i * 7 % 5) - 2, 0, (i * 5 % 9) - 4)); k.Bevel(V(0, .55f, 0), V(.09f, .06f, 1.2f), .015f, bark); k.Tube(V(0, 0, 0), .05f, .045f, 1.15f, 6, bark); k.Tube(V(-.3f, .82f, 0), .042f, .042f, .6f, 6, bark, AlongX); k.Lump(V(0, 0, .75f), V(.45f, .22f, .85f), snow, i, .08f, 10, 4, true); } k.Home(); k.Lump(V(0, 1.12f, .1f), V(.16f, .14f, .18f), M("p_armor"), 2, 0, 10, 5, true); }),
                Prop("Crater", 9, 45, 1.6f, .5f, k => { for (int i = 0; i < 12; i++) { float a = i * .524f; k.Lump(V(Mathf.Cos(a) * 3, 0, Mathf.Sin(a) * 3), V(1.3f, .5f, 1.3f), i % 3 == 0 ? Sn("p_gravel", .7f) : snow, i, .15f, 9, 4, true); } }),
                Prop("Truck", 7.5f, 24, 1.2f, .7f, k => { k.At(V(0, .0f, 0), V(0, 0, 4)); var tarp = Sn("p_tarp", .9f); Slab(k, rust, -.85f, .85f, V(.75f, .8f), V(.75f, 1.95f), V(1.5f, 2f), V(1.85f, 1.45f), V(3.05f, 1.3f), V(3.15f, .75f)); k.Bevel(V(0, .95f, -.9f), V(2.1f, .14f, 3.4f), .03f, rust); foreach (var s in Both) { k.Bevel(V(s * 1.02f, 1.3f, -.9f), V(.05f, .55f, 3.4f), .015f, rust); foreach (var z in new[] { -1.8f, 2.35f }) k.Lathe(V(s * .92f - .11f, .45f, z), 13, M("p_leather"), AlongX, V(.12f, 0), V(.4f, .0f), V(.45f, .04f), V(.45f, .18f), V(.4f, .22f), V(.12f, .22f)); Slab(k, rust, s * .92f - .16f, s * .92f + .16f, V(1.75f, .85f), V(1.95f, 1.05f), V(2.5f, 1.08f), V(3f, .75f), V(2.95f, .72f), V(2.5f, 1.02f), V(1.95f, .99f)); } for (int i = 0; i < 4; i++) k.Pipe(.025f, 5, rust, V(-1.02f, 1.5f, -2.4f + i), V(-.95f, 2.3f, -2.4f + i), V(0, 2.55f, -2.4f + i), V(.95f, 2.3f, -2.4f + i), V(1.02f, 1.5f, -2.4f + i)); k.Loft(new List<Vector3[]> { new[] { V(-.98f, 2.2f, -2.5f), V(0, 2.57f, -2.5f), V(.98f, 2.2f, -2.5f) }, new[] { V(-1f, 1.9f, -1f), V(0, 2.4f, -1.2f), V(1f, 2.25f, -1f) }, new[] { V(-.98f, 2.25f, -.1f), V(0, 2.57f, .1f), V(.98f, 2.2f, 0) } }, tarp); k.Home(); k.Lump(V(0, 1f, -.9f), V(.95f, .35f, 1.6f), snow, 3, .1f, 11, 4, true); k.Lump(V(0, 0, 0), V(1.8f, .3f, 3.4f), snow, 8, .12f, 13, 3, true); }, true),
                Prop("Lamp post", 6.5f, 14, 1.2f, .9f, k => { k.Lathe(V(0, -.2f, 0), 9, Sn("p_blacksteel", .6f), default, V(.16f, 0), V(.14f, .5f), V(.06f, .7f), V(.045f, 4.2f)); k.Pipe(.03f, 6, Sn("p_blacksteel", .6f), V(0, 4f, 0), V(0, 4.5f, 0), V(0, 4.75f, .4f), V(0, 4.65f, .9f)); k.Lathe(V(0, 4.42f, .9f), 10, Sn("p_blacksteel", .6f), default, V(.2f, 0), V(.12f, .14f), V(.04f, .22f)); k.Lump(V(0, 4.4f, .9f), V(.13f, .09f, .13f), M("lamp"), 1, 0, 9, 5); }, true, .95f, 1.05f),
            };
            var post = ga.scenery[^1].prefab; var pp = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(post)); Glow(pp.transform, V(0, 4.36f, .9f), new Color(1f, .8f, .5f), 5.5f, .5f, -1); PrefabUtility.SaveAsPrefabAsset(pp, AssetDatabase.GetAssetPath(post)); PrefabUtility.UnloadPrefabContents(pp);
            ga.groundChunks = Enumerable.Range(0, 3).Select(i => SavePrefab(GroundChunk(i), "Scenery/Ground" + i)).ToArray();
            // Lineside board: the limit for the curve ahead, facing the driver.
            var sb = Obj("Speed board"); Model("Board", sb.transform, k => { k.Tube(V(0, -.3f, .04f), .05f, .045f, 3.1f, 7, Sn("p_bark", .8f)); k.At(V(0, 2.5f, 0), V(-90, 0, 0)); k.Lathe(Vector3.zero, 20, M("ink"), default, V(.52f, -.03f), V(.52f, .01f), V(.45f, .012f)); k.Disc(V(0, .008f, 0), .46f, 20, M("stripe"), true); k.Home(); k.Lump(V(0, 3f, .03f), V(.24f, .07f, .08f), M("p_snow"), 2, .1f, 8, 3, true); k.Lump(Vector3.zero, V(.5f, .18f, .5f), M("p_snow"), 5, .1f, 9, 3, true); });
            var txt = Txt("Limit", sb.transform, V(0, 2.5f, -.04f), .56f, new Color(.08f, .07f, .07f), "50"); _ = txt; ga.speedBoard = SavePrefab(sb, "Scenery/SpeedBoard");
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
            g.AddComponent<MeshFilter>().sharedMesh = m; var gr = g.AddComponent<MeshRenderer>(); gr.sharedMaterial = M("p_ground"); Plain(gr);
            Model("Track", g.transform, k =>
            {
                var bed = Enumerable.Range(0, 9).Select(z => new[] { (-2.5f, -.02f), (-1.9f, .05f), (-1.45f, .1f), (0f, .085f), (1.45f, .1f), (1.9f, .05f), (2.5f, -.02f) }.Select(p => V(p.Item1, p.Item2, z * L / 8)).ToArray()).ToList(); k.Loft(bed, Sn("p_gravel", .35f));
                for (int i = 0; i < 50; i++) k.Bevel(V(0, .085f, .4f + i * .8f), V(2.5f, .11f, .24f), .02f, M("tie"), true); foreach (var x in Both) { k.Box(V(x * .72f, .165f, L / 2), V(.07f, .05f, L), M("rail"), "LRU"); k.Box(V(x * .72f, .14f, L / 2), V(.03f, .06f, L), M("rail"), "LR"); }
                for (int i = 0; i < 8; i++) { float s = i % 2 * 2 - 1; k.Lump(V(s * (1.9f + rng.Next(5) * .1f), -.02f, 2 + i * 4.8f), V(.6f, .16f, 1.4f), M("p_snow"), i + seed * 9, .12f, 9, 3, true); }
                k.At(V(-5.2f, -.3f, 20), V(0, 0, seed * 2.5f - 2.5f)); k.Lathe(Vector3.zero, 8, bark(), default, V(.15f, 0), V(.1f, 7.1f), V(.001f, 7.15f)); foreach (var y in new[] { 6.1f, 6.6f }) { k.Bevel(V(0, y, 0), V(1.7f, .1f, .1f), .015f, bark(), true); foreach (var x in new[] { -.75f, -.4f, .4f, .75f }) k.Lathe(V(x, y + .05f, 0), 7, M("p_linen"), default, V(.02f, 0), V(.045f, .03f), V(.03f, .06f), V(.04f, .09f), V(.001f, .12f)); } k.Home();
                foreach (var x in new[] { -5.95f, -4.45f }) k.Pipe(.014f, 3, M("p_blacksteel"), Enumerable.Range(0, 9).Select(n => V(x, 6.7f - .9f * (1 - Mathf.Pow((n / 8f) * 2 - 1, 2)), -20 + n * 5)).ToArray());
            }, default, default, 4f); return g;
            static Material bark() => Sn("p_bark", .5f);
        }

        // ---- Station -------------------------------------------------------------------------------------------

        static Transform BuildPlatform(Transform game)
        {
            var s = Obj("Station", game).transform; var keep = (train, solids); float top = TrainLayout.PlatformTopY; var fires = new[] { 0f, -4.6f };
            Body("Platform", s, k =>
            {
                Material conc = M("p_concrete"), snow = M("p_snow"), iron = Sn("p_blacksteel", .6f), bark = Sn("p_bark", .8f), brass = M("p_brass");
                k.Box(V(6.4f, top / 2, -5), V(8.8f, top, 38), conc, "LRFB"); k.Quad(V(2f, top, -24), V(9f, 0, 0), V(0, 0, 38), M("p_cobble")); k.Bevel(V(2.17f, top - .01f, -5), V(.44f, .1f, 38.1f), .02f, Sn("p_concrete", .25f)); k.Box(V(2.5f, top + .008f, -5), V(.12f, .014f, 38), M("stripe")); var rng = new System.Random(3);
                for (int i = 0; i < 16; i++) k.Lump(V(4.4f + (i * 37 % 13) * .5f, top - .04f, -22 + i * 2.2f), V(1.5f, .11f, 1f), snow, i, .14f, 12, 3, true);
                // Canopy on iron columns with brackets, half its boards gone
                for (int i = 0; i < 6; i++) { float z = -21 + i * 6.4f; k.Lathe(V(8.9f, top, z), 10, iron, default, V(.2f, 0), V(.2f, .1f), V(.11f, .22f), V(.085f, 3f), V(.15f, 3.25f), V(.15f, 3.4f)); foreach (var x in Both) k.Pipe(.03f, 6, iron, V(8.9f, top + 2.6f, z), V(8.9f + x * .45f, top + 3.0f, z), V(8.9f + x * 1.2f, top + 3.42f, z)); k.Bevel(V(8.9f, top + 3.5f, z), V(3.8f, .16f, .14f), .02f, iron, true); }
                for (int i = 0; i < 9; i++) if (i != 3 && i != 6) { float x = 7.15f + i * .45f; k.Box(V(x, top + 3.66f + (i % 2) * .02f, -5), V(.42f, .05f, 34 - i * 37 % 5), Sn("p_crate", .95f)); } k.Pipe(.05f, 6, iron, V(7f, top + 3.6f, -22), V(7f, top + 3.6f, 12)); for (int i = 0; i < 40; i++) { float h = .12f + (float)rng.NextDouble() * .4f; k.Tube(V(7f, top + 3.56f, -21.5f + i * .83f), .03f, .002f, h, 5, M("p_linen"), V(180, 0, 0), false); }
                // Station house: brick with stone dressings, half of it roofless
                var holes = Enumerable.Range(0, 6).SelectMany(i => new[] { new Rect(1.6f + i * 4.1f, 1.9f, 1.5f, 2.2f), new Rect(1.6f + i * 4.1f, 5f, 1.5f, 1.6f) }).ToArray(); k.Wall(V(11.4f, 0, 12), Vector3.back * 26, 7.2f, .4f, M("p_brick"), M("p_plaster"), holes);
                for (int i = 0; i < 6; i++) { float z = 12 - 2.35f - i * 4.1f; foreach (var (y, h) in new[] { (1.9f, 2.2f), (5f, 1.6f) }) { bool lit = y < 3 && i % 3 == 1; k.Quad(V(11.2f, y, z - .75f), V(0, 0, 1.5f), V(0, h, 0), M(lit ? "lit_window" : "window_ruin"), true); if (lit) foreach (var q in new[] { -.75f, 0, .75f }) k.Box(V(11.18f, y + h / 2, z + q), V(.05f, h, .06f), iron); if (lit) foreach (var q in new[] { 0f, .7f, 1f }) k.Box(V(11.18f, y + h * q, z), V(.05f, .06f, 1.5f), iron); k.Bevel(V(10.96f, y - .08f, z), V(.24f, .14f, 1.9f), .02f, Sn("p_concrete", .9f)); k.Bevel(V(10.98f, y + h + .14f, z), V(.12f, .28f, 1.8f), .02f, Sn("p_concrete", .9f)); } }
                foreach (var y in new[] { 1.3f, 4.6f, 7.2f }) k.Bevel(V(10.95f, y, -1), V(.22f, .2f, 26.2f), .03f, Sn("p_concrete", .9f)); k.Loft(new List<Vector3[]> { new[] { V(10.6f, 7.3f, 12.2f), V(10.6f, 7.3f, -6f), V(10.6f, 7.3f, -9f) }, new[] { V(13.6f, 10.1f, 12.2f), V(13.6f, 10.1f, -4f), V(13.6f, 9.5f, -5f) } }, Sn("p_blacksteel", .95f)); for (int i = 0; i < 6; i++) k.At(V(12.1f, 8.6f, -7f - i * 1.1f), V(0, 0, -47)).Box(Vector3.zero, V(.12f, 4f, .12f), bark); k.Home();
                // Sign, bench, lamps, luggage left behind
                foreach (var x in new[] { 4.6f, 7.4f }) k.Lathe(V(x, top, 12.6f), 8, iron, default, V(.1f, 0), V(.06f, .2f), V(.05f, 3.4f), V(.08f, 3.45f), V(.001f, 3.56f)); k.Bevel(V(6f, top + 2.85f, 12.6f), V(3.0f, .72f, .08f), .02f, M("stripe"), true); k.Bevel(V(6f, top + 3.24f, 12.6f), V(3.1f, .06f, .12f), .015f, iron, true); k.Bevel(V(6f, top + 2.46f, 12.6f), V(3.1f, .06f, .12f), .015f, iron, true);
                foreach (var z in new[] { 5f, -12f }) Scan(k, "painted_wooden_bench", V(10.35f, top, z), V(0, -90, 0), 1.15f); for (int i = 0; i < 6; i++) Scan(k, "vintage_suitcase", V(9.8f - i % 2 * .5f, top + (i < 3 ? 0 : .245f), 8.3f + i % 3 * .7f), V(i < 3 ? 90 : 0, i * 43, 0), .9f); Scan(k, "vintage_suitcase", V(9.4f, top, 9.9f), V(0, 60, 0)); Scan(k, "wooden_crate_01", V(9.9f, top, -8.4f), V(0, 20, 0), 1.2f); Scan(k, "wooden_crate_01", V(9.85f, top + .42f, -8.45f), V(0, -14, 0)); Scan(k, "barrel_03", V(9.9f, top, -7.2f), V(0, 40, 0)); Scan(k, "wooden_crate_02", V(9.6f, top, 2.5f), V(0, 100, 0));
                foreach (var z in fires) { Scan(k, "barrel_03", V(7.2f, top, z), V(0, z * 30, 0), .92f); k.Lump(V(7.2f, top + .84f, z), V(.24f, .07f, .24f), M("p_ember"), 4, .2f, 11, 4, true); for (int i = 0; i < 4; i++) k.At(V(7.2f, top + .82f, z), V(24, i * 97, 0)).Bevel(V(0, .06f, 0), V(.07f, .05f, .6f), .012f, M("p_bark")); k.Home(); }
                foreach (var z in new[] { 9f, -9.5f }) { k.Lathe(V(3.2f, top, z), 9, iron, default, V(.16f, 0), V(.14f, .4f), V(.06f, .55f), V(.045f, 3.1f)); k.Lathe(V(3.2f, top + 3.42f, z), 10, iron, default, V(.24f, 0), V(.1f, .16f), V(.03f, .2f), V(.001f, .3f)); foreach (var a in new[] { 45f, 135f, 225f, 315f }) k.Pipe(.01f, 4, iron, V(3.2f + Mathf.Cos(a * Mathf.Deg2Rad) * .1f, top + 3.08f, z + Mathf.Sin(a * Mathf.Deg2Rad) * .1f), V(3.2f + Mathf.Cos(a * Mathf.Deg2Rad) * .17f, top + 3.44f, z + Mathf.Sin(a * Mathf.Deg2Rad) * .17f)); k.Lump(V(3.2f, top + 3.25f, z), V(.085f, .12f, .085f), M("lamp"), 1, 0, 9, 6); }
            }, default, default);
            var sol = Obj("Colliders", s).transform; solids = sol; Solid(V(6.4f, top / 2 - .01f, -5), V(8.9f, top, 38)); Solid(V(11.4f, 4, -1), V(.5f, 8, 40)); Solid(V(6.4f, top + 1, 14.1f), V(9, 2, .2f)); Solid(V(6.4f, top + 1, -24.1f), V(9, 2, .2f)); foreach (var z in fires) Solid(V(7.2f, top + .4f, z), V(.52f, .8f, .52f));
            foreach (var z in fires) { Particles("Barrel fire", s, V(7.2f, top + .95f, z), M("fx_fire"), 26, .75f, .62f, V(-.2f, .8f, -.2f), V(.2f, 1.9f, .2f), new Color(1f, .5f, .15f, .6f), .2f, .16f, false); Particles("Barrel smoke", s, V(7.2f, top + 1.7f, z), M("fx_smoke_out"), 5, 3f, 1.3f, V(-.2f, .8f, -.2f), V(.7f, 1.7f, .2f), new Color(.12f, .11f, .11f, .4f), 2.2f, .1f, false); Lamp(s, V(7.2f, top + 1.4f, z), new Color(1f, .58f, .28f), 1.6f, 7.5f, -1, .3f, 3.4f); Heat(s, V(7.2f, top + .6f, z), 4.6f, 7f).name = "Barrel heat"; }
            foreach (var z in new[] { 9f, -9.5f }) Lamp(s, V(3.2f, top + 3.2f, z), new Color(1f, .82f, .58f), 1.35f, 9f, -1, .1f, 4.2f);
            Txt("Station name", s, V(6f, top + 2.85f, 12.55f), .5f, new Color(.1f, .09f, .09f), "BAHNHOF", print: true); var nameBoard = s.Find("Station name").gameObject.AddComponent<StationSign>(); nameBoard.text = nameBoard.GetComponent<WorldText>();
            train = s; var t = Station<ServingTable>("Serving table", V(3.55f, top, -6.5f), V(0, .5f, 0), V(1f, 1.1f, 2.3f)); Model("Table", t.transform, k => { for (int i = 0; i < 4; i++) k.Bevel(V(-.36f + i * .24f, .85f, 0), V(.22f, .045f, 2.2f), .008f, M("p_crate")); foreach (var z in new[] { -.85f, .85f }) { foreach (var x in Both) k.Pipe(.028f, 5, M("p_oak"), V(x * .42f, 0, z), V(-x * .3f, .83f, z)); k.Bevel(V(0, .8f, z), V(.8f, .05f, .07f), .008f, M("p_oak"), true); } k.Pipe(.025f, 5, M("p_oak"), V(0, .42f, -.85f), V(0, .42f, .85f)); var cloth = Enumerable.Range(0, 15).Select(i => V(-.49f - .02f * Mathf.Sin(i * 1.3f), 0, -1.08f + i * .154f)).ToArray(); k.Loft(new List<Vector3[]> { cloth.Select(p => V(-.2f, .876f, p.z)).ToArray(), cloth.Select(p => V(-.475f, .876f, p.z)).ToArray(), cloth.Select(p => V(p.x, .7f, p.z)).ToArray(), cloth.Select(p => V(p.x * 1.02f, .52f + .02f * Mathf.Sin(p.z * 9), p.z)).ToArray() }, M("p_linen")); });
            t.bowls = Enumerable.Range(0, 14).Select(i => { var b = Put((int)ItemId.Meal, t.transform, V(-.2f + i % 2 * .4f, .878f, -.9f + i / 2 * .3f), V(0, i * 77, 0)); b.SetActive(false); return b; }).ToArray();
            Obj("Crowd", s).AddComponent<CrowdView>(); (train, solids) = keep; return s;
        }

        // ---- Scene ---------------------------------------------------------------------------------------------

        static void BuildScene()
        {
            // The scene has to be in the build list before its network ids are generated.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); Directory.CreateDirectory(Root + "Scenes"); EditorSceneManager.SaveScene(scene, ScenePath); ProjectSetup.AddSceneToBuild();
            ga.skyMaterial = M("sky"); ga.backdropMaterial = M("backdrop"); ga.particleAlpha = M("fx_bit"); ga.particleAdd = M("fx_line"); ga.particleSnow = M("fx_flake"); ga.particlePuff = M("fx_alpha"); ga.particleHaze = M("fx_haze"); ga.particleFire = M("fx_fire"); ga.particleFlash = M("fx_flash"); ga.particleHalo = M("fx_halo"); ga.worldText = M("world_text"); ga.retroUi = M("retro_ui"); EditorUtility.SetDirty(ga);

            var listPath = Root + "Resources/NetworkPrefabs.asset"; var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(listPath); if (list == null) { list = ScriptableObject.CreateInstance<NetworkPrefabsList>(); AssetDatabase.CreateAsset(list, listPath); }
            foreach (var old in list.PrefabList.ToArray()) list.Remove(old); foreach (var p in new[] { ga.playerPrefab, ga.worldItemPrefab }.Concat(ga.enemyPrefabs)) list.Add(new NetworkPrefab { Prefab = p }); EditorUtility.SetDirty(list);
            foreach (var p in new[] { ga.playerPrefab, ga.worldItemPrefab }.Concat(ga.enemyPrefabs)) StampNetworkId(p);
            var net = Obj("Network"); var nm = net.AddComponent<NetworkManager>(); var utp = net.AddComponent<UnityTransport>(); nm.NetworkConfig = new NetworkConfig { NetworkTransport = utp, PlayerPrefab = ga.playerPrefab, ConnectionApproval = true, TickRate = 30, EnableSceneManagement = true }; nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list); nm.RunInBackground = true; net.AddComponent<Session>();

            var view = Obj("View"); var camGo = Obj("Camera", view.transform); camGo.tag = "MainCamera"; var cam = camGo.AddComponent<Camera>(); cam.nearClipPlane = .05f; cam.farClipPlane = 600; cam.fieldOfView = 70; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.gray; cam.allowMSAA = false; camGo.AddComponent<AudioListener>(); var data = camGo.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = false; data.renderShadows = false; data.requiresColorOption = CameraOverrideOption.Off; data.requiresDepthOption = CameraOverrideOption.Off; camGo.AddComponent<RetroCamera>();
            camGo.AddComponent<ViewModel>();
            var blank = Obj("Screen camera", view.transform).AddComponent<Camera>(); blank.cullingMask = 0; blank.clearFlags = CameraClearFlags.SolidColor; blank.backgroundColor = Color.black; blank.depth = 10; blank.gameObject.AddComponent<UniversalAdditionalCameraData>();

            var game = Obj("Game"); game.AddComponent<NetworkObject>(); game.AddComponent<GameManager>(); BuildTrain(game.transform); var station = BuildPlatform(game.transform);
            var bar = Obj("Barricade", game.transform); var bc = bar.AddComponent<Barricade>(); bc.visual = Model("Logs", bar.transform, k => { for (int i = 0; i < 6; i++) k.At(V(0, .32f + i / 3 * .5f, -.6f + i % 3 * .6f + i / 3 * .2f), V(0, i * 5 - 12, 0)).Lathe(V(-2.6f, 0, 0), 10, Sn("p_bark", .9f), AlongX, V(.001f, 0), V(.27f, 0), V(.29f, .3f), V(.25f, 5.2f), V(.001f, 5.2f)); foreach (var x in new[] { -1.6f, 1.7f }) foreach (var e in new[] { V(45, 20, 0), V(-45, 20, 0), V(0, 20, 50) }) { k.At(V(x, 1.1f, -.8f), e); foreach (var s in Both) k.Box(V(s * .06f, 0, 0), V(.02f, 2.1f, .13f), M("wreck")); k.Box(Vector3.zero, V(.12f, 2.1f, .02f), M("wreck")); } k.Home(); foreach (var y in new[] { .7f, 1.2f }) Rope(k, M("p_rust"), .012f, V(-2.4f, y, -1f), V(2.4f, y + .1f, -1f), .1f, 9); k.Lump(V(0, 0, 0), V(3f, .3f, 1.4f), M("p_snow"), 3, .12f, 13, 3, true); }); bc.blocker = Col(bar, new Vector3(0, .8f, 0), new Vector3(5f, 1.7f, 2.2f)); bc.usePoint = Obj("UsePoint", bar.transform, new Vector3(0, .8f, -1f)).transform; bc.visual.SetActive(false);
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
