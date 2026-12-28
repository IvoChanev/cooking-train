using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>
    /// Server-run state of a whole run: which leg we are on, how far along, the crowd, hope and rewards.
    /// Boiler, climate and attacks are in the other GameManager.*.cs files.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public partial class GameManager : NetworkBehaviour
    {
        public static GameManager I { get; private set; }

        public readonly NetworkVariable<Phase> CurPhase = new();
        public readonly NetworkVariable<EndReason> Ending = new();
        public readonly NetworkVariable<int> Leg = new();              // 0-based; the stop we travel to is Leg + 1
        public readonly NetworkVariable<float> Distance = new();
        public readonly NetworkVariable<float> Speed = new();
        public readonly NetworkVariable<float> Hull = new(100f);
        public readonly NetworkVariable<float> Hope = new(StartHope);
        public readonly NetworkVariable<int> Meals = new();
        public readonly NetworkVariable<int> CrowdTotal = new();
        public readonly NetworkVariable<int> CrowdFed = new();
        public readonly NetworkVariable<float> PhaseTimer = new();     // station: storm timer, reward: vote timer
        public readonly NetworkVariable<float> DepartTimer = new(-1f); // counting down once the lever is pulled
        public readonly NetworkVariable<int> TotalFed = new();
        public readonly NetworkVariable<int> TotalMissed = new();
        public readonly NetworkVariable<int> Kills = new();
        public readonly NetworkVariable<int> Stamps = new();
        public readonly NetworkVariable<bool> Warp = new();
        /// <summary>Average quality of what is in the hot box, and of everything served this run.</summary>
        public readonly NetworkVariable<float> MealQ = new(ItemStack.Plain);
        public readonly NetworkVariable<float> ServedQ = new(ItemStack.Plain);
        public readonly NetworkVariable<int> CleanStops = new();
        public readonly NetworkVariable<int> Seed = new(1947);
        public NetworkList<int> Picks;
        public NetworkList<int> Offers;

        public const float StartHope = 60f, StationSeconds = 160f, RewardSeconds = 25f, WarpFactor = 7f;
        public const int HotBoxCap = 60;

        /// <summary>Seconds simulated this frame for the train's machines. Runs faster while the crew sleeps.</summary>
        public static float SimDt { get; private set; }

        /// <summary>Locally smoothed distance used for drawing the world on every machine.</summary>
        public float ViewDistance { get; private set; }
        public float ViewSpeed { get; private set; }
        /// <summary>Raised on every machine: title, body, urgent.</summary>
        public static event System.Action<string, bool> Announced;

        readonly List<WorldItem> platformLoot = new();
        int lastWarned;

        void Awake()
        {
            I = this;
            Picks = new NetworkList<int>(); Offers = new NetworkList<int>();
        }

        public override void OnNetworkSpawn()
        {
            Picks.OnListChanged += _ => Mods.Rebuild();
            CurPhase.OnValueChanged += OnPhaseChanged;
            Mods.Rebuild();
            ViewDistance = Distance.Value;
        }

        public override void OnDestroy() { if (I == this) I = null; base.OnDestroy(); }

        void OnPhaseChanged(Phase was, Phase now)
        {
            if (now != Phase.GameOver) return;
            // Every client banks its own stamps, once, when it sees the run end.
            var s = SaveData.Current;
            s.stamps += Stamps.Value; s.runs++; s.totalFed += TotalFed.Value; s.bestStop = Mathf.Max(s.bestStop, Leg.Value);
            SaveData.Save();
        }

        public float StopAt => Route.StopDistance(CurPhase.Value == Phase.Travel ? Leg.Value + 1 : Mathf.Max(Leg.Value, 0));
        public float LegProgress
        {
            get
            {
                if (CurPhase.Value != Phase.Travel) return 0f;
                float a = Route.StopDistance(Leg.Value);
                return Mathf.Clamp01((ViewDistance - a) / Route.LegLength(Leg.Value));
            }
        }

        void Update()
        {
            if (!IsSpawned) { SimDt = 0; return; }
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            SimDt = dt * (Warp.Value ? WarpFactor : 1f);
            if (IsServer) ServerTick(dt);

            ViewSpeed = Speed.Value * (Warp.Value ? WarpFactor : 1f);
            if (IsServer) ViewDistance = Distance.Value;
            else
            {
                ViewDistance += ViewSpeed * dt;
                float err = Distance.Value - ViewDistance;
                ViewDistance = Mathf.Abs(err) > 40f ? Distance.Value : ViewDistance + err * Mathf.Min(1f, dt * 4f);
            }
        }

        bool prepared;
        void ServerTick(float dt)
        {
            // First tick, once every station on the train has finished spawning.
            if (!prepared) { prepared = true; ServerReset(Phase.Depot); }
            TickWarp();
            TickEngine(SimDt);
            TickClimate(SimDt);
            TickAttacks(dt);
            switch (CurPhase.Value)
            {
                case Phase.Travel: TickTravel(); break;
                case Phase.Station: TickStation(dt); break;
                case Phase.Reward: TickReward(dt); break;
            }
            if (CurPhase.Value is Phase.Travel or Phase.Station)
            {
                if (Hull.Value <= 0) EndRun(EndReason.HullLost);
                else if (PlayerCharacter.All.Count > 0 && PlayerCharacter.All.All(p => p.IsFinished)) EndRun(EndReason.CrewDead);
            }
        }

        // ---- Run flow ------------------------------------------------------------------------------------------

        /// <summary>Puts the whole train back to a fresh start.</summary>
        void ServerReset(Phase phase)
        {
            ClearEnemies();
            foreach (var w in WorldItem.All.ToArray()) if (w.IsSpawned) w.NetworkObject.Despawn();
            platformLoot.Clear();
            Picks.Clear(); Offers.Clear(); Mods.Rebuild();
            Seed.Value = Random.Range(1, 100000);
            Leg.Value = 0; Distance.Value = 0; Speed.Value = 0; Hull.Value = 100; Hope.Value = StartHope; Meals.Value = 0;
            CrowdTotal.Value = CrowdFed.Value = TotalFed.Value = TotalMissed.Value = Kills.Value = Stamps.Value = 0;
            DepartTimer.Value = -1; PhaseTimer.Value = 0; Warp.Value = false; Ending.Value = EndReason.None;
            Fuel.Value = 45; Pressure.Value = 82; Water.Value = 80; Clinker.Value = 0; Regulator.Value = 0; Brake.Value = 2; Injector.Value = false; MealQ.Value = ServedQ.Value = ItemStack.Plain; CleanStops.Value = 0; cutBySafety = 0; braked = false; warnedStretch = -1; BarricadeAt.Value = -1; Blizzard.Value = false; AttackActive.Value = false;
            CoalStock.Value = Mathf.Min(CoalCap, 14 + (int)Mods.Crew(Stat.StartCoal)); Ammo.Value = 40; Fausts.Value = 1;
            for (int i = 0; i < 3; i++) SetTemp(i, 18f);
            foreach (var x in Interactable.All) x.ServerReset();
            int food = 5 + PlayerCharacter.All.Count + (int)Mods.Crew(Stat.StartFood);
            foreach (var d in Dispenser.Crates) d.Stock.Value = food;
            foreach (var p in PlayerCharacter.All) p.ServerRespawn(false, 1f);
            CurPhase.Value = phase;
        }

        public void ServerPullLever()
        {
            switch (CurPhase.Value)
            {
                case Phase.Depot:
                    ServerReset(Phase.Depot);
                    FxRpc(Fx.Whistle, new Vector3(0, 4, 14), default);
                    BeginLeg(0);
                    break;
                case Phase.Station when DepartTimer.Value < 0:
                    DepartTimer.Value = 10f;
                    FxRpc(Fx.Whistle, new Vector3(0, 4, 14), default);
                    Announce("All aboard! Departing in 10 seconds.", true);
                    break;
            }
        }

        void BeginLeg(int leg)
        {
            Leg.Value = leg; CurPhase.Value = Phase.Travel; DepartTimer.Value = -1; Offers.Clear(); Regulator.Value = 2; Brake.Value = 0; warnedStretch = -1; stopQ = 0;
            int crew = Mathf.Max(1, PlayerCharacter.All.Count);
            float mean = (5f + leg * 2.3f) * (0.55f + 0.45f * crew);
            CrowdTotal.Value = Mathf.Max(3, Mathf.RoundToInt(mean * Random.Range(0.75f, 1.35f)));
            CrowdFed.Value = 0; lastWarned = 0;
            ScheduleAttacks(leg);
            Announce($"Next stop: {Route.Stops[leg + 1]}. Nobody knows how many are waiting.", false);
        }

        void TickTravel()
        {
            float remaining = Route.StopDistance(Leg.Value + 1) - Distance.Value;
            if (lastWarned == 0 && remaining < 420f) { lastWarned = 1; Announce($"{Route.Stops[Leg.Value + 1]} is close. Finish the last meals.", false); }
            if (remaining <= 0.02f) ArriveAtStop();
        }

        void ArriveAtStop()
        {
            Distance.Value = Route.StopDistance(Leg.Value + 1);
            JudgeStop(); Speed.Value = 0; Leg.Value++; CurPhase.Value = Phase.Station; PhaseTimer.Value = StationSeconds; DepartTimer.Value = -1;
            ClearEnemies();
            FxRpc(Fx.Bell, new Vector3(0, 4, 8), default);
            Announce($"{Route.Stops[Leg.Value]}: {CrowdTotal.Value} people are waiting. Carry the meals to the table.", true);
            int crew = Mathf.Max(1, PlayerCharacter.All.Count);
            var loot = new List<ItemId> { ItemId.SupplyCrate, ItemId.CoalSack };
            for (int i = 1; i < crew + 1; i++) loot.Add((ItemId)Random.Range((int)ItemId.SupplyCrate, (int)ItemId.AmmoBox + 1));
            if (!loot.Contains(ItemId.AmmoBox)) loot.Add(ItemId.AmmoBox);
            for (int i = 0; i < loot.Count; i++)
            {
                var pos = new Vector3(6.2f + (i % 2) * 1.0f, TrainLayout.PlatformTopY, 9f - i * 1.5f);
                platformLoot.Add(WorldItem.ServerSpawn(new ItemStack(loot[i], 1), pos));
            }
            for (int i = 0; i < PlayerCharacter.All.Count; i++)
            {
                var p = PlayerCharacter.All[i];
                if (p.Life.Value != LifeState.Alive) p.ServerRespawn(true, 0.6f);
                p.ServerWake();
            }
        }

        float serveClock, stopQ;
        void TickStation(float dt)
        {
            PhaseTimer.Value = Mathf.Max(0, PhaseTimer.Value - dt);
            var table = ServingTable.I;
            serveClock += dt;
            if (table != null && serveClock > 0.55f && table.Servings.Value > 0 && CrowdFed.Value < CrowdTotal.Value)
            {
                serveClock = 0;
                if (Random.value >= Mods.Crew(Stat.RationStretch)) table.Servings.Value--;
                CrowdFed.Value++; TotalFed.Value++; stopQ += table.Quality.Value; ServedQ.Value += (table.Quality.Value - ServedQ.Value) / TotalFed.Value;
                FxRpc(Fx.Served, table.transform.position, default);
                if (CrowdFed.Value == CrowdTotal.Value) Announce("Everyone is fed. Pull the lever when you are ready to leave.", false);
            }
            if (DepartTimer.Value < 0 && PhaseTimer.Value <= 0)
            {
                DepartTimer.Value = 10f; FxRpc(Fx.Whistle, new Vector3(0, 4, 14), default);
                Announce("The storm front is here. The train leaves in 10 seconds!", true);
            }
            else if (DepartTimer.Value < 0 && PhaseTimer.Value < 30f && lastWarned < 2) { lastWarned = 2; Announce("Storm front closing in. 30 seconds.", true); }
            if (DepartTimer.Value >= 0)
            {
                DepartTimer.Value = Mathf.Max(0, DepartTimer.Value - dt);
                if (DepartTimer.Value <= 0) FinishStation();
            }
        }

        void FinishStation()
        {
            foreach (var p in PlayerCharacter.All)
                if (!p.IsOut && !p.OnGun && !TrainLayout.OnTrain(p.Position)) p.ServerKill("left behind on the platform");
            foreach (var w in platformLoot) if (w != null && w.IsSpawned && !TrainLayout.OnTrain(w.transform.position)) w.NetworkObject.Despawn();
            platformLoot.Clear();

            int missed = CrowdTotal.Value - CrowdFed.Value;
            float share = CrowdTotal.Value > 0 ? CrowdFed.Value / (float)CrowdTotal.Value : 1f;
            TotalMissed.Value += missed;
            float taste = CrowdFed.Value > 0 ? stopQ / CrowdFed.Value : ItemStack.Plain;
            Hope.Value = Mathf.Clamp(Hope.Value + (missed == 0 ? 12f : -(1f - share) * 45f * (1f - Mods.Crew(Stat.HopeShield))) + (taste - ItemStack.Plain) * .2f * share, 0, 100);
            if (ServingTable.I != null) ServingTable.I.Servings.Value = 0;

            if (PlayerCharacter.All.All(p => p.IsFinished)) { EndRun(EndReason.CrewDead); return; }
            if (Hope.Value <= 0) { EndRun(EndReason.NoHope); return; }
            if (Leg.Value >= Route.Legs) { EndRun(EndReason.Victory); return; }

            // Reward quality: mostly the share fed, plus a bonus for feeding a big crowd.
            float score = Mathf.Clamp01(share * 0.8f + Mathf.Clamp01(CrowdFed.Value / 40f) * 0.3f + (taste - ItemStack.Plain) * .004f);
            Offers.Clear();
            foreach (var o in Upgrades.Roll(new System.Random(Random.Range(0, int.MaxValue)), score, Mods.Crew(Stat.Luck), i => Picks.Contains(i))) Offers.Add(o);
            foreach (var p in PlayerCharacter.All) p.Vote.Value = -1;
            PhaseTimer.Value = RewardSeconds; CurPhase.Value = Phase.Reward;
        }

        void TickReward(float dt)
        {
            PhaseTimer.Value = Mathf.Max(0, PhaseTimer.Value - dt);
            if (PhaseTimer.Value > 0 && !PlayerCharacter.All.All(p => p.Vote.Value >= 0)) return;
            var votes = new int[Offers.Count];
            foreach (var p in PlayerCharacter.All) if (p.Vote.Value >= 0 && p.Vote.Value < votes.Length) votes[p.Vote.Value]++;
            var top = Enumerable.Range(0, votes.Length).Where(i => votes[i] == votes.Max()).ToList();
            if (top.Count > 0)
            {
                int id = Offers[top[Random.Range(0, top.Count)]];
                Picks.Add(id); Mods.Rebuild();
                Announce($"The crew took: {Upgrades.All[id].Name}", false);
            }
            Restock();
            BeginLeg(Leg.Value);
        }

        void Restock()
        {
            int crew = Mathf.Max(1, PlayerCharacter.All.Count);
            foreach (var d in Dispenser.Crates) d.ServerAdd(2 + crew + (int)Mods.Crew(Stat.FoodRestock));
            CoalStock.Value = Mathf.Min(CoalCap, CoalStock.Value + 6 + crew + (int)Mods.Crew(Stat.CoalRestock));
            Ammo.Value += 20; Fausts.Value += 1 + (int)Mods.Crew(Stat.FaustRestock);
            Hull.Value = Mathf.Min(100, Hull.Value + 10);
        }

        void EndRun(EndReason why)
        {
            ClearEnemies(); Warp.Value = false; Speed.Value = 0; BarricadeAt.Value = -1;
            int reached = Leg.Value;
            float stamps = TotalFed.Value * (1f + Mathf.Clamp01((ServedQ.Value - ItemStack.Plain) / 50f) * .4f) + CleanStops.Value * 3 + reached * 8 + (why == EndReason.Victory ? 60 : 0);
            Stamps.Value = Mathf.RoundToInt(stamps); // set before the phase so clients bank the right amount
            Ending.Value = why; CurPhase.Value = Phase.GameOver;
        }

        [Rpc(SendTo.Server)]
        public void ReturnToDepotRpc(RpcParams p = default)
        {
            if (p.Receive.SenderClientId == NetworkManager.ServerClientId && CurPhase.Value == Phase.GameOver) ServerReset(Phase.Depot);
        }

        // ---- Sleeping ------------------------------------------------------------------------------------------

        void TickWarp()
        {
            bool all = CurPhase.Value == Phase.Travel && !AttackActive.Value && BarricadeAt.Value < 0 && PlayerCharacter.All.Any(p => !p.IsOut);
            foreach (var p in PlayerCharacter.All) if (!p.IsOut && p.BunkIndex.Value < 0) { all = false; break; }
            float remaining = Route.StopDistance(Leg.Value + 1) - Distance.Value;
            if (all && remaining < 110f) { WakeAll("The brakes are squealing. You have arrived."); all = false; }
            if (all && Fuel.Value < 14f) { WakeAll("The cold wakes you. The fire is dying!"); all = false; }
            Warp.Value = all;
        }

        public void WakeAll(string why)
        {
            bool any = false;
            foreach (var p in PlayerCharacter.All) if (p.BunkIndex.Value >= 0) { p.ServerWake(); any = true; }
            if (any) Announce(why, true);
        }

        // ---- Messages to everyone ------------------------------------------------------------------------------

        public void Announce(string text, bool urgent) => AnnounceRpc(new FixedString128Bytes(text.Length > 120 ? text.Substring(0, 120) : text), urgent);

        [Rpc(SendTo.ClientsAndHost)] void AnnounceRpc(FixedString128Bytes text, bool urgent) => Announced?.Invoke(text.ToString(), urgent);
        [Rpc(SendTo.ClientsAndHost)] public void FxRpc(Fx fx, Vector3 pos, Vector3 dir) => FxManager.Play(fx, pos, dir);
    }
}
