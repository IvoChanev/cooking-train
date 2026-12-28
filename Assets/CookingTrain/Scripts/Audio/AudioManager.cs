using System.Collections.Generic;
using UnityEngine;

namespace CookingTrain
{
    public enum Sfx : byte
    {
        Step, StepSnow, Pickup, Chop, Knead, Hammer, Creak, Door, Reload, DryFire, HitMark, Clang, Swing, Steam, Explosion, Hurt,
        Rifle, Smg, Mg, Faust, Whistle, Bell, Coal, Ding, Served, Alarm, Click, Hover, Impact, Cannon, Stamp,
        Thump, Cloth, Stir, Splash, Sizzle, Scrape, Ratchet, Pour, BoltOpen, BoltClose, ClipIn, MagOut, MagIn, Shell, Breath, Heart, Squeal, Groan, Gust, Echo, Chuff, Shiver
    }
    public enum Loop : byte { Wind, Train, Fire, Boil, Menu, Plane, Tank, Howl, Brake }

    /// <summary>
    /// Pooled one-shots plus the always-running beds of wind, wheels and fire. The cold closes in on the ears as well:
    /// the world goes dull, the wind whistles and the heart gets loud.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        static AudioManager i;
        readonly List<AudioSource> pool = new(); int next;
        AudioSource wind, train, fire, menu, howl, brake; AudioLowPassFilter windLp, trainLp, ears; float outdoors = 1f, gust, gustGoal, gustClock = 4f, heart, creak = 6f, shiver = 3f, cold;

        void Awake()
        {
            i = this;
            for (int n = 0; n < 32; n++) { var s = New("Voice " + n, null, 1f); s.rolloffMode = AudioRolloffMode.Linear; pool.Add(s); }
            wind = New("Wind", Loop.Wind, 0); windLp = wind.gameObject.AddComponent<AudioLowPassFilter>();
            train = New("Train", Loop.Train, 0); trainLp = train.gameObject.AddComponent<AudioLowPassFilter>();
            fire = New("Fire", Loop.Fire, 1f); fire.transform.position = new Vector3(0, 2f, 11.6f); fire.rolloffMode = AudioRolloffMode.Linear; fire.maxDistance = 9f;
            howl = New("Howl", Loop.Howl, 0); brake = New("Brake", Loop.Brake, 1f); brake.transform.position = new Vector3(0, .5f, 10f); brake.rolloffMode = AudioRolloffMode.Linear; brake.maxDistance = 45f;
            menu = New("Menu", Loop.Menu, 0);
        }

        AudioSource New(string n, Loop? loop, float spatial)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false); var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = spatial; s.dopplerLevel = 0; s.minDistance = 1.2f;
            if (loop.HasValue) { s.clip = GameAssets.I.loops[(int)loop.Value]; s.loop = true; s.volume = 0; s.Play(); }
            return s;
        }

        /// <summary>The next voice that is not busy, so a run of small sounds never cuts off a gunshot.</summary>
        static AudioSource Voice() { for (int n = 0; n < i.pool.Count; n++) { var s = i.pool[i.next]; i.next = (i.next + 1) % i.pool.Count; if (!s.isPlaying) return s; } var o = i.pool[i.next]; i.next = (i.next + 1) % i.pool.Count; return o; }

        /// <summary>Started with -mute, or by an automated test.</summary>
        public static bool Muted = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-mute") >= 0 || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-ct-scenario") >= 0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Hush() { if (Muted) AudioListener.volume = 0; }

        public static void Play(Sfx sfx, Vector3 at, float volume = 1f, float pitch = 1f, float range = 18f)
        {
            if (i == null) return;
            if (RetroCamera.I != null && (RetroCamera.I.Cam.transform.position - at).sqrMagnitude > range * range) return;
            var s = Voice(); s.transform.position = at; s.clip = GameAssets.I.sfx[(int)sfx]; s.volume = volume; s.pitch = pitch; s.maxDistance = range; s.spatialBlend = 1f; s.Play();
        }
        public static void Ui(Sfx sfx, float volume = .6f)
        {
            if (i == null) return;
            var s = Voice(); s.clip = GameAssets.I.sfx[(int)sfx]; s.volume = volume; s.pitch = 1; s.spatialBlend = 0; s.Play();
        }

        void Update()
        {
            AudioListener.volume = Muted ? 0 : SaveData.Current.volume;
            var g = GameManager.I; bool game = g != null && g.IsSpawned; float dt = Time.deltaTime; var me = PlayerCharacter.Local;
            bool leaky = false; int car = -1;
            if (game && me != null) { car = TrainLayout.CarAt(RetroCamera.I.Cam.transform.position); foreach (var d in Door.All) leaky |= d.Car == car && d.Open.Value; foreach (var b in Breach.All) leaky |= b.Car == car && b.Open.Value; }
            float goal = !game || PlayerController.Outdoors ? 1f : leaky ? .45f : 0f;
            outdoors = Mathf.Lerp(outdoors, goal, dt * 7f);
            float speed = game ? Mathf.Clamp01(g.Speed.Value / 14f) : .7f; bool storm = game && g.Blizzard.Value;

            // The wind comes in gusts, and a carriage groans under the big ones.
            if ((gustClock -= dt) < 0) { gustGoal = gustGoal > .3f ? Random.Range(0f, .2f) : Random.Range(.5f, 1f); gustClock = gustGoal > .3f ? Random.Range(1.5f, 4f) : Random.Range(4f, 11f); if (gustGoal > .6f && game) AudioManager.Ui(Sfx.Gust, Mathf.Lerp(.10f, .5f, outdoors) * (storm ? 1.3f : 1f)); }
            gust = Mathf.Lerp(gust, gustGoal, dt * .9f); Gustiness = gust;
            wind.volume = Mathf.Lerp(.12f, .8f, outdoors) * (storm ? 1f : .62f + .3f * gust) * (game ? 1f : .45f); windLp.cutoffFrequency = Mathf.Lerp(380f, 8000f + 3000f * gust, outdoors);
            wind.pitch = Mathf.Lerp(.85f, 1.12f, speed) + gust * .08f;
            howl.volume = Mathf.Lerp(leaky ? .3f : .05f, .42f, outdoors) * (.15f + .85f * gust) * (storm ? 1.5f : 1f) * (game ? 1f : .3f); howl.pitch = .85f + .25f * gust + (leaky && outdoors < .8f ? .25f : 0);
            train.volume = speed * Mathf.Lerp(.42f, .7f, outdoors) * (game ? 1f : .6f); train.pitch = Mathf.Lerp(.5f, 1.05f, speed); trainLp.cutoffFrequency = Mathf.Lerp(900f, 14000f, outdoors);
            fire.volume = game ? Mathf.Lerp(0, .8f, g.Fuel.Value / 50f) : 0;
            brake.volume = game ? Mathf.MoveTowards(brake.volume, g.Brake.Value > 0 && g.Speed.Value > .4f && g.CurPhase.Value == Phase.Travel ? .15f + .2f * g.Brake.Value : 0, dt * 1.5f) * Mathf.Lerp(.6f, 1f, outdoors) : 0; brake.pitch = Mathf.Lerp(.7f, 1.05f, speed);
            menu.volume = Mathf.MoveTowards(menu.volume, game ? 0 : .5f, dt * .4f);
            if (game && car >= 0 && (creak -= dt * (.4f + speed)) < 0) { creak = Random.Range(5f, 13f); Play(Random.value < .7f ? Sfx.Creak : Sfx.Groan, new Vector3(Random.Range(-1.6f, 1.6f), 3.5f, Random.Range(TrainLayout.CarZ0[car], TrainLayout.CarZ1[car])), Random.Range(.12f, .3f), Random.Range(.55f, .85f)); }

            cold = Mathf.Lerp(cold, game && me != null && !me.IsOut ? Mathf.InverseLerp(45f, 4f, me.Warmth.Value) : 0, dt * 1.5f);
            if (ears == null && RetroCamera.I != null) { ears = RetroCamera.I.Cam.gameObject.GetComponent<AudioLowPassFilter>(); if (ears == null) ears = RetroCamera.I.Cam.gameObject.AddComponent<AudioLowPassFilter>(); }
            if (ears != null) { ears.enabled = cold > .02f; ears.cutoffFrequency = Mathf.Lerp(16000f, 900f, Mathf.Sqrt(cold)); }
            if (cold <= .15f) return;
            if ((heart -= dt) < 0) { heart = Mathf.Lerp(1.05f, .62f, cold); Ui(Sfx.Heart, cold * .9f); }
            if ((shiver -= dt) < 0) { shiver = Mathf.Lerp(5f, 1.9f, cold); Ui(Sfx.Shiver, .15f + .35f * cold); }
        }
        /// <summary>0 in a lull, 1 in the middle of a gust. The snow follows it.</summary>
        public static float Gustiness { get; private set; }
    }
}
