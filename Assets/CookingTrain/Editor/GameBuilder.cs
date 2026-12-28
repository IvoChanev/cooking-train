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
    /// Generates every asset, prefab and the game scene from code. Menu: Cooking Train > Rebuild.
    /// Existing textures and sounds are kept, so hand-made replacements survive a rebuild.
    /// </summary>
    public static partial class GameBuilder
    {
        public const string Root = "Assets/CookingTrain/"; const string Prefabs = Root + "Prefabs/", Meshes = Root + "Art/Meshes/", Mats = Root + "Art/Materials/";
        /// <summary>When true, textures and sounds are regenerated even if the files exist.</summary>
        public static bool Force;
        static readonly Dictionary<string, Material> mats = new(); static GameAssets ga;

        [MenuItem("Cooking Train/Rebuild Prefabs and Scene")] public static void Rebuild() { Force = false; Build(); }
        [MenuItem("Cooking Train/Rebuild Everything (overwrites textures and sounds)")] public static void RebuildAll() { if (Application.isBatchMode || EditorUtility.DisplayDialog("Rebuild everything", "This regenerates all textures and sounds, replacing any you changed by hand.", "Rebuild", "Cancel")) { Force = true; Build(); Force = false; } }

        public static void Build()
        {
            foreach (var d in new[] { Prefabs, Meshes, Mats }) Directory.CreateDirectory(d);
            usedMeshes.Clear(); TexGen.All(); AudioGen.All(); AssetDatabase.Refresh();
            mats.Clear(); MeshKit.Tiling.Clear(); Materials();
            string path = Root + "Resources/GameAssets.asset"; ga = AssetDatabase.LoadAssetAtPath<GameAssets>(path); if (ga == null) { ga = ScriptableObject.CreateInstance<GameAssets>(); AssetDatabase.CreateAsset(ga, path); }
            ga.displayFont = AssetDatabase.LoadAssetAtPath<Font>(Root + "Art/Fonts/SpecialElite-Regular.ttf"); ga.bodyFont = AssetDatabase.LoadAssetAtPath<Font>(Root + "Art/Fonts/VT323-Regular.ttf");
            ga.sfx = Enum.GetNames(typeof(Sfx)).Select(n => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioGen.Dir + n + ".wav")).ToArray(); ga.loops = Enum.GetNames(typeof(Loop)).Select(n => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioGen.Dir + "Loop_" + n + ".wav")).ToArray();
            for (int i = 0; i < ga.sfx.Length; i++) if (ga.sfx[i] == null) throw new Exception("Missing sound " + (Sfx)i); if (ga.loops.Any(l => l == null)) throw new Exception("Missing loop");
            ga.skylines = new[] { "sky_nuremberg_spires", "sky_nuremberg_roofs", "sky_nuremberg_street" }.Select(Tex).ToArray(); ga.paper = Tex("ui_paper");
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
        static Material Lit(string name, string tex, float tiling, Color? tint = null, float snow = 0, Color? emission = null, float cutoff = 0, bool twoSided = false)
        {
            var m = Mat(name, "PSX Lit", x => { x.SetTexture("_MainTex", Tex(tex)); x.SetColor("_Color", tint ?? Color.white); x.SetFloat("_Snow", snow); x.SetColor("_Emission", emission ?? Color.black); x.SetFloat("_Cutoff", cutoff); x.SetFloat("_Cull", twoSided ? 0 : 2); });
            MeshKit.Tiling[m] = tiling; return m;
        }
        static Material M(string n) => mats.TryGetValue(n, out var m) ? m : throw new Exception("No material " + n);

        static void Materials()
        {
            Lit("floor", "floor", .5f); Lit("wall_wood", "wall_wood", .5f); Lit("crate", "crate", .9f); Lit("crate_out", "crate", .9f, null, .9f); Lit("paint_green", "paint_green", .5f, null, .85f); Lit("paint_cream", "paint_cream", .5f); Lit("iron", "iron", .5f, null, .7f); Lit("iron_in", "iron", .5f, new Color(1.5f, 1.45f, 1.4f)); Lit("armor", "armor", .5f, null, .5f);
            Lit("steel", "steel", 1f); Lit("grate", "steel", 1f, new Color(.4f, .4f, .42f), .38f); Lit("armor_sky", "armor", .5f, new Color(.6f, .6f, .6f)).SetFloat("_FogScale", .4f); Lit("steel_sky", "steel", 1f, new Color(.3f, .3f, .32f)).SetFloat("_FogScale", .4f); Lit("steel_dark", "steel", 1f, new Color(.45f, .46f, .48f)); Lit("rust", "rust", 1f, null, .7f); Lit("brass", "brass", 2f); Lit("copper", "copper", 2f);
            Lit("snow", "snow", .25f); Lit("ground", "ground", .08f); Lit("gravel", "gravel", .5f, new Color(.8f, .8f, .82f)); Lit("rail", "steel", 1f, new Color(.55f, .5f, .48f)); Lit("sleeper", "bark", .6f, new Color(1.2f, 1.1f, 1f), .35f);
            Lit("brick", "brick", .4f, null, .9f, null, 0, true); Lit("plaster", "plaster", .4f, null, .9f, null, 0, true); Lit("window_ruin", "window_ruin", 1f); Lit("concrete", "concrete", .4f, null, .75f); Lit("bark", "bark", .7f, null, .8f); Lit("coal", "coal", 2.4f);
            Lit("cloth", "cloth", 2f); Lit("coat", "coat", 1.6f); Lit("coat_grey", "coat_grey", 1.6f); Lit("coat_brown", "coat_brown", 1.6f); Lit("rag", "rag", 1.6f); Lit("burlap", "burlap", 1.6f); Lit("burlap_out", "burlap", 1.2f, null, .8f); Lit("blanket", "blanket", 1.2f); Lit("leather", "leather", 2f); Lit("skin", "skin", 2f); Lit("face", "face", 1f); Lit("lino", "lino", .9f); Lit("scarf", "cloth", 2f); Lit("tarp", "coat", .6f, new Color(.8f, .85f, .8f), .8f);
            foreach (var f in new[] { "potato", "potato_cut", "cabbage", "beet", "meat", "flour", "bread", "soup", "slop", "water", "tin" }) Lit(f, f, 2.5f);
            Lit("ember", "ember", 1.2f, Color.black, 0, new Color(1, 1, 1)); Lit("dial", "dial", 1f, null, 0, null, .5f); Lit("lamp", "lampglass", 1f, Color.black, 0, new Color(1.3f, 1.1f, .8f)); Lit("needle", "steel", 1f, new Color(.1f, .08f, .06f)); Lit("red", "cloth", 2f, new Color(.7f, .12f, .08f)); Lit("glint", "lampglass", 1f, Color.black, 0, new Color(.1f, .05f, .03f)); Lit("lit_window", "lampglass", 1f, Color.black, 0, new Color(.9f, .55f, .25f));
            Lit("poster_coal", "poster_coal", 1f); Lit("poster_bowl", "poster_bowl", 1f); Lit("roundel", "roundel", 1f, null, 0, null, .5f); Lit("hole", "hole", 1f, null, 0, null, .5f, true);
            Mat("glass", "PSX Glass", x => { x.SetTexture("_MainTex", Tex("glass")); x.SetColor("_Color", Color.white); });
            ga = null; var pa = Mat("fx_alpha", "PSX Particle", x => { x.SetTexture("_MainTex", Tex("fx_puff")); x.SetFloat("_Dst", 10); x.SetFloat("_Lit", 1); }); var pd = Mat("fx_add", "PSX Particle", x => { x.SetTexture("_MainTex", Tex("fx_puff")); x.SetFloat("_Dst", 1); x.SetFloat("_Lit", 0); x.SetFloat("_Boost", 1.6f); });
            Mat("fx_flake", "PSX Particle", x => { x.SetTexture("_MainTex", Tex("fx_spark")); x.SetFloat("_Dst", 10); x.SetFloat("_Lit", 1); x.SetFloat("_OutdoorOnly", 1); x.SetFloat("_Boost", 1.3f); }); Mat("fx_smoke_out", "PSX Particle", x => { x.SetTexture("_MainTex", Tex("fx_puff")); x.SetFloat("_Dst", 10); x.SetFloat("_Lit", 1); x.SetFloat("_OutdoorOnly", 1); });
            Mat("sky", "PSX Sky", _ => { }); Mat("backdrop", "PSX Backdrop", x => x.SetTexture("_MainTex", Tex("sky_nuremberg_spires"))); Mat("retro_ui", "Retro Screen", _ => { });
        }

        // ---- Helpers -------------------------------------------------------------------------------------------

        static GameObject Obj(string name, Transform parent = null, Vector3 pos = default, Vector3 euler = default) { var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(euler); return g; }
        static readonly HashSet<string> usedMeshes = new();
        /// <summary>Saves a mesh as an asset and puts it on a new object.</summary>
        static GameObject Model(string name, Transform parent, Action<MeshKit> build, Vector3 pos = default, Vector3 euler = default, float cell = 1f)
        {
            var g = Obj(name, parent, pos, euler); var k = new MeshKit { Cell = cell }; build(k); var mesh = k.Build(name, out var ms);
            string id = (parent != null ? parent.root.name + "_" : "") + name; id = string.Concat(id.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_')); string u = id; for (int i = 2; !usedMeshes.Add(u); i++) u = id + i;
            string p = Meshes + u + ".asset"; mesh.name = u; var old = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if (old != null) { EditorUtility.CopySerialized(mesh, old); mesh = old; } else AssetDatabase.CreateAsset(mesh, p);
            g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = ms; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; return g;
        }
        static BoxCollider Col(GameObject g, Vector3 c, Vector3 s, bool trigger = false) { var b = g.AddComponent<BoxCollider>(); b.center = c; b.size = s; b.isTrigger = trigger; return b; }
        static GameObject SavePrefab(GameObject g, string name) { string dir = Path.GetDirectoryName(Prefabs + name); if (!AssetDatabase.IsValidFolder(dir.Replace((char)92, (char)47))) { Directory.CreateDirectory(dir); AssetDatabase.Refresh(); } var p = PrefabUtility.SaveAsPrefabAsset(g, Prefabs + name + ".prefab"); UnityEngine.Object.DestroyImmediate(g); return p; }
        static PsxLight Lamp(Transform parent, Vector3 pos, Color c, float intensity, float range, int car, float flicker = .08f) { var l = Obj("Light", parent, pos).AddComponent<PsxLight>(); l.color = c; l.intensity = intensity; l.range = range; l.car = car; l.flicker = flicker; return l; }

        static ParticleSystem Particles(string name, Transform parent, Vector3 pos, Material mat, float rate, float life, float size, Vector3 velMin, Vector3 velMax, Color c, float grow = 1.6f, float radius = .1f, bool world = true, bool play = true, int max = 200)
        {
            var g = Obj(name, parent, pos); var ps = g.AddComponent<ParticleSystem>(); var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(life * .7f, life); m.startSize = new ParticleSystem.MinMaxCurve(size * .6f, size); m.startSpeed = 0; m.startColor = c; m.maxParticles = max; m.playOnAwake = play; m.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local; m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            var e = ps.emission; e.rateOverTime = rate; var s = ps.shape; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = radius; var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(velMin.x, velMax.x); v.y = new ParticleSystem.MinMaxCurve(velMin.y, velMax.y); v.z = new ParticleSystem.MinMaxCurve(velMin.z, velMax.z);
            var z = ps.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, .5f, 1, grow)); var col = ps.colorOverLifetime; col.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(0, 1) }); col.color = gr;
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return ps;
        }
        static AudioSource Loop3D(GameObject g, Loop l, float vol, float range) { var a = g.AddComponent<AudioSource>(); a.clip = ga.loops[(int)l]; a.loop = true; a.playOnAwake = true; a.spatialBlend = 1; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 4; a.maxDistance = range; a.volume = vol; a.dopplerLevel = 0; return a; }

        // ---- Items ---------------------------------------------------------------------------------------------

        static void ItemMesh(MeshKit k, ItemId id)
        {
            void Veg(string mat, float r, float sq) => k.Lump(new Vector3(0, r * sq, 0), new Vector3(r, r * sq, r), M(mat), (int)id * 7, .09f, 8, 5);
            void Bits(string mat, int seed) { var g = new System.Random(seed); k.Box(new Vector3(0, .012f, 0), new Vector3(.24f, .024f, .17f), M("crate")); for (int i = 0; i < 9; i++) k.At(new Vector3((float)g.NextDouble() * .17f - .085f, .045f + i % 3 * .016f, (float)g.NextDouble() * .1f - .05f), new Vector3(0, i * 47, 0)).Box(Vector3.zero, new Vector3(.055f, .036f, .042f), M(mat)); k.Home(); }
            switch (id)
            {
                case ItemId.Potato: Veg("potato", .075f, .75f); break;
                case ItemId.Cabbage: Veg("cabbage", .12f, .9f); break;
                case ItemId.Beet: Veg("beet", .08f, .95f); k.Tube(new Vector3(0, .14f, 0), .012f, .006f, .08f, 4, M("cabbage")); break;
                case ItemId.Meat: k.Tube(Vector3.zero, .062f, .062f, .11f, 10, M("tin")); break;
                case ItemId.Flour: k.Lump(new Vector3(0, .1f, 0), new Vector3(.095f, .12f, .075f), M("burlap"), 5, .06f, 8, 4); k.Tube(new Vector3(0, .19f, 0), .03f, .05f, .05f, 6, M("flour")); break;
                case ItemId.PotatoCut: Bits("potato_cut", 1); break; case ItemId.CabbageCut: Bits("cabbage", 2); break; case ItemId.BeetCut: Bits("beet", 3); break; case ItemId.MeatCut: Bits("meat", 4); break;
                case ItemId.Dough: k.Lump(Vector3.zero, new Vector3(.12f, .09f, .12f), M("flour"), 6, .05f, 9, 4, true); break;
                case ItemId.SnowBucket: case ItemId.Slop: k.Tube(Vector3.zero, .1f, .135f, .24f, 10, M("steel"), default, false); k.Tube(Vector3.zero, .1f, .1f, .01f, 10, M("steel")); k.Lump(new Vector3(0, .2f, 0), new Vector3(.125f, id == ItemId.Slop ? .03f : .09f, .125f), M(id == ItemId.Slop ? "slop" : "snow"), 8, .1f, 9, 3, true); break;
                case ItemId.Coal: for (int i = 0; i < 4; i++) k.Lump(new Vector3(i % 2 * .1f - .05f, .05f + i / 3 * .07f, i / 2 * .09f - .04f), Vector3.one * .068f, M("coal"), 20 + i, .3f, 5, 3); break;
                case ItemId.Meal: k.Tube(Vector3.zero, .055f, .115f, .07f, 10, M("steel"), default, false); k.Tube(Vector3.zero, .055f, .055f, .006f, 8, M("steel")); k.Disc(new Vector3(0, .056f, 0), .1f, 10, M("soup"), true); k.At(new Vector3(.07f, .075f, .02f), new Vector3(0, 30, 24)).Box(Vector3.zero, new Vector3(.1f, .03f, .06f), M("bread")); k.Home(); break;
                case ItemId.SupplyCrate: k.Box(new Vector3(0, .19f, 0), new Vector3(.52f, .38f, .38f), M("crate_out")); foreach (var x in new[] { -.24f, .24f }) k.Box(new Vector3(x, .19f, 0), new Vector3(.06f, .4f, .4f), M("sleeper")); k.Lump(new Vector3(0, .38f, 0), new Vector3(.1f, .06f, .09f), M("cabbage"), 3); break;
                case ItemId.CoalSack: k.Lump(new Vector3(0, .24f, 0), new Vector3(.22f, .27f, .19f), M("burlap_out"), 11, .07f, 8, 5); k.Lump(new Vector3(0, .44f, 0), new Vector3(.12f, .08f, .11f), M("coal"), 13, .25f, 6, 3); break;
                case ItemId.AmmoBox: k.Box(new Vector3(0, .13f, 0), new Vector3(.4f, .26f, .2f), M("armor")); k.Box(new Vector3(0, .27f, 0), new Vector3(.42f, .03f, .22f), M("steel_dark")); k.Box(new Vector3(0, .31f, 0), new Vector3(.16f, .05f, .03f), M("steel")); k.Box(new Vector3(0, .13f, -.102f), new Vector3(.2f, .07f, .006f), M("brass")); break;
            }
        }

        static void WeaponMesh(MeshKit k, WeaponId id)
        {
            switch (id) // Barrels point along +Z, the grip hand sits at the origin.
            {
                case WeaponId.Ladle: k.Tube(new Vector3(0, 0, -.05f), .011f, .011f, .4f, 6, M("steel"), new Vector3(90, 0, 0)); k.At(new Vector3(0, -.02f, .4f), new Vector3(180, 0, 0)).Lump(Vector3.zero, new Vector3(.07f, .055f, .07f), M("steel"), 2, 0, 8, 3, true); k.Home(); break;
                case WeaponId.Rifle: k.Box(new Vector3(0, -.015f, .22f), new Vector3(.045f, .055f, .62f), M("crate")); k.At(new Vector3(0, -.055f, -.22f), new Vector3(-9, 0, 0)).Box(Vector3.zero, new Vector3(.045f, .11f, .34f), M("crate")); k.Home(); k.Tube(new Vector3(0, .022f, .1f), .013f, .011f, .78f, 6, M("steel_dark"), new Vector3(90, 0, 0)); k.Box(new Vector3(0, .03f, .02f), new Vector3(.032f, .035f, .2f), M("steel_dark")); k.Tube(new Vector3(.015f, .03f, -.02f), .007f, .007f, .07f, 5, M("steel"), new Vector3(0, 0, -80)); k.Box(new Vector3(0, .05f, .84f), new Vector3(.005f, .025f, .012f), M("steel_dark")); foreach (var x in new[] { -.01f, .01f }) k.Box(new Vector3(x, .056f, .1f), new Vector3(.006f, .02f, .012f), M("steel_dark")); break;
                case WeaponId.Smg: k.Box(new Vector3(0, .01f, .08f), new Vector3(.045f, .06f, .34f), M("steel_dark")); k.Tube(new Vector3(0, .015f, .24f), .012f, .012f, .22f, 6, M("steel"), new Vector3(90, 0, 0)); k.Box(new Vector3(0, -.13f, .17f), new Vector3(.028f, .22f, .045f), M("steel_dark")); k.At(new Vector3(0, -.06f, -.02f), new Vector3(14, 0, 0)).Box(Vector3.zero, new Vector3(.032f, .11f, .045f), M("leather")); k.Home(); k.Box(new Vector3(0, -.01f, -.2f), new Vector3(.014f, .016f, .26f), M("steel")); k.Box(new Vector3(0, -.03f, -.33f), new Vector3(.02f, .1f, .014f), M("steel")); k.Box(new Vector3(0, .052f, .42f), new Vector3(.005f, .025f, .01f), M("steel")); break;
                case WeaponId.Faust: k.Tube(new Vector3(0, 0, -.4f), .025f, .025f, .85f, 8, M("armor"), new Vector3(90, 0, 0)); k.Tube(new Vector3(0, 0, .45f), .03f, .078f, .1f, 8, M("armor"), new Vector3(90, 0, 0)); k.Tube(new Vector3(0, 0, .55f), .078f, .01f, .16f, 8, M("armor"), new Vector3(90, 0, 0)); k.Box(new Vector3(0, .05f, .2f), new Vector3(.01f, .08f, .03f), M("steel")); break;
            }
        }

        static void BuildItems()
        {
            ga.itemModels = new GameObject[Items.Count];
            for (int i = 1; i < Items.Count; i++) { int id = i; ga.itemModels[i] = SavePrefab(Model("Item_" + (ItemId)i, null, k => ItemMesh(k, (ItemId)id)), "Items/Item_" + (ItemId)i); }
            ga.weaponModels = Enumerable.Range(0, 4).Select(i => SavePrefab(Model("Weapon_" + (WeaponId)i, null, k => WeaponMesh(k, (WeaponId)i)), "Items/Weapon_" + (WeaponId)i)).ToArray();
            var w = Obj("WorldItem"); w.AddComponent<NetworkObject>(); w.AddComponent<WorldItem>(); Col(w, new Vector3(0, .16f, 0), new Vector3(.36f, .36f, .36f), true); ga.worldItemPrefab = SavePrefab(w, "WorldItem");
        }

        // ---- People --------------------------------------------------------------------------------------------

        static HumanoidRig Human(GameObject root, string coat, string trousers, string hat, bool scarf, List<Renderer> scarves = null, bool rags = false)
        {
            var body = Obj("Body", root.transform).transform; var rig = root.AddComponent<HumanoidRig>(); rig.body = body;
            Model("Torso", body, k => { k.Box(new Vector3(0, 1.13f, 0), new Vector3(.46f, .54f, .27f), M(coat)); k.Box(new Vector3(0, .76f, 0), new Vector3(.49f, .26f, .31f), M(coat)); k.Box(new Vector3(0, .9f, 0), new Vector3(.48f, .06f, .3f), M("leather")); k.Box(new Vector3(0, .9f, .152f), new Vector3(.07f, .06f, .01f), M("brass")); if (rags) k.At(new Vector3(0, 1.2f, -.03f), new Vector3(6, 0, 4)).Box(Vector3.zero, new Vector3(.52f, .3f, .33f), M("rag")); });
            var head = Obj("Head", body, new Vector3(0, 1.42f, 0)).transform; rig.head = head;
            Model("Skull", head, k =>
            {
                k.Box(new Vector3(0, .13f, 0), new Vector3(.21f, .25f, .22f), M("skin"), "LRDUB"); k.Box(new Vector3(0, .13f, 0), new Vector3(.21f, .25f, .22f), M("face"), "F", true);
                switch (hat)
                {
                    case "helmet": k.Lump(new Vector3(0, .17f, 0), new Vector3(.165f, .14f, .175f), M("armor"), 1, 0, 9, 3, true); k.Tube(new Vector3(0, .155f, 0), .2f, .165f, .03f, 9, M("armor")); break;
                    case "ushanka": k.Box(new Vector3(0, .27f, 0), new Vector3(.27f, .1f, .28f), M("leather")); k.Box(new Vector3(0, .24f, .13f), new Vector3(.25f, .08f, .05f), M("rag")); foreach (var x in new[] { -.125f, .125f }) k.Box(new Vector3(x, .14f, -.01f), new Vector3(.05f, .2f, .16f), M("rag")); break;
                    case "cap": k.Tube(new Vector3(0, .23f, -.01f), .125f, .15f, .06f, 8, M(coat)); k.Box(new Vector3(0, .235f, .14f), new Vector3(.18f, .015f, .08f), M("leather")); break;
                    case "shawl": k.Box(new Vector3(0, .14f, -.03f), new Vector3(.27f, .32f, .25f), M("rag"), "LRUB"); break;
                    case "mask": k.Lump(new Vector3(0, .16f, 0), new Vector3(.165f, .16f, .17f), M("rag"), 1, .05f, 8, 3, true); k.Box(new Vector3(0, .1f, .1f), new Vector3(.225f, .1f, .05f), M("leather")); foreach (var x in new[] { -.05f, .05f }) k.Tube(new Vector3(x, .16f, .105f), .035f, .035f, .03f, 6, M("glint"), new Vector3(90, 0, 0)); break;
                }
            });
            if (scarf) { var s = Model("Scarf", body, k => { k.Tube(new Vector3(0, 1.37f, 0), .15f, .13f, .11f, 8, M("scarf")); k.Box(new Vector3(.08f, 1.2f, .15f), new Vector3(.09f, .3f, .03f), M("scarf")); k.Box(new Vector3(-.285f, 1.2f, 0), new Vector3(.02f, .09f, .14f), M("scarf")); }); scarves?.Add(s.GetComponent<Renderer>()); }
            Transform Limb(string n, Vector3 at, float len, float w, string mat, string end) { var p = Obj(n, body, at).transform; Model(n + "Mesh", p, k => { k.Box(new Vector3(0, -len * .45f, 0), new Vector3(w, len * .9f, w * 1.1f), M(mat)); k.Box(new Vector3(0, -len * .95f, end == "leather" ? .035f : 0), new Vector3(w * .95f, len * .14f, end == "leather" ? w * 1.7f : w), M(end)); }); return p; }
            rig.armL = Limb("ArmL", new Vector3(-.29f, 1.36f, 0), .62f, .13f, coat, "skin"); rig.armR = Limb("ArmR", new Vector3(.29f, 1.36f, 0), .62f, .13f, coat, "skin"); rig.legL = Limb("LegL", new Vector3(-.12f, .74f, 0), .74f, .17f, trousers, "leather"); rig.legR = Limb("LegR", new Vector3(.12f, .74f, 0), .74f, .17f, trousers, "leather");
            rig.hand = Obj("Hand", rig.armR, new Vector3(0, -.6f, .04f)).transform; return rig;
        }

        static void BuildCharacters()
        {
            var p = Obj("Player"); p.AddComponent<NetworkObject>(); p.AddComponent<PlayerCharacter>(); var cc = p.AddComponent<CharacterController>(); cc.height = 1.75f; cc.center = new Vector3(0, .9f, 0); cc.radius = .27f; cc.stepOffset = .35f; cc.skinWidth = .03f; p.AddComponent<PlayerController>();
            var vis = Obj("Visual", p.transform); var scarves = new List<Renderer>(); var rig = Human(vis, "coat", "coat_grey", "ushanka", true, scarves); var pv = p.AddComponent<PlayerVisual>(); pv.rig = rig; pv.root = vis; pv.scarves = scarves.ToArray();
            p.AddComponent<ReviveTarget>(); var cap = Obj("Reach", p.transform, new Vector3(0, .8f, 0)); var c = cap.AddComponent<CapsuleCollider>(); c.isTrigger = true; c.height = 1.7f; c.radius = .45f;
            ga.playerPrefab = SavePrefab(p, "Player");
            (string coat, string leg, string hat)[] v = { ("coat_brown", "coat_grey", "cap"), ("rag", "coat_brown", "shawl"), ("coat_grey", "rag", "ushanka"), ("blanket", "coat_grey", "shawl"), ("burlap", "coat_brown", "cap"), ("coat", "rag", "none") };
            ga.villagers = v.Select((x, i) => { var g = Obj("Villager" + i); Human(g, x.coat, x.leg, x.hat, i % 2 == 0, null, i % 3 == 1); return SavePrefab(g, "People/Villager" + i); }).ToArray();
        }

        // ---- Enemies -------------------------------------------------------------------------------------------

        static NetworkTransform Synced(GameObject g) { g.AddComponent<NetworkObject>(); var t = g.AddComponent<NetworkTransform>(); t.SyncScaleX = t.SyncScaleY = t.SyncScaleZ = false; t.Interpolate = true; return t; }

        static void BuildEnemies()
        {
            var a = Obj("DiveBomber"); Synced(a); var db = a.AddComponent<DiveBomber>();
            Model("Hull", a.transform, k =>
            {
                k.Tube(new Vector3(0, 0, -1f), .62f, .5f, 3.6f, 10, M("armor_sky"), new Vector3(90, 0, 0)); k.Tube(new Vector3(0, .05f, -6f), .16f, .62f, 5f, 10, M("armor_sky"), new Vector3(90, 0, 0)); k.Tube(new Vector3(0, 0, 2.6f), .5f, .16f, .5f, 10, M("steel_sky"), new Vector3(90, 0, 0));
                foreach (var s in new[] { -1f, 1f }) { k.At(new Vector3(s * 1.4f, -.35f, .3f), new Vector3(0, 0, s * -12)).Box(Vector3.zero, new Vector3(2.2f, .16f, 1.7f), M("armor_sky")); k.At(new Vector3(s * 4f, -.15f, .2f), new Vector3(0, 0, s * 9)).Box(Vector3.zero, new Vector3(3.4f, .11f, 1.35f), M("armor_sky")); k.Home(); k.Box(new Vector3(s * 2.4f, -1.1f, .5f), new Vector3(.22f, 1.1f, .6f), M("steel_sky")); k.Tube(new Vector3(s * 2.4f - .09f, -1.65f, .5f), .3f, .3f, .18f, 9, M("leather"), new Vector3(0, 0, -90)); }
                k.Box(new Vector3(0, .15f, -5.6f), new Vector3(3.4f, .08f, .9f), M("armor_sky")); k.Box(new Vector3(0, .8f, -5.7f), new Vector3(.08f, 1.3f, .95f), M("armor_sky")); k.Box(new Vector3(0, .72f, -.2f), new Vector3(.62f, .5f, 2.3f), M("glint")); k.Box(new Vector3(0, .98f, -.2f), new Vector3(.66f, .05f, 2.35f), M("steel_sky"));
            });
            var pr = Model("Propeller", a.transform, k => { k.Box(Vector3.zero, new Vector3(2.7f, .16f, .05f), M("steel_sky")); k.Box(Vector3.zero, new Vector3(.16f, 2.7f, .05f), M("steel_sky")); }, new Vector3(0, 0, 3.15f)); db.propeller = pr.transform; db.engine = Loop3D(a, Loop.Plane, 1f, 330f);
            db.smoke = Particles("Trail", a.transform, new Vector3(0, .2f, 1.5f), M("fx_alpha"), 60, 2.6f, 2.8f, new Vector3(-1, 0, -1), new Vector3(1, 2, 1), new Color(.09f, .08f, .08f, .9f), 2f, .3f, true, false, 300); db.guns = new Transform[0];
            // Generous hit boxes: this is a fast target seen in 300 lines.
            Col(a, new Vector3(0, .1f, -1.5f), new Vector3(2.2f, 2.2f, 9.5f)); Col(a, new Vector3(0, -.2f, .3f), new Vector3(11.5f, 1.3f, 2.3f)); a.transform.localScale = Vector3.one * 1.45f; var pa = SavePrefab(a, "Enemies/DiveBomber");

            var t = Obj("HunterTank"); Synced(t); var ht = t.AddComponent<HunterTank>();
            Model("Hull", t.transform, k =>
            {
                k.Box(new Vector3(0, 1.05f, 0), new Vector3(2.1f, .9f, 5.4f), M("armor")); k.At(new Vector3(0, 1.45f, 2.75f), new Vector3(38, 0, 0)).Box(Vector3.zero, new Vector3(2.08f, .2f, 1.2f), M("armor")); k.Home(); k.Box(new Vector3(0, 1.62f, -.3f), new Vector3(3f, .3f, 4.6f), M("armor"));
                foreach (var s in new[] { -1.35f, 1.35f }) { k.Box(new Vector3(s, 1.1f, 0), new Vector3(.62f, .16f, 5.9f), M("rust")); k.Box(new Vector3(s, .12f, 0), new Vector3(.58f, .16f, 4.9f), M("steel_dark")); foreach (var z in new[] { -3f, 3f }) k.At(new Vector3(s, .55f, z * .93f), new Vector3(z > 0 ? 45 : -45, 0, 0)).Box(Vector3.zero, new Vector3(.58f, .14f, 1.1f), M("steel_dark")); k.Home(); for (int i = 0; i < 6; i++) k.Tube(new Vector3(s - .24f, .55f, -2.1f + i * .84f), .42f, .42f, .48f, 9, M("rust"), new Vector3(0, 0, -90)); }
                for (int i = 0; i < 3; i++) k.Lump(new Vector3(-.7f + i * .7f, 1.9f, -2.2f), new Vector3(.32f, .22f, .4f), M("burlap_out"), 31 + i, .08f, 7, 4);
            });
            var tu = Obj("Turret", t.transform, new Vector3(0, 1.78f, .2f)); Model("TurretMesh", tu.transform, k => { k.Box(new Vector3(0, .38f, -.1f), new Vector3(2f, .76f, 2.3f), M("armor")); k.Box(new Vector3(0, .38f, 1.15f), new Vector3(1.1f, .56f, .4f), M("steel_dark")); k.Tube(new Vector3(-.5f, .76f, -.4f), .36f, .32f, .3f, 9, M("armor")); k.Tube(new Vector3(0, .4f, 1.3f), .11f, .085f, 3.5f, 8, M("steel_dark"), new Vector3(90, 0, 0)); k.Tube(new Vector3(0, .4f, 4.7f), .14f, .14f, .4f, 8, M("steel_dark"), new Vector3(90, 0, 0)); });
            ht.turret = tu.transform; ht.muzzle = Obj("Muzzle", tu.transform, new Vector3(0, .4f, 5.2f)).transform; ht.glint = Model("Glint", tu.transform, k => k.Box(Vector3.zero, new Vector3(.3f, .3f, .1f), M("glint")), new Vector3(.62f, .62f, 1.1f)).GetComponent<Renderer>(); Loop3D(t, Loop.Tank, 1f, 120f);
            ht.smoke = Particles("Smoke", t.transform, new Vector3(0, 2.4f, 0), M("fx_alpha"), 26, 3f, 3f, new Vector3(-1, 2, -4), new Vector3(1, 5, -1), new Color(.09f, .08f, .08f, .9f), 2f, .6f, true, false); ht.snow = Particles("Spray", t.transform, new Vector3(0, .3f, -2.8f), M("fx_alpha"), 34, 1.1f, 1.3f, new Vector3(-1.5f, .5f, -9), new Vector3(1.5f, 2.4f, -5), new Color(.95f, .97f, 1f, .6f), 1.8f, .9f);
            Col(t, new Vector3(0, 1.1f, 0), new Vector3(3.4f, 2.1f, 6.2f)); Col(tu, new Vector3(0, .4f, 0), new Vector3(2.2f, .9f, 2.6f)); var pt = SavePrefab(t, "Enemies/HunterTank");

            var r = Obj("Raider"); Synced(r); var rd = r.AddComponent<Raider>(); var rv = Obj("Visual", r.transform); rd.rig = Human(rv, "coat_grey", "coat_brown", "mask", false, null, true);
            rd.rifle = Model("Rifle", rd.rig.hand, k => WeaponMesh(k, WeaponId.Rifle), default, new Vector3(90, 0, 0)); rd.club = Model("Club", rd.rig.hand, k => { k.Tube(new Vector3(0, 0, -.1f), .02f, .03f, .7f, 6, M("bark"), new Vector3(90, 0, 0)); k.Box(new Vector3(0, 0, .52f), new Vector3(.12f, .05f, .05f), M("rust")); }, default, new Vector3(60, 0, 0));
            var cp = r.AddComponent<CapsuleCollider>(); cp.height = 1.8f; cp.center = new Vector3(0, .9f, 0); cp.radius = .34f; var pra = SavePrefab(r, "Enemies/Raider");
            ga.enemyPrefabs = new[] { pa, pt, pra };
        }
    }
}
