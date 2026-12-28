using UnityEngine;

namespace CookingTrain
{
    /// <summary>A lever with notches. Hold E and push or pull the mouse, or tap E to move it one notch.</summary>
    public abstract class LeverControl : Interactable
    {
        public Transform handle, grip; public Vector3 shut, open;
        protected abstract int Steps { get; }
        protected abstract int Value { get; }
        protected abstract void Send(int step);
        /// <summary>1 when pushing the mouse away raises the value.</summary>
        protected virtual float Direction => 1f;
        public override bool NeedsHands => false;
        public override Transform HandHold => grip;
        float drag = -1f, shown; int asked = -1; float askedAt; int heard = -1;

        public override void LocalGrip(PlayerCharacter p, Vector2 move, float dt)
        {
            if (drag < 0) drag = Now / (float)Steps;
            drag = Mathf.Clamp01(drag + move.y * Direction * .0042f); int v = Mathf.RoundToInt(drag * Steps); if (v != Now) Ask(v);
        }
        public override void LocalGripEnd(PlayerCharacter p, bool tapped) { drag = -1f; if (tapped) Ask((Now + 1) % (Steps + 1)); }
        int Now => asked >= 0 ? asked : Value;
        void Ask(int v) { asked = v; askedAt = Time.time; Send(v); }

        protected virtual void Update()
        {
            if (!IsSpawned || !GameManager.I) return;
            if (asked >= 0 && (asked == Value || Time.time - askedAt > 1f)) asked = -1;
            if (heard != Now) { if (heard >= 0) AudioManager.Play(Sfx.Ratchet, transform.position, .7f, Random.Range(.92f, 1.06f)); heard = Now; }
            float want = drag >= 0 ? Mathf.Lerp(drag, Now / (float)Steps, .6f) : Now / (float)Steps; shown = Mathf.Lerp(shown, want, 1 - Mathf.Exp(-12f * Time.deltaTime));
            if (handle) handle.localRotation = Quaternion.Slerp(Quaternion.Euler(shut), Quaternion.Euler(open), shown);
        }
    }
}
