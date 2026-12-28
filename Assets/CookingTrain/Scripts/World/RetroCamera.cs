using UnityEngine;
using UnityEngine.UI;

namespace CookingTrain
{
    /// <summary>Draws the game at a tiny resolution, then blows it up with dithering and frost for the PS1 look.</summary>
    [DefaultExecutionOrder(200)]
    public class RetroCamera : MonoBehaviour
    {
        public static RetroCamera I { get; private set; }
        public Camera Cam { get; private set; }
        RawImage view; Material mat; RenderTexture rt; float frost, hurt, fade;
        public float HurtFlash { set => hurt = Mathf.Max(hurt, value); }
        /// <summary>1 is fully black, used while the crew sleeps.</summary>
        public float FadeTarget { get; set; }

        void Awake()
        {
            I = this; Cam = GetComponent<Camera>();
            var c = new GameObject("Screen", typeof(Canvas)); c.transform.SetParent(transform.parent, false);
            var canvas = c.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = -100;
            var img = new GameObject("View", typeof(RawImage)); img.transform.SetParent(c.transform, false);
            view = img.GetComponent<RawImage>(); view.raycastTarget = false;
            var r = view.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            view.material = mat = new Material(GameAssets.I.retroUi);
            Resize();
        }

        void Resize()
        {
            int h = Mathf.Clamp(SaveData.Current.pixelHeight, 180, 1080), w = Mathf.Max(64, Mathf.RoundToInt(h * (Screen.width / (float)Mathf.Max(1, Screen.height))));
            if (rt != null && rt.width == w && rt.height == h) return;
            if (rt != null) { Cam.targetTexture = null; rt.Release(); Destroy(rt); }
            rt = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR) { filterMode = FilterMode.Point, name = "RetroView" };
            Cam.targetTexture = rt; view.texture = rt;
            Shader.SetGlobalVector("_PsxSnapRes", new Vector4(w * .5f, h * .5f, 0, 0));
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Free camera for test pictures: place, direction and field of view.</summary>
        public static (Vector3 at, Quaternion look, float fov)? TestPose; bool posed;
        void Pose() { bool on = TestPose != null; if (on != posed) { posed = on; foreach (Transform t in Cam.transform) t.localScale = on ? Vector3.zero : Vector3.one; } if (on) { var p = TestPose.Value; Cam.transform.SetPositionAndRotation(p.at, p.look); Cam.fieldOfView = p.fov > 0 ? p.fov : 70; } }
#endif

        void LateUpdate()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Pose();
#endif
            Resize();
            PsxLighting.Upload(Cam.transform.position);
            var p = PlayerCharacter.Local; float dt = Time.deltaTime;
            float cold = p != null && !UIManager.CameraTaken ? Mathf.InverseLerp(82f, 8f, p.Warmth.Value) : 0f;
            frost = Mathf.Lerp(frost, cold, dt * 3f); hurt = Mathf.MoveTowards(hurt, 0, dt * 1.6f); fade = Mathf.MoveTowards(fade, FadeTarget, dt * 1.2f);
            mat.SetVector("_Res", new Vector4(rt.width, rt.height, 1f / rt.width, 1f / rt.height));
            mat.SetFloat("_Frost", frost); mat.SetFloat("_Hurt", hurt); mat.SetFloat("_Fade", fade);
            mat.SetFloat("_Grey", p != null && !UIManager.CameraTaken && p.IsOut ? .85f : 0f);
        }

        void OnDestroy() { if (I == this) I = null; if (rt != null) rt.Release(); if (mat) Destroy(mat); }
    }
}
