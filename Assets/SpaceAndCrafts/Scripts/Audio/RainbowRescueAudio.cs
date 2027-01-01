using UnityEngine;

namespace SpaceAndCrafts.Audio
{
    /// <summary>Original, short synthesized sound effects for the King's rescue.</summary>
    public static class RainbowRescueAudio
    {
        private const int Rate = 44100;
        private static AudioClip _reveal, _wave, _roads;
        public static int RevealCount { get; private set; }
        public static int WaveCount { get; private set; }
        public static int RoadsCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            _reveal = _wave = _roads = null;
            RevealCount = WaveCount = RoadsCount = 0;
        }

        public static void PlayReveal()
        {
            if (_reveal == null) _reveal = Make("KingReveal", .76f,
                new[] { 0f, .13f, .30f }, new[] { 261.63f, 392f, 523.25f });
            RevealCount++;
            Play(_reveal, .46f);
        }

        public static void PlayWave()
        {
            if (_wave == null) _wave = Make("KingWave", .48f,
                new[] { 0f, .12f }, new[] { 659.25f, 783.99f });
            WaveCount++;
            Play(_wave, .32f);
        }

        public static void PlayRoads()
        {
            if (_roads == null) _roads = Make("RainbowRoads", 1.35f,
                new[] { 0f, .12f, .24f, .39f, .55f },
                new[] { 392f, 523.25f, 659.25f, 783.99f, 1046.5f });
            RoadsCount++;
            Play(_roads, .40f);
        }

        private static void Play(AudioClip clip, float volume)
        {
            float gain = volume * AudioPreferences.EffectiveSfxGain;
            if (gain <= .0001f || clip == null) return;
            var player = TempSfxPlayer.Ensure();
            var source = player != null ? player.GetComponent<AudioSource>() : null;
            if (source != null) source.PlayOneShot(clip, gain);
        }

        private static AudioClip Make(string name, float duration, float[] starts, float[] pitches)
        {
            int count = Mathf.CeilToInt(duration * Rate);
            var samples = new float[count];
            for (int n = 0; n < count; n++)
            {
                float time = n / (float)Rate;
                float sample = 0f;
                for (int i = 0; i < pitches.Length; i++)
                {
                    float t = time - starts[i];
                    if (t <= 0f) continue;
                    float envelope = Mathf.Min(1f, t * 180f) * Mathf.Exp(-t * 7f);
                    float phase = 2f * Mathf.PI * pitches[i] * t;
                    // A soft fundamental with short, slightly inharmonic glass partials.
                    sample += envelope * (Mathf.Sin(phase)
                        + .23f * Mathf.Exp(-t * 8f) * Mathf.Sin(phase * 2.01f)
                        + .12f * Mathf.Exp(-t * 14f) * Mathf.Sin(phase * 3.97f));
                }
                float tail = Mathf.Clamp01((duration - time) * 50f);
                float scaled = sample * .42f;
                samples[n] = scaled / (1f + Mathf.Abs(scaled)) * tail;
            }
            var clip = AudioClip.Create("SFX_" + name, count, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
