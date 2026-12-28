using System.Collections.Generic;
using UnityEngine;

namespace CookingTrain
{
    public enum Fx : byte { Whistle, Bell, Coal, SteamBurst, Vent, Breach, Explosion, Strafe, TankShot, RaiderShot, CookDone, Burnt, Served }

    /// <summary>One-shot visual effects, tracers and camera shake.</summary>
    public class FxManager : MonoBehaviour
    {
        static FxManager i;
        public static Vector3 ShakeOffset { get; private set; }
        ParticleSystem sparks, smoke, steam, fire, debris, flash; float shake;
        class Tracer { public LineRenderer line; public float life; }
        readonly List<Tracer> tracers = new();

        void Awake()
        {
            i = this; var a = GameAssets.I;
            sparks = MakeSystem("Sparks", transform, a.particleAdd, 600); Setup(sparks, .45f, .06f, 5f, new Color(1f, .75f, .3f), -9f, false);
            smoke = MakeSystem("Smoke", transform, a.particleAlpha, 500); Setup(smoke, 2.4f, 1.3f, 1.4f, new Color(.16f, .15f, .15f, .75f), 1.2f, true);
            steam = MakeSystem("Steam", transform, a.particleAlpha, 400); Setup(steam, 1.3f, .6f, 2.6f, new Color(.9f, .92f, .95f, .5f), .8f, true);
            fire = MakeSystem("Fire", transform, a.particleAdd, 400); Setup(fire, .6f, 1.5f, 4f, new Color(1f, .5f, .15f), 1f, true);
            debris = MakeSystem("Debris", transform, a.particleAlpha, 400); Setup(debris, 1f, .1f, 6f, new Color(.25f, .18f, .12f), -12f, false);
            flash = MakeSystem("Flash", transform, a.particleAdd, 60); Setup(flash, .06f, .45f, 0f, new Color(1f, .8f, .45f), 0, false);
        }

        public static ParticleSystem MakeSystem(string n, Transform parent, Material mat, int max)
        {
            var go = new GameObject(n); go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.maxParticles = max; m.playOnAwake = false; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        static void Setup(ParticleSystem ps, float life, float size, float speed, Color c, float accelY, bool grow)
        {
            var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(life * .6f, life); m.startSize = new ParticleSystem.MinMaxCurve(size * .6f, size); m.startSpeed = new ParticleSystem.MinMaxCurve(speed * .3f, speed); m.startColor = c; m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            var e = ps.emission; e.enabled = false; var s = ps.shape; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = .12f;
            var f = ps.forceOverLifetime; f.enabled = accelY != 0; f.y = accelY; f.space = ParticleSystemSimulationSpace.World;
            var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.8f, .4f), new GradientAlphaKey(0, 1) }); col.color = g;
            if (grow) { var z = ps.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, .4f, 1, 1.6f)); }
        }

        static void Burst(ParticleSystem ps, Vector3 at, Vector3 dir, int n) { ps.transform.position = at; if (dir.sqrMagnitude > .01f) { ps.transform.rotation = Quaternion.LookRotation(dir); var s = ps.shape; s.shapeType = ParticleSystemShapeType.Cone; s.angle = 28; } else { var s = ps.shape; s.shapeType = ParticleSystemShapeType.Sphere; } ps.Emit(n); }

        public static void Play(Fx fx, Vector3 p, Vector3 d)
        {
            if (i == null) return;
            switch (fx)
            {
                case Fx.Whistle: AudioManager.Play(Sfx.Whistle, p, 1f, 1f, 90f); Burst(i.steam, new Vector3(0, 4.4f, 13f), Vector3.up, 30); break;
                case Fx.Bell: AudioManager.Play(Sfx.Bell, p, 1f, 1f, 60f); break;
                case Fx.Coal: AudioManager.Play(Sfx.Coal, p, .8f); Burst(i.sparks, p, d, 18); break;
                case Fx.SteamBurst: AudioManager.Play(Sfx.Steam, p, .9f); AudioManager.Play(Sfx.Alarm, p, .7f, 1f, 40f); Burst(i.steam, p, d, 40); Shake(.25f, p, 8f); break;
                case Fx.Vent: AudioManager.Play(Sfx.Steam, p, 1f, .8f, 40f); Burst(i.steam, p, d, 70); break;
                case Fx.Breach: AudioManager.Play(Sfx.Impact, p, 1f, .8f, 30f); Burst(i.debris, p, d, 30); Burst(i.smoke, p, d, 6); break;
                case Fx.Explosion: AudioManager.Play(Sfx.Explosion, p, 1f, Random.Range(.85f, 1.1f), 120f); Burst(i.fire, p, default, 26); Burst(i.smoke, p, default, 22); Burst(i.debris, p, default, 30); Burst(i.sparks, p, default, 40); Shake(1f, p, 45f); break;
                case Fx.Strafe: Line(p, d, new Color(1f, .7f, .3f), .09f); AudioManager.Play(Sfx.Mg, p, .8f, .8f, 150f); Burst(i.sparks, d, Vector3.up, 8); AudioManager.Play(Sfx.Impact, d, .5f, Random.Range(1.1f, 1.4f)); Shake(.12f, d, 9f); break;
                case Fx.TankShot: Line(p, d, new Color(1f, .5f, .2f), .16f); AudioManager.Play(Sfx.Cannon, p, 1f, 1f, 150f); Burst(i.flash, p, default, 3); Burst(i.smoke, p, d - p, 10); break;
                case Fx.RaiderShot: Line(p, d, new Color(1f, .85f, .5f), .04f); AudioManager.Play(Sfx.Rifle, p, .8f, 1.1f, 80f); Burst(i.flash, p + (d - p).normalized * .7f, default, 1); break;
                case Fx.CookDone: AudioManager.Play(Sfx.Ding, p, .9f, 1f, 22f); Burst(i.steam, p + Vector3.up * .4f, Vector3.up, 10); break;
                case Fx.Burnt: AudioManager.Play(Sfx.Steam, p, .7f, .7f); Burst(i.smoke, p + Vector3.up * .4f, Vector3.up, 12); break;
                case Fx.Served: AudioManager.Play(Sfx.Served, p, .5f, Random.Range(.95f, 1.1f)); break;
            }
        }

        /// <summary>Muzzle flash, tracer and impact. Weapon 255 is the roof gun.</summary>
        public static void Shot(Vector3 from, Vector3 to, bool hit, byte weapon)
        {
            if (i == null) return;
            if (weapon == (byte)WeaponId.Ladle) { AudioManager.Play(Sfx.Clang, to, .7f); return; }
            bool faust = weapon == (byte)WeaponId.Faust;
            AudioManager.Play(weapon == 255 ? Sfx.Mg : faust ? Sfx.Faust : weapon == (byte)WeaponId.Smg ? Sfx.Smg : Sfx.Rifle, from, weapon == 255 ? .6f : .9f, Random.Range(.95f, 1.06f), 90f);
            Burst(i.flash, from, default, 1); Line(from, to, faust ? new Color(1f, .5f, .2f) : new Color(1f, .85f, .5f), faust ? .14f : .035f);
            if (faust) { Burst(i.smoke, from, from - to, 14); Play(Fx.Explosion, to, Vector3.up); }
            else if (hit) { Burst(i.sparks, to, from - to, 6); }
        }

        static void Line(Vector3 a, Vector3 b, Color c, float w)
        {
            var t = i.tracers.Find(x => x.life <= 0);
            if (t == null)
            {
                var go = new GameObject("Tracer"); go.transform.SetParent(i.transform, false); var l = go.AddComponent<LineRenderer>();
                l.sharedMaterial = GameAssets.I.particleAdd; l.positionCount = 2; l.useWorldSpace = true; l.textureMode = LineTextureMode.Stretch;
                i.tracers.Add(t = new Tracer { line = l });
            }
            t.life = .09f; t.line.enabled = true; t.line.startWidth = w; t.line.endWidth = w * .5f; t.line.startColor = c; t.line.endColor = c; t.line.SetPosition(0, a); t.line.SetPosition(1, b);
        }

        static void Shake(float amount, Vector3 at, float radius)
        {
            var cam = RetroCamera.I != null ? RetroCamera.I.Cam.transform.position : at;
            i.shake = Mathf.Max(i.shake, amount * Mathf.Clamp01(1.2f - (cam - at).magnitude / radius));
        }

        public static void LocalHurt(float amount) { if (RetroCamera.I) RetroCamera.I.HurtFlash = Mathf.Clamp01(.35f + amount / 30f); if (i) i.shake = Mathf.Max(i.shake, .3f); AudioManager.Play(Sfx.Hurt, RetroCamera.I.Cam.transform.position, .8f); }

        void Update()
        {
            shake = Mathf.MoveTowards(shake, 0, Time.deltaTime * 1.5f);
            ShakeOffset = Random.insideUnitSphere * (shake * shake * .22f);
            foreach (var t in tracers) if (t.life > 0) { t.life -= Time.deltaTime; if (t.life <= 0) t.line.enabled = false; }
        }
    }
}
