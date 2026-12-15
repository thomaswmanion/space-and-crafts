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
        private const float ExposureWaitLimit = 24f;
        private const float HitWaitLimit = 1.75f;
        private const float LandingWaitLimit = 4f;
        private const float EndingWaitLimit = 20f;
        private const int ApproachFrameLimit = 40;

        private Keyboard _keyboard;
        private bool _finished;

        private IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Finish(false, "Refused: isolated fresh-save harness is not active.");
                yield break;
            }

            var boss = FindAnyObjectByType<ScrapStormSentinel>();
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

            var hitReports = new System.Text.StringBuilder();
            for (var targetHit = 1; targetHit <= boss.HitsToDefeatForVisuals; targetHit++)
            {
                var exposureWait = 0f;
                while (exposureWait < ExposureWaitLimit && !weakPoint.IsExposed
                       && !boss.IsDefeatedForDiagnostics)
                {
                    exposureWait += Time.unscaledDeltaTime;
                    yield return null;
                }
                if (!weakPoint.IsExposed)
                {
                    Finish(false, $"Hit {targetHit}: relay failed to expose within {exposureWait:F2}s; phase={boss.CurrentPhaseForVisuals}, hits={boss.CurrentHitsForVisuals}.");
                    yield break;
                }

                var nearPoint = boss.transform.position + boss.transform.forward * 2.8f;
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
                var jumpDetected = false;
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Space));
                yield return null;
                jumpDetected = !motor.IsGrounded && motor.VerticalVelocity > 0f;

                var approachFrames = 0;
                while (approachFrames < ApproachFrameLimit && !motor.IsGrounded
                       && HorizontalDistance(motor.transform.position, weakPoint.transform.position) > 1.2f
                       && boss.CurrentHitsForVisuals == startHits)
                {
                    InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.S, Key.Space));
                    approachFrames++;
                    yield return null;
                }

                var peakRise = motor.transform.position.y - startY;
                var releaseGap = HorizontalDistance(motor.transform.position, weakPoint.transform.position);
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.S));
                yield return null;
                var released = !input.JumpHeld;
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.S, Key.Space));
                yield return null;
                var jumpEdge = input.JumpPressedThisFrame;
                var poundStarted = motor.IsGroundPounding;

                var hitWait = 0f;
                while (hitWait < HitWaitLimit && boss.CurrentHitsForVisuals == startHits
                       && !motor.IsGrounded && !boss.IsDefeatedForDiagnostics)
                {
                    InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.S));
                    hitWait += Time.unscaledDeltaTime;
                    yield return null;
                }

                var hitSucceeded = boss.CurrentHitsForVisuals == targetHit;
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
            while (endingWait < EndingWaitLimit
                   && (ending == null || !ending.RescueCompletedForDiagnostics))
            {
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
                && rescueVista.ShipRevealSafeForDiagnostics
                && rescueVista.HeroSplatVisualHeightForDiagnostics >= 0.09f
                && rescueVista.HeroKingVisualHeightForDiagnostics >= 0.09f
                && rescueVista.RewardShipVisualHeightForDiagnostics >= 0.06f;
            if (!cameraOk)
            {
                Finish(false, $"Rescue camera beats were incomplete or unreadable after {cameraWait:F1}s: complete={rescueVista?.RescueShotsCompleteForDiagnostics}, splat={rescueVista?.SplatCloseupSafeForDiagnostics}/{rescueVista?.HeroSplatVisualHeightForDiagnostics:F2}, king={rescueVista?.KingCloseupSafeForDiagnostics}/{rescueVista?.HeroKingVisualHeightForDiagnostics:F2}, ship={rescueVista?.ShipRevealSafeForDiagnostics}/{rescueVista?.RewardShipVisualHeightForDiagnostics:F2}.{hitReports}");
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

            var reloadOk = SceneManager.GetActiveScene().name == SceneName
                && PlayerProgressSave.HasSpaceshipUnlocked(SpaceshipId)
                && PlayerProgressSave.HasCompletedWorld(SceneName)
                && ending != null && ending.ScoutshipVisibleForDiagnostics
                && ending.KingStandingForDiagnostics
                && !ending.RestraintVisibleForDiagnostics
                && gateway != null && gateway.AwakenedRouteVisualsActiveForDiagnostics
                && gateway.AwakenedRouteWorldIdsForDiagnostics.Count == 9
                && gateway.AwakenedRouteRailCountForDiagnostics == 63;
            var report = $"Full Rattle-to-hub integration passed; exact scope is staged test setup plus production fight inputs/events and isolated persistence.{hitReports} ending={rescueOk}, kingStanding={ending?.KingStandingForDiagnostics}, kingFacesSplat={ending?.KingFacesSplatForDiagnostics}, rescue camera Splat/King/ship beats={cameraOk}, ship/world file={saveOk}, routes={routesOk}, reload restore={reloadOk}.";
            Finish(reloadOk, report);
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
