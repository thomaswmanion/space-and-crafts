using System;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Player
{
    /// <summary>
    /// Checkpoint respawn for falls and soft knocks. Keeps Arrival restartable without a full save system.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerRespawn : MonoBehaviour
    {
        [SerializeField] private float invulnerabilityDuration = 1.1f;
        [SerializeField] private float knockbackSpeed = 10f;
        [SerializeField] private float emergencyToastCooldown = 1.25f;
        [SerializeField] private float emergencyFallMargin = 6f;

        private CharacterController _controller;
        private SplatMotor _motor;
        private FallVolume _fallVolume;
        private Vector3 _checkpointPosition;
        private Quaternion _checkpointRotation;
        private bool _hasCheckpoint;
        private string _checkpointId;
        private float _invulnerableUntil;
        private float _nextEmergencyToastTime;
        private int _knockbackEventCountForDiagnostics;
        private float _lastKnockbackSpeedForDiagnostics;
        private LineRenderer _protectionRing;
        private Material _protectionMaterial;
        private SplatAbilityController _abilities;
        private const float EmergencySkyMargin = 64f;

        public bool IsInvulnerable => Time.time < _invulnerableUntil;
        /// <summary>Stable saved identity, or null for the initial unnamed spawn.</summary>
        public string CheckpointId => _checkpointId;
        public Vector3 CheckpointPosition => _checkpointPosition;
        public float EmergencyFallMargin => Mathf.Max(1f, emergencyFallMargin);
        public int KnockbackEventCountForDiagnostics => _knockbackEventCountForDiagnostics;
        public float LastKnockbackSpeedForDiagnostics => _lastKnockbackSpeedForDiagnostics;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _motor = GetComponent<SplatMotor>();
            _abilities = GetComponent<SplatAbilityController>();
            _fallVolume = FindAnyObjectByType<FallVolume>();
            // Prefer authored shelf spawn so a bad first-frame overlap never becomes the checkpoint.
            var shelf = GameObject.Find("ART_Checkpoint_Shelf");
            if (shelf != null)
            {
                var spawnPosition = shelf.transform.position + Vector3.up * 0.7f;
                if (TryGetWalkableSpawnPosition(shelf.transform.position, out var groundedSpawn))
                {
                    spawnPosition = groundedSpawn;
                }

                SetCheckpoint(spawnPosition, shelf.transform.rotation);
                _controller.enabled = false;
                transform.SetPositionAndRotation(_checkpointPosition, _checkpointRotation);
                _controller.enabled = true;
                _motor?.HardResetState();
            }
            else
            {
                SetCheckpoint(transform.position, transform.rotation);
            }

            if (PlayerProgressSave.ShouldRestoreSessionProgress)
            {
                if (RestoreSavedCheckpoint())
                {
                    _controller.enabled = false;
                    transform.SetPositionAndRotation(_checkpointPosition, _checkpointRotation);
                    _controller.enabled = true;
                    _motor?.HardResetState();
                    // A restored checkpoint can overlap an active patrol or its notice
                    // radius. Give the player the same short recovery window used after
                    // a fall so Continue never starts with an unavoidable hit.
                    _invulnerableUntil = Time.time + invulnerabilityDuration;
                }
            }
        }

        private bool TryGetWalkableSpawnPosition(Vector3 markerPosition, out Vector3 spawnPosition)
        {
            spawnPosition = default;
            var supportMask = _motor != null ? _motor.GroundSupportMask : Physics.DefaultRaycastLayers;
            var origin = markerPosition + Vector3.up * 4f;
            var hits = Physics.RaycastAll(origin, Vector3.down, 12f, supportMask,
                QueryTriggerInteraction.Ignore);
            var closestDistance = float.PositiveInfinity;
            var support = default(RaycastHit);

            for (var i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit.collider == null || hit.collider.transform == transform
                    || hit.collider.transform.IsChildOf(transform) || hit.normal.y < 0.65f
                    || hit.distance >= closestDistance)
                {
                    continue;
                }

                closestDistance = hit.distance;
                support = hit;
            }

            if (float.IsPositiveInfinity(closestDistance))
            {
                return false;
            }

            var controllerBottomOffset = (_controller.center.y - _controller.height * 0.5f)
                * transform.lossyScale.y;
            spawnPosition = markerPosition;
            spawnPosition.y = support.point.y - controllerBottomOffset + _controller.skinWidth;
            return true;
        }

        private void LateUpdate()
        {
            UpdateProtectionCue();
            // Keep intended high launches playable, but make the fall rescue relative to
            // the active checkpoint so worlds at any vertical offset recover consistently.
            var y = transform.position.y;
            if (_fallVolume == null)
            {
                _fallVolume = FindAnyObjectByType<FallVolume>();
            }

            var emergencyRescueY = _checkpointPosition.y - EmergencyFallMargin;
            if (_fallVolume != null
                && _fallVolume.TryGetEmergencyRescueY(transform.position, emergencyRescueY, out var scenicRescueY))
            {
                // Over Arrival's water, let the fjord trigger deliver its splash before
                // the backup rescue. Everywhere outside that footprint stays forgiving.
                emergencyRescueY = scenicRescueY;
            }

            if (y > _checkpointPosition.y + EmergencySkyMargin)
            {
                RespawnAtCheckpoint();
            }
            else if (y < emergencyRescueY)
            {
                RespawnAtCheckpoint();
                if (Time.time >= _nextEmergencyToastTime)
                {
                    TempSfxPlayer.PlayLand();
                    _nextEmergencyToastTime = Time.time + emergencyToastCooldown;
                }
            }
        }

        private void UpdateProtectionCue()
        {
            // Keep protection readable on the ground without changing Splat's
            // materials or revealing the character during stealth and phasing.
            var visible = IsInvulnerable && _motor != null && _motor.IsGrounded
                && (_abilities == null || (!_abilities.IsInvisible && !_abilities.IsPhased));
            if (!visible)
            {
                if (_protectionRing != null) _protectionRing.enabled = false;
                return;
            }

            if (_protectionRing == null)
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) return;
                _protectionMaterial = new Material(shader) { name = "Splat Protection Ribbon" };
                var cue = new GameObject("ProtectionRibbon");
                cue.transform.SetParent(transform, false);
                _protectionRing = cue.AddComponent<LineRenderer>();
                _protectionRing.sharedMaterial = _protectionMaterial;
                _protectionRing.useWorldSpace = true;
                _protectionRing.loop = true;
                _protectionRing.positionCount = 48;
                _protectionRing.shadowCastingMode = ShadowCastingMode.Off;
                _protectionRing.receiveShadows = false;
            }

            _protectionRing.enabled = true;
            var up = _motor.GroundNormal.normalized;
            var right = Vector3.Cross(up, Vector3.forward).normalized;
            if (right.sqrMagnitude < 0.01f) right = Vector3.Cross(up, Vector3.right).normalized;
            var forward = Vector3.Cross(right, up);
            var center = _motor.GroundSupportPoint + up * 0.045f;
            var remaining = Mathf.Clamp01((_invulnerableUntil - Time.time) / Mathf.Max(0.01f, invulnerabilityDuration));
            var color = new Color(1f, 0.78f, 0.34f, Mathf.SmoothStep(0f, 0.85f, Mathf.Min(1f, remaining * 4f)));
            _protectionRing.startColor = _protectionRing.endColor = color;
            _protectionRing.startWidth = _protectionRing.endWidth = 0.04f;
            var radius = 0.57f + 0.035f * Mathf.Sin(Time.time * 7f);
            for (var i = 0; i < 48; i++)
            {
                var angle = i * Mathf.PI * 2f / 48f;
                _protectionRing.SetPosition(i, center + radius * (right * Mathf.Cos(angle) + forward * Mathf.Sin(angle)));
            }
        }

        private void OnDestroy()
        {
            if (_protectionMaterial != null) Destroy(_protectionMaterial);
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            // Long world routes use small authored traversal pads instead of
            // checkpoint volumes. Record a safe landing on those pads so a later
            // fall resumes local progress rather than sending Splat to the entry.
            if (hit == null || hit.collider == null || hit.normal.y < 0.65f
                || _motor == null || _motor.VerticalVelocity > 0.5f)
            {
                return;
            }

            var surface = hit.collider.transform;
            while (surface != null && !surface.name.StartsWith("ART_TraversalPad", StringComparison.Ordinal))
            {
                surface = surface.parent;
            }

            if (surface != null)
            {
                // Save at the pad center rather than the player's contact point,
                // which may be near an edge and lead to an immediate repeat fall.
                var safePosition = surface.position;
                // The player may have landed on a different-height edge or slope.
                // Match the checkpoint to the pad's actual center top so a later
                // rescue cannot respawn in midair or intersect the platform.
                if (TryGetTraversalPadTop(surface, safePosition, out var padTopY))
                {
                    var controllerScaleY = transform.lossyScale.y;
                    var controllerBottomOffset = (_controller.center.y - _controller.height * 0.5f)
                        * controllerScaleY;
                    safePosition.y = padTopY - controllerBottomOffset + _controller.skinWidth;
                }
                else
                {
                    // Keep the previously safe landing height if this pad has no
                    // queryable collider (for example, during an editor transition).
                    safePosition.y = transform.position.y;
                }

                var checkpointId = "pad:" + CheckpointVolume.BuildHierarchyPath(surface);
                if (SetCheckpoint(safePosition, transform.rotation, checkpointId))
                {
                    TempCraftSparkBurst.Spawn(safePosition + Vector3.up * 0.45f, 6, 0.3f);
                    TempSfxPlayer.PlayToastBlip();
                }
            }
        }

        private static bool TryGetTraversalPadTop(Transform pad, Vector3 center, out float topY)
        {
            var origin = center + Vector3.up * 8f;
            var hits = Physics.RaycastAll(origin, Vector3.down, 24f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            var closestDistance = float.PositiveInfinity;
            topY = 0f;

            for (var i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit.collider == null || hit.distance >= closestDistance)
                {
                    continue;
                }

                var owner = hit.collider.transform;
                while (owner != null && owner != pad)
                {
                    owner = owner.parent;
                }

                if (owner != pad)
                {
                    continue;
                }

                closestDistance = hit.distance;
                topY = hit.point.y;
            }

            return !float.IsPositiveInfinity(closestDistance);
        }

        /// <returns>True when the checkpoint pose changed enough to matter.</returns>
        public bool SetCheckpoint(Vector3 position, Quaternion rotation)
        {
            return SetCheckpoint(position, rotation, null);
        }

        public bool SetCheckpoint(Vector3 position, Quaternion rotation, string stableCheckpointId)
        {
            var currentXZ = new Vector2(_checkpointPosition.x, _checkpointPosition.z);
            var nextXZ = new Vector2(position.x, position.z);
            var sameCheckpointColumn = Vector2.Distance(currentXZ, nextXZ) < 0.35f
                && Mathf.Abs(_checkpointPosition.y - position.y) <= 0.75f;
            var sameIdentity = string.Equals(_checkpointId, stableCheckpointId, StringComparison.Ordinal);
            if (_hasCheckpoint && sameCheckpointColumn && sameIdentity)
            {
                return false;
            }

            _checkpointPosition = position;
            _checkpointRotation = rotation;
            _hasCheckpoint = true;
            _checkpointId = stableCheckpointId;
            if (!string.IsNullOrWhiteSpace(stableCheckpointId))
            {
                PlayerProgressSave.RecordActiveCheckpoint(SceneManager.GetActiveScene().name, stableCheckpointId);
            }

            return true;
        }

        private bool RestoreSavedCheckpoint()
        {
            var stableId = PlayerProgressSave.GetActiveCheckpointId(SceneManager.GetActiveScene().name);
            if (string.IsNullOrWhiteSpace(stableId))
            {
                return false;
            }

            if (stableId.StartsWith("volume:", StringComparison.Ordinal))
            {
                var volumes = FindObjectsByType<CheckpointVolume>();
                for (var i = 0; i < volumes.Length; i++)
                {
                    var volume = volumes[i];
                    if (volume == null || volume.StableId != stableId)
                    {
                        continue;
                    }

                    var pose = volume.Pose;
                    SetCheckpoint(pose.position, pose.rotation, stableId);
                    return true;
                }
            }
            else if (stableId.StartsWith("pad:", StringComparison.Ordinal))
            {
                var padPath = stableId.Substring("pad:".Length);
                var pad = CheckpointVolume.FindTransformByHierarchyPath(padPath);
                if (pad == null)
                {
                    return false;
                }

                var safePosition = pad.position;
                if (TryGetTraversalPadTop(pad, safePosition, out var padTopY))
                {
                    var controllerScaleY = transform.lossyScale.y;
                    var controllerBottomOffset = (_controller.center.y - _controller.height * 0.5f)
                        * controllerScaleY;
                    safePosition.y = padTopY - controllerBottomOffset + _controller.skinWidth;
                    SetCheckpoint(safePosition, pad.rotation, stableId);
                    return true;
                }
            }

            return false;
        }

        public void RespawnAtCheckpoint()
        {
            _controller.enabled = false;
            transform.SetPositionAndRotation(_checkpointPosition, _checkpointRotation);
            _controller.enabled = true;
            if (_motor != null)
            {
                _motor.HardResetState();
            }

            SplatMeshyAnimatorDriver.FindForPlayer(transform)?.ResetAfterRespawn();

            _invulnerableUntil = Time.time + invulnerabilityDuration;
            GameEvents.RaisePlayerRespawned();
        }

        public void ApplyKnockback(Vector3 worldDirection, float speed = -1f)
        {
            if (IsInvulnerable)
            {
                return;
            }

            if (_motor != null)
            {
                var dir = worldDirection.sqrMagnitude > 0.01f ? worldDirection.normalized : -transform.forward;
                dir.y = Mathf.Max(0.35f, dir.y);
                var launchSpeed = speed > 0f ? speed : knockbackSpeed;
                var knockbackDirection = dir.normalized;
                // Preserve the contact impulse briefly when the player isn't
                // steering. Normal air control resumes immediately afterward.
                _motor.ApplyLaunch(knockbackDirection * launchSpeed, unsteeredPlanarCarrySeconds: 0.22f);
                _knockbackEventCountForDiagnostics++;
                _lastKnockbackSpeedForDiagnostics = launchSpeed;
                // Odyssey/Meshy is the active production visual on the current
                // player prefab. The legacy skeleton animator is disabled there,
                // so sending knockback only to it silently drops the visible hit
                // reaction. Keep the skeleton path for older player visuals.
                var meshyAnimator = SplatMeshyAnimatorDriver.FindForPlayer(transform);
                if (meshyAnimator != null)
                {
                    meshyAnimator.TriggerHitReaction(knockbackDirection);
                }
                else
                {
                    var animator = GetComponent<SplatSkeletonAnimator>();
                    if (animator != null)
                    {
                        animator.PlayHitReaction(knockbackDirection);
                    }
                }
            }

            _invulnerableUntil = Time.time + invulnerabilityDuration;
        }
    }
}
