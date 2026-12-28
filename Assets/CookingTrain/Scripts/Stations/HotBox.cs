using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>Insulated cabinet where finished meals are kept for the next stop.</summary>
    public class HotBox : Interactable
    {
        public GameObject[] fillVisuals;
        public override InteractInfo Query(PlayerCharacter p)
        {
            int m = GameManager.I.Meals.Value; var h = p.Held.Value;
            if (h.Id == ItemId.Meal && GameManager.I.CurPhase.Value != Phase.Station)
                return m < GameManager.HotBoxCap ? InteractInfo.Do($"Store {h.Count} meals  ({m} inside)") : InteractInfo.Say("Hot box is full");
            if (p.RoomFor(ItemId.Meal) > 0 && m > 0) return InteractInfo.Do($"Take meals  ({m} inside)");
            if (h.Id == ItemId.Meal) return InteractInfo.Do($"Store {h.Count} meals  ({m} inside)");
            return InteractInfo.Say(m == 0 ? "Hot box: empty. Store finished meals here" : $"Hot box: {m} meals, {Items.Grade(Mathf.RoundToInt(GameManager.I.MealQ.Value))}");
        }
        public override void ServerUse(PlayerCharacter p)
        {
            var g = GameManager.I; var h = p.Held.Value;
            bool store = h.Id == ItemId.Meal && (g.CurPhase.Value != Phase.Station || p.RoomFor(ItemId.Meal) == 0 || g.Meals.Value == 0);
            if (store) { int n = Mathf.Min(h.Count, GameManager.HotBoxCap - g.Meals.Value); if (n > 0) g.MealQ.Value = (g.MealQ.Value * g.Meals.Value + h.Q * n) / (g.Meals.Value + n); g.Meals.Value += n; p.Held.Value = h.Minus(n); }
            else g.Meals.Value -= p.ServerGive(ItemId.Meal, g.Meals.Value, Mathf.RoundToInt(g.MealQ.Value));
        }
        void Update() { if (IsSpawned && GameManager.I) for (int i = 0; i < fillVisuals.Length; i++) fillVisuals[i].SetActive(GameManager.I.Meals.Value > i * 5); }
    }
}
