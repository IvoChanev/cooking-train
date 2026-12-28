using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace CookingTrain.EditorTools
{
    /// <summary>Reads the reduced scans and people in Art/Models. They were made from CC0 sources, see CREDITS.md.</summary>
    public class ModelBytes
    {
        public const string Dir = "Assets/CookingTrain/Art/Models/";
        public class Part { public string mat; public Vector3[] v, n; public Vector2[] uv; public Color32[] c; public int[] t; public BoneWeight[] w; }
        public struct Bone { public string name; public int parent; public Vector3 pos; }
        public Bone[] bones; public Part[] parts;
        static readonly Dictionary<string, ModelBytes> cache = new();
        public static void Forget() => cache.Clear();

        public static ModelBytes Load(string name)
        {
            if (cache.TryGetValue(name, out var m)) return m; string f = Dir + name + ".bytes"; if (!File.Exists(f)) throw new Exception("Missing model " + f);
            using var r = new BinaryReader(File.OpenRead(f)); if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "CTM2") throw new Exception("Not a model: " + f);
            string S() { int n = r.ReadInt32(); return Encoding.ASCII.GetString(r.ReadBytes(n)); } Vector3 V() => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            m = new ModelBytes { bones = new Bone[r.ReadInt32()] }; for (int i = 0; i < m.bones.Length; i++) m.bones[i] = new Bone { name = S(), parent = r.ReadInt32(), pos = V() };
            m.parts = new Part[r.ReadInt32()];
            for (int k = 0; k < m.parts.Length; k++)
            {
                var p = new Part { mat = S() }; int n = r.ReadInt32(), t = r.ReadInt32(); p.v = new Vector3[n]; p.n = new Vector3[n]; p.uv = new Vector2[n]; p.c = new Color32[n]; p.t = new int[t];
                for (int i = 0; i < n; i++) { p.v[i] = V(); p.n[i] = V(); p.uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); p.c[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte()); }
                for (int i = 0; i < t; i++) p.t[i] = r.ReadInt32();
                if (m.bones.Length > 0) { p.w = new BoneWeight[n]; for (int i = 0; i < n; i++) { var b = r.ReadBytes(8); float s = Mathf.Max(1, b[4] + b[5] + b[6] + b[7]); p.w[i] = new BoneWeight { boneIndex0 = b[0], boneIndex1 = b[1], boneIndex2 = b[2], boneIndex3 = b[3], weight0 = b[4] / s, weight1 = b[5] / s, weight2 = b[6] / s, weight3 = b[7] / s }; } }
                m.parts[k] = p;
            }
            return cache[name] = m;
        }
    }
}
