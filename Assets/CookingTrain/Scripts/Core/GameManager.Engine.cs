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

        // What the driver has hands on.
        public readonly NetworkVariable<byte> Regulator = new();          // 0 shut .. 4 wide open
        public readonly NetworkVariable<byte> Brake = new(2);             // 0 off .. 3 emergency
        public readonly NetworkVariable<bool> Injector = new();
        public readonly NetworkVariable<float> Water = new(80f);          // boiler water, per cent of the glass
        public readonly NetworkVariable<float> Clinker = new();           // ash choking the grate, per cent
        public const int Notches = 4, BrakeSteps = 3;
        public const float LowWater = 25f, HighWater = 96f;
        static readonly float[] BrakeForce = { 0f, .7f, 1.45f, 2.9f };
        float waterClock, curveClock, cutBySafety; bool braked; int warnedStretch = -1;

        public const int CoalCap = 40;
        public const float MaxSpeed = 15.5f, RedLine = 100f;
        float overClock;

        public float OutsideTemp => Blizzard.Value ? -54f : -38f;

        /// <summary>Pressure the boiler settles at for a given amount of fire. 45 is comfortable, 70 is over the red line.</summary>
        public static float SettledPressure(float fuel) => 120f * (1f - Mathf.Exp(-fuel / 38f));

        /// <summary>The next bend or hill the driver has to think about, or null on open line.</summary>
        public Route.Stretch? NextStretch(bool curvesOnly = false)
        {
            if (CurPhase.Value != Phase.Travel) return null;
            foreach (var s in Route.Plan(Seed.Value, Leg.Value)) if (s.To > ViewDistance && (s.Curve || !curvesOnly)) return s;
            return null;
        }
        public Route.Stretch? CurrentStretch { get { if (CurPhase.Value != Phase.Travel) return null; foreach (var s in Route.Plan(Seed.Value, Leg.Value)) if (ViewDistance >= s.From && ViewDistance <= s.To) return s; return null; } }
        public float ToStop => Route.StopDistance(Leg.Value + 1) - ViewDistance;

        void TickEngine(float dt)
        {
            if (CurPhase.Value is Phase.Depot or Phase.GameOver or Phase.Reward) return;
            float power = CurPhase.Value == Phase.Travel ? Regulator.Value / (float)Notches : 0f;
            float burn = 0.62f * (.66f + .5f * power) * Mods.Reduce(Mods.Crew(Stat.FuelEfficiency)) * (CurPhase.Value == Phase.Station ? 0.4f : 1f);
            Fuel.Value = Mathf.Clamp(Fuel.Value - burn * dt, Mods.Crew(Stat.EternalEmber), 100f);
            Clinker.Value = Mathf.Clamp(Clinker.Value + dt * .3f * Mathf.Clamp01(Fuel.Value / 45f) * (CurPhase.Value == Phase.Station ? .4f : 1f), 0, 100);
            // Steam drawn by the cylinders and by the injector, clinker on the grate and cold feed water all pull the needle down.
            float settle = SettledPressure(Fuel.Value * (1f - .5f * Clinker.Value / 100f)) * (1f - .1f * power) - (Injector.Value ? 13f : 0f);
            TickWater(dt, power);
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
            float steam = Pressure.Value < 8f ? 0f : Mathf.Pow(Mathf.Clamp01(Pressure.Value / 90f), 0.7f) * (Water.Value > HighWater ? .7f : 1f);
            float target = MaxSpeed * Mathf.Pow(power, .6f) * steam * (1f + Mods.Crew(Stat.TrainSpeed));
            var plan = Route.Plan(Seed.Value, Leg.Value); float grade = 0, limitHere = 0;
            foreach (var s in plan)
            {
                if (Distance.Value >= s.From && Distance.Value <= s.To) { grade = s.Grade; limitHere = s.Limit; }
                // Asleep, the governor drives: it slows for bends by itself.
                if (Warp.Value && s.Curve && Distance.Value > s.From - 60f && Distance.Value < s.To) target = Mathf.Min(target, s.Limit - .4f);
            }
            if (grade > 0) target *= .74f;
            float stop = Route.StopDistance(Leg.Value + 1) - Distance.Value;
            if (BarricadeAt.Value >= 0) stop = Mathf.Min(stop, BarricadeAt.Value - TrainLayout.BarricadeZ - Distance.Value);
            stop = Mathf.Max(0, stop);
            // The last stretch always completes on momentum, even if the fire has gone out.
            bool rolling = stop < 60f && Route.StopDistance(Leg.Value + 1) - Distance.Value < 60f;
            if (rolling) target = Mathf.Max(target, 3f);
            if (rolling && target > 0 && stop < 30f) target = Mathf.Max(target, 2.4f);
            float v = Speed.Value, brake = Warp.Value ? 0f : BrakeForce[Mathf.Clamp(Brake.Value, 0, BrakeSteps)];
            v = v < target ? Mathf.MoveTowards(v, target, (grade < 0 ? 1.9f : 1.2f) * dt) : Mathf.MoveTowards(v, target, (Warp.Value ? 1.6f : grade > 0 ? .8f : grade < 0 ? .12f : .32f) * dt);
            if (grade < 0 && brake <= 0 && !Warp.Value) v = Mathf.Min(MaxSpeed * 1.15f, v + .35f * dt);   // downhill she runs away with you
            if (brake > 0) { v = Mathf.Max(rolling && stop < 30f ? 2.2f : 0f, v - brake * dt); if (stop < 400f) braked = true; }
            // Whatever the driver does, the emergency brake catches the train at the platform. It is not gentle.
            float limit = stop < 0.01f ? 0f : Mathf.Sqrt(2f * 2.6f * stop) + 0.25f;
            if (v > limit) { if (!Warp.Value && BarricadeAt.Value < 0 && v > 3.4f) cutBySafety += v - limit; v = limit; }
            Speed.Value = v;
            TickCurve(dt, limitHere);
            Distance.Value += Mathf.Min(Speed.Value * dt, stop);
        }

        void TickWater(float dt, float power)
        {
            float w = Water.Value - dt * (CurPhase.Value == Phase.Travel ? .2f + .34f * power : .05f);
            if (Injector.Value) { if (Pressure.Value < 20f) { Injector.Value = false; Announce("Not enough steam to work the injector.", false); } else w += dt * 5.5f; }
            if (Warp.Value) w = Mathf.Max(w, 40f);
            Water.Value = Mathf.Clamp(w, 0, 100);
            if (Water.Value > 6f) { waterClock = Water.Value < LowWater ? waterClock : 0; if (Water.Value < LowWater && waterClock == 0) { waterClock = .01f; Announce("Boiler water is low! Open the injector.", true); } return; }
            waterClock += dt; if (waterClock < 5f) return;
            waterClock = .01f; ServerHitTrain(5f, -1, false); FxRpc(Fx.SteamBurst, new Vector3(0.4f, 2.4f, 11.6f), Vector3.back); Announce("The firebox crown is bare! Water, now!", true);
        }

        void TickCurve(float dt, float limit)
        {
            foreach (var s in Route.Plan(Seed.Value, Leg.Value))
            {
                int id = Mathf.RoundToInt(s.From); if (warnedStretch >= id || Distance.Value < s.From - (s.Curve ? 380f : 160f)) continue; warnedStretch = id; if (Warp.Value) continue;
                if (s.Curve) { Announce($"Curve ahead. Slow to {Mathf.RoundToInt(Route.Kmh(s.Limit))} km/h.", false); FxRpc(Fx.Bell, new Vector3(0, 3, 9), default); }
                else Announce(s.Grade > 0 ? "The line climbs ahead. She will need more steam." : "Falling grade ahead. Mind the brake.", false);
            }
            float over = limit > 0 && !Warp.Value ? Speed.Value - limit - .9f : 0;
            if (over <= 0) { curveClock = 0; return; }
            Hull.Value = Mathf.Max(0, Hull.Value - .17f * Mathf.Pow(over, 1.3f) * Mods.Reduce(Mods.Crew(Stat.HullArmor)) * dt); curveClock += dt;
            if (curveClock < 1.4f) return; curveClock = .01f; FxRpc(Fx.Derail, new Vector3(0, .5f, 12f), default);
            if (over > 2.5f && Meals.Value > 0 && Random.value < .5f) { Meals.Value--; Announce("Too fast! Bowls are flying in the galley.", true); } else Announce("Too fast for the curve! Brake!", true);
        }

        /// <summary>Called when the train comes to rest at a platform.</summary>
        void JudgeStop()
        {
            Regulator.Value = 0; Brake.Value = 2; Injector.Value = false;
            if (cutBySafety > 2.5f) { ServerHitTrain(6f, -1, false); int spilt = Mathf.Min(Meals.Value, Mathf.CeilToInt(Meals.Value * .1f)); Meals.Value -= spilt; FxRpc(Fx.Derail, new Vector3(0, .5f, 12f), default); Announce(spilt > 0 ? $"The emergency brake slams on. {spilt} meals are on the floor." : "The emergency brake slams on. That hurt the train.", true); }
            else if (braked) { Hope.Value = Mathf.Min(100, Hope.Value + 3f); CleanStops.Value++; }
            cutBySafety = 0; braked = false; warnedStretch = -1;
        }

        public void ServerSetRegulator(int notch)
        {
            notch = Mathf.Clamp(notch, 0, Notches); if (notch > 0 && CurPhase.Value is Phase.Depot or Phase.Station) { if (notch > 0) ServerPullLever(); return; }
            if (CurPhase.Value == Phase.Travel) Regulator.Value = (byte)notch;
        }
        public void ServerSetBrake(int step) { if (CurPhase.Value == Phase.Travel) Brake.Value = (byte)Mathf.Clamp(step, 0, BrakeSteps); }
        public void ServerRake(float amount) => Clinker.Value = Mathf.Max(0, Clinker.Value - amount);

        /// <summary>Fuel on the fire. A clean throw lands on the grate, a poor one half on the floor.</summary>
        public void ServerFeed(ItemId item, float quality = .5f)
        {
            Fuel.Value = Mathf.Min(100f, Fuel.Value + Items.Fuel(item) * Mathf.Lerp(.55f, 1.3f, quality));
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
            else rate = -(CurPhase.Value is Phase.Station or Phase.Depot or Phase.Reward ? 5f : 8.5f + Speed.Value * 0.28f) * (Blizzard.Value ? 1.35f : 1f);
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
