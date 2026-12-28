using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    public class WeaponRack : Interactable
    {
        public WeaponId weapon; public GameObject visual;
        bool Unlocked => weapon != WeaponId.Smg || Mods.Crew(Stat.SmgUnlocked) > 0;
        public override bool NeedsHands => false;
        public override InteractInfo Query(PlayerCharacter p)
        {
            if (!Unlocked) return InteractInfo.Nothing;
            var w = WeaponInfo.Get(weapon); var g = GameManager.I;
            if (p.Weapon.Value == weapon) return weapon == WeaponId.Faust ? InteractInfo.Do("Put back the Panzerfaust") : p.Reserve.Value < w.Mag * 3 && g.Ammo.Value > 0 ? InteractInfo.Do($"Refill ammunition  ({g.Ammo.Value} left)") : InteractInfo.Say($"{w.Name}: you have one");
            if (weapon == WeaponId.Faust) return g.Fausts.Value > 0 ? InteractInfo.Do($"Take a Panzerfaust  ({g.Fausts.Value} left)") : InteractInfo.Say("No Panzerfausts left");
            return InteractInfo.Do($"Take the {w.Name.ToLower()}");
        }
        public override void ServerUse(PlayerCharacter p)
        {
            var g = GameManager.I; var w = WeaponInfo.Get(weapon);
            if (p.Weapon.Value == WeaponId.Faust) g.Fausts.Value++;           // back on the rack
            else if (p.Weapon.Value != WeaponId.Ladle && p.Weapon.Value != weapon) g.Ammo.Value += p.Mag.Value + p.Reserve.Value;
            if (weapon == WeaponId.Faust)
            {
                if (p.Weapon.Value == WeaponId.Faust) { p.Weapon.Value = WeaponId.Ladle; p.Mag.Value = 0; return; }
                g.Fausts.Value--; p.Weapon.Value = weapon; p.Mag.Value = 1; p.Reserve.Value = 0; return;
            }
            if (p.Weapon.Value != weapon) { p.Weapon.Value = weapon; p.Mag.Value = w.Mag; p.Reserve.Value = 0; }
            int n = Mathf.Min(w.Mag * 3 - p.Reserve.Value, g.Ammo.Value);
            p.Reserve.Value += n; g.Ammo.Value -= n;
        }
        void Update() { if (IsSpawned && visual) visual.SetActive(Unlocked && (weapon != WeaponId.Faust || GameManager.I.Fausts.Value > 0)); }
    }
}
