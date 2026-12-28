using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>Needle on a boiler gauge.</summary>
    public class Gauge : MonoBehaviour
    {
        public enum Shows { Pressure, Fire, Speed, Water }
        public Shows shows; public Transform needle; float shown;
        void Update()
        {
            var g = GameManager.I; if (g == null || !g.IsSpawned) return;
            float v = shows switch { Shows.Pressure => g.Pressure.Value / 120f, Shows.Fire => g.Fuel.Value / 100f, Shows.Water => g.Water.Value / 100f, _ => Route.Kmh(g.Speed.Value) / 100f };
            if (shows == Shows.Pressure && g.Pressure.Value > GameManager.RedLine) v += Mathf.Sin(Time.time * 40f) * .012f;
            shown = Mathf.Lerp(shown, v, Time.deltaTime * 4f);
            needle.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(130f, -130f, shown));
        }
    }
}
