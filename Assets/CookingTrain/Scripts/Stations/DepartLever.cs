using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>Starts the run at the depot and leaves the station once people are fed.</summary>
    public class DepartLever : Interactable
    {
        public Transform handle;
        public override bool NeedsHands => false;
        public override InteractInfo Query(PlayerCharacter p)
        {
            var g = GameManager.I;
            return g.CurPhase.Value switch
            {
                Phase.Depot => InteractInfo.Do("Start the journey", .8f),
                Phase.Station when g.DepartTimer.Value < 0 => InteractInfo.Do(g.CrowdFed.Value < g.CrowdTotal.Value ? $"Depart and leave {g.CrowdTotal.Value - g.CrowdFed.Value} hungry" : "Depart", .8f),
                Phase.Station => InteractInfo.Say("Departing..."),
                _ => InteractInfo.Say("The throttle is open")
            };
        }
        public override void ServerUse(PlayerCharacter p) => GameManager.I.ServerPullLever();
        void Update()
        {
            if (!IsSpawned || !handle) return;
            bool go = GameManager.I.CurPhase.Value == Phase.Travel || GameManager.I.DepartTimer.Value >= 0;
            handle.localRotation = Quaternion.Slerp(handle.localRotation, Quaternion.Euler(go ? 35f : -30f, 0, 0), Time.deltaTime * 6f);
        }
    }
}
