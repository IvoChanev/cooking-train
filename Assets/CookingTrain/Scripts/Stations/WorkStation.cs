using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    public enum HandShape : byte { Grip, Trigger, Open, Cup, Flat }

    /// <summary>What the player does with the mouse while bent over a job.</summary>
    public struct WorkInput { public Vector2 Mouse; public bool Click; }

    /// <summary>
    /// A job done up close: one player at a time leans in, the camera moves to the work and the mouse drives their hands.
    /// The server decides who has the job; the minigame itself runs on that player's machine and reports each step.
    /// </summary>
    public abstract class WorkStation : Interactable
    {
        public const ulong Nobody = ulong.MaxValue;
        public Transform view;
        public readonly NetworkVariable<ulong> Worker = new(Nobody);
        /// <summary>The job this machine's player is doing right now.</summary>
        public static WorkStation Current { get; private set; }

        /// <summary>Hands for the first person view while working, in world space.</summary>
        public UnityEngine.Pose HandL, HandR; public bool ShowL, ShowR; public HandShape ShapeL, ShapeR;

        public PlayerCharacter WorkerPlayer { get { if (Worker.Value == Nobody) return null; foreach (var p in PlayerCharacter.All) if (p.OwnerClientId == Worker.Value) return p; return null; } }
        public abstract WorkPose Pose { get; }
        public abstract string Hint { get; }
        /// <summary>Progress of the job, 0 to 1.</summary>
        public abstract float Done01 { get; }
        public abstract void WorkTick(PlayerCharacter me, WorkInput input, float dt);
        protected virtual void WorkBegin(PlayerCharacter me) { }
        protected virtual void WorkEnd() { }

        protected bool TakenByOther(PlayerCharacter p, out InteractInfo info)
        {
            var w = WorkerPlayer; bool taken = w != null && w != p; info = taken ? InteractInfo.Say($"{w.DisplayName.Value} is working here") : default; return taken;
        }

        public override void ServerReset() => Worker.Value = Nobody;
        public void Leave() { if (Current == this) { WorkEnd(); Current = null; } LeaveRpc(); }
        [Rpc(SendTo.Server)] void LeaveRpc(RpcParams r = default) { if (Worker.Value == r.Receive.SenderClientId) Worker.Value = Nobody; }
        protected bool From(RpcParams r) => Worker.Value == r.Receive.SenderClientId;

        public override void OnNetworkDespawn() { if (Current == this) Current = null; base.OnNetworkDespawn(); }

        protected virtual void Update()
        {
            if (!IsSpawned) return;
            if (IsServer && Worker.Value != Nobody) { var w = WorkerPlayer; if (w == null || w.Busy || (w.Position + Vector3.up - UsePoint).magnitude > Reach + 1.6f) Worker.Value = Nobody; }
            var me = PlayerCharacter.Local; bool mine = me != null && Worker.Value == me.OwnerClientId;
            if (mine && Current != this) { if (Current != null) Current.WorkEnd(); Current = this; WorkBegin(me); }
            else if (!mine && Current == this) { WorkEnd(); Current = null; }
        }

        protected static void Place(Transform t, Vector3 pos, Quaternion rot, float k) { t.localPosition = Vector3.Lerp(t.localPosition, pos, k); t.localRotation = Quaternion.Slerp(t.localRotation, rot, k); }
        protected UnityEngine.Pose World(Vector3 local, Quaternion rot) => new(transform.TransformPoint(local), transform.rotation * rot);
    }

    /// <summary>How the rest of the crew sees somebody working.</summary>
    public enum WorkPose : byte { None, Chop, Knead, Stir, Shovel }
}
