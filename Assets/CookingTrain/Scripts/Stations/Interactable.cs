using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>What pointing at something would do. Text null means there is nothing to show.</summary>
    public struct InteractInfo
    {
        public string Text; public bool Can; public float Hold;
        /// <summary>Held with E and worked with the mouse, like a lever.</summary>
        public bool Grip;
        /// <summary>A brass dial next to the prompt: needle position and the golden part, all 0 to 1.</summary>
        public bool HasDial; public float Dial, Lo, Hi;
        public InteractInfo WithDial(float at, float lo, float hi) { HasDial = true; Dial = Mathf.Clamp01(at); Lo = lo; Hi = hi; return this; }
        public static InteractInfo Hand(string text) => new() { Text = text, Can = true, Grip = true };
        public static InteractInfo Do(string text, float hold = 0) => new() { Text = text, Can = true, Hold = hold };
        public static InteractInfo Say(string text) => new() { Text = text };
        public static InteractInfo Nothing => default;
    }

    /// <summary>A moment of timing: the needle runs round once and wants stopping in the golden part.</summary>
    public struct SkillCheck
    {
        public string Text; public float Lo, Hi, Time;
        public SkillCheck(string text, float lo, float hi, float time) { Text = text; Lo = lo; Hi = hi; Time = time; }
        /// <summary>1 in the middle of the gold, .6 at its edge, falling to 0 outside it.</summary>
        public float Score(float at) { float mid = (Lo + Hi) / 2, half = Mathf.Max(.001f, (Hi - Lo) / 2), d = Mathf.Abs(at - mid) / half; return d <= 1 ? 1f - d * d * .4f : Mathf.Clamp01(.5f - (d - 1) * .5f); }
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
        /// <summary>The same with a result between 0 and 1 from a timing dial. Plain uses arrive with .5.</summary>
        public virtual void ServerUse(PlayerCharacter p, float skill) => ServerUse(p);
        /// <summary>True when using this needs a moment of timing first.</summary>
        public virtual bool Check(PlayerCharacter p, out SkillCheck c) { c = default; return false; }
        /// <summary>Runs on the using player's machine while they grip this and move the mouse.</summary>
        public virtual void LocalGrip(PlayerCharacter p, Vector2 move, float dt) { }
        public virtual void LocalGripEnd(PlayerCharacter p, bool tapped) { }
        /// <summary>Where the player's hand goes while they use this.</summary>
        public virtual Transform HandHold => null;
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
