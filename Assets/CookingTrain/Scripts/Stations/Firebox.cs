using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>The fire. Coal is best, but anything that burns will keep you alive a little longer.</summary>
    public class Firebox : Interactable
    {
        public Transform door; public PsxLight glow; public Renderer embers; public ParticleSystem flames;
        float open;
        public override InteractInfo Query(PlayerCharacter p)
        {
            var h = p.Held.Value; float f = GameManager.I.Fuel.Value;
            if (Items.Fuel(h.Id) > 0) return f > 97f ? InteractInfo.Say("Firebox: full") : InteractInfo.Do($"Throw in {Items.Name(h.Id).ToLower()}   fire {Mathf.RoundToInt(f)}%");
            return InteractInfo.Say(f < 1 ? "The fire is out! Bring coal" : $"Firebox: {Mathf.RoundToInt(f)}%.  Bring coal");
        }
        public override void ServerUse(PlayerCharacter p) { GameManager.I.ServerFeed(p.Held.Value.Id); p.Held.Value = p.Held.Value.Minus(1); }
        void Update()
        {
            if (!IsSpawned || !GameManager.I) return;
            float f = GameManager.I.Fuel.Value / 100f;
            var me = PlayerCharacter.Local;
            open = Mathf.MoveTowards(open, me != null && (me.Position - transform.position).magnitude < 2.6f ? 1 : 0, Time.deltaTime * 3f);
            if (door) door.localRotation = Quaternion.Euler(0, -115f * open, 0);
            if (glow) glow.intensity = Mathf.Lerp(.05f, 2.6f, Mathf.Sqrt(f)) * Mathf.Lerp(.55f, 1f, open);
            if (embers) { var c = Color.Lerp(new Color(.08f, .02f, .01f), new Color(1f, .5f, .12f), Mathf.Sqrt(f)); PsxProps.SetEmission(embers, c * (f > .01f ? 1.6f : .3f)); }
            if (flames) { var e = flames.emission; e.rateOverTime = f * 34f; }
        }
    }
}
