using System.Collections.Generic;
using UnityEngine;

namespace CookingTrain
{
    public enum Sfx : byte
    {
        Step, StepSnow, Pickup, Chop, Knead, Hammer, Creak, Door, Reload, DryFire, HitMark, Clang, Swing, Steam, Explosion, Hurt,
        Rifle, Smg, Mg, Faust, Whistle, Bell, Coal, Ding, Served, Alarm, Click, Hover, Impact, Cannon, Stamp
    }
    public enum Loop : byte { Wind, Train, Fire, Boil, Menu, Plane, Tank }

    /// <summary>Pooled one-shots plus the always-running beds of wind, wheels and fire.</summary>
    public class AudioManager : MonoBehaviour
    {
        static AudioManager i;
        readonly List<AudioSource> pool = new(); int next;
        AudioSource wind, train, fire, menu; AudioLowPassFilter windLp, trainLp; float outdoors = 1f;

        void Awake()
        {
            i = this;
            for (int n = 0; n < 28; n++) { var s = New("Voice " + n, null, 1f); s.rolloffMode = AudioRolloffMode.Linear; pool.Add(s); }
            wind = New("Wind", Loop.Wind, 0); windLp = wind.gameObject.AddComponent<AudioLowPassFilter>();
            train = New("Train", Loop.Train, 0); trainLp = train.gameObject.AddComponent<AudioLowPassFilter>();
            fire = New("Fire", Loop.Fire, 1f); fire.transform.position = new Vector3(0, 2f, 11.6f); fire.rolloffMode = AudioRolloffMode.Linear; fire.maxDistance = 9f;
            menu = New("Menu", Loop.Menu, 0);
        }

        AudioSource New(string n, Loop? loop, float spatial)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false); var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = spatial; s.dopplerLevel = 0; s.minDistance = 1.2f;
            if (loop.HasValue) { s.clip = GameAssets.I.loops[(int)loop.Value]; s.loop = true; s.volume = 0; s.Play(); }
            return s;
        }

        public static void Play(Sfx sfx, Vector3 at, float volume = 1f, float pitch = 1f, float range = 18f)
        {
            if (i == null) return;
            var s = i.pool[i.next]; i.next = (i.next + 1) % i.pool.Count;
            s.transform.position = at; s.clip = GameAssets.I.sfx[(int)sfx]; s.volume = volume; s.pitch = pitch; s.maxDistance = range; s.spatialBlend = 1f; s.Play();
        }
        public static void Ui(Sfx sfx, float volume = .6f)
        {
            if (i == null) return;
            var s = i.pool[i.next]; i.next = (i.next + 1) % i.pool.Count;
            s.clip = GameAssets.I.sfx[(int)sfx]; s.volume = volume; s.pitch = 1; s.spatialBlend = 0; s.Play();
        }

        void Update()
        {
            AudioListener.volume = SaveData.Current.volume;
            var g = GameManager.I; bool game = g != null && g.IsSpawned; float dt = Time.deltaTime;
            bool leaky = false;
            if (game && PlayerCharacter.Local != null) { int car = TrainLayout.CarAt(RetroCamera.I.Cam.transform.position); foreach (var d in Door.All) leaky |= d.Car == car && d.Open.Value; foreach (var b in Breach.All) leaky |= b.Car == car && b.Open.Value; }
            float goal = !game || PlayerController.Outdoors ? 1f : leaky ? .45f : 0f;
            outdoors = Mathf.Lerp(outdoors, goal, dt * 7f);
            float speed = game ? Mathf.Clamp01(g.Speed.Value / 14f) : .7f;
            wind.volume = Mathf.Lerp(.13f, .85f, outdoors) * (game && g.Blizzard.Value ? 1f : .7f) * (game ? 1f : .5f); windLp.cutoffFrequency = Mathf.Lerp(420f, 9000f, outdoors);
            wind.pitch = Mathf.Lerp(.85f, 1.15f, speed);
            train.volume = speed * Mathf.Lerp(.42f, .7f, outdoors) * (game ? 1f : .6f); train.pitch = Mathf.Lerp(.5f, 1.05f, speed); trainLp.cutoffFrequency = Mathf.Lerp(900f, 14000f, outdoors);
            fire.volume = game ? Mathf.Lerp(0, .8f, g.Fuel.Value / 50f) : 0;
            menu.volume = Mathf.MoveTowards(menu.volume, game ? 0 : .5f, dt * .4f);
        }
    }
}
