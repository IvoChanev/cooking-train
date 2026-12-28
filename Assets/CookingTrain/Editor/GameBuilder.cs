using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;

namespace CookingTrain.EditorTools
{
    /// <summary>
    /// Generates every prefab and the game scene from code. Menu: Cooking Train > Rebuild.
    /// Scans, people and photo textures in Art/ are inputs; replace any of them and rebuild.
    /// </summary>
    public static partial class GameBuilder
    {
        public const string Root = "Assets/CookingTrain/"; const string Prefabs = Root + "Prefabs/", Meshes = Root + "Art/Meshes/", Mats = Root + "Art/Materials/";
        /// <summary>When true, generated textures and sounds are remade even if the files exist.</summary>
        public static bool Force;
        static readonly Dictionary<string, Material> mats = new(); static GameAssets ga;

        [MenuItem("Cooking Train/Rebuild Prefabs and Scene")] public static void Rebuild() { Force = false; Build(); }
        [MenuItem("Cooking Train/Rebuild Everything (overwrites generated textures and sounds)")] public static void RebuildAll() { if (Application.isBatchMode || EditorUtility.DisplayDialog("Rebuild everything", "This regenerates the generated textures and all sounds, replacing any you changed by hand.", "Rebuild", "Cancel")) { Force = true; Build(); Force = false; } }

        public static void Build()
        {
            foreach (var d in new[] { Prefabs, Meshes, Mats }) Directory.CreateDirectory(d);
            usedMeshes.Clear(); ModelBytes.Forget(); TexGen.All(); AudioGen.All(); AssetDatabase.Refresh();
            mats.Clear(); MeshKit.Tiling.Clear(); Materials();
            string path = Root + "Resources/GameAssets.asset"; ga = AssetDatabase.LoadAssetAtPath<GameAssets>(path); if (ga == null) { ga = ScriptableObject.CreateInstance<GameAssets>(); AssetDatabase.CreateAsset(ga, path); }
            Font F(string n) => AssetDatabase.LoadAssetAtPath<Font>(Root + "Art/Fonts/" + n + ".ttf") ?? throw new Exception("Missing font " + n); ga.printFont = F("SpecialElite-Regular"); ga.deviceFont = F("BarlowCondensed-SemiBold");
            ga.sfx = Enum.GetNames(typeof(Sfx)).Select(n => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioGen.Dir + n + ".wav")).ToArray(); ga.loops = Enum.GetNames(typeof(Loop)).Select(n => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioGen.Dir + "Loop_" + n + ".wav")).ToArray();
            for (int i = 0; i < ga.sfx.Length; i++) if (ga.sfx[i] == null) throw new Exception("Missing sound " + (Sfx)i); if (ga.loops.Any(l => l == null)) throw new Exception("Missing loop");
            ga.skylines = new[] { "sky_nuremberg_spires", "sky_nuremberg_roofs", "sky_nuremberg_street" }.Select(Tex).ToArray();
            ga.ui = Directory.GetFiles(TexGen.Dir + "UI", "*.png").Select(f => AssetDatabase.LoadAssetAtPath<Sprite>(f.Replace('\\', '/'))).ToArray(); if (ga.ui.Any(s => s == null)) throw new Exception("Missing texture in UI");
            BuildItems(); BuildCharacters(); BuildEnemies(); BuildScenery();
            EditorUtility.SetDirty(ga); AssetDatabase.SaveAssets();
            BuildScene();
            RenderIcons();
            EditorUtility.SetDirty(ga); AssetDatabase.SaveAssets(); Debug.Log("Cooking Train: rebuild finished.");
        }

        // ---- Materials -----------------------------------------------------------------------------------------

        static Texture2D Tex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>(TexGen.Dir + n + ".png") ?? throw new Exception("Missing texture " + n);
        static Material Mat(string name, string shader, Action<Material> set)
        {
            string p = Mats + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); var sh = Shader.Find("CookingTrain/" + shader) ?? throw new Exception("Missing shader " + shader);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); } else m.shader = sh; set(m); EditorUtility.SetDirty(m); return mats[name] = m;
        }
        /// <summary>Tiling is texture repeats per metre. Every surface is drawn from both sides.</summary>
        static Material Lit(string name, string tex, float tiling, Color? tint = null, float snow = 0, Color? emission = null, float cutoff = 0, float affine = .55f)
        {
            var m = Mat(name, "PSX Lit", x => { x.SetTexture("_MainTex", Tex(tex)); x.SetColor("_Color", tint ?? Color.white); x.SetFloat("_Snow", snow); x.SetColor("_Emission", emission ?? Color.black); x.SetFloat("_Cutoff", cutoff); x.SetFloat("_Cull", 0); x.SetFloat("_Affine", affine); x.SetFloat("_FogScale", 1); });
            MeshKit.Tiling[m] = tiling; return m;
        }
        /// <summary>A named material, or one made on the spot from the photo texture of that name at 128 pixels to the metre.</summary>
        static Material M(string n)
        {
            if (mats.TryGetValue(n, out var m)) return m; if (!(n.StartsWith("p_") || n.StartsWith("m_") || n.StartsWith("h_") || n.StartsWith("poster"))) throw new Exception("No material " + n);
            return Lit(n, n, 128f / Tex(n).width, null, 0, null, 0, n[0] == 'p' ? .55f : .25f);
        }
        /// <summary>The same surface left out in the snow.</summary>
        static Material Sn(string n, float snow = .85f) { string key = n + "_snow" + Mathf.RoundToInt(snow * 10); if (mats.TryGetValue(key, out var m)) return m; var b = M(n); return Lit(key, n, MeshKit.Tiling[b], null, snow, null, 0, b.GetFloat("_Affine")); }

        static void Materials()
        {
            Lit("p_ground", "p_ground", .09f); Lit("p_snow", "p_snow", .22f); Lit("rail", "p_steel", 1f, new Color(.62f, .56f, .52f)); Lit("tie", "p_bark", .8f, new Color(.8f, .75f, .72f), .35f); Lit("p_bark", "p_bark", .7f, null, .7f); Lit("p_brick", "p_brick", .36f, null, .9f); Lit("p_plaster", "p_plaster", .3f, null, .9f); Lit("p_concrete", "p_concrete", .4f, null, .7f); Lit("p_cobble", "p_cobble", .4f, null, .5f);
            Lit("grate", "p_steel", 1f, new Color(.5f, .5f, .52f), .38f); Lit("cast", "p_blacksteel", 1f, new Color(.62f, .62f, .64f)); Lit("bright", "p_steel", 1f, new Color(1.25f, 1.25f, 1.25f));
            Lit("plane_skin", "p_armor", .4f, new Color(.62f, .64f, .6f)).SetFloat("_FogScale", .35f); Lit("plane_dark", "p_blacksteel", 1f, new Color(.5f, .5f, .52f)).SetFloat("_FogScale", .35f); Lit("tank", "p_armor", .45f, null, .45f); Lit("wreck", "p_rust", .5f, new Color(.72f, .66f, .62f), .75f);
            Lit("lamp", "lampglass", 1f, Color.black, 0, new Color(1.5f, 1.2f, .8f)); Lit("opal", "lampglass", 1f, Color.black, 0, new Color(1.15f, 1.02f, .82f)); Lit("headlamp", "lampglass", 1f, Color.black, 0, new Color(2.4f, 2.2f, 1.8f)); Lit("shade", "p_linen", 5f, new Color(.9f, .62f, .34f), 0, new Color(.75f, .42f, .16f)); Lit("lit_window", "lampglass", 1f, Color.black, 0, new Color(1.1f, .66f, .28f)); Lit("glint", "lampglass", 1f, Color.black, 0, new Color(.1f, .05f, .03f)); Lit("red_lens", "lampglass", 1f, Color.black, 0, new Color(1.1f, .1f, .05f));
            Lit("p_ember", "p_ember", 1.4f, Color.black, 0, Color.white); Lit("red", "p_iron", .5f, new Color(1.5f, .28f, .2f)); Lit("door_paint", "p_door", .3f, new Color(.95f, .97f, 1f)); Lit("ink", "p_blacksteel", 1f, new Color(.1f, .09f, .08f)); Lit("chalk_mark", "lampglass", 1f, Color.black, 0, new Color(1.5f, 1.25f, .6f)); Lit("chart_paper", "p_linen", 1.4f, new Color(1.1f, 1f, .8f)); Lit("plate", "lampglass", 1f); Lit("stripe", "p_linen", 1f, new Color(.95f, .92f, .86f), .3f);
            foreach (var d in new[] { "pressure", "fire", "speed", "water" }) Lit("p_dial_" + d, "p_dial_" + d, 1f, null, 0, new Color(.16f, .13f, .09f), .5f, 0); Lit("p_crest", "p_crest", 1f, null, 0, null, .5f, 0); foreach (var d in new[] { "p_chalk", "p_recipes", "p_radio", "poster_coal", "poster_bowl" }) Lit(d, d, 1f, null, 0, null, 0, 0); Lit("p_radio_lit", "p_radio", 1f, null, 0, new Color(.5f, .38f, .2f), 0, 0);
            Lit("hole", "hole", 1f, null, 0, null, .5f); Lit("window_ruin", "window_ruin", 1f); Lit("p_fir", "p_fir", 1f, null, 0, null, .4f, 0); Lit("m_wall_clock_1", "lampglass", 1f, new Color(.02f, .02f, .02f)); Lit("p_curtain", "p_curtain", 1.2f);
            void Tint(string n, float r, float g, float b) => M(n).SetColor("_Color", new Color(r, g, b)); Tint("p_mahogany", .92f, 1.22f, 1.25f); Tint("p_panel", .95f, 1.22f, 1.22f); Tint("p_oak", 1.12f, 1.18f, 1.18f); Tint("p_crate", 1.45f, 1.42f, 1.36f); Tint("p_copper", .98f, 1.12f, 1.12f); Tint("m_wooden_cutting_board", 1.55f, 1.55f, 1.45f); Tint("p_cabgreen", 1.25f, 1.3f, 1.25f); Lit("ember_bar", "lampglass", 1f, Color.black, 0, new Color(1.5f, .5f, .12f));
            Mat("glass", "PSX Glass", x => { x.SetTexture("_MainTex", Tex("p_glass")); x.SetColor("_Color", new Color(1, 1, 1, .85f)); }); Mat("clear", "PSX Glass", x => { x.SetTexture("_MainTex", Tex("lampglass")); x.SetColor("_Color", new Color(.7f, .8f, .85f, .16f)); });
            void Part(string n, string tex, float dst, float lit, float outdoor, float boost) => Mat(n, "PSX Particle", x => { x.SetTexture("_MainTex", Tex(tex)); x.SetFloat("_Dst", dst); x.SetFloat("_Lit", lit); x.SetFloat("_OutdoorOnly", outdoor); x.SetFloat("_Boost", boost); x.SetColor("_Tint", Color.white); });
            Part("fx_alpha", "fx_puff", 10, 1, 0, 1); Part("fx_add", "fx_flash", 1, 0, 0, 1.6f); Part("fx_line", "lampglass", 1, 0, 0, 1.6f); Part("fx_flash", "fx_flash", 1, 0, 0, 2.2f); Part("fx_halo", "fx_halo", 1, 0, 0, 1); Part("fx_bit", "fx_spark", 10, 1, 0, 1.2f); Part("fx_flake", "fx_spark", 10, 1, 1, 1.35f); Part("fx_flake_in", "fx_spark", 10, 1, 0, 1.35f); Part("fx_smoke_out", "fx_puff", 10, 1, 1, 1); Part("fx_haze", "fx_puff", 10, 1, 2, 1); Part("fx_fire", "fx_puff", 1, 0, 0, 1.5f);
            Mat("sky", "PSX Sky", _ => { }); Mat("backdrop", "PSX Backdrop", x => x.SetTexture("_MainTex", Tex("sky_nuremberg_spires"))); Mat("retro_ui", "Retro Screen", _ => { }); Mat("world_text", "PSX Text", _ => { });
        }

        // ---- Helpers -------------------------------------------------------------------------------------------

        static Vector3 V(float x, float y, float z) => new(x, y, z);
        static Vector2 V(float x, float y) => new(x, y);
        static readonly Vector3 AlongZ = new(90, 0, 0), AlongX = new(0, 0, -90);
        static readonly float[] Both = { -1f, 1f };

        static GameObject Obj(string name, Transform parent = null, Vector3 pos = default, Vector3 euler = default) { var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(euler); return g; }
        static readonly HashSet<string> usedMeshes = new();
        static Mesh SaveMesh(Mesh mesh, string id)
        {
            id = string.Concat(id.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_')); string u = id; for (int i = 2; !usedMeshes.Add(u); i++) u = id + i;
            string p = Meshes + u + ".asset"; mesh.name = u; var old = AssetDatabase.LoadAssetAtPath<Mesh>(p); if (old == null) { AssetDatabase.CreateAsset(mesh, p); return mesh; } EditorUtility.CopySerialized(mesh, old); return old;
        }
        static void Plain(Renderer r) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; }
        /// <summary>Saves a mesh as an asset and puts it on a new object.</summary>
        static GameObject Model(string name, Transform parent, Action<MeshKit> build, Vector3 pos = default, Vector3 euler = default, float cell = 1f)
        {
            var g = Obj(name, parent, pos, euler); var k = new MeshKit { Cell = cell }; build(k); var mesh = SaveMesh(k.Build(name, out var ms), (parent != null ? parent.root.name + "_" : "") + name);
            g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = ms; Plain(r); return g;
        }
        /// <summary>A model that is also solid, exactly as it looks.</summary>
        static GameObject Body(string name, Transform parent, Action<MeshKit> build, Vector3 pos = default, Vector3 euler = default) { var g = Model(name, parent, build, pos, euler); g.AddComponent<MeshCollider>().sharedMesh = g.GetComponent<MeshFilter>().sharedMesh; return g; }
        static BoxCollider Col(GameObject g, Vector3 c, Vector3 s, bool trigger = false) { var b = g.AddComponent<BoxCollider>(); b.center = c; b.size = s; b.isTrigger = trigger; return b; }
        static GameObject SavePrefab(GameObject g, string name) { string dir = Path.GetDirectoryName(Prefabs + name); if (!AssetDatabase.IsValidFolder(dir.Replace((char)92, (char)47))) { Directory.CreateDirectory(dir); AssetDatabase.Refresh(); } var p = PrefabUtility.SaveAsPrefabAsset(g, Prefabs + name + ".prefab"); UnityEngine.Object.DestroyImmediate(g); return p; }
        static PsxLight Lamp(Transform parent, Vector3 pos, Color c, float intensity, float range, int car, float flicker = .08f, float halo = 0) { var l = Obj("Light", parent, pos).AddComponent<PsxLight>(); l.color = c; l.intensity = intensity; l.range = range; l.car = car; l.flicker = flicker; if (halo > 0) Glow(l.transform, default, c, halo, .5f, car, l); return l; }
        static Halo Glow(Transform parent, Vector3 pos, Color c, float size, float strength, int car, PsxLight follow = null) { var h = Obj("Halo", parent, pos).AddComponent<Halo>(); h.size = size; h.strength = strength; h.color = c; h.car = car; h.follow = follow; return h; }
        static WorldText Txt(string name, Transform parent, Vector3 pos, float height, Color c, string text = "", TextAnchor anchor = TextAnchor.MiddleCenter, bool print = false, float glow = 0, Vector3 euler = default)
        {
            var g = Obj(name, parent, pos, euler); var t = g.AddComponent<TextMesh>(); t.font = print ? ga.printFont : ga.deviceFont; t.fontSize = 48; t.characterSize = height * 10f / 48f; t.anchor = anchor; t.alignment = anchor is TextAnchor.UpperLeft or TextAnchor.MiddleLeft ? TextAlignment.Left : TextAlignment.Center; t.color = c; t.text = text; t.richText = false; Plain(g.GetComponent<MeshRenderer>()); var w = g.AddComponent<WorldText>(); w.print = print; w.glow = glow; return w;
        }

        static ParticleSystem Particles(string name, Transform parent, Vector3 pos, Material mat, float rate, float life, float size, Vector3 velMin, Vector3 velMax, Color c, float grow = 1.6f, float radius = .1f, bool world = true, bool play = true, int max = 200)
        {
            var g = Obj(name, parent, pos); var ps = g.AddComponent<ParticleSystem>(); var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(life * .7f, life); m.startSize = new ParticleSystem.MinMaxCurve(size * .6f, size); m.startSpeed = 0; m.startColor = c; m.maxParticles = max; m.playOnAwake = play; m.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local; m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            var e = ps.emission; e.rateOverTime = rate; var s = ps.shape; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = radius; var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(velMin.x, velMax.x); v.y = new ParticleSystem.MinMaxCurve(velMin.y, velMax.y); v.z = new ParticleSystem.MinMaxCurve(velMin.z, velMax.z);
            var z = ps.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, .5f, 1, grow)); var col = ps.colorOverLifetime; col.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(0, 1) }); col.color = gr;
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return ps;
        }
        static AudioSource Loop3D(GameObject g, Loop l, float vol, float range) { var a = g.AddComponent<AudioSource>(); a.clip = ga.loops[(int)l]; a.loop = true; a.playOnAwake = true; a.spatialBlend = 1; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 4; a.maxDistance = range; a.volume = vol; a.dopplerLevel = 0; return a; }

        // ---- Shapes --------------------------------------------------------------------------------------------

        static void Scan(MeshKit k, string model, Vector3 at, Vector3 euler = default, float scale = 1f) { k.At(at, euler, scale); k.Scan(model, M); k.Home(); }
        /// <summary>Rings of an ellipse along z: fuselages, noses, sacks laid down.</summary>
        static void Hull(MeshKit k, Material m, int sides, params (float z, float y, float rx, float ry)[] rings)
        {
            var rows = rings.Select(r => Enumerable.Range(0, sides).Select(i => { float a = i / (float)sides * Mathf.PI * 2; return V(Mathf.Cos(a) * r.rx, r.y + Mathf.Sin(a) * r.ry, r.z); }).ToArray()).ToList(); k.Loft(rows, m, true);
        }
        /// <summary>A wing or tail: sections (span position, height, leading edge z, chord, thickness).</summary>
        static void Wing(MeshKit k, Material m, bool upright, params (float s, float y, float z, float chord, float thick)[] secs)
        {
            var shape = new[] { V(0, 0f), V(.12f, .75f), V(.4f, 1f), V(.75f, .5f), V(1f, .04f), V(.75f, -.35f), V(.4f, -.6f), V(.12f, -.5f) };
            var rows = secs.Select(q => shape.Select(p => upright ? V(q.y + p.y * q.thick, q.s, q.z - p.x * q.chord) : V(q.s, q.y + p.y * q.thick, q.z - p.x * q.chord)).ToArray()).ToList(); var last = rows[^1]; var c = last.Aggregate(Vector3.zero, (a, b) => a + b) / last.Length; rows.Add(last.Select(_ => c).ToArray()); k.Loft(rows, m, true);
        }
        /// <summary>A side view (z, y) pushed out sideways from x0 to x1, closed at both ends.</summary>
        static void Slab(MeshKit k, Material m, float x0, float x1, params Vector2[] side)
        {
            for (int i = 0; i < side.Length; i++) { var a = side[i]; var b = side[(i + 1) % side.Length]; k.Quad(V(x0, a.y, a.x), V(x1 - x0, 0, 0), V(0, b.y - a.y, b.x - a.x), m); }
            var mid = side.Aggregate(Vector2.zero, (a, b) => a + b) / side.Length; foreach (var x in new[] { x0, x1 }) for (int i = 0; i < side.Length; i++) { var a = side[i]; var b = side[(i + 1) % side.Length]; k.Loft(new List<Vector3[]> { new[] { V(x, a.y, a.x), V(x, b.y, b.x) }, new[] { V(x, mid.y, mid.x), V(x, mid.y, mid.x) } }, m); }
        }
        /// <summary>A plan (x, z) raised from y0 to y1 while drawing in, with a lid.</summary>
        static void Plan(MeshKit k, Material m, float y0, float y1, float draw, params Vector2[] plan)
        {
            var c = plan.Aggregate(Vector2.zero, (a, b) => a + b) / plan.Length; var lo = new List<Vector3>(); var hi = new List<Vector3>(); var mid = V(c.x, y1, c.y);
            for (int i = 0; i < plan.Length; i++) { var a = plan[i]; var b = plan[(i + 1) % plan.Length]; var au = c + (a - c) * draw; var bu = c + (b - c) * draw; k.Loft(new List<Vector3[]> { new[] { V(a.x, y0, a.y), V(b.x, y0, b.y) }, new[] { V(au.x, y1, au.y), V(bu.x, y1, bu.y) } }, m); k.Loft(new List<Vector3[]> { new[] { V(au.x, y1, au.y), V(bu.x, y1, bu.y) }, new[] { mid, mid } }, m); }
        }
        /// <summary>A bent ring, such as a hand wheel or a rim, about local z.</summary>
        static void Ring(MeshKit k, Material m, Vector3 c, float r, float tube, int sides = 14, int around = 5) { var p = new Vector3[sides + 1]; for (int i = 0; i <= sides; i++) { float a = i / (float)sides * Mathf.PI * 2; p[i] = c + V(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0); } k.Pipe(tube, around, m, p); }
        static void Rope(MeshKit k, Material m, float r, Vector3 a, Vector3 b, float sag, int n = 6) => k.Pipe(r, 4, m, Enumerable.Range(0, n + 1).Select(i => { float f = i / (float)n; return Vector3.Lerp(a, b, f) + Vector3.down * (sag * 4 * f * (1 - f)); }).ToArray());
        static void Sack(MeshKit k, Material m, Vector3 at, float r, float h, int seed) { var g = new System.Random(seed); float R() => 1 + ((float)g.NextDouble() - .5f) * .12f; var rows = new List<Vector3[]>(); foreach (var (y, w) in new[] { (0f, .72f), (.06f, .98f), (.32f, 1.06f), (.6f, .95f), (.8f, .66f), (.88f, .3f), (.95f, .42f), (1f, .38f) }) { var row = new Vector3[10]; for (int i = 0; i < 10; i++) { float a = i * .6283f; float q = w * R() * r; row[i] = at + V(Mathf.Cos(a) * q, y * h, Mathf.Sin(a) * q * .82f); } rows.Add(row); } k.Loft(rows, m, true); k.Disc(at + V(0, h * .97f, 0), r * .36f, 8, m, true); }

        // ---- Items ---------------------------------------------------------------------------------------------

        static void ItemMesh(MeshKit k, ItemId id)
        {
            void Plate() => Scan(k, "wooden_cutting_board", V(0, 0, 0), default, .62f);
            void Heap(string skin, string cut, int seed, Vector3 s, int n = 11) { Plate(); var g = new System.Random(seed); for (int i = 0; i < n; i++) k.At(V((float)g.NextDouble() * .17f - .085f, .035f + i % 3 * .016f, (float)g.NextDouble() * .09f - .045f), V((float)g.NextDouble() * 40 - 20, i * 47, (float)g.NextDouble() * 40 - 20)).Bevel(Vector3.zero, s, Mathf.Min(s.x, s.y) * .25f, M(i % 3 == 0 ? skin : cut)); k.Home(); }
            switch (id)
            {
                case ItemId.Potato: k.At(V(0, .036f, 0), V(0, 0, 84), 1.25f); k.Lump(Vector3.zero, V(.031f, .052f, .034f), M("p_potato"), 3, .07f, 9, 7); k.At(V(.05f, .034f, .05f), V(0, 60, 80), 1.1f); k.Lump(Vector3.zero, V(.03f, .048f, .033f), M("p_potato"), 9, .08f, 9, 7); k.Home(); break;
                case ItemId.Cabbage: k.Lump(V(0, .1f, 0), V(.112f, .1f, .112f), M("p_cabbage"), 7, .035f, 12, 8); for (int i = 0; i < 5; i++) k.At(V(0, .02f, 0), V(0, i * 72, 0)).Loft(new List<Vector3[]> { new[] { V(-.03f, 0, .05f), V(0, 0, .06f), V(.03f, 0, .05f) }, new[] { V(-.075f, .05f, .105f), V(0, .045f, .122f), V(.075f, .05f, .105f) }, new[] { V(-.06f, .13f, .118f), V(0, .135f, .145f), V(.06f, .13f, .118f) } }, M("p_cabbage")); k.Home(); break;
                case ItemId.Beet: k.Lump(V(0, .07f, 0), V(.066f, .062f, .066f), M("p_beet"), 5, .05f, 10, 7); k.Tube(V(0, .012f, 0), .002f, .012f, .02f, 5, M("p_beet")); for (int i = 0; i < 4; i++) k.Pipe(.005f, 4, M("p_beet_cut"), V(0, .125f, 0), V(Mathf.Cos(i * 1.6f) * .015f, .16f, Mathf.Sin(i * 1.6f) * .015f), V(Mathf.Cos(i * 1.6f) * .045f, .19f, Mathf.Sin(i * 1.6f) * .045f)); break;
                case ItemId.Meat: Scan(k, "can_rusted", Vector3.zero, V(0, 20, 0), 1.05f); break;
                case ItemId.Flour: Sack(k, M("p_burlap"), Vector3.zero, .105f, .27f, 5); k.At(V(0, .235f, 0)); Ring(k, M("p_bark"), Vector3.zero, .036f, .005f, 8, 4); k.Home(); break;
                case ItemId.PotatoCut: Heap("p_potato", "p_potato_cut", 1, V(.05f, .02f, .042f)); break; case ItemId.CabbageCut: Heap("p_cabbage", "p_cabbage_cut", 2, V(.07f, .012f, .03f), 14); break; case ItemId.BeetCut: Heap("p_beet_cut", "p_beet_cut", 3, V(.046f, .022f, .04f)); break; case ItemId.MeatCut: Heap("p_meat", "p_meat", 4, V(.085f, .018f, .062f), 6); break;
                case ItemId.Dough: k.Lump(Vector3.zero, V(.115f, .085f, .115f), M("p_dough"), 6, .04f, 12, 6, true); break;
                case ItemId.SnowBucket: case ItemId.Slop: Scan(k, "wooden_bucket_01", Vector3.zero, default, .78f); k.Lump(V(0, .17f, 0), V(.118f, id == ItemId.Slop ? .02f : .085f, .11f), M(id == ItemId.Slop ? "p_slop" : "p_snow"), 8, .1f, 10, 4, true); break;
                case ItemId.Coal: { var g = new System.Random(4); for (int i = 0; i < 6; i++) k.At(V(i % 3 * .085f - .085f, .045f + i / 4 * .06f, i / 3 * .085f - .04f), V(i * 40, i * 70, 0)).Lump(Vector3.zero, V(.055f, .045f, .05f) * (.85f + (float)g.NextDouble() * .4f), M("p_coal"), 20 + i, .24f, 6, 4); k.Home(); break; }
                case ItemId.Meal: Scan(k, "wooden_bowl_01", Vector3.zero, default, .74f); k.Disc(V(0, .05f, 0), .098f, 12, M("p_soup"), true); k.At(V(.075f, .068f, .02f), V(0, 30, 28)).Loft(new List<Vector3[]> { Slice(-.05f, .5f), Slice(-.03f, .95f), Slice(.03f, 1f), Slice(.05f, .55f) }, M("p_bread"), true); k.Home(); break;
                case ItemId.SupplyCrate: k.At(Vector3.zero, V(0, 90, 0), .52f); k.Scan("wooden_crate_02", M); k.Home(); k.Lump(V(-.12f, .13f, 0), V(.08f, .1f, .08f), M("p_cabbage"), 3, .04f, 9, 6); k.Lump(V(.02f, .15f, .02f), V(.055f, .08f, .05f), M("p_potato"), 5, .08f, 7, 5); k.At(V(.16f, .06f, 0)); k.Scan("can_rusted", M); k.Home(); break;
                case ItemId.CoalSack: Sack(k, Sn("p_burlap", .5f), Vector3.zero, .21f, .5f, 11); for (int i = 0; i < 4; i++) k.Lump(V(i % 2 * .08f - .04f, .47f, i / 2 * .08f - .04f), V(.05f, .045f, .05f), M("p_coal"), 13 + i, .22f, 6, 4); break;
                case ItemId.AmmoBox: foreach (var z in new[] { -.075f, .075f }) Scan(k, "ammo_box", V(0, 0, z), V(0, 90, 0), 1.45f); break;
            }
        }
        static Vector3[] Slice(float x, float s) => Enumerable.Range(0, 8).Select(i => { float a = i * Mathf.PI / 4; return V(x, Mathf.Sin(a) * .032f * s, Mathf.Cos(a) * .05f * s); }).ToArray();

        static void WeaponMesh(Transform root, WeaponId id, bool still = false)
        {
            GameObject Child(string n, Action<MeshKit> b, Vector3 at = default) => Model(n, root, b, at);
            switch (id) // Barrels point along +Z, the grip hand sits at the origin.
            {
                case WeaponId.Ladle: Child("Ladle", k => { k.Pipe(.009f, 6, M("p_steel"), V(0, .012f, -.13f), V(0, .02f, -.1f), V(0, 0, 0), V(0, -.012f, .22f), V(0, -.008f, .33f)); k.Pipe(.012f, 6, M("p_oak"), V(0, .008f, -.05f), V(0, -.002f, .06f)); k.Lathe(V(0, -.055f, .395f), 11, M("p_steel"), default, V(.001f, -.012f), V(.04f, 0), V(.062f, .025f), V(.069f, .055f), V(.064f, .055f), V(.056f, .026f), V(.036f, .005f), V(.001f, -.004f)); }); break;
                case WeaponId.Rifle:
                    Child("Body", k => { k.At(V(0, -.10f, .36f), V(0, 90, 0)); k.Scan("rifle_body", M); if (still) k.Scan("rifle_bolt", M); k.Home(); });
                    if (!still) { var axis = V(0, .053f, .142f); Child("Bolt", k => { k.At(V(0, -.10f, .36f) - axis, V(0, 90, 0)); k.Scan("rifle_bolt", M); k.Home(); }, axis); Child("Clip", k => { for (int i = 0; i < 5; i++) { k.At(V(0, -i * .0145f, .08f), V(0, 90, 0), .95f); k.Scan("round", M); } k.Home(); k.Bevel(V(0, -.03f, .046f), V(.014f, .075f, .006f), .002f, M("p_steel")); }).SetActive(false); }
                    break;
                case WeaponId.Smg:
                    Child("Body", k =>
                    {
                        k.Tube(V(0, .018f, -.09f), .0215f, .0215f, .33f, 10, M("cast"), AlongZ); k.Tube(V(0, .018f, -.115f), .017f, .0215f, .026f, 10, M("cast"), AlongZ); k.Tube(V(0, .018f, .24f), .013f, .0115f, .19f, 8, M("p_blacksteel"), AlongZ); k.Tube(V(0, .018f, .415f), .016f, .016f, .03f, 8, M("cast"), AlongZ);
                        k.Bevel(V(0, -.012f, .02f), V(.033f, .036f, .24f), .006f, M("p_leather")); k.Bevel(V(0, -.02f, .165f), V(.04f, .055f, .062f), .006f, M("cast")); k.At(V(0, -.064f, -.052f), V(16, 0, 0)).Bevel(Vector3.zero, V(.032f, .1f, .042f), .008f, M("p_leather")); k.Home();
                        Ring2(k, M("cast"), V(0, -.045f, .003f), .024f, .003f); foreach (var x in Both) { k.Pipe(.0055f, 5, M("p_steel"), V(x * .02f, -.004f, -.09f), V(x * .023f, -.012f, -.24f), V(x * .02f, -.03f, -.355f)); } k.Pipe(.007f, 5, M("p_steel"), V(-.022f, -.03f, -.355f), V(0, .012f, -.362f), V(.022f, -.03f, -.355f)); k.Pipe(.0065f, 5, M("p_steel"), V(-.022f, -.03f, -.355f), V(0, -.105f, -.345f), V(.022f, -.03f, -.355f));
                        k.Bevel(V(0, .047f, .395f), V(.004f, .022f, .012f), .001f, M("cast")); foreach (var x in Both) k.Box(V(x * .011f, .046f, .395f), V(.003f, .026f, .012f), M("cast")); foreach (var x in Both) k.Box(V(x * .008f, .049f, .1f), V(.006f, .016f, .008f), M("cast")); k.Box(V(0, .041f, .1f), V(.022f, .006f, .02f), M("cast"));
                    });
                    Child("Mag", k => { k.Bevel(Vector3.zero, V(.026f, .23f, .04f), .005f, M("p_steel")); foreach (var x in Both) k.Box(V(x * .0135f, -.01f, 0), V(.002f, .19f, .012f), M("cast")); }, V(0, -.15f, .165f)); if (!still) Child("Bolt", k => k.Tube(Vector3.zero, .006f, .006f, .035f, 6, M("p_steel"), V(0, 0, 90)), V(-.018f, .026f, .1f)); break;
                case WeaponId.Faust: Child("Tube", k => { k.Lathe(V(0, 0, -.42f), 10, M("tank"), AlongZ, V(.019f, 0), V(.024f, 0), V(.024f, .8f), V(.024f, .8f)); k.Lathe(V(0, 0, .38f), 11, M("p_armor"), AlongZ, V(.024f, 0), V(.03f, .02f), V(.045f, .07f), V(.074f, .12f), V(.076f, .17f), V(.066f, .24f), V(.04f, .3f), V(.001f, .325f)); k.Bevel(V(0, .034f, .12f), V(.016f, .03f, .09f), .004f, M("p_steel")); k.Box(V(0, .075f, .14f), V(.022f, .055f, .003f), M("p_steel")); }); break;
            }
        }
        /// <summary>A small loop in the side plane, for trigger guards.</summary>
        static void Ring2(MeshKit k, Material m, Vector3 c, float r, float tube) => k.Pipe(tube, 4, m, Enumerable.Range(0, 11).Select(i => c + V(0, Mathf.Sin(i * .628f) * r, Mathf.Cos(i * .628f) * r)).ToArray());

        static void BuildItems()
        {
            ga.itemModels = new GameObject[Items.Count];
            for (int i = 1; i < Items.Count; i++) { int id = i; ga.itemModels[i] = SavePrefab(Model("Item_" + (ItemId)i, null, k => ItemMesh(k, (ItemId)id)), "Items/Item_" + (ItemId)i); }
            ga.weaponModels = Enumerable.Range(0, 4).Select(i => { var g = Obj("Weapon_" + (WeaponId)i); WeaponMesh(g.transform, (WeaponId)i); return SavePrefab(g, "Items/Weapon_" + (WeaponId)i); }).ToArray();
            var w = Obj("WorldItem"); w.AddComponent<NetworkObject>(); w.AddComponent<WorldItem>(); Col(w, V(0, .16f, 0), V(.36f, .36f, .36f), true); ga.worldItemPrefab = SavePrefab(w, "WorldItem");
            ga.handModels = Enum.GetNames(typeof(HandShape)).Select(n => SavePrefab(Model("Hand_" + n, null, k => k.Scan("fp_" + n.ToLower(), M)), "Items/Hand_" + n)).ToArray();
            ga.shellModel = SavePrefab(Model("Shell", null, k => k.Lathe(V(0, -.027f, 0), 7, M("p_brass"), default, V(.001f, 0), V(.0065f, 0), V(.0065f, .042f), V(.0048f, .054f), V(.0036f, .054f), V(.0036f, .03f))), "Items/Shell");
            ga.doughModel = SavePrefab(Model("Dough", null, k => k.Lump(Vector3.zero, V(.115f, .085f, .115f), M("p_dough"), 6, .05f, 14, 6, true)), "Items/Dough");
            // Four slices along x that together make the whole piece, each with its cut faces.
            (string skin, string cut, float len, float r, float power)[] f = { ("p_potato", "p_potato_cut", .15f, .046f, 2f), ("p_cabbage", "p_cabbage_cut", .2f, .098f, 2f), ("p_beet", "p_beet_cut", .15f, .066f, 2f), ("p_meat", "p_meat", .13f, .055f, 8f) };
            ga.sliceModels = f.Select((q, n) =>
            {
                var g = Obj("Slices " + (ItemId)(n + 1)); float RadiusAt(float x) => q.r * Mathf.Pow(Mathf.Max(0, 1 - Mathf.Pow(Mathf.Abs(x) / (q.len * .5f), q.power)), .5f);
                for (int c = 0; c < 4; c++)
                {
                    float w0 = (c - 2) * .25f * q.len; Model("Slice" + c, g.transform, k =>
                    {
                        var rows = new List<Vector3[]>(); for (int s = 0; s <= 4; s++) { float x = w0 + s / 4f * .25f * q.len, r = Mathf.Max(.002f, RadiusAt(x)); rows.Add(Enumerable.Range(0, 12).Select(i => { float a = i * Mathf.PI / 6, y = Mathf.Sin(a) * r; return V(x - w0 - .125f * q.len, Mathf.Max(-q.r * .8f, y) + q.r * .8f, Mathf.Cos(a) * r * 1.05f); }).ToArray()); } k.Loft(rows, M(q.skin), true);
                        foreach (var e in new[] { rows[0], rows[^1] }) { var mid = e.Aggregate(Vector3.zero, (a, b) => a + b) / 12; k.Loft(new List<Vector3[]> { e, e.Select(_ => mid).ToArray() }, M(q.cut), true); }
                    });
                }
                return SavePrefab(g, "Items/" + g.name);
            }).ToArray();
        }

        // ---- People --------------------------------------------------------------------------------------------

        static HumanoidRig Human(GameObject root, string model)
        {
            var src = ModelBytes.Load(model); var body = Obj("Body", root.transform).transform; var rig = root.AddComponent<HumanoidRig>(); rig.body = body; rig.bones = new Transform[src.bones.Length];
            for (int i = 0; i < src.bones.Length; i++) { var b = src.bones[i]; var parent = b.parent < 0 ? body : rig.bones[b.parent]; rig.bones[i] = Obj(b.name, parent, b.pos - (b.parent < 0 ? Vector3.zero : src.bones[b.parent].pos)).transform; }
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt16 }; mesh.SetVertices(src.parts.SelectMany(p => p.v).ToList()); mesh.SetNormals(src.parts.SelectMany(p => p.n).ToList()); mesh.SetUVs(0, src.parts.SelectMany(p => p.uv).ToList()); mesh.SetColors(src.parts.SelectMany(p => p.c).ToList()); mesh.boneWeights = src.parts.SelectMany(p => p.w).ToArray(); mesh.subMeshCount = src.parts.Length;
            int o = 0; for (int i = 0; i < src.parts.Length; i++) { mesh.SetTriangles(src.parts[i].t.Select(t => t + o).ToArray(), i); o += src.parts[i].v.Length; }
            mesh.bindposes = src.bones.Select(b => Matrix4x4.Translate(-b.pos)).ToArray(); mesh.RecalculateBounds(); var g = Obj("Skin", body); var r = g.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh = SaveMesh(mesh, "Person_" + model); r.bones = rig.bones; r.rootBone = rig.bones[0]; r.sharedMaterials = src.parts.Select(p => M(p.mat)).ToArray(); r.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.6f); r.updateWhenOffscreen = false; Plain(r); rig.skin = r; return rig;
        }

        static void BuildCharacters()
        {
            var p = Obj("Player"); p.AddComponent<NetworkObject>(); p.AddComponent<PlayerCharacter>(); var cc = p.AddComponent<CharacterController>(); cc.height = 1.75f; cc.center = V(0, .9f, 0); cc.radius = .27f; cc.stepOffset = .35f; cc.skinWidth = .03f; p.AddComponent<PlayerController>();
            p.AddComponent<PlayerVisual>().root = Obj("Visual", p.transform); p.AddComponent<ReviveTarget>(); var cap = Obj("Reach", p.transform, V(0, .8f, 0)); var c = cap.AddComponent<CapsuleCollider>(); c.isTrigger = true; c.height = 1.7f; c.radius = .45f;
            ga.playerPrefab = SavePrefab(p, "Player");
            GameObject Person(string name, string model) { var g = Obj(name); Human(g, model); return SavePrefab(g, "People/" + name); }
            ga.playerModels = Enumerable.Range(0, 4).Select(i => Person("Crew" + i, "h_player" + i)).ToArray(); ga.villagers = Enumerable.Range(0, 8).Select(i => Person("Villager" + i, "h_villager" + i)).ToArray();
        }

        // ---- Enemies -------------------------------------------------------------------------------------------

        static NetworkTransform Synced(GameObject g) { g.AddComponent<NetworkObject>(); var t = g.AddComponent<NetworkTransform>(); t.SyncScaleX = t.SyncScaleY = t.SyncScaleZ = false; t.Interpolate = true; return t; }

        static void BuildEnemies()
        {
            var a = Obj("DiveBomber"); Synced(a); var db = a.AddComponent<DiveBomber>();
            Model("Hull", a.transform, k =>
            {
                Material skin = M("plane_skin"), dark = M("plane_dark"); Hull(k, skin, 12, (3f, -.02f, .32f, .34f), (2.85f, -.04f, .52f, .56f), (2.2f, -.06f, .6f, .68f), (1f, -.02f, .6f, .66f), (-.4f, .02f, .56f, .62f), (-2f, .06f, .46f, .52f), (-3.8f, .1f, .32f, .38f), (-5.4f, .14f, .16f, .24f), (-6.1f, .16f, .03f, .1f)); k.Tube(V(0, -.02f, 3f), .33f, .03f, .42f, 10, dark, AlongZ); Hull(k, dark, 8, (2.3f, -.75f, .3f, .1f), (2.2f, -.8f, .36f, .22f), (1.2f, -.72f, .34f, .2f), (.9f, -.6f, .2f, .05f));
                foreach (var s in Both)
                {
                    // Cranked wings: down to the wheels, then up again.
                    Wing(k, skin, false, (s * .4f, -.32f, 1.25f, 2.1f, .15f), (s * 2.3f, -.82f, 1.15f, 1.95f, .14f), (s * 2.7f, -.8f, 1.12f, 1.9f, .13f), (s * 5.2f, -.12f, .85f, 1.35f, .08f), (s * 6f, .06f, .62f, .8f, .04f)); Wing(k, skin, false, (s * .1f, .3f, -4.7f, 1.05f, .05f), (s * 1.7f, .3f, -4.8f, .8f, .03f));
                    Hull(k, dark, 8, (1.35f, -1.3f, .08f, .12f), (1.1f, -1.35f, .17f, .42f), (.5f, -1.4f, .18f, .46f), (-.1f, -1.3f, .05f, .16f)); k.Tube(V(s * 2.5f, 0, 0), .01f, .01f, .01f, 3, dark); k.Pipe(.03f, 4, dark, V(s * 1f, .28f, -5f), V(s * .15f, -.1f, -4.8f)); k.Tube(V(s * 3.1f, -.68f, 1.0f), .03f, .025f, .5f, 6, dark, AlongZ);
                }
                Wing(k, skin, true, (.3f, 0, -4.5f, 1.25f, .05f), (1.35f, 0, -5f, .85f, .035f), (1.55f, 0, -5.2f, .5f, .02f)); Hull(k, M("glint"), 8, (1.1f, .5f, .1f, .06f), (.7f, .72f, .33f, .3f), (-.4f, .8f, .36f, .33f), (-1.5f, .72f, .3f, .28f), (-1.9f, .56f, .06f, .05f)); foreach (var z in new[] { .7f, .15f, -.4f, -.95f, -1.5f }) k.Pipe(.018f, 4, dark, Enumerable.Range(0, 7).Select(i => { float t = i * Mathf.PI / 6; return V(Mathf.Cos(t) * .37f, .76f + Mathf.Sin(t) * .33f, z); }).ToArray());
                Hull(k, dark, 8, (1.4f, -.9f, .02f, .02f), (1.1f, -.95f, .2f, .2f), (-.1f, -.95f, .2f, .2f), (-.7f, -.92f, .03f, .03f));
            });
            // The spats hang under the cranks of the wings.
            foreach (var s in Both) Model("Wheel" + s, a.transform, k => { Hull(k, M("plane_dark"), 9, (1.35f, -.05f, .08f, .12f), (1.1f, -.1f, .18f, .44f), (.5f, -.15f, .19f, .5f), (-.15f, -.05f, .06f, .16f)); k.Tube(V(-.07f, -.5f, .72f), .3f, .3f, .14f, 10, M("p_leather"), AlongX); }, V(s * 2.5f, -1.3f, 0));
            var pr = Model("Propeller", a.transform, k => { for (int i = 0; i < 3; i++) k.At(default, V(0, 0, i * 120)).Loft(new List<Vector3[]> { new[] { V(-.04f, .1f, .03f), V(.04f, .1f, -.03f) }, new[] { V(-.1f, .6f, .05f), V(.1f, .6f, -.05f) }, new[] { V(-.08f, 1.2f, .02f), V(.08f, 1.2f, -.02f) }, new[] { V(-.02f, 1.5f, 0), V(.02f, 1.5f, 0) } }, M("plane_dark")); k.Home(); }, V(0, -.02f, 3.2f)); db.propeller = pr.transform; db.engine = Loop3D(a, Loop.Plane, 1f, 330f);
            db.smoke = Particles("Trail", a.transform, V(0, .2f, 1.5f), M("fx_alpha"), 60, 2.6f, 2.8f, V(-1, 0, -1), V(1, 2, 1), new Color(.09f, .08f, .08f, .9f), 2f, .3f, true, false, 300); db.guns = new Transform[0];
            // Generous hit boxes: this is a fast target seen in 300 lines.
            Col(a, V(0, .1f, -1.5f), V(2.2f, 2.2f, 9.5f)); Col(a, V(0, -.2f, .3f), V(12.2f, 1.6f, 2.5f)); a.transform.localScale = Vector3.one * 1.45f; var pa = SavePrefab(a, "Enemies/DiveBomber");

            var t = Obj("HunterTank"); Synced(t); var ht = t.AddComponent<HunterTank>();
            Model("Hull", t.transform, k =>
            {
                Material ar = M("tank"), dark = M("cast"); Slab(k, ar, -1.02f, 1.02f, V(-2.75f, .75f), V(-2.95f, 1.25f), V(-2.8f, 1.72f), V(1.55f, 1.72f), V(2.95f, 1f), V(2.55f, .52f), V(-2.3f, .45f)); Slab(k, ar, -1.62f, 1.62f, V(-2.8f, 1.22f), V(-2.7f, 1.7f), V(1.5f, 1.7f), V(1.95f, 1.45f), V(1.95f, 1.22f));
                foreach (var s in Both)
                {
                    float x = s * 1.34f; Track(k, dark, x, .56f); for (int i = 0; i < 6; i++) { float z = -2.05f + i * .82f; k.Lathe(V(x - .2f, .46f, z), 12, ar, AlongX, V(.05f, .4f), V(.16f, .4f), V(.2f, .34f), V(.36f, .36f), V(.4f, .4f), V(.4f, 0f), V(.05f, 0f)); } k.Tube(V(x - .2f, .62f, 2.62f), .33f, .33f, .4f, 12, dark, AlongX); k.Tube(V(x - .2f, .62f, -2.75f), .3f, .3f, .4f, 12, dark, AlongX);
                    Slab(k, ar, x - .3f, x + .3f, V(2.75f, 1.3f), V(3.05f, 1.06f), V(3.03f, 1.02f), V(2.7f, 1.24f), V(1.9f, 1.26f), V(1.9f, 1.32f)); k.Bevel(V(s * 1.45f, 1.84f, -1f), V(.3f, .26f, 1.1f), .04f, ar); k.Pipe(.035f, 5, dark, V(s * 1.2f, 1.76f, 1.3f), V(s * 1.2f, 1.76f, -.2f)); k.Tube(V(s * .62f, 1.15f, -2.9f), .1f, .1f, .5f, 8, M("p_rust"), V(-60, 0, 0)); k.Lump(V(s * .9f, 1.62f, 1.75f), V(.09f, .09f, .09f), M("glint"), 1, 0, 7, 5);
                }
                Sack(k, Sn("p_burlap"), V(-.7f, 1.7f, -2.2f), .3f, .5f, 3); Sack(k, Sn("p_burlap"), V(.75f, 1.7f, -2.3f), .28f, .45f, 8); k.At(V(0, 1.86f, -2.3f), V(0, 90, 90)).Tube(Vector3.zero, .14f, .14f, .9f, 9, Sn("p_tarp")); k.Home(); k.Bevel(V(-.45f, 1.42f, 2.15f), V(.4f, .16f, .1f), .03f, dark); k.Tube(V(.5f, 1.42f, 2.05f), .1f, .08f, .22f, 9, dark, AlongZ); k.Tube(V(.5f, 1.42f, 2.2f), .025f, .025f, .35f, 6, dark, AlongZ);
            });
            var tu = Obj("Turret", t.transform, V(0, 1.72f, .2f)); Model("TurretMesh", tu.transform, k => { Material ar = M("tank"), dark = M("cast"); Plan(k, ar, 0, .74f, .8f, V(-.75f, 1.15f), V(.75f, 1.15f), V(1.12f, .3f), V(1.02f, -1f), V(.6f, -1.55f), V(-.6f, -1.55f), V(-1.02f, -1f), V(-1.12f, .3f)); k.Tube(V(-.55f, .38f, 1f), .3f, .3f, 1.1f, 10, ar, AlongX); k.Lathe(V(-.42f, .72f, -.45f), 12, ar, default, V(.34f, 0), V(.33f, .26f), V(.26f, .32f), V(.001f, .33f)); k.Lathe(V(0, .38f, 1.2f), 10, dark, AlongZ, V(.2f, 0), V(.16f, .4f), V(.105f, .5f), V(.095f, 1.6f), V(.082f, 3.1f), V(.082f, 3.35f), V(.13f, 3.37f), V(.14f, 3.5f), V(.1f, 3.52f), V(.13f, 3.6f), V(.13f, 3.78f), V(.06f, 3.8f), V(.055f, 3.2f)); k.Bevel(V(0, .32f, -1.5f), V(1.3f, .42f, .4f), .05f, ar); });
            ht.turret = tu.transform; ht.muzzle = Obj("Muzzle", tu.transform, V(0, .4f, 5.1f)).transform; ht.glint = Model("Glint", tu.transform, k => k.Box(Vector3.zero, V(.3f, .3f, .1f), M("glint")), V(.5f, .5f, 1.12f)).GetComponent<Renderer>(); Loop3D(t, Loop.Tank, 1f, 120f);
            ht.smoke = Particles("Smoke", t.transform, V(0, 2.4f, 0), M("fx_alpha"), 26, 3f, 3f, V(-1, 2, -4), V(1, 5, -1), new Color(.09f, .08f, .08f, .9f), 2f, .6f, true, false); ht.snow = Particles("Spray", t.transform, V(0, .3f, -2.8f), M("fx_alpha"), 34, 1.1f, 1.3f, V(-1.5f, .5f, -9), V(1.5f, 2.4f, -5), new Color(.95f, .97f, 1f, .6f), 1.8f, .9f);
            Col(t, V(0, 1.05f, 0), V(3.4f, 2f, 6.2f)); Col(tu, V(0, .4f, -.1f), V(2.2f, .9f, 2.8f)); var pt = SavePrefab(t, "Enemies/HunterTank");

            var r = Obj("Raider"); Synced(r); var rd = r.AddComponent<Raider>(); rd.kinds = new HumanoidRig[2]; for (int i = 0; i < 2; i++) { var rv = Obj("Visual" + i, r.transform); rd.kinds[i] = Human(rv, "h_raider" + i); }
            rd.rifle = Obj("Rifle", r.transform); WeaponMesh(rd.rifle.transform, WeaponId.Rifle, true); rd.club = Model("Club", r.transform, k => { k.Pipe(.02f, 6, M("p_oak"), V(0, 0, -.12f), V(.005f, .01f, .2f), V(0, 0, .55f)); for (int i = 0; i < 5; i++) k.At(V(0, 0, .42f + i % 3 * .05f), V(i * 72, 90, 0)).Tube(Vector3.zero, .004f, .002f, .05f, 4, M("p_rust")); k.Home(); k.Tube(V(0, 0, .38f), .027f, .027f, .05f, 7, M("p_rust"), AlongZ); });
            var cp = r.AddComponent<CapsuleCollider>(); cp.height = 1.8f; cp.center = V(0, .9f, 0); cp.radius = .34f; var pra = SavePrefab(r, "Enemies/Raider");
            ga.enemyPrefabs = new[] { pa, pt, pra };
        }

        /// <summary>One run of track: a flat loop with cleats.</summary>
        static void Track(MeshKit k, Material m, float x, float w)
        {
            var loop = new[] { V(-2.5f, .02f), V(2.1f, .02f), V(2.75f, .3f), V(2.98f, .65f), V(2.7f, .96f), V(1.2f, .92f), V(-.8f, .9f), V(-2.7f, .94f), V(-3.06f, .65f), V(-2.95f, .35f) }; var c = V(0f, .5f);
            Vector3[] Row(float px, float s) => loop.Select(p => { var q = c + (p - c) * s; return V(px, p.y < .1f && s < 1 ? .08f : q.y, q.x); }).ToArray(); k.Loft(new List<Vector3[]> { Row(x - w / 2, .9f), Row(x - w / 2, 1), Row(x + w / 2, 1), Row(x + w / 2, .9f), Row(x - w / 2, .9f) }, m, true);
            for (int i = 0; i < loop.Length; i++) { var a = loop[i]; var b = loop[(i + 1) % loop.Length]; float L = (b - a).magnitude; int n = Mathf.Max(1, Mathf.RoundToInt(L / .24f)); for (int j = 0; j < n; j++) { var p = Vector2.Lerp(a, b, (j + .5f) / n); k.At(V(x, p.y, p.x), V(-Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg, 0, 0)).Box(Vector3.zero, V(w * 1.02f, .05f, .07f), m); } } k.Home();
        }
    }
}
