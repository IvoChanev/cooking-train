using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>What pointing at something would do. Text null means there is nothing to show.</summary>
    public struct InteractInfo
    {
        public string Text; public bool Can; public float Hold;
        public static InteractInfo Do(string text, float hold = 0) => new() { Text = text, Can = true, Hold = hold };
        public static InteractInfo Say(string text) => new() { Text = text };
        public static InteractInfo Nothing => default;
    }

    /// <summary>
    /// Anything a player can use with E. Query runs on every machine and only reads networked state,
    /// ServerUse runs on the server after it has checked Query again.
    /// </summary>
    public abstract class Interactable : NetworkBehaviour
    {
        public static readonly List<Interactable> All = new();
        public Transform usePoint;
        public virtual Vector3 UsePoint => usePoint != null ? usePoint.position : transform.position;
        public virtual float Reach => 2.6f;
        public virtual bool NeedsHands => true;

        public abstract InteractInfo Query(PlayerCharacter p);
        public abstract void ServerUse(PlayerCharacter p);
        public virtual void ServerReset() { }
        /// <summary>Called every frame on the using player's machine while they hold the key.</summary>
        public virtual void LocalHoldTick(PlayerCharacter p, float dt) { }

        public override void OnNetworkSpawn() { if (!All.Contains(this)) All.Add(this); }
        public override void OnNetworkDespawn() { All.Remove(this); }
        public override void OnDestroy() { All.Remove(this); base.OnDestroy(); }

        float soundClock;
        protected void HoldSound(Sfx s, float every, float dt)
        {
            soundClock -= dt;
            if (soundClock > 0) return;
            soundClock = every; AudioManager.Play(s, UsePoint, .7f, Random.Range(.92f, 1.08f));
        }
    }
}
