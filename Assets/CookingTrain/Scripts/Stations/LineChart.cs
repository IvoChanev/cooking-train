using UnityEngine;

namespace CookingTrain
{
    /// <summary>The driver's strip map: the next stretch of line slides past a fixed pointer, with its curves, hills and the station.</summary>
    public class LineChart : MonoBehaviour
    {
        public const float Ahead = 1400f; public Transform strip; public float width = 1.4f; public Transform[] marks; public WorldText[] labels; public Renderer[] plates; public Transform station; public WorldText stationName, speed, order;
        void Update()
        {
            var g = GameManager.I; bool on = g != null && g.IsSpawned; if (!on) return; bool travel = g.CurPhase.Value == Phase.Travel; float at = g.ViewDistance; int n = 0;
            if (travel) foreach (var s in Route.Plan(g.Seed.Value, g.Leg.Value))
            {
                if (n >= marks.Length || s.To < at || s.From > at + Ahead) continue; float a = Mathf.Max(0, s.From - at), b = Mathf.Min(Ahead, s.To - at); var m = marks[n]; m.gameObject.SetActive(true);
                m.localPosition = new Vector3(-width / 2 + (a + b) / 2 / Ahead * width, 0, 0); plates[n].transform.localScale = new Vector3(Mathf.Max(.02f, (b - a) / Ahead * width), 1, 1);
                bool hot = s.Curve && g.Speed.Value > s.Limit + .4f && s.From - at < 330f; var c = s.Curve ? new Color(.78f, .20f, .10f) : s.Grade > 0 ? new Color(.24f, .30f, .42f) : new Color(.22f, .40f, .26f); PsxProps.SetTint(plates[n], c, 0); PsxProps.SetEmission(plates[n], hot && Mathf.Repeat(Time.time * 3, 1) < .5f ? c * 2.5f : Color.black);
                labels[n].Text = s.Curve ? Mathf.RoundToInt(Route.Kmh(s.Limit)).ToString() : s.Grade > 0 ? "UP" : "DOWN"; n++;
            }
            for (; n < marks.Length; n++) if (marks[n].gameObject.activeSelf) marks[n].gameObject.SetActive(false);
            float left = Route.StopDistance(Mathf.Min(g.Leg.Value + 1, Route.Legs)) - at; bool near = travel && left < Ahead; if (station.gameObject.activeSelf != near) station.gameObject.SetActive(near); if (near) station.localPosition = new Vector3(-width / 2 + Mathf.Max(0, left) / Ahead * width, 0, 0);
            stationName.Text = travel ? $"{Route.Stops[g.Leg.Value + 1].ToUpper()}  {Mathf.Max(0, left) / 1000f:0.0} KM" : Route.Stops[g.Leg.Value].ToUpper(); speed.Text = $"{Mathf.RoundToInt(Route.Kmh(g.Speed.Value))} KM/H"; order.Text = travel ? Advice(g, left) : "AT PLATFORM";
        }

        /// <summary>What a good driver would be thinking right now.</summary>
        public static string Advice(GameManager g, float left)
        {
            float v = g.Speed.Value; var c = g.CurrentStretch; if (c.HasValue && c.Value.Curve) return v > c.Value.Limit + .9f ? "TOO FAST" : "HOLD SPEED";
            // Distance needed to stop with the full service brake, with a margin.
            float need = v * v / (2 * 1.1f) + 24f; if (left < need) return "BRAKE FOR STATION"; if (left < need + 110f) return "SHUT REGULATOR";
            var n = g.NextStretch(true); if (n.HasValue && v > n.Value.Limit && n.Value.From - g.ViewDistance < (v * v - n.Value.Limit * n.Value.Limit) / 1.3f + 45f) return "SLOW FOR CURVE"; return "LINE CLEAR";
        }
    }
}
