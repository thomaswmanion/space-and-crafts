using System.Collections;
using System.Collections.Generic;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Art;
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
        private const float WaterJetMinimumVisibleSeconds = 0.20f;
        private const float WaterSpraySfxRepeatSeconds = 0.55f;
        private const float WaterSprayCaptionRepeatSeconds = 1.5f;

        [Header("Input and aiming")]
        [SerializeField] private SplatInputReader input;
        [SerializeField] private Camera aimCamera;
        [SerializeField] private Transform waterMuzzle;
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
        private SplatSkeletonAnimator _skeleton;
        private SplatMeshyAnimatorDriver _meshAnimator;
        private LineRenderer _waterJet;
        private ParticleSystem _waterDrops;
        private Material _waterMaterial;
        private Material _waterParticleMaterial;
        private float _nextWaterShotAt;
        private float _nextWaterSpraySfxAt;
        private float _nextWaterSprayCaptionAt;
        private float _invisibleUntil;
        private float _invisibilityReadyAt;
        private float _phasedUntil;
        private float _waterJetVisibleUntil;
        private float _nextBossHintAt;
        private float _nextPhaseAvailabilityRefreshAt;
        private float _nextPhaseBarrierCacheRefreshAt;
        private PhaseableCraftBarrier[] _phaseBarrierCache;
        private bool _lastHiddenState;
        private bool _warnedMissingCamera;

        public bool IsInvisible => Time.time < _invisibleUntil;
        public bool IsPhased => Time.time < _phasedUntil;
        public float InvisibilitySecondsRemaining => Mathf.Max(0f, _invisibleUntil - Time.time);
        public float InvisibilityCooldownRemaining => Mathf.Max(0f, _invisibilityReadyAt - Time.time);
        public float PhaseSecondsRemaining => Mathf.Max(0f, _phasedUntil - Time.time);
        public bool HasPhaseTargetInReachForHud { get; private set; }
        public int WaterShotsForDiagnostics { get; private set; }
        public int WaterHitsForDiagnostics { get; private set; }
        public int PhaseActivationsForDiagnostics { get; private set; }

        public static bool IsPlayerInvisible(Transform candidate)
        {
            if (candidate == null) return false;
            var abilities = candidate.GetComponentInParent<SplatAbilityController>();
            return abilities != null && abilities.IsInvisible;
        }

        private void Awake()
        {
            if (input == null) input = GetComponent<SplatInputReader>();
            _characterController = GetComponent<CharacterController>();
            _skeleton = GetComponent<SplatSkeletonAnimator>();
            _meshAnimator = SplatMeshyAnimatorDriver.FindForPlayer(transform);
            if (aimCamera == null) aimCamera = Camera.main;
            RefreshCharacterRenderers();
            CreateWaterPresentation();
        }

        private void OnEnable()
        {
            GameEvents.PlayerRespawned += OnPlayerRespawned;
        }

        private void OnDisable()
        {
            GameEvents.PlayerRespawned -= OnPlayerRespawned;
            _invisibleUntil = 0f;
            _phasedUntil = 0f;
            CancelPhaseCollisions();
            ApplyHiddenState(false);
            if (_waterJet != null) _waterJet.enabled = false;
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
            if (GameplayPauseMenu.IsPaused) return;

            if (input == null) input = GetComponent<SplatInputReader>();
            if (aimCamera == null) aimCamera = Camera.main;
            if (_meshAnimator == null || !_meshAnimator.isActiveAndEnabled)
                _meshAnimator = SplatMeshyAnimatorDriver.FindForPlayer(transform);

            RefreshPhaseTargetAvailability();

            if (input == null) return;

            if (input.WaterGunPressedThisFrame && Time.time >= _nextWaterShotAt)
            {
                if (_skeleton != null && _skeleton.enabled)
                    _skeleton.PlayAction(SplatSkeletonAnimator.Action.Interact, 0.34f);
                else
                    _meshAnimator?.TriggerUseInvention();
            }

            if (input.WaterGunHeld && Time.time >= _nextWaterShotAt)
            {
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
            }
        }

        private void LateUpdate()
        {
            // The two timed abilities share one render state, but stealth itself
            // must remain distinct so craft enemies only ignore Splat when cloaked.
            var shouldHide = IsInvisible || IsPhased;
            if (shouldHide != _lastHiddenState) ApplyHiddenState(shouldHide);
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
            var hitCount = Physics.RaycastNonAlloc(ray, _waterHits, waterRange, waterTargetMask,
                QueryTriggerInteraction.Collide);
            var closestIndex = -1;
            var closestDistance = float.PositiveInfinity;
            for (var i = 0; i < hitCount; i++)
            {
                var hit = _waterHits[i];
                if (hit.collider == null || hit.collider.transform == transform
                    || hit.collider.transform.IsChildOf(transform) || hit.distance >= closestDistance)
                    continue;

                // Craft enemy bodies are trigger colliders. Let the ray see them,
                // but pass through unrelated pickup/story triggers so scenery and
                // actual craft targets keep predictable aim priority.
                var isReactiveCraft = hit.collider.GetComponentInParent<IWaterReactiveCraft>() != null;
                var isBoss = hit.collider.GetComponentInParent<ScrapStormSentinel>() != null;
                if (hit.collider.isTrigger && !isReactiveCraft && !isBoss) continue;

                closestDistance = hit.distance;
                closestIndex = i;
            }

            var end = closestIndex >= 0 ? _waterHits[closestIndex].point : ray.origin + ray.direction * waterRange;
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
                _waterDrops.Emit(closestIndex >= 0 ? 8 : 4);
            }
            WaterShotsForDiagnostics++;

            if (closestIndex < 0) return;

            var hitInfo = _waterHits[closestIndex];
            var target = hitInfo.collider.GetComponentInParent<IWaterReactiveCraft>();
            if (target != null && target.ReceiveWaterShot(hitInfo.point, ray.direction, waterStaggerSeconds))
            {
                WaterHitsForDiagnostics++;
                TempCraftSparkBurst.Spawn(hitInfo.point, 6, 0.28f);
                return;
            }

            if (hitInfo.collider.GetComponentInParent<ScrapStormSentinel>() != null
                && Time.time >= _nextBossHintAt)
            {
                GameplayFeedback.Toast("Rattle's relay needs a crafted invention!");
                _nextBossHintAt = Time.time + 2f;
            }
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
                GameplayFeedback.Toast($"Shimmer active: {Mathf.CeilToInt(InvisibilitySecondsRemaining)}s left.");
                return;
            }
            if (Time.time < _invisibilityReadyAt)
            {
                GameplayFeedback.Toast($"Shimmer ready in {Mathf.CeilToInt(_invisibilityReadyAt - Time.time)}");
                return;
            }

            _invisibleUntil = Time.time + invisibilityDuration;
            _invisibilityReadyAt = Time.time + invisibilityCooldown;
            ApplyHiddenState(true);
            EmitShimmerBurst();
            TempSfxPlayer.PlayToastBlip();
            GameEvents.RaisePlayerCaptionRequested("Splat: [shimmers out of sight]", 1.5f);
            GameplayFeedback.Toast("Shimmer cloak! Craft scouts lose your trail.");
        }

        private void TryActivatePhase()
        {
            if (_characterController == null)
            {
                GameplayFeedback.Toast("Splat needs a CharacterController to phase safely.");
                return;
            }

            var best = FindNearestPhaseBarrier(forceRefresh: true);

            if (best == null || !best.TryPhaseThrough(_characterController, phaseDuration))
            {
                GameplayFeedback.Toast("Get close to a paper-craft barrier to phase through it.");
                return;
            }

            _phasedUntil = Mathf.Max(_phasedUntil, Time.time + phaseDuration);
            PhaseActivationsForDiagnostics++;
            ApplyHiddenState(true);
            EmitShimmerBurst();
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
            _waterJet.startWidth = 0.085f;
            _waterJet.endWidth = 0.018f;
            _waterJet.numCapVertices = 3;
            _waterJet.numCornerVertices = 2;
            _waterJet.material = _waterMaterial;
            _waterJet.startColor = new Color(0.72f, 0.97f, 1f, 0.92f);
            _waterJet.endColor = new Color(0.20f, 0.80f, 1f, 0.62f);
            _waterJet.shadowCastingMode = ShadowCastingMode.Off;
            _waterJet.receiveShadows = false;
            _waterJet.enabled = false;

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
