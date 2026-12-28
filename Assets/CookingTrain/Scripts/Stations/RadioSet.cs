using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>Static and rumours. With the Radio Operator upgrade it gives an estimate of the next crowd.</summary>
    public class RadioSet : Interactable
    {
        public override bool NeedsHands => false;
        public override InteractInfo Query(PlayerCharacter p)
        {
            var g = GameManager.I;
            if (g.CurPhase.Value != Phase.Travel) return InteractInfo.Say("Radio: static");
            if (Mods.Crew(Stat.RadioIntel) <= 0) return InteractInfo.Say("Radio: voices, too faint to count");
            int n = g.CrowdTotal.Value; var r = new System.Random(g.Seed.Value + g.Leg.Value);
            return InteractInfo.Say($"Radio: \"between {Mathf.Max(1, n - r.Next(1, 4 + n / 5))} and {n + r.Next(1, 4 + n / 5)} of us\"");
        }
        public override void ServerUse(PlayerCharacter p) { }
    }
}
