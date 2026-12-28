using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CookingTrain
{
    public class UiButton : Selectable, IPointerClickHandler, ISubmitHandler
    {
        Image bg, bar; Text label; Action click; bool paper; Color rest;
        public Text Label => label;
        public void Setup(Image b, Text t, Image mark, Action onClick, bool onPaper) { bg = b; label = t; bar = mark; click = onClick; paper = onPaper; rest = b.color; transition = Transition.None; bar.enabled = false; }
        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (bg == null) return;
            bool hot = state is SelectionState.Highlighted or SelectionState.Selected or SelectionState.Pressed, off = state == SelectionState.Disabled;
            if (hot && !bar.enabled) AudioManager.Ui(Sfx.Hover, .25f);
            bar.enabled = hot; bg.color = hot ? (paper ? new Color(.91f, .36f, .13f, .22f) : new Color(.91f, .36f, .13f, .16f)) : rest;
            var c = paper ? Ui.Ink : Ui.Bone; c.a = off ? .4f : 1f; label.color = hot && !paper ? new Color(1f, .75f, .5f) : c;
        }
        public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Fire(); }
        public void OnSubmit(BaseEventData e) => Fire();
        void Fire() { if (!IsInteractable()) return; AudioManager.Ui(Sfx.Click); click?.Invoke(); }
    }
}
