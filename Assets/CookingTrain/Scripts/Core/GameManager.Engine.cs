using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    // Boiler, speed and carriage temperatures.
    public partial class GameManager
    {
        public readonly NetworkVariable<float> Fuel = new(45f);
        public readonly NetworkVariable<float> Pressure = new(82f);
        public readonly NetworkVariable<int> CoalStock = new(14);
        public readonly NetworkVariable<int> Ammo = new(40);
        public readonly NetworkVariable<int> Fausts = new(1);
        public readonly NetworkVariable<Vector3> Temps = new(new Vector3(18, 18, 18));
        public readonly NetworkVariable<bool> Blizzard = new();

        public const int CoalCap = 40;
        public const float MaxSpeed = 14f, RedLine = 100f;
        float overClock;

        public float OutsideTemp => Blizzard.Value ? -54f : -38f;

        /// <summary>Pressure the boiler settles at for a given amount of fire. 45 is comfortable, 70 is over the red line.</summary>
        public static float SettledPressure(float fuel) => 120f * (1f - Mathf.Exp(-fuel / 38f));

        void TickEngine(float dt)
        {
            if (CurPhase.Value is Phase.Depot or Phase.GameOver or Phase.Reward) return;
            float burn = 0.62f * Mods.Reduce(Mods.Crew(Stat.FuelEfficiency)) * (CurPhase.Value == Phase.Station ? 0.4f : 1f);
            Fuel.Value = Mathf.Clamp(Fuel.Value - burn * dt, Mods.Crew(Stat.EternalEmber), 100f);
            float settle = SettledPressure(Fuel.Value);
            Pressure.Value = Mathf.MoveTowards(Pressure.Value, settle, (settle > Pressure.Value ? 2.2f : 1.7f) * dt);

            if (Pressure.Value > RedLine)
            {
                overClock += dt;
                if (overClock > 5f)
                {
                    overClock = 0; ServerHitTrain(2.5f, -1, false);
                    FxRpc(Fx.SteamBurst, new Vector3(0.4f, 2.4f, 11.6f), Vector3.back);
                    Announce("Boiler over the red line! Open the vent valve.", true);
                }
            }
            else overClock = Mathf.Max(0, overClock - dt);

            if (CurPhase.Value != Phase.Travel) return;
            float target = Pressure.Value < 8f ? 0f : MaxSpeed * Mathf.Pow(Mathf.Clamp01(Pressure.Value / 90f), 0.7f) * (1f + Mods.Crew(Stat.TrainSpeed));
            float stop = Route.StopDistance(Leg.Value + 1) - Distance.Value;
            if (BarricadeAt.Value >= 0) stop = Mathf.Min(stop, BarricadeAt.Value - TrainLayout.BarricadeZ - Distance.Value);
            stop = Mathf.Max(0, stop);
            // The last stretch always completes on momentum, even if the fire has gone out.
            bool rolling = stop < 60f && Route.StopDistance(Leg.Value + 1) - Distance.Value < 60f;
            if (rolling) target = Mathf.Max(target, 3f);
            float limit = stop < 0.01f ? 0f : Mathf.Sqrt(2f * 1.5f * stop) + 0.25f;
            float v = Mathf.MoveTowards(Speed.Value, target, 1.3f * dt);
            Speed.Value = Mathf.Min(v, limit);
            Distance.Value += Mathf.Min(Speed.Value * dt, stop);
        }

        public void ServerFeed(ItemId item)
        {
            Fuel.Value = Mathf.Min(100f, Fuel.Value + Items.Fuel(item));
            FxRpc(Fx.Coal, new Vector3(0, 2.1f, 11.5f), Vector3.back);
        }

        public void ServerVent()
        {
            Pressure.Value = Mathf.Max(0, Pressure.Value - 35f); overClock = 0;
            FxRpc(Fx.Vent, new Vector3(0, 4.3f, 14f), Vector3.up);
        }

        // ---- Climate -------------------------------------------------------------------------------------------

        public float Temp(int car) => car < 0 ? OutsideTemp : Temps.Value[car];
        void SetTemp(int car, float t) { var v = Temps.Value; v[car] = t; Temps.Value = v; }

        void TickClimate(float dt)
        {
            if (CurPhase.Value == Phase.GameOver) return;
            var t = Temps.Value;
            for (int c = 0; c < TrainLayout.CarCount; c++)
            {
                float heat = Mathf.Clamp01(c == TrainLayout.Engine ? Fuel.Value / 25f : Pressure.Value / 55f);
                float warm = Mathf.Lerp(c == TrainLayout.Kitchen ? -14f : -26f, (c == TrainLayout.Sleeper ? 19f : 22f) + Mods.Crew(Stat.InteriorHeat), heat);
                float leak = 0;
                foreach (var d in Door.All) if (d.Car == c && d.Open.Value) leak += c == TrainLayout.Engine ? 0.12f : 0.2f;
                foreach (var b in Breach.All) if (b.Car == c && b.Open.Value) leak += 0.26f;
                float goal = Mathf.Lerp(warm, OutsideTemp, Mathf.Clamp01(leak));
                t[c] = Mathf.Lerp(t[c], goal, 1f - Mathf.Exp(-(0.045f + leak * 0.09f) * dt));
            }
            Temps.Value = t;
        }

        /// <summary>Warmth gained or lost per second at a position. Negative is freezing.</summary>
        public float WarmthRate(Vector3 pos, float resist)
        {
            int car = TrainLayout.CarAt(pos);
            float rate;
            if (car >= 0)
            {
                float t = Temp(car);
                rate = t >= 8f ? Mathf.Lerp(1.5f, 6f, (t - 8f) / 14f) : -Mathf.Lerp(0.05f, 4.5f, (8f - t) / 46f);
            }
            else rate = -(CurPhase.Value is Phase.Station or Phase.Depot or Phase.Reward ? 1.9f : 5.5f + Speed.Value * 0.28f) * (Blizzard.Value ? 1.4f : 1f);
            if (rate < 0) rate *= Mods.Reduce(resist);
            return rate + HeatSource.At(pos);
        }

        // ---- Damage --------------------------------------------------------------------------------------------

        /// <summary>Damages the train. Car -1 picks any carriage; breach tears a hole that leaks heat until patched.</summary>
        public void ServerHitTrain(float damage, int car, bool breach)
        {
            Hull.Value = Mathf.Max(0, Hull.Value - damage * Mods.Reduce(Mods.Crew(Stat.HullArmor)));
            if (!breach) return;
            var closed = Breach.All.FindAll(b => !b.Open.Value && (car < 0 || b.Car == car));
            if (closed.Count == 0) return;
            var hole = closed[Random.Range(0, closed.Count)];
            hole.Open.Value = true;
            FxRpc(Fx.Breach, hole.transform.position, hole.transform.forward);
            Announce($"Hole in the {TrainLayout.CarNames[hole.Car].ToLower()} carriage! Patch it before the heat is gone.", true);
        }
    }
}
