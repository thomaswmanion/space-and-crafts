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
        private const float TellResponseDelaySeconds = 0.15f;
        private const float JumpInPlaceHoldSeconds = 0.18f;
        private const float ResponseWindowSeconds = 2.5f;
        private const float NoTellTimeoutSeconds = 8f;
        private const float ContactSampleIntervalSeconds = 0.02f;

        private sealed class BehaviourState
        {
            public ScrapMite Mite;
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
        private bool _overlapObserved;
        private bool _knockbackObserved;
        private float _tellTime = -1f;
        private float _tellDistance = float.NaN;
        private float _responseTime = -1f;
        private float _jumpInputTime = -1f;
        private float _overlapTime = -1f;
        private float _knockbackTime = -1f;
        private float _trialStartedAt;
        private float _responseStartedAt;
        private float _firstOverlapDistance = float.NaN;
        private int _initialKnockbackCount;
        private Vector3 _initialPlayerPosition;
        private Key _sidestepKey = Key.D;
        private string _startSupport = "none";

        private SplatMotor _motor;
        private SplatInputReader _input;
        private PlayerRespawn _respawn;
        private CharacterController _playerCollider;
        private ScrapMite _target;
        private Collider[] _targetTriggerColliders;
        private Keyboard _keyboard;
        private BehaviourState[] _otherMites = System.Array.Empty<BehaviourState>();
        private bool _controllerWasEnabled;

        /// <summary>0=baseline, 1=jump in place, 2=jump over, 3=sidestep.</summary>
        public int ResponseMode => _responseMode;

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
            _otherMites = mites.Where(mite => mite != null && mite != _target).Select(mite => new BehaviourState
            {
                Mite = mite,
                WasEnabled = mite.enabled,
                Colliders = mite.GetComponentsInChildren<Collider>(true),
                ColliderEnabled = mite.GetComponentsInChildren<Collider>(true).Select(collider => collider != null && collider.enabled).ToArray()
            }).ToArray();
            foreach (var other in _otherMites)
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
            var candidate = _target.transform.position + away * StageDistanceMeters;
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
            Debug.Log($"[ScrapMiteFairnessProbe] START synthetic characterization only: mode={_responseMode} ({ModeName(_responseMode)}), player={_initialPlayerPosition:F2}, target={_target.transform.position:F2}, flatDistance={FlatDistance(_motor.transform.position, _target.transform.position):F2}m, support={_startSupport}, otherMitesIsolated={_otherMites.Length} (behaviours and colliders). No human acceptance is implied.");

            var lastOverlapSampleAt = -1f;
            var responseWindowAfterTell = ResponseWindowSeconds
                + (_responseMode == 3 ? TellResponseDelaySeconds : 0f);
            while (Time.time - _trialStartedAt < NoTellTimeoutSeconds
                && (!_receivedTell || Time.time - _tellTime < responseWindowAfterTell)
                && _target != null && !_target.IsDefeated)
            {
                var now = Time.time;
                ObserveJumpInput(now);
                var keys = KeysForFrame(now);
                InputSystem.QueueStateEvent(_keyboard, keys);

                if (!_overlapObserved && now - lastOverlapSampleAt >= ContactSampleIntervalSeconds)
                {
                    lastOverlapSampleAt = now;
                    if (HasTriggerBoundsOverlap())
                    {
                        _overlapObserved = true;
                        _overlapTime = now;
                        _firstOverlapDistance = FlatDistance(_motor.transform.position, _target.transform.position);
                        Debug.Log($"[ScrapMiteFairnessProbe] FIRST_TRIGGER_BOUNDS_OVERLAP t={_overlapTime - _trialStartedAt:F3}s distance={_firstOverlapDistance:F2}m grounded={_motor.IsGrounded} verticalVelocity={_motor.VerticalVelocity:F2}.");
                    }
                }

                if (!_knockbackObserved && _respawn.KnockbackEventCountForDiagnostics > _initialKnockbackCount)
                {
                    _knockbackObserved = true;
                    _knockbackTime = now;
                    Debug.Log($"[ScrapMiteFairnessProbe] FIRST_KNOCKBACK t={_knockbackTime - _trialStartedAt:F3}s since trial / {(_receivedTell ? _knockbackTime - _tellTime : -1f):F3}s since tell, distance={FlatDistance(_motor.transform.position, _target.transform.position):F2}m, events={_respawn.KnockbackEventCountForDiagnostics}.");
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
            var report = $"Synthetic characterization only; mode={_responseMode} ({ModeName(_responseMode)}), tellSeen={_receivedTell}, tellAt={tellElapsed:F3}s from trial start, tellDistance={_tellDistance:F2}m, responseQueued={_responseQueued}, responseAt={(_responseQueued ? _responseTime - _tellTime : -1f):F3}s after tell, jumpInputObserved={_jumpInputObserved}, jumpInputAt={(_jumpInputObserved && _receivedTell ? _jumpInputTime - _tellTime : -1f):F3}s after tell, groundedBeforeJumpPress={_groundedBeforeJumpPress}, jumpInputStartedGrounded={_jumpInputStartedOnGround}, jumpInputPostAirborne={_jumpInputPostAirborne}, jumpInputPostVerticalVelocity={_jumpInputPostVerticalVelocity:F2}, leftGroundAfterJumpInput={_leftGroundAfterJumpInput}, triggerBoundsOverlap={_overlapObserved}, overlapAt={(_overlapObserved && _receivedTell ? _overlapTime - _tellTime : -1f):F3}s after tell, overlapDistance={_firstOverlapDistance:F2}m, knockback={_knockbackObserved}, knockbackAt={(_knockbackObserved && _receivedTell ? _knockbackTime - _tellTime : -1f):F3}s after tell, knockbackCount={_respawn.KnockbackEventCountForDiagnostics}/{_initialKnockbackCount}, targetDefeated={defeated}, targetPursuingAtEnd={targetPursuing}, finalDistance={finalDistance:F2}m, finalGrounded={finalGrounded}, finalPlanarVelocity={finalVelocity:F2}, finalVerticalVelocity={finalVerticalVelocity:F2}, finalPlayer={finalPlayerPosition:F2}, finalTarget={finalTargetPosition:F2}, postTellDuration={afterTell:F2}s, support={_startSupport}. Trigger overlap uses collider bounds as an approximate marker, not a physics callback timestamp.";
            var completed = _receivedTell;
            Debug.Log($"[ScrapMiteFairnessProbe] {(completed ? "COMPLETE" : "INCOMPLETE")}: {report}");
            Finish(completed, report);
        }

        private void OnTelegraphStarted()
        {
            if (_receivedTell || _target == null || _motor == null) return;
            _receivedTell = true;
            _tellTime = Time.time;
            _tellDistance = FlatDistance(_motor.transform.position, _target.transform.position);
            var right = Vector3.ProjectOnPlane(CameraRight(), Vector3.up);
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            right.Normalize();
            var awayFromMite = Vector3.ProjectOnPlane(_motor.transform.position - _target.transform.position, Vector3.up);
            _sidestepKey = awayFromMite.sqrMagnitude < 0.001f || Vector3.Dot(right, awayFromMite) >= 0f
                ? Key.D : Key.A;
            Debug.Log($"[ScrapMiteFairnessProbe] TELEGRAPH t={_tellTime - _trialStartedAt:F3}s from trial start, distance={_tellDistance:F2}m, player={_motor.transform.position:F2}, mite={_target.transform.position:F2}, grounded={_motor.IsGrounded}, verticalVelocity={_motor.VerticalVelocity:F2}, mode={_responseMode} ({ModeName(_responseMode)}). Synthetic response is scheduled after {TellResponseDelaySeconds:F2}s.");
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
                Debug.Log($"[ScrapMiteFairnessProbe] RESPONSE_QUEUED mode={_responseMode} ({ModeName(_responseMode)}) t={_responseTime - _trialStartedAt:F3}s from trial start, {timeSinceTell:F3}s after tell.");
            }

            switch (_responseMode)
            {
                case 1:
                    return now - _responseStartedAt <= JumpInPlaceHoldSeconds
                        ? new KeyboardState(Key.Space)
                        : new KeyboardState();
                case 2:
                    if (_motor.IsGrounded && _jumpInputObserved && _jumpInputStartedOnGround && _leftGroundAfterJumpInput && now - _responseStartedAt > 0.12f)
                        return new KeyboardState();
                    return KeyboardToward(_target.transform.position, includeJump: true);
                case 3:
                    return now - _responseStartedAt <= ResponseWindowSeconds
                        ? new KeyboardState(_sidestepKey)
                        : new KeyboardState();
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
            foreach (var other in _otherMites)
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
