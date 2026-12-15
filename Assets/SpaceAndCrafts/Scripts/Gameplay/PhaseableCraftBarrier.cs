using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>
    /// Marks a non-critical, paper-craft obstacle that Splat can safely phase through.
    /// Only the player's CharacterController ignores these colliders, and the original
    /// collision state is restored even if the barrier is disabled during the effect.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PhaseableCraftBarrier : MonoBehaviour
    {
        private const float MaximumOverlapGraceSeconds = 1.8f;
        private const float OverlapBoundsPadding = 0.08f;

        private struct IgnoredPair
        {
            public Collider Player;
            public Collider Barrier;
            public bool WasIgnored;
        }

        private readonly List<IgnoredPair> _ignoredPairs = new();
        private Collider[] _barrierColliders;
        private float _restoreAt;
        private float _maximumRestoreAt;
        private Coroutine _restoreRoutine;

        public bool IsPhasedForDiagnostics => _restoreRoutine != null;
        public int IgnoredColliderPairCountForDiagnostics => _ignoredPairs.Count;

        private void Awake()
        {
            CacheColliders();
        }

        private void OnEnable()
        {
            CacheColliders();
        }

        private void OnDisable()
        {
            RestoreCollisions();
        }

        public Vector3 ClosestPoint(Vector3 worldPoint)
        {
            if (_barrierColliders == null) CacheColliders();
            var closest = transform.position;
            var bestDistance = float.PositiveInfinity;
            for (var i = 0; i < _barrierColliders.Length; i++)
            {
                var collider = _barrierColliders[i];
                if (collider == null || !collider.enabled || collider.isTrigger) continue;
                // PhysX does not support ClosestPoint on non-convex MeshColliders.
                // Their bounds are a safe broad-phase approximation for target selection.
                var mesh = collider as MeshCollider;
                var point = mesh != null && !mesh.convex
                    ? collider.bounds.ClosestPoint(worldPoint)
                    : collider.ClosestPoint(worldPoint);
                var distance = (point - worldPoint).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                closest = point;
            }
            return closest;
        }

        public bool TryPhaseThrough(CharacterController player, float duration)
        {
            if (player == null || !player.enabled || !isActiveAndEnabled) return false;
            if (_barrierColliders == null) CacheColliders();

            var added = false;
            for (var i = 0; i < _barrierColliders.Length; i++)
            {
                var barrier = _barrierColliders[i];
                if (barrier == null || !barrier.enabled || barrier.isTrigger) continue;
                if (barrier.transform == player.transform || barrier.transform.IsChildOf(player.transform)) continue;

                var pairIndex = FindPair(player, barrier);
                if (pairIndex < 0)
                {
                    _ignoredPairs.Add(new IgnoredPair
                    {
                        Player = player,
                        Barrier = barrier,
                        WasIgnored = Physics.GetIgnoreCollision(player, barrier),
                    });
                }
                Physics.IgnoreCollision(player, barrier, true);
                added = true;
            }

            if (!added) return false;
            var minimumRestoreAt = Time.time + Mathf.Max(0.2f, duration);
            _restoreAt = Mathf.Max(_restoreAt, minimumRestoreAt);
            _maximumRestoreAt = Mathf.Max(_maximumRestoreAt,
                minimumRestoreAt + MaximumOverlapGraceSeconds);
            if (_restoreRoutine == null) _restoreRoutine = StartCoroutine(RestoreAfterDuration());
            return true;
        }

        public void CancelPhaseThrough(CharacterController player)
        {
            for (var i = _ignoredPairs.Count - 1; i >= 0; i--)
            {
                var pair = _ignoredPairs[i];
                if (pair.Player != player) continue;
                if (pair.Player != null && pair.Barrier != null)
                    Physics.IgnoreCollision(pair.Player, pair.Barrier, pair.WasIgnored);
                _ignoredPairs.RemoveAt(i);
            }

            if (_ignoredPairs.Count == 0)
            {
                if (_restoreRoutine != null) StopCoroutine(_restoreRoutine);
                _restoreRoutine = null;
                _restoreAt = 0f;
                _maximumRestoreAt = 0f;
            }
        }

        private IEnumerator RestoreAfterDuration()
        {
            while (Time.time < _restoreAt
                || (Time.time < _maximumRestoreAt && AnyIgnoredPlayerStillOverlapping()))
                yield return null;
            RestoreCollisions();
        }

        private bool AnyIgnoredPlayerStillOverlapping()
        {
            for (var i = 0; i < _ignoredPairs.Count; i++)
            {
                var pair = _ignoredPairs[i];
                if (pair.Player == null || pair.Barrier == null
                    || !pair.Player.enabled || !pair.Barrier.enabled)
                    continue;

                var barrierBounds = pair.Barrier.bounds;
                barrierBounds.Expand(OverlapBoundsPadding);
                if (pair.Player.bounds.Intersects(barrierBounds)) return true;
            }
            return false;
        }

        private void RestoreCollisions()
        {
            for (var i = 0; i < _ignoredPairs.Count; i++)
            {
                var pair = _ignoredPairs[i];
                if (pair.Player != null && pair.Barrier != null)
                {
                    Physics.IgnoreCollision(pair.Player, pair.Barrier, pair.WasIgnored);
                }
            }
            _ignoredPairs.Clear();
            if (_restoreRoutine != null)
            {
                StopCoroutine(_restoreRoutine);
                _restoreRoutine = null;
            }
            _restoreAt = 0f;
            _maximumRestoreAt = 0f;
        }

        private int FindPair(Collider player, Collider barrier)
        {
            for (var i = 0; i < _ignoredPairs.Count; i++)
            {
                if (_ignoredPairs[i].Player == player && _ignoredPairs[i].Barrier == barrier) return i;
            }
            return -1;
        }

        private void CacheColliders()
        {
            _barrierColliders = GetComponentsInChildren<Collider>(true);
        }
    }
}
