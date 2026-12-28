using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>Something warm to stand next to, such as a barrel fire or the stove.</summary>
    public class HeatSource : MonoBehaviour
    {
        static readonly List<HeatSource> all = new();
        public float radius = 3f, power = 4f;
        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);
        public static float At(Vector3 p)
        {
            float best = 0;
            foreach (var h in all) { float d = (h.transform.position - p).magnitude; if (d < h.radius) best = Mathf.Max(best, h.power * (1f - d / h.radius * .6f)); }
            return best;
        }
    }
}
