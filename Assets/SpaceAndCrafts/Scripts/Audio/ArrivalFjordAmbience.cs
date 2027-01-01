using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.Audio
{
    /// <summary>
    /// Quiet procedural wind and distant water wash for Arrival's fjord.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class ArrivalFjordAmbience : MonoBehaviour
    {
        private const int SampleRate = 22050;
        private const int ClipLengthSeconds = 8;
        private const int ChannelCount = 2;

        [SerializeField, Range(0f, 0.25f)] private float targetVolume = 0.12f;
        [SerializeField, Min(0.1f)] private float fadeInSeconds = 2f;

        private AudioSource _source;
        private AudioClip _clip;
        private AudioSource _creekSource;
        private AudioClip _creekClip;
        private SpaceAndCrafts.Player.SplatMotor _player;
        private float _creekBlend;
        public float WindGainForDiagnostics => _source != null ? _source.volume : 0f;
        public float CreekGainForDiagnostics => _creekSource != null ? _creekSource.volume : 0f;
        public float CreekBlendForDiagnostics => _creekBlend;
        private readonly ChannelState[] _channels =
        {
            new ChannelState(0x91e10da5u),
            new ChannelState(0x6d2b79f5u),
        };
        private long _samplePosition;

        private struct ChannelState
        {
            public uint randomState;
            public float windLow;
            public float windMid;
            public float waterLow;

            public ChannelState(uint seed)
            {
                randomState = seed;
                windLow = 0f;
                windMid = 0f;
                waterLow = 0f;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureForScene(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode _)
        {
            EnsureForScene(scene);
        }

        private static void EnsureForScene(Scene scene)
        {
            if (!scene.IsValid() || scene.name == null || !scene.name.Contains("Arrival"))
            {
                return;
            }

            if (FindAnyObjectByType<ArrivalFjordAmbience>() != null)
            {
                return;
            }

            var go = new GameObject("SYS_ArrivalFjordAmbience");
            go.AddComponent<ArrivalFjordAmbience>();
        }

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = true;
            _source.spatialBlend = 0f;
            _source.priority = 180;
            _source.volume = 0f;
            // WebGL does not support streaming callback clips. Bake one short
            // procedural loop up front so the ambience remains audible there.
            var sampleCount = SampleRate * ClipLengthSeconds;
            var samples = new float[sampleCount * ChannelCount];
            FillSamples(samples);
            _clip = AudioClip.Create(
                "Arrival_Fjord_Wind_And_Water",
                sampleCount,
                ChannelCount,
                SampleRate,
                false);
            _clip.SetData(samples, 0);
            _source.clip = _clip;
            _source.Play();
            _creekSource = gameObject.AddComponent<AudioSource>();
            _creekSource.playOnAwake = false;
            _creekSource.loop = true;
            _creekSource.spatialBlend = 0f;
            _creekSource.priority = 180;
            _creekSource.volume = 0f;
            _creekClip = BakeCreek();
            _creekSource.clip = _creekClip;
            _creekSource.Play();
            StartCoroutine(FadeIn());
        }

        // A separate filtered, pulsing wash gives the bridge and creek lookout
        // a brighter running-water texture while the broad wind remains audible.
        private static AudioClip BakeCreek()
        {
            int count = SampleRate * ClipLengthSeconds;
            var data = new float[count * 2];
            uint seed = 47231;
            float low = 0f, mid = 0f;
            for (int i = 0; i < count; i++)
            {
                seed = unchecked(seed * 1664525u + 1013904223u);
                float noise = ((seed >> 8) / 8388607.5f) - 1f;
                low += .045f * (noise - low);
                mid += .24f * (noise - mid);
                float t = i / (float)SampleRate;
                float edge = Mathf.Clamp01(Mathf.Min(t, ClipLengthSeconds - t) * 12f);
                float swell = .70f + .18f * Mathf.Sin(t * 3.1f) + .10f * Mathf.Sin(t * 7.3f);
                float wash = ((mid - low) * .32f + low * .23f) * swell * edge;
                data[i * 2] = wash;
                data[i * 2 + 1] = wash * .86f + (noise - mid) * .025f * edge;
            }
            var clip = AudioClip.Create("Arrival_Running_Creek", count, 2, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var v = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, v) / v.sqrMagnitude);
            return Vector2.Distance(p, a + t * v);
        }

        private void Update()
        {
            if (_player == null) _player = FindAnyObjectByType<SpaceAndCrafts.Player.SplatMotor>();
            float target = 0f;
            if (_player != null)
            {
                var pos = _player.transform.position;
                var p = new Vector2(pos.x, pos.z);
                // Castle bridge and the optional Creekside lookout.
                float distance = Mathf.Min(SegmentDistance(p, new Vector2(-12, 33), new Vector2(12, 33)),
                    Vector2.Distance(p, new Vector2(-484.3f, 81.3f)));
                target = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 22f, distance));
            }
            _creekBlend = Mathf.MoveTowards(_creekBlend, target, Time.unscaledDeltaTime * .65f);
            ApplyVolume();
        }

        private void FillSamples(float[] data)
        {
            for (var i = 0; i + 1 < data.Length; i += ChannelCount)
            {
                var seconds = _samplePosition / (double)SampleRate;
                var left = SampleChannel(ref _channels[0], seconds);
                var right = SampleChannel(ref _channels[1], seconds + 0.37);
                data[i] = left;
                data[i + 1] = right;
                _samplePosition++;
            }
        }

        private static float SampleChannel(ref ChannelState state, double seconds)
        {
            state.randomState = unchecked(state.randomState * 1664525u + 1013904223u);
            var noise = ((state.randomState >> 8) / 8388607.5f) - 1f;

            state.windLow += (noise - state.windLow) * 0.035f;
            state.windMid += (noise - state.windMid) * 0.19f;
            state.waterLow += (noise - state.waterLow) * 0.075f;

            var windBand = state.windLow * 0.72f + (state.windMid - state.windLow) * 0.28f;
            var waterWash = noise - state.waterLow;
            var gust = 0.68
                + 0.2 * System.Math.Sin(seconds * 0.21)
                + 0.09 * System.Math.Sin(seconds * 0.47 + 1.2);
            var swell = 0.64
                + 0.24 * System.Math.Sin(seconds * 0.31 + 0.8)
                + 0.1 * System.Math.Sin(seconds * 0.13 + 2.4);

            return (float)(windBand * gust * 0.18 + waterWash * swell * 0.035);
        }

        private float _fade01;

        private void OnEnable()
        {
            AudioPreferences.Changed += ApplyVolume;
        }

        private void OnDisable()
        {
            AudioPreferences.Changed -= ApplyVolume;
        }

        private void ApplyVolume()
        {
            if (_source != null)
            {
                float gain = targetVolume * _fade01 * AudioPreferences.EffectiveAmbientGain;
                _source.volume = gain * (1f - .35f * _creekBlend);
                if (_creekSource != null) _creekSource.volume = gain * _creekBlend * 1.6f;
            }
        }

        private IEnumerator FadeIn()
        {
            var duration = Mathf.Max(0.1f, fadeInSeconds);
            var elapsed = 0f;
            while (elapsed < duration && _source != null)
            {
                elapsed += Time.unscaledDeltaTime;
                _fade01 = Mathf.Clamp01(elapsed / duration);
                ApplyVolume();
                yield return null;
            }

            _fade01 = 1f;
            ApplyVolume();
        }

        private void OnDestroy()
        {
            if (_creekClip != null)
            {
                if (Application.isPlaying) Destroy(_creekClip);
                else DestroyImmediate(_creekClip);
            }
            if (_clip != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_clip);
                }
                else
                {
                    DestroyImmediate(_clip);
                }
            }
        }
    }
}
