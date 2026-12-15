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
    /// World 3 invention: Junk Magnet Gauntlet.
    /// Provides magnetic pull-dash traversal toward resonant foil/scrap anchors, remote lock-on
    /// targeting, dual-polarity flux beam + pulse VFX, metallic snap audio, Jump-cancel mid-pull,
    /// safe-land arrival hops, and live scrap/rigidbody magnetism.
    /// </summary>
    public sealed class JunkMagnetGauntlet : MonoBehaviour
    {
        [SerializeField] private float pullRadius = 8f;
        [SerializeField] private float pullForce = 28f;
        [SerializeField] private string inventionId = "junk_magnet_gauntlet";
        [SerializeField, Min(4f)] private float maxTargetRange = 18f;
        [SerializeField, Min(10f)] private float pullDashSpeed = 20.5f;
        [SerializeField, Min(0.5f)] private float maxPullDuration = 2.0f;
        [SerializeField, Min(0f)] private float pullArcLift = 2.2f;
        [SerializeField, Min(0f)] private float arrivalUpwardPop = 5.6f;
        [SerializeField, Min(0f)] private float arrivalForwardCarry = 4.4f;

        private const int FluxSegments = 16;

        private bool _active;
        private bool _pulling;
        private Vector3 _targetPoint;
        private Vector3 _pullDestination;
        private Vector3 _pullStartPos;
        private Vector3 _lastProgressPos;
        private float _pullElapsed;
        private float _stallTimer;
        private float _nextAnchorRefreshAt;
        private float _fieldFadeUntil;
        private Transform _owner;
        private SplatMotor _ownerMotor;
        private SplatInputReader _ownerInput;
        private SplatInteractor _ownerInteractor;
        private LevelSession _session;
        private MagnetAnchor _highlightedAnchor;
        private readonly List<MagnetAnchor> _anchors = new();

        private LineRenderer _fieldLine;
        private Material _fieldMaterial;
        private readonly Vector3[] _fieldPoints = new Vector3[FluxSegments];

        public string InventionId => inventionId;
        public bool IsPulling => _pulling;
        public MagnetAnchor HighlightedAnchor => _highlightedAnchor;
        public int PullCountForDiagnostics { get; private set; }
        public Vector3 LastPullTargetForDiagnostics => _targetPoint;
        public bool HasVisibleFieldArcForDiagnostics => _fieldLine != null && _fieldLine.enabled;

        public void SetActivePull(bool active) => _active = active;

        private void Awake()
        {
            ResolveOwner();
            EnsureMarshAnchors();
        }

        private void OnEnable()
        {
            GameEvents.BuildCompleted += HandleBuildCompleted;
            ResolveOwner();
            EnsureMarshAnchors();
        }

        private void OnDisable()
        {
            GameEvents.BuildCompleted -= HandleBuildCompleted;
            ClearHighlight();
            if (_pulling)
            {
                ReleasePull(applyPop: false);
            }

            if (_fieldLine != null) _fieldLine.enabled = false;
        }

        private void OnDestroy()
        {
            if (_fieldMaterial != null) Destroy(_fieldMaterial);
        }

        public void AttachOwner(Transform owner)
        {
            _owner = owner;
            _ownerMotor = owner != null ? owner.GetComponent<SplatMotor>() : null;
            _ownerInput = owner != null ? owner.GetComponent<SplatInputReader>() : null;
            _ownerInteractor = owner != null ? owner.GetComponent<SplatInteractor>() : null;
        }

        public void PullToAnchor(MagnetAnchor anchor)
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
            var safeDestination = anchor.ResolveSafeLandingPoint(_owner.position, groundMask);
            BeginPull(anchor.transform.position, safeDestination);
        }

        /// <summary>Direct magnetic pull-dash used by teach pads and scripted encounters.</summary>
        public void PullTo(Vector3 worldPoint)
        {
            ResolveOwner();
            if (_owner == null)
            {
                return;
            }

            var groundMask = _ownerMotor != null ? _ownerMotor.GroundSupportMask : Physics.DefaultRaycastLayers;
            var safeDestination = ResolveSafeDestination(worldPoint, _owner.position, groundMask);
            BeginPull(worldPoint, safeDestination);
        }

        public void ReleasePull()
        {
            ReleasePull(applyPop: true);
        }

        private void BeginPull(Vector3 visualAnchorPoint, Vector3 safeDestination)
        {
            _targetPoint = visualAnchorPoint;
            _pullDestination = safeDestination;
            _pullStartPos = _owner.position;
            _lastProgressPos = _owner.position;
            _pullElapsed = 0f;
            _stallTimer = 0f;
            _pulling = true;
            PullCountForDiagnostics++;

            TempSfxPlayer.PlayMagnet();
            CraftVfxDirector.PlayMagnetPulse(_targetPoint, active: true);
            CraftVfxDirector.PlayMagnetPulse(_owner.position + Vector3.up * 0.8f, active: false);
            GameEvents.RaiseInventionUsed(inventionId);

            var rig = FindAnyObjectByType<PlatformingCameraRig>();
            if (rig != null)
            {
                rig.Punch(0.11f);
            }

            EnsureFieldLine();
            UpdateFieldVisual(1f);
        }

        private void ReleasePull(bool applyPop)
        {
            if (!_pulling)
            {
                return;
            }

            _pulling = false;
            _fieldFadeUntil = Time.time + 0.16f;

            if (applyPop && _ownerMotor != null)
            {
                var planarForward = _pullDestination - _pullStartPos;
                planarForward.y = 0f;
                if (planarForward.sqrMagnitude > 0.04f)
                {
                    planarForward.Normalize();
                }
                else
                {
                    planarForward = _owner != null ? _owner.forward : Vector3.forward;
                }

                // Crisp Mario-Odyssey dismount hop onto safe open marshland.
                var dismountVelocity = planarForward * arrivalForwardCarry + Vector3.up * arrivalUpwardPop;
                _ownerMotor.ApplyCraftedLaunch(dismountVelocity, planarCarrySeconds: 0.35f);
            }
        }

        private void Update()
        {
            ResolveOwner();

            if (Time.time >= _nextAnchorRefreshAt)
            {
                EnsureMarshAnchors();
                _nextAnchorRefreshAt = Time.time + 1.5f;
            }

            if (_pulling)
            {
                TickActivePull(Time.deltaTime);
                return;
            }

            TickFieldFade();
            TickRemoteMagnetLockOn();
        }

        private void FixedUpdate()
        {
            if (!_active && !_pulling)
            {
                return;
            }

            var center = _owner != null ? _owner.position : transform.position;
            var hits = Physics.OverlapSphere(center, pullRadius);
            for (var i = 0; i < hits.Length; i++)
            {
                var rb = hits[i].attachedRigidbody;
                if (rb == null || rb.isKinematic)
                {
                    continue;
                }

                var to = center - rb.position;
                if (to.sqrMagnitude > 0.01f)
                {
                    rb.AddForce(to.normalized * pullForce, ForceMode.Acceleration);
                }
            }
        }

        private void TickActivePull(float dt)
        {
            if (_owner == null || _ownerMotor == null)
            {
                ReleasePull(applyPop: false);
                return;
            }

            _pullElapsed += dt;

            // Jump-cancel mid-pull after initial magnetic snap for responsive platforming control.
            if (_pullElapsed > 0.15f && _ownerInput != null && _ownerInput.JumpPressedThisFrame)
            {
                ReleasePull(applyPop: true);
                return;
            }

            var toTarget = _pullDestination - _owner.position;
            var remainingDistance = toTarget.magnitude;
            if (remainingDistance <= 1.1f || _pullElapsed >= maxPullDuration)
            {
                ReleasePull(applyPop: true);
                return;
            }

            if (Vector3.Distance(_owner.position, _lastProgressPos) < 0.08f)
            {
                _stallTimer += dt;
                if (_stallTimer >= 0.28f)
                {
                    ReleasePull(applyPop: true);
                    return;
                }
            }
            else
            {
                _stallTimer = 0f;
                _lastProgressPos = _owner.position;
            }

            var ramp = Mathf.SmoothStep(0.7f, 1f, Mathf.Clamp01(_pullElapsed / 0.08f));
            var speed = Mathf.Clamp(pullDashSpeed, 12f, 28f) * ramp;
            var totalDist = Mathf.Max(1f, Vector3.Distance(_pullStartPos, _pullDestination));
            var progress = Mathf.Clamp01(1f - remainingDistance / totalDist);
            var arcBoost = Mathf.Sin(progress * Mathf.PI) * pullArcLift;
            var pullVelocity = toTarget.normalized * speed + Vector3.up * arcBoost;

            _ownerMotor.ApplyCraftedLaunch(pullVelocity, planarCarrySeconds: 0.25f);
            UpdateFieldVisual(1f);
        }

        private void TickRemoteMagnetLockOn()
        {
            if (_owner == null || !IsGauntletUnlocked())
            {
                ClearHighlight();
                return;
            }

            if (_ownerInteractor != null && _ownerInteractor.CurrentFocus != null)
            {
                ClearHighlight();
                return;
            }

            var best = FindBestLockOnAnchor();
            if (_highlightedAnchor != best)
            {
                if (_highlightedAnchor != null) _highlightedAnchor.SetHighlighted(false);
                _highlightedAnchor = best;
                if (_highlightedAnchor != null) _highlightedAnchor.SetHighlighted(true);
            }

            if (_highlightedAnchor != null && _ownerInput != null && _ownerInput.InteractPressedThisFrame)
            {
                PullToAnchor(_highlightedAnchor);
            }
        }

        private MagnetAnchor FindBestLockOnAnchor()
        {
            var cam = UnityEngine.Camera.main;
            var aimOrigin = cam != null ? cam.transform.position : _owner.position + Vector3.up * 1.1f;
            var aimForward = cam != null ? cam.transform.forward : _owner.forward;
            var maxRangeSqr = maxTargetRange * maxTargetRange;

            MagnetAnchor best = null;
            var bestScore = float.NegativeInfinity;
            for (var i = 0; i < _anchors.Count; i++)
            {
                var anchor = _anchors[i];
                if (anchor == null || !anchor.isActiveAndEnabled)
                {
                    continue;
                }

                var toAnchor = anchor.transform.position - _owner.position;
                var sqrDist = toAnchor.sqrMagnitude;
                if (sqrDist < 2.25f || sqrDist > maxRangeSqr)
                {
                    continue;
                }

                var camDir = (anchor.transform.position - aimOrigin).normalized;
                var alignment = Vector3.Dot(aimForward, camDir);
                if (alignment < 0.42f)
                {
                    continue;
                }

                var dist = Mathf.Sqrt(sqrDist);
                var score = alignment * 2.2f - (dist / Mathf.Max(1f, maxTargetRange)) * 0.65f;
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
                EnsureMarshAnchors();
            }
        }

        private void EnsureMarshAnchors()
        {
            _anchors.Clear();
            var transforms = FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
            for (var i = 0; i < transforms.Length; i++)
            {
                var tr = transforms[i];
                if (tr == null) continue;
                var isMagnetTarget = tr.name == "ART_MagnetTarget"
                    || tr.name.StartsWith("ART_MagnetAnchor", System.StringComparison.Ordinal);
                var existing = tr.GetComponent<MagnetAnchor>();
                if (existing == null && isMagnetTarget)
                {
                    existing = tr.gameObject.AddComponent<MagnetAnchor>();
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

            var probeTop = anchorPoint + planarDir * 1.3f + Vector3.up * 2.0f;
            if (Physics.Raycast(probeTop, Vector3.down, out var hit, 5.0f, groundMask, QueryTriggerInteraction.Ignore)
                && hit.normal.y >= 0.65f)
            {
                return new Vector3(hit.point.x, Mathf.Max(anchorPoint.y - 0.35f, hit.point.y + 1.15f), hit.point.z);
            }

            return anchorPoint + Vector3.up * 0.35f;
        }

        private bool IsGauntletUnlocked()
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

        private void TickFieldFade()
        {
            if (_fieldLine == null || !_fieldLine.enabled)
            {
                return;
            }

            if (Time.time >= _fieldFadeUntil)
            {
                _fieldLine.enabled = false;
                return;
            }

            var alpha = Mathf.Clamp01((_fieldFadeUntil - Time.time) / 0.16f);
            UpdateFieldVisual(alpha);
        }

        private void UpdateFieldVisual(float alpha)
        {
            EnsureFieldLine();
            if (_fieldLine == null || _owner == null)
            {
                return;
            }

            var start = _owner.position + Vector3.up * 0.85f;
            var end = _targetPoint;
            var chord = end - start;
            var dir = chord.sqrMagnitude > 0.01f ? chord.normalized : Vector3.forward;
            var right = Vector3.Cross(dir, Vector3.up);
            if (right.sqrMagnitude < 0.01f) right = Vector3.right;
            right.Normalize();
            var up = Vector3.Cross(right, dir).normalized;

            for (var i = 0; i < FluxSegments; i++)
            {
                var t = i / (float)(FluxSegments - 1);
                var p = Vector3.Lerp(start, end, t);
                var envelope = Mathf.Sin(t * Mathf.PI);
                var phase = t * Mathf.PI * 4f - Time.time * 26f;
                // Spiral magnetic flux around the pull line.
                p += (right * Mathf.Cos(phase) + up * Mathf.Sin(phase)) * (0.16f * envelope * alpha);
                _fieldPoints[i] = p;
            }

            var startCol = new Color(0.32f, 0.78f, 1.0f, 0.94f * alpha);
            var endCol = new Color(1.0f, 0.36f, 0.32f, 0.98f * alpha);
            _fieldLine.startColor = startCol;
            _fieldLine.endColor = endCol;
            if (_fieldMaterial != null)
            {
                var matCol = Color.Lerp(startCol, endCol, 0.5f);
                if (_fieldMaterial.HasProperty("_BaseColor")) _fieldMaterial.SetColor("_BaseColor", matCol);
                if (_fieldMaterial.HasProperty("_Color")) _fieldMaterial.SetColor("_Color", matCol);
            }

            _fieldLine.SetPositions(_fieldPoints);
            _fieldLine.enabled = true;
        }

        private void EnsureFieldLine()
        {
            if (_fieldLine != null) return;
            var lineGo = new GameObject("VFX_MagnetFieldArc");
            lineGo.transform.SetParent(transform, true);
            _fieldLine = lineGo.AddComponent<LineRenderer>();
            _fieldLine.useWorldSpace = true;
            _fieldLine.loop = false;
            _fieldLine.positionCount = FluxSegments;
            _fieldLine.startWidth = 0.09f;
            _fieldLine.endWidth = 0.055f;
            _fieldLine.numCapVertices = 4;
            _fieldLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _fieldLine.receiveShadows = false;
            _fieldLine.enabled = false;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _fieldMaterial = new Material(shader) { name = "Mat_MagnetFieldArc_Runtime" };
                if (_fieldMaterial.HasProperty("_Surface")) _fieldMaterial.SetFloat("_Surface", 1f);
                if (_fieldMaterial.HasProperty("_ZWrite")) _fieldMaterial.SetFloat("_ZWrite", 0f);
                _fieldMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _fieldMaterial.renderQueue = 3005;
                _fieldLine.sharedMaterial = _fieldMaterial;
            }
        }
    }

    /// <summary>
    /// World 4 invention: Paint Bubble Raft.
    /// Wraps Splat in a glowing iridescent paint-bubble halo for buoyant Mario-Odyssey gliding,
    /// plays SFX_Bubble + PlayBubblePop VFX, supports Jump-cancel pop-hops, and grants crafted-launch proof.
    /// </summary>
    public sealed class PaintBubbleRaft : MonoBehaviour
    {
        [SerializeField] private float floatHeight = 2.5f;
        [SerializeField] private float riseSpeed = 4f;
        [SerializeField] private string inventionId = "paint_bubble_raft";
        [SerializeField, Min(0.4f)] private float glideDuration = 1.6f;
        [SerializeField, Min(2f)] private float glideForwardSpeed = 7.6f;
        [SerializeField, Min(2f)] private float initialLiftSpeed = 6.6f;
        [SerializeField, Min(2f)] private float popHopSpeed = 5.4f;

        private const int BubbleSegments = 32;

        private Transform _rider;
        private SplatMotor _riderMotor;
        private SplatInputReader _riderInput;
        private bool _floating;
        private float _floatElapsed;
        private float _floatTargetDuration;
        private Vector3 _glideForward;
        private LineRenderer _bubbleHalo;
        private Material _bubbleMaterial;
        private readonly Vector3[] _bubblePoints = new Vector3[BubbleSegments + 1];

        public string InventionId => inventionId;
        public bool IsFloating => _floating;
        public int FloatCountForDiagnostics { get; private set; }
        public bool HasVisibleBubbleForDiagnostics => _bubbleHalo != null && _bubbleHalo.enabled;

        public void Mount(Transform rider)
        {
            _rider = rider;
            _riderMotor = rider != null ? rider.GetComponent<SplatMotor>() : null;
            _riderInput = rider != null ? rider.GetComponent<SplatInputReader>() : null;
        }

        public void Dismount()
        {
            if (_floating)
            {
                PopBubble(applyPopHop: false);
            }

            _rider = null;
            _riderMotor = null;
            _riderInput = null;
        }

        /// <summary>Launches Splat in a buoyant iridescent paint bubble with glide steer and pop-hop cancel.</summary>
        public void LaunchBubbleFloat(SplatMotor motor, Vector3 forward, float durationSeconds = 1.55f)
        {
            if (motor == null)
            {
                return;
            }

            Mount(motor.transform);
            _glideForward = forward.sqrMagnitude > 0.01f
                ? new Vector3(forward.x, 0f, forward.z).normalized
                : motor.transform.forward;
            _floatTargetDuration = Mathf.Max(0.45f, durationSeconds > 0f ? durationSeconds : glideDuration);
            _floatElapsed = 0f;
            _floating = true;
            FloatCountForDiagnostics++;

            TempSfxPlayer.PlayBubble();
            CraftVfxDirector.PlayBubblePop(motor.transform.position + Vector3.up * 0.55f);
            GameEvents.RaiseInventionUsed(inventionId);

            var rig = FindAnyObjectByType<PlatformingCameraRig>();
            if (rig != null)
            {
                rig.Punch(0.07f);
            }

            motor.ApplyBriefFloat(_floatTargetDuration, 3.6f);
            motor.ApplyCraftedLaunch(_glideForward * glideForwardSpeed + Vector3.up * initialLiftSpeed, planarCarrySeconds: 0.45f);
            EnsureBubbleHalo();
            UpdateBubbleVisual(1f);
        }

        private void OnDisable()
        {
            if (_bubbleHalo != null) _bubbleHalo.enabled = false;
            _floating = false;
        }

        private void OnDestroy()
        {
            if (_bubbleMaterial != null) Destroy(_bubbleMaterial);
        }

        private void Update()
        {
            if (_floating)
            {
                TickBubbleFloat(Time.deltaTime);
                return;
            }

            if (_rider != null && _riderMotor == null)
            {
                var target = transform.position + Vector3.up * floatHeight;
                _rider.position = Vector3.MoveTowards(_rider.position, target, riseSpeed * Time.deltaTime);
            }
        }

        private void TickBubbleFloat(float dt)
        {
            if (_rider == null || _riderMotor == null)
            {
                PopBubble(applyPopHop: false);
                return;
            }

            _floatElapsed += dt;

            // Mario-Odyssey pop-hop: tap Jump mid-float after initial lift for an extra buoyant hop.
            if (_floatElapsed > 0.18f && _riderInput != null && _riderInput.JumpPressedThisFrame)
            {
                PopBubble(applyPopHop: true);
                return;
            }

            if (_floatElapsed >= _floatTargetDuration || (_floatElapsed > 0.25f && _riderMotor.IsGrounded))
            {
                PopBubble(applyPopHop: false);
                return;
            }

            var fade = 1f - Mathf.Clamp01((_floatElapsed - (_floatTargetDuration - 0.22f)) / 0.22f);
            UpdateBubbleVisual(Mathf.Max(0.25f, fade));
        }

        private void PopBubble(bool applyPopHop)
        {
            if (!_floating)
            {
                return;
            }

            _floating = false;
            if (_bubbleHalo != null) _bubbleHalo.enabled = false;

            if (_rider != null)
            {
                TempSfxPlayer.PlayBubble();
                CraftVfxDirector.PlayBubblePop(_rider.position + Vector3.up * 0.6f);
            }

            if (applyPopHop && _riderMotor != null)
            {
                _riderMotor.ApplyCraftedLaunch(_glideForward * (glideForwardSpeed * 0.65f) + Vector3.up * popHopSpeed, 0.35f);
            }
        }

        private void UpdateBubbleVisual(float alpha)
        {
            EnsureBubbleHalo();
            if (_bubbleHalo == null || _rider == null)
            {
                return;
            }

            var cam = UnityEngine.Camera.main;
            var center = _rider.position + Vector3.up * (0.72f + Mathf.Sin(Time.time * 5.2f) * 0.08f);
            _bubbleHalo.transform.SetPositionAndRotation(
                center,
                cam != null
                    ? Quaternion.LookRotation(-cam.transform.forward, cam.transform.up)
                    : Quaternion.identity);

            var shimmer = 0.5f + 0.5f * Mathf.Sin(Time.time * 7.5f);
            var radius = Mathf.Lerp(0.82f, 0.96f, shimmer);
            var color = Color.Lerp(
                new Color(0.45f, 0.94f, 1.0f, 0.92f * alpha),
                new Color(1.0f, 0.58f, 0.88f, 0.95f * alpha),
                shimmer);
            _bubbleHalo.startColor = color;
            _bubbleHalo.endColor = color;
            if (_bubbleMaterial != null)
            {
                if (_bubbleMaterial.HasProperty("_BaseColor")) _bubbleMaterial.SetColor("_BaseColor", color);
                if (_bubbleMaterial.HasProperty("_Color")) _bubbleMaterial.SetColor("_Color", color);
            }

            for (var i = 0; i <= BubbleSegments; i++)
            {
                var angle = (i / (float)BubbleSegments) * Mathf.PI * 2f;
                _bubblePoints[i] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
            }

            _bubbleHalo.SetPositions(_bubblePoints);
            _bubbleHalo.enabled = true;
        }

        private void EnsureBubbleHalo()
        {
            if (_bubbleHalo != null) return;
            var go = new GameObject("VFX_PaintBubbleShell");
            go.transform.SetParent(transform, true);
            _bubbleHalo = go.AddComponent<LineRenderer>();
            _bubbleHalo.useWorldSpace = false;
            _bubbleHalo.loop = true;
            _bubbleHalo.positionCount = BubbleSegments + 1;
            _bubbleHalo.startWidth = 0.085f;
            _bubbleHalo.endWidth = 0.085f;
            _bubbleHalo.numCapVertices = 3;
            _bubbleHalo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _bubbleHalo.receiveShadows = false;
            _bubbleHalo.enabled = false;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _bubbleMaterial = new Material(shader) { name = "Mat_PaintBubbleShell_Runtime" };
                if (_bubbleMaterial.HasProperty("_Surface")) _bubbleMaterial.SetFloat("_Surface", 1f);
                if (_bubbleMaterial.HasProperty("_ZWrite")) _bubbleMaterial.SetFloat("_ZWrite", 0f);
                _bubbleMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _bubbleMaterial.renderQueue = 3005;
                _bubbleHalo.sharedMaterial = _bubbleMaterial;
            }
        }
    }

    /// <summary>
    /// World 5 invention: Wind-Up Bridge Bug.
    /// Deploys a walkable clockwork brass-and-wood craft bridge, triggers SFX_Clockwork +
    /// PlayClockworkGear VFX, renders a spinning brass speed-ring trail, and boosts Splat across the span.
    /// </summary>
    public sealed class WindUpBridgeBug : MonoBehaviour
    {
        [SerializeField] private GameObject bridgeRoot;
        [SerializeField] private float deploySeconds = 0.75f;
        [SerializeField] private string inventionId = "windup_bridge_bug";
        [SerializeField, Min(1f)] private float dashBoostMultiplier = 1.65f;
        [SerializeField, Min(0.3f)] private float dashBoostDuration = 1.85f;
        [SerializeField, Min(4f)] private float dashForwardSpeed = 14.2f;
        [SerializeField, Min(1f)] private float dashUpwardPop = 4.2f;

        private const int GearSegments = 24;

        private bool _deployed;
        private Transform _runner;
        private float _trailUntil;
        private LineRenderer _gearTrail;
        private Material _gearMaterial;
        private readonly Vector3[] _gearPoints = new Vector3[GearSegments + 1];

        public string InventionId => inventionId;
        public bool IsDeployed => _deployed;
        public int DashCountForDiagnostics { get; private set; }
        public bool HasVisibleGearTrailForDiagnostics => _gearTrail != null && _gearTrail.enabled;

        public void Deploy()
        {
            if (_deployed)
            {
                return;
            }

            _deployed = true;
            if (bridgeRoot != null)
            {
                bridgeRoot.SetActive(true);
                StartCoroutine(Grow());
            }
        }

        /// <summary>Deploys the Wind-Up Bridge Bug and launches Splat with a brass clockwork gear dash.</summary>
        public void LaunchBridgeDash(SplatMotor motor, Vector3 spanOrigin, Vector3 forward, float boostMult = -1f, float boostSeconds = -1f)
        {
            if (motor == null)
            {
                return;
            }

            var dir = forward.sqrMagnitude > 0.01f
                ? new Vector3(forward.x, 0f, forward.z).normalized
                : motor.transform.forward;

            EnsureDeployedBridge(spanOrigin, dir);
            Deploy();

            _runner = motor.transform;
            _trailUntil = Time.time + (boostSeconds > 0f ? boostSeconds : dashBoostDuration);
            DashCountForDiagnostics++;

            TempSfxPlayer.PlayClockwork();
            CraftVfxDirector.PlayClockworkGear(motor.transform.position + Vector3.up * 0.45f);
            GameEvents.RaiseInventionUsed(inventionId);

            var rig = FindAnyObjectByType<PlatformingCameraRig>();
            if (rig != null)
            {
                rig.Punch(0.10f);
            }

            var mult = boostMult > 1f ? boostMult : dashBoostMultiplier;
            var dur = boostSeconds > 0.2f ? boostSeconds : dashBoostDuration;
            motor.ApplyTemporaryMoveBoost(mult, dur);
            motor.ApplyCraftedLaunch(dir * dashForwardSpeed + Vector3.up * dashUpwardPop, planarCarrySeconds: 0.42f);

            EnsureGearTrail();
            UpdateGearTrailVisual(1f);
        }

        private void OnDisable()
        {
            if (_gearTrail != null) _gearTrail.enabled = false;
        }

        private void OnDestroy()
        {
            if (_gearMaterial != null) Destroy(_gearMaterial);
        }

        private void Update()
        {
            if (_gearTrail == null || !_gearTrail.enabled)
            {
                return;
            }

            if (_runner == null || Time.time >= _trailUntil)
            {
                _gearTrail.enabled = false;
                return;
            }

            var remaining = Mathf.Clamp01((_trailUntil - Time.time) / Mathf.Max(0.25f, dashBoostDuration));
            UpdateGearTrailVisual(remaining);
        }

        private void EnsureDeployedBridge(Vector3 spanOrigin, Vector3 forward)
        {
            if (bridgeRoot != null)
            {
                return;
            }

            var deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name = "ART_WindUpDeployedBridge";
            deck.transform.SetPositionAndRotation(
                spanOrigin + forward * 3.8f + Vector3.up * 0.08f,
                Quaternion.LookRotation(forward, Vector3.up));
            deck.transform.localScale = new Vector3(2.8f, 0.16f, 7.2f);
            var mr = deck.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader != null)
                {
                    var mat = new Material(shader) { name = "Mat_WindUpBridgeDeck_Runtime" };
                    var brass = new Color(0.88f, 0.66f, 0.26f, 1f);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", brass);
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", brass);
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.55f);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.62f);
                    mr.sharedMaterial = mat;
                }
            }

            bridgeRoot = deck;
            bridgeRoot.SetActive(false);
        }

        private void UpdateGearTrailVisual(float alpha)
        {
            EnsureGearTrail();
            if (_gearTrail == null || _runner == null)
            {
                return;
            }

            _gearTrail.transform.SetPositionAndRotation(
                _runner.position + Vector3.up * 0.32f,
                Quaternion.Euler(0f, Time.time * 240f, 0f));

            var color = Color.Lerp(
                new Color(1.0f, 0.72f, 0.22f, 0.92f * alpha),
                new Color(1.0f, 0.92f, 0.52f, 0.96f * alpha),
                0.5f + 0.5f * Mathf.Sin(Time.time * 12f));
            _gearTrail.startColor = color;
            _gearTrail.endColor = color;
            if (_gearMaterial != null)
            {
                if (_gearMaterial.HasProperty("_BaseColor")) _gearMaterial.SetColor("_BaseColor", color);
                if (_gearMaterial.HasProperty("_Color")) _gearMaterial.SetColor("_Color", color);
            }

            for (var i = 0; i <= GearSegments; i++)
            {
                var angle = (i / (float)GearSegments) * Mathf.PI * 2f;
                // Cogwheel tooth modulation around the ring.
                var r = (i % 2 == 0) ? 0.95f : 0.76f;
                _gearPoints[i] = new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
            }

            _gearTrail.SetPositions(_gearPoints);
            _gearTrail.enabled = true;
        }

        private void EnsureGearTrail()
        {
            if (_gearTrail != null) return;
            var go = new GameObject("VFX_ClockworkTrail");
            go.transform.SetParent(transform, true);
            _gearTrail = go.AddComponent<LineRenderer>();
            _gearTrail.useWorldSpace = false;
            _gearTrail.loop = true;
            _gearTrail.positionCount = GearSegments + 1;
            _gearTrail.startWidth = 0.08f;
            _gearTrail.endWidth = 0.08f;
            _gearTrail.numCapVertices = 3;
            _gearTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _gearTrail.receiveShadows = false;
            _gearTrail.enabled = false;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _gearMaterial = new Material(shader) { name = "Mat_ClockworkTrail_Runtime" };
                if (_gearMaterial.HasProperty("_Surface")) _gearMaterial.SetFloat("_Surface", 1f);
                if (_gearMaterial.HasProperty("_ZWrite")) _gearMaterial.SetFloat("_ZWrite", 0f);
                _gearMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _gearMaterial.renderQueue = 3005;
                _gearTrail.sharedMaterial = _gearMaterial;
            }
        }

        private System.Collections.IEnumerator Grow()
        {
            if (bridgeRoot == null)
            {
                yield break;
            }

            var t = 0f;
            var scale = bridgeRoot.transform.localScale;
            bridgeRoot.transform.localScale = new Vector3(scale.x, scale.y, 0.05f);
            while (t < deploySeconds)
            {
                t += Time.deltaTime;
                var u = Mathf.SmoothStep(0f, 1f, t / deploySeconds);
                bridgeRoot.transform.localScale = new Vector3(scale.x, scale.y, Mathf.Lerp(0.05f, scale.z, u));
                yield return null;
            }

            bridgeRoot.transform.localScale = scale;
        }
    }
}
