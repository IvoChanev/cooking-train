using UnityEngine;

namespace CookingTrain
{
    /// <summary>Keeps pace beside the train and shells the carriages until it is destroyed or gives up.</summary>
    public class HunterTank : Enemy
    {
        public Transform turret, muzzle; public Renderer glint; public ParticleSystem smoke, snow;
        public override bool Armored => true;
        float clock = 5f, life, wobble; int targetCar;
        readonly Unity.Netcode.NetworkVariable<bool> aiming = new();
        readonly Unity.Netcode.NetworkVariable<float> aimZ = new();

        protected override void ServerThink(float dt)
        {
            life += dt; wobble += dt;
            float side = Mathf.Sign(transform.position.x);
            float goalZ = life > 80f ? -160f : -4f + Mathf.Sin(wobble * .35f) * 13f;
            var p = transform.position;
            float nz = Mathf.MoveTowards(p.z, goalZ, dt * 11f);
            float nx = side * (20.5f + Mathf.Sin(wobble * .23f) * 2.5f);
            transform.SetPositionAndRotation(new Vector3(nx, WorldView.GroundHeight(nx) + .12f, nz), Quaternion.Euler(Mathf.Sin(wobble * 3f) * 1.5f, Mathf.Sin(wobble * .5f) * 6f, 0));
            if (life > 80f && nz < -140f) { GameManager.I.Announce("The tank has fallen behind.", false); Leave(); return; }

            clock -= dt;
            if (!aiming.Value && clock < 1.7f)
            {
                targetCar = Random.Range(0, TrainLayout.CarCount); aiming.Value = true;
                aimZ.Value = (TrainLayout.CarZ0[targetCar] + TrainLayout.CarZ1[targetCar]) * .5f;
            }
            if (clock > 0 || Mathf.Abs(nz) > 40f) return;
            clock = Random.Range(6.5f, 8.5f); aiming.Value = false;
            var hit = new Vector3(side * TrainLayout.HalfW, 2.6f, aimZ.Value + Random.Range(-2f, 2f));
            GameManager.I.FxRpc(Fx.TankShot, muzzle.position, hit);
            GameManager.I.FxRpc(Fx.Explosion, hit, Vector3.right * side);
            GameManager.I.ServerHitTrain(6f, targetCar, true);
            foreach (var pl in PlayerCharacter.All)
                if (!pl.IsOut && (pl.Position + Vector3.up - hit).magnitude < 2.8f) pl.ServerDamage(22f);
        }

        protected override void ServerDying(float dt)
        {
            transform.position += Vector3.back * ((GameManager.I.Speed.Value + 2f) * dt);
            if (deadFor > 9f) Leave();
        }

        protected override void OnDied() { smoke.Play(); FxManager.Play(Fx.Explosion, transform.position + Vector3.up * 1.5f, Vector3.up); }

        protected override void Animate(float dt)
        {
            if (Dead.Value) { var e = snow.emission; e.enabled = false; PsxProps.SetEmission(glint, Color.black); return; }
            var to = new Vector3(0, 2.5f, aimZ.Value) - turret.position; to.y = 0;
            turret.rotation = Quaternion.RotateTowards(turret.rotation, Quaternion.LookRotation(to), dt * 30f);
            PsxProps.SetEmission(glint, aiming.Value ? new Color(2f, .5f, .2f) * (Mathf.Sin(Time.time * 30f) > 0 ? 1f : .3f) : new Color(.15f, .05f, .03f));
        }
    }
}
