using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>A pantry crate holding one kind of ingredient.</summary>
    public class Dispenser : Interactable
    {
        public static readonly List<Dispenser> Crates = new();
        public const int Cap = 24;
        public ItemId item;
        public GameObject[] fillVisuals;
        public readonly NetworkVariable<int> Stock = new();

        public override void OnNetworkSpawn() { base.OnNetworkSpawn(); Crates.Add(this); Stock.OnValueChanged += (_, _) => Show(); Show(); }
        public override void OnNetworkDespawn() { base.OnNetworkDespawn(); Crates.Remove(this); }
        public void ServerAdd(int n) => Stock.Value = Mathf.Min(Cap, Stock.Value + n);
        void Show() { for (int i = 0; i < fillVisuals.Length; i++) fillVisuals[i].SetActive(Stock.Value > i * 3); }

        public override InteractInfo Query(PlayerCharacter p)
        {
            var h = p.Held.Value;
            if (h.Id == ItemId.SupplyCrate) return InteractInfo.Do("Unpack the food crate", 1f);
            if (p.RoomFor(item) > 0) return Stock.Value > 0 ? InteractInfo.Do($"Take {Items.Name(item).ToLower()}  ({Stock.Value} left)") : InteractInfo.Say($"Out of {Items.Name(item).ToLower()}");
            if (h.Id == item) return InteractInfo.Do($"Put back {Items.Name(item).ToLower()}");
            return InteractInfo.Say($"{Items.Name(item)}: {Stock.Value} left. Hands full");
        }

        public override void ServerUse(PlayerCharacter p)
        {
            if (p.Held.Value.Id == ItemId.SupplyCrate) { p.Held.Value = ItemStack.None; foreach (var d in Crates) d.ServerAdd(3); return; }
            if (p.RoomFor(item) > 0) { if (Stock.Value > 0) Stock.Value -= p.ServerGive(item, 1); }
            else { ServerAdd(p.Held.Value.Count); p.Held.Value = ItemStack.None; }
        }
    }
}
