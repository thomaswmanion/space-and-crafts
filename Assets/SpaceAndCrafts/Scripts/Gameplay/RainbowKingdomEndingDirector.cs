using System.Collections;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>
    /// Stages Arrival's installed, review-only rescue props after Rattle falls.
    /// The King remains visible in the closed gatehouse before the boss fight.
    /// </summary>
    public sealed class RainbowKingdomEndingDirector : MonoBehaviour
    {
        public const string RattleBossId = "scrap_storm_sentinel";
        public const string ScoutshipId = "rainbow_kingdom_scoutship";

        [SerializeField] private string requiredBossId = RattleBossId;
        [SerializeField] private string spaceshipId = ScoutshipId;
        [SerializeField] private Transform kingRoot;
        [SerializeField] private Transform kingVisualRoot;
        [SerializeField] private Transform restraintRoot;
        [SerializeField] private Transform shipRoot;
        [SerializeField] private Transform kingLeftArm;
        [SerializeField] private Transform kingRightArm;
        [SerializeField] private Vector3 freedKingWorldPosition = new(3.2f, 1.5f, 49f);
        [SerializeField] private Vector3 shipRevealWorldPosition = new(-8f, 1.5f, 49f);
        // The FBX's root needs its +90 X axis conversion to keep the modeled
        // character upright. Zeroing this parent tips the whole silhouette onto
        // its side because each authored part carries the inverse FBX correction.
        [SerializeField] private Vector3 rescuedKingLocalEulerAngles = new(90f, 0f, 0f);
        [SerializeField, Range(0.45f, 1f)] private float rescueRewardGroupSpread = 0.58f;
        [SerializeField] private Vector3 restraintOpenOffset = new(0f, 2.2f, 0f);
        [SerializeField, Min(0.1f)] private float restraintOpenDuration = 1.0f;
        [SerializeField, Min(0.1f)] private float kingCelebrationDuration = 1.8f;
        [SerializeField, Min(0f)] private float shipRevealHold = 2.2f;
        [SerializeField, Min(0f)] private float completionBreath = 0.5f;

        private bool _sequenceStarted;
        private bool _sequenceRunning;
        private bool _completionRaised;
        private bool _shipWasUnlockedAtSceneLoad;
        private bool _rewardRaised;
        private SplatMotor _stagedMotor;
        private bool _stagedMotorWasEnabled;
        private bool _heroStagedAtSafeGround;
        private bool _heroWasGroundedBeforeStage;
        private bool _heroPositionPreservedForEnding;
        private float _heroStageDisplacement;
        private Vector3 _kingCaptiveWorldPosition;
        private bool _kingCaptiveWorldPositionCaptured;

        // The rescue root also owns the oversized card-stock restraint prop.
        // Frame only the character artwork during the King close-up.
        public Transform KingRootForCamera => kingRoot;
        public Transform KingVisualRootForCamera => kingVisualRoot;
        public Transform ShipRootForCamera => shipRoot;
        public bool HasCompleteSceneReferencesForDiagnostics =>
            string.Equals(requiredBossId, RattleBossId, System.StringComparison.Ordinal)
            && string.Equals(spaceshipId, ScoutshipId, System.StringComparison.Ordinal)
            && kingRoot != null && kingVisualRoot != null && restraintRoot != null && shipRoot != null
            && kingRoot.GetComponentsInChildren<Renderer>(true).Length > 0
            && kingVisualRoot.GetComponentsInChildren<Renderer>(true).Length > 0
            && restraintRoot.GetComponentsInChildren<Renderer>(true).Length > 0
            && shipRoot.GetComponentsInChildren<Renderer>(true).Length > 0;

        public bool KingVisibleForDiagnostics => kingRoot != null && kingRoot.gameObject.activeInHierarchy;
        public bool KingStandingForDiagnostics => IsKingRenderedUpright();
        public bool KingFacesSplatForDiagnostics => DoesKingFaceSplat();

        private bool IsKingRenderedUpright()
        {
            if (kingVisualRoot == null
                || Quaternion.Angle(kingVisualRoot.localRotation, Quaternion.Euler(rescuedKingLocalEulerAngles)) > 4f)
                return false;

            var renderers = kingVisualRoot.GetComponentsInChildren<Renderer>(false);
            if (renderers.Length == 0) return false;

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            var horizontal = Mathf.Max(bounds.size.x, bounds.size.z);
            return bounds.size.y > horizontal * 1.12f;
        }

        private bool DoesKingFaceSplat()
        {
            if (kingRoot == null) return false;
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return false;
            var towardPlayer = player.transform.position - kingRoot.position;
            towardPlayer.y = 0f;
            return towardPlayer.sqrMagnitude > 0.01f
                && Vector3.Dot(kingRoot.forward, towardPlayer.normalized) >= 0.75f;
        }
        public bool RestraintVisibleForDiagnostics => restraintRoot != null && restraintRoot.gameObject.activeInHierarchy;
        public bool ScoutshipVisibleForDiagnostics => shipRoot != null && shipRoot.gameObject.activeInHierarchy;
        public bool ScoutshipWasUnlockedAtSceneLoadForDiagnostics => _shipWasUnlockedAtSceneLoad;
        public bool RescueStartedForDiagnostics => _sequenceStarted && !_shipWasUnlockedAtSceneLoad;
        public bool RescueCompletedForDiagnostics => _completionRaised;
        public bool RewardRaisedForDiagnostics => _rewardRaised;
        public bool HeroStagedAtSafeGroundForDiagnostics => _heroStagedAtSafeGround;
        public bool HeroWasGroundedBeforeStageForDiagnostics => _heroWasGroundedBeforeStage;
        public bool HeroPositionPreservedForEndingForDiagnostics => _heroPositionPreservedForEnding;
        public float HeroStageDisplacementForDiagnostics => _heroStageDisplacement;

        private void Awake()
        {
            ResolveKingVisualRoot();
            if (kingRoot != null && !_kingCaptiveWorldPositionCaptured)
            {
                // Keep the saved hostage location as the stable gate direction
                // even if reward staging is requested again after a reload.
                _kingCaptiveWorldPosition = kingRoot.position;
                _kingCaptiveWorldPositionCaptured = true;
            }

            if (!Application.isPlaying)
            {
                return;
            }

            ProgressSaveBridge.Ensure();
            if (PlayerProgressSave.HasSpaceshipUnlocked(spaceshipId))
            {
                _shipWasUnlockedAtSceneLoad = true;
                ShowRescuedState();
                return;
            }

            // Initial saved-scene state is explicit: captive visible behind the
            // binding; the reward ship cannot appear before the rescue sequence.
            if (kingRoot != null)
            {
                kingRoot.gameObject.SetActive(true);
            }

            if (restraintRoot != null)
            {
                restraintRoot.gameObject.SetActive(true);
            }

            if (shipRoot != null)
            {
                shipRoot.gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            GameEvents.BossDefeated += HandleBossDefeated;
        }

        private void OnDisable()
        {
            GameEvents.BossDefeated -= HandleBossDefeated;
            StopAllCoroutines();

            // If the director is disabled mid-beat, finish the flow so a bad
            // scene toggle cannot trap the player in the arena indefinitely.
            if (Application.isPlaying && _sequenceRunning && !_completionRaised)
            {
                FinishRescueAndComplete();
            }

            _sequenceRunning = false;
        }

        private bool HandleBossDefeated(string bossId)
        {
            if (!string.Equals(bossId, requiredBossId, System.StringComparison.Ordinal))
            {
                return false;
            }

            StageHeroForEnding();

            if (_sequenceStarted)
            {
                // A previously rescued save starts with the reward scene state
                // already visible; replaying the boss still completes the level.
                if (_shipWasUnlockedAtSceneLoad)
                {
                    CompleteLevelOnce();
                }

                return true;
            }

            if (kingRoot == null || restraintRoot == null || shipRoot == null)
            {
                Debug.LogError("[RainbowKingdomEndingDirector] Ending references are incomplete; completing with fallback.", this);
                _sequenceStarted = true;
                FinishRescueAndComplete();
                return true;
            }

            _sequenceStarted = true;
            _sequenceRunning = true;
            StartCoroutine(RescueSequence());
            return true;
        }

        private void StageHeroForEnding()
        {
            var playerObject = GameObject.FindGameObjectWithTag("Player");
            var motor = playerObject != null ? playerObject.GetComponent<SplatMotor>() : null;
            if (playerObject == null || motor == null)
            {
                return;
            }

            var originalPosition = playerObject.transform.position;
            _heroWasGroundedBeforeStage = motor.IsGrounded;
            _heroPositionPreservedForEnding = false;
            _heroStageDisplacement = 0f;

            var boss = FindAnyObjectByType<ScrapStormSentinel>();
            var arenaCenter = boss != null ? boss.transform.position : playerObject.transform.position;
            var offsets = new[]
            {
                new Vector3(0f, 0f, -3.2f),
                new Vector3(3.2f, 0f, -1.6f),
                new Vector3(-3.2f, 0f, -1.6f),
                new Vector3(3.2f, 0f, 1.6f),
                new Vector3(-3.2f, 0f, 1.6f),
                new Vector3(0f, 0f, 3.2f),
            };

            var controller = motor.GetComponent<CharacterController>();
            var supportMask = motor.GroundSupportMask;
            var stagePosition = originalPosition;
            RaycastHit selectedSupport = default;
            var foundWalkableSupport = motor.IsGrounded
                && TryFindGroundedSupport(originalPosition, playerObject.transform, controller,
                    motor, supportMask, out stagePosition, out selectedSupport);

            if (foundWalkableSupport)
            {
                _heroPositionPreservedForEnding = true;
            }
            else
            {
                for (var i = 0; i < offsets.Length && !foundWalkableSupport; i++)
                {
                    var sample = arenaCenter + offsets[i];
                    var hits = Physics.RaycastAll(sample + Vector3.up * 8f, Vector3.down, 20f,
                        supportMask, QueryTriggerInteraction.Ignore);
                    System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                    for (var hitIndex = 0; hitIndex < hits.Length; hitIndex++)
                    {
                        var hit = hits[hitIndex];
                        if (hit.collider == null || hit.collider.transform.IsChildOf(playerObject.transform)
                            || hit.normal.y < 0.65f)
                        {
                            continue;
                        }

                        stagePosition = new Vector3(sample.x,
                            GetSupportedRootY(hit.point.y, controller), sample.z);
                        selectedSupport = hit;
                        foundWalkableSupport = true;
                        break;
                    }
                }
            }

            if (foundWalkableSupport)
            {
                if (controller != null)
                {
                    controller.enabled = false;
                }
                playerObject.transform.position = stagePosition;
                if (controller != null)
                {
                    controller.enabled = true;
                }

                motor.HardResetState();
                _stagedMotor = motor;
                _stagedMotorWasEnabled = motor.enabled;
                motor.enabled = false;
                _heroStagedAtSafeGround = true;
                _heroStageDisplacement = Vector3.Distance(originalPosition, playerObject.transform.position);
#if UNITY_EDITOR
                var supportName = selectedSupport.collider != null ? selectedSupport.collider.name : "MotorGroundSupport";
                var supportPoint = selectedSupport.collider != null ? selectedSupport.point : motor.GroundSupportPoint;
                var supportNormal = selectedSupport.collider != null ? selectedSupport.normal : motor.GroundNormal;
                Debug.Log($"[ArrivalEnding] Splat staged at walkable arena support: position={playerObject.transform.position:F2}, support={supportName}, point={supportPoint:F2}, normal={supportNormal:F2}, groundedBefore={_heroWasGroundedBeforeStage}, preservedPosition={_heroPositionPreservedForEnding}, displacement={_heroStageDisplacement:F2}m.", this);
#endif
                return;
            }

#if UNITY_EDITOR
            Debug.LogError("[RainbowKingdomEndingDirector] Could not find walkable support for the rescue stage; leaving Splat at the relay strike position.", this);
#endif
        }

        private static bool TryFindGroundedSupport(Vector3 playerPosition, Transform playerRoot,
            CharacterController controller, SplatMotor motor, int supportMask,
            out Vector3 supportedRootPosition, out RaycastHit supportHit)
        {
            supportedRootPosition = playerPosition;
            supportHit = default;
            var footY = controller != null ? controller.bounds.min.y : playerPosition.y;
            var skinWidth = controller != null ? controller.skinWidth : 0.03f;
            var sampleRadius = controller != null
                ? Mathf.Min(controller.bounds.extents.x, controller.bounds.extents.z) * 0.32f
                : 0.16f;
            var rayHeightOffsets = new[] { skinWidth + 0.05f, 0.45f };
            var rayDistances = new[]
            {
                Mathf.Max(0.8f, skinWidth + 0.65f),
                Mathf.Max(1.25f, skinWidth + 1.05f)
            };

            var found = false;
            var bestHeightDelta = float.PositiveInfinity;
            var bestHit = default(RaycastHit);

            for (var pass = 0; pass < rayHeightOffsets.Length && !found; pass++)
            {
                var originY = footY + rayHeightOffsets[pass];
                var rayDistance = rayDistances[pass];
                for (var sample = 0; sample < 5; sample++)
                {
                    var rayOrigin = new Vector3(playerPosition.x, originY, playerPosition.z);
                    switch (sample)
                    {
                        case 1: rayOrigin.x += sampleRadius; break;
                        case 2: rayOrigin.x -= sampleRadius; break;
                        case 3: rayOrigin.z += sampleRadius; break;
                        case 4: rayOrigin.z -= sampleRadius; break;
                    }

                    var hits = Physics.RaycastAll(rayOrigin, Vector3.down, rayDistance,
                        supportMask, QueryTriggerInteraction.Ignore);
                    for (var i = 0; i < hits.Length; i++)
                    {
                        var hit = hits[i];
                        if (hit.collider == null
                            || hit.collider.transform == playerRoot
                            || hit.collider.transform.IsChildOf(playerRoot)
                            || hit.collider.GetComponentInParent<ScrapStormSentinel>() != null
                            || hit.normal.y < 0.65f)
                        {
                            continue;
                        }

                        var candidateRootY = GetSupportedRootY(hit.point.y, controller);
                        var heightDelta = Mathf.Abs(candidateRootY - playerPosition.y);
                        if (heightDelta > 0.45f)
                        {
                            continue;
                        }

                        if (!found || heightDelta < bestHeightDelta)
                        {
                            found = true;
                            bestHeightDelta = heightDelta;
                            bestHit = hit;
                        }
                    }
                }
            }

            if (found)
            {
                var clampedRootY = GetSupportedRootY(bestHit.point.y, controller);
                if (Mathf.Abs(clampedRootY - playerPosition.y) > 0.22f)
                {
                    clampedRootY = playerPosition.y;
                }

                supportedRootPosition = new Vector3(playerPosition.x, clampedRootY, playerPosition.z);
                supportHit = bestHit;
                return true;
            }

            // If SplatMotor is already grounded on a verified walkable surface,
            // preserve that grounded spot rather than warping Splat across the arena.
            if (motor != null && motor.IsGrounded)
            {
                var supportPoint = motor.GroundSupportPoint;
                var horizontalDelta = Vector2.Distance(
                    new Vector2(playerPosition.x, playerPosition.z),
                    new Vector2(supportPoint.x, supportPoint.z));
                var candidateRootY = GetSupportedRootY(supportPoint.y, controller);
                if (horizontalDelta <= 1.25f && Mathf.Abs(candidateRootY - playerPosition.y) <= 0.45f)
                {
                    if (Mathf.Abs(candidateRootY - playerPosition.y) > 0.22f)
                    {
                        candidateRootY = playerPosition.y;
                    }

                    supportedRootPosition = new Vector3(playerPosition.x, candidateRootY, playerPosition.z);
                    return true;
                }

                supportedRootPosition = playerPosition;
                return true;
            }

            return false;
        }

        private static float GetSupportedRootY(float supportPointY, CharacterController controller)
        {
            return supportPointY + (controller != null
                ? controller.height * 0.5f - controller.center.y + 0.02f
                : 0.02f);
        }

        private void RestoreStagedMotor()
        {
            if (_stagedMotor != null)
            {
                _stagedMotor.enabled = _stagedMotorWasEnabled;
                _stagedMotor = null;
            }
        }

        private IEnumerator RescueSequence()
        {
#if UNITY_EDITOR
            Debug.Log("[ArrivalEnding] Restraint release sequence started.", this);
#endif
            var closedPosition = restraintRoot.localPosition;
            var openPosition = closedPosition + restraintOpenOffset;
            var elapsed = 0f;
            while (elapsed < restraintOpenDuration)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / restraintOpenDuration));
                restraintRoot.localPosition = Vector3.Lerp(closedPosition, openPosition, t);
                if (t > 0.28f && t < 0.35f)
                {
                    TempCraftSparkBurst.Spawn(restraintRoot.position, 18, 0.7f);
                }

                yield return null;
            }

            restraintRoot.localPosition = openPosition;
            restraintRoot.gameObject.SetActive(false);
            // Move the freed King onto the open, supported plaza before his
            // celebration so the camera never presents the pose at the captive
            // installation point. This only stages the ship transform; it stays
            // inactive until the existing unlock beat below.
            StageRescuedRewardPositions();
#if UNITY_EDITOR
            Debug.Log("[ArrivalEnding] King freed; celebration started.", this);
#endif
            GameplayFeedback.Toast("The King is free.", 2.2f);
            yield return CelebrateKing();

            // This is the only gameplay call site for the ship unlock. It runs
            // after the visible restraint release and King's celebration beat.
            shipRoot.gameObject.SetActive(true);
            TempCraftSparkBurst.Spawn(shipRoot.position, 22, 0.85f);
            GameEvents.RaiseSpaceshipUnlocked(spaceshipId);
            _rewardRaised = true;
#if UNITY_EDITOR
            Debug.Log("[ArrivalEnding] Scoutship revealed and unlock raised.", this);
#endif
            GameplayFeedback.Toast("Scoutship unlocked.", 2.4f);

            if (shipRevealHold > 0f)
            {
                yield return new WaitForSeconds(shipRevealHold);
            }

            if (completionBreath > 0f)
            {
                yield return new WaitForSeconds(completionBreath);
            }

            CompleteLevelOnce();
        }

        private IEnumerator CelebrateKing()
        {
            if (kingRoot == null)
            {
                yield break;
            }

            var startPosition = kingRoot.localPosition;
            var captiveRotation = kingVisualRoot != null ? kingVisualRoot.localRotation : Quaternion.identity;
            var standingRotation = Quaternion.Euler(rescuedKingLocalEulerAngles);
            var leftStart = kingLeftArm != null ? kingLeftArm.localRotation : Quaternion.identity;
            var rightStart = kingRightArm != null ? kingRightArm.localRotation : Quaternion.identity;
            var elapsed = 0f;
            while (elapsed < kingCelebrationDuration)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.Clamp01(elapsed / kingCelebrationDuration);
                var standT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.58f));
                var bounce = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2f)) * (1f - t * 0.35f);
                var position = startPosition;
                position.y += bounce * 0.24f;
                kingRoot.localPosition = position;
                if (kingVisualRoot != null)
                {
                    kingVisualRoot.localRotation = Quaternion.Slerp(captiveRotation, standingRotation, standT);
                }

                if (kingLeftArm != null)
                {
                    kingLeftArm.localRotation = leftStart * Quaternion.Euler(0f, 0f, -28f * bounce);
                }

                if (kingRightArm != null)
                {
                    kingRightArm.localRotation = rightStart * Quaternion.Euler(0f, 0f, 28f * bounce);
                }

                yield return null;
            }

            kingRoot.localPosition = startPosition;
            if (kingVisualRoot != null) kingVisualRoot.localRotation = standingRotation;
            if (kingLeftArm != null) kingLeftArm.localRotation = leftStart;
            if (kingRightArm != null) kingRightArm.localRotation = rightStart;
            TempCraftSparkBurst.Spawn(kingRoot.position + Vector3.up * 1.5f, 20, 0.75f);
        }

        private void ResolveKingVisualRoot()
        {
            if (kingVisualRoot != null || kingRoot == null) return;
            foreach (var candidate in kingRoot.GetComponentsInChildren<Transform>(true))
            {
                if (candidate != kingRoot && candidate.name == "RainbowKing_RescueCharacter_Study")
                {
                    kingVisualRoot = candidate;
                    return;
                }
            }
        }

        private void SetKingStandingPose()
        {
            ResolveKingVisualRoot();
            if (kingVisualRoot != null)
            {
                kingVisualRoot.localRotation = Quaternion.Euler(rescuedKingLocalEulerAngles);
            }
        }

        private void ShowRescuedState()
        {
            if (kingRoot != null) kingRoot.gameObject.SetActive(true);
            // On later Arrival loads, keep the rescued King and unlocked ship
            // at their authored castle anchors. Player-relative staging belongs
            // to the live rescue beat; repeating it here can place the King
            // between the spawn camera and Splat on the permanent hub return.
            SetKingStandingPose();
            if (restraintRoot != null) restraintRoot.gameObject.SetActive(false);
            if (shipRoot != null) shipRoot.gameObject.SetActive(true);
            _sequenceStarted = true;
        }

        private void FinishRescueAndComplete()
        {
            _sequenceStarted = true;
            if (restraintRoot != null) restraintRoot.gameObject.SetActive(false);
            if (kingRoot != null) kingRoot.gameObject.SetActive(true);
            StageRescuedRewardPositions();
            SetKingStandingPose();
            if (shipRoot != null) shipRoot.gameObject.SetActive(true);
            if (!_rewardRaised && !_shipWasUnlockedAtSceneLoad && !string.IsNullOrWhiteSpace(spaceshipId))
            {
                GameEvents.RaiseSpaceshipUnlocked(spaceshipId);
                _rewardRaised = true;
            }
            CompleteLevelOnce();
        }

        private void StageRescuedRewardPositions()
        {
            // Stage from Splat's live planar basis so the reward reads beside
            // the player regardless of how the arena is rotated. Keep the ship
            // close to the pair but laterally opposite the King, so it reads as
            // a shared reward without sitting on either character's silhouette.
            var groupCenter = (freedKingWorldPosition + shipRevealWorldPosition) * 0.5f;
            var spread = Mathf.Clamp(rescueRewardGroupSpread, 0.45f, 1f);
            var splatObject = GameObject.FindGameObjectWithTag("Player");
            var splat = splatObject != null ? splatObject.transform : null;
            var splatPosition = splat != null ? splat.position : freedKingWorldPosition;
            var forward = splat != null ? Vector3.ProjectOnPlane(splat.forward, Vector3.up).normalized : Vector3.forward;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            var right = splat != null ? Vector3.ProjectOnPlane(splat.right, Vector3.up).normalized : Vector3.right;
            if (right.sqrMagnitude < 0.01f) right = Vector3.Cross(Vector3.up, forward).normalized;

            if (kingRoot != null)
            {
                var captivePosition = _kingCaptiveWorldPositionCaptured
                    ? _kingCaptiveWorldPosition
                    : kingRoot.position;
                var awayFromGate = splatPosition - captivePosition;
                awayFromGate.y = 0f;
                if (awayFromGate.sqrMagnitude < 0.25f)
                    awayFromGate = -forward;
                if (awayFromGate.sqrMagnitude < 0.01f)
                    awayFromGate = Vector3.back;
                awayFromGate.Normalize();
                var stagingRight = Vector3.Cross(Vector3.up, awayFromGate).normalized;
                if (stagingRight.sqrMagnitude < 0.01f)
                    stagingRight = right;

                // Keep the rescued King on the open-plaza side of Splat,
                // opposite the saved hostage/gate position. All variants stay
                // 2.5–3.2 m from Splat and are validated across the full render
                // footprint before moving the root.
                var kingCandidates = new[]
                {
                    splatPosition + awayFromGate * 2.75f,
                    splatPosition + awayFromGate * 2.9f + stagingRight * 0.35f,
                    splatPosition + awayFromGate * 2.9f - stagingRight * 0.35f,
                    splatPosition + awayFromGate * 3.1f + stagingRight * 0.25f,
                    splatPosition + awayFromGate * 2.65f - stagingRight * 0.4f,
                };
                if (TryResolveSupportedRootPosition(kingRoot,
                        kingVisualRoot != null ? kingVisualRoot : kingRoot, kingCandidates, out var supportedKing))
                {
                    kingRoot.position = supportedKing;
                    // The reward marker sits beyond Splat from the gate. Turn
                    // the King's authored +Z-facing front back toward Splat;
                    // otherwise the player sees only his back at the reunion.
                    kingRoot.rotation = Quaternion.LookRotation(-awayFromGate, Vector3.up);
#if UNITY_EDITOR
                    Debug.Log($"[ArrivalEnding] King staged on open-plaza side: separation={Vector3.Distance(splatPosition, supportedKing):F2}m, awayFromCaptive={Vector3.Dot((supportedKing - splatPosition).normalized, awayFromGate):F2}.", this);
#endif
                }
            }

            if (shipRoot != null)
            {
                var kingPosition = kingRoot != null ? kingRoot.position : splatPosition;
                var pairCenter = (splatPosition + kingPosition) * 0.5f;
                var shipCandidates = new[]
                {
                    pairCenter - right * 3.8f + forward * 0.6f,
                    pairCenter - right * 3.4f + forward * 1.8f,
                    pairCenter - right * 2.8f + forward * 2.5f,
                    Vector3.Lerp(groupCenter, shipRevealWorldPosition, spread),
                };
                if (TryResolveSupportedRootPosition(shipRoot, shipRoot, shipCandidates, out var supportedShip))
                    shipRoot.position = supportedShip;
            }
        }

        private static bool TryResolveSupportedRootPosition(Transform root, Transform boundsRoot, Vector3[] candidates,
            out Vector3 supportedRootPosition)
        {
            supportedRootPosition = root.position;
            var renderers = boundsRoot.GetComponentsInChildren<Renderer>(true);
            var hasBounds = false;
            var bounds = default(Bounds);
            for (var i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                if (!hasBounds)
                {
                    bounds = renderers[i].bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }
            }

            var rootToFloor = hasBounds ? root.position.y - bounds.min.y : 0f;
            var footprintX = hasBounds ? Mathf.Max(0.25f, bounds.extents.x * 0.72f) : 0.35f;
            var footprintZ = hasBounds ? Mathf.Max(0.25f, bounds.extents.z * 0.72f) : 0.35f;
            foreach (var candidate in candidates)
            {
                if (!TryFindSupportedGround(candidate, root, out var centerHit)) continue;
                var sampleOffsets = new[]
                {
                    new Vector3(footprintX, 0f, footprintZ),
                    new Vector3(footprintX, 0f, -footprintZ),
                    new Vector3(-footprintX, 0f, footprintZ),
                    new Vector3(-footprintX, 0f, -footprintZ),
                };
                var minGroundY = centerHit.point.y;
                var maxGroundY = centerHit.point.y;
                var supported = true;
                foreach (var offset in sampleOffsets)
                {
                    if (!TryFindSupportedGround(candidate + offset, root, out var cornerHit))
                    {
                        supported = false;
                        break;
                    }
                    minGroundY = Mathf.Min(minGroundY, cornerHit.point.y);
                    maxGroundY = Mathf.Max(maxGroundY, cornerHit.point.y);
                }
                if (!supported || maxGroundY - minGroundY > 0.65f) continue;

                supportedRootPosition = new Vector3(candidate.x, centerHit.point.y + rootToFloor, candidate.z);
                return true;
            }

            return false;
        }

        private static bool TryFindSupportedGround(Vector3 point, Transform root, out RaycastHit supportHit)
        {
            var origin = new Vector3(point.x, point.y + 12f, point.z);
            var hits = Physics.RaycastAll(origin, Vector3.down, 36f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (var i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit.collider == null || hit.normal.y < 0.65f
                    || hit.collider.transform.IsChildOf(root)
                    || hit.collider.GetComponentInParent<ScrapStormSentinel>() != null)
                {
                    continue;
                }

                supportHit = hit;
                return true;
            }

            supportHit = default;
            return false;
        }

        private void CompleteLevelOnce()
        {
            if (_completionRaised)
            {
                return;
            }

            _completionRaised = true;
            _sequenceRunning = false;
            RestoreStagedMotor();
#if UNITY_EDITOR
            Debug.Log("[ArrivalEnding] Sequence completed.", this);
#endif
            GameEvents.RaiseLevelCompleted();
        }
    }
}
