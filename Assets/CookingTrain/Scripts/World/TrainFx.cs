using UnityEngine;

namespace CookingTrain
{
    /// <summary>Wheels, connecting rods and chimney smoke.</summary>
    public class TrainFx : MonoBehaviour
    {
        public Transform[] wheels; public float[] radii; public Transform[] rods; public ParticleSystem chimney;
        float angle; Vector3[] rodHome;
        void Awake() { rodHome = new Vector3[rods.Length]; for (int i = 0; i < rods.Length; i++) rodHome[i] = rods[i].localPosition; }
        void Update()
        {
            var g = GameManager.I; bool game = g != null && g.IsSpawned;
            float v = game ? g.ViewSpeed : 11f, fire = game ? Mathf.Clamp01(g.Fuel.Value / 50f) : .8f;
            angle += v * Time.deltaTime;
            for (int i = 0; i < wheels.Length; i++) wheels[i].localRotation = Quaternion.Euler(angle / radii[i] * Mathf.Rad2Deg % 360f, 0, 0);
            float a = angle / .75f; for (int i = 0; i < rods.Length; i++) rods[i].localPosition = rodHome[i] + new Vector3(0, -Mathf.Sin(a), Mathf.Cos(a)) * .32f;
            var e = chimney.emission; e.rateOverTime = Mathf.Lerp(2f, 34f, fire);
            var vel = chimney.velocityOverLifetime; vel.x = new ParticleSystem.MinMaxCurve(-.4f, .4f); vel.y = new ParticleSystem.MinMaxCurve(1.6f, 3f); vel.z = new ParticleSystem.MinMaxCurve(-v * 1.05f, -v * .85f);
        }
    }
}
