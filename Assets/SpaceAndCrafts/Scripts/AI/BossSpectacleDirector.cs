using SpaceAndCrafts.Art;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.VFX;
using UnityEngine;

namespace SpaceAndCrafts.AI
{
    /// <summary>
    /// Galaxy-leaning boss spectacle layer: camera punch, music surge, sparks, look beat.
    /// </summary>
    public static class BossSpectacleDirector
    {
        public static void PlayPhaseSurge(Transform bossRoot, int phase)
        {
            if (bossRoot == null)
            {
                return;
            }

            TempCraftSparkBurst.Spawn(bossRoot.position + Vector3.up * 1.2f, 10 + phase * 4, 0.4f + phase * 0.1f);
            CraftVfxDirector.PlayBossSlam(bossRoot.position, 2.4f + phase * 0.55f);
            TempSfxPlayer.PlaySlam(null);
            SpawnArenaPulse(bossRoot.position, 2.4f + phase * 0.55f, phase);

            var cam = Object.FindAnyObjectByType<PlatformingCameraRig>();
            if (cam != null)
            {
                cam.Punch(0.12f + phase * 0.05f);
                cam.GuideLookAt(bossRoot.position + Vector3.up * 2f, 0.9f, 16f + phase * 2f);
            }

            StoryBeatDirector.Ensure().PlayLookAt(bossRoot, 0.55f);

            var music = Object.FindAnyObjectByType<WorldMusicDirector>();
            if (music != null)
            {
                music.SetCombatIntensity(0.45f + phase * 0.2f);
            }
        }

        public static void PlayClearFanfare(Transform bossRoot)
        {
            if (bossRoot == null)
            {
                return;
            }

            TempCraftSparkBurst.Spawn(bossRoot.position + Vector3.up * 1.5f, 18, 0.65f);
            CraftVfxDirector.PlayConfetti(bossRoot.position + Vector3.up * 2.2f, 45);
            var music = Object.FindAnyObjectByType<WorldMusicDirector>();
            if (music != null)
            {
                music.SetCombatIntensity(0.15f);
                music.PlayCompleteStinger();
            }

            var cam = Object.FindAnyObjectByType<PlatformingCameraRig>();
            if (cam != null)
            {
                cam.Punch(0.2f);
            }
        }

        /// <summary>Readable craft-colored ground shockwave ring that expands then fades.</summary>
        private static void SpawnArenaPulse(Vector3 center, float radius, int phase = 1)
        {
            var go = new GameObject("FX_BossArenaPulse");
            go.transform.position = center + Vector3.up * 0.08f;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var pulseColor = phase <= 0
                ? new Color(0.28f, 0.96f, 1f, 1f)
                : phase == 1
                    ? new Color(1f, 0.80f, 0.20f, 1f)
                    : phase == 2
                        ? new Color(1f, 0.48f, 0.12f, 1f)
                        : new Color(1f, 0.20f, 0.22f, 1f);
            Material mat = null;
            if (shader != null)
            {
                mat = new Material(shader);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", pulseColor);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.5f);
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", pulseColor * 1.85f);
                }
            }
            var mesh = OrganicMeshFactory.CreateMeshObject(
                "pulse",
                OrganicMeshFactory.Torus(Mathf.Max(0.6f, radius * 0.45f), 0.075f, 28, 8),
                go.transform,
                Vector3.zero,
                new Vector3(1f, 0.24f, 1f),
                mat);
            var runner = go.AddComponent<ArenaPulseRunner>();
            runner.Configure(mesh.transform, radius, 0.72f, mat);
        }

        private sealed class ArenaPulseRunner : MonoBehaviour
        {
            private Transform _ring;
            private Material _ownedMaterial;
            private float _life;
            private float _duration;
            private Vector3 _startScale;

            public void Configure(Transform ring, float targetRadius, float duration, Material ownedMaterial)
            {
                _ring = ring;
                _ownedMaterial = ownedMaterial;
                _duration = Mathf.Max(0.2f, duration);
                _life = _duration;
                _startScale = ring.localScale;
                ring.localScale = _startScale * 0.35f;
            }

            private void Update()
            {
                _life -= Time.deltaTime;
                var t = 1f - Mathf.Clamp01(_life / _duration);
                if (_ring != null)
                {
                    var ease = 1f - (1f - t) * (1f - t);
                    var scale = Mathf.Lerp(0.35f, 1.95f, ease);
                    var thickness = Mathf.Lerp(1.1f, 0.12f, t);
                    _ring.localScale = new Vector3(_startScale.x * scale, _startScale.y * thickness, _startScale.z * scale);
                }

                if (_life <= 0f)
                {
                    if (_ownedMaterial != null) Destroy(_ownedMaterial);
                    Destroy(gameObject);
                }
            }
        }
    }
}
