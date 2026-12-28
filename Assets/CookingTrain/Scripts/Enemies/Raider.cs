using UnityEngine;
using Unity.Netcode;

namespace CookingTrain
{
    /// <summary>Starving men with nothing to lose. Most climb aboard and brawl, some hang back and shoot.</summary>
    public class Raider : Enemy
    {
        public HumanoidRig[] kinds; public GameObject rifle, club; HumanoidRig rig;
        readonly NetworkVariable<bool> gunner = new();
        readonly NetworkVariable<byte> swings = new();
        const float RunSpeed = 4.3f, AboardSpeed = 2.7f;
        float attackClock = 1f, climb = -1f, stealClock; Vector3 climbFrom, climbTo, last; bool aboard; float bob;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsServer) gunner.Value = Random.value < .3f && NetworkObjectId % 2 == 0;
            int kind = (int)(NetworkObjectId % (ulong)kinds.Length); for (int i = 0; i < kinds.Length; i++) kinds[i].gameObject.SetActive(i == kind); rig = kinds[kind];
            club.transform.SetParent(rig.bones[HumanoidRig.HandR], false); club.transform.localPosition = new Vector3(0, -.07f, .02f); club.transform.localRotation = Quaternion.Euler(-12, 0, 0);
            last = transform.position; rifle.transform.SetParent(rig.Mount, false); rifle.transform.localPosition = Vector3.zero; rifle.transform.localRotation = Quaternion.identity;
            swings.OnValueChanged += (_, _) => rig.Swing();
        }

        protected override void ServerThink(float dt)
        {
            attackClock -= dt;
            if (GameManager.I.CurPhase.Value != Phase.Travel) { Leave(); return; }
            if (climb >= 0) { Climb(dt); return; }
            var target = FindTarget(out bool shootable);
            if (gunner.Value) { Shoot(target ?? AnyPlayer(), dt); return; }
            if (target != null && !aboard && !TrainLayout.OnTrain(target.Position) && (Mathf.Sign(target.Position.x) == Mathf.Sign(transform.position.x) || target.Position.z > TrainLayout.FrontZ))
            { Chase(target.Position, RunSpeed, dt); Hit(target); return; }
            if (!aboard) { Board(dt); return; }
            if (target != null)
            {
                if (!TrainLayout.OnTrain(target.Position)) { GetOff(target.Position, dt); return; }
                WalkAboard(target.Position, dt); Hit(target); return;
            }
            // Nobody to fight: go for the food.
            var box = new Vector3(.4f, TrainLayout.FloorY, -1.5f);
            WalkAboard(box, dt);
            if ((transform.position - box).magnitude < 1.2f && (stealClock += dt) > 2f && GameManager.I.Meals.Value > 0) { stealClock = 0; GameManager.I.Meals.Value--; swings.Value++; }
        }

        PlayerCharacter FindTarget(out bool any)
        {
            PlayerCharacter best = null; float d = float.MaxValue; any = false;
            foreach (var p in PlayerCharacter.All)
            {
                if (p.IsOut) continue; any = true;
                if (p.OnGun) continue;
                float m = (p.Position - transform.position).sqrMagnitude;
                if (m < d) { d = m; best = p; }
            }
            return best;
        }
        static PlayerCharacter AnyPlayer() => PlayerCharacter.All.Find(p => !p.IsOut);

        void Chase(Vector3 to, float speed, float dt)
        {
            var p = transform.position; to.y = p.y; var d = to - p;
            if (d.magnitude > 1.1f)
            {
                var n = p + d.normalized * speed * dt;
                foreach (var e in All) if (e != this && e is Raider && (e.transform.position - n).sqrMagnitude < .6f) n += (n - e.transform.position).normalized * dt * 1.5f;
                n.y = p.y; transform.position = n;
            }
            if (d.sqrMagnitude > .01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), dt * 9f);
        }

        void Board(float dt)
        {
            var p = transform.position; float side = p.x < 0 ? -1 : 1;
            float gap = TrainLayout.GapA;
            foreach (var g in new[] { TrainLayout.GapB, TrainLayout.GapRear }) if (Mathf.Abs(g - p.z) < Mathf.Abs(gap - p.z)) gap = g;
            var foot = new Vector3(side * 2.5f, 0, gap);
            Chase(foot, RunSpeed, dt);
            if ((new Vector3(p.x, 0, p.z) - foot).magnitude < 1.3f && GameManager.I.Speed.Value < 5f) { climb = 0; climbFrom = p; climbTo = new Vector3(0, TrainLayout.FloorY, gap); }
        }

        void Climb(float dt)
        {
            climb += dt / 1.1f;
            var mid = Vector3.Lerp(climbFrom, climbTo, climb); mid.y = Mathf.Lerp(climbFrom.y, climbTo.y, Mathf.Clamp01(climb * 1.6f));
            transform.position = mid;
            if (climb >= 1) { climb = -1; aboard = climbTo.y > .5f; }
        }

        void GetOff(Vector3 to, float dt)
        {
            float gap = TrainLayout.GapA;
            foreach (var g in new[] { TrainLayout.GapB, TrainLayout.GapRear }) if (Mathf.Abs(g - transform.position.z) < Mathf.Abs(gap - transform.position.z)) gap = g;
            WalkAboard(new Vector3(0, 0, gap), dt);
            if (Mathf.Abs(transform.position.z - gap) < .5f) { climb = 0; climbFrom = transform.position; climbTo = new Vector3(Mathf.Sign(to.x) * 2.6f, 0, gap); }
        }

        void WalkAboard(Vector3 to, float dt)
        {
            var p = transform.position; p.y = TrainLayout.FloorY;
            foreach (var d in Door.All) if (!d.Open.Value && Mathf.Abs(d.transform.position.z - p.z) < 1.1f && Mathf.Sign(to.z - p.z) == Mathf.Sign(d.transform.position.z - p.z)) { d.Open.Value = true; attackClock = Mathf.Max(attackClock, .5f); }
            bool near = Mathf.Abs(to.z - p.z) < 1.6f;
            var goal = new Vector3(near ? Mathf.Clamp(to.x, -.8f, .8f) : 0, p.y, to.z);
            // Doorways are narrow: line up before stepping through.
            if (!near && Mathf.Abs(p.x) > .3f) goal.z = p.z + Mathf.Sign(to.z - p.z) * .4f;
            transform.position = p; Chase(goal, AboardSpeed, dt);
        }

        void Hit(PlayerCharacter t)
        {
            if (attackClock > 0 || (t.Position - transform.position).magnitude > 1.7f) return;
            attackClock = 1.35f; swings.Value++; t.ServerDamage(11f + GameManager.I.Leg.Value);
        }

        void Shoot(PlayerCharacter t, float dt)
        {
            if (t == null) return;
            var p = transform.position;
            var post = new Vector3(Mathf.Sign(p.x) * 15f, 0, Mathf.Clamp(t.Position.z, -16f, 10f));
            if ((post - p).magnitude > 2.5f) Chase(post, RunSpeed * .85f, dt);
            else transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(Vector3.Scale(t.Position - p, new Vector3(1, 0, 1))), dt * 6f);
            if (attackClock > 0 || (post - p).magnitude > 6f) return;
            attackClock = Random.Range(2f, 3.2f);
            bool cover = TrainLayout.CarAt(t.Position) >= 0 && !t.OnGun, hit = Random.value < (cover ? .14f : .38f);
            var at = t.Position + Vector3.up * 1.2f + (hit ? Vector3.zero : Random.insideUnitSphere * 1.6f);
            GameManager.I.FxRpc(Fx.RaiderShot, p + Vector3.up * 1.4f, at);
            if (hit) t.ServerDamage(10f);
        }

        protected override void ServerDying(float dt) { if (deadFor > 4f) Leave(); }
        protected override void OnDied() { rig.Pose = RigPose.Dead; foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false; AudioManager.Play(Sfx.Hurt, transform.position, .9f, .8f); }

        protected override void Animate(float dt)
        {
            rifle.SetActive(gunner.Value); club.SetActive(!gunner.Value);
            var d = transform.position - last; last = transform.position; d.y = 0;
            bob = Mathf.Lerp(bob, d.magnitude / Mathf.Max(dt, .001f), dt * 8f);
            rig.Speed = Dead.Value ? 0 : bob; rig.Aiming = gunner.Value && bob < 1f && !Dead.Value;
        }
    }
}
