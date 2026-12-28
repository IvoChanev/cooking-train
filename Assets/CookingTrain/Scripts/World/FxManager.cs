using System.Collections.Generic;
using UnityEngine;

namespace CookingTrain
{
    public enum Fx : byte { Whistle, Bell, Coal, SteamBurst, Vent, Breach, Explosion, Strafe, TankShot, RaiderShot, CookDone, Burnt, Served, Derail, Rake }

    /// <summary>One-shot visual effects, gunfire, breath in the cold and camera shake.</summary>
    public class FxManager : MonoBehaviour
    {
        static FxManager i;
        public static Vector3 ShakeOffset { get; private set; }
        ParticleSystem sparks, smoke, steam, fire, debris, flash, snowPuff, vapour, bubbles, draught, gunsmoke; float shake, breathClock = 2f;
        class Tracer { public LineRenderer line; public float life; }
        class Blink { public PsxLight light; public float life, full, peak; }
        class Case { public GameObject go; public Vector3 vel, spin; public float floor, life; public bool landed; }
        readonly List<Tracer> tracers = new(); readonly List<Blink> blinks = new(); readonly List<Case> cases = new();

        void Awake()
        {
            i = this; var a = GameAssets.I;
            sparks = MakeSystem("Sparks", transform, a.particleAdd, 600); Setup(sparks, .45f, .05f, 5f, new Color(1f, .75f, .3f), -9f, false);
            smoke = MakeSystem("Smoke", transform, a.particlePuff, 500); Setup(smoke, 2.6f, 1.5f, 1.4f, new Color(.16f, .15f, .15f, .7f), 1.2f, true);
            steam = MakeSystem("Steam", transform, a.particlePuff, 400); Setup(steam, 1.5f, .75f, 2.6f, new Color(.9f, .92f, .95f, .42f), .8f, true);
            fire = MakeSystem("Fire", transform, a.particleFire, 400); Setup(fire, .6f, 1.7f, 4f, new Color(1f, .5f, .15f), 1f, true);
            debris = MakeSystem("Debris", transform, a.particleAlpha, 600); Setup(debris, 1f, .08f, 6f, Color.white, -12f, false);
            flash = MakeSystem("Flash", transform, a.particleFlash, 60); Setup(flash, .055f, .5f, 0f, new Color(1f, .8f, .45f), 0, false);
            snowPuff = MakeSystem("Snow puff", transform, a.particlePuff, 300); Setup(snowPuff, .8f, .5f, 2.6f, new Color(.85f, .89f, .95f, .8f), -3f, true);
            vapour = MakeSystem("Breath", transform, a.particlePuff, 200); Setup(vapour, 1.5f, .22f, .5f, new Color(.85f, .9f, .96f, .16f), .12f, true);
            gunsmoke = MakeSystem("Gun smoke", transform, a.particlePuff, 200); Setup(gunsmoke, 1.1f, .3f, 1.1f, new Color(.7f, .7f, .7f, .28f), .5f, true);
            bubbles = MakeSystem("Bubbles", transform, a.particleAlpha, 120); Setup(bubbles, .28f, .035f, .04f, new Color(.95f, .8f, .6f, .8f), 0f, true);
            draught = MakeSystem("Draught", transform, a.particleAlpha, 500); Setup(draught, 1.6f, .05f, 0f, new Color(.92f, .95f, 1f, .9f), -1.4f, false);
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
            var e = ps.emission; e.enabled = false; var s = ps.shape; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = .05f;
            var f = ps.forceOverLifetime; f.enabled = accelY != 0; f.y = accelY; f.space = ParticleSystemSimulationSpace.World;
            var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.8f, .4f), new GradientAlphaKey(0, 1) }); col.color = g;
            if (grow) { var z = ps.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, .4f, 1, 1.6f)); }
        }

        static void Burst(ParticleSystem ps, Vector3 at, Vector3 dir, int n, float angle = 28f) { ps.transform.position = at; var s = ps.shape; if (dir.sqrMagnitude > .01f) { ps.transform.rotation = Quaternion.LookRotation(dir); s.shapeType = ParticleSystemShapeType.Cone; s.angle = angle; s.radius = .03f; } else s.shapeType = ParticleSystemShapeType.Sphere; ps.Emit(n); }
        static void Tinted(ParticleSystem ps, Vector3 at, Vector3 dir, int n, Color c, float angle = 34f) { var m = ps.main; var was = m.startColor; m.startColor = c; Burst(ps, at, dir, n, angle); m.startColor = was; }
        static readonly Color Wood = new(.25f, .18f, .12f);

        public static void Play(Fx fx, Vector3 p, Vector3 d)
        {
            if (i == null) return;
            switch (fx)
            {
                case Fx.Whistle: AudioManager.Play(Sfx.Whistle, p, 1f, 1f, 90f); Burst(i.steam, new Vector3(0, 4.6f, 13f), Vector3.up, 34); break;
                case Fx.Bell: AudioManager.Play(Sfx.Bell, p, 1f, 1f, 60f); break;
                case Fx.Coal: AudioManager.Play(Sfx.Coal, p, .8f); Burst(i.sparks, p, d, 22); Burst(i.smoke, p, d, 2); Light(p, new Color(1f, .55f, .2f), 2.4f, 4f, .25f); break;
                case Fx.Rake: Burst(i.sparks, p + Vector3.back * .3f, d, 9); Burst(i.gunsmoke, p + Vector3.back * .3f, Vector3.up, 2); break;
                case Fx.SteamBurst: AudioManager.Play(Sfx.Steam, p, .9f); AudioManager.Play(Sfx.Alarm, p, .7f, 1f, 40f); Burst(i.steam, p, d, 40); Shake(.25f, p, 8f); break;
                case Fx.Vent: AudioManager.Play(Sfx.Steam, p, 1f, .8f, 40f); Burst(i.steam, p, d, 70); break;
                case Fx.Derail: AudioManager.Play(Sfx.Squeal, p, 1f, Random.Range(.9f, 1.1f), 70f); AudioManager.Play(Sfx.Groan, p, 1f, 1f, 50f); foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 3; k++) Burst(i.sparks, new Vector3(s * .8f, .15f, 15f - k * 9f), new Vector3(s * .4f, .5f, -1), 16); Shake(.75f, p, 60f); break;
                case Fx.Breach: AudioManager.Play(Sfx.Impact, p, 1f, .8f, 30f); Tinted(i.debris, p, d, 34, Wood); Burst(i.smoke, p, d, 5); Burst(i.snowPuff, p, d, 10); Shake(.4f, p, 10f); break;
                case Fx.Explosion: AudioManager.Play(Sfx.Explosion, p, 1f, Random.Range(.85f, 1.1f), 120f); Burst(i.fire, p, default, 26); Burst(i.smoke, p, default, 22); Tinted(i.debris, p, Vector3.up, 34, new Color(.14f, .12f, .11f), 60); Burst(i.sparks, p, default, 40); Burst(i.snowPuff, p, Vector3.up, 24, 70); Light(p + Vector3.up, new Color(1f, .6f, .25f), 6f, 26f, .4f); Shake(1f, p, 45f); break;
                case Fx.Strafe: Line(p, d, new Color(1f, .7f, .3f), .09f); AudioManager.Play(Sfx.Mg, p, .8f, .8f, 150f); Burst(i.sparks, d, Vector3.up, 8); Burst(i.snowPuff, d, Vector3.up, 4); AudioManager.Play(Sfx.Impact, d, .5f, Random.Range(1.1f, 1.4f)); Shake(.12f, d, 9f); break;
                case Fx.TankShot: Line(p, d, new Color(1f, .5f, .2f), .16f); AudioManager.Play(Sfx.Cannon, p, 1f, 1f, 150f); Burst(i.fire, p, d - p, 6, 12); Burst(i.smoke, p, d - p, 14); Light(p, new Color(1f, .6f, .3f), 4f, 20f, .15f); break;
                case Fx.RaiderShot: Line(p, d, new Color(1f, .85f, .5f), .04f); AudioManager.Play(Sfx.Rifle, p, .8f, 1.1f, 80f); Muzzle(p + (d - p).normalized * .7f, d - p, 1f); Impact(d, (p - d).normalized, false); break;
                case Fx.CookDone: AudioManager.Play(Sfx.Ding, p, .9f, 1f, 22f); Burst(i.steam, p + Vector3.up * .4f, Vector3.up, 8); break;
                case Fx.Burnt: AudioManager.Play(Sfx.Steam, p, .7f, .7f); Burst(i.smoke, p + Vector3.up * .4f, Vector3.up, 12); break;
                case Fx.Served: AudioManager.Play(Sfx.Served, p, .5f, Random.Range(.95f, 1.1f)); break;
            }
        }

        // ---- Gunfire -------------------------------------------------------------------------------------------

        static void Muzzle(Vector3 at, Vector3 dir, float size)
        {
            var m = i.flash.main; m.startSize = new ParticleSystem.MinMaxCurve(.35f * size, .62f * size); Burst(i.flash, at, default, 2); Burst(i.sparks, at, dir, 5, 14); Burst(i.gunsmoke, at, dir, 5, 12); Light(at, new Color(1f, .74f, .4f), 2.6f * size, 7f, .07f);
        }

        /// <summary>What a bullet leaves where it lands: snow, splinters or sparks.</summary>
        static void Impact(Vector3 at, Vector3 back, bool flesh)
        {
            if (flesh) { Tinted(i.debris, at, back, 10, new Color(.26f, .03f, .03f)); Burst(i.gunsmoke, at, back, 1); return; }
            bool train = TrainLayout.OnTrain(at); if (!train && at.y < 2.2f) { Burst(i.snowPuff, at, Vector3.up, 9, 24); AudioManager.Play(Sfx.Impact, at, .35f, 1.5f, 30f); return; }
            Burst(i.sparks, at, back, 7); Tinted(i.debris, at, back, 6, train ? Wood : new Color(.2f, .2f, .2f)); Burst(i.gunsmoke, at, back, 2); AudioManager.Play(Sfx.Impact, at, .5f, Random.Range(1.05f, 1.35f), 30f);
        }

        /// <summary>Muzzle flash, tracer and impact. Weapon 255 is the roof gun.</summary>
        public static void Shot(Vector3 from, Vector3 to, bool hit, byte weapon)
        {
            if (i == null) return; var back = (from - to).normalized;
            if (weapon == (byte)WeaponId.Ladle) { AudioManager.Play(Sfx.Clang, to, .8f); if (hit) { Burst(i.sparks, to, back, 6); Impact(to, back, true); } return; }
            bool faust = weapon == (byte)WeaponId.Faust, rifle = weapon == (byte)WeaponId.Rifle; float dist = RetroCamera.I ? (RetroCamera.I.Cam.transform.position - from).magnitude : 0;
            AudioManager.Play(weapon == 255 ? Sfx.Mg : faust ? Sfx.Faust : rifle ? Sfx.Rifle : Sfx.Smg, from, weapon == 255 ? .65f : 1f, Random.Range(.95f, 1.05f), 90f);
            if (rifle && dist < 30) AudioManager.Play(Sfx.Echo, from - back * 14f, .55f, Random.Range(.92f, 1.06f), 90f);
            Muzzle(from, to - from, rifle ? 1.25f : weapon == 255 ? 1.1f : faust ? 1.7f : .8f); Line(from, to, faust ? new Color(1f, .5f, .2f) : new Color(1f, .85f, .5f), faust ? .14f : .03f);
            if (faust) { Burst(i.smoke, from + back * 1.3f, back, 18, 20); Play(Fx.Explosion, to, Vector3.up); return; }
            if ((to - from).magnitude < 200f) Impact(to, back, hit);
            if (weapon == 255) Shell(from + back * .9f, Vector3.Cross(Vector3.up, -back) * 1.6f + Vector3.up, 1.1f);
        }

        /// <summary>A spent case, spinning to the floor.</summary>
        public static void Shell(Vector3 at, Vector3 velocity, float size)
        {
            if (i == null || GameAssets.I.shellModel == null) return; Case c = i.cases.Find(x => x.life <= 0); if (c == null) { if (i.cases.Count > 24) return; c = new Case { go = Instantiate(GameAssets.I.shellModel, i.transform) }; i.cases.Add(c); }
            c.go.SetActive(true); c.go.transform.position = at; c.go.transform.rotation = Random.rotation; c.go.transform.localScale = Vector3.one * size; c.vel = velocity + Random.insideUnitSphere * .3f; c.spin = Random.onUnitSphere * 900f; c.life = 6f; c.landed = false;
            c.floor = Physics.Raycast(at, Vector3.down, out var h, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? h.point.y + .008f : at.y - 6f;
        }

        static void Light(Vector3 at, Color c, float intensity, float range, float life)
        {
            var b = i.blinks.Find(x => x.life <= 0); if (b == null) { if (i.blinks.Count > 5) return; var go = new GameObject("Blink"); go.transform.SetParent(i.transform, false); b = new Blink { light = go.AddComponent<PsxLight>() }; b.light.flicker = 0; i.blinks.Add(b); }
            b.light.transform.position = at; b.light.color = c; b.light.range = range; b.light.car = TrainLayout.CarAt(at); b.peak = intensity; b.life = b.full = life; b.light.intensity = intensity; b.light.enabled = true;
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
            t.life = .07f; t.line.enabled = true; t.line.startWidth = w * .4f; t.line.endWidth = w; t.line.startColor = new Color(c.r, c.g, c.b, .15f); t.line.endColor = c; t.line.SetPosition(0, a); t.line.SetPosition(1, b);
        }

        // ---- Kitchen and cold ----------------------------------------------------------------------------------

        public static void Chips(Vector3 at, Color c, int n) { if (i == null) return; var m = i.debris.main; var size = m.startSize; var sp = m.startSpeed; m.startSize = new ParticleSystem.MinMaxCurve(.012f, .03f); m.startSpeed = new ParticleSystem.MinMaxCurve(.5f, 1.6f); Tinted(i.debris, at, Vector3.up, n, c, 40); m.startSize = size; m.startSpeed = sp; }
        public static void Bubble(Vector3 at) { if (i != null) Burst(i.bubbles, at, Vector3.up, 1); }
        public static void Breath(Vector3 at, Vector3 dir, float size) { if (i == null) return; var m = i.vapour.main; m.startSize = new ParticleSystem.MinMaxCurve(.12f * size, .24f * size); Burst(i.vapour, at, dir + Vector3.down * .15f, 4, 11); }

        static void Shake(float amount, Vector3 at, float radius)
        {
            var cam = RetroCamera.I != null ? RetroCamera.I.Cam.transform.position : at;
            i.shake = Mathf.Max(i.shake, amount * Mathf.Clamp01(1.2f - (cam - at).magnitude / radius));
        }
        public static void LocalKick(float amount) { if (i) i.shake = Mathf.Max(i.shake, amount); }
        public static void LocalHurt(float amount) { if (RetroCamera.I) RetroCamera.I.HurtFlash = Mathf.Clamp01(.35f + amount / 30f); if (i) i.shake = Mathf.Max(i.shake, .3f); AudioManager.Play(Sfx.Hurt, RetroCamera.I.Cam.transform.position, .8f); }

        void Update()
        {
            float dt = Time.deltaTime; shake = Mathf.MoveTowards(shake, 0, dt * 1.7f);
            // Rolling stock is never still: a fine rattle that grows with speed.
            float rattle = GameManager.I != null && GameManager.I.IsSpawned && PlayerCharacter.Local != null && TrainLayout.OnTrain(PlayerCharacter.Local.Position) ? Mathf.Clamp01(GameManager.I.Speed.Value / 15f) : 0, t = Time.time;
            ShakeOffset = Random.insideUnitSphere * (shake * shake * .2f) + new Vector3(Mathf.PerlinNoise(t * 5f, 0) - .5f, (Mathf.PerlinNoise(0, t * 9f) - .5f) * 1.2f, 0) * (.013f * rattle);
            foreach (var x in tracers) if (x.life > 0) { x.life -= dt; if (x.life <= 0) x.line.enabled = false; }
            foreach (var b in blinks) if (b.life > 0) { b.life -= dt; b.light.intensity = b.peak * Mathf.Clamp01(b.life / b.full); if (b.life <= 0) b.light.enabled = false; }
            foreach (var c in cases)
            {
                if (c.life <= 0) continue; c.life -= dt; if (c.life <= 0) { c.go.SetActive(false); continue; } if (c.landed) continue;
                c.vel += Vector3.down * 9.8f * dt; var p = c.go.transform.position + c.vel * dt; c.go.transform.Rotate(c.spin * dt, Space.World);
                if (p.y < c.floor) { p.y = c.floor; if (c.vel.y > -1.2f) { c.landed = true; c.go.transform.rotation = Quaternion.Euler(0, Random.value * 360, 0); } else { AudioManager.Play(Sfx.Shell, p, .45f, Random.Range(.9f, 1.15f), 9f); c.vel = new Vector3(c.vel.x * .5f, -c.vel.y * .35f, c.vel.z * .5f); } }
                c.go.transform.position = p;
            }
            LocalBreath(dt); Draughts(dt);
        }

        void LocalBreath(float dt)
        {
            var me = PlayerCharacter.Local; var g = GameManager.I; if (me == null || g == null || UIManager.CameraTaken || me.IsOut || RetroCamera.I == null) return;
            var cam = RetroCamera.I.Cam.transform; int car = TrainLayout.CarAt(cam.position); float air = g.Temp(car), effort = PlayerController.Local != null ? PlayerController.Local.PlanarSpeed / 5f : 0; breathClock -= dt * (1f + effort * 1.2f + (me.Warmth.Value < 40 ? .5f : 0));
            if (breathClock > 0) return; breathClock = Random.Range(2.7f, 3.3f); if (air > 6f) return; float cold = Mathf.InverseLerp(6, -30, air); Breath(cam.position + cam.forward * .34f - cam.up * .2f, cam.forward, Mathf.Lerp(.7f, 1.5f, cold));
            if (car < 0 || me.Warmth.Value < 45) AudioManager.Play(Sfx.Breath, cam.position, Mathf.Lerp(.12f, .5f, Mathf.InverseLerp(70, 10, me.Warmth.Value)), Random.Range(.95f, 1.1f));
        }

        float snowClock;
        /// <summary>Snow streaming in wherever the train is open to the weather.</summary>
        void Draughts(float dt)
        {
            if (GameManager.I == null || !GameManager.I.IsSpawned || (snowClock -= dt) > 0) return; snowClock = .05f; float v = GameManager.I.ViewSpeed;
            foreach (var d in Door.All) if (d.Open.Value) { float into = TrainLayout.CarZ0[d.Car] + TrainLayout.CarZ1[d.Car] > d.transform.position.z * 2 ? 1 : -1; Flake(new Vector3(Random.Range(-.4f, .4f), TrainLayout.FloorY + Random.Range(.6f, 2f), d.transform.position.z), new Vector3(Random.Range(-.3f, .3f), -.2f, into * Random.Range(1f, 2.6f + v * .1f))); }
            foreach (var b in Breach.All) if (b.Open.Value) for (int k = 0; k < 2; k++) { float side = Mathf.Sign(b.transform.position.x); Flake(b.transform.position + new Vector3(0, Random.Range(-.3f, .3f), Random.Range(-.3f, .3f)), new Vector3(-side * Random.Range(1.2f, 3f), -.3f, Random.Range(-1.4f, .2f))); }
        }
        void Flake(Vector3 at, Vector3 vel) { var p = new ParticleSystem.EmitParams { position = at, velocity = vel }; draught.Emit(p, 1); }
    }
}
