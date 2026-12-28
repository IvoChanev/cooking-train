using UnityEngine;

namespace CookingTrain
{
    /// <summary>Forces cold water into the boiler. It costs steam while it runs and has to be shut again before the glass is full.</summary>
    public class Injector : Interactable
    {
        public Transform wheel; public ParticleSystem drip; float spin, shown;
        public override bool NeedsHands => false;
        public override Transform HandHold => wheel;
        public override InteractInfo Query(PlayerCharacter p)
        {
            var g = GameManager.I; float w = g.Water.Value;
            if (g.CurPhase.Value is not (Phase.Travel or Phase.Station)) return InteractInfo.Say("Water injector");
            return InteractInfo.Do(g.Injector.Value ? "Shut the injector" : w < GameManager.LowWater ? "OPEN THE INJECTOR" : "Open the injector", .45f).WithDial(w / 100f, .4f, .9f);
        }
        public override void ServerUse(PlayerCharacter p) { var g = GameManager.I; g.Injector.Value = !g.Injector.Value; }
        public override void LocalHoldTick(PlayerCharacter p, float dt) { spin += dt * 420f * (GameManager.I.Injector.Value ? -1 : 1); HoldSound(Sfx.Creak, .4f, dt); }
        float next;
        void Update()
        {
            if (!IsSpawned) return; bool on = GameManager.I.Injector.Value; shown = Mathf.Lerp(shown, spin + (on ? 200f : 0f), Time.deltaTime * 6f); if (wheel) wheel.localRotation = Quaternion.Euler(0, 0, shown);
            if (drip) { var e = drip.emission; if (e.enabled != on) e.enabled = on; }
            if (on && (next -= Time.deltaTime) < 0) { next = .55f; AudioManager.Play(Sfx.Stir, transform.position, .5f, .7f, 9f); }
        }
    }
}
