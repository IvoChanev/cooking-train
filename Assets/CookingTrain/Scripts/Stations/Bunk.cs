using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>Lie down to rest. When everybody alive is in bed, the journey runs seven times faster.</summary>
    public class Bunk : Interactable
    {
        public static new readonly List<Bunk> All = new();
        public int Index; public Transform lie, stand;
        public Vector3 LiePoint => lie.position; public Vector3 StandPoint => stand.position;
        public override void OnNetworkSpawn() { base.OnNetworkSpawn(); All.Add(this); }
        public override void OnNetworkDespawn() { base.OnNetworkDespawn(); All.Remove(this); }
        public override InteractInfo Query(PlayerCharacter p)
        {
            foreach (var o in PlayerCharacter.All) if (o.BunkIndex.Value == Index) return InteractInfo.Say($"{o.DisplayName.Value} is asleep here");
            var g = GameManager.I;
            if (g.CurPhase.Value != Phase.Travel) return InteractInfo.Do("Lie down");
            if (g.AttackActive.Value || g.BarricadeAt.Value >= 0) return InteractInfo.Say("No sleeping during an attack");
            return InteractInfo.Do(PlayerCharacter.All.Count > 1 ? "Sleep (time skips once everyone is in bed)" : "Sleep until the next stop", .5f);
        }
        public override void ServerUse(PlayerCharacter p)
        {
            p.BunkIndex.Value = Index;
        }
    }
}
