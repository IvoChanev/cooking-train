using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CookingTrain.EditorTools
{
    /// <summary>Assembles low-poly meshes out of boxes, tubes and lumps, one submesh per material.</summary>
    public class MeshKit
    {
        class Sub { public List<Vector3> v = new(), n = new(); public List<Vector2> uv = new(); public List<Color> c = new(); public List<int> t = new(); }
        readonly Dictionary<Material, Sub> subs = new(); readonly List<Material> order = new();
        /// <summary>Texture repeats per metre for each material.</summary>
        public static readonly Dictionary<Material, float> Tiling = new();
        public Matrix4x4 M = Matrix4x4.identity; public Color Tint = Color.white; public float Cell = 1f;
        public bool Empty => order.Count == 0;

        Sub For(Material m) { if (!subs.TryGetValue(m, out var s)) { subs[m] = s = new Sub(); order.Add(m); } return s; }
        public MeshKit At(Vector3 p, Vector3 euler = default, float scale = 1f) { M = Matrix4x4.TRS(p, Quaternion.Euler(euler), Vector3.one * scale); return this; }
        public MeshKit Home() { M = Matrix4x4.identity; return this; }

        /// <summary>Grid quad from a corner along two edges. UVs are in metres times the material tiling, or 0..1 when fit is set.</summary>
        public void Quad(Vector3 o, Vector3 a, Vector3 b, Material m, bool fit = false, Vector2 uv0 = default)
        {
            var s = For(m); int nx = Mathf.Clamp(Mathf.CeilToInt(a.magnitude / Cell - .01f), 1, 24), ny = Mathf.Clamp(Mathf.CeilToInt(b.magnitude / Cell - .01f), 1, 24);
            float k = Tiling.TryGetValue(m, out var q) ? q : 1f; var n = M.MultiplyVector(Vector3.Cross(b, a)).normalized; int start = s.v.Count;
            for (int y = 0; y <= ny; y++) for (int x = 0; x <= nx; x++)
            {
                float fx = x / (float)nx, fy = y / (float)ny; s.v.Add(M.MultiplyPoint3x4(o + a * fx + b * fy)); s.n.Add(n); s.c.Add(Tint);
                s.uv.Add(fit ? new Vector2(fx, fy) : uv0 + new Vector2(fx * a.magnitude, fy * b.magnitude) * k);
            }
            for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++) { int i = start + y * (nx + 1) + x; s.t.AddRange(new[] { i, i + nx + 1, i + 1, i + 1, i + nx + 1, i + nx + 2 }); }
        }

        /// <summary>One four-cornered patch with its own piece of a picture. Corners: bottom left, bottom right, top left, top right.</summary>
        public void Patch(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect uv, Material m)
        {
            var s = For(m); int i = s.v.Count; var n = M.MultiplyVector(Vector3.Cross(c - a, b - a)).normalized; if (n.y < 0) n = -n; foreach (var p in new[] { a, b, c, d }) { s.v.Add(M.MultiplyPoint3x4(p)); s.n.Add(n); s.c.Add(Tint); } s.uv.AddRange(new[] { uv.min, new Vector2(uv.xMax, uv.yMin), new Vector2(uv.xMin, uv.yMax), uv.max }); s.t.AddRange(new[] { i, i + 2, i + 1, i + 1, i + 2, i + 3 });
        }

        /// <summary>faces: any of L R D U B F (left, right, down, up, back, front). Empty means all six.</summary>
        public void Box(Vector3 c, Vector3 size, Material m, string faces = "", bool fit = false)
        {
            var h = size * .5f; Vector3 X = Vector3.right * size.x, Y = Vector3.up * size.y, Z = Vector3.forward * size.z; var l = c - h; bool all = faces == "";
            Vector2 U(float a, float b) { float k = Tiling.TryGetValue(m, out var q) ? q : 1f; return fit ? default : new Vector2(a * k % 1f, b * k % 1f); }
            if (all || faces.Contains('B')) Quad(l, X, Y, m, fit, U(l.x, l.y));
            if (all || faces.Contains('F')) Quad(l + Z + X, -X, Y, m, fit, U(-l.x, l.y));
            if (all || faces.Contains('L')) Quad(l + Z, -Z, Y, m, fit, U(-l.z, l.y));
            if (all || faces.Contains('R')) Quad(l + X, Z, Y, m, fit, U(l.z, l.y));
            if (all || faces.Contains('U')) Quad(l + Y, X, Z, m, fit, U(l.x, l.z));
            if (all || faces.Contains('D')) Quad(l + Z, X, -Z, m, fit, U(l.x, -l.z));
        }

        /// <summary>Tube along local +Y, from c, with radius r0 at the bottom and r1 at the top.</summary>
        public void Tube(Vector3 c, float r0, float r1, float height, int sides, Material m, Vector3 euler = default, bool caps = true, bool smooth = true)
        {
            var keep = M; M = keep * Matrix4x4.TRS(c, Quaternion.Euler(euler), Vector3.one); var s = For(m); float k = Tiling.TryGetValue(m, out var q) ? q : 1f; int start = s.v.Count;
            int rings = Mathf.Clamp(Mathf.CeilToInt(height / Mathf.Max(Cell, .4f) - .01f), 1, 12); float girth = Mathf.Max(1f, Mathf.Round(Mathf.PI * (r0 + r1) * k));
            for (int y = 0; y <= rings; y++) for (int x = 0; x <= sides; x++)
            {
                float f = y / (float)rings, a = x / (float)sides * Mathf.PI * 2, r = Mathf.Lerp(r0, r1, f); var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                s.v.Add(M.MultiplyPoint3x4(d * r + Vector3.up * (height * f))); s.n.Add(M.MultiplyVector(d + Vector3.up * ((r0 - r1) / Mathf.Max(height, .01f))).normalized); s.uv.Add(new Vector2(x / (float)sides * girth, f * height * k)); s.c.Add(Tint);
            }
            for (int y = 0; y < rings; y++) for (int x = 0; x < sides; x++) { int i = start + y * (sides + 1) + x; s.t.AddRange(new[] { i, i + sides + 1, i + 1, i + 1, i + sides + 1, i + sides + 2 }); }
            if (caps) { Disc(Vector3.up * height, r1, sides, m, true); Disc(Vector3.zero, r0, sides, m, false); }
            M = keep;
        }

        public void Disc(Vector3 c, float r, int sides, Material m, bool up, bool fit = false)
        {
            if (r < .001f) return; var s = For(m); int start = s.v.Count; float k = Tiling.TryGetValue(m, out var q) ? q : 1f; var n = M.MultiplyVector(up ? Vector3.up : Vector3.down).normalized;
            s.v.Add(M.MultiplyPoint3x4(c)); s.n.Add(n); s.uv.Add(Vector2.one * .5f); s.c.Add(Tint);
            for (int x = 0; x <= sides; x++) { float a = x / (float)sides * Mathf.PI * 2; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); s.v.Add(M.MultiplyPoint3x4(c + d * r)); s.n.Add(n); s.uv.Add(new Vector2(.5f + d.x * (fit ? .5f : r * k), .5f + d.z * (fit ? .5f : r * k))); s.c.Add(Tint); }
            for (int x = 0; x < sides; x++) { if (up) s.t.AddRange(new[] { start, start + x + 2, start + x + 1 }); else s.t.AddRange(new[] { start, start + x + 1, start + x + 2 }); }
        }

        /// <summary>Lumpy ball: potatoes, coal, heads of cabbage, snow piles.</summary>
        public void Lump(Vector3 c, Vector3 r, Material m, int seed, float rough = .15f, int sides = 6, int rings = 4, bool half = false)
        {
            var s = For(m); int start = s.v.Count; var rng = new System.Random(seed); float k = Tiling.TryGetValue(m, out var q) ? q : 1f; var pts = new Vector3[(rings + 1) * (sides + 1)];
            for (int y = 0; y <= rings; y++) for (int x = 0; x <= sides; x++)
            {
                float b = Mathf.Lerp(half ? 0 : -90, 90, y / (float)rings) * Mathf.Deg2Rad, a = x / (float)sides * Mathf.PI * 2; float w = 1 + (float)(rng.NextDouble() * 2 - 1) * rough;
                var p = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b)) * w;
                if (x == sides) p = pts[y * (sides + 1)]; if (y == 0 && !half || y == rings) p = new Vector3(0, y == 0 ? -1 : 1, 0); pts[y * (sides + 1) + x] = p;
                s.v.Add(M.MultiplyPoint3x4(c + Vector3.Scale(p, r))); s.n.Add(M.MultiplyVector(new Vector3(p.x / r.x, p.y / r.y, p.z / r.z)).normalized); s.uv.Add(new Vector2(x / (float)sides * Mathf.Max(1, Mathf.Round(r.x * 4 * k)), y / (float)rings * Mathf.Max(1, Mathf.Round(r.y * 3 * k)))); s.c.Add(Tint);
            }
            for (int y = 0; y < rings; y++) for (int x = 0; x < sides; x++) { int i = start + y * (sides + 1) + x; s.t.AddRange(new[] { i, i + sides + 1, i + 1, i + 1, i + sides + 1, i + sides + 2 }); }
        }

        /// <summary>Wall in the plane of edge a (horizontal) and up, with rectangular holes given in wall coordinates.</summary>
        public void Wall(Vector3 o, Vector3 a, float height, float thick, Material outside, Material inside, params Rect[] holes)
        {
            float len = a.magnitude; var dir = a / len; var nrm = Vector3.Cross(Vector3.up, dir);
            var xs = new SortedSet<float> { 0, len }; var ys = new SortedSet<float> { 0, height };
            foreach (var h in holes) { xs.Add(h.xMin); xs.Add(h.xMax); ys.Add(h.yMin); ys.Add(h.yMax); }
            var X = xs.ToArray(); var Y = ys.ToArray(); var up = Vector3.up;
            for (int i = 0; i < X.Length - 1; i++) for (int j = 0; j < Y.Length - 1; j++)
            {
                var mid = new Vector2((X[i] + X[i + 1]) / 2, (Y[j] + Y[j + 1]) / 2); if (holes.Any(h => h.Contains(mid))) continue;
                var p = o + dir * X[i] + up * Y[j]; var w = dir * (X[i + 1] - X[i]); var hgt = up * (Y[j + 1] - Y[j]);
                float ko = Tiling.TryGetValue(outside, out var q) ? q : 1, ki = Tiling.TryGetValue(inside, out var q2) ? q2 : 1;
                Quad(p + nrm * thick, w, hgt, outside, false, new Vector2(X[i] * ko, Y[j] * ko)); Quad(p + w, -w, hgt, inside, false, new Vector2(-X[i + 1] * ki, Y[j] * ki));
            }
            foreach (var h in holes)
            {
                var p = o + dir * h.xMin + up * h.yMin; Vector3 w = dir * h.width, hg = up * h.height, t = nrm * thick;
                Quad(p + t, -t, hg, inside); Quad(p + w, t, hg, inside); Quad(p + hg, w, t, inside); if (h.yMin > .01f) Quad(p + t, w, -t, inside);
            }
        }

        /// <summary>Adds a scanned model at the current matrix. Parts are looked up as m_name, m_name_1 and so on, unless named here.</summary>
        public void Scan(string model, Func<string, Material> mat, params string[] names)
        {
            foreach (var p in ModelBytes.Load(model).parts)
            {
                bool plain = int.TryParse(p.mat, out int k); string n = plain ? k < names.Length && names[k] != null ? names[k] : "m_" + model + (k > 0 ? "_" + k : "") : p.mat; if (n == "") continue;
                var s = For(mat(n)); int o = s.v.Count; bool flip = M.determinant < 0;
                for (int i = 0; i < p.v.Length; i++) { s.v.Add(M.MultiplyPoint3x4(p.v[i])); s.n.Add(M.MultiplyVector(p.n[i]).normalized); s.uv.Add(p.uv[i]); s.c.Add((Color)p.c[i] * Tint); }
                for (int i = 0; i < p.t.Length; i += 3) { s.t.Add(o + p.t[i]); s.t.Add(o + p.t[i + (flip ? 2 : 1)]); s.t.Add(o + p.t[i + (flip ? 1 : 2)]); }
            }
        }

        /// <summary>Skin between rows of points, all the same length. Texture runs in metres along and across. Normals are smoothed over the surface.</summary>
        public void Loft(IReadOnlyList<Vector3[]> rows, Material m, bool closed = false, bool flip = false, float tile = 0)
        {
            var s = For(m); float k = tile > 0 ? tile : Tiling.TryGetValue(m, out var q) ? q : 1f; int R = rows.Count, C = rows[0].Length, W = closed ? C + 1 : C, start = s.v.Count; var n = new Vector3[R * W]; Vector3 P(int r, int c) => rows[r][c % C];
            for (int r = 0; r < R - 1; r++) for (int c = 0; c < W - 1; c++) { var a = P(r, c); var b = P(r, c + 1); var d = P(r + 1, c); var e = P(r + 1, c + 1); var fn = Vector3.Cross(e - a, b - d); if (flip) fn = -fn; foreach (var i in new[] { r * W + c, r * W + c + 1, (r + 1) * W + c, (r + 1) * W + c + 1 }) n[i] += fn; }
            if (closed) for (int r = 0; r < R; r++) { var j = n[r * W] + n[r * W + W - 1]; n[r * W] = n[r * W + W - 1] = j; }
            var v = new float[W]; for (int r = 0; r < R; r++) { float u = 0; for (int c = 0; c < W; c++) { if (c > 0) u += (P(r, c) - P(r, c - 1)).magnitude; if (r > 0) v[c] += (P(r, c) - P(r - 1, c)).magnitude; s.v.Add(M.MultiplyPoint3x4(P(r, c))); s.n.Add(M.MultiplyVector(n[r * W + c]).normalized); s.uv.Add(new Vector2(u, v[c]) * k); s.c.Add(Tint); } }
            for (int r = 0; r < R - 1; r++) for (int c = 0; c < W - 1; c++) { int i = start + r * W + c; if (flip) s.t.AddRange(new[] { i, i + 1, i + W, i + 1, i + W + 1, i + W }); else s.t.AddRange(new[] { i, i + W, i + 1, i + 1, i + W, i + W + 1 }); }
        }

        /// <summary>Spins an outline (radius, height) about local +Y. Give the outline outside first and then back up the inside, and the walls have real thickness.</summary>
        public void Lathe(Vector3 c, int sides, Material m, Vector3 euler, params Vector2[] outline)
        {
            var keep = M; M = keep * Matrix4x4.TRS(c, Quaternion.Euler(euler), Vector3.one); var rows = new List<Vector3[]>();
            foreach (var o in outline) { var row = new Vector3[sides]; for (int i = 0; i < sides; i++) { float a = i / (float)sides * Mathf.PI * 2; row[i] = new Vector3(Mathf.Cos(a) * o.x, o.y, Mathf.Sin(a) * o.x); } rows.Add(row); }
            // Sharp corners in the outline get their own seam so they stay crisp.
            var part = new List<Vector3[]> { rows[0] }; for (int i = 1; i < rows.Count; i++) { part.Add(rows[i]); bool last = i == rows.Count - 1; if (last || Vector2.Angle(outline[i] - outline[i - 1], outline[i + 1] - outline[i]) > 38f) { Loft(part, m, true); part = new List<Vector3[]> { rows[i] }; } }
            M = keep;
        }

        /// <summary>Bent pipe or cable through points.</summary>
        public void Pipe(float r, int sides, Material m, params Vector3[] pts)
        {
            var rows = new List<Vector3[]>(); for (int i = 0; i < pts.Length; i++) { var d = ((i < pts.Length - 1 ? pts[i + 1] - pts[i] : Vector3.zero) + (i > 0 ? pts[i] - pts[i - 1] : Vector3.zero)).normalized; var a = Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up).normalized; var b = Vector3.Cross(d, a); var row = new Vector3[sides]; for (int k = 0; k < sides; k++) { float t = -k / (float)sides * Mathf.PI * 2; row[k] = pts[i] + (a * Mathf.Cos(t) + b * Mathf.Sin(t)) * r; } rows.Add(row); }
            Loft(rows, m, true, true);
        }

        /// <summary>Box with its long edges knocked off, so it catches light like something made rather than drawn.</summary>
        public void Bevel(Vector3 c, Vector3 size, float b, Material m, bool alongX = false)
        {
            var keep = M; if (alongX) { M = keep * Matrix4x4.TRS(c, Quaternion.Euler(0, 90, 0), Vector3.one); size = new Vector3(size.z, size.y, size.x); } else M = keep * Matrix4x4.Translate(c);
            float x = size.x / 2, y = size.y / 2, z = size.z / 2; var o = new[] { new Vector2(x, -y + b), new Vector2(x, y - b), new Vector2(x - b, y), new Vector2(-x + b, y), new Vector2(-x, y - b), new Vector2(-x, -y + b), new Vector2(-x + b, -y), new Vector2(x - b, -y) };
            for (int i = 0; i < 8; i++) { var p = o[i]; var q = o[(i + 1) % 8]; Quad(new Vector3(q.x, q.y, -z), (Vector3)(p - q), new Vector3(0, 0, 2 * z), m); }
            foreach (var s in new[] { -1f, 1f }) { var sub = For(m); int st = sub.v.Count; float k = Tiling.TryGetValue(m, out var t) ? t : 1f; for (int i = 0; i < 8; i++) { sub.v.Add(M.MultiplyPoint3x4(new Vector3(o[i].x, o[i].y, s * z))); sub.n.Add(M.MultiplyVector(new Vector3(0, 0, s)).normalized); sub.uv.Add(o[i] * k); sub.c.Add(Tint); } for (int i = 1; i < 7; i++) sub.t.AddRange(s > 0 ? new[] { st, st + i, st + i + 1 } : new[] { st, st + i + 1, st + i }); }
            M = keep;
        }

        public Mesh Build(string name, out Material[] mats)
        {
            var m = new Mesh { name = name, indexFormat = subs.Values.Sum(s => s.v.Count) > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(order.SelectMany(o => subs[o].v).ToList()); m.SetNormals(order.SelectMany(o => subs[o].n).ToList()); m.SetUVs(0, order.SelectMany(o => subs[o].uv).ToList()); m.SetColors(order.SelectMany(o => subs[o].c).ToList());
            m.subMeshCount = order.Count; int off = 0;
            for (int i = 0; i < order.Count; i++) { m.SetTriangles(subs[order[i]].t.Select(x => x + off).ToList(), i); off += subs[order[i]].v.Count; }
            m.RecalculateBounds(); mats = order.ToArray(); return m;
        }
    }
}
