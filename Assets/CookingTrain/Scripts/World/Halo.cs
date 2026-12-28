using UnityEngine;

namespace CookingTrain
{
    /// <summary>The soft ball of light that a lamp makes in falling snow and haze.</summary>
    public class Halo : MonoBehaviour
    {
        public float size = 1f, strength = 1f; public Color color = new(1f, .75f, .45f); public PsxLight follow; [Tooltip("Carriage it can be seen from, or -1 for outdoors")] public int car = -1;
        static Mesh quad; Transform t; MeshRenderer r; MaterialPropertyBlock b; static readonly int Tint = Shader.PropertyToID("_Tint");
        void Awake()
        {
            if (quad == null) { quad = new Mesh { vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f) }, uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }, colors = new[] { Color.white, Color.white, Color.white, Color.white }, triangles = new[] { 0, 2, 1, 1, 2, 3 } }; }
            t = new GameObject("Glow").transform; t.SetParent(transform, false); t.gameObject.AddComponent<MeshFilter>().sharedMesh = quad; r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = GameAssets.I.particleHalo; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; b = new MaterialPropertyBlock();
        }
        void LateUpdate()
        {
            if (RetroCamera.I == null) return; var c = RetroCamera.I.Cam.transform; float d = (c.position - transform.position).magnitude; bool see = (car < 0 || TrainLayout.CarAt(c.position) == car || d > 4f) && d < 130f; if (r.enabled != see) r.enabled = see; if (!see) return;
            float k = strength * (follow != null ? Mathf.Clamp01(follow.Current / Mathf.Max(.1f, follow.intensity)) * Mathf.Clamp01(follow.intensity) : 1f); float up = transform.lossyScale.x; t.position = transform.position + (c.position - transform.position).normalized * Mathf.Min(Mathf.Min(size * .4f, .45f), d * .5f); t.rotation = c.rotation; t.localScale = Vector3.one * (size * (1f + d * .012f) / Mathf.Max(.01f, up)); b.SetColor(Tint, color * k * Mathf.Clamp01(d - .4f)); r.SetPropertyBlock(b);
        }
    }
}
