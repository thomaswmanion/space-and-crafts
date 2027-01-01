#if UNITY_EDITOR
using System.Collections;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>
    /// Isolated integration probe for all three production Rattle relay hits,
    /// King rescue, ship/world persistence, route reveal, and Arrival reload.
    /// Player staging and Boing unlock are test setup; jump, down-plus-Jump,
    /// relay contact, boss defeat, ending events, and save writes use gameplay.
    /// </summary>
    public sealed class ArrivalBossEndingAcceptanceProbe : MonoBehaviour
    {
        private const string SceneName = "RainbowWorld_Arrival";
        private const string TestInventionId = "boing_o_matic";
        private const string SpaceshipId = RainbowKingdomEndingDirector.ScoutshipId;
        private const float ExposureWaitLimit = 55f;
        private const float HitWaitLimit = 1.75f;
        private const float LandingWaitLimit = 4f;
        private const float EndingWaitLimit = 20f;
        private const int ApproachFrameLimit = 180;

        private Keyboard _keyboard;
        private bool _finished;
        private SpaceAndCrafts.UI.RattleEncounterHud _hud;
        private bool _sawDodgeHud;
        private bool _sawStrikeHud;
        private bool _sawWindowDrain;
        private ScrapStormSentinel _patternBoss;
        private readonly bool[] _patternPassed = new bool[4];
        private readonly float[] _firstRadius = new float[4];
        private readonly int[] _firstPattern = new int[4];
        private float _tellStarted = -1f;
        private float _tellRadius;
        private int _tellPhase;
        private int _tellPattern;
        private bool _impactSampled;
        private readonly int[] _impactCounts = new int[4];
        private static readonly System.Reflection.FieldInfo RadiusField = typeof(ScrapStormSentinel)
            .GetField("_activeSlamRadius", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        private static readonly System.Reflection.FieldInfo PatternField = typeof(ScrapStormSentinel)
            .GetField("_combatPatternIndex", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        // Observe production state while the staged player is outside the hazard.
        // Human dodge timing is outside this probe's scope.
        private void SamplePatterns()
        {
            if (_patternBoss == null || RadiusField == null || PatternField == null) return;
            var weight = _patternBoss.SlamTelegraphWeightForVisuals;
            var impact = _patternBoss.SlamImpactWeightForVisuals;
            if (weight > 0.025f && _tellStarted < 0f)
            {
                _tellStarted = Time.time;
                _tellPhase = _patternBoss.CurrentPhaseForVisuals;
                _tellRadius = (float)RadiusField.GetValue(_patternBoss);
                _tellPattern = (int)PatternField.GetValue(_patternBoss);
                _impactSampled = false;
            }
            if (_tellStarted >= 0f && !_impactSampled && impact > 0.1f)
            {
                _impactSampled = true;
                var tellSeconds = Time.time - _tellStarted;
                if (_tellPhase < 1 || _tellPhase > 3 || _tellRadius <= 0f || tellSeconds < 0.55f) return;
                _impactCounts[_tellPhase]++;
                if (_tellPhase == 1) _patternPassed[1] = true;
                else if (_firstRadius[_tellPhase] <= 0f || _firstPattern[_tellPhase] != _tellPattern)
                {
                    _firstRadius[_tellPhase] = _tellRadius;
                    _firstPattern[_tellPhase] = _tellPattern;
                }
                else
                {
                    var first = _firstRadius[_tellPhase];
                    _patternPassed[_tellPhase] = _tellPhase == 2
                        ? _tellRadius > first * 1.1f
                        : _tellRadius < first * 0.85f;
                }
            }
            if (weight <= 0.025f && _patternBoss.SlamImpactWeightForVisuals <= 0.025f)
                _tellStarted = -1f;
        }


        private IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Finish(false, "Refused: isolated fresh-save harness is not active.");
                yield break;
            }

            // Scene-authored systems finish their Start methods on the next frame.
            yield return null;
            bool ready = false;
            string readiness = "Readiness check did not return.";
            yield return SpaceAndCrafts.Debugging.ArrivalFinaleReadinessProbe.Run((ok, detail) =>
            {
                ready = ok;
                readiness = detail;
            });
            if (!ready)
            {
                Finish(false, "Finale readiness: " + readiness);
                yield break;
            }
            if (!HasCastleApproach())
            {
                Finish(false, "Castle approach paint or discovery missing on first entry.");
                yield break;
            }

            var boss = FindAnyObjectByType<ScrapStormSentinel>();
            _patternBoss = boss;
            var weakPoint = boss != null ? boss.GetComponentInChildren<BossWeakPoint>(true) : null;
            var motor = FindAnyObjectByType<SplatMotor>();
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            var input = motor != null ? motor.GetComponent<SplatInputReader>() : null;
            if (boss == null || weakPoint == null || motor == null || controller == null || input == null
                || weakPoint.GetComponentInParent<ScrapStormSentinel>() != boss)
            {
                Finish(false, $"Required Arrival components missing or mismatched: boss={boss != null}, relay={weakPoint != null}, motor={motor != null}, capsule={controller != null}, input={input != null}.");
                yield break;
            }

            _keyboard = InputSystem.AddDevice<Keyboard>();
            if (_keyboard == null)
            {
                Finish(false, "Could not create isolated test keyboard.");
                yield break;
            }

            if (boss.CurrentHitsForVisuals != 0 || boss.IsDefeatedForDiagnostics)
            {
                Finish(false, $"Expected fresh Rattle; hits={boss.CurrentHitsForVisuals}, defeated={boss.IsDefeatedForDiagnostics}.");
                yield break;
            }

            GameEvents.RaiseBuildCompleted(TestInventionId);
            // This probe stages the encounter. The continuous route separately
            // earns the field craft and repairs its signal through keyboard input.
            SecretWonderRegistry.Ensure().TryClaim(CastlePowerGate.PinwheelSignal);
            var gate = FindAnyObjectByType<CastlePowerGate>();
            if (gate == null) { Finish(false, "Castle gate missing for staged encounter."); yield break; }
            gate.AuthorizeStagedPassageForDiagnostics();
            if (!TryStageSupported(motor, controller,
                    boss.transform.position - boss.transform.forward * 7f, out var initialSupport))
            {
                Finish(false, "Could not stage on walkable land outside Rattle's slam radius.");
                yield break;
            }
            Physics.SyncTransforms();
            yield return Settle(motor, 6);
            if (!motor.IsGrounded || !motor.WalkableSupportUnderCapsuleForDiagnostics)
            {
                Finish(false, $"Initial staging failed support: grounded={motor.IsGrounded}, support={initialSupport}.");
                yield break;
            }

            var endingAtStart = FindAnyObjectByType<RainbowKingdomEndingDirector>();
            var armField = typeof(RainbowKingdomEndingDirector).GetField("kingRightArm",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var rightArm = endingAtStart != null ? armField?.GetValue(endingAtStart) as Transform : null;
            var initialArmRotation = rightArm != null ? rightArm.localRotation : Quaternion.identity;
            var sawKingWave = false;
            var initialRevealCount = SpaceAndCrafts.Audio.RainbowRescueAudio.RevealCount;
            var initialWaveCount = SpaceAndCrafts.Audio.RainbowRescueAudio.WaveCount;
            var initialRoadsCount = SpaceAndCrafts.Audio.RainbowRescueAudio.RoadsCount;
            var hitReports = new System.Text.StringBuilder();
            for (var targetHit = 1; targetHit <= boss.HitsToDefeatForVisuals; targetHit++)
            {
                var exposureWait = 0f;
                while (exposureWait < ExposureWaitLimit && (!weakPoint.IsExposed
                       || !_patternPassed[Mathf.Clamp(boss.CurrentPhaseForVisuals, 1, 3)])
                       && !boss.IsDefeatedForDiagnostics)
                {
                    exposureWait += Time.unscaledDeltaTime;
                    yield return null;
                }
                if (!weakPoint.IsExposed || !_patternPassed[Mathf.Clamp(boss.CurrentPhaseForVisuals, 1, 3)])
                {
                Finish(false, $"Hit {targetHit}: relay or production attack pattern failed within {exposureWait:F2}s; phase={boss.CurrentPhaseForVisuals}, patterns={_patternPassed[1]}/{_patternPassed[2]}/{_patternPassed[3]}, sampled impacts={_impactCounts[1]}/{_impactCounts[2]}/{_impactCounts[3]}, hits={boss.CurrentHitsForVisuals}.");
                    yield break;
                }

                var nearPoint = boss.transform.position + boss.transform.forward * 4.2f;
                if (!TryStageSupported(motor, controller, nearPoint, out var nearSupport))
                {
                    Finish(false, $"Hit {targetHit}: no walkable front-side staging point ({nearPoint:F2}).");
                    yield break;
                }
                Physics.SyncTransforms();
                yield return Settle(motor, 4);
                if (!weakPoint.IsExposed || !motor.IsGrounded
                    || !motor.WalkableSupportUnderCapsuleForDiagnostics)
                {
                    Finish(false, $"Hit {targetHit}: staged state invalid; relay={weakPoint.IsExposed}, grounded={motor.IsGrounded}, support={motor.WalkableSupportUnderCapsuleForDiagnostics}, point={nearSupport}.");
                    yield break;
                }

                var start = motor.transform.position;
                var startY = start.y;
                var startHits = boss.CurrentHitsForVisuals;
                var startPounds = motor.GroundPoundStartCountForDiagnostics;
                var jumpDetected = false;
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Space));
                yield return null;
                jumpDetected = !motor.IsGrounded && motor.VerticalVelocity > 0f;

                var approachFrames = 0;
                while (approachFrames < ApproachFrameLimit && !motor.IsGrounded
                       && (HorizontalDistance(motor.transform.position, weakPoint.transform.position) > 1.05f
                           || motor.VerticalVelocity > 0f)
                       && boss.CurrentHitsForVisuals == startHits)
                {
                    QueueToward(_keyboard, motor.transform.position, weakPoint.transform.position, true);
                    approachFrames++;
                    yield return null;
                }

                var peakRise = motor.transform.position.y - startY;
                var releaseGap = HorizontalDistance(motor.transform.position, weakPoint.transform.position);
                // Pound is a camera-relative down + fresh jump input. Release
                // jump for a frame while holding down, then issue the edge.
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.S));
                yield return null;
                var released = !input.JumpHeld;
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.S, Key.Space));
                yield return null;
                var jumpEdge = input.JumpPressedThisFrame;

                var hitWait = 0f;
                while (hitWait < HitWaitLimit && boss.CurrentHitsForVisuals == startHits
                       && !motor.IsGrounded && !boss.IsDefeatedForDiagnostics)
                {
                    QueueToward(_keyboard, motor.transform.position, weakPoint.transform.position, false);
                    hitWait += Time.unscaledDeltaTime;
                    yield return null;
                }

                var hitSucceeded = boss.CurrentHitsForVisuals == targetHit;
                var poundStarted = motor.GroundPoundStartCountForDiagnostics > startPounds;
                hitReports.Append($" hit{targetHit}:jump={jumpDetected},rise={peakRise:F2}m,approach={approachFrames}f,gap={releaseGap:F2}m,release={released},fresh={jumpEdge},pound={poundStarted},hits={startHits}->{boss.CurrentHitsForVisuals},phase={boss.CurrentPhaseForVisuals};");
                if (!jumpDetected || peakRise < 1f || releaseGap > 1.3f
                    || !released || !jumpEdge || !poundStarted || !hitSucceeded)
                {
                    Finish(false, $"Production S+Space hit {targetHit} failed its input/contact gate.{hitReports}");
                    yield break;
                }

                InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
                if (targetHit < boss.HitsToDefeatForVisuals)
                {
                    var landingWait = 0f;
                    while (landingWait < LandingWaitLimit
                           && (!motor.IsGrounded || !motor.WalkableSupportUnderCapsuleForDiagnostics))
                    {
                        landingWait += Time.unscaledDeltaTime;
                        yield return null;
                    }
                    if (!motor.IsGrounded || !motor.WalkableSupportUnderCapsuleForDiagnostics)
                    {
                        Finish(false, $"After hit {targetHit}, Splat failed to recover on walkable ground.{hitReports}");
                        yield break;
                    }

                    if (!TryStageSupported(motor, controller,
                            boss.transform.position - boss.transform.forward * 7f, out var farSupport))
                    {
                        Finish(false, $"After hit {targetHit}, could not stage Splat outside the next slam: {farSupport}.");
                        yield break;
                    }
                    Physics.SyncTransforms();
                    yield return Settle(motor, 4);
                }
            }

            var ending = FindAnyObjectByType<RainbowKingdomEndingDirector>();
            var endingWait = 0f;
            var maxCelebrationRibbons = 0;
            var capturedKingRibbons = false;
            var capturedKingRibbonsLate = false;
            while (endingWait < EndingWaitLimit
                   && (ending == null || !ending.RescueCompletedForDiagnostics))
            {
                if (ending != null && ending.KingCelebrationActiveForDiagnostics)
                {
                    maxCelebrationRibbons = Mathf.Max(maxCelebrationRibbons,
                        ending.KingCelebrationVisibleCountForDiagnostics);
                    if (ending.KingCelebrationVisibleCountForDiagnostics >= 4)
                    {
                        var captureDir = System.IO.Path.GetFullPath("Temp/KingCelebrationCapture");
                        System.IO.Directory.CreateDirectory(captureDir);
                        if (!capturedKingRibbons)
                        {
                            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(captureDir, "ribbons-early.png"));
                            capturedKingRibbons = true;
                        }
                        else if (!capturedKingRibbonsLate && endingWait > 0.75f)
                        {
                            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(captureDir, "ribbons-late.png"));
                            capturedKingRibbonsLate = true;
                        }
                    }
                }
                if (rightArm != null && Quaternion.Angle(initialArmRotation, rightArm.localRotation) > 45f)
                    sawKingWave = true;
                endingWait += Time.unscaledDeltaTime;
                yield return null;
                ending = FindAnyObjectByType<RainbowKingdomEndingDirector>();
            }
            var gateway = FindAnyObjectByType<GatewayRevealPresenter>();
            var routeWait = 0f;
            while (routeWait < 12f
                   && (gateway == null || !gateway.AwakenedRouteVisualsActiveForDiagnostics))
            {
                routeWait += Time.unscaledDeltaTime;
                yield return null;
                gateway = FindAnyObjectByType<GatewayRevealPresenter>();
            }

            var railsField = typeof(GatewayRevealPresenter).GetField("_rainbowRouteRails",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var sawRoadWave = false;
            var waveWait = 0f;
            while (gateway != null && waveWait < 4f && !sawRoadWave)
            {
                var rails = railsField?.GetValue(gateway) as System.Collections.Generic.List<LineRenderer>;
                if (rails != null && rails.Count > 7)
                {
                    var first = rails[0];
                    var last = rails[rails.Count - 1];
                    sawRoadWave = first != null && last != null
                        && first.startColor.a > first.endColor.a + 0.08f
                        && first.startColor.a > last.startColor.a + 0.04f;
                }
                if (!sawRoadWave)
                {
                    waveWait += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
            bool rescueAudioRequested = SpaceAndCrafts.Audio.RainbowRescueAudio.RevealCount == initialRevealCount + 1
                && SpaceAndCrafts.Audio.RainbowRescueAudio.WaveCount == initialWaveCount + 1
                && SpaceAndCrafts.Audio.RainbowRescueAudio.RoadsCount == initialRoadsCount + 1;
            if (maxCelebrationRibbons < 2 || !rescueAudioRequested)
            {
                Finish(false, $"Rescue cues incomplete: ribbons={maxCelebrationRibbons}, audio requests={rescueAudioRequested}.{hitReports}");
                yield break;
            }
            if (!sawKingWave || !sawRoadWave)
            {
                Finish(false, $"Rescue presentation incomplete: kingWave={sawKingWave}, roadWave={sawRoadWave}.{hitReports}");
                yield break;
            }

            if (!_sawDodgeHud || !_sawStrikeHud || !_sawWindowDrain)
            {
                Finish(false, $"Rattle HUD missing: dodge={_sawDodgeHud}, strike={_sawStrikeHud}, window={_sawWindowDrain}.{hitReports}");
                yield break;
            }

            var rescueOk = ending != null && ending.RescueCompletedForDiagnostics
                && ending.RewardRaisedForDiagnostics && ending.KingVisibleForDiagnostics
                && ending.KingStandingForDiagnostics
                && ending.KingFacesSplatForDiagnostics
                && !ending.RestraintVisibleForDiagnostics && ending.ScoutshipVisibleForDiagnostics;
            var saveOk = PlayerProgressSave.HasSpaceshipUnlocked(SpaceshipId)
                && PlayerProgressSave.HasCompletedWorld(SceneName);
            var routesOk = gateway != null && gateway.AwakenedRouteVisualsActiveForDiagnostics
                && gateway.AwakenedRouteWorldIdsForDiagnostics.Count == 9
                && gateway.AwakenedRouteRailCountForDiagnostics == 63;
            if (!boss.IsDefeatedForDiagnostics || !rescueOk || !saveOk || !routesOk)
            {
                Finish(false, $"Three-hit fight/ending incomplete: defeated={boss.IsDefeatedForDiagnostics}, rescue={rescueOk}, ship/world saved={saveOk}, routes={gateway?.AwakenedRouteWorldIdsForDiagnostics.Count ?? 0}/9 rails={gateway?.AwakenedRouteRailCountForDiagnostics ?? 0}/63.{hitReports}");
                yield break;
            }

            var rescueVista = FindAnyObjectByType<SpaceAndCrafts.Cameras.GatewayCompleteVista>();
            var cameraWait = 0f;
            while (cameraWait < 12f && rescueVista != null
                   && !rescueVista.RescueShotsCompleteForDiagnostics)
            {
                cameraWait += Time.unscaledDeltaTime;
                yield return null;
                rescueVista = FindAnyObjectByType<SpaceAndCrafts.Cameras.GatewayCompleteVista>();
            }
            var cameraOk = rescueVista != null && rescueVista.RescueShotsCompleteForDiagnostics
                && rescueVista.SplatCloseupSafeForDiagnostics
                && rescueVista.KingCloseupSafeForDiagnostics
                && rescueVista.SplatCloseupFacesKingForDiagnostics
                && rescueVista.KingCloseupFacesSplatForDiagnostics
                && rescueVista.ShipRevealSafeForDiagnostics
                && rescueVista.HeroSplatVisualHeightForDiagnostics >= 0.09f
                && rescueVista.HeroKingVisualHeightForDiagnostics >= 0.09f
                && rescueVista.RewardShipVisualHeightForDiagnostics >= 0.06f;
            if (!cameraOk)
            {
                Finish(false, $"Rescue camera beats were incomplete or unreadable after {cameraWait:F1}s: complete={rescueVista?.RescueShotsCompleteForDiagnostics}, splat={rescueVista?.SplatCloseupSafeForDiagnostics}/{rescueVista?.HeroSplatVisualHeightForDiagnostics:F2}, king={rescueVista?.KingCloseupSafeForDiagnostics}/{rescueVista?.HeroKingVisualHeightForDiagnostics:F2}, mutualFacing={rescueVista?.SplatCloseupFacesKingForDiagnostics}/{rescueVista?.KingCloseupFacesSplatForDiagnostics}, ship={rescueVista?.ShipRevealSafeForDiagnostics}/{rescueVista?.RewardShipVisualHeightForDiagnostics:F2}.{hitReports}");
                yield break;
            }

            // Re-read the isolated file to distinguish a durable save from live cache state.
            PlayerProgressSave.Load();
            saveOk = PlayerProgressSave.HasSpaceshipUnlocked(SpaceshipId)
                && PlayerProgressSave.HasCompletedWorld(SceneName);
            if (!saveOk)
            {
                Finish(false, $"Ship/world reward was not present after reloading the progress file.{hitReports}");
                yield break;
            }

            SceneManager.LoadScene(SceneName, LoadSceneMode.Single);
            var sceneWait = 0f;
            while (sceneWait < 10f && SceneManager.GetActiveScene().name != SceneName)
            {
                sceneWait += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return null;
            PlayerProgressSave.Load();
            ending = FindAnyObjectByType<RainbowKingdomEndingDirector>();
            gateway = FindAnyObjectByType<GatewayRevealPresenter>();
            routeWait = 0f;
            while (routeWait < 12f && (gateway == null
                   || !gateway.AwakenedRouteVisualsActiveForDiagnostics))
            {
                routeWait += Time.unscaledDeltaTime;
                yield return null;
                gateway = FindAnyObjectByType<GatewayRevealPresenter>();
            }

            var approachRestored = HasCastleApproach();
            // Read the isolated JSON directly to bypass the static progress cache.
            PlayerProgressData diskProgress = null;
            try
            {
                if (System.IO.File.Exists(PlayerProgressSave.SavePath))
                    diskProgress = JsonUtility.FromJson<PlayerProgressData>(
                        System.IO.File.ReadAllText(PlayerProgressSave.SavePath));
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[ArrivalBossEndingAcceptance] Cannot read saved progress: " + e.Message);
            }
            bool diskReward = diskProgress != null
                && diskProgress.completedWorldIds != null && diskProgress.completedWorldIds.Contains(SceneName)
                && diskProgress.unlockedSpaceshipIds != null && diskProgress.unlockedSpaceshipIds.Contains(SpaceshipId);
            int distinctRoutes = gateway != null
                ? new System.Collections.Generic.HashSet<string>(gateway.AwakenedRouteWorldIdsForDiagnostics).Count : 0;
            var reloadOk = approachRestored && diskReward && distinctRoutes == 9
                && SceneManager.GetActiveScene().name == SceneName
                && PlayerProgressSave.HasSpaceshipUnlocked(SpaceshipId)
                && PlayerProgressSave.HasCompletedWorld(SceneName)
                && ending != null && ending.ScoutshipVisibleForDiagnostics
                && ending.KingStandingForDiagnostics
                && !ending.RestraintVisibleForDiagnostics
                && gateway != null && gateway.AwakenedRouteVisualsActiveForDiagnostics
                && gateway.AwakenedRouteWorldIdsForDiagnostics.Count == 9
                && gateway.AwakenedRouteRailCountForDiagnostics == 63;
            var report = $"Full Rattle-to-hub integration passed; exact scope is staged test setup plus production fight inputs/events and isolated persistence.{hitReports} hudDodge={_sawDodgeHud}, hudStrike={_sawStrikeHud}, hudWindow={_sawWindowDrain}, kingWave={sawKingWave}, roadWave={sawRoadWave}, ending={rescueOk}, kingStanding={ending?.KingStandingForDiagnostics}, mutualCloseupFacing={rescueVista.SplatCloseupFacesKingForDiagnostics}/{rescueVista.KingCloseupFacesSplatForDiagnostics}, rescue camera Splat/King/ship beats={cameraOk}, ship/world file={saveOk}, routes={routesOk}, reload restore={reloadOk}, castle approach restored={approachRestored}.";
            if (!reloadOk)
            {
                Finish(false, report + $" Direct JSON reward={diskReward}, distinct hub destinations={distinctRoutes}/9.");
                yield break;
            }

            // Use the actual board interaction to leave the hub. The completion
            // event is staged in the destination to exercise the return flow.
            var board = FindAnyObjectByType<RainbowHubRouteBoard>();
            if (board == null) { Finish(false, "Hub route board missing after reload."); yield break; }
            string destination = string.Empty;
            int deliberatelyGated = 0;
            for (int i = 0; i < 9; i++)
            {
                if (board.TryGetTravelSceneName(out destination, out var reason)) break;
                // Production keeps unfinished kingdoms visible on the star map
                // while withholding travel until their systems are accepted.
                var selected = board.SelectedDestination;
                if (selected == null || selected.systemsPlayable || string.IsNullOrWhiteSpace(reason))
                {
                    Finish(false, $"Invalid route gate at selection {i}: {reason}");
                    yield break;
                }
                deliberatelyGated++;
                board.NudgeSelection(1);
            }
            if (string.IsNullOrEmpty(destination))
            {
                Finish(deliberatelyGated == 9, report + $" Unfinished routes correctly gated={deliberatelyGated}/9. Destination travel remains untested.");
                yield break;
            }
            var hubMotor = FindAnyObjectByType<SplatMotor>();
            if (hubMotor == null || !board.CanInteract)
            { Finish(false, "Hub player or board interaction unavailable."); yield break; }
            board.Interact(hubMotor.gameObject);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (SceneManager.GetActiveScene().name != destination && Time.realtimeSinceStartup < deadline)
                yield return null;
            if (SceneManager.GetActiveScene().name != destination)
            { Finish(false, "Route board did not load " + destination); yield break; }
            yield return null;
            if (FindAnyObjectByType<LevelFlowController>() == null)
            { Finish(false, "Destination has no level flow controller."); yield break; }
            GameEvents.RaiseLevelCompleted();
            deadline = Time.realtimeSinceStartup + 40f;
            while (SceneManager.GetActiveScene().name != SceneName && Time.realtimeSinceStartup < deadline)
                yield return null;
            if (SceneManager.GetActiveScene().name != SceneName)
            { Finish(false, "Completion did not return to Rainbow."); yield break; }
            deadline = Time.realtimeSinceStartup + 5f;
            while (!LevelFlowController.LastHubReturnPlacedForDiagnostics && Time.realtimeSinceStartup < deadline)
                yield return null;
            var returnedMotor = FindAnyObjectByType<SplatMotor>();
            var returnedBoard = FindAnyObjectByType<RainbowHubRouteBoard>();
            var returnedGateway = FindAnyObjectByType<GatewayRevealPresenter>();
            bool nearBoard = returnedMotor != null && returnedBoard != null
                && HorizontalDistance(returnedMotor.transform.position, returnedBoard.transform.position) < 10f;
            bool supported = returnedMotor != null && Physics.Raycast(
                returnedMotor.transform.position + Vector3.up, Vector3.down, out var support, 4f,
                returnedMotor.GroundSupportMask, QueryTriggerInteraction.Ignore) && support.normal.y >= .65f;
            var returnedDisk = PlayerProgressSave.Load();
            bool returnSaved = returnedDisk != null && returnedDisk.completedWorldIds != null
                && returnedDisk.completedWorldIds.Contains(SceneName)
                && returnedDisk.completedWorldIds.Contains(destination)
                && returnedDisk.unlockedSpaceshipIds != null && returnedDisk.unlockedSpaceshipIds.Contains(SpaceshipId);
            bool returned = LevelFlowController.LastHubReturnPlacedForDiagnostics && nearBoard && supported
                && returnSaved && returnedGateway != null && returnedGateway.AwakenedRouteVisualsActiveForDiagnostics;
            Finish(returned, report + $" Board travel={destination}, return placed={LevelFlowController.LastHubReturnPlacedForDiagnostics}, near board={nearBoard}, support={supported}, saved={returnSaved}.");
        }

        private static bool HasCastleApproach()
        {
            var approach = FindAnyObjectByType<RainbowCastleApproach>();
            var mesh = approach != null ? approach.GetComponentInChildren<MeshFilter>() : null;
            var beacon = approach != null ? approach.GetComponentInChildren<SecretWonderBeacon>() : null;
            return mesh != null && mesh.sharedMesh != null && mesh.sharedMesh.vertexCount > 0
                && beacon != null && beacon.WonderId == "arrival_castle_banners";
        }

        private void LateUpdate()
        {
            SamplePatterns();
            if (_hud == null) _hud = FindAnyObjectByType<SpaceAndCrafts.UI.RattleEncounterHud>();
            if (_hud == null || !_hud.VisibleForDiagnostics) return;
            var action = _hud.ActionForDiagnostics;
            _sawDodgeHud |= action.StartsWith("DODGE");
            _sawStrikeHud |= action == "JUMP & STOMP · Glowing relay";
            var window = _hud.WindowForDiagnostics;
            _sawWindowDrain |= window > 0.05f && window < 0.85f;
        }

        // Queue real keyboard controls relative to the current camera. The land
        // route can leave the orbit facing either side of the arena.
        private static void QueueToward(Keyboard keyboard, Vector3 from, Vector3 target, bool jump)
        {
            var keys = new System.Collections.Generic.List<Key>(3);
            var camera = Camera.main;
            var forward = camera != null ? camera.transform.forward : Vector3.forward;
            forward.y = 0f;
            forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward);
            var direction = Vector3.ProjectOnPlane(target - from, Vector3.up).normalized;
            var f = Vector3.Dot(direction, forward);
            var r = Vector3.Dot(direction, right);
            if (f > 0.35f) keys.Add(Key.W);
            else if (f < -0.35f) keys.Add(Key.S);
            if (r > 0.35f) keys.Add(Key.D);
            else if (r < -0.35f) keys.Add(Key.A);
            if (jump) keys.Add(Key.Space);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys.ToArray()));
        }

        private static IEnumerator Settle(SplatMotor motor, int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                yield return new WaitForFixedUpdate();
                yield return null;
            }
        }

        private static bool TryStageSupported(SplatMotor motor, CharacterController controller,
            Vector3 requestedPosition, out string supportName)
        {
            supportName = string.Empty;
            var rootToFeet = motor.transform.position.y - controller.bounds.min.y;
            var ray = new Vector3(requestedPosition.x, requestedPosition.y + 12f, requestedPosition.z);
            if (!Physics.Raycast(ray, Vector3.down, out var hit, 30f,
                    motor.GroundSupportMask, QueryTriggerInteraction.Ignore)
                || Vector3.Dot(hit.normal, Vector3.up) < 0.65f)
            {
                return false;
            }

            var wasEnabled = controller.enabled;
            controller.enabled = false;
            motor.transform.position = new Vector3(requestedPosition.x,
                hit.point.y + rootToFeet, requestedPosition.z);
            controller.enabled = wasEnabled;
            motor.HardResetState();
            supportName = hit.collider.name;
            return wasEnabled;
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private void Finish(bool pass, string report)
        {
            if (_finished) return;
            _finished = true;
            if (_keyboard != null)
            {
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
                InputSystem.RemoveDevice(_keyboard);
                _keyboard = null;
            }
            Debug.Log($"[ArrivalBossEndingAcceptance] {(pass ? "PASS" : "FAIL")}: {report}");
            ArrivalPlayModeSmokeBridge.NotifyFinished(pass, report);
            Destroy(gameObject);
        }
    }
}
#endif
