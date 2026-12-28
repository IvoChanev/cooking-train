using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CookingTrain.EditorTools
{
    /// <summary>The inside of the train: driver's cab, galley, pantry and sleeping compartments.</summary>
    public static partial class GameBuilder
    {
        static readonly Color Warm = new(1f, .82f, .56f), FireLight = new(1f, .42f, .13f);
        static GameObject Put(int item, Transform parent, Vector3 pos, Vector3 euler = default) { var m = (GameObject)PrefabUtility.InstantiatePrefab(ga.itemModels[item], parent); m.transform.localPosition = pos; m.transform.localRotation = Quaternion.Euler(euler); return m; }
        static HeatSource Heat(Transform parent, Vector3 pos, float radius, float power) { var h = Obj("Heat", parent, pos).AddComponent<HeatSource>(); h.radius = radius; h.power = power; return h; }

        // ---- Fittings ------------------------------------------------------------------------------------------

        static void HandWheel(MeshKit k, float r, string mat) { Ring(k, M(mat), Vector3.zero, r, .014f, 16, 6); for (int i = 0; i < 5; i++) { float a = i * Mathf.PI * .4f + .3f; k.Pipe(.009f, 5, M(mat), Vector3.zero, V(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0)); } k.Tube(V(0, 0, -.025f), .03f, .03f, .05f, 8, M("p_brass"), AlongZ); }

        static void DialAt(Gauge.Shows what, Vector3 pos, float r)
        {
            var d = Obj("Gauge " + what, train, pos); Model("Dial", d.transform, k => { k.Lathe(V(0, 0, .06f), 18, M("p_brass"), V(-90, 0, 0), V(r * .96f, 0), V(r * 1.1f, .02f), V(r * 1.12f, .06f), V(r * 1.04f, .085f), V(r * .98f, .07f)); k.Quad(V(-r, -r, 0), V(2 * r, 0, 0), V(0, 2 * r, 0), M("p_dial_" + what.ToString().ToLower()), true); k.Tube(V(0, -r, .05f), .02f, .02f, .1f, 6, M("p_copper"), V(180, 0, 0)); });
            var n = Obj("Needle", d.transform, V(0, 0, -.014f)); Model("NeedleMesh", n.transform, k => { k.Loft(new List<Vector3[]> { new[] { V(-.011f, -r * .22f, 0), V(.011f, -r * .22f, 0) }, new[] { V(-.008f, r * .3f, 0), V(.008f, r * .3f, 0) }, new[] { V(-.002f, r * .74f, 0), V(.002f, r * .74f, 0) } }, M("ink")); k.Tube(V(0, 0, .004f), .018f, .018f, .012f, 8, M("p_brass"), V(-90, 0, 0)); }); var g = d.AddComponent<Gauge>(); g.shows = what; g.needle = n.transform;
        }

        static void Lever(LeverControl l, Vector3 shut, Vector3 open, float length)
        {
            var h = Obj("Handle", l.transform); Model("HandleMesh", h.transform, k => { k.Bevel(V(0, length * .45f, 0), V(.026f, length * .9f, .045f), .006f, M("bright")); k.Lathe(V(0, length * .74f, 0), 9, M("red"), default, V(.001f, 0), V(.02f, .004f), V(.024f, .05f), V(.022f, .11f), V(.026f, .15f), V(.015f, .175f), V(.001f, .18f)); k.Pipe(.006f, 5, M("p_steel"), V(0, length * .28f, -.035f), V(0, length * .72f, -.035f)); });
            l.handle = h.transform; l.grip = Obj("Grip", h.transform, V(0, length * .82f, 0)).transform; l.shut = shut; l.open = open; h.transform.localRotation = Quaternion.Euler(shut);
            Body("Quadrant", l.transform, k => { foreach (var x in Both) { var arc = Enumerable.Range(0, 9).Select(i => { float a = Mathf.Lerp(-48, 48, i / 8f) * Mathf.Deg2Rad; return V(x * .035f, Mathf.Cos(a) * .2f, Mathf.Sin(a) * .2f); }).ToArray(); k.Loft(new List<Vector3[]> { arc, arc.Select(p => V(p.x, p.y - .04f, p.z)).ToArray() }, M("p_brass")); for (int i = 0; i < 5; i++) { float a = Mathf.Lerp(-40, 40, i / 4f) * Mathf.Deg2Rad; k.Box(V(x * .035f, Mathf.Cos(a) * .205f, Mathf.Sin(a) * .205f), V(.012f, .02f, .01f), M("p_steel")); } } k.Tube(V(-.06f, 0, 0), .035f, .035f, .12f, 10, M("cast"), AlongX); });
        }

        /// <summary>Enamel plate with black letters.</summary>
        static void Sign(Transform parent, Vector3 pos, float w, string text, Vector3 euler = default) { var s = Obj("Sign", parent, pos, euler); Model("Plate", s.transform, k => { k.Bevel(V(0, 0, .008f), V(w, .115f, .016f), .006f, M("p_brass"), true); k.Box(V(0, 0, -.001f), V(w - .025f, .09f, .004f), M("chart_paper")); }); Txt("Label", s.transform, V(0, 0, -.005f), .082f, new Color(.09f, .07f, .06f), text); }

        /// <summary>Radius of a round-topped plate at an angle, seen from a point on it.</summary>
        static Vector2 PlateEdge(Vector2 from, float angle, float half, float shoulder) { var d = V(Mathf.Cos(angle), Mathf.Sin(angle)); float lo = 0, hi = 4; for (int i = 0; i < 22; i++) { float t = (lo + hi) / 2; var p = from + d * t; bool inside = p.y > 0 && Mathf.Abs(p.x) < half && (p.y < shoulder || (p - V(0, shoulder)).magnitude < half); if (inside) lo = t; else hi = t; } return from + d * lo; }
        static Vector2 RectEdge(float angle, float hx, float hy) { float c = Mathf.Cos(angle), s = Mathf.Sin(angle), t = Mathf.Min(hx / Mathf.Max(1e-4f, Mathf.Abs(c)), hy / Mathf.Max(1e-4f, Mathf.Abs(s))); return V(c * t, s * t); }

        static void Opal(MeshKit k, Vector3 at, float r = .17f) { k.Lathe(at + V(0, -.05f, 0), 14, M("p_brass"), default, V(r * .7f, .05f), V(r * 1.08f, .04f), V(r * 1.12f, .01f), V(r * 1.02f, -.004f), V(r * .95f, .01f)); k.Lathe(at + V(0, -.05f, 0), 14, M("opal"), default, V(r, .005f), V(r * .9f, -.05f), V(r * .55f, -.09f), V(.001f, -.105f)); }
        static void Enamel(MeshKit k, Vector3 at) { k.Lathe(at, 14, M("p_blacksteel"), default, V(.02f, .16f), V(.05f, .15f), V(.07f, .1f), V(.2f, .02f), V(.205f, 0)); k.Lathe(at, 14, M("p_linen"), default, V(.2f, 0), V(.19f, .012f), V(.06f, .09f)); k.Tube(at + V(0, .16f, 0), .009f, .009f, 3.9f - at.y - .16f, 5, M("p_blacksteel")); k.Lump(at + V(0, .035f, 0), V(.05f, .06f, .05f), M("lamp"), 1, 0, 9, 6); }

        // ---- Cab -----------------------------------------------------------------------------------------------

        static void BuildCab(MeshKit glass)
        {
            const int C = TrainLayout.Engine; var fireAt = V(0, .72f);
            Body("Cab", train, k =>
            {
                CarBody(k, glass, C, "p_cabgreen", "p_blacksteel", "p_plate", "p_cabgreen", new[] { 10.55f }, new[] { 10.35f }, false, true, 1.3f); Material cast = M("cast"), steel = M("p_steel"), copper = M("p_copper"), brass = M("p_brass");
                // Backhead: a riveted plate with a round top, open where the fire door is, and the firebox behind it
                Vector3 P(Vector2 p, float z) => V(p.x, FY + p.y, z); const int N = 40; float A(int i) => (i + .5f) / N * Mathf.PI * 2; Vector2 Outer(int i, float s) => fireAt + (PlateEdge(fireAt, A(i), .95f, 1.32f) - fireAt) * s; Vector2 Hole(int i) => fireAt + RectEdge(A(i), .29f, .2f); Vector3[] Row(Func<int, Vector2> f, float z) => Enumerable.Range(0, N).Select(i => P(f(i), z)).ToArray();
                k.Loft(new List<Vector3[]> { Row(i => Outer(i, 1), 12f), Row(i => Outer(i, 1), 11.58f), Row(i => Outer(i, .985f), 11.53f), Row(i => Outer(i, .94f), 11.5f) }, M("p_iron"), true); k.Loft(new List<Vector3[]> { Row(i => Outer(i, .94f), 11.5f), Row(i => Vector2.Lerp(Hole(i), Outer(i, .94f), .5f), 11.5f), Row(Hole, 11.5f) }, M("p_iron"), true); k.Loft(new List<Vector3[]> { Row(Hole, 11.5f), Row(Hole, 11.64f), Row(i => fireAt + RectEdge(A(i), .52f, .36f), 11.7f), Row(i => fireAt + RectEdge(A(i), .52f, .36f), 12.1f) }, M("p_brick"), true); k.Quad(V(-.55f, FY + .3f, 12.1f), V(1.1f, 0, 0), V(0, .8f, 0), M("p_coal"));
                for (int i = 0; i < 30; i++) { var p = fireAt + (PlateEdge(fireAt, (i + .5f) / 30 * Mathf.PI * 2, .95f, 1.32f) - fireAt) * .955f; if (p.y > .08f) k.Lump(P(p, 11.497f), V(.017f, .017f, .012f), steel, 1, 0, 6, 4); }
                k.Loft(new List<Vector3[]> { Row(Hole, 11.49f), Row(i => fireAt + RectEdge(A(i), .29f, .2f) * .99f, 11.44f), Row(i => fireAt + RectEdge(A(i), .37f, .275f), 11.44f), Row(i => fireAt + RectEdge(A(i), .38f, .285f), 11.5f) }, cast, true);
                // Copper pipework with brass unions
                void Pipe(float r, params Vector3[] p) { k.Pipe(r, 7, copper, p); foreach (var e in new[] { p[0], p[^1] }) k.Lump(e, Vector3.one * r * 1.7f, brass, 1, 0, 7, 5); }
                Pipe(.024f, V(-.62f, FY + .35f, 11.46f), V(-.78f, FY + .6f, 11.44f), V(-.8f, FY + 1.5f, 11.44f), V(-.62f, FY + 1.82f, 11.46f)); Pipe(.024f, V(.62f, FY + .3f, 11.46f), V(.8f, FY + .55f, 11.44f), V(.8f, FY + 1.05f, 11.44f), V(.78f, FY + 1.3f, 11.44f)); Pipe(.03f, V(.78f, FY + 1.3f, 11.44f), V(.8f, FY + 1.8f, 11.46f), V(.55f, FY + 2.02f, 11.48f)); Pipe(.03f, V(-1.2f, FY + .02f, 11.86f), V(-1.2f, FY + 1.25f, 11.86f), V(-1.2f, FY + 1.9f, 11.86f), V(-.85f, FY + 2.1f, 11.7f)); Pipe(.02f, V(1.55f, FY + .05f, 11.86f), V(1.55f, FY + 2.3f, 11.86f)); Pipe(.016f, V(.98f, FY + 1.9f, 11.9f), V(.98f, FY + 2.55f, 11.9f), V(.98f, FY + 2.6f, 11.1f)); foreach (var x in new[] { -.16f, .16f }) Pipe(.012f, V(x, FY + 1.14f, 11.47f), V(x, FY + 1.58f, 11.47f));
                // Coal bunker of old plates, tool box bench, shovel, oil can, lantern
                k.Bevel(V(-.78f, FY + .37f, 8.6f), V(.05f, .74f, 2.44f), .015f, M("p_rust")); foreach (var z in new[] { 9.8f, 7.4f }) k.Bevel(V(-1.24f, FY + .5f, z), V(.92f, 1f, .05f), .015f, M("p_rust"), true); k.Bevel(V(-.775f, FY + .75f, 8.6f), V(.08f, .05f, 2.5f), .015f, steel); foreach (var z in new[] { 7.8f, 8.6f, 9.4f }) k.Bevel(V(-.745f, FY + .37f, z), V(.03f, .74f, .07f), .008f, cast);
                k.Bevel(V(1.42f, FY + .22f, 8.6f), V(.5f, .44f, 1.5f), .02f, M("p_crate")); k.Bevel(V(1.42f, FY + .48f, 8.6f), V(.5f, .1f, 1.46f), .035f, M("p_leather")); foreach (var z in new[] { 8.2f, 9f }) k.Bevel(V(1.165f, FY + .3f, z), V(.02f, .08f, .1f), .006f, brass);
                Scan(k, "rusted_spade_01", V(.86f, FY + .02f, 7.2f), V(-7, 150, 0)); Scan(k, "metal_jerrycan", V(1.45f, FY, 7.45f), V(0, 70, 0)); Scan(k, "Lantern_01", V(1.52f, FY + .53f, 9.2f), V(0, 30, 0)); Scan(k, "wooden_bucket_01", V(-1.42f, FY, 10.4f), V(0, 40, 0), .72f); Scan(k, "food_cans", V(1.5f, FY + .53f, 8.05f), V(0, 80, 0), 1.2f);
                k.Box(V(-.98f, FY + 1.66f, 7.012f), V(.56f, .75f, .014f), M("poster_coal"), "F", true); Scan(k, "clipboard", V(1.05f, FY + 1.5f, 7.03f), V(90, 0, 0), 1.2f);
                Opal(k, V(0, 3.9f, 9.2f), .14f);
            });
            Solid(V(-.78f, FY + .36f, 8.6f), V(.08f, .72f, 2.4f)); Solid(V(0, FY + 1.1f, 11.8f), V(1.75f, 2.2f, .4f)); Solid(V(1.42f, FY + .26f, 8.6f), V(.5f, .52f, 1.5f));

            var f = Station<Firebox>("Firebox", V(0, FY + .72f, 11.44f), V(0, 0, .02f), V(.78f, .6f, .16f));
            f.embers = Model("Embers", f.transform, k => { k.Lump(V(0, -.34f, .42f), V(.5f, .2f, .3f), M("p_ember"), 3, .18f, 14, 5, true); var g = new System.Random(2); for (int i = 0; i < 16; i++) k.Lump(V((float)g.NextDouble() * .84f - .42f, -.18f + (float)g.NextDouble() * .06f, .24f + (float)g.NextDouble() * .34f), Vector3.one * (.05f + (float)g.NextDouble() * .03f), M("p_ember"), 40 + i, .25f, 6, 4); }).GetComponent<Renderer>();
            var hinge = Obj("Hinge", f.transform, V(.33f, 0, -.04f)); Body("FireDoor", hinge.transform, k => { k.Bevel(V(-.32f, 0, -.02f), V(.62f, .46f, .035f), .012f, M("p_iron")); k.Bevel(V(-.32f, 0, -.045f), V(.4f, .28f, .02f), .01f, M("cast")); foreach (var y in new[] { -.15f, .15f }) { k.Bevel(V(-.2f, y, -.045f), V(.42f, .05f, .02f), .006f, M("p_steel"), true); k.Tube(V(0, y - .05f, -.02f), .025f, .025f, .1f, 8, M("p_steel")); } k.Pipe(.012f, 6, M("p_brass"), V(-.55f, -.08f, -.04f), V(-.55f, -.07f, -.1f), V(-.55f, .07f, -.1f), V(-.55f, .08f, -.04f)); }); f.door = hinge.transform;
            var rake = Obj("Rake", f.transform, V(-1.46f, .28f, .3f), V(4, 0, 3)); Model("RakeMesh", rake.transform, k => { k.Tube(V(0, -.75f, 0), .011f, .011f, 1.72f, 6, M("p_steel")); Ring(k, M("p_steel"), V(0, -.8f, 0), .05f, .01f, 10, 5); k.Bevel(V(0, .98f, 0), V(.2f, .03f, .03f), .006f, M("p_rust"), true); foreach (var x in new[] { -.08f, 0, .08f }) k.Tube(V(x, .98f, 0), .009f, .006f, .09f, 5, M("p_rust"), V(-90, 0, 0)); }); f.rake = rake.transform;
            f.glow = Lamp(f.transform, V(0, .15f, -.5f), FireLight, 2.4f, 5f, C, .25f); f.flames = Particles("Flames", f.transform, V(0, -.14f, .3f), M("fx_fire"), 18, .45f, .3f, V(-.05f, .3f, -.22f), V(.05f, .85f, 0), new Color(1f, .45f, .12f, .55f), .3f, .22f); f.gameObject.AddComponent<HeatSource>().power = 5;

            DialAt(Gauge.Shows.Fire, V(-.5f, FY + 1.66f, 11.44f), .165f); DialAt(Gauge.Shows.Pressure, V(0, FY + 1.82f, 11.44f), .225f); DialAt(Gauge.Shows.Speed, V(.5f, FY + 1.66f, 11.44f), .165f); DialAt(Gauge.Shows.Water, V(0, FY + 1.36f, 11.44f), .14f);
            Lamp(train, V(0, FY + 2.1f, 11.05f), new Color(1f, .8f, .52f), .55f, 1.5f, C, .05f);
            LineChartAt(V(0, FY + 2.37f, 11.33f));

            var b = Station<CoalBunker>("Coal bunker", V(-1.25f, FY, 8.6f), V(0, .42f, 0), V(.94f, .84f, 2.36f)); var heap = Obj("Heap", b.transform, V(0, .05f, 0)); Model("HeapMesh", heap.transform, k => { k.Lump(Vector3.zero, V(.46f, .84f, 1.2f), M("p_coal"), 9, .1f, 18, 7, true); var g = new System.Random(12); for (int i = 0; i < 46; i++) { float a = (float)g.NextDouble() * 6.28f, r = Mathf.Sqrt((float)g.NextDouble()) * .82f; k.At(V(Mathf.Cos(a) * .42f * r, .84f * Mathf.Sqrt(1 - r * r), Mathf.Sin(a) * 1.08f * r), V(i * 40, i * 70, 0)).Lump(Vector3.zero, V(.07f, .055f, .06f) * (.7f + (float)g.NextDouble() * .7f), M("p_coal"), i, .25f, 6, 4); } k.Home(); }); b.heap = heap.transform;
            var v = Station<VentValve>("Vent valve", V(-1.2f, FY + 1.25f, 11.75f), V(0, 0, -.06f), V(.46f, .46f, .3f)); var wheel = Obj("Wheel", v.transform, V(0, 0, -.14f)); Model("WheelMesh", wheel.transform, k => HandWheel(k, .17f, "red")); Model("Stem", v.transform, k => { k.Tube(V(0, 0, -.12f), .02f, .02f, .24f, 7, M("p_brass"), AlongZ); k.Lump(V(0, 0, .1f), V(.07f, .09f, .07f), M("p_brass"), 1, 0, 9, 6); }); v.wheel = wheel.transform; Sign(v.transform, V(0, -.27f, -.04f), .24f, "VENT");
            var inj = Station<Injector>("Water injector", V(.78f, FY + 1.3f, 11.42f), V(0, 0, -.04f), V(.34f, .34f, .2f)); var iw = Obj("Wheel", inj.transform, V(0, 0, -.1f)); Model("WheelMesh", iw.transform, k => HandWheel(k, .125f, "p_brass")); Model("Stem", inj.transform, k => { k.Tube(V(0, 0, -.08f), .016f, .016f, .14f, 7, M("p_steel"), AlongZ); k.Lump(V(0, 0, .03f), V(.055f, .075f, .055f), M("p_brass"), 1, 0, 9, 6); }); inj.wheel = iw.transform; Sign(inj.transform, V(0, -.215f, -.05f), .26f, "WATER");
            inj.drip = Particles("Drip", inj.transform, V(0, -.1f, -.02f), M("fx_flake_in"), 26, .5f, .025f, V(-.05f, -1.6f, -.1f), V(.05f, -.7f, .02f), new Color(.7f, .82f, .9f, .8f), 1f, .02f); var de = inj.drip.emission; de.enabled = false;

            var reg = Station<Regulator>("Regulator", V(1.18f, FY + .78f, 11.3f), V(0, .22f, 0), V(.3f, .7f, .5f)); Lever(reg, V(-36, 0, 0), V(38, 0, 0), .56f); Body("Stand", reg.transform, k => { k.Lathe(V(0, -.78f, 0), 10, M("cast"), default, V(.17f, 0), V(.17f, .05f), V(.09f, .1f), V(.06f, .5f), V(.08f, .74f), V(.07f, .78f)); }); Sign(reg.transform, V(-.02f, -.13f, -.12f), .4f, "REGULATOR", V(24, 0, 0));
            var br = Station<BrakeHandle>("Brake", V(1.44f, FY + .8f, 10.62f), V(0, .2f, 0), V(.28f, .66f, .5f)); Lever(br, V(34, 0, 0), V(-40, 0, 0), .5f); Body("Stand", br.transform, k => { k.Lathe(V(0, -.8f, 0), 10, M("cast"), default, V(.16f, 0), V(.16f, .05f), V(.08f, .1f), V(.055f, .5f), V(.08f, .76f), V(.07f, .8f)); k.Pipe(.02f, 6, M("p_copper"), V(0, -.7f, .06f), V(.1f, -.6f, .12f), V(.2f, -.55f, .14f)); }); Sign(br.transform, V(-.03f, -.13f, -.12f), .27f, "BRAKE", V(24, 20, 0));

            Station<WhistleCord>("Whistle cord", V(.72f, FY + 1.95f, 10.6f), Vector3.zero, V(.22f, .6f, .22f), true); Model("Cord", train, k => { k.Tube(V(.72f, FY + 1.75f, 10.6f), .008f, .008f, .95f, 5, M("p_burlap")); k.Lathe(V(.72f, FY + 1.66f, 10.6f), 8, M("red"), default, V(.001f, 0), V(.024f, .01f), V(.03f, .05f), V(.02f, .09f), V(.008f, .1f)); });
            Lamp(train, V(0, FY + 2.25f, 9.2f), new Color(1f, .8f, .54f), 1.7f, 5.4f, C, .08f, .5f);
            DoorAt(7f, C, false); BreachAt(C, V(-HW, FY + 1.75f, 8.4f), -1); BreachAt(C, V(HW, FY + 1.5f, 8.4f), 1);
        }

        static void LineChartAt(Vector3 at)
        {
            const float W = 1.5f; var o = Obj("Line chart", train, at, V(-8, 0, 0)); var ch = o.AddComponent<LineChart>(); ch.width = W;
            Model("Case", o.transform, k => { k.Bevel(V(0, 0, .03f), V(W + .2f, .56f, .06f), .015f, M("p_oak"), true); foreach (var y in new[] { -.268f, .268f }) k.Bevel(V(0, y, -.005f), V(W + .2f, .03f, .03f), .008f, M("p_brass"), true); foreach (var x in Both) k.Bevel(V(x * (W / 2 + .085f), 0, -.005f), V(.03f, .56f, .03f), .008f, M("p_brass")); k.Box(V(0, .125f, -.003f), V(W + .13f, .25f, .006f), M("ink")); k.Box(V(0, -.13f, -.003f), V(W + .08f, .24f, .006f), M("chart_paper")); k.Box(V(0, -.205f, -.008f), V(W, .01f, .003f), M("ink")); for (int i = 0; i <= 14; i++) k.Box(V(-W / 2 + i * W / 14, -.205f, -.008f), V(.004f, i % 7 == 0 ? .05f : .025f, .003f), M("ink")); });
            var strip = Obj("Strip", o.transform, V(0, -.13f, -.01f)); ch.strip = strip.transform; Color ink = new(.12f, .09f, .06f), amber = new(1f, .74f, .3f);
            var marks = new List<Transform>(); var labels = new List<WorldText>(); var plates = new List<Renderer>(); for (int i = 0; i < 7; i++) { var m = Obj("Mark" + i, strip.transform); marks.Add(m.transform); plates.Add(Model("Plate", m.transform, k => k.Quad(V(-.5f, -.07f, 0), V(1, 0, 0), V(0, .07f, 0), M("plate"), true)).GetComponent<Renderer>()); labels.Add(Txt("Label", m.transform, V(0, .055f, -.004f), .095f, ink)); m.SetActive(false); } ch.marks = marks.ToArray(); ch.labels = labels.ToArray(); ch.plates = plates.ToArray();
            var st = Obj("Station", strip.transform); Model("Flag", st.transform, k => { k.Box(V(0, 0, -.004f), V(.012f, .22f, .004f), M("red")); k.Loft(new List<Vector3[]> { new[] { V(0, .11f, -.005f), V(0, .03f, -.005f) }, new[] { V(.1f, .07f, -.005f), V(.1f, .07f, -.005f) } }, M("red")); }); ch.station = st.transform; st.SetActive(false);
            Model("Pointer", o.transform, k => { k.Loft(new List<Vector3[]> { new[] { V(-W / 2 - .03f, .02f, -.02f), V(-W / 2 + .03f, .02f, -.02f) }, new[] { V(-W / 2, -.04f, -.02f), V(-W / 2, -.04f, -.02f) } }, M("red")); k.Box(V(-W / 2, -.13f, -.02f), V(.008f, .24f, .003f), M("red")); });
            ch.stationName = Txt("Station name", o.transform, V(-W / 2 - .03f, .055f, -.012f), .085f, amber, "WARSAW DEPOT", TextAnchor.MiddleLeft, glow: .8f); ch.speed = Txt("Speed", o.transform, V(-W / 2 - .03f, .18f, -.012f), .12f, amber, "0 KM/H", TextAnchor.MiddleLeft, glow: .8f); ch.order = Txt("Order", o.transform, V(.34f, .18f, -.012f), .105f, amber, "AT PLATFORM", glow: .8f);
        }

        // ---- Galley --------------------------------------------------------------------------------------------

        static readonly Color SteamTint = new(.9f, .9f, .88f, .26f), SmokeTint = new(.1f, .09f, .09f, .7f);
        static Cooker CookerAt(string name, CookerKind kind, Vector3 pos, Vector3 cc, Vector3 cs, float yaw)
        {
            var c = Station<Cooker>(name, pos, cc, cs, false, V(0, yaw, 0)); c.kind = kind; var t = c.transform; var mouth = kind == CookerKind.Pot ? V(0, .34f, 0) : kind == CookerKind.Pan ? V(0, .08f, 0) : V(0, 1.3f, 0);
            ParticleSystem Puff(string n, float rate, float life, float size, Color col) => Particles(n, t, mouth, M("fx_alpha"), rate, life, size, V(-.12f, .3f, -.12f), V(.12f, .8f, .12f), col); c.steam = Puff("Steam", 9, 1.3f, .36f, SteamTint); c.smoke = Puff("Smoke", 16, 1.6f, .5f, SmokeTint);
            if (kind == CookerKind.Pot)
            {
                Model("Pot", t, k => { k.Lathe(default, 20, M("p_copper"), default, V(.001f, 0), V(.225f, 0), V(.245f, .025f), V(.25f, .29f), V(.262f, .3f), V(.262f, .312f), V(.246f, .312f)); k.Lathe(default, 20, M("p_steel"), default, V(.246f, .312f), V(.237f, .29f), V(.232f, .03f), V(.21f, .014f), V(.001f, .014f)); foreach (var x in Both) { k.Pipe(.012f, 6, M("p_brass"), V(x * .248f, .235f, -.075f), V(x * .3f, .25f, -.065f), V(x * .315f, .252f, 0), V(x * .3f, .25f, .065f), V(x * .248f, .235f, .075f)); foreach (var z in Both) k.Lump(V(x * .249f, .235f, z * .075f), Vector3.one * .02f, M("p_brass"), 1, 0, 6, 4); } });
                var fill = Obj("Fill", t, V(0, .02f, 0)).transform; c.fillLevel = fill; c.waterVisual = Model("Water", fill, k => k.Disc(V(0, .07f, 0), .236f, 18, M("p_water"), true)); var swirl = Obj("Swirl", fill).transform; c.swirl = swirl;
                void Bits(MeshKit k, int n, float y, int seed) { var g = new System.Random(seed); string[] m = { "p_potato_cut", "p_beet_cut", "p_cabbage_cut", "p_potato_cut", "p_meat" }; for (int i = 0; i < n; i++) { float a = i * 2.4f, r = .05f + (float)g.NextDouble() * .14f; k.At(V(Mathf.Cos(a) * r, y + (float)g.NextDouble() * .01f, Mathf.Sin(a) * r), V((float)g.NextDouble() * 50, i * 50, (float)g.NextDouble() * 50)).Bevel(Vector3.zero, V(.05f, .024f, .04f), .008f, M(m[i % 5])); } k.Home(); }
                c.foodVisual = Model("Food", swirl, k => Bits(k, 15, .068f, 4)); c.doneVisual = Model("Soup", swirl, k => { k.Disc(V(0, .076f, 0), .2365f, 18, M("p_soup"), true); Bits(k, 7, .08f, 9); }); c.burntVisual = Model("Burnt", t, k => k.Lump(V(0, .1f, 0), V(.233f, .05f, .233f), M("p_slop"), 4, .15f, 14, 4, true));
                var spoon = Obj("Spoon", t, V(.03f, .1f, .04f)); Model("SpoonMesh", spoon.transform, k => Scan(k, "wooden_spoon", V(0, .172f, 0), V(90, 0, 0), 1.24f)); c.spoon = spoon.transform;
                c.view = Obj("View", t, V(0, .74f, -.36f), V(62, 0, 0)).transform;
            }
            else if (kind == CookerKind.Pan)
            {
                Model("Pan", t, k => { var r = Quaternion.Euler(0, 34, 0); Scan(k, "brass_pan_01", -(r * V(0, 0, .13f * 1.95f)), V(0, 34, 0), 1.95f); });
                var food = Obj("Food", t); c.foodVisual = food; c.flips = Enumerable.Range(0, 2).Select(i => Model("Slice" + i, food.transform, k => { var rows = new List<Vector3[]>(); foreach (var (y, s) in new[] { (-.012f, .001f), (-.012f, .9f), (0f, 1f), (.012f, .92f), (.012f, .001f) }) rows.Add(Enumerable.Range(0, 11).Select(q => { float a = q * .5712f, w = 1 + .12f * Mathf.Sin(a * 2 + i) + .06f * Mathf.Sin(a * 5); return V(Mathf.Cos(a) * .07f * s * w, y, Mathf.Sin(a) * .052f * s * w); }).ToArray()); k.Loft(rows, M("p_meat"), true); }, V(i * .13f - .065f, .036f, i * .05f - .025f)).transform).ToArray(); c.browning = c.flips.Select(f => f.GetComponent<Renderer>()).ToArray();
                c.burntVisual = Model("Burnt", t, k => { foreach (var x in Both) k.Lump(V(x * .065f, .024f, x * .02f), V(.07f, .014f, .052f), M("p_coal"), 4, .12f, 9, 3, true); });
            }
            else
            {
                // The oven door faces local +X.
                Body("Oven", t, k =>
                {
                    Material iron = M("p_iron"), cast = M("cast"), brass = M("p_brass"); const float d = .33f, w = .55f; foreach (var z in Both) k.Bevel(V(0, .75f, z * (w - .06f)), V(2 * d, 1.5f, .12f), .02f, iron, true); k.Bevel(V(0, .33f, 0), V(2 * d, .66f, 2 * w - .22f), .02f, iron, true); k.Bevel(V(0, 1.4f, 0), V(2 * d, .2f, 2 * w - .22f), .02f, iron, true); k.Box(V(-d + .02f, .98f, 0), V(.04f, .66f, 2 * w - .2f), iron);
                    k.Box(V(.0f, .665f, 0), V(.6f, .015f, .84f), M("p_brick")); foreach (var y in new[] { .79f }) for (int i = 0; i < 8; i++) k.Tube(V(-.28f, y, -.39f + i * .111f), .006f, .006f, .56f, 5, M("p_steel"), AlongX); foreach (var x in new[] { -.25f, 0, .25f }) k.Tube(V(x, .785f, -.43f), .006f, .006f, .86f, 5, M("p_steel"), AlongZ);
                    k.Bevel(V(d + .005f, .34f, 0), V(.03f, .3f, .5f), .01f, cast); for (int i = 0; i < 5; i++) k.Box(V(d + .022f, .26f + i * .035f, 0), V(.006f, .014f, .34f), M("ember_bar")); k.Bevel(V(d + .02f, .1f, 0), V(.04f, .05f, 1.06f), .012f, brass); k.Bevel(V(d + .02f, 1.36f, 0), V(.03f, .05f, 1.06f), .01f, brass);
                    k.Lathe(V(-.12f, 1.5f, 0), 12, iron, default, V(.14f, 0), V(.13f, .05f), V(.09f, .1f), V(.09f, 1.2f)); k.Lathe(V(.12f, 1.42f, .32f), 12, brass, AlongX, V(.07f, .18f), V(.075f, .215f), V(.06f, .22f), V(.001f, .218f));
                });
                var hinge = Obj("Hinge", t, V(.345f, .69f, 0)); Model("OvenDoor", hinge.transform, k => { k.Bevel(V(.01f, .3f, 0), V(.035f, .6f, .84f), .012f, M("p_blacksteel")); k.Bevel(V(.032f, .32f, 0), V(.015f, .3f, .5f), .006f, M("p_iron")); k.Pipe(.014f, 7, M("p_brass"), V(.03f, .53f, -.3f), V(.08f, .53f, -.29f), V(.08f, .53f, .29f), V(.03f, .53f, .3f)); }); c.door = hinge.transform;
                var food = Obj("Food", t); c.foodVisual = food; c.flips = Enumerable.Range(0, 4).Select(i => Model("Loaf" + i, food.transform, k => { k.Lump(Vector3.zero, V(.115f, .085f, .085f), M("p_dough"), 40 + i, .04f, 12, 5, true); for (int q = 0; q < 3; q++) k.At(V(-.05f + q * .05f, .078f, 0), V(0, 28, 0)).Bevel(Vector3.zero, V(.012f, .012f, .09f), .004f, M("p_flour")); k.Home(); }, V(i % 2 * .25f - .12f, .8f, i / 2 * .36f - .18f)).transform).ToArray(); c.browning = c.flips.Select(f => f.GetComponent<Renderer>()).ToArray();
                c.burntVisual = Model("Burnt", t, k => { for (int i = 0; i < 4; i++) k.Lump(V(i % 2 * .25f - .12f, .8f, i / 2 * .36f - .18f), V(.11f, .06f, .08f), M("p_coal"), 60 + i, .1f, 9, 4, true); }); c.glow = Lamp(t, V(.12f, 1.05f, 0), FireLight, .3f, 1.6f, TrainLayout.Kitchen, .2f);
            }
            foreach (var v in new[] { c.waterVisual, c.foodVisual, c.doneVisual, c.burntVisual }) if (v) v.SetActive(false); foreach (var ps in new[] { c.steam, c.smoke }) { var e = ps.emission; e.enabled = false; }
            return c;
        }

        static void Board(string name, Vector3 pos, bool knead, float yaw)
        {
            var b = Station<PrepBoard>(name, pos, V(0, .1f, 0), V(.62f, .26f, .42f), false, V(0, yaw, 0)); b.knead = knead;
            Model("Board", b.transform, k => { Scan(k, "wooden_cutting_board", V(0, -.002f, 0), default, knead ? 1.28f : 1.18f); if (knead) { k.Disc(V(0, .051f, 0), .125f, 14, M("p_flour"), true); for (int i = 0; i < 7; i++) k.Disc(V(Mathf.Cos(i * 2.1f) * .19f, .0515f, Mathf.Sin(i * 1.7f) * .1f), .018f, 6, M("p_flour"), true); } });
            var tool = Obj("Tool", b.transform, knead ? V(.27f, .04f, .02f) : V(.17f, .045f, -.1f), knead ? default : V(0, 18, 90)); var edgeDown = Quaternion.LookRotation(Vector3.left, Vector3.forward).eulerAngles;
            Model("ToolMesh", tool.transform, k => { if (knead) { k.Lathe(V(0, .035f, -.19f), 10, M("p_oak"), AlongZ, V(.001f, 0), V(.015f, .004f), V(.018f, .03f), V(.011f, .07f), V(.034f, .075f), V(.036f, .085f), V(.036f, .295f), V(.034f, .305f), V(.011f, .31f), V(.018f, .35f), V(.015f, .376f), V(.001f, .38f)); } else Scan(k, "fish_knife", V(0, .02f, -.245f), edgeDown, 1.75f); }).transform.localScale = knead ? Vector3.one : V(1, 1.55f, 1); b.tool = tool.transform;
            var mark = Obj("Mark", b.transform, V(0, .045f, 0)); if (!knead) Model("MarkMesh", mark.transform, k => { var p = new[] { V(0, .002f, -.15f), V(0, .165f, -.15f), V(0, .165f, .13f), V(0, .002f, .13f) }; k.Pipe(.0022f, 4, M("chalk_mark"), p); k.Pipe(.0022f, 4, M("chalk_mark"), p[0], p[3]); }); mark.SetActive(false); b.mark = mark.transform;
            b.view = Obj("View", b.transform, V(0, .64f, -.36f), V(58, 0, 0)).transform;
        }

        static void BuildKitchen(MeshKit glass)
        {
            const int C = TrainLayout.Kitchen; const float top = .9f;
            Body("Galley", train, k =>
            {
                CarBody(k, glass, C, "p_tile", "p_mahogany", "p_lino", "p_ceiling", new[] { 3.2f, -1f, -3.1f }, new[] { 3f, 1f, -3.2f }, true, true); Material steel = M("p_steel"), iron = M("p_iron"), cast = M("cast"), brass = M("p_brass"), oak = M("p_oak"), wood = M("p_mahogany");
                void Counter(float x, float z0, float z1)
                {
                    float zc = (z0 + z1) / 2, L = z1 - z0; k.Bevel(V(x * 1.37f, FY + top - .025f, zc), V(.7f, .05f, L), .012f, oak); k.Box(V(x * 1.42f, FY + top / 2, zc), V(.56f, top - .06f, L - .02f), wood); k.Box(V(x * 1.4f, FY + .05f, zc), V(.52f, .1f, L), cast);
                    int n = Mathf.Max(1, Mathf.RoundToInt(L / .58f)); float w = L / n; for (int i = 0; i < n; i++) { float z = z0 + (i + .5f) * w; k.Bevel(V(x * 1.128f, FY + .4f, z), V(.028f, .5f, w - .05f), .01f, wood); if (x < 0) k.Quad(V(-1.112f, FY + .18f, z + (w - .1f) / 2), V(0, 0, -(w - .1f)), V(0, .44f, 0), M("p_panel"), true); else k.Quad(V(1.112f, FY + .18f, z - (w - .1f) / 2), V(0, 0, w - .1f), V(0, .44f, 0), M("p_panel"), true); k.Bevel(V(x * 1.128f, FY + .755f, z), V(.028f, .15f, w - .05f), .01f, wood); k.Pipe(.008f, 5, brass, V(x * 1.11f, FY + .75f, z - .05f), V(x * 1.085f, FY + .75f, z - .045f), V(x * 1.085f, FY + .75f, z + .045f), V(x * 1.11f, FY + .75f, z + .05f)); k.Lump(V(x * 1.1f, FY + .56f, z + (w * .5f - .1f)), Vector3.one * .016f, brass, 1, 0, 7, 5); }
                    Solid(V(x * 1.38f, FY + top / 2, zc), V(.66f, top, L));
                }
                void Range(float x, float z0, float z1)
                {
                    float zc = (z0 + z1) / 2, L = z1 - z0; k.Box(V(x * 1.38f, FY + top / 2 - .02f, zc), V(.62f, top - .06f, L), iron); k.Bevel(V(x * 1.37f, FY + top - .02f, zc), V(.7f, .045f, L + .02f), .012f, cast); k.Pipe(.014f, 7, brass, V(x * 1.02f, FY + top - .1f, z0 + .05f), V(x * .97f, FY + top - .1f, z0 + .07f), V(x * .97f, FY + top - .1f, z1 - .07f), V(x * 1.02f, FY + top - .1f, z1 - .05f));
                    int n = Mathf.RoundToInt(L); float w = L / n; for (int i = 0; i < n; i++) { float z = z0 + (i + .5f) * w; k.Bevel(V(x * 1.06f, FY + .5f, z), V(.035f, .34f, w - .2f), .01f, M("p_blacksteel")); k.Bevel(V(x * 1.06f, FY + .18f, z), V(.035f, .18f, w - .2f), .01f, M("p_blacksteel")); for (int q = 0; q < 5; q++) k.Box(V(x * 1.038f, FY + .13f + q * .026f, z), V(.006f, .011f, w - .34f), M("ember_bar")); k.Pipe(.01f, 6, brass, V(x * 1.045f, FY + .61f, z - .22f), V(x * 1.0f, FY + .61f, z - .21f), V(x * 1.0f, FY + .61f, z + .21f), V(x * 1.045f, FY + .61f, z + .22f)); }
                    // Hot plates with rings, and an extractor hood
                    for (float z = z0 + .45f; z < z1; z += 1f) { k.Lathe(V(x * 1.36f, FY + top, z), 16, cast, default, V(.27f, 0), V(.27f, .008f), V(.2f, .008f), V(.2f, .004f), V(.12f, .004f), V(.12f, .008f), V(.001f, .008f)); }
                    Slab2(k, M("p_copper"), x, z0, z1); Solid(V(x * 1.38f, FY + top / 2, zc), V(.66f, top, L));
                }
                Range(-1, 2f, 4.4f); Counter(-1, -4.4f, .68f); Range(1, 2.4f, 4.4f); Counter(1, -.55f, 2.35f); Counter(1, -4.4f, -2f);
                // Shelves with rails, crockery and pots
                foreach (var x in Both)
                {
                    foreach (var (a, b) in new[] { (-4.7f, x < 0 ? .55f : 1.9f) }) { float zc = (a + b) / 2; k.Bevel(V(x * 1.52f, FY + 2.13f, zc), V(.3f, .03f, b - a), .008f, oak); k.Pipe(.008f, 5, brass, V(x * 1.38f, FY + 2.21f, a), V(x * 1.38f, FY + 2.21f, b)); for (float z = a; z <= b + .01f; z += (b - a) / 4) { k.Tube(V(x * 1.38f, FY + 2.13f, z), .007f, .007f, .085f, 5, brass); k.Pipe(.01f, 5, cast, V(x * 1.68f, FY + 1.98f, z), V(x * 1.6f, FY + 2.03f, z), V(x * 1.42f, FY + 2.12f, z)); } }
                    string[] goods = { "brass_pot_01", "can_rusted", "wooden_bowl_01", "can_rusted", "pot_enamel", "food_cans", "can_rusted", "tea_teapot", "wooden_bowl_01", "brass_pot_02", "can_rusted", "food_cans" }; for (int i = 0; i < 12; i++) { float z = -4.45f + i * .42f; if (x > 0 && z > -1.2f && z < -.5f) continue; string g = goods[(i * 5 + (x > 0 ? 3 : 0)) % 12]; Scan(k, g, V(x * 1.53f, FY + 2.146f, z), V(0, i * 53, 0), g switch { "brass_pot_01" => .72f, "pot_enamel" => .8f, "food_cans" => 1.5f, "brass_pot_02" => .78f, _ => 1f }); }
                }
                // Rail of hanging pans over the left range, ladles on hooks
                k.Pipe(.012f, 6, brass, V(-1.12f, FY + 2.36f, 1.95f), V(-1.12f, FY + 2.36f, 4.5f)); for (int i = 0; i < 5; i++) { float z = 2.15f + i * .5f; k.Pipe(.005f, 4, steel, V(-1.12f, FY + 2.375f, z), V(-1.09f, FY + 2.34f, z), V(-1.12f, FY + 2.31f, z)); if (i % 2 == 0) Scan(k, "brass_pan_01", V(-1.12f, FY + 2.32f - .33f, z), V(-90, 0, 90), 1.35f); else k.Pipe(.006f, 5, steel, V(-1.12f, FY + 2.32f, z), V(-1.12f, FY + 2.06f, z), V(-1.1f, FY + 2.02f, z)); if (i % 2 == 1) k.Lump(V(-1.1f, FY + 2.0f, z), V(.045f, .03f, .045f), steel, 1, 0, 9, 5); }
                // Things left on the counters
                Scan(k, "wooden_bowl_01", V(-1.42f, FY + top, -3.35f), V(0, 30, 0)); foreach (var (dx, dz, s) in new[] { (0f, 0f, 1f), (.07f, .05f, .9f), (-.05f, .07f, .95f) }) Scan(k, "yellow_onion", V(-1.42f + dx, FY + top + .035f, -3.35f + dz), V(20, dz * 900, 0), s); Scan(k, "brass_pot_02", V(-1.4f, FY + top, -4.0f), V(0, 60, 0)); Scan(k, "tea_teapot", V(1.42f, FY + top, -4.05f), V(0, -70, 0)); Scan(k, "vintage_oil_lamp", V(1.45f, FY + top, -3.55f), default, .55f); Scan(k, "food_cans", V(1.4f, FY + top, .05f), V(0, 60, 0), 1.6f); Scan(k, "can_rusted", V(1.5f, FY + top, .35f), V(0, 10, 0)); Scan(k, "wooden_bowl_01", V(1.4f, FY + top, -2.4f), V(0, 80, 0)); Scan(k, "wooden_spoon", V(1.4f, FY + top + .085f, -2.4f), V(-14, 50, 0));
                Sack(k, M("p_burlap"), V(-.86f, FY, -4.72f), .2f, .5f, 7); Scan(k, "wooden_crate_01", V(1.36f, FY + top, -2.98f), V(0, 90, 0), .55f);
                k.Box(V(-.98f, FY + 1.6f, -4.985f), V(.56f, .75f, .014f), M("poster_bowl"), "F", true); Scan(k, "wall_clock", V(.95f, FY + 1.75f, -4.98f)); k.Bevel(V(-1.02f, FY + 1.62f, 4.985f), V(.74f, .92f, .02f), .008f, oak, true); k.Box(V(-1.02f, FY + 1.62f, 4.965f), V(.66f, .83f, .01f), M("p_recipes"), "B", true);
                foreach (var z in new[] { 2.5f, -2.5f }) Enamel(k, V(0, FY + 2.24f, z));
                foreach (var s in Both) k.Quad(V(-.6f, FY + .006f, s > 0 ? 3.6f : -4.6f), V(1.2f, 0, 0), V(0, 0, 1f), M("p_burlap"));
            });
            foreach (var z in new[] { 2.5f, -2.5f }) Lamp(train, V(0, FY + 2.12f, z), Warm, 1.7f, 5.6f, C, .06f, .75f); Lamp(train, V(-.75f, FY + .5f, 3.2f), FireLight, .9f, 2.4f, C, .25f); Lamp(train, V(.75f, FY + .4f, 3.4f), FireLight, .7f, 2.2f, C, .25f);
            var vec = V(0, .17f, 0); var size = V(.62f, .36f, .56f); var cook = new List<Cooker> { CookerAt("Soup pot 1", CookerKind.Pot, V(-1.36f, FY + top + .008f, 3.45f), vec, size, -90), CookerAt("Soup pot 2", CookerKind.Pot, V(-1.36f, FY + top + .008f, 2.45f), vec, size, -90), CookerAt("Bread oven", CookerKind.Oven, V(-1.36f, FY, 1.34f), V(0, .8f, 0), V(.68f, 1.6f, 1.14f), 0), CookerAt("Frying pan 1", CookerKind.Pan, V(1.34f, FY + top + .008f, 3.85f), V(0, .08f, 0), V(.62f, .24f, .56f), 90), CookerAt("Frying pan 2", CookerKind.Pan, V(1.34f, FY + top + .008f, 2.85f), V(0, .08f, 0), V(.62f, .24f, .56f), 90) };
            Board("Kneading board", V(-1.32f, FY + top, .15f), true, -90); Board("Cutting board 1", V(-1.32f, FY + top, -1.05f), false, -90); Board("Cutting board 2", V(1.32f, FY + top, 1.6f), false, 90); Board("Cutting board 3", V(-1.32f, FY + top, -2.4f), false, -90);
            var h = Station<HotBox>("Hot box", V(1.36f, FY, -1.27f), V(0, .8f, 0), V(.68f, 1.6f, 1.36f)); Model("Cabinet", h.transform, k =>
            {
                Material cream = M("p_cream"), steel = M("p_steel"), brass = M("p_brass"); k.Bevel(V(.3f, .8f, 0), V(.07f, 1.56f, 1.3f), .01f, steel); foreach (var z in Both) k.Bevel(V(0, .8f, z * .64f), V(.68f, 1.56f, .07f), .015f, cream, true); k.Bevel(V(0, 1.58f, 0), V(.7f, .09f, 1.36f), .025f, cream); k.Bevel(V(0, .05f, 0), V(.66f, .1f, 1.3f), .015f, M("cast")); foreach (var y in new[] { .12f, .6f, 1.08f }) { k.Bevel(V(0, y, 0), V(.62f, .025f, 1.24f), .006f, steel); k.Pipe(.008f, 5, brass, V(-.31f, y + .07f, -.6f), V(-.31f, y + .07f, .6f)); }
                foreach (var z in Both) { k.Bevel(V(-.345f, .8f, z * .64f), V(.03f, 1.5f, .09f), .01f, brass); for (int i = 0; i < 3; i++) k.Tube(V(-.35f, .35f + i * .45f, z * .64f - .03f), .012f, .012f, .06f, 6, steel, AlongZ); } k.Lathe(V(-.35f, 1.58f, .4f), 14, brass, V(0, 0, 90), V(.06f, 0), V(.065f, .02f), V(.05f, .025f), V(.001f, .024f)); k.Pipe(.03f, 8, M("p_copper"), V(.15f, 1.6f, .35f), V(.15f, 1.95f, .35f), V(.24f, 2.05f, .35f), V(.3f, 2.05f, .35f));
            }); Txt("Label", h.transform, V(-.352f, 1.58f, -.1f), .075f, new Color(.25f, .1f, .06f), "HOT MEALS", euler: V(0, 90, 0));
            h.fillVisuals = Enumerable.Range(0, 12).Select(i => { var m = Put((int)ItemId.Meal, h.transform, V(-.1f, .134f + i / 4 * .48f, -.42f + i % 4 * .28f), V(0, i * 70, 0)); m.SetActive(false); return m; }).ToArray(); Heat(train, V(-1f, FY + .7f, 3f), 2.2f, 2.5f);
            var slate = Obj("Slate", train, V(1.05f, FY + 1.62f, 4.96f)); var cb = slate.AddComponent<Chalkboard>(); Model("Board", slate.transform, k => { k.Bevel(V(0, 0, .015f), V(.92f, .68f, .03f), .01f, M("p_oak"), true); k.Quad(V(-.42f, -.3f, -.002f), V(.84f, 0, 0), V(0, .6f, 0), M("p_chalk"), true); k.Bevel(V(0, -.345f, -.03f), V(.8f, .02f, .06f), .006f, M("p_oak"), true); k.Tube(V(.2f, -.33f, -.03f), .008f, .008f, .07f, 6, M("p_flour"), AlongX); }); var chalk = new Color(.92f, .92f, .86f); cb.head = Txt("Head", slate.transform, V(0, .2f, -.008f), .085f, chalk, "0 MEALS", print: true); cb.list = Txt("List", slate.transform, V(-.37f, .11f, -.008f), .058f, chalk, "", TextAnchor.UpperLeft, true); cb.watch = cook.ToArray();
            DoorAt(5f, C, true); DoorAt(-5f, C, false); BreachAt(C, V(-HW, FY + 1.5f, -2.05f), -1); BreachAt(C, V(HW, FY + 1.5f, 2f), 1); BreachAt(C, V(HW, FY + 1.55f, -2.3f), 1);
        }

        /// <summary>Copper extractor hood along the wall over a range.</summary>
        static void Slab2(MeshKit k, Material m, float x, float z0, float z1)
        {
            Vector3[] Row(float y, float reach, float inset) => new[] { V(x * HW, FY + y, z0 + inset), V(x * (HW - reach), FY + y, z0 + inset), V(x * (HW - reach), FY + y, z1 - inset), V(x * HW, FY + y, z1 - inset) }; k.Loft(new List<Vector3[]> { Row(2.13f, .5f, 0), Row(2.2f, .5f, 0), Row(2.52f, .16f, .3f), Row(2.7f, .14f, .32f) }, m); k.Loft(new List<Vector3[]> { Row(2.13f, .5f, 0), Row(2.135f, .485f, .015f), Row(2.2f, .48f, .02f), Row(2.52f, .14f, .32f) }, M("p_blacksteel")); k.Pipe(.012f, 6, M("p_brass"), V(x * (HW - .52f), FY + 2.15f, z0), V(x * (HW - .52f), FY + 2.15f, z1));
        }

        // ---- Pantry and compartments ---------------------------------------------------------------------------

        static void BuildSleeper(MeshKit glass)
        {
            const int C = TrainLayout.Sleeper;
            Body("Saloon", train, k =>
            {
                CarBody(k, glass, C, "p_mahogany", "p_mahogany", "p_floorwood", "p_ceiling", new[] { -10.55f }, new[] { -8.7f, -15.7f }, true, true); Material wood = M("p_mahogany"), oak = M("p_oak"), brass = M("p_brass"), cast = M("cast"), steel = M("p_steel");
                Dado(k, 1, -10.4f, -7.02f); Dado(k, 1, -16.98f, -14.7f); Dado(k, -1, -12.5f, -7.02f); foreach (var x in Both) { k.Quad(V(x * 1.68f - (x > 0 ? 1.1f : 0), FY + .09f, x > 0 ? -7.014f : -7.014f), V(1.1f, 0, 0), V(0, .75f, 0), M("p_panel"), true); k.Bevel(V(x * 1.13f, FY + .86f, -7.02f), V(1.1f, .05f, .05f), .012f, wood, true); }
                for (int i = 0; i < 9; i++) k.Quad(V(-.42f, FY + .012f, -16.6f + i * 1f), V(.84f, 0, 0), V(0, 0, 1f), M("p_carpet"), true);
                Compartment(k); Bunks(k);
                // Ladder to the roof, with its hatch
                foreach (var z in new[] { -12.05f, -11.65f }) k.Tube(V(-1.5f, FY, z), .02f, .02f, 2.72f, 7, steel); for (int i = 0; i < 8; i++) k.Tube(V(-1.5f, FY + .3f + i * .32f, -12.05f), .014f, .014f, .4f, 6, steel, AlongZ); k.Bevel(V(-1.15f, FY + 2.66f, -11.85f), V(.78f, .05f, .78f), .015f, cast); HandRing(k, V(-1.15f, FY + 2.62f, -11.85f), .1f);
                // Pot-bellied stove with its pipe, guard and coal scuttle
                Scan(k, "barrel_stove", V(1.32f, FY + .02f, -11.95f), V(0, -90, 0)); k.Bevel(V(1.32f, FY + .012f, -11.95f), V(.74f, .024f, .78f), .008f, steel); k.Pipe(.06f, 9, M("p_iron"), V(1.32f, FY + .84f, -11.95f), V(1.32f, FY + 2.72f, -11.95f)); foreach (var y in new[] { 1.3f, 2f }) k.Tube(V(1.32f, FY + y, -11.95f), .068f, .068f, .05f, 9, cast); Scan(k, "wooden_bucket_01", V(1.42f, FY, -12.42f), V(0, 60, 0), .55f); for (int i = 0; i < 4; i++) k.Lump(V(1.4f + i % 2 * .06f, FY + .2f, -12.45f + i / 2 * .07f), Vector3.one * .045f, M("p_coal"), i, .22f, 6, 4);
                // Radio cabinet
                k.Bevel(V(1.38f, FY + .35f, -10.86f), V(.56f, .7f, .66f), .015f, wood); k.Quad(V(1.098f, FY + .07f, -11.14f), V(0, 0, .56f), V(0, .56f, 0), M("p_panel"), true); k.Bevel(V(1.37f, FY + .71f, -10.86f), V(.62f, .03f, .7f), .008f, oak);
                // Weapon wall and the end of the car
                k.Bevel(V(-1.685f, FY + 1.42f, -15.95f), V(.03f, 1.5f, 1.75f), .01f, oak); foreach (var y in new[] { 1.85f, 1.4f, .95f }) foreach (var z in new[] { -16.3f, -15.6f }) { k.Pipe(.012f, 5, brass, V(-1.67f, FY + y - .06f, z), V(-1.6f, FY + y - .07f, z), V(-1.53f, FY + y - .06f, z), V(-1.525f, FY + y - .02f, z)); }
                k.Box(V(1.0f, FY + 1.6f, -16.985f), V(.56f, .75f, .014f), M("poster_coal"), "F", true); Scan(k, "old_military_crate", V(1.36f, FY, -16.45f), V(0, 90, 0)); Scan(k, "vintage_suitcase", V(1.36f, FY + .275f, -16.4f), V(90, 80, 0), .85f); Scan(k, "medical_box", V(1.36f, FY + .47f, -16.45f), V(0, 82, 0)); foreach (var x in new[] { .72f, .98f }) CoatHook(k, V(x, FY + 1.75f, -7.02f), 180);
                Opal(k, V(0, 3.9f, -9.2f)); Opal(k, V(0, 3.9f, -14.8f), .14f);
            });
            Solid(V(1.32f, FY + .45f, -11.95f), V(.5f, .9f, .5f)); Lamp(train, V(0, FY + 2.35f, -9.2f), Warm, 1.8f, 5.6f, C, .05f, .55f); Lamp(train, V(0, FY + 2.3f, -14.8f), new Color(1f, .74f, .46f), 1.35f, 5f, C, .1f, .45f); Lamp(train, V(.9f, FY + .4f, -11.95f), FireLight, 1.2f, 2.8f, C, .3f); Heat(train, V(1.2f, FY + .5f, -11.95f), 2.2f, 3f);

            // Table lamp and tea
            var tt = Station<TeaTable>("Tea table", V(1.42f, FY + .74f, -8.7f), V(-.02f, .1f, -.02f), V(.44f, .22f, .5f)); var pot = Obj("Pot", tt.transform, V(-.02f, .012f, -.02f), V(0, 200, 0)); Model("Teapot", pot.transform, k => Scan(k, "tea_teapot", default)); tt.pot = pot.transform; tt.steam = Particles("Steam", tt.transform, V(-.02f, .19f, -.02f), M("fx_alpha"), 4, 1.4f, .12f, V(-.03f, .1f, -.03f), V(.03f, .28f, .03f), new Color(.95f, .95f, .95f, .22f), 1.8f, .02f);
            Model("Tea set", tt.transform, k => { foreach (var (x, z, a) in new[] { (-.14f, .2f, 30f), (-.15f, -.2f, 200f), (.08f, -.23f, 120f) }) { Scan(k, "tea_saucer", V(x, .012f, z), V(0, a, 0)); Scan(k, "tea_cup", V(x, .018f, z), V(0, a, 0)); k.Disc(V(x, .068f, z), .04f, 9, M("p_soup"), true); } });
            Model("Table lamp", train, k => { k.Lathe(default, 14, M("p_brass"), default, V(.001f, 0), V(.075f, 0), V(.078f, .012f), V(.05f, .025f), V(.02f, .04f), V(.026f, .075f), V(.014f, .1f), V(.02f, .15f), V(.012f, .19f), V(.012f, .3f)); var hi = new Vector3[28]; var lo = new Vector3[28]; for (int i = 0; i < 28; i++) { float a = i * Mathf.PI / 14, p = i % 2 == 0 ? 1.05f : .96f; lo[i] = V(Mathf.Cos(a) * .125f * p, .235f, Mathf.Sin(a) * .125f * p); hi[i] = V(Mathf.Cos(a) * .065f * p, .37f, Mathf.Sin(a) * .065f * p); } k.Loft(new List<Vector3[]> { lo, hi }, M("shade"), true); k.Lump(V(0, .4f, 0), Vector3.one * .014f, M("p_brass"), 1, 0, 6, 4); }, V(1.56f, FY + .752f, -8.48f)); Lamp(train, V(1.4f, FY + 1.12f, -8.52f), new Color(1f, .7f, .38f), 1.5f, 3f, C, .04f, .7f);

            var spots = new[] { (ItemId.Potato, -7.6f), (ItemId.Cabbage, -8.42f), (ItemId.Beet, -9.24f), (ItemId.Meat, -10.06f), (ItemId.Flour, -10.88f) };
            foreach (var (item, z) in spots)
            {
                var d = Station<Dispenser>("Crate " + item, V(-1.33f, FY, z), V(0, .4f, 0), V(.7f, .8f, .76f)); d.item = item; Model("Crate", d.transform, k =>
                {
                    Material wood = M("p_crate"); k.Bevel(V(0, .17f, 0), V(.68f, .3f, .74f), .01f, M("p_oak")); foreach (var y in new[] { .38f, .52f, .66f }) { foreach (var s in Both) { k.Bevel(V(s * .325f, y, 0), V(.025f, .115f, .76f), .006f, wood); k.Bevel(V(0, y, s * .365f), V(.64f, .115f, .025f), .006f, wood, true); } } foreach (var sx in Both) foreach (var sz in Both) k.Bevel(V(sx * .3f, .5f, sz * .34f), V(.045f, .4f, .045f), .008f, wood); k.Quad(V(-.31f, .56f, -.35f), V(.62f, 0, 0), V(0, 0, .7f), M("p_burlap")); k.Bevel(V(.342f, .52f, 0), V(.01f, .11f, .46f), .004f, M("chart_paper"));
                }); Txt("Label", d.transform, V(.35f, .52f, 0), .085f, new Color(.16f, .1f, .07f), Items.Name(item).ToUpper(), print: true, euler: V(0, -90, 0));
                d.fillVisuals = Enumerable.Range(0, 8).Select(i => { var m = Put((int)item, d.transform, V(-.15f + i % 2 * .29f, .565f + (i >= 6 ? .1f : 0), -.22f + (i / 2 % 3) * .21f + (i >= 6 ? .1f : 0)), V(0, i * 61, item == ItemId.Meat ? 0 : i * 9)); return m; }).ToArray();
            }
            int n = 0; foreach (var x in Both) foreach (var y in new[] { .38f, 1.42f }) { var b = Station<Bunk>("Bunk " + n, V(x * 1.31f, FY + y, -13.6f), V(0, .3f, 0), V(.72f, .5f, 1.96f), true); b.Index = n++; b.lie = Obj("Lie", b.transform, V(0, .13f, 0)).transform; b.stand = Obj("Stand", train, V(x * .3f, FY + .05f, -13.2f - n * .25f)).transform; }
            void Rack(WeaponId w, Vector3 p, Vector3 e, Vector3 cc, Vector3 cs) { var r = Station<WeaponRack>("Rack " + w, p, cc, cs, true); r.weapon = w; var g = Obj("Weapon", r.transform, default, e); WeaponMesh(g.transform, w, true); r.visual = g; }
            Rack(WeaponId.Rifle, V(-1.59f, FY + 1.8f, -16.25f), V(0, 0, 0), V(.05f, 0, .25f), V(.25f, .34f, 1.5f)); Rack(WeaponId.Smg, V(-1.59f, FY + 1.36f, -16f), V(0, 0, 0), V(.05f, 0, .1f), V(.25f, .34f, 1.2f)); Rack(WeaponId.Faust, V(-1.59f, FY + .93f, -16.05f), V(0, 0, 0), V(.05f, 0, .15f), V(.25f, .34f, 1.4f));
            var am = Station<AmmoChest>("Ammunition", V(-1.36f, FY, -15.85f), V(0, .16f, 0), V(.6f, .32f, .95f)); Model("Chest", am.transform, k => { Scan(k, "old_military_crate", default, V(0, 90, 0), 1.02f); Scan(k, "ammo_box", V(.02f, .28f, -.18f), V(0, 12, 0)); Scan(k, "ammo_box", V(.0f, .28f, .12f), V(0, -8, 0)); for (int i = 0; i < 5; i++) Scan(k, "round", V(.18f, .28f, -.02f + i * .022f), V(0, i * 25, 0)); });
            var lad = Station<GunLadder>("Roof ladder", V(-1.45f, FY, -11.85f), V(0, 1.3f, 0), V(.35f, 2.6f, .6f), true); lad.stand = Obj("Stand", train, V(-.5f, FY + .05f, -11.85f)).transform;
            Station<RadioSet>("Radio", V(1.38f, FY + .72f, -10.86f), V(0, .17f, 0), V(.5f, .36f, .6f)); Model("Radio set", train, k => { k.Bevel(V(.02f, 0, 0), V(.28f, .32f, .46f), .02f, M("p_burl")); k.Quad(V(-.122f, -.155f, .22f), V(0, 0, -.44f), V(0, .31f, 0), M("p_radio_lit"), true); foreach (var z in new[] { .15f, .07f, -.09f, -.17f }) k.Lathe(V(-.125f, -.105f, z), 8, M("p_brass"), V(0, 0, 90), V(.02f, 0), V(.018f, .018f), V(.001f, .02f)); }, V(1.4f, FY + .885f, -10.86f));
            GunNest();
            DoorAt(-7f, C, true); DoorAt(-17f, C, false); BreachAt(C, V(-HW, FY + 1.6f, -8.9f), -1); BreachAt(C, V(HW, FY + 1.6f, -10.9f), 1); BreachAt(C, V(HW, FY + 1.72f, -9.85f), 1);
        }
        static void HandRing(MeshKit k, Vector3 at, float r) => k.Pipe(.01f, 5, M("p_brass"), Enumerable.Range(0, 11).Select(i => at + V(Mathf.Cos(i * .628f) * r, 0, Mathf.Sin(i * .628f) * r)).ToArray());

        static void CoatHook(MeshKit k, Vector3 at, float yaw) { var keep = k.M; k.At(at, V(0, yaw, 0)); var b = M("p_brass"); k.Bevel(V(0, 0, .01f), V(.03f, .09f, .015f), .006f, b); k.Pipe(.007f, 5, b, V(0, .02f, .015f), V(0, .03f, .07f), V(0, .07f, .095f), V(0, .1f, .085f)); k.Pipe(.007f, 5, b, V(0, -.03f, .015f), V(0, -.05f, .05f), V(0, -.035f, .075f), V(0, -.015f, .07f)); k.M = keep; }
        static void Coat(MeshKit k, Vector3 at, float yaw)
        {
            var keep = k.M; k.At(at, V(0, yaw, 0)); Vector3[] Row(float y, float w, float d, int seed) => Enumerable.Range(0, 14).Select(i => { float a = i * Mathf.PI / 7, f = 1 + .14f * Mathf.Sin(a * 5 + seed); return V(Mathf.Cos(a) * w * f, y, Mathf.Sin(a) * d * f + d * .6f); }).ToArray();
            k.Loft(new List<Vector3[]> { Row(.02f, .03f, .03f, 0), Row(-.05f, .14f, .05f, 1), Row(-.14f, .2f, .07f, 1), Row(-.5f, .19f, .07f, 2), Row(-.95f, .22f, .08f, 3) }, M("p_blanket"), true); k.M = keep;
        }

        /// <summary>Two green plush benches face to face, a table under the window, luggage on brass racks, curtains.</summary>
        static void Compartment(MeshKit k)
        {
            Material plush = M("p_plush"), quilt = M("p_quilt"), wood = M("p_mahogany"), brass = M("p_brass"), curtain = M("p_curtain"); const float x0 = .7f, x1 = 1.68f, xc = (x0 + x1) / 2, w = x1 - x0;
            // Partition between the seats and the radio, with a wing end
            k.Bevel(V(xc, FY + 1.05f, -10.42f), V(w, 2.1f, .05f), .012f, wood, true); foreach (var s in Both) k.Quad(V(xc - s * w / 2, FY + .95f, -10.42f + s * .028f), V(s * w, 0, 0), V(0, 1.05f, 0), M("p_panel"), true); k.Bevel(V(x0, FY + 1.05f, -10.42f), V(.07f, 2.14f, .08f), .015f, wood);
            foreach (var (zb, f) in new[] { (-7.05f, -1f), (-10.38f, 1f) })
            {
                float Z(float d) => zb + f * d; // d = distance out from the backrest wall
                k.Bevel(V(xc, FY + .15f, Z(.3f)), V(w, .3f, .52f), .01f, wood, false); Cushion(k, plush, x0 + .05f, x1 - .02f, new[] { V(Z(.06f), .3f), V(Z(.6f), .3f), V(Z(.645f), .34f), V(Z(.65f), .4f), V(Z(.61f), .455f), V(Z(.3f), .47f), V(Z(.06f), .44f) });
                Cushion(k, plush, x0 + .05f, x1 - .02f, new[] { V(Z(.02f), .44f), V(Z(.17f), .45f), V(Z(.19f), .52f), V(Z(.14f), .9f), V(Z(.1f), .95f), V(Z(.02f), .95f) }); Cushion(k, quilt, x0 + .05f, x1 - .02f, new[] { V(Z(.02f), .955f), V(Z(.11f), .955f), V(Z(.15f), .99f), V(Z(.14f), 1.22f), V(Z(.09f), 1.28f), V(Z(.02f), 1.28f) });
                // Wing and armrest at the aisle
                Slab(k, wood, x0 - .005f, x0 + .045f, V(Z(.0f), 0), V(Z(.62f), 0), V(Z(.62f), .6f), V(Z(.56f), .66f), V(Z(.3f), .67f), V(Z(.24f), .78f), V(Z(.22f), 1.22f), V(Z(.14f), 1.32f), V(Z(.0f), 1.34f)); k.Bevel(V(x0 + .02f, FY + .68f, Z(.42f)), V(.08f, .05f, .4f), .02f, M("p_leather"));
            }
            for (int i = 0; i < 2; i++) CoatHook(k, V(1.0f + i * .3f, FY + 1.72f, -10.39f), 0);
            // Pedestal table
            k.Bevel(V(1.42f, FY + .735f, -8.7f), V(.54f, .03f, .78f), .01f, wood); k.Bevel(V(1.42f, FY + .735f, -8.7f), V(.56f, .016f, .8f), .006f, brass); k.Lathe(V(1.5f, FY, -8.7f), 10, brass, default, V(.13f, 0), V(.13f, .015f), V(.03f, .04f), V(.022f, .1f), V(.022f, .66f), V(.06f, .72f));
            // Luggage rack with netting over the window, and another over the seat by the door
            Rack2(k, V(HW - .02f, FY + 2.2f, -8.7f), 1.5f, 90); Rack2(k, V(1.2f, FY + 2.02f, -7.03f), .92f, 180);
            Scan(k, "vintage_suitcase", V(1.5f, FY + 2.215f, -8.95f), V(90, 90, 0), .78f); Scan(k, "vintage_suitcase", V(1.5f, FY + 2.215f, -8.35f), V(90, 97, 0), .66f); Scan(k, "vintage_suitcase", V(1.2f, FY + 2.035f, -7.2f), V(0, 4, 0), .82f);
            // Curtains tied back on a brass rod
            k.Pipe(.012f, 6, brass, V(1.6f, FY + 2.12f, -9.42f), V(1.6f, FY + 2.12f, -7.98f)); foreach (var s in Both) { Vector3[] Row(float y, float inner, float depth) => Enumerable.Range(0, 11).Select(i => { float f = i / 10f; return V(1.6f + Mathf.Sin(f * Mathf.PI * 5) * depth, FY + y, -8.7f + s * Mathf.Lerp(.72f, inner, f)); }).ToArray(); k.Loft(new List<Vector3[]> { Row(2.12f, .4f, .022f), Row(1.7f, .43f, .026f), Row(1.3f, .55f, .02f), Row(1.22f, .6f, .014f), Row(1.12f, .56f, .02f), Row(.86f, .52f, .026f) }, curtain); k.Pipe(.012f, 5, brass, V(1.57f, FY + 1.22f, -8.7f + s * .58f), V(1.565f, FY + 1.21f, -8.7f + s * .66f), V(1.6f, FY + 1.24f, -8.7f + s * .74f)); }
        }
        /// <summary>A stuffed shape: side view (z, height above the floor) pushed along x with rounded ends.</summary>
        static void Cushion(MeshKit k, Material m, float x0, float x1, Vector2[] side)
        {
            var c = side.Aggregate(Vector2.zero, (a, b) => a + b) / side.Length; Vector3[] Row(float x, float s) => side.Select(p => { var q = c + (p - c) * s; return V(x, FY + q.y, q.x); }).ToArray(); var rows = new List<Vector3[]> { Row(x0, .001f), Row(x0, .86f), Row(x0 + .02f, .97f), Row(x0 + .05f, 1f) }; int n = 3; for (int i = 1; i < n; i++) rows.Add(Row(Mathf.Lerp(x0 + .05f, x1 - .05f, i / (float)n), 1f)); rows.AddRange(new[] { Row(x1 - .05f, 1f), Row(x1 - .02f, .97f), Row(x1, .86f), Row(x1, .001f) }); k.Loft(rows, m, true);
        }
        /// <summary>Brass rack sticking out of a wall along local +Z... at a point on the wall, given its width and the way it faces.</summary>
        static void Rack2(MeshKit k, Vector3 at, float w, float yaw)
        {
            var b = M("p_brass"); var keep = k.M; k.At(at, V(0, yaw + 180, 0)); const float d = .34f; k.Pipe(.011f, 6, b, V(-w / 2, 0, 0), V(-w / 2, .0f, d), V(w / 2, .0f, d), V(w / 2, 0, 0)); k.Pipe(.011f, 6, b, V(-w / 2, .08f, d + .01f), V(w / 2, .08f, d + .01f)); int n = Mathf.RoundToInt(w / .065f); for (int i = 1; i < n; i++) { float x = -w / 2 + i * w / n; k.Pipe(.0028f, 3, b, V(x - .03f, 0, 0), V(x + .03f, 0, d)); k.Pipe(.0028f, 3, b, V(x + .03f, 0, 0), V(x - .03f, 0, d)); }
            foreach (var x in new[] { -w / 2 + .08f, w / 2 - .08f }) { k.Pipe(.009f, 5, b, V(x, -.14f, .005f), V(x, -.09f, .1f), V(x, -.012f, d - .02f), V(x, .08f, d + .01f)); k.Bevel(V(x, -.08f, .008f), V(.035f, .18f, .014f), .006f, b); } k.M = keep;
        }

        static void Bunks(MeshKit k)
        {
            Material wood = M("p_mahogany"), brass = M("p_brass"), blanket = M("p_blanket"), linen = M("p_linen"), curtain = M("p_curtain");
            foreach (var x in Both)
            {
                foreach (var z in new[] { -12.55f, -14.65f }) foreach (var xx in new[] { .97f, 1.65f }) k.Bevel(V(x * xx, FY + 1.06f, z), V(.07f, 2.12f, .07f), .015f, wood); foreach (var z in new[] { -12.55f, -14.65f }) { k.Bevel(V(x * 1.31f, FY + .95f, z), V(.64f, 1.72f, .03f), .008f, wood, true); foreach (var s in Both) k.Quad(V(x * 1.31f - s * .3f, FY + .75f, z + s * .017f), V(s * .6f, 0, 0), V(0, .95f, 0), M("p_panel"), true); }
                foreach (var y in new[] { .38f, 1.42f })
                {
                    k.Bevel(V(x * 1.31f, FY + y, -13.6f), V(.72f, .08f, 2.06f), .012f, wood); k.Bevel(V(x * 1.31f, FY + y + .1f, -13.6f), V(.64f, .13f, 1.96f), .035f, linen); k.Loft(new List<Vector3[]> { BlanketRow(x, FY + y + .17f, -13.95f, 0), BlanketRow(x, FY + y + .185f, -13.88f, .01f), BlanketRow(x, FY + y + .18f, -13.4f, .02f), BlanketRow(x, FY + y + .19f, -13f, .0f), BlanketRow(x, FY + y + .17f, -12.63f, .01f) }, blanket, false, false); k.Bevel(V(x * 1.31f, FY + y + .195f, -13.93f), V(.66f, .025f, .16f), .01f, linen);
                    k.Lump(V(x * 1.31f, FY + y + .19f, -14.36f), V(.26f, .07f, .17f), linen, 3, .06f, 12, 6); k.Pipe(.012f, 6, brass, V(x * .965f, FY + y + .04f, -13.0f), V(x * .96f, FY + y + .27f, -13.05f), V(x * .96f, FY + y + .27f, -13.95f), V(x * .965f, FY + y + .04f, -14.0f)); Solid(V(x * 1.31f, FY + y + .06f, -13.6f), V(.72f, .22f, 2.1f));
                }
                k.Pipe(.012f, 6, brass, V(x * .95f, FY + 2.12f, -14.65f), V(x * .95f, FY + 2.12f, -12.55f)); foreach (var (a, b) in new[] { (-12.6f, -12.92f), (-14.6f, -14.3f) }) { Vector3[] Row(float y) => Enumerable.Range(0, 9).Select(i => V(x * (.95f + Mathf.Sin(i * Mathf.PI * .5f) * .025f), FY + y, Mathf.Lerp(a, b, i / 8f))).ToArray(); k.Loft(new List<Vector3[]> { Row(2.12f), Row(1.5f), Row(.8f) }, curtain); }
                k.Pipe(.012f, 5, brass, V(x * .93f, FY + .5f, -12.5f), V(x * .93f, FY + 1.6f, -12.5f)); // hand hold for the top bunk
            }
        }
        static Vector3[] BlanketRow(float x, float y, float z, float lump) => new[] { V(x * .955f, y - .14f, z), V(x * .965f, y - .02f, z), V(x * 1.02f, y + lump, z), V(x * 1.31f, y + .02f + lump, z), V(x * 1.6f, y + lump, z), V(x * 1.655f, y - .08f, z) };

        static void GunNest()
        {
            Model("Gun nest", train, k => { for (int i = 0; i < 12; i++) { float a = i / 12f * Mathf.PI * 2; for (int j = 0; j < 2; j++) k.At(V(Mathf.Cos(a + j * .26f) * 1.12f, 4.38f + j * .19f - Mathf.Abs(Mathf.Cos(a + j * .26f)) * .06f, -12 + Mathf.Sin(a + j * .26f) * 1.12f), V(0, -(a + j * .26f) * Mathf.Rad2Deg, 0)).Lump(Vector3.zero, V(.19f, .12f, .33f), Sn("p_burlap", .7f), i + j * 20, .05f, 10, 6); } k.Home(); k.Lathe(V(0, 4.36f, -12f), 18, Sn("p_iron", .5f), default, V(.95f, 0), V(.95f, .04f), V(.001f, .05f)); });
            var gun = Obj("Roof gun", train, V(0, 4.62f, -12f)); Model("Post", gun.transform, k => k.Lathe(V(0, -.3f, 0), 10, M("cast"), default, V(.16f, 0), V(.14f, .06f), V(.05f, .1f), V(.045f, .3f))); var yaw = Obj("Yaw", gun.transform); Model("Yoke", yaw.transform, k => { foreach (var x in Both) k.Bevel(V(x * .1f, .02f, .02f), V(.02f, .16f, .1f), .005f, M("cast")); k.Bevel(V(0, -.04f, .02f), V(.22f, .03f, .1f), .008f, M("cast"), true); }); var pit = Obj("Pitch", yaw.transform);
            Model("Guns", pit.transform, k =>
            {
                Material dark = M("p_blacksteel"), cast = M("cast"), steel = M("p_steel");
                foreach (var x in new[] { -.13f, .13f })
                {
                    k.Bevel(V(x, 0, .42f), V(.075f, .1f, .56f), .012f, dark); k.Bevel(V(x, .055f, .4f), V(.06f, .025f, .36f), .008f, cast); k.Tube(V(x, .01f, .68f), .038f, .038f, .6f, 10, dark, AlongZ); for (int i = 0; i < 6; i++) foreach (var a in new[] { 45f, 135f, 225f, 315f }) { float r = .0385f; k.At(V(x + Mathf.Cos(a * Mathf.Deg2Rad) * r, .01f + Mathf.Sin(a * Mathf.Deg2Rad) * r, .75f + i * .085f), V(0, 0, a)).Box(Vector3.zero, V(.003f, .018f, .045f), cast); } k.Home(); k.Lathe(V(x, .01f, 1.26f), 10, cast, AlongZ, V(.018f, 0), V(.018f, .16f), V(.03f, .18f), V(.036f, .26f), V(.026f, .26f), V(.014f, .18f));
                    k.Lathe(V(x * 1.9f - .045f * Mathf.Sign(x), -.03f, .42f), 14, M("p_armor"), V(0, 0, x > 0 ? -90 : 90), V(.001f, 0), V(.13f, 0), V(.135f, .01f), V(.135f, .085f), V(.12f, .1f), V(.001f, .1f)); k.Pipe(.012f, 6, M("p_oak"), V(x, -.02f, .15f), V(x, -.03f, .06f), V(x, -.12f, .03f)); k.Tube(V(x, .02f, .3f), .007f, .007f, .07f, 5, steel, V(0, 0, x > 0 ? -90 : 90));
                }
                k.Bevel(V(0, -.01f, .5f), V(.2f, .03f, .1f), .008f, steel, true); Ring(k, dark, V(0, .235f, .95f), .085f, .003f, 18, 4); Ring(k, dark, V(0, .235f, .95f), .04f, .0025f, 12, 4); foreach (var a in new[] { 0f, 90f }) k.At(V(0, .235f, .95f), V(0, 0, a)).Box(Vector3.zero, V(.17f, .0025f, .0025f), dark); k.Home(); k.Tube(V(0, .04f, .95f), .005f, .005f, .11f, 5, dark); k.Tube(V(0, .05f, .25f), .004f, .004f, .18f, 5, dark); k.Lump(V(0, .235f, .25f), Vector3.one * .006f, dark, 1, 0, 5, 4);
            }, V(0, .04f, 0));
            var mg = gun.AddComponent<MountedGun>(); mg.yawPivot = yaw.transform; mg.pitchPivot = pit.transform; mg.muzzle = Obj("Muzzle", pit.transform, V(0, .05f, 1.55f)).transform;
        }
    }
}
