using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    public class CoalBunker : Interactable
    {
        public Transform heap;
        public override InteractInfo Query(PlayerCharacter p)
        {
            int c = GameManager.I.CoalStock.Value; var h = p.Held.Value;
            if (h.Id == ItemId.CoalSack) return InteractInfo.Do("Empty the sack into the bunker  (+8)", .8f);
            if (p.RoomFor(ItemId.Coal) > 0) return c > 0 ? InteractInfo.Do($"Take coal  ({c} left)") : InteractInfo.Say("Out of coal! Burn anything you can spare");
            return h.Id == ItemId.Coal ? InteractInfo.Do("Put the coal back") : InteractInfo.Say($"Coal: {c} left. Hands full");
        }
        public override void ServerUse(PlayerCharacter p)
        {
            var g = GameManager.I;
            if (p.Held.Value.Id == ItemId.CoalSack) { g.CoalStock.Value = Mathf.Min(GameManager.CoalCap, g.CoalStock.Value + 8); p.Held.Value = ItemStack.None; }
            else if (p.RoomFor(ItemId.Coal) > 0) { if (g.CoalStock.Value > 0) g.CoalStock.Value -= p.ServerGive(ItemId.Coal, 1); }
            else { g.CoalStock.Value += p.Held.Value.Count; p.Held.Value = ItemStack.None; }
        }
        void Update() { if (IsSpawned && heap) { float f = GameManager.I.CoalStock.Value / (float)GameManager.CoalCap; heap.localScale = new Vector3(1, f <= 0 ? .02f : Mathf.Lerp(.55f, 1.05f, f), 1); } }
    }
}
