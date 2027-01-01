using System.Collections;
using System.Collections.Generic;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Player
{
    /// <summary>
    /// Splat's field kit: a harmless, repeatable water burst that briefly staggers
    /// craft minions, a short stealth shimmer, and a proximity phase through marked
    /// paper-craft barriers. Boss damage remains owned by crafted inventions.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SplatAbilityController : MonoBehaviour
    {
        private const float WaterTapBufferSeconds = 0.30f;
        private const float WaterJetMinimumVisibleSeconds = 0.20f;
        private const float WaterSpraySfxRepeatSeconds = 0.55f;
        private const float WaterSprayCaptionRepeatSeconds = 1.5f;

        [Header("Input and aiming")]
        [SerializeField] private SplatInputReader input;
        [SerializeField] private Camera aimCamera;
        [SerializeField] private Transform waterMuzzle;
        [Header("Handmade water tool")]
        [SerializeField] private Material waterToolPaperMaterial;
        [SerializeField] private Material waterToolCorkMaterial;
        [SerializeField] private Material waterToolAquaMaterial;
        [SerializeField] private LayerMask waterTargetMask = ~0;
        [SerializeField, Min(2f)] private float waterRange = 15f;
        [SerializeField, Min(0.1f)] private float waterRepeatSeconds = 0.28f;
        [SerializeField, Min(0.1f)] private float waterStaggerSeconds = 0.85f;

        [Header("Stealth")]
        [SerializeField, Min(0.5f)] private float invisibilityDuration = 3.5f;
        [SerializeField, Min(0.5f)] private float invisibilityCooldown = 8f;

        [Header("Phasing")]
        [SerializeField, Min(0.5f)] private float phaseSearchRadius = 2.2f;
        [SerializeField, Min(0.2f)] private float phaseDuration = 1.3f;

        private readonly RaycastHit[] _waterHits = new RaycastHit[32];
        private readonly List<Renderer> _characterRenderers = new();
        private readonly List<bool> _originalForceOff = new();
        private CharacterController _characterController;
        private SplatMotor _motor;
        private SplatSkeletonAnimator _skeleton;
        private SplatMeshyAnimatorDriver _meshAnimator;
        private SplatShimmerPresentation _shimmerPresentation;
        private LineRenderer _waterJet;
        private LineRenderer _waterJetCore;
        private ParticleSystem _waterDrops;
        private Material _waterMaterial;
        private Material _waterParticleMaterial;
        private float _nextWaterShotAt;
        private WaterHitConfirmation _waterHitConfirmation;
        private float _waterTapExpiresAt = -1f;
        private float _waterRecoilAt = -10f;
        private float _nextWaterAimScanAt;
        private float _nextWaterSpraySfxAt;
        private float _nextWaterSprayCaptionAt;
        private float _invisibleUntil;
        private float _invisibilityReadyAt;
        private float _phasedUntil;
        private float _waterJetVisibleUntil;
        private float _nextBossHintAt;
        private float _nextPhaseAvailabilityRefreshAt;
        private float _nextPhaseBarrierCacheRefreshAt;
        private Vector3 _waterSprayerAimTarget;
        private PhaseableCraftBarrier[] _phaseBarrierCache;
        private bool _lastHiddenState;
        private bool _warnedMissingCamera;
        private bool _hasWaterSprayerAimTarget;

        public bool IsInvisible => Time.time < _invisibleUntil;
        public bool IsPhased => Time.time < _phasedUntil;
        public bool WaterReactiveCraftUnderAim { get; private set; }
        public bool WaterBlockedByBossUnderAim { get; private set; }
        public float InvisibilitySecondsRemaining => Mathf.Max(0f, _invisibleUntil - Time.time);
        public float InvisibilityCooldownRemaining => Mathf.Max(0f, _invisibilityReadyAt - Time.time);
        public float PhaseSecondsRemaining => Mathf.Max(0f, _phasedUntil - Time.time);
        public bool HasPhaseTargetInReachForHud { get; private set; }
        private string _abilityFeedback = string.Empty;
        private float _abilityFeedbackUntil, _nextAbilityFeedbackAt;
        public bool IsInvisibilityReady => !IsInvisible && InvisibilityCooldownRemaining <= 0f;
        public string AbilityFeedbackForHud => Time.unscaledTime < _abilityFeedbackUntil
            ? _abilityFeedback : string.Empty;
        public string PhaseHintForHud => IsPhased ? "SLIP ACTIVE"
            : HasPhaseTargetInReachForHud ? "READY" : "FIND GATE";

        private void SetAbilityFeedback(string message)
        {
            // Repeated presses should not flood the toast stack or flicker the HUD.
            if (_abilityFeedback == message && Time.unscaledTime < _nextAbilityFeedbackAt) return;
            _abilityFeedback = message;
            _abilityFeedbackUntil = Time.unscaledTime + 1.8f;
            _nextAbilityFeedbackAt = Time.unscaledTime + .5f;
        }
        public int WaterShotsForDiagnostics { get; private set; }
        public int WaterHitsForDiagnostics { get; private set; }
        public int PhaseActivationsForDiagnostics { get; private set; }
        public int LastWaterRaycastHitCountForDiagnostics { get; private set; }
        public bool LastWaterRaycastBufferSaturatedForDiagnostics { get; private set; }
        public string LastWaterFirstRawHitColliderNameForDiagnostics { get; private set; } = string.Empty;
        public int LastWaterFirstRawHitLayerForDiagnostics { get; private set; } = -1;
        public bool LastWaterFirstRawHitIsTriggerForDiagnostics { get; private set; }
        public float LastWaterFirstRawHitDistanceForDiagnostics { get; private set; }
        public bool LastWaterFirstRawHitIsPlayerSelfOrChildForDiagnostics { get; private set; }
        public bool LastWaterFirstRawHitIsCameraFramingTriggerForDiagnostics { get; private set; }
        public bool LastWaterFirstRawHitHasReactiveCraftParentForDiagnostics { get; private set; }
        public bool LastWaterFirstRawHitHasBossParentForDiagnostics { get; private set; }
        public Vector3 LastWaterRayOriginForDiagnostics { get; private set; }
        public Vector3 LastWaterRayDirectionForDiagnostics { get; private set; }
        public Vector3 LastWaterHitPointForDiagnostics { get; private set; }
        public string LastWaterSelectedColliderNameForDiagnostics { get; private set; } = string.Empty;
        public bool LastWaterSelectedColliderIsTriggerForDiagnostics { get; private set; }
        public string LastWaterReactiveTargetTypeForDiagnostics { get; private set; } = string.Empty;
        public bool LastWaterReactiveTargetResolvedForDiagnostics =>
            !string.IsNullOrEmpty(LastWaterReactiveTargetTypeForDiagnostics);
        public bool LastWaterReceiveWaterShotCalledForDiagnostics { get; private set; }
        public bool LastWaterReceiveWaterShotAcceptedForDiagnostics { get; private set; }

        public static bool IsPlayerInvisible(Transform candidate)
        {
            if (candidate == null) return false;
            var abilities = candidate.GetComponentInParent<SplatAbilityController>();
            return abilities != null && abilities.IsInvisible;
        }

        private void Awake()
        {
            _waterHitConfirmation = GetComponent<WaterHitConfirmation>();
            if (_waterHitConfirmation == null) _waterHitConfirmation = gameObject.AddComponent<WaterHitConfirmation>();
            if (input == null) input = GetComponent<SplatInputReader>();
            _characterController = GetComponent<CharacterController>();
            _motor = GetComponent<SplatMotor>();
            _skeleton = GetComponent<SplatSkeletonAnimator>();
            _meshAnimator = SplatMeshyAnimatorDriver.FindForPlayer(transform);
            if (aimCamera == null) aimCamera = Camera.main;
            ResolveWaterMuzzle();
            SplatFieldPack.CreateFor(transform);
            RefreshCharacterRenderers();
            _shimmerPresentation = GetComponent<SplatShimmerPresentation>()
                ?? gameObject.AddComponent<SplatShimmerPresentation>();
            _shimmerPresentation.Initialize(_characterRenderers);
            CreateWaterPresentation();
        }

        private void ResolveWaterMuzzle()
        {
            if (waterMuzzle != null) return;

            var visual = SplatMeshyVisualMode.IsEnabledOn(transform)
                ? SplatMeshyVisualMode.ResolveVisual(transform)
                : null;
            var rightHand = visual != null
                ? visual.Find("Armature/Root/Body/RightArm/RightHand")
                : null;

            // Keep the approved procedural rollback rig functional if the Meshy
            // hero is disabled or replaced in a scene variant.
            if (rightHand == null)
            {
                var organicVisual = transform.Find(OrganicSplatBuilder.VisualRootName);
                rightHand = organicVisual != null
                    ? organicVisual.Find("Bone_Hips/Bone_Spine/Bone_Chest/Bone_ArmR/Bone_ArmTipR")
                    : null;
            }

            if (rightHand == null) return;

            waterMuzzle = OrganicInventionBuilders.BuildSplatWaterSprayer(
                rightHand, waterToolPaperMaterial, waterToolCorkMaterial, waterToolAquaMaterial);
        }

        private void OnEnable()
        {
            GameEvents.PlayerRespawned += OnPlayerRespawned;
        }

        private void OnDisable()
        {
            GameEvents.PlayerRespawned -= OnPlayerRespawned;
            _abilityFeedback = string.Empty;
            _abilityFeedbackUntil = _nextAbilityFeedbackAt = 0f;
            _waterTapExpiresAt = -1f;
            _invisibleUntil = 0f;
            _phasedUntil = 0f;
            _motor?.ClearAimFacingDirection();
            CancelPhaseCollisions();
            ApplyHiddenState(false);
            _shimmerPresentation?.SetState(false, false, Vector3.zero, Vector3.up, false, 0f);
            if (_waterJet != null) _waterJet.enabled = false;
            if (_waterJetCore != null) _waterJetCore.enabled = false;
            if (_waterDrops != null) _waterDrops.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void OnDestroy()
        {
            if (_waterMaterial != null) Destroy(_waterMaterial);
            if (_waterParticleMaterial != null) Destroy(_waterParticleMaterial);
        }

        private void Update()
        {
            // Gameplay actions remain enabled while pause-menu UI is active; don't
            // let its mouse or gamepad input fire abilities behind the menu.
            if (GameplayPauseMenu.IsPaused)
            {
                _waterTapExpiresAt = -1f;
                WaterReactiveCraftUnderAim = false;
                WaterBlockedByBossUnderAim = false;
                _motor?.ClearAimFacingDirection();
                return;
            }

            if (input == null) input = GetComponent<SplatInputReader>();
            if (aimCamera == null) aimCamera = Camera.main;
            if (_meshAnimator == null || !_meshAnimator.isActiveAndEnabled)
                _meshAnimator = SplatMeshyAnimatorDriver.FindForPlayer(transform);

            RefreshPhaseTargetAvailability();

            if (input == null)
            {
                WaterReactiveCraftUnderAim = false;
                WaterBlockedByBossUnderAim = false;
                return;
            }

            RefreshWaterAimTargetState();

            // A short click can be released between input updates. Buffer a press
            // briefly so taps and controller triggers both produce a shot.
            if (input.WaterGunPressedThisFrame)
                _waterTapExpiresAt = Time.time + Mathf.Min(WaterTapBufferSeconds,
                    Mathf.Max(0.1f, waterRepeatSeconds + 0.02f));

            bool bufferedWaterTap = Time.time <= _waterTapExpiresAt;
            if ((input.WaterGunHeld || bufferedWaterTap) && Time.time >= _nextWaterShotAt)
            {
                _waterTapExpiresAt = -1f;
                if (_skeleton != null && _skeleton.enabled)
                    _skeleton.PlayAction(SplatSkeletonAnimator.Action.Interact, 0.34f);
                else
                    _meshAnimator?.TriggerUseInvention();

                FireWaterShot();
                _nextWaterShotAt = Time.time + waterRepeatSeconds;
            }

            if (input.InvisibilityPressedThisFrame)
            {
                ActivateInvisibility();
            }

            if (input.PhasePressedThisFrame)
            {
                TryActivatePhase();
            }

            if (_waterJet != null && _waterJet.enabled && Time.unscaledTime >= _waterJetVisibleUntil)
            {
                _waterJet.enabled = false;
                if (_waterJetCore != null) _waterJetCore.enabled = false;
            }
        }

        private void LateUpdate()
        {
            var aimingWater = !GameplayPauseMenu.IsPaused
                && input != null && input.WaterGunHeld
                && _hasWaterSprayerAimTarget;
            if (aimingWater)
            {
                // Only Splat's facing changes. SplatMotor still derives movement
                // from the camera basis, so aiming cannot rotate the control frame.
                _motor?.SetAimFacingDirection(_waterSprayerAimTarget - transform.position);
            }
            else
            {
                _motor?.ClearAimFacingDirection();
            }

            // Keep the tool on the selected point for the duration of a held
            // spray burst, then return to its camera-center idle aim.
            var keepShotAim = input != null && input.WaterGunHeld
                || _waterJet != null && _waterJet.enabled
                    && Time.unscaledTime < _waterJetVisibleUntil;
            if (keepShotAim && _hasWaterSprayerAimTarget)
            {
                AlignWaterSprayer(_waterSprayerAimTarget);
            }
            else
            {
                _hasWaterSprayerAimTarget = false;
                AlignWaterSprayer();
            }

            // The two timed abilities share one render state, but stealth itself
            // must remain distinct so craft enemies only ignore Splat when cloaked.
            var shouldHide = IsInvisible || IsPhased;
            if (shouldHide != _lastHiddenState) ApplyHiddenState(shouldHide);
            if (_shimmerPresentation != null)
            {
                var remaining = IsPhased ? PhaseSecondsRemaining / Mathf.Max(0.01f, phaseDuration)
                    : InvisibilitySecondsRemaining / Mathf.Max(0.01f, invisibilityDuration);
                _shimmerPresentation.SetState(shouldHide, IsPhased,
                    _motor != null ? _motor.GroundSupportPoint : transform.position,
                    _motor != null ? _motor.GroundNormal : Vector3.up,
                    _motor != null && _motor.IsGrounded, remaining);
            }
        }

        private void AlignWaterSprayer(Vector3? targetPoint = null)
        {
            if (waterMuzzle == null) return;
            var sprayerRoot = waterMuzzle.parent;
            var hand = sprayerRoot != null ? sprayerRoot.parent : null;
            if (sprayerRoot == null || hand == null || sprayerRoot.name != "ART_SplatWaterSprayer") return;

            Vector3 aimDirection;
            if (targetPoint.HasValue)
            {
                // The reticle ray still chooses the gameplay target. During a
                // shot, rotate the visible barrel from its actual hand-mounted
                // muzzle toward that selected point to remove close-range
                // camera/muzzle parallax from the water stream.
                aimDirection = targetPoint.Value - waterMuzzle.position;
                if (aimDirection.sqrMagnitude < 0.0001f) aimDirection = transform.forward;
                aimDirection.Normalize();

                // Rotating the root also moves its child muzzle. Re-sample after
                // each pose update so the final muzzle-to-target vector and the
                // visible barrel agree even with an offset nozzle.
                for (var i = 0; i < 3; i++)
                {
                    SetSprayerPose(sprayerRoot, hand, aimDirection);
                    var muzzleToTarget = targetPoint.Value - waterMuzzle.position;
                    if (muzzleToTarget.sqrMagnitude < 0.0001f) break;
                    aimDirection = muzzleToTarget.normalized;
                }
            }
            else
            {
                // At rest, keep the tool aligned with the camera center so it
                // remains consistent with Splat's independent orbit camera.
                var camera = aimCamera != null ? aimCamera : Camera.main;
                aimDirection = camera != null
                    ? camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)).direction
                    : transform.forward;
            }

            if (aimDirection.sqrMagnitude < 0.001f) aimDirection = transform.forward;
            aimDirection.Normalize();
            SetSprayerPose(sprayerRoot, hand, aimDirection);
        }

        private void SetSprayerPose(Transform sprayerRoot, Transform hand, Vector3 aimDirection)
        {
            // A short physical nozzle kick makes each pulse readable even when
            // the stream lands on a similarly colored surface.
            var recoil = Mathf.Clamp01(1f - (Time.unscaledTime - _waterRecoilAt) / 0.12f);
            sprayerRoot.SetPositionAndRotation(
                hand.position + aimDirection * (0.10f - 0.035f * recoil) + transform.up * 0.02f,
                Quaternion.LookRotation(aimDirection, transform.up)
                    * Quaternion.Euler(-4f * recoil, 0f, 0f));
        }

        private void FireWaterShot()
        {
            if (aimCamera == null)
            {
                if (!_warnedMissingCamera)
                {
                    Debug.LogWarning("[SplatAbilityController] Water gun needs the active gameplay camera.", this);
                    _warnedMissingCamera = true;
                }
                return;
            }

            // Spraying gives away Splat's position. Break Shimmer only once a
            // real shot can be fired, so a missing camera does not consume the
            // cloak or produce misleading feedback.
            var shimmerBroke = BreakInvisibilityForWaterSpray();

            var ray = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            var closestIndex = SelectWaterShotTarget(ray, out var hitCount);
            LastWaterRaycastHitCountForDiagnostics = hitCount;
            LastWaterRaycastBufferSaturatedForDiagnostics = hitCount == _waterHits.Length;
            LastWaterRayOriginForDiagnostics = ray.origin;
            LastWaterRayDirectionForDiagnostics = ray.direction;
            LastWaterFirstRawHitColliderNameForDiagnostics = string.Empty;
            LastWaterFirstRawHitLayerForDiagnostics = -1;
            LastWaterFirstRawHitIsTriggerForDiagnostics = false;
            LastWaterFirstRawHitDistanceForDiagnostics = 0f;
            LastWaterFirstRawHitIsPlayerSelfOrChildForDiagnostics = false;
            LastWaterFirstRawHitIsCameraFramingTriggerForDiagnostics = false;
            LastWaterFirstRawHitHasReactiveCraftParentForDiagnostics = false;
            LastWaterFirstRawHitHasBossParentForDiagnostics = false;
            if (hitCount > 0 && _waterHits[0].collider != null)
            {
                var firstRawHit = _waterHits[0];
                var firstCollider = firstRawHit.collider;
                LastWaterFirstRawHitColliderNameForDiagnostics = firstCollider.name;
                LastWaterFirstRawHitLayerForDiagnostics = firstCollider.gameObject.layer;
                LastWaterFirstRawHitIsTriggerForDiagnostics = firstCollider.isTrigger;
                LastWaterFirstRawHitDistanceForDiagnostics = firstRawHit.distance;
                LastWaterFirstRawHitIsPlayerSelfOrChildForDiagnostics = firstCollider.transform == transform
                    || firstCollider.transform.IsChildOf(transform);
                LastWaterFirstRawHitIsCameraFramingTriggerForDiagnostics = IsCameraFramingTrigger(firstCollider);
                LastWaterFirstRawHitHasReactiveCraftParentForDiagnostics =
                    firstCollider.GetComponentInParent<IWaterReactiveCraft>() != null;
                LastWaterFirstRawHitHasBossParentForDiagnostics =
                    firstCollider.GetComponentInParent<ScrapStormSentinel>() != null;
            }
            LastWaterSelectedColliderNameForDiagnostics = string.Empty;
            LastWaterSelectedColliderIsTriggerForDiagnostics = false;
            LastWaterReactiveTargetTypeForDiagnostics = string.Empty;
            LastWaterReceiveWaterShotCalledForDiagnostics = false;
            LastWaterReceiveWaterShotAcceptedForDiagnostics = false;
            WaterReactiveCraftUnderAim = closestIndex >= 0
                && _waterHits[closestIndex].collider.GetComponentInParent<IWaterReactiveCraft>() != null;
            WaterBlockedByBossUnderAim = !WaterReactiveCraftUnderAim && closestIndex >= 0
                && _waterHits[closestIndex].collider.GetComponentInParent<ScrapStormSentinel>() != null;

            var end = closestIndex >= 0 ? _waterHits[closestIndex].point : ray.origin + ray.direction * waterRange;
            LastWaterHitPointForDiagnostics = end;
            _waterRecoilAt = Time.unscaledTime;
            _waterSprayerAimTarget = end;
            _hasWaterSprayerAimTarget = true;
            AlignWaterSprayer(end);
            var start = waterMuzzle != null
                ? waterMuzzle.position
                : transform.position + Vector3.up * 1.05f + aimCamera.transform.forward * 0.32f;
            ShowWaterJet(start, end);
            if (Time.time >= _nextWaterSpraySfxAt)
            {
                TempSfxPlayer.PlaySplash();
                _nextWaterSpraySfxAt = Time.time + WaterSpraySfxRepeatSeconds;
            }
            if (shimmerBroke || Time.time >= _nextWaterSprayCaptionAt)
            {
                var caption = shimmerBroke
                    ? "Splat: [Shimmer breaks as water sprays]"
                    : "Splat: [sprays water]";
                GameEvents.RaisePlayerCaptionRequested(caption, 1.2f);
                _nextWaterSprayCaptionAt = Time.time + WaterSprayCaptionRepeatSeconds;
            }
            if (_waterDrops != null)
            {
                _waterDrops.transform.position = end;
                // Surface impacts fan outward from the actual contact normal.
                // World-space particles remain on the surface as Splat moves.
                if (closestIndex >= 0)
                    EmitWaterImpact(end, _waterHits[closestIndex].normal);
                else
                    _waterDrops.Emit(4);
            }
            WaterShotsForDiagnostics++;

            if (closestIndex < 0) return;

            var hitInfo = _waterHits[closestIndex];
            LastWaterSelectedColliderNameForDiagnostics = hitInfo.collider.name;
            LastWaterSelectedColliderIsTriggerForDiagnostics = hitInfo.collider.isTrigger;
            var target = hitInfo.collider.GetComponentInParent<IWaterReactiveCraft>();
            LastWaterReactiveTargetTypeForDiagnostics = target != null ? target.GetType().Name : string.Empty;
            var accepted = false;
            if (target != null)
            {
                LastWaterReceiveWaterShotCalledForDiagnostics = true;
                accepted = target.ReceiveWaterShot(hitInfo.point, ray.direction, waterStaggerSeconds);
            }

            LastWaterReceiveWaterShotAcceptedForDiagnostics = accepted;
            if (accepted)
            {
                WaterHitsForDiagnostics++;
                _waterHitConfirmation.Show(true);
                TempSfxPlayer.PlayWaterHit();
                TempCraftSparkBurst.Spawn(hitInfo.point, 6, 0.28f);
                return;
            }

            var bossBlocked = hitInfo.collider.GetComponentInParent<ScrapStormSentinel>() != null;
            if (target != null || bossBlocked) _waterHitConfirmation.Show(false);
            if (bossBlocked
                && Time.time >= _nextBossHintAt)
            {
                GameplayFeedback.Toast("Rattle's relay needs a crafted invention!");
                _nextBossHintAt = Time.time + 2f;
            }
        }

        private float _nextContactRippleAt;

        private void EmitWaterImpact(Vector3 point, Vector3 normal)
        {
            normal = normal.sqrMagnitude > 0.01f ? normal.normalized : Vector3.up;
            if (Time.time >= _nextContactRippleAt)
            {
                SplatContactFeedback.Ensure(gameObject).Water(point, normal);
                _nextContactRippleAt = Time.time + .12f;
            }
            var tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var bitangent = Vector3.Cross(normal, tangent);
            for (var i = 0; i < 8; i++)
            {
                var angle = (i + WaterShotsForDiagnostics * 0.37f) * (Mathf.PI * 2f / 8f);
                var radial = tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle);
                var particle = new ParticleSystem.EmitParams
                {
                    position = point + normal * 0.025f,
                    velocity = normal * (1.1f + (i % 3) * 0.3f) + radial * (0.8f + (i % 2) * 0.45f)
                };
                _waterDrops.Emit(particle, 1);
            }
        }

        private void RefreshWaterAimTargetState()
        {
            if (input == null || !input.WaterGunHeld || aimCamera == null)
            {
                WaterReactiveCraftUnderAim = false;
                WaterBlockedByBossUnderAim = false;
                return;
            }

            if (Time.unscaledTime < _nextWaterAimScanAt) return;
            _nextWaterAimScanAt = Time.unscaledTime + 0.05f;
            var ray = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            var targetIndex = SelectWaterShotTarget(ray, out _);
            WaterReactiveCraftUnderAim = targetIndex >= 0
                && _waterHits[targetIndex].collider.GetComponentInParent<IWaterReactiveCraft>() != null;
            WaterBlockedByBossUnderAim = !WaterReactiveCraftUnderAim && targetIndex >= 0
                && _waterHits[targetIndex].collider.GetComponentInParent<ScrapStormSentinel>() != null;
        }

        private int SelectWaterShotTarget(Ray ray, out int hitCount)
        {
            hitCount = Physics.RaycastNonAlloc(ray, _waterHits, waterRange, waterTargetMask,
                QueryTriggerInteraction.Collide);
            var closestIndex = -1;
            var closestDistance = float.PositiveInfinity;
            for (var i = 0; i < hitCount; i++)
            {
                var hit = _waterHits[i];
                if (hit.collider == null || hit.collider.transform == transform
                    || hit.collider.transform.IsChildOf(transform) || hit.distance >= closestDistance)
                    continue;

                // Landmark framing volumes steer the camera only; they must never
                // intercept a gameplay water shot, even when parented under a boss.
                if (IsCameraFramingTrigger(hit.collider)) continue;

                // Craft enemy bodies are trigger colliders. Let the ray see them,
                // but pass through unrelated pickup/story triggers so scenery and
                // actual craft targets keep predictable aim priority.
                var isReactiveCraft = hit.collider.GetComponentInParent<IWaterReactiveCraft>() != null;
                var isBoss = hit.collider.GetComponentInParent<ScrapStormSentinel>() != null;
                if (hit.collider.isTrigger && !isReactiveCraft && !isBoss) continue;

                closestDistance = hit.distance;
                closestIndex = i;
            }

            return closestIndex;
        }

        internal static bool IsCameraFramingTrigger(Collider collider)
        {
            return collider != null && collider.isTrigger
                && collider.GetComponentInParent<CameraFramingZone>() != null;
        }

        private bool BreakInvisibilityForWaterSpray()
        {
            if (!IsInvisible) return false;

            // Keep _invisibilityReadyAt intact: firing ends the active cloak,
            // but does not shorten its already-running cooldown.
            _invisibleUntil = 0f;
            ApplyHiddenState(IsPhased);
            GameplayFeedback.Toast("Water Spray breaks Shimmer.");
            return true;
        }

        private void ActivateInvisibility()
        {
            if (IsInvisible)
            {
                // The ability is edge-triggered. A second press during the cloak
                // should explain why it did not restart instead of appearing flaky.
                SetAbilityFeedback("Shimmer is already active.");
                return;
            }
            if (Time.time < _invisibilityReadyAt)
            {
                SetAbilityFeedback("Shimmer recharging · ready soon");
                return;
            }

            _invisibleUntil = Time.time + invisibilityDuration;
            _invisibilityReadyAt = Time.time + invisibilityCooldown;
            SetAbilityFeedback("Shimmer on · scouts lose your trail");
            ApplyHiddenState(true);
            EmitShimmerBurst();
            SplatContactFeedback.Ensure(gameObject).AbilityPulse(_motor, false);
            TempSfxPlayer.PlayToastBlip();
            GameEvents.RaisePlayerCaptionRequested("Splat: [shimmers out of sight]", 1.5f);
            GameplayFeedback.Toast("Shimmer cloak! Craft scouts lose your trail.");
        }

        private void TryActivatePhase()
        {
            if (_characterController == null)
            {
                SetAbilityFeedback("Slip is unavailable.");
                return;
            }

            var best = FindNearestPhaseBarrier(forceRefresh: true);

            if (best == null || !best.TryPhaseThrough(_characterController, phaseDuration))
            {
                SetAbilityFeedback("Move close to a paper gate to slip through.");
                return;
            }

            _phasedUntil = Mathf.Max(_phasedUntil, Time.time + phaseDuration);
            SetAbilityFeedback("Slip on · keep moving through the gate");
            PhaseActivationsForDiagnostics++;
            ApplyHiddenState(true);
            EmitShimmerBurst();
            SplatContactFeedback.Ensure(gameObject).AbilityPulse(_motor, true);
            TempSfxPlayer.PlayPingline();
            GameEvents.RaisePlayerCaptionRequested("Splat: [phases through paper]", 1.5f);
            GameplayFeedback.Toast("Slip through the paper! Keep moving.");
        }

        private void RefreshPhaseTargetAvailability()
        {
            if (Time.time < _nextPhaseAvailabilityRefreshAt) return;
            _nextPhaseAvailabilityRefreshAt = Time.time + 0.16f;
            HasPhaseTargetInReachForHud = FindNearestPhaseBarrier() != null;
        }

        private PhaseableCraftBarrier FindNearestPhaseBarrier(bool forceRefresh = false)
        {
            if (forceRefresh || _phaseBarrierCache == null
                || Time.time >= _nextPhaseBarrierCacheRefreshAt)
            {
                _phaseBarrierCache = FindObjectsByType<PhaseableCraftBarrier>(FindObjectsInactive.Exclude);
                _nextPhaseBarrierCacheRefreshAt = Time.time + 1f;
            }

            PhaseableCraftBarrier best = null;
            var bestDistance = phaseSearchRadius * phaseSearchRadius;
            for (var i = 0; i < _phaseBarrierCache.Length; i++)
            {
                var barrier = _phaseBarrierCache[i];
                if (barrier == null || !barrier.isActiveAndEnabled) continue;
                var delta = barrier.ClosestPoint(transform.position) - transform.position;
                var sqrDistance = delta.sqrMagnitude;
                if (sqrDistance >= bestDistance) continue;
                var planar = Vector3.ProjectOnPlane(delta, Vector3.up);
                if (planar.sqrMagnitude > 0.01f
                    && Vector3.Dot(transform.forward, planar.normalized) < -0.15f)
                    continue;
                best = barrier;
                bestDistance = sqrDistance;
            }

            return best;
        }

        private void OnPlayerRespawned()
        {
            _invisibleUntil = 0f;
            _phasedUntil = 0f;
            _invisibilityReadyAt = 0f;
            _waterTapExpiresAt = -1f;
            _hasWaterSprayerAimTarget = false;
            _motor?.ClearAimFacingDirection();
            if (_waterJet != null) _waterJet.enabled = false;
            if (_waterJetCore != null) _waterJetCore.enabled = false;
            CancelPhaseCollisions();
            ApplyHiddenState(false);
        }

        private void CancelPhaseCollisions()
        {
            if (_characterController == null) return;
            var barriers = FindObjectsByType<PhaseableCraftBarrier>(FindObjectsInactive.Include);
            for (var i = 0; i < barriers.Length; i++)
                barriers[i]?.CancelPhaseThrough(_characterController);
        }

        private void RefreshCharacterRenderers()
        {
            _characterRenderers.Clear();
            _originalForceOff.Clear();
            var renderers = GetComponentsInChildren<Renderer>(true);
            for (var i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer == null || renderer is ParticleSystemRenderer) continue;
                _characterRenderers.Add(renderer);
                _originalForceOff.Add(renderer.forceRenderingOff);
            }
        }

        private void ApplyHiddenState(bool hidden)
        {
            if (_characterRenderers.Count == 0) RefreshCharacterRenderers();
            for (var i = 0; i < _characterRenderers.Count; i++)
            {
                var renderer = _characterRenderers[i];
                if (renderer != null)
                {
                    renderer.forceRenderingOff = hidden || _originalForceOff[i];
                }
            }
            _lastHiddenState = hidden;
        }

        private void CreateWaterPresentation()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader == null) return;

            _waterMaterial = new Material(shader) { name = "Splat Water Jet (Runtime)" };
            if (_waterMaterial.HasProperty("_BaseColor"))
                _waterMaterial.SetColor("_BaseColor", new Color(0.25f, 0.89f, 1f, 0.9f));
            if (_waterMaterial.HasProperty("_Color"))
                _waterMaterial.SetColor("_Color", new Color(0.25f, 0.89f, 1f, 0.9f));
            if (_waterMaterial.HasProperty("_Surface")) _waterMaterial.SetFloat("_Surface", 1f);
            _waterMaterial.renderQueue = (int)RenderQueue.Transparent;
            _waterMaterial.SetOverrideTag("RenderType", "Transparent");
            if (_waterMaterial.HasProperty("_SrcBlend")) _waterMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (_waterMaterial.HasProperty("_DstBlend")) _waterMaterial.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (_waterMaterial.HasProperty("_ZWrite")) _waterMaterial.SetInt("_ZWrite", 0);
            _waterMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            var jetObject = new GameObject("ART_SplatWaterJet");
            jetObject.transform.SetParent(transform, false);
            _waterJet = jetObject.AddComponent<LineRenderer>();
            _waterJet.useWorldSpace = true;
            _waterJet.positionCount = 4;
            _waterJet.startWidth = 0.20f;
            _waterJet.endWidth = 0.10f;
            _waterJet.numCapVertices = 3;
            _waterJet.numCornerVertices = 2;
            _waterJet.material = _waterMaterial;
            _waterJet.startColor = new Color(0.72f, 0.97f, 1f, 0.92f);
            _waterJet.endColor = new Color(0.20f, 0.80f, 1f, 0.62f);
            _waterJet.shadowCastingMode = ShadowCastingMode.Off;
            _waterJet.receiveShadows = false;
            _waterJet.enabled = false;

            // A narrow bright center makes the stream read as water at gameplay
            // distance while the translucent outer ribbon keeps the handmade,
            // soft spray silhouette. It shares the same material and lifetime.
            var coreObject = new GameObject("ART_SplatWaterJetCore");
            coreObject.transform.SetParent(transform, false);
            _waterJetCore = coreObject.AddComponent<LineRenderer>();
            _waterJetCore.useWorldSpace = true;
            _waterJetCore.positionCount = 4;
            _waterJetCore.startWidth = 0.055f;
            _waterJetCore.endWidth = 0.018f;
            _waterJetCore.numCapVertices = 3;
            _waterJetCore.numCornerVertices = 2;
            _waterJetCore.material = _waterMaterial;
            _waterJetCore.startColor = new Color(1f, 1f, 1f, 0.96f);
            _waterJetCore.endColor = new Color(0.78f, 0.97f, 1f, 0.92f);
            _waterJetCore.shadowCastingMode = ShadowCastingMode.Off;
            _waterJetCore.receiveShadows = false;
            _waterJetCore.enabled = false;

            var dropObject = new GameObject("ART_SplatWaterDrops");
            dropObject.transform.SetParent(transform, false);
            _waterDrops = dropObject.AddComponent<ParticleSystem>();
            // AddComponent can start a ParticleSystem before this Awake method
            // configures it, even though playOnAwake is disabled below.
            // Unity only permits changing duration while the system is stopped.
            _waterDrops.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _waterDrops.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.24f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.09f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.25f, 0.86f, 1f, 0.9f), new Color(0.85f, 0.99f, 1f, 0.95f));
            main.gravityModifier = 1.2f;
            main.maxParticles = 24;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = _waterDrops.emission;
            emission.enabled = false;
            var shape = _waterDrops.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.07f;
            var particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? shader;
            _waterParticleMaterial = new Material(particleShader) { name = "Splat Water Drops (Runtime)" };
            if (_waterParticleMaterial.HasProperty("_BaseColor"))
                _waterParticleMaterial.SetColor("_BaseColor", Color.white);
            if (_waterParticleMaterial.HasProperty("_Color"))
                _waterParticleMaterial.SetColor("_Color", Color.white);
            var renderer = _waterDrops.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _waterParticleMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void ShowWaterJet(Vector3 start, Vector3 end)
        {
            if (_waterJet == null) return;
            var delta = end - start;
            var arc = Mathf.Min(0.24f, delta.magnitude * 0.035f);
            _waterJet.SetPosition(0, start);
            _waterJet.SetPosition(1, Vector3.Lerp(start, end, 0.34f) + Vector3.down * arc * 0.28f);
            _waterJet.SetPosition(2, Vector3.Lerp(start, end, 0.72f) + Vector3.down * arc);
            _waterJet.SetPosition(3, end);
            if (_waterJetCore != null)
            {
                _waterJetCore.SetPosition(0, start);
                _waterJetCore.SetPosition(1, Vector3.Lerp(start, end, 0.34f) + Vector3.down * arc * 0.28f);
                _waterJetCore.SetPosition(2, Vector3.Lerp(start, end, 0.72f) + Vector3.down * arc);
                _waterJetCore.SetPosition(3, end);
                _waterJetCore.enabled = true;
            }
            _waterJet.enabled = true;
            // Keep the stream visible until the next held-fire burst. The old
            // 0.12 s window was shorter than the 0.28 s cadence, so spraying
            // appeared to flicker and quick shots were easy to miss.
            _waterJetVisibleUntil = Time.unscaledTime + Mathf.Max(
                WaterJetMinimumVisibleSeconds, waterRepeatSeconds);
        }

        private void EmitShimmerBurst()
        {
            if (_waterDrops == null) return;
            _waterDrops.transform.position = transform.position + Vector3.up * 1.05f;
            _waterDrops.Emit(18);
        }
    }
}
