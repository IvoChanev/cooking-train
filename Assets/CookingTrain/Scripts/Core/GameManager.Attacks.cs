using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    public enum AttackKind : byte { Plane, Tank, Ambush }

    // Decides when the train is attacked, and by what.
    public partial class GameManager
    {
        public readonly NetworkVariable<bool> AttackActive = new();
        public readonly NetworkVariable<float> BarricadeAt = new(-1f); // track distance of the log barricade, or -1

        readonly List<(float at, AttackKind kind)> schedule = new();
        bool blizzardPlanned; float blizzardAt;

        void ScheduleAttacks(int leg)
        {
            schedule.Clear();
            float start = Route.StopDistance(leg), len = Route.LegLength(leg);
            int count = leg == 0 ? 1 : leg < 3 ? 2 : Random.Range(2, 4);
            var last = AttackKind.Tank;
            for (int i = 0; i < count; i++)
            {
                AttackKind kind;
                do kind = leg == 0 ? (Random.value < .5f ? AttackKind.Plane : AttackKind.Ambush) : (AttackKind)Random.Range(0, 3);
                while (i > 0 && kind == last);
                last = kind;
                float slot = Mathf.Lerp(leg == 0 ? .45f : .22f, .82f, (i + Random.Range(.15f, .7f)) / count);
                schedule.Add((start + len * slot, kind));
            }
            Blizzard.Value = false;
            blizzardPlanned = leg > 0 && Random.value < .4f; blizzardAt = start + len * Random.Range(.1f, .4f);
        }

        void TickAttacks(float dt)
        {
            bool fighting = Enemy.All.Count > 0;
            if (AttackActive.Value != fighting) AttackActive.Value = fighting;
            if (CurPhase.Value != Phase.Travel) return;
            if (blizzardPlanned && Distance.Value > blizzardAt)
            {
                blizzardPlanned = false; Blizzard.Value = true;
                Announce("Blizzard! It is far colder outside. Keep the doors shut.", true);
            }
            if (fighting || BarricadeAt.Value >= 0 || schedule.Count == 0 || Distance.Value < schedule[0].at) return;
            var kind = schedule[0].kind; schedule.RemoveAt(0);
            ServerStartAttack(kind);
        }

        public void ServerStartAttack(AttackKind kind)
        {
            int crew = Mathf.Max(1, PlayerCharacter.All.Count);
            float toughness = 1f + Leg.Value * .12f + (crew - 1) * .3f;
            AttackActive.Value = true;
            switch (kind)
            {
                case AttackKind.Plane:
                    WakeAll("Engines overhead!");
                    Announce("Dive bomber! Get on the roof gun.", true);
                    int planes = Leg.Value >= 4 && crew > 1 ? 2 : 1;
                    for (int i = 0; i < planes; i++) Spawn(kind, new Vector3(i * 24 - 8, 60, -320 - i * 90), 130f * toughness);
                    break;
                case AttackKind.Tank:
                    WakeAll("The ground is shaking!");
                    Announce("Tank alongside! Use a Panzerfaust or the roof gun.", true);
                    float side = Random.value < .5f ? -1 : 1;
                    Spawn(kind, new Vector3(side * 21f, 0, -110f), 230f * toughness);
                    break;
                case AttackKind.Ambush:
                    WakeAll("The train is braking hard!");
                    Announce("Barricade on the line! Raiders are coming aboard.", true);
                    BarricadeAt.Value = Distance.Value + TrainLayout.BarricadeZ + 75f + Speed.Value * 2f;
                    int n = Mathf.Clamp(2 + Leg.Value / 2 + (crew - 1) * 2, 2, 10);
                    for (int i = 0; i < n; i++)
                    {
                        float s = i % 2 == 0 ? 1 : -1;
                        Spawn(kind, new Vector3(s * Random.Range(23f, 31f), 0, Random.Range(-18f, 14f)), 55f * (1f + Leg.Value * .1f));
                    }
                    break;
            }
        }

        void Spawn(AttackKind kind, Vector3 pos, float health)
        {
            var go = Instantiate(GameAssets.I.enemyPrefabs[(int)kind], pos, Quaternion.identity);
            var e = go.GetComponent<Enemy>();
            e.StartHealth = health;
            e.NetworkObject.Spawn(true);
        }

        void ClearEnemies()
        {
            foreach (var e in Enemy.All.ToArray()) if (e != null && e.IsSpawned) e.NetworkObject.Despawn();
            BarricadeAt.Value = -1; schedule.Clear();
        }
    }
}
