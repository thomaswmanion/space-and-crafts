using SpaceAndCrafts.Art;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Core;
using UnityEngine;

namespace SpaceAndCrafts.Player
{
    /// <summary>
    /// Animation and grounding driver for Splat's authored Generic rig
    /// (Splat_Hero_Odyssey and legacy Meshy fallback). Drives locomotion blending,
    /// jump/land/reaction states, slope/skid polish, and exact sole-to-ground seating.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SplatMeshyAnimatorDriver : MonoBehaviour
    {
        private static readonly int MoveSpeedId = Animator.StringToHash("MoveSpeed");
        private static readonly int JumpId = Animator.StringToHash("Jump");
        private static readonly int LandId = Animator.StringToHash("Land");
        private static readonly int VictoryId = Animator.StringToHash("Victory");
        private static readonly int PersonalityTriggerId = Animator.StringToHash("Personality");
        private static readonly int PersonalityIdleId = Animator.StringToHash("PersonalityIdle");
        private static readonly int PickupId = Animator.StringToHash("Pickup");
        private static readonly int DodgeId = Animator.StringToHash("Dodge");
        private static readonly int AirAttackId = Animator.StringToHash("AirAttack");
        private static readonly int RunJumpRollId = Animator.StringToHash("RunJumpRoll");
        private static readonly int HitId = Animator.StringToHash("Hit");
        private static readonly int UseInventionId = Animator.StringToHash("UseInvention");
        private static readonly int DiscoveryId = Animator.StringToHash("Discover");
        private static readonly int ListenId = Animator.StringToHash("Listen");
        private static readonly int OopsId = Animator.StringToHash("Oops");
        private static readonly int JumpStateId = Animator.StringToHash("Base Layer.Jump");
        private static readonly int HitStateId = Animator.StringToHash("Base Layer.Hit");
        private static readonly int PersonalityStateId = Animator.StringToHash("Base Layer.Personality");
        private static readonly int LocomotionStateId = Animator.StringToHash("Base Layer.Locomotion");
        private static readonly int LandStateId = Animator.StringToHash("Base Layer.Land");
        private const float GroundedJumpRecoveryDelay = 0.6f;
        private const float HitLeanDurationSeconds = 0.30f;
        private const float HitLeanSideDegrees = 10f;
        private const float HitLeanForwardDegrees = 7f;

        [SerializeField] private Animator animator;
        [SerializeField] private SplatMotor motor;
        [Tooltip("Measured ground speed at which the authored Walk clip reaches full weight in the Idle/Walk/Run blend tree.")]
        [SerializeField, Min(0.01f)] private float fullWalkSpeed = 1.6f;
        [SerializeField, Min(0.01f)] private float fullRunSpeed = 7.75f;
        [SerializeField, Min(0f)] private float speedDampTime = 0.10f;
        [SerializeField, Min(0f)] private float groundedSoleInset = 0.004f;
        [SerializeField, Min(0.01f)] private float maxGroundCorrection = 0.22f;
        [Tooltip("Downward-speed threshold for the active Odyssey rig's landing brace.")]
        [SerializeField, Min(0.01f)] private float descentPoseStartSpeed = 0.5f;
        [SerializeField, Min(0.02f)] private float descentPoseFullSpeed = 14f;
        [SerializeField, Range(0f, 20f)] private float descentBodyPitchDegrees = 10f;
        [SerializeField, Range(0f, 30f)] private float descentArmReachDegrees = 21f;
        [SerializeField, Range(0f, 20f)] private float descentArmSplayDegrees = 17f;
        [SerializeField, Min(0.01f)] private float descentPoseResponse = 14f;

        private bool _hasGroundedState;
        private bool _releasingPersonalityBlend;
        private bool _wasGrounded;
        private bool _fallPoseFallbackActive;
        private bool _landedDuringHitReaction;
        private bool _motorEventsBound;
        private float _hitReactionUntil;
        private float _hitLeanStartedAt = -1f;
        private Vector3 _hitLeanDirectionLocal;
        private bool _preferInventionActionOnNextLaunch;
        private bool _inventionLaunchActive;
        private float _craftedTakeoffAt = -1f;
        private SplatInputReader _waterInput;
        private float _waterAimBlend;
        private float _wallKickPose;
        public float WaterAimBlendForDiagnostics => _waterAimBlend;
        private bool _isOdysseyRig;
        private float _restLocalY;
        private bool _hasRestLocalY;
        private float _stableSoleCorrection;
        private bool _hasStableSoleCorrection;
        private Transform[] _animatedTransforms = System.Array.Empty<Transform>();
        private Vector3[] _restScales = System.Array.Empty<Vector3>();
        private SkinnedMeshRenderer[] _skinnedRenderers = System.Array.Empty<SkinnedMeshRenderer>();
        private SpaceAndCrafts.Art.SplatBootSurface _bootSurface;
        private Transform _idleHead;
        private Transform _idleLeftArm;
        private Transform _idleRightArm;
        private Transform _leftHand, _rightHand;
        public float LeftIdleArmDownForDiagnostics => ArmDown(_idleLeftArm, _leftHand);
        public float RightIdleArmDownForDiagnostics => ArmDown(_idleRightArm, _rightHand);
        private static float ArmDown(Transform arm, Transform hand)
        {
            if (arm == null || hand == null) return 0f;
            return Vector3.Dot((hand.position - arm.position).normalized, Vector3.down);
        }
        private Transform _odysseyBody;
        private Quaternion _bodyBeforeOverlay, _leftBeforeOverlay, _rightBeforeOverlay, _headBeforeOverlay;
        private bool _overlayCaptured;
        private float _travelPitch, _travelRoll;
        private Vector3 _previousPlanarVelocity, _accelerationPose;
        public float AccelerationPoseForDiagnostics => _accelerationPose.magnitude;
        private bool _hasPlanarVelocity;
        private float _turnYaw, _turnBank;
        private float _brakePose;
        public float BrakePoseForDiagnostics => _brakePose;
        private float _turnBalanceWeight;
        private float _ascentReach;
        private float _previousFacingYaw;
        private bool _hasFacingYaw;
        private Transform _odysseyCap;
        private Transform _odysseyEyeL;
        private Transform _odysseyEyeR;
        private float _idleLifeWeight;
        private float _idleSettledTime;
        private float _landingPoseAt = -1f;
        private float _landingPoseStrength;
        private Vector3 _landingTravel;
        private float CurrentLandingPoseWeight
        {
            get
            {
                float age = Time.time - _landingPoseAt;
                if (_landingPoseAt < 0f || motor == null || !motor.IsGrounded || age >= 0.24f
                    || Time.time < _hitReactionUntil || motor.IsGroundPounding) return 0f;
                // Ease into contact over a short beat, then release more slowly.
                // The previous power curve had an unbounded initial slope and
                // could snap to a deep brace on the first rendered frame.
                float attack = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 0.045f));
                float release = 1f - Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01((age - 0.045f) / 0.195f));
                return attack * release * _landingPoseStrength;
            }
        }
        public float LandingPoseStrengthForDiagnostics => CurrentLandingPoseWeight;
        public float LandingPoseAtForDiagnostics => _landingPoseAt;
        public float TurnBankForDiagnostics => _turnBank;
        public float TravelPitchForDiagnostics => _travelPitch;
        private float _lastDescentSpeed;
        private Vector3 _smoothedLocalTravel;
        private float _locomotionSpeed;
        private bool _locomotionMoving;
        private float _descentPoseWeight;
        private float _skidLeanAngle;
        private Quaternion _slopeTilt = Quaternion.identity;
        private string _reactionPoseKind = string.Empty;
        private float _reactionPoseStartedAt;
        private RuntimeAnimatorController _parameterController;
        private AnimatorControllerParameter[] _cachedParameters = System.Array.Empty<AnimatorControllerParameter>();
        private bool _retriedEmptyParameterCache;
        private float _groundedSince = -1f;
        public float IdleLifeWeightForDiagnostics => _idleLifeWeight;
        public float DescentPoseWeightForDiagnostics => _descentPoseWeight;
        public string ReactionPoseKindForDiagnostics => _reactionPoseKind;
        public string RuntimeControllerNameForDiagnostics => animator != null
            ? animator.runtimeAnimatorController?.name ?? "missing"
            : "missing Animator";
        public string RuntimeClipNameForDiagnostics
        {
            get
            {
                if (animator == null) return "missing Animator";
                var clips = animator.GetCurrentAnimatorClipInfo(0);
                return clips.Length > 0 && clips[0].clip != null ? clips[0].clip.name : "no current clip";
            }
        }
        /// <summary>
        /// Whether this driver's Animator is enabled on an active object. Resolve the
        /// driver with FindForPlayer first so captures do not read the hidden rig.
        /// </summary>
        public bool RuntimeAnimatorActiveForDiagnostics => animator != null
            && animator.isActiveAndEnabled
            && animator.gameObject.activeInHierarchy
            && animator.runtimeAnimatorController != null;
        public EntityId RuntimeAnimatorInstanceIdForDiagnostics => animator != null ? animator.GetEntityId() : default;
        public int RuntimeStateFullPathHashForDiagnostics => RuntimeAnimatorActiveForDiagnostics
            ? animator.GetCurrentAnimatorStateInfo(0).fullPathHash
            : 0;
        public float RuntimeStateNormalizedTimeForDiagnostics => RuntimeAnimatorActiveForDiagnostics
            ? animator.GetCurrentAnimatorStateInfo(0).normalizedTime
            : 0f;
        public bool RuntimeAnimatorIsTransitioningForDiagnostics => RuntimeAnimatorActiveForDiagnostics
            && animator.IsInTransition(0);
        public int RuntimeNextStateFullPathHashForDiagnostics => RuntimeAnimatorIsTransitioningForDiagnostics
            ? animator.GetNextAnimatorStateInfo(0).fullPathHash
            : 0;
        public bool HasMoveSpeedParameterForDiagnostics => RuntimeAnimatorActiveForDiagnostics
            && HasParameter(MoveSpeedId, AnimatorControllerParameterType.Float);
        public float RuntimeMoveSpeedForDiagnostics => HasMoveSpeedParameterForDiagnostics
            ? animator.GetFloat(MoveSpeedId)
            : -1f;
        public bool HasTriggerForDiagnostics(string name) =>
            HasParameter(Animator.StringToHash(name), AnimatorControllerParameterType.Trigger);
        public bool IsPlayingActionForDiagnostics(string stateName)
        {
            if (animator == null || animator.runtimeAnimatorController == null || string.IsNullOrWhiteSpace(stateName))
                return false;
            var current = animator.GetCurrentAnimatorStateInfo(0);
            if (current.IsName(stateName)) return true;
            return animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName(stateName);
        }

        public static SplatMeshyAnimatorDriver FindForPlayer(Transform playerRoot)
        {
            if (playerRoot == null) return null;
            var selectedVisual = SplatMeshyVisualMode.ResolveVisual(playerRoot);
            if (selectedVisual == null) return null;
            var candidates = selectedVisual.GetComponentsInChildren<SplatMeshyAnimatorDriver>(true);
            for (var i = 0; i < candidates.Length; i++)
            {
                var candidate = candidates[i];
                if (candidate != null && candidate.isActiveAndEnabled
                    && (candidate.transform == selectedVisual || candidate.transform.IsChildOf(selectedVisual)))
                    return candidate;
            }
            return null;
        }
        public bool IdleHeadBoundForDiagnostics => _idleHead != null;
        public bool IdleLeftArmBoundForDiagnostics => _idleLeftArm != null;
        public bool IdleRightArmBoundForDiagnostics => _idleRightArm != null;
        public Vector3 IdleHeadEulerForDiagnostics => _idleHead != null ? _idleHead.localRotation.eulerAngles : Vector3.zero;
        public Vector3 IdleLeftArmEulerForDiagnostics => _idleLeftArm != null ? _idleLeftArm.localRotation.eulerAngles : Vector3.zero;
        public Vector3 IdleRightArmEulerForDiagnostics => _idleRightArm != null ? _idleRightArm.localRotation.eulerAngles : Vector3.zero;

        private void Awake()
        {
            if (!_hasRestLocalY)
            {
                _restLocalY = transform.localPosition.y;
                _hasRestLocalY = true;
            }
            CacheAnimator();
            CacheRestScales();
            BindMotor();
        }

        private void OnEnable()
        {
            if (!_hasRestLocalY)
            {
                _restLocalY = transform.localPosition.y;
                _hasRestLocalY = true;
            }
            CacheAnimator();
            CacheRestScales();
            BindMotor();
            GameEvents.LevelCompleted += HandleLevelCompleted;
            GameEvents.GatewaySignalReceived += HandleGatewaySignalReceived;
            GameEvents.SecretWonderClaimed += HandleSecretWonderClaimed;
            GameEvents.BuildRefused += HandleBuildRefused;
        }

        private void LateUpdate()
        {
            if (_isOdysseyRig && _odysseyBody != null)
            {
                _bodyBeforeOverlay = _odysseyBody.localRotation;
                if (_idleHead != null) _headBeforeOverlay = _idleHead.localRotation;
                if (_idleLeftArm != null) _leftBeforeOverlay = _idleLeftArm.localRotation;
                if (_idleRightArm != null) _rightBeforeOverlay = _idleRightArm.localRotation;
                _overlayCaptured = true;
            }
            if (!_isOdysseyRig)
            {
                // Legacy Meshy clips can contain unwanted animated scale channels.
                // Preserve their bind scales; our authored Odyssey rig intentionally
                // animates EyeL/EyeR blinks, Discover widen, Victory squint, and Land squash!
                for (var i = 0; i < _animatedTransforms.Length; i++)
                {
                    var target = _animatedTransforms[i];
                    if (target != null)
                    {
                        target.localScale = _restScales[i];
                    }
                }
            }

            ApplyGroundedIdleLife();
            ApplyReactionPose();
            ApplyDirectionalHitLean();
            ApplySlopeAndSkidPolish();
            ApplyDescentBrace();
            ApplyOrdinaryAscentPose();
            ApplyCraftedTakeoffPose();
            ApplyTravelAndLandingPose();
            ApplyWaterAimPose();
            ApplyWallKickPose();
            SeatVisualOnGround();
        }

        private void ApplyWallKickPose()
        {
            if (!_isOdysseyRig || motor == null) return;
            float target = motor.IsWallKicking ? 1f : 0f;
            _wallKickPose = Mathf.MoveTowards(_wallKickPose, target,
                Time.deltaTime * (target > _wallKickPose ? 18f : 7f));
            if (_wallKickPose <= 0f) return;
            // Tuck away from the wall and spread the arms for balance.
            // Joint rotations leave the skinned silhouette and sole scale intact.
            if (_odysseyBody != null)
                _odysseyBody.localRotation *= Quaternion.Euler(-12f * _wallKickPose, 0f, 0f);
            if (_idleHead != null)
                _idleHead.localRotation *= Quaternion.Euler(7f * _wallKickPose, 0f, 0f);
            if (_idleLeftArm != null)
                _idleLeftArm.localRotation *= Quaternion.Euler(-12f * _wallKickPose, 0f, 20f * _wallKickPose);
            if (_idleRightArm != null)
                _idleRightArm.localRotation *= Quaternion.Euler(-12f * _wallKickPose, 0f, -20f * _wallKickPose);
        }

        private void ApplyWaterAimPose()
        {
            if (!_isOdysseyRig || motor == null) return;
            if (_waterInput == null) _waterInput = motor.GetComponent<SplatInputReader>();
            float target = _waterInput != null && _waterInput.WaterGunHeld ? 1f : 0f;
            _waterAimBlend = Mathf.MoveTowards(_waterAimBlend, target,
                Time.deltaTime * (target > _waterAimBlend ? 10f : 7f));
            if (_waterAimBlend <= 0f) return;
            // Keep the tool-bearing arm forward while the authored legs continue
            // locomotion. The body counterbalances actual lateral movement.
            float strafe = Mathf.Clamp(Vector3.Dot(motor.PlanarVelocity, transform.right) / 7.75f, -1f, 1f);
            if (_odysseyBody != null)
                _odysseyBody.localRotation *= Quaternion.Euler(3f * _waterAimBlend, 0f,
                    -5f * strafe * _waterAimBlend);
            if (_idleRightArm != null && _rightHand != null)
            {
                var direction = _rightHand.position - _idleRightArm.position;
                var forward = (transform.forward + transform.right * .25f + Vector3.down * .22f).normalized;
                if (direction.sqrMagnitude > .0001f)
                {
                    var aimed = Quaternion.FromToRotation(direction, forward) * _idleRightArm.rotation;
                    _idleRightArm.rotation = Quaternion.Slerp(_idleRightArm.rotation, aimed, _waterAimBlend * .8f);
                }
            }
        }

        private void RestorePoseOverlay()
        {
            if (!_overlayCaptured) return;
            if (_odysseyBody != null) _odysseyBody.localRotation = _bodyBeforeOverlay;
            if (_idleHead != null) _idleHead.localRotation = _headBeforeOverlay;
            if (_idleLeftArm != null) _idleLeftArm.localRotation = _leftBeforeOverlay;
            if (_idleRightArm != null) _idleRightArm.localRotation = _rightBeforeOverlay;
            _overlayCaptured = false;
        }

        private void OnDisable()
        {
            _waterAimBlend = 0f;
            _wallKickPose = 0f;
            _hasStableSoleCorrection = false;
            RestorePoseOverlay();
            _hasFacingYaw = false;
            _turnYaw = _turnBank = _turnBalanceWeight = _ascentReach = _brakePose = 0f;
            _travelPitch = _travelRoll = 0f;
            _previousPlanarVelocity = _accelerationPose = Vector3.zero;
            _hasPlanarVelocity = false;
            _smoothedLocalTravel = Vector3.zero;
            _locomotionSpeed = 0f;
            _locomotionMoving = false;
            GameEvents.LevelCompleted -= HandleLevelCompleted;
            GameEvents.GatewaySignalReceived -= HandleGatewaySignalReceived;
            GameEvents.SecretWonderClaimed -= HandleSecretWonderClaimed;
            GameEvents.BuildRefused -= HandleBuildRefused;
            UnbindMotor();
        }

        private void OnDestroy()
        {
            _bootSurface?.Dispose();
            _bootSurface = null;
        }

        private void HandleLevelCompleted()
        {
            TriggerListen();
        }

        private void HandleGatewaySignalReceived() => TriggerVictory();

        private void HandleSecretWonderClaimed(string _) => TriggerDiscovery();

        private void HandleBuildRefused() => TriggerOops();

        private void Update()
        {
            // Remove procedural offsets before the Animator evaluates.
            RestorePoseOverlay();
            CacheAnimator();
            if (_animatedTransforms.Length == 0 && animator != null)
            {
                CacheRestScales();
            }
            if (motor == null)
            {
                BindMotor();
            }

            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            var grounded = motor == null || motor.IsGrounded;
            var preservingGroundedPersonality = grounded && IsInOrEnteringPersonalityState();

            // Drive the blend from the movement the CharacterController actually
            // achieved, not requested momentum. A blocked Splat should settle to
            // idle instead of running in place against scenery.
            // Victory vistas temporarily disable the motor while retaining its
            // last displacement sample. Treat a disabled motor as stationary so
            // Splat does not keep a run blend during the staged ending shot.
            var speed = motor != null && motor.isActiveAndEnabled
                ? motor.LastAppliedPlanarVelocity.magnitude
                : 0f;
            // Controller contact can produce tiny alternating displacement samples
            // against walls and uneven ground. Use separate start/stop thresholds
            // and a time based response to keep the feet from flickering between
            // idle and walk as the contact solver settles.
            if (_locomotionMoving)
                _locomotionMoving = speed > 0.12f;
            else
                _locomotionMoving = speed >= 0.25f;
            var targetSpeed = _locomotionMoving ? speed : 0f;
            var responseRate = targetSpeed > _locomotionSpeed ? 18f : 22f;
            _locomotionSpeed = Mathf.Lerp(_locomotionSpeed, targetSpeed,
                1f - Mathf.Exp(-responseRate * Time.deltaTime));
            if (_locomotionSpeed < 0.01f) _locomotionSpeed = 0f;
            speed = _locomotionSpeed;
            var walkSpeed = Mathf.Max(0.01f, fullWalkSpeed);
            var runSpeed = Mathf.Max(walkSpeed + 0.01f, fullRunSpeed);
            const float walkBlendThreshold = 0.45f;
            const float runBlendThreshold = 2f;
            var normalizedBlend = speed <= walkSpeed
                ? Mathf.Lerp(0f, walkBlendThreshold, Mathf.Clamp01(speed / walkSpeed))
                : Mathf.Lerp(walkBlendThreshold, runBlendThreshold,
                    Mathf.Clamp01((speed - walkSpeed) / (runSpeed - walkSpeed)));
            if (HasParameter(MoveSpeedId, AnimatorControllerParameterType.Float))
            {
                if (preservingGroundedPersonality)
                {
                    // The authored Personality state is a one-shot with an exit
                    // transition back to Locomotion. Keep its blend-tree input at
                    // the idle value until that exit completes; stale last-frame
                    // movement must not take the MoveSpeed exit at its crouched or
                    // side-pose tail. Physics and higher-priority action/reaction
                    // transitions still run normally.
                    animator.SetFloat(MoveSpeedId, 0f);
                    _releasingPersonalityBlend = true;
                }
                else
                {
                    // Release the idle override smoothly when the one-shot ends.
                    // Movement remains immediate while the blend tree catches up.
                    if (_releasingPersonalityBlend)
                    {
                        float blend = Mathf.Lerp(animator.GetFloat(MoveSpeedId), normalizedBlend,
                            1f - Mathf.Exp(-18f * Time.deltaTime));
                        animator.SetFloat(MoveSpeedId, blend);
                        if (Mathf.Abs(blend - normalizedBlend) < 0.01f)
                            _releasingPersonalityBlend = false;
                    }
                    else animator.SetFloat(MoveSpeedId, normalizedBlend);
                }
            }

            _groundedSince = grounded
                ? (_groundedSince < 0f ? Time.time : _groundedSince)
                : -1f;
            if (_landedDuringHitReaction)
            {
                if (!grounded)
                {
                    // The player jumped again before the hit pose finished.
                    _landedDuringHitReaction = false;
                }
                else if (Time.time >= _hitReactionUntil)
                {
                    _landedDuringHitReaction = false;
                    PlayLandingAnimation();
                }
            }

            if (!_hasGroundedState)
            {
                _hasGroundedState = true;
                _wasGrounded = grounded;
            }
            else if (_wasGrounded && !grounded)
            {
                if (_preferInventionActionOnNextLaunch)
                {
                    _preferInventionActionOnNextLaunch = false;
                }
                else
                {
                    // The actual Jumped event owns authored takeoff. A ledge
                    // fall has the same grounding edge but must not play Jump.
                    if (motor != null && motor.VerticalVelocity > 0.1f)
                    {
                        TriggerJump();
                    }
                    else
                    {
                        _fallPoseFallbackActive = true;
                    }
                }
            }
            else if (grounded)
            {
                _preferInventionActionOnNextLaunch = false;
            }

            _wasGrounded = grounded;

            // There is no authored Fall clip on the current rig. Preserve each
            // one-shot action through its natural exit, then hold the existing
            // locomotion blend at idle while the procedural descent brace/sway
            // provides an airborne pose. This covers long Jump and UseInvention
            // launches without replacing an active action or ground-pound.
            if (!grounded && motor != null && !motor.IsGroundPounding
                && motor.VerticalVelocity < -0.5f
                && animator.HasState(0, JumpStateId)
                && animator.HasState(0, LocomotionStateId))
            {
                var state = animator.GetCurrentAnimatorStateInfo(0);
                if (!animator.IsInTransition(0) && state.fullPathHash == JumpStateId
                    && state.normalizedTime >= 1f)
                {
                    animator.CrossFadeInFixedTime(LocomotionStateId, 0.12f, 0, 0f);
                    _fallPoseFallbackActive = true;
                }
                else if (!animator.IsInTransition(0)
                    && state.fullPathHash == LocomotionStateId)
                {
                    // An invention one-shot (notably Boing) may already have
                    // exited to Locomotion before the long descent begins. The
                    // guarded state check means the action has completed; do
                    // not cut Personality, Hit, Dodge, or another response short.
                    _fallPoseFallbackActive = true;
                }
            }

            if (_fallPoseFallbackActive && HasParameter(MoveSpeedId, AnimatorControllerParameterType.Float))
            {
                animator.SetFloat(MoveSpeedId, 0f, speedDampTime, Time.deltaTime);
            }

            RecoverGroundedJumpPose();

        }

        private bool IsInOrEnteringPersonalityState()
        {
            if (animator == null || !animator.HasState(0, PersonalityStateId))
            {
                return false;
            }

            var current = animator.GetCurrentAnimatorStateInfo(0);
            if (current.fullPathHash == PersonalityStateId)
            {
                return true;
            }

            return animator.IsInTransition(0)
                && animator.GetNextAnimatorStateInfo(0).fullPathHash == PersonalityStateId;
        }

        private void RecoverGroundedJumpPose()
        {
            if (motor == null || !motor.IsGrounded || _groundedSince < 0f
                || Time.time - _groundedSince < GroundedJumpRecoveryDelay
                || animator == null || animator.runtimeAnimatorController == null
                || !animator.HasState(0, JumpStateId)
                || !animator.HasState(0, LocomotionStateId))
            {
                return;
            }

            var state = animator.GetCurrentAnimatorStateInfo(0);
            var isJumpState = state.fullPathHash == JumpStateId;
            var transitioningToJump = animator.IsInTransition(0)
                && animator.GetNextAnimatorStateInfo(0).fullPathHash == JumpStateId;
            if (!isJumpState && !transitioningToJump)
            {
                return;
            }

            // A real landing should leave Jump through the controller's Land
            // transition. If that transition never takes, don't let an airborne
            // pose remain on grounded Splat after a checkpoint recovery.
            if (animator.IsInTransition(0)
                && animator.GetNextAnimatorStateInfo(0).fullPathHash == LandStateId)
            {
                return;
            }

            ResetTriggerIfPresent(JumpId);
            ResetTriggerIfPresent(LandId);
            animator.CrossFadeInFixedTime(LocomotionStateId, 0.08f, 0, 0f);
            _fallPoseFallbackActive = false;
        }

        private void CacheAnimator()
        {
            // A prefab can retain a disabled rig Animator in this serialized slot
            // while the promoted visual runs a different child Animator. Prefer
            // the live controller so both animation updates and diagnostics follow
            // the mesh the player can actually see.
            if (animator == null || !animator.isActiveAndEnabled
                || !animator.gameObject.activeInHierarchy
                || animator.runtimeAnimatorController == null)
            {
                var candidates = GetComponentsInChildren<Animator>(true);
                Animator fallback = null;
                Animator active = null;
                for (var i = 0; i < candidates.Length; i++)
                {
                    var candidate = candidates[i];
                    if (candidate == null || candidate.runtimeAnimatorController == null)
                    {
                        continue;
                    }

                    if (fallback == null)
                    {
                        fallback = candidate;
                    }

                    if (candidate.isActiveAndEnabled && candidate.gameObject.activeInHierarchy)
                    {
                        active = candidate;
                        break;
                    }
                }

                var resolved = active != null ? active : fallback;
                if (resolved != animator)
                {
                    animator = resolved;
                    _parameterController = null;
                    _cachedParameters = System.Array.Empty<AnimatorControllerParameter>();
                    _retriedEmptyParameterCache = false;
                    _skinnedRenderers = animator != null
                        ? animator.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                        : System.Array.Empty<SkinnedMeshRenderer>();
                    CacheRestScales();
                }
            }
        }

        private void SeatVisualOnGround()
        {
            if (motor == null)
            {
                return;
            }

            var controller = motor.GetComponent<CharacterController>();
            if (controller == null || !controller.enabled)
            {
                return;
            }

            if (_isOdysseyRig)
            {
                // Splat_Hero_Odyssey has exact flat soles at model local Y = 0.000.
                // Seat directly to the real walkable surface beneath Splat — zero
                // AABB jitter, zero floating, zero sinking on flat or sloped terrain!
                if (motor.IsGrounded)
                {
                    // Use the exact support selected by SplatMotor. A second ray
                    // from the capsule centre can hit an overlapping upper deck
                    // or nearby slope and make the visual bob independently of
                    // the collision state that says the player is grounded.
                    var supportY = motor.GroundSupportPoint.y;
                    var parentScaleY = transform.parent != null
                        ? Mathf.Max(0.01f, Mathf.Abs(transform.parent.lossyScale.y))
                        : 1f;
                    var parentY = transform.parent != null ? transform.parent.position.y : 0f;
                    // Filter the correction relative to the moving capsule. Filtering
                    // world height would leave the feet trailing on slopes. Small
                    // contact changes from adjacent terrain triangles are held until
                    // they exceed a few millimetres.
                    var correction = (supportY - groundedSoleInset - parentY) / parentScaleY - _restLocalY;
                    if (!_hasStableSoleCorrection || Mathf.Abs(correction - _stableSoleCorrection) > .006f / parentScaleY)
                    {
                        _stableSoleCorrection = correction;
                        _hasStableSoleCorrection = true;
                    }
                    var desiredLocalY = _restLocalY + _stableSoleCorrection;
                    var clampedLocalY = Mathf.Clamp(desiredLocalY,
                        _restLocalY - maxGroundCorrection, _restLocalY + maxGroundCorrection);
                    var lp = transform.localPosition;
                    var blend = 1f - Mathf.Exp(-28f * Time.deltaTime);
                    lp.x = 0f;
                    lp.z = 0f;
                    lp.y = Mathf.Lerp(lp.y, clampedLocalY, blend);
                    transform.localPosition = lp;
                }
                else
                {
                    _hasStableSoleCorrection = false;
                    var lp = transform.localPosition;
                    var blend = 1f - Mathf.Exp(-14f * Time.deltaTime);
                    lp.x = 0f;
                    lp.z = 0f;
                    lp.y = Mathf.Lerp(lp.y, _restLocalY, blend);
                    transform.localPosition = lp;
                }
                return;
            }

            if (motor.IsGrounded)
            {
                var contactRepair = motor.GetComponent<SplatVisualRepair>();
                if (contactRepair == null || !contactRepair.AlignMeshyGroundedSolesAfterPose())
                {
                    AlignVisualBottomToSupport(controller.bounds.min.y - groundedSoleInset);
                }
            }
        }

        private void ApplySlopeAndSkidPolish()
        {
            if (!_isOdysseyRig || motor == null)
            {
                return;
            }

            // Gentle Mario-style slope alignment on rolling open-world hills (capped at 12 deg)
            var targetTilt = Quaternion.identity;
            if (motor.IsGrounded && motor.GroundNormal.sqrMagnitude > 0.5f)
            {
                var localNormal = transform.parent != null
                    ? transform.parent.InverseTransformDirection(motor.GroundNormal).normalized
                    : motor.GroundNormal.normalized;
                var fullTilt = Quaternion.FromToRotation(Vector3.up, localNormal);
                var angle = Quaternion.Angle(Quaternion.identity, fullTilt);
                if (angle > 0.5f)
                {
                    var clampedFraction = Mathf.Min(1f, 12f / angle) * 0.55f;
                    targetTilt = Quaternion.Slerp(Quaternion.identity, fullTilt, clampedFraction);
                }
            }

            var tiltBlend = 1f - Mathf.Exp(-12f * Time.deltaTime);
            _slopeTilt = Quaternion.Slerp(_slopeTilt, targetTilt, tiltBlend);
            transform.localRotation = _slopeTilt;

            // Playful Mario skid-turn lean back on Body bone!
            var targetSkid = motor.IsGrounded && motor.IsSkidding ? -8f : 0f;
            _skidLeanAngle = Mathf.Lerp(_skidLeanAngle, targetSkid, 1f - Mathf.Exp(-18f * Time.deltaTime));
            if (_odysseyBody != null && Mathf.Abs(_skidLeanAngle) > 0.25f)
            {
                _odysseyBody.localRotation *= Quaternion.Euler(_skidLeanAngle, 0f, 0f);
            }
        }

        // Layer bounded travel and landing poses over the authored clip.
        private void ApplyTravelAndLandingPose()
        {
            if (motor == null) return;
            if (!motor.IsGrounded)
                _lastDescentSpeed = Mathf.Max(0f, -motor.VerticalVelocity);

            // Use actual displacement for visual lean as well as the locomotion
            // blend. Requested velocity can remain high against a wall or while
            // the motor is disabled for a rescue shot.
            // The visual transform carries slope tilt from the previous pose.
            // Resolve travel in the motor frame so that tilt cannot feed back
            // into next frame's lean on uneven ground.
            var travel = motor.isActiveAndEnabled
                ? motor.transform.InverseTransformDirection(motor.LastAppliedPlanarVelocity)
                : Vector3.zero;
            _smoothedLocalTravel = Vector3.Lerp(_smoothedLocalTravel, travel,
                1f - Mathf.Exp(-12f * Time.deltaTime));
            if (!_isOdysseyRig || _odysseyBody == null) return;

            var groundedTravel = motor.IsGrounded && !motor.IsSkidding;
            var forward = Mathf.Clamp(_smoothedLocalTravel.z / Mathf.Max(0.01f, fullRunSpeed), -1f, 1f);
            var lateral = Mathf.Clamp(_smoothedLocalTravel.x / Mathf.Max(0.01f, fullRunSpeed), -1f, 1f);
            var response = 1f - Mathf.Exp(-10f * Time.deltaTime);
            _travelPitch = Mathf.Lerp(_travelPitch, groundedTravel ? 4f * forward : 0f, response);
            _travelRoll = Mathf.Lerp(_travelRoll, groundedTravel ? -5f * lateral : 0f, response);
            // Measure acceleration in world space so turning in place does not
            // produce a false start or stop. Convert only the result to local space.
            var dt = Time.deltaTime;
            var velocity = motor.isActiveAndEnabled ? motor.LastAppliedPlanarVelocity : Vector3.zero;
            // Filter the velocity sample before differentiating. Controller contact
            // corrections otherwise saturate the acceleration overlay on rough
            // ground and make the silhouette twitch at low speeds.
            var filteredVelocity = _hasPlanarVelocity
                ? Vector3.Lerp(_previousPlanarVelocity, velocity, 1f - Mathf.Exp(-20f * dt))
                : velocity;
            var acceleration = _hasPlanarVelocity && dt > 0.0001f
                ? (filteredVelocity - _previousPlanarVelocity) / dt : Vector3.zero;
            if (acceleration.sqrMagnitude < 1.8f * 1.8f) acceleration = Vector3.zero;
            _previousPlanarVelocity = filteredVelocity;
            _hasPlanarVelocity = true;
            var localAcceleration = motor.transform.InverseTransformDirection(acceleration);
            var locomotion = animator != null && animator.runtimeAnimatorController != null
                && animator.GetCurrentAnimatorStateInfo(0).fullPathHash == LocomotionStateId
                && !animator.IsInTransition(0);
            var accelerationTarget = groundedTravel && locomotion && Time.time >= _hitReactionUntil
                ? Vector3.ClampMagnitude(new Vector3(localAcceleration.x, 0f, localAcceleration.z) / 22f, 1f)
                : Vector3.zero;
            _accelerationPose = Vector3.Lerp(_accelerationPose, accelerationTarget,
                1f - Mathf.Exp(-14f * dt));
            // A short rearward brace makes stopping readable without reacting to
            // contact jitter or to a stationary camera orbit.
            float speed = filteredVelocity.magnitude;
            float braking = groundedTravel && locomotion && speed > 0.7f
                && Time.time >= _hitReactionUntil
                ? Mathf.Clamp01(-Vector3.Dot(acceleration, filteredVelocity / speed) / 18f)
                    * Mathf.Clamp01(speed / 3f) : 0f;
            _brakePose = Mathf.Lerp(_brakePose, braking,
                1f - Mathf.Exp(-(braking > _brakePose ? 18f : 9f) * dt));
            // Bank into actual facing changes, independent of camera orbit.
            var facing = motor.transform.eulerAngles.y;
            var turnRate = _hasFacingYaw && dt > 0.0001f
                ? Mathf.Clamp(Mathf.DeltaAngle(_previousFacingYaw, facing) / dt, -360f, 360f)
                : 0f;
            _previousFacingYaw = facing;
            _hasFacingYaw = true;
            // A quick stationary pivot also leads with the head and shoulders.
            // Gate it to locomotion so authored actions retain their poses.
            var travelTurnWeight = Mathf.Clamp01(_smoothedLocalTravel.magnitude / 2f);
            var turnWeight = groundedTravel && locomotion && Time.time >= _hitReactionUntil
                ? Mathf.Max(travelTurnWeight, 0.35f) : 0f;
            var turnTarget = Mathf.Clamp(turnRate / 220f, -1f, 1f) * turnWeight;
            _turnYaw = Mathf.Lerp(_turnYaw, 8f * turnTarget, 1f - Mathf.Exp(-12f * dt));
            _turnBank = Mathf.Lerp(_turnBank, -6f * turnTarget, 1f - Mathf.Exp(-12f * dt));
            var motionPose = groundedTravel && locomotion && Time.time >= _hitReactionUntil
                ? _accelerationPose : Vector3.zero;
            // A stop already has a rearward brace. Suppress the overlapping
            // acceleration pitch as braking takes over to avoid a double dip.
            float accelerationPitch = 7f * motionPose.z * (1f - Mathf.Clamp01(_brakePose));
            _odysseyBody.localRotation *= Quaternion.Euler(_travelPitch + accelerationPitch - 9f * _brakePose,
                _turnYaw, _travelRoll + _turnBank - 5f * motionPose.x);
            if (_idleHead != null && _brakePose > 0.001f)
                _idleHead.localRotation *= Quaternion.Euler(5f * _brakePose, 0f, 0f);

            // Counterbalance a grounded turn with the arms while leaving the
            // authored run cycle in charge of the straight-ahead stride.
            // The overlay is restored before the next animation evaluation.
            var balanceTarget = groundedTravel && locomotion && Time.time >= _hitReactionUntil
                ? Mathf.Max(Mathf.Clamp01(_smoothedLocalTravel.magnitude / Mathf.Max(0.01f, fullRunSpeed)),
                    Mathf.Abs(turnTarget) * 0.6f) : 0f;
            _turnBalanceWeight = Mathf.MoveTowards(_turnBalanceWeight, balanceTarget, 8f * dt);
            if (Time.time >= _hitReactionUntil && _turnBalanceWeight > 0.001f)
            {
                var bank = Mathf.Clamp(_turnBank / 6f, -1f, 1f);
                var balance = bank * _turnBalanceWeight;
                // Lead the turn with the head so the new direction reads before
                // the body finishes banking. Fade through takeoff and braking.
                if (_idleHead != null)
                    _idleHead.localRotation *= Quaternion.Euler(0f, -10f * balance, 0f);
                if (_idleLeftArm != null)
                    _idleLeftArm.localRotation *= Quaternion.Euler(
                        9f * balance, 0f, 12f * Mathf.Abs(balance));
                if (_idleRightArm != null)
                    _idleRightArm.localRotation *= Quaternion.Euler(
                        -9f * balance, 0f, -12f * Mathf.Abs(balance));
            }

            // Fast compression, slower recovery. Rotate joints to preserve sole seating.
            var pulse = CurrentLandingPoseWeight;
            if (pulse <= 0f) return;
            // Carry the direction of the impact through the compression. This
            // snapshot avoids flipping the landing lean when input changes mid-roll.
            float landForward = _landingTravel.z;
            float landSide = _landingTravel.x;
            _odysseyBody.localRotation *= Quaternion.Euler(
                (12f + 5f * landForward) * pulse, 0f, -6f * landSide * pulse);
            if (_idleHead != null)
                _idleHead.localRotation *= Quaternion.Euler(-4f * pulse, 3f * landSide * pulse, 0f);
            if (_idleLeftArm != null)
                _idleLeftArm.localRotation *= Quaternion.Euler(
                    (-8f + 4f * landForward) * pulse, 0f, (7f + 4f * landSide) * pulse);
            if (_idleRightArm != null)
                _idleRightArm.localRotation *= Quaternion.Euler(
                    (-8f + 4f * landForward) * pulse, 0f, (-7f + 4f * landSide) * pulse);
        }

        private void ApplyOrdinaryAscentPose()
        {
            if (!_isOdysseyRig || motor == null || _odysseyBody == null) return;
            var target = !motor.IsGrounded && !_inventionLaunchActive && !motor.IsGroundPounding
                && Time.time >= _hitReactionUntil
                ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 9f, motor.VerticalVelocity)) : 0f;
            _ascentReach = Mathf.Lerp(_ascentReach, target, 1f - Mathf.Exp(-14f * Time.deltaTime));
            if (_ascentReach < 0.001f) return;
            _odysseyBody.localRotation *= Quaternion.Euler(-3f * _ascentReach, 0f, 0f);
            if (_idleLeftArm != null)
                _idleLeftArm.localRotation *= Quaternion.Euler(-5f * _ascentReach, 0f, 4f * _ascentReach);
            if (_idleRightArm != null)
                _idleRightArm.localRotation *= Quaternion.Euler(-5f * _ascentReach, 0f, -4f * _ascentReach);
        }

        private void ApplyCraftedTakeoffPose()
        {
            // The authored invention clip can finish well before the Boing arc.
            // Add a brief upward reach at takeoff, fading before the descent brace.
            if (!_isOdysseyRig || !_inventionLaunchActive || motor == null
                || motor.IsGrounded || _craftedTakeoffAt < 0f || motor.VerticalVelocity <= 0f
                || Time.time < _hitReactionUntil || motor.IsGroundPounding)
                return;

            var t = Mathf.Clamp01((Time.time - _craftedTakeoffAt) / 0.24f);
            var weight = 1f - Mathf.SmoothStep(0f, 1f, t);
            if (weight <= 0f) return;
            if (_odysseyBody != null)
                _odysseyBody.localRotation *= Quaternion.Euler(-6f * weight, 0f, 0f);
            if (_idleLeftArm != null)
                _idleLeftArm.localRotation *= Quaternion.Euler(-10f * weight, 0f, 9f * weight);
            if (_idleRightArm != null)
                _idleRightArm.localRotation *= Quaternion.Euler(-10f * weight, 0f, -9f * weight);
        }

        private void ApplyDescentBrace()
        {
            if (!_isOdysseyRig || motor == null)
            {
                _descentPoseWeight = 0f;
                return;
            }

            // The current authored Jump clip settles into one pose shortly after
            // the apex. Blend toward a compact, forward-reaching brace as the
            // motor descends so the fall reads as a deliberate landing phase.
            var downwardSpeed = !motor.IsGrounded ? Mathf.Max(0f, -motor.VerticalVelocity) : 0f;
            var normalizedDescent = Mathf.InverseLerp(
                descentPoseStartSpeed,
                Mathf.Max(descentPoseStartSpeed + 0.01f, descentPoseFullSpeed),
                downwardSpeed);
            var targetWeight = Mathf.SmoothStep(0f, 1f, normalizedDescent);
            _descentPoseWeight = Mathf.MoveTowards(
                _descentPoseWeight, targetWeight, Time.deltaTime * descentPoseResponse);
            if (_descentPoseWeight <= 0.001f)
            {
                return;
            }

            var weight = _descentPoseWeight;
            if (_odysseyBody != null)
            {
                _odysseyBody.localRotation *= Quaternion.Euler(descentBodyPitchDegrees * weight, 0f, 0f);
            }

            if (_idleLeftArm != null)
            {
                _idleLeftArm.localRotation *= Quaternion.Euler(
                    descentArmReachDegrees * weight, 0f, descentArmSplayDegrees * weight);
            }

            if (_idleRightArm != null)
            {
                _idleRightArm.localRotation *= Quaternion.Euler(
                    descentArmReachDegrees * weight, 0f, -descentArmSplayDegrees * weight);
            }

            // Add a restrained, asymmetrical air-current response during an
            // ordinary fall. Keep ground-pound and all grounded/ascending
            // poses on their existing paths.
            if (!motor.IsGroundPounding && downwardSpeed > descentPoseStartSpeed)
            {
                const float fallSwayFrequencyHz = 1.05f;
                const float bodyRollSwayDegrees = 2.25f;
                const float armReachSwayDegrees = 2.5f;
                const float armSplaySwayDegrees = 1.5f;

                var fallWeight = Mathf.SmoothStep(0f, 1f, normalizedDescent);
                var phase = Time.time * (2f * Mathf.PI * fallSwayFrequencyHz);
                var sway = Mathf.Sin(phase) * fallWeight;
                var armSway = Mathf.Sin(phase + 0.8f) * fallWeight;
                if (_odysseyBody != null)
                {
                    _odysseyBody.localRotation *= Quaternion.Euler(0f, 0f, bodyRollSwayDegrees * sway);
                }

                if (_idleLeftArm != null)
                {
                    _idleLeftArm.localRotation *= Quaternion.Euler(
                        armReachSwayDegrees * armSway, 0f, armSplaySwayDegrees * sway);
                }

                if (_idleRightArm != null)
                {
                    _idleRightArm.localRotation *= Quaternion.Euler(
                        armReachSwayDegrees * -armSway, 0f, armSplaySwayDegrees * sway);
                }
            }
        }

        /// <summary>
        /// Re-seats the skinned silhouette after Animator evaluation without
        /// scaling the body or moving the gameplay collider.
        /// </summary>
        public float AlignVisualBottomToSupport(float supportY)
        {
            if (_isOdysseyRig)
            {
                var delta = Mathf.Clamp(supportY - transform.position.y, -maxGroundCorrection, maxGroundCorrection);
                transform.position += Vector3.up * delta;
                return delta;
            }

            if ((_skinnedRenderers == null || _skinnedRenderers.Length == 0) && animator != null)
            {
                _skinnedRenderers = animator.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            }

            if (_skinnedRenderers == null || _skinnedRenderers.Length == 0)
            {
                return 0f;
            }

            var lowestSole = float.PositiveInfinity;
            for (var i = 0; i < _skinnedRenderers.Length; i++)
            {
                var renderer = _skinnedRenderers[i];
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                {
                    continue;
                }

                lowestSole = Mathf.Min(lowestSole, renderer.bounds.min.y);
            }

            if (float.IsInfinity(lowestSole))
            {
                return 0f;
            }

            var correction = Mathf.Clamp(supportY - lowestSole,
                -maxGroundCorrection, maxGroundCorrection);
            transform.position += Vector3.up * correction;
            return correction;
        }

        private void CacheRestScales()
        {
            if (animator == null)
            {
                _animatedTransforms = System.Array.Empty<Transform>();
                _restScales = System.Array.Empty<Vector3>();
                _skinnedRenderers = System.Array.Empty<SkinnedMeshRenderer>();
                _idleHead = null;
                _idleLeftArm = null;
                _idleRightArm = null;
                _odysseyBody = null;
                _odysseyCap = null;
                _odysseyEyeL = null;
                _odysseyEyeR = null;
                _isOdysseyRig = false;
                return;
            }

            _animatedTransforms = animator.GetComponentsInChildren<Transform>(true);
            _skinnedRenderers = animator.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            _odysseyBody = FindRigTransform("Body");
            _odysseyCap = FindRigTransform("Cap");
            _odysseyEyeL = FindRigTransform("EyeL");
            _odysseyEyeR = FindRigTransform("EyeR");
            _isOdysseyRig = _odysseyBody != null && _odysseyEyeL != null && _odysseyEyeR != null;

            // Imported skinned bounds can exclude the cap or an extended limb
            // during a pose. Use a stable, conservative local envelope so the
            // renderer cannot disappear at the edge of the camera frustum.
            if (_isOdysseyRig)
            {
                SpaceAndCrafts.Art.SplatSignalAntenna.Ensure(_odysseyCap, animator.transform, _skinnedRenderers);
                bool hasBootSkin = false;
                foreach (var renderer in _skinnedRenderers)
                    if (_bootSurface != null && _bootSurface.IsFor(renderer)) hasBootSkin = true;
                if (!hasBootSkin)
                {
                    _bootSurface?.Dispose();
                    _bootSurface = null;
                    foreach (var renderer in _skinnedRenderers)
                    {
                        _bootSurface = SpaceAndCrafts.Art.SplatBootSurface.TryCreate(renderer);
                        if (_bootSurface != null) break;
                    }
                }
                foreach (var renderer in _skinnedRenderers)
                {
                    if (renderer == null || renderer.sharedMesh == null) continue;
                    var bounds = renderer.sharedMesh.bounds;
                    bounds.Expand(0.3f);
                    bounds.Encapsulate(renderer.localBounds);
                    renderer.localBounds = bounds;
                }
            }

            _idleHead = FindRigTransform("Head") ?? _odysseyBody;
            _idleLeftArm = FindRigTransform("LeftArm");
            _idleRightArm = FindRigTransform("RightArm");
            _leftHand = FindRigTransform("LeftHand");
            _rightHand = FindRigTransform("RightHand");
            _restScales = new Vector3[_animatedTransforms.Length];
            for (var i = 0; i < _animatedTransforms.Length; i++)
            {
                _restScales[i] = _animatedTransforms[i].localScale;
            }
        }

        private Transform FindRigTransform(string boneName)
        {
            for (var i = 0; i < _animatedTransforms.Length; i++)
            {
                if (_animatedTransforms[i] != null && _animatedTransforms[i].name == boneName)
                {
                    return _animatedTransforms[i];
                }
            }

            return null;
        }

        private void ApplyGroundedIdleLife()
        {
            var idle = false;
            if (animator != null && animator.runtimeAnimatorController != null && motor != null && motor.IsGrounded
                && motor.PlanarVelocity.sqrMagnitude <= 0.0144f && !animator.IsInTransition(0))
            {
                idle = animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion");
            }

            // Brief pauses during steering should not repeatedly start the
            // idle overlay. Let the feet settle before introducing sway.
            _idleSettledTime = idle ? _idleSettledTime + Time.deltaTime : 0f;
            var idleTarget = idle ? Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((_idleSettledTime - 0.12f) / 0.28f)) : 0f;
            _idleLifeWeight = Mathf.MoveTowards(_idleLifeWeight, idleTarget,
                Time.deltaTime * (idle ? 3f : 8f));
            if (_idleLifeWeight <= 0f)
            {
                return;
            }

            // On the authored Odyssey rig, Splat_Idle already carries joyful breathing,
            // blinking, and gentle sway — keep layered curiosity extra subtle so the
            // round ball silhouette stays 100% poised and charming.
            var phase = Time.time * (Mathf.PI * 2f / 3.8f);
            if (_isOdysseyRig)
            {
                // Keep the authored idle clip's breathing/blink as the main motion;
                // this additive layer should read as a tiny living tilt, not a wobble.
                var gentleYaw = Mathf.Sin(phase) * 1.5f * _idleLifeWeight;
                var gentleRoll = Mathf.Sin(phase * 0.5f + 0.3f) * 0.6f * _idleLifeWeight;
                if (_odysseyBody != null)
                {
                    _odysseyBody.localRotation *= Quaternion.Euler(0f, gentleYaw, gentleRoll);
                }
                LowerIdleArm(_idleLeftArm, _leftHand, -1f);
                LowerIdleArm(_idleRightArm, _rightHand, 1f);
                return;
            }

            var yaw = (Mathf.Sin(phase) * 12f + Mathf.Sin(phase * 0.5f + 0.4f) * 2f) * _idleLifeWeight;
            var pitch = Mathf.Sin(phase * 0.5f + 1.1f) * 4.5f * _idleLifeWeight;
            var roll = Mathf.Sin(phase * 0.5f + 0.25f) * 3f * _idleLifeWeight;
            var armSway = Mathf.Sin(phase + 0.75f) * 10f * _idleLifeWeight;

            if (_idleHead != null)
            {
                _idleHead.localRotation *= Quaternion.Euler(pitch, yaw, roll);
            }

            if (_idleLeftArm != null)
            {
                _idleLeftArm.localRotation *= Quaternion.Euler(0f, 0f, armSway);
            }

            if (_idleRightArm != null)
            {
                _idleRightArm.localRotation *= Quaternion.Euler(0f, 0f, -armSway);
            }
        }

        private void LowerIdleArm(Transform arm, Transform hand, float side)
        {
            if (arm == null || hand == null) return;
            var direction = hand.position - arm.position;
            if (direction.sqrMagnitude < 0.0001f) return;
            // Aim in world space to accommodate the imported bone axes.
            // The normal overlay restoration restores the authored pose next frame.
            var target = (Vector3.down + transform.right * (side * 0.25f)
                + transform.forward * 0.10f).normalized;
            var rotation = Quaternion.FromToRotation(direction, target) * arm.rotation;
            arm.rotation = Quaternion.Slerp(arm.rotation, rotation, _idleLifeWeight);
        }

        private void BindMotor()
        {
            var found = GetComponentInParent<SplatMotor>();
            if (found != motor)
            {
                UnbindMotor();
                motor = found;
            }

            // Scene-authored instances serialize their motor reference. Do not
            // mistake that reference for an existing event subscription: Awake
            // and OnEnable both call BindMotor before any event has been bound.
            if (motor == null || _motorEventsBound)
            {
                return;
            }

            motor.Jumped += HandleJumped;
            motor.Landed += HandleLanded;
            _motorEventsBound = true;
        }

        private void UnbindMotor()
        {
            if (_motorEventsBound && motor != null)
            {
                motor.Jumped -= HandleJumped;
                motor.Landed -= HandleLanded;
            }

            _motorEventsBound = false;
            motor = null;
        }

        private void HandleJumped()
        {
            _fallPoseFallbackActive = false;
            if (_preferInventionActionOnNextLaunch)
            {
                _preferInventionActionOnNextLaunch = false;
                _inventionLaunchActive = true;
                _craftedTakeoffAt = Time.time;
                _hasGroundedState = true;
                _wasGrounded = false;
                return;
            }

            TriggerJump();
        }

        private void HandleLanded()
        {
            _landingPoseAt = Time.time;
            _landingTravel = motor != null
                ? Vector3.ClampMagnitude(motor.transform.InverseTransformDirection(
                    motor.LastLandingPlanarVelocity) / Mathf.Max(0.01f, fullRunSpeed), 1f)
                : Vector3.zero;
            _landingPoseStrength = Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(2f, 16f,
                motor != null ? motor.LastLandingImpactSpeed : _lastDescentSpeed));
            if (Time.time < _hitReactionUntil)
            {
                // Keep the hit pose intact, then play the landing once the short
                // damage reaction window has elapsed if Splat is still grounded.
                _landedDuringHitReaction = true;
                _fallPoseFallbackActive = false;
                _inventionLaunchActive = false;
                _hasGroundedState = true;
                _wasGrounded = true;
                return;
            }

            PlayLandingAnimation();
        }

        private void PlayLandingAnimation()
        {
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                ResetTriggerIfPresent(JumpId);
                var currentState = animator.GetCurrentAnimatorStateInfo(0);
                var locomotionOwnsFallPose = currentState.fullPathHash == LocomotionStateId
                    || (animator.IsInTransition(0)
                        && animator.GetNextAnimatorStateInfo(0).fullPathHash == LocomotionStateId);
                if (_inventionLaunchActive && motor != null && motor.IsGrounded
                    && animator.HasState(0, LandStateId))
                {
                    // Some active legacy Splat controllers give UseInvention only
                    // an exit-time transition and no Land-trigger transition. Keep
                    // the vault action intact in flight, then let the real grounded
                    // Landed event own the landing pose for this crafted launch.
                    animator.CrossFadeInFixedTime(LandStateId, 0.06f, 0, 0f);
                }
                else if (_fallPoseFallbackActive && locomotionOwnsFallPose
                    && animator.HasState(0, LandStateId))
                {
                    // Land has no transition from Locomotion. Let the grounded
                    // event interrupt only the fallback Locomotion blend; don't
                    // steal an unrelated action/reaction transition.
                    animator.CrossFadeInFixedTime(LandStateId, 0.06f, 0, 0f);
                }
                else
                {
                    SetTriggerIfPresent(LandId);
                }
            }

            _fallPoseFallbackActive = false;
            _inventionLaunchActive = false;
            _hasGroundedState = true;
            _wasGrounded = true;
        }

        private void TriggerJump()
        {
            // Knockback can emit the Jumped event after Hit has started. Keep
            // the authored damage pose intact for its short clip, then allow
            // subsequent player jumps normally.
            if (Time.time < _hitReactionUntil)
            {
                _fallPoseFallbackActive = true;
                _hasGroundedState = true;
                _wasGrounded = false;
                return;
            }

            if (animator != null && animator.runtimeAnimatorController != null)
            {
                ResetTriggerIfPresent(LandId);
                if (animator.HasState(0, JumpStateId))
                {
                    // Personality clips have no Jump-trigger transition and
                    // otherwise hold Splat until their exit time. A physics
                    // takeoff is immediate, so preempt any idle/personality
                    // state with the authored takeoff clip instead of showing
                    // an airborne neutral pose before Jump begins.
                    ResetTriggerIfPresent(JumpId);
                    animator.CrossFadeInFixedTime(JumpStateId, 0.06f, 0, 0f);
                }
                else
                {
                    SetTriggerIfPresent(JumpId);
                }
            }

            _hasGroundedState = true;
            _wasGrounded = false;
        }

        public void TriggerVictory()
        {
            _reactionPoseKind = string.Empty;
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                CacheAnimator();
            }

            if (animator != null && animator.runtimeAnimatorController != null)
            {
                ResetTriggerIfPresent(PersonalityTriggerId);
                ResetTriggerIfPresent(ListenId);
                var victoryHash = Animator.StringToHash("Base Layer.Victory");
                if (animator.HasState(0, victoryHash))
                {
                    animator.CrossFadeInFixedTime(victoryHash, 0.08f, 0, 0f);
                }
                else
                {
                    SetTriggerIfPresent(VictoryId);
                }
            }
        }

        public void TriggerDiscovery() => TriggerReaction(DiscoveryId, "Discover");

        public void TriggerListen() => TriggerReaction(ListenId, "Listen");

        public void TriggerOops() => TriggerReaction(OopsId, "Oops");

        private void TriggerReaction(int triggerId, string stateName)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                CacheAnimator();
            }

            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            _reactionPoseKind = stateName;
            _reactionPoseStartedAt = Time.time;

            // Clear competing triggers so a generic wave or locomotion edge
            // can never overwrite Oops, Discover, or Listen!
            ResetTriggerIfPresent(PersonalityTriggerId);
            ResetTriggerIfPresent(PickupId);
            ResetTriggerIfPresent(JumpId);
            ResetTriggerIfPresent(LandId);
            ResetTriggerIfPresent(triggerId);

            var fullStateHash = Animator.StringToHash($"Base Layer.{stateName}");
            if (animator.HasState(0, fullStateHash))
            {
                animator.CrossFadeInFixedTime(fullStateHash, 0.07f, 0, 0f);
            }
            else
            {
                SetTriggerIfPresent(triggerId);
            }
        }

        private void ApplyReactionPose()
        {
            if (string.IsNullOrEmpty(_reactionPoseKind)) return;

            var elapsed = Mathf.Max(0f, Time.time - _reactionPoseStartedAt);
            var heldPose = _reactionPoseKind == "Listen";
            const float oneShotDuration = 0.95f;
            if (!heldPose && elapsed >= oneShotDuration)
            {
                _reactionPoseKind = string.Empty;
                return;
            }

            // On the authored Odyssey rig, Splat_Oops / Splat_Discover / Splat_Listen
            // already contain custom sculpted body, arm, brow, eye, and smile animation!
            if (_isOdysseyRig)
            {
                return;
            }

            var weight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.10f));
            if (!heldPose)
            {
                weight *= 1f - Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01((elapsed - (oneShotDuration - 0.18f)) / 0.18f));
            }

            var head = Vector3.zero;
            var leftArm = 0f;
            var rightArm = 0f;
            switch (_reactionPoseKind)
            {
                case "Oops":
                    head = new Vector3(10f, 0f, -11f);
                    leftArm = 24f;
                    rightArm = -24f;
                    break;
                case "Discover":
                    head = new Vector3(-3f, 0f, 14f);
                    leftArm = 38f;
                    rightArm = -38f;
                    break;
                case "Listen":
                    head = new Vector3(0f, 0f, 17f);
                    leftArm = 5f;
                    rightArm = -54f;
                    break;
            }

            if (_idleHead != null && head.sqrMagnitude > 0f)
                _idleHead.localRotation *= Quaternion.Euler(head * weight);
            if (_idleLeftArm != null && Mathf.Abs(leftArm) > 0.01f)
                _idleLeftArm.localRotation *= Quaternion.Euler(0f, 0f, leftArm * weight);
            if (_idleRightArm != null && Mathf.Abs(rightArm) > 0.01f)
                _idleRightArm.localRotation *= Quaternion.Euler(0f, 0f, rightArm * weight);
        }

        public void TriggerInteraction()
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                CacheAnimator();
            }

            if (animator != null && animator.runtimeAnimatorController != null)
            {
                if (HasParameter(PersonalityIdleId, AnimatorControllerParameterType.Int))
                {
                    animator.SetInteger(PersonalityIdleId, 1);
                }

                ResetTriggerIfPresent(PersonalityTriggerId);
                SetTriggerIfPresent(PersonalityTriggerId);
            }
        }

        public void TriggerPickup()
        {
            TriggerOneShot(PickupId);
        }

        public void TriggerUseInvention()
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                CacheAnimator();
            }

            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            _preferInventionActionOnNextLaunch = true;
            TriggerOneShot(UseInventionId);
        }

        public void TriggerDodge() => TriggerOneShot(DodgeId);
        public void TriggerAirAttack() => TriggerOneShot(AirAttackId);
        public void TriggerRunJumpRoll() => TriggerOneShot(RunJumpRollId);
        public void TriggerHitReaction(Vector3 worldKnockbackDirection)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                CacheAnimator();
            }

            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            // Damage must interrupt a pending jump/land/action edge. Knockback
            // commonly changes grounded state on the same frame, so the regular
            // grounding update can otherwise CrossFade to Jump after Hit is set.
            _reactionPoseKind = string.Empty;
            _hitReactionUntil = Time.time + 0.55f;
            worldKnockbackDirection.y = 0f;
            if (worldKnockbackDirection.sqrMagnitude < 0.001f)
            {
                worldKnockbackDirection = -transform.forward;
            }
            _hitLeanDirectionLocal = transform.InverseTransformDirection(worldKnockbackDirection.normalized);
            _hitLeanStartedAt = Time.time;
            _landedDuringHitReaction = false;
            ResetTriggerIfPresent(HitId);
            ResetTriggerIfPresent(JumpId);
            ResetTriggerIfPresent(LandId);
            ResetTriggerIfPresent(PersonalityTriggerId);
            ResetTriggerIfPresent(PickupId);
            ResetTriggerIfPresent(VictoryId);
            ResetTriggerIfPresent(DodgeId);
            ResetTriggerIfPresent(AirAttackId);
            ResetTriggerIfPresent(RunJumpRollId);
            ResetTriggerIfPresent(UseInventionId);
            ResetTriggerIfPresent(DiscoveryId);
            ResetTriggerIfPresent(ListenId);
            ResetTriggerIfPresent(OopsId);

            if (animator.HasState(0, HitStateId))
            {
                // The active Odyssey controller has a short AnyState Hit clip.
                // CrossFade gives it priority over the jump/land edge instead of
                // waiting for Animator trigger ordering on the next evaluation.
                animator.CrossFadeInFixedTime(HitStateId, 0.04f, 0, 0f);
            }
            else
            {
                // Older fallback controllers may expose the trigger without a
                // state using the current naming convention.
                SetTriggerIfPresent(HitId);
            }
        }

        private void TriggerOneShot(int triggerId)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                CacheAnimator();
            }

            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            ResetTriggerIfPresent(triggerId);
            SetTriggerIfPresent(triggerId);
        }

        public void ResetAfterRespawn()
        {
            _reactionPoseKind = string.Empty;
            _hitReactionUntil = 0f;
            _hitLeanStartedAt = -1f;
            _hitLeanDirectionLocal = Vector3.zero;
            _landedDuringHitReaction = false;
            _fallPoseFallbackActive = false;
            _inventionLaunchActive = false;
            _preferInventionActionOnNextLaunch = false;
            _groundedSince = -1f;
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                CacheAnimator();
            }

            if (animator == null || animator.runtimeAnimatorController == null) return;
            // Respawn is a hard animation boundary: queued reactions and one-shot
            // actions from the death frame must not replay over the safe spawn pose.
            ResetTriggerIfPresent(HitId);
            ResetTriggerIfPresent(JumpId);
            ResetTriggerIfPresent(LandId);
            ResetTriggerIfPresent(PersonalityTriggerId);
            ResetTriggerIfPresent(PickupId);
            ResetTriggerIfPresent(VictoryId);
            ResetTriggerIfPresent(DodgeId);
            ResetTriggerIfPresent(AirAttackId);
            ResetTriggerIfPresent(RunJumpRollId);
            ResetTriggerIfPresent(UseInventionId);
            ResetTriggerIfPresent(DiscoveryId);
            ResetTriggerIfPresent(ListenId);
            ResetTriggerIfPresent(OopsId);
            if (HasParameter(MoveSpeedId, AnimatorControllerParameterType.Float))
            {
                animator.SetFloat(MoveSpeedId, 0f);
            }

            animator.Play("Locomotion", 0, 0f);
        }

        private void ApplyDirectionalHitLean()
        {
            if (!_isOdysseyRig || _odysseyBody == null || _hitLeanStartedAt < 0f)
            {
                return;
            }

            var elapsed = Time.time - _hitLeanStartedAt;
            if (elapsed >= HitLeanDurationSeconds)
            {
                _hitLeanStartedAt = -1f;
                _hitLeanDirectionLocal = Vector3.zero;
                return;
            }

            // The authored Hit clip already handles the full-body impact. This
            // restrained directional overlay makes the force readable from a
            // side view without changing the clip, movement, or hit duration.
            var attack = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.055f));
            var release = 1f - Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((elapsed - 0.055f) / (HitLeanDurationSeconds - 0.055f)));
            var weight = attack * release;
            var pitch = _hitLeanDirectionLocal.z * HitLeanForwardDegrees * weight;
            var roll = -_hitLeanDirectionLocal.x * HitLeanSideDegrees * weight;
            _odysseyBody.localRotation *= Quaternion.Euler(pitch, 0f, roll);
        }

        private bool HasParameter(int id, AnimatorControllerParameterType type)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                _parameterController = null;
                _cachedParameters = System.Array.Empty<AnimatorControllerParameter>();
                return false;
            }

            var currentController = animator.runtimeAnimatorController;
            if (currentController != _parameterController)
            {
                _parameterController = currentController;
                _cachedParameters = animator.parameters;
                _retriedEmptyParameterCache = false;
            }
            else if (_cachedParameters.Length == 0 && !_retriedEmptyParameterCache)
            {
                // Animator.parameters can be empty on the first query while a
                // runtime controller is still initializing. Retry once on the
                // following query so triggers and blend parameters do not stay
                // permanently disabled for this controller instance.
                _retriedEmptyParameterCache = true;
                _cachedParameters = animator.parameters;
            }

            for (var i = 0; i < _cachedParameters.Length; i++)
            {
                if (_cachedParameters[i].nameHash == id && _cachedParameters[i].type == type)
                {
                    return true;
                }
            }

            return false;
        }

        private void ResetTriggerIfPresent(int id)
        {
            if (HasParameter(id, AnimatorControllerParameterType.Trigger))
            {
                animator.ResetTrigger(id);
            }
        }

        private void SetTriggerIfPresent(int id)
        {
            if (HasParameter(id, AnimatorControllerParameterType.Trigger))
            {
                animator.SetTrigger(id);
            }
        }
    }
}
