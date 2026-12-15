#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>
    /// Editor-only characterization of the first Scrap Mite response window.
    /// Synthetic input exercises the production Player InputAction map; this is
    /// timing telemetry, not player-feel or acceptance evidence.
    /// </summary>
    public sealed class ArrivalScrapMiteFairnessProbe : MonoBehaviour
    {
        private const float StageDistanceMeters = 4.5f;
        private const float BaselineStageDistanceMeters = 1.5f;
        private const float TellResponseDelaySeconds = 0.15f;
        private const float JumpInPlaceHoldSeconds = 0.18f;
        private const float ResponseWindowSeconds = 4f;
        private const float SidestepClearanceDistanceMeters = 4.75f;
        private const float NoTellTimeoutSeconds = 8f;
        private const float ContactSampleIntervalSeconds = 0.02f;
        private const float HitRecoveryCaptureMinimumDelaySeconds = 0.56f;
        private const float HitReactionWindowSeconds = 0.55f;
        private const float HitRecoveryCaptureBoundSeconds = 2.0f;
        private const float HitRecoveryCaptureGraceSeconds = 2.5f;

        private sealed class BehaviourState
        {
            public Behaviour Mite;
            public bool WasEnabled;
            public Collider[] Colliders;
            public bool[] ColliderEnabled;
        }

        private int _responseMode;
        private bool _configured;
        private bool _finished;
        private bool _restored;
        private bool _receivedTell;
        private bool _responseQueued;
        private bool _jumpInputObserved;
        private bool _groundedBeforeJumpPress;
        private bool _jumpInputStartedOnGround;
        private bool _jumpInputPostAirborne;
        private float _jumpInputPostVerticalVelocity = float.NaN;
        private bool _leftGroundAfterJumpInput;
        private bool _landingObserved;
        private bool _overlapObserved;
        private bool _knockbackObserved;
        private bool _hitRecoveryCaptureReady;
        private bool _strikeActiveAtFirstOverlap;
        private bool _knockbackDuringStrike;
        private bool _sidestepClearedRange;
        private bool _jumpOverClearedRange;
        private bool _sidestepStallLogged;
        private Coroutine _hitRecoveryCaptureRoutine;
        private int _telegraphCount;
        private float _tellTime = -1f;
        private float _tellDistance = float.NaN;
        private float _responseTime = -1f;
        private float _jumpInputTime = -1f;
        private float _landingTime = -1f;
        private float _overlapTime = -1f;
        private float _knockbackTime = -1f;
        private float _trialStartedAt;
        private float _responseStartedAt;
        private float _lastMovementSampleAt;
        private float _lastPlayerMotionAt;
        private float _sidestepDistanceTravelled;
        private float _firstOverlapDistance = float.NaN;
        private int _initialKnockbackCount;
        private Vector3 _initialPlayerPosition;
        private Vector3 _landingPosition;
        private Vector3 _sidestepWorldHeading;
        private Vector3 _jumpOverWorldHeading;
        private Vector3 _sidestepResponseStart;
        private Vector3 _lastMovementSamplePosition;
        private Vector3 _playerPositionAtKnockback;
        private Vector3 _mitePositionAtKnockback;
        private float _playerAngleToMiteAtKnockback = float.NaN;
        private string _startSupport = "none";

        private SplatMotor _motor;
        private SplatInputReader _input;
        private PlayerRespawn _respawn;
        private CharacterController _playerCollider;
        private ScrapMite _target;
        private Collider[] _targetTriggerColliders;
        private Keyboard _keyboard;
        private BehaviourState[] _otherCombatBrains = System.Array.Empty<BehaviourState>();
        private bool _controllerWasEnabled;

        /// <summary>0=baseline, 1=jump in place, 2=jump over, 3=sidestep.</summary>
        public int ResponseMode => _responseMode;
        public bool HitRecoveryCaptureReadyForDiagnostics => _hitRecoveryCaptureReady;

        /// <summary>Call immediately after AddComponent and before the next frame.</summary>
        public void ConfigureResponseMode(int responseMode)
        {
            _responseMode = Mathf.Clamp(responseMode, 0, 3);
            _configured = true;
        }

        private IEnumerator Start()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Finish(false, "Refused: isolated fresh-save harness is not active.");
                yield break;
            }

            if (!_configured)
            {
                Debug.LogWarning("[ScrapMiteFairnessProbe] No response mode configured; using baseline mode 0.");
            }

            // Let the Arrival bootstrap finish before resolving its player and foes.
            var waitStartedAt = Time.realtimeSinceStartup;
            ScrapMite[] mites = System.Array.Empty<ScrapMite>();
            while (Time.realtimeSinceStartup - waitStartedAt < 8f)
            {
                _motor = FindAnyObjectByType<SplatMotor>();
                _input = _motor != null ? _motor.GetComponent<SplatInputReader>() : null;
                _respawn = _motor != null ? _motor.GetComponent<PlayerRespawn>() : null;
                _playerCollider = _motor != null ? _motor.GetComponent<CharacterController>() : null;
                mites = FindObjectsByType<ScrapMite>()
                    .Where(mite => mite != null && mite.enabled && mite.gameObject.scene == SceneManager.GetActiveScene())
                    .ToArray();
                if (_motor != null && _input != null && _respawn != null && _playerCollider != null && mites.Length > 0)
                    break;
                yield return null;
            }

            if (_motor == null || _input == null || _respawn == null || _playerCollider == null || mites.Length == 0)
            {
                Finish(false, $"Required Arrival objects missing after bootstrap wait: motor={_motor != null}, input={_input != null}, respawn={_respawn != null}, controller={_playerCollider != null}, activeMites={mites.Length}.");
                yield break;
            }

            var scene = SceneManager.GetActiveScene();
            var candidates = mites.Where(mite => !mite.IsDefeated && mite.gameObject.scene == scene)
                .OrderBy(mite => FlatDistance(mite.transform.position, _motor.transform.position))
                .ToArray();
            if (candidates.Length == 0)
            {
                Finish(false, "No active, undefeated Scrap Mite exists in the Arrival scene.");
                yield break;
            }

            _target = candidates[0];
            _controllerWasEnabled = _playerCollider.enabled;
            var otherBrains = FindObjectsByType<MonoBehaviour>()
                .Where(behaviour => behaviour != null && behaviour != _target
                    && behaviour.gameObject.scene == scene && IsCombatBrain(behaviour))
                .ToArray();
            _otherCombatBrains = otherBrains.Select(mite => new BehaviourState
            {
                Mite = mite,
                WasEnabled = mite.enabled,
                Colliders = mite.GetComponentsInChildren<Collider>(true),
                ColliderEnabled = mite.GetComponentsInChildren<Collider>(true).Select(collider => collider != null && collider.enabled).ToArray()
            }).ToArray();
            foreach (var other in _otherCombatBrains)
            {
                if (other.Mite == null) continue;
                other.Mite.enabled = false;
                foreach (var collider in other.Colliders)
                {
                    if (collider != null) collider.enabled = false;
                }
            }

            _targetTriggerColliders = _target.GetComponentsInChildren<Collider>(true)
                .Where(collider => collider != null && collider.enabled && collider.isTrigger)
                .ToArray();
            if (_targetTriggerColliders.Length == 0)
                _targetTriggerColliders = _target.GetComponentsInChildren<Collider>(true)
                    .Where(collider => collider != null && collider.enabled)
                    .ToArray();

            _keyboard = InputSystem.AddDevice<Keyboard>();
            if (_keyboard == null)
            {
                Finish(false, "Could not add a temporary keyboard for production Input System actions.");
                yield break;
            }

            _input.DebugClear();
            _initialKnockbackCount = _respawn.KnockbackEventCountForDiagnostics;

            var toPlayer = _motor.transform.position - _target.transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude < 0.001f)
            {
                toPlayer = -_target.transform.forward;
                toPlayer.y = 0f;
            }
            if (toPlayer.sqrMagnitude < 0.001f) toPlayer = Vector3.back;
            var away = toPlayer.normalized;
            var stageDistance = _responseMode == 0 ? BaselineStageDistanceMeters : StageDistanceMeters;
            var candidate = _target.transform.position + away * stageDistance;
            var rayOrigin = candidate + Vector3.up * 12f;
            if (!Physics.Raycast(rayOrigin, Vector3.down, out var supportHit, 24f,
                    _motor.GroundSupportMask, QueryTriggerInteraction.Ignore)
                || supportHit.collider == null || supportHit.normal.y < 0.65f)
            {
                Finish(false, $"No walkable support at staged point {candidate:F2}; target={_target.transform.position:F2}, mask={_motor.GroundSupportMask}.");
                yield break;
            }

            _startSupport = supportHit.collider.name;
            var bottomOffset = _playerCollider.bounds.min.y - _motor.transform.position.y;
            _playerCollider.enabled = false;
            var stagedPosition = supportHit.point - Vector3.up * bottomOffset
                + Vector3.up * Mathf.Max(_playerCollider.skinWidth, 0.02f);
            var facing = Vector3.ProjectOnPlane(_target.transform.position - stagedPosition, Vector3.up);
            if (facing.sqrMagnitude > 0.001f)
                _motor.transform.rotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
            _motor.transform.position = stagedPosition;
            _playerCollider.enabled = _controllerWasEnabled;
            _motor.HardResetState();
            Physics.SyncTransforms();

            _initialPlayerPosition = _motor.transform.position;
            _trialStartedAt = Time.time;
            GameEvents.ScrapMiteTelegraphStarted += OnTelegraphStarted;
            Debug.Log($"[ScrapMiteFairnessProbe] START synthetic characterization only: mode={_responseMode} ({ModeName(_responseMode)}), player={_initialPlayerPosition:F2}, target={_target.transform.position:F2}, flatDistance={FlatDistance(_motor.transform.position, _target.transform.position):F2}m, support={_startSupport}, otherCombatBrainsIsolated={_otherCombatBrains.Length} (behaviours and colliders). No human acceptance is implied.");

            var lastOverlapSampleAt = -1f;
            var lastStrikeStateSampleAt = -1f;
            var responseWindowAfterTell = ResponseWindowSeconds
                + (_responseMode == 3 ? TellResponseDelaySeconds : 0f);
            while (Time.time - _trialStartedAt < NoTellTimeoutSeconds
                && (!_receivedTell || Time.time - _tellTime < responseWindowAfterTell)
                && _target != null
                && (!_target.IsDefeated || (_responseMode == 2 && _leftGroundAfterJumpInput
                    && (!_landingObserved || !_motor.IsGrounded))))
            {
                var now = Time.time;
                ObserveJumpInput(now);
                TrackMovementHeading(now);
                if (!_landingObserved && _leftGroundAfterJumpInput && _motor.IsGrounded
                    && now - _jumpInputTime > 0.12f)
                {
                    _landingObserved = true;
                    _landingTime = now;
                    _landingPosition = _motor.transform.position;
                    Debug.Log($"[ScrapMiteFairnessProbe] LANDING_OBSERVED t={_landingTime - _trialStartedAt:F3}s from trial start, {(_receivedTell ? _landingTime - _tellTime : -1f):F3}s after tell, {(_jumpInputObserved ? _landingTime - _jumpInputTime : -1f):F3}s after jump input, position={_landingPosition:F2}, targetDefeated={_target != null && _target.IsDefeated}.");
                }
                var keys = KeysForFrame(now);
                InputSystem.QueueStateEvent(_keyboard, keys);

                if (_responseMode == 0 && now - lastStrikeStateSampleAt >= 0.1f)
                {
                    lastStrikeStateSampleAt = now;
                    var baselineToPlayer = Vector3.ProjectOnPlane(
                        _motor.transform.position - _target.transform.position, Vector3.up).normalized;
                    var strikeForward = _target.AttackStrikeForwardForDiagnostics;
                    var strikeAngle = Vector3.Angle(strikeForward, baselineToPlayer);
                    Debug.Log($"[ScrapMiteFairnessProbe] BASELINE_WINDOW t={now - _tellTime:F3}s after tell, distance={FlatDistance(_motor.transform.position, _target.transform.position):F2}m, strikeActive={_target.IsAttackStrikeActive}, strikeWeight={_target.AttackStrokeWeightForDiagnostics:F2}, strokeElapsed={_target.AttackStrokeElapsedForDiagnostics:F2}s, strikeForward={strikeForward:F2}, playerAngleToStrike={strikeAngle:F1}deg, playerInvulnerable={_respawn.IsInvulnerable}, miteCooldown={_target.AttackContactCooldownRemainingForDiagnostics:F2}s, player={_motor.transform.position:F2}, mite={_target.transform.position:F2}.");
                }

                if (!_overlapObserved && now - lastOverlapSampleAt >= ContactSampleIntervalSeconds)
                {
                    lastOverlapSampleAt = now;
                    if (HasTriggerBoundsOverlap())
                    {
                        _overlapObserved = true;
                        _overlapTime = now;
                        _firstOverlapDistance = FlatDistance(_motor.transform.position, _target.transform.position);
                        _strikeActiveAtFirstOverlap = _target.IsAttackStrikeActive;
                        var playerToMite = Vector3.ProjectOnPlane(
                            _target.transform.position - _motor.transform.position, Vector3.up).normalized;
                        var overlapAngle = Vector3.Angle(_target.transform.forward, -playerToMite);
                        var overlapVelocityHeading = Vector3.ProjectOnPlane(_motor.PlanarVelocity, Vector3.up).normalized;
                        Debug.Log($"[ScrapMiteFairnessProbe] FIRST_TRIGGER_BOUNDS_OVERLAP t={_overlapTime - _trialStartedAt:F3}s distance={_firstOverlapDistance:F2}m grounded={_motor.IsGrounded} verticalVelocity={_motor.VerticalVelocity:F2} strikeActive={_strikeActiveAtFirstOverlap}, player={_motor.transform.position:F2}, mite={_target.transform.position:F2}, lateralTravel={_sidestepDistanceTravelled:F2}m, intendedWorldHeading={_sidestepWorldHeading:F2}, currentVelocityHeading={overlapVelocityHeading:F2}, playerAngleToMiteForward={overlapAngle:F1}deg.");
                    }
                }

                if (!_knockbackObserved && _respawn.KnockbackEventCountForDiagnostics > _initialKnockbackCount)
                {
                    _knockbackObserved = true;
                    _knockbackTime = now;
                    _knockbackDuringStrike = _target != null && _target.LastKnockbackWasDuringStrikeForDiagnostics;
                    _playerPositionAtKnockback = _motor.transform.position;
                    _mitePositionAtKnockback = _target != null ? _target.transform.position : Vector3.zero;
                    var toMiteAtHit = Vector3.ProjectOnPlane(
                        _mitePositionAtKnockback - _playerPositionAtKnockback, Vector3.up).normalized;
                    _playerAngleToMiteAtKnockback = _target != null
                        ? Vector3.Angle(_target.transform.forward, -toMiteAtHit)
                        : float.NaN;
                    var hitVelocityHeading = Vector3.ProjectOnPlane(_motor.PlanarVelocity, Vector3.up).normalized;
                    Debug.Log($"[ScrapMiteFairnessProbe] FIRST_KNOCKBACK t={_knockbackTime - _trialStartedAt:F3}s since trial / {(_receivedTell ? _knockbackTime - _tellTime : -1f):F3}s since tell, distance={FlatDistance(_motor.transform.position, _mitePositionAtKnockback):F2}m, player={_playerPositionAtKnockback:F2}, mite={_mitePositionAtKnockback:F2}, lateralTravel={_sidestepDistanceTravelled:F2}m, intendedWorldHeading={_sidestepWorldHeading:F2}, currentVelocityHeading={hitVelocityHeading:F2}, playerAngleToMiteForward={_playerAngleToMiteAtKnockback:F1}deg, targetMiteLastHitDuringStrike={_knockbackDuringStrike}, targetMiteStrikeActiveNow={_target != null && _target.IsAttackStrikeActive}, knockbackEvents={_respawn.KnockbackEventCountForDiagnostics}.");
                    _hitRecoveryCaptureRoutine = StartCoroutine(WaitForHitRecoveryCapture());
                }

                yield return null;
            }

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            _input.DebugClear();
            var finalTargetPosition = _target != null ? _target.transform.position : Vector3.zero;
            var finalPlayerPosition = _motor != null ? _motor.transform.position : Vector3.zero;
            var finalVelocity = _motor != null ? _motor.PlanarVelocity : Vector3.zero;
            var finalVerticalVelocity = _motor != null ? _motor.VerticalVelocity : 0f;
            var finalGrounded = _motor != null && _motor.IsGrounded;
            var defeated = _target != null && _target.IsDefeated;
            var finalDistance = _target != null && _motor != null
                ? FlatDistance(_motor.transform.position, _target.transform.position) : float.NaN;
            var targetPursuing = _target != null && _target.IsPursuingPlayerForDiagnostics;
            var tellElapsed = _receivedTell ? _tellTime - _trialStartedAt : -1f;
            var afterTell = _receivedTell ? Time.time - _tellTime : 0f;
            var jumpTravel = Vector3.ProjectOnPlane(finalPlayerPosition - _initialPlayerPosition, Vector3.up);
            var jumpHeadingAlignment = jumpTravel.sqrMagnitude > 0.01f && _jumpOverWorldHeading.sqrMagnitude > 0.01f
                ? Vector3.Dot(jumpTravel.normalized, _jumpOverWorldHeading.normalized) : float.NaN;
            var report = $"Synthetic characterization only; mode={_responseMode} ({ModeName(_responseMode)}), tellsSeen={_telegraphCount}, tellSeen={_receivedTell}, tellAt={tellElapsed:F3}s from trial start, tellDistance={_tellDistance:F2}m, responseQueued={_responseQueued}, responseAt={(_responseQueued ? _responseTime - _tellTime : -1f):F3}s after tell, jumpOverHeading={_jumpOverWorldHeading:F2}, jumpTravelAlignment={jumpHeadingAlignment:F2}, intendedWorldHeading={_sidestepWorldHeading:F2}, sidestepTravel={_sidestepDistanceTravelled:F2}m, sidestepClearedRange={_sidestepClearedRange}, jumpOverClearedRange={_jumpOverClearedRange}, firstOverlap={_overlapObserved}, overlapAt={(_overlapObserved && _receivedTell ? _overlapTime - _tellTime : -1f):F3}s, overlapDistance={_firstOverlapDistance:F2}m, overlapStrikeActive={_strikeActiveAtFirstOverlap}, knockback={_knockbackObserved}, targetMiteLastHitDuringStrike={_knockbackDuringStrike}, knockbackAt={(_knockbackObserved && _receivedTell ? _knockbackTime - _tellTime : -1f):F3}s after tell, playerAtHit={_playerPositionAtKnockback:F2}, miteAtHit={_mitePositionAtKnockback:F2}, playerAngleAtHit={_playerAngleToMiteAtKnockback:F1}deg, targetDefeated={defeated}, targetPursuingAtEnd={targetPursuing}, finalDistance={finalDistance:F2}m, finalGrounded={finalGrounded}, finalPlayer={finalPlayerPosition:F2}, finalTarget={finalTargetPosition:F2}, postTellDuration={afterTell:F2}s, support={_startSupport}. Other craft combat brains and colliders are isolated; target hit attribution uses Scrap Mite's own last-strike marker.";
            var completed = _receivedTell;
            Debug.Log($"[ScrapMiteFairnessProbe] {(completed ? "COMPLETE" : "INCOMPLETE")}: {report}");
            if (_hitRecoveryCaptureRoutine != null)
            {
                yield return _hitRecoveryCaptureRoutine;
            }
            Finish(completed, report);
        }

        private IEnumerator WaitForHitRecoveryCapture()
        {
            var realtimeDeadline = Time.realtimeSinceStartup + HitRecoveryCaptureBoundSeconds;
            var minimumSampleTime = _knockbackTime + HitRecoveryCaptureMinimumDelaySeconds;
            var recoveryPoseFound = false;
            var hitSeenDuringWindow = false;
            var groundedDuringHitWindow = false;
            var landDuringHitWindow = false;
            var hitLandOverlap = false;
            var landAfterHitWindow = false;
            var groundedAtLandAfterWindow = false;
            var firstLandAfterWindowAt = -1f;
            SplatMeshyAnimatorDriver animator = null;

            while (Time.realtimeSinceStartup < realtimeDeadline)
            {
                animator = _motor != null ? SplatMeshyAnimatorDriver.FindForPlayer(_motor.transform) : null;
                var hit = animator != null && animator.IsPlayingActionForDiagnostics("Base Layer.Hit");
                var land = animator != null && animator.IsPlayingActionForDiagnostics("Base Layer.Land");
                var locomotion = animator != null && animator.IsPlayingActionForDiagnostics("Base Layer.Locomotion");
                var elapsedSinceHit = Time.time - _knockbackTime;
                if (elapsedSinceHit <= HitReactionWindowSeconds)
                {
                    hitSeenDuringWindow |= hit;
                    if (_motor != null && _motor.IsGrounded)
                    {
                        groundedDuringHitWindow = true;
                    }
                    landDuringHitWindow |= land;
                    hitLandOverlap |= hit && land;
                }
                else if (land && !landAfterHitWindow)
                {
                    landAfterHitWindow = true;
                    groundedAtLandAfterWindow = _motor != null && _motor.IsGrounded;
                    firstLandAfterWindowAt = elapsedSinceHit;
                }

                if (Time.time >= minimumSampleTime && _motor != null && _motor.IsGrounded
                    && !hit && (land || locomotion))
                {
                    recoveryPoseFound = true;
                    break;
                }

                yield return null;
            }

            animator = _motor != null ? SplatMeshyAnimatorDriver.FindForPlayer(_motor.transform) : null;
            var stillHit = animator != null && animator.IsPlayingActionForDiagnostics("Base Layer.Hit");
            var inLand = animator != null && animator.IsPlayingActionForDiagnostics("Base Layer.Land");
            var inLocomotion = animator != null && animator.IsPlayingActionForDiagnostics("Base Layer.Locomotion");
            var distance = _target != null && _motor != null
                ? FlatDistance(_motor.transform.position, _target.transform.position) : float.NaN;
            Debug.Log($"[ScrapMiteFairnessProbe] HIT_RECOVERY_SAMPLE_READY recoveryPoseFound={recoveryPoseFound}, elapsedSinceHit={Time.time - _knockbackTime:F3}s, grounded={_motor != null && _motor.IsGrounded}, hit={stillHit}, land={inLand}, locomotion={inLocomotion}, clip={(animator != null ? animator.RuntimeClipNameForDiagnostics : "missing")}, hitSeenDuringWindow={hitSeenDuringWindow}, groundedDuringHitWindow={groundedDuringHitWindow}, landDuringHitWindow={landDuringHitWindow}, hitLandOverlap={hitLandOverlap}, landAfterHitWindow={landAfterHitWindow}, groundedAtLandAfterWindow={groundedAtLandAfterWindow}, firstLandAfterWindowAt={firstLandAfterWindowAt:F3}s, player={(_motor != null ? _motor.transform.position : Vector3.zero):F2}, mite={(_target != null ? _target.transform.position : Vector3.zero):F2}, distance={distance:F2}m.");
            _hitRecoveryCaptureReady = true;

            // Keep the isolated recovery sample available for the bounded grace
            // window so an Editor capture can observe it before state restoration.
            yield return new WaitForSecondsRealtime(HitRecoveryCaptureGraceSeconds);
        }

        private void OnTelegraphStarted()
        {
            if (_target == null || _motor == null) return;
            _telegraphCount++;
            if (_receivedTell)
            {
                Debug.Log($"[ScrapMiteFairnessProbe] REPEAT_TELL count={_telegraphCount}, t={Time.time - _tellTime:F3}s after first tell, distance={FlatDistance(_motor.transform.position, _target.transform.position):F2}m, player={_motor.transform.position:F2}, mite={_target.transform.position:F2}.");
                return;
            }
            _receivedTell = true;
            _tellTime = Time.time;
            _tellDistance = FlatDistance(_motor.transform.position, _target.transform.position);
            var right = Vector3.ProjectOnPlane(CameraRight(), Vector3.up);
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            right.Normalize();
            var awayFromMite = Vector3.ProjectOnPlane(_motor.transform.position - _target.transform.position, Vector3.up);
            var preferRight = awayFromMite.sqrMagnitude < 0.001f
                || Vector3.Dot(right, awayFromMite) >= 0f;
            var rightBlocked = IsSidePathBlocked(right, 2.5f, out var rightHit);
            var leftBlocked = IsSidePathBlocked(-right, 2.5f, out var leftHit);
            _sidestepWorldHeading = !rightBlocked && (leftBlocked || preferRight) ? right
                : !leftBlocked && (rightBlocked || !preferRight) ? -right
                : preferRight ? right : -right;
            var playerToMite = Vector3.ProjectOnPlane(
                _target.transform.position - _motor.transform.position, Vector3.up).normalized;
            var angleToMiteForward = Vector3.Angle(_target.transform.forward, -playerToMite);
            Debug.Log($"[ScrapMiteFairnessProbe] TELEGRAPH t={_tellTime - _trialStartedAt:F3}s from trial start, distance={_tellDistance:F2}m, player={_motor.transform.position:F2}, mite={_target.transform.position:F2}, miteForward={_target.transform.forward:F2}, playerAngleToMiteForward={angleToMiteForward:F1}deg, cameraRight={right:F2}, sidePathRight={(rightBlocked ? $"blocked:{rightHit.collider?.name}@{rightHit.distance:F2}m" : "clear")}, sidePathLeft={(leftBlocked ? $"blocked:{leftHit.collider?.name}@{leftHit.distance:F2}m" : "clear")}, intendedSidestepWorldHeading={_sidestepWorldHeading:F2}, grounded={_motor.IsGrounded}, verticalVelocity={_motor.VerticalVelocity:F2}, mode={_responseMode} ({ModeName(_responseMode)}). Synthetic response is scheduled after {TellResponseDelaySeconds:F2}s.");
        }

        private bool IsSidePathBlocked(Vector3 direction, float distance, out RaycastHit hit)
        {
            var bounds = _playerCollider.bounds;
            var radius = Mathf.Max(0.05f, _playerCollider.radius
                * Mathf.Max(_motor.transform.lossyScale.x, _motor.transform.lossyScale.z));
            var halfSegment = Mathf.Max(0f, bounds.extents.y - radius);
            var p1 = bounds.center + Vector3.up * halfSegment;
            var p2 = bounds.center - Vector3.up * halfSegment;
            return Physics.CapsuleCast(p1, p2, radius, direction, out hit, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.collider != null
                && !hit.collider.transform.IsChildOf(_motor.transform);
        }

        private string GetCurrentBlockingColliders()
        {
            var bounds = _playerCollider.bounds;
            var radius = Mathf.Max(0.05f, _playerCollider.radius
                * Mathf.Max(_motor.transform.lossyScale.x, _motor.transform.lossyScale.z));
            var halfSegment = Mathf.Max(0f, bounds.extents.y - radius);
            var overlaps = Physics.OverlapCapsule(bounds.center + Vector3.up * halfSegment,
                bounds.center - Vector3.up * halfSegment, radius + 0.03f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return string.Join("|", overlaps.Where(collider => collider != null
                    && !collider.transform.IsChildOf(_motor.transform))
                .Select(collider => collider.name).Distinct().Take(5));
        }

        private static bool IsCombatBrain(MonoBehaviour behaviour)
        {
            return behaviour is ScrapMite || behaviour is ScrapSpitter
                || behaviour is ScrapSpitProjectile || behaviour is ScrapFloater
                || behaviour is ScrapDoomOrb || behaviour is ScrapButtonBoltGuard
                || behaviour is ScrapStormSentinel || behaviour is ScrapRoller
                || behaviour is WorldBossExam;
        }


        private void ObserveJumpInput(float now)
        {
            // SplatInputReader executes before this default-order probe. QueueStateEvent
            // is therefore observed on the next frame through the real Player/Jump action.
            if (_jumpInputObserved || _input == null || !_input.JumpPressedThisFrame) return;
            _jumpInputObserved = true;
            _jumpInputTime = now;
            _jumpInputStartedOnGround = _groundedBeforeJumpPress;
            _jumpInputPostAirborne = _motor != null && !_motor.IsGrounded;
            _jumpInputPostVerticalVelocity = _motor != null ? _motor.VerticalVelocity : float.NaN;
            _leftGroundAfterJumpInput = _jumpInputStartedOnGround && _jumpInputPostAirborne
                && _jumpInputPostVerticalVelocity > 0.1f;
            Debug.Log($"[ScrapMiteFairnessProbe] JUMP_INPUT t={_jumpInputTime - _trialStartedAt:F3}s from trial start, {(_receivedTell ? _jumpInputTime - _tellTime : -1f):F3}s after tell, groundedBeforePress={_groundedBeforeJumpPress}, inputStartedGrounded={_jumpInputStartedOnGround}, postInputAirborne={_jumpInputPostAirborne}, postInputVerticalVelocity={_jumpInputPostVerticalVelocity:F2}, launchedByJumpInput={_leftGroundAfterJumpInput}.");
        }
        private KeyboardState KeysForFrame(float now)
        {
            if (!_receivedTell)
                return KeyboardToward(_target.transform.position, includeJump: false);

            var timeSinceTell = now - _tellTime;
            if (timeSinceTell < TellResponseDelaySeconds || _responseMode == 0)
                return new KeyboardState();
            if (!_responseQueued)
            {
                _responseQueued = true;
                _responseTime = now;
                _responseStartedAt = now;
                _groundedBeforeJumpPress = _motor.IsGrounded;
                if (_responseMode == 3)
                {
                    _sidestepResponseStart = _motor.transform.position;
                    _lastMovementSamplePosition = _sidestepResponseStart;
                    _lastMovementSampleAt = now;
                    Debug.Log($"[ScrapMiteFairnessProbe] SIDESTEP_START worldHeading={_sidestepWorldHeading:F2}, cameraRight={CameraRight():F2}, player={_sidestepResponseStart:F2}, mite={_target.transform.position:F2}, playerAngleToMite={Vector3.Angle(_target.transform.forward, _motor.transform.position - _target.transform.position):F1}deg.");
                }
                if (_responseMode == 2)
                {
                    _jumpOverWorldHeading = Vector3.ProjectOnPlane(
                        _target.transform.position - _motor.transform.position, Vector3.up).normalized;
                    Debug.Log($"[ScrapMiteFairnessProbe] JUMP_OVER_HEADING_LOCKED worldHeading={_jumpOverWorldHeading:F2}.");
                }
                Debug.Log($"[ScrapMiteFairnessProbe] RESPONSE_QUEUED mode={_responseMode} ({ModeName(_responseMode)}) t={_responseTime - _trialStartedAt:F3}s from trial start, {timeSinceTell:F3}s after tell, jumpOverHeading={_jumpOverWorldHeading:F2}.");
            }

            switch (_responseMode)
            {
                case 1:
                    return now - _responseStartedAt <= JumpInPlaceHoldSeconds
                        ? new KeyboardState(Key.Space)
                        : new KeyboardState();
                case 2:
                    if (_jumpInputObserved && _jumpInputStartedOnGround && _leftGroundAfterJumpInput
                        && _landingObserved && FlatDistance(_motor.transform.position, _target.transform.position)
                            >= SidestepClearanceDistanceMeters)
                    {
                        if (!_jumpOverClearedRange)
                        {
                            _jumpOverClearedRange = true;
                            Debug.Log($"[ScrapMiteFairnessProbe] JUMP_OVER_CLEARED_RANGE t={now - _tellTime:F3}s after tell, distance={FlatDistance(_motor.transform.position, _target.transform.position):F2}m, player={_motor.transform.position:F2}, mite={_target.transform.position:F2}.");
                        }
                        return new KeyboardState();
                    }
                    return KeyboardAlongWorldDirection(_jumpOverWorldHeading,
                        includeJump: !_jumpInputObserved || !_leftGroundAfterJumpInput);
                case 3:
                    if (_sidestepClearedRange || now - _responseStartedAt > ResponseWindowSeconds)
                    {
                        _input.DebugSetMove(Vector2.zero);
                        return new KeyboardState();
                    }

                    if (FlatDistance(_motor.transform.position, _target.transform.position)
                        >= SidestepClearanceDistanceMeters)
                    {
                        _sidestepClearedRange = true;
                        _input.DebugSetMove(Vector2.zero);
                        Debug.Log($"[ScrapMiteFairnessProbe] SIDESTEP_CLEARED_RANGE t={now - _tellTime:F3}s after tell, distance={FlatDistance(_motor.transform.position, _target.transform.position):F2}m, travel={_sidestepDistanceTravelled:F2}m, player={_motor.transform.position:F2}, mite={_target.transform.position:F2}, heading={_sidestepWorldHeading:F2}.");
                        return new KeyboardState();
                    }

                    _input.DebugSetMove(WorldDirectionToInput(_sidestepWorldHeading));
                    return new KeyboardState();
                default:
                    return new KeyboardState();
            }
        }

        private KeyboardState KeyboardToward(Vector3 target, bool includeJump)
        {
            var desired = target - _motor.transform.position;
            desired.y = 0f;
            var cameraTransform = Camera.main != null ? Camera.main.transform : null;
            var forward = cameraTransform != null ? cameraTransform.forward : _motor.transform.forward;
            var right = cameraTransform != null ? cameraTransform.right : _motor.transform.right;
            forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            right = Vector3.ProjectOnPlane(right, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            var move = desired.sqrMagnitude > 0.001f
                ? new Vector2(Vector3.Dot(desired.normalized, right), Vector3.Dot(desired.normalized, forward))
                : Vector2.zero;
            var keys = new System.Collections.Generic.List<Key>(3);
            if (move.y >= 0.35f) keys.Add(Key.W);
            else if (move.y <= -0.35f) keys.Add(Key.S);
            if (move.x >= 0.35f) keys.Add(Key.D);
            else if (move.x <= -0.35f) keys.Add(Key.A);
            if (includeJump) keys.Add(Key.Space);
            return new KeyboardState(keys.ToArray());
        }

        private KeyboardState KeyboardAlongWorldDirection(Vector3 direction, bool includeJump)
        {
            var move = WorldDirectionToInput(direction);
            var keys = new System.Collections.Generic.List<Key>(3);
            if (move.y >= 0.35f) keys.Add(Key.W);
            else if (move.y <= -0.35f) keys.Add(Key.S);
            if (move.x >= 0.35f) keys.Add(Key.D);
            else if (move.x <= -0.35f) keys.Add(Key.A);
            if (includeJump) keys.Add(Key.Space);
            return new KeyboardState(keys.ToArray());
        }

        private Vector2 WorldDirectionToInput(Vector3 worldDirection)
        {
            var cameraTransform = Camera.main != null ? Camera.main.transform : null;
            var forward = cameraTransform != null ? cameraTransform.forward : _motor.transform.forward;
            var right = cameraTransform != null ? cameraTransform.right : _motor.transform.right;
            forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            right = Vector3.ProjectOnPlane(right, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            var direction = Vector3.ProjectOnPlane(worldDirection, Vector3.up).normalized;
            return Vector2.ClampMagnitude(new Vector2(
                Vector3.Dot(direction, right), Vector3.Dot(direction, forward)), 1f);
        }

        private void TrackMovementHeading(float now)
        {
            if (_responseMode != 3 || !_responseQueued || _input == null) return;
            var playerPosition = _motor.transform.position;
            var step = Vector3.ProjectOnPlane(playerPosition - _lastMovementSamplePosition, Vector3.up);
            _sidestepDistanceTravelled += step.magnitude;
            _lastMovementSamplePosition = playerPosition;
            if (step.sqrMagnitude > 0.0001f)
            {
                _lastPlayerMotionAt = now;
                _sidestepStallLogged = false;
            }
            else if (!_sidestepStallLogged && now - _lastPlayerMotionAt >= 0.25f)
            {
                _sidestepStallLogged = true;
                Debug.Log($"[ScrapMiteFairnessProbe] SIDESTEP_STALLED t={now - _tellTime:F3}s after tell, player={playerPosition:F2}, collisionFlags={_playerCollider.collisionFlags}, blockers={GetCurrentBlockingColliders()}, travelled={_sidestepDistanceTravelled:F2}m, range={FlatDistance(playerPosition, _target.transform.position):F2}m.");
            }
            if (now - _lastMovementSampleAt < 0.25f) return;
            _lastMovementSampleAt = now;
            var velocityHeading = Vector3.ProjectOnPlane(_motor.PlanarVelocity, Vector3.up).normalized;
            var playerToMite = Vector3.ProjectOnPlane(
                _target.transform.position - playerPosition, Vector3.up).normalized;
            var angleToMiteForward = Vector3.Angle(_target.transform.forward, -playerToMite);
            Debug.Log($"[ScrapMiteFairnessProbe] SIDESTEP_SAMPLE t={now - _tellTime:F3}s after tell, travelled={_sidestepDistanceTravelled:F2}m, worldHeading={velocityHeading:F2}, intendedHeading={_sidestepWorldHeading:F2}, headingDot={Vector3.Dot(velocityHeading, _sidestepWorldHeading):F2}, player={playerPosition:F2}, mite={_target.transform.position:F2}, range={FlatDistance(playerPosition, _target.transform.position):F2}m, playerAngleToMiteForward={angleToMiteForward:F1}deg.");
        }

        private bool HasTriggerBoundsOverlap()
        {
            if (_playerCollider == null || !_playerCollider.enabled || _targetTriggerColliders == null)
                return false;
            var playerBounds = _playerCollider.bounds;
            foreach (var miteCollider in _targetTriggerColliders)
            {
                if (miteCollider != null && miteCollider.enabled && playerBounds.Intersects(miteCollider.bounds))
                    return true;
            }
            return false;
        }

        private Vector3 CameraRight()
        {
            var cameraTransform = Camera.main != null ? Camera.main.transform : null;
            return cameraTransform != null ? cameraTransform.right : transform.right;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private static string ModeName(int mode)
        {
            switch (mode)
            {
                case 1: return "jump-in-place";
                case 2: return "jump-over";
                case 3: return "sustained-lateral-evade";
                default: return "baseline";
            }
        }

        private void Finish(bool completed, string report)
        {
            if (_finished) return;
            _finished = true;
            Cleanup();
            ArrivalPlayModeSmokeBridge.NotifyFinished(completed, report);
        }

        private void Cleanup()
        {
            if (_restored) return;
            _restored = true;
            GameEvents.ScrapMiteTelegraphStarted -= OnTelegraphStarted;
            if (_input != null) _input.DebugClear();
            if (_keyboard != null && _keyboard.added)
            {
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
                InputSystem.RemoveDevice(_keyboard);
            }
            if (_playerCollider != null) _playerCollider.enabled = _controllerWasEnabled;
            foreach (var other in _otherCombatBrains)
            {
                if (other.Mite != null) other.Mite.enabled = other.WasEnabled;
                if (other.Colliders == null || other.ColliderEnabled == null) continue;
                for (var i = 0; i < other.Colliders.Length && i < other.ColliderEnabled.Length; i++)
                {
                    if (other.Colliders[i] != null) other.Colliders[i].enabled = other.ColliderEnabled[i];
                }
            }
        }

        private void OnDisable() => Cleanup();
        private void OnDestroy() => Cleanup();
    }
}
#endif
