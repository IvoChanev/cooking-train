using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CookingTrain.EditorTools
{
    /// <summary>Import settings for everything generated: hard pixels, no compression.</summary>
    class PixelImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(TexGen.Dir)) return;
            var t = (TextureImporter)assetImporter; string n = Path.GetFileNameWithoutExtension(assetPath);
            t.filterMode = n.StartsWith("ui_") ? FilterMode.Bilinear : FilterMode.Point; t.textureCompression = TextureImporterCompression.Uncompressed; t.alphaIsTransparency = true; t.maxTextureSize = 1024; t.npotScale = TextureImporterNPOTScale.None;
            t.mipmapEnabled = !n.StartsWith("ui_") && !n.StartsWith("fx_") && !n.StartsWith("sky_") && !n.StartsWith("icon_");
            t.wrapMode = n.StartsWith("fx_") || n.StartsWith("icon_") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (n.StartsWith("sky_")) { t.wrapModeU = TextureWrapMode.Mirror; t.wrapModeV = TextureWrapMode.Clamp; }
        }
    }

    /// <summary>Paints every texture in code at PS1 sizes, and cuts skylines out of the source photographs.</summary>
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
            Func<int, int, Color> Planks(string dark, string light, int count, int seed) => (x, y) =>
            {
                int w = 128 / count, p = x / w, ix = x % w; float tone = Hash(p, 0, seed), grain = N(x * .5f, y * .06f + p * 9, 64, seed) * .6f + N(x * 1.0f, y * .12f, 128, seed + 3) * .4f;
                var c = Mix(dark, light, Mathf.Clamp01(tone * .45f + grain * .6f)); if (ix == 0) c = Mul(c, .35f); if (ix == 1) c = Mul(c, 1.12f);
                int joint = (int)(Hash(p, 7, seed) * 128); if ((y + joint) % 128 == 0) c = Mul(c, .4f); if ((ix == 4 || ix == w - 4) && ((y + joint) % 128 == 4 || (y + joint) % 128 == 124)) c = Hex("1d1a18"); return c;
            };
            Make("floor", 128, Planks("4a3626", "7b5d40", 5, 11)); Make("wall_wood", 128, Planks("5c4330", "93704b", 6, 21)); Make("crate", 128, Planks("6b5236", "a3835a", 4, 31));
            Func<int, int, Color> Painted(string basec, string light, string rust, int seed) => (x, y) =>
            {
                float n = Fbm(x, y, 128, 6, seed); var c = Mix(basec, light, n * .8f); float streak = N(x * .35f, y * .035f, 128, seed + 9);
                if (streak > .74f) c = Color.Lerp(c, Hex(rust), (streak - .74f) * 2.6f); if (x % 64 == 0) c = Mul(c, .45f); if (x % 64 == 1) c = Mul(c, 1.25f); if (y % 64 == 0) c = Mul(c, .55f);
                int rx = x % 16, ry = y % 64; if (rx is 7 or 8 && ry is 5 or 6) c = Mul(c, ry == 6 ? 1.45f : .6f); if ((x % 64) is 4 or 5 && (y % 12) is 5 or 6) c = Mul(c, y % 12 == 6 ? 1.4f : .6f); return c;
            };
            Make("paint_green", 128, Painted("1f3329", "34503f", "6a3d20", 41)); Make("paint_cream", 128, Painted("8d8266", "b5a886", "7a5230", 51)); Make("iron", 128, Painted("1c1c1f", "333438", "54331f", 61)); Make("armor", 128, Painted("3a3f33", "5a604c", "5b3b22", 71));
            Make("steel", 64, (x, y) => Mix("5b5f63", "9a9fa3", N(x * .1f, y * 1f, 64, 81) * .22f + Fbm(x, y, 64, 4, 82) * .55f + .1f)); Make("rust", 64, (x, y) => Mix("3d2115", "8a4c24", Fbm(x, y, 64, 5, 91)));
            Make("brass", 32, (x, y) => Mix("7c5a1e", "d3a748", Fbm(x, y, 32, 4, 95))); Make("copper", 32, (x, y) => Mix("6e3820", "c4784a", Fbm(x, y, 32, 4, 96)));
            Make("snow", 128, (x, y) => Mix("aeb9c6", "e9eff5", Mathf.Clamp01(Fbm(x, y, 128, 5, 101) * 1.25f - .05f)));
            Make("ground", 128, (x, y) => { float n = Fbm(x, y, 128, 4, 111), d = Fbm(x, y, 128, 9, 115); var c = Mix("a5b0bd", "e4eaf0", n); return d > .63f ? Color.Lerp(c, Hex("4b443d"), Mathf.Clamp01((d - .63f) * 6f)) : c; });
            Make("gravel", 64, (x, y) => Mix("35332f", "8c8a86", Hash(x / 3, y / 3, 121) * .7f + Hash(x, y, 122) * .3f));
            Make("brick", 128, (x, y) => { int row = y / 8, bx = (x + (row % 2) * 8) % 128; bool mortar = y % 8 == 0 || bx % 16 == 0; float soot = Fbm(x, y, 128, 3, 131); return Mul(mortar ? Hex("6d655c") : Mix("5a2d20", "934c34", Hash(bx / 16, row, 132)), Mathf.Lerp(1.05f, .45f, soot)); });
            Make("plaster", 128, (x, y) => { float n = Fbm(x, y, 128, 4, 141); int row = y / 8, bx = (x + (row % 2) * 8) % 128; if (n > .6f) return Mul(y % 8 == 0 || bx % 16 == 0 ? Hex("5d564f") : Mix("5a2d20", "84452f", Hash(bx / 16, row, 142)), .8f); return Mul(Mix("6f6a60", "aaa292", Fbm(x, y, 128, 8, 143)), n > .57f ? .6f : 1f); });
            Make("window_ruin", 64, (x, y) => { bool frame = x < 5 || x > 58 || y < 5 || y > 58, bar = x is > 29 and < 34 || y is > 36 and < 40; if (frame) return Mix("4a4038", "7d7264", Hash(x / 2, y / 2, 151)); if (bar && Hash(x / 4, y / 4, 153) > .25f) return Hex("2f2620"); return Mix("08090b", "1b1e23", N(x * .1f, y * .1f, 64, 152)); });
            Make("concrete", 128, (x, y) => { var c = Mix("6a6a68", "9a9a96", Fbm(x, y, 128, 5, 161)); if (Mathf.Abs(N(x * .06f, y * .06f, 8, 163) - .5f) < .012f) c = Mul(c, .5f); return c; });
            Make("coal", 32, (x, y) => Mix("08080a", "3a3b42", Mathf.Pow(Hash(x / 3, y / 3, 171), 2) * .8f + Hash(x, y, 172) * .2f)); Make("bark", 64, (x, y) => Mix("1f1a17", "4b4038", N(x * .8f, y * .1f, 64, 181)));
            Func<int, int, Color> Cloth(string a, string b, int seed) => (x, y) => Mul(Mix(a, b, Fbm(x, y, 64, 4, seed)), (x + y) % 2 == 0 ? 1f : .9f);
            Make("cloth", 64, Cloth("8a8a86", "c8c8c2", 191)); Make("coat", 64, Cloth("3d3f33", "5e6049", 192)); Make("coat_grey", 64, Cloth("3a3d42", "5d6168", 193)); Make("coat_brown", 64, Cloth("3f2f23", "694f39", 194)); Make("rag", 64, Cloth("54504a", "8a8378", 195)); Make("burlap", 64, (x, y) => Mul(Mix("6d5a3c", "a18a60", Fbm(x, y, 64, 4, 196)), (x % 4 < 2) ^ (y % 4 < 2) ? 1f : .82f)); Make("blanket", 64, (x, y) => Mul(y % 32 is > 4 and < 9 ? Hex("7a2a20") : Mix("4c5146", "6c7262", Fbm(x, y, 64, 4, 197)), (x + y) % 2 == 0 ? 1 : .88f));
            Make("leather", 32, (x, y) => Mix("2a1c13", "553a26", Fbm(x, y, 32, 4, 201))); Make("skin", 32, (x, y) => Mix("a87b61", "cfa386", Fbm(x, y, 32, 4, 202)));
            Make("face", 32, (x, y) => { var c = Mix("a87b61", "cfa386", Fbm(x, y, 32, 4, 202)); if (y is 17 or 18 && (x is > 6 and < 12 || x is > 19 and < 25)) c = Hex("1d1512"); if (y == 20 && (x is > 5 and < 13 || x is > 18 and < 26)) c = Hex("4a3226"); if (y is > 9 and < 16 && x is 15 or 16) c = Mul(c, .8f); if (y == 7 && x is > 11 and < 20) c = Hex("6b3b30"); if (y < 6) c = Mul(c, .82f); return c; });
            Make("lino", 64, (x, y) => Mul(((x / 32) + (y / 32)) % 2 == 0 ? Hex("8b8574") : Hex("4c5148"), .75f + .35f * Fbm(x, y, 64, 5, 211)));
            Make("potato", 32, (x, y) => Hash(x, y, 222) > .95f ? Hex("4d3a22") : Mix("7a5c36", "b8935a", Fbm(x, y, 32, 4, 221))); Make("potato_cut", 32, (x, y) => Mix("d8bd74", "f0deA0", Fbm(x, y, 32, 4, 223))); Make("cabbage", 32, (x, y) => N(x * .5f, y * .22f, 32, 225) > .72f ? Hex("cfe0a8") : Mix("4e7a35", "93b85e", Fbm(x, y, 32, 4, 224))); Make("beet", 32, (x, y) => Mix("4a1027", "8c2347", Fbm(x, y, 32, 4, 226)));
            Make("meat", 32, (x, y) => N(x * .3f, y * .3f, 32, 228) > .7f ? Hex("e2b7a0") : Mix("8e3d33", "c06a57", Fbm(x, y, 32, 4, 227))); Make("flour", 32, (x, y) => Mix("d8cdb4", "f3ead6", Fbm(x, y, 32, 4, 229))); Make("bread", 32, (x, y) => Mix("7a4a1f", "c68a45", Fbm(x, y, 32, 4, 230))); Make("soup", 32, (x, y) => Hash(x / 4, y / 4, 232) > .82f ? Hex("e6c86a") : Hash(x / 4, y / 4, 233) > .85f ? Hex("6f9440") : Mix("9c4a24", "c9752f", Fbm(x, y, 32, 4, 231))); Make("slop", 32, (x, y) => Mix("0f0c0a", "3a2c20", Fbm(x, y, 32, 5, 234))); Make("water", 32, (x, y) => Mix("5e7f92", "a9c6d4", Fbm(x, y, 32, 4, 235))); Make("tin", 32, (x, y) => y is > 8 and < 24 ? (x % 16 < 3 ? Hex("d8cba8") : Hex("8f2f22")) : Mix("83888c", "b9bec2", Hash(x, 0, 236)));
            Make("ember", 32, (x, y) => { float n = Fbm(x, y, 32, 5, 241); return n > .5f ? Color.Lerp(Hex("ff7a1e"), Hex("ffe08a"), (n - .5f) * 3) : Color.Lerp(Hex("200a05"), Hex("d2460f"), n * 2); });
            Make("dial", 64, (x, y) => { float dx = x - 31.5f, dy = y - 31.5f, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg; if (r > 31) return Color.clear; if (r > 28) return Hex("4e3a16"); var c = Mix("cfc3a0", "e8dfc2", Fbm(x, y, 64, 4, 251)); if (r > 22 && Mathf.Abs(a) < 132 && r < 27) { if (a > 87) c = Hex("b3261a"); else if (Mathf.Abs(Mathf.Repeat(a + 130, 26)) < 3.2f) c = Hex("221a12"); } return c; });
            Make("lampglass", 16, (x, y) => Hex("ffd890")); Make("glass", 64, (x, y) => { float e = Mathf.Min(Mathf.Min(x, 63 - x), Mathf.Min(y, 63 - y)) / 32f, f = Mathf.Clamp01(1.1f - e * 2.2f + (Fbm(x, y, 64, 8, 261) - .5f) * 1.3f); return new Color(.82f, .90f, .97f, .10f + f * .75f); });
            // Posters: plain shapes, no slogans from anyone's side of the war.
            Make("poster_coal", 48, 64, (x, y) => { float dx = x - 24, dy = y - 26; bool flame = dy > -16 && dy < 26 && Mathf.Abs(dx) < 13 * Mathf.Clamp01((26 - dy) / 30f) + Mathf.Sin(y * .5f) * 1.5f; return Mul(x < 2 || x > 45 || y < 2 || y > 61 ? Hex("cbb98d") : flame ? (Mathf.Abs(dx) < 5 && dy < 6 ? Hex("f2c14e") : Hex("d5461f")) : y < 11 ? Hex("cbb98d") : Hex("24313a"), .8f + .25f * Fbm(x, y, 64, 6, 271)); });
            Make("poster_bowl", 48, 64, (x, y) => { float dx = x - 24, dy = y - 24; bool bowl = dy < 2 && dx * dx + dy * dy < 220 && dy > -14, steam = dy > 5 && dy < 28 && Mathf.Abs(Mathf.Repeat(dx + 4 + Mathf.Sin(dy * .4f) * 2.5f, 9) - 4) < 1.2f && Mathf.Abs(dx) < 13; return Mul(bowl ? Hex("efe6cd") : steam ? Hex("efe6cd") : y > 55 || y < 8 ? Hex("2c2019") : Hex("a8391f"), .8f + .25f * Fbm(x, y, 64, 6, 272)); });
            Make("roundel", 32, (x, y) => { float dx = x - 15.5f, dy = y - 15.5f, r = Mathf.Sqrt(dx * dx + dy * dy); return r > 15 ? Color.clear : r > 10 ? Hex("c9bfa2") : Hex("20201f"); });
            float Disc(int x, int y, int s) { float d = new Vector2(x - s / 2f + .5f, y - s / 2f + .5f).magnitude / (s / 2f); return Mathf.Clamp01(1 - d); }
            Make("fx_puff", 32, (x, y) => new Color(1, 1, 1, Mathf.Clamp01(Disc(x, y, 32) * 1.5f - N(x * .25f, y * .25f, 32, 281) * .55f))); Make("fx_spark", 8, (x, y) => new Color(1, 1, 1, Disc(x, y, 8) > .15f ? 1 : 0));
            Make("hole", 64, (x, y) => { float dx = x - 31.5f, dy = y - 31.5f, a = Mathf.Atan2(dy, dx), r = Mathf.Sqrt(dx * dx + dy * dy), edge = 19 + 7 * N(a * 3.2f + 10, 0, 64, 291) + 4 * N(a * 9 + 30, 0, 64, 292); return r > edge + 5 ? Color.clear : r > edge ? Mix("17120f", "6b4a30", Hash(x / 2, y / 2, 293)) : Mix("8c9aa8", "dfe7ee", Fbm(x, y, 64, 5, 294)); });
            Make("ui_paper", 256, 256, (x, y) => { float n = Fbm(x, y, 256, 4, 301) * .6f + Hash(x, y, 302) * .16f + N(x * .5f, y * .03f, 256, 303) * .12f; return Mix("c3b08a", "e6d9b8", Mathf.Clamp01(n * 1.15f)); }, 0);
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
