using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Gameplay;
using Unity.Profiling;
using UnityEngine;

namespace SpaceAndCrafts.Player
{
    /// <summary>
    /// Proximity interaction entry point for collect / activate / carry.
    /// Owns the shared focus target so HUD and press use the same pick.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class SplatInteractor : MonoBehaviour
    {
        private static readonly ProfilerMarker UpdateMarker = new("SplatInteractor.Update");
        [SerializeField] private SplatInputReader input;
        [SerializeField] private Transform overlapOrigin;
        [SerializeField] private float radius = 1.85f;
        [SerializeField] private LayerMask interactableMask = ~0;

        // Busy hubs can exceed 32 nearby colliders; keep the common path allocation-free
        // with room for authored clutter, then use a complete query if the buffer fills.
        private readonly Collider[] _hits = new Collider[64];
        private SplatSkeletonAnimator _skeleton;
        private SplatMeshyAnimatorDriver _meshyAnimator;
#if UNITY_EDITOR
        private int _interactConsumptionCountForDiagnostics;
        private Interactable _lastInteractTargetForDiagnostics;
        private string _lastInteractTargetNameForDiagnostics = string.Empty;
        private string _lastInteractTargetTypeForDiagnostics = string.Empty;
        private int _lastOverlapHitCountForDiagnostics;
        private int _lastEligibleInteractableCountForDiagnostics;
        private bool _lastOverlapUsedFullQueryForDiagnostics;
#endif

        public Interactable CurrentFocus { get; private set; }
        public float Radius => Mathf.Max(radius, 1.75f);
        public LayerMask InteractableMask => interactableMask;
#if UNITY_EDITOR
        public int InteractConsumptionCountForDiagnostics => _interactConsumptionCountForDiagnostics;
        public Interactable LastInteractableForDiagnostics => _lastInteractTargetForDiagnostics;
        public string LastInteractTargetForDiagnostics => string.IsNullOrEmpty(_lastInteractTargetNameForDiagnostics)
            ? "none"
            : $"{_lastInteractTargetTypeForDiagnostics}({_lastInteractTargetNameForDiagnostics})";
        public int LastOverlapHitCountForDiagnostics => _lastOverlapHitCountForDiagnostics;
        public int LastEligibleInteractableCountForDiagnostics => _lastEligibleInteractableCountForDiagnostics;
        public int OverlapBufferCapacityForDiagnostics => _hits.Length;
        public bool LastOverlapUsedFullQueryForDiagnostics => _lastOverlapUsedFullQueryForDiagnostics;
#endif

        private void Awake()
        {
            _skeleton = GetComponent<SplatSkeletonAnimator>();
            _meshyAnimator = SplatMeshyAnimatorDriver.FindForPlayer(transform);
        }

        private void Update()
        {
            using (UpdateMarker.Auto()) UpdateCore();
        }

        private void UpdateCore()
        {
            if (_meshyAnimator == null || !_meshyAnimator.isActiveAndEnabled)
                _meshyAnimator = SplatMeshyAnimatorDriver.FindForPlayer(transform);

            RefreshFocus();

            // Recipe selection is a separate input so a ready Standard recipe never
            // builds before the player can intentionally choose an optional upgrade.
            if (input != null && input.CycleRecipePressedThisFrame
                && CurrentFocus is BuildSite buildSite && buildSite.CanCycleRecipes)
            {
                buildSite.CycleRecipe(gameObject);
                return;
            }

            if (input == null || !input.InteractPressedThisFrame || CurrentFocus == null)
            {
                return;
            }

#if UNITY_EDITOR
            _interactConsumptionCountForDiagnostics++;
            _lastInteractTargetForDiagnostics = CurrentFocus;
            _lastInteractTargetNameForDiagnostics = CurrentFocus.name;
            _lastInteractTargetTypeForDiagnostics = CurrentFocus.GetType().Name;
#endif

            // BuildSite and CollectiblePickup own specific expressive reactions
            // (Oops/Craft, Discover/Pickup). Playing the generic reach first left
            // Animator triggers queued that could overwrite those specific states.
            var ownsDedicatedReaction = CurrentFocus is BuildSite || CurrentFocus is CollectiblePickup;
            if (!ownsDedicatedReaction)
            {
                if (_skeleton != null && _skeleton.enabled)
                {
                    _skeleton.PlayAction(SplatSkeletonAnimator.Action.Interact, 0.4f);
                }
                else
                {
                    _meshyAnimator?.TriggerInteraction();
                }
            }

            CurrentFocus.Interact(gameObject);
        }

        private void RefreshFocus()
        {
            CurrentFocus = null;
            var origin = overlapOrigin != null ? overlapOrigin.position : transform.position;
            var effectiveRadius = Radius;
            var hits = _hits;
            var count = Physics.OverlapSphereNonAlloc(
                origin, effectiveRadius, _hits, interactableMask, QueryTriggerInteraction.Collide);
#if UNITY_EDITOR
            var usedFullQuery = false;
#endif
            if (count == _hits.Length)
            {
                // NonAlloc results are silently truncated when the array fills. A
                // missing nearby interactable is worse than an occasional fallback
                // allocation, so retry with the complete result in this rare case.
                hits = Physics.OverlapSphere(
                    origin, effectiveRadius, interactableMask, QueryTriggerInteraction.Collide);
                count = hits.Length;
#if UNITY_EDITOR
                usedFullQuery = true;
#endif
            }
#if UNITY_EDITOR
            _lastOverlapHitCountForDiagnostics = count;
            _lastEligibleInteractableCountForDiagnostics = 0;
            _lastOverlapUsedFullQueryForDiagnostics = usedFullQuery;
#endif
            var bestDist = float.MaxValue;
            var bestCenterDist = float.MaxValue;

            for (var i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit == null)
                {
                    continue;
                }

                // Authored props often put a collider on a child while the shared
                // interaction component lives on the visible root object.
                var interactable = hit.GetComponentInParent<Interactable>();
                if (interactable == null || !interactable.CanInteract)
                {
                    continue;
                }
#if UNITY_EDITOR
                _lastEligibleInteractableCountForDiagnostics++;
#endif

                // Rank by the actual collider surface so a large nearby prop does not
                // lose focus just because its pivot sits farther from Splat.
                var surfaceDist = Vector3.Distance(hit.ClosestPoint(origin), origin);
                var centerDist = Vector3.Distance(interactable.transform.position, origin);
                // Once the player is inside a large trigger, ClosestPoint returns
                // the player's position and several unrelated pickups all score 0.
                // A small center-distance term gives the actual nearby item focus
                // without letting an oversized collider dominate the interaction.
                var dist = surfaceDist + centerDist * 0.2f;
                // A player standing at a rest marker should be able to set
                // their checkpoint even beside a large scenery trigger.
                if (interactable is RainbowExpanseRestStop && centerDist < 1.8f)
                    dist = -1f + centerDist * .01f;
                if (dist < bestDist || (Mathf.Approximately(dist, bestDist) && centerDist < bestCenterDist))
                {
                    bestDist = dist;
                    bestCenterDist = centerDist;
                    CurrentFocus = interactable;
                }
            }
        }
    }
}
