using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>Table on the station platform. Meals left here are eaten by the queue one at a time.</summary>
    public class ServingTable : Interactable
    {
        public static ServingTable I;
        public GameObject[] bowls;
        public readonly NetworkVariable<int> Servings = new();
        public readonly NetworkVariable<float> Quality = new(ItemStack.Plain);
        void Awake() => I = this;
        public override void ServerReset() => Servings.Value = 0;
        public override InteractInfo Query(PlayerCharacter p)
        {
            var g = GameManager.I;
            if (g.CurPhase.Value != Phase.Station) return InteractInfo.Nothing;
            if (p.Held.Value.Id == ItemId.Meal) return InteractInfo.Do($"Put out {p.Held.Value.Count} meals");
            int left = g.CrowdTotal.Value - g.CrowdFed.Value;
            return InteractInfo.Say(left > 0 ? $"{left} still hungry. Bring meals from the hot box" : "Everyone is fed");
        }
        public override void ServerUse(PlayerCharacter p) { var h = p.Held.Value; Quality.Value = (Quality.Value * Servings.Value + h.Q * h.Count) / Mathf.Max(1, Servings.Value + h.Count); Servings.Value += h.Count; p.Held.Value = ItemStack.None; }
        void Update() { if (IsSpawned) for (int i = 0; i < bowls.Length; i++) bowls[i].SetActive(Servings.Value > i); }
    }
}
