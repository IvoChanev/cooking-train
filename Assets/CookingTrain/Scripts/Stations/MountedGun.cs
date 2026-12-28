using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>Drives the roof gun model from whoever is using it.</summary>
    public class MountedGun : MonoBehaviour
    {
        public Transform yawPivot, pitchPivot, muzzle;
        static MountedGun i;
        public static Vector3 MuzzlePoint => i != null ? i.muzzle.position : TrainLayout.GunSeat;
        void Awake() => i = this;
        void LateUpdate()
        {
            PlayerCharacter user = null;
            foreach (var p in PlayerCharacter.All) if (p.GunUser.Value) user = p;
            float y, x;
            if (user == null) { y = 180f; x = 8f; }
            else if (user.IsOwner && PlayerController.Local != null) { y = PlayerController.Local.Yaw; x = PlayerController.Local.Pitch - PlayerController.Local.Recoil; }
            else { y = user.NetPose.Value.Yaw; x = user.NetPose.Value.Pitch; }
            float k = user != null && user.IsOwner ? 1f : Time.deltaTime * 12f;
            yawPivot.localRotation = Quaternion.Slerp(yawPivot.localRotation, Quaternion.Euler(0, y, 0), k);
            pitchPivot.localRotation = Quaternion.Slerp(pitchPivot.localRotation, Quaternion.Euler(x, 0, 0), k);
        }
    }
}
