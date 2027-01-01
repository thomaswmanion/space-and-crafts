using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Audio
{
    /// <summary>Local cloth flutter and pulley creaks mark the outer Rainbow land.</summary>
    public sealed class RainbowCraftSoundscape : MonoBehaviour
    {
        private static readonly Vector2[] Masts = {
            new(-245,187), new(-450,-209), new(-651,260), new(-848,-191), new(-1050,193)
        };
        private SplatMotor player;
        private Camera view;
        private RainbowPulleyYard yard;
        private AudioSource windSource, pulleySource;
        private AudioClip flutter, creak;
        private float nextScan, activity, lastTravel;
        private Vector3 windPosition, yardPosition;
        public float WindGainForDiagnostics => windSource != null ? windSource.volume : 0f;
        public float PulleyGainForDiagnostics => pulleySource != null ? pulleySource.volume : 0f;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find(nameof(RainbowCraftSoundscape)) != null) return;
            var root = new GameObject(nameof(RainbowCraftSoundscape));
            root.transform.SetParent(parent, false);
            root.AddComponent<RainbowCraftSoundscape>();
        }

        private void Awake()
        {
            flutter = Bake(false);
            creak = Bake(true);
            windSource = Source(flutter, "Wind sails");
            pulleySource = Source(creak, "Pulley mechanism");
        }

        private AudioSource Source(AudioClip clip, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            // Pan manually for a consistent lightweight WebGL mix.
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.priority = 180;
            source.clip = clip;
            return source;
        }

        private static AudioClip Bake(bool mechanical)
        {
            const int rate = 22050;
            const int count = rate * 4;
            var data = new float[count];
            uint seed = mechanical ? 817u : 221u;
            float low = 0f, mid = 0f, phase = 0f;
            for (int i = 0; i < count; i++)
            {
                seed = unchecked(seed * 1664525u + 1013904223u);
                float noise = ((seed >> 8) / 8388607.5f) - 1f;
                low += .035f * (noise - low);
                mid += .22f * (noise - mid);
                float t = i / (float)rate;
                float edge = Mathf.Clamp01(Mathf.Min(t, 4f-t) * 14f);
                float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * (mechanical ? 15f : 9f)
                    + .7f * Mathf.Sin(t * 3f))), mechanical ? 12f : 4f);
                phase += (mechanical ? 135f : 86f) * (1f + .13f * mid) * 2f * Mathf.PI / rate;
                float wood = Mathf.Sin(phase) * .18f + Mathf.Sin(phase * 2.43f) * .07f;
                data[i] = edge * (mechanical
                    ? pulse * (wood + (noise - mid) * .19f)
                    : (.25f + .75f*pulse) * ((mid-low)*.16f + low*.22f + wood*.15f));
            }
            var clip = AudioClip.Create(mechanical ? "Pulley wood creak" : "Canvas flutter", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float DistanceGain(float distance, float radius)
        {
            float t = Mathf.Clamp01(1f - distance / radius);
            return t*t*(3f-2f*t);
        }

        private static Vector3 Ground(Vector2 p)
            => new Vector3(p.x, RainbowExpanseTerrain.HeightAt(p.x,p.y) + 7f, p.y);

        private void Update()
        {
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + .4f;
                if (player == null) player = FindAnyObjectByType<SplatMotor>();
                if (view == null) view = Camera.main;
                if (yard == null) yard = FindAnyObjectByType<RainbowPulleyYard>();
                if (player != null)
                {
                    float best = float.PositiveInfinity;
                    foreach (var site in Masts)
                    {
                        var pos = Ground(site);
                        float d = (pos-player.transform.position).sqrMagnitude;
                        if (d < best) { best = d; windPosition = pos; }
                    }
                }
                if (yard != null) yardPosition = yard.transform.position + Vector3.up;
            }
            if (player == null || windSource == null || pulleySource == null) return;
            float dt = Time.unscaledDeltaTime;
            float travel = yard != null ? yard.RopeTravel : 0f;
            if (travel > lastTravel) activity = 1f;
            lastTravel = travel;
            activity = Mathf.MoveTowards(activity, 0f, dt * .65f);
            float gain = AudioPreferences.EffectiveAmbientGain;
            Mix(windSource, windPosition, .20f * gain * DistanceGain(
                Vector3.Distance(player.transform.position, windPosition), 36f), dt);
            float pulley = yard != null ? DistanceGain(Vector3.Distance(player.transform.position, yardPosition), 18f) : 0f;
            Mix(pulleySource, yardPosition, .32f * gain * pulley * activity, dt);
        }

        private void Mix(AudioSource source, Vector3 point, float target, float dt)
        {
            source.volume = Mathf.Lerp(source.volume, target, 1f - Mathf.Exp(-5f*dt));
            var camera = view;
            if (camera != null)
            {
                Vector3 direction = (point - camera.transform.position).normalized;
                float pan = Mathf.Clamp(Vector3.Dot(camera.transform.right, direction), -.8f, .8f);
                // Nearest-mast selection can change across a regional boundary.
                // Ease the stereo image so the canvas does not jump between ears.
                source.panStereo = Mathf.Lerp(source.panStereo, pan, 1f - Mathf.Exp(-3f * dt));
            }
            if (source.volume > .001f && !source.isPlaying) source.Play();
            else if (source.volume <= .001f && target <= .001f && source.isPlaying) source.Stop();
        }

        private void OnDisable()
        {
            if (windSource != null) { windSource.Stop(); windSource.volume = 0f; }
            if (pulleySource != null) { pulleySource.Stop(); pulleySource.volume = 0f; }
            activity = 0f;
            lastTravel = 0f;
        }

        private void OnDestroy()
        {
            if (flutter != null) Destroy(flutter);
            if (creak != null) Destroy(creak);
        }
    }
}
