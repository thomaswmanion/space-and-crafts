using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.VFX;
using UnityEngine;

namespace SpaceAndCrafts.Crafting
{
    /// <summary>
    /// Magnetic foil/scrap anchor for World 3's Junk Magnet Gauntlet (and reusable across kingdoms).
    /// Renders a cool-blue idle magnetic ring that shifts into a pulsing crimson-coral lock-on
    /// field when Splat targets it, and resolves a broad safe landing spot so every magnet pull
    /// ends cleanly on supported open land with zero void punishment.
    /// </summary>
    public sealed class MagnetAnchor : Interactable
    {
        [SerializeField] private string requiredInventionId = "junk_magnet_gauntlet";
        [SerializeField] private float ambientPulseRadius = 24f;
        [SerializeField] private float ambientPulseInterval = 3.4f;
        [SerializeField] private float haloRadius = 0.78f;
        [SerializeField] private Transform landingHint;

        private const int RingSegments = 32;
        private readonly Vector3[] _ringPoints = new Vector3[RingSegments + 1];
        private LineRenderer _haloRing;
        private Material _haloMaterial;
        private LevelSession _session;
        private Transform _player;
        private float _nextAmbientPulseAt;
        private bool _highlighted;

        public override bool CanInteract => base.CanInteract && IsGauntletUnlocked();
        public override string DisplayPrompt => IsGauntletUnlocked()
            ? "Magnet pull"
            : "Build Junk Magnet Gauntlet to pull";
        public bool IsHighlighted => _highlighted;
        public bool HasVisibleHaloForDiagnostics => _haloRing != null && _haloRing.enabled;

        private void Awake()
        {
            EnsureHaloRing();
            var phase = Mathf.Abs(transform.position.x * 0.41f + transform.position.z * 0.23f) % ambientPulseInterval;
            _nextAmbientPulseAt = Time.time + 0.5f + phase;
        }

        private void OnDestroy()
        {
            if (_haloMaterial != null)
            {
                Destroy(_haloMaterial);
            }
        }

        public void SetHighlighted(bool highlighted)
        {
            _highlighted = highlighted;
        }

        protected override void HandleInteract(GameObject interactor)
        {
            var motor = interactor != null
                ? interactor.GetComponentInParent<SplatMotor>()
                : FindAnyObjectByType<SplatMotor>();
            if (motor == null)
            {
                return;
            }

            var gauntlet = FindAnyObjectByType<JunkMagnetGauntlet>();
            if (gauntlet == null)
            {
                gauntlet = motor.GetComponent<JunkMagnetGauntlet>() ?? motor.gameObject.AddComponent<JunkMagnetGauntlet>();
            }

            gauntlet.AttachOwner(motor.transform);
            gauntlet.PullToAnchor(this);
        }

        /// <summary>
        /// Resolves a forgiving safe landing clearance point near or just beyond this magnet anchor.
        /// Prefers an authored landingHint or walkable ground so pulls never drop into a void.
        /// </summary>
        public Vector3 ResolveSafeLandingPoint(Vector3 fromPosition, int groundMask)
        {
            if (landingHint != null)
            {
                return landingHint.position + Vector3.up * 0.45f;
            }

            var anchorPos = transform.position;
            var planarDir = anchorPos - fromPosition;
            planarDir.y = 0f;
            planarDir = planarDir.sqrMagnitude > 0.04f ? planarDir.normalized : Vector3.forward;

            var probeOffsets = new[]
            {
                planarDir * 1.4f,
                Vector3.zero,
                -planarDir * 1.1f
            };
            for (var i = 0; i < probeOffsets.Length; i++)
            {
                var probeTop = anchorPos + probeOffsets[i] + Vector3.up * 2.0f;
                if (Physics.Raycast(probeTop, Vector3.down, out var hit, 5.2f, groundMask, QueryTriggerInteraction.Ignore)
                    && hit.normal.y >= 0.65f)
                {
                    return new Vector3(hit.point.x, Mathf.Max(anchorPos.y - 0.35f, hit.point.y + 1.15f), hit.point.z);
                }
            }

            return anchorPos + Vector3.up * 0.35f;
        }

        private void Update()
        {
            UpdateHaloVisual();
            TickAmbientMagnetPulse();
        }

        private void UpdateHaloVisual()
        {
            EnsureHaloRing();
            if (_haloRing == null)
            {
                return;
            }

            var cam = UnityEngine.Camera.main;
            if (cam != null)
            {
                _haloRing.transform.rotation = Quaternion.LookRotation(-cam.transform.forward, cam.transform.up);
            }

            var unlocked = IsGauntletUnlocked();
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (_highlighted ? 7.0f : 3.0f) + transform.position.x * 0.35f);
            var radius = haloRadius * (_highlighted
                ? Mathf.Lerp(1.08f, 1.32f, pulse)
                : unlocked
                    ? Mathf.Lerp(0.90f, 1.06f, pulse)
                    : Mathf.Lerp(0.76f, 0.90f, pulse));

            // Dual-polarity palette matching CraftVfxDirector.PlayMagnetPulse (cool blue idle -> crimson coral lock-on).
            var color = _highlighted
                ? Color.Lerp(new Color(1.0f, 0.34f, 0.30f, 0.96f), new Color(1.0f, 0.78f, 0.32f, 0.98f), 0.35f * pulse)
                : unlocked
                    ? Color.Lerp(new Color(0.32f, 0.76f, 1.0f, 0.72f), new Color(1.0f, 0.42f, 0.36f, 0.84f), 0.35f * pulse)
                    : new Color(0.34f, 0.72f, 0.98f, Mathf.Lerp(0.28f, 0.54f, pulse));

            _haloRing.startWidth = _highlighted ? 0.09f : 0.052f;
            _haloRing.endWidth = _haloRing.startWidth;
            _haloRing.startColor = color;
            _haloRing.endColor = color;
            if (_haloMaterial != null)
            {
                if (_haloMaterial.HasProperty("_BaseColor")) _haloMaterial.SetColor("_BaseColor", color);
                if (_haloMaterial.HasProperty("_Color")) _haloMaterial.SetColor("_Color", color);
            }

            for (var i = 0; i <= RingSegments; i++)
            {
                var angle = (i / (float)RingSegments) * Mathf.PI * 2f;
                _ringPoints[i] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
            }

            _haloRing.SetPositions(_ringPoints);
            _haloRing.enabled = true;
        }

        private void TickAmbientMagnetPulse()
        {
            if (Time.time < _nextAmbientPulseAt)
            {
                return;
            }

            if (_player == null)
            {
                var motor = FindAnyObjectByType<SplatMotor>();
                if (motor != null) _player = motor.transform;
            }

            _nextAmbientPulseAt = Time.time + (_highlighted ? ambientPulseInterval * 0.52f : ambientPulseInterval);
            if (_player == null)
            {
                return;
            }

            var sqrDist = (_player.position - transform.position).sqrMagnitude;
            if (sqrDist <= ambientPulseRadius * ambientPulseRadius)
            {
                CraftVfxDirector.PlayMagnetPulse(transform.position, active: _highlighted);
            }
        }

        private bool IsGauntletUnlocked()
        {
            if (string.IsNullOrWhiteSpace(requiredInventionId))
            {
                return true;
            }

            if (_session == null)
            {
                _session = FindAnyObjectByType<LevelSession>();
            }

            return _session != null && _session.HasInvention(requiredInventionId);
        }

        private void EnsureHaloRing()
        {
            if (_haloRing != null)
            {
                return;
            }

            var ringGo = new GameObject("VFX_MagnetAmbientHalo");
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localPosition = Vector3.zero;
            _haloRing = ringGo.AddComponent<LineRenderer>();
            _haloRing.useWorldSpace = false;
            _haloRing.loop = true;
            _haloRing.positionCount = RingSegments + 1;
            _haloRing.startWidth = 0.052f;
            _haloRing.endWidth = 0.052f;
            _haloRing.numCapVertices = 3;
            _haloRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _haloRing.receiveShadows = false;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _haloMaterial = new Material(shader) { name = "Mat_MagnetAmbientHalo_Runtime" };
                if (_haloMaterial.HasProperty("_Surface")) _haloMaterial.SetFloat("_Surface", 1f);
                if (_haloMaterial.HasProperty("_ZWrite")) _haloMaterial.SetFloat("_ZWrite", 0f);
                _haloMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _haloMaterial.renderQueue = 3000;
                _haloRing.sharedMaterial = _haloMaterial;
            }
        }
    }
}
