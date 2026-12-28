using System.Collections.Generic;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>
    /// Scrolls Europe past the train. Every object is placed from the track distance and a fixed seed,
    /// so all players see the same landscape without sending any of it over the network.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class WorldView : MonoBehaviour
    {
        public static WorldView I { get; private set; }
        public Transform station;
        const float ChunkLen = 40f; const int Behind = 3, Ahead = 6;

        class Chunk { public int k; public GameObject ground; public int groundKind; public readonly List<(int kind, GameObject go)> props = new(); public Transform root; }
        readonly Dictionary<int, Chunk> live = new(); readonly List<int> remove = new();
        readonly Dictionary<int, Stack<GameObject>> pool = new();
        Material sky, backL, backR; Transform skyT; ParticleSystem snow, drift, streaks; float haze = .4f;
        float menuDistance; int skyline = -1;

        struct Mood { public Color fog, top, sun; public float light, far; public Mood(string f, string t, string s, float l, float d) { fog = Hex(f); top = Hex(t); sun = Hex(s); light = l; far = d; } }
        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
        static readonly Mood[] moods =
        {
            new("8d9398", "565c64", "c9ccd0", .95f, 170), // ash morning, Warsaw
            new("9a7a5c", "4d4038", "e0a467", .85f, 160), // sulphur dusk, Breslau
            new("1d2636", "090d16", "6f8fc4", .50f, 130), // night, Dresden
            new("7d8674", "464c40", "b9c4a4", .85f, 150), // sick green noon, Nuremberg
            new("7c4636", "2c1a1c", "f0744a", .80f, 160), // burning sunset, Strasbourg
            new("a9b4bf", "76828f", "dde6ee", 1.0f, 120), // white-out, Lyon
            new("c4a27c", "7a7f92", "ffdca0", 1.1f, 220), // first dawn, Marseille
        };

        void Awake()
        {
            I = this;
            var a = GameAssets.I;
            sky = new Material(a.skyMaterial); backL = new Material(a.backdropMaterial); backR = new Material(a.backdropMaterial);
            skyT = MeshObject("Sky", Dome(), sky).transform;
            MeshObject("Backdrop L", Strip(-1), backL); MeshObject("Backdrop R", Strip(1), backR);
            snow = FxManager.MakeSystem("Snowfall", transform, a.particleSnow, 6500);
            var m = snow.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startLifetime = 2.6f; m.startSize = new ParticleSystem.MinMaxCurve(.03f, .085f); m.startSpeed = 0; m.startColor = new Color(.92f, .95f, 1f, .9f);
            var sh = snow.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(34, 14, 44);
            var v = snow.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            snow.Play();
            // Loose snow torn off the ground, rolling past in long veils.
            drift = FxManager.MakeSystem("Drift", transform, a.particleHaze, 260); m = drift.main; m.startLifetime = 3.4f; m.startSize = new ParticleSystem.MinMaxCurve(3.5f, 8f); m.startSpeed = 0; m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.startColor = new Color(.80f, .84f, .90f, .13f);
            sh = drift.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(52, 3.4f, 60); v = drift.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            var fade = drift.colorOverLifetime; fade.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .3f), new GradientAlphaKey(1, .6f), new GradientAlphaKey(0, 1) }); fade.color = gr; drift.Play();
            streaks = FxManager.MakeSystem("Blown snow", transform, a.particleSnow, 900); m = streaks.main; m.startLifetime = 1.1f; m.startSize = new ParticleSystem.MinMaxCurve(.02f, .045f); m.startSpeed = 0; m.startColor = new Color(.92f, .95f, 1f, .7f);
            sh = streaks.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(16, 5, 20); v = streaks.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            var sr = streaks.GetComponent<ParticleSystemRenderer>(); sr.renderMode = ParticleSystemRenderMode.Stretch; sr.velocityScale = .022f; sr.lengthScale = 1.4f; sr.maxParticleSize = .05f; streaks.Play();
        }

        GameObject MeshObject(string n, Mesh mesh, Material mat)
        {
            var go = new GameObject(n, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>Long curved wall that carries the photographs, fading out toward the front and back.</summary>
        static Mesh Strip(int side)
        {
            const int n = 40; var v = new Vector3[(n + 1) * 2]; var uv = new Vector2[v.Length]; var c = new Color[v.Length]; var t = new int[n * 6];
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(-78f, 78f, i / (float)n) * Mathf.Deg2Rad;
                var p = new Vector3(side * Mathf.Cos(a) * 230f, 0, Mathf.Sin(a) * 230f);
                v[i * 2] = p + Vector3.down * 2f; v[i * 2 + 1] = p + Vector3.up * 78f;
                float u = i / (float)n * 2.1f * side; uv[i * 2] = new Vector2(u, 0); uv[i * 2 + 1] = new Vector2(u, 1);
                float f = Mathf.SmoothStep(0, 1, Mathf.Min(i, n - i) / 9f); c[i * 2] = c[i * 2 + 1] = new Color(1, 1, 1, f);
                if (i == n) break;
                int b = i * 2, k = i * 6; t[k] = b; t[k + 1] = b + 1; t[k + 2] = b + 2; t[k + 3] = b + 2; t[k + 4] = b + 1; t[k + 5] = b + 3;
            }
            var m = new Mesh { vertices = v, uv = uv, colors = c, triangles = t }; m.bounds = new Bounds(Vector3.zero, Vector3.one * 1000); return m;
        }

        static Mesh Dome()
        {
            const int s = 20, r = 8; var v = new List<Vector3>(); var t = new List<int>();
            for (int y = 0; y <= r; y++) for (int x = 0; x <= s; x++)
            {
                float a = x / (float)s * Mathf.PI * 2, b = Mathf.Lerp(-.25f, Mathf.PI * .5f, y / (float)r);
                v.Add(new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b)) * 420f);
                if (y < r && x < s) { int i = y * (s + 1) + x; t.AddRange(new[] { i, i + s + 1, i + 1, i + 1, i + s + 1, i + s + 2 }); }
            }
            var m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 2000); return m;
        }

        /// <summary>True when the world is a silent backdrop behind the menu.</summary>
        static bool InGame => GameManager.I != null && GameManager.I.IsSpawned;

        void Update()
        {
            float dist, speed; int leg = 0; float progress = 0; bool storm = false;
            if (InGame)
            {
                var g = GameManager.I; dist = g.ViewDistance; speed = g.ViewSpeed; storm = g.Blizzard.Value;
                leg = Mathf.Clamp(g.Leg.Value, 0, Route.Legs); progress = g.LegProgress;
            }
            else { menuDistance += Time.deltaTime * 11f; dist = 700f + menuDistance % 1200f; speed = 11f; leg = 1; progress = .8f; }

            float stopHere = Route.StopDistance(leg), stopNext = leg < Route.Legs ? Route.StopDistance(leg + 1) : stopHere;
            float stop = progress > .5f ? stopNext : stopHere;
            station.position = new Vector3(0, InGame && Mathf.Abs(stop - dist) < 260f ? 0 : -500, stop - dist);

            Scroll(dist, stopHere, stopNext); Boards(dist);
            ApplyMood(leg, progress, storm, dist);

            var cam = RetroCamera.I != null ? RetroCamera.I.Cam.transform.position : Vector3.zero;
            skyT.position = cam;
            snow.transform.position = cam + new Vector3(0, 5f, 6f + Mathf.Min(speed, 20f) * .5f);
            var v = snow.velocityOverLifetime; float gust = AudioManager.Gustiness, wind = (storm ? 8f : 2f) + gust * 6f; haze = Mathf.Lerp(haze, gust, Time.deltaTime * .5f);
            v.x = new ParticleSystem.MinMaxCurve(-wind * .3f, wind); v.y = new ParticleSystem.MinMaxCurve(storm ? -6f : -3.6f, -2.2f); v.z = new ParticleSystem.MinMaxCurve(-Mathf.Min(speed, 24f) - 1f, -Mathf.Min(speed, 24f) + .5f);
            var e = snow.emission; e.rateOverTime = storm ? 2300 : 1250 + 500 * gust;
            float back = Mathf.Min(speed, 24f); drift.transform.position = new Vector3(cam.x, 1.2f, cam.z + 14f + back * 1.2f); v = drift.velocityOverLifetime; v.x = new ParticleSystem.MinMaxCurve(wind * .5f, wind * 1.3f); v.y = new ParticleSystem.MinMaxCurve(-.1f, .5f); v.z = new ParticleSystem.MinMaxCurve(-back - 1.5f, -back + .5f); e = drift.emission; e.rateOverTime = storm ? 60 : 16 + 40 * gust;
            streaks.transform.position = cam + new Vector3(-3f, 1f, 4f + back * .4f); v = streaks.velocityOverLifetime; v.x = new ParticleSystem.MinMaxCurve(wind * 1.1f, wind * 2f); v.y = new ParticleSystem.MinMaxCurve(-2.4f, .4f); v.z = new ParticleSystem.MinMaxCurve(-back - 3f, -back); e = streaks.emission; e.rateOverTime = (storm ? 550 : 60 + 420 * gust) * (PlayerController.Outdoors ? 1f : .5f);
        }

        void ApplyMood(int leg, float t, bool storm, float dist)
        {
            var a = moods[leg]; var b = moods[Mathf.Min(leg + 1, moods.Length - 1)];
            t = Mathf.SmoothStep(0, 1, t);
            Color fog = Color.Lerp(a.fog, b.fog, t), top = Color.Lerp(a.top, b.top, t), sun = Color.Lerp(a.sun, b.sun, t);
            float light = Mathf.Lerp(a.light, b.light, t), far = Mathf.Lerp(a.far, b.far, t) * Mathf.Lerp(.72f, .46f, haze);
            if (storm) { fog = Color.Lerp(fog, new Color(.7f, .74f, .78f) * Mathf.Max(.35f, light), .5f); far *= .62f; }
            Shader.SetGlobalVector("_PsxFogColor", fog.linear); Shader.SetGlobalVector("_PsxFogParams", new Vector4(far * .05f, far, 0, 0));
            Shader.SetGlobalVector("_PsxSkyAmbient", Color.Lerp(fog, top, .3f).linear * (.85f * light)); Shader.SetGlobalVector("_PsxGroundAmbient", fog.linear * (.42f * light));
            Shader.SetGlobalVector("_PsxSunDir", new Vector3(-.55f, .5f, .35f).normalized); Shader.SetGlobalVector("_PsxSunColor", sun.linear * (.55f * light));
            sky.SetVector("_Horizon", fog.linear); sky.SetVector("_Top", top.linear); sky.SetVector("_Glow", sun.linear); sky.SetFloat("_Scroll", dist * .0004f);
            if (RetroCamera.I != null) RetroCamera.I.Cam.backgroundColor = fog;

            // Photographs swap in mid-journey while they are faded out.
            int want = (t > .5f ? leg + 1 : leg) % Mathf.Max(1, GameAssets.I.skylines.Length);
            if (want != skyline) { skyline = want; backL.mainTexture = GameAssets.I.skylines[want]; backR.mainTexture = GameAssets.I.skylines[(want + 1) % GameAssets.I.skylines.Length]; }
            float show = Mathf.Clamp01(Mathf.Abs(t - .5f) * 9f) * (storm ? .08f : Mathf.Lerp(.62f, .3f, haze));
            foreach (var m in new[] { backL, backR }) { m.SetFloat("_Show", show); m.SetVector("_Fog", fog.linear); m.SetVector("_Ink", (top * .55f).linear); m.SetFloat("_Scroll", dist * .00016f * (m == backL ? 1 : -1)); }
        }

        // ---- Speed boards ---------------------------------------------------------------------------------------

        readonly List<(Transform t, WorldText text)> boards = new();
        /// <summary>A board in the snow gives the limit well before every curve, and an end board clears it.</summary>
        void Boards(float dist)
        {
            int n = 0; if (InGame) foreach (var s in Route.Plan(GameManager.I.Seed.Value, GameManager.I.Leg.Value))
            {
                if (!s.Curve) continue; foreach (var (at, text) in new[] { (s.From - 150f, Mathf.RoundToInt(Route.Kmh(s.Limit)).ToString()), (s.To, "END") })
                {
                    float z = at - dist; if (z < -40f || z > 190f) continue; if (n == boards.Count) { var g = Instantiate(GameAssets.I.speedBoard, transform); boards.Add((g.transform, g.GetComponentInChildren<WorldText>())); }
                    var b = boards[n++]; if (!b.t.gameObject.activeSelf) b.t.gameObject.SetActive(true); b.t.position = new Vector3(3.1f, 0, z); b.text.Text = text; b.text.transform.localScale = Vector3.one * (text.Length > 2 ? .62f : 1f);
                }
            }
            for (; n < boards.Count; n++) if (boards[n].t.gameObject.activeSelf) boards[n].t.gameObject.SetActive(false);
        }

        // ---- Chunks --------------------------------------------------------------------------------------------

        void Scroll(float dist, float stopA, float stopB)
        {
            int first = Mathf.FloorToInt(dist / ChunkLen) - Behind, last = first + Behind + Ahead;
            remove.Clear();
            foreach (var kv in live) if (kv.Key < first || kv.Key > last) remove.Add(kv.Key);
            foreach (var k in remove) Recycle(live[k]);
            for (int k = first; k <= last; k++)
            {
                if (!live.TryGetValue(k, out var c)) live[k] = c = Build(k, stopA, stopB);
                c.root.position = new Vector3(0, 0, k * ChunkLen - dist);
            }
        }

        GameObject Take(int kind, GameObject prefab, Transform parent)
        {
            var go = pool.TryGetValue(kind, out var s) && s.Count > 0 ? s.Pop() : Instantiate(prefab);
            go.transform.SetParent(parent, false); go.SetActive(true); return go;
        }
        void Give(int kind, GameObject go) { go.SetActive(false); go.transform.SetParent(transform, false); if (!pool.TryGetValue(kind, out var s)) pool[kind] = s = new Stack<GameObject>(); s.Push(go); }

        void Recycle(Chunk c)
        {
            live.Remove(c.k); Give(1000 + c.groundKind, c.ground);
            foreach (var (kind, go) in c.props) Give(kind, go);
            Destroy(c.root.gameObject);
        }

        Chunk Build(int k, float stopA, float stopB)
        {
            var a = GameAssets.I; var rng = new System.Random(k * 7919 + 13);
            float R(float lo, float hi) => Mathf.Lerp(lo, hi, (float)rng.NextDouble());
            var c = new Chunk { k = k, root = new GameObject("Chunk " + k).transform }; c.root.SetParent(transform, false);
            c.groundKind = rng.Next(a.groundChunks.Length); c.ground = Take(1000 + c.groundKind, a.groundChunks[c.groundKind], c.root); c.ground.transform.localPosition = Vector3.zero;
            float z = k * ChunkLen, nearStop = Mathf.Min(Mathf.Abs(z + 20 - stopA), Mathf.Abs(z + 20 - stopB));
            float town = Mathf.Clamp01(1.15f - nearStop / 420f); if (Mathf.PerlinNoise(k * .13f, 5.5f) > .68f) town = Mathf.Max(town, .7f);
            int count = Mathf.RoundToInt(Mathf.Lerp(9, 17, town)); float total = 0;
            var w = new float[a.scenery.Length];
            for (int i = 0; i < w.Length; i++) total += w[i] = a.scenery[i].weight * Mathf.Max(.03f, 1f - Mathf.Abs(a.scenery[i].town - town));
            for (int n = 0; n < count; n++)
            {
                float r = R(0, total); int kind = 0; while (kind < w.Length - 1 && (r -= w[kind]) > 0) kind++;
                var s = a.scenery[kind]; float side = rng.Next(2) == 0 ? -1 : 1, x = R(s.minX, s.maxX), pz = R(0, ChunkLen);
                if (side > 0 && nearStop < 70f && x < 24f) x += 18f;
                var go = Take(kind, s.prefab, c.root);
                go.transform.localPosition = new Vector3(side * x, GroundHeight(x) - .15f, pz);
                go.transform.localRotation = Quaternion.Euler(0, s.faceTrack ? (side > 0 ? -90 : 90) + R(-12, 12) : R(0, 360), 0);
                go.transform.localScale = Vector3.one * R(s.minScale, s.maxScale);
                c.props.Add((kind, go));
            }
            return c;
        }

        /// <summary>Flat by the rails, rising gently into hills.</summary>
        public static float GroundHeight(float x) { float d = Mathf.Max(0, Mathf.Abs(x) - 14f); return d * d * .00045f; }
    }
}
