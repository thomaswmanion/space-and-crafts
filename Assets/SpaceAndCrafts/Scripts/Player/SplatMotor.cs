using SpaceAndCrafts.Art;
using UnityEngine;
using Unity.Profiling;

namespace SpaceAndCrafts.Player
{
    /// <summary>
    /// Third-person CharacterController motor tuned for Mario Galaxy / Odyssey feel:
    /// crisp camera-relative movement, snappy skid-turn reversal, variable jump height
    /// with buoyant apex hang-time, generous coyote time & jump buffer, smooth rolling-hill
    /// slope contact, and responsive bounce/launch arcs.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class SplatMotor : MonoBehaviour
    {
        private static readonly ProfilerMarker UpdateMarker = new ProfilerMarker("SplatMotor.Update");
        public const float PlatformContactSkinWidth = 0.03f;
        public const int DefaultWalkableGroundMask = 1 << 0;

        [SerializeField] private SplatMotorSettings settings;
        [SerializeField] private SplatInputReader input;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private float craftedLaunchProofDuration = 3.2f;

        private CharacterController _controller;
        private Vector3 _velocity;
        private Vector3 _groundNormal = Vector3.up;
        private Vector3 _groundSupportPoint;
        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private bool _descendingJumpQueued;
        private float _bufferedJumpHoldRemaining;
        private const float BufferedJumpMinimumHold = 0.085f;
        private float _landingResponseUntil = -1f;
        private Vector3 _wallNormalThisMove;
        private Vector3 _kickWallNormal;
        private Collider _kickWallCollider;
        private float _kickWallContactAt = -100f;
        private float _nextWallKickAt;
        private float _wallKickActiveUntil;
        private bool _resolvingMove;
        private bool _jumpCutAvailable;
        private float _ungroundedLockout;
        private bool _skipGravityThisFrame;
        private float _moveBoostMultiplier = 1f;
        private float _moveBoostUntil;
        private float _unsteeredPlanarLaunchCarryUntil;
        private float _floatUntil;
        private bool _groundPounding;
        private float _craftedLaunchProvenUntil;
        private float _nextSkidDustTime;
        private float _lastAirborneFeetY = float.NaN;
        private int _airborneStompSequenceId;
        private int _consumedAirborneStompSequenceId = -1;
        private int _landingSequenceId;
        private int _consumedLandingStompSequenceId = -1;
        private readonly RaycastHit[] _groundSupportHits = new RaycastHit[8];
        private const float MinimumGroundNormalY = 0.65f;
        private const float StompBounceContactGraceSeconds = 0.22f;
        private float _stompBounceProtectedUntil;
        private Vector3 _aimFacingDirection;
        private bool _aimFacingActive;
        private float _airTurnSign = 1f;

        public Collider LastWallKickSurfaceForDiagnostics { get; private set; }
        public float LastWallKickTimeForDiagnostics { get; private set; } = -100f;
        public int WallKickCountForDiagnostics { get; private set; }
        public bool IsWallKicking => Time.time < _wallKickActiveUntil;
        public bool WallKickActiveForDiagnostics => IsWallKicking;
        public bool IsGrounded { get; private set; }
        public string LastObstructionForDiagnostics { get; private set; } = "";
        public Vector3 LastObstructionNormalForDiagnostics { get; private set; }
        public float LastObstructionTimeForDiagnostics { get; private set; } = -100f;
        public Vector3 RequestedMoveForDiagnostics { get; private set; }
        public Vector3 GroundNormal => _groundNormal;
        /// <summary>The walkable contact selected by the motor's current grounding probe.</summary>
        public Vector3 GroundSupportPoint => _groundSupportPoint;
        public float GroundSlopeAngle => Vector3.Angle(_groundNormal, Vector3.up);
        public bool IsSkidding { get; private set; }
        public bool IsAtJumpApex => !IsGrounded && !_groundPounding && settings != null
            && Mathf.Abs(_velocity.y) <= Mathf.Max(0.1f, settings.ApexHangVelocityThreshold);
        public int GroundSupportMask => settings != null && settings.GroundMask.value != 0
            ? settings.GroundMask.value
            : DefaultWalkableGroundMask;
        public float LastLandingImpactSpeed { get; private set; }
        public Vector3 LastLandingPlanarVelocity { get; private set; }
        public float LastLandingTime { get; private set; } = -1f;
        public float LastLandingApproachFeetY { get; private set; } = float.NaN;
        public float LastLandingPreviousAirborneFeetY { get; private set; } = float.NaN;
        public float LastLandingFeetY { get; private set; } = float.NaN;
        public Vector3 LastLandingPosition { get; private set; }
        public int LastLandingSequenceId => _landingSequenceId;
        public bool LastLandingFromCraftedLaunch { get; private set; }
        public int AirborneStompSequenceId => _airborneStompSequenceId;
        public bool IsGroundPounding => _groundPounding;
        public int GroundPoundStartCountForDiagnostics { get; private set; }
        public bool IsStompBounceProtected => Time.time < _stompBounceProtectedUntil;
        public bool WalkableSupportUnderCapsuleForDiagnostics => HasWalkableSupportBelow();
        public int WalkableSupportProbeIndexForDiagnostics { get; private set; } = -1;
        public Vector3 PlanarVelocity => new Vector3(_velocity.x, 0f, _velocity.z);
        public Vector3 LastRequestedMoveForDiagnostics { get; private set; }
        public Vector3 LastAppliedMoveForDiagnostics { get; private set; }
        /// <summary>Planar world speed measured from the CharacterController's actual prior-frame displacement.</summary>
        public Vector3 LastAppliedPlanarVelocity { get; private set; }
        public float VerticalVelocity => _velocity.y;
        public float EstimatedJumpFlightSeconds => settings != null
            ? 2f * Mathf.Sqrt(2f * Mathf.Max(0f, settings.JumpHeight)
                / Mathf.Max(0.1f, Mathf.Abs(settings.Gravity)))
            : 0.8f;
        public bool WasRecentlyLaunchedByCraftedInvention => Time.time < _craftedLaunchProvenUntil;

        public event System.Action Landed;
        public event System.Action Jumped;
        public event System.Action<Vector3> SkidTurned;

        /// <summary>Zero locomotion state after checkpoint warp so fall momentum cannot carry over.</summary>
        public void HardResetState()
        {
            _velocity = Vector3.zero;
            _kickWallContactAt = -100f;
            _kickWallCollider = null;
            LastWallKickSurfaceForDiagnostics = null;
            LastWallKickTimeForDiagnostics = -100f;
            _nextWallKickAt = 0f;
            _wallKickActiveUntil = 0f;
            _groundNormal = Vector3.up;
            IsSkidding = false;
            _coyoteTimer = 0f;
            _jumpBufferTimer = 0f;
            _descendingJumpQueued = false;
            _bufferedJumpHoldRemaining = 0f;
            _landingResponseUntil = -1f;
            _jumpCutAvailable = false;
            _ungroundedLockout = 0f;
            _skipGravityThisFrame = false;
            _moveBoostMultiplier = 1f;
            _moveBoostUntil = 0f;
            _floatUntil = 0f;
            _groundPounding = false;
            _stompBounceProtectedUntil = 0f;
            _craftedLaunchProvenUntil = 0f;
            _unsteeredPlanarLaunchCarryUntil = 0f;
            LastLandingImpactSpeed = 0f;
            LastLandingPlanarVelocity = Vector3.zero;
            LastLandingTime = -1f;
            LastLandingFromCraftedLaunch = false;
            LastAppliedPlanarVelocity = Vector3.zero;
            LastLandingApproachFeetY = float.NaN;
            LastLandingPreviousAirborneFeetY = float.NaN;
            LastLandingFeetY = float.NaN;
            LastLandingPosition = transform.position;
            _lastAirborneFeetY = float.NaN;
            _aimFacingActive = false;
            _aimFacingDirection = Vector3.zero;
            _airTurnSign = 1f;
            _airborneStompSequenceId = 0;
            _consumedAirborneStompSequenceId = -1;
            _landingSequenceId = 0;
            _consumedLandingStompSequenceId = -1;
        }

        /// <summary>Allows only one Mite to consume a single airborne stomp arc.</summary>
        public bool TryConsumeAirborneStompContact()
        {
            if (_airborneStompSequenceId <= 0
                || _consumedAirborneStompSequenceId == _airborneStompSequenceId)
            {
                return false;
            }

            _consumedAirborneStompSequenceId = _airborneStompSequenceId;
            return true;
        }

        /// <summary>Allows only one Mite to consume a single hard landing.</summary>
        public bool TryConsumeLandingStompContact()
        {
            if (_landingSequenceId <= 0
                || _consumedLandingStompSequenceId == _landingSequenceId)
            {
                return false;
            }

            _consumedLandingStompSequenceId = _landingSequenceId;
            return true;
        }

        /// <summary>
        /// Temporarily face an aimed action while keeping movement camera-relative.
        /// Clear the override when aiming ends so ordinary movement resumes owning facing.
        /// </summary>
        public void SetAimFacingDirection(Vector3 worldDirection)
        {
            worldDirection.y = 0f;
            if (worldDirection.sqrMagnitude < 0.0001f)
            {
                ClearAimFacingDirection();
                return;
            }

            _aimFacingDirection = worldDirection.normalized;
            _aimFacingActive = true;
        }

        public void ClearAimFacingDirection()
        {
            _aimFacingActive = false;
            _aimFacingDirection = Vector3.zero;
        }

        /// <summary>Used by inventions like Boing-O-Matic. Replaces vertical velocity when upward.</summary>
        public void ApplyLaunch(Vector3 worldVelocity, float unsteeredPlanarCarrySeconds = 0f)
        {
            // Only ApplyCraftedLaunch may grant invention-hit proof. Generic
            // launches such as boss knockback, rescue lifts, and enemy hits
            // must invalidate any proof left by an earlier spring.
            _craftedLaunchProvenUntil = 0f;
            _unsteeredPlanarLaunchCarryUntil = Time.time + Mathf.Max(0f, unsteeredPlanarCarrySeconds);
            _velocity.x = worldVelocity.x;
            _velocity.z = worldVelocity.z;
            if (worldVelocity.y > _velocity.y)
            {
                _velocity.y = worldVelocity.y;
            }

            _coyoteTimer = 0f;
            _jumpCutAvailable = false;
            _descendingJumpQueued = false;
            _bufferedJumpHoldRemaining = 0f;
            _skipGravityThisFrame = true;
            BeginAirborne();
            if (worldVelocity.y > 0.1f)
            {
                SeparateFromGround(0.06f);
            }

            Jumped?.Invoke();
        }

        /// <summary>Marks a launch from a crafted traversal tool for invention-gated encounters.</summary>
        public void ApplyCraftedLaunch(Vector3 worldVelocity, float planarCarrySeconds = 0f)
        {
            ApplyLaunch(worldVelocity, planarCarrySeconds);
            _craftedLaunchProvenUntil = Time.time + Mathf.Max(0.1f, craftedLaunchProofDuration);
        }

        /// <summary>Mario-style bouncy hop after stomping a craft enemy. Holding Jump boosts height.</summary>
        public void ApplyStompBounce(float bounceHeight = -1f, bool allowHoldBoost = true)
        {
            var gravityAbs = settings != null ? Mathf.Max(0.1f, Mathf.Abs(settings.Gravity)) : 46f;
            var targetHeight = bounceHeight > 0f
                ? bounceHeight
                : (settings != null ? Mathf.Max(0.8f, settings.StompBounceHeight) : 2.1f);
            if (allowHoldBoost && input != null && input.JumpHeld)
            {
                var holdMult = settings != null ? Mathf.Max(1f, settings.StompBounceHoldMultiplier) : 1.35f;
                targetHeight *= holdMult;
            }

            var bounceVelocity = Mathf.Sqrt(2f * gravityAbs * targetHeight);
            _groundPounding = false;
            _stompBounceProtectedUntil = Time.time + StompBounceContactGraceSeconds;
            _velocity.y = Mathf.Max(_velocity.y, bounceVelocity);
            _coyoteTimer = 0f;
            _jumpBufferTimer = 0f;
            _descendingJumpQueued = false;
            _bufferedJumpHoldRemaining = 0f;
            _jumpCutAvailable = true;
            _skipGravityThisFrame = true;
            BeginAirborne();
            SeparateFromGround(0.06f);
            Jumped?.Invoke();
        }

        /// <summary>Temporary planar speed multiplier for invention teach pads.</summary>
        public void ApplyTemporaryMoveBoost(float multiplier, float durationSeconds)
        {
            _moveBoostMultiplier = Mathf.Max(1f, multiplier);
            _moveBoostUntil = Time.time + Mathf.Max(0.05f, durationSeconds);
        }

        /// <summary>Brief low-gravity float used by bubble / seed teach beats.</summary>
        public void ApplyBriefFloat(float durationSeconds, float liftSpeed = 3.5f)
        {
            _floatUntil = Time.time + Mathf.Max(0.05f, durationSeconds);
            ApplyLaunch(Vector3.up * liftSpeed);
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (GetComponent<PlayerLandingShadow>() == null)
            {
                gameObject.AddComponent<PlayerLandingShadow>();
            }

            // The shared prefab's 8 cm controller skin leaves a visible gap over
            // the shallow traversal-pad colliders. Keep the collision margin small
            // enough for clean ledge contact while preserving Unity's anti-sticking
            // margin for this 48 cm radius capsule.
            if (_controller != null && _controller.skinWidth > PlatformContactSkinWidth)
            {
                _controller.skinWidth = PlatformContactSkinWidth;
            }
            TryBindCamera();
        }

        private void Start()
        {
            TryBindCamera();
        }

        private void TryBindCamera()
        {
            if (cameraTransform == null && UnityEngine.Camera.main != null)
            {
                cameraTransform = UnityEngine.Camera.main.transform;
            }
        }

        private void Update()
        {
            using var markerScope = UpdateMarker.Auto();
            if (settings == null || input == null)
            {
                return;
            }

            if (cameraTransform == null)
            {
                TryBindCamera();
            }

            // Cap dt so hitchy/batchmode frames don't crush jump apex / accel feel.
            var dt = Mathf.Min(Time.deltaTime, 1f / 30f);

            if (_ungroundedLockout > 0f)
            {
                _ungroundedLockout -= dt;
            }

            UpdateGrounding();
            UpdateTimers(dt);
            TryGroundPound();
            ApplyMove(dt);
            TryJump(dt);
            ApplyGravity(dt);
            var moveStep = ComputeFrameDisplacement(dt);
            LastRequestedMoveForDiagnostics = moveStep;
            var beforeMove = transform.position;
            var feetBeforeMoveY = _controller.bounds.min.y;
            _wallNormalThisMove = Vector3.zero;
            RequestedMoveForDiagnostics = moveStep;
            _resolvingMove = true;
            _controller.Move(moveStep);
            _resolvingMove = false;
            if (_wallNormalThisMove.sqrMagnitude > 0.01f && !_groundPounding)
            {
                // Remove only velocity into the wall. Preserve the tangent so
                // steering along a ledge feels immediate after brushing it.
                var planar = new Vector3(_velocity.x, 0f, _velocity.z);
                var intoWall = Vector3.Dot(planar, _wallNormalThisMove);
                if (intoWall < 0f)
                {
                    planar -= _wallNormalThisMove * intoWall;
                    _velocity.x = planar.x;
                    _velocity.z = planar.z;
                }
            }
            LastAppliedMoveForDiagnostics = transform.position - beforeMove;
            var frameDuration = Mathf.Max(Time.deltaTime, 0.0001f);
            LastAppliedPlanarVelocity = new Vector3(
                LastAppliedMoveForDiagnostics.x,
                0f,
                LastAppliedMoveForDiagnostics.z) / frameDuration;
            // Reconcile contact after the controller's actual displacement so
            // landing/grounded consumers don't remain one frame behind a new
            // support surface. The existing takeoff lockout still guards the
            // immediate post-jump controller contact reported by Unity.
            UpdateGrounding(feetBeforeMoveY);
            _lastAirborneFeetY = IsGrounded ? float.NaN : _controller.bounds.min.y;
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (!_resolvingMove) return;
            // Keep the latest steep contact briefly for opt-in traversal diagnostics.
            // Walkable ground contacts should not overwrite an obstruction.
            if (Mathf.Abs(hit.normal.y) < 0.65f && hit.collider != null)
            {
                LastObstructionForDiagnostics = hit.collider.name;
                LastObstructionNormalForDiagnostics = hit.normal;
                LastObstructionTimeForDiagnostics = Time.time;
            }
            if (Mathf.Abs(hit.normal.y) > 0.35f) return;
            var normal = Vector3.ProjectOnPlane(hit.normal, Vector3.up);
            if (normal.sqrMagnitude > 0.01f)
            {
                _wallNormalThisMove = normal.normalized;
                if (hit.collider != null && hit.collider.GetComponentInParent<SplatWallKickSurface>() != null)
                {
                    _kickWallCollider = hit.collider;
                    _kickWallNormal = normal.normalized;
                    _kickWallContactAt = Time.time;
                }
            }
        }

        private Vector3 ComputeFrameDisplacement(float dt)
        {
            // Project grounded planar motion onto rolling-hill terrain slopes and sloped
            // craft bridges so running downhill at full speed hugs the deck without micro-hopping.
            if (IsGrounded && _velocity.y <= 0f && _groundNormal.y < 0.999f && _groundNormal.y >= MinimumGroundNormalY)
            {
                var planar = new Vector3(_velocity.x, 0f, _velocity.z);
                if (planar.sqrMagnitude > 0.0001f)
                {
                    var planarSpeed = planar.magnitude;
                    var alongSlope = Vector3.ProjectOnPlane(planar, _groundNormal).normalized * planarSpeed;
                    var slopeFactor = Mathf.InverseLerp(1f, MinimumGroundNormalY, _groundNormal.y);
                    var stickForce = Mathf.Lerp(settings.GroundedStickForce, settings.SlopeStickForce, slopeFactor);
                    if (alongSlope.y < -0.01f)
                    {
                        // Extra downhill hug proportional to speed keeps CharacterController.isGrounded
                        // solid across fast sloped bridges and rolling meadow descents.
                        stickForce = Mathf.Min(stickForce, -planarSpeed * 1.45f);
                    }
                    var vertical = Mathf.Min(alongSlope.y, 0f) + stickForce;
                    return new Vector3(alongSlope.x, vertical, alongSlope.z) * dt;
                }
            }

            return _velocity * dt;
        }

        private void UpdateGrounding(float landingApproachFeetY = float.NaN)
        {
            var wasGrounded = IsGrounded;
            // isGrounded can stay true while the capsule scrapes the side of a
            // narrow platform. Confirm there is a walkable face beneath the
            // capsule center before pinning the run stance or suppressing gravity.
            // The jump lockout still prevents stale floor contact at takeoff.
            var controllerGrounded = _controller.isGrounded && _ungroundedLockout <= 0f
                && HasWalkableSupportBelow();
            IsGrounded = controllerGrounded;

            if (IsGrounded)
            {
                if (!wasGrounded)
                    LastLandingFromCraftedLaunch = WasRecentlyLaunchedByCraftedInvention;
                _craftedLaunchProvenUntil = 0f;
                _coyoteTimer = settings.CoyoteTime;
                if (!wasGrounded)
                {
                    // Preserve downward speed before the ground-stick force
                    // replaces it; the landing animation uses the real impact.
                    LastLandingImpactSpeed = Mathf.Max(0f, -_velocity.y);
                    LastLandingPlanarVelocity = new Vector3(_velocity.x, 0f, _velocity.z);
                    LastLandingTime = Time.time;
                    // Briefly restore steering authority after a hard landing.
                    // This never locks input or alters crafted airborne momentum.
                    _landingResponseUntil = Time.time + Mathf.Lerp(0.04f, 0.12f,
                        Mathf.InverseLerp(3f, 16f, LastLandingImpactSpeed));
                    LastLandingApproachFeetY = !float.IsNaN(landingApproachFeetY)
                        ? landingApproachFeetY
                        : _lastAirborneFeetY;
                    LastLandingPreviousAirborneFeetY = _lastAirborneFeetY;
                    LastLandingFeetY = _controller.bounds.min.y;
                    LastLandingPosition = transform.position;
                    _landingSequenceId++;
                }
                if (_velocity.y < 0f)
                {
                    var slopeFactor = Mathf.InverseLerp(1f, MinimumGroundNormalY, _groundNormal.y);
                    _velocity.y = Mathf.Lerp(settings.GroundedStickForce, settings.SlopeStickForce, slopeFactor);
                }

                if (!wasGrounded)
                {
                    if (_groundPounding)
                    {
                        // The impact absorbs some speed but keeps the run-up alive for a follow-up.
                        _velocity.x *= settings.GroundPoundLandingCarry;
                        _velocity.z *= settings.GroundPoundLandingCarry;
                    }

                    Landed?.Invoke();
                    _groundPounding = false;
                }
            }
            else
            {
                if (wasGrounded)
                {
                    // Walking off a ledge starts a new one-shot stomp arc even
                    // though no explicit jump method called BeginAirborne().
                    _airborneStompSequenceId++;
                }

                _groundNormal = Vector3.up;
                IsSkidding = false;
            }
        }

        private bool HasWalkableSupportBelow()
        {
            WalkableSupportProbeIndexForDiagnostics = -1;
            if (_controller == null || !_controller.enabled)
            {
                return false;
            }

            var bounds = _controller.bounds;
            var origin = new Vector3(bounds.center.x,
                bounds.min.y + _controller.skinWidth + 0.01f, bounds.center.z);
            // The controller can report a walkable Below contact on the uphill
            // rim of its capsule while the center support ray misses the same
            // slope by a few millimetres. Keep the check local to the capsule
            // foot plane, but give that ray enough margin to confirm the contact
            // on rolling hills as well as flat pads.
            var probeDistance = _controller.skinWidth + 0.18f;
            // A single center ray falsely drops the grounded state when a narrow
            // deck supports the capsule's sole area but not its exact center.
            // Sample a compact cross under the foot plane; IsGrounded still
            // requires CharacterController's Below contact, so a nearby floor
            // cannot ground a capsule that is simply falling beside a ledge.
            var sampleRadius = Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.32f;
            // Confirm support only against the authored ground layers. Using
            // DefaultRaycastLayers here let water, enemies, and phase walls
            // satisfy the visual-ground check even though GroundMask is the
            // player's configured contract for walkable surfaces.
            var groundMask = GroundSupportMask;
            for (var sample = 0; sample < 5; sample++)
            {
                var sampleOrigin = origin;
                switch (sample)
                {
                    case 1: sampleOrigin.x += sampleRadius; break;
                    case 2: sampleOrigin.x -= sampleRadius; break;
                    case 3: sampleOrigin.z += sampleRadius; break;
                    case 4: sampleOrigin.z -= sampleRadius; break;
                }

                var hitCount = Physics.RaycastNonAlloc(sampleOrigin, Vector3.down,
                    _groundSupportHits, probeDistance, groundMask,
                    QueryTriggerInteraction.Ignore);
                var nearestWalkableHit = default(RaycastHit);
                var nearestWalkableDistance = float.PositiveInfinity;
                for (var i = 0; i < hitCount; i++)
                {
                    var hit = _groundSupportHits[i];
                    if (hit.collider == null || hit.normal.y < MinimumGroundNormalY
                        || hit.transform == transform || hit.transform.IsChildOf(transform))
                    {
                        continue;
                    }

                    // RaycastNonAlloc does not guarantee hit order. When authored
                    // land and a trail deck overlap at a bank, choosing the first
                    // buffer entry can flip Splat's support normal/height frame to
                    // frame. Keep the nearest walkable face for this sample; at an
                    // equal-distance seam prefer the flatter surface.
                    if (hit.distance < nearestWalkableDistance - 0.0001f
                        || (Mathf.Abs(hit.distance - nearestWalkableDistance) <= 0.0001f
                            && hit.normal.y > nearestWalkableHit.normal.y))
                    {
                        nearestWalkableHit = hit;
                        nearestWalkableDistance = hit.distance;
                    }
                }

                if (nearestWalkableHit.collider != null)
                {
                    WalkableSupportProbeIndexForDiagnostics = sample;
                    _groundNormal = nearestWalkableHit.normal.normalized;
                    _groundSupportPoint = nearestWalkableHit.point;
                    return true;
                }
            }

            return false;
        }

        private void TryGroundPound()
        {
            // Stick down + jump while airborne = Odyssey-style ground pound dive.
            if (IsGrounded || _groundPounding || input == null)
            {
                return;
            }

            if (!input.JumpPressedThisFrame || input.Move.y > -0.45f)
            {
                return;
            }

            // Do not hijack a jump buffer when Splat is moments from touching ground.
            if (_velocity.y < 0f && _controller != null)
            {
                var feetOrigin = new Vector3(_controller.bounds.center.x,
                    _controller.bounds.min.y + 0.05f, _controller.bounds.center.z);
                if (Physics.Raycast(feetOrigin, Vector3.down, 0.45f, GroundSupportMask, QueryTriggerInteraction.Ignore))
                {
                    return;
                }
            }

            _groundPounding = true;
            GroundPoundStartCountForDiagnostics++;
            _jumpCutAvailable = false;
            _jumpBufferTimer = 0f;
            _descendingJumpQueued = false;
            _bufferedJumpHoldRemaining = 0f;
            _velocity = new Vector3(_velocity.x * settings.GroundPoundPlanarCarry,
                -28f, _velocity.z * settings.GroundPoundPlanarCarry);
            BeginAirborne();
        }

        private void UpdateTimers(float dt)
        {
            _bufferedJumpHoldRemaining = Mathf.Max(0f, _bufferedJumpHoldRemaining - dt);
            if (!IsGrounded)
            {
                _coyoteTimer -= dt;
            }

            if (input.JumpPressedThisFrame)
            {
                _jumpBufferTimer = settings.JumpBufferTime;
                _descendingJumpQueued = !IsGrounded && _velocity.y < 0f && _coyoteTimer <= 0f;
            }
            else
            {
                // Grounding is resolved before timers. A descending press
                // that reached this landing frame still gets its final chance
                // to jump before the buffer expires.
                if (!(IsGrounded && _descendingJumpQueued && _jumpBufferTimer > 0f))
                    _jumpBufferTimer -= dt;
                if (_jumpBufferTimer <= 0f) _descendingJumpQueued = false;
            }
        }

        private void ApplyMove(float dt)
        {
            // Crafted traversal launches should keep their authored forward
            // momentum briefly when the player is not steering. Directional
            // input still uses normal air control, so the carry remains steerable.
            if (!IsGrounded && Time.time < _unsteeredPlanarLaunchCarryUntil
                && input.Move.sqrMagnitude < 0.0025f)
            {
                IsSkidding = false;
                return;
            }

            var moveInput = Vector2.ClampMagnitude(input.Move, 1f);
            if (_groundPounding)
            {
                // Down is the ground-pound activation control. Keep it from
                // steering Splat backward while held, but allow W/A/D or a
                // forward/sideways stick correction to keep a crafted launch
                // from carrying him into the arch or scenery during the dive.
                moveInput.y = Mathf.Max(0f, moveInput.y);
                if (moveInput.sqrMagnitude < 0.0025f)
                {
                    IsSkidding = false;
                    return;
                }
            }

            Vector3 desired;

            if (cameraTransform != null)
            {
                var forward = cameraTransform.forward;
                var right = cameraTransform.right;
                forward.y = 0f;
                right.y = 0f;
                forward.Normalize();
                right.Normalize();
                desired = (forward * moveInput.y + right * moveInput.x) * settings.MaxSpeed;
            }
            else
            {
                desired = new Vector3(moveInput.x, 0f, moveInput.y) * settings.MaxSpeed;
            }

            if (Time.time < _moveBoostUntil)
            {
                desired *= _moveBoostMultiplier;
            }
            else
            {
                _moveBoostMultiplier = 1f;
            }

            var currentPlanar = PlanarVelocity;
            var currentSpeed = currentPlanar.magnitude;
            var desiredSpeed = desired.magnitude;
            var isReversing = false;
            if (currentSpeed > settings.MaxSpeed * 0.42f && desiredSpeed > 0.25f)
            {
                var alignment = Vector3.Dot(currentPlanar / currentSpeed, desired / desiredSpeed);
                isReversing = alignment < -0.25f;
            }

            float accel;
            if (IsGrounded && isReversing)
            {
                accel = settings.Deceleration * Mathf.Max(1f, settings.TurnAroundBoost);
                if (!IsSkidding)
                {
                    SkidTurned?.Invoke(currentPlanar.normalized);
                }
                IsSkidding = true;
                if (Time.time >= _nextSkidDustTime && _controller != null)
                {
                    TempLandDustBurst.Spawn(transform.position, _controller.bounds.min.y, 0.35f, false);
                    _nextSkidDustTime = Time.time + 0.14f;
                }
            }
            else
            {
                IsSkidding = false;
                accel = desired.sqrMagnitude > currentPlanar.sqrMagnitude
                    ? settings.Acceleration
                    : settings.Deceleration;
                if (IsGrounded)
                {
                    // Stop promptly on release while retaining low-speed stick precision.
                    if (desiredSpeed < 0.05f)
                        accel *= 1.2f;
                    else if (currentSpeed < settings.MaxSpeed * 0.25f)
                        accel *= 1.12f;

                    // A landing should flow directly into the next step.
                    if (Time.time < _landingResponseUntil && desiredSpeed > 0.25f)
                        accel *= 1.18f;
                }
            }

            if (!IsGrounded)
            {
                accel *= settings.AirControlPercent;
                if (_groundPounding)
                {
                    // Preserve the decisive downward commitment while still
                    // giving the player enough lateral control to correct a
                    // Boing launch aimed past the relay.
                    accel *= 0.4f;
                }
                else if (IsAtJumpApex)
                {
                    accel *= Mathf.Max(1f, settings.ApexAirControlMultiplier);
                }
            }

            Vector3 planar;
            var alignmentForSteer = currentSpeed > 0.5f && desiredSpeed > 0.25f
                ? Vector3.Dot(currentPlanar / currentSpeed, desired / desiredSpeed) : 1f;
            if (!IsGrounded && !_groundPounding)
            {
                // Releasing the stick in the air should preserve the jump arc.
                // Steer around that arc at a bounded angular rate instead of
                // braking through zero on every midair direction change.
                if (desiredSpeed < 0.05f)
                {
                    planar = Vector3.MoveTowards(currentPlanar, Vector3.zero,
                        Mathf.Max(0f, settings.AirDriftDeceleration) * dt);
                }
                else if (currentSpeed < 0.05f)
                {
                    planar = Vector3.MoveTowards(currentPlanar, desired, accel * dt);
                }
                else
                {
                    var turnRate = Mathf.Max(0f, settings.AirSteeringDegrees) * Mathf.Deg2Rad;
                    if (IsAtJumpApex) turnRate *= Mathf.Max(1f, settings.ApexAirControlMultiplier);
                    var from = currentPlanar / currentSpeed;
                    var to = desired / desiredSpeed;
                    var cross = Vector3.Cross(from, to).y;
                    var dot = Mathf.Clamp(Vector3.Dot(from, to), -1f, 1f);
                    var signedAngle = Mathf.Atan2(cross, dot);
                    // Near a 180-degree reversal the cross product is almost zero.
                    // Keep the last deliberate turn direction through this seam
                    // so tiny stick or camera changes cannot flip the air arc.
                    if (dot < -0.96f)
                        signedAngle = Mathf.Abs(signedAngle) * _airTurnSign;
                    else if (Mathf.Abs(cross) > 0.05f)
                        _airTurnSign = Mathf.Sign(cross);
                    var turn = Mathf.Clamp(signedAngle, -turnRate * dt, turnRate * dt);
                    var direction = Quaternion.AngleAxis(turn * Mathf.Rad2Deg, Vector3.up) * from;
                    var speed = Mathf.MoveTowards(currentSpeed, desiredSpeed, accel * dt);
                    planar = direction * speed;
                }
            }
            else if (IsGrounded && !_groundPounding && !_aimFacingActive && !isReversing
                && alignmentForSteer < 0.85f && alignmentForSteer > -0.25f)
            {
                // On a broad turn, carry speed around the arc. Moving directly
                // between velocity vectors otherwise brakes every diagonal turn.
                var direction = Vector3.RotateTowards(currentPlanar / currentSpeed,
                    desired / desiredSpeed, accel * dt / Mathf.Max(currentSpeed, 1f), 0f);
                planar = direction * Mathf.MoveTowards(currentSpeed, desiredSpeed, accel * dt);
            }
            else
            {
                planar = Vector3.MoveTowards(currentPlanar, desired, accel * dt);
            }
            _velocity.x = planar.x;
            _velocity.z = planar.z;

            if (_aimFacingActive && _aimFacingDirection.sqrMagnitude > 0.0001f)
            {
                var look = Quaternion.LookRotation(_aimFacingDirection, Vector3.up);
                var turnRate = IsSkidding ? settings.TurnSpeedDegrees * 1.45f : settings.TurnSpeedDegrees;
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    look,
                    turnRate * dt);
            }
            else if (planar.sqrMagnitude > 0.01f)
            {
                var look = Quaternion.LookRotation(planar.normalized, Vector3.up);
                // Rotate once at the authored turn rate. A second smoothing layer
                // made direction changes lag behind the already-accelerated motor.
                var turnRate = IsSkidding ? settings.TurnSpeedDegrees * 1.45f : settings.TurnSpeedDegrees;
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    look,
                    turnRate * dt);
            }
        }

        private void TryJump(float dt)
        {
            if (_groundPounding)
            {
                return;
            }

            var canJump = _jumpBufferTimer > 0f && _coyoteTimer > 0f;
            if (!canJump)
            {
                // Ground and coyote jumps take priority over a wall rebound.
                if (!IsGrounded && input.JumpPressedThisFrame
                    && Time.time - _kickWallContactAt <= 0.12f && Time.time >= _nextWallKickAt
                    && _kickWallNormal.sqrMagnitude > 0.5f)
                {
                    float jumpSpeed = Mathf.Sqrt(Mathf.Abs(2f * settings.Gravity * settings.JumpHeight));
                    _velocity = _kickWallNormal * (settings.MaxSpeed * 0.72f) + Vector3.up * jumpSpeed;
                    _unsteeredPlanarLaunchCarryUntil = Time.time + 0.15f;
                    _nextWallKickAt = Time.time + 0.28f;
                    _wallKickActiveUntil = Time.time + 0.2f;
                    _kickWallContactAt = -100f;
                    _jumpBufferTimer = 0f;
                    _coyoteTimer = 0f;
                    _descendingJumpQueued = false;
                    _bufferedJumpHoldRemaining = 0f;
                    _jumpCutAvailable = true;
                    _skipGravityThisFrame = true;
                    IsSkidding = false;
                    LastWallKickSurfaceForDiagnostics = _kickWallCollider;
                    LastWallKickTimeForDiagnostics = Time.time;
                    WallKickCountForDiagnostics++;
                    BeginAirborne();
                    Jumped?.Invoke();
                    return;
                }
                if (!input.JumpHeld && _bufferedJumpHoldRemaining <= 0f && _jumpCutAvailable && _velocity.y > 0f)
                {
                    _velocity.y += settings.Gravity * (settings.JumpCutGravityMultiplier - 1f) * dt;
                }

                return;
            }

            var jumpVelocity = Mathf.Sqrt(Mathf.Abs(2f * settings.Gravity * settings.JumpHeight));
            // A tap just before landing should produce a usable hop even if the
            // button was released while the landing buffer was waiting.
            _bufferedJumpHoldRemaining = _descendingJumpQueued ? BufferedJumpMinimumHold : 0f;
            _descendingJumpQueued = false;
            _velocity.y = jumpVelocity;
            _jumpBufferTimer = 0f;
            _coyoteTimer = 0f;
            _jumpCutAvailable = true;
            _skipGravityThisFrame = true;
            IsSkidding = false;
            BeginAirborne();
            // CharacterController cancels upward Move while still intersecting ground — peel off the floor.
            SeparateFromGround(0.06f);
            Jumped?.Invoke();
        }

        private void ApplyGravity(float dt)
        {
            if (_skipGravityThisFrame)
            {
                _skipGravityThisFrame = false;
                return;
            }

            if (Time.time < _floatUntil && !_groundPounding)
            {
                // Soft hover: cancel fall, keep a gentle lift.
                if (_velocity.y < 1.2f)
                {
                    _velocity.y = 1.2f;
                }

                return;
            }

            if (IsGrounded && _velocity.y <= 0f)
            {
                _jumpCutAvailable = false;
                _groundPounding = false;
                return;
            }

            if (_groundPounding)
            {
                _velocity.y = Mathf.Min(_velocity.y, -28f);
                return;
            }

            var gravity = settings.Gravity;
            var apexThreshold = Mathf.Max(0.1f, settings.ApexHangVelocityThreshold);
            var cuttingJump = !input.JumpHeld && _bufferedJumpHoldRemaining <= 0f && _jumpCutAvailable && _velocity.y > 0f;
            if (!cuttingJump && Mathf.Abs(_velocity.y) <= apexThreshold)
            {
                // Buoyant Mario-style apex hang-time makes mid-air landing adjustments effortless.
                gravity *= Mathf.Clamp(settings.ApexGravityMultiplier, 0.35f, 1f);
            }
            else if (_velocity.y < -apexThreshold)
            {
                // Slightly snappier descent keeps jumps crisp and grounded.
                gravity *= Mathf.Clamp(settings.FallGravityMultiplier, 1f, 1.5f);
            }

            _velocity.y += gravity * dt;
            // Soft terminal fall — avoids brick-landing from tall drops.
            const float maxFall = -28f;
            if (_velocity.y < maxFall)
            {
                _velocity.y = maxFall;
            }
        }

        private void BeginAirborne()
        {
            if (IsGrounded)
            {
                _airborneStompSequenceId++;
            }

            IsGrounded = false;
            _ungroundedLockout = 0.14f;
        }

        private void SeparateFromGround(float distance)
        {
            if (_controller == null || distance <= 0f)
            {
                return;
            }

            var pos = transform.position;
            _controller.enabled = false;
            transform.position = pos + Vector3.up * distance;
            _controller.enabled = true;
        }
    }
}

