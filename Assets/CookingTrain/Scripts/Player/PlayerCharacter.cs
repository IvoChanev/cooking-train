using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>Movement state each player sends about themselves.</summary>
    public struct Pose : INetworkSerializable, IEquatable<Pose>
    {
        public Vector3 Pos; public float Yaw, Pitch; public bool Armed, Grounded;
        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        { s.SerializeValue(ref Pos); s.SerializeValue(ref Yaw); s.SerializeValue(ref Pitch); s.SerializeValue(ref Armed); s.SerializeValue(ref Grounded); }
        public bool Equals(Pose o) => Pos == o.Pos && Yaw == o.Yaw && Pitch == o.Pitch && Armed == o.Armed && Grounded == o.Grounded;
    }

    /// <summary>Networked state of one crew member. The server owns vitals and items, the player owns movement.</summary>
    public class PlayerCharacter : NetworkBehaviour
    {
        public static readonly List<PlayerCharacter> All = new();
        public static PlayerCharacter Local { get; private set; }
        public const float BleedSeconds = 45f;

        public readonly NetworkVariable<FixedString32Bytes> DisplayName = new();
        public readonly NetworkVariable<uint> SkillBits = new();
        public readonly NetworkVariable<float> Health = new(100f);
        public readonly NetworkVariable<float> Warmth = new(100f);
        public readonly NetworkVariable<LifeState> Life = new();
        public readonly NetworkVariable<float> Bleed = new();
        public readonly NetworkVariable<ItemStack> Held = new();
        public readonly NetworkVariable<WeaponId> Weapon = new();
        public readonly NetworkVariable<int> Mag = new();
        public readonly NetworkVariable<int> Reserve = new();
        public readonly NetworkVariable<int> BunkIndex = new(-1);
        public readonly NetworkVariable<bool> GunUser = new();
        public readonly NetworkVariable<int> Vote = new(-1);
        public readonly NetworkVariable<Pose> NetPose = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>Raised on the owner when hurt; the value is the damage taken.</summary>
        public event Action<float> Hurt;
        public event Action Fired;

        public Vector3 Position => IsOwner ? transform.position : NetPose.Value.Pos;
        public bool IsOut => Life.Value != LifeState.Alive;
        /// <summary>A lone player gets back up by themselves once per leg.</summary>
        public bool CanSelfRevive => Life.Value == LifeState.Downed && All.Count == 1 && secondWindLeg != GameManager.I.Leg.Value && !Lost(Position);
        /// <summary>Out of the run unless somebody else helps.</summary>
        public bool IsFinished => IsOut && !CanSelfRevive;
        public bool OnGun => GunUser.Value;
        public bool Busy => IsOut || BunkIndex.Value >= 0 || GunUser.Value;
        public float MaxHealth => 100f + Mods.For(this, Stat.MaxHealth);
        public int ColorIndex => (int)(OwnerClientId % 4);

        int secondWindLeg = -1;
        float lastHurtAt;

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            All.Sort((a, b) => a.OwnerClientId.CompareTo(b.OwnerClientId));
            SkillBits.OnValueChanged += (_, _) => Mods.Rebuild();
            if (IsOwner)
            {
                Local = this;
                transform.position = TrainLayout.SpawnPoint(ColorIndex);
                NetPose.Value = new Pose { Pos = transform.position, Yaw = 180f };
                IntroduceRpc(new FixedString32Bytes(Trim(SaveData.Current.playerName)), SaveData.Current.skills);
            }
            Mods.Rebuild();
        }

        /// <summary>Sends a changed name or newly bought skills to the host.</summary>
        public void Reintroduce() => IntroduceRpc(new FixedString32Bytes(Trim(SaveData.Current.playerName)), SaveData.Current.skills);

        static string Trim(string s) => string.IsNullOrWhiteSpace(s) ? "Cook" : s.Length > 14 ? s.Substring(0, 14) : s;

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            if (Local == this) Local = null;
            Mods.Rebuild();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void IntroduceRpc(FixedString32Bytes displayName, uint skills)
        {
            DisplayName.Value = displayName;
            SkillBits.Value = skills & ((1u << Skills.All.Length) - 1);
            Mods.Rebuild();
            Health.Value = MaxHealth;
        }

        void Update() { if (IsServer && IsSpawned) TickVitals(Mathf.Min(Time.deltaTime, .1f)); }

        // ---- Vitals (server) -----------------------------------------------------------------------------------

        void TickVitals(float dt)
        {
            var gm = GameManager.I;
            if (gm == null || gm.CurPhase.Value == Phase.GameOver || Life.Value == LifeState.Dead) return;
            var pos = Position;

            if (Life.Value == LifeState.Downed)
            {
                bool outside = TrainLayout.CarAt(pos) < 0;
                Bleed.Value -= dt * (outside && gm.CurPhase.Value == Phase.Travel ? 2.5f : 1f);
                if (CanSelfRevive && Bleed.Value < BleedSeconds - 5f)
                {
                    secondWindLeg = gm.Leg.Value;
                    ServerRevive(35f);
                    gm.Announce("You drag yourself up. It will not work twice on this leg.", true);
                }
                else if (Bleed.Value <= 0 || Lost(pos)) ServerKill("frozen");
                return;
            }

            if (Lost(pos)) { ServerKill("lost in the snow"); return; }

            float scale = gm.Warp.Value ? 2f : 1f;
            float rate = gm.CurPhase.Value is Phase.Depot or Phase.Reward ? 6f : gm.WarmthRate(pos, Mods.For(this, Stat.ColdResist)) * (OnGun ? .32f : 1f); // the sandbags keep the worst of the wind off
            if (BunkIndex.Value >= 0 && rate > -2f) rate += 2.5f;
            Warmth.Value = Mathf.Clamp(Warmth.Value + rate * dt * scale, 0, 100);

            if (Warmth.Value <= 0) ServerDamage(13f * dt, true);
            else if (Warmth.Value > 60 && Time.time - lastHurtAt > 6f)
                Health.Value = Mathf.Min(MaxHealth, Health.Value + (BunkIndex.Value >= 0 ? 4f : .7f) * dt * scale);
        }

        static bool Lost(Vector3 p) => p.z < -62f || p.y < -15f || Mathf.Abs(p.x) > 85f || p.z > 95f;

        public void ServerDamage(float amount, bool silent = false)
        {
            if (Life.Value != LifeState.Alive || GameManager.I.CurPhase.Value is Phase.GameOver or Phase.Reward or Phase.Depot) return;
            if (!silent) { lastHurtAt = Time.time; HurtRpc(amount); if (BunkIndex.Value >= 0) ServerWake(); }
            Health.Value = Mathf.Max(0, Health.Value - amount);
            if (Health.Value > 0) return;
            ServerWake(); ServerLeaveGun(); ServerDrop();
            Life.Value = LifeState.Downed; Bleed.Value = BleedSeconds;
            GameManager.I.Announce(All.Count > 1 ? $"{DisplayName.Value} is down! Hold E to revive." : "You are down...", true);
        }

        [Rpc(SendTo.Owner)] void HurtRpc(float amount) => Hurt?.Invoke(amount);

        /// <summary>Drops the player straight to downed, skipping health. Used by automated checks.</summary>
        public void ServerForceDown() => ServerDamage(9999f);

        public void ServerKill(string how)
        {
            if (Life.Value == LifeState.Dead) return;
            ServerWake(); ServerLeaveGun(); Held.Value = ItemStack.None;
            Life.Value = LifeState.Dead; Health.Value = 0;
            GameManager.I.Announce($"{DisplayName.Value}: {how}.", true);
        }

        public void ServerRevive(float health)
        {
            Life.Value = LifeState.Alive; Health.Value = Mathf.Min(MaxHealth, health); Warmth.Value = Mathf.Max(Warmth.Value, 45f);
        }

        /// <summary>Full reset at the start of a run, or a return to life on a station platform.</summary>
        public void ServerRespawn(bool onPlatform, float healthShare)
        {
            ServerWake(); ServerLeaveGun();
            Life.Value = LifeState.Alive; Health.Value = MaxHealth * healthShare; Warmth.Value = 100f; Held.Value = ItemStack.None; Bleed.Value = 0;
            if (!onPlatform) { Weapon.Value = WeaponId.Ladle; Mag.Value = Reserve.Value = 0; secondWindLeg = -1; Vote.Value = -1; }
            TeleportRpc(onPlatform ? TrainLayout.PlatformSpawn(ColorIndex) : TrainLayout.SpawnPoint(ColorIndex), onPlatform ? 270f : 180f);
        }

        [Rpc(SendTo.Owner)]
        public void TeleportRpc(Vector3 pos, float yaw) { if (TryGetComponent<PlayerController>(out var c)) c.Teleport(pos, yaw); }

        // ---- Items (server) ------------------------------------------------------------------------------------

        public int CarryLimit(ItemId id) => Items.MaxCarry(id) + (id == ItemId.Coal ? (int)Mods.For(this, Stat.CoalCarry) : 0);
        public int RoomFor(ItemId id) => Held.Value.Empty ? CarryLimit(id) : Held.Value.Id == id ? Mathf.Max(0, CarryLimit(id) - Held.Value.Count) : 0;

        /// <summary>Adds up to count of an item to the hands and returns how many fitted.</summary>
        public int ServerGive(ItemId id, int count, int quality = ItemStack.Plain)
        {
            int n = Mathf.Min(count, RoomFor(id));
            if (n > 0) Held.Value = Held.Value.Empty ? new ItemStack(id, n, quality) : Held.Value.Plus(n, quality);
            return n;
        }

        void ServerDrop()
        {
            if (Held.Value.Empty) return;
            WorldItem.ServerSpawn(Held.Value, WorldItem.RestingPoint(Position + Vector3.up * .8f), Position + Vector3.up * 1.1f);
            Held.Value = ItemStack.None;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void DropRpc(Vector3 at)
        {
            if (Held.Value.Empty || Busy) return;
            if ((at - Position).magnitude > 3.6f) at = Position + Vector3.up * .5f;
            WorldItem.ServerSpawn(Held.Value, WorldItem.RestingPoint(at), Position + Vector3.up * 1.25f);
            Held.Value = ItemStack.None;
        }

        // ---- Interaction (server) ------------------------------------------------------------------------------

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void InteractRpc(NetworkBehaviourReference target, float skill = .5f)
        {
            if (Life.Value != LifeState.Alive || !target.TryGet(out Interactable it)) return;
            float away = (it.UsePoint - (Position + Vector3.up)).magnitude; var info = it.Query(this);
            bool ok = away <= it.Reach + 1.5f && info.Can;
#if DEVELOPMENT_BUILD
            if (!ok) Debug.Log($"[AP] REFUSED {it.name} for player {OwnerClientId}: {away:0.0} m away, reach {it.Reach + 1.5f:0.0}, prompt \"{info.Text}\"");
#endif
            if (ok) it.ServerUse(this, Mathf.Clamp01(skill));
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)] public void LeaveSeatRpc() { ServerWake(); ServerLeaveGun(); }
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)] public void VoteRpc(int offer) { if (GameManager.I.CurPhase.Value == Phase.Reward) Vote.Value = Mathf.Clamp(offer, 0, 2); }

        public void ServerWake()
        {
            if (BunkIndex.Value < 0) return;
            var b = Bunk.All.Find(x => x.Index == BunkIndex.Value);
            BunkIndex.Value = -1;
            TeleportRpc(b != null ? b.StandPoint : TrainLayout.SpawnPoint(0), 0f);
        }

        public void ServerLeaveGun()
        {
            if (!GunUser.Value) return;
            GunUser.Value = false;
            TeleportRpc(GunLadder.I != null ? GunLadder.I.StandPoint : TrainLayout.SpawnPoint(0), 180f);
        }

        // ---- Shooting ------------------------------------------------------------------------------------------

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void FireRpc(Vector3 from, Vector3 to, NetworkBehaviourReference enemy, bool hit)
        {
            if (IsOut) return;
            WeaponInfo w; float dmg;
            if (GunUser.Value) { w = WeaponInfo.Mg; dmg = w.Damage * (1f + Mods.Crew(Stat.MgDamage)); }
            else
            {
                w = WeaponInfo.Get(Weapon.Value); dmg = w.Damage * (1f + Mods.For(this, Stat.WeaponDamage));
                if (w.Mag > 0) { if (Mag.Value <= 0) return; Mag.Value--; }
                if (Weapon.Value == WeaponId.Faust) Weapon.Value = WeaponId.Ladle;
            }
            if (hit && enemy.TryGet(out Enemy e) && e.IsSpawned) e.ServerDamage(dmg * (e.Armored ? w.ArmorFactor : 1f), to);
            if (w.Name == "Panzerfaust")
                foreach (var other in Enemy.All.ToArray())
                    if (!other.Armored && (other.transform.position - to).magnitude < 5f) other.ServerDamage(80f, to);
            ShotFxRpc(from, to, hit, w.Name == "Roof gun" ? (byte)255 : w.Name == "Panzerfaust" ? (byte)WeaponId.Faust : (byte)Weapon.Value);
        }

        [Rpc(SendTo.NotOwner)] void ShotFxRpc(Vector3 from, Vector3 to, bool hit, byte weapon) { Fired?.Invoke(); FxManager.Shot(from, to, hit, weapon); }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void ReloadRpc()
        {
            var w = WeaponInfo.Get(Weapon.Value);
            int n = Mathf.Min(w.Mag - Mag.Value, Reserve.Value);
            if (n > 0) { Mag.Value += n; Reserve.Value -= n; }
        }
    }
}
