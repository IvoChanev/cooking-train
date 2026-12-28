using System.Collections.Generic;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>The people on the platform. Drawn locally from two numbers: how many came and how many have eaten.</summary>
    public class CrowdView : MonoBehaviour
    {
        class Person { public GameObject go; public HumanoidRig rig; public GameObject bowl; public float wait; }
        readonly List<Person> people = new(); int stop = -1;
        /// <summary>Queue runs from the table along the platform, doubling back when it is long.</summary>
        static Vector3 QueueSpot(int i) { int row = i / 12, n = i % 12; if (row % 2 == 1) n = 11 - n; return new Vector3(4.6f + row * 1.0f, TrainLayout.PlatformTopY, -8.2f - n * 1.05f); }
        static Vector3 FedSpot(int i) { float a = i * 2.4f, r = 1.7f + (i % 3) * .55f; var c = i % 2 == 0 ? new Vector3(7.2f, 0, 0f) : new Vector3(7.2f, 0, -4.6f); return c + new Vector3(Mathf.Cos(a) * r * .8f, TrainLayout.PlatformTopY, Mathf.Sin(a) * r); }

        void Update()
        {
            var g = GameManager.I;
            if (g == null || !g.IsSpawned || g.CurPhase.Value is Phase.Depot or Phase.GameOver) { Clear(); return; }
            int target = g.CurPhase.Value == Phase.Travel ? g.Leg.Value + 1 : g.Leg.Value;
            float away = Route.StopDistance(target) - g.ViewDistance;
            if (g.CurPhase.Value == Phase.Travel && away > 230f) { Clear(); return; }
            if (stop != target) { Clear(); stop = target; }
            while (people.Count < g.CrowdTotal.Value) Add(people.Count);
            int fed = g.CrowdFed.Value;
            for (int i = 0; i < people.Count; i++)
            {
                var p = people[i]; bool ate = i < fed; var goal = ate ? FedSpot(i) : QueueSpot(i - fed);
                var pos = p.go.transform.localPosition; var d = goal - pos; d.y = 0;
                if (ate && !p.bowl.activeSelf) p.bowl.SetActive(true);
                float sp = d.magnitude > .08f ? 1.7f : 0f;
                if (sp > 0) { p.go.transform.localPosition = Vector3.MoveTowards(pos, goal, sp * Time.deltaTime); p.go.transform.localRotation = Quaternion.Slerp(p.go.transform.localRotation, Quaternion.LookRotation(d), Time.deltaTime * 8f); }
                else
                {
                    var face = ate ? (i % 2 == 0 ? new Vector3(7.2f, 0, 0f) : new Vector3(7.2f, 0, -4.6f)) - goal : g.CurPhase.Value == Phase.Travel ? new Vector3(-1, 0, .6f) : i - fed == 0 ? new Vector3(-1, 0, .4f) : Vector3.forward;
                    face.y = 0; p.go.transform.localRotation = Quaternion.Slerp(p.go.transform.localRotation, Quaternion.LookRotation(face), Time.deltaTime * 4f);
                }
                p.rig.Speed = sp; p.rig.Carrying = ate; p.rig.Shivering = !ate && sp == 0;
            }
        }

        void Add(int i)
        {
            var kinds = GameAssets.I.villagers; var go = Instantiate(kinds[(i * 7 + stop) % kinds.Length], transform);
            go.transform.localPosition = QueueSpot(i); go.transform.localScale = Vector3.one * (.86f + (i * 37 % 10) * .022f);
            var rig = go.GetComponent<HumanoidRig>(); var bowl = GameAssets.I.MakeItem(ItemId.Meal, rig.body); bowl.transform.localPosition = new Vector3(0, 1.05f, .42f); bowl.SetActive(false);
            people.Add(new Person { go = go, rig = rig, bowl = bowl });
        }
        void Clear() { if (people.Count == 0) return; foreach (var p in people) Destroy(p.go); people.Clear(); stop = -1; }
    }
}
