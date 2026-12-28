using UnityEngine;

namespace CookingTrain
{
    /// <summary>Comes up the track from behind, strafes the train, circles round and does it again.</summary>
    public class DiveBomber : Enemy
    {
        public Transform propeller; public AudioSource engine; public ParticleSystem smoke; public Transform[] guns;
        const float Speed = 58f; const int Passes = 3;
        int pass; bool returning, bombed; float burst, side, lane, tracer; Vector3 vel;

        public override void OnNetworkSpawn() { base.OnNetworkSpawn(); side = Random.value < .5f ? -1 : 1; lane = transform.position.x; }

        protected override void ServerThink(float dt)
        {
            var p = transform.position; Vector3 next;
            if (!returning)
            {
                float z = p.z + Speed * dt;
                float dip = Mathf.Exp(-Mathf.Pow((z + 10f) / 85f, 2f));
                next = new Vector3(Mathf.MoveTowards(p.x, lane * .4f, dt * 9f), Mathf.Lerp(62f, 17f, dip), z);
                Strafe(dt, z);
                if (z > 230f)
                {
                    pass++;
                    if (pass >= Passes) { GameManager.I.Announce("The bomber is breaking off.", false); Leave(); return; }
                    returning = true; side = -side;
                }
            }
            else
            {
                float x = Mathf.MoveTowards(p.x, side * 105f, dt * 60f);
                next = new Vector3(x, Mathf.MoveTowards(p.y, 48f, dt * 14f), p.z - Speed * 1.25f * dt);
                if (next.z < -300f) { returning = false; bombed = false; lane = Random.Range(-14f, 14f); GameManager.I.Announce("It is coming round again!", true); }
            }
            Fly(next, dt);
        }

        void Fly(Vector3 next, float dt)
        {
            var d = next - transform.position; vel = Vector3.Lerp(vel, d / Mathf.Max(dt, .001f), .15f);
            transform.position = next;
            if (vel.sqrMagnitude > 1f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(vel) * Quaternion.Euler(0, 0, Mathf.Clamp(-vel.x * .9f, -55f, 55f)), dt * 5f);
        }

        void Strafe(float dt, float z)
        {
            if (z < -125f || z > 5f) return;
            burst -= dt;
            if (burst <= 0)
            {
                burst = .26f;
                var g = GameManager.I;
                g.ServerHitTrain(.7f, -1, false);
                var hit = new Vector3(Random.Range(-2f, 2f), Random.Range(1.2f, 4f), Mathf.Clamp(z + 75f, TrainLayout.RearZ, TrainLayout.FrontZ) + Random.Range(-3f, 3f));
                g.FxRpc(Fx.Strafe, transform.position + Vector3.down, hit);
                foreach (var p in PlayerCharacter.All)
                {
                    if (p.IsOut || (p.Position - hit).magnitude > 5f) continue;
                    bool covered = TrainLayout.CarAt(p.Position) >= 0 && !p.OnGun;
                    if (Random.value < (covered ? .08f : .4f)) p.ServerDamage(covered ? 8f : 14f);
                }
            }
            if (!bombed && z > -34f)
            {
                bombed = true;
                bool close = Random.value < .7f;
                GameManager.I.FxRpc(Fx.Explosion, new Vector3(close ? Random.Range(-3f, 3f) : Random.Range(-1, 2) * 9f + 4f, close ? 3.5f : .3f, Random.Range(-15f, 8f)), Vector3.up);
                if (close) GameManager.I.ServerHitTrain(6f, -1, true);
            }
        }

        protected override void ServerDying(float dt)
        {
            var p = transform.position; vel.y -= 26f * dt;
            transform.position = p + vel * dt; transform.Rotate(0, 0, 200f * dt, Space.Self);
            if (transform.position.y < 1f || deadFor > 6f) { GameManager.I.FxRpc(Fx.Explosion, transform.position, Vector3.up); Leave(); }
        }

        protected override void OnDied() { smoke.Play(); AudioManager.Play(Sfx.Explosion, transform.position, 1f); }

        protected override void Animate(float dt)
        {
            propeller.Rotate(0, 0, 1900f * dt, Space.Self);
            // The dive siren: pitch climbs as it comes down on you.
            float near = Mathf.Clamp01(1f - Mathf.Abs(transform.position.z + 40f) / 200f);
            engine.pitch = Mathf.Lerp(.7f, Dead.Value ? 2.1f : 1.5f, near);
        }
    }
}
