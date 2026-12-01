using System.Collections.Generic;
using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>M14: the one-shot sounds (all synthesised by tools/make_audio.py, CC0).</summary>
    public enum Sfx { Click, Build, Complete, Collect, March, Battle, Demolish, Error }

    /// <summary>
    /// M14 sound: a calm music loop, a city ambience loop and pooled one-shots. Music and SFX volumes (0..1) and their
    /// on/off switches are saved on the phone (PlayerPrefs); nothing goes to the server.
    /// </summary>
    public sealed class GameAudio : MonoBehaviour
    {
        public const string MusicKey = "castlewars.audio.music", SfxKey = "castlewars.audio.sfx";
        public const string MusicOnKey = "castlewars.audio.musicOn", SfxOnKey = "castlewars.audio.sfxOn";
        public const float DefaultMusic = 0.55f, DefaultSfx = 0.8f;
        private const float AmbienceShare = 0.7f; // the ambience rides on the SFX volume, a little under it

        public static GameAudio Instance { get; private set; }
        public static float MusicVolume { get; private set; } = DefaultMusic;
        public static float SfxVolume { get; private set; } = DefaultSfx;
        public static bool MusicOn { get; private set; } = true;
        public static bool SfxOn { get; private set; } = true;
        /// <summary>How many one-shots have played (the shots and tests check the hooks fire).</summary>
        public static int Played { get; private set; }
        public static readonly Dictionary<Sfx, int> Counts = new Dictionary<Sfx, int>();

        private AudioSource _music, _ambience;
        private readonly List<AudioSource> _pool = new List<AudioSource>();
        private readonly Dictionary<Sfx, AudioClip> _clips = new Dictionary<Sfx, AudioClip>();
        private readonly Dictionary<Sfx, float> _last = new Dictionary<Sfx, float>();
        private float _ambienceDuck = 1f;

        private static readonly Dictionary<Sfx, string> Files = new Dictionary<Sfx, string>
        {
            { Sfx.Click, "ui_click" }, { Sfx.Build, "build" }, { Sfx.Complete, "build_complete" }, { Sfx.Collect, "collect" },
            { Sfx.March, "march" }, { Sfx.Battle, "battle" }, { Sfx.Demolish, "demolish" }, { Sfx.Error, "error" }
        };

        public static GameAudio Create(Transform parent)
        {
            if (Instance != null) return Instance;
            var go = new GameObject("Audio");
            go.transform.SetParent(parent, false);
            Instance = go.AddComponent<GameAudio>();
            Instance.Init();
            return Instance;
        }

        private void Init()
        {
            Load();
            if (FindFirstObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            _music = Loop("Music", "Audio/music_calm");
            _ambience = Loop("Ambience", "Audio/city_ambience");
            foreach (var kv in Files) { var clip = Resources.Load<AudioClip>("Audio/" + kv.Value); if (clip != null) _clips[kv.Key] = clip; }
            for (int i = 0; i < 6; i++) _pool.Add(Source("Sfx " + i));
            Apply();
            if (_music.clip != null) _music.Play();
            if (_ambience.clip != null) _ambience.Play();
        }

        private AudioSource Source(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            return s;
        }

        private AudioSource Loop(string name, string path)
        {
            var s = Source(name);
            s.clip = Resources.Load<AudioClip>(path);
            s.loop = true;
            return s;
        }

        private static void Load()
        {
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, DefaultMusic));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, DefaultSfx));
            MusicOn = PlayerPrefs.GetInt(MusicOnKey, 1) == 1;
            SfxOn = PlayerPrefs.GetInt(SfxOnKey, 1) == 1;
        }

        /// <summary>Change and save the settings (the SOUND panel).</summary>
        public static void Set(float music, float sfx, bool musicOn, bool sfxOn)
        {
            MusicVolume = Mathf.Clamp01(music); SfxVolume = Mathf.Clamp01(sfx); MusicOn = musicOn; SfxOn = sfxOn;
            PlayerPrefs.SetFloat(MusicKey, MusicVolume);
            PlayerPrefs.SetFloat(SfxKey, SfxVolume);
            PlayerPrefs.SetInt(MusicOnKey, musicOn ? 1 : 0);
            PlayerPrefs.SetInt(SfxOnKey, sfxOn ? 1 : 0);
            PlayerPrefs.Save();
            if (Instance != null) Instance.Apply();
        }

        /// <summary>The battle and world screens hush the town around the keep.</summary>
        public static void DuckAmbience(bool duck)
        {
            if (Instance == null) return;
            Instance._ambienceDuck = duck ? 0.3f : 1f;
            Instance.Apply();
        }

        private void Apply()
        {
            if (_music != null) _music.volume = MusicOn ? MusicVolume * 0.6f : 0f;
            if (_ambience != null) _ambience.volume = SfxOn ? SfxVolume * AmbienceShare * 0.6f * _ambienceDuck : 0f;
        }

        /// <summary>Play a one-shot. The same sound twice inside 60 ms is played once (a button that rebuilds its panel).</summary>
        public static void Play(Sfx sfx, float gain = 1f)
        {
            Played++;
            Counts[sfx] = Counts.TryGetValue(sfx, out var n) ? n + 1 : 1;
            var a = Instance;
            if (a == null || !SfxOn || SfxVolume <= 0f || !a._clips.TryGetValue(sfx, out var clip)) return;
            float now = Time.unscaledTime;
            if (a._last.TryGetValue(sfx, out var last) && now - last < 0.06f) return;
            a._last[sfx] = now;
            AudioSource free = null;
            foreach (var s in a._pool) if (!s.isPlaying) { free = s; break; }
            if (free == null) free = a._pool[0];
            free.pitch = sfx == Sfx.Click ? 1f : Random.Range(0.96f, 1.04f);
            free.PlayOneShot(clip, Mathf.Clamp01(SfxVolume * gain));
        }
    }
}
