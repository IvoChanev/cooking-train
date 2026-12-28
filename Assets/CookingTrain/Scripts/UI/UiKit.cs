using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CookingTrain
{
    /// <summary>Small helpers for building the interface in code. The pictures are painted at 1.5 times their size here.</summary>
    public static class Ui
    {
        public const float ArtScale = 1.5f;
        public static readonly Color Ink = new(.15f, .10f, .07f), Bone = new(.93f, .90f, .82f), BoneDim = new(.70f, .67f, .60f), Amber = new(.95f, .69f, .27f), AmberDim = new(.66f, .47f, .20f), Glass = new(.07f, .06f, .045f),
            Ember = new(.93f, .42f, .16f), Frost = new(.62f, .78f, .88f), Blood = new(.66f, .15f, .10f), Violet = new(.24f, .15f, .38f), Leaf = new(.60f, .80f, .38f);
        public static readonly Color[] RarityColors = { new(.36f, .30f, .22f), new(.20f, .38f, .24f), new(.16f, .28f, .50f), new(.62f, .20f, .08f) };
        /// <summary>Glass area inside every painted device: left, top, right, bottom.</summary>
        const float L = 84, T = 30, R = 26, B = 40;

        public static RectTransform Node(string n, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(n, typeof(RectTransform)); var r = (RectTransform)go.transform; r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size; return r;
        }
        public static RectTransform Fill(string n, Transform parent, float inset = 0)
        {
            var r = Node(n, parent, Vector2.zero, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); r.anchorMax = Vector2.one; r.offsetMin = Vector2.one * inset; r.offsetMax = -Vector2.one * inset; return r;
        }
        public static Image Box(RectTransform r, Color c, bool hit = false) { var i = r.gameObject.AddComponent<Image>(); i.color = c; i.raycastTarget = hit; return i; }
        /// <summary>A painted piece at its own size, or stretched to one that is given.</summary>
        public static Image Pic(Transform parent, string art, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2? size = null, bool hit = false)
        {
            var s = GameAssets.I.Ui(art); var i = Box(Node(art, parent, anchor, pivot, pos, size ?? s.rect.size / ArtScale), Color.white, hit); i.sprite = s; return i;
        }
        /// <summary>Paints a device and hands back the glass to write on.</summary>
        public static RectTransform Device(Transform parent, string art, Vector2 anchor, Vector2 pivot, Vector2 pos)
        {
            var d = Pic(parent, art, anchor, pivot, pos, null, true).rectTransform; var g = Fill("Glass", d); g.offsetMin = new Vector2(L, B); g.offsetMax = new Vector2(-R, -T); return g;
        }

        public static Text Label(Transform parent, string s, int size, Color c, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, TextAnchor align = TextAnchor.UpperLeft, bool print = false)
        {
            var t = Node("Text", parent, anchor, pivot, pos, box).gameObject.AddComponent<Text>();
            t.font = print ? GameAssets.I.printFont : GameAssets.I.deviceFont; t.fontSize = size; t.color = c; t.text = s; t.alignment = align; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
        }
        public static Text Shadow(this Text t) { var s = t.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, .9f); s.effectDistance = new Vector2(1.5f, -1.5f); return t; }

        public static UiButton Button(Transform parent, string s, int size, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, Action click, bool onPaper = false, string key = null)
        {
            var r = Node(s, parent, anchor, pivot, pos, box); var bg = Box(r, onPaper ? new Color(.16f, .11f, .07f, .07f) : new Color(1, 1, 1, 0), true); if (!onPaper) bg.sprite = GameAssets.I.Ui("ui_row");
            var t = Label(r, s, size, onPaper ? Ink : Amber, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(12, 0), new Vector2(box.x - 24, box.y), TextAnchor.MiddleLeft, onPaper);
            var k = key == null ? null : Label(r, key, size, Amber, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-14, 0), new Vector2(200, box.y), TextAnchor.MiddleRight, onPaper);
            var b = r.gameObject.AddComponent<UiButton>(); b.Setup(bg, t, k, click, onPaper); return b;
        }

        public static InputField Field(Transform parent, string value, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, int limit)
        {
            var r = Node("Field", parent, anchor, pivot, pos, box); var bg = Box(r, new Color(.95f, .69f, .27f, .13f), true);
            var t = Label(r, value, 25, Bone, Vector2.zero, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero, TextAnchor.MiddleLeft); var tr = t.rectTransform; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(10, 2); tr.offsetMax = new Vector2(-10, -2); t.supportRichText = false;
            var f = r.gameObject.AddComponent<InputField>(); f.targetGraphic = bg; f.textComponent = t; f.characterLimit = limit; f.text = value; f.caretWidth = 2; f.customCaretColor = true; f.caretColor = Amber; f.selectionColor = new Color(.95f, .69f, .27f, .4f); return f;
        }

        public static Slider Slide(Transform parent, float min, float max, float value, Vector2 pos, Vector2 box, Action<float> changed)
        {
            var r = Node("Slider", parent, new Vector2(0, 1), new Vector2(0, 1), pos, box); Box(r, new Color(.95f, .69f, .27f, .13f), true);
            var fill = Fill("Fill", r); Box(fill, new Color(.95f, .69f, .27f, .6f));
            var area = Fill("Area", r); var h = Node("Handle", area, Vector2.zero, new Vector2(.5f, .5f), Vector2.zero, new Vector2(8, 10)); var hi = Box(h, Bone, true);
            var s = r.gameObject.AddComponent<Slider>(); s.fillRect = fill; s.handleRect = h; s.targetGraphic = hi; s.minValue = min; s.maxValue = max; s.value = value; s.onValueChanged.AddListener(v => changed(v)); return s;
        }

        /// <summary>A key cap with its letter.</summary>
        public static Text Key(Transform parent, string k, Vector2 anchor, Vector2 pivot, Vector2 pos, float h = 28)
        {
            bool wide = k.Length > 1; var i = Pic(parent, wide ? "ui_key_wide" : "ui_key", anchor, pivot, pos, new Vector2(wide ? h * 2 : h, h)); return Label(i.transform, k, Mathf.RoundToInt(h * .66f), Bone, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, h * .07f), new Vector2(h * 2, h), TextAnchor.MiddleCenter);
        }
    }

    /// <summary>A brass gauge: painted face, optional golden sector and a needle with some weight to it.</summary>
    public class Dial
    {
        public readonly RectTransform Root; readonly RectTransform needle, sector; readonly Image arc; readonly CanvasGroup group; float at, vel;
        public Dial(Transform parent, string face, Vector2 anchor, Vector2 pivot, Vector2 pos, float size, bool light = false)
        {
            Root = Ui.Pic(parent, face, anchor, pivot, pos, new Vector2(size, size)).rectTransform; group = Root.gameObject.AddComponent<CanvasGroup>(); group.blocksRaycasts = false; var c = new Vector2(.5f, .5f);
            arc = Ui.Pic(Root, "ui_ring", c, c, Vector2.zero, new Vector2(size, size)); arc.type = Image.Type.Filled; arc.fillMethod = Image.FillMethod.Radial360; arc.fillOrigin = (int)Image.Origin360.Top; arc.fillClockwise = true; arc.color = new Color(.98f, .72f, .25f, .95f); arc.enabled = false; sector = arc.rectTransform;
            needle = Ui.Pic(Root, light ? "ui_needle_light" : "ui_needle", c, new Vector2(.5f, 12f / 72f), Vector2.zero, new Vector2(14, 72) * (size / 140f)).rectTransform;
        }
        public float Alpha { set { group.alpha = value; } get => group.alpha; }
        public bool On { set { if (Root.gameObject.activeSelf != value) Root.gameObject.SetActive(value); } }
        public void Gold(float lo, float hi) { arc.enabled = hi > lo; arc.fillAmount = (hi - lo) * 260f / 360f; sector.localRotation = Quaternion.Euler(0, 0, 130f - 260f * lo); }
        /// <summary>Moves the needle, at once or on its spring.</summary>
        public void Set(float v, bool now = false) { v = Mathf.Clamp01(v); if (now) { at = v; vel = 0; } else { float dt = Mathf.Min(Time.deltaTime, .03f); vel += ((v - at) * 90f - vel * 13f) * dt; at += vel * dt; } needle.localRotation = Quaternion.Euler(0, 0, 130f - 260f * Mathf.Clamp(at, -.03f, 1.03f)); }
    }
}
