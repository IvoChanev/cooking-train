using UnityEngine;

namespace CookingTrain
{
    /// <summary>The galley slate: how much is ready, how good it is, and what every pot is doing.</summary>
    public class Chalkboard : MonoBehaviour
    {
        public WorldText head, list; public Cooker[] watch; float clock;
        void Update()
        {
            var g = GameManager.I; if (g == null || !g.IsSpawned || (clock -= Time.deltaTime) > 0) return; clock = .25f;
            head.Text = g.CurPhase.Value == Phase.Station ? $"FED {g.CrowdFed.Value} / {g.CrowdTotal.Value}" : $"{g.Meals.Value} MEALS" + (g.Meals.Value > 0 ? $"  {Items.Grade((int)g.MealQ.Value)}" : ""); string s = "";
            foreach (var c in watch) s += $"{c.Label}: {(c.Burnt ? "BURNT" : c.Done ? $"{c.Servings.Value} ready" : c.Cooking ? $"{Mathf.RoundToInt(c.Progress.Value * 100)}%" : "empty")}\n"; list.Text = s;
        }
    }
}
