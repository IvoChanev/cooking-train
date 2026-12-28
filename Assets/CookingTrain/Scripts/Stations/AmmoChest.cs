using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>Shared ammunition chest.</summary>
    public class AmmoChest : Interactable
    {
        public override bool NeedsHands => false;
        public override InteractInfo Query(PlayerCharacter p)
        {
            var g = GameManager.I; var w = WeaponInfo.Get(p.Weapon.Value);
            if (p.Held.Value.Id == ItemId.AmmoBox) return InteractInfo.Do("Stow the ammo box  (+30)");
            if (w.Mag > 1 && p.Reserve.Value < w.Mag * 3 && g.Ammo.Value > 0) return InteractInfo.Do($"Take ammunition  ({g.Ammo.Value} left)");
            return InteractInfo.Say($"Ammunition: {g.Ammo.Value} rounds");
        }
        public override void ServerUse(PlayerCharacter p)
        {
            var g = GameManager.I;
            if (p.Held.Value.Id == ItemId.AmmoBox) { g.Ammo.Value += 30; p.Held.Value = ItemStack.None; return; }
            int n = Mathf.Min(WeaponInfo.Get(p.Weapon.Value).Mag * 3 - p.Reserve.Value, g.Ammo.Value);
            p.Reserve.Value += n; g.Ammo.Value -= n;
        }
    }
}
