using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>A spot in a carriage wall that can be blown open and patched again.</summary>
    public class Breach : Interactable
    {
        public static new readonly List<Breach> All = new();
        public int car; public GameObject hole, patch; public ParticleSystem snow;
        public int Car => car;
        public readonly NetworkVariable<bool> Open = new();
        public readonly NetworkVariable<bool> Patched = new();
        public override void OnNetworkSpawn() { base.OnNetworkSpawn(); All.Add(this); }
        public override void OnNetworkDespawn() { base.OnNetworkDespawn(); All.Remove(this); }
        public override void ServerReset() { Open.Value = false; Patched.Value = false; }
        public override bool NeedsHands => false;
        public override InteractInfo Query(PlayerCharacter p) => Open.Value ? InteractInfo.Do("Patch the hole", 3.2f / (1f + Mods.For(p, Stat.RepairSpeed))) : InteractInfo.Nothing;
        public override void ServerUse(PlayerCharacter p) { Open.Value = false; Patched.Value = true; GameManager.I.Hull.Value = Mathf.Min(100, GameManager.I.Hull.Value + 4); }
        public override void LocalHoldTick(PlayerCharacter p, float dt) => HoldSound(Sfx.Hammer, .42f, dt);
        void Update()
        {
            if (!IsSpawned) return;
            hole.SetActive(Open.Value); patch.SetActive(!Open.Value && Patched.Value);
            var e = snow.emission; if (e.enabled != Open.Value) e.enabled = Open.Value;
        }
    }
}
