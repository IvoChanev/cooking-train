using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    public class VentValve : Interactable
    {
        public Transform wheel; float spin;
        public override InteractInfo Query(PlayerCharacter p)
        {
            float v = GameManager.I.Pressure.Value;
            return v > 40 ? InteractInfo.Do(v > GameManager.RedLine ? "VENT THE BOILER" : "Vent steam (loses pressure)", .6f) : InteractInfo.Say("Vent valve: pressure is low");
        }
        public override void LocalHoldTick(PlayerCharacter p, float dt) { spin += dt * 260f; HoldSound(Sfx.Creak, .35f, dt); }
        public override void ServerUse(PlayerCharacter p) => GameManager.I.ServerVent();
        public override bool NeedsHands => false;
        public override Transform HandHold => wheel;
        void Update() { if (wheel) wheel.localRotation = Quaternion.Euler(0, 0, spin); }
    }
}
