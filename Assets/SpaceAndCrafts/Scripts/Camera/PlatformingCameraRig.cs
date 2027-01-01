using SpaceAndCrafts.Player;
using SpaceAndCrafts.Core;
using UnityEngine;
using Unity.Profiling;

namespace SpaceAndCrafts.Cameras
{
    /// <summary>
    /// Third-person platforming camera: player-controlled orbit, smooth follow, collision.
    /// Does not own locomotion; SplatMotor reads this transform's yaw.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class PlatformingCameraRig : MonoBehaviour
    {
        private const float MouseLookIntentThresholdPixels = 0.5f;
        private const float ScriptedGuideMoveCancelThreshold = 0.2f;
        private static readonly ProfilerMarker LateUpdateMarker = new ProfilerMarker("PlatformingCameraRig.LateUpdate");
        [SerializeField] private CameraSettings settings;
        [SerializeField, Range(-18f, 28f)] private float startingPitch = -3f;
        [SerializeField] private SplatInputReader input;
        [SerializeField] private Transform followTarget;
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private UnityEngine.Camera gameCamera;
        [SerializeField] private CameraCollision collision;
        [SerializeField, Range(0f, 18f)] private float airborneLandingReadabilityTilt = 10f;
        [SerializeField, Min(0.01f)] private float airborneTiltSmoothTime = 0.16f;

        private float _yaw;
        private float _initialYaw;
        private float _pitch = 6f;
        private Vector3 _followVelocity;
        private float _currentDistance;
        private bool _hasRecoveryOffset;
        private Vector3 _recoveryOffset;
        private float _currentHeightOffset;
        private float _groundLiftSmoothed;
        private float _guideUntil;
        private float _guideYaw;
        private float _guidePitch;
        private Vector3 _guideAimPoint;
        private float _guideAimWeight;
        private bool _hasGuideAimPoint;
        private float _guideReturnYaw;
        private float _guideReturnPitch;
        private bool _guideActive;
        private bool _guideReturnPending;
        private bool _recentering;
        private float _recenterTargetYaw;
        private float _recenterTargetPitch;
        private bool _hasSoftHint;
        private Vector3 _softHintPoint;
        private float _softHintWeight;
        private float _softHintExtraDistance;
        private float _softHintExtraFov;
        private float _softHintUntil;
        private Vector3 _punchOffset;
        private Vector2 _lookSmoothed;
        private Vector2 _lookVelocity;
        private SplatMotor _motor;
        private bool _hasGameplayFacing;
        private PlayerLandingShadow _landingShadow;
        private float _autoYawHold;
        private float _mouseLookSensitivity;
        private float _gamepadLookMultiplier;
        private float _airborneTilt;
        private float _airborneTiltVelocity;
        private float _airborneFocusDrop;
        private float _airborneFocusDropVelocity;
        private float _slopePitchAssist;
        private float _craftedFlightFraming;
        private Vector3 _smoothedLead;
        private float _landingFraming;
        private float _combatFraming;
        private float _waterAimFraming;
        private float _nextBossLookup;
        private SpaceAndCrafts.AI.ScrapStormSentinel _framingBoss;
        private SpaceAndCrafts.AI.BossWeakPoint _framingRelay;
        private bool _wasAirborne;
        private float _descentSpeed;
        private float _skyFramingLift;
        private Vector3 _lensAttentionOffset;
        private float _lastManualLookTime = -10f;
        private const float ManualLookOwnershipSeconds = 0.65f;
        public static bool IsManualLookOwned(float now, float lastLook) =>
            now - lastLook < ManualLookOwnershipSeconds;
        private float _framingAssistWeight = 1f;

        public Vector3 LensAttentionOffsetForDiagnostics => _lensAttentionOffset;
        public float OrbitDistanceForDiagnostics => _currentDistance;
        public float YawForDiagnostics => _yaw;
        public float PitchForDiagnostics => _pitch;
        public bool GuideActiveForDiagnostics => _guideActive;
        public bool GuideReturnPendingForDiagnostics => _guideReturnPending;
        public float GuideReturnYawForDiagnostics => _guideReturnYaw;
        public Vector3 FocusPointForDiagnostics => cameraPivot != null ? cameraPivot.position : transform.position;
        public float CameraArmDistanceForDiagnostics => cameraPivot != null && gameCamera != null
            ? Vector3.Distance(cameraPivot.position, gameCamera.transform.position)
            : 0f;

        private void Awake()
        {
            if (followTarget != null)
            {
                _yaw = followTarget.eulerAngles.y;
                _initialYaw = _yaw;
                _motor = followTarget.GetComponentInParent<SplatMotor>();
                _landingShadow = _motor != null ? _motor.GetComponent<PlayerLandingShadow>() : null;
            }

            // Keep the approach sightline above ground clutter; airborne tilt
            // adds downward landing readability when Splat leaves a platform.
            _pitch = startingPitch;
            _currentDistance = settings != null ? settings.Distance : 6.6f;
            _currentHeightOffset = settings != null ? settings.Height : 2.15f;
            _mouseLookSensitivity = PlayerCameraPreferences.GetMouseLookSensitivity(
                settings != null ? settings.MouseLookSensitivity : 0.11f);
            _gamepadLookMultiplier = PlayerCameraPreferences.GetGamepadLookMultiplier(
                settings != null ? settings.GamepadLookMultiplier : 1f);
        }

        private void OnEnable()
        {
            GameEvents.PlayerRespawned += HandlePlayerRespawned;
        }

        private void OnDisable()
        {
            GameEvents.PlayerRespawned -= HandlePlayerRespawned;
        }

        private void HandlePlayerRespawned()
        {
            if (followTarget == null)
            {
                return;
            }

            // A checkpoint teleport should recenter immediately instead of sweeping
            // the camera across the distance from the fall location.
            transform.position = followTarget.position;
            // PlayerRespawn restores the saved checkpoint facing before it raises
            // this event. Recenter orbit yaw too, so the return view is not left
            // looking back toward the ledge Splat fell from.
            _yaw = followTarget.eulerAngles.y;
            _followVelocity = Vector3.zero;
            _punchOffset = Vector3.zero;
            _lookSmoothed = Vector2.zero;
            _lookVelocity = Vector2.zero;
            _guideUntil = 0f;
            _guideActive = false;
            _guideReturnPending = false;
            _hasGuideAimPoint = false;
            _guideAimWeight = 0f;
            _recentering = false;
            _autoYawHold = 0f;
            _groundLiftSmoothed = 0f;
            _craftedFlightFraming = 0f;
            _smoothedLead = Vector3.zero;
            _landingFraming = 0f;
            _combatFraming = 0f;
            _wasAirborne = false;
            _descentSpeed = 0f;
            _skyFramingLift = 0f;
            _lensAttentionOffset = Vector3.zero;
        }

        /// <summary>Reset follow smoothing immediately after a long-distance travel.</summary>
        public void SnapAfterTravel()
        {
            HandlePlayerRespawned();
            _pitch = startingPitch;
            _currentDistance = settings != null ? settings.Distance : 6.6f;
            _currentHeightOffset = settings != null ? settings.Height : 2.15f;
        }

        private void Start()
        {
            _pitch = Mathf.Clamp(_pitch, settings != null ? settings.MinPitch : -18f, 28f);
            if (_currentDistance < 5f)
            {
                _currentDistance = settings != null ? settings.Distance : 6.6f;
            }

            _currentHeightOffset = settings != null ? settings.Height : 2.15f;
        }

        private void Update()
        {
            // SplatMotor reads cameraPivot.forward in Update to form camera-relative
            // movement. Cancel a story guide before that read, but keep the visible
            // orbit in place: restoring the cached pre-guide yaw here would rotate
            // the control frame on the same input edge and can reverse intended motion.
            if (input == null || Time.timeScale <= 0.01f
                || (!_guideActive && !_guideReturnPending)
                || input.Move.sqrMagnitude < ScriptedGuideMoveCancelThreshold * ScriptedGuideMoveCancelThreshold)
            {
                return;
            }

            CancelGuideForMovement();
        }

        private void CancelGuideForMovement()
        {
            _guideUntil = 0f;
            _guideActive = false;
            _guideReturnPending = false;
            _autoYawHold = 0f;
        }

        /// <summary>Frame a nearby interaction along the camera's orbit through its pivot.</summary>
        public void GuideLookAtTarget(Vector3 worldPoint, float duration)
        {
            Vector3 pivot = cameraPivot != null ? cameraPivot.position
                : followTarget != null ? followTarget.position + Vector3.up : transform.position;
            Vector3 delta = worldPoint - pivot;
            float horizontal = Vector3.ProjectOnPlane(delta, Vector3.up).magnitude;
            float pitch = Mathf.Atan2(-delta.y, Mathf.Max(.1f, horizontal)) * Mathf.Rad2Deg;
            GuideLookAt(worldPoint, duration, pitch);
            _guideAimPoint = worldPoint;
            _hasGuideAimPoint = _guideActive;
            // Orbit around the player pivot. The camera's current position can
            // be several metres to the side of the desired orbit direction.
            Vector3 planar = Vector3.ProjectOnPlane(delta, Vector3.up);
            if (_guideActive && planar.sqrMagnitude > .01f)
                _guideYaw = Quaternion.LookRotation(planar, Vector3.up).eulerAngles.y;
        }

        /// <summary>Briefly blends orbit toward a world point (level-complete gateway tease). Yields if the player actively looks.</summary>
        public void GuideLookAt(Vector3 worldPoint, float duration, float pitchDegrees = 18f)
        {
            _hasGuideAimPoint = false;
            var to = worldPoint - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.01f)
            {
                return;
            }

            if (!_guideActive && !_guideReturnPending)
            {
                _guideReturnYaw = _yaw;
                _guideReturnPitch = _pitch;
            }

            _guideYaw = Quaternion.LookRotation(to.normalized, Vector3.up).eulerAngles.y;
            _guidePitch = Mathf.Clamp(pitchDegrees,
                settings != null ? settings.MinPitch : -18f,
                settings != null ? settings.MaxPitch : 52f);
            _guideUntil = Time.time + Mathf.Max(0.1f, duration);
            _guideActive = true;
            _guideReturnPending = false;
            _recentering = false;
            _autoYawHold = 0f;
        }

        /// <summary>Smoothly recenter the orbit behind Splat's facing direction (Mario Odyssey ZL/C comfort).</summary>
        public void RecenterBehindPlayer()
        {
            if (followTarget == null)
            {
                return;
            }

            // Arrival's opening vista temporarily turns Splat toward the camera,
            // opposite the route. Until actual movement establishes a gameplay
            // heading, recenter to the authored starting view so Forward still
            // points toward the visible trail and gateway.
            _recenterTargetYaw = _hasGameplayFacing ? followTarget.eulerAngles.y : _initialYaw;
            _recenterTargetPitch = startingPitch;
            _recentering = true;
            _guideActive = false;
            _guideReturnPending = false;
            _guideUntil = 0f;
            _autoYawHold = 0f;
        }

        /// <summary>
        /// Soft landmark framing hint for scenic vistas, BuildSites, or boss arenas.
        /// Never steals player orbit control — gently nudges framing only while look input is idle.
        /// </summary>
        public void SetSoftFramingHint(Vector3 worldPoi, float duration = 0.5f, float weight = 0.6f,
            float extraDistance = 0.8f, float extraFov = 3f)
        {
            _hasSoftHint = true;
            _softHintPoint = worldPoi;
            _softHintWeight = Mathf.Clamp01(weight);
            _softHintExtraDistance = Mathf.Clamp(extraDistance, -1f, 3f);
            _softHintExtraFov = Mathf.Clamp(extraFov, -4f, 10f);
            _softHintUntil = Time.time + Mathf.Max(0.1f, duration);
        }

        /// <summary>TEMP impact punch for slam readability. Decays in LateUpdate.</summary>
        public void Punch(float intensity = 0.22f)
        {
            if (PlayerCameraPreferences.ReduceCameraShake)
            {
                _punchOffset = Vector3.zero;
                return;
            }

            var kick = Random.insideUnitSphere * Mathf.Max(0.01f, intensity);
            kick.z *= 0.35f;
            _punchOffset += kick;
        }

        private void LateUpdate()
        {
            using var markerScope = LateUpdateMarker.Auto();
            if (settings == null || followTarget == null || cameraPivot == null || gameCamera == null)
            {
                return;
            }

            var dt = Mathf.Min(Time.deltaTime, 1f / 20f);
            if (_hasSoftHint && Time.time > _softHintUntil)
            {
                _hasSoftHint = false;
            }

            var playerActivelyLooking = false;
            // A paused game still receives mouse-motion deltas while the pointer
            // travels across its UI. Ignore gameplay camera input until time resumes.
            if (input != null && Time.timeScale > 0.01f)
            {
                UpdateGameplayFacing();
                if (input.RecenterCameraPressedThisFrame)
                {
                    RecenterBehindPlayer();
                }

                playerActivelyLooking = IsPlayerActivelyLooking();
                if (playerActivelyLooking)
                {
                    _lastManualLookTime = Time.time;
                    // Never fight the player: manual look cancels hints/recenter immediately.
                    _guideUntil = 0f;
                    _guideActive = false;
                    _guideReturnPending = false;
                    _recentering = false;
                }
            }

            if (_guideActive && Time.time >= _guideUntil)
            {
                _guideActive = false;
                _guideReturnPending = true;
            }

            if (Time.time < _guideUntil)
            {
                _yaw = Mathf.LerpAngle(_yaw, _guideYaw, 1f - Mathf.Exp(-3.4f * dt));
                _pitch = Mathf.Lerp(_pitch, _guidePitch, 1f - Mathf.Exp(-3.4f * dt));
            }
            else if (_recentering)
            {
                _yaw = Mathf.LerpAngle(_yaw, _recenterTargetYaw, 1f - Mathf.Exp(-10f * dt));
                _pitch = Mathf.Lerp(_pitch, _recenterTargetPitch, 1f - Mathf.Exp(-8f * dt));
                if (Mathf.Abs(Mathf.DeltaAngle(_yaw, _recenterTargetYaw)) < 0.75f
                    && Mathf.Abs(_pitch - _recenterTargetPitch) < 0.5f)
                {
                    _recentering = false;
                }
            }
            else if (_guideReturnPending && !playerActivelyLooking)
            {
                _yaw = Mathf.LerpAngle(_yaw, _guideReturnYaw, 1f - Mathf.Exp(-3.2f * dt));
                _pitch = Mathf.Lerp(_pitch, _guideReturnPitch, 1f - Mathf.Exp(-3.2f * dt));
                if (Mathf.Abs(Mathf.DeltaAngle(_yaw, _guideReturnYaw)) < 0.25f
                    && Mathf.Abs(_pitch - _guideReturnPitch) < 0.15f)
                {
                    _yaw = _guideReturnYaw;
                    _pitch = _guideReturnPitch;
                    _guideReturnPending = false;
                }
            }
            else if (input != null && Time.timeScale > 0.01f)
            {
                if (input.LookIsMouseDelta)
                {
                    // The pause menu can change these persisted preferences while the rig
                    // is alive. Refresh on the first real mouse look after resume so the
                    // camera immediately honors the value shown by the settings UI.
                    _mouseLookSensitivity = PlayerCameraPreferences.GetMouseLookSensitivity(
                        settings.MouseLookSensitivity);
                    // Mouse delta is a per-frame displacement, not a look rate. Apply it
                    // directly so sensitivity does not change with frame rate or stick shaping.
                    // Clamp the frame's angular change to absorb cursor-entry/warp spikes
                    // without dulling ordinary mouse motion.
                    _lookSmoothed = Vector2.zero;
                    _lookVelocity = Vector2.zero;
                    var maxLookDegrees = Mathf.Max(1f, settings.MaxMouseLookDegreesPerFrame);
                    var maxLookPixels = maxLookDegrees / Mathf.Max(0.001f, _mouseLookSensitivity);
                    var mouseDelta = Vector2.ClampMagnitude(input.Look, maxLookPixels);
                    _yaw += mouseDelta.x * _mouseLookSensitivity;
                    var pitchRatio = settings.PitchSensitivity / Mathf.Max(0.01f, settings.OrbitSensitivity);
                    _pitch -= mouseDelta.y * _mouseLookSensitivity * pitchRatio;
                }
                else
                {
                    _gamepadLookMultiplier = PlayerCameraPreferences.GetGamepadLookMultiplier(
                        settings.GamepadLookMultiplier);
                    var lookScale = input.LookIsGamepadStick ? _gamepadLookMultiplier : 1f;
                    var raw = input.Look * lookScale;
                    // Give deliberate stick turns and reversals immediate authority.
                    // Retain smoothing near center to suppress small stick noise.
                    var strength = Mathf.Clamp01(raw.magnitude);
                    var reversing = Vector2.Dot(raw, _lookSmoothed) < 0f;
                    var response = reversing ? 0.25f : Mathf.Lerp(1f, 0.35f, strength);
                    var lookSmooth = Mathf.Max(0.0001f, settings.LookSmoothTime * response);
                    // Use the same bounded timestep as orbit integration. A hitch
                    // should not advance the filter farther than the camera moves.
                    _lookSmoothed = Vector2.SmoothDamp(_lookSmoothed, raw, ref _lookVelocity,
                        lookSmooth, Mathf.Infinity, dt);
                    if (raw.sqrMagnitude < 0.000001f && _lookSmoothed.sqrMagnitude < 0.0001f)
                    {
                        _lookSmoothed = Vector2.zero;
                        _lookVelocity = Vector2.zero;
                    }
                    _yaw += _lookSmoothed.x * settings.OrbitSensitivity * dt;
                    _pitch -= _lookSmoothed.y * settings.PitchSensitivity * dt;
                }

                _pitch = Mathf.Clamp(_pitch, settings.MinPitch, settings.MaxPitch);
                    ApplyAutoYaw(dt, playerActivelyLooking);
                ApplySoftFramingHint(dt, playerActivelyLooking);
            }

            var targetPos = followTarget.position;
            var desiredLead = Vector3.zero;
            // Look ahead only when the movement is following the player's current
            // camera-relative intent. Boss/contact knockback can leave a large
            // planar velocity while the player is holding the opposite direction;
            // following that impulse pushes the camera toward the blocker and makes
            // recovery feel like it is dragging the view with Splat's hit arc.
            if (_motor != null)
            {
                var planarVelocity = _motor.PlanarVelocity;
                var cameraForward = cameraPivot.forward;
                var cameraRight = cameraPivot.right;
                cameraForward.y = 0f;
                cameraRight.y = 0f;
                cameraForward.Normalize();
                cameraRight.Normalize();
                var moveIntent = input != null
                    ? cameraForward * input.Move.y + cameraRight * input.Move.x
                    : Vector3.zero;
                if (moveIntent.sqrMagnitude > 0.01f && planarVelocity.sqrMagnitude > 0.25f)
                {
                    // Fade the lead through turns and braking instead of snapping
                    // it off at a single alignment threshold.
                    var alignment = Vector3.Dot(planarVelocity.normalized, moveIntent.normalized);
                    var confidence = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.85f, alignment));
                    // Ease out low-speed contact jitter and keep strafing from
                    // pushing Splat toward the opposite screen edge.
                    float speedWeight = Mathf.SmoothStep(0f, 1f,
                        Mathf.InverseLerp(0.5f, 2.5f, planarVelocity.magnitude));
                    float forwardWeight = Mathf.Lerp(0.65f, 1f,
                        Mathf.Abs(Vector3.Dot(planarVelocity.normalized, cameraForward)));
                    desiredLead = Vector3.ClampMagnitude(planarVelocity * 0.12f, 0.85f)
                        * confidence * speedWeight * forwardWeight;
                }
            }

            // Ease the look-ahead through turns and stops; a hit impulse must not
            // drag the view in the direction of knockback.
            _smoothedLead = Vector3.Lerp(_smoothedLead, desiredLead,
                1f - Mathf.Exp(-(desiredLead.sqrMagnitude > 0.01f ? 5f : 9f) * dt));
            targetPos += _smoothedLead;

            if (_motor != null)
            {
                if (!_motor.IsGrounded)
                {
                    _wasAirborne = true;
                    _descentSpeed = Mathf.Max(_descentSpeed, -_motor.VerticalVelocity);
                }
                else if (_wasAirborne)
                {
                    _landingFraming = Mathf.Clamp01(_descentSpeed / 14f);
                    _wasAirborne = false;
                    _descentSpeed = 0f;
                }
                if (Time.unscaledTime >= _nextBossLookup && _framingBoss == null)
                {
                    _nextBossLookup = Time.unscaledTime + 1f;
                    _framingBoss = FindAnyObjectByType<SpaceAndCrafts.AI.ScrapStormSentinel>();
                    _framingRelay = _framingBoss != null ? _framingBoss.GetComponentInChildren<SpaceAndCrafts.AI.BossWeakPoint>(true) : null;
                }
            }
            _landingFraming = Mathf.MoveTowards(_landingFraming, 0f, 3.8f * dt);
            var combatTarget = _framingBoss != null && _framingBoss.IsEncounterActive
                && (_framingBoss.transform.position - followTarget.position).sqrMagnitude < 625f ? 1f : 0f;
            _combatFraming = Mathf.Lerp(_combatFraming, combatTarget,
                1f - Mathf.Exp(-(combatTarget > _combatFraming ? 3f : 5f) * dt));

            var currentFollowPosition = transform.position;
            var horizontalCurrent = new Vector3(currentFollowPosition.x, 0f, currentFollowPosition.z);
            var horizontalTarget = new Vector3(targetPos.x, 0f, targetPos.z);
            var horizontalVelocity = new Vector3(_followVelocity.x, 0f, _followVelocity.z);
            var horizontalPosition = Vector3.SmoothDamp(
                horizontalCurrent,
                horizontalTarget,
                ref horizontalVelocity,
                settings.FollowSmoothTime, Mathf.Infinity, dt);

            // Large jump and touchdown velocities made the shared X/Y/Z damping
            // leave Splat near the bottom crop for several frames after landing.
            // Keep the deliberate planar camera ease while letting vertical motion
            // recenter promptly enough to preserve the full character silhouette.
            var verticalVelocity = _followVelocity.y;
            var verticalFollowSmoothTime = Mathf.Max(0.0001f,
                Mathf.Min(settings.FollowSmoothTime, 0.05f));
            var verticalPosition = Mathf.SmoothDamp(
                currentFollowPosition.y,
                targetPos.y,
                ref verticalVelocity,
                verticalFollowSmoothTime, Mathf.Infinity, dt);

            transform.position = new Vector3(
                horizontalPosition.x,
                verticalPosition,
                horizontalPosition.z);
            _followVelocity = new Vector3(
                horizontalVelocity.x,
                verticalVelocity,
                horizontalVelocity.z);

            if (_landingShadow == null && _motor != null)
            {
                _landingShadow = _motor.GetComponent<PlayerLandingShadow>();
            }

            var shadowHeight = _landingShadow != null && _landingShadow.IsVisibleForDiagnostics
                ? _landingShadow.VerticalGapForDiagnostics
                : 0f;
            // During a jump, split the camera's attention between Splat and the
            // projected landing point. This brings the shadow up from the bottom
            // edge without changing the camera's follow target or jump physics.
            var targetFocusDrop = _motor != null && !_motor.IsGrounded
                ? Mathf.Min(shadowHeight * 0.32f, 0.65f)
                : 0f;
            _airborneFocusDrop = Mathf.SmoothDamp(_airborneFocusDrop, targetFocusDrop,
                ref _airborneFocusDropVelocity, 0.12f);
            var focusHeight = Mathf.Max(0.2f, settings.FocusHeight - _airborneFocusDrop);
            cameraPivot.localPosition = Vector3.up * focusHeight;

            // Short hops and Boing launches are the common platforming arcs in
            // Level 1. A 4 m normalization barely tilted the camera on a 2.1 m
            // hop, leaving most of the landing shadow below the viewport during
            // descent. Reach the authored tilt sooner while retaining the same
            // serialized angle cap for long falls.
            var shadowReadability01 = Mathf.Clamp01(shadowHeight / 2f);
            var targetAirborneTilt = _motor != null && !_motor.IsGrounded
                ? airborneLandingReadabilityTilt * shadowReadability01
                : 0f;
            _airborneTilt = Mathf.SmoothDamp(_airborneTilt, targetAirborneTilt,
                ref _airborneTiltVelocity, airborneTiltSmoothTime);

            // Ignore small terrain-normal fluctuations and fade slope assistance
            // with actual travel speed. Manual look takes priority over the assist.
            var targetSlopePitch = 0f;
            if (_motor != null && _motor.IsGrounded)
            {
                var velocity = _motor.LastAppliedPlanarVelocity;
                var speed = velocity.magnitude;
                if (speed > 0.5f)
                {
                    var normal = _motor.GroundNormal;
                    var grade = Vector3.Dot(velocity / speed, new Vector3(normal.x, 0f, normal.z));
                    var usableGrade = Mathf.Sign(grade) * Mathf.Max(0f, Mathf.Abs(grade) - 0.035f);
                    var travelWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 3f, speed));
                    var lookWeight = 1f - Mathf.Clamp01(_lookSmoothed.magnitude * 2f);
                    targetSlopePitch = Mathf.Clamp(-usableGrade * 10f, -4f, 6f)
                        * travelWeight * lookWeight;
                }
            }
            var slopeRate = Mathf.Abs(targetSlopePitch) < Mathf.Abs(_slopePitchAssist) ? 3f : 5f;
            _slopePitchAssist = Mathf.Lerp(_slopePitchAssist, targetSlopePitch, 1f - Mathf.Exp(-slopeRate * dt));

            // Fade automatic pitch assistance while the player is looking.
            // Keep the assistance integrators warm so releasing look does not snap.
            var assistTarget = Time.time - _lastManualLookTime > 0.7f ? 1f : 0f;
            _framingAssistWeight = Mathf.Lerp(_framingAssistWeight, assistTarget,
                1f - Mathf.Exp(-(assistTarget < _framingAssistWeight ? 16f : 4f) * dt));
            var framedPitch = Mathf.Clamp(_pitch + (_airborneTilt + _slopePitchAssist) * _framingAssistWeight,
                settings.MinPitch, settings.MaxPitch);
            cameraPivot.rotation = Quaternion.Euler(framedPitch, _yaw, 0f);

            var speed01 = _motor != null ? Mathf.Clamp01(_motor.PlanarVelocity.magnitude / 8.2f) : 0f;
            var hintDist = _hasSoftHint ? _softHintExtraDistance * _softHintWeight : 0f;
            // Crafted flights benefit from a little extra view of the landing area.
            // Keep orbit input untouched and let the normal collision solver constrain
            // the extended arm. Fade back on landing or when launch proof expires.
            var craftedFlight = _motor != null && !_motor.IsGrounded
                && _motor.WasRecentlyLaunchedByCraftedInvention ? 1f : 0f;
            _craftedFlightFraming = Mathf.Lerp(_craftedFlightFraming, craftedFlight,
                1f - Mathf.Exp(-6f * dt));
            // Keep moving spray readable without changing the player-owned orbit
            // or the center-screen water ray. Ease out after release.
            float waterAimTarget = input != null && input.WaterGunHeld && Time.timeScale > .01f ? 1f : 0f;
            _waterAimFraming = Mathf.Lerp(_waterAimFraming, waterAimTarget,
                1f - Mathf.Exp(-(waterAimTarget > _waterAimFraming ? 8f : 4f) * dt));
            var preferredArmDistance = settings.Distance + hintDist + 0.65f * _craftedFlightFraming
                + 0.5f * _combatFraming + 0.25f * _landingFraming + 0.35f * _waterAimFraming;
            var desiredDistance = preferredArmDistance;
            if (collision != null)
            {
                desiredDistance = collision.ResolveDistance(desiredDistance, settings.HorizontalOffset);
            }

            // Collision pull-in must be immediate: easing through the resolved arm
            // distance can leave the lens inside the obstruction for several frames.
            if (desiredDistance < _currentDistance)
            {
                _currentDistance = desiredDistance;
            }
            else
            {
                _currentDistance = Mathf.Lerp(_currentDistance, desiredDistance,
                    1f - Mathf.Exp(-9f * dt));
            }
            _punchOffset = PlayerCameraPreferences.ReduceCameraShake
                ? Vector3.zero
                : Vector3.Lerp(_punchOffset, Vector3.zero, 1f - Mathf.Exp(-16f * dt));

            var heightTarget = settings.Height + speed01 * 0.16f;
            _currentHeightOffset = Mathf.Lerp(_currentHeightOffset, heightTarget, 1f - Mathf.Exp(-5f * dt));

            var desiredLocal = new Vector3(settings.HorizontalOffset, _currentHeightOffset, -_currentDistance) + _punchOffset;
            var desiredWorld = cameraPivot.TransformPoint(desiredLocal);
            var targetGroundLift = collision != null ? collision.ResolveGroundClearanceLift(desiredWorld) : 0f;
            var liftRate = targetGroundLift > _groundLiftSmoothed ? 18f : 7f;
            _groundLiftSmoothed = Mathf.Lerp(_groundLiftSmoothed, targetGroundLift, 1f - Mathf.Exp(-liftRate * dt));

            if (_groundLiftSmoothed > 0.001f)
            {
                desiredWorld.y += _groundLiftSmoothed;
            }

            // Ground-clearance lift changes the orbit arm after ResolveDistance.
            // Validate the final lens volume against that exact path before placing it.
            if (collision != null)
            {
                // Use the same raised, laterally offset orbit origin as ResolveDistance.
                // Starting this last cast at the player's body pivot sweeps it through
                // ground and creek-bank geometry that the actual camera arm never crosses.
                var finalCastOrigin = cameraPivot.TransformPoint(
                    new Vector3(settings.HorizontalOffset, _currentHeightOffset, 0f));
                desiredWorld = collision.ResolveFinalCameraPosition(finalCastOrigin, desiredWorld);

                // A close wall/terrain surface can collapse the normal arm until Splat
                // fills or vanishes from the frame. Search a few collision-tested side/up
                // orbits only in that case; never force the configured minimum through
                // an obstacle. The ordinary authored orbit remains unchanged when clear.
                var resolvedArmDistance = Vector3.Distance(finalCastOrigin, desiredWorld);
                var minimumReadableArmDistance = Mathf.Max(
                    settings.MinimumCollisionDistance, settings.Distance * 0.85f);
                // Waypoint hints may lengthen the normal orbit to show more of the
                // route. If landscape collision collapses it below the authored base
                // arm, let recovery use that base arm instead of searching from the
                // still-obstructed hint extension.
                var recoveryArmDistance = resolvedArmDistance < minimumReadableArmDistance
                    ? settings.Distance
                    : preferredArmDistance;
                var preferredWorld = cameraPivot.TransformPoint(new Vector3(
                    settings.HorizontalOffset, _currentHeightOffset, -Mathf.Max(
                        recoveryArmDistance, settings.MinimumCollisionDistance)) + _punchOffset);
                preferredWorld.y += _groundLiftSmoothed;
                // Treat a heavily shortened arm as a framing failure even when it
                // remains above the hard lens-to-player safety minimum. At creek
                // level, the old 2 m threshold let the landscape hold the camera at
                // roughly half its authored reach, leaving Splat small and vulnerable
                // to foreground overlap. Alternate orbits still require full collision
                // and focus-sightline validation before they can replace this view.
                if (collision.TryResolveAlternateOrbitPosition(finalCastOrigin, desiredWorld,
                        preferredWorld, cameraPivot.position,
                        minimumReadableArmDistance, out var alternateOrbitPosition))
                {
                    // Follow the moving orbit origin while easing between safe
                    // recovery choices. Never interpolate through a wall.
                    var targetOffset = alternateOrbitPosition - finalCastOrigin;
                    var blendedOffset = _hasRecoveryOffset
                        ? Vector3.Lerp(_recoveryOffset, targetOffset, 1f - Mathf.Exp(-9f * dt))
                        : targetOffset;
                    var blendedPosition = finalCastOrigin + blendedOffset;
                    desiredWorld = collision.IsRecoveryPoseSafe(finalCastOrigin, blendedPosition, cameraPivot.position)
                        ? blendedPosition : alternateOrbitPosition;
                    _recoveryOffset = desiredWorld - finalCastOrigin;
                    _hasRecoveryOffset = true;
                }
                else
                {
                    // Ease back from a side orbit only while the entire blended
                    // pose remains clear. Manual look and scripted shots win.
                    if (_hasRecoveryOffset && Time.time - _lastManualLookTime > .2f
                        && !_guideActive && !_guideReturnPending && !_recentering)
                    {
                        var normalOffset = desiredWorld - finalCastOrigin;
                        var offset = Vector3.Lerp(_recoveryOffset, normalOffset, 1f - Mathf.Exp(-6f * dt));
                        var candidate = finalCastOrigin + offset;
                        if ((offset - normalOffset).sqrMagnitude > .0025f
                            && collision.IsRecoveryPoseSafe(finalCastOrigin, candidate, cameraPivot.position))
                        {
                            desiredWorld = candidate;
                            _recoveryOffset = offset;
                        }
                        else _hasRecoveryOffset = false;
                    }
                    else _hasRecoveryOffset = false;
                }
            }
            gameCamera.transform.position = desiredWorld;

            // Aim the lens back at the pivot so Splat and the route ahead share a balanced frame.
            var cameraToFocus = cameraPivot.position - gameCamera.transform.position;
            // On open ground, leave room for the horizon and celestial landmarks.
            // Yield to manual look, scripted shots, combat and landing framing.
            var skyLiftTarget = _motor != null && _motor.IsGrounded && !_guideActive &&
                !_guideReturnPending && !_recentering && _combatFraming < .1f &&
                _landingFraming < .1f && Time.time - _lastManualLookTime > .7f &&
                Mathf.Abs(_pitch - startingPitch) < 10f ? Mathf.Min(_currentDistance * .065f, .5f) : 0f;
            _skyFramingLift = Mathf.Lerp(_skyFramingLift, skyLiftTarget, 1f - Mathf.Exp(-3f * dt));
            cameraToFocus += Vector3.up * _skyFramingLift;
            // Keep movement yaw and collision casts unchanged. A small lens-only
            // adjustment shares the frame with the landing direction or Rattle.
            // Manual orbit and scripted shots always take precedence.
            var attention = Vector3.zero;
            var manualQuiet = Mathf.Clamp01((Time.time - _lastManualLookTime - .25f) / .6f);
            if (!_guideActive && !_guideReturnPending && !_recentering && manualQuiet > 0f)
            {
                if (_motor != null && !_motor.IsGrounded)
                {
                    attention = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(_motor.PlanarVelocity,
                        Vector3.up) * .085f, .65f) * Mathf.Clamp01(shadowHeight / 1.5f);
                }
                else if (_combatFraming > .01f && _framingBoss != null)
                {
                    // During an opening, favor the reachable relay over the chassis.
                    // Manual orbit still owns the lens whenever the player looks.
                    var focus = _framingRelay != null && _framingRelay.IsExposed
                        ? _framingRelay.transform.position
                        : _framingBoss.transform.position + Vector3.up * 1.4f;
                    var toBoss = focus - cameraPivot.position;
                    var angle = Vector3.Angle(cameraToFocus, toBoss);
                    // Avoid pulling the view toward a boss behind the player.
                    var visibility = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(35f, 75f, angle));
                    attention = Vector3.ClampMagnitude(toBoss, 1f) * .65f * _combatFraming * visibility;
                    // Include the floor beneath Rattle during the slam warning so
                    // the danger area stays in view. Manual orbit still wins.
                    attention.y -= .45f * _framingBoss.SlamTelegraphWeightForVisuals
                        * _combatFraming * visibility;
                }
                else if (_motor != null && _motor.IsGrounded && input != null)
                {
                    // Share a little more of the path ahead during deliberate ground
                    // travel. Do not follow sideways impulses or backward movement.
                    var forward = Vector3.ProjectOnPlane(cameraPivot.forward, Vector3.up).normalized;
                    var right = Vector3.Cross(Vector3.up, forward);
                    var intent = forward * input.Move.y + right * input.Move.x;
                    var velocity = Vector3.ProjectOnPlane(_motor.PlanarVelocity, Vector3.up);
                    if (intent.sqrMagnitude > .01f && velocity.sqrMagnitude > .25f)
                    {
                        var alignment = Mathf.Clamp01(Vector3.Dot(intent.normalized, velocity.normalized));
                        var ahead = Mathf.Clamp01(Vector3.Dot(forward, velocity.normalized));
                        var strength = speed01 * alignment * ahead * (1f - _combatFraming) * (1f - _landingFraming);
                        attention = (forward * .45f - Vector3.up * .18f) * strength;
                    }
                }
                attention *= manualQuiet;
            }
            _lensAttentionOffset = Vector3.Lerp(_lensAttentionOffset, attention,
                1f - Mathf.Exp(-(manualQuiet < .1f ? 14f : 6f) * dt));
            cameraToFocus += _lensAttentionOffset;
            // A nearby interaction can sit above or beside the orbit pivot.
            // Aim the lens at the actual socket while the orbit eases into place.
            // Manual look cancels the guide and smoothly releases this adjustment.
            float aimTargetWeight = _guideActive && _hasGuideAimPoint ? 1f : 0f;
            _guideAimWeight = Mathf.Lerp(_guideAimWeight, aimTargetWeight,
                1f - Mathf.Exp(-6f * dt));
            if (_guideAimWeight > .001f)
            {
                Vector3 aim = _guideAimPoint - gameCamera.transform.position;
                if (aim.sqrMagnitude > .0001f && cameraToFocus.sqrMagnitude > .0001f)
                    cameraToFocus = Vector3.Slerp(cameraToFocus, aim.normalized * cameraToFocus.magnitude, _guideAimWeight);
            }
            if (cameraToFocus.sqrMagnitude > 0.0001f)
            {
                gameCamera.transform.rotation = Quaternion.LookRotation(cameraToFocus, Vector3.up);
            }

            collision?.UpdateOcclusionFade();

            var hintFov = _hasSoftHint ? _softHintExtraFov * _softHintWeight : 0f;
            var fovBreath = settings.FieldOfView + speed01 * 2.5f + hintFov + 2f * _craftedFlightFraming
                + 1.5f * _combatFraming + 1.2f * _landingFraming - 2f * _waterAimFraming;
            gameCamera.fieldOfView = Mathf.Lerp(gameCamera.fieldOfView, fovBreath, 1f - Mathf.Exp(-5.5f * dt));
        }

        private void ApplySoftFramingHint(float dt, bool playerActivelyLooking)
        {
            if (!_hasSoftHint || playerActivelyLooking || _softHintWeight <= 0.01f
                || IsManualLookOwned(Time.time, _lastManualLookTime))
            {
                return;
            }

            var toPoi = _softHintPoint - transform.position;
            toPoi.y = 0f;
            if (toPoi.sqrMagnitude < 1f)
            {
                return;
            }

            var poiYaw = Quaternion.LookRotation(toPoi.normalized, Vector3.up).eulerAngles.y;
            var angleDiff = Mathf.Abs(Mathf.DeltaAngle(_yaw, poiYaw));
            // Only softly guide when the player is already roughly looking toward the landmark.
            if (angleDiff > 85f)
            {
                return;
            }

            _yaw = Mathf.LerpAngle(_yaw, poiYaw, 1f - Mathf.Exp(-1.35f * _softHintWeight * dt));
        }

        private bool IsPlayerActivelyLooking()
        {
            if (input == null)
            {
                return false;
            }

            if (input.LookIsMouseDelta)
            {
                // Mouse look is applied directly in pixels above. Treat small but
                // deliberate orbit adjustments as intent too, or forward auto-yaw
                // can start rotating against the camera while the player is looking.
                return input.Look.sqrMagnitude > MouseLookIntentThresholdPixels * MouseLookIntentThresholdPixels;
            }

            // StickControl already applies Unity's hardware deadzone. Any meaningful
            // value that survives it is player intent; a second camera threshold made
            // small, deliberate orbit input lose to hints and auto-yaw.
            if (input.LookIsGamepadStick)
            {
                return input.Look.sqrMagnitude > 0.000001f;
            }

            var threshold = settings != null ? Mathf.Max(0f, settings.AutoYawLookCancel) : 0.08f;
            return input.Look.magnitude >= threshold;
        }

        private void UpdateGameplayFacing()
        {
            if (_hasGameplayFacing || _motor == null || followTarget == null)
            {
                return;
            }

            var planarVelocity = _motor.PlanarVelocity;
            if (planarVelocity.sqrMagnitude < 0.25f)
            {
                return;
            }

            var facing = followTarget.forward;
            facing.y = 0f;
            if (facing.sqrMagnitude > 0.001f
                && Vector3.Dot(facing.normalized, planarVelocity.normalized) >= 0.5f)
            {
                _hasGameplayFacing = true;
            }
        }

        private void ApplyAutoYaw(float dt, bool playerActivelyLooking)
        {
            if (!settings.AutoYawEnabled || input == null)
            {
                _autoYawHold = 0f;
                return;
            }

            var moveMag = input.Move.magnitude;
            if (playerActivelyLooking || IsManualLookOwned(Time.time, _lastManualLookTime)
                || moveMag < settings.AutoYawMoveThreshold)
            {
                _autoYawHold = 0f;
                return;
            }

            // Keep lateral, backward, and diagonal movement camera-stable.
            // Turning to face any of those directions while movement is
            // camera-relative rotates the frame underneath the player and can
            // bend an intended straight run into an arc. Recenter only when
            // forward intent clearly dominates the sidestep component.
            var forwardIntent = Mathf.Max(0f, input.Move.y);
            var lateralIntent = Mathf.Abs(input.Move.x);
            if (forwardIntent < settings.AutoYawMoveThreshold
                || forwardIntent < lateralIntent * 1.2f)
            {
                _autoYawHold = 0f;
                return;
            }

            _autoYawHold += dt;
            if (_autoYawHold < settings.AutoYawDelay)
            {
                return;
            }

            Vector3 facing;
            if (_motor != null && _motor.PlanarVelocity.sqrMagnitude > 0.25f)
            {
                facing = _motor.PlanarVelocity;

                // External impulses (for example, a boss slam) can send Splat
                // sideways or backward while forward input is still held. Do
                // not rotate the camera to chase that impulse: the resulting
                // camera-relative control reversal makes recovery disorienting.
                var intentForward = cameraPivot != null ? cameraPivot.forward : transform.forward;
                var intentRight = cameraPivot != null ? cameraPivot.right : transform.right;
                intentForward.y = 0f;
                intentRight.y = 0f;
                intentForward.Normalize();
                intentRight.Normalize();
                var intent = intentForward * input.Move.y + intentRight * input.Move.x;
                if (intent.sqrMagnitude > 0.01f
                    && Vector3.Dot(facing.normalized, intent.normalized) < 0.35f)
                {
                    _autoYawHold = 0f;
                    return;
                }
            }
            else
            {
                // Fall back to camera-relative move intent when velocity is still winding up.
                var forward = transform.forward;
                var right = transform.right;
                forward.y = 0f;
                right.y = 0f;
                forward.Normalize();
                right.Normalize();
                facing = forward * input.Move.y + right * input.Move.x;
            }

            facing.y = 0f;
            if (facing.sqrMagnitude < 0.01f)
            {
                return;
            }

            var desiredYaw = Quaternion.LookRotation(facing.normalized, Vector3.up).eulerAngles.y;
            var strength = Mathf.Max(0.01f, settings.AutoYawStrength);
            _yaw = Mathf.LerpAngle(_yaw, desiredYaw, 1f - Mathf.Exp(-strength * dt));
        }

    }
}
