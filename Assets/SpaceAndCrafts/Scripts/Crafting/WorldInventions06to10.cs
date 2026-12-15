using System.Collections;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.VFX;
using UnityEngine;

namespace SpaceAndCrafts.Crafting
{
    /// <summary>
    /// World 6 invention: Heat-Tape Torch.
    /// Melts FreezeLock barriers, fires an ember-amber flame dash ring around Splat,
    /// plays SFX_HeatTape + PlayHeatTapeTorch VFX, and grants crafted-launch proof.
    /// </summary>
    public sealed class HeatTapeTorch : MonoBehaviour
    {
        [SerializeField] private float meltRange = 6f;
        [SerializeField] private string freezeTag = "FreezeLock";
        [SerializeField] private string inventionId = "heat_tape_torch";
        [SerializeField, Min(6f)] private float dashSpeed = 16.5f;
        [SerializeField, Min(2f)] private float dashUpwardPop = 5.4f;
        [SerializeField, Min(0.3f)] private float flameTrailDuration = 1.15f;

        private const int RingSegments = 28;
        private Transform _runner;
        private float _trailUntil;
        private LineRenderer _flameTrail;
        private Material _flameMaterial;
        private readonly Vector3[] _flamePoints = new Vector3[RingSegments + 1];

        public string InventionId => inventionId;
        public int BurstCountForDiagnostics { get; private set; }
        public bool HasVisibleFlameTrailForDiagnostics => _flameTrail != null && _flameTrail.enabled;

        public void Fire()
        {
            var origin = _runner != null ? _runner.position : transform.position;
            var forward = _runner != null ? _runner.forward : transform.forward;
            var hits = Physics.OverlapSphere(origin + forward * 2f, meltRange);
            for (var i = 0; i < hits.Length; i++)
            {
                if (hits[i] != null && (hits[i].CompareTag(freezeTag) || hits[i].name.Contains("Freeze")))
                {
                    hits[i].gameObject.SetActive(false);
                }
            }
        }

        /// <summary>Melts frost ahead and propels Splat forward with a warm ember torch dash.</summary>
        public void LaunchTorchDash(SplatMotor motor, Vector3 forward, float boostMultiplier = 1.55f, float boostDuration = 1.25f)
        {
            if (motor == null) return;

            var dir = forward.sqrMagnitude > 0.01f
                ? new Vector3(forward.x, 0f, forward.z).normalized
                : motor.transform.forward;
            _runner = motor.transform;
            _trailUntil = Time.time + Mathf.Max(0.45f, flameTrailDuration);
            BurstCountForDiagnostics++;

            Fire();
            TempSfxPlayer.PlayHeatTape();
            CraftVfxDirector.PlayHeatTapeTorch(motor.transform.position + Vector3.up * 0.55f);
            GameEvents.RaiseInventionUsed(inventionId);

            var rig = FindAnyObjectByType<PlatformingCameraRig>();
            if (rig != null) rig.Punch(0.10f);

            motor.ApplyTemporaryMoveBoost(Mathf.Max(1.2f, boostMultiplier), Mathf.Max(0.5f, boostDuration));
            motor.ApplyCraftedLaunch(dir * dashSpeed + Vector3.up * dashUpwardPop, planarCarrySeconds: 0.42f);

            EnsureFlameTrail();
            UpdateFlameVisual(1f);
        }

        private void OnDisable()
        {
            if (_flameTrail != null) _flameTrail.enabled = false;
        }

        private void OnDestroy()
        {
            if (_flameMaterial != null) Destroy(_flameMaterial);
        }

        private void Update()
        {
            if (_flameTrail == null || !_flameTrail.enabled) return;
            if (_runner == null || Time.time >= _trailUntil)
            {
                _flameTrail.enabled = false;
                return;
            }

            var remaining = Mathf.Clamp01((_trailUntil - Time.time) / Mathf.Max(0.25f, flameTrailDuration));
            UpdateFlameVisual(remaining);
        }

        private void UpdateFlameVisual(float alpha)
        {
            EnsureFlameTrail();
            if (_flameTrail == null || _runner == null) return;

            _flameTrail.transform.SetPositionAndRotation(
                _runner.position + Vector3.up * 0.45f,
                Quaternion.Euler(0f, Time.time * 210f, 0f));
            var flicker = 0.5f + 0.5f * Mathf.Sin(Time.time * 18f);
            var col = Color.Lerp(
                new Color(1.0f, 0.44f, 0.14f, 0.92f * alpha),
                new Color(1.0f, 0.86f, 0.30f, 0.96f * alpha),
                flicker);
            _flameTrail.startColor = col;
            _flameTrail.endColor = col;
            if (_flameMaterial != null)
            {
                if (_flameMaterial.HasProperty("_BaseColor")) _flameMaterial.SetColor("_BaseColor", col);
                if (_flameMaterial.HasProperty("_Color")) _flameMaterial.SetColor("_Color", col);
            }

            for (var i = 0; i <= RingSegments; i++)
            {
                var a = (i / (float)RingSegments) * Mathf.PI * 2f;
                var r = 0.88f + 0.12f * Mathf.Sin(a * 5f + Time.time * 12f);
                _flamePoints[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a * 3f) * 0.08f, Mathf.Sin(a) * r);
            }

            _flameTrail.SetPositions(_flamePoints);
            _flameTrail.enabled = true;
        }

        private void EnsureFlameTrail()
        {
            if (_flameTrail != null) return;
            var go = new GameObject("VFX_HeatTapeFlameRing");
            go.transform.SetParent(transform, true);
            _flameTrail = go.AddComponent<LineRenderer>();
            _flameTrail.useWorldSpace = false;
            _flameTrail.loop = true;
            _flameTrail.positionCount = RingSegments + 1;
            _flameTrail.startWidth = 0.085f;
            _flameTrail.endWidth = 0.085f;
            _flameTrail.numCapVertices = 3;
            _flameTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _flameTrail.receiveShadows = false;
            _flameTrail.enabled = false;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _flameMaterial = new Material(shader) { name = "Mat_HeatTapeFlame_Runtime" };
                if (_flameMaterial.HasProperty("_Surface")) _flameMaterial.SetFloat("_Surface", 1f);
                if (_flameMaterial.HasProperty("_ZWrite")) _flameMaterial.SetFloat("_ZWrite", 0f);
                _flameMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _flameMaterial.renderQueue = 3005;
                _flameTrail.sharedMaterial = _flameMaterial;
            }
        }
    }

    /// <summary>
    /// World 7 invention: Boom Dish Redirector.
    /// Fires a resonant violet-aqua sonic wave launch upward/forward, redirects nearby
    /// physics props, plays SFX_BoomDish + PlayBoomDishWave VFX, and grants crafted-launch proof.
    /// </summary>
    public sealed class BoomDishRedirector : MonoBehaviour
    {
        [SerializeField] private float blastForce = 30f;
        [SerializeField] private float blastRadius = 5f;
        [SerializeField] private string inventionId = "boom_dish_redirector";
        [SerializeField, Min(8f)] private float sonicLaunchSpeed = 16.5f;
        [SerializeField, Min(0.3f)] private float sonicRingDuration = 0.95f;

        private const int RingSegments = 32;
        private Transform _runner;
        private float _ringUntil;
        private Vector3 _launchOrigin;
        private LineRenderer _sonicRing;
        private Material _sonicMaterial;
        private readonly Vector3[] _sonicPoints = new Vector3[RingSegments + 1];

        public string InventionId => inventionId;
        public int LaunchCountForDiagnostics { get; private set; }
        public bool HasVisibleSonicRingForDiagnostics => _sonicRing != null && _sonicRing.enabled;

        public void Redirect(Vector3 from, Vector3 toDirection)
        {
            var origin = _runner != null ? _runner.position : transform.position;
            var dir = toDirection.sqrMagnitude > 0.001f ? toDirection.normalized : Vector3.up;
            var hits = Physics.OverlapSphere(origin + dir * 2f, blastRadius);
            for (var i = 0; i < hits.Length; i++)
            {
                var rb = hits[i] != null ? hits[i].attachedRigidbody : null;
                if (rb != null)
                {
                    rb.AddForce(dir * blastForce, ForceMode.Impulse);
                }
            }

            _ = from;
        }

        /// <summary>Launches Splat upward on an expanding harmonic sonic wave with gentle forward carry.</summary>
        public void LaunchSonicBoost(SplatMotor motor, Vector3 forward, float launchSpeedOverride = -1f)
        {
            if (motor == null) return;

            var dir = forward.sqrMagnitude > 0.01f
                ? new Vector3(forward.x, 0f, forward.z).normalized
                : motor.transform.forward;
            _runner = motor.transform;
            _launchOrigin = motor.transform.position + Vector3.up * 0.25f;
            _ringUntil = Time.time + Mathf.Max(0.4f, sonicRingDuration);
            LaunchCountForDiagnostics++;

            Redirect(_launchOrigin, Vector3.up);
            TempSfxPlayer.PlayBoomDish();
            CraftVfxDirector.PlayBoomDishWave(_launchOrigin);
            GameEvents.RaiseInventionUsed(inventionId);

            var rig = FindAnyObjectByType<PlatformingCameraRig>();
            if (rig != null) rig.Punch(0.12f);

            var upSpeed = launchSpeedOverride > 6f ? Mathf.Min(launchSpeedOverride, 19.5f) : sonicLaunchSpeed;
            motor.ApplyCraftedLaunch(Vector3.up * upSpeed + dir * 5.2f, planarCarrySeconds: 0.45f);

            EnsureSonicRing();
            UpdateSonicVisual(0f);
        }

        private void OnDisable()
        {
            if (_sonicRing != null) _sonicRing.enabled = false;
        }

        private void OnDestroy()
        {
            if (_sonicMaterial != null) Destroy(_sonicMaterial);
        }

        private void Update()
        {
            if (_sonicRing == null || !_sonicRing.enabled) return;
            if (Time.time >= _ringUntil)
            {
                _sonicRing.enabled = false;
                return;
            }

            var progress = 1f - Mathf.Clamp01((_ringUntil - Time.time) / Mathf.Max(0.25f, sonicRingDuration));
            UpdateSonicVisual(progress);
        }

        private void UpdateSonicVisual(float progress)
        {
            EnsureSonicRing();
            if (_sonicRing == null) return;

            var anchor = _runner != null
                ? Vector3.Lerp(_launchOrigin, _runner.position + Vector3.up * 0.2f, 0.35f)
                : _launchOrigin;
            _sonicRing.transform.SetPositionAndRotation(anchor, Quaternion.identity);

            var radius = Mathf.Lerp(0.55f, 3.2f, Mathf.SmoothStep(0f, 1f, progress));
            var alpha = Mathf.Clamp01(1f - progress * 0.85f);
            var col = Color.Lerp(
                new Color(0.72f, 0.46f, 1.0f, 0.94f * alpha),
                new Color(0.42f, 0.92f, 1.0f, 0.88f * alpha),
                progress);
            _sonicRing.startColor = col;
            _sonicRing.endColor = col;
            if (_sonicMaterial != null)
            {
                if (_sonicMaterial.HasProperty("_BaseColor")) _sonicMaterial.SetColor("_BaseColor", col);
                if (_sonicMaterial.HasProperty("_Color")) _sonicMaterial.SetColor("_Color", col);
            }

            for (var i = 0; i <= RingSegments; i++)
            {
                var a = (i / (float)RingSegments) * Mathf.PI * 2f;
                _sonicPoints[i] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a * 6f + Time.time * 16f) * 0.08f, Mathf.Sin(a) * radius);
            }

            _sonicRing.SetPositions(_sonicPoints);
            _sonicRing.enabled = true;
        }

        private void EnsureSonicRing()
        {
            if (_sonicRing != null) return;
            var go = new GameObject("VFX_BoomDishSonicWave");
            go.transform.SetParent(transform, true);
            _sonicRing = go.AddComponent<LineRenderer>();
            _sonicRing.useWorldSpace = false;
            _sonicRing.loop = true;
            _sonicRing.positionCount = RingSegments + 1;
            _sonicRing.startWidth = 0.095f;
            _sonicRing.endWidth = 0.095f;
            _sonicRing.numCapVertices = 3;
            _sonicRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _sonicRing.receiveShadows = false;
            _sonicRing.enabled = false;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _sonicMaterial = new Material(shader) { name = "Mat_BoomDishSonic_Runtime" };
                if (_sonicMaterial.HasProperty("_Surface")) _sonicMaterial.SetFloat("_Surface", 1f);
                if (_sonicMaterial.HasProperty("_ZWrite")) _sonicMaterial.SetFloat("_ZWrite", 0f);
                _sonicMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _sonicMaterial.renderQueue = 3005;
                _sonicRing.sharedMaterial = _sonicMaterial;
            }
        }
    }

    /// <summary>
    /// World 8 invention: Vacuum Skimmer.
    /// Pulls/spits nearby physics props and launches Splat on a seafoam-aqua vacuum-jet skim
    /// boost with SFX_Vacuum + PlayVacuumSwirl VFX and crafted-launch proof.
    /// </summary>
    public sealed class VacuumSkimmer : MonoBehaviour
    {
        [SerializeField] private float suckRadius = 5f;
        [SerializeField] private float spitForce = 24f;
        [SerializeField] private string inventionId = "vacuum_skimmer";
        [SerializeField, Min(6f)] private float skimForwardSpeed = 16.8f;
        [SerializeField, Min(2f)] private float skimUpwardPop = 5.2f;
        [SerializeField, Min(0.3f)] private float swirlDuration = 1.15f;

        private const int SwirlSegments = 30;
        private Rigidbody _held;
        private Transform _runner;
        private float _swirlUntil;
        private LineRenderer _swirlRing;
        private Material _swirlMaterial;
        private readonly Vector3[] _swirlPoints = new Vector3[SwirlSegments + 1];

        public string InventionId => inventionId;
        public int SkimBoostCountForDiagnostics { get; private set; }
        public bool HasVisibleSwirlVfxForDiagnostics => _swirlRing != null && _swirlRing.enabled;

        public void Suck()
        {
            var origin = _runner != null ? _runner.position : transform.position;
            var hits = Physics.OverlapSphere(origin, suckRadius);
            for (var i = 0; i < hits.Length; i++)
            {
                var rb = hits[i] != null ? hits[i].attachedRigidbody : null;
                if (rb == null || rb.isKinematic)
                {
                    continue;
                }

                _held = rb;
                rb.isKinematic = true;
                rb.transform.SetParent(transform, true);
                rb.transform.localPosition = Vector3.forward * 1.2f;
                return;
            }
        }

        public void Spit(Vector3 direction)
        {
            if (_held == null)
            {
                return;
            }

            _held.transform.SetParent(null, true);
            _held.isKinematic = false;
            _held.AddForce(direction.normalized * spitForce, ForceMode.VelocityChange);
            _held = null;
        }

        /// <summary>Propels Splat across the tide yard with a pressurized vacuum-jet skim boost.</summary>
        public void LaunchVacuumSkim(SplatMotor motor, Vector3 forward, float speedOverride = -1f)
        {
            if (motor == null) return;

            var dir = forward.sqrMagnitude > 0.01f
                ? new Vector3(forward.x, 0f, forward.z).normalized
                : motor.transform.forward;
            _runner = motor.transform;
            _swirlUntil = Time.time + Mathf.Max(0.45f, swirlDuration);
            SkimBoostCountForDiagnostics++;

            if (_held != null) Spit(dir);
            else Suck();

            TempSfxPlayer.PlayVacuum();
            CraftVfxDirector.PlayVacuumSwirl(motor.transform.position + Vector3.up * 0.45f);
            GameEvents.RaiseInventionUsed(inventionId);

            var rig = FindAnyObjectByType<PlatformingCameraRig>();
            if (rig != null) rig.Punch(0.10f);

            var forwardSpeed = speedOverride > 6f ? Mathf.Min(speedOverride, 20f) : skimForwardSpeed;
            motor.ApplyTemporaryMoveBoost(1.55f, 1.4f);
            motor.ApplyCraftedLaunch(dir * forwardSpeed + Vector3.up * skimUpwardPop, planarCarrySeconds: 0.45f);

            EnsureSwirlRing();
            UpdateSwirlVisual(1f);
        }

        private void OnDisable()
        {
            if (_swirlRing != null) _swirlRing.enabled = false;
        }

        private void OnDestroy()
        {
            if (_swirlMaterial != null) Destroy(_swirlMaterial);
        }

        private void Update()
        {
            if (_swirlRing == null || !_swirlRing.enabled) return;
            if (_runner == null || Time.time >= _swirlUntil)
            {
                _swirlRing.enabled = false;
                return;
            }

            var remaining = Mathf.Clamp01((_swirlUntil - Time.time) / Mathf.Max(0.25f, swirlDuration));
            UpdateSwirlVisual(remaining);
        }

        private void UpdateSwirlVisual(float alpha)
        {
            EnsureSwirlRing();
            if (_swirlRing == null || _runner == null) return;

            _swirlRing.transform.SetPositionAndRotation(
                _runner.position + Vector3.up * 0.38f,
                Quaternion.Euler(0f, -Time.time * 280f, 0f));

            var col = Color.Lerp(
                new Color(0.26f, 0.88f, 0.84f, 0.92f * alpha),
                new Color(0.84f, 0.98f, 1.0f, 0.95f * alpha),
                0.5f + 0.5f * Mathf.Sin(Time.time * 14f));
            _swirlRing.startColor = col;
            _swirlRing.endColor = col;
            if (_swirlMaterial != null)
            {
                if (_swirlMaterial.HasProperty("_BaseColor")) _swirlMaterial.SetColor("_BaseColor", col);
                if (_swirlMaterial.HasProperty("_Color")) _swirlMaterial.SetColor("_Color", col);
            }

            for (var i = 0; i <= SwirlSegments; i++)
            {
                var t = i / (float)SwirlSegments;
                var a = t * Mathf.PI * 3f;
                var r = Mathf.Lerp(0.45f, 1.15f, t);
                _swirlPoints[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Lerp(-0.12f, 0.32f, t), Mathf.Sin(a) * r);
            }

            _swirlRing.SetPositions(_swirlPoints);
            _swirlRing.enabled = true;
        }

        private void EnsureSwirlRing()
        {
            if (_swirlRing != null) return;
            var go = new GameObject("VFX_VacuumSkimmerSwirl");
            go.transform.SetParent(transform, true);
            _swirlRing = go.AddComponent<LineRenderer>();
            _swirlRing.useWorldSpace = false;
            _swirlRing.loop = false;
            _swirlRing.positionCount = SwirlSegments + 1;
            _swirlRing.startWidth = 0.075f;
            _swirlRing.endWidth = 0.035f;
            _swirlRing.numCapVertices = 3;
            _swirlRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _swirlRing.receiveShadows = false;
            _swirlRing.enabled = false;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _swirlMaterial = new Material(shader) { name = "Mat_VacuumSwirl_Runtime" };
                if (_swirlMaterial.HasProperty("_Surface")) _swirlMaterial.SetFloat("_Surface", 1f);
                if (_swirlMaterial.HasProperty("_ZWrite")) _swirlMaterial.SetFloat("_ZWrite", 0f);
                _swirlMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _swirlMaterial.renderQueue = 3005;
                _swirlRing.sharedMaterial = _swirlMaterial;
            }
        }
    }

    /// <summary>
    /// World 9 invention: Star Seed Planter.
    /// Sprouts a glowing walkable Star-Bloom platform, wraps Splat in a starlight halo for a
    /// buoyant nebula float, plays SFX_StarSeed + PlayStarSeedBloom VFX, and grants crafted-launch proof.
    /// </summary>
    public sealed class StarSeedPlanter : MonoBehaviour
    {
        [SerializeField] private GameObject platformPrefab;
        [SerializeField] private float platformLife = 8f;
        [SerializeField] private string inventionId = "star_seed_planter";
        [SerializeField, Min(0.5f)] private float starFloatDuration = 1.5f;

        private const int StarSegments = 20;
        private Transform _runner;
        private float _haloUntil;
        private LineRenderer _starHalo;
        private Material _starMaterial;
        private readonly Vector3[] _starPoints = new Vector3[StarSegments + 1];

        public string InventionId => inventionId;
        public int PlantCountForDiagnostics { get; private set; }
        public bool HasVisibleStarHaloForDiagnostics => _starHalo != null && _starHalo.enabled;

        public void Plant(Vector3 worldPoint)
        {
            PlantCountForDiagnostics++;
            GameObject go;
            if (platformPrefab != null)
            {
                go = Instantiate(platformPrefab, worldPoint, Quaternion.identity);
            }
            else
            {
                go = new GameObject("ART_StarPlatform");
                var filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = Art.OrganicMeshFactory.SoftBlob(2, 0.9f, 0.28f, 0.02f);
                var mr = go.AddComponent<MeshRenderer>();
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader != null)
                {
                    var mat = new Material(shader) { name = "Mat_StarBloomPad_Runtime" };
                    var col = new Color(0.95f, 0.82f, 0.36f, 1f);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
                    if (mat.HasProperty("_EmissionColor"))
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", new Color(0.65f, 0.45f, 0.95f, 1f));
                    }
                    mr.sharedMaterial = mat;
                }
                var colBox = go.AddComponent<BoxCollider>();
                colBox.size = new Vector3(1.8f, 0.45f, 1.8f);
                go.transform.position = worldPoint;
            }

            StartCoroutine(Despawn(go));
        }

        /// <summary>Sprouts a star-bloom pad and lifts Splat in a cosmic nebula float.</summary>
        public void LaunchStarBloomFloat(SplatMotor motor, Vector3 plantPoint, Vector3 forward, float durationSeconds = -1f)
        {
            if (motor == null) return;

            var dir = forward.sqrMagnitude > 0.01f
                ? new Vector3(forward.x, 0f, forward.z).normalized
                : motor.transform.forward;
            var dur = durationSeconds > 0.35f ? durationSeconds : starFloatDuration;

            _runner = motor.transform;
            _haloUntil = Time.time + dur;
            Plant(plantPoint);

            TempSfxPlayer.PlayStarSeed();
            CraftVfxDirector.PlayStarSeedBloom(plantPoint + Vector3.up * 0.35f);
            CraftVfxDirector.PlayStarSeedBloom(motor.transform.position + Vector3.up * 0.55f);
            GameEvents.RaiseInventionUsed(inventionId);

            var rig = FindAnyObjectByType<PlatformingCameraRig>();
            if (rig != null) rig.Punch(0.08f);

            motor.ApplyBriefFloat(dur, 4.2f);
            motor.ApplyCraftedLaunch(dir * 7.4f + Vector3.up * 6.8f, planarCarrySeconds: 0.45f);

            EnsureStarHalo();
            UpdateStarHaloVisual(1f);
        }

        private void OnDisable()
        {
            if (_starHalo != null) _starHalo.enabled = false;
        }

        private void OnDestroy()
        {
            if (_starMaterial != null) Destroy(_starMaterial);
        }

        private void Update()
        {
            if (_starHalo == null || !_starHalo.enabled) return;
            if (_runner == null || Time.time >= _haloUntil)
            {
                _starHalo.enabled = false;
                return;
            }

            var remaining = Mathf.Clamp01((_haloUntil - Time.time) / Mathf.Max(0.25f, starFloatDuration));
            UpdateStarHaloVisual(remaining);
        }

        private void UpdateStarHaloVisual(float alpha)
        {
            EnsureStarHalo();
            if (_starHalo == null || _runner == null) return;

            _starHalo.transform.SetPositionAndRotation(
                _runner.position + Vector3.up * 0.52f,
                Quaternion.Euler(0f, Time.time * 150f, 0f));

            var col = Color.Lerp(
                new Color(0.68f, 0.48f, 1.0f, 0.92f * alpha),
                new Color(1.0f, 0.90f, 0.45f, 0.96f * alpha),
                0.5f + 0.5f * Mathf.Sin(Time.time * 8f));
            _starHalo.startColor = col;
            _starHalo.endColor = col;
            if (_starMaterial != null)
            {
                if (_starMaterial.HasProperty("_BaseColor")) _starMaterial.SetColor("_BaseColor", col);
                if (_starMaterial.HasProperty("_Color")) _starMaterial.SetColor("_Color", col);
            }

            for (var i = 0; i <= StarSegments; i++)
            {
                var a = (i / (float)StarSegments) * Mathf.PI * 2f;
                // 5-pointed star constellation ring.
                var r = (i % 2 == 0) ? 1.08f : 0.62f;
                _starPoints[i] = new Vector3(Mathf.Cos(a) * r, 0.06f * Mathf.Sin(a * 5f), Mathf.Sin(a) * r);
            }

            _starHalo.SetPositions(_starPoints);
            _starHalo.enabled = true;
        }

        private void EnsureStarHalo()
        {
            if (_starHalo != null) return;
            var go = new GameObject("VFX_StarSeedHalo");
            go.transform.SetParent(transform, true);
            _starHalo = go.AddComponent<LineRenderer>();
            _starHalo.useWorldSpace = false;
            _starHalo.loop = true;
            _starHalo.positionCount = StarSegments + 1;
            _starHalo.startWidth = 0.08f;
            _starHalo.endWidth = 0.08f;
            _starHalo.numCapVertices = 3;
            _starHalo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _starHalo.receiveShadows = false;
            _starHalo.enabled = false;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _starMaterial = new Material(shader) { name = "Mat_StarSeedHalo_Runtime" };
                if (_starMaterial.HasProperty("_Surface")) _starMaterial.SetFloat("_Surface", 1f);
                if (_starMaterial.HasProperty("_ZWrite")) _starMaterial.SetFloat("_ZWrite", 0f);
                _starMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _starMaterial.renderQueue = 3005;
                _starHalo.sharedMaterial = _starMaterial;
            }
        }

        private IEnumerator Despawn(GameObject go)
        {
            yield return new WaitForSeconds(platformLife);
            if (go != null)
            {
                Destroy(go);
            }
        }
    }

    /// <summary>
    /// World 10 invention: Glass Sail Shield.
    /// Raises a prismatic stained-glass parry shield, boosts Splat across cathedral beams with
    /// SFX_GlassSail + PlayGlassSailParry VFX, and grants crafted-launch proof.
    /// </summary>
    public sealed class GlassSailShield : MonoBehaviour
    {
        [SerializeField] private float parryWindow = 0.85f;
        [SerializeField] private string inventionId = "glass_sail_shield";
        [SerializeField, Min(0.4f)] private float prismDisplayDuration = 1.25f;

        private const int PrismSegments = 8;
        private float _parryUntil;
        private Transform _runner;
        private float _prismUntil;
        private LineRenderer _prismRing;
        private Material _prismMaterial;
        private readonly Vector3[] _prismPoints = new Vector3[PrismSegments + 1];

        public string InventionId => inventionId;
        public bool IsParrying => Time.time <= _parryUntil;
        public int BoostCountForDiagnostics { get; private set; }
        public bool HasVisiblePrismShieldForDiagnostics => _prismRing != null && _prismRing.enabled;

        public void Raise()
        {
            _parryUntil = Time.time + Mathf.Max(0.35f, parryWindow);
        }

        public bool TryReflect(Vector3 incoming, out Vector3 reflected)
        {
            if (!IsParrying)
            {
                reflected = Vector3.zero;
                return false;
            }

            reflected = Vector3.Reflect(incoming.normalized, transform.forward);
            return true;
        }

        /// <summary>Raises the stained-glass prism sail and propels Splat on a radiant cathedral boost.</summary>
        public void LaunchGlassSailBoost(SplatMotor motor, Vector3 forward, float boostMultiplier = 1.6f, float boostDuration = 1.6f, float launchSpeed = 16f)
        {
            if (motor == null) return;

            var dir = forward.sqrMagnitude > 0.01f
                ? new Vector3(forward.x, 0f, forward.z).normalized
                : motor.transform.forward;

            Raise();
            _runner = motor.transform;
            _prismUntil = Time.time + Mathf.Max(0.5f, prismDisplayDuration);
            BoostCountForDiagnostics++;

            TempSfxPlayer.PlayGlassSail();
            CraftVfxDirector.PlayGlassSailParry(motor.transform.position + Vector3.up * 0.65f);
            GameEvents.RaiseInventionUsed(inventionId);

            var rig = FindAnyObjectByType<PlatformingCameraRig>();
            if (rig != null) rig.Punch(0.11f);

            motor.ApplyTemporaryMoveBoost(Mathf.Max(1.25f, boostMultiplier), Mathf.Max(0.6f, boostDuration));
            var fwdSpeed = Mathf.Clamp(launchSpeed * 0.72f, 9f, 15.5f);
            motor.ApplyCraftedLaunch(dir * fwdSpeed + Vector3.up * 7.8f, planarCarrySeconds: 0.45f);

            EnsurePrismRing();
            UpdatePrismVisual(1f);
        }

        private void OnDisable()
        {
            if (_prismRing != null) _prismRing.enabled = false;
        }

        private void OnDestroy()
        {
            if (_prismMaterial != null) Destroy(_prismMaterial);
        }

        private void Update()
        {
            if (_prismRing == null || !_prismRing.enabled) return;
            if (_runner == null || Time.time >= _prismUntil)
            {
                _prismRing.enabled = false;
                return;
            }

            var remaining = Mathf.Clamp01((_prismUntil - Time.time) / Mathf.Max(0.25f, prismDisplayDuration));
            UpdatePrismVisual(remaining);
        }

        private void UpdatePrismVisual(float alpha)
        {
            EnsurePrismRing();
            if (_prismRing == null || _runner == null) return;

            var cam = UnityEngine.Camera.main;
            _prismRing.transform.SetPositionAndRotation(
                _runner.position + Vector3.up * 0.75f,
                cam != null
                    ? Quaternion.LookRotation(-cam.transform.forward, cam.transform.up)
                    : Quaternion.identity);

            var shimmer = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
            var col = Color.Lerp(
                new Color(0.38f, 0.92f, 1.0f, 0.94f * alpha),
                new Color(1.0f, 0.48f, 0.72f, 0.96f * alpha),
                shimmer);
            _prismRing.startColor = col;
            _prismRing.endColor = col;
            if (_prismMaterial != null)
            {
                if (_prismMaterial.HasProperty("_BaseColor")) _prismMaterial.SetColor("_BaseColor", col);
                if (_prismMaterial.HasProperty("_Color")) _prismMaterial.SetColor("_Color", col);
            }

            for (var i = 0; i <= PrismSegments; i++)
            {
                var a = (i / (float)PrismSegments) * Mathf.PI * 2f + Time.time * 1.4f;
                var r = (i % 2 == 0) ? 1.02f : 0.88f;
                _prismPoints[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f);
            }

            _prismRing.SetPositions(_prismPoints);
            _prismRing.enabled = true;
        }

        private void EnsurePrismRing()
        {
            if (_prismRing != null) return;
            var go = new GameObject("VFX_GlassSailPrism");
            go.transform.SetParent(transform, true);
            _prismRing = go.AddComponent<LineRenderer>();
            _prismRing.useWorldSpace = false;
            _prismRing.loop = true;
            _prismRing.positionCount = PrismSegments + 1;
            _prismRing.startWidth = 0.09f;
            _prismRing.endWidth = 0.09f;
            _prismRing.numCapVertices = 3;
            _prismRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _prismRing.receiveShadows = false;
            _prismRing.enabled = false;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _prismMaterial = new Material(shader) { name = "Mat_GlassSailPrism_Runtime" };
                if (_prismMaterial.HasProperty("_Surface")) _prismMaterial.SetFloat("_Surface", 1f);
                if (_prismMaterial.HasProperty("_ZWrite")) _prismMaterial.SetFloat("_ZWrite", 0f);
                _prismMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _prismMaterial.renderQueue = 3005;
                _prismRing.sharedMaterial = _prismMaterial;
            }
        }
    }
}
