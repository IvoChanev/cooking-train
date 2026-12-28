using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    public class WhistleCord : Interactable
    {
        float next;
        public override bool NeedsHands => false;
        public override InteractInfo Query(PlayerCharacter p) => InteractInfo.Do("Pull the whistle");
        public override void ServerUse(PlayerCharacter p) { if (Time.time < next) return; next = Time.time + 2.5f; GameManager.I.FxRpc(Fx.Whistle, new Vector3(0, 4, 14), default); }
    }
}
