using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.VFX;
using UnityEngine;

namespace SpaceAndCrafts.Crafting
{
    /// <summary>
    /// Resonant anchor ring for World 2's Pingline Spooler (and reusable in later kingdoms).
    /// Renders an ambient cyan echo halo, pulses periodically when Splat is nearby, brightens
    /// into a gold-cyan lock-on beacon when in latch range, and resolves a safe landing spot
    /// so every Pingline zip ends on broad supported ground with zero void punishment.
    /// </summary>
    public sealed class PinglineAnchor : Interactable
    {
        [SerializeField] private string requiredInventionId = "vine_spooler";
        [SerializeField] private float ambientPulseRadius = 24f;
        [SerializeField] private float ambientPulseInterval = 3.2f;
        [SerializeField] private float haloRadius = 0.72f;
        [SerializeField] private Transform landingHint;

        private const int RingSegments = 32;
        private readonly Vector3[] _ringPoints = new Vector3[RingSegments + 1];
        private LineRenderer _haloRing;
        private Material _haloMaterial;
        private LevelSession _session;
        private Transform _player;
        private float _nextAmbientPulseAt;
        private bool _highlighted;

        public override bool CanInteract => base.CanInteract && IsSpoolerUnlocked();
        public override string DisplayPrompt => IsSpoolerUnlocked()
            ? "Pingline zip"
            : "Build Pingline Spooler to zip";
        public bool IsHighlighted => _highlighted;
        public bool HasVisibleHaloForDiagnostics => _haloRing != null && _haloRing.enabled;

        private void Awake()
        {
            EnsureHaloRing();
            // Stagger ambient cave echo pulses across anchors so the cavern shimmers naturally.
            var phase = Mathf.Abs(transform.position.x * 0.37f + transform.position.z * 0.19f) % ambientPulseInterval;
            _nextAmbientPulseAt = Time.time + 0.45f + phase;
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

            var spooler = FindAnyObjectByType<VineSpooler>();
            if (spooler == null)
            {
                spooler = motor.GetComponent<VineSpooler>() ?? motor.gameObject.AddComponent<VineSpooler>();
            }

            spooler.AttachOwner(motor.transform);
            spooler.LatchToAnchor(this);
        }

        /// <summary>
        /// Resolves a forgiving landing/arrival clearance point for this anchor.
        /// Prefers an authored landingHint or nearby walkable ledge so Splat never drops into a void.
        /// </summary>
        public Vector3 ResolveSafeTargetPoint(Vector3 fromPosition, int groundMask)
        {
            if (landingHint != null)
            {
                return landingHint.position + Vector3.up * 0.45f;
            }

            var anchorPos = transform.position;
            var planarDir = anchorPos - fromPosition;
            planarDir.y = 0f;
            if (planarDir.sqrMagnitude > 0.04f)
            {
                planarDir.Normalize();
            }
            else
            {
                planarDir = Vector3.forward;
            }

            // Probe slightly past and directly below the anchor for a safe ledge or cave floor.
            var probeOffsets = new[]
            {
                planarDir * 1.4f,
                Vector3.zero,
                -planarDir * 1.1f
            };
            for (var i = 0; i < probeOffsets.Length; i++)
            {
                var probeTop = anchorPos + probeOffsets[i] + Vector3.up * 1.6f;
                if (Physics.Raycast(probeTop, Vector3.down, out var hit, 4.2f, groundMask, QueryTriggerInteraction.Ignore)
                    && hit.normal.y >= 0.65f)
                {
                    // If a walkable ledge sits just below the anchor ring, aim cleanly above that ledge.
                    return new Vector3(hit.point.x, Mathf.Max(anchorPos.y - 0.35f, hit.point.y + 1.15f), hit.point.z);
                }
            }

            // Overhead cavern anchor: zip right through the resonant crystal with upward headroom.
            return anchorPos + Vector3.up * 0.3f;
        }

        private void Update()
        {
            UpdateHaloVisual();
            TickAmbientEchoPulse();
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

            var unlocked = IsSpoolerUnlocked();
            var breath = 0.5f + 0.5f * Mathf.Sin(Time.time * (_highlighted ? 6.5f : 2.8f) + transform.position.z * 0.4f);
            var radius = haloRadius * (_highlighted
                ? Mathf.Lerp(1.06f, 1.28f, breath)
                : unlocked
                    ? Mathf.Lerp(0.88f, 1.04f, breath)
                    : Mathf.Lerp(0.76f, 0.90f, breath));

            var color = _highlighted
                ? Color.Lerp(new Color(0.32f, 0.95f, 1.0f, 0.95f), new Color(1.0f, 0.86f, 0.34f, 0.98f), 0.55f + 0.35f * breath)
                : unlocked
                    ? new Color(0.28f, 0.92f, 1.0f, Mathf.Lerp(0.50f, 0.86f, breath))
                    : new Color(0.28f, 0.84f, 0.96f, Mathf.Lerp(0.26f, 0.52f, breath));

            _haloRing.startWidth = _highlighted ? 0.085f : 0.048f;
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

        private void TickAmbientEchoPulse()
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

            _nextAmbientPulseAt = Time.time + (_highlighted ? ambientPulseInterval * 0.55f : ambientPulseInterval);
            if (_player == null)
            {
                return;
            }

            var sqrDist = (_player.position - transform.position).sqrMagnitude;
            if (sqrDist <= ambientPulseRadius * ambientPulseRadius)
            {
                CraftVfxDirector.PlayPinglinePulse(transform.position, latched: _highlighted);
            }
        }

        private bool IsSpoolerUnlocked()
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

            var ringGo = new GameObject("VFX_PinglineAmbientHalo");
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localPosition = Vector3.zero;
            _haloRing = ringGo.AddComponent<LineRenderer>();
            _haloRing.useWorldSpace = false;
            _haloRing.loop = true;
            _haloRing.positionCount = RingSegments + 1;
            _haloRing.startWidth = 0.048f;
            _haloRing.endWidth = 0.048f;
            _haloRing.numCapVertices = 3;
            _haloRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _haloRing.receiveShadows = false;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _haloMaterial = new Material(shader) { name = "Mat_PinglineAmbientHalo_Runtime" };
                if (_haloMaterial.HasProperty("_Surface")) _haloMaterial.SetFloat("_Surface", 1f);
                if (_haloMaterial.HasProperty("_ZWrite")) _haloMaterial.SetFloat("_ZWrite", 0f);
                _haloMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _haloMaterial.renderQueue = 3000;
                _haloRing.sharedMaterial = _haloMaterial;
            }
        }
    }
}
