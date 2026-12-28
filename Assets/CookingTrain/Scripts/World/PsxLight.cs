using System.Collections.Generic;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>
    /// Point light for the PSX shaders. Lights that belong to a carriage only light the inside of that carriage,
    /// so lamps never bleed through walls.
    /// </summary>
    public class PsxLight : MonoBehaviour
    {
        public static readonly List<PsxLight> All = new();
        public Color color = new(1f, .7f, .4f);
        public float intensity = 1.5f, range = 6f, flicker = .1f;
        [Tooltip("Carriage index, or -1 for an outdoor light")] public int car = -1;
        float seed;
        void OnEnable() { All.Add(this); seed = Random.value * 100f; }
        void OnDisable() => All.Remove(this);
        public float Current => intensity * (1f - flicker * Mathf.PerlinNoise(Time.time * 7f, seed) * 1.6f);
    }

    /// <summary>Sends lights and carriage bounds to the shaders each frame.</summary>
    public static class PsxLighting
    {
        const int Max = 16; static float indoor;
        static readonly Vector4[] pos = new Vector4[Max], col = new Vector4[Max];
        static readonly Vector4[] carMin = new Vector4[TrainLayout.CarCount], carMax = new Vector4[TrainLayout.CarCount], carAmb = new Vector4[TrainLayout.CarCount];
        static readonly List<(float score, PsxLight l)> order = new();
        static readonly int Pos = Shader.PropertyToID("_PsxLightPos"), Col = Shader.PropertyToID("_PsxLightCol"), N = Shader.PropertyToID("_PsxLightCount"),
            CMin = Shader.PropertyToID("_PsxCarMin"), CMax = Shader.PropertyToID("_PsxCarMax"), CAmb = Shader.PropertyToID("_PsxCarAmbient"), Indoor = Shader.PropertyToID("_PsxIndoor");

        public static void Upload(Vector3 eye)
        {
            order.Clear();
            foreach (var l in PsxLight.All) order.Add(((l.transform.position - eye).sqrMagnitude / Mathf.Max(.2f, l.range * l.intensity), l));
            order.Sort((a, b) => a.score.CompareTo(b.score));
            int n = Mathf.Min(Max, order.Count);
            for (int i = 0; i < n; i++)
            {
                var l = order[i].l; var p = l.transform.position; var c = l.color.linear * l.Current;
                pos[i] = new Vector4(p.x, p.y, p.z, l.range); col[i] = new Vector4(c.r, c.g, c.b, l.car);
            }
            for (int c = 0; c < TrainLayout.CarCount; c++)
            {
                carMin[c] = new Vector4(-TrainLayout.HalfW - .02f, TrainLayout.FloorY - .02f, TrainLayout.CarZ0[c] - .02f);
                carMax[c] = new Vector4(TrainLayout.HalfW + .02f, TrainLayout.CeilY + .02f, TrainLayout.CarZ1[c] + .02f);
                // Interiors turn from amber to dead blue as they freeze.
                float warm = GameManager.I != null && GameManager.I.IsSpawned ? Mathf.InverseLerp(-15f, 16f, GameManager.I.Temp(c)) : .8f;
                Color a = Color.Lerp(new Color(.19f, .25f, .35f), new Color(.43f, .35f, .28f), warm);
                carAmb[c] = a.linear * 1.1f;
            }
            indoor = Mathf.MoveTowards(indoor, TrainLayout.CarAt(eye) >= 0 ? 1 : 0, Time.unscaledDeltaTime * 4f); Shader.SetGlobalFloat(Indoor, indoor);
            Shader.SetGlobalVectorArray(Pos, pos); Shader.SetGlobalVectorArray(Col, col); Shader.SetGlobalFloat(N, n);
            Shader.SetGlobalVectorArray(CMin, carMin); Shader.SetGlobalVectorArray(CMax, carMax); Shader.SetGlobalVectorArray(CAmb, carAmb);
        }
    }

    public static class PsxProps
    {
        static readonly int Emission = Shader.PropertyToID("_Emission"), Tint = Shader.PropertyToID("_Color");
        static MaterialPropertyBlock b;
        public static void SetEmission(Renderer r, Color c) { if (r == null) return; b ??= new MaterialPropertyBlock(); r.GetPropertyBlock(b); b.SetColor(Emission, c); r.SetPropertyBlock(b); }
        public static void SetTint(Renderer r, Color c, int slot) { b ??= new MaterialPropertyBlock(); r.GetPropertyBlock(b, slot); b.SetColor(Tint, c); r.SetPropertyBlock(b, slot); }
    }
}
