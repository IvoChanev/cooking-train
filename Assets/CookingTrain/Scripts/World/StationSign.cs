using UnityEngine;

namespace CookingTrain
{
    /// <summary>The name board on the platform.</summary>
    public class StationSign : MonoBehaviour
    {
        public WorldText text;
        void Update()
        {
            var g = GameManager.I; if (g == null || !g.IsSpawned) return; int leg = g.Leg.Value; bool next = g.CurPhase.Value == Phase.Travel && g.LegProgress > .5f;
            string n = Route.Stops[Mathf.Clamp(next ? leg + 1 : leg, 0, Route.Stops.Length - 1)].ToUpper(); text.Text = n; text.transform.localScale = Vector3.one * Mathf.Min(1f, 9f / n.Length);
        }
    }
}
