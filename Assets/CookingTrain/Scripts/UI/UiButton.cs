using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CookingTrain
{
    /// <summary>A row on the amber screen, or a line on paper.</summary>
    public class UiButton : Selectable, IPointerClickHandler, ISubmitHandler
    {
        Image bg; Text label, key; Action click; bool paper; Color rest; bool hot;
        public Text Label => label; public Text Key => key;
        public void Setup(Image b, Text t, Text k, Action onClick, bool onPaper) { bg = b; label = t; key = k; click = onClick; paper = onPaper; rest = b.color; transition = Transition.None; DoStateTransition(SelectionState.Normal, true); }
        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (bg == null) return;
            bool now = state is SelectionState.Highlighted or SelectionState.Selected or SelectionState.Pressed, off = state == SelectionState.Disabled;
            if (now && !hot && !instant) AudioManager.Ui(Sfx.Hover, .3f); hot = now;
            bg.color = hot ? (paper ? new Color(.16f, .11f, .07f, .22f) : Color.white) : rest;
            var c = paper ? Ui.Ink : hot ? Ui.Glass : Ui.Amber; c.a = off ? .38f : 1f; label.color = c; if (key != null) key.color = c;
        }
        public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Fire(); }
        public void OnSubmit(BaseEventData e) => Fire();
        void Fire() { if (!IsInteractable()) return; AudioManager.Ui(Sfx.Ratchet, .5f); click?.Invoke(); }
    }
}
