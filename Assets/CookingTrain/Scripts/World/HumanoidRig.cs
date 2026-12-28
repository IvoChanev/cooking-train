using UnityEngine;

namespace CookingTrain
{
    public enum RigPose : byte { Stand, Downed, Dead, Lie, Gunner }

    /// <summary>
    /// Moves the skinned people: walking, shivering, carrying, aiming and working. Arms that hold something are bent
    /// so the hands really are on it.
    /// </summary>
    public class HumanoidRig : MonoBehaviour
    {
        public const int Hips = 0, Chest = 1, Head = 2, ArmL = 3, ForeL = 4, HandL = 5, ArmR = 6, ForeR = 7, HandR = 8, LegL = 9, ShinL = 10, FootL = 11, LegR = 12, ShinR = 13, FootR = 14;
        /// <summary>Body is what falls over; the bones hang below it.</summary>
        public Transform body; public Transform[] bones; public SkinnedMeshRenderer skin;
        public float Speed { get; set; }
        public bool Aiming { get; set; }
        public bool Carrying { get; set; }
        public bool Shivering { get; set; }
        public float LookPitch { get; set; }
        public RigPose Pose { get; set; }
        public WorkPose Work { get; set; }
        /// <summary>Two-handed things are parented here: a gun at the shoulder, or whatever is carried in front.</summary>
        public Transform Mount { get; private set; }
        /// <summary>Where the hands go, in the space of the mount.</summary>
        public Vector3 GripR { get; set; } = new(.012f, -.06f, -.05f);
        public Vector3 GripL { get; set; } = new(0, -.05f, .26f);
        public float CarryHalfWidth { get; set; } = .13f;

        float phase, swing = 1f, seed, hold, crouch, breath, gaze, gazeGoal, gazeClock; Quaternion[] rest, now; Vector3 hipHome, mountPos; Quaternion mountRot = Quaternion.identity; Vector3 restForeL, restHandL, restForeR, restHandR;

        void Awake()
        {
            seed = Random.value * 50f; phase = seed; breath = Random.value * 3f; rest = new Quaternion[15]; now = new Quaternion[15];
            for (int i = 0; i < 15; i++) rest[i] = now[i] = bones[i].localRotation;
            hipHome = bones[Hips].localPosition; restForeL = bones[ForeL].localPosition; restHandL = bones[HandL].localPosition; restForeR = bones[ForeR].localPosition; restHandR = bones[HandR].localPosition;
            Mount = new GameObject("Mount").transform; Mount.SetParent(body, false); Mount.localPosition = mountPos = new Vector3(0, 1.05f, .36f);
        }
        public void Swing() => swing = 0f;

        static Quaternion X(float a) => Quaternion.Euler(a, 0, 0);
        static Quaternion E(float x, float y, float z) => Quaternion.Euler(x, y, z);

        void LateUpdate()
        {
            float dt = Time.deltaTime, t = Time.time + seed; if (dt <= 0) return; swing = Mathf.Min(1f, swing + dt * 2.1f);
            bool standing = Pose == RigPose.Stand; float run = Mathf.InverseLerp(2.2f, 4.6f, Speed), walk = standing ? Mathf.Clamp01(Speed / 1.4f) : 0;
            phase += dt * Speed * Mathf.Lerp(4.6f, 2.7f, run); float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            var g = new Quaternion[15]; for (int i = 0; i < 15; i++) g[i] = rest[i];

            // Legs: swing from the hip, bend the knee on the way forward.
            float stride = Mathf.Lerp(26f, 44f, run) * walk; float kL = Mathf.Max(0, c) * Mathf.Lerp(38f, 88f, run) * walk, kR = Mathf.Max(0, -c) * Mathf.Lerp(38f, 88f, run) * walk;
            g[LegL] = X(-s * stride - kL * .35f); g[LegR] = X(s * stride - kR * .35f); g[ShinL] = X(kL + 4 * walk); g[ShinR] = X(kR + 4 * walk); g[FootL] = X(s * stride * .4f - kL * .3f); g[FootR] = X(-s * stride * .4f - kR * .3f);
            float dip = -Mathf.Abs(s) * Mathf.Lerp(.03f, .06f, run) * walk, lean = Mathf.Lerp(3f, 13f, run) * walk, breathe = Mathf.Sin(t * 1.7f);

            // Arms swing against the legs.
            float arm = Mathf.Lerp(20f, 48f, run) * walk, bendArm = Mathf.Lerp(12f, 78f, run) * Mathf.Max(.35f, walk);
            g[ArmL] = E(s * arm, 0, -3); g[ArmR] = E(-s * arm, 0, 3); g[ForeL] = X(-bendArm); g[ForeR] = X(-bendArm);
            g[Chest] = E(lean + breathe * .8f, s * 6f * walk, 0); g[Hips] = E(0, -s * 5f * walk, c * 2f * walk);

            if ((gazeClock -= dt) < 0) { gazeClock = Random.Range(1.5f, 5f); gazeGoal = Random.Range(-34f, 34f); } gaze = Mathf.Lerp(gaze, walk > .2f || Aiming ? 0 : gazeGoal, dt * 2.4f);
            g[Head] = E(Mathf.Clamp(LookPitch, -45, 45) * (Aiming ? .8f : 1f) - lean, gaze, 0);

            if (Shivering && walk < .5f)
            {
                // Hugging themselves, shoulders up, chin down.
                float q = Mathf.Sin(t * 41f) * 1.6f * Mathf.Clamp01(Mathf.PerlinNoise(t * .6f, seed) * 2f); g[ArmL] = E(-34 + q, 26, 8); g[ArmR] = E(-34 - q, -26, -8); g[ForeL] = E(-104, 28 + q, 0); g[ForeR] = E(-98, -28 - q, 0); g[Chest] = E(9 + q * .5f, q, 0); g[Head] = E(13 + q, gaze * .6f, 0);
            }
            if (Work == WorkPose.Shovel) g[Chest] = E(24, 0, 0);
            if (swing < 1f && !Aiming) { float a = swing < .3f ? Mathf.Lerp(-20, -168, Mathf.SmoothStep(0, 1, swing / .3f)) : Mathf.Lerp(-168, -28, Mathf.SmoothStep(0, 1, (swing - .3f) / .32f)); g[ArmR] = X(a); g[ForeR] = X(swing < .3f ? -70 : -14); g[Chest] = E(swing < .3f ? -8 : 20, swing < .3f ? 20 : -18, 0); }

            Vector3 pos = default; Quaternion rot = Quaternion.identity; float low = 0;
            switch (Pose)
            {
                case RigPose.Downed: pos = new Vector3(0, .17f, 0); rot = E(-84, 0, 0); g[ArmL] = E(-20, 0, 22); g[ForeL] = E(-92, 30, 0); g[ArmR] = E(-8 + breathe * 3, 0, 40); g[ForeR] = X(-24); g[LegL] = X(-46); g[ShinL] = X(72); g[LegR] = X(-6); g[ShinR] = X(10); g[Head] = E(18 + breathe * 5, gaze, 0); g[Chest] = E(6 + breathe * 3f, 0, 0); break;
                case RigPose.Dead: pos = new Vector3(0, .13f, 0); rot = E(-90, 14, 0); g[ArmL] = E(-16, 0, -58); g[ForeL] = X(-26); g[ArmR] = E(-30, 0, 34); g[ForeR] = X(-64); g[LegL] = E(-22, 0, -8); g[ShinL] = X(44); g[LegR] = E(-3, 0, 12); g[ShinR] = X(8); g[Head] = E(-14, 52, 0); g[Chest] = E(0, 0, 6); g[Hips] = Quaternion.identity; break;
                case RigPose.Lie: pos = new Vector3(0, .14f, .85f); rot = E(-90, 0, 0); g[ArmL] = E(-18, 20, 6); g[ArmR] = E(-18, -20, -6); g[ForeL] = E(-66, 34, 0); g[ForeR] = E(-66, -34, 0); g[Head] = E(8, 24, 0); g[Chest] = E(breathe * 1.4f, 0, 0); break;
                case RigPose.Gunner: low = .12f; g[LegL] = X(-28); g[LegR] = X(-28); g[ShinL] = X(48); g[ShinR] = X(48); g[Chest] = X(12); break;
            }
            crouch = Mathf.Lerp(crouch, low, dt * 8f); float k = 1 - Mathf.Exp(-(swing < 1 ? 30f : 13f) * dt);
            for (int i = 0; i < 15; i++) bones[i].localRotation = now[i] = Quaternion.Slerp(now[i], g[i], k);
            bones[Hips].localPosition = hipHome + new Vector3(0, dip - crouch, 0);
            body.localPosition = Vector3.Lerp(body.localPosition, pos, dt * 9f); body.localRotation = Quaternion.Slerp(body.localRotation, rot, dt * 6f);

            Arms(dt, t, walk);
            Breathe(dt, walk);
        }

        void Arms(float dt, float t, float walk)
        {
            bool up = Pose is RigPose.Stand or RigPose.Gunner; bool aim = Aiming && up, carry = Carrying && up && !aim, work = Work != WorkPose.None && up && !aim && !carry;
            hold = Mathf.MoveTowards(hold, aim || carry || work ? 1 : 0, dt * 5f); if (hold <= 0) return;
            Vector3 shoulder = new(.10f, 1.40f, .02f), p; Quaternion r; var l = Vector3.zero; var rr = Vector3.zero;
            if (work)
            {
                float f = Mathf.Repeat(t * 1.9f, 1f); p = new Vector3(0, .98f, .40f); r = Quaternion.identity;
                (l, rr) = Work switch
                {
                    WorkPose.Chop => (new Vector3(-.10f, .06f, .02f), new Vector3(.10f, .09f + .14f * Mathf.Abs(Mathf.Sin(t * 6f)), .03f)),
                    WorkPose.Knead => (new Vector3(-.08f, .06f, .10f * Mathf.Sin(t * 3.4f)), new Vector3(.08f, .06f, .10f * Mathf.Sin(t * 3.4f + .5f))),
                    WorkPose.Stir => (new Vector3(-.2f, .05f, -.05f), new Vector3(.05f + .10f * Mathf.Cos(t * 5f), .24f, .08f + .10f * Mathf.Sin(t * 5f))),
                    _ => (new Vector3(-.1f, 0, .2f + .2f * Mathf.Sin(f * 6.28f)), new Vector3(.1f, -.1f, .2f * Mathf.Sin(f * 6.28f)))
                };
            }
            else if (aim) { r = X(LookPitch); p = shoulder + r * new Vector3(.02f, -.09f, .30f); l = GripL; rr = GripR; if (Speed > 3.6f) { r = E(26, -38, 10); p = new Vector3(.12f, 1.12f, .26f); } }
            else { r = Quaternion.identity; p = new Vector3(0, 1.0f + Mathf.Abs(Mathf.Sin(phase)) * .02f * walk, .30f + CarryHalfWidth * .6f); l = new Vector3(-CarryHalfWidth, .02f, 0); rr = new Vector3(CarryHalfWidth, .02f, 0); }
            mountPos = Vector3.Lerp(mountPos, p, 1 - Mathf.Exp(-14 * dt)); mountRot = Quaternion.Slerp(mountRot, r, 1 - Mathf.Exp(-14 * dt)); Mount.localPosition = mountPos - Vector3.up * crouch; Mount.localRotation = mountRot;
            if (swing < 1f && !aim) return; float w = Mathf.SmoothStep(0, 1, hold);
            Reach(ArmL, ForeL, HandL, restForeL, restHandL, Mount.TransformPoint(l), body.TransformDirection(-.55f, -1f, -.2f), w);
            Reach(ArmR, ForeR, HandR, restForeR, restHandR, Mount.TransformPoint(rr), body.TransformDirection(.55f, -1f, -.3f), w);
        }

        /// <summary>Bends one arm so its hand lands on the target.</summary>
        void Reach(int arm, int fore, int hand, Vector3 toFore, Vector3 toHand, Vector3 target, Vector3 pole, float w)
        {
            float k = transform.lossyScale.y, a = toFore.magnitude * k, b = toHand.magnitude * k; var s = bones[arm].position; var d = target - s; float len = Mathf.Clamp(d.magnitude, Mathf.Abs(a - b) + .02f, a + b - .004f); var dir = d.normalized;
            float cos = Mathf.Clamp((a * a + len * len - b * b) / (2 * a * len), -1, 1); var side = Vector3.ProjectOnPlane(pole, dir).normalized; var elbow = s + dir * (a * cos) + side * (a * Mathf.Sqrt(1 - cos * cos));
            var p = bones[arm].parent.rotation; var ra = Quaternion.FromToRotation(p * toFore, elbow - s) * p; bones[arm].rotation = Quaternion.Slerp(bones[arm].rotation, ra, w);
            var rf = Quaternion.FromToRotation(ra * toHand, s + dir * len - elbow) * ra; bones[fore].rotation = Quaternion.Slerp(bones[fore].rotation, rf, w); bones[hand].localRotation = Quaternion.Slerp(bones[hand].localRotation, Quaternion.identity, w);
        }

        /// <summary>Everybody's breath hangs in the air when it is cold enough, which is nearly always.</summary>
        void Breathe(float dt, float walk)
        {
            if ((breath -= dt * (1f + walk)) > 0 || Pose == RigPose.Dead) return; breath = Random.Range(2.6f, 3.8f);
            var mouth = bones[Head].TransformPoint(0, .09f, .13f); if (RetroCamera.I == null || (RetroCamera.I.Cam.transform.position - mouth).sqrMagnitude > 200f) return; int car = TrainLayout.CarAt(mouth);
            if (car >= 0 && GameManager.I != null && GameManager.I.IsSpawned && GameManager.I.Temp(car) > 6f) return; FxManager.Breath(mouth, bones[Head].forward, 1f);
        }
    }
}
