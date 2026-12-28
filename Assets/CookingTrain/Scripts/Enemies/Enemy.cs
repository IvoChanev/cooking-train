using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>Base for everything that attacks the train. The server moves it, NetworkTransform copies it to clients.</summary>
    public abstract class Enemy : NetworkBehaviour
    {
        /// <summary>Living enemies only.</summary>
        public static readonly List<Enemy> All = new();
        public readonly NetworkVariable<float> Health = new(100f);
        public readonly NetworkVariable<bool> Dead = new();
        [System.NonSerialized] public float StartHealth = 100f;
        public virtual bool Armored => false;
        protected float deadFor;

        public override void OnNetworkSpawn() { if (IsServer) Health.Value = StartHealth; if (!Dead.Value) All.Add(this); Dead.OnValueChanged += (_, d) => { if (d) { All.Remove(this); OnDied(); } }; }
        public override void OnNetworkDespawn() => All.Remove(this);

        public void ServerDamage(float amount, Vector3 at)
        {
            if (Dead.Value) return;
            Health.Value -= amount;
            if (Health.Value > 0) return;
            Dead.Value = true; GameManager.I.Kills.Value++;
        }

        void Update()
        {
            if (!IsSpawned || GameManager.I == null) return;
            float dt = Mathf.Min(Time.deltaTime, .1f);
            if (IsServer) { if (Dead.Value) { deadFor += dt; ServerDying(dt); } else ServerThink(dt); }
            if (IsSpawned) Animate(dt);
        }

        protected abstract void ServerThink(float dt);
        protected abstract void ServerDying(float dt);
        protected virtual void Animate(float dt) { }
        protected virtual void OnDied() { }
        protected void Leave() => NetworkObject.Despawn();
    }
}
