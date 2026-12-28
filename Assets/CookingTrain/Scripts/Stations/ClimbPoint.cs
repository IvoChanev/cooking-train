using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>Lets someone on the ground pull themselves back up between the carriages.</summary>
    public class ClimbPoint : Interactable
    {
        public Transform top;
        public override bool NeedsHands => false;
        public override InteractInfo Query(PlayerCharacter p) => p.Position.y < .9f ? InteractInfo.Do("Climb aboard") : InteractInfo.Nothing;
        public override void ServerUse(PlayerCharacter p) => p.TeleportRpc(top.position, 180f);
    }
}
