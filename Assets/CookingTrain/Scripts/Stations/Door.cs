using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>Sliding carriage door. Left open, it lets the heat out.</summary>
    public class Door : Interactable
    {
        public static new readonly List<Door> All = new();
        public int car; public Transform panel; public Collider blocker;
        public int Car => car;
        public readonly NetworkVariable<bool> Open = new();
        public override bool NeedsHands => false;
        public override void OnNetworkSpawn() { base.OnNetworkSpawn(); All.Add(this); Open.OnValueChanged += (_, _) => AudioManager.Play(Sfx.Door, transform.position, .8f); }
        public override void OnNetworkDespawn() { base.OnNetworkDespawn(); All.Remove(this); }
        public override void ServerReset() => Open.Value = false;
        public override InteractInfo Query(PlayerCharacter p) => InteractInfo.Do(Open.Value ? "Close the door" : "Open the door");
        public override void ServerUse(PlayerCharacter p) => Open.Value = !Open.Value;
        void Update()
        {
            if (!IsSpawned) return;
            panel.localPosition = Vector3.MoveTowards(panel.localPosition, new Vector3(Open.Value ? 1.02f : 0, 0, 0), Time.deltaTime * 4.5f);
            // A door never closes on somebody who is standing in it.
            var me = PlayerController.Local; bool inWay = me != null && !blocker.enabled && Mathf.Abs(me.transform.position.z - transform.position.z) < .42f && Mathf.Abs(me.transform.position.x - transform.position.x) < 1.2f && Mathf.Abs(me.transform.position.y - TrainLayout.FloorY) < 1f;
            blocker.enabled = panel.localPosition.x < .6f && !inWay;
        }
    }
}
