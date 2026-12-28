using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CookingTrain.EditorTools
{
    /// <summary>The outside of the train: the streamlined engine, the carriage shells, the gangways and the running gear.</summary>
    public static partial class GameBuilder
    {
        const float FY = TrainLayout.FloorY, HW = TrainLayout.HalfW, RoomH = TrainLayout.CeilY - TrainLayout.FloorY, Out = HW + .1f, CeilTop = TrainLayout.CeilY;
        static Transform train, solids; static GameObject panes;

        static T Station<T>(string name, Vector3 pos, Vector3 colCenter, Vector3 colSize, bool trigger = false, Vector3 euler = default) where T : Interactable
        {
            var g = Obj(name, train, pos, euler); Col(g, colCenter, colSize, trigger); var s = g.AddComponent<T>(); var u = Obj("UsePoint", g.transform, colCenter); s.usePoint = u.transform; return s;
        }
        static void Solid(Vector3 c, Vector3 s) => Col(solids.gameObject, c, s);

        /// <summary>Thick box colliders matching MeshKit.Wall, so bullets and snow pass through the window openings and nobody slips through a wall.</summary>
        static void WallSolid(Vector3 o, Vector3 a, float height, float thick, params Rect[] holes)
        {
            float len = a.magnitude; var dir = a / len; var nrm = Vector3.Cross(Vector3.up, dir); var xs = new SortedSet<float> { 0, len }; foreach (var h in holes) { xs.Add(h.xMin); xs.Add(h.xMax); } var X = xs.ToArray();
            for (int i = 0; i < X.Length - 1; i++)
            {
                float mid = (X[i] + X[i + 1]) / 2, w = X[i + 1] - X[i]; var over = holes.Where(h => mid > h.xMin && mid < h.xMax).ToArray();
                void Part(float y0, float y1) { if (y1 - y0 < .01f) return; var c = o + dir * mid + nrm * (thick / 2) + Vector3.up * ((y0 + y1) / 2); Solid(c, V(Mathf.Abs(dir.x) * w + Mathf.Abs(nrm.x) * thick, y1 - y0, Mathf.Abs(dir.z) * w + Mathf.Abs(nrm.z) * thick)); }
                if (over.Length == 0) Part(0, height); else { Part(0, over[0].yMin); Part(over[0].yMax, height); }
            }
        }

        // ---- Carriages -----------------------------------------------------------------------------------------

        /// <summary>Roof section from the right eave over the top to the left one.</summary>
        static readonly Vector2[] RoofLine = MirrorLine(V(1.8f, 3.9f), V(1.755f, 4.03f), V(1.62f, 4.14f), V(1.4f, 4.235f), V(1.1f, 4.31f), V(.6f, 4.36f), V(0, 4.38f));
        static Vector2[] MirrorLine(params Vector2[] half) => half.Concat(half.Reverse().Skip(1).Select(p => V(-p.x, p.y))).ToArray();
        static Vector3[] At(Vector2[] line, float z, float scale = 1f) => line.Select(p => V(p.x * scale, CeilTop + (p.y - CeilTop) * scale, z)).ToArray();
        static List<Vector3[]> Along(float z0, float z1, float step, Func<float, Vector3[]> row) { int n = Mathf.Max(1, Mathf.CeilToInt((z1 - z0) / step)); return Enumerable.Range(0, n + 1).Select(i => row(Mathf.Lerp(z0, z1, i / (float)n))).ToList(); }

        const float WinLo = .95f, WinHi = 2.02f;
        /// <summary>One carriage: riveted steel outside, lined inside, with a coved ceiling. Window centres are given in train z.</summary>
        static void CarBody(MeshKit k, MeshKit glass, int car, string inside, string trim, string floor, string ceiling, float[] left, float[] right, bool frontDoor, bool rearDoor, float winW = 1.1f)
        {
            float z0 = TrainLayout.CarZ0[car], z1 = TrainLayout.CarZ1[car], len = z1 - z0, zc = (z0 + z1) / 2; const float T = .1f; Material mo = Sn("p_hull", .5f), mi = M(inside), mt = M(trim), dark = Sn("p_hull_dark", .5f), brass = M("p_brass");
            Rect Win(float along) => new(along - winW / 2, WinLo, winW, WinHi - WinLo); var door = new Rect(HW - .55f, 0, 1.1f, 2.1f);
            void Side(Vector3 o, Vector3 a, Rect[] holes) { k.Wall(o, a, RoomH, T, mo, mi, holes); WallSolid(o, a, RoomH, T, holes); }
            Side(V(HW, FY, z0), V(0, 0, len), right.Select(z => Win(z - z0)).ToArray()); Side(V(-HW, FY, z1), V(0, 0, -len), left.Select(z => Win(z1 - z)).ToArray());
            Side(V(HW, FY, z1), V(-2 * HW, 0, 0), frontDoor ? new[] { door } : Array.Empty<Rect>()); Side(V(-HW, FY, z0), V(2 * HW, 0, 0), rearDoor ? new[] { door } : Array.Empty<Rect>());
            foreach (var x in Both) foreach (var z in new[] { z0 - T / 2, z1 + T / 2 }) k.Tube(V(x * (HW + T / 2), FY - .1f, z), .071f, .071f, RoomH + .1f, 8, mo);
            // Floor, coved ceiling with ribs
            k.Quad(V(-HW, FY, z0), V(2 * HW, 0, 0), V(0, 0, len), M(floor));
            var cove = MirrorLine(V(HW, 3.5f), V(1.66f, 3.64f), V(1.56f, 3.75f), V(1.42f, 3.83f), V(1.2f, 3.87f), V(.6f, 3.895f), V(0, 3.9f)).Reverse().ToArray(); k.Loft(Along(z0, z1, 1f, z => At(cove, z)), M(ceiling));
            for (float z = z0 + 1.2f; z < z1 - .4f; z += 1.6f) k.Loft(new List<Vector3[]> { cove.Select(p => V(p.x, p.y, z - .04f)).ToArray(), cove.Select(p => V(p.x * .985f, p.y - .035f, z - .035f)).ToArray(), cove.Select(p => V(p.x * .985f, p.y - .035f, z + .035f)).ToArray(), cove.Select(p => V(p.x, p.y, z + .04f)).ToArray() }, mt);
            foreach (var x in Both) k.Bevel(V(x * (HW - .025f), 3.49f, zc), V(.05f, .07f, len), .015f, mt);
            // Roof, with a lip hanging over each end
            k.Loft(Along(z0 - .42f, z1 + .42f, .8f, z => At(RoofLine, z)), mo); foreach (var (z, zi) in new[] { (z0 - .42f, z0 - .1f), (z1 + .42f, z1 + .1f) }) { k.Loft(new List<Vector3[]> { At(RoofLine, z), At(RoofLine, z, .965f), At(RoofLine, zi, .965f) }, dark); k.Loft(new List<Vector3[]> { At(RoofLine, zi, .97f), RoofLine.Select(p => V(p.x, CeilTop - .02f, zi)).ToArray() }, dark); }
            for (float z = z0 + 1.7f; z < z1 - 1f; z += 3.1f) { k.Bevel(V(0, 4.42f, z), V(.34f, .16f, .5f), .05f, dark); foreach (var x in Both) k.Box(V(x * .175f, 4.43f, z), V(.01f, .07f, .36f), M("cast")); }
            // Skirts that run low over the wheels, and the bright line along the waist
            foreach (var x in Both)
            {
                k.Loft(new List<Vector3[]> { SkirtRow(x, z0 - .1f), SkirtRow(x, zc), SkirtRow(x, z1 + .1f) }, dark, false, x > 0); k.Bevel(V(x * (Out + .015f), FY + .82f, zc), V(.045f, .07f, len + .2f), .015f, dark); k.Bevel(V(x * (Out + .015f), FY + 2.16f, zc), V(.05f, .045f, len + .2f), .012f, dark); k.Bevel(V(x * (Out + .01f), FY + .02f, zc), V(.05f, .09f, len + .2f), .015f, dark);
            }
            k.Box(V(0, FY - .2f, zc), V(3.5f, .38f, len + .2f), M("p_iron"), "LRFBD"); k.Box(V(0, .75f, zc), V(1.1f, .34f, len - 1), M("p_iron")); for (float z = z0 + 2.4f; z < z1 - 2; z += 2.6f) k.Tube(V(-.95f, .72f, z), .2f, .2f, 1.3f, 9, M("p_iron"), AlongZ);
            foreach (var (zs, x) in left.Select(z => (z, -1f)).Concat(right.Select(z => (z, 1f)))) Window(k, glass, x, zs, winW, mt);
            Solid(V(0, FY - .3f, zc), V(3.6f, .6f, len + .2f)); Solid(V(0, CeilTop + .2f, zc), V(3.3f, .4f, len + .8f));
        }
        static Vector3[] SkirtRow(float x, float z) => new[] { V(x * Out, FY + .02f, z), V(x * (Out + .005f), .95f, z), V(x * (Out - .03f), .6f, z), V(x * (Out - .16f), .5f, z), V(x * (Out - .18f), .54f, z), V(x * (Out - .06f), .64f, z), V(x * (Out - .035f), FY - .02f, z) };

        /// <summary>Brass sash, timber casing, and a pair of small lights along the top.</summary>
        static void Window(MeshKit k, MeshKit glass, float x, float z, float w, Material casing)
        {
            float y0 = FY + WinLo, y1 = FY + WinHi, h = y1 - y0, yc = (y0 + y1) / 2, cx = x * (HW + .05f), bar = y0 + h * .7f; var brass = M("p_brass");
            foreach (var y in new[] { y0 + .02f, y1 - .02f, bar }) k.Bevel(V(cx, y, z), V(.05f, .04f, w), .01f, brass); foreach (var s in Both) k.Bevel(V(cx, yc, z + s * (w / 2 - .02f)), V(.05f, h, .04f), .01f, brass); k.Box(V(cx, (bar + y1) / 2, z), V(.04f, y1 - bar, .03f), brass);
            float ix = x * (HW - .018f); foreach (var y in new[] { y0 - .045f, y1 + .045f }) k.Bevel(V(ix, y, z), V(.05f, .09f, w + .2f), .012f, casing); foreach (var s in Both) k.Bevel(V(ix, yc, z + s * (w / 2 + .05f)), V(.045f, h + .02f, .1f), .012f, casing); k.Bevel(V(x * (HW - .05f), y0 - .02f, z), V(.12f, .03f, w + .16f), .01f, casing);
            float ox = x * (Out + .012f); foreach (var y in new[] { y0 - .03f, y1 + .03f }) k.Bevel(V(ox, y, z), V(.04f, .06f, w + .12f), .012f, Sn("p_hull_dark", .8f)); foreach (var s in Both) k.Bevel(V(ox, yc, z + s * (w / 2 + .03f)), V(.04f, h, .06f), .012f, M("p_hull_dark"));
            Col(panes, V(cx, yc, z), V(.04f, h, w)); glass.Quad(V(cx, y0 + .02f, z - w / 2), V(0, 0, w), V(0, bar - y0, 0), M("glass"), true); foreach (var s in new[] { 0f, .5f }) glass.Quad(V(cx, bar, z - w / 2 + s * w), V(0, 0, w / 2), V(0, y1 - bar, 0), M("glass"), true);
        }

        /// <summary>Panelled dado along a side wall (x = -1 or 1), with a rail on top.</summary>
        static void Dado(MeshKit k, float x, float z0, float z1, float h = .84f, string panel = "p_panel", string rail = "p_mahogany")
        {
            int n = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / .62f)); float w = (z1 - z0) / n, px = x * (HW - .014f); for (int i = 0; i < n; i++) { float a = z0 + i * w; if (x < 0) k.Quad(V(px, FY + .09f, a), V(0, 0, w), V(0, h - .09f, 0), M(panel), true); else k.Quad(V(px, FY + .09f, a + w), V(0, 0, -w), V(0, h - .09f, 0), M(panel), true); }
            float zc = (z0 + z1) / 2; k.Bevel(V(x * (HW - .025f), FY + .05f, zc), V(.05f, .1f, z1 - z0), .015f, M(rail)); k.Bevel(V(x * (HW - .025f), FY + h + .02f, zc), V(.06f, .05f, z1 - z0), .015f, M(rail));
        }

        // ---- Running gear --------------------------------------------------------------------------------------

        static readonly List<Transform> wheels = new(), rods = new(); static readonly List<float> radii = new();
        static void Wheel(float x, float z, float r, bool spokes)
        {
            float s = Mathf.Sign(x); var w = Model("Wheel", train, k =>
            {
                Material rim = M("p_steel"), cast = M("p_iron"); k.At(default, V(0, 0, s > 0 ? -90 : 90)); // now local +Y points away from the train
                k.Lathe(default, spokes ? 22 : 16, rim, default, V(r - .1f, .065f), V(r, .065f), V(r, -.04f), V(r + .045f, -.05f), V(r + .045f, -.085f), V(r - .1f, -.085f), V(r - .1f, .065f)); k.Lathe(default, 10, cast, default, V(.001f, .12f), V(.1f, .12f), V(.13f, .08f), V(.14f, -.09f), V(.001f, -.09f));
                if (spokes) { for (int i = 0; i < 11; i++) k.At(default, V(i * 360f / 11, 0, 0)).Loft(new List<Vector3[]> { Spoke(.1f, .05f, .05f), Spoke(r - .08f, .032f, .035f) }, M("red"), true); k.Home(); k.At(default, V(8, 0, 0)).Loft(new List<Vector3[]> { Enumerable.Range(0, 9).Select(i => { float a = Mathf.Lerp(215, 325, i / 8f) * Mathf.Deg2Rad; return V(s * .055f, Mathf.Sin(a) * (r - .09f), Mathf.Cos(a) * (r - .09f)); }).ToArray(), Enumerable.Range(0, 9).Select(i => V(s * .055f, -(r - .3f), Mathf.Lerp(-.36f, .36f, i / 8f) * 1.2f)).ToArray() }, M("red")); k.Home(); k.Tube(V(0, 0, .32f), .06f, .06f, .2f, 8, rim, V(0, 0, -90 * s)); }
                else k.Lathe(default, 14, cast, default, V(.12f, .03f), V(r - .2f, -.02f), V(r - .08f, .02f)); k.Home();
            }, V(x, .185f + r, z));
            wheels.Add(w.transform); radii.Add(r);
        }
        static Vector3[] Spoke(float y, float hx, float hz) => new[] { V(-hx, y, 0), V(0, y, hz), V(hx, y, 0), V(0, y, -hz) };

        static void Bogie(MeshKit k, float z)
        {
            foreach (var x in Both) { Slab(k, M("p_iron"), x * .92f, x * 1.0f, V(z - 1f, .62f), V(z - .75f, .74f), V(z - .3f, .7f), V(z, .86f), V(z + .3f, .7f), V(z + .75f, .74f), V(z + 1f, .62f), V(z + .75f, .46f), V(z + .3f, .54f), V(z, .44f), V(z - .3f, .54f), V(z - .75f, .46f)); foreach (var o in new[] { -.5f, .5f }) { k.Bevel(V(x * 1.02f, .6f, z + o), V(.12f, .2f, .22f), .04f, M("cast")); k.Tube(V(x * 1.0f, .68f, z + o * .2f), .07f, .07f, .16f, 8, M("cast")); } }
            foreach (var o in new[] { -.5f, .5f }) k.Tube(V(-.7f, .605f, z + o), .06f, .06f, 1.4f, 8, M("p_iron"), AlongX); k.Bevel(V(0, .66f, z), V(1.9f, .16f, .34f), .04f, M("p_iron"), true);
        }

        // ---- Doors, breaches -----------------------------------------------------------------------------------

        static void DoorAt(float z, int car, bool outwardForward)
        {
            float o = outwardForward ? 1 : -1; var d = Obj("Door " + TrainLayout.CarNames[car] + (outwardForward ? " front" : " rear"), train, V(0, FY, z)); var door = d.AddComponent<Door>(); door.car = car;
            var block = Col(d, V(0, 1.05f, o * .06f), V(1.1f, 2.1f, .1f)); door.blocker = block; door.usePoint = Obj("UsePoint", d.transform, V(0, 1.1f, 0)).transform;
            var p = Obj("Panel", d.transform); Model("PanelMesh", p.transform, k =>
            {
                Material paint = M("door_paint"), brass = M("p_brass"), steel = M("p_steel"); foreach (var s in Both) { k.Quad(V(-s * .58f, .02f, s * .024f), V(s * 1.16f, 0, 0), V(0, 1.12f, 0), M("p_door"), true); }
                foreach (var x in Both) { k.Box(V(x * .43f, 1.62f, 0), V(.3f, .96f, .048f), paint); k.Box(V(x * .575f, .57f, 0), V(.012f, 1.12f, .048f), paint); } k.Box(V(0, 2.02f, 0), V(.56f, .17f, .048f), paint); k.Box(V(0, 1.17f, 0), V(.56f, .07f, .048f), paint); k.Box(V(0, .01f, 0), V(1.16f, .02f, .05f), steel);
                foreach (var y in new[] { 1.215f, 1.925f }) k.Bevel(V(0, y, 0), V(.62f, .035f, .07f), .012f, brass, true); foreach (var x in Both) k.Bevel(V(x * .29f, 1.57f, 0), V(.035f, .72f, .07f), .012f, brass); k.Quad(V(-.28f, 1.21f, 0), V(.56f, 0, 0), V(0, .72f, 0), M("glass"), true);
                foreach (var s in Both) { k.Bevel(V(-.45f, 1.05f, s * .03f), V(.09f, .32f, .014f), .01f, steel); k.Pipe(.013f, 6, steel, V(-.45f, .94f, s * .035f), V(-.45f, .95f, s * .085f), V(-.45f, 1.15f, s * .085f), V(-.45f, 1.16f, s * .035f)); }
            }, V(0, 0, o * .14f)); Col(p, V(0, 1.05f, o * .14f), V(1.16f, 2.1f, .06f), true); door.panel = p.transform;
            Model("Track", d.transform, k => { k.Bevel(V(.5f, 2.16f, o * .15f), V(2.2f, .06f, .07f), .015f, M("p_steel"), true); foreach (var x in Both) k.Bevel(V(x * .6f, 1.05f, -o * .012f), V(.1f, 2.14f, .04f), .012f, M(car == TrainLayout.Engine ? "p_blacksteel" : "p_mahogany")); k.Bevel(V(0, 2.15f, -o * .012f), V(1.3f, .1f, .04f), .012f, M(car == TrainLayout.Engine ? "p_blacksteel" : "p_mahogany"), true); });
            // Handles on both sides of the wall, so an open door can be closed from inside.
            foreach (var s in Both) { float hz = s > 0 ? (o > 0 ? .13f : .03f) : (o > 0 ? -.03f : -.13f); var h = Model("Handle", d.transform, k => { k.Bevel(default, V(.13f, .3f, .03f), .01f, M("p_brass")); k.Pipe(.015f, 6, M("p_steel"), V(0, -.1f, s * .01f), V(0, -.09f, s * .07f), V(0, .09f, s * .07f), V(0, .1f, s * .01f)); }, V(-.76f, 1.2f, hz)); Col(h, Vector3.zero, V(.3f, .45f, .16f), true); }
        }

        static void BreachAt(int car, Vector3 pos, float side)
        {
            var g = Obj("Breach " + TrainLayout.CarNames[car], train, pos, V(0, side > 0 ? -90 : 90, 0)); var b = g.AddComponent<Breach>(); b.car = car; Col(g, V(0, 0, .1f), V(.95f, .95f, .35f), true); b.usePoint = g.transform;
            b.hole = Model("Hole", g.transform, k =>
            {
                k.Quad(V(.5f, -.5f, .02f), V(-1, 0, 0), V(0, 1, 0), M("hole"), true); k.Quad(V(-.5f, -.5f, -.125f), V(1, 0, 0), V(0, 1, 0), M("hole"), true); var g2 = new System.Random(5);
                for (int i = 0; i < 9; i++) { float a = i * .698f, r = .33f; k.At(V(Mathf.Cos(a) * r, Mathf.Sin(a) * r, .04f), V(0, 0, a * Mathf.Rad2Deg)).Loft(new List<Vector3[]> { new[] { V(.05f, -.1f, 0), V(.05f, .1f, 0) }, new[] { V(-.02f, -.05f, .07f), V(-.02f, .06f, .09f) }, new[] { V(-.03f - (float)g2.NextDouble() * .06f, .01f, .19f), V(-.03f, .02f, .19f) } }, M("p_blacksteel")); } k.Home();
            });
            b.patch = Model("Patch", g.transform, k => { foreach (var (y, a) in new[] { (-.26f, 7f), (0f, -5f), (.25f, 4f) }) { k.At(V(0, y, .035f), V(0, 0, a)).Bevel(Vector3.zero, V(1.02f, .2f, .035f), .008f, M("p_crate"), true); foreach (var x in Both) k.Tube(V(x * .45f, .04f, -.025f), .012f, .012f, .012f, 6, M("p_steel"), AlongZ); } k.At(V(0, 0, .062f), V(0, 0, 62)).Bevel(Vector3.zero, V(.9f, .1f, .03f), .008f, M("p_crate"), true); k.Home(); });
            b.snow = Particles("Blown snow", g.transform, V(0, 0, .1f), M("fx_flake_in"), 90, .9f, .05f, V(-side * 4.4f, -1.6f, -1), V(-side * 1.6f, .3f, 1), new Color(.95f, .97f, 1f, .95f), 1f, .25f); var e = b.snow.emission; e.enabled = false; b.hole.SetActive(false); b.patch.SetActive(false);
        }

        // ---- Assembly ------------------------------------------------------------------------------------------

        static GameObject keepOff;
        /// <summary>Nobody can stand on a counter, crate or bunk: the ceiling curves down there and would hold them. Hands, items and bullets pass.</summary>
        static void KeepOffFurniture()
        {
            Col(keepOff, V(1.35f, FY + 1.35f, -16.37f), V(.7f, 2.7f, 1.26f)); // luggage stacked in the corner
            Col(keepOff, V(1.42f, FY + 1.35f, 10.13f), V(.6f, 2.7f, 1.54f)); // between the driver's seat and the brake
            foreach (var b in train.GetComponentsInChildren<BoxCollider>(true))
            {
                if (b.isTrigger || b.gameObject == keepOff || b.gameObject == panes) continue; Vector3 c = b.transform.TransformPoint(b.center), s = b.transform.TransformVector(b.size); s = V(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)); float top = c.y + s.y / 2;
                if (TrainLayout.CarAt(V(0, FY + 1, c.z)) < 0 || Mathf.Abs(c.x) < .5f || top < FY + .5f || top > FY + 1.95f || s.x < .2f) continue;
                Col(keepOff, V(c.x, (top + TrainLayout.CeilY) / 2, c.z), V(s.x, TrainLayout.CeilY - top, s.z));
            }
        }

        static void BuildTrain(Transform game)
        {
            train = Obj("Train", game).transform; solids = Obj("Colliders", train).transform; panes = Obj("Panes", train); panes.layer = 2; // glass stops people and falling things, not bullets
            keepOff = Obj(Footing.KeepOff, train); keepOff.layer = 2; // stops people only
             wheels.Clear(); rods.Clear(); radii.Clear(); var glass = new MeshKit();
            BuildLocomotive(); BuildCab(glass); BuildKitchen(glass); BuildSleeper(glass); KeepOffFurniture(); BuildGaps();
            var g = Obj("Glass", train); g.AddComponent<MeshFilter>().sharedMesh = SaveMesh(glass.Build("Train_Glass", out var ms), "Train_Glass"); var gr = g.AddComponent<MeshRenderer>(); gr.sharedMaterials = ms; Plain(gr);
            float[] bogies = { -15.4f, -8.6f, -3.4f, 3.4f, 9.4f }; Model("Bogies", train, k => { foreach (var z in bogies) Bogie(k, z); foreach (var z in new[] { 13f, 14.75f, 16.5f }) k.Tube(V(-.8f, .935f, z), .09f, .09f, 1.6f, 8, M("p_iron"), AlongX); k.Tube(V(-.8f, .56f, 18.6f), .06f, .06f, 1.6f, 8, M("p_iron"), AlongX); });
            foreach (var z in bogies) foreach (var x in Both) { Wheel(x * .74f, z - .5f, .42f, false); Wheel(x * .74f, z + .5f, .42f, false); }
            foreach (var x in Both) { foreach (var z in new[] { 13f, 14.75f, 16.5f }) Wheel(x * 1.3f, z, .75f, true); Wheel(x * .95f, 18.6f, .38f, false); rods.Add(Model("Rod", train, k => { k.Bevel(Vector3.zero, V(.06f, .12f, 3.6f), .015f, M("bright")); foreach (var z in new[] { -1.75f, 0, 1.75f }) k.Lathe(V(-.05f, 0, z), 10, M("bright"), AlongX, V(.001f, 0), V(.12f, 0), V(.12f, .1f), V(.05f, .12f), V(.001f, .12f)); }, V(x * 1.52f, .935f, 14.75f)).transform); }
            var fx = train.gameObject.AddComponent<TrainFx>(); fx.wheels = wheels.ToArray(); fx.radii = radii.ToArray(); fx.rods = rods.ToArray(); fx.chimney = Particles("Chimney smoke", train, V(0, 4.75f, 17.2f), M("fx_smoke_out"), 26, 3.4f, 2.6f, V(-.4f, 1.6f, -11), V(.4f, 3f, -9), new Color(.17f, .16f, .17f, .72f), 2.4f, .22f, true, true, 260);
        }

        // Shroud levels: the section where it leaves the cab, and the same line at the nose with how far forward it reaches.
        static readonly (float w0, float y0, float w1, float y1, float nose)[] Shroud =
        {
            (1.80f, .55f, 1.87f, .50f, 20.95f), (1.80f, 1.2f, 1.87f, 1.2f, 20.86f), (1.80f, 1.95f, 1.83f, 1.95f, 20.70f), (1.80f, 2.5f, 1.78f, 2.5f, 20.54f), (1.80f, 3.1f, 1.70f, 3.05f, 20.36f), (1.80f, 3.5f, 1.64f, 3.42f, 20.22f), (1.80f, 3.9f, 1.55f, 3.72f, 20.02f),
            (1.62f, 4.14f, 1.32f, 3.94f, 19.66f), (1.4f, 4.235f, 1.08f, 4.05f, 19.3f), (1.1f, 4.31f, .8f, 4.14f, 18.9f), (.6f, 4.36f, .42f, 4.2f, 18.3f), (.01f, 4.38f, .01f, 4.22f, 17.7f)
        };
        const float Shoulder = 17.4f, CabFront = 12.1f; const int NoseSteps = 13;
        /// <summary>A line of the shroud from the right side, round the nose, to the left side.</summary>
        static Vector3[] ShroudRow(float level, bool noseOnly = false, float push = 0)
        {
            int i = Mathf.Clamp((int)level, 0, Shroud.Length - 2); float f = level - i; var a = Shroud[i]; var b = Shroud[i + 1]; float w0 = Mathf.Lerp(a.w0, b.w0, f) + push, y0 = Mathf.Lerp(a.y0, b.y0, f), w1 = Mathf.Lerp(a.w1, b.w1, f) + push, y1 = Mathf.Lerp(a.y1, b.y1, f), n = Mathf.Lerp(a.nose, b.nose, f) + push; var half = new List<Vector3>();
            if (!noseOnly) for (int s = 0; s < 6; s++) { float t = s / 6f, e = Mathf.SmoothStep(0, 1, t); half.Add(V(Mathf.Lerp(w0, w1, e), Mathf.Lerp(y0, y1, e), Mathf.Lerp(CabFront, Shoulder, t))); }
            float zs = Mathf.Min(Shoulder, n - .2f); for (int s = 0; s <= NoseSteps; s++) { float t = s / (float)NoseSteps * Mathf.PI / 2; half.Add(V(w1 * Mathf.Pow(Mathf.Max(0, Mathf.Cos(t)), .6f), y1, zs + (n - zs) * Mathf.Pow(Mathf.Sin(t), .6f))); }
            half[^1] = V(0, y1, n); return half.Concat(half.AsEnumerable().Reverse().Skip(1).Select(p => V(-p.x, p.y, p.z))).ToArray();
        }
        static readonly float[] Drivers = { 13f, 14.75f, 16.5f };

        static void BuildLocomotive()
        {
            Body("Shroud", train, k =>
            {
                Material hull = Sn("p_hull", .75f), dark = Sn("p_hull_dark", .75f), cast = M("cast"); List<Vector3[]> Rows(bool nose, float push, params float[] l) => l.Select(x => ShroudRow(x, nose, push)).ToList();
                k.Loft(Rows(false, 0, 2, 2.5f, 3, 3.5f, 4), hull, false, true, .5f); k.Loft(Rows(false, 0, 5, 5.5f, 6), dark, false, true, .5f); k.Loft(Rows(false, 0, 6, 6.5f, 7, 8, 9, 10, 11), hull, false, true, .5f);
                // The dark band under the brow: a recess with slats round the nose, plain steel along the sides.
                k.Loft(Rows(false, 0, 4, 5), dark, false, true, .5f); for (int i = 0; i < 5; i++) { float l = 4.1f + i * .2f; k.Loft(new List<Vector3[]> { ShroudRow(l, true, .005f), ShroudRow(l + .04f, true, .05f), ShroudRow(l + .1f, true, .045f), ShroudRow(l + .11f, true, .005f) }, cast, false, true); }
                foreach (var l in new[] { 3.97f, 5.02f }) k.Loft(new List<Vector3[]> { ShroudRow(l - .05f, false, 0), ShroudRow(l - .04f, false, .035f), ShroudRow(l + .06f, false, .035f), ShroudRow(l + .07f, false, 0) }, hull, false, true, .5f);
                // Nose below the shoulder, and the sides cut away in arches over the drivers
                k.Loft(Rows(true, 0, 0, .5f, 1, 1.5f, 2), hull, false, true, .5f);
                foreach (var x in Both)
                {
                    float X(float z) { float e = Mathf.SmoothStep(0, 1, (z - CabFront) / (Shoulder - CabFront)); return x * Mathf.Lerp(1.8f, 1.85f, e); } float Lip(float z) { float h = .55f; foreach (var d in Drivers) { float q = .83f * .83f - (z - d) * (z - d); if (q > 0) h = Mathf.Max(h, .95f + Mathf.Sqrt(q)); } return h; }
                    var zs = Enumerable.Range(0, 67).Select(i => Mathf.Lerp(CabFront, Shoulder, i / 66f)).ToArray(); k.Loft(new List<Vector3[]> { zs.Select(z => V(X(z), Lip(z), z)).ToArray(), zs.Select(z => V(X(z), Mathf.Lerp(Lip(z), 1.95f, .5f), z)).ToArray(), zs.Select(z => V(Mathf.Lerp(x * 1.8f, x * 1.83f, Mathf.SmoothStep(0, 1, (z - CabFront) / (Shoulder - CabFront))), 1.95f, z)).ToArray() }, hull, false, x < 0, .5f);
                    k.Loft(new List<Vector3[]> { zs.Select(z => V(X(z) + x * .03f, Lip(z) + .05f, z)).ToArray(), zs.Select(z => V(X(z) + x * .03f, Lip(z), z)).ToArray(), zs.Select(z => V(X(z) - x * .28f, Lip(z), z)).ToArray() }, dark, false, x < 0);
                    // Running board and grab rail along the flank, ladder up to the cab
                    k.Pipe(.018f, 6, M("p_steel"), V(x * 1.86f, 2.72f, 12.4f), V(x * 1.87f, 2.72f, 15f), V(x * 1.86f, 2.68f, 17.6f)); foreach (var z in new[] { 12.6f, 14.2f, 15.8f, 17.4f }) k.Tube(V(x * 1.78f, 2.71f, z), .012f, .012f, .09f, 5, M("p_steel"), V(0, 0, x > 0 ? -90 : 90));
                    for (int i = 0; i < 3; i++) k.Bevel(V(x * 1.4f, 3.98f + i * .0f, 13.2f + i * 1.5f), V(.5f, .1f, .5f), .03f, dark);
                }
                // Sole plate at the foot of the nose, coupler, plough and sand pipes
                k.Loft(new List<Vector3[]> { ShroudRow(0, false, -.02f), ShroudRow(0, false, .1f), ShroudRow(.12f, false, .1f), ShroudRow(.13f, false, 0) }, cast, false, true); foreach (var x in Both) { k.Lathe(V(x * .95f, .72f, 20.9f), 12, cast, AlongZ, V(.07f, 0), V(.07f, .28f), V(.17f, .3f), V(.17f, .34f), V(.001f, .37f)); }
                foreach (var x in Both) k.Loft(new List<Vector3[]> { new[] { V(0, .13f, 21.35f), V(x * .9f, .13f, 20.9f), V(x * 1.7f, .13f, 20.1f) }, new[] { V(0, .3f, 21.05f), V(x * .85f, .3f, 20.65f), V(x * 1.68f, .3f, 19.95f) }, new[] { V(0, .52f, 20.9f), V(x * .9f, .52f, 20.6f), V(x * 1.7f, .52f, 19.9f) } }, M("p_rust"), false, x < 0);
                // Everything dark underneath, so nothing shows daylight
                k.Box(V(0, 1.15f, 15.2f), V(1.9f, 1.5f, 6.4f), cast); k.Box(V(0, .8f, 19.1f), V(1.5f, .5f, 2.4f), cast);
                for (int i = 0; i < 17; i++) { float l = 1.02f; var row = ShroudRow(l, true, .012f); var p = row[Mathf.Clamp(2 + i * (row.Length - 5) / 16, 0, row.Length - 1)]; k.Lump(p, Vector3.one * .02f, M("p_steel"), 1, 0, 6, 4); }
                // Dome with the headlight, and the stack behind it
                Hull(k, dark, 14, (17.2f, 4.16f, .05f, .05f), (17.6f, 4.2f, .3f, .24f), (18.3f, 4.22f, .43f, .36f), (18.95f, 4.24f, .45f, .4f), (19.25f, 4.25f, .43f, .39f)); k.Lathe(V(0, 4.25f, 19.2f), 16, M("p_steel"), AlongZ, V(.43f, 0), V(.45f, .07f), V(.36f, .1f), V(.33f, .1f), V(.3f, .02f), V(.001f, -.06f)); k.Lathe(V(0, 4.45f, 17.2f), 12, cast, default, V(.3f, -.25f), V(.27f, .1f), V(.31f, .22f), V(.31f, .27f), V(.24f, .27f), V(.2f, -.1f));
                foreach (var z in new[] { 13.4f, 15f }) k.Lathe(V(0, 4.28f, z), 12, dark, default, V(.36f, 0), V(.34f, .1f), V(.22f, .19f), V(.001f, .22f)); foreach (var x in new[] { .16f, -.16f }) k.Lathe(V(x, 4.3f, 16.1f), 8, M("p_brass"), default, V(.05f, 0), V(.05f, .16f), V(.03f, .24f), V(.001f, .25f));
                // Two lamps one above the other on each corner of the nose
                foreach (var x in Both) foreach (var y in new[] { 1.05f, 1.42f }) k.Lathe(V(x * 1.36f, y, 20.2f), 12, M("p_steel"), V(90, x * 9, 0), V(.16f, 0), V(.165f, .28f), V(.13f, .3f), V(.12f, .27f), V(.001f, .24f));
            });
            Model("Lenses", train, k => { k.Lump(V(0, 4.25f, 19.18f), V(.3f, .3f, .1f), M("headlamp"), 1, 0, 12, 6); foreach (var x in Both) foreach (var y in new[] { 1.05f, 1.42f }) k.Lump(V(x * 1.4f, y, 20.44f), V(.115f, .115f, .05f), M("headlamp"), 1, 0, 9, 5); });
            Model("Crest", train, k => k.Quad(V(.46f, -.46f, 0), V(-.92f, 0, 0), V(0, .92f, 0), M("p_crest"), true), V(0, 2.32f, 20.63f), V(-16, 0, 0));
            Glow(train, V(0, 4.25f, 19.4f), new Color(1f, .93f, .78f), 5.2f, .85f, -1); foreach (var x in Both) foreach (var y in new[] { 1.05f, 1.42f }) Glow(train, V(x * 1.41f, y, 20.56f), new Color(1f, .9f, .68f), 1.5f, .6f, -1);
            Lamp(train, V(0, 3.4f, 22.4f), new Color(1f, .88f, .66f), 2.6f, 27f, -1, .04f);
            Solid(V(0, 2.2f, 16f), V(3.3f, 3f, 7.6f)); Solid(V(0, .8f, 20.3f), V(3f, 1f, 1.2f));
            Col(keepOff, V(0, 1.85f, 16.55f), V(4.1f, 4.1f, 8.8f)); // people are kept off the ledges of the streamlining, where they would wedge
        }

        static void BuildGaps()
        {
            var gaps = new[] { TrainLayout.GapA, TrainLayout.GapB, TrainLayout.GapRear };
            Model("Platforms", train, k =>
            {
                Material rust = Sn("p_rust", .8f), iron = M("p_iron"), steel = M("p_steel"); foreach (var z in gaps)
                {
                    k.Box(V(0, FY - .05f, z), V(3.6f, .1f, 1.84f), M("grate")); k.Bevel(V(0, FY - .3f, z), V(.4f, .3f, 2f), .06f, iron); k.Tube(V(-.55f, FY - .22f, z - .9f), .05f, .05f, 1.8f, 7, iron, AlongZ); Rope(k, M("p_leather"), .035f, V(.6f, FY - .2f, z - .9f), V(.6f, FY - .2f, z + .9f), .22f);
                    foreach (var x in Both) k.Bevel(V(x * 1.79f, FY - .06f, z), V(.06f, .14f, 1.84f), .02f, iron);
                    foreach (var x in new[] { -1.76f, 1.76f })
                    {
                        foreach (var s in Both) { foreach (var y in new[] { .5f, .78f }) k.Tube(V(x, FY + y, z + s * .48f - .02f), .014f, .014f, .43f, 6, rust, V(s > 0 ? 90 : -90, 0, 0)); k.Pipe(.022f, 7, rust, V(x, FY, z + s * .46f), V(x, FY + .92f, z + s * .46f), V(x, FY + 1.02f, z + s * .54f), V(x, FY + 1.03f, z + s * .9f)); }
                        for (int i = 0; i < 3; i++) k.Bevel(V(x + Mathf.Sign(x) * .1f, .3f + i * .32f, z), V(.24f, .05f, .8f), .012f, M("grate")); foreach (var s in Both) k.Bevel(V(x + Mathf.Sign(x) * .1f, .66f, z + s * .41f), V(.22f, .9f, .03f), .01f, iron);
                    }
                    foreach (var s in Both) k.Lump(V(1.45f, FY - .01f, z + s * .7f), V(.3f, .1f, .2f), M("p_snow"), 4 + (int)(z + s), .15f, 8, 3, true);
                }
                foreach (var y in new[] { .5f, 1.02f }) k.Tube(V(-1.78f, FY + y, -18.88f), .022f, .022f, 3.56f, 7, rust, AlongX); for (int i = 0; i < 9; i++) k.Tube(V(-1.76f + i * .44f, FY, -18.88f), .014f, .014f, 1.02f, 6, rust); k.Bevel(V(0, .95f, -18.95f), V(3.4f, .34f, .12f), .03f, iron, true); foreach (var x in Both) k.Lathe(V(x * 1f, .9f, -19f), 12, iron, V(-90, 0, 0), V(.07f, 0), V(.07f, .2f), V(.17f, .22f), V(.17f, .26f), V(.001f, .28f));
                foreach (var x in Both) { k.Lathe(V(x * 1.35f, FY + .3f, -18.92f), 10, steel, V(-90, 0, 0), V(.1f, 0), V(.105f, .12f), V(.08f, .13f)); k.Lump(V(x * 1.35f, FY + .3f, -19.02f), V(.085f, .085f, .05f), M("red_lens"), 1, 0, 8, 5); }
            });
            foreach (var x in Both) Glow(train, V(x * 1.35f, FY + .3f, -19.1f), new Color(1f, .12f, .06f), 1f, .6f, -1);
            foreach (var z in new[] { TrainLayout.GapA, TrainLayout.GapB }) { var l = Lamp(train, V(0, 3.62f, z + .78f), new Color(1f, .7f, .4f), .8f, 3.2f, -1, .18f, 1.1f); l.name = "Gangway lamp"; Model("Gangway lamp", train, k => { k.Lathe(default, 9, M("p_blacksteel"), default, V(.02f, .16f), V(.09f, .1f), V(.1f, .06f), V(.08f, .06f), V(.02f, .1f)); k.Lump(V(0, .03f, 0), Vector3.one * .05f, M("lamp"), 1, 0, 7, 5); k.Pipe(.012f, 5, M("p_blacksteel"), V(0, .15f, 0), V(0, .2f, .06f), V(0, .2f, .14f)); }, V(0, 3.62f, z + .78f)); }
            foreach (var z in gaps)
            {
                Solid(V(0, FY - .3f, z), V(3.7f, .6f, 2f)); foreach (var x in new[] { -1.78f, 1.78f }) { foreach (var s in Both) Solid(V(x, FY + .55f, z + s * .7f), V(.08f, 1.1f, .5f)); var c = Station<ClimbPoint>("Climb", V(x + Mathf.Sign(x) * .2f, .7f, z), Vector3.zero, V(.6f, 1.4f, 1.2f), true); c.top = Obj("Top", train, V(Mathf.Sign(x) * .7f, FY + .05f, z)).transform; }
            }
            Solid(V(0, FY + .55f, -18.92f), V(3.6f, 1.1f, .08f));
            foreach (var (x, z) in new[] { (-1.25f, TrainLayout.GapA), (-1.25f, TrainLayout.GapB) }) { var s = Station<SnowBin>("Snow drift", V(x, FY, z + .55f), V(0, .25f, 0), V(.8f, .6f, .62f)); Model("Drift", s.transform, k => { foreach (var q in Both) { k.Box(V(0, .17f, q * .27f), V(.76f, .34f, .03f), M("p_rust")); k.Box(V(q * .37f, .17f, 0), V(.03f, .34f, .56f), M("p_rust")); } k.Lump(V(0, .22f, 0), V(.36f, .24f, .26f), M("p_snow"), 5, .1f, 11, 5, true); }); }
        }
    }
}
