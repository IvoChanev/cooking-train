using System;
using System.IO;
using UnityEngine;

namespace CookingTrain.EditorTools
{
    /// <summary>Synthesises every sound as a gritty 22 kHz wav. Replace any file in Art/Audio to use a recording instead.</summary>
    public static class AudioGen
    {
        public const string Dir = "Assets/CookingTrain/Art/Audio/"; const int SR = 22050;
        static System.Random rng = new(3);
        static float W() => (float)(rng.NextDouble() * 2 - 1);
        static float[] Buf(float s) => new float[(int)(s * SR)];
        static float Sin(float t, float f) => Mathf.Sin(t * f * Mathf.PI * 2);
        static float Exp(float t, float k) => Mathf.Exp(-t * k);
        static float[] Gen(float s, Func<float, float> f) { var b = Buf(s); for (int i = 0; i < b.Length; i++) b[i] = f(i / (float)SR); return b; }
        static float[] Noise(float s) => Gen(s, _ => W());
        static float[] LP(float[] x, float hz) { float a = 1 - Mathf.Exp(-2 * Mathf.PI * hz / SR), y = 0; var o = new float[x.Length]; for (int i = 0; i < x.Length; i++) o[i] = y += a * (x[i] - y); return o; }
        static float[] HP(float[] x, float hz) { var l = LP(x, hz); var o = new float[x.Length]; for (int i = 0; i < x.Length; i++) o[i] = x[i] - l[i]; return o; }
        static float[] BP(float[] x, float hz, float q) { float w = 2 * Mathf.PI * hz / SR, al = Mathf.Sin(w) / (2 * q), a0 = 1 + al, b0 = al / a0, a1 = -2 * Mathf.Cos(w) / a0, a2 = (1 - al) / a0, x1 = 0, x2 = 0, y1 = 0, y2 = 0; var o = new float[x.Length]; for (int i = 0; i < x.Length; i++) { float y = b0 * x[i] - b0 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = x[i]; y2 = y1; y1 = y; o[i] = y; } return o; }
        static float[] Env(float[] x, Func<float, float> e) { for (int i = 0; i < x.Length; i++) x[i] *= e(i / (float)SR); return x; }
        static float[] Add(params float[][] xs) { int n = 0; foreach (var x in xs) n = Mathf.Max(n, x.Length); var o = new float[n]; foreach (var x in xs) for (int i = 0; i < x.Length; i++) o[i] += x[i]; return o; }
        static float[] Gain(float[] x, float g) { for (int i = 0; i < x.Length; i++) x[i] *= g; return x; }
        static float[] Shift(float[] x, float s) { int d = (int)(s * SR); var o = new float[x.Length + d]; Array.Copy(x, 0, o, d, x.Length); return o; }
        /// <summary>Crossfades the tail into the head so the clip loops without a click.</summary>
        static float[] Seam(float[] x, float s) { int n = (int)(s * SR), L = x.Length - n; var o = new float[L]; Array.Copy(x, o, L); for (int i = 0; i < n; i++) { float f = i / (float)n; o[i] = x[i] * Mathf.Sqrt(f) + x[L + i] * Mathf.Sqrt(1 - f); } return o; }

        static void Save(string name, float[] x, float peak = .85f)
        {
            string path = Dir + name + ".wav"; if (File.Exists(path) && !GameBuilder.Force) return;
            float m = 1e-5f; foreach (var v in x) m = Mathf.Max(m, Mathf.Abs(v));
            using var w = new BinaryWriter(File.Create(path)); int bytes = x.Length * 2;
            w.Write("RIFF".ToCharArray()); w.Write(36 + bytes); w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(SR); w.Write(SR * 2); w.Write((short)2); w.Write((short)16); w.Write("data".ToCharArray()); w.Write(bytes);
            foreach (var v in x) w.Write((short)(Mathf.Round(Mathf.Clamp(v / m * peak, -1, 1) * 2047) * 16)); // 12-bit steps, for the grit
        }

        static float[] Thud(float f, float k, float noise, float nk) => Add(Gen(.35f, t => Sin(t, f * (1 + Exp(t, 40))) * Exp(t, k)), Gain(Env(LP(Noise(.35f), 1800), t => Exp(t, nk)), noise));
        static float[] Shot(float len, float body, float bright, float k) => Add(Env(LP(Noise(len), bright), t => Exp(t, k * 3)), Gain(Env(LP(Noise(len), 700), t => Exp(t, k)), 1.6f), Gen(len, t => Sin(t, body * (1 + 2 * Exp(t, 30))) * Exp(t, k * 1.6f)));
        static float[] Ring(float len, float k, params float[] f) => Gen(len, t => { float s = 0; for (int i = 0; i < f.Length; i++) s += Sin(t, f[i]) * Exp(t, k * (1 + i * .5f)) / (i + 1); return s; });

        /// <summary>Pushes a sound into soft clipping, which is what makes a gunshot feel heavy instead of hissy.</summary>
        static float[] Drive(float[] x, float g) { float m = 1e-5f; foreach (var v in x) m = Mathf.Max(m, Mathf.Abs(v)); for (int i = 0; i < x.Length; i++) x[i] = (float)Math.Tanh(x[i] / m * g); return x; }
        static float[] Gun(float len, float boom, float crack, float tail, float drive) => Add(Drive(Add(Gain(Env(HP(Noise(.12f), 2400), t => Exp(t, 85)), crack), Env(LP(Noise(len), 3200), t => Exp(t, 26)), Gain(Env(LP(Noise(len), 520), t => Exp(t, 11)), 2.6f), Gain(Gen(len, t => Mathf.Sin(2 * Mathf.PI * (boom * t + boom * .09f * (1 - Exp(t, 26)))) * Exp(t, 9)), 1.7f)), drive), Gain(Env(LP(Noise(len), 950), t => Mathf.Min(1, t * 30) * Exp(t, tail)), .55f));
        static float[] Slide(float len, float hz, float g) => Gain(Env(BP(Noise(len), hz, 1.4f), t => Mathf.Sin(Mathf.Clamp01(t / len) * Mathf.PI)), g);
        static float[] Click(float f, float g) => Gain(Add(Thud(f, 60, .7f, 90), Gain(Ring(.12f, 42, f * 7.3f, f * 11.9f, f * 17.1f), .55f)), g);

        public static void All()
        {
            Directory.CreateDirectory(Dir);
            Save("Thump", Add(Thud(72, 20, .9f, 34), Shift(Gain(Env(BP(Noise(.2f), 900, 1), t => Exp(t, 22)), .3f), .03f)), .8f); Save("Cloth", Env(BP(Noise(.24f), 1500, .7f), t => Mathf.Pow(Mathf.Sin(Mathf.Clamp01(t / .24f) * Mathf.PI), 2) * (.5f + .5f * Mathf.PerlinNoise(t * 90, 4))), .4f);
            Save("Stir", Add(Env(BP(Noise(.55f), 520, .9f), t => Mathf.Pow(Mathf.Sin(Mathf.Clamp01(t / .55f) * Mathf.PI), 2)), Shift(Gain(Gen(.09f, t => Sin(t, 330 * (1 + t * 5)) * Exp(t, 30)), .35f), .16f), Shift(Gain(Gen(.09f, t => Sin(t, 410 * (1 + t * 6)) * Exp(t, 32)), .3f), .31f)), .55f);
            Save("Splash", Add(Env(BP(Noise(.6f), 1200, .6f), t => Mathf.Min(1, t * 60) * Exp(t, 9)), Gen(.3f, t => Sin(t, 210 * (1 + 2.4f * t)) * Exp(t, 14)), Shift(Gain(Gen(.12f, t => Sin(t, 520 * (1 + t * 4)) * Exp(t, 26)), .4f), .2f)), .7f);
            var siz = Env(HP(Noise(1.5f), 3000), t => Mathf.Min(1, t * 25) * Exp(t, 2.1f) * .5f); for (int i = 0; i < 120; i++) { int at = (int)(rng.NextDouble() * rng.NextDouble() * (siz.Length - 300)); float g = (float)rng.NextDouble(); for (int k = 0; k < 120; k++) siz[at + k] += W() * g * Mathf.Exp(-k / 18f); } Save("Sizzle", siz, .6f);
            Save("Scrape", Add(Env(BP(Noise(.42f), 2300, 1.6f), t => Mathf.Sin(Mathf.Clamp01(t / .42f) * Mathf.PI) * (.4f + .6f * Mathf.PerlinNoise(t * 130, 7))), Gain(Ring(.4f, 9, 710, 1930, 3110), .22f), Shift(Gain(Thud(120, 24, .9f, 40), .5f), .26f)), .75f); Save("Ratchet", Add(Click(170, 1f), Shift(Click(130, .8f), .07f)), .75f);
            var pour = Env(BP(Noise(1.3f), 1100, .8f), t => Mathf.Min(1, t * 9) * Mathf.Clamp01((1.3f - t) * 5) * .4f); for (int i = 0; i < 34; i++) { float at = .06f + i * .033f, f = 380 + i * 17 + (float)rng.NextDouble() * 160; pour = Add(pour, Shift(Gain(Gen(.05f, t => Sin(t, f * (1 + t * 5)) * Exp(t, 50)), .4f), at)); } Save("Pour", pour, .5f);
            Save("BoltOpen", Add(Click(210, .8f), Shift(Slide(.13f, 2600, 1.1f), .06f), Shift(Click(150, 1.1f), .17f)), .8f); Save("BoltClose", Add(Slide(.12f, 2100, 1f), Shift(Click(135, 1.3f), .1f), Shift(Click(240, .7f), .19f)), .85f);
            Save("ClipIn", Add(Click(300, .4f), Shift(Click(320, .4f), .06f), Shift(Click(280, .5f), .12f), Shift(Slide(.12f, 1700, .8f), .13f), Shift(Click(160, 1.1f), .25f)), .75f); Save("MagOut", Add(Click(260, .7f), Shift(Slide(.16f, 1500, 1f), .04f)), .7f); Save("MagIn", Add(Slide(.09f, 1400, .7f), Shift(Click(120, 1.4f), .08f)), .85f);
            Save("Shell", Add(Ring(.3f, 22, 4300, 6150, 7900), Shift(Gain(Ring(.25f, 26, 4550, 6400), .6f), .13f), Shift(Gain(Ring(.2f, 32, 4400, 6900), .35f), .21f)), .5f); Save("Breath", Env(Add(BP(Noise(1.1f), 900, .8f), Gain(BP(Noise(1.1f), 2100, 1), .5f)), t => Mathf.Pow(Mathf.Sin(Mathf.Clamp01(t / 1.1f) * Mathf.PI), 1.6f)), .35f);
            Save("Heart", Add(Gen(.5f, t => Sin(t, 46 * (1 + .6f * Exp(t, 40))) * Exp(t, 17)), Shift(Gain(Gen(.4f, t => Sin(t, 40 * (1 + .5f * Exp(t, 40))) * Exp(t, 15)), .75f), .2f)), .9f);
            Save("Squeal", Env(Add(Gen(1.6f, t => { float v = 1 + .004f * Mathf.Sin(t * 47) + .01f * Mathf.PerlinNoise(t * 8, 9); return Sin(t, 1870 * v) + .6f * Sin(t, 2790 * v) + .35f * Sin(t, 4210 * v); }), Gain(BP(Noise(1.6f), 2400, 2), 1.5f)), t => Mathf.Min(1, t * 9) * Mathf.Clamp01((1.6f - t) * 1.6f) * (.5f + .5f * Mathf.PerlinNoise(t * 30, 2))), .7f);
            Save("Groan", Env(LP(Gen(1.8f, t => { float f = 62 + 22 * Mathf.PerlinNoise(t * 2.2f, 5); return (Mathf.Repeat(t * f, 1) - .5f) * (.4f + .6f * Mathf.PerlinNoise(t * 24, 6)) + .3f * W() * Mathf.PerlinNoise(t * 40, 8); }), 620), t => Mathf.Sin(Mathf.Clamp01(t / 1.8f) * Mathf.PI)), .7f);
            Save("Gust", Env(Add(BP(Noise(3.6f), 420, 1.2f), Gain(BP(Noise(3.6f), 860, 3), .8f), Gain(LP(Noise(3.6f), 180), .9f)), t => Mathf.Pow(Mathf.Sin(Mathf.Clamp01(t / 3.6f) * Mathf.PI), 2)), .8f); Save("Echo", Add(Env(LP(Noise(2f), 800), t => Mathf.Min(1, t * 12) * Exp(t, 3)), Shift(Gain(Env(LP(Noise(1.4f), 480), t => Mathf.Min(1, t * 9) * Exp(t, 3.4f)), .7f), .33f), Shift(Gain(Env(LP(Noise(1.4f), 330), t => Mathf.Min(1, t * 7) * Exp(t, 3)), .5f), .72f)), .7f);
            Save("Chuff", Add(Env(BP(Noise(.34f), 620, .6f), t => Mathf.Min(1, t * 45) * Exp(t, 13)), Gain(Env(LP(Noise(.34f), 220), t => Mathf.Min(1, t * 60) * Exp(t, 15)), 1.6f)), .8f);
            var sh = Env(BP(Noise(1.1f), 1300, 1), t => Mathf.Sin(Mathf.Clamp01(t / 1.1f) * Mathf.PI) * (.35f + .65f * Mathf.Abs(Mathf.Sin(t * 27)))); for (int i = 0; i < 9; i++) sh = Add(sh, Shift(Gain(Ring(.03f, 130, 2500, 3900), .5f), .2f + i * .075f + (float)rng.NextDouble() * .012f)); Save("Shiver", sh, .45f);
            Save("Step", Thud(95, 32, .5f, 60), .5f); Save("StepSnow", Env(BP(Noise(.22f), 1900, .8f), t => Mathf.Sin(Mathf.Clamp01(t / .22f) * Mathf.PI) * (.4f + .6f * (Mathf.PerlinNoise(t * 160, 0) > .45f ? 1 : 0))), .5f);
            Save("Pickup", Add(Env(BP(Noise(.16f), 900, 1), t => Exp(t, 24)), Shift(Gain(Thud(170, 40, .2f, 50), .4f), .03f)), .5f); Save("Chop", Add(Thud(180, 38, .9f, 70), Gain(Ring(.12f, 50, 2100, 3300), .15f))); Save("Knead", Env(LP(Noise(.3f), 500), t => Mathf.Sin(Mathf.Clamp01(t / .3f) * Mathf.PI)), .6f);
            Save("Hammer", Add(Thud(140, 26, .8f, 60), Gain(Ring(.3f, 18, 1250, 2870, 4100), .35f))); Save("Creak", Gen(.5f, t => { float p = t * (190 + 60 * Mathf.Sin(t * 7)); return (Mathf.Repeat(p, 1) * 2 - 1) * Mathf.Sin(t / .5f * Mathf.PI) * (.6f + .4f * Mathf.PerlinNoise(t * 60, 1)); }), .4f);
            Save("Door", Add(Env(BP(Noise(.55f), 420, 1.2f), t => Mathf.Sin(Mathf.Clamp01(t / .4f) * Mathf.PI)), Shift(Thud(80, 18, .7f, 40), .36f))); Save("Reload", Add(Gain(Ring(.1f, 60, 1800, 3100), .6f), Shift(Ring(.1f, 55, 1500, 2600), .5f), Shift(Add(Thud(220, 40, .8f, 80), Ring(.12f, 50, 2300)), 1.3f)), .6f); Save("DryFire", Ring(.08f, 70, 2300, 4100), .5f);
            Save("HitMark", Ring(.07f, 60, 1700, 2500), .4f); Save("Clang", Ring(.7f, 7, 640, 1510, 2390, 3720)); Save("Swing", Env(BP(Noise(.28f), 800, .9f), t => Mathf.Pow(Mathf.Sin(Mathf.Clamp01(t / .28f) * Mathf.PI), 3)), .4f);
            Save("Steam", Env(HP(Noise(1.7f), 1800), t => Mathf.Min(1, t * 20) * Exp(t, 2.1f)), .7f); Save("Explosion", Add(Env(LP(Noise(2.6f), 420), t => Exp(t, 1.7f)), Gain(Env(LP(Noise(1.2f), 3500), t => Exp(t, 9)), .7f), Gen(1.4f, t => Sin(t, 48 * (1 + Exp(t, 9))) * Exp(t, 3))), .98f); Save("Hurt", Add(Gen(.3f, t => (Mathf.Repeat(t * (150 - 160 * t), 1) - .5f) * Exp(t, 9)), Gain(Env(BP(Noise(.3f), 700, 1.5f), t => Exp(t, 12)), .8f)), .7f);
            Save("Rifle", Gun(1.2f, 58, 1.5f, 4.2f, 3.4f), .98f); Save("Smg", Gun(.34f, 92, 1.1f, 12f, 2.6f), .85f); Save("Mg", Gun(.4f, 66, 1.2f, 9f, 3.2f), .95f); Save("Faust", Add(Env(BP(Noise(1.1f), 600, .5f), t => Mathf.Min(1, t * 30) * Exp(t, 4)), Shot(.8f, 60, 2600, 6)), .95f); Save("Cannon", Gun(2f, 38, .8f, 2.4f, 4f), .98f);
            Save("Whistle", Env(Add(Gen(2.2f, t => { float b = 1 + .006f * Mathf.Sin(t * 31); return Sin(t, 440 * b) + .8f * Sin(t, 554 * b) + .7f * Sin(t, 660 * b) + .3f * Sin(t, 880 * b); }), Gain(HP(Noise(2.2f), 2500), .5f)), t => Mathf.Min(1, t * 7) * Mathf.Clamp01((2.2f - t) * 2.2f)), .8f); Save("Bell", Ring(2f, 2.2f, 523, 1046, 1410, 2210), .7f); Save("Coal", Add(Env(BP(Noise(.5f), 1100, .7f), t => Exp(t, 9) * (.3f + .7f * Mathf.PerlinNoise(t * 70, 2))), Thud(110, 20, .5f, 30)));
            Save("Ding", Ring(1f, 5, 1318, 2637, 3951), .6f); Save("Served", Add(Gain(Ring(.25f, 22, 900, 1900), .6f), Env(BP(Noise(.2f), 1500, 1), t => Exp(t, 25))), .4f); Save("Alarm", Gen(.9f, t => (Mathf.Repeat(t * (t % .3f < .15f ? 620 : 470), 1) < .5f ? 1 : -1) * Mathf.Clamp01((.9f - t) * 8)), .35f);
            Save("Click", Add(Thud(300, 60, .6f, 90), Gain(Ring(.05f, 80, 2600), .3f)), .5f); Save("Hover", Ring(.04f, 110, 1500), .3f); Save("Impact", Add(Thud(70, 13, 1f, 24), Gain(Ring(.6f, 9, 310, 830, 1720), .35f)), .9f); Save("Stamp", Thud(75, 20, 1.1f, 45), .9f);

            Save("Loop_Wind", Seam(Env(Add(BP(Noise(9), 330, 1.1f), Gain(BP(Noise(9), 720, 2.5f), .7f), Gain(LP(Noise(9), 160), .8f)), t => .55f + .45f * Mathf.PerlinNoise(t * .55f, 3)), 1.5f), .8f);
            // Wind finding a gap: a handful of thin notes that swell and fade on their own.
            var howl = Buf(10); foreach (var (f, q, row) in new[] { (470f, 26f, 1f), (620f, 34f, 2f), (790f, 40f, 3f), (1130f, 46f, 4f) }) { var n = BP(Noise(10), f, q); howl = Add(howl, Env(n, t => Mathf.Pow(Mathf.Clamp01(Mathf.PerlinNoise(t * .7f, row * 7.3f) * 1.5f - .3f), 2))); } Save("Loop_Howl", Seam(howl, 1.5f), .7f);
            Save("Loop_Brake", Seam(Add(Gen(3.5f, t => { float v = 1 + .003f * Mathf.Sin(t * 39) + .008f * Mathf.PerlinNoise(t * 5, 3); return (Sin(t, 1430 * v) + .5f * Sin(t, 2150 * v)) * (.35f + .65f * Mathf.PerlinNoise(t * 11, 8)); }), Gain(BP(Noise(3.5f), 1800, 1.5f), 1.6f), Gain(LP(Noise(3.5f), 240), .8f)), .5f), .6f);
            // Two axles pass each rail joint: da-dum ... da-dum.
            var bed = Gain(LP(Noise(4.5f), 190), 1.5f); var track = Add(bed, Gain(BP(Noise(4.5f), 900, .5f), .08f)); for (float t = .1f; t < 4.4f; t += 1f) { var c = Gain(Thud(62, 18, .8f, 30), .28f); track = Add(track, Shift(c, t), Shift(Gain(Thud(70, 20, .8f, 34), .22f), t + .16f)); } Array.Resize(ref track, (int)(4.5f * SR)); Save("Loop_Train", Seam(track, .5f), .9f);
            var crack = Gain(LP(Noise(5), 260), .9f); for (int i = 0; i < 70; i++) { int at = rng.Next(0, crack.Length - 900); float g = (float)rng.NextDouble() * .5f; for (int k = 0; k < 500; k++) crack[at + k] += W() * g * Mathf.Exp(-k / 60f); } Save("Loop_Fire", Seam(crack, .6f), .6f);
            var boil = Gain(LP(Noise(3), 600), .4f); for (int i = 0; i < 90; i++) { float f = 260 + (float)rng.NextDouble() * 420, at = (float)rng.NextDouble() * 2.8f; boil = Add(boil, Shift(Gain(Gen(.07f, t => Sin(t, f * (1 + t * 6)) * Exp(t, 45)), .3f), at)); } Array.Resize(ref boil, 3 * SR); Save("Loop_Boil", Seam(boil, .4f), .45f);
            Save("Loop_Plane", Seam(Gen(4, t => { float p = t * 78; float s = (Mathf.Repeat(p, 1) - .5f) + .6f * (Mathf.Repeat(p * 2.01f, 1) - .5f); return s * (.7f + .3f * Sin(t, 13)) + .35f * Sin(t, 620 + 25 * Sin(t, .5f)); }), .5f), .8f); Save("Loop_Tank", Seam(Add(LP(Gen(3.5f, t => (Mathf.Repeat(t * 41, 1) - .5f) * (.7f + .3f * Sin(t, 6.5f)) * 2), 700), Gain(Env(BP(Noise(3.5f), 1700, 2), t => Mathf.Repeat(t * 9, 1) < .3f ? 1 : .1f), .6f)), .5f), .8f);
            // Menu: a worn music box playing a slow minor waltz through a bad speaker.
            int[] tune = { 69, 72, 76, 74, 72, 71, 69, 64, 67, 69, -1, -1, 65, 69, 72, 71, 69, 67, 64, 68, 71, 69, -1, -1 }; int[] bass = { 45, 45, 40, 45, 41, 40, 40, 45 }; float beat = .62f, total = tune.Length * beat; var song = Buf(total + 3f);
            void Note(int midi, float at, float g, float k) { if (midi < 0) return; float f = 440 * Mathf.Pow(2, (midi - 69) / 12f); int o = (int)(at * SR); for (int i = 0; i < 3 * SR && o + i < song.Length; i++) { float t = i / (float)SR, wow = 1 + .0025f * Mathf.Sin((at + t) * 3.1f); song[o + i] += g * Exp(t, k) * (Sin(t, f * wow) + .35f * Sin(t, f * 3.01f) * Exp(t, 6) + .12f * Sin(t, f * 5.4f) * Exp(t, 14)); } }
            for (int i = 0; i < tune.Length; i++) { Note(tune[i], i * beat, .5f, 2.2f); if (i % 3 == 0) Note(bass[i / 3], i * beat, .55f, 1.3f); else Note(bass[i / 3] + (i % 3 == 1 ? 12 : 15), i * beat, .16f, 3f); }
            for (int i = 0; i < 3 * SR; i++) if (i + (int)(total * SR) < song.Length) song[i] += song[i + (int)(total * SR)]; Array.Resize(ref song, (int)(total * SR)); Save("Loop_Menu", Add(LP(HP(song, 180), 3200), Gain(HP(Noise(total), 3000), .008f)), .7f);
        }
    }
}
