using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>Sits on every player so that teammates can revive them.</summary>
    public class ReviveTarget : Interactable
    {
        PlayerCharacter me;
        void Awake() => me = GetComponent<PlayerCharacter>();
        public override Vector3 UsePoint => me.Position + Vector3.up * .4f;
        public override bool NeedsHands => false;
        public override InteractInfo Query(PlayerCharacter p) => p == me || me.Life.Value != LifeState.Downed ? InteractInfo.Nothing : InteractInfo.Do($"Revive {me.DisplayName.Value}", 4f / (1f + Mods.For(p, Stat.ReviveSpeed)));
        public override void ServerUse(PlayerCharacter p) => me.ServerRevive(45f);
    }
}
