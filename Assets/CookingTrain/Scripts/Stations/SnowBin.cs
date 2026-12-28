using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>Drift of clean snow on the open platform between carriages. Melted for soup.</summary>
    public class SnowBin : Interactable
    {
        public override InteractInfo Query(PlayerCharacter p) => p.Held.Value.Empty ? InteractInfo.Do("Scoop a bucket of snow", .5f) : p.Held.Value.Id == ItemId.SnowBucket ? InteractInfo.Do("Empty the bucket") : InteractInfo.Say("Clean snow. Empty your hands to scoop");
        public override void ServerUse(PlayerCharacter p) { if (p.Held.Value.Empty) p.ServerGive(ItemId.SnowBucket, 1); else p.Held.Value = ItemStack.None; }
    }
}
