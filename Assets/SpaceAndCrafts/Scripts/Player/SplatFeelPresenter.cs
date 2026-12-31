using SpaceAndCrafts.Art;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Cameras;
using UnityEngine;

namespace SpaceAndCrafts.Player
{
    /// <summary>
    /// Presentation-only squash/stretch and landing feedback hooks.
    /// Keeps feel juice out of the motor.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class SplatFeelPresenter : MonoBehaviour
    {
        [SerializeField] private SplatMotor motor;
        [SerializeField] private SplatSkeletonAnimator skeletonAnimator;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Vector3 landSquash = new Vector3(1.03f, 0.95f, 1.03f);
        [SerializeField] private Vector3 jumpStretch = Vector3.one;
        [SerializeField] private Vector3 skinnedLandSquash = new Vector3(1.02f, 0.97f, 1.02f);
        [SerializeField] private Vector3 skinnedJumpStretch = Vector3.one;
        [SerializeField] private Vector3 skinnedGroundPoundSquash = new Vector3(1.05f, 0.92f, 1.05f);
        [SerializeField] private float recoverSpeed = 14f;

        private static readonly Vector3 GroundPoundSquash = new(1.12f, 0.88f, 1.12f);
        private const float MinimumJumpUniformScale = 0.98f;
        private const float MaximumJumpUniformScale = 1.02f;

        private Vector3 _defaultScale;
        private Vector3 _targetScale;
        private Transform _cachedVisualRoot;
        private bool _cachedMeshyMode;
        private float _nextVisualResolveAt;
        private Transform _skinnedSquashBone;
        private Vector3 _skinnedSquashBoneRestScale = Vector3.one;
        private Vector3 _skinnedSquashScale = Vector3.one;
        private Vector3 _skinnedSquashTarget = Vector3.one;
        private bool _initialSpawnSettleHandled;
        private bool _hasJumpedSinceSpawn;
        private float _stepDistance;
        private float _lastStepAt = -1f;
        private Vector3 _previousStepPosition;
        private bool _hasStepPosition;
        private float _skinnedSquashRecoverAt;
        private SplatSkeletonAnimator _boundAnimator;
        private SplatMotor _boundMotor;

        public Vector3 SquashBoneLocalScaleForDiagnostics =>
            _skinnedSquashBone != null ? _skinnedSquashBone.localScale : Vector3.one;
        public int LandedEventCountForDiagnostics { get; private set; }
        public GameObject LastLandingDustForDiagnostics { get; private set; }

        private void Awake()
        {
            ResolveVisualRoot();
        }

        private static Transform FindDeep(Transform root, string name)
        {
            var all = root.GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < all.Length; i++)
            {
                if (all[i].name == name)
                {
                    return all[i];
                }
            }

            return null;
        }

        private void OnEnable()
        {
            RefreshEventBindings();
        }

        private void OnDisable()
        {
            _hasStepPosition = false;
            _stepDistance = 0f;
            _lastStepAt = -1f;
            if (_boundAnimator != null)
            {
                _boundAnimator.FootPlanted -= HandleFootPlanted;
                _boundAnimator = null;
            }

            if (_boundMotor != null)
            {
                _boundMotor.Landed -= HandleLanded;
                _boundMotor.Jumped -= HandleJumped;
                _boundMotor = null;
            }
        }

        private void Update()
        {
            // Editor bootstraps and runtime character assembly can add this
            // presenter before the rig or motor. Reconcile subscriptions after
            // those components appear so footsteps stay on actual stance events.
            RefreshEventBindings();
            var blend = 1f - Mathf.Exp(-Mathf.Max(0f, recoverSpeed) * Time.deltaTime);
            ResolveVisualRoot();
            if (visualRoot == null)
            {
                return;
            }

            if (Time.time >= _skinnedSquashRecoverAt)
            {
                _skinnedSquashTarget = Vector3.one;
            }

            _targetScale = Vector3.Lerp(_targetScale, _defaultScale, blend);
            var shape = Vector3.one;
            if (motor != null && motor.IsGrounded)
            {
                var speed = motor.PlanarVelocity.magnitude;
                if (speed >= 1.4f)
                {
                    var runPulse = Mathf.Abs(Mathf.Sin(Time.time * Mathf.Lerp(8f, 14f, Mathf.InverseLerp(1.5f, 7.5f, speed)))) * 0.0045f;
                    shape = new Vector3(1f - runPulse * 0.35f, 1f + runPulse, 1f - runPulse * 0.35f);
                }
                else
                {
                    var idlePulse = Mathf.Sin(Time.time * 2.2f) * 0.0025f;
                    shape = new Vector3(1f - idlePulse * 0.35f, 1f + idlePulse, 1f - idlePulse * 0.35f);
                }
            }

            var shapedTarget = Vector3.Scale(_targetScale, shape);
            if (_skinnedSquashBone != null)
            {
                // Keep the model root and feet stable. Reset the bone's presentation
                // scale before Animator evaluation; the LateUpdate below layers the
                // discrete impact squash onto the pose produced by the current clip.
                // Pre-applying _skinnedSquashScale here and multiplying it again in
                // LateUpdate doubled the squash whenever a clip did not animate Body scale.
                visualRoot.localScale = Vector3.Lerp(visualRoot.localScale, _defaultScale, blend);
                _skinnedSquashScale = Vector3.Lerp(_skinnedSquashScale, _skinnedSquashTarget, blend);
                _skinnedSquashBone.localScale = _skinnedSquashBoneRestScale;
            }
            else
            {
                visualRoot.localScale = Vector3.Lerp(visualRoot.localScale, shapedTarget, blend);
            }
            TickFootsteps();
        }

        private void LateUpdate()
        {
            if (!SplatMeshyVisualMode.IsEnabledOn(transform) || _skinnedSquashBone == null)
                return;

            // Multiply impact squash onto the animated pose cleanly so authored
            // clips (like Splat_Land) combine smoothly without snapping or erasing.
            if ((_skinnedSquashScale - Vector3.one).sqrMagnitude > 0.00001f)
            {
                _skinnedSquashBone.localScale = Vector3.Scale(
                    _skinnedSquashBone.localScale, _skinnedSquashScale);
            }
        }

        private void RefreshEventBindings()
        {
            if (motor == null) motor = GetComponent<SplatMotor>();
            skeletonAnimator = SplatMeshyVisualMode.IsEnabledOn(transform)
                ? null
                : (skeletonAnimator != null ? skeletonAnimator : GetComponent<SplatSkeletonAnimator>());

            if (_boundMotor != motor)
            {
                if (_boundMotor != null)
                {
                    _boundMotor.Landed -= HandleLanded;
                    _boundMotor.Jumped -= HandleJumped;
                }

                _boundMotor = motor;
                if (_boundMotor != null)
                {
                    _boundMotor.Landed += HandleLanded;
                    _boundMotor.Jumped += HandleJumped;
                }
            }

            if (_boundAnimator != skeletonAnimator)
            {
                if (_boundAnimator != null)
                {
                    _boundAnimator.FootPlanted -= HandleFootPlanted;
                }

                _boundAnimator = skeletonAnimator;
                if (_boundAnimator != null)
                {
                    _boundAnimator.FootPlanted += HandleFootPlanted;
                }
            }
        }

        private void ResolveVisualRoot()
        {
            bool meshyMode = SplatMeshyVisualMode.IsEnabledOn(transform);
            // Visual repair can replace the rig at runtime. Recheck periodically
            // and immediately when the cached child is removed or disabled.
            if (_cachedVisualRoot != null && visualRoot == _cachedVisualRoot
                && _cachedVisualRoot != transform && _cachedVisualRoot.parent == transform
                && _cachedVisualRoot.gameObject.activeSelf && _cachedMeshyMode == meshyMode
                && Time.unscaledTime < _nextVisualResolveAt)
                return;
            _cachedMeshyMode = meshyMode;
            _nextVisualResolveAt = Time.unscaledTime + 1f;
            if (meshyMode)
            {
                var meshy = SplatMeshyVisualMode.ResolveVisual(transform);
                if (meshy != null && visualRoot != meshy)
                {
                    visualRoot = meshy;
                }
            }

            if (visualRoot == null || visualRoot == transform)
            {
                var organic = transform.Find(OrganicSplatBuilder.VisualRootName);
                var meshy = SplatMeshyVisualMode.IsEnabledOn(transform)
                    ? SplatMeshyVisualMode.ResolveVisual(transform)
                    : null;
                visualRoot = meshy != null ? meshy : organic != null ? organic : transform;
            }

            if (visualRoot == null || visualRoot == _cachedVisualRoot)
            {
                return;
            }

            // SplatVisualRepair can replace the serialized visual after Awake.
            // Adopt the new root so squash feedback reaches the current visual.
            _cachedVisualRoot = visualRoot;
            _defaultScale = visualRoot.localScale;
            _targetScale = _defaultScale;
            _skinnedSquashBone = FindDeep(visualRoot, OrganicSplatBuilder.SpineName);
            if (_skinnedSquashBone == null && SplatMeshyVisualMode.IsEnabledOn(transform))
            {
                // Odyssey Hero rig puts the round ball on "Body"; legacy Meshy
                // humanoid exports use "Spine" / "Spine01" / "UpperChest".
                _skinnedSquashBone = FindDeep(visualRoot, "Body")
                    ?? FindDeep(visualRoot, "Spine")
                    ?? FindDeep(visualRoot, "Spine01")
                    ?? FindDeep(visualRoot, "UpperChest");
            }
            _skinnedSquashBoneRestScale = _skinnedSquashBone != null ? _skinnedSquashBone.localScale : Vector3.one;
            _skinnedSquashScale = Vector3.one;
            _skinnedSquashTarget = Vector3.one;
            // SplatSkeletonAnimator is the sole writer for antenna-bone rotation.
            // Two Update loops were overwriting each other's pose based on script order.
        }

        private void TickFootsteps()
        {
            // The procedural rig already emits stance events.
            var position = transform.position;
            var previous = _previousStepPosition;
            _previousStepPosition = position;
            var hadPosition = _hasStepPosition;
            _hasStepPosition = true;
            var displacement = Vector3.ProjectOnPlane(position - previous, Vector3.up).magnitude;
            if (!hadPosition || Time.timeScale <= 0f || skeletonAnimator != null && skeletonAnimator.enabled
                || motor == null || !motor.IsGrounded || motor.IsSkidding
                || displacement > 2f)
            {
                _stepDistance = 0f;
                return;
            }

            var speed = motor.PlanarVelocity.magnitude;
            if (speed < 1.5f || displacement < 0.001f)
            {
                _stepDistance = 0f;
                return;
            }

            // Accumulate actual travel so pushing into a wall stays silent.
            // Longer strides at speed keep the authored run from sounding frantic.
            var stride = Mathf.Lerp(0.78f, 1.48f, Mathf.InverseLerp(1.5f, 7.5f, speed));
            _stepDistance += displacement;
            if (_stepDistance < stride || Time.time - _lastStepAt < 0.18f) return;
            _stepDistance = Mathf.Min(_stepDistance - stride, stride * 0.5f);
            _lastStepAt = Time.time;
            TempSfxPlayer.PlayFootstep();
        }

        private void HandleFootPlanted()
        {
            if (Time.timeScale <= 0f || motor == null || !motor.IsGrounded || motor.PlanarVelocity.magnitude < 1.5f)
            {
                return;
            }

            TempSfxPlayer.PlayFootstep();
        }

        public static float LandingImpactWeight(float speed) => Mathf.InverseLerp(2f, 14f, speed);

        private void HandleLanded()
        {
            _stepDistance = 0f;
            _lastStepAt = Time.time;
            LandedEventCountForDiagnostics++;

            // PlayerRespawn may place Splat above the checkpoint when the marker
            // has no walkable support beneath it. Ignore that automatic settle as
            // a player landing so it cannot begin the level with a false squash.
            var isInitialSpawnSettle = !_initialSpawnSettleHandled
                && !_hasJumpedSinceSpawn
                && Time.timeSinceLevelLoad < 0.75f
                && (motor == null || !motor.IsGroundPounding);
            if (isInitialSpawnSettle)
            {
                _initialSpawnSettleHandled = true;
                return;
            }

            var pounding = motor != null && motor.IsGroundPounding;
            var impactWeight = motor != null ? LandingImpactWeight(motor.LastLandingImpactSpeed) : 0f;
            if (_skinnedSquashBone != null)
            {
                _skinnedSquashTarget = pounding ? skinnedGroundPoundSquash : Vector3.Lerp(Vector3.one, skinnedLandSquash, Mathf.Lerp(.35f, 1f, impactWeight));
                _skinnedSquashRecoverAt = Time.time + (pounding ? 0.28f : Mathf.Lerp(.10f, .20f, impactWeight));
            }
            else
            {
                _targetScale = Vector3.Scale(_defaultScale, pounding ? GroundPoundSquash : Vector3.Lerp(Vector3.one, landSquash, Mathf.Lerp(.35f, 1f, impactWeight)));
            }

            TempSfxPlayer.PlayLandImpact(motor != null ? motor.LastLandingImpactSpeed : 0f, pounding);
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            var contactY = controller != null
                ? controller.bounds.min.y - controller.skinWidth
                : transform.position.y;
            // Place the ripple on the actual support plane, including slopes.
            var origin = new Vector3(transform.position.x, contactY + .3f, transform.position.z);
            if (motor != null && Physics.Raycast(origin, Vector3.down, out var support, .8f,
                    motor.GroundSupportMask, QueryTriggerInteraction.Ignore))
                SplatContactFeedback.Ensure(gameObject).Landing(support.point, support.normal, impactWeight, pounding);
            LastLandingDustForDiagnostics = TempLandDustBurst.Spawn(
                transform.position, contactY, impactWeight, pounding);
            var cam = FindAnyObjectByType<PlatformingCameraRig>();
            if (cam != null)
            {
                cam.Punch(pounding ? 0.14f : Mathf.Lerp(0.012f, 0.055f, impactWeight));
            }
        }

        private void HandleJumped()
        {
            _hasJumpedSinceSpawn = true;
            _stepDistance = 0f;
            // Scene overrides can outlive a tuning change. Keep jump feedback
            // deliberately subtle so no stale value can elongate the full hero.
            if (_skinnedSquashBone != null)
            {
                _skinnedSquashTarget = ClampJumpShape(skinnedJumpStretch);
                _skinnedSquashRecoverAt = Time.time;
            }
            else
            {
                _targetScale = Vector3.Scale(_defaultScale, ClampJumpShape(jumpStretch));
            }

            TempSfxPlayer.PlayJump();
        }

        private static Vector3 ClampJumpShape(Vector3 shape)
        {
            // Old scene overrides can contain extreme, axis-specific jump values.
            // Average them into a tiny uniform pulse so stale settings can never
            // make the visible character elongate vertically during a jump.
            var uniformScale = Mathf.Clamp((shape.x + shape.y + shape.z) / 3f,
                MinimumJumpUniformScale, MaximumJumpUniformScale);
            return Vector3.one * uniformScale;
        }

    }
}
