using SpaceAndCrafts.Player;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace SpaceAndCrafts.Cameras
{
    /// <summary>
    /// Pulls the camera in when obstructed. Keeps platforming readable.
    /// </summary>
    public sealed class CameraCollision : MonoBehaviour
    {
        private const int HitBufferCapacity = 128;
        private const int CameraOccluderLayer = 31;
        private const float WideOrbitRecoveryLift = 1.6f;
        private const float CompactOrbitRecoveryLift = 2.4f;
        private static readonly ProfilerMarker OcclusionFadeMarker = new ProfilerMarker("SpaceAndCrafts.Camera.OcclusionFade");
        private static readonly ProfilerMarker CollisionCastMarker = new ProfilerMarker("SpaceAndCrafts.Camera.CollisionCast");

        [SerializeField] private CameraSettings settings;
        [SerializeField] private Transform followTarget;
        [SerializeField] private Transform cameraTransform;

        private readonly RaycastHit[] _hitBuffer = new RaycastHit[HitBufferCapacity];
        private readonly Collider[] _overlapBuffer = new Collider[HitBufferCapacity];
        private readonly Renderer[] _hiddenRenderers = new Renderer[HitBufferCapacity];
        private readonly bool[] _hiddenRendererStates = new bool[HitBufferCapacity];
        private readonly List<Renderer> _rendererBuffer = new List<Renderer>(16);
        private readonly Dictionary<CameraOcclusionFadeTarget, float> _targetLastSeen = new();
        private readonly List<CameraOcclusionFadeTarget> _expiredTargets = new();
        private const float OcclusionReleaseDelay = 0.18f;
        private CharacterController _followController;
        private bool _followControllerSearched;
        private SpaceAndCrafts.AI.ScrapStormSentinel _occlusionBoss;
        private CameraOcclusionFadeTarget _bossFadeTarget;
        private float _nextOcclusionBossSearch;
        private int _hiddenRendererCount;
        private int _peakHitCount;
        private int _bufferSaturationCount;
        private Collider _lastFadeProxyCollider;
        private Collider _lastResolveBlockingCollider;
        private Vector3 _lastResolveBlockingPoint;
        private float _lastResolveBlockingDistance = -1f;
        private float _lastResolveDesiredDistance;
        private float _lastResolveResolvedDistance;
        private Collider _lastFinalBlockingCollider;
        private Vector3 _lastFinalBlockingPoint;
        private float _lastFinalBlockingDistance = -1f;
        private float _lastFinalDesiredDistance;
        private float _lastFinalResolvedDistance;
        private Vector3 _lastFinalDesiredPosition;
        private Vector3 _lastFinalResolvedPosition;
        private bool _lastAlternateOrbitAttempted;
        private bool _lastAlternateOrbitUsed;
        private int _lastAlternateOrbitCandidateIndex = -1;
        private int _cachedAlternateOrbitCandidateIndex = -1;
        private float _lastAlternateSelectionTime = float.NegativeInfinity;
        private string _lastAlternateOrbitRecoveryReason;
        private Collider _lastAlternateOrbitBlocker;
        private Vector3 _lastAlternateOrbitPosition;
        private float _lastAlternateOrbitArmDistance;

        public int HiddenOccluderCountForDiagnostics => _hiddenRendererCount;
        public int CollisionMaskForDiagnostics => settings == null || settings.CollisionMask.value == 0
            ? ~0 : settings.CollisionMask.value;
        public Collider LastFadeProxyColliderForDiagnostics => _lastFadeProxyCollider;
        public string LastFadeProxyColliderNameForDiagnostics =>
            _lastFadeProxyCollider != null ? _lastFadeProxyCollider.name : string.Empty;
        public int HitBufferCapacityForDiagnostics => _hitBuffer.Length;
        public int PeakHitCountForDiagnostics => _peakHitCount;
        public int BufferSaturationCountForDiagnostics => _bufferSaturationCount;
        public Collider LastResolveBlockingColliderForDiagnostics => _lastResolveBlockingCollider;
        public string LastResolveBlockingColliderNameForDiagnostics =>
            _lastResolveBlockingCollider != null ? _lastResolveBlockingCollider.name : string.Empty;
        public Vector3 LastResolveBlockingPointForDiagnostics => _lastResolveBlockingPoint;
        public Vector3 ResolveArmOriginForDiagnostics
        {
            get
            {
                var pivot = cameraTransform != null && cameraTransform.parent != null
                    ? cameraTransform.parent
                    : cameraTransform;
                return settings == null || pivot == null
                    ? Vector3.zero
                    : pivot.position + pivot.rotation * (Vector3.up * settings.Height
                        + Vector3.right * settings.HorizontalOffset);
            }
        }
        public float LastResolveBlockingDistanceForDiagnostics => _lastResolveBlockingDistance;
        public float LastResolveDesiredDistanceForDiagnostics => _lastResolveDesiredDistance;
        public float LastResolveResolvedDistanceForDiagnostics => _lastResolveResolvedDistance;
        public Collider LastFinalBlockingColliderForDiagnostics => _lastFinalBlockingCollider;
        public string LastFinalBlockingColliderNameForDiagnostics =>
            _lastFinalBlockingCollider != null ? _lastFinalBlockingCollider.name : string.Empty;
        public Vector3 LastFinalBlockingPointForDiagnostics => _lastFinalBlockingPoint;
        public float LastFinalBlockingDistanceForDiagnostics => _lastFinalBlockingDistance;
        public float LastFinalDesiredDistanceForDiagnostics => _lastFinalDesiredDistance;
        public float LastFinalResolvedDistanceForDiagnostics => _lastFinalResolvedDistance;
        public Vector3 LastFinalDesiredPositionForDiagnostics => _lastFinalDesiredPosition;
        public Vector3 LastFinalResolvedPositionForDiagnostics => _lastFinalResolvedPosition;
        public bool LastAlternateOrbitAttemptedForDiagnostics => _lastAlternateOrbitAttempted;
        public bool LastAlternateOrbitUsedForDiagnostics => _lastAlternateOrbitUsed;
        public int LastAlternateOrbitCandidateIndexForDiagnostics => _lastAlternateOrbitCandidateIndex;
        public string LastAlternateOrbitRecoveryReasonForDiagnostics => _lastAlternateOrbitRecoveryReason ?? string.Empty;
        public string LastAlternateOrbitBlockerNameForDiagnostics =>
            _lastAlternateOrbitBlocker != null ? _lastAlternateOrbitBlocker.name : string.Empty;
        public Vector3 LastAlternateOrbitPositionForDiagnostics => _lastAlternateOrbitPosition;
        public float LastAlternateOrbitArmDistanceForDiagnostics => _lastAlternateOrbitArmDistance;

        private void Awake()
        {
            // Decorative occluder meshes shape camera framing without blocking Splat.
            var playerLayer = followTarget != null ? followTarget.gameObject.layer : 6;
            Physics.IgnoreLayerCollision(playerLayer, CameraOccluderLayer, true);
        }

        private void OnDisable()
        {
            RestoreCameraOccluders();
            ClearTargetOcclusionFlags();
            _targetLastSeen.Clear();
            _expiredTargets.Clear();
        }

        public void UpdateOcclusionFade()
        {
            using var marker = OcclusionFadeMarker.Auto();
            ClearTargetOcclusionFlags();
            RestoreCameraOccluders();
            _lastFadeProxyCollider = null;
            if (settings == null || followTarget == null || cameraTransform == null) return;
            var cameraOccluderMask = 1 << CameraOccluderLayer;
            var solidOccluderMask = settings.CollisionMask.value == 0
                ? ~cameraOccluderMask
                : settings.CollisionMask.value & ~cameraOccluderMask;

            // Raycasts do not report a collider that already contains their origin. A
            // close tree can surround the camera, so overlap its lens position first.
            var overlapRadius = Mathf.Max(0.05f, settings.CollisionRadius * 0.4f);
            var overlapCount = Physics.OverlapSphereNonAlloc(cameraTransform.position, overlapRadius,
                _overlapBuffer, cameraOccluderMask, QueryTriggerInteraction.Collide);
            for (var i = 0; i < overlapCount && _hiddenRendererCount < _hiddenRenderers.Length; i++)
            {
                FadeOccluder(_overlapBuffer[i]);
            }

            // Overlap queries are needed for the special case where the lens is
            // already inside a marked solid visual's body collider; a ray starting
            // inside a collider cannot report it as a hit.
            if (solidOccluderMask != 0 && _hiddenRendererCount < _hiddenRenderers.Length)
            {
                var solidOverlapCount = Physics.OverlapSphereNonAlloc(cameraTransform.position,
                    overlapRadius, _overlapBuffer, solidOccluderMask, QueryTriggerInteraction.Ignore);
                for (var i = 0; i < solidOverlapCount && _hiddenRendererCount < _hiddenRenderers.Length; i++)
                {
                    var fadeTarget = _overlapBuffer[i] != null
                        ? _overlapBuffer[i].GetComponentInParent<CameraOcclusionFadeTarget>()
                        : null;
                    if (fadeTarget != null)
                    {
                        FadeTarget(fadeTarget);
                    }
                }
            }

            for (var verticalSample = 0; verticalSample < 3; verticalSample++)
            {
                var targetHeight = 0.3f + verticalSample * 0.5f;
                for (var horizontalSample = -1; horizontalSample <= 1; horizontalSample++)
                {
                    var target = followTarget.position + Vector3.up * targetHeight
                        + followTarget.right * (horizontalSample * 0.3f);
                    var sight = target - cameraTransform.position;
                    if (sight.sqrMagnitude < 0.001f) continue;
                    var hitCount = Physics.RaycastNonAlloc(cameraTransform.position, sight.normalized,
                        _hitBuffer, sight.magnitude, cameraOccluderMask, QueryTriggerInteraction.Collide);
                    for (var i = 0; i < hitCount && _hiddenRendererCount < _hiddenRenderers.Length; i++)
                    {
                        FadeOccluder(_hitBuffer[i].collider);
                    }

                }
            }

            // Dedicated layer-31 proxies keep their existing fast path above.
            // Some authored encounters also have a necessary solid body collider
            // (for example Rattle), which remains in the regular collision mask.
            // Sample the torso and shoulders for explicitly marked targets.
            // This catches a solid prop covering one side of Splat while
            // keeping broad gameplay-layer casts below the proxy sample count.
            if (solidOccluderMask != 0 && _hiddenRendererCount < _hiddenRenderers.Length)
            {
                for (var sample = -1; sample <= 1 && _hiddenRendererCount < _hiddenRenderers.Length; sample++)
                {
                    var bodyTarget = followTarget.position + Vector3.up * 1.05f
                        + followTarget.right * (sample * .3f);
                    var sight = bodyTarget - cameraTransform.position;
                    if (sight.sqrMagnitude <= 0.001f) continue;
                    var solidHitCount = Physics.RaycastNonAlloc(cameraTransform.position,
                        sight.normalized, _hitBuffer, sight.magnitude, solidOccluderMask,
                        QueryTriggerInteraction.Ignore);
                    for (var i = 0; i < solidHitCount && _hiddenRendererCount < _hiddenRenderers.Length; i++)
                    {
                        var fadeTarget = _hitBuffer[i].collider != null
                            ? _hitBuffer[i].collider.GetComponentInParent<CameraOcclusionFadeTarget>()
                            : null;
                        if (fadeTarget != null)
                        {
                            FadeTarget(fadeTarget);
                        }
                    }
                }
            }

            // Rattle's commissioned chassis can overhang its collision body.
            // Fade the marked visual when that overhang hides Splat, too.
            if (_occlusionBoss == null && Time.unscaledTime >= _nextOcclusionBossSearch)
            {
                _nextOcclusionBossSearch = Time.unscaledTime + 1f;
                _occlusionBoss = FindAnyObjectByType<SpaceAndCrafts.AI.ScrapStormSentinel>();
                _bossFadeTarget = _occlusionBoss != null
                    ? _occlusionBoss.GetComponent<CameraOcclusionFadeTarget>() : null;
            }
            if (_occlusionBoss != null && _occlusionBoss.IsEncounterActive
                && _bossFadeTarget != null && _hiddenRendererCount < _hiddenRenderers.Length)
            {
                var center = followTarget.position + Vector3.up * .85f;
                if (_bossFadeTarget.IntersectsSight(cameraTransform.position, center)
                    || _bossFadeTarget.IntersectsSight(cameraTransform.position, center + followTarget.right * .3f)
                    || _bossFadeTarget.IntersectsSight(cameraTransform.position, center - followTarget.right * .3f))
                    FadeTarget(_bossFadeTarget);
            }

            // Keep marked visuals hidden briefly across grazing ray misses. Each
            // target releases independently when its sightline has stayed clear.
            _expiredTargets.Clear();
            foreach (var entry in _targetLastSeen)
            {
                if (entry.Key == null || !entry.Key.isActiveAndEnabled ||
                    Time.unscaledTime - entry.Value > OcclusionReleaseDelay)
                {
                    _expiredTargets.Add(entry.Key);
                    continue;
                }
                HideTargetRenderers(entry.Key);
            }
            foreach (var target in _expiredTargets) _targetLastSeen.Remove(target);
        }

        private void FadeTarget(CameraOcclusionFadeTarget fadeTarget)
        {
            if (fadeTarget == null) return;
            _targetLastSeen[fadeTarget] = Time.unscaledTime;
            HideTargetRenderers(fadeTarget);
        }

        private void HideTargetRenderers(CameraOcclusionFadeTarget fadeTarget)
        {
            if (fadeTarget == null || _hiddenRendererCount >= _hiddenRenderers.Length)
            {
                return;
            }

            _rendererBuffer.Clear();
            fadeTarget.AddRenderersTo(_rendererBuffer);
            fadeTarget.IsVisuallyOccluded = _rendererBuffer.Count > 0;
            for (var i = 0; i < _rendererBuffer.Count && _hiddenRendererCount < _hiddenRenderers.Length; i++)
            {
                var renderer = _rendererBuffer[i];
                if (renderer == null || IsAlreadyHidden(renderer)) continue;
                _hiddenRenderers[_hiddenRendererCount] = renderer;
                _hiddenRendererStates[_hiddenRendererCount] = renderer.forceRenderingOff;
                _hiddenRendererCount++;
                renderer.forceRenderingOff = true;
            }
        }

        private void ClearTargetOcclusionFlags()
        {
            foreach (var entry in _targetLastSeen)
                if (entry.Key != null) entry.Key.IsVisuallyOccluded = false;
        }

        private void FadeOccluder(Collider collider)
        {
            if (collider == null || collider.gameObject.layer != CameraOccluderLayer) return;
            _lastFadeProxyCollider = collider;
            _rendererBuffer.Clear();
            collider.GetComponentsInChildren(true, _rendererBuffer);
            if (_rendererBuffer.Count == 0)
            {
                // A dedicated child proxy leaves a traversable root collider on its
                // gameplay layer; in that case fade renderers on the prop root.
                if (collider.transform.parent != null)
                {
                    collider.transform.parent.GetComponentsInChildren(true, _rendererBuffer);
                }
            }

            if (_rendererBuffer.Count == 0)
            {
                var parentRenderer = collider.GetComponentInParent<Renderer>();
                if (parentRenderer != null) _rendererBuffer.Add(parentRenderer);
            }

            for (var i = 0; i < _rendererBuffer.Count && _hiddenRendererCount < _hiddenRenderers.Length; i++)
            {
                var renderer = _rendererBuffer[i];
                // Keep authored enemy threat rings visible when the layered body is
                // hidden, so a close lunge never loses its world-space attack cue.
                if (renderer != null && renderer.name == "ART_EnemyWarnHalo") continue;
                if (renderer == null || IsAlreadyHidden(renderer)) continue;
                _hiddenRenderers[_hiddenRendererCount] = renderer;
                _hiddenRendererStates[_hiddenRendererCount] = renderer.forceRenderingOff;
                _hiddenRendererCount++;
                renderer.forceRenderingOff = true;
            }
        }

        private bool IsAlreadyHidden(Renderer renderer)
        {
            for (var i = 0; i < _hiddenRendererCount; i++)
            {
                if (_hiddenRenderers[i] == renderer) return true;
            }

            return false;
        }

        private void RestoreCameraOccluders()
        {
            for (var i = 0; i < _hiddenRendererCount; i++)
            {
                if (_hiddenRenderers[i] != null)
                {
                    _hiddenRenderers[i].forceRenderingOff = _hiddenRendererStates[i];
                    _hiddenRenderers[i] = null;
                }
            }

            _hiddenRendererCount = 0;
        }

        public float ResolveDistance(float desiredDistance, float horizontalOffset = 0f)
        {
            using var marker = CollisionCastMarker.Auto();
            _lastResolveBlockingCollider = null;
            _lastResolveBlockingPoint = Vector3.zero;
            _lastResolveBlockingDistance = -1f;
            _lastResolveDesiredDistance = desiredDistance;
            _lastResolveResolvedDistance = desiredDistance;
            if (settings == null || followTarget == null || cameraTransform == null)
            {
                return desiredDistance;
            }

            // Cast along the camera's actual orbit arm. Height is in pivot-local space,
            // so rotate it with the orbit rather than applying it as a world-up offset.
            var pivot = cameraTransform.parent != null ? cameraTransform.parent : cameraTransform;
            var origin = pivot.position + pivot.rotation *
                (Vector3.up * settings.Height + Vector3.right * horizontalOffset);
            var direction = -pivot.forward;
            if (direction.sqrMagnitude < 0.0001f)
            {
                direction = -followTarget.forward;
            }

            var mask = settings.CollisionMask.value == 0 ? ~0 : settings.CollisionMask.value;
            var maxDistance = desiredDistance;
            var hitCount = Physics.SphereCastNonAlloc(
                origin,
                settings.CollisionRadius,
                direction,
                _hitBuffer,
                desiredDistance + settings.CollisionRadius,
                mask,
                QueryTriggerInteraction.Ignore);
            _peakHitCount = Mathf.Max(_peakHitCount, hitCount);
            if (hitCount <= 0)
            {
                return maxDistance;
            }

            // NonAlloc hit order is unspecified. If the buffer saturates, redo this rare
            // dense-collision cast with a complete result set so the nearest obstacle wins.
            if (hitCount == _hitBuffer.Length)
            {
                _bufferSaturationCount++;
                var allHits = Physics.SphereCastAll(
                    origin,
                    settings.CollisionRadius,
                    direction,
                    desiredDistance + settings.CollisionRadius,
                    mask,
                    QueryTriggerInteraction.Ignore);
                var distance = FindNearestValidHit(allHits, allHits.Length, maxDistance,
                    settings.CollisionBuffer, settings.MinimumCollisionDistance, out var nearestHit);
                RecordResolveHit(nearestHit, distance);
                return distance;
            }

            var resolvedDistance = FindNearestValidHit(_hitBuffer, hitCount, maxDistance,
                settings.CollisionBuffer, settings.MinimumCollisionDistance, out var nearest);
            RecordResolveHit(nearest, resolvedDistance);
            return resolvedDistance;
        }

        private void RecordResolveHit(RaycastHit hit, float resolvedDistance)
        {
            _lastResolveBlockingCollider = hit.collider;
            _lastResolveBlockingPoint = hit.collider != null ? hit.point : Vector3.zero;
            _lastResolveBlockingDistance = hit.collider != null ? hit.distance : -1f;
            _lastResolveResolvedDistance = resolvedDistance;
        }

        /// <summary>
        /// Ensures the resolved camera world position stays gently above rolling terrain
        /// so low pitches on hills never clip into meadows or ridges.
        /// </summary>
        public float ResolveGroundClearanceLift(Vector3 desiredCameraWorldPos)
        {
            if (settings == null || followTarget == null)
            {
                return 0f;
            }

            var clearance = Mathf.Max(0.2f, settings.GroundClearance);
            var mask = settings.CollisionMask.value == 0 ? ~0 : settings.CollisionMask.value;
            mask &= ~(1 << CameraOccluderLayer);

            // Cast down from well above the desired camera point to find terrain directly under the lens.
            const float probeHeight = 4.5f;
            var probeOrigin = desiredCameraWorldPos + Vector3.up * probeHeight;
            var hitCount = Physics.RaycastNonAlloc(
                probeOrigin,
                Vector3.down,
                _hitBuffer,
                probeHeight + clearance + 1.5f,
                mask,
                QueryTriggerInteraction.Ignore);

            var highestGroundY = float.NegativeInfinity;
            for (var i = 0; i < hitCount; i++)
            {
                var hit = _hitBuffer[i];
                if (hit.collider == null || hit.normal.y < 0.45f)
                {
                    continue;
                }

                if (IsIgnoredCameraCollider(hit.collider))
                {
                    continue;
                }

                // Only guard against surfaces near or slightly above the camera lens (ignore high ceilings).
                if (hit.point.y <= desiredCameraWorldPos.y + 1.6f && hit.point.y > highestGroundY)
                {
                    highestGroundY = hit.point.y;
                }
            }

            if (float.IsNegativeInfinity(highestGroundY))
            {
                return 0f;
            }

            var minAllowedY = highestGroundY + clearance;
            return Mathf.Max(0f, minAllowedY - desiredCameraWorldPos.y);
        }

        /// <summary>
        /// Applies a final collision check after ground-clearance lift and camera
        /// shake have changed the lens position from the nominal orbit arm.
        /// </summary>
        public Vector3 ResolveFinalCameraPosition(Vector3 cameraArmOrigin, Vector3 desiredPosition)
        {
            _lastFinalBlockingCollider = null;
            _lastFinalBlockingPoint = Vector3.zero;
            _lastFinalBlockingDistance = -1f;
            _lastFinalDesiredPosition = desiredPosition;
            _lastFinalResolvedPosition = desiredPosition;
            _lastFinalDesiredDistance = Vector3.Distance(cameraArmOrigin, desiredPosition);
            _lastFinalResolvedDistance = _lastFinalDesiredDistance;
            if (settings == null)
            {
                return desiredPosition;
            }

            var offset = desiredPosition - cameraArmOrigin;
            var desiredDistance = offset.magnitude;
            if (desiredDistance <= 0.001f)
            {
                return desiredPosition;
            }

            var direction = offset / desiredDistance;
            var mask = settings.CollisionMask.value == 0 ? ~0 : settings.CollisionMask.value;
            var hitCount = Physics.SphereCastNonAlloc(cameraArmOrigin, settings.CollisionRadius,
                direction, _hitBuffer, desiredDistance, mask, QueryTriggerInteraction.Ignore);
            var nearest = float.MaxValue;
            var nearestHit = default(RaycastHit);
            for (var i = 0; i < hitCount; i++)
            {
                var collider = _hitBuffer[i].collider;
                if (collider == null || IsIgnoredCameraCollider(collider)
                    || IsFadeableCameraCollider(collider))
                {
                    continue;
                }

                if (_hitBuffer[i].distance < nearest)
                {
                    nearest = _hitBuffer[i].distance;
                    nearestHit = _hitBuffer[i];
                }
            }

            if (nearest == float.MaxValue)
            {
                return desiredPosition;
            }

            _lastFinalBlockingCollider = nearestHit.collider;
            _lastFinalBlockingPoint = nearestHit.point;
            _lastFinalBlockingDistance = nearestHit.distance;
            var safeDistance = Mathf.Max(0f, nearest - settings.CollisionBuffer);
            var resolvedPosition = cameraArmOrigin + direction * Mathf.Min(desiredDistance, safeDistance);
            _lastFinalResolvedPosition = resolvedPosition;
            _lastFinalResolvedDistance = Vector3.Distance(cameraArmOrigin, resolvedPosition);
            return resolvedPosition;
        }

        /// <summary>
        /// Finds a nearby, collision-validated orbit when the normal camera arm is
        /// compressed or its lens is inside an opaque blocker. The preferred orbit
        /// and its sightline are checked first; alternate yaw and height offsets are
        /// only considered when that view is no longer safe/readable.
        /// </summary>
        public bool TryResolveAlternateOrbitPosition(
            Vector3 cameraArmOrigin,
            Vector3 currentCameraPosition,
            Vector3 preferredCameraPosition,
            Vector3 focusPosition,
            float minimumArmDistance,
            out Vector3 resolvedPosition)
        {
            using var marker = CollisionCastMarker.Auto();
            _lastAlternateOrbitAttempted = false;
            _lastAlternateOrbitUsed = false;
            _lastAlternateOrbitCandidateIndex = -1;
            _lastAlternateOrbitRecoveryReason = string.Empty;
            _lastAlternateOrbitBlocker = null;
            _lastAlternateOrbitPosition = currentCameraPosition;
            _lastAlternateOrbitArmDistance = Vector3.Distance(cameraArmOrigin, currentCameraPosition);
            resolvedPosition = currentCameraPosition;

            if (settings == null)
            {
                return false;
            }

            var mask = settings.CollisionMask.value == 0 ? ~0 : settings.CollisionMask.value;
            var minimumDistance = Mathf.Max(settings.CollisionRadius * 2f + settings.CollisionBuffer,
                minimumArmDistance);
            var armDistance = Vector3.Distance(cameraArmOrigin, currentCameraPosition);
            var viewBlocked = !HasReadableSightline(currentCameraPosition, focusPosition, mask,
                out var sightlineBlocker);
            var armCompressed = armDistance < minimumDistance;
            // Check the actual lens position even when the arm looks full and the
            // sightline ray is clear. A ray that starts inside terrain can miss the
            // containing collider, leaving a full-length camera embedded in cliffs.
            var lensBlocked = !IsCameraPointClear(currentCameraPosition, mask, out var lensBlocker);

            // Preserve the authored camera exactly while its normal arm and view are clear.
            if (armDistance >= minimumDistance && !lensBlocked && !viewBlocked)
            {
                // Keep the last side briefly across gaps in foliage. The next
                // obstruction revalidates the candidate against the current
                // geometry, preventing rapid left/right changes at tree edges.
                if (Time.time - _lastAlternateSelectionTime > 0.5f)
                    _cachedAlternateOrbitCandidateIndex = -1;
                return false;
            }

            _lastAlternateOrbitAttempted = true;
            _lastAlternateOrbitRecoveryReason = armDistance < minimumDistance
                ? "arm-compressed"
                : lensBlocked ? "lens-overlap" : "opaque-sightline";
            _lastAlternateOrbitBlocker = lensBlocker != null ? lensBlocker : sightlineBlocker;

            var preferredOffset = preferredCameraPosition - cameraArmOrigin;
            var preferredDistance = preferredOffset.magnitude;
            if (preferredDistance < 0.001f)
            {
                return false;
            }

            var preferredDirection = preferredOffset / preferredDistance;
            // First try small changes around the full authored arm. If the space is
            // tight, retry a compact arm, but never put the lens inside a blocker.
            var wideRadius = Mathf.Max(preferredDistance, minimumDistance);
            var compactRadius = minimumDistance;

            // Revalidate the previous safe choice first. While an obstruction persists,
            // this keeps the fallback stable and avoids a full candidate scan each frame.
            if (_cachedAlternateOrbitCandidateIndex >= 0)
            {
                var cachedCandidate = BuildAlternateOrbitCandidate(cameraArmOrigin,
                    preferredDirection, wideRadius, compactRadius,
                    _cachedAlternateOrbitCandidateIndex);
                if (IsAlternateCandidateSafe(cameraArmOrigin, cachedCandidate, focusPosition,
                        mask, out var cachedBlocker))
                {
                    return SelectAlternateOrbit(_cachedAlternateOrbitCandidateIndex,
                        cachedCandidate, cameraArmOrigin, out resolvedPosition);
                }

                if (cachedBlocker != null)
                {
                    _lastAlternateOrbitBlocker = cachedBlocker;
                }
                _cachedAlternateOrbitCandidateIndex = -1;
            }

            var candidateIndex = 0;
            for (var radiusPass = 0; radiusPass < 2; radiusPass++)
            {
                if (radiusPass == 1 && compactRadius >= wideRadius - 0.01f)
                {
                    break;
                }

                var radius = radiusPass == 0 ? wideRadius : compactRadius;
                for (var yawIndex = 0; yawIndex < 5; yawIndex++)
                {
                    var yaw = GetAlternateOrbitYaw(yawIndex);
                    var direction = Quaternion.AngleAxis(yaw, Vector3.up) * preferredDirection;
                    for (var liftIndex = 0; liftIndex < 2; liftIndex++)
                    {
                        // The raised candidate is intentionally generous: creek banks
                        // and sloped landscape can hide the lower half of Splat even
                        // after the normal lens-ground lift has cleared the camera.
                        // Keep the authored orbit first and try this only as a fallback.
                        var lift = GetAlternateOrbitLift(radiusPass, liftIndex);
                        var candidate = cameraArmOrigin + direction * radius + Vector3.up * lift;
                        var thisCandidate = candidateIndex++;
                        if (!IsAlternateCandidateSafe(cameraArmOrigin, candidate, focusPosition,
                                mask, out var blocker))
                        {
                            if (blocker != null)
                            {
                                _lastAlternateOrbitBlocker = blocker;
                            }
                            continue;
                        }

                        return SelectAlternateOrbit(thisCandidate, candidate,
                            cameraArmOrigin, out resolvedPosition);
                    }
                }
            }

            return false;
        }

        private bool SelectAlternateOrbit(int candidateIndex, Vector3 candidate,
            Vector3 cameraArmOrigin, out Vector3 resolvedPosition)
        {
            _lastAlternateOrbitUsed = true;
            _lastAlternateOrbitCandidateIndex = candidateIndex;
            _lastAlternateOrbitPosition = candidate;
            _lastAlternateOrbitArmDistance = Vector3.Distance(cameraArmOrigin, candidate);
            _cachedAlternateOrbitCandidateIndex = candidateIndex;
            _lastAlternateSelectionTime = Time.time;
            resolvedPosition = candidate;
            return true;
        }

        private static float GetAlternateOrbitYaw(int yawIndex)
        {
            return yawIndex switch
            {
                0 => 0f,
                1 => -30f,
                2 => 30f,
                3 => -60f,
                _ => 60f
            };
        }

        private Vector3 BuildAlternateOrbitCandidate(Vector3 cameraArmOrigin,
            Vector3 preferredDirection, float wideRadius,
            float compactRadius, int candidateIndex)
        {
            var radiusPass = candidateIndex / 10;
            var withinPass = candidateIndex % 10;
            var yawIndex = withinPass / 2;
            var liftIndex = withinPass % 2;
            var radius = radiusPass == 0 ? wideRadius : compactRadius;
            var lift = GetAlternateOrbitLift(radiusPass, liftIndex);
            var direction = Quaternion.AngleAxis(GetAlternateOrbitYaw(yawIndex), Vector3.up)
                * preferredDirection;
            return cameraArmOrigin + direction * radius + Vector3.up * lift;
        }

        private static float GetAlternateOrbitLift(int radiusPass, int liftIndex)
        {
            if (liftIndex == 0)
            {
                return 0f;
            }

            return radiusPass == 0 ? WideOrbitRecoveryLift : CompactOrbitRecoveryLift;
        }

        // Validate a blended recovery pose with the same lens and sightline checks
        // used for discrete alternate orbits.
        public bool IsRecoveryPoseSafe(Vector3 origin, Vector3 candidate, Vector3 focus)
        {
            if (settings == null) return false;
            var mask = settings.CollisionMask.value == 0 ? ~0 : settings.CollisionMask.value;
            return IsAlternateCandidateSafe(origin, candidate, focus, mask, out _);
        }

        private bool IsAlternateCandidateSafe(Vector3 cameraArmOrigin, Vector3 candidate,
            Vector3 focusPosition, int mask, out Collider blocker)
        {
            blocker = null;
            if (!IsCameraPointClear(candidate, mask, out blocker))
            {
                return false;
            }

            var arm = candidate - cameraArmOrigin;
            var armDistance = arm.magnitude;
            if (armDistance <= 0.001f)
            {
                return false;
            }

            var hitCount = Physics.SphereCastNonAlloc(cameraArmOrigin, settings.CollisionRadius,
                arm / armDistance, _hitBuffer, armDistance, mask, QueryTriggerInteraction.Ignore);
            if (hitCount >= _hitBuffer.Length)
            {
                _bufferSaturationCount++;
                blocker = _hitBuffer[0].collider;
                return false;
            }

            for (var i = 0; i < hitCount; i++)
            {
                var hitCollider = _hitBuffer[i].collider;
                if (IsIgnoredCameraCollider(hitCollider) || IsFadeableCameraCollider(hitCollider))
                {
                    continue;
                }

                blocker = hitCollider;
                return false;
            }

            return HasReadableSightline(candidate, focusPosition, mask, out blocker);
        }

        private bool IsCameraPointClear(Vector3 point, int mask, out Collider blocker)
        {
            blocker = null;
            var count = Physics.OverlapSphereNonAlloc(point, settings.CollisionRadius,
                _overlapBuffer, mask, QueryTriggerInteraction.Ignore);
            if (count >= _overlapBuffer.Length)
            {
                _bufferSaturationCount++;
                blocker = _overlapBuffer[0];
                return false;
            }

            for (var i = 0; i < count; i++)
            {
                var collider = _overlapBuffer[i];
                if (IsIgnoredCameraCollider(collider) || IsFadeableCameraCollider(collider))
                {
                    continue;
                }

                blocker = collider;
                return false;
            }

            return true;
        }

        private bool HasReadableSightline(Vector3 cameraPosition, Vector3 focusPosition, int mask,
            out Collider blocker)
        {
            if (!HasReadableSightlineTo(cameraPosition, focusPosition, mask, out blocker))
            {
                return false;
            }

            if (!_followControllerSearched)
            {
                _followControllerSearched = true;
                _followController = followTarget != null
                    ? followTarget.GetComponentInParent<CharacterController>()
                    : null;
            }

            // A clear ray to the pivot can still leave Splat's head or lower torso
            // behind a ridge. Check the full playable silhouette before accepting
            // an orbit as readable; keep the authored focus ray as the center sample.
            if (_followController == null)
            {
                return true;
            }

            var silhouetteBounds = _followController.bounds;
            var silhouetteHalfHeight = Mathf.Max(0.2f, silhouetteBounds.extents.y);
            var upperTorso = silhouetteBounds.center + Vector3.up * (silhouetteHalfHeight * 0.58f);
            if (!HasReadableSightlineTo(cameraPosition, upperTorso, mask, out blocker))
            {
                return false;
            }

            // A clear head/upper-torso view is not enough when a creek bank or
            // ridge hides Splat from the waist down. Feed that partial silhouette
            // failure into the existing alternate-orbit search so it can raise or
            // shift the camera while leaving ordinary full-body views untouched.
            var lowerTorso = silhouetteBounds.center - Vector3.up * (silhouetteHalfHeight * 0.42f);
            if (!HasReadableSightlineTo(cameraPosition, lowerTorso, mask, out blocker))
            {
                return false;
            }

            return true;
        }

        private bool HasReadableSightlineTo(Vector3 cameraPosition, Vector3 targetPosition,
            int mask, out Collider blocker)
        {
            blocker = null;
            var sight = targetPosition - cameraPosition;
            var distance = sight.magnitude;
            if (distance <= 0.001f)
            {
                return true;
            }

            var hitCount = Physics.RaycastNonAlloc(cameraPosition, sight / distance,
                _hitBuffer, distance, mask, QueryTriggerInteraction.Ignore);
            if (hitCount >= _hitBuffer.Length)
            {
                _bufferSaturationCount++;
                blocker = _hitBuffer[0].collider;
                return false;
            }

            for (var i = 0; i < hitCount; i++)
            {
                var collider = _hitBuffer[i].collider;
                if (IsIgnoredCameraCollider(collider) || IsFadeableCameraCollider(collider))
                {
                    continue;
                }

                blocker = collider;
                return false;
            }

            return true;
        }

        private static bool IsIgnoredCameraCollider(Collider collider)
        {
            return collider == null || collider.GetComponentInParent<SplatMotor>() != null
                || CameraCastIgnore.IsIgnored(collider);
        }

        private static bool IsFadeableCameraCollider(Collider collider)
        {
            return collider != null && (collider.gameObject.layer == CameraOccluderLayer
                || collider.GetComponentInParent<CameraOcclusionFadeTarget>() != null);
        }

        private static float FindNearestValidHit(RaycastHit[] hits, int hitCount, float maxDistance,
            float collisionBuffer, float minimumCollisionDistance, out RaycastHit nearestHit)
        {
            var best = float.MaxValue;
            nearestHit = default;
            for (var i = 0; i < hitCount; i++)
            {
                var hit = hits[i];
                if (hit.collider == null)
                {
                    continue;
                }

                // Never pull in from Splat's own capsule / CharacterController,
                // or a gameplay collider whose visual is explicitly faded for the camera.
                if (IsIgnoredCameraCollider(hit.collider) || IsFadeableCameraCollider(hit.collider))
                {
                    continue;
                }

                if (hit.distance < best)
                {
                    best = hit.distance;
                    nearestHit = hit;
                }
            }

            if (best < float.MaxValue)
            {
                // The nearest hit is authoritative: a configured minimum arm must
                // never push the lens past an obstacle. Zero is only reached when
                // the cast begins inside geometry and no safe clearance remains.
                var safeHitDistance = Mathf.Max(0f, best - collisionBuffer);
                maxDistance = Mathf.Min(maxDistance, safeHitDistance);
            }

            return maxDistance;
        }
    }
}
