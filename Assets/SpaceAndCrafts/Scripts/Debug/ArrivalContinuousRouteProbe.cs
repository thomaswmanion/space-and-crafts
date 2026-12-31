#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.DebugTools;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Continuous isolated route using production keyboard actions. No player position writes.</summary>
    public sealed class ArrivalContinuousRouteProbe : MonoBehaviour
    {
        private Keyboard _keyboard;
        private SplatMotor _motor;
        private SplatInteractor _interactor;
        private Camera _camera;
        private float _started;
        private Vector3 _previous;
        private float _previousSampleTime;
        private bool _jumpedByWarp;
        private string _stage = "setup";

        private void OnEnable() => GameEvents.PlayerRespawned += OnPlayerRespawned;
        private void OnDisable() => GameEvents.PlayerRespawned -= OnPlayerRespawned;
        private void OnPlayerRespawned() => _jumpedByWarp = true;

        private IEnumerator Start()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { Finish(false, "Isolated save required."); yield break; }
            _motor = FindAnyObjectByType<SplatMotor>();
            _interactor = _motor != null ? _motor.GetComponent<SplatInteractor>() : null;
            _camera = Camera.main;
            var inventory = FindAnyObjectByType<InventoryComponent>();
            var session = FindAnyObjectByType<LevelSession>();
            var site = FindAnyObjectByType<BuildSite>();
            if (_motor == null || _interactor == null || _camera == null || inventory == null || session == null || site == null)
            { Finish(false, "Missing route components."); yield break; }
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _started = Time.unscaledTime;
            _previous = _motor.transform.position;
            _previousSampleTime = Time.unscaledTime;
            foreach (var id in new[] { "component_spring", "component_metal_dish", "component_power_crystal" })
            {
                CollectiblePickup pickup = null;
                foreach (var candidate in FindObjectsByType<CollectiblePickup>())
                    if (candidate.Definition != null && candidate.Definition.Id == id) { pickup = candidate; break; }
                if (pickup == null) { Finish(false, "Missing " + id); yield break; }
                yield return Walk(pickup.transform, () => inventory.Has(id), null, "collect " + id);
                if (!Passed()) { Finish(false, _stage); yield break; }
            }
            yield return Walk(site.transform, () => _interactor.CurrentFocus == site, site, "workshop focus");
            if (!Passed()) { Finish(false, _stage); yield break; }
            Queue(false, false, false, false, true);
            yield return null;
            Queue(false, false, false, false, false);
            var until = Time.unscaledTime + 8f;
            while (!session.HasInvention("boing_o_matic") && Time.unscaledTime < until) yield return null;
            if (!session.HasInvention("boing_o_matic")) { Finish(false, "Boing craft failed."); yield break; }
            Debug.Log("[ArrivalContinuousRoute] Boing crafted at " + Elapsed + "s");
            var survey = FindAnyObjectByType<CreekSurveyStation>();
            if (survey == null) { Finish(false, "Creek survey station missing."); yield break; }
            var lookoutApproach = new GameObject("~ContinuousSurveyApproach");
            lookoutApproach.transform.position = new Vector3(10f, 0f, 20.5f);
            yield return Walk(lookoutApproach.transform, () => Vector3.ProjectOnPlane(
                lookoutApproach.transform.position - _motor.transform.position, Vector3.up).magnitude < 0.8f,
                null, "lookout approach");
            if (!Passed()) { Destroy(lookoutApproach); Finish(false, _stage); yield break; }
            lookoutApproach.transform.position = new Vector3(10f, 0f, 22.5f);
            yield return Walk(lookoutApproach.transform, () => Vector3.ProjectOnPlane(
                lookoutApproach.transform.position - _motor.transform.position, Vector3.up).magnitude < 0.8f,
                null, "lookout ramp");
            Destroy(lookoutApproach);
            if (!Passed()) { Finish(false, _stage); yield break; }
            yield return Walk(survey.transform, () => _interactor.CurrentFocus == survey, survey, "survey focus");
            if (!Passed()) { Finish(false, _stage); yield break; }
            Queue(false, false, false, false, true);
            yield return null;
            Queue(false, false, false, false, false);
            until = Time.unscaledTime + 5f;
            while (!SecretWonderRegistry.Ensure().HasClaimed(CreekSurveyStation.RewardId)
                   && Time.unscaledTime < until) yield return null;
            if (!SecretWonderRegistry.Ensure().HasClaimed(CreekSurveyStation.RewardId))
            { Finish(false, "Creek survey interaction failed."); yield break; }
            // Earn the pinwheel and repair its signal using the same keyboard
            // interactions as the workshop. This powers the Castle gate.
            FieldCraftStation pinwheel = null;
            foreach (var candidate in FindObjectsByType<FieldCraftStation>())
                if (candidate.InventionIdForDiagnostics == "craft_pinwheel_boost") { pinwheel = candidate; break; }
            var partsField = typeof(FieldCraftStation).GetField("requiredCollectibleIds",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var parts = pinwheel != null ? partsField?.GetValue(pinwheel) as System.Collections.Generic.List<string> : null;
            if (pinwheel == null || parts == null)
            { Finish(false, "Pinwheel station or parts missing."); yield break; }
            foreach (var id in parts)
            {
                if (inventory.Has(id)) continue;
                CollectiblePickup pickup = null;
                var distance = float.PositiveInfinity;
                foreach (var candidate in FindObjectsByType<CollectiblePickup>())
                {
                    if (candidate.Definition == null || candidate.Definition.Id != id) continue;
                    var d2 = Vector3.Distance(candidate.transform.position, _motor.transform.position);
                    if (d2 < distance) { distance = d2; pickup = candidate; }
                }
                if (pickup == null) { Finish(false, "Missing pinwheel material " + id); yield break; }
                yield return Walk(pickup.transform, () => inventory.Has(id), null, "collect " + id);
                if (!Passed()) { Finish(false, _stage); yield break; }
            }
            yield return Walk(pinwheel.transform, () => _interactor.CurrentFocus == pinwheel, pinwheel, "pinwheel focus");
            if (!Passed()) { Finish(false, _stage); yield break; }
            Queue(false, false, false, false, true);
            yield return null;
            Queue(false, false, false, false, false);
            until = Time.unscaledTime + 12f;
            while (!session.HasInvention("craft_pinwheel_boost") && Time.unscaledTime < until) yield return null;
            if (!session.HasInvention("craft_pinwheel_boost"))
            { Finish(false, "Pinwheel craft failed."); yield break; }
            RainbowSignalPost signal = null;
            foreach (var candidate in FindObjectsByType<RainbowSignalPost>())
                if (candidate.PostId == CastlePowerGate.PinwheelSignal) { signal = candidate; break; }
            if (signal == null) { Finish(false, "Pinwheel signal missing."); yield break; }
            yield return Walk(signal.transform, () => _interactor.CurrentFocus == signal, signal, "signal focus");
            if (!Passed()) { Finish(false, _stage); yield break; }
            Queue(false, false, false, false, true);
            yield return null;
            Queue(false, false, false, false, false);
            until = Time.unscaledTime + 5f;
            var registry = SecretWonderRegistry.Ensure();
            while (!registry.HasClaimed(CastlePowerGate.PinwheelSignal) && Time.unscaledTime < until) yield return null;
            if (!registry.HasClaimed(CastlePowerGate.PinwheelSignal) || !CastlePowerGate.HasPower(registry))
            { Finish(false, "Castle signal did not power gate."); yield break; }
            Debug.Log("[ArrivalContinuousRoute] Pinwheel crafted and Castle signal powered.");
            // Follow the authored west footbridge. The east span requires the
            // separate field bridge craft, which this main-route run has not built.
            var marker = new GameObject("~ContinuousRouteWaypoint");
            foreach (var point in new[] { new Vector3(10f, 0, 20.5f), new Vector3(4f, 0, 20.5f),
                         new Vector3(-3.2f, 0, 22f), new Vector3(-6f, 0, 26f),
                         new Vector3(-7f, 0, 30f), new Vector3(-7f, 0, 36f),
                         new Vector3(-6f, 0, 38f), new Vector3(-3f, 0, 40f),
                         new Vector3(-6.5f, 0, 42.5f), new Vector3(-6.5f, 0, 46f),
                         new Vector3(-3.5f, 0, 46.8f), new Vector3(-1f, 0, 46.8f),
                         new Vector3(0f, 0, 48.5f) })
            {
                marker.transform.position = point;
                yield return Walk(marker.transform, () => Vector3.ProjectOnPlane(
                    marker.transform.position - _motor.transform.position, Vector3.up).magnitude < 0.8f
                    && _motor.IsGrounded, null, "waypoint " + point);
                if (!Passed()) { Destroy(marker); Finish(false, _stage); yield break; }
                if (point.z == 38f)
                {
                    var quests = FindAnyObjectByType<WorldQuestDirector>();
                    if (quests == null || !quests.HasReachedCheckpoint("Checkpoint_GulchFar"))
                    { Destroy(marker); Finish(false, "Gulch checkpoint not earned."); yield break; }
                }
            }
            Destroy(marker);
            if (!CastlePowerGate.PassageComplete()) { Finish(false, "Castle gate passage not earned."); yield break; }
            var boss = FindAnyObjectByType<ScrapStormSentinel>();
            var relay = FindAnyObjectByType<BossWeakPoint>(FindObjectsInactive.Include);
            if (boss == null || relay == null) { Finish(false, "Missing Rattle or relay."); yield break; }
            var fightDeadline = Time.unscaledTime + 100f;
            var attempts = 0;
            var approach = new GameObject("~ContinuousRattleApproach");
            while (!boss.IsDefeatedForDiagnostics && Time.unscaledTime < fightDeadline && attempts < 12)
            {
                if (_jumpedByWarp) { Finish(false, "Warp during Rattle."); yield break; }
                // A stomp bounces Splat away. Walk back to the front of the relay
                // before each attempt, just as the player would after landing.
                approach.transform.position = relay.transform.position - Vector3.forward * 2f;
                // Keep approaching through recovery. A slam can push Splat out of
                // range after an initial approach and before the relay opens.
                while ((!_motor.IsGrounded || !relay.IsExposed ||
                        HorizontalDistance(_motor.transform.position, relay.transform.position) > 2.5f)
                       && !boss.IsDefeatedForDiagnostics
                       && Time.unscaledTime < fightDeadline && !_jumpedByWarp)
                {
                    if (HorizontalDistance(_motor.transform.position, approach.transform.position) > .6f)
                        QueueToward(approach.transform.position, false);
                    else Queue(false, false, false, false, false);
                    yield return null;
                    TrackPosition();
                }
                if (_jumpedByWarp || Time.unscaledTime >= fightDeadline || boss.IsDefeatedForDiagnostics) break;
                attempts++;
                var startHits = boss.CurrentHitsForVisuals;
                Debug.Log($"[ArrivalContinuousRoute] Rattle launch pos={_motor.transform.position:F2}, relay={relay.transform.position:F2}, range={HorizontalDistance(_motor.transform.position, relay.transform.position):F2}, camera={_camera.transform.forward:F2}");
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Space));
                yield return null;
                var frames = 0;
                while (frames++ < 18 && !_motor.IsGrounded && relay.IsExposed &&
                       HorizontalDistance(_motor.transform.position, relay.transform.position) > 1.2f)
                {
                    QueueToward(relay.transform.position, true);
                    yield return null;
                    TrackPosition();
                }
                QueueToward(relay.transform.position, false);
                yield return null;
                QueueToward(relay.transform.position, true, true);
                yield return null;
                var hitDeadline = Time.unscaledTime + 1.8f;
                while (Time.unscaledTime < hitDeadline && !_motor.IsGrounded && boss.CurrentHitsForVisuals == startHits)
                {
                    QueueToward(relay.transform.position, false);
                    yield return null;
                    TrackPosition();
                }
                Queue(false, false, false, false, false);
                Debug.Log($"[ArrivalContinuousRoute] Rattle attempt {attempts}: {startHits}->{boss.CurrentHitsForVisuals}");
                // Wait for the next attack cycle so a missed jump is not retried immediately.
                while (relay.IsExposed && !boss.IsDefeatedForDiagnostics && Time.unscaledTime < fightDeadline)
                { yield return null; TrackPosition(); }
            }
            Destroy(approach);
            Queue(false, false, false, false, false);
            if (!boss.IsDefeatedForDiagnostics || _jumpedByWarp)
            { Finish(false, $"Rattle incomplete hits={boss.CurrentHitsForVisuals}, attempts={attempts}."); yield break; }
            var ending = FindAnyObjectByType<RainbowKingdomEndingDirector>();
            var rescueDeadline = Time.unscaledTime + 25f;
            while (ending != null && !ending.RescueCompletedForDiagnostics && Time.unscaledTime < rescueDeadline)
            { yield return null; TrackPosition(); }
            if (ending == null || !ending.RescueCompletedForDiagnostics ||
                !PlayerProgressSave.HasSpaceshipUnlocked(RainbowKingdomEndingDirector.ScoutshipId) ||
                !PlayerProgressSave.HasCompletedWorld("RainbowWorld_Arrival") || _jumpedByWarp)
            { Finish(false, "Rescue or saved hub unlock incomplete."); yield break; }
            // Reload only after the continuous route has ended. Verify the
            // persisted activity and hub state independently of the live cache.
            yield return null;
            PlayerProgressSave.Load();
            var clock = PlayerProgressSave.Current.playtime.Find(r => r != null && r.sceneId == "RainbowWorld_Arrival");
            var timed = clock != null && clock.firstClearComplete && clock.firstClearRecorded
                && clock.firstClearSeconds > 0f;
            PlayerProgressSave.BeginContinueSession();
            var load = SceneManager.LoadSceneAsync("RainbowWorld_Arrival");
            if (load == null) { Finish(false, "Could not reload Rainbow for persistence check."); yield break; }
            yield return load;
            var restoreDeadline = Time.unscaledTime + 10f;
            CreekSurveyStation restoredSurvey = null;
            GatewayRevealPresenter restoredGateway = null;
            while (Time.unscaledTime < restoreDeadline)
            {
                restoredSurvey = FindAnyObjectByType<CreekSurveyStation>();
                restoredGateway = FindAnyObjectByType<GatewayRevealPresenter>();
                if (restoredSurvey != null && !restoredSurvey.CanInteract &&
                    SecretWonderRegistry.Ensure().HasClaimed(CreekSurveyStation.RewardId) &&
                    restoredGateway != null && restoredGateway.AwakenedRouteWorldIdsForDiagnostics.Count == 9) break;
                yield return null;
            }
            var restored = restoredSurvey != null && !restoredSurvey.CanInteract
                && SecretWonderRegistry.Ensure().HasClaimed(CreekSurveyStation.RewardId)
                && restoredGateway != null && restoredGateway.AwakenedRouteWorldIdsForDiagnostics.Count == 9
                && PlayerProgressSave.HasSpaceshipUnlocked(RainbowKingdomEndingDirector.ScoutshipId);
            if (!restored || !timed)
            { Finish(false, $"Reload incomplete: survey/hub={restored}, first-clear clock={timed}."); yield break; }
            Finish(true, $"Boing, survey, pinwheel, signal, Gulch, Rattle and rescue completed continuously; save reload passed, automated active time={clock.firstClearSeconds:F1}s.");
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b) =>
            Vector3.ProjectOnPlane(a - b, Vector3.up).magnitude;

        private void TrackPosition()
        {
            var pos = _motor.transform.position;
            // Crafted launches can travel more than 2m in a slow Editor frame.
            // Respawns are also tracked directly through the production event.
            var distance = Vector3.Distance(pos, _previous);
            // Interaction waits can span multiple frames between samples.
            var sampleSeconds = Mathf.Max(Time.unscaledTime - _previousSampleTime, Time.deltaTime);
            if (distance > Mathf.Max(2f, 35f * sampleSeconds + 0.5f))
            {
                _jumpedByWarp = true;
                Debug.LogWarning($"[ArrivalContinuousRoute] Discontinuity: {distance:F2}m in {sampleSeconds:F3}s.");
            }
            _previous = pos;
            _previousSampleTime = Time.unscaledTime;
        }

        private void QueueToward(Vector3 target, bool jump, bool pound = false)
        {
            var forward = Vector3.ProjectOnPlane(_camera.transform.forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            var direction = Vector3.ProjectOnPlane(target - _motor.transform.position, Vector3.up).normalized;
            var z = Vector3.Dot(direction, forward);
            var x = Vector3.Dot(direction, right);
            var keys = new System.Collections.Generic.List<Key>(4);
            if (pound) keys.Add(Key.S);
            else if (z > .35f) keys.Add(Key.W);
            else if (z < -.35f) keys.Add(Key.S);
            if (!pound && x > .35f) keys.Add(Key.D);
            else if (!pound && x < -.35f) keys.Add(Key.A);
            if (jump) keys.Add(Key.Space);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys.ToArray()));
        }

        private float Elapsed => Time.unscaledTime - _started;
        private bool _arrived;
        private bool Passed() => _arrived && !_jumpedByWarp;
        private IEnumerator Walk(Transform target, Func<bool> done, Interactable focus, string stage)
        {
            _stage = stage;
            _arrived = false;
            float deadline = Time.unscaledTime + 30f;
            while (Time.unscaledTime < deadline && target != null)
            {
                if (done()) { _arrived = true; break; }
                Vector3 delta = Vector3.ProjectOnPlane(target.position - _motor.transform.position, Vector3.up);
                Vector3 forward = Vector3.ProjectOnPlane(_camera.transform.forward, Vector3.up).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                Vector3 direction = delta.sqrMagnitude > 0.01f ? delta.normalized : Vector3.zero;
                float x = Vector3.Dot(direction, right), z = Vector3.Dot(direction, forward);
                Queue(z > .38f, z < -.38f, x < -.38f, x > .38f, false);
                yield return null;
                TrackPosition();
                if (_jumpedByWarp) break;
            }
            Queue(false, false, false, false, false);
            Debug.Log($"[ArrivalContinuousRoute] {stage}: reached={_arrived}, elapsed={Elapsed:F1}s, position={_motor.transform.position:F2}, focus={focus != null && _interactor.CurrentFocus == focus}");
        }

        private void Queue(bool w, bool s, bool a, bool d, bool e)
        {
            if (_keyboard == null) return;
            // Compact bitfield construction avoids allocating a keyboard state array per frame.
            var keys = new System.Collections.Generic.List<Key>(5);
            if (w) keys.Add(Key.W);
            if (s) keys.Add(Key.S);
            if (a) keys.Add(Key.A);
            if (d) keys.Add(Key.D);
            if (e) keys.Add(Key.E);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys.ToArray()));
        }

        private void Finish(bool pass, string message)
        {
            Debug.Log($"[ArrivalContinuousRoute] {(pass ? "PASS" : "FAIL")}: {message}; elapsed={Elapsed:F1}s, warp={_jumpedByWarp}");
            ArrivalPlayModeSmokeBridge.NotifyFinished(pass, message);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_keyboard == null) return;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.RemoveDevice(_keyboard);
            _keyboard = null;
        }
    }
}
#endif
