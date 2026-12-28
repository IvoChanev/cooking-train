using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>Ladder up to the roof gun. The gunner is out in the wind and freezes like anyone else.</summary>
    public class GunLadder : Interactable
    {
        public static GunLadder I; public Transform stand;
        public Vector3 StandPoint => stand.position;
        void Awake() => I = this;
        public override InteractInfo Query(PlayerCharacter p)
        {
            foreach (var o in PlayerCharacter.All) if (o.GunUser.Value) return InteractInfo.Say($"{o.DisplayName.Value} is on the roof gun");
            return p.Held.Value.Empty ? InteractInfo.Do("Climb to the roof gun") : InteractInfo.Say("Roof gun. Empty your hands first");
        }
        public override void ServerUse(PlayerCharacter p) => p.GunUser.Value = true;
    }
}
