using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CookingTrain
{
    /// <summary>Small helpers for building the interface in code.</summary>
    public static class Ui
    {
        public static readonly Color Ink = new(.13f, .10f, .08f), Paper = new(.85f, .77f, .61f), PaperDim = new(.62f, .56f, .45f), Bone = new(.93f, .90f, .82f),
            Ember = new(.91f, .36f, .13f), Frost = new(.62f, .78f, .88f), Blood = new(.76f, .17f, .13f), Soot = new(.06f, .055f, .055f, .86f), Moss = new(.45f, .58f, .32f);
        public static readonly Color[] RarityColors = { new(.42f, .38f, .32f), new(.24f, .42f, .30f), new(.18f, .33f, .55f), new(.72f, .28f, .08f) };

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
        public static RawImage PaperBox(RectTransform r, bool hit = false)
        {
            var i = r.gameObject.AddComponent<RawImage>(); i.texture = GameAssets.I.paper; i.raycastTarget = hit; i.uvRect = new Rect(0, 0, Mathf.Max(.2f, r.sizeDelta.x / 512f), Mathf.Max(.2f, r.sizeDelta.y / 512f)); return i;
        }
        public static Text Label(Transform parent, string s, int size, Color c, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, TextAnchor align = TextAnchor.UpperLeft, bool display = false)
        {
            var t = Node("Text", parent, anchor, pivot, pos, box).gameObject.AddComponent<Text>();
            t.font = display ? GameAssets.I.displayFont : GameAssets.I.bodyFont; t.fontSize = size; t.color = c; t.text = s; t.alignment = align; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.lineSpacing = display ? 1f : .86f; return t;
        }
        public static Text Shadow(this Text t) { var s = t.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, .85f); s.effectDistance = new Vector2(2, -2); return t; }

        public static UiButton Button(Transform parent, string s, int size, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, Action click, bool onPaper = false)
        {
            var r = Node(s, parent, anchor, pivot, pos, box); var bg = Box(r, onPaper ? new Color(.13f, .10f, .08f, .10f) : new Color(1, 1, 1, .0f), true);
            var t = Label(r, s, size, onPaper ? Ink : Bone, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(14, 0), new Vector2(box.x - 24, box.y), TextAnchor.MiddleLeft);
            var bar = Box(Node("Bar", r, new Vector2(0, .5f), new Vector2(0, .5f), Vector2.zero, new Vector2(4, box.y - 10)), Ember);
            var b = r.gameObject.AddComponent<UiButton>(); b.Setup(bg, t, bar, click, onPaper); return b;
        }

        public static InputField Field(Transform parent, string value, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, int limit)
        {
            var r = Node("Field", parent, anchor, pivot, pos, box); var bg = Box(r, new Color(1, 1, 1, .35f), true);
            var t = Label(r, value, 28, Ink, Vector2.zero, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero, TextAnchor.MiddleLeft); var tr = t.rectTransform; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(10, 2); tr.offsetMax = new Vector2(-10, -2); t.supportRichText = false;
            var f = r.gameObject.AddComponent<InputField>(); f.targetGraphic = bg; f.textComponent = t; f.characterLimit = limit; f.text = value; f.caretWidth = 3; f.customCaretColor = true; f.caretColor = Ember; f.selectionColor = new Color(.9f, .4f, .15f, .4f); return f;
        }

        public static Slider Slide(Transform parent, float min, float max, float value, Vector2 pos, Vector2 box, Action<float> changed)
        {
            var r = Node("Slider", parent, new Vector2(0, 1), new Vector2(0, 1), pos, box); Box(r, new Color(.13f, .10f, .08f, .22f), true);
            var fill = Fill("Fill", r); Box(fill, new Color(.13f, .10f, .08f, .55f));
            var area = Fill("Area", r); var h = Node("Handle", area, Vector2.zero, new Vector2(.5f, .5f), Vector2.zero, new Vector2(12, 8)); var hi = Box(h, Ember, true);
            var s = r.gameObject.AddComponent<Slider>(); s.fillRect = fill; s.handleRect = h; s.targetGraphic = hi; s.minValue = min; s.maxValue = max; s.value = value; s.onValueChanged.AddListener(v => changed(v)); return s;
        }
    }

    /// <summary>A segmented meter.</summary>
    public class Meter
    {
        public readonly RectTransform Root; readonly Image[] cells; readonly Text label;
        public Meter(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, int count, float cell, float height, Color text)
        {
            Root = Ui.Node(name, parent, anchor, pivot, pos, new Vector2(count * cell, height + 20));
            label = Ui.Label(Root, name, 20, text, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(count * cell + 60, 20)).Shadow();
            cells = new Image[count];
            for (int i = 0; i < count; i++) cells[i] = Ui.Box(Ui.Node("Cell", Root, Vector2.zero, Vector2.zero, new Vector2(i * cell, 0), new Vector2(cell - 2, height)), text);
        }
        public void Set(float f, Color c, string text = null)
        {
            int on = Mathf.CeilToInt(Mathf.Clamp01(f) * cells.Length - .001f);
            for (int i = 0; i < cells.Length; i++) cells[i].color = i < on ? c : new Color(0, 0, 0, .55f);
            if (text != null && label.text != text) label.text = text;
        }
    }
}
