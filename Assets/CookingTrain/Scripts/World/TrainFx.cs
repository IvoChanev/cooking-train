using UnityEngine;

namespace CookingTrain
{
    /// <summary>Wheels, connecting rods and chimney smoke.</summary>
    public class TrainFx : MonoBehaviour
    {
        public Transform[] wheels; public float[] radii; public Transform[] rods; public ParticleSystem chimney;
        float angle, chuff, since; Vector3[] rodHome;
        void Awake() { rodHome = new Vector3[rods.Length]; for (int i = 0; i < rods.Length; i++) rodHome[i] = rods[i].localPosition; }
        void Update()
        {
            var g = GameManager.I; bool game = g != null && g.IsSpawned;
            float v = game ? g.ViewSpeed : 11f, fire = game ? Mathf.Clamp01(g.Fuel.Value / 50f) : .8f;
            angle += v * Time.deltaTime;
            for (int i = 0; i < wheels.Length; i++) wheels[i].localRotation = Quaternion.Euler(angle / radii[i] * Mathf.Rad2Deg % 360f, 0, 0);
            float a = angle / .75f; for (int i = 0; i < rods.Length; i++) rods[i].localPosition = rodHome[i] + new Vector3(0, -Mathf.Sin(a), Mathf.Cos(a)) * .32f;
            // Four beats to every turn of the drivers, until they run together into one long roar.
            chuff += v * Time.deltaTime; since += Time.deltaTime; if (chuff > 1.18f) { chuff = 0; if (since > .12f && v > .3f && (!game || g.Regulator.Value > 0)) { since = 0; AudioManager.Play(Sfx.Chuff, chimney.transform.position, Mathf.Lerp(.75f, .25f, v / 14f) * (PlayerController.Outdoors ? 1f : .45f), Mathf.Lerp(.8f, 1.15f, v / 14f), 45f); chimney.Emit(2); } }
            var e = chimney.emission; e.rateOverTime = Mathf.Lerp(2f, 34f, fire);
            var vel = chimney.velocityOverLifetime; vel.x = new ParticleSystem.MinMaxCurve(-.4f, .4f); vel.y = new ParticleSystem.MinMaxCurve(1.6f, 3f); vel.z = new ParticleSystem.MinMaxCurve(-v * 1.05f, -v * .85f);
        }
    }
}
