using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>Logs across the rails. Somebody has to walk to the front of the train and clear them.</summary>
    public class Barricade : Interactable
    {
        public GameObject visual; public Collider blocker;
        public override bool NeedsHands => false;
        public override float Reach => 4.5f;
        public override InteractInfo Query(PlayerCharacter p) => GameManager.I.BarricadeAt.Value < 0 ? InteractInfo.Nothing : Enemy.All.Count > 0 ? InteractInfo.Say("Deal with the raiders first") : InteractInfo.Do("Clear the barricade", 4f);
        public override void ServerUse(PlayerCharacter p)
        {
            GameManager.I.BarricadeAt.Value = -1; GameManager.I.FxRpc(Fx.Breach, transform.position, Vector3.forward);
            GameManager.I.Announce("Line is clear. Get back aboard!", true);
        }
        public override void LocalHoldTick(PlayerCharacter p, float dt) => HoldSound(Sfx.Hammer, .5f, dt);
        void Update()
        {
            if (!IsSpawned || !GameManager.I) return;
            bool on = GameManager.I.BarricadeAt.Value >= 0;
            visual.SetActive(on); blocker.enabled = on;
            if (on) transform.position = new Vector3(0, 0, GameManager.I.BarricadeAt.Value - GameManager.I.ViewDistance);
        }
    }
}
