using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CookingTrain.EditorTools
{
    /// <summary>Import settings for everything generated: hard pixels, no compression.</summary>
    class PixelImport : AssetPostprocessor
    {
        public override uint GetVersion() => 3;
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(TexGen.Dir)) return;
            var t = (TextureImporter)assetImporter; string n = Path.GetFileNameWithoutExtension(assetPath);
            t.filterMode = n.StartsWith("ui_") ? FilterMode.Bilinear : FilterMode.Point; t.textureCompression = TextureImporterCompression.Uncompressed; t.alphaIsTransparency = true; t.maxTextureSize = 2048; if (assetPath.Contains("/UI/")) { t.textureType = TextureImporterType.Sprite; t.spriteImportMode = SpriteImportMode.Single; t.spritePixelsPerUnit = 100; } t.npotScale = TextureImporterNPOTScale.None;
            t.mipmapEnabled = !n.StartsWith("ui_") && !n.StartsWith("fx_") && !n.StartsWith("sky_") && !n.StartsWith("icon_");
            t.wrapMode = n.StartsWith("fx_") || n.StartsWith("icon_") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (n.StartsWith("sky_")) { t.wrapModeU = TextureWrapMode.Mirror; t.wrapModeV = TextureWrapMode.Clamp; }
        }
    }

    /// <summary>Paints the plain effect textures in code and cuts skylines out of the source photographs. The photo textures (p_, m_, h_) were made from scans, see CREDITS.md.</summary>
    public static class TexGen
    {
        public const string Dir = "Assets/CookingTrain/Art/Textures/";
        static System.Random rng;
        static float R() => (float)rng.NextDouble();
        static float Hash(int x, int y, int s) { uint h = (uint)(x * 374761393 + y * 668265263 + s * 982451653); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }
        /// <summary>Tiling value noise.</summary>
        static float N(float x, float y, int period, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); float fx = x - xi, fy = y - yi; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int W(int v) => ((v % period) + period) % period;
            return Mathf.Lerp(Mathf.Lerp(Hash(W(xi), W(yi), seed), Hash(W(xi + 1), W(yi), seed), fx), Mathf.Lerp(Hash(W(xi), W(yi + 1), seed), Hash(W(xi + 1), W(yi + 1), seed), fx), fy);
        }
        static float Fbm(int x, int y, int size, int cells, int seed) { float u = x / (float)size, v = y / (float)size; return N(u * cells, v * cells, cells, seed) * .55f + N(u * cells * 2, v * cells * 2, cells * 2, seed + 1) * .3f + N(u * cells * 4, v * cells * 4, cells * 4, seed + 2) * .15f; }
        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
        static Color Mix(string a, string b, float t) => Color.Lerp(Hex(a), Hex(b), t);
        static Color Mul(Color c, float k) => new(c.r * k, c.g * k, c.b * k, c.a);

        static void Make(string name, int w, int h, Func<int, int, Color> f, int levels = 32)
        {
            if (File.Exists(Dir + name + ".png") && !GameBuilder.Force) return;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false); var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { var c = f(x, y); if (levels > 0) c = new Color(Mathf.Round(c.r * levels) / levels, Mathf.Round(c.g * levels) / levels, Mathf.Round(c.b * levels) / levels, c.a); px[y * w + x] = c; }
            t.SetPixels(px); File.WriteAllBytes(Dir + name + ".png", t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
        }
        static void Make(string name, int s, Func<int, int, Color> f) => Make(name, s, s, f);

        public static void All()
        {
            Directory.CreateDirectory(Dir); rng = new System.Random(5);

            Make("window_ruin", 64, (x, y) => { bool frame = x < 5 || x > 58 || y < 5 || y > 58, bar = x is > 29 and < 34 || y is > 36 and < 40; if (frame) return Mix("4a4038", "7d7264", Hash(x / 2, y / 2, 151)); if (bar && Hash(x / 4, y / 4, 153) > .25f) return Hex("2f2620"); return Mix("08090b", "1b1e23", N(x * .1f, y * .1f, 64, 152)); });

            Make("lampglass", 16, (x, y) => Hex("ffd890")); 
            // Posters: plain shapes, no slogans from anyone's side of the war.
            Make("poster_coal", 48, 64, (x, y) => { float dx = x - 24, dy = y - 26; bool flame = dy > -16 && dy < 26 && Mathf.Abs(dx) < 13 * Mathf.Clamp01((26 - dy) / 30f) + Mathf.Sin(y * .5f) * 1.5f; return Mul(x < 2 || x > 45 || y < 2 || y > 61 ? Hex("cbb98d") : flame ? (Mathf.Abs(dx) < 5 && dy < 6 ? Hex("f2c14e") : Hex("d5461f")) : y < 11 ? Hex("cbb98d") : Hex("24313a"), .8f + .25f * Fbm(x, y, 64, 6, 271)); });
            Make("poster_bowl", 48, 64, (x, y) => { float dx = x - 24, dy = y - 24; bool bowl = dy < 2 && dx * dx + dy * dy < 220 && dy > -14, steam = dy > 5 && dy < 28 && Mathf.Abs(Mathf.Repeat(dx + 4 + Mathf.Sin(dy * .4f) * 2.5f, 9) - 4) < 1.2f && Mathf.Abs(dx) < 13; return Mul(bowl ? Hex("efe6cd") : steam ? Hex("efe6cd") : y > 55 || y < 8 ? Hex("2c2019") : Hex("a8391f"), .8f + .25f * Fbm(x, y, 64, 6, 272)); });

            float Disc(int x, int y, int s) { float d = new Vector2(x - s / 2f + .5f, y - s / 2f + .5f).magnitude / (s / 2f); return Mathf.Clamp01(1 - d); }
            Make("fx_puff", 32, (x, y) => new Color(1, 1, 1, Mathf.Clamp01(Disc(x, y, 32) * 1.5f - N(x * .25f, y * .25f, 32, 281) * .55f))); Make("fx_spark", 8, (x, y) => new Color(1, 1, 1, Disc(x, y, 8) > .15f ? 1 : 0));
            Make("hole", 64, (x, y) => { float dx = x - 31.5f, dy = y - 31.5f, a = Mathf.Atan2(dy, dx), r = Mathf.Sqrt(dx * dx + dy * dy), edge = 19 + 7 * N(a * 3.2f + 10, 0, 64, 291) + 4 * N(a * 9 + 30, 0, 64, 292); return r > edge + 5 ? Color.clear : r > edge ? Mix("17120f", "6b4a30", Hash(x / 2, y / 2, 293)) : Mix("8c9aa8", "dfe7ee", Fbm(x, y, 64, 5, 294)); });

            Skyline("sky_nuremberg_spires", "nur1", new RectInt(0, 60, 1060, 440), true, .60f); Skyline("sky_nuremberg_roofs", "nur3", new RectInt(0, 170, 1280, 370), false, .13f); Skyline("sky_nuremberg_street", "nur5", new RectInt(0, 0, 1280, 600), true, .66f);
        }

        /// <summary>Crops a photograph and removes the sky by walking down each column until something solid begins.</summary>
        static void Skyline(string name, string photo, RectInt crop, bool brightSky, float limit)
        {
            if (File.Exists(Dir + name + ".png") && !GameBuilder.Force) return;
            var src = new Texture2D(2, 2); src.LoadImage(File.ReadAllBytes($"Assets/CookingTrain/Art/SourcePhotos/{photo}.jpg"));
            const int W = 768, H = 224; var lum = new float[W, H]; var all = src.GetPixels32(); int sw = src.width, sh = src.height;
            for (int x = 0; x < W; x++) for (int y = 0; y < H; y++)
            {
                int x0 = crop.x + x * crop.width / W, y0 = crop.y + (H - 1 - y) * crop.height / H; float s = 0; int c = 0;
                for (int dx = 0; dx < 2; dx++) for (int dy = 0; dy < 2; dy++) { var p = all[Mathf.Clamp(sh - 1 - y0 - dy, 0, sh - 1) * sw + Mathf.Clamp(x0 + dx, 0, sw - 1)]; s += (p.r * .3f + p.g * .59f + p.b * .11f) / 255f; c++; }
                lum[x, y] = s / c;
            }
            Make(name, W, H, (x, y) =>
            {
                int top = H - 1; float run = lum[x, H - 1];
                while (top > 0) { bool solid = brightSky ? lum[x, top] < limit : top < H - 6 && Mathf.Abs(lum[x, top] - run) > limit; if (solid && (top < 2 || (brightSky ? lum[x, top - 1] < limit + .06f : true))) break; run = Mathf.Lerp(run, lum[x, top], .3f); top--; }
                float v = Mathf.Pow(lum[x, y], 1.25f); v = Mathf.Round(v * 14) / 14f; return new Color(v, v, v, y <= top ? 1 : 0);
            }, 0);
            UnityEngine.Object.DestroyImmediate(src);
        }
    }
}
