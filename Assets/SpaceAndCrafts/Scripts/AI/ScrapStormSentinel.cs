using System.Collections;
using System.Collections.Generic;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using SpaceAndCrafts.VFX;
using UnityEngine;
using Unity.Profiling;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.AI
{
    /// <summary>
    /// Arrival mini-boss final exam for crafting and readable land combat. Boing-O-Matic
    /// is required to build for the encounter, and remains an easier route to the relay.
    /// Readable slam → expose relay → normal jump-stomp window → complete level.
    /// </summary>
    public sealed class ScrapStormSentinel : MonoBehaviour
    {
        private static readonly ProfilerMarker UpdateMarker = new("ScrapStormSentinel.Update");
        [SerializeField] private Transform body;
        [SerializeField] private BossWeakPoint weakPoint;
        [SerializeField] private Transform dangerRing;
        [SerializeField] private int hitsToDefeat = 3;
        [SerializeField] private float telegraphDuration = 1.15f;
        [SerializeField] private float slamDuration = 0.3f;
        [SerializeField] private float recoverDuration = 1.0f;
        [SerializeField] private float weakPointWindow = 3.2f;
        [SerializeField] private float slamHeight = 2.6f;
        [SerializeField] private float slamRadius = 3.4f;
        [SerializeField] private float slamForce = 9.5f;
        [SerializeField, Min(1f)] private float combatStartDistance = 18f;
        [SerializeField] private string requiredInventionId = "boing_o_matic";
        [SerializeField] private GameObject commissionedPhaseMiteVisualPrefab;

        private int _hits;
        private int _phase = 1;
        private bool _busy;
        private int _combatPatternIndex;
        private bool _defeated;
        private bool _combatStarted;
        private float _relayClosesAt = -1f;
        private bool _relayHitArmed;
        private SplatMotor _playerMotor;
        private readonly RaycastHit[] _slamGroundHits = new RaycastHit[16];
        private BossSlamGroundTelegraph _groundTelegraph;
        private Coroutine _combatLoop;
        private Vector3 _bodyBase;
        private Quaternion _bodyBaseRotation;
        private float _idleMotionPhase;
        private bool _usingCommissionedVisual;
        private Animator _visualAnimator;
        private CraftEnemyAnimator _craftBossAnimator;
        private float _slamTelegraphWeight;
        private float _slamImpactWeight;
        private float _activeSlamRadius;
        private float _hitRecoilUntil = -1f;
        private float _phaseSurgeUntil = -1f;
        private bool _hasInvention;
        private bool _hintedBoing;
        private float _weakPointPoseWeight;
        private Transform _clawArmL;
        private Transform _clawArmR;
        private Quaternion _clawLBase;
        private Quaternion _clawRBase;
        private readonly List<GameObject> _phaseMites = new();

        public bool HasRequiredInventionForVisuals => _hasInvention;
        public bool IsEncounterActive => _combatStarted && !_defeated;
        public float RelayWindowRemaining01 => IsWeakPointOpenForVisuals
            ? Mathf.Clamp01((_relayClosesAt - Time.time) / Mathf.Max(0.01f, PhaseWeakWindow())) : 0f;
        public int CurrentPhaseForVisuals => _phase;
        public int CurrentHitsForVisuals => _hits;
        public int HitsToDefeatForVisuals => Mathf.Max(1, hitsToDefeat);
        public bool IsWeakPointOpenForVisuals => weakPoint != null && weakPoint.IsExposed;
        public float SlamTelegraphWeightForVisuals => _slamTelegraphWeight;
        public float SlamImpactWeightForVisuals => _slamImpactWeight;
        public float HitRecoilWeightForVisuals => _hitRecoilUntil > Time.time
            ? Mathf.Clamp01((_hitRecoilUntil - Time.time) / 0.45f) : 0f;
        public float PhaseSurgeWeightForVisuals => _phaseSurgeUntil > Time.time
            ? Mathf.Clamp01((_phaseSurgeUntil - Time.time) / 0.85f) : 0f;
        public bool IsCalmedDownForVisuals => _defeated;

        public Vector3 AnimatedBodyLocalPositionForDiagnostics => body != null ? body.localPosition : Vector3.zero;
        public Vector3 AnimatedBodyLocalEulerForDiagnostics => body != null ? body.localEulerAngles : Vector3.zero;
        public Vector3 AnimatedBodyLocalScaleForDiagnostics => body != null ? body.localScale : Vector3.one;
        public bool UsesCommissionedVisualForDiagnostics => _usingCommissionedVisual;
        public bool IsDefeatedForDiagnostics => _defeated;
        public bool UsesRiggedVisualForDiagnostics => _visualAnimator != null
            && _visualAnimator.enabled && _visualAnimator.runtimeAnimatorController != null;
        public float WeakPointPoseWeightForDiagnostics => _weakPointPoseWeight;
        public string VisualAnimatorStateForDiagnostics
        {
            get
            {
                if (!UsesRiggedVisualForDiagnostics || _visualAnimator.layerCount == 0)
                    return "unavailable";

                var current = _visualAnimator.GetCurrentAnimatorStateInfo(0);
                var currentName = DescribeAnimatorState(current);
                if (!_visualAnimator.IsInTransition(0))
                    return $"{currentName}:{current.normalizedTime:F2}";

                var next = _visualAnimator.GetNextAnimatorStateInfo(0);
                return $"{currentName}->{DescribeAnimatorState(next)}:{next.normalizedTime:F2}";
            }
        }

        private static string DescribeAnimatorState(AnimatorStateInfo state)
        {
            if (state.IsName("Base Layer.Idle")) return "Idle";
            if (state.IsName("Base Layer.Walk")) return "Walk";
            if (state.IsName("Base Layer.Run")) return "Run";
            if (state.IsName("Base Layer.Attack")) return "Attack";
            if (state.IsName("Base Layer.Hit")) return "Hit";
            if (state.IsName("Base Layer.Knockdown")) return "Knockdown";
            return $"state-{state.fullPathHash:X8}";
        }

        private void Awake()
        {
            // Prefer the visual actually owned by this gameplay root. The saved
            // Arrival scene can retain a serialized reference to the separate
            // Meshy showcase copy; using it would offset the boss blocker and
            // camera framing zone away from Rattle's combat root.
            var commissionedVisual = transform.Find("ART_MeshyBossVisual");
            if (commissionedVisual != null && commissionedVisual.gameObject.activeInHierarchy)
            {
                body = commissionedVisual;
                _usingCommissionedVisual = true;
                var skinnedRenderers = commissionedVisual.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (var i = 0; i < skinnedRenderers.Length; i++)
                    skinnedRenderers[i].shadowCastingMode = ShadowCastingMode.Off;
            }
            else if (body == null || (body != transform && !body.IsChildOf(transform)))
            {
                if (body != null)
                {
                    Debug.LogWarning($"Rattle body '{body.name}' is outside gameplay root '{name}'; using the root until a local visual is available.", this);
                }

                body = transform;
            }

            _bodyBase = body.localPosition;
            _bodyBaseRotation = body.localRotation;
            _visualAnimator = body.GetComponentInChildren<Animator>(true);
            _craftBossAnimator = body.GetComponentInChildren<CraftEnemyAnimator>(true);
            _idleMotionPhase = Random.Range(0f, Mathf.PI * 2f);
            CacheClawArms();
            if (weakPoint != null)
            {
                weakPoint.SetExposed(false);
                var marker = gameObject.AddComponent<RattleRelayDirectionMarker>();
                marker.Configure(weakPoint);
            }

            ConfigureArenaCameraFraming();
            ConfigureBodyBlocker();
            if (weakPoint != null && gameObject.scene.name.Contains("Arrival"))
            {
                foreach (var blocker in GetComponents<Collider>())
                {
                    if (blocker == null || blocker.isTrigger) continue;
                    weakPoint.ConfigureReachableExposure(transform, blocker);
                    break;
                }
            }
            SetDangerRing(0f, false);

            if (Application.isPlaying
                && PlayerProgressSave.ShouldRestoreSessionProgress
                && PlayerProgressSave.HasCompletedWorld(SceneManager.GetActiveScene().name))
            {
                // Rainbow is a permanent crossroads after its rescue. Keep Rattle
                // calm on Continue so his arena cannot restart the completed main
                // quest. An explicit fresh Restart Kingdom session can replay him.
                _defeated = true;
                _hits = Mathf.Max(1, hitsToDefeat);
                _phase = 3;
                if (weakPoint != null)
                {
                    weakPoint.SetExposed(false);
                }
                SetDangerRing(0f, false);
            }
        }

        private void ConfigureBodyBlocker()
        {
            var colliders = GetComponents<Collider>();
            for (var i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null && !colliders[i].isTrigger)
                {
                    return;
                }
            }

            var renderers = (body != null ? body : transform).GetComponentsInChildren<Renderer>(true);
            var hasBounds = false;
            var visualBounds = new Bounds();
            for (var i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (!hasBounds)
                {
                    visualBounds = renderer.bounds;
                    hasBounds = true;
                }
                else
                {
                    visualBounds.Encapsulate(renderer.bounds);
                }
            }

            // Scene-installed Rattle has a rendered tin chassis but no solid body
            // collider. Use its measured world bounds to keep Splat from walking
            // through the boss and into the far-side sea. The weak-point trigger
            // remains a separate child collider and stays available while exposed.
            var scale = transform.lossyScale;
            var safeScaleX = Mathf.Max(0.001f, Mathf.Abs(scale.x));
            var safeScaleY = Mathf.Max(0.001f, Mathf.Abs(scale.y));
            var safeScaleZ = Mathf.Max(0.001f, Mathf.Abs(scale.z));
            var worldHeight = hasBounds ? visualBounds.size.y : 3.1f;
            var worldWidth = hasBounds ? visualBounds.size.x : 2.6f;
            var worldDepth = hasBounds ? visualBounds.size.z : 1.8f;
            var radiusWorld = Mathf.Clamp(Mathf.Min(worldWidth, worldDepth) * 0.42f, 0.78f, 1.15f);
            var heightWorld = Mathf.Max(radiusWorld * 2f, Mathf.Clamp(worldHeight * 0.92f, 2.4f, 3.3f));

            var blocker = gameObject.AddComponent<CapsuleCollider>();
            blocker.direction = 1;
            blocker.center = hasBounds
                ? transform.InverseTransformPoint(visualBounds.center)
                : new Vector3(0f, 1.55f / safeScaleY, 0f);
            blocker.radius = radiusWorld / Mathf.Min(safeScaleX, safeScaleZ);
            blocker.height = heightWorld / safeScaleY;
            blocker.isTrigger = false;
        }

        private void ConfigureArenaCameraFraming()
        {
            // Rattle's large chassis can overwhelm the follow camera when Splat
            // reaches the relay. Give the arena a soft framing volume so the view
            // backs up and includes both characters without taking orbit control.
            if (transform.Find("ART_RattleCameraFramingZone") != null)
            {
                return;
            }

            var zoneObject = new GameObject("ART_RattleCameraFramingZone");
            zoneObject.transform.SetParent(transform, false);
            zoneObject.transform.localPosition = body != null
                ? transform.InverseTransformPoint(body.position)
                : Vector3.zero;

            var trigger = zoneObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            // The Arrival arena root is uniformly scaled to 0.6, so a 12-unit
            // local sphere only framed the camera inside 7.2 world meters—well
            // after the 18 m combat loop had already started. Size this trigger
            // in world meters so the camera has time to settle before the first tell.
            const float framingRadiusWorld = 22f;
            var lossyScale = zoneObject.transform.lossyScale;
            var sphereScale = Mathf.Max(Mathf.Abs(lossyScale.x),
                Mathf.Max(Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z)));
            trigger.radius = framingRadiusWorld / Mathf.Max(0.001f, sphereScale);

            var zone = zoneObject.AddComponent<CameraFramingZone>();
            zone.Configure(body != null ? body : transform,
                weight: 0.8f,
                addDistance: 2.8f,
                addFov: 7f);
        }

        private void Update()
        {
            using (UpdateMarker.Auto()) UpdateCore();
        }

        private void UpdateCore()
        {
            // When a compatible commissioned rig or handmade CraftEnemyAnimator owns the boss,
            // it drives breathing, arms, head tracking, and diegetic relay pips directly.
            if (UsesRiggedVisualForDiagnostics || (_craftBossAnimator != null && _craftBossAnimator.isActiveAndEnabled))
            {
                return;
            }

            // Rattle's commissioned chassis has no idle clip. Give the visible
            // body a slow, scale-free weight shift between combat beats so the
            // boss does not freeze like a posed prop. Keep the AI root/colliders
            // fixed, and leave all coroutine-owned anticipation/recovery poses
            // untouched.
            if (_defeated || _busy || body == null || body == transform
                || _weakPointPoseWeight > 0.001f)
            {
                return;
            }

            var breathPhase = Time.time * 1.15f + _idleMotionPhase;
            var weightPhase = Time.time * 0.72f + _idleMotionPhase * 0.61f;
            body.localPosition = _bodyBase + Vector3.up * (0.045f * Mathf.Sin(breathPhase));
            body.localRotation = _bodyBaseRotation * Quaternion.Euler(
                3f * Mathf.Sin(weightPhase),
                0f,
                2f * Mathf.Sin(weightPhase * 0.83f + 0.7f));
        }

        private void CacheClawArms()
        {
            if (body == null)
            {
                return;
            }

            _clawArmL = body.Find("ART_ScrapStormClawArmL");
            _clawArmR = body.Find("ART_ScrapStormClawArmR");
            if (_clawArmL != null)
            {
                _clawLBase = _clawArmL.localRotation;
            }

            if (_clawArmR != null)
            {
                _clawRBase = _clawArmR.localRotation;
            }
        }

        private void OnEnable()
        {
            GameEvents.BuildCompleted += HandleBuildCompleted;
            var session = FindAnyObjectByType<LevelSession>();
            if (session != null && session.HasInvention(requiredInventionId))
            {
                _hasInvention = true;
            }

            StartCombatLoopIfReady();
        }

        private void OnDisable()
        {
            GameEvents.BuildCompleted -= HandleBuildCompleted;
            if (_combatLoop != null)
            {
                StopCoroutine(_combatLoop);
                _combatLoop = null;
            }

            _busy = false;
            _relayHitArmed = false;
            if (!_defeated)
            {
                // A toggled, non-defeated arena restarts from phase one because
                // its temporary phase adds are cleared below.
                _combatStarted = false;
                _hits = 0;
                _phase = 1;
                _hintedBoing = false;
                _weakPointPoseWeight = 0f;
                if (weakPoint != null) weakPoint.SetExposed(false);
                if (body != null)
                {
                    body.localPosition = _bodyBase;
                    body.localRotation = _bodyBaseRotation;
                    ResetClawPose();
                }
                SetDangerRing(0f, false);
            }
            ClearPhaseMites();
        }

        public void NotifyWeakPointHit()
        {
            if (_defeated || !_hasInvention || !_relayHitArmed || Time.time > _relayClosesAt)
            {
                return;
            }

            // The hitbox closes before invoking this callback. Consume the opening once.
            _relayHitArmed = false;
            _hits++;
            _hitRecoilUntil = Time.time + 0.45f;
            if (_craftBossAnimator != null)
            {
                _craftBossAnimator.TriggerHitFlash(Color.white, 0.22f);
            }
            TriggerVisual("Hit");
            TempSfxPlayer.PlayRattleRelayHit();
            GameplayFeedback.Toast($"Relay hit! Rattle's craft clamp loosens ({_hits}/{hitsToDefeat}).");
            PoseClawsLoosening();
            if (weakPoint != null)
            {
                CraftVfxDirector.PlayBossHit(weakPoint.transform.position);
                TempCraftSparkBurst.Spawn(weakPoint.transform.position, 12, 0.45f);
            }

            EscalatePhaseFromHits();
            var music = FindAnyObjectByType<WorldMusicDirector>();
            if (music != null)
            {
                music.SetCombatIntensity(Mathf.Clamp01(_hits / (float)Mathf.Max(1, hitsToDefeat)));
            }

            if (_hits >= hitsToDefeat)
            {
                StartCoroutine(DefeatRoutine());
            }
        }

        private void EscalatePhaseFromHits()
        {
            var next = 1;
            if (_hits >= 2)
            {
                next = 3;
            }
            else if (_hits >= 1)
            {
                next = 2;
            }

            if (next <= _phase)
            {
                return;
            }

            _phase = next;
            _phaseSurgeUntil = Time.time + 0.85f;
            if (_phase == 2)
            {
                GameEvents.RaiseCombatThreatCue(new CombatThreatCue(
                    CombatThreatSource.Rattle,
                    "RATTLE · WIDER SLAMS — WATCH THE SECOND RING", 2.4f, 100));
                TempSfxPlayer.PlayExpose();
                SpawnPhaseMites(2);
            }
            else if (_phase == 3)
            {
                GameEvents.RaiseCombatThreatCue(new CombatThreatCue(
                    CombatThreatSource.Rattle,
                    "RATTLE · DOUBLE SLAM — WAIT FOR THE RELAY", 2.4f, 100));
                TempSfxPlayer.PlayWarn(null);
                SpawnPhaseMites(3);
            }

            BossSpectacleDirector.PlayPhaseSurge(transform, _phase);
        }

        private void SpawnPhaseMites(int count)
        {
            // Boss reinforcements must use the same handmade craft identity as
            // the route. If scene wiring is missing, fail closed instead of
            // silently introducing the legacy organic Mite visual.
            var commissionedMiteVisual = commissionedPhaseMiteVisualPrefab;
            if (commissionedMiteVisual == null)
            {
                Debug.LogError($"{name} cannot spawn phase Mites without its handmade Scissors Mite visual prefab.", this);
                return;
            }

            for (var i = 0; i < count; i++)
            {
                var mite = new GameObject($"ART_ScrapMite_Phase{_phase}_{i}");
                mite.transform.position = transform.position + new Vector3((i - (count - 1) * 0.5f) * 2.2f, 0.7f, -2.5f);
                var a = new GameObject("PatrolA");
                a.transform.SetParent(mite.transform, false);
                a.transform.localPosition = new Vector3(-1.4f, 0f, 0f);
                var b = new GameObject("PatrolB");
                b.transform.SetParent(mite.transform, false);
                b.transform.localPosition = new Vector3(1.4f, 0f, 0f);
                var ai = mite.AddComponent<ScrapMite>();
                var visual = Instantiate(commissionedMiteVisual, mite.transform, false);
                visual.name = "ART_MeshyEnemyVisual";
                ai.ConfigurePatrol(a.transform, b.transform, 2.6f + _phase * 0.2f);
                _phaseMites.Add(mite);
            }
        }

        private void HandleBuildCompleted(string inventionId)
        {
            if (InventionCompatibility.Satisfies(requiredInventionId, inventionId))
            {
                _hasInvention = true;
                StartCombatLoopIfReady();
            }
        }

        private void StartCombatLoopIfReady()
        {
            // Keep Rattle visible while Splat gathers parts, but do not start the
            // slam encounter until its required craft is ready. BuildCompleted
            // calls this again so a nearby player begins the normal encounter
            // immediately after crafting; a distant player starts it on approach.
            if (!_hasInvention || _defeated || !isActiveAndEnabled || _combatLoop != null)
            {
                return;
            }

            _combatLoop = StartCoroutine(CombatLoop());
        }

        private IEnumerator CombatLoop()
        {
            while (!_combatStarted && !_defeated)
            {
                if (_playerMotor == null)
                {
                    _playerMotor = FindAnyObjectByType<SplatMotor>();
                }

                if (_playerMotor != null)
                {
                    var toPlayer = _playerMotor.transform.position - transform.position;
                    var startDistance = Mathf.Max(1f, combatStartDistance);
                    // The Castle's relay must receive power from either field
                    // signal before Rattle can engage. Other arenas stay independent.
                    var gateReady = !gameObject.scene.name.Contains("Arrival") || CastlePowerGate.PassageComplete();
                    bool inRange = toPlayer.sqrMagnitude <= startDistance * startDistance;
                    if (gameObject.scene.name.Contains("Arrival"))
                    {
                        // The Castle approach includes a long bridge. Starting the
                        // attack cycle at the gate spends the first relay window
                        // while Splat is still crossing it. Engage closer to the
                        // chassis, on the courtyard side of the approach.
                        float courtyardRange = Mathf.Min(startDistance, 12f);
                        var horizontal = Vector3.ProjectOnPlane(toPlayer, Vector3.up);
                        inRange = horizontal.sqrMagnitude <= courtyardRange * courtyardRange
                            && Mathf.Abs(toPlayer.y) <= 4f;
                    }
                    _combatStarted = gateReady && inRange;
                }

                if (!_combatStarted)
                {
                    // Keep the boss dormant during the long approach so its slam
                    // telegraphs and weak-point windows cannot expire offscreen.
                    yield return new WaitForSeconds(0.2f);
                }
            }

            if (_combatStarted && !_defeated)
            {
                // The player approaches the gateway boss from the terrace. The
                // Regent's authored chest target is on its forward side, so turn
                // toward Splat before the first tell instead of exposing the
                // target on the far side of the model.
                if (_playerMotor != null)
                {
                    var toPlayer = _playerMotor.transform.position - transform.position;
                    toPlayer.y = 0f;
                    if (toPlayer.sqrMagnitude > 0.01f)
                    {
                        var startRotation = transform.rotation;
                        var faceRotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                        const float turnDuration = 0.4f;
                        var turnElapsed = 0f;
                        while (turnElapsed < turnDuration && !_defeated)
                        {
                            turnElapsed += Time.deltaTime;
                            transform.rotation = Quaternion.Slerp(startRotation, faceRotation,
                                Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(turnElapsed / turnDuration)));
                            yield return null;
                        }

                        if (!_defeated)
                        {
                            transform.rotation = faceRotation;
                        }
                    }
                }
            }

            while (!_defeated)
            {
                if (_busy)
                {
                    yield return null;
                    continue;
                }

                // Track Splat only between attack sequences. Once the wind-up
                // begins, the chassis commits so a sidestep remains effective.
                yield return FacePlayerBeforeAttack();
                if (_defeated) yield break;

                var pattern = _combatPatternIndex++;
                yield return SlamCycle();
                // Phase two alternates single and widening strikes. Phase three
                // pairs a broad slam with a compact follow-up.
                if ((_phase >= 3 || (_phase == 2 && pattern % 2 == 0)) && !_defeated)
                {
                    // Final phase: crisp spark-hop beat before the follow-up double slam so the
                    // two-beat Mario-style combo reads unmistakably before the relay opens.
                    TempSfxPlayer.PlayRattleWarning();
                    TempCraftSparkBurst.Spawn(transform.position + Vector3.up * 1.4f, 10, 0.35f);
                    // Show the second strike loading during the existing pause.
                    // The broad follow-up leans outward; the compact one tucks in.
                    // Keep this on the visual body so the combat root stays fixed.
                    var reloadDuration = _phase >= 3 ? 0.8f : 0.7f;
                    var reloadElapsed = 0f;
                    while (reloadElapsed < reloadDuration && !_defeated)
                    {
                        reloadElapsed += Time.deltaTime;
                        var reload = Mathf.Clamp01(reloadElapsed / reloadDuration);
                        var brace = Mathf.Sin(reload * Mathf.PI);
                        body.localPosition = _bodyBase + Vector3.down * (0.14f * brace);
                        body.localRotation = _bodyBaseRotation * Quaternion.Euler(
                            (_phase >= 3 ? 8f : -12f) * brace, 0f,
                            (_phase >= 3 ? -4f : 4f) * brace);
                        PoseClawsWindUp(0.42f * brace);
                        yield return null;
                    }
                    body.localPosition = _bodyBase;
                    body.localRotation = _bodyBaseRotation;
                    ResetClawPose();
                    if (!_defeated)
                    {
                        yield return SlamCycle(followup: true);
                    }
                }

                if (_hasInvention && !_defeated)
                {
                    var weakWindow = PhaseWeakWindow();
                    if (weakPoint != null)
                    {
                        _relayClosesAt = Time.time + weakWindow;
                        _relayHitArmed = true;
                        weakPoint.OpenTimedExposure(weakWindow);
                        // Telegraph the punish window with the existing claw pivots
                        // so the player can read the opening before a projectile lands.
                        PoseClawsLoosening();
                        TempSfxPlayer.PlayRattleRelayOpen();
                        GameEvents.RaisePlayerCaptionRequested("Jump, then stomp onto the glowing relay from above!", 1.5f);
                        GameEvents.RaiseCombatThreatCue(new CombatThreatCue(
                            CombatThreatSource.Rattle,
                            "RATTLE · RELAY OPEN — JUMP/STOMP",
                            weakWindow,
                            110));
                        GameplayFeedback.Toast(_phase >= 2
                            ? "Rattle's relay is open — jump and stomp onto the relay from above!"
                            : "Rattle's glowing relay is open — jump and stomp onto the relay from above!");
                    }

                    yield return WeakPointOpenPose(weakWindow);
                    _relayHitArmed = false;
                    if (weakPoint != null && weakPoint.IsExposed)
                    {
                        weakPoint.SetExposed(false);
                    }
                }
                else if (!_hasInvention && !_hintedBoing)
                {
                    _hintedBoing = true;
                    GameplayFeedback.Toast("Rattle shrugs off your hits. Find the parts and build the Boing-O-Matic!");
                }

                // Let the chassis finish its recovery before the next tell. The
                // no-pause loop made Rattle chain attack poses like a mechanism
                // stuck in a cycle, leaving no readable neutral beat to reset.
                if (!_defeated)
                {
                    yield return new WaitForSeconds(0.7f);
                }
            }
        }

        private IEnumerator FacePlayerBeforeAttack()
        {
            if (_playerMotor == null) yield break;
            var direction = Vector3.ProjectOnPlane(_playerMotor.transform.position - transform.position, Vector3.up);
            if (direction.sqrMagnitude < 0.01f) yield break;
            var start = transform.rotation;
            var target = Quaternion.LookRotation(direction, Vector3.up);
            var angle = Quaternion.Angle(start, target);
            if (angle < 3f) yield break;
            // Limit each turn so the weak point cannot snap through the player.
            target = Quaternion.RotateTowards(start, target, 65f);
            var duration = Mathf.Clamp(angle / 160f, 0.18f, 0.45f);
            var elapsed = 0f;
            while (elapsed < duration && !_defeated)
            {
                elapsed += Time.deltaTime;
                transform.rotation = Quaternion.Slerp(start, target,
                    Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
                yield return null;
            }
        }

        private IEnumerator WeakPointOpenPose(float duration)
        {
            if (body == null || weakPoint == null)
            {
                yield return new WaitForSeconds(duration);
                yield break;
            }

            var elapsed = 0f;
            int lastCountdown = Mathf.CeilToInt(duration);
            while (elapsed < duration && weakPoint.IsExposed && !_defeated)
            {
                elapsed += Time.deltaTime;
                int countdown = Mathf.CeilToInt(Mathf.Max(0f, duration - elapsed));
                if (countdown != lastCountdown && countdown > 0)
                {
                    lastCountdown = countdown;
                    GameEvents.RaiseCombatThreatCue(new CombatThreatCue(
                        CombatThreatSource.Rattle,
                        RelayCountdownCaption(countdown, _hits, hitsToDefeat),
                        1.1f, 110));
                }
                _weakPointPoseWeight = Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01(elapsed / 0.2f));
                // The commissioned FBX is a single unrigged mesh and has no
                // claw-arm transforms to open. Give its existing chassis a
                // restrained scale-free recoil so the punish window reads on
                // the model that actually appears in gameplay.
                body.localPosition = _bodyBase + Vector3.up * (0.10f * _weakPointPoseWeight);
                body.localRotation = _bodyBaseRotation
                    * Quaternion.Euler(-9f * _weakPointPoseWeight, 0f, 0f);
                yield return null;
            }

            if (_defeated)
            {
                // DefeatRoutine owns the body transform from this point onward.
                // Do not blend the weak-point pose back to combat rest over it.
                _weakPointPoseWeight = 0f;
                yield break;
            }

            var recoveryStart = body.localPosition;
            var recoveryRotation = body.localRotation;
            var recoveryElapsed = 0f;
            const float recoveryDuration = 0.18f;
            while (recoveryElapsed < recoveryDuration)
            {
                recoveryElapsed += Time.deltaTime;
                var recover = Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01(recoveryElapsed / recoveryDuration));
                body.localPosition = Vector3.Lerp(recoveryStart, _bodyBase, recover);
                body.localRotation = Quaternion.Slerp(recoveryRotation, _bodyBaseRotation, recover);
                _weakPointPoseWeight = 1f - recover;
                yield return null;
            }

            body.localPosition = _bodyBase;
            body.localRotation = _bodyBaseRotation;
            _weakPointPoseWeight = 0f;
        }

        public static string RelayCountdownCaption(int seconds, int hits, int required)
            => $"RATTLE · RELAY OPEN {seconds}s — STOMP ({hits}/{required})";

        private float PhaseTelegraph() => Mathf.Max(0.85f, telegraphDuration * (_phase == 1 ? 1f : _phase == 2 ? 0.9f : 0.8f));

        private float PhaseRecover() => Mathf.Max(0.75f, recoverDuration * (_phase == 1 ? 1f : 0.9f));

        private float PhaseSlamRadius() => slamRadius * (_phase == 1 ? 1f : _phase == 2 ? 1.2f : 1.35f);

        private float PhaseSlamForce() => slamForce * (_phase == 1 ? 1f : _phase == 2 ? 1.15f : 1.3f);

        private float PhaseWeakWindow() => Mathf.Max(4.2f, weakPointWindow * (_phase == 1 ? 1f : 1.12f));

        private void RaiseSlamThreatCue(float duration, bool followup = false)
        {
            var message = followup && _phase >= 3
                ? "RATTLE · INNER SLAM — STAY OUTSIDE THE RING"
                : followup
                    ? "RATTLE · WIDE FOLLOW-UP — JUMP THE EDGE"
                    : _phase >= 3
                ? "RATTLE · WIDE SLAM — INNER FOLLOW-UP"
                : _phase == 2
                    ? "RATTLE · SHORT SLAM — WIDE FOLLOW-UP MAY COME"
                    : "RATTLE · SLAM WIND-UP — JUMP THE RING";
            GameEvents.RaiseCombatThreatCue(new CombatThreatCue(
                CombatThreatSource.Rattle, message, duration, 100));
        }

        private IEnumerator SlamCycle(bool followup = false)
        {
            _busy = true;
            TriggerVisual("Attack");
            body.localPosition = _bodyBase;
            body.localRotation = _bodyBaseRotation;

            // The final inner strike rebounds quickly after the broad impact.
            // The wider second-phase strike gets a longer warning.
            // Keep even the fast inner follow-up readable on its own.
            var tel = Mathf.Max(0.85f, PhaseTelegraph() * (followup ? (_phase >= 3 ? 0.82f : 1.12f) : 1f));
            // The second strike has its own clearly marked footprint. In the
            // final phase the safe outer lane stays open during the inner hit.
            var radius = PhaseSlamRadius() * (followup && _phase >= 3 ? 0.72f : !followup && _phase == 2 ? 0.83f : 1f);
            _activeSlamRadius = radius;
            const float anticipationPortion = 0.26f;
            const float anticipationDip = 0.10f;
            var elapsed = 0f;
            RaiseSlamThreatCue(tel + slamDuration + 0.2f, followup);
            TempSfxPlayer.PlayRattleWarning();
            SetDangerRing(0.2f, true);
            while (elapsed < tel)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / tel));
                _slamTelegraphWeight = t;
                _slamImpactWeight = 0f;
                // Load the frame with a short body dip before lift-off. Raising the
                // entire boss from the first telegraph frame looked like it simply
                // floated upward instead of bracing for a slam.
                var bodyOffset = t < anticipationPortion
                    ? -anticipationDip * Mathf.Sin(Mathf.PI * t / anticipationPortion)
                    : slamHeight * Mathf.SmoothStep(0f, 1f,
                        Mathf.Clamp01((t - anticipationPortion) / (1f - anticipationPortion)));
                body.localPosition = _bodyBase + Vector3.up * bodyOffset;
                var loaded = Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01(t / anticipationPortion));
                var liftProgress = Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01((t - anticipationPortion) / (1f - anticipationPortion)));
                // A compact backward load followed by a forward drive makes the
                // existing armored chassis communicate the slam through weight
                // and rotation. Keep it on the visual body; collision and scale
                // remain owned by the upright enemy root.
                var bodyPitch = -10f * loaded + 4f * liftProgress
                    + (followup && _phase >= 3 ? 7f * liftProgress : 0f);
                var bodyRoll = Mathf.Sin(t * Mathf.PI) * 2.5f;
                body.localRotation = _bodyBaseRotation * Quaternion.Euler(bodyPitch, 0f, bodyRoll);
                // Align the expanding edge with the actual impact, including descent.
                var impactProgress = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, tel + slamDuration));
                SetDangerRing(Mathf.Lerp(0.4f, radius, impactProgress), true);
                var clawWindUp = t < anticipationPortion
                    ? Mathf.SmoothStep(0f, 0.55f, Mathf.Clamp01(t / anticipationPortion))
                    : Mathf.Lerp(0.55f, 1f, Mathf.Clamp01((t - anticipationPortion) / (1f - anticipationPortion)));
                PoseClawsWindUp(clawWindUp);
                yield return null;
            }

            elapsed = 0f;
            var start = body.localPosition;
            var startRotation = body.localRotation;
            var impactRotation = _bodyBaseRotation * Quaternion.Euler(14f, 0f, 0f);
            while (elapsed < slamDuration)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / slamDuration));
                _slamTelegraphWeight = 1f - t;
                _slamImpactWeight = t;
                body.localPosition = Vector3.Lerp(start, _bodyBase, t);
                body.localRotation = Quaternion.Slerp(startRotation, impactRotation, t);
                var impactProgress = Mathf.Clamp01((tel + elapsed) / Mathf.Max(0.01f, tel + slamDuration));
                SetDangerRing(Mathf.Lerp(0.4f, radius, impactProgress), true);
                PoseClawsWindUp(1f - t);
                yield return null;
            }

            _slamTelegraphWeight = 0f;
            _slamImpactWeight = 1f;
            body.localPosition = _bodyBase;
            body.localRotation = impactRotation;
            ResetClawPose();
            TempSfxPlayer.PlaySlam("Rattle slams!");
            CraftVfxDirector.PlayBossSlam(transform.position + Vector3.up * 0.1f, radius);
            BossSlamGroundRipple.Spawn(transform.position + Vector3.up * 0.1f, radius);
            TempLandDustBurst.Spawn(transform.position + Vector3.up * 0.1f);
            var cam = FindAnyObjectByType<PlatformingCameraRig>();
            if (cam != null)
            {
                cam.Punch(0.28f + (_phase - 1) * 0.06f);
            }

            ApplySlamKnockback(radius, PhaseSlamForce());
            SetDangerRing(0f, false);

            var recoverDuration = PhaseRecover();
            elapsed = 0f;
            while (elapsed < recoverDuration)
            {
                elapsed += Time.deltaTime;
                var recoverT = Mathf.Clamp01(elapsed / recoverDuration);
                _slamImpactWeight = 1f - recoverT;
                // A single shallow recoil makes the heavy chassis settle after
                // impact without reintroducing a whole-body squash or repeated
                // jelly bounce.
                body.localPosition = _bodyBase + Vector3.up * (Mathf.Sin(recoverT * Mathf.PI) * 0.08f);
                body.localRotation = Quaternion.Slerp(impactRotation, _bodyBaseRotation, recoverT)
                    * Quaternion.Euler(0f, 0f, -3f * Mathf.Sin(recoverT * Mathf.PI));
                yield return null;
            }

            _slamTelegraphWeight = 0f;
            _slamImpactWeight = 0f;
            body.localPosition = _bodyBase;
            body.localRotation = _bodyBaseRotation;
            _busy = false;
        }

        private void SetDangerRing(float radius, bool active)
        {
            if (active && _groundTelegraph == null)
                _groundTelegraph = BossSlamGroundTelegraph.Create(transform);

            if (_groundTelegraph != null)
            {
                if (dangerRing != null) dangerRing.gameObject.SetActive(false);
                if (active) _groundTelegraph.SetRadius(radius, _activeSlamRadius > 0f ? _activeSlamRadius : PhaseSlamRadius());
                else _groundTelegraph.Hide();
                return;
            }

            if (dangerRing == null)
            {
                return;
            }

            dangerRing.gameObject.SetActive(active);
            if (!active)
            {
                return;
            }

            dangerRing.position = transform.position + Vector3.up * 0.05f;
            var maxR = _activeSlamRadius > 0f ? _activeSlamRadius : PhaseSlamRadius();
            var thickness = Mathf.Lerp(0.08f, 0.18f, Mathf.Clamp01(radius / maxR));
            var parentScale = dangerRing.parent != null ? dangerRing.parent.lossyScale : Vector3.one;
            dangerRing.localScale = new Vector3(
                radius * 2f / Mathf.Max(0.001f, Mathf.Abs(parentScale.x)),
                thickness / Mathf.Max(0.001f, Mathf.Abs(parentScale.y)),
                radius * 2f / Mathf.Max(0.001f, Mathf.Abs(parentScale.z)));
        }

        private void PoseClawsWindUp(float t)
        {
            t = Mathf.Clamp01(t);
            if (_clawArmL != null)
            {
                _clawArmL.localRotation = _clawLBase * Quaternion.Euler(-55f * t, 0f, 25f * t);
            }

            if (_clawArmR != null)
            {
                _clawArmR.localRotation = _clawRBase * Quaternion.Euler(-55f * t, 0f, -25f * t);
            }
        }

        private void ResetClawPose()
        {
            if (_clawArmL != null)
            {
                _clawArmL.localRotation = _clawLBase;
            }

            if (_clawArmR != null)
            {
                _clawArmR.localRotation = _clawRBase;
            }
        }

        private void PoseClawsLoosening()
        {
            var release = Mathf.Clamp01(_hits / (float)Mathf.Max(1, hitsToDefeat));
            if (_clawArmL != null)
            {
                _clawArmL.localRotation = _clawLBase * Quaternion.Euler(-8f - 14f * release,
                    0f, 30f + 24f * release);
            }

            if (_clawArmR != null)
            {
                _clawArmR.localRotation = _clawRBase * Quaternion.Euler(-8f - 14f * release,
                    0f, -30f - 24f * release);
            }
        }

        private void ApplySlamKnockback(float radius, float force)
        {
            if (_playerMotor == null) _playerMotor = FindAnyObjectByType<SplatMotor>();
            if (_playerMotor == null) return;

            var respawn = _playerMotor.GetComponentInParent<Player.PlayerRespawn>();
            var controller = _playerMotor.GetComponent<CharacterController>();
            if (respawn == null || respawn.IsInvulnerable || controller == null) return;

            var offset = _playerMotor.transform.position - transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude > radius * radius) return;

            // The slam travels along the ground. A jump clears it once the
            // player's feet rise above the shallow shockwave, even inside the
            // painted radius. Check the actual supporting surface so a nearby
            // raised platform is safe as well.
            var feetY = controller.bounds.min.y;
            var origin = new Vector3(_playerMotor.transform.position.x, feetY + 0.1f,
                _playerMotor.transform.position.z);
            var count = Physics.RaycastNonAlloc(origin, Vector3.down, _slamGroundHits, 0.5f,
                _playerMotor.GroundSupportMask, QueryTriggerInteraction.Ignore);
            var hasGround = false;
            for (var i = 0; i < count; i++)
            {
                var hit = _slamGroundHits[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(_playerMotor.transform)
                    || hit.collider.transform.IsChildOf(transform) || hit.normal.y < 0.65f
                    || Mathf.Abs(hit.point.y - transform.position.y) > 1.25f) continue;
                hasGround = true;
                break;
            }
            if (!hasGround) return;

            var push = offset.sqrMagnitude > 0.01f ? offset.normalized : -transform.forward;
            push.y = 0.55f;
            respawn.ApplyKnockback(push, force);
        }

        private IEnumerator DefeatRoutine()
        {
            _defeated = true;
            TriggerVisual("Defeat");
            ClearPhaseMites();
            SetDangerRing(0f, false);
            if (weakPoint != null)
            {
                weakPoint.SetExposed(false);
            }

            GameplayFeedback.Toast("Rattle lets go of the relay.");
            BossSpectacleDirector.PlayClearFanfare(transform);
            var bodyStart = body.localPosition;
            var bodyStartRotation = body.localRotation;
            // When Rattle uses our handmade CraftEnemyAnimator, let it perform a joyful calm-down bow
            // with open clamps & blue eyes instead of tipping sideways into the courtyard floor.
            var bodyFallRotation = _craftBossAnimator != null
                ? _bodyBaseRotation
                : bodyStartRotation * Quaternion.Euler(22f, 0f, 22f);
            var bodyEndPos = _craftBossAnimator != null
                ? _bodyBase
                : _bodyBase - Vector3.up * 0.28f;
            var clawLeftStart = _clawArmL != null ? _clawArmL.localRotation : Quaternion.identity;
            var clawRightStart = _clawArmR != null ? _clawArmR.localRotation : Quaternion.identity;
            var clawLeftRelease = _clawLBase * Quaternion.Euler(-16f, 0f, 60f);
            var clawRightRelease = _clawRBase * Quaternion.Euler(-16f, 0f, -60f);
            const float releaseDuration = 1.15f;
            var elapsed = 0f;
            while (elapsed < releaseDuration)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / releaseDuration));
                body.localPosition = Vector3.Lerp(bodyStart, bodyEndPos, t);
                body.localRotation = Quaternion.Slerp(bodyStartRotation, bodyFallRotation, t);
                if (_clawArmL != null)
                {
                    _clawArmL.localRotation = Quaternion.Slerp(clawLeftStart, clawLeftRelease, t);
                }

                if (_clawArmR != null)
                {
                    _clawArmR.localRotation = Quaternion.Slerp(clawRightStart, clawRightRelease, t);
                }

                yield return null;
            }

            // Keep the visual settled after calm-down instead of snapping upright before the exit delay.
            body.localPosition = bodyEndPos;
            body.localRotation = bodyFallRotation;
            if (_clawArmL != null) _clawArmL.localRotation = clawLeftRelease;
            if (_clawArmR != null) _clawArmR.localRotation = clawRightRelease;
            // Hold the release pose long enough to read before the gateway
            // response replaces the dialogue and reframes the camera.
            yield return new WaitForSeconds(0.9f);
            var music = FindAnyObjectByType<WorldMusicDirector>();
            if (music != null)
            {
                music.SetCombatIntensity(0f);
            }

            var endingHandled = GameEvents.RaiseBossDefeated("scrap_storm_sentinel");
            if (!endingHandled)
            {
                // Keep the prior completion path when the Arrival finale was not
                // installed, so an incomplete authoring pass cannot softlock a run.
                GameEvents.RaiseLevelCompleted();
            }

            // The scene director owns any staged rescue from this point onward.
            // It listens independently, so disabling Rattle cannot stop that coroutine.
            gameObject.SetActive(false);
        }

        private void ClearPhaseMites()
        {
            for (var i = 0; i < _phaseMites.Count; i++)
            {
                var mite = _phaseMites[i];
                if (mite == null)
                {
                    continue;
                }

                var miteAi = mite.GetComponent<ScrapMite>();
                if (miteAi != null)
                {
                    miteAi.DismissAfterBossDefeat();
                }
                else
                {
                    mite.SetActive(false);
                    Destroy(mite);
                }
            }

            _phaseMites.Clear();
        }

        private void TriggerVisual(string parameterName)
        {
            if (!UsesRiggedVisualForDiagnostics)
            {
                return;
            }

            var parameters = _visualAnimator.parameters;
            for (var i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].type == AnimatorControllerParameterType.Trigger
                    && parameters[i].name == parameterName)
                {
                    _visualAnimator.SetTrigger(parameterName);
                    return;
                }
            }
        }
    }
}
