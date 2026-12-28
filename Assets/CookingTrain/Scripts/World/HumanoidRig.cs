using UnityEngine;

namespace CookingTrain
{
    public enum RigPose : byte { Stand, Downed, Dead, Lie, Gunner }

    /// <summary>Stiff, hand-swung limbs for crew, raiders and villagers.</summary>
    public class HumanoidRig : MonoBehaviour
    {
        public Transform body, head, armL, armR, legL, legR, hand;
        public float Speed { get; set; }
        public bool Aiming { get; set; }
        public bool Carrying { get; set; }
        public bool Shivering { get; set; }
        public float LookPitch { get; set; }
        public RigPose Pose { get; set; }
        float phase, swing = 1f, blend; Quaternion aL, aR;

        void Awake() => phase = Random.value * 6f;
        public void Swing() => swing = 0f;

        void LateUpdate()
        {
            float dt = Time.deltaTime; swing = Mathf.Min(1f, swing + dt * 2.6f);
            phase += dt * (1.2f + Speed * 2.5f);
            float walk = Mathf.Clamp01(Speed / 3f), s = Mathf.Sin(phase * 1.6f) * 42f * walk;
            legL.localRotation = Quaternion.Euler(s, 0, 0); legR.localRotation = Quaternion.Euler(-s, 0, 0);
            Quaternion l = Quaternion.Euler(-s * .8f, 0, -4), r = Quaternion.Euler(s * .8f, 0, 4);
            if (Shivering) { float q = Mathf.Sin(Time.time * 38f + phase) * 3f; l = Quaternion.Euler(-62 + q, 0, 34); r = Quaternion.Euler(-62 - q, 0, -34); }
            if (Carrying) { l = Quaternion.Euler(-72, 14, 0); r = Quaternion.Euler(-72, -14, 0); }
            if (Aiming) { l = Quaternion.Euler(-84 + LookPitch, 32, 0); r = Quaternion.Euler(-86 + LookPitch, -4, 0); }
            if (swing < 1f) r = Quaternion.Euler(Mathf.Lerp(-165, 10, Mathf.SmoothStep(0, 1, swing)), 0, 0);
            aL = Quaternion.Slerp(aL, l, dt * 14f); aR = Quaternion.Slerp(aR, r, dt * 20f); armL.localRotation = aL; armR.localRotation = aR;
            head.localRotation = Quaternion.Euler(Mathf.Clamp(LookPitch, -40, 40), Speed < .2f ? Mathf.Sin(phase * .35f) * 8f : 0, 0);
            float bob = Mathf.Abs(Mathf.Sin(phase * 1.6f)) * .05f * walk;

            Vector3 pos = new(0, bob, 0); Quaternion rot = Quaternion.identity;
            switch (Pose)
            {
                case RigPose.Downed: pos = new Vector3(0, .22f, 0); rot = Quaternion.Euler(-78, 0, 22); break;
                case RigPose.Dead: pos = new Vector3(0, .16f, 0); rot = Quaternion.Euler(-90, 12, 0); break;
                case RigPose.Lie: pos = new Vector3(0, .2f, .85f); rot = Quaternion.Euler(-90, 0, 0); break;
            }
            blend = Mathf.MoveTowards(blend, 1, dt);
            body.localPosition = Vector3.Lerp(body.localPosition, pos, dt * 10f); body.localRotation = Quaternion.Slerp(body.localRotation, rot, dt * 7f);
        }
    }
}
