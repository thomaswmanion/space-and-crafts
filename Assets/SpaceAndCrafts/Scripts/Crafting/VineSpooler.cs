using System.Collections;
using System.Collections.Generic;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.VFX;
using UnityEngine;

namespace SpaceAndCrafts.Crafting
{
    /// <summary>
    /// World 2 invention: Pingline Spooler. Retains the serialized class name and invention ID
    /// ("vine_spooler") so World 2 scene references and saves remain compatible.
    /// Provides smooth, frame-rate-independent arched Pingline zips, glowing harmonic tether VFX,
    /// cyan/gold anchor pulse rings, Jump-cancel dismount hops, and safe-ledge arrival pops.
    /// </summary>
    public sealed class VineSpooler : MonoBehaviour
    {
        [SerializeField] private float maxRange = 18f;
        [SerializeField] private float pullSpeed = 19.5f;
        [SerializeField] private LayerMask grappleMask = ~0;
        [SerializeField] private string inventionId = "vine_spooler";
        [SerializeField, Min(0.5f)] private float maxZipDuration = 2.2f;
        [SerializeField, Min(0f)] private float arrivalUpwardPop = 6.2f;
        [SerializeField, Min(0f)] private float arrivalForwardCarry = 4.6f;
        [SerializeField, Min(0f)] private float zipArcLift = 2.6f;

        private const int RingPointCount = 33;
        private const int TetherSegmentCount = 16;

        private bool _latched;
        private Vector3 _latchPoint;
        private Vector3 _zipDestination;
        private Vector3 _zipStartPos;
        private Vector3 _lastProgressPos;
        private float _zipElapsed;
        private float _stallTimer;
        private float _nextAnchorRefreshAt;
        private float _tetherFadeUntil;
        private Transform _owner;
        private SplatMotor _ownerMotor;
        private SplatInputReader _ownerInput;
        private SplatInteractor _ownerInteractor;
        private LevelSession _session;
        private PinglineAnchor _highlightedAnchor;
        private readonly List<PinglineAnchor> _anchors = new();

        private LineRenderer _pingRing;
        private Material _pingMaterial;
        private LineRenderer _tetherLine;
        private Material _tetherMaterial;
        private Coroutine _pingRoutine;
        private readonly Vector3[] _ringPoints = new Vector3[RingPointCount];
        private readonly Vector3[] _tetherPoints = new Vector3[TetherSegmentCount];

        public bool IsLatched => _latched;
        public string InventionId => inventionId;
        public PinglineAnchor HighlightedAnchor => _highlightedAnchor;
        public int LatchCountForDiagnostics { get; private set; }
        public Vector3 LastLatchPointForDiagnostics => _latchPoint;
        public bool HasVisibleTetherForDiagnostics => _tetherLine != null && _tetherLine.enabled;
        public bool HasVisiblePingRingForDiagnostics => _pingRing != null && _pingRing.enabled;

        private void Awake()
        {
            ResolveOwner();
            EnsureCavernAnchors();
        }

        private void OnEnable()
        {
            GameEvents.BuildCompleted += HandleBuildCompleted;
            ResolveOwner();
            EnsureCavernAnchors();
        }

        private void OnDisable()
        {
            GameEvents.BuildCompleted -= HandleBuildCompleted;
            ClearHighlight();
            if (_latched)
            {
                Release(applyPop: false);
            }

            if (_tetherLine != null) _tetherLine.enabled = false;
            if (_pingRing != null) _pingRing.enabled = false;
        }

        private void OnDestroy()
        {
            if (_pingMaterial != null) Destroy(_pingMaterial);
            if (_tetherMaterial != null) Destroy(_tetherMaterial);
        }

        public void AttachOwner(Transform owner)
        {
            _owner = owner;
            _ownerMotor = owner != null ? owner.GetComponent<SplatMotor>() : null;
            _ownerInput = owner != null ? owner.GetComponent<SplatInputReader>() : null;
            _ownerInteractor = owner != null ? owner.GetComponent<SplatInteractor>() : null;
        }

        public bool TryGrapple(Vector3 origin, Vector3 direction)
        {
            ResolveOwner();
            if (_owner == null)
            {
                return false;
            }

            if (direction.sqrMagnitude < 0.0001f)
            {
                return false;
            }

            if (!Physics.Raycast(origin, direction.normalized, out var hit, maxRange, grappleMask, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            var anchor = hit.collider != null ? hit.collider.GetComponentInParent<PinglineAnchor>() : null;
            if (anchor != null)
            {
                LatchToAnchor(anchor);
            }
            else
            {
                LatchTo(hit.point);
            }

            return true;
        }

        public void LatchToAnchor(PinglineAnchor anchor)
        {
            if (anchor == null)
            {
                return;
            }

            ResolveOwner();
            if (_owner == null)
            {
                return;
            }

            var groundMask = _ownerMotor != null ? _ownerMotor.GroundSupportMask : Physics.DefaultRaycastLayers;
            var safeTarget = anchor.ResolveSafeTargetPoint(_owner.position, groundMask);
            BeginLatch(anchor.transform.position, safeTarget);
        }

        /// <summary>Direct latch used by teach pads / scripted yanks (no raycast).</summary>
        public void LatchTo(Vector3 worldPoint)
        {
            ResolveOwner();
            if (_owner == null)
            {
                return;
            }

            var groundMask = _ownerMotor != null ? _ownerMotor.GroundSupportMask : Physics.DefaultRaycastLayers;
            var safeTarget = ResolveSafeDestination(worldPoint, _owner.position, groundMask);
            BeginLatch(worldPoint, safeTarget);
        }

        public void Release()
        {
            Release(applyPop: true);
        }

        private void BeginLatch(Vector3 visualAnchorPoint, Vector3 safeDestination)
        {
            _latchPoint = visualAnchorPoint;
            _zipDestination = safeDestination;
            _zipStartPos = _owner.position;
            _lastProgressPos = _owner.position;
            _zipElapsed = 0f;
            _stallTimer = 0f;
            _latched = true;
            LatchCountForDiagnostics++;

            TempSfxPlayer.PlayPingline();
            CraftVfxDirector.PlayPinglinePulse(_latchPoint, latched: true);
            GameEvents.RaiseInventionUsed(inventionId);

            var rig = FindAnyObjectByType<PlatformingCameraRig>();
            if (rig != null)
            {
                rig.Punch(0.09f);
            }

            EnsureTetherLine();
            UpdateTetherVisual(1f);

            if (_pingRoutine != null) StopCoroutine(_pingRoutine);
            _pingRoutine = StartCoroutine(ShowAnchorPing());
        }

        private void Release(bool applyPop)
        {
            if (!_latched)
            {
                return;
            }

            _latched = false;
            _tetherFadeUntil = Time.time + 0.14f;

            if (applyPop && _ownerMotor != null)
            {
                var planarForward = _zipDestination - _zipStartPos;
                planarForward.y = 0f;
                if (planarForward.sqrMagnitude > 0.04f)
                {
                    planarForward.Normalize();
                }
                else
                {
                    planarForward = _owner != null ? _owner.forward : Vector3.forward;
                }

                // Forgiving Mario-Odyssey apex landing hop so Splat lands cleanly onto broad safe ledges.
                var dismountVelocity = planarForward * arrivalForwardCarry + Vector3.up * arrivalUpwardPop;
                _ownerMotor.ApplyCraftedLaunch(dismountVelocity, planarCarrySeconds: 0.35f);
            }
        }

        private void Update()
        {
            ResolveOwner();

            if (Time.time >= _nextAnchorRefreshAt)
            {
                EnsureCavernAnchors();
                _nextAnchorRefreshAt = Time.time + 1.5f;
            }

            if (_latched)
            {
                TickActiveZip(Time.deltaTime);
                return;
            }

            TickTetherFade();
            TickRemoteAnchorLockOn();
        }

        private void TickActiveZip(float dt)
        {
            if (_owner == null || _ownerMotor == null)
            {
                Release(applyPop: false);
                return;
            }

            _zipElapsed += dt;

            // Allow Mario-Odyssey Jump-cancel mid-zip once the initial snap has cleared.
            if (_zipElapsed > 0.16f && _ownerInput != null && _ownerInput.JumpPressedThisFrame)
            {
                Release(applyPop: true);
                return;
            }

            var toTarget = _zipDestination - _owner.position;
            var remainingDistance = toTarget.magnitude;
            if (remainingDistance <= 1.05f || _zipElapsed >= maxZipDuration)
            {
                Release(applyPop: true);
                return;
            }

            // Stall protection so cavern ribs or ceilings can never trap Splat mid-zip.
            if (Vector3.Distance(_owner.position, _lastProgressPos) < 0.08f)
            {
                _stallTimer += dt;
                if (_stallTimer >= 0.30f)
                {
                    Release(applyPop: true);
                    return;
                }
            }
            else
            {
                _stallTimer = 0f;
                _lastProgressPos = _owner.position;
            }

            var ramp = Mathf.SmoothStep(0.65f, 1f, Mathf.Clamp01(_zipElapsed / 0.09f));
            var clampedSpeed = Mathf.Clamp(pullSpeed, 12f, 28f) * ramp;
            var totalDist = Mathf.Max(1f, Vector3.Distance(_zipStartPos, _zipDestination));
            var progress = Mathf.Clamp01(1f - remainingDistance / totalDist);
            // Gentle upward bell-curve lift keeps Splat clearing ledges and slopes cleanly.
            var arcBoost = Mathf.Sin(progress * Mathf.PI) * zipArcLift;
            var zipVelocity = toTarget.normalized * clampedSpeed + Vector3.up * arcBoost;

            _ownerMotor.ApplyCraftedLaunch(zipVelocity, planarCarrySeconds: 0.25f);
            UpdateTetherVisual(1f);
        }

        private void TickRemoteAnchorLockOn()
        {
            if (_owner == null || !IsSpoolerUnlocked())
            {
                ClearHighlight();
                return;
            }

            // Yield to close-range interactables (BuildSite, pickups, route boards).
            if (_ownerInteractor != null && _ownerInteractor.CurrentFocus != null)
            {
                ClearHighlight();
                return;
            }

            var bestAnchor = FindBestLockOnAnchor();
            if (_highlightedAnchor != bestAnchor)
            {
                if (_highlightedAnchor != null) _highlightedAnchor.SetHighlighted(false);
                _highlightedAnchor = bestAnchor;
                if (_highlightedAnchor != null) _highlightedAnchor.SetHighlighted(true);
            }

            if (_highlightedAnchor != null && _ownerInput != null && _ownerInput.InteractPressedThisFrame)
            {
                LatchToAnchor(_highlightedAnchor);
            }
        }

        private PinglineAnchor FindBestLockOnAnchor()
        {
            var cam = UnityEngine.Camera.main;
            var aimOrigin = cam != null ? cam.transform.position : _owner.position + Vector3.up * 1.1f;
            var aimForward = cam != null ? cam.transform.forward : _owner.forward;
            var maxRangeSqr = maxRange * maxRange;

            PinglineAnchor best = null;
            var bestScore = float.NegativeInfinity;
            for (var i = 0; i < _anchors.Count; i++)
            {
                var anchor = _anchors[i];
                if (anchor == null || !anchor.isActiveAndEnabled)
                {
                    continue;
                }

                var toAnchorFromPlayer = anchor.transform.position - _owner.position;
                var sqrDist = toAnchorFromPlayer.sqrMagnitude;
                if (sqrDist < 2.25f || sqrDist > maxRangeSqr)
                {
                    continue;
                }

                var toAnchorFromCam = (anchor.transform.position - aimOrigin).normalized;
                var alignment = Vector3.Dot(aimForward, toAnchorFromCam);
                if (alignment < 0.42f)
                {
                    continue;
                }

                var dist = Mathf.Sqrt(sqrDist);
                var score = alignment * 2.2f - (dist / Mathf.Max(1f, maxRange)) * 0.65f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = anchor;
                }
            }

            return best;
        }

        private void ClearHighlight()
        {
            if (_highlightedAnchor != null)
            {
                _highlightedAnchor.SetHighlighted(false);
                _highlightedAnchor = null;
            }
        }

        private void HandleBuildCompleted(string builtId)
        {
            if (string.Equals(builtId, inventionId, System.StringComparison.Ordinal))
            {
                EnsureCavernAnchors();
            }
        }

        private void EnsureCavernAnchors()
        {
            _anchors.Clear();
            var transforms = FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
            for (var i = 0; i < transforms.Length; i++)
            {
                var tr = transforms[i];
                if (tr == null) continue;
                var isAnchorName = tr.name == "ART_GrappleAnchor"
                    || tr.name == "ART_VineAnchor"
                    || tr.name.StartsWith("ART_PinglineAnchor", System.StringComparison.Ordinal);
                var existing = tr.GetComponent<PinglineAnchor>();
                if (existing == null && isAnchorName)
                {
                    existing = tr.gameObject.AddComponent<PinglineAnchor>();
                }

                if (existing != null)
                {
                    _anchors.Add(existing);
                }
            }
        }

        private Vector3 ResolveSafeDestination(Vector3 anchorPoint, Vector3 fromPosition, int groundMask)
        {
            var planarDir = anchorPoint - fromPosition;
            planarDir.y = 0f;
            planarDir = planarDir.sqrMagnitude > 0.04f ? planarDir.normalized : Vector3.forward;

            var probeTop = anchorPoint + planarDir * 1.25f + Vector3.up * 1.5f;
            if (Physics.Raycast(probeTop, Vector3.down, out var hit, 4.0f, groundMask, QueryTriggerInteraction.Ignore)
                && hit.normal.y >= 0.65f)
            {
                return new Vector3(hit.point.x, Mathf.Max(anchorPoint.y - 0.35f, hit.point.y + 1.15f), hit.point.z);
            }

            return anchorPoint + Vector3.up * 0.3f;
        }

        private bool IsSpoolerUnlocked()
        {
            if (string.IsNullOrWhiteSpace(inventionId))
            {
                return true;
            }

            if (_session == null)
            {
                _session = FindAnyObjectByType<LevelSession>();
            }

            return _session != null && _session.HasInvention(inventionId);
        }

        private void ResolveOwner()
        {
            if (_owner != null && _ownerMotor != null)
            {
                return;
            }

            var motor = _owner != null ? _owner.GetComponent<SplatMotor>() : FindAnyObjectByType<SplatMotor>();
            if (motor != null)
            {
                AttachOwner(motor.transform);
            }
        }

        private void TickTetherFade()
        {
            if (_tetherLine == null || !_tetherLine.enabled)
            {
                return;
            }

            if (Time.time >= _tetherFadeUntil)
            {
                _tetherLine.enabled = false;
                return;
            }

            var alpha = Mathf.Clamp01((_tetherFadeUntil - Time.time) / 0.14f);
            UpdateTetherVisual(alpha);
        }

        private void UpdateTetherVisual(float alpha)
        {
            EnsureTetherLine();
            if (_tetherLine == null || _owner == null)
            {
                return;
            }

            var start = _owner.position + Vector3.up * 0.85f;
            var end = _latchPoint;
            var chord = end - start;
            var right = Vector3.Cross(chord.sqrMagnitude > 0.01f ? chord.normalized : Vector3.forward, Vector3.up);
            if (right.sqrMagnitude < 0.01f) right = Vector3.right;
            right.Normalize();

            var waveAmplitude = Mathf.Clamp01(1f - _zipElapsed * 2.4f) * 0.22f * alpha;
            for (var i = 0; i < TetherSegmentCount; i++)
            {
                var t = i / (float)(TetherSegmentCount - 1);
                var point = Vector3.Lerp(start, end, t);
                var envelope = Mathf.Sin(t * Mathf.PI);
                var wave = Mathf.Sin(t * Mathf.PI * 3f - Time.time * 28f) * waveAmplitude * envelope;
                point += right * wave + Vector3.up * (envelope * 0.14f * alpha);
                _tetherPoints[i] = point;
            }

            var startCol = new Color(0.32f, 0.94f, 1.0f, 0.95f * alpha);
            var endCol = new Color(1.0f, 0.88f, 0.38f, 0.98f * alpha);
            _tetherLine.startColor = startCol;
            _tetherLine.endColor = endCol;
            if (_tetherMaterial != null)
            {
                var matCol = Color.Lerp(startCol, endCol, 0.35f);
                if (_tetherMaterial.HasProperty("_BaseColor")) _tetherMaterial.SetColor("_BaseColor", matCol);
                if (_tetherMaterial.HasProperty("_Color")) _tetherMaterial.SetColor("_Color", matCol);
            }

            _tetherLine.SetPositions(_tetherPoints);
            _tetherLine.enabled = true;
        }

        private IEnumerator ShowAnchorPing()
        {
            EnsurePingRing();
            if (_pingRing == null) yield break;

            var cameraTransform = UnityEngine.Camera.main != null ? UnityEngine.Camera.main.transform : null;
            _pingRing.transform.SetPositionAndRotation(
                _latchPoint + Vector3.up * 0.08f,
                cameraTransform != null
                    ? Quaternion.LookRotation(-cameraTransform.forward, cameraTransform.up)
                    : Quaternion.LookRotation(Vector3.forward, Vector3.up));
            _pingRing.enabled = true;

            for (var pulse = 0; pulse < 2; pulse++)
            {
                const float duration = 0.26f;
                var elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.deltaTime;
                    var t = Mathf.Clamp01(elapsed / duration);
                    var radius = Mathf.Lerp(0.18f, 1.15f, Mathf.SmoothStep(0f, 1f, t));
                    var color = pulse == 0
                        ? new Color(0.35f, 0.94f, 1f, (1f - t) * 0.95f)
                        : new Color(1.0f, 0.86f, 0.36f, (1f - t) * 0.9f);
                    _pingRing.startColor = color;
                    _pingRing.endColor = color;
                    if (_pingMaterial != null)
                    {
                        if (_pingMaterial.HasProperty("_BaseColor")) _pingMaterial.SetColor("_BaseColor", color);
                        if (_pingMaterial.HasProperty("_Color")) _pingMaterial.SetColor("_Color", color);
                    }

                    for (var i = 0; i < _ringPoints.Length; i++)
                    {
                        var angle = i / 32f * Mathf.PI * 2f;
                        _ringPoints[i] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
                    }

                    _pingRing.SetPositions(_ringPoints);
                    yield return null;
                }

                if (pulse == 0) yield return new WaitForSeconds(0.06f);
            }

            _pingRing.enabled = false;
            _pingRoutine = null;
        }

        private void EnsureTetherLine()
        {
            if (_tetherLine != null) return;
            var lineObject = new GameObject("VFX_PinglineTether");
            lineObject.transform.SetParent(transform, true);
            _tetherLine = lineObject.AddComponent<LineRenderer>();
            _tetherLine.useWorldSpace = true;
            _tetherLine.loop = false;
            _tetherLine.positionCount = TetherSegmentCount;
            _tetherLine.startWidth = 0.08f;
            _tetherLine.endWidth = 0.05f;
            _tetherLine.numCapVertices = 4;
            _tetherLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _tetherLine.receiveShadows = false;
            _tetherLine.enabled = false;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _tetherMaterial = new Material(shader) { name = "Mat_PinglineTether_Runtime" };
                if (_tetherMaterial.HasProperty("_Surface")) _tetherMaterial.SetFloat("_Surface", 1f);
                if (_tetherMaterial.HasProperty("_ZWrite")) _tetherMaterial.SetFloat("_ZWrite", 0f);
                _tetherMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _tetherMaterial.renderQueue = 3005;
                _tetherLine.sharedMaterial = _tetherMaterial;
            }
        }

        private void EnsurePingRing()
        {
            if (_pingRing != null) return;
            var ringObject = new GameObject("VFX_PinglineAnchorPulse");
            ringObject.transform.SetParent(transform, true);
            _pingRing = ringObject.AddComponent<LineRenderer>();
            _pingRing.useWorldSpace = false;
            _pingRing.loop = true;
            _pingRing.positionCount = _ringPoints.Length;
            _pingRing.startWidth = 0.065f;
            _pingRing.endWidth = 0.024f;
            _pingRing.numCapVertices = 3;
            _pingRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _pingRing.receiveShadows = false;
            _pingRing.enabled = false;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _pingMaterial = new Material(shader) { name = "Mat_PinglinePulse_Runtime" };
                if (_pingMaterial.HasProperty("_Surface")) _pingMaterial.SetFloat("_Surface", 1f);
                if (_pingMaterial.HasProperty("_ZWrite")) _pingMaterial.SetFloat("_ZWrite", 0f);
                _pingMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _pingMaterial.renderQueue = 3000;
                if (_pingMaterial.HasProperty("_BaseColor")) _pingMaterial.SetColor("_BaseColor", new Color(0.48f, 0.92f, 1f, 0.9f));
                if (_pingMaterial.HasProperty("_Color")) _pingMaterial.SetColor("_Color", new Color(0.48f, 0.92f, 1f, 0.9f));
                _pingRing.sharedMaterial = _pingMaterial;
            }
        }
    }
}
