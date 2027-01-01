using System;
using UnityEngine;

namespace SpaceAndCrafts.Audio
{
    /// <summary>
    /// Persistent audio volume and pause-ducking gain layer shared across music,
    /// ambience, SFX, and character voice sources (safe in headless/WebGL builds
    /// without requiring editor-authored AudioMixer snapshots).
    /// </summary>
    public static class AudioPreferences
    {
        private const string MasterKey = "SpaceAndCrafts.Audio.MasterVolume";
        private const string MusicKey = "SpaceAndCrafts.Audio.MusicVolume";
        private const string SfxKey = "SpaceAndCrafts.Audio.SfxVolume";
        private const string VoiceKey = "SpaceAndCrafts.Audio.VoiceVolume";

        private static bool _loaded;
        private static float _master = 0.9f;
        private static float _music = 0.8f;
        private static float _sfx = 0.9f;
        private static float _voice = 0.9f;
        private static bool _pausedDuck;
#if UNITY_EDITOR
        private static float? _testMaster, _testMusic;
        // Isolated probes can exercise gain routing without writing PlayerPrefs.
        public static void SetTestVolumes(float? master, float? music)
        {
            _testMaster = master;
            _testMusic = music;
            Changed?.Invoke();
        }
#endif

        public static event Action Changed;

        public static float MasterVolume
        {
            get
            {
                EnsureLoaded();
#if UNITY_EDITOR
                if (_testMaster.HasValue) return _testMaster.Value;
#endif
                return _master;
            }
            set
            {
                EnsureLoaded();
                var clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(_master, clamped))
                {
                    return;
                }

                _master = clamped;
                PlayerPrefs.SetFloat(MasterKey, _master);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        public static float MusicVolume
        {
            get
            {
                EnsureLoaded();
#if UNITY_EDITOR
                if (_testMusic.HasValue) return _testMusic.Value;
#endif
                return _music;
            }
            set
            {
                EnsureLoaded();
                var clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(_music, clamped))
                {
                    return;
                }

                _music = clamped;
                PlayerPrefs.SetFloat(MusicKey, _music);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        public static float SfxVolume
        {
            get
            {
                EnsureLoaded();
                return _sfx;
            }
            set
            {
                EnsureLoaded();
                var clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(_sfx, clamped))
                {
                    return;
                }

                _sfx = clamped;
                PlayerPrefs.SetFloat(SfxKey, _sfx);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        public static float VoiceVolume
        {
            get
            {
                EnsureLoaded();
                return _voice;
            }
            set
            {
                EnsureLoaded();
                var clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(_voice, clamped))
                {
                    return;
                }

                _voice = clamped;
                PlayerPrefs.SetFloat(VoiceKey, _voice);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        public static bool IsPauseDucked => _pausedDuck;

        public static float EffectiveMusicGain =>
            MasterVolume * MusicVolume * (_pausedDuck ? 0.45f : 1f);

        public static float EffectiveAmbientGain =>
            MasterVolume * MusicVolume * (_pausedDuck ? 0.35f : 1f);

        public static float EffectiveSfxGain => MasterVolume * SfxVolume;

        public static float EffectiveVoiceGain => MasterVolume * VoiceVolume;

        public static void SetPauseDucked(bool ducked)
        {
            if (_pausedDuck == ducked)
            {
                return;
            }

            _pausedDuck = ducked;
            Changed?.Invoke();
        }

        private static void EnsureLoaded()
        {
            if (_loaded)
            {
                return;
            }

            _loaded = true;
            _master = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterKey, 0.9f));
            _music = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 0.8f));
            _sfx = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, 0.9f));
            _voice = Mathf.Clamp01(PlayerPrefs.GetFloat(VoiceKey, 0.9f));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _loaded = false;
            _pausedDuck = false;
            _voice = 0.9f;
            Changed = null;
        }
    }
}
