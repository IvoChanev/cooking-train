using UnityEngine;

namespace CookingTrain
{
    /// <summary>Paint or chalk on something in the world. Reads from the side its local -Z faces.</summary>
    [RequireComponent(typeof(TextMesh))]
    public class WorldText : MonoBehaviour
    {
        public bool print; [Range(0, 1)] public float glow; Material mat; TextMesh text; bool ready;
        public string Text { get => Mesh.text; set { if (Mesh.text != value) Mesh.text = value; } }
        public Color Color { set => Mesh.color = value; }
        TextMesh Mesh { get { if (!ready) Setup(); return text; } }
        void Awake() { if (!ready) Setup(); }
        void Setup() { ready = true; text = GetComponent<TextMesh>(); var a = GameAssets.I; text.font = print ? a.printFont : a.deviceFont; mat = new Material(a.worldText); mat.SetFloat("_Glow", glow); var r = GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; Sheet(text.font); Font.textureRebuilt += Sheet; }
        void Sheet(Font f) { if (mat != null && f == text.font) mat.mainTexture = f.material.mainTexture; }
        void OnDestroy() { Font.textureRebuilt -= Sheet; if (mat) Destroy(mat); }
    }
}
