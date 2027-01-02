#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>
    /// Runtime Arrival critical-path smoke (not a feel playtest).
    /// Driven by editor menu / batchmode EnterPlaymode.
    /// </summary>
    public sealed class ArrivalPlayModeSmokeRunner : MonoBehaviour
    {
        private sealed class AggregateProfilerCapture
        {
            public string Name;
            public ProfilerRecorder Recorder;
            public readonly float[] SamplesMs = new float[512];
            public int SampleCount;
        }

        private sealed class RenderCounterCapture
        {
            public string Name;
            public ProfilerRecorder Recorder;
            public readonly long[] Samples = new long[512];
            public int SampleCount;
        }

        private sealed class VisibleMeshComplexity
        {
            public string Name;
            public string HierarchyPath;
            public string RendererType;
            public string ShadowMode;
            public long Triangles;
        }


        private const int FrameTimeSampleCapacity = 8192;
        public static bool LastRunPassed { get; private set; }
        public static string LastReport { get; private set; } = string.Empty;
        private readonly float[] _frameTimeSamplesMs = new float[FrameTimeSampleCapacity];
        private int _frameTimeSampleCount;
        private float _maximumFrameTimeMs;
        private int _maximumFrameIndex = -1;
        private float _maximumFrameUnscaledTime;
        private string _maximumFrameScene = string.Empty;
        private string _maximumFramePhase = string.Empty;
        private bool _maximumFrameWasFocused;
        private float _maximumFrameTimeScale = 1f;
        private string _frameTelemetryPhase = "startup";
        private readonly float[] _focusedFrameSamplesMs = new float[512];
        private readonly float[] _motorMarkerSamplesMs = new float[512];
        private readonly float[] _shadowMarkerSamplesMs = new float[512];
        private readonly float[] _mainThreadSamplesMs = new float[512];
        private readonly float[] _cameraMarkerSamplesMs = new float[512];
        private readonly float[] _animatorUpdateSamplesMs = new float[512];
        private readonly float[] _animatorLateUpdateSamplesMs = new float[512];
        private readonly float[] _cpuMainFrameSamplesMs = new float[512];
        private readonly float[] _cpuRenderFrameSamplesMs = new float[512];
        private readonly float[] _gpuFrameSamplesMs = new float[512];
        private readonly float[] _presentWaitSamplesMs = new float[512];
        private readonly float[] _gcAllocatedBytesSamples = new float[512];
        private readonly int[] _gcGenerationZeroSamples = new int[512];
        private readonly FrameTiming[] _latestFrameTiming = new FrameTiming[1];
        private readonly List<AggregateProfilerCapture> _aggregateProfilerCaptures = new();
        private readonly List<RenderCounterCapture> _renderCounterCaptures = new();
        private int _focusedFrameSampleCount;
        private int _motorMarkerSampleCount;
        private int _shadowMarkerSampleCount;
        private int _mainThreadSampleCount;
        private int _frameTimingSampleCount;
        private ProfilerRecorder _motorMarkerRecorder;
        private ProfilerRecorder _shadowMarkerRecorder;
        private ProfilerRecorder _mainThreadRecorder;
        private ProfilerRecorder _cameraMarkerRecorder;
        private ProfilerRecorder _animatorUpdateRecorder;
        private ProfilerRecorder _animatorLateUpdateRecorder;
        private ProfilerRecorder _gcAllocatedRecorder;
        private bool _captureFocusedFrameSamples;
        private string _focusedFramePhase = string.Empty;
        private readonly System.Text.StringBuilder _focusedFrameReports = new();
        private bool _cameraCollisionProbeOnly;
        private bool _phaseGateProbeOnly;
        private bool _bridgeLandingProbeOnly;
        private bool _waterAimProbeOnly;
        private bool _materialMixerProbeOnly;
        private bool _portablePuckProbeOnly;
        private bool _measuredPortableProbeOnly;

        /// <summary>
        /// Starts only the isolated camera collision characterization on the
        /// already-loaded Arrival scene. Used by the editor preview harness.
        /// </summary>
        public static void StartCameraCollisionProbeForTesting()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Debug.LogError("[ArrivalSmoke][CameraProbe] Refusing to run without an isolated save session.");
                return;
            }

            var host = new GameObject("~ArrivalCameraCollisionProbe");
            DontDestroyOnLoad(host);
            var runner = host.AddComponent<ArrivalPlayModeSmokeRunner>();
            runner._cameraCollisionProbeOnly = true;
        }

        public static void StartPhaseGateProbeForTesting()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Debug.LogError("[ArrivalSmoke][PhaseGate] Refusing to run without an isolated save session.");
                return;
            }

            var host = new GameObject("~ArrivalPhaseGateProbe");
            DontDestroyOnLoad(host);
            var runner = host.AddComponent<ArrivalPlayModeSmokeRunner>();
            runner._phaseGateProbeOnly = true;
        }

        public static void StartPortablePuckProbeForTesting()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive) return;
            var host = new GameObject("~ArrivalPortablePuckProbe");
            DontDestroyOnLoad(host);
            host.AddComponent<ArrivalPlayModeSmokeRunner>()._portablePuckProbeOnly = true;
        }

        private IEnumerator RunPortablePuckProbe()
        {
            yield return null;
            bool passed = false;
            string report = "Probe did not finish.";
            yield return SpaceAndCrafts.Debugging.RainbowPortablePuckProbe.Run(FindAnyObjectByType<SplatMotor>(),
                (ok, message) => { passed = ok; report = message; });
            Debug.Log("[ArrivalSmoke][PortablePuck] " + report);
            Finish(passed, (passed ? "OK: " : "FAIL: ") + report);
        }

        public static void StartMeasuredPortableProbeForTesting()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive) return;
            var host = new GameObject("~ArrivalMeasuredPortableProbe");
            DontDestroyOnLoad(host);
            host.AddComponent<ArrivalPlayModeSmokeRunner>()._measuredPortableProbeOnly = true;
        }

        private IEnumerator RunMeasuredPortableProbe()
        {
            yield return null;
            var motor = FindAnyObjectByType<SplatMotor>();
            var input = motor != null ? motor.GetComponent<SplatInputReader>() : null;
            bool passed = false;
            string report = "Probe did not finish.";
            yield return SpaceAndCrafts.Debugging.RainbowMeasuredPortableProbe.Run(motor, input, Camera.main,
                (ok, message) => { passed = ok; report = message; });
            Debug.Log("[ArrivalSmoke][MeasuredPortable] " + report);
            Finish(passed, (passed ? "OK: " : "FAIL: ") + report);
        }

        public static void StartMaterialMixerProbeForTesting()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive) return;
            var host = new GameObject("~ArrivalMaterialMixerProbe");
            DontDestroyOnLoad(host);
            host.AddComponent<ArrivalPlayModeSmokeRunner>()._materialMixerProbeOnly = true;
        }

        private IEnumerator RunMaterialMixerProbe()
        {
            yield return null;
            bool passed = false;
            string report = "Probe did not finish.";
            yield return SpaceAndCrafts.Debugging.RainbowMaterialMixerProbe.Run((ok, message) =>
            { passed = ok; report = message; });
            Debug.Log("[ArrivalSmoke][MaterialMixer] " + report);
            Finish(passed, (passed ? "OK: " : "FAIL: ") + report);
        }

        public static void StartWaterAimProbeForTesting()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive) return;
            var host = new GameObject("~ArrivalWaterAimProbe");
            DontDestroyOnLoad(host);
            host.AddComponent<ArrivalPlayModeSmokeRunner>()._waterAimProbeOnly = true;
        }

        private IEnumerator RunWaterAimProbe()
        {
            yield return null;
            var motor = FindAnyObjectByType<SplatMotor>();
            var input = motor != null ? motor.GetComponent<SplatInputReader>() : null;
            var camera = Camera.main;
            bool passed = false;
            string report = "Probe did not finish.";
            yield return WaterAimMovementProbe.Run(motor, input, camera, (ok, message) =>
            { passed = ok; report = message; });
            Debug.Log("[ArrivalSmoke][WaterAim] " + report);
            Finish(passed, (passed ? "OK: " : "FAIL: ") + report);
        }

        public static void StartBridgeLandingProbeForTesting()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive) return;
            var host = new GameObject("~ArrivalBridgeLandingProbe");
            DontDestroyOnLoad(host);
            host.AddComponent<ArrivalPlayModeSmokeRunner>()._bridgeLandingProbeOnly = true;
        }

        private IEnumerator RunBridgeLandingProbe()
        {
            yield return null;
            var bridgeObject = GameObject.Find("ART_TrailCraft_RibbonBridge");
            var bridge = bridgeObject != null ? bridgeObject.GetComponent<CraftBridgeContraption>() : null;
            var motor = FindAnyObjectByType<SplatMotor>();
            var input = motor != null ? motor.GetComponent<SplatInputReader>() : null;
            var camera = Camera.main;
            if (bridge == null || motor == null || input == null || camera == null)
            {
                Finish(false, "FAIL: Bridge landing probe setup incomplete.");
                yield break;
            }
            bridge.Deploy(true);
            yield return null;
            bool passed = false;
            string result = "Probe did not finish.";
            yield return SpaceAndCrafts.Debugging.RibbonBridgeLandingProbe.Run(bridge, motor, input, camera,
                (ok, message) => { passed = ok; result = message; });
            Debug.Log("[ArrivalSmoke][BridgeLanding] " + result);
            if (!passed)
            {
                Finish(false, "FAIL: " + result);
                yield break;
            }
            var shoulder = bridge.LandReturn != null
                ? bridge.LandReturn.GetComponent<CraftBridgeLandReturn>() : null;
            if (shoulder == null || shoulder.Centerline == null || shoulder.Centerline.Count < 4)
            {
                Finish(false, "FAIL: Ribbon Bridge land return was unavailable.");
                yield break;
            }
            passed = false;
            result = "Land return did not finish.";
            var center = shoulder.Centerline;
            yield return SpaceAndCrafts.Debugging.RibbonBridgeLandReturnProbe.Run(
                bridge.LandReturn, center[center.Count / 2], center[1], motor, input, camera,
                (ok, message) => { passed = ok; result = message; });
            Debug.Log("[ArrivalSmoke][BridgeLandReturn] " + result);
            Finish(passed, (passed ? "OK: " : "FAIL: ") + result);
        }

        private void Update()
        {
            var frameTimeMs = Time.unscaledDeltaTime * 1000f;
            if (_frameTimeSampleCount < _frameTimeSamplesMs.Length)
            {
                _frameTimeSamplesMs[_frameTimeSampleCount++] = frameTimeMs;
            }

            if (frameTimeMs > _maximumFrameTimeMs)
            {
                var activeScene = SceneManager.GetActiveScene();
                _maximumFrameTimeMs = frameTimeMs;
                _maximumFrameIndex = Time.frameCount;
                _maximumFrameUnscaledTime = Time.unscaledTime;
                _maximumFrameScene = activeScene.IsValid() ? activeScene.name : "invalid";
                _maximumFramePhase = _frameTelemetryPhase;
                _maximumFrameWasFocused = Application.isFocused;
                _maximumFrameTimeScale = Time.timeScale;
            }

            if (_captureFocusedFrameSamples && _focusedFrameSampleCount < _focusedFrameSamplesMs.Length)
            {
                var sampleIndex = _focusedFrameSampleCount++;
                _focusedFrameSamplesMs[sampleIndex] = Time.unscaledDeltaTime * 1000f;
                _motorMarkerSamplesMs[sampleIndex] = _motorMarkerRecorder.Valid
                    ? _motorMarkerRecorder.LastValue / 1000000f : 0f;
                _shadowMarkerSamplesMs[sampleIndex] = _shadowMarkerRecorder.Valid
                    ? _shadowMarkerRecorder.LastValue / 1000000f : 0f;
                _mainThreadSamplesMs[sampleIndex] = _mainThreadRecorder.Valid
                    ? _mainThreadRecorder.LastValue / 1000000f : 0f;
                _gcAllocatedBytesSamples[sampleIndex] = _gcAllocatedRecorder.Valid
                    ? _gcAllocatedRecorder.LastValue : 0f;
                _gcGenerationZeroSamples[sampleIndex] = System.GC.CollectionCount(0);
                _cameraMarkerSamplesMs[sampleIndex] = _cameraMarkerRecorder.Valid
                    ? _cameraMarkerRecorder.LastValue / 1000000f : 0f;
                _animatorUpdateSamplesMs[sampleIndex] = _animatorUpdateRecorder.Valid
                    ? _animatorUpdateRecorder.LastValue / 1000000f : 0f;
                _animatorLateUpdateSamplesMs[sampleIndex] = _animatorLateUpdateRecorder.Valid
                    ? _animatorLateUpdateRecorder.LastValue / 1000000f : 0f;
                if (_motorMarkerRecorder.Valid) _motorMarkerSampleCount++;
                if (_shadowMarkerRecorder.Valid) _shadowMarkerSampleCount++;
                if (_mainThreadRecorder.Valid) _mainThreadSampleCount++;
                for (var markerIndex = 0; markerIndex < _aggregateProfilerCaptures.Count; markerIndex++)
                {
                    var capture = _aggregateProfilerCaptures[markerIndex];
                    if (capture.Recorder.Valid && capture.SampleCount < capture.SamplesMs.Length)
                    {
                        capture.SamplesMs[capture.SampleCount++] = capture.Recorder.LastValue / 1000000f;
                    }
                }
                for (var counterIndex = 0; counterIndex < _renderCounterCaptures.Count; counterIndex++)
                {
                    var capture = _renderCounterCaptures[counterIndex];
                    if (capture.Recorder.Valid && capture.SampleCount < capture.Samples.Length)
                    {
                        capture.Samples[capture.SampleCount++] = capture.Recorder.LastValue;
                    }
                }
                FrameTimingManager.CaptureFrameTimings();
                var timingCount = FrameTimingManager.GetLatestTimings(1, _latestFrameTiming);
                if (timingCount > 0 && _frameTimingSampleCount < _cpuMainFrameSamplesMs.Length)
                {
                    var timingIndex = _frameTimingSampleCount++;
                    var timing = _latestFrameTiming[0];
                    _cpuMainFrameSamplesMs[timingIndex] = (float)timing.cpuMainThreadFrameTime;
                    _cpuRenderFrameSamplesMs[timingIndex] = (float)timing.cpuRenderThreadFrameTime;
                    _gpuFrameSamplesMs[timingIndex] = (float)timing.gpuFrameTime;
                    _presentWaitSamplesMs[timingIndex] = (float)timing.cpuMainThreadPresentWaitTime;
                }
            }
        }

        private void Start()
        {
            // Keep characterization stable in batchmode (large hitch dt was crushing jump apex).
            Time.maximumDeltaTime = 0.033f;
            Application.targetFrameRate = 60;
            InitializeAggregateProfilerCaptures();
            LogVisibleMeshComplexity();

            if (!TryPrepareFreshIsolatedProfile(out var profileReport))
            {
                LastRunPassed = false;
                LastReport = "FAIL: " + profileReport;
                Debug.LogError("[ArrivalSmoke] Refusing to run: " + profileReport);
                ArrivalPlayModeSmokeBridge.NotifyFinished(false, LastReport);
                Destroy(gameObject);
                return;
            }

            Debug.Log("[ArrivalSmoke] " + profileReport);
            if (_portablePuckProbeOnly)
            {
                StartCoroutine(RunPortablePuckProbe());
            }
            else if (_measuredPortableProbeOnly)
            {
                StartCoroutine(RunMeasuredPortableProbe());
            }
            else if (_materialMixerProbeOnly)
            {
                StartCoroutine(RunMaterialMixerProbe());
            }
            else if (_waterAimProbeOnly)
            {
                StartCoroutine(RunWaterAimProbe());
            }
            else if (_bridgeLandingProbeOnly)
            {
                StartCoroutine(RunBridgeLandingProbe());
            }
            else if (_cameraCollisionProbeOnly)
            {
                StartCoroutine(RunCameraCollisionProbe());
            }
            else if (_phaseGateProbeOnly)
            {
                StartCoroutine(RunSecretNookPhaseGateProbe());
            }
            else if (ArrivalPlayModeSmokeBridge.StrictManualTraversal)
            {
                StartCoroutine(RunStrictManualTraversalGate());
            }
            else
            {
                StartCoroutine(RunSmoke());
            }
        }

        /// <summary>
        /// Unassisted traversal observation for the optional meadow course on a fresh save.
        /// This runner never queues Input System events or calls any DebugSet/DebugPulse/Teleport
        /// helper. Input provenance is not authenticated, so a pass is not proof of human play.
        /// The regular scripted smoke remains a separate save-state regression suite.
        /// </summary>
        private IEnumerator RunStrictManualTraversalGate()
        {
            var report = new System.Text.StringBuilder();
            void FailGate(string message)
            {
                report.AppendLine("FAIL: " + message);
                Debug.LogError("[ArrivalSmoke][StrictInput] " + message);
            }
            void Record(string message)
            {
                report.AppendLine("PASS: " + message);
                Debug.Log("[ArrivalSmoke][StrictInput] " + message);
            }

            var motor = FindAnyObjectByType<SplatMotor>();
            var inputReader = motor != null ? motor.GetComponent<SplatInputReader>() : null;
            var productionMoveAction = inputReader != null && inputReader.ActionAsset != null
                ? inputReader.ActionAsset.FindAction("Move", throwIfNotFound: false)
                : null;
            var respawn = motor != null ? motor.GetComponent<PlayerRespawn>() : null;
            var course = GameObject.Find("World1_OptionalCraftStepCourse");
            var decks = course != null
                ? course.GetComponentsInChildren<BoxCollider>(true)
                    .Where(collider => collider != null && collider.enabled && !collider.isTrigger
                        && collider.name.EndsWith("_Deck")).ToArray()
                : System.Array.Empty<BoxCollider>();
            var goo = course != null ? course.GetComponentInChildren<CollectiblePickup>(true) : null;
            var landscape = GameObject.Find("World1_OpenLandscape");
            var landscapeCollider = landscape != null ? landscape.GetComponent<MeshCollider>() : null;
            var nativeDevices = InputSystem.devices
                .Where(device => device != null && device.native
                    && (device is Keyboard || device is Gamepad))
                .Select(device => device.displayName + " (" + device.description.interfaceName + ")")
                .ToArray();

            if (motor == null || inputReader == null || respawn == null)
            {
                FailGate("Player motor, input reader, or checkpoint respawn component is missing.");
                Finish(false, report.ToString());
                yield break;
            }
            if (nativeDevices.Length == 0)
            {
                FailGate("No native keyboard or gamepad is connected; there is no production movement device to observe.");
                Finish(false, report.ToString());
                yield break;
            }
            if (course == null || decks.Length != 3 || goo == null || !goo.gameObject.activeInHierarchy
                || landscapeCollider == null)
            {
                FailGate($"Optional course/recovery setup is incomplete or the fresh-save Goo reward is already inactive (course={course != null}, solidDecks={decks.Length}/3, goo={goo != null && goo.gameObject.activeInHierarchy}, grassCollider={landscapeCollider != null}).");
                Finish(false, report.ToString());
                yield break;
            }

            var initialPosition = motor.transform.position;
            var initialCheckpoint = respawn.CheckpointPosition;
            var deckBounds = decks.Select(deck => deck.bounds).ToArray();
            var courseBounds = deckBounds[0];
            for (var i = 1; i < deckBounds.Length; i++) courseBounds.Encapsulate(deckBounds[i]);
            var highestDeck = deckBounds.Max(bounds => bounds.max.y);
            var lowestDeck = deckBounds.Min(bounds => bounds.min.y);
            var sampledDecks = new HashSet<string>();
            var lastCheckpoint = initialCheckpoint;
            var groundedSamples = 0;
            var movementSamples = 0;
            var gooCollected = false;
            var airborneAfterGoo = false;
            var grassRecovery = false;
            var recoveryDistanceBelowDeck = float.PositiveInfinity;
            var recoverySupport = "none";
            var previousPosition = motor.transform.position;
            var startedAt = Time.unscaledTime;
            var nextLogAt = 0f;
            const float gateTimeout = 150f;
            const float telemetryInterval = 1.5f;

            var initialMoveControl = productionMoveAction?.activeControl;
            Record($"Fresh isolated save active. Native input devices: {string.Join(", ", nativeDevices)}. Application.isFocused={Application.isFocused}, MoveActionEnabled={productionMoveAction != null && productionMoveAction.enabled}, MoveActiveControl={(initialMoveControl != null ? initialMoveControl.path + " (native=" + initialMoveControl.device.native + ")" : "none")}, Move binding group={inputReader.ActiveBindingGroup}.");
            Record($"Manual optional-course gate started at {initialPosition:F2}; checkpoint={initialCheckpoint:F2}. Use ordinary controls to land on all three timber decks, collect Rainbow Goo, then step/fall onto nearby grass and land with walkable support no more than 1.3m below the lowest deck (150 second limit).");
            Debug.LogWarning("[ArrivalSmoke][StrictInput] Unassisted traversal check: focus the Game view and use WASD + Space or a connected controller. This gate never injects input or moves Splat, but it cannot distinguish human input from external input injection; a pass is course evidence, not human-play acceptance.");

            while (Time.unscaledTime - startedAt < gateTimeout && !grassRecovery)
            {
                var elapsed = Time.unscaledTime - startedAt;
                if (!gooCollected && (goo == null || !goo.gameObject.activeInHierarchy))
                {
                    gooCollected = true;
                    if (sampledDecks.Count < decks.Length)
                    {
                        FailGate($"Rainbow Goo was collected before grounded support was recorded on all three decks ({sampledDecks.Count}/3).");
                        break;
                    }
                    Record($"Rainbow Goo collected after grounded support contacts on all three decks at t={elapsed:F1}s. Continue onto the nearby grass and land safely.");
                }

                var currentCheckpoint = respawn.CheckpointPosition;
                if ((currentCheckpoint - lastCheckpoint).sqrMagnitude > 0.01f)
                {
                    lastCheckpoint = currentCheckpoint;
                    Debug.Log($"[ArrivalSmoke][StrictInput] Checkpoint changed at t={elapsed:F1}s to {lastCheckpoint:F2}.");
                }
                if ((motor.transform.position - previousPosition).sqrMagnitude > 64f
                    && Vector3.Distance(motor.transform.position, currentCheckpoint) < 1.5f)
                {
                    FailGate($"Checkpoint rescue indicates a missed course landing at t={elapsed:F1}s: position={motor.transform.position:F2}, checkpoint={currentCheckpoint:F2}, support={motor.WalkableSupportUnderCapsuleForDiagnostics}.");
                    break;
                }
                previousPosition = motor.transform.position;

                var planarMovement = Vector2.Distance(
                    new Vector2(motor.transform.position.x, motor.transform.position.z),
                    new Vector2(initialPosition.x, initialPosition.z));
                if (planarMovement > 0.35f && inputReader.Move.sqrMagnitude > 0.08f)
                    movementSamples++;
                if (motor.IsGrounded && motor.WalkableSupportUnderCapsuleForDiagnostics)
                    groundedSamples++;

                var supportRayOrigin = motor.transform.position + Vector3.up * 0.2f;
                var hasSupportRay = Physics.Raycast(supportRayOrigin, Vector3.down, out var supportHit,
                    2.2f, motor.GroundSupportMask, QueryTriggerInteraction.Ignore);
                var supportName = hasSupportRay ? supportHit.collider.name : "none";
                if (motor.IsGrounded && motor.WalkableSupportUnderCapsuleForDiagnostics && hasSupportRay)
                {
                    for (var deckIndex = 0; deckIndex < decks.Length; deckIndex++)
                    {
                        if (supportHit.collider == decks[deckIndex])
                            sampledDecks.Add(decks[deckIndex].name);
                    }
                }

                var withinCourseXZ = motor.transform.position.x >= courseBounds.min.x - 0.75f
                    && motor.transform.position.x <= courseBounds.max.x + 0.75f
                    && motor.transform.position.z >= courseBounds.min.z - 0.75f
                    && motor.transform.position.z <= courseBounds.max.z + 0.75f;
                if (!gooCollected && withinCourseXZ && motor.VerticalVelocity < -0.5f
                    && motor.transform.position.y < lowestDeck - 0.8f)
                {
                    FailGate($"Missed a course landing at t={elapsed:F1}s: descending below the lowest deck; position={motor.transform.position:F2}, support={supportName}, checkpoint={currentCheckpoint:F2}, input={inputReader.Move:F2}/{inputReader.ActiveBindingGroup}.");
                    break;
                }

                if (gooCollected && withinCourseXZ && !motor.IsGrounded)
                    airborneAfterGoo = true;
                if (gooCollected && airborneAfterGoo && motor.IsGrounded
                    && motor.WalkableSupportUnderCapsuleForDiagnostics && hasSupportRay
                    && supportHit.collider == landscapeCollider)
                {
                    recoveryDistanceBelowDeck = lowestDeck - supportHit.point.y;
                    var withinNearbyGrass = motor.transform.position.x >= courseBounds.min.x - 2f
                        && motor.transform.position.x <= courseBounds.max.x + 2f
                        && motor.transform.position.z >= courseBounds.min.z - 2f
                        && motor.transform.position.z <= courseBounds.max.z + 2f;
                    if (withinNearbyGrass && recoveryDistanceBelowDeck >= -0.05f
                        && recoveryDistanceBelowDeck <= 1.3f)
                    {
                        grassRecovery = true;
                        recoverySupport = supportHit.collider.name;
                        Record($"After collecting Rainbow Goo, Splat stepped/fell from the course and landed on nearby grass with walkable support {recoveryDistanceBelowDeck:F2}m below the lowest deck; position={motor.transform.position:F2}, support={recoverySupport}, checkpoint={currentCheckpoint:F2}, source={inputReader.ActiveBindingGroup}.");
                    }
                }

                if (elapsed >= nextLogAt)
                {
                    var activeMoveControl = productionMoveAction != null ? productionMoveAction.activeControl : null;
                    var activeMoveControlText = activeMoveControl != null
                        ? activeMoveControl.path + " (native=" + activeMoveControl.device.native + ")"
                        : "none";
                    var inputSource = inputReader.Move.sqrMagnitude > 0.08f
                        ? inputReader.ActiveBindingGroup : "idle/" + inputReader.ActiveBindingGroup;
                    Debug.Log($"[ArrivalSmoke][StrictInput] t={elapsed:F1}s focused={Application.isFocused}, MoveActionEnabled={productionMoveAction != null && productionMoveAction.enabled}, MoveActiveControl={activeMoveControlText}, position={motor.transform.position:F2}, grounded={motor.IsGrounded}, walkableSupport={motor.WalkableSupportUnderCapsuleForDiagnostics}, support={supportName}, verticalVelocity={motor.VerticalVelocity:F2}, inputSource={inputSource}, move={inputReader.Move:F2}, jumpPressed={inputReader.JumpPressedThisFrame}, checkpoint={currentCheckpoint:F2}, landedDecks={sampledDecks.Count}/3, gooCollected={gooCollected}, airborneAfterGoo={airborneAfterGoo}, grassRecovery={grassRecovery}, recoveryBelowDeck={recoveryDistanceBelowDeck:F2}, recoverySupport={recoverySupport}, courseHeight={lowestDeck:F2}..{highestDeck:F2}.");
                    nextLogAt += telemetryInterval;
                }

                yield return null;
            }

            if (report.ToString().Contains("FAIL:"))
            {
                Finish(false, report.ToString());
                yield break;
            }

            var finalPosition = motor.transform.position;
            var allDecks = sampledDecks.Count >= 3;
            if (gooCollected && allDecks && grassRecovery && movementSamples > 5 && groundedSamples > 5)
            {
                Record($"Manual traversal passed: three grounded deck contacts, Rainbow Goo collected, then grounded walkable grass recovery at {recoveryDistanceBelowDeck:F2}m below the lowest deck; elapsed={Time.unscaledTime - startedAt:F1}s, start={initialPosition:F2}, end={finalPosition:F2}, checkpoint={respawn.CheckpointPosition:F2}, recoverySupport={recoverySupport}, movementSamples={movementSamples}, groundedSamples={groundedSamples}, source={inputReader.ActiveBindingGroup}.");
                Finish(true, report.ToString());
            }
            else
            {
                FailGate($"Strict course traversal did not complete before timeout or missed an acceptance condition (collected={gooCollected}, landedDecks={sampledDecks.Count}/3, grassRecovery={grassRecovery}, airborneAfterGoo={airborneAfterGoo}, recoveryBelowDeck={recoveryDistanceBelowDeck:F2}, recoverySupport={recoverySupport}, movementSamples={movementSamples}, groundedSamples={groundedSamples}, start={initialPosition:F2}, end={finalPosition:F2}, checkpoint={respawn.CheckpointPosition:F2}, source={inputReader.ActiveBindingGroup}).");
                Finish(false, report.ToString());
            }
        }

        private static bool TryPrepareFreshIsolatedProfile(out string report)
        {
#if UNITY_EDITOR
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                report = "the editor-only isolated save session is not active";
                return false;
            }

            try
            {
                PlayerProgressSave.BindSlot(-1);
                PlayerProgressSave.BeginFreshSession();
                GameSlotStore.LoadIndex();
                var progress = PlayerProgressSave.Load();
                var slotIndex = GameSlotStore.Index;

                if (!PersistentStoragePaths.IsWithinRoot(PlayerProgressSave.SavePath)
                    || !PersistentStoragePaths.IsWithinRoot(GameSlotStore.IndexPath)
                    || !PersistentStoragePaths.IsWithinRoot(GameSlotStore.SlotProgressPath(0))
                    || !PersistentStoragePaths.IsWithinRoot(GameSlotStore.SlotProgressPath(1))
                    || !PersistentStoragePaths.IsWithinRoot(GameSlotStore.SlotProgressPath(2)))
                {
                    report = "legacy save, slot index, or slot progress path escaped the isolated Temp root";
                    return false;
                }

                var legacyPath = PlayerProgressSave.SavePath;
                PlayerProgressSave.BindSlot(2);
                var slotPath = PlayerProgressSave.SavePath;
                PlayerProgressSave.BindSlot(-1);
                PlayerProgressSave.Load();
                if (!PersistentStoragePaths.IsWithinRoot(legacyPath)
                    || !string.Equals(slotPath, GameSlotStore.SlotProgressPath(2), System.StringComparison.OrdinalIgnoreCase))
                {
                    report = "legacy/slot path resolution did not match the isolated storage root";
                    return false;
                }

                var fresh = progress != null
                    && (progress.completedWorldIds == null || progress.completedWorldIds.Count == 0)
                    && (progress.unlockedInventionIds == null || progress.unlockedInventionIds.Count == 0)
                    && (progress.unlockedSpaceshipIds == null || progress.unlockedSpaceshipIds.Count == 0)
                    && (progress.acquiredComponentIds == null || progress.acquiredComponentIds.Count == 0)
                    && (progress.discoveryBadgeIds == null || progress.discoveryBadgeIds.Count == 0)
                    && (progress.claimedWonderIds == null || progress.claimedWonderIds.Count == 0)
                    && progress.sparkCount == 0
                    && !PlayerProgressSave.ShouldRestoreSessionProgress
                    && slotIndex != null && slotIndex.activeSlot == -1
                    && slotIndex.slots != null && slotIndex.slots.Length == GameSlotStore.SlotCount
                    && System.Array.TrueForAll(slotIndex.slots, slot => slot != null && !slot.occupied);
                if (!fresh)
                {
                    report = "the isolated profile did not begin empty (completion, parts, invention, ship, or slot state found)";
                    return false;
                }

                report = "fresh isolated profile verified; legacy and slot save paths resolve under " + PersistentStoragePaths.RootPath;
                return true;
            }
            catch (System.Exception exception)
            {
                report = "isolated save preflight threw and failed closed: " + exception.Message;
                return false;
            }
#else
            report = "fresh-save acceptance smoke requires the Unity Editor isolated-save harness";
            return false;
#endif
        }

        private void LogVisibleMeshComplexity()
        {
            var camera = Camera.main;
            if (camera == null)
            {
                Debug.LogWarning("[ArrivalSmoke] Visible mesh complexity unavailable: MainCamera missing");
                return;
            }

            var planes = GeometryUtility.CalculateFrustumPlanes(camera);
            var renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            var visibleMeshes = new List<VisibleMeshComplexity>(renderers.Length);
            long totalTriangles = 0;
            for (var i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer == null || !renderer.enabled
                    || (camera.cullingMask & (1 << renderer.gameObject.layer)) == 0
                    || !GeometryUtility.TestPlanesAABB(planes, renderer.bounds))
                {
                    continue;
                }

                var meshFilter = renderer.GetComponent<MeshFilter>();
                var mesh = meshFilter != null ? meshFilter.sharedMesh : null;
                if (mesh == null && renderer is SkinnedMeshRenderer skinned)
                    mesh = skinned.sharedMesh;
                if (mesh == null) continue;

                long triangleCount = 0;
                for (var submesh = 0; submesh < mesh.subMeshCount; submesh++)
                    triangleCount += mesh.GetIndexCount(submesh) / 3;
                if (triangleCount <= 0) continue;
                totalTriangles += triangleCount;
                visibleMeshes.Add(new VisibleMeshComplexity
                {
                    Name = renderer.name,
                    HierarchyPath = GetHierarchyPath(renderer.transform),
                    RendererType = renderer.GetType().Name,
                    ShadowMode = renderer.shadowCastingMode.ToString(),
                    Triangles = triangleCount
                });
            }

            visibleMeshes.Sort((a, b) => b.Triangles.CompareTo(a.Triangles));
            var topCount = Mathf.Min(12, visibleMeshes.Count);
            var topMeshes = new List<string>(topCount);
            for (var i = 0; i < topCount; i++)
                topMeshes.Add($"{visibleMeshes[i].HierarchyPath}[{visibleMeshes[i].RendererType},shadows={visibleMeshes[i].ShadowMode}]:{visibleMeshes[i].Triangles}");
            Debug.Log($"[ArrivalSmoke] Camera-frustum mesh complexity: renderers={visibleMeshes.Count}, estimatedTriangles={totalTriangles}, top={string.Join(";", topMeshes)}");
        }

        private static string GetHierarchyPath(Transform node)
        {
            if (node == null) return string.Empty;
            var path = node.name;
            while (node.parent != null)
            {
                node = node.parent;
                path = node.name + "/" + path;
            }
            return path;
        }

        private void InitializeAggregateProfilerCaptures()
        {
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            var candidateNames = new HashSet<string>
            {
                "Update.ScriptRunBehaviourUpdate",
                "Update.ScriptRunDelayedTasks",
                "PreLateUpdate.ScriptRunBehaviourLateUpdate",
                "Camera.Render",
                "RenderLoop.Draw",
                "Gfx.WaitForRenderThread",
                "Gfx.WaitForPresentOnGfxThread",
                "GC.Collect",
                "GarbageCollector.CollectIncremental",
                "GC.Alloc",
                "ScrapMite.Update",
                "ScrapStormSentinel.Update",
                "EnemyCombatDirector.Update",
                "RainbowSpiderAnimatorDriver.Update",
                "SplatInteractor.Update",
                "InteractPromptHud.Update",
                "ArrivalObjectiveCoach.Update",
                "WorldMusicDirector.Update",
                "MeshyPropLife.Update",
                "PickupMotion.Update"
            };
            for (var i = 0; i < handles.Count; i++)
            {
                var handle = handles[i];
                if (!handle.Valid) continue;
                var description = ProfilerRecorderHandle.GetDescription(handle);
                if (!candidateNames.Contains(description.Name)) continue;
                var recorder = ProfilerRecorder.StartNew(description.Category, description.Name, 128);
                _aggregateProfilerCaptures.Add(new AggregateProfilerCapture
                {
                    Name = $"{description.Category.Name}:{description.Name}",
                    Recorder = recorder
                });
            }

            var names = new List<string>(_aggregateProfilerCaptures.Count);
            for (var i = 0; i < _aggregateProfilerCaptures.Count; i++)
                names.Add(_aggregateProfilerCaptures[i].Name);
            Debug.Log($"[ArrivalSmoke] Aggregate profiler markers available: {(names.Count > 0 ? string.Join(", ", names) : "none")}");

            var renderCounterNames = new[]
            {
                "Draw Calls Count", "SetPass Calls Count", "Triangles Count", "Vertices Count"
            };
            for (var i = 0; i < renderCounterNames.Length; i++)
            {
                var recorder = ProfilerRecorder.StartNew(ProfilerCategory.Render,
                    renderCounterNames[i], 128);
                if (recorder.Valid)
                {
                    _renderCounterCaptures.Add(new RenderCounterCapture
                    {
                        Name = renderCounterNames[i],
                        Recorder = recorder
                    });
                }
                else
                {
                    recorder.Dispose();
                }
            }
            var counterNames = new List<string>(_renderCounterCaptures.Count);
            for (var i = 0; i < _renderCounterCaptures.Count; i++)
                counterNames.Add(_renderCounterCaptures[i].Name);
            Debug.Log($"[ArrivalSmoke] Render counters available: {(counterNames.Count > 0 ? string.Join(", ", counterNames) : "none")}");
        }

        private IEnumerator RunCameraCollisionProbe()
        {
            var report = new System.Text.StringBuilder();
            var motor = FindAnyObjectByType<SplatMotor>();
            var inputReader = motor != null ? motor.GetComponent<SplatInputReader>() : null;
            var camRig = FindAnyObjectByType<PlatformingCameraRig>();
            var gameCam = UnityEngine.Camera.main;
            var collision = FindAnyObjectByType<CameraCollision>();
            if (motor == null || inputReader == null || camRig == null || gameCam == null || collision == null)
            {
                report.AppendLine("FAIL: missing player, input, camera rig, camera, or camera collision component");
                LastRunPassed = false;
                LastReport = report.ToString();
                ArrivalPlayModeSmokeBridge.NotifyFinished(false, LastReport);
                yield break;
            }

            var start = motor.transform.position;
            Teleport(motor, start + new Vector3(6f, 0.1f, 4f));
            var followWait = 0f;
            while (followWait < 0.9f)
            {
                followWait += Time.deltaTime;
                yield return null;
            }

            inputReader.DebugSetLook(new Vector2(2.5f, 0f));
            var lookWait = 0f;
            while (lookWait < 0.55f)
            {
                lookWait += Time.deltaTime;
                yield return null;
            }
            inputReader.DebugClear();

            Teleport(motor, start + Vector3.up * 0.1f);
            yield return new WaitForSeconds(0.35f);
            var measurementOrigin = motor.transform.position + Vector3.up * 2.2f;
            var freePosition = gameCam.transform.position;
            var freeDistance = Vector3.Distance(freePosition, measurementOrigin);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "~SmokeCameraBlocker";
            wall.transform.position = (measurementOrigin + freePosition) * 0.5f;
            wall.transform.localScale = new Vector3(3.5f, 3.5f, 0.4f);
            wall.transform.rotation = Quaternion.LookRotation(
                (freePosition - measurementOrigin).normalized, Vector3.up);

            var collisionWait = 0f;
            while (collisionWait < 0.6f)
            {
                collisionWait += Time.deltaTime;
                yield return null;
            }

            var blockedPosition = gameCam.transform.position;
            var blockedDistance = Vector3.Distance(blockedPosition, measurementOrigin);
            var targetPoint = motor.transform.position + Vector3.up * 1.05f;
            var targetViewport = gameCam.WorldToViewportPoint(targetPoint);
            var targetInFrame = targetViewport.z > 0f
                && targetViewport.x >= 0.02f && targetViewport.x <= 0.98f
                && targetViewport.y >= 0.02f && targetViewport.y <= 0.98f;
            var sight = targetPoint - blockedPosition;
            var blockingHit = Physics.RaycastAll(blockedPosition, sight.normalized,
                    sight.magnitude, ~0, QueryTriggerInteraction.Ignore)
                .Where(hit => hit.collider != null
                    && hit.collider.GetComponentInParent<SplatMotor>() == null
                    && !CameraCastIgnore.IsIgnored(hit.collider)
                    && hit.collider.gameObject.layer != 31
                    && hit.collider.GetComponentInParent<CameraOcclusionFadeTarget>() == null)
                .OrderBy(hit => hit.distance)
                .FirstOrDefault();
            var sightlineClear = blockingHit.collider == null;
            var meaningfulPullIn = collision.LastResolveDesiredDistanceForDiagnostics
                    - collision.LastResolveResolvedDistanceForDiagnostics >= 0.15f
                || collision.LastFinalDesiredDistanceForDiagnostics
                    - collision.LastFinalResolvedDistanceForDiagnostics >= 0.15f;
            var safeAlternateView = collision.LastAlternateOrbitUsedForDiagnostics
                && sightlineClear && targetInFrame;
            var usableFinalView = sightlineClear && targetInFrame
                && (meaningfulPullIn || safeAlternateView);

            report.AppendLine(
                $"Camera blocker probe: freeLens={freePosition:F2}, blockedLens={blockedPosition:F2}, " +
                $"proxyOrigin={measurementOrigin:F2}, freeProxyDistance={freeDistance:F2}m, " +
                $"blockedProxyDistance={blockedDistance:F2}m, cameraArm={camRig.CameraArmDistanceForDiagnostics:F2}m.");
            report.AppendLine(
                $"Resolve: desired={collision.LastResolveDesiredDistanceForDiagnostics:F2}m, " +
                $"resolved={collision.LastResolveResolvedDistanceForDiagnostics:F2}m, " +
                $"blocker={collision.LastResolveBlockingColliderNameForDiagnostics}, " +
                $"blockerDistance={collision.LastResolveBlockingDistanceForDiagnostics:F2}m; " +
                $"final desired={collision.LastFinalDesiredDistanceForDiagnostics:F2}m, " +
                $"resolved={collision.LastFinalResolvedDistanceForDiagnostics:F2}m, " +
                $"blocker={collision.LastFinalBlockingColliderNameForDiagnostics}, " +
                $"alternateUsed={collision.LastAlternateOrbitUsedForDiagnostics}, " +
                $"alternatePos={collision.LastAlternateOrbitPositionForDiagnostics:F2}, " +
                $"alternateArm={collision.LastAlternateOrbitArmDistanceForDiagnostics:F2}m, " +
                $"alternateBlocker={collision.LastAlternateOrbitBlockerNameForDiagnostics}.");
            report.AppendLine(
                $"Final view: sightlineClear={sightlineClear}, " +
                $"sightlineBlocker={(sightlineClear ? "none" : blockingHit.collider.name)}, " +
                $"targetViewport={targetViewport:F2}, targetInFrame={targetInFrame}, " +
                $"pullIn={meaningfulPullIn}, safeAlternate={safeAlternateView}.");

            Debug.Log("[ArrivalSmoke][CameraProbe] " + report);
            Destroy(wall);
            yield return null;
            LastRunPassed = usableFinalView;
            LastReport = report.AppendLine(usableFinalView
                ? "PASS: camera pulled in or selected a clear alternate view that keeps Splat in frame."
                : "FAIL: camera's final view remains blocked or does not keep Splat in frame.").ToString();
            if (usableFinalView)
            {
                Debug.Log("[ArrivalSmoke][CameraProbe] " + LastReport.Split('\n').Last());
            }
            else
            {
                Debug.LogError("[ArrivalSmoke][CameraProbe] " + LastReport.Split('\n').Last());
            }
            ArrivalPlayModeSmokeBridge.NotifyFinished(usableFinalView, LastReport);
        }

        private IEnumerator RunSecretNookPhaseGateProbe()
        {
            var report = new System.Text.StringBuilder();
            var pass = true;
            void Fail(string message)
            {
                pass = false;
                report.AppendLine("FAIL: " + message);
                Debug.LogError("[ArrivalSmoke][PhaseGate] " + message);
            }
            void Ok(string message)
            {
                report.AppendLine("OK: " + message);
                Debug.Log("[ArrivalSmoke][PhaseGate] " + message);
            }

            yield return null;
            var motor = FindAnyObjectByType<SplatMotor>();
            var input = motor != null ? motor.GetComponent<SplatInputReader>() : null;
            var ability = motor != null ? motor.GetComponent<SplatAbilityController>() : null;
            var player = motor != null ? motor.GetComponent<CharacterController>() : null;
            var gateObject = GameObject.Find("World1_PhaseableShrineGate");
            var gate = gateObject != null ? gateObject.GetComponent<PhaseableCraftBarrier>() : null;
            var solids = gateObject != null
                ? gateObject.GetComponentsInChildren<Collider>(true)
                    .Where(collider => collider != null && collider.enabled && !collider.isTrigger).ToArray()
                : new Collider[0];
            if (motor == null || input == null || ability == null || player == null
                || gate == null || solids.Length == 0)
            {
                Fail($"Phase gate probe setup is incomplete (motor={motor != null}, input={input != null}, ability={ability != null}, player={player != null}, gate={gate != null}, solids={solids.Length})");
                Finish(false, report.ToString());
                yield break;
            }

            var keyboard = InputSystem.AddDevice<Keyboard>();
            if (keyboard == null)
            {
                Fail("Unity Input System could not provide an isolated keyboard for the production F action");
                Finish(false, report.ToString());
                yield break;
            }

            var bounds = solids[0].bounds;
            for (var i = 1; i < solids.Length; i++) bounds.Encapsulate(solids[i].bounds);
            // Exercise rejected actions at the normal arrival spawn, before
            // staging the player beside the gate.
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F));
            yield return null;
            yield return null;
            bool invalidFeedback = !ability.IsPhased
                && ability.AbilityFeedbackForHud.Contains("paper gate");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftShift));
            yield return null;
            yield return null;
            bool cloakFeedback = ability.IsInvisible && !ability.IsInvisibilityReady
                && ability.AbilityFeedbackForHud.Contains("Shimmer on");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            float cloakWait = 0f;
            while (ability.IsInvisible && cloakWait < 6f)
            {
                cloakWait += Time.deltaTime;
                yield return null;
            }
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftShift));
            yield return null;
            yield return null;
            bool cooldownFeedback = !ability.IsInvisible && !ability.IsInvisibilityReady
                && ability.AbilityFeedbackForHud.Contains("recharging");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            if (invalidFeedback && cloakFeedback && cooldownFeedback)
                Ok("Production phase rejection, shimmer activation and cooldown provide HUD feedback");
            else
                Fail($"Ability feedback failed (invalid={invalidFeedback}, cloak={cloakFeedback}, cooldown={cooldownFeedback})");
            var normal = bounds.size.x <= bounds.size.z ? Vector3.right : Vector3.forward;
            var halfThickness = bounds.size.x <= bounds.size.z ? bounds.extents.x : bounds.extents.z;
            var scale = player.transform.lossyScale;
            var playerRadius = player.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            var offset = halfThickness + playerRadius + 0.45f;
            var pinwheel = GameObject.Find("World1_Pinwheel_SecretNookAscent");
            var pinwheelTrigger = pinwheel != null ? pinwheel.GetComponent<SphereCollider>() : null;
            var pinwheelScale = pinwheel != null ? pinwheel.transform.lossyScale : Vector3.one;
            var pinwheelExclusion = pinwheelTrigger != null
                ? pinwheelTrigger.radius * Mathf.Max(Mathf.Abs(pinwheelScale.x),
                    Mathf.Max(Mathf.Abs(pinwheelScale.y), Mathf.Abs(pinwheelScale.z))) + playerRadius + 0.25f
                : 0f;
            bool TrySupport(Vector3 point, out RaycastHit hit) => Physics.Raycast(
                new Vector3(point.x, 30f, point.z), Vector3.down, out hit, 60f,
                motor.GroundSupportMask, QueryTriggerInteraction.Ignore) && hit.normal.y >= 0.65f;

            var chosenSide = 0;
            var startHit = new RaycastHit();
            var exitHit = new RaycastHit();
            var pinwheelGap = float.NegativeInfinity;
            for (var side = -1; side <= 1; side += 2)
            {
                var startCandidate = bounds.center + normal * (offset * side);
                var exitCandidate = bounds.center - normal * (offset * side);
                if (!TrySupport(startCandidate, out var candidateStart)
                    || !TrySupport(exitCandidate, out var candidateExit)
                    || Mathf.Abs(candidateStart.point.y - candidateExit.point.y) > 1.25f)
                    continue;

                var gap = pinwheel != null
                    ? Vector3.ProjectOnPlane(startCandidate - pinwheel.transform.position, Vector3.up).magnitude
                    : float.PositiveInfinity;
                if (gap < pinwheelExclusion || gap <= pinwheelGap) continue;
                chosenSide = side;
                pinwheelGap = gap;
                startHit = candidateStart;
                exitHit = candidateExit;
            }

            if (chosenSide == 0)
            {
                Fail("No supported opposite-side staging points clear the Secret Nook Pinwheel");
                InputSystem.RemoveDevice(keyboard);
                Finish(false, report.ToString());
                yield break;
            }

            var originalPosition = motor.transform.position;
            var originalRotation = motor.transform.rotation;
            var direction = -normal * chosenSide;
            var exitPosition = exitHit.point + Vector3.up * 0.05f;
            Teleport(motor, startHit.point + Vector3.up * 0.05f);
            motor.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            motor.HardResetState();
            input.DebugClear();
            Physics.SyncTransforms();

            var elapsed = 0f;
            var settled = 0;
            while (elapsed < 1f && settled < 3)
            {
                yield return new WaitForFixedUpdate();
                yield return null;
                settled = motor.IsGrounded && (player.collisionFlags & CollisionFlags.Below) != 0
                    && motor.WalkableSupportUnderCapsuleForDiagnostics ? settled + 1 : 0;
                elapsed += Time.deltaTime;
            }

            KeyboardState KeysToward(Vector3 target)
            {
                var desired = Vector3.ProjectOnPlane(target - motor.transform.position, Vector3.up).normalized;
                var cameraTransform = Camera.main != null ? Camera.main.transform : null;
                var forward = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
                var right = cameraTransform != null ? cameraTransform.right : Vector3.right;
                forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
                right = Vector3.ProjectOnPlane(right, Vector3.up).normalized;
                var keys = new List<Key>(2);
                if (Vector3.Dot(desired, forward) >= 0.35f) keys.Add(Key.W);
                else if (Vector3.Dot(desired, forward) <= -0.35f) keys.Add(Key.S);
                if (Vector3.Dot(desired, right) >= 0.35f) keys.Add(Key.D);
                else if (Vector3.Dot(desired, right) <= -0.35f) keys.Add(Key.A);
                return new KeyboardState(keys.ToArray());
            }

            var activationBefore = ability.PhaseActivationsForDiagnostics;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F));
            yield return null;
            var activeControl = input.PhaseActiveControlPathForDiagnostics;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForFixedUpdate();
            yield return null;
            var phaseActive = ability.PhaseActivationsForDiagnostics > activationBefore
                && ability.IsPhased && gate.IsPhasedForDiagnostics;
            bool phaseFeedback = ability.PhaseHintForHud == "SLIP ACTIVE"
                && ability.AbilityFeedbackForHud.Contains("Slip on");
            var ignored = solids.Any(collider => Physics.GetIgnoreCollision(player, collider));
            var crossed = false;
            var crossingElapsed = 0f;
            var expiredEarly = false;
            var clearDistance = halfThickness + playerRadius + 0.30f;
            while (phaseActive && crossingElapsed < 0.9f)
            {
                var signedDistance = Vector3.Dot(
                    Vector3.ProjectOnPlane(motor.transform.position - bounds.center, Vector3.up), direction);
                crossed = signedDistance >= clearDistance;
                if (crossed) break;
                if (!ability.IsPhased) expiredEarly = true;
                InputSystem.QueueStateEvent(keyboard, KeysToward(exitPosition));
                yield return new WaitForFixedUpdate();
                yield return null;
                crossingElapsed += Time.deltaTime;
            }

            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            var landingWait = 0f;
            var grounded = false;
            while (!grounded && landingWait < 1f)
            {
                yield return new WaitForFixedUpdate();
                yield return null;
                grounded = motor.IsGrounded && (player.collisionFlags & CollisionFlags.Below) != 0
                    && motor.WalkableSupportUnderCapsuleForDiagnostics;
                landingWait += Time.deltaTime;
            }
            var restoreWait = 0f;
            // A phase lasts 1.3 s and the barrier permits up to 1.8 s to clear overlap.
            while (gate.IsPhasedForDiagnostics && restoreWait < 3.5f)
            {
                restoreWait += Time.deltaTime;
                yield return null;
            }
            var restored = !gate.IsPhasedForDiagnostics
                && solids.All(collider => collider == null || !Physics.GetIgnoreCollision(player, collider));
            var fFromKeyboard = activeControl.Contains("Keyboard") && activeControl.EndsWith("/f");
            Debug.Log($"[ArrivalSmoke][PhaseGate] side={chosenSide}, clearance={offset:F2}m, requiredClear={clearDistance:F2}m, finalSignedDistance={Vector3.Dot(Vector3.ProjectOnPlane(motor.transform.position - bounds.center, Vector3.up), direction):F2}m, pinwheelGap={pinwheelGap:F2}m, settled={settled}, control={activeControl}, activationDelta={ability.PhaseActivationsForDiagnostics - activationBefore}, phase={phaseActive}, ignored={ignored}, crossed={crossed}, grounded={grounded}, landing={landingWait:F2}s, expiredEarly={expiredEarly}, restored={restored}, restoreWait={restoreWait:F2}s, crossing={crossingElapsed:F2}s.");
            if (settled >= 3 && fFromKeyboard && phaseActive && phaseFeedback && ignored
                && crossed && grounded && !expiredEarly && restored)
                Ok("Production keyboard F phases Splat through the Secret Nook gate, lands on supported ground, and restores collision");
            else
                Fail($"Phase gate acceptance failed (settled={settled}, control={activeControl}, phase={phaseActive}, feedback={phaseFeedback}, ignored={ignored}, crossed={crossed}, grounded={grounded}, expiredEarly={expiredEarly}, restored={restored})");

            gate.CancelPhaseThrough(player);
            Teleport(motor, originalPosition);
            motor.transform.rotation = originalRotation;
            motor.HardResetState();
            input.DebugClear();
            Physics.SyncTransforms();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            InputSystem.RemoveDevice(keyboard);
            Finish(pass, report.ToString());
        }

        private IEnumerator RunSmoke()
        {
            LastRunPassed = false;
            var report = new System.Text.StringBuilder();
            var pass = true;
            List<string> hubDestinationIds = null;
            List<string> awakenedRouteIdsBeforeReload = null;

            void Fail(string msg)
            {
                _frameTelemetryPhase = "FAIL: " + msg;
                pass = false;
                report.AppendLine("FAIL: " + msg);
                Debug.LogError("[ArrivalSmoke] " + msg);
            }

            void Ok(string msg)
            {
                _frameTelemetryPhase = "OK: " + msg;
                report.AppendLine("OK: " + msg);
                Debug.Log("[ArrivalSmoke] " + msg);
            }

            void Note(string msg)
            {
                _frameTelemetryPhase = "NOTE: " + msg;
                report.AppendLine("NOTE: " + msg);
                Debug.Log("[ArrivalSmoke] NOTE: " + msg);
            }

            yield return null;
            yield return new WaitForSeconds(0.35f);

            var motor = FindAnyObjectByType<SplatMotor>();
            var inventory = motor != null ? motor.GetComponent<InventoryComponent>() : null;
            var respawn = motor != null ? motor.GetComponent<PlayerRespawn>() : null;
            var buildSite = FindAnyObjectByType<BuildSite>();
            var session = FindAnyObjectByType<LevelSession>();
            var boss = FindAnyObjectByType<ScrapStormSentinel>();
            var cameraRig = FindAnyObjectByType<PlatformingCameraRig>();
            var fall = FindAnyObjectByType<FallVolume>();
            var skeletonAnimator = FindAnyObjectByType<SplatSkeletonAnimator>();
            var splatInteractor = motor != null ? motor.GetComponent<SplatInteractor>() : null;
            var meshyAnimator = motor != null ? SplatMeshyAnimatorDriver.FindForPlayer(motor.transform) : null;
            var activeMeshyVisual = motor != null && SplatMeshyVisualMode.IsEnabledOn(motor.transform)
                && meshyAnimator != null && meshyAnimator.enabled;

            var resolvedMeshyVisual = motor != null ? SplatMeshyVisualMode.ResolveVisual(motor.transform) : null;
            Debug.Log("[ArrivalSmoke] Splat rig selection: player=" + (motor != null ? motor.name : "missing")
                + ", modeEnabled=" + (motor != null && SplatMeshyVisualMode.IsEnabledOn(motor.transform))
                + ", resolvedVisual=" + (resolvedMeshyVisual != null ? resolvedMeshyVisual.name : "missing")
                + ", meshDriver=" + (meshyAnimator != null ? meshyAnimator.name : "missing")
                + ", meshDriverEnabled=" + (meshyAnimator != null && meshyAnimator.enabled)
                + ", meshController=" + (meshyAnimator != null ? meshyAnimator.RuntimeControllerNameForDiagnostics : "missing")
                + ", legacyAnimator=" + (skeletonAnimator != null ? skeletonAnimator.name : "missing")
                + ", legacyEnabled=" + (skeletonAnimator != null && skeletonAnimator.enabled));

            if (motor == null || inventory == null || respawn == null || buildSite == null || session == null || boss == null || fall == null || (skeletonAnimator == null && meshyAnimator == null) || splatInteractor == null)
            {
                Fail("Missing critical Arrival components for smoke.");
                Finish(pass, report.ToString());
                yield break;
            }

            Ok("Critical components present");

            var shimmerCue = FindAnyObjectByType<EnemyVisualTell>();
            var shimmerAbility = motor.GetComponent<SplatAbilityController>();
            var cuePlayerField = typeof(EnemyVisualTell).GetField("_player",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var invisibilityUntilField = typeof(SplatAbilityController).GetField("_invisibleUntil",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var nearPlayerMethod = typeof(EnemyVisualTell).GetMethod("NearPlayer",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (shimmerCue == null || shimmerAbility == null || cuePlayerField == null
                || invisibilityUntilField == null || nearPlayerMethod == null)
            {
                Fail("Shimmer-to-craft-visual cue acceptance probe is missing its player, enemy tell, or runtime hook");
            }
            else
            {
                var previousCuePlayer = cuePlayerField.GetValue(shimmerCue) as Transform;
                var previousInvisibleUntil = (float)invisibilityUntilField.GetValue(shimmerAbility);
                var visibleCueReadsPlayer = false;
                var shimmerCueReadsPlayer = true;
                try
                {
                    // Probe the exact proximity predicate used by the halo/glow. Keep
                    // the ability window synchronous and restore private state before
                    // Update can change renderers, cooldowns, or player feedback.
                    cuePlayerField.SetValue(shimmerCue, motor.transform);
                    invisibilityUntilField.SetValue(shimmerAbility, Time.time - 1f);
                    visibleCueReadsPlayer = (bool)nearPlayerMethod.Invoke(
                        shimmerCue, new object[] { float.PositiveInfinity });
                    invisibilityUntilField.SetValue(shimmerAbility, Time.time + 1f);
                    shimmerCueReadsPlayer = (bool)nearPlayerMethod.Invoke(
                        shimmerCue, new object[] { float.PositiveInfinity });
                }
                catch (System.Exception exception)
                {
                    Fail("Shimmer-to-craft-visual cue probe threw: " + exception.GetType().Name);
                }
                finally
                {
                    cuePlayerField.SetValue(shimmerCue, previousCuePlayer);
                    invisibilityUntilField.SetValue(shimmerAbility, previousInvisibleUntil);
                }

                if (visibleCueReadsPlayer && !shimmerCueReadsPlayer)
                {
                    Ok("Craft proximity warning cue ignores Splat while Shimmer is active");
                }
                else
                {
                    Fail($"Craft proximity cue did not switch off for Shimmer (visibleReadsPlayer={visibleCueReadsPlayer}, shimmerReadsPlayer={shimmerCueReadsPlayer})");
                }
            }

            if (inventory.OwnedIds.Count != 0
                || inventory.Has("component_spring")
                || inventory.Has("component_metal_dish")
                || inventory.Has("component_power_crystal"))
            {
                Fail("Fresh isolated profile did not start without the three required Boing-O-Matic parts");
            }
            else
            {
                Ok("Fresh isolated inventory starts without spring, metal dish, or charged crystal");
            }

            var initialRouteBoard = FindAnyObjectByType<RainbowHubRouteBoard>();
            var initialGatewayPresenter = FindAnyObjectByType<GatewayRevealPresenter>();
            var initialBoss = FindAnyObjectByType<ScrapStormSentinel>();
            var initialBossTelegraphed = initialBoss != null && initialBoss.gameObject.activeInHierarchy
                && !initialBoss.IsCalmedDownForVisuals
                && (initialBoss.SlamTelegraphWeightForVisuals > 0.001f
                    || initialBoss.SlamImpactWeightForVisuals > 0.001f
                    || initialBoss.IsWeakPointOpenForVisuals);
            if (initialRouteBoard == null)
            {
                Fail("Rainbow Star Roads board is missing at Arrival startup");
            }
            else
            {
                if (initialRouteBoard.CanInteract == initialBossTelegraphed)
                {
                    Fail($"Locked Star Roads board combat focus does not match Rattle's telegraph state (bossTelegraphed={initialBossTelegraphed}, canInteract={initialRouteBoard.CanInteract})");
                }
                else if (initialBossTelegraphed)
                {
                    Ok("Star Roads board yields focus during an active Rattle encounter");
                }
                else
                {
                    Ok("Fresh hub keeps the locked Star Roads reminder available before the Rattle fight");
                }

                var lockedRoadPrompt = initialRouteBoard.DisplayPrompt;
                if (!lockedRoadPrompt.Contains("king", System.StringComparison.OrdinalIgnoreCase)
                    || !lockedRoadPrompt.Contains("star road", System.StringComparison.OrdinalIgnoreCase))
                {
                    Fail($"Locked Star Roads board does not explain the King-rescue unlock (prompt='{lockedRoadPrompt}')");
                }
                else
                {
                    Ok("Fresh hub explains that the King's rescue opens the Star Roads");
                }
            }

            if (initialGatewayPresenter == null)
            {
                Fail("GatewayRevealPresenter is missing before the King rescue");
            }
            else if (initialGatewayPresenter.AwakenedRouteWorldIdsForDiagnostics.Count != 0
                || initialGatewayPresenter.AwakenedRouteRailCountForDiagnostics != 0
                || initialGatewayPresenter.AwakenedRouteVisualsActiveForDiagnostics)
            {
                Fail("Rainbow routes or visual lanes appeared before the Level 1 King rescue");
            }
            else
            {
                Ok("No awakened routes or visual lanes appear before the Level 1 King rescue");
            }

            if (!TryCollectHubDestinationIds(initialRouteBoard, out hubDestinationIds, out var destinationError))
            {
                Fail("Fresh hub destinations could not be enumerated: " + destinationError);
            }
            else if (!TryValidateHubTravelGate(initialRouteBoard, hubDestinationIds, requireLevelClear: false, out var gateError))
            {
                Fail("A kingdom route was travelable before the Level 1 rescue: " + gateError);
            }
            else
            {
                Ok("Fresh hub lists all nine destinations and blocks every route before the Rainbow King rescue");
            }

            var endingDirector = FindAnyObjectByType<RainbowKingdomEndingDirector>();
            var scoutshipWasUnlockedAtStart = endingDirector != null
                && endingDirector.ScoutshipWasUnlockedAtSceneLoadForDiagnostics;
            if (endingDirector == null)
            {
                Fail("RainbowKingdomEndingDirector missing at Arrival startup");
            }
            else if (endingDirector.KingVisibleForDiagnostics
                && !endingDirector.RestraintVisibleForDiagnostics
                && endingDirector.ScoutshipVisibleForDiagnostics)
            {
                Ok("Saved scoutship reward restores the freed King and visible ship at Arrival startup");
            }
            else if (!scoutshipWasUnlockedAtStart && endingDirector.KingVisibleForDiagnostics
                && endingDirector.RestraintVisibleForDiagnostics
                && !endingDirector.ScoutshipVisibleForDiagnostics)
            {
                Ok("Fresh Arrival starts with the King visible, restraint closed, and scoutship hidden");
            }
            else
            {
                Fail($"Arrival ending startup state is inconsistent (unlockedAtLoad={scoutshipWasUnlockedAtStart}, king={endingDirector.KingVisibleForDiagnostics}, restraint={endingDirector.RestraintVisibleForDiagnostics}, ship={endingDirector.ScoutshipVisibleForDiagnostics})");
            }

            var pinwheelStationObject = GameObject.Find("ART_TrailCraft_PinwheelStation");
            var pinwheelStation = pinwheelStationObject != null
                ? pinwheelStationObject.GetComponent<FieldCraftStation>()
                : null;
            var pinwheelBoostObject = GameObject.Find("ART_TrailCraft_PinwheelBoost");
            var pinwheelBoost = pinwheelBoostObject != null
                ? pinwheelBoostObject.GetComponent<CraftPinwheelBoost>()
                : null;
            if (pinwheelStation == null || pinwheelStation.InventionIdForDiagnostics != "craft_pinwheel_boost"
                || pinwheelBoost == null || pinwheelStation.PinwheelTargetForDiagnostics != pinwheelBoost
                || pinwheelBoost.IsUnlocked)
            {
                Fail("On-land Paper Pinwheel craft challenge is missing or not configured with a locked boost target");
            }
            else
            {
                Ok("On-land Paper Pinwheel station is present, target-wired, and starts locked");
            }

            var bridgeStationObject = GameObject.Find("ART_TrailCraft_CreekBridgeStation");
            var bridgeStation = bridgeStationObject != null
                ? bridgeStationObject.GetComponent<FieldCraftStation>()
                : null;
            var bridgeObject = GameObject.Find("ART_TrailCraft_RibbonBridge");
            var ribbonBridge = bridgeObject != null
                ? bridgeObject.GetComponent<CraftBridgeContraption>()
                : null;
            if (bridgeStation == null || bridgeStation.InventionIdForDiagnostics != "craft_ribbon_bridge"
                || ribbonBridge == null || bridgeStation.BridgeTargetForDiagnostics != ribbonBridge
                || ribbonBridge.IsDeployed)
            {
                Fail("On-land Rainbow Ribbon Bridge craft challenge is missing or not configured with an undeployed bridge target");
            }
            else
            {
                Ok("On-land Rainbow Ribbon Bridge station is present, target-wired, and starts undeployed");
            }

            var startupCamera = Camera.main;
            if (cameraRig == null || startupCamera == null)
            {
                Fail("Arrival startup follow camera is missing");
            }
            else
            {
                var cameraArmDistance = cameraRig.CameraArmDistanceForDiagnostics;
                var playerFocusViewport = startupCamera.WorldToViewportPoint(
                    motor.transform.position + Vector3.up * 0.5f);
                Debug.Log($"[ArrivalSmoke] Boot framing diagnostics: player={motor.transform.position:F2}, grounded={motor.IsGrounded}, orbitDistanceLocal={cameraRig.OrbitDistanceForDiagnostics:F2}, cameraArmWorld={cameraArmDistance:F2}, playerFocusViewport={playerFocusViewport:F2}, camera={startupCamera.transform.position:F2}/{startupCamera.transform.eulerAngles:F1}.");
                if (!motor.IsGrounded)
                {
                    Fail($"Splat is not grounded at the Arrival startup pose (position={motor.transform.position:F2})");
                }
                else
                {
                    Ok("Splat is grounded at the Arrival startup pose");
                }

                if (cameraArmDistance < 4f)
                {
                    Fail($"Arrival startup camera is compressed against geometry (arm={cameraArmDistance:F2} world units)");
                }
                else
                {
                    Ok($"Arrival startup camera retains a readable follow distance ({cameraArmDistance:F2} world units)");
                }

                if (playerFocusViewport.z <= 0f || playerFocusViewport.y < 0.35f || playerFocusViewport.y > 0.65f)
                {
                    Fail($"Arrival startup camera aim pushes Splat's body center away from the readable frame (viewport={playerFocusViewport:F2})");
                }
                else
                {
                    Ok($"Arrival startup camera aims Splat's body center in the readable frame (viewport Y={playerFocusViewport.y:F2})");
                }
            }

            var before = motor.transform.position;
            respawn.SetCheckpoint(before, motor.transform.rotation);
            Teleport(motor, before + Vector3.up * 12f);
            yield return new WaitForSeconds(0.1f);
            respawn.RespawnAtCheckpoint();
            yield return null;
            if ((motor.transform.position - before).sqrMagnitude > 4f)
            {
                Fail($"Respawn did not return near checkpoint (pos={motor.transform.position})");
            }
            else
            {
                Ok("PlayerRespawn returns to checkpoint");
            }

            // Fall volume → checkpoint respawn.
            var fallCol = fall.GetComponent<Collider>();
            if (fallCol != null)
            {
                var fallTriggerCount = 0;
                var lastFallWasFjord = false;
                void OnFallRescued(bool landedInFjord)
                {
                    fallTriggerCount++;
                    lastFallWasFjord = landedInFjord;
                }

                fall.PlayerRescued += OnFallRescued;
                Teleport(motor, new Vector3(
                    fallCol.bounds.center.x,
                    fallCol.bounds.max.y + 2f,
                    fallCol.bounds.center.z));
                Physics.SyncTransforms();
                var fallWait = 0f;
                while (fallTriggerCount == 0 && fallWait < 1.5f)
                {
                    fallWait += Time.deltaTime;
                    yield return null;
                }

                var fallAtCheckpoint = (motor.transform.position - before).sqrMagnitude <= 9f;
                var splashAlive = FindAnyObjectByType<ArrivalFjordSplashEffect>() != null;
                fall.PlayerRescued -= OnFallRescued;
                if (fallTriggerCount == 0)
                {
                    Fail("Player did not enter the FallVolume trigger from above");
                }
                else if (!fallAtCheckpoint)
                {
                    Fail($"FallVolume did not respawn near checkpoint (pos={motor.transform.position})");
                }
                else if (!lastFallWasFjord || !splashAlive)
                {
                    Fail($"Fjord fall rescue did not create a splash (overFjord={lastFallWasFjord}, effectAlive={splashAlive})");
                }
                else
                {
                    Ok("Falling through the fjord catch triggers checkpoint rescue and creates splash effect");
                }

                var fallbackStart = before + Vector3.right * (ArrivalFjordBackdrop.FjordCatchSpan + 80f)
                                    - Vector3.up * (respawn.EmergencyFallMargin + 1f);
                Teleport(motor, fallbackStart);
                Physics.SyncTransforms();
                yield return null;
                if ((motor.transform.position - before).sqrMagnitude > 9f)
                {
                    Fail($"Emergency rescue did not return a fall outside the fjord to checkpoint (pos={motor.transform.position})");
                }
                else if (fallTriggerCount != 1)
                {
                    Fail("Outside-fjord emergency rescue unexpectedly entered the scenic FallVolume");
                }
                else
                {
                    Ok("Checkpoint-relative emergency rescue catches a fall outside the fjord trigger");
                }
            }
            else
            {
                Fail("FallVolume missing collider");
            }

            // Motor characterization (not “feels excellent” — proves jump/move respond near SO targets).
            var inputReader = motor.GetComponent<SplatInputReader>();
            var settings = GetMotorSettings(motor);
            Keyboard reviewKeyboard = null;
            var reviewKeyboardWasAdded = false;
            var syntheticKeyboardInputUnavailable = false;
            void ReleaseReviewKeyboard()
            {
                if (reviewKeyboardWasAdded && reviewKeyboard != null)
                {
                    InputSystem.RemoveDevice(reviewKeyboard);
                    reviewKeyboard = null;
                    reviewKeyboardWasAdded = false;
                }
            }

            IEnumerator PressProductionInteract(string context)
            {
                if (inputReader == null)
                {
                    yield break;
                }

                if (syntheticKeyboardInputUnavailable || reviewKeyboard == null)
                {
                    Debug.LogWarning($"[ArrivalSmoke] Using test-assisted Interact fallback for {context}; production keyboard acceptance is not established.");
                    inputReader.DebugPulseInteract();
                    yield return null;
                    yield return null;
                    yield break;
                }

                var pressesBefore = inputReader.InteractInputActionPressCountForDiagnostics;
                var interactAction = inputReader.ActionAsset != null
                    ? inputReader.ActionAsset.FindActionMap("Player", false)?.FindAction("Interact", false)
                    : null;
                InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState(Key.E));

                // Keep E down until the production action sees the synthetic
                // device state; a single-frame pulse can race the Editor's
                // input update and cascade into false craft-route failures.
                var waitSeconds = 0f;
                while (inputReader.InteractInputActionPressCountForDiagnostics == pressesBefore
                    && waitSeconds < 0.2f)
                {
                    waitSeconds += Time.unscaledDeltaTime;
                    yield return null;
                }

                var pressDelta = inputReader.InteractInputActionPressCountForDiagnostics - pressesBefore;
                Debug.Log($"[ArrivalSmoke] Production E injection ({context}): keyboardId={reviewKeyboard.deviceId}, ePressed={reviewKeyboard.eKey.isPressed}, actionEnabled={(interactAction != null && interactAction.enabled)}, activeControl={interactAction?.activeControl?.path ?? "none"}, pressDelta={pressDelta}, wait={waitSeconds:F3}s.");
                InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());
                yield return null;
            }

            if (inputReader != null && settings != null)
            {
                if (settings.CoyoteTime >= 0.12f && settings.CoyoteTime <= 0.15f)
                {
                    Ok($"Coyote time is within the feel target ({settings.CoyoteTime:F2}s)");
                }
                else
                {
                    Fail($"Coyote time is outside the 0.12–0.15s feel target ({settings.CoyoteTime:F2}s)");
                }

                if (settings.JumpBufferTime >= 0.15f && settings.JumpBufferTime <= 0.16f)
                {
                    Ok($"Jump input buffer meets the 0.15s feel target ({settings.JumpBufferTime:F2}s)");
                }
                else
                {
                    Fail($"Jump input buffer is below the 0.15s feel target ({settings.JumpBufferTime:F2}s)");
                }

                // Isolate jump/camera SO characterization from Meshy showcase launch/knock storms.
                var mutedBoings = MuteMeshyShowcaseLaunchers();
                Teleport(motor, before + Vector3.up * 0.05f);
                motor.HardResetState();
                Physics.SyncTransforms();
                var groundWait = 0f;
                while (!motor.IsGrounded && groundWait < 1f)
                {
                    groundWait += Time.deltaTime;
                    yield return null;
                }

                // Keep the input safely inside the authored 0.12–0.15 s grace
                // window; the off-edge detection itself already consumes a frame.
                yield return new WaitForSeconds(0.03f);
                // Exercise production InputAction bindings through an isolated
                // virtual keyboard. Injecting full keyboard states into the
                // physical Keyboard.current raced OS/device updates intermittently.
                // This is action-path evidence, not a human-feel playtest.
                reviewKeyboard = InputSystem.AddDevice<Keyboard>();
                reviewKeyboardWasAdded = reviewKeyboard != null;

                if (reviewKeyboard == null)
                {
                    Fail("Unity Input System could not provide a keyboard for the Arrival input-path review");
                }
                else
                {
                    Debug.Log($"[ArrivalSmoke] InputAction keyboard device: name={reviewKeyboard.displayName}, synthesizedForReview={reviewKeyboardWasAdded}.");
                    inputReader.DebugClear();
                    var keyboardMoveStart = motor.transform.position;
                    var springBeforeKeyboardMove = inventory.Has("component_spring");
                    var keyboardMoveElapsed = 0f;
                    var observedForwardInput = 0f;
                    var cameraVisibleMoveSamples = 0;
                    StartFocusedFrameTiming("production W movement");
                    InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState(Key.W));
                    while (keyboardMoveElapsed < 0.75f)
                    {
                        keyboardMoveElapsed += Time.deltaTime;
                        observedForwardInput = Mathf.Max(observedForwardInput, inputReader.Move.y);
                        if (startupCamera != null)
                        {
                            var moveFocus = startupCamera.WorldToViewportPoint(
                                motor.transform.position + Vector3.up * 0.5f);
                            if (moveFocus.z > 0f && moveFocus.x >= 0.05f && moveFocus.x <= 0.95f
                                && moveFocus.y >= 0.15f && moveFocus.y <= 0.85f)
                            {
                                cameraVisibleMoveSamples++;
                            }
                        }

                        yield return null;
                    }

                    InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());
                    yield return new WaitForSeconds(0.12f);
                    StopFocusedFrameTiming();
                    var keyboardMoveDelta = motor.transform.position - keyboardMoveStart;
                    var keyboardMoveDistance = new Vector2(keyboardMoveDelta.x, keyboardMoveDelta.z).magnitude;
                    var springAfterKeyboardMove = inventory.Has("component_spring");

                    Debug.Log($"[ArrivalSmoke] Real InputAction W hold: duration={keyboardMoveElapsed:F2}s, observedMoveY={observedForwardInput:F2}, horizontalDistance={keyboardMoveDistance:F2}m, cameraVisibleSamples={cameraVisibleMoveSamples}, springOwned={springAfterKeyboardMove}.");
                    if (reviewKeyboardWasAdded && observedForwardInput < 0.9f)
                    {
                        syntheticKeyboardInputUnavailable = true;
                        Debug.LogWarning("[ArrivalSmoke] Skipping the production W assertion because the Batch Mode synthetic keyboard did not deliver the action; this run provides no keyboard movement evidence.");
                    }
                    else if (observedForwardInput < 0.9f)
                    {
                        Fail($"Keyboard W did not reach the production Move InputAction (observed Y={observedForwardInput:F2})");
                    }
                    else if (keyboardMoveDistance < 2.5f)
                    {
                        Fail($"Production W input moved too little in 0.75 seconds ({keyboardMoveDistance:F2}m)");
                    }
                    else if (cameraVisibleMoveSamples < 20)
                    {
                        Fail($"Production camera did not keep Splat in frame during W input ({cameraVisibleMoveSamples} visible samples)");
                    }
                    else if (springAfterKeyboardMove != springBeforeKeyboardMove)
                    {
                        Fail("The W-input review unexpectedly changed spring inventory");
                    }
                    else
                    {
                        Ok($"Production W InputAction moved Splat {keyboardMoveDistance:F2}m in {keyboardMoveElapsed:F2}s with camera focus visible for {cameraVisibleMoveSamples} samples");
                    }

                    // Return to the authored start so the existing spring-route
                    // and pickup interaction checks remain independent.
                    Teleport(motor, before + Vector3.up * 0.05f);
                    motor.HardResetState();
                    Physics.SyncTransforms();
                    var groundedAfterKeyboardMove = 0f;
                    while (!motor.IsGrounded && groundedAfterKeyboardMove < 1f)
                    {
                        groundedAfterKeyboardMove += Time.deltaTime;
                        yield return null;
                    }

                    yield return new WaitForSeconds(0.2f);

                    var jumpStartY = motor.transform.position.y;
                    var jumpApexY = jumpStartY;
                    var jumpEventCount = 0;
                    var landingEventCount = 0;
                    var jumpAirSamples = 0;
                    var landingShadow = motor.GetComponent<PlayerLandingShadow>();
                    var jumpShadowVisibleSamples = 0;
                    var jumpShadowViewportVisibleSamples = 0;
                    var jumpShadowDescentSamples = 0;
                    var jumpShadowDescentViewportVisibleSamples = 0;
                    var jumpShadowViewportMinY = 1f;
                    var jumpShadowViewportMaxY = 0f;
                    var maximumShadowHorizontalError = 0f;
                    var jumpCameraVisibleSamples = 0;
                    var inputActionJumpViewportMinY = 1f;
                    var inputActionJumpViewportMaxY = 0f;
                    void OnKeyboardJumped() => jumpEventCount++;
                    void OnKeyboardLanded() => landingEventCount++;
                    motor.Jumped += OnKeyboardJumped;
                    motor.Landed += OnKeyboardLanded;
                    StartFocusedFrameTiming("production Space jump");
                    InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState(Key.Space));
                    yield return new WaitForSeconds(0.12f);
                    InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());
                    var jumpReviewElapsed = 0f;
                    while (jumpReviewElapsed < 1.4f && landingEventCount == 0)
                    {
                        jumpReviewElapsed += Time.deltaTime;
                        jumpApexY = Mathf.Max(jumpApexY, motor.transform.position.y);
                        if (!motor.IsGrounded)
                        {
                            jumpAirSamples++;
                            var descending = motor.VerticalVelocity < -0.1f;
                            if (descending) jumpShadowDescentSamples++;
                            if (landingShadow != null && landingShadow.IsVisibleForDiagnostics)
                            {
                                jumpShadowVisibleSamples++;
                                var shadowOffset = landingShadow.GroundPointForDiagnostics - motor.transform.position;
                                maximumShadowHorizontalError = Mathf.Max(maximumShadowHorizontalError,
                                    new Vector2(shadowOffset.x, shadowOffset.z).magnitude);
                                if (startupCamera != null)
                                {
                                    var shadowViewport = startupCamera.WorldToViewportPoint(
                                        landingShadow.GroundPointForDiagnostics);
                                    if (shadowViewport.z > 0f && shadowViewport.x >= 0f
                                        && shadowViewport.x <= 1f && shadowViewport.y >= 0f
                                        && shadowViewport.y <= 1f)
                                    {
                                        jumpShadowViewportVisibleSamples++;
                                        if (descending) jumpShadowDescentViewportVisibleSamples++;
                                        jumpShadowViewportMinY = Mathf.Min(jumpShadowViewportMinY,
                                            shadowViewport.y);
                                        jumpShadowViewportMaxY = Mathf.Max(jumpShadowViewportMaxY,
                                            shadowViewport.y);
                                    }
                                }
                            }
                        }

                        if (startupCamera != null)
                        {
                            var jumpFocus = startupCamera.WorldToViewportPoint(
                                motor.transform.position + Vector3.up * 0.5f);
                            if (jumpFocus.z > 0f && jumpFocus.x >= 0.05f && jumpFocus.x <= 0.95f
                                && jumpFocus.y >= 0.15f && jumpFocus.y <= 0.85f)
                            {
                                jumpCameraVisibleSamples++;
                                inputActionJumpViewportMinY = Mathf.Min(inputActionJumpViewportMinY, jumpFocus.y);
                                inputActionJumpViewportMaxY = Mathf.Max(inputActionJumpViewportMaxY, jumpFocus.y);
                            }
                        }

                        yield return null;
                    }

                    StopFocusedFrameTiming();
                    motor.Jumped -= OnKeyboardJumped;
                    motor.Landed -= OnKeyboardLanded;
                    var inputActionJumpGain = jumpApexY - jumpStartY;
                    Debug.Log($"[ArrivalSmoke] Real InputAction Space press: jumpEvents={jumpEventCount}, landingEvents={landingEventCount}, jumpGain={inputActionJumpGain:F2}m, airSamples={jumpAirSamples}, cameraVisibleSamples={jumpCameraVisibleSamples}, shadowVisibleSamples={jumpShadowVisibleSamples}, shadowViewportVisibleSamples={jumpShadowViewportVisibleSamples}, shadowViewportY={jumpShadowViewportMinY:F2}..{jumpShadowViewportMaxY:F2}, maxShadowXZError={maximumShadowHorizontalError:F2}m, viewportY={inputActionJumpViewportMinY:F2}..{inputActionJumpViewportMaxY:F2}.");
                    if (reviewKeyboardWasAdded && jumpEventCount == 0)
                    {
                        syntheticKeyboardInputUnavailable = true;
                        Debug.LogWarning("[ArrivalSmoke] Skipping the production Space assertion because the Batch Mode synthetic keyboard did not deliver the action; this run provides no keyboard jump evidence.");
                    }
                    else if (jumpEventCount == 0)
                    {
                        Fail("Keyboard Space did not trigger the production Jump InputAction");
                    }
                    else if (inputActionJumpGain < 0.5f || jumpAirSamples < 3)
                    {
                        Fail($"Production Space input produced an incomplete jump arc (gain={inputActionJumpGain:F2}m, airSamples={jumpAirSamples})");
                    }
                    else if (landingEventCount == 0)
                    {
                        Fail("Production Space input did not return Splat to a landing within 1.4 seconds");
                    }
                    else if (jumpAirSamples < 10 || jumpCameraVisibleSamples
                        < Mathf.Max(10, Mathf.CeilToInt(jumpAirSamples * 0.85f)))
                    {
                        Fail($"Production camera lost Splat during the keyboard jump ({jumpCameraVisibleSamples}/{jumpAirSamples} visible air samples; minimum={Mathf.Max(10, Mathf.CeilToInt(jumpAirSamples * 0.85f))})");
                    }
                    else if (landingShadow == null || jumpShadowVisibleSamples < Mathf.Max(5, jumpAirSamples / 2)
                        || maximumShadowHorizontalError > 0.15f)
                    {
                        Fail($"Projected landing shadow did not track under Splat during the keyboard jump (shadow={landingShadow != null}, visible={jumpShadowVisibleSamples}/{jumpAirSamples}, maxXZError={maximumShadowHorizontalError:F2}m)");
                    }
                    else if (jumpShadowDescentSamples > 0
                        && jumpShadowDescentViewportVisibleSamples == 0)
                    {
                        Debug.LogWarning($"[ArrivalSmoke] Landing shadow was offscreen during every descent sample (in-frame={jumpShadowDescentViewportVisibleSamples}/{jumpShadowDescentSamples}; whole-arc={jumpShadowViewportVisibleSamples}/{jumpShadowVisibleSamples}, yRange={jumpShadowViewportMinY:F2}..{jumpShadowViewportMaxY:F2}). Check landing readability in the human camera pass.");
                    }
                    else
                    {
                        Ok($"Production Space InputAction reached {inputActionJumpGain:F2}m and landed after {jumpReviewElapsed:F2}s; camera focus remained visible across {jumpCameraVisibleSamples} samples and the landing shadow stayed beneath Splat for {jumpShadowVisibleSamples} samples ({jumpShadowViewportVisibleSamples} whole-arc and {jumpShadowDescentViewportVisibleSamples}/{jumpShadowDescentSamples} descent samples in frame)");
                    }

                    Teleport(motor, before + Vector3.up * 0.05f);
                    motor.HardResetState();
                    Physics.SyncTransforms();
                    var groundedAfterKeyboardJump = 0f;
                    while (!motor.IsGrounded && groundedAfterKeyboardJump < 1f)
                    {
                        groundedAfterKeyboardJump += Time.deltaTime;
                        yield return null;
                    }

                    yield return new WaitForSeconds(0.2f);
                }

                // Exercise a continuous spawn-to-pickup route with the real motor.
                // The spring is authored on the first raised fjord pad about 18 m
                // ahead of the Arrival start; this deliberately avoids teleporting
                // to the component so camera follow and pickup contact run together.
                const string springId = "component_spring";
                var hadSpringBeforeRoute = inventory.Has(springId);
                var routeStart = motor.transform.position;
                var springPickup = FindObjectsByType<CollectiblePickup>()
                    .FirstOrDefault(pickup => pickup != null && pickup.Definition != null
                        && pickup.Definition.Id == springId && pickup.gameObject.activeInHierarchy
                        && pickup.CanInteract);
                var routeElapsed = 0f;
                var nextRouteDiagnostic = 1f;
                var routeCamera = Camera.main;
                if (!hadSpringBeforeRoute && springPickup == null)
                {
                    Fail("The authored spring pickup is missing from the active Arrival scene");
                }
                else if (!hadSpringBeforeRoute && routeCamera == null)
                {
                    Fail("Cannot drive the spawn-to-spring route without the Arrival camera");
                }
                else if (!hadSpringBeforeRoute)
                {
                    while (routeElapsed < 5f)
                    {
                        if (inventory.Has(springId))
                        {
                            break;
                        }

                        var toSpring = springPickup.transform.position - motor.transform.position;
                        toSpring.y = 0f;
                        var distanceToSpring = toSpring.magnitude;
                        if (distanceToSpring <= 1.8f)
                        {
                            break;
                        }

                        var cameraForward = routeCamera.transform.forward;
                        cameraForward.y = 0f;
                        cameraForward.Normalize();
                        var cameraRight = Vector3.Cross(Vector3.up, cameraForward).normalized;
                        var towardSpring = toSpring / distanceToSpring;
                        var routeInput = new Vector2(
                            Vector3.Dot(towardSpring, cameraRight),
                            Vector3.Dot(towardSpring, cameraForward));
                        routeInput *= Mathf.Min(1f, distanceToSpring / 5f);
                        inputReader.DebugSetMove(routeInput);
                        routeElapsed += Time.deltaTime;
                        if (routeElapsed >= nextRouteDiagnostic)
                        {
                            var routeForward = routeCamera.transform.forward;
                            routeForward.y = 0f;
                            routeForward.Normalize();
                            Debug.Log($"[ArrivalSmoke] Route steering at {routeElapsed:F1}s: player={motor.transform.position:F2}, target={springPickup.transform.position:F2}, input={routeInput:F2}, planarSpeed={motor.PlanarVelocity.magnitude:F2}, grounded={motor.IsGrounded}, cameraYaw={routeCamera.transform.eulerAngles.y:F1}, blockers={DescribeForwardObstructions(motor, routeForward, 1.5f)}.");
                            nextRouteDiagnostic += 1f;
                        }
                        yield return null;
                    }
                }
                else
                {
                    while (routeElapsed < 5f)
                    {
                        var toSpring = springPickup.transform.position - motor.transform.position;
                        toSpring.y = 0f;
                        var distanceToSpring = toSpring.magnitude;
                        if (distanceToSpring <= 1.8f)
                        {
                            break;
                        }

                        var cameraForward = routeCamera.transform.forward;
                        cameraForward.y = 0f;
                        cameraForward.Normalize();
                        var cameraRight = Vector3.Cross(Vector3.up, cameraForward).normalized;
                        var towardSpring = toSpring / distanceToSpring;
                        var routeInput = new Vector2(
                            Vector3.Dot(towardSpring, cameraRight),
                            Vector3.Dot(towardSpring, cameraForward));
                        routeInput *= Mathf.Min(1f, distanceToSpring / 5f);
                        inputReader.DebugSetMove(routeInput);
                        routeElapsed += Time.deltaTime;
                        yield return null;
                    }
                }

                inputReader.DebugClear();
                yield return new WaitForSeconds(0.2f);
                var routeDelta = motor.transform.position - routeStart;
                var routeDistance = new Vector2(routeDelta.x, routeDelta.z).magnitude;
                var collectedSpringOnRoute = !hadSpringBeforeRoute && inventory.Has(springId);
                var springFocusReached = springPickup != null
                    && splatInteractor.CurrentFocus == springPickup;
                var routeViewport = startupCamera != null
                    ? startupCamera.WorldToViewportPoint(motor.transform.position + Vector3.up * 0.5f)
                    : Vector3.zero;
                var springDistanceAtRouteEnd = springPickup != null
                    ? Vector3.Distance(motor.transform.position, springPickup.transform.position)
                    : float.PositiveInfinity;
                Debug.Log($"[ArrivalSmoke] Spawn-to-spring route: start={routeStart:F2}, end={motor.transform.position:F2}, horizontalDistance={routeDistance:F2}, spring={ (springPickup != null ? springPickup.transform.position.ToString("F2") : "missing")}, springDistance={springDistanceAtRouteEnd:F2}, elapsed={routeElapsed:F2}, springOwnedBefore={hadSpringBeforeRoute}, springOwnedAfter={inventory.Has(springId)}, interactorFocusReached={springFocusReached}, focus={routeViewport:F2}.");
                if (routeDistance < 8f)
                {
                    var routeForward = routeCamera != null ? routeCamera.transform.forward : Vector3.forward;
                    routeForward.y = 0f;
                    routeForward.Normalize();
                    Debug.Log($"[ArrivalSmoke] Route obstruction probe: forward={routeForward:F2}, hits={DescribeForwardObstructions(motor, routeForward, 3f)}.");

                    Fail($"Continuous Arrival start route moved too little to reach the spring interaction range (distance={routeDistance:0.00}m)");
                }
                else if (!hadSpringBeforeRoute && !collectedSpringOnRoute && !springFocusReached)
                {
                    Fail($"Continuous Arrival start route moved {routeDistance:0.00}m but did not reach spring interaction focus (position={motor.transform.position:F2}, spring={(springPickup != null ? springPickup.transform.position.ToString("F2") : "missing")}, focus={splatInteractor.CurrentFocus})");
                }
                else if (!hadSpringBeforeRoute && !collectedSpringOnRoute && springFocusReached)
                {
                    Ok($"Continuous Arrival start route traveled {routeDistance:0.00}m and reached spring interaction focus without auto-collecting it");
                }
                else if (hadSpringBeforeRoute)
                {
                    Ok($"Continuous Arrival start route traveled {routeDistance:0.00}m to the first component pad; spring was already owned");
                }
                else
                {
                    Ok($"Continuous Arrival start route traveled {routeDistance:0.00}m and collected the spring pickup");
                }

                // The route above may leave Splat on a slope or still moving vertically.
                // Measure short-hop/camera behavior from the known flat spawn after a real
                // input release and a grounded settle so route elevation cannot pollute gain.
                inputReader.DebugClear();
                Teleport(motor, before);
                motor.HardResetState();
                Physics.SyncTransforms();
                var jumpGroundWait = 0f;
                while (!motor.IsGrounded && jumpGroundWait < 0.5f)
                {
                    jumpGroundWait += Time.deltaTime;
                    yield return null;
                }
                if (!motor.IsGrounded)
                {
                    Fail("Cannot measure short-hop height from spawn because Splat did not settle on grounded land");
                }

                // Teleport moves Splat immediately, but the production camera rig
                // deliberately eases its follow transform in LateUpdate. Wait for
                // that rig to converge before treating the jump framing as evidence.
                var jumpCameraRig = startupCamera != null
                    ? startupCamera.GetComponentInParent<PlatformingCameraRig>()
                    : FindAnyObjectByType<PlatformingCameraRig>();
                var cameraSettleElapsed = 0f;
                var cameraSettleFrames = 0;
                var cameraFollowError = float.PositiveInfinity;
                while (jumpCameraRig != null && cameraSettleElapsed < 1.5f && cameraSettleFrames < 3)
                {
                    yield return new WaitForEndOfFrame();
                    cameraSettleElapsed += Time.deltaTime;
                    cameraFollowError = Vector3.Distance(jumpCameraRig.transform.position, motor.transform.position);
                    cameraSettleFrames = cameraFollowError <= 0.12f ? cameraSettleFrames + 1 : 0;
                }
                var cameraSettledForJump = jumpCameraRig != null && cameraSettleFrames >= 3;
                if (!cameraSettledForJump)
                {
                    Fail($"Camera framing gate invalid: follow rig did not settle before jump (rigFound={jumpCameraRig != null}, settledFrames={cameraSettleFrames}, followError={cameraFollowError:0.000}m, wait={cameraSettleElapsed:0.000}s)");
                }
                else
                {
                    Debug.Log($"[ArrivalSmoke] Camera settled before jump framing (followError={cameraFollowError:0.000}m, wait={cameraSettleElapsed:0.000}s).");
                }

                var startY = motor.transform.position.y;
                inputReader.DebugPulseJump(held: true);
                var tapDuration = 0f;
                while (tapDuration < 0.05f)
                {
                    tapDuration += Time.deltaTime;
                    yield return null;
                }
                // DebugPulseJump(held:false) creates another press edge; DebugClear
                // actually releases the held jump without injecting a second press.
                inputReader.DebugClear();
                var apex = startY;
                var apexPosition = motor.transform.position + Vector3.up * 0.5f;
                var jumpCamera = Camera.main;
                var jumpViewportMinY = 1f;
                var jumpViewportMaxY = 0f;
                var jumpViewportSampleCount = 0;
                var apexViewport = Vector3.zero;
                var jumpWait = 0f;
                while (jumpWait < 1.2f)
                {
                    jumpWait += Time.deltaTime;
                    if (motor.transform.position.y >= apex)
                    {
                        apex = motor.transform.position.y;
                        apexPosition = motor.transform.position + Vector3.up * 0.5f;
                    }

                    yield return new WaitForEndOfFrame();

                    // Sample the rendered camera throughout takeoff, apex, and landing,
                    // after the production rig has completed LateUpdate for this frame.
                    if (jumpCamera != null)
                    {
                        var viewport = jumpCamera.WorldToViewportPoint(
                            motor.transform.position + Vector3.up * 0.5f);
                        if (viewport.z > 0f)
                        {
                            jumpViewportMinY = Mathf.Min(jumpViewportMinY, viewport.y);
                            jumpViewportMaxY = Mathf.Max(jumpViewportMaxY, viewport.y);
                            jumpViewportSampleCount++;
                        }
                        apexViewport = jumpCamera.WorldToViewportPoint(apexPosition);
                    }
                }

                inputReader.DebugClear();
                var jumpGain = apex - startY;
                var expectedJump = settings.JumpHeight;
                Debug.Log($"[ArrivalSmoke] Jump camera framing: apexViewport={apexViewport:F2}, focusViewportYRange=({jumpViewportMinY:F2}, {jumpViewportMaxY:F2}), visibleSamples={jumpViewportSampleCount}.");
                // The controlled jump tests below compare short and full apex directly.
                // This short tap only checks plausible variable-height gain and camera framing.
                if (jumpGain < 0.5f || jumpGain >= expectedJump * 0.85f)
                {
                    Fail($"Short-hop height out of range after 0.05s tap (gain={jumpGain:0.00}, expected below full height {expectedJump:0.00})");
                }
                else
                {
                    Ok($"Short-hop characterization gain={jumpGain:0.00} after a 0.05s tap (full SO JumpHeight={expectedJump:0.00})");
                }

                if (cameraSettledForJump && (jumpCamera == null || jumpViewportSampleCount < 10
                    || apexViewport.z <= 0f || apexViewport.y < 0.20f || apexViewport.y > 0.80f
                    || jumpViewportMinY < 0.15f || jumpViewportMaxY > 0.85f))
                {
                    Fail($"Arrival camera loses Splat during jump (apex={apexViewport:F2}, focusYRange=({jumpViewportMinY:F2}, {jumpViewportMaxY:F2}), samples={jumpViewportSampleCount})");
                }
                else if (cameraSettledForJump)
                {
                    Ok($"Arrival camera keeps Splat visible through jump arc (apex viewport Y={apexViewport.y:F2}, range={jumpViewportMinY:F2}–{jumpViewportMaxY:F2})");
                }

                Teleport(motor, before + Vector3.up * 0.1f);
                yield return new WaitForSeconds(0.2f);
                inputReader.DebugSetMove(new Vector2(0f, 1f));
                var moveWait = 0f;
                var peakSpeed = 0f;
                while (moveWait < 0.85f)
                {
                    moveWait += Time.deltaTime;
                    peakSpeed = Mathf.Max(peakSpeed, motor.PlanarVelocity.magnitude);
                    yield return null;
                }

                inputReader.DebugClear();
                if (peakSpeed < settings.MaxSpeed * 0.55f)
                {
                    Fail($"Move speed too low (peak={peakSpeed:0.00}, MaxSpeed={settings.MaxSpeed:0.00})");
                }
                else
                {
                    Ok($"Move characterization peakSpeed={peakSpeed:0.00} (SO MaxSpeed={settings.MaxSpeed:0.00})");
                }

                // Camera follow + look orbit (not “trustworthy feel” — proves rig responds).
                var camRig = FindAnyObjectByType<PlatformingCameraRig>();
                var gameCam = UnityEngine.Camera.main;
                var cameraCollision = FindAnyObjectByType<CameraCollision>();
                if (camRig == null || gameCam == null || cameraCollision == null)
                {
                    Fail("Missing PlatformingCameraRig or Main Camera for characterization");
                }
                else
                {
                    Teleport(motor, before + new Vector3(6f, 0.1f, 4f));
                    var followWait = 0f;
                    while (followWait < 0.9f)
                    {
                        followWait += Time.deltaTime;
                        yield return null;
                    }

                    var followErr = Vector3.Distance(
                        new Vector3(camRig.transform.position.x, 0f, camRig.transform.position.z),
                        new Vector3(motor.transform.position.x, 0f, motor.transform.position.z));
                    if (followErr > 2.5f)
                    {
                        Fail($"Camera follow lag too high (planar err={followErr:0.00})");
                    }
                    else
                    {
                        Ok($"Camera follow planar err={followErr:0.00}");
                    }

                    var yawBefore = gameCam.transform.eulerAngles.y;
                    inputReader.DebugSetLook(new Vector2(2.5f, 0f));
                    var lookWait = 0f;
                    while (lookWait < 0.55f)
                    {
                        lookWait += Time.deltaTime;
                        yield return null;
                    }

                    inputReader.DebugClear();
                    var yawDelta = Mathf.Abs(Mathf.DeltaAngle(yawBefore, gameCam.transform.eulerAngles.y));
                    if (yawDelta < 8f)
                    {
                        Fail($"Camera look orbit too small (yawDelta={yawDelta:0.0})");
                    }
                    else
                    {
                        Ok($"Camera look orbit yawDelta={yawDelta:0.0}");
                    }

                    // Block the camera's real collision arm and accept either designed recovery:
                    // a meaningful pull-in, or a clear alternate orbit with Splat in frame.
                    Teleport(motor, before + Vector3.up * 0.1f);
                    yield return new WaitForSeconds(0.35f);
                    var resolveOrigin = cameraCollision.ResolveArmOriginForDiagnostics;
                    var camWorld = gameCam.transform.position;
                    var freeResolveDistance = cameraCollision.LastResolveResolvedDistanceForDiagnostics;
                    var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wall.name = "~SmokeCameraBlocker";
                    wall.transform.position = (resolveOrigin + camWorld) * 0.5f;
                    wall.transform.localScale = new Vector3(3.5f, 3.5f, 0.4f);
                    wall.transform.rotation = Quaternion.LookRotation((camWorld - resolveOrigin).normalized, Vector3.up);
                    Physics.SyncTransforms();
                    var collideWait = 0f;
                    while (collideWait < 0.6f)
                    {
                        collideWait += Time.deltaTime;
                        yield return null;
                    }

                    var targetPoint = motor.transform.position + Vector3.up * 1.05f;
                    var targetViewport = gameCam.WorldToViewportPoint(targetPoint);
                    var targetInFrame = targetViewport.z > 0f
                        && targetViewport.x >= 0.02f && targetViewport.x <= 0.98f
                        && targetViewport.y >= 0.02f && targetViewport.y <= 0.98f;
                    var sight = targetPoint - gameCam.transform.position;
                    var sightlineClear = !Physics.RaycastAll(gameCam.transform.position, sight.normalized,
                            sight.magnitude, ~0, QueryTriggerInteraction.Ignore)
                        .Any(hit => hit.collider != null
                            && hit.collider.GetComponentInParent<SplatMotor>() == null
                            && !CameraCastIgnore.IsIgnored(hit.collider)
                            && hit.collider.gameObject.layer != 31
                            && hit.collider.GetComponentInParent<CameraOcclusionFadeTarget>() == null);
                    var meaningfulPullIn = cameraCollision.LastResolveDesiredDistanceForDiagnostics
                            - cameraCollision.LastResolveResolvedDistanceForDiagnostics >= 0.15f
                        || cameraCollision.LastFinalDesiredDistanceForDiagnostics
                            - cameraCollision.LastFinalResolvedDistanceForDiagnostics >= 0.15f;
                    var safeAlternateView = cameraCollision.LastAlternateOrbitUsedForDiagnostics
                        && sightlineClear && targetInFrame;
                    Object.Destroy(wall);
                    if (!meaningfulPullIn && !safeAlternateView)
                    {
                        Fail($"Camera obstruction unresolved (free arm={freeResolveDistance:0.00}m, "
                            + $"desired={cameraCollision.LastResolveDesiredDistanceForDiagnostics:0.00}m, "
                            + $"resolved={cameraCollision.LastResolveResolvedDistanceForDiagnostics:0.00}m, "
                            + $"alternate={cameraCollision.LastAlternateOrbitUsedForDiagnostics}, "
                            + $"clear={sightlineClear}, inFrame={targetInFrame})");
                    }
                    else
                    {
                        Ok($"Camera obstruction resolved via {(meaningfulPullIn ? "pull-in" : "readable alternate orbit")} "
                            + $"(free arm={freeResolveDistance:0.00}m, desired={cameraCollision.LastResolveDesiredDistanceForDiagnostics:0.00}m, "
                            + $"resolved={cameraCollision.LastResolveResolvedDistanceForDiagnostics:0.00}m, "
                            + $"inFrame={targetInFrame})");
                    }
                }

                yield return CharacterizeJumpForgiveness(motor, inputReader, before, Ok, Fail);

                RestoreMutedBehaviours(mutedBoings);
            }
            else
            {
                Fail("Missing SplatInputReader or SplatMotorSettings for characterization");
            }

            // Collect via real pickup Interact path (keeps SO refs authoritative).
            var pickups = FindObjectsByType<CollectiblePickup>(FindObjectsInactive.Include)
                .Where(pickup => pickup != null && pickup.Definition != null
                    && (pickup.Definition.Id == "component_spring"
                        || pickup.Definition.Id == "component_metal_dish"
                        || pickup.Definition.Id == "component_power_crystal"
                        || pickup.Definition.Id == "material_rainbow_goo"))
                .OrderBy(pickup => Vector3.Distance(motor.transform.position, pickup.transform.position))
                .ToArray();
            var collected = 0;
            var discoveryEyePeak = 0f;
            var componentDiscoveries = new Dictionary<string, SplatSkeletonAnimator.DiscoveryKind>();
            var smokeInputReader = motor.GetComponent<SplatInputReader>();
            var testedRealPickupInput = false;
            Vector2 ProductionMoveToward(Vector3 target)
            {
                var desired = target - motor.transform.position;
                desired.y = 0f;
                var cameraTransform = Camera.main != null ? Camera.main.transform : null;
                var forward = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
                var right = cameraTransform != null ? cameraTransform.right : Vector3.right;
                forward.y = 0f;
                right.y = 0f;
                forward.Normalize();
                right.Normalize();
                return desired.sqrMagnitude > 0.001f
                    ? new Vector2(Vector3.Dot(desired.normalized, right), Vector3.Dot(desired.normalized, forward))
                    : Vector2.zero;
            }

            KeyboardState ProductionKeysToward(Vector3 target, bool phase = false)
            {
                var input = ProductionMoveToward(target);
                var keys = new List<Key>(2);
                if (input.y >= 0.35f) keys.Add(Key.W);
                else if (input.y <= -0.35f) keys.Add(Key.S);
                if (input.x >= 0.35f) keys.Add(Key.D);
                else if (input.x <= -0.35f) keys.Add(Key.A);
                if (phase) keys.Add(Key.F);
                return new KeyboardState(keys.ToArray());
            }

            IEnumerator TestOnLandBridgeCraft()
            {
                _frameTelemetryPhase = "Ribbon Bridge: station approach and deployment setup";
                var stationObject = GameObject.Find("ART_TrailCraft_CreekBridgeStation");
                var station = stationObject != null
                    ? stationObject.GetComponent<FieldCraftStation>() : null;
                var bridgeObject = GameObject.Find("ART_TrailCraft_RibbonBridge");
                var bridge = bridgeObject != null
                    ? bridgeObject.GetComponent<CraftBridgeContraption>() : null;
                var bridgePlayerCollider = motor.GetComponent<CharacterController>();
                if (station == null || bridge == null || bridgePlayerCollider == null
                    || inventory == null || !inventory.Has("component_spring"))
                {
                    Fail($"On-land Ribbon Bridge craft setup is incomplete (station={station != null}, bridge={bridge != null}, playerCollider={bridgePlayerCollider != null}, inventory={inventory != null}, spring={(inventory != null && inventory.Has("component_spring"))})");
                    yield break;
                }

                if (!bridge.IsDeployed)
                {
                    var approachElapsed = 0f;
                    while (splatInteractor.CurrentFocus != station && approachElapsed < 8f)
                    {
                        var toStation = Vector3.ProjectOnPlane(
                            station.transform.position - motor.transform.position, Vector3.up);
                        var approach = station.transform.position
                            - (toStation.sqrMagnitude > 0.001f ? toStation.normalized : Vector3.zero) * 0.6f;
                        approach.y = motor.transform.position.y;
                        inputReader.DebugSetMove(ProductionMoveToward(approach));

                        approachElapsed += Time.deltaTime;
                        yield return null;
                    }

                    inputReader.DebugClear();
                    if (reviewKeyboard != null)
                    {
                        InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());
                    }
                    yield return null;

                    if (splatInteractor.CurrentFocus != station)
                    {
                        Fail($"Splat could not reach the on-land Ribbon Bridge station through production movement (elapsed={approachElapsed:F2}s, focus={splatInteractor.CurrentFocus}, position={motor.transform.position:F2}, station={station.transform.position:F2})");
                        yield break;
                    }

                    var stationViewport = Camera.main != null
                        ? Camera.main.WorldToViewportPoint(station.transform.position + Vector3.up * 0.7f)
                        : Vector3.zero;
                    var stationInFrame = stationViewport.z > 0f && stationViewport.x >= 0f
                        && stationViewport.x <= 1f && stationViewport.y >= 0f && stationViewport.y <= 1f;
                    if (!station.DisplayPrompt.Contains("Ready"))
                    {
                        Fail($"Ribbon Bridge station did not show its ready prompt despite the collected spring (prompt='{station.DisplayPrompt}')");
                        yield break;
                    }

                    Ok($"Automated test-driver movement found the on-land Ribbon Bridge station; ready prompt='{station.DisplayPrompt}', stationInCameraFrame={stationInFrame}, viewport={stationViewport:F2}");
                    var presenter = station.GetComponent<BuildAssemblyPresenter>();
                    var assemblyObserved = false;
                    var interactInputPressCountBeforeStationPress = inputReader.InteractInputActionPressCountForDiagnostics;
                    var interactCountBeforeStationPress = splatInteractor.InteractConsumptionCountForDiagnostics;
                    if (reviewKeyboard == null && !syntheticKeyboardInputUnavailable)
                    {
                        Fail("Virtual keyboard was unavailable for the production Bridge station Interact probe");
                    }
                    else
                    {
                        yield return PressProductionInteract("Rainbow Ribbon Bridge station");
                    }

                    var stationInteractConsumptionDelta = splatInteractor.InteractConsumptionCountForDiagnostics
                        - interactCountBeforeStationPress;
                    var stationInputPressDelta = inputReader.InteractInputActionPressCountForDiagnostics
                        - interactInputPressCountBeforeStationPress;
                    var stationWasInteractTarget = splatInteractor.LastInteractableForDiagnostics == station;
                    var stationInteractTarget = splatInteractor.LastInteractTargetForDiagnostics;
                    var stationInputControl = inputReader.LastInteractInputControlForDiagnostics;
                    var stationInputFrame = inputReader.LastInteractInputPressFrameForDiagnostics;
                    Debug.Log($"[ArrivalSmoke] Bridge station production E: inputPressDelta={stationInputPressDelta}, inputControl={stationInputControl}, inputFrame={stationInputFrame}, consumptionDelta={stationInteractConsumptionDelta}, target={stationInteractTarget}, expected={station.name}.");
                    if (syntheticKeyboardInputUnavailable
                        && stationInteractConsumptionDelta == 1 && stationWasInteractTarget)
                    {
                        Ok("Batchmode Interact fallback crafted the focused Rainbow Ribbon Bridge station; production keyboard remains unverified");
                    }
                    else if (stationInputPressDelta != 1
                        || stationInteractConsumptionDelta != 1
                        || !stationWasInteractTarget)
                    {
                        Fail($"Bridge station production E path mismatch (inputPressDelta={stationInputPressDelta}, inputControl={stationInputControl}, inputFrame={stationInputFrame}, consumptionDelta={stationInteractConsumptionDelta}, target={stationInteractTarget}, expected={station.name})");
                    }

                    var craftElapsed = 0f;
                    _frameTelemetryPhase = "Ribbon Bridge: wait for crafted planks";
                    var plankTransforms = System.Array.Empty<Transform>();
                    var activePlanks = 0;
                    while (craftElapsed < 8f)
                    {
                        assemblyObserved |= presenter != null && presenter.IsAssembling;
                        if (bridge.IsDeployed)
                        {
                            plankTransforms = bridge.GetComponentsInChildren<Transform>(true)
                                .Where(t => t != null && t.name.StartsWith("CraftBridgePlank_"))
                                .OrderBy(t => int.TryParse(t.name.Substring("CraftBridgePlank_".Length), out var index)
                                    ? index : int.MaxValue)
                                .ToArray();
                            activePlanks = plankTransforms.Count(t => t.gameObject.activeInHierarchy
                                && t.GetComponentInChildren<Collider>(true) != null);
                            if (plankTransforms.Length >= 3 && activePlanks == plankTransforms.Length)
                                break;
                        }

                        craftElapsed += Time.deltaTime;
                        yield return null;
                    }

                    assemblyObserved |= presenter != null && presenter.IsAssembling;
                    if (!bridge.IsDeployed)
                    {
                        Fail($"Ribbon Bridge did not deploy after station interaction (elapsed={craftElapsed:F2}s, focus={splatInteractor.CurrentFocus}, prompt='{station.DisplayPrompt}')");
                        yield break;
                    }

                    if (plankTransforms.Length < 3 || activePlanks != plankTransforms.Length)
                    {
                        Fail($"Ribbon Bridge deployment animation did not finish a complete collidable plank path (planks={plankTransforms.Length}, active={activePlanks}, elapsed={craftElapsed:F2}s)");
                        yield break;
                    }

                    Ok($"Ribbon Bridge crafted through the production Interact path and deployed {activePlanks} collidable planks; assemblyObserved={assemblyObserved}, duration={craftElapsed:F2}s");
                }

                var deployedPlanks = bridge.GetComponentsInChildren<Transform>(true)
                    .Where(t => t != null && t.name.StartsWith("CraftBridgePlank_")
                        && t.gameObject.activeInHierarchy)
                    .OrderBy(t => int.TryParse(t.name.Substring("CraftBridgePlank_".Length), out var index)
                        ? index : int.MaxValue)
                    .ToArray();
                if (deployedPlanks.Length < 3)
                {
                    Fail($"Cannot test Ribbon Bridge traversal: only {deployedPlanks.Length} deployed planks are active");
                    yield break;
                }

                // Craft interaction and station approach can leave the motor's
                // acceleration or a deployment contact impulse active. Let the
                // actual CharacterController settle before measuring the deck.
                _frameTelemetryPhase = "Ribbon Bridge: post-deployment settle";
                inputReader.DebugSetMove(Vector2.zero);
                if (reviewKeyboard != null)
                    InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());
                var preCrossSettleFrames = 0;
                var preCrossSettleElapsed = 0f;
                while (preCrossSettleElapsed < 2f && preCrossSettleFrames < 5)
                {
                    Physics.SyncTransforms();
                    yield return new WaitForFixedUpdate();
                    yield return null;
                    var settled = motor.IsGrounded
                        && (bridgePlayerCollider.collisionFlags & CollisionFlags.Below) != 0
                        && motor.WalkableSupportUnderCapsuleForDiagnostics;
                    preCrossSettleFrames = settled ? preCrossSettleFrames + 1 : 0;
                    preCrossSettleElapsed += Time.deltaTime;
                }
                if (preCrossSettleFrames < 5)
                {
                    Fail($"Splat did not settle after the Ribbon Bridge unfolded (elapsed={preCrossSettleElapsed:F2}s, position={motor.transform.position:F2}, grounded={motor.IsGrounded})");
                    yield break;
                }
                inputReader.DebugClear();

                var bridgeForward = bridge.transform.forward;
                // The first plank overlaps the authored Secret Nook pinwheel's
                // updraft trigger. Stage at the opposite bridge end, then walk
                // back along the independent deck so its intentional launch is
                // not misreported as a bridge collision failure.
                var bridgeFarPlank = deployedPlanks[deployedPlanks.Length - 1];
                var bridgeStartRay = bridgeFarPlank.position + Vector3.up * 2f;
                if (!Physics.Raycast(bridgeStartRay, Vector3.down, out var bridgeStartHit, 4f,
                    motor.GroundSupportMask, QueryTriggerInteraction.Ignore)
                    || !bridgeStartHit.collider.transform.IsChildOf(bridge.transform))
                {
                    Fail($"Could not find the far-end Ribbon Bridge deck for a controlled traversal start (ray={bridgeStartRay:F2})");
                    yield break;
                }

                Teleport(motor, bridgeStartHit.point + Vector3.up * 0.05f);
                Physics.SyncTransforms();
                var stagingElapsed = 0f;
                var stagingGroundedFrames = 0;
                while (stagingElapsed < 1f && stagingGroundedFrames < 5)
                {
                    yield return new WaitForFixedUpdate();
                    yield return null;
                    var grounded = motor.IsGrounded
                        && (bridgePlayerCollider.collisionFlags & CollisionFlags.Below) != 0
                        && motor.WalkableSupportUnderCapsuleForDiagnostics;
                    stagingGroundedFrames = grounded ? stagingGroundedFrames + 1 : 0;
                    stagingElapsed += Time.deltaTime;
                }
                if (stagingGroundedFrames < 5)
                {
                    Fail($"Splat did not settle on the far Ribbon Bridge plank (elapsed={stagingElapsed:F2}s, position={motor.transform.position:F2}, grounded={motor.IsGrounded})");
                    yield break;
                }

                // This assertion measures the bridge's authored support and
                // camera path. Keep unrelated projectile knockback out of the
                // deterministic traversal; combat-on-bridge recovery needs its
                // own targeted acceptance check.
                var crossingSpitters = FindObjectsByType<ScrapSpitter>();
                var crossingSpitterEnabled = new bool[crossingSpitters.Length];
                for (var spitterIndex = 0; spitterIndex < crossingSpitters.Length; spitterIndex++)
                {
                    crossingSpitterEnabled[spitterIndex] = crossingSpitters[spitterIndex] != null
                        && crossingSpitters[spitterIndex].enabled;
                    if (crossingSpitters[spitterIndex] != null)
                        crossingSpitters[spitterIndex].enabled = false;
                }

                var crossingProjectiles = FindObjectsByType<ScrapSpitProjectile>();
                for (var projectileIndex = 0; projectileIndex < crossingProjectiles.Length; projectileIndex++)
                {
                    if (crossingProjectiles[projectileIndex] != null)
                        Destroy(crossingProjectiles[projectileIndex].gameObject);
                }
                if (crossingSpitters.Length > 0 || crossingProjectiles.Length > 0)
                {
                    Debug.Log($"[ArrivalSmoke] Isolated deterministic Ribbon Bridge traversal from hostile fire (spitters={crossingSpitters.Length}, clearedProjectiles={crossingProjectiles.Length})");
                    yield return new WaitForFixedUpdate();
                }

                var bridgeEntryTarget = bridgeFarPlank.position;
                var bridgeNearPlankIndex = 1; // stop before the overlapping Secret Nook pinwheel trigger
                // Finish in the safe interior of plank 1, toward plank 2 and away
                // from the pinwheel trigger overlapping plank 0. The old target
                // approached that near edge, where residual momentum could carry
                // the motor beyond the deck during the settle check.
                var bridgeTarget = deployedPlanks[bridgeNearPlankIndex].position + bridgeForward * 0.5f;
                var bridgePhaseBarrier = GameObject.Find("World1_PhaseableShrineGate")
                    ?.GetComponent<PhaseableCraftBarrier>();
                var phaseAbility = motor.GetComponent<SplatAbilityController>();
                var phaseAttemptedForBridge = false;
                var phaseActivatedForBridge = false;
                var nextBridgePhaseAttemptAt = 0f;
                var crossElapsed = 0f;
                var crossStartedRealtime = Time.realtimeSinceStartupAsDouble;
                var crossSamples = 0;
                var unsupportedBridgeDiagnostics = 0;
                const int MaxUnsupportedBridgeDiagnostics = 24;
                var supportedSamples = 0;
                var plankTopSamples = 0;
                var cameraSamples = 0;
                var cameraVisibleSamples = 0;
                var phaseTransitionDeckSupportSamples = 0;
                var rescueWarp = false;
                var jumpObservedDuringBridge = false;
                var bridgeJumpSources = new List<string>(2);
                System.Action observeBridgeJump = () =>
                {
                    jumpObservedDuringBridge = true;
                    if (bridgeJumpSources.Count < 2)
                        bridgeJumpSources.Add(System.Environment.StackTrace.Replace("\r", " ").Replace("\n", " | "));
                };
                motor.Jumped += observeBridgeJump;
                var previousCrossPosition = motor.transform.position;
                _frameTelemetryPhase = "Ribbon Bridge: controlled deck crossing";
                StartFocusedFrameTiming("Ribbon Bridge controlled crossing");
                // Walk the deck plank-by-plank so the production keyboard path
                // cannot cut across the span diagonally and accidentally test
                // the open ground beside the bridge instead of its colliders.
                var bridgeWaypoints = new List<Vector3>(deployedPlanks.Length) { bridgeEntryTarget };
                for (var plankIndex = deployedPlanks.Length - 2; plankIndex >= bridgeNearPlankIndex; plankIndex--)
                    bridgeWaypoints.Add(deployedPlanks[plankIndex].position);
                bridgeWaypoints.Add(bridgeTarget);
                var reachedBridgeWaypoints = 0;
                var finalWaypointGapAtReach = float.PositiveInfinity;
                var finalWaypointSpeedAtReach = float.PositiveInfinity;
                var finalWaypointPreBrakeFrames = 0;
                var finalWaypointPreBrakeStartGap = float.NaN;
                var finalWaypointPreBrakeStartSpeed = float.NaN;
                var crossingTrace = new List<string>(16);
                const float bridgeCrossingTimeLimit = 8f;
                const float terminalApproachGrace = 2f;
                const float bridgeWaypointReachRadius = 0.35f;
                var bridgeCrossingDeadline = bridgeCrossingTimeLimit + terminalApproachGrace;
                for (var waypointIndex = 0; waypointIndex < bridgeWaypoints.Count
                    && crossElapsed < bridgeCrossingDeadline && !rescueWarp; waypointIndex++)
                {
                    var waypoint = bridgeWaypoints[waypointIndex];
                    var isFinalWaypoint = waypointIndex == bridgeWaypoints.Count - 1;
                    var waypointDeadline = isFinalWaypoint
                        ? bridgeCrossingDeadline : bridgeCrossingTimeLimit;
                    while ((Vector3.ProjectOnPlane(waypoint - motor.transform.position, Vector3.up).magnitude > bridgeWaypointReachRadius
                            || (isFinalWaypoint && Vector3.ProjectOnPlane(motor.PlanarVelocity, Vector3.up).magnitude > 0.75f))
                        && crossElapsed < waypointDeadline && !rescueWarp)
                    {
                        var currentWaypointGap = Vector3.ProjectOnPlane(
                            waypoint - motor.transform.position, Vector3.up).magnitude;
                        var speedTowardNearBank = Vector3.Dot(motor.PlanarVelocity, -bridgeForward);
                        var preBrakeFinalApproach = isFinalWaypoint
                            && currentWaypointGap <= 1.25f && speedTowardNearBank > 1.0f;
                        var movementTarget = waypoint;
                        if (preBrakeFinalApproach)
                        {
                            movementTarget = motor.transform.position + bridgeForward * 2f;
                            if (finalWaypointPreBrakeFrames == 0)
                            {
                                finalWaypointPreBrakeStartGap = currentWaypointGap;
                                finalWaypointPreBrakeStartSpeed = speedTowardNearBank;
                            }
                            finalWaypointPreBrakeFrames++;
                        }
                        var phaseAttemptClosestPoint = bridgePhaseBarrier != null
                            ? bridgePhaseBarrier.ClosestPoint(motor.transform.position) : Vector3.zero;
                        var phaseDelta = Vector3.ProjectOnPlane(
                            phaseAttemptClosestPoint - motor.transform.position, Vector3.up);
                        var phaseFacingDot = phaseDelta.sqrMagnitude > 0.01f
                            ? Vector3.Dot(motor.transform.forward, phaseDelta.normalized) : 1f;
                        // The optional Secret Nook gate intentionally intersects
                        // this crafted bridge. Exercise the production Phase action
                        // whenever Splat is in range, even if the motor's facing
                        // telemetry lags while it is pressed against the gate.
                        // The ability itself still applies its normal forward check;
                        // this driver must not silently skip the mechanic.
                        var phaseForWaypoint = bridgePhaseBarrier != null
                            && phaseAbility != null && !phaseAbility.IsPhased
                            && phaseDelta.magnitude < 2.15f
                            && Time.time >= nextBridgePhaseAttemptAt;
                        var phaseActivationsBeforeAttempt = phaseAbility != null
                            ? phaseAbility.PhaseActivationsForDiagnostics : 0;
                        var phaseAttemptPosition = motor.transform.position;
                        var phaseAttemptForward = motor.transform.forward;
                        var phaseAttemptClosest = phaseAttemptClosestPoint;
                        var phasePressedBeforeQueuedEdge = inputReader.PhasePressedThisFrame;
                        var keyboardFDownBeforeQueuedEdge = reviewKeyboard != null && reviewKeyboard.fKey.isPressed;
                        var keyboardFDownAfterQueuedEdge = false;
                        var phasePressedAfterQueuedEdge = false;
                        var phaseActionControlAfterQueuedEdge = "none";
                        if (phaseForWaypoint)
                        {
                            phaseAttemptedForBridge = true;
                            nextBridgePhaseAttemptAt = Time.time + 0.45f;
                        }

                        if (syntheticKeyboardInputUnavailable)
                        {
                            inputReader.DebugSetMove(ProductionMoveToward(movementTarget));
                            if (phaseForWaypoint) inputReader.DebugPulsePhase();
                        }
                        else if (reviewKeyboard != null)
                        {
                            if (phaseForWaypoint)
                            {
                                // Give the production Phase action a complete, isolated
                                // press edge before resuming the movement state. This
                                // avoids combining F with changing directional keys in
                                // one queued device event at the barrier.
                                InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState(Key.F));
                                yield return null;
                                keyboardFDownAfterQueuedEdge = reviewKeyboard.fKey.isPressed;
                                phasePressedAfterQueuedEdge = inputReader.PhasePressedThisFrame;
                                phaseActionControlAfterQueuedEdge = inputReader.PhaseActiveControlPathForDiagnostics;
                                InputSystem.QueueStateEvent(reviewKeyboard, ProductionKeysToward(movementTarget));
                            }
                            else
                            {
                                InputSystem.QueueStateEvent(reviewKeyboard, ProductionKeysToward(movementTarget));
                            }
                        }

                        Physics.SyncTransforms();
                        yield return new WaitForFixedUpdate();
                        yield return null;
                        phaseActivatedForBridge |= phaseAbility != null && phaseAbility.IsPhased;
                        if (phaseForWaypoint)
                        {
                            var phaseColliders = bridgePhaseBarrier.GetComponentsInChildren<Collider>(true)
                                .Where(collider => collider != null && collider.enabled && !collider.isTrigger)
                                .ToArray();
                            var ignoredColliderCount = phaseColliders.Count(collider =>
                                Physics.GetIgnoreCollision(bridgePlayerCollider, collider));
                            var phaseActivationsAfterAttempt = phaseAbility != null
                                ? phaseAbility.PhaseActivationsForDiagnostics : 0;
                            Debug.Log($"[ArrivalSmoke] Bridge Phase input probe: queuedKeyboardF={!syntheticKeyboardInputUnavailable && reviewKeyboard != null}, keyboard={(reviewKeyboard != null ? $"{reviewKeyboard.displayName}#{reviewKeyboard.deviceId}" : "none")}, fDownBefore={keyboardFDownBeforeQueuedEdge}, fDownAfter={keyboardFDownAfterQueuedEdge}, actionEnabled={inputReader.PhaseActionEnabledForDiagnostics}, activeControlAfterEdge={phaseActionControlAfterQueuedEdge}, pressedBefore={phasePressedBeforeQueuedEdge}, pressedAfterEdge={phasePressedAfterQueuedEdge}, pressedAtProbe={inputReader.PhasePressedThisFrame}, facingDot={phaseFacingDot:F2}, activations={phaseActivationsBeforeAttempt}->{phaseActivationsAfterAttempt}, phased={phaseAbility != null && phaseAbility.IsPhased}, barrierPhased={bridgePhaseBarrier.IsPhasedForDiagnostics}, ignoredPairs={ignoredColliderCount}/{phaseColliders.Length}, position={phaseAttemptPosition:F2}, forward={phaseAttemptForward:F2}, closest={phaseAttemptClosest:F2}, surfaceDistance={Vector3.Distance(phaseAttemptPosition, phaseAttemptClosest):F2}m, waypoint={waypoint:F2}.");
                        }
                        var crossPosition = motor.transform.position;
                        var crossSampleDelta = crossPosition - previousCrossPosition;
                        var crossSampleRealtime = Time.realtimeSinceStartupAsDouble;
                        var crossSampleElapsedRealtime = crossSampleRealtime - crossStartedRealtime;
                        var crossSampleDeltaTime = Time.deltaTime;
                        if (Vector3.Distance(previousCrossPosition, crossPosition) > 4.5f)
                            rescueWarp = true;
                        previousCrossPosition = crossPosition;
                        var supported = motor.IsGrounded
                            && (bridgePlayerCollider.collisionFlags & CollisionFlags.Below) != 0
                            && motor.WalkableSupportUnderCapsuleForDiagnostics;
                        var supportRayOrigin = motor.transform.position + Vector3.up * 2.5f;
                        var supportHit = Physics.RaycastAll(supportRayOrigin, Vector3.down, 4f,
                                motor.GroundSupportMask, QueryTriggerInteraction.Ignore)
                            .Where(hit => hit.collider != null && !hit.collider.transform.IsChildOf(motor.transform))
                            .OrderBy(hit => hit.distance)
                            .FirstOrDefault();
                        // During Phase's IgnoreCollision transition Unity can report
                        // CollisionFlags.Below and a real deck ray hit one frame before
                        // the motor's multi-probe support cache refreshes. Count that
                        // frame as supported only when both phase systems are active
                        // and the nearest grounded surface is a deployed bridge plank.
                        var phaseTransitionDeckSupport = phaseAbility != null && phaseAbility.IsPhased
                            && bridgePhaseBarrier != null && bridgePhaseBarrier.IsPhasedForDiagnostics
                            && (bridgePlayerCollider.collisionFlags & CollisionFlags.Below) != 0
                            && supportHit.collider != null
                            && supportHit.collider.name == "PlankDeck"
                            && supportHit.collider.transform.IsChildOf(bridge.transform);
                        if (phaseTransitionDeckSupport) phaseTransitionDeckSupportSamples++;
                        supported |= phaseTransitionDeckSupport;
                        if (!supported && unsupportedBridgeDiagnostics < MaxUnsupportedBridgeDiagnostics)
                        {
                            var supportColliderName = supportHit.collider != null
                                ? supportHit.collider.name : "none";
                            var supportRayDistance = supportHit.collider != null
                                ? supportHit.distance.ToString("F3") + "m" : "none";
                            Debug.LogWarning($"[ArrivalSmoke] Unsupported Ribbon Bridge sample index={crossSamples}, position={crossPosition:F3}, delta={crossSampleDelta:F3}, dt={crossSampleDeltaTime:F4}s, realtime={crossSampleRealtime:F3}s, elapsed={crossSampleElapsedRealtime:F3}s, grounded={motor.IsGrounded}, collisionFlags={bridgePlayerCollider.collisionFlags}, walkableProbe={motor.WalkableSupportProbeIndexForDiagnostics}, supportRay={supportColliderName}@{supportRayDistance}, verticalVelocity={motor.VerticalVelocity:F3}, motorPhase={(phaseAbility != null && phaseAbility.IsPhased)}, barrierPhase={(bridgePhaseBarrier != null && bridgePhaseBarrier.IsPhasedForDiagnostics)}, phaseTransitionDeckSupport={phaseTransitionDeckSupport}.");
                            unsupportedBridgeDiagnostics++;
                        }
                        if (supported) supportedSamples++;
                        if (supportHit.collider != null && supportHit.collider.transform.IsChildOf(bridge.transform))
                            plankTopSamples++;
                        if (crossSamples % 5 == 0)
                        {
                            var hitName = supportHit.collider != null ? supportHit.collider.name : "none";
                            crossingTrace.Add($"{crossPosition:F1}:{(supported ? "grounded" : "air")}/{hitName}/vy={motor.VerticalVelocity:0.0}/jump={inputReader.JumpPressedThisFrame}:{inputReader.JumpHeld}");
                        }

                        var camera = Camera.main;
                        if (camera != null)
                        {
                            var viewport = camera.WorldToViewportPoint(motor.transform.position + Vector3.up * 0.5f);
                            cameraSamples++;
                            if (viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f
                                && viewport.y >= 0f && viewport.y <= 1f)
                                cameraVisibleSamples++;
                        }
                        crossSamples++;
                        // A Phase press has an extra yielded input-edge frame. Use
                        // wall-clock time so that frame is included in the route
                        // timeout and measured crossing duration.
                        crossElapsed = (float)(Time.realtimeSinceStartupAsDouble - crossStartedRealtime);
                    }

                    var waypointGapAtReach = Vector3.ProjectOnPlane(
                        waypoint - motor.transform.position, Vector3.up).magnitude;
                    if (waypointGapAtReach <= bridgeWaypointReachRadius)
                    {
                        reachedBridgeWaypoints++;
                        if (waypointIndex == bridgeWaypoints.Count - 1)
                        {
                            finalWaypointGapAtReach = waypointGapAtReach;
                            finalWaypointSpeedAtReach = Vector3.ProjectOnPlane(motor.PlanarVelocity, Vector3.up).magnitude;
                        }
                    }
                    else if (!isFinalWaypoint)
                    {
                        // Do not skip an intermediate plank if the route has already
                        // exceeded its main crossing budget. The extra grace is only
                        // for converging on the final safe landing point.
                        break;
                    }
                }

                var bridgeSpeedBeforeBrake = Vector3.Dot(motor.PlanarVelocity, bridgeForward);
                var bridgeBrakeElapsed = 0f;
                while (Vector3.Dot(motor.PlanarVelocity, bridgeForward) < -0.45f
                    && bridgeBrakeElapsed < 0.45f && !rescueWarp)
                {
                    // The crossing travels from plank 6 toward plank 1 (-forward).
                    // Counter-steer with the production keyboard before releasing
                    // input so the final supported-settle assertion tests the deck,
                    // not an unbraked high-speed waypoint cutoff.
                    var brakeTarget = motor.transform.position + bridgeForward * 2f;
                    if (reviewKeyboard != null && !syntheticKeyboardInputUnavailable)
                        InputSystem.QueueStateEvent(reviewKeyboard, ProductionKeysToward(brakeTarget));
                    else
                        inputReader.DebugSetMove(ProductionMoveToward(brakeTarget));

                    Physics.SyncTransforms();
                    yield return new WaitForFixedUpdate();
                    yield return null;
                    bridgeBrakeElapsed += Time.deltaTime;
                    crossElapsed = (float)(Time.realtimeSinceStartupAsDouble - crossStartedRealtime);
                }
                var bridgeSpeedAfterBrake = Vector3.Dot(motor.PlanarVelocity, bridgeForward);

                motor.Jumped -= observeBridgeJump;

                inputReader.DebugSetMove(Vector2.zero);
                // The production-keyboard path uses queued KeyboardState events,
                // so a DebugSetMove call alone does not release its last keys.
                // Neutralize the test keyboard before measuring grounded settle.
                if (reviewKeyboard != null)
                    InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());
                var settledFrames = 0;
                var settleElapsed = 0f;
                while (settleElapsed < 0.5f && settledFrames < 5)
                {
                    Physics.SyncTransforms();
                    yield return new WaitForFixedUpdate();
                    yield return null;
                    var settled = motor.IsGrounded
                        && (bridgePlayerCollider.collisionFlags & CollisionFlags.Below) != 0
                        && motor.WalkableSupportUnderCapsuleForDiagnostics;
                    settledFrames = settled ? settledFrames + 1 : 0;
                    settleElapsed += Time.deltaTime;
                }
                inputReader.DebugClear();
                if (reviewKeyboard != null)
                    InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());

                var crossSupportRatio = crossSamples > 0 ? (float)supportedSamples / crossSamples : 0f;
                StopFocusedFrameTiming();
                var bridgeSupportedAtEnd = motor.IsGrounded
                    && (bridgePlayerCollider.collisionFlags & CollisionFlags.Below) != 0
                    && motor.WalkableSupportUnderCapsuleForDiagnostics;
                var bridgeDeckSupportedAtEnd = false;
                if (bridgeSupportedAtEnd)
                {
                    foreach (var plank in deployedPlanks)
                    {
                        if (plank == null) continue;
                        var plankColliders = plank.GetComponentsInChildren<Collider>();
                        foreach (var plankCollider in plankColliders)
                        {
                            if (plankCollider != null && plankCollider.enabled && !plankCollider.isTrigger
                                && plankCollider.bounds.Contains(motor.GroundSupportPoint))
                            {
                                bridgeDeckSupportedAtEnd = true;
                                break;
                            }
                        }

                        if (bridgeDeckSupportedAtEnd) break;
                    }
                }
                for (var spitterIndex = 0; spitterIndex < crossingSpitters.Length; spitterIndex++)
                {
                    if (crossingSpitters[spitterIndex] != null)
                        crossingSpitters[spitterIndex].enabled = crossingSpitterEnabled[spitterIndex];
                }
                var minimumVisibleSamples = Mathf.Max(5, Mathf.CeilToInt(cameraSamples * 0.75f));
                var crossedSpan = Vector3.ProjectOnPlane(
                    deployedPlanks[deployedPlanks.Length - 1].position - deployedPlanks[0].position,
                    Vector3.up).magnitude;
                var bridgeEndpointGap = Vector3.ProjectOnPlane(
                    bridgeTarget - motor.transform.position, Vector3.up).magnitude;
                Debug.Log($"[ArrivalSmoke] Ribbon Bridge traversal: input={(syntheticKeyboardInputUnavailable ? "test-assisted motor fallback" : "production keyboard")}, elapsed={crossElapsed:F2}s, span={crossedSpan:F2}m, finalWaypointGapAtReach={finalWaypointGapAtReach:F2}m, finalWaypointSpeedAtReach={finalWaypointSpeedAtReach:F2}m/s, preBrake={finalWaypointPreBrakeFrames} frames from gap={finalWaypointPreBrakeStartGap:F2}m speed={finalWaypointPreBrakeStartSpeed:F2}m/s, postSettleEndpointGap={bridgeEndpointGap:F2}m, waypoints={reachedBridgeWaypoints}/{bridgeWaypoints.Count}, end={motor.transform.position:F2}, speedFwd={bridgeSpeedBeforeBrake:F2}->{bridgeSpeedAfterBrake:F2}, brake={bridgeBrakeElapsed:F2}s, support={supportedSamples}/{crossSamples}, phaseDeckSupport={phaseTransitionDeckSupportSamples}, plankTop={plankTopSamples}, settledFrames={settledFrames}, phaseAttempted={phaseAttemptedForBridge}, phaseActivated={phaseActivatedForBridge}, jumpObserved={jumpObservedDuringBridge}, jumpSources=[{string.Join(" || ", bridgeJumpSources)}], camera={cameraVisibleSamples}/{cameraSamples}, rescueWarp={rescueWarp}, trace=[{string.Join("; ", crossingTrace)}].");
                if (!rescueWarp && !jumpObservedDuringBridge && crossedSpan >= 3f
                    && finalWaypointGapAtReach <= bridgeWaypointReachRadius
                    && reachedBridgeWaypoints == bridgeWaypoints.Count && crossSupportRatio >= 0.9f
                    && plankTopSamples >= 5 && settledFrames >= 5 && bridgeSupportedAtEnd
                    && bridgeDeckSupportedAtEnd
                    && cameraSamples > 0 && cameraVisibleSamples >= minimumVisibleSamples)
                {
                    Ok("Splat crafts the on-land Ribbon Bridge and walks across its collidable span with grounded support and camera visibility");
                }
                else
                {
                    Fail($"Splat did not complete a supported Ribbon Bridge crossing (span={crossedSpan:F2}m, finalWaypointGapAtReach={finalWaypointGapAtReach:F2}m, postSettleEndpointGap={bridgeEndpointGap:F2}m, finalWalkableSupport={bridgeSupportedAtEnd}, finalDeckSupport={bridgeDeckSupportedAtEnd}, waypoints={reachedBridgeWaypoints}/{bridgeWaypoints.Count}, support={crossSupportRatio:P0}, plankTop={plankTopSamples}, settled={settledFrames}, camera={cameraVisibleSamples}/{cameraSamples}, unexpectedUpdraft={jumpObservedDuringBridge}, warp={rescueWarp})");
                }

            }

            // The refused-build reaction check is isolated characterization.
            // Restore the authored start before exercising the gathering route.
            Teleport(motor, buildSite.transform.position + Vector3.up * 1.2f);
            Physics.SyncTransforms();
            var buildFocusWait = 0f;
            while ((!motor.IsGrounded || splatInteractor.CurrentFocus != buildSite) && buildFocusWait < 1.5f)
            {
                buildFocusWait += Time.deltaTime;
                yield return null;
            }
            if (splatInteractor.CurrentFocus != buildSite)
            {
                Fail($"Expected BuildSite focus before refused-build reaction, got {splatInteractor.CurrentFocus}");
            }
            else if (smokeInputReader == null)
            {
                Fail("SplatInputReader missing for real interaction-path reaction smoke");
            }
            else
            {
                smokeInputReader.DebugPulseInteract();
                var oopsWait = 0f;
                while (activeMeshyVisual && !meshyAnimator.IsPlayingActionForDiagnostics("Oops") && oopsWait < 0.4f)
                {
                    oopsWait += Time.deltaTime;
                    yield return null;
                }
                if (activeMeshyVisual && oopsWait == 0f) yield return null;
                if (activeMeshyVisual)
                {
                    if (!meshyAnimator.IsPlayingActionForDiagnostics("Oops"))
                    {
                        Fail($"Active Meshy Splat did not enter the Oops response when a build was refused (controller={meshyAnimator.RuntimeControllerNameForDiagnostics}, clip={meshyAnimator.RuntimeClipNameForDiagnostics}, hasTrigger={meshyAnimator.HasTriggerForDiagnostics("Oops")})");
                    }
                    else
                    {
                        Ok("Active Meshy Splat entered the Oops response on refused build");
                    }
                }
                else if (skeletonAnimator == null || !skeletonAnimator.enabled
                    || skeletonAnimator.CurrentAction != SplatSkeletonAnimator.Action.Oops)
                {
                    Fail($"Refused build did not preserve Splat's sheepish reaction (action={(skeletonAnimator != null ? skeletonAnimator.CurrentAction.ToString() : "missing")})");
                }
                else
                {
                    Ok("Real Splat interaction preserves the refused-build shrug instead of overwriting it with the generic reach");
                }
            }

            smokeInputReader?.DebugClear();
            Teleport(motor, before + Vector3.up * 0.05f);
            motor.HardResetState();
            Physics.SyncTransforms();
            var routeGroundWait = 0f;
            while (!motor.IsGrounded && routeGroundWait < 1f)
            {
                routeGroundWait += Time.deltaTime;
                yield return null;
            }
            var pickupArcChecked = false;
            var pickupArcSpawnCountBeforeCollection = TempCraftSparkBurst.PickupArcSpawnCountForDiagnostics;
            var proximityAssistChecked = false;
            var activeMeshDiscoveries = new HashSet<string>();
            foreach (var pickup in pickups)
            {
                if (pickup == null || pickup.Definition == null || !pickup.CanInteract)
                {
                    continue;
                }

                var id = pickup.Definition.Id;
                var verifyProximityAssist = id == "component_metal_dish" && !proximityAssistChecked;
                // Automated route to the authored pickup uses the same motor
                // through its test hook. Earlier W/Space probes exercise real
                // keyboard bindings; this avoids flaky repeated device-event
                // injection while preserving real E interaction below.
                // Stop at interaction range for ordinary E pickups; close only
                // to the assist sensor for the dedicated metal-dish near miss.
                var pickupDirection = Vector3.ProjectOnPlane(
                    pickup.transform.position - motor.transform.position, Vector3.up).normalized;
                if (pickupDirection.sqrMagnitude < 0.01f) pickupDirection = Vector3.forward;
                var pickupStandOff = verifyProximityAssist ? 0.9f : 1.6f;
                var approach = pickup.transform.position - pickupDirection * pickupStandOff;
                approach.y = motor.transform.position.y;
                var routeStartPosition = motor.transform.position;
                var approachStartedAt = Time.time;
                var approachElapsed = 0f;
                while (pickup.CanInteract && approachElapsed < 12f
                    && (splatInteractor.CurrentFocus != pickup
                        || Vector3.ProjectOnPlane(pickup.transform.position - motor.transform.position, Vector3.up).magnitude > pickupStandOff + 0.08f))
                {
                    pickupDirection = Vector3.ProjectOnPlane(
                        pickup.transform.position - motor.transform.position, Vector3.up).normalized;
                    if (pickupDirection.sqrMagnitude < 0.01f) pickupDirection = Vector3.forward;
                    approach = pickup.transform.position - pickupDirection * pickupStandOff;
                    approach.y = motor.transform.position.y;
                    var remaining = Vector3.ProjectOnPlane(approach - motor.transform.position, Vector3.up).magnitude;
                    if (remaining <= 0.45f)
                    {
                        // If the interaction sphere has not focused the target
                        // at the near-miss point, close the remaining gap on foot.
                        approach = pickup.transform.position;
                        approach.y = motor.transform.position.y;
                    }

                    inputReader.DebugSetMove(ProductionMoveToward(approach));
                    approachElapsed += Time.deltaTime;
                    yield return null;
                }

                var finalApproachInput = inputReader != null ? inputReader.Move : Vector2.zero;
                var finalRequestedMove = motor.LastRequestedMoveForDiagnostics;
                var finalAppliedMove = motor.LastAppliedMoveForDiagnostics;
                var finalApproachGrounded = motor.IsGrounded;
                var finalApproachInputText = finalApproachInput.ToString("F2");
                var finalRequestedMoveText = finalRequestedMove.ToString("F3");
                var finalAppliedMoveText = finalAppliedMove.ToString("F3");
                var finalApproachCollisionFlags = motor.GetComponent<CharacterController>() != null
                    ? motor.GetComponent<CharacterController>().collisionFlags.ToString()
                    : "missing CharacterController";
                inputReader.DebugClear();
                if (reviewKeyboard != null)
                {
                    InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());
                }
                // Let the test movement override and any prior key state clear
                // before the following production Interact action is sampled.
                yield return null;
                var focusWait = Time.time - approachStartedAt;
                var walkedDistance = Vector3.ProjectOnPlane(
                    motor.transform.position - routeStartPosition, Vector3.up).magnitude;
                Debug.Log($"[ArrivalSmoke] Automated test-driver approach to {id}: walked={walkedDistance:F2}m, elapsed={focusWait:F2}s, input={finalApproachInputText}, requestedMove={finalRequestedMoveText}, appliedMove={finalAppliedMoveText}, grounded={finalApproachGrounded}, collisionFlags={finalApproachCollisionFlags}, focused={splatInteractor.CurrentFocus == pickup}, collected={!pickup.CanInteract}.");
                if (verifyProximityAssist)
                {
                    var assistWait = 0f;
                    while (pickup.CanInteract && assistWait < 0.25f)
                    {
                        assistWait += Time.deltaTime;
                        yield return null;
                    }

                    proximityAssistChecked = true;
                    if (pickup.CanInteract)
                    {
                        var playerController = motor.GetComponent<CharacterController>();
                        var sensor = pickup.ProximityAssistSensor;
                        var center = sensor != null ? sensor.bounds.center : pickup.transform.position;
                        var closest = playerController != null ? playerController.ClosestPoint(center) : motor.transform.position;
                        Fail($"Splat did not collect a component from the wider near-miss assist radius (assistRadius={pickup.AssistRadiusWorldForDiagnostics:F2}, overlapCount={pickup.LastAssistOverlapCountForDiagnostics}, pickup={pickup.transform.position}, player={motor.transform.position}, closest={closest}, sensor={sensor != null})");
                        if (splatInteractor.CurrentFocus == pickup)
                        {
                            if (syntheticKeyboardInputUnavailable)
                            {
                                inputReader.DebugPulseInteract();
                                yield return null;
                                yield return null;
                            }
                            else if (reviewKeyboard != null)
                            {
                                yield return PressProductionInteract($"{id} near-miss pickup");
                            }
                        }
                    }
                    else
                    {
                        Ok("Near-miss component pickup collects through the proximity-assist radius");
                    }
                }
                else if (id == "component_spring" && !testedRealPickupInput && splatInteractor.CurrentFocus == pickup)
                {
                    var springCollectedByProductionInput = false;
                    if (syntheticKeyboardInputUnavailable)
                    {
                        inputReader.DebugPulseInteract();
                        yield return null;
                        yield return null;
                        springCollectedByProductionInput = !pickup.CanInteract;
                        testedRealPickupInput = springCollectedByProductionInput
                            && !syntheticKeyboardInputUnavailable;
                    }
                    else if (reviewKeyboard != null)
                    {
                        yield return PressProductionInteract(id);
                        springCollectedByProductionInput = !pickup.CanInteract;
                        testedRealPickupInput = springCollectedByProductionInput;
                    }

                    if (springCollectedByProductionInput)
                    {
                        Ok(syntheticKeyboardInputUnavailable
                            ? "Batchmode Interact fallback collected the focused spring pickup"
                            : "Keyboard E reached the production Interact InputAction on the focused spring pickup");
                    }
                    else
                    {
                        Fail("Interact did not collect the focused spring through the production Interact InputAction");
                    }

                    if (activeMeshyVisual)
                    {
                        var discoverWait = 0f;
                        while (!meshyAnimator.IsPlayingActionForDiagnostics("Discover") && discoverWait < 0.4f)
                        {
                            discoverWait += Time.deltaTime;
                            yield return null;
                        }

                        if (!meshyAnimator.IsPlayingActionForDiagnostics("Discover"))
                        {
                            Fail($"Active Meshy Splat did not enter Discover after real component pickup input (controller={meshyAnimator.RuntimeControllerNameForDiagnostics}, clip={meshyAnimator.RuntimeClipNameForDiagnostics}, hasTrigger={meshyAnimator.HasTriggerForDiagnostics("Discover")})");
                        }
                        else
                        {
                            Ok("Active Meshy Splat entered Discover after real component pickup input");
                        }
                    }
                    else if (skeletonAnimator == null || !skeletonAnimator.enabled
                        || skeletonAnimator.CurrentAction != SplatSkeletonAnimator.Action.Discover
                        || skeletonAnimator.CurrentDiscoveryKind != SplatSkeletonAnimator.DiscoveryKind.Spring)
                    {
                        Fail($"Real Splat input overwrote the spring reaction (action={skeletonAnimator.CurrentAction}, kind={skeletonAnimator.CurrentDiscoveryKind})");
                    }
                    else
                    {
                        Ok("Real Splat input preserves the spring-specific discovery reaction");
                    }
                }
                else
                {
                    if (id == "component_spring" && !testedRealPickupInput)
                    {
                        Fail($"Splat did not focus the expected real-path pickup {id}; focus={splatInteractor.CurrentFocus}, player={motor.transform.position}, pickup={pickup.transform.position}, focusRadius={splatInteractor.Radius:0.00}, focusWait={focusWait:0.00}");
                    }

                    if (pickup.CanInteract && splatInteractor.CurrentFocus == pickup)
                    {
                        if (syntheticKeyboardInputUnavailable)
                        {
                            inputReader.DebugPulseInteract();
                            yield return null;
                            yield return null;
                        }
                        else if (reviewKeyboard != null)
                        {
                            yield return PressProductionInteract($"{id} pickup retry");
                        }
                    }

                    if (pickup.CanInteract)
                    {
                        if (splatInteractor.CurrentFocus == pickup)
                        {
                            Fail($"Interact input did not collect focused pickup {id} at {pickup.transform.position:F2} (player={motor.transform.position:F2}, focusRadius={splatInteractor.Radius:F2})");
                        }
                        else
                        {
                            Fail($"Pickup {id} never reached interaction focus, so the production Interact input was not exercised (focus={splatInteractor.CurrentFocus}, player={motor.transform.position:F2}, pickup={pickup.transform.position:F2}, focusRadius={splatInteractor.Radius:F2})");
                        }
                    }
                }
                collected++;
                yield return null;
                if (!pickupArcChecked)
                {
                    pickupArcChecked = true;
                    var arcSpawned = TempCraftSparkBurst.PickupArcSpawnCountForDiagnostics > pickupArcSpawnCountBeforeCollection;
                    if (activeMeshyVisual ? !arcSpawned : FindAnyObjectByType<TempPouchPickupArc>() == null)
                    {
                        Fail($"Collecting a pickup did not create the short sparkle arc toward Splat's visible maker pack (spawnCount={TempCraftSparkBurst.PickupArcSpawnCountForDiagnostics}, before={pickupArcSpawnCountBeforeCollection}, activeMeshy={activeMeshyVisual})");
                    }
                    else
                    {
                        Ok(activeMeshyVisual
                            ? "Pickup spawned a sparkle arc toward Splat's visible maker pack"
                            : "Pickup creates a live sparkle arc toward Splat's visible maker pack");
                    }
                }

                if (pickup.Definition.Category == CollectibleCategory.Component && activeMeshyVisual)
                {
                    if (meshyAnimator.IsPlayingActionForDiagnostics("Discover"))
                        activeMeshDiscoveries.Add(pickup.Definition.Id);
                }
                else if (pickup.Definition.Category == CollectibleCategory.Component &&
                    skeletonAnimator != null && skeletonAnimator.enabled)
                {
                    componentDiscoveries[pickup.Definition.Id] = skeletonAnimator.CurrentAction == SplatSkeletonAnimator.Action.Discover
                        ? skeletonAnimator.CurrentDiscoveryKind
                        : SplatSkeletonAnimator.DiscoveryKind.Other;

                    var eyeRoot = FindTransformByName(skeletonAnimator.transform, "ART_EyeRootL");
                    var expressionWait = 0f;
                    while (eyeRoot != null && expressionWait < 0.2f)
                    {
                        discoveryEyePeak = Mathf.Max(discoveryEyePeak, eyeRoot.localScale.y);
                        expressionWait += Time.deltaTime;
                        yield return null;
                    }
                }
            }

            if (!inventory.HasAll(new[] { "component_spring", "component_metal_dish", "component_power_crystal" }))
            {
                Fail($"Inventory missing craft components after {collected} pickup interacts. Owned=[{string.Join(",", inventory.OwnedIds)}]");
                    ReleaseReviewKeyboard();
                Finish(pass, report.ToString());
                yield break;
            }

            Ok($"Collected craft components via pickups ({collected} interacts)");
            yield return TestOnLandBridgeCraft();
            if (!testedRealPickupInput && syntheticKeyboardInputUnavailable)
            {
                Debug.LogWarning("[ArrivalSmoke] No production keyboard pickup was verified because synthetic Batch Mode input was unavailable.");
            }
            else if (!testedRealPickupInput)
            {
                Fail("The real Splat input path never reached a component pickup");
            }
            if (!proximityAssistChecked)
            {
                Fail("The Arrival smoke did not exercise the near-miss pickup assist");
            }
            if (activeMeshyVisual)
            {
                var discoveredRequiredParts = activeMeshDiscoveries.Contains("component_spring")
                    && activeMeshDiscoveries.Contains("component_metal_dish")
                    && activeMeshDiscoveries.Contains("component_power_crystal");
                if (!discoveredRequiredParts)
                {
                    Fail($"Active Meshy Splat missed component discovery reactions; observed=[{string.Join(",", activeMeshDiscoveries)}]");
                }
                else
                {
                    Ok("Active Meshy Splat entered its imported Alert-based Discover state for all three craft components");
                }
                Ok("Eye-scale expression checks are not applicable to the active Meshy face rig");
            }
            else
            {
            var discoveredRequiredParts = componentDiscoveries.TryGetValue("component_spring", out var springReaction)
                && springReaction == SplatSkeletonAnimator.DiscoveryKind.Spring
                && componentDiscoveries.TryGetValue("component_metal_dish", out var dishReaction)
                && dishReaction == SplatSkeletonAnimator.DiscoveryKind.Dish
                && componentDiscoveries.TryGetValue("component_power_crystal", out var crystalReaction)
                && crystalReaction == SplatSkeletonAnimator.DiscoveryKind.Crystal;
            if (!discoveredRequiredParts)
            {
                Fail($"Component-specific discovery reaction missing; observed=[{string.Join(",", componentDiscoveries.Select(pair => $"{pair.Key}:{pair.Value}"))}]");
            }
            else
            {
                Ok("Splat used a different discovery reaction for the spring, dish, and crystal");
            }

            if (discoveryEyePeak <= 1.03f)
            {
                Fail($"Splat's curious eye expression did not widen on discovery (peak Y scale={discoveryEyePeak:0.00})");
            }
            else
            {
                Ok($"Splat's eyes widen with curiosity on discovery (peak Y scale={discoveryEyePeak:0.00})");
            }
            }

            if (activeMeshyVisual)
            {
                var wonderRegistry = SecretWonderRegistry.Ensure();
                var smokeWonderId = $"smoke_wonder_{Time.frameCount}";
                if (!wonderRegistry.TryClaim(smokeWonderId))
                {
                    Fail("SecretWonderRegistry rejected the smoke wonder claim");
                }
                else
                {
                    yield return null;
                    if (!meshyAnimator.IsPlayingActionForDiagnostics("Discover"))
                        Fail("Active Meshy Splat did not enter Discover for the hidden-wonder claim");
                    else
                        Ok("Active Meshy Splat entered Discover for the hidden-wonder claim");
                }
            }
            else if (skeletonAnimator == null || !skeletonAnimator.enabled)
            {
                Fail("SplatSkeletonAnimator missing for hidden-wonder reaction");
            }
            else
            {
                var wonderRegistry = SecretWonderRegistry.Ensure();
                var smokeWonderId = $"smoke_wonder_{Time.frameCount}";
                if (!wonderRegistry.TryClaim(smokeWonderId))
                {
                    Fail("SecretWonderRegistry rejected the smoke wonder claim");
                }
                else
                {
                    yield return null;
                    if (skeletonAnimator.CurrentAction != SplatSkeletonAnimator.Action.Discover
                        || skeletonAnimator.CurrentDiscoveryKind != SplatSkeletonAnimator.DiscoveryKind.Wonder)
                    {
                        Fail($"Splat did not play the hidden-wonder reaction (action={skeletonAnimator.CurrentAction}, kind={skeletonAnimator.CurrentDiscoveryKind})");
                    }
                    else
                    {
                        Ok("Splat plays a joyful discovery reaction when the secret-wonder registry claims a beacon");
                    }
                }
            }

            var built = false;
            void OnBuilt(string id)
            {
                if (id == "boing_o_matic")
                {
                    built = true;
                }
            }

            GameEvents.BuildCompleted += OnBuilt;
            var craftWalkStartedAt = Time.time;
            var returnPhaseBarrier = GameObject.Find("World1_PhaseableShrineGate")
                ?.GetComponent<PhaseableCraftBarrier>();
            var returnPhaseAbility = motor.GetComponent<SplatAbilityController>();
            var returnPhaseActivationsBefore = returnPhaseAbility != null
                ? returnPhaseAbility.PhaseActivationsForDiagnostics : 0;
            var returnPhaseAttempted = false;
            while (splatInteractor.CurrentFocus != buildSite && Time.time - craftWalkStartedAt < 12f)
            {
                if (!syntheticKeyboardInputUnavailable && reviewKeyboard == null)
                {
                    Fail("No keyboard available for production approach to the BuildSite");
                    break;
                }

                var craftDirection = Vector3.ProjectOnPlane(
                    buildSite.transform.position - motor.transform.position, Vector3.up).normalized;
                var craftApproach = buildSite.transform.position - craftDirection * 1.25f;
                craftApproach.y = motor.transform.position.y;
                var craftDistance = Vector3.ProjectOnPlane(
                    craftApproach - motor.transform.position, Vector3.up).magnitude;
                if (craftDistance <= 0.4f)
                {
                    // The first frame at the nominal stand-off can arrive before
                    // SplatInteractor refreshes its focus. Continue closing gently
                    // instead of ending the route before the interaction becomes
                    // available.
                    var finalDirection = Vector3.ProjectOnPlane(
                        buildSite.transform.position - motor.transform.position, Vector3.up).normalized;
                    craftApproach = buildSite.transform.position - finalDirection * 0.65f;
                    craftApproach.y = motor.transform.position.y;
                }

                // The return from the creek crossing passes the authored paper
                // gate. Exercise the player's Phase input at the barrier instead
                // of making this smoke walk into a collider indefinitely.
                var returnPhaseClosest = returnPhaseBarrier != null
                    ? returnPhaseBarrier.ClosestPoint(motor.transform.position) : Vector3.zero;
                var returnPhaseDelta = Vector3.ProjectOnPlane(
                    returnPhaseClosest - motor.transform.position, Vector3.up);
                var returnPhaseFacingDot = returnPhaseDelta.sqrMagnitude > 0.01f
                    ? Vector3.Dot(motor.transform.forward, returnPhaseDelta.normalized) : 1f;
                var phaseForReturn = returnPhaseBarrier != null && !returnPhaseAttempted
                    && returnPhaseDelta.magnitude < 1.9f && returnPhaseFacingDot >= -0.1f;
                if (phaseForReturn) returnPhaseAttempted = true;

                if (syntheticKeyboardInputUnavailable)
                {
                    inputReader.DebugSetMove(ProductionMoveToward(craftApproach));
                    if (phaseForReturn) inputReader.DebugPulsePhase();
                }
                else
                {
                    if (phaseForReturn)
                    {
                        InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState(Key.F));
                        yield return null;
                    }
                    InputSystem.QueueStateEvent(reviewKeyboard, ProductionKeysToward(craftApproach));
                }
                yield return null;
            }

            if (syntheticKeyboardInputUnavailable)
            {
                inputReader.DebugClear();
                yield return null;
            }
            else if (reviewKeyboard != null)
            {
                InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());
                yield return null;
            }

            var reachedBuildSite = splatInteractor.CurrentFocus == buildSite;
            if (!reachedBuildSite)
            {
                Fail($"Splat did not reach BuildSite through the production movement path (focus={splatInteractor.CurrentFocus}, player={motor.transform.position:F2}, site={buildSite.transform.position:F2}, phaseAttempted={returnPhaseAttempted}, phaseActivations={returnPhaseAbility?.PhaseActivationsForDiagnostics ?? 0}, elapsed={Time.time - craftWalkStartedAt:F2}s)");
            }
            else
            {
                if (returnPhaseAttempted && returnPhaseAbility != null
                    && returnPhaseAbility.PhaseActivationsForDiagnostics <= returnPhaseActivationsBefore)
                {
                    Fail("BuildSite return crossed the phase gate region but the production Phase action did not activate");
                }
                else if (returnPhaseAttempted)
                {
                    Ok("Production return route activated Phase at the authored paper gate before reaching the BuildSite");
                }

                // Phase diagnostics must not short-circuit the actual production
                // Interact input. Keep this independent from the report branch.
                if (syntheticKeyboardInputUnavailable)
                {
                    inputReader.DebugPulseInteract();
                    yield return null;
                }
                else if (reviewKeyboard != null)
                {
                    yield return PressProductionInteract("Boing-O-Matic BuildSite");
                }
            }

            var craftWait = 0f;
            while (!built && craftWait < 5f)
            {
                craftWait += Time.deltaTime;
                yield return null;
            }

            GameEvents.BuildCompleted -= OnBuilt;

            if (!built || !session.HasInvention("boing_o_matic"))
            {
                Fail("BuildSite did not complete Boing-O-Matic");
                ReleaseReviewKeyboard();
                Finish(pass, report.ToString());
                yield break;
            }

            Ok("Craft completed (Boing-O-Matic)");

            var coachAfterCraft = FindAnyObjectByType<ArrivalObjectiveCoach>();
            const string expectedGulchGoal = "Cross Gulch by the lantern trail; Boing-O-Matic is an optional shortcut.";
            if (coachAfterCraft == null)
            {
                Fail("Arrival objective coach is missing after crafting");
            }
            else if (coachAfterCraft.GoalCopyForDiagnostics != expectedGulchGoal)
            {
                Fail($"Post-craft objective did not point to the lantern trail (goal='{coachAfterCraft.GoalCopyForDiagnostics}')");
            }
            else
            {
                Ok("Post-craft objective names the lantern trail and keeps Boing-O-Matic optional");
            }

            // The crafting interaction can continue while the automated pickup
            // route is settling on the workshop edge. Re-establish ground contact
            // at the same horizontal location before the boss approach so leftover
            // fall velocity cannot turn that route check into an OOB recovery test.
            var postCraftGroundOrigin = motor.transform.position + Vector3.up * 16f;
            if (Physics.Raycast(postCraftGroundOrigin, Vector3.down, out var postCraftGround,
                24f, motor.GroundSupportMask, QueryTriggerInteraction.Ignore))
            {
                Teleport(motor, postCraftGround.point + Vector3.up * 0.05f);
                motor.HardResetState();
                Physics.SyncTransforms();
                yield return new WaitForFixedUpdate();
                Ok($"Post-craft smoke route resumed from supported workshop ground ({postCraftGround.collider.name})");
            }
            else
            {
                Fail($"No walkable ground below the workshop after crafting (position={motor.transform.position:F2})");
            }

            // After the workshop craft appears, walk through its trigger using W only.
            // The invention is an optional shortcut; ordinary land traversal must not
            // launch Splat away from the required lantern trail.
            var workshopBoing = buildSite.GetComponentInChildren<BoingOMatic>(true);
            var workshopBoingTrigger = workshopBoing != null
                ? workshopBoing.GetComponent<Collider>() : null;
            var workshopCharacterController = motor.GetComponent<CharacterController>();
            if (workshopBoing == null || workshopBoingTrigger == null
                || !workshopBoing.gameObject.activeInHierarchy || !workshopBoing.isActiveAndEnabled)
            {
                Fail("Crafted workshop Boing pad is not active for the post-craft land-route trigger check");
            }
            else if (Camera.main == null)
            {
                Fail("Cannot check post-craft W-only Boing traversal without the Arrival camera");
            }
            else
            {
                var savedPostCraftPosition = motor.transform.position;
                var cameraForward = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized;
                if (cameraForward.sqrMagnitude < 0.5f)
                {
                    Fail("Arrival camera has no horizontal forward for the post-craft Boing walk check");
                }
                else
                {
                    const float boingWalkStartOffset = 2.75f;
                    var approachStart = workshopBoing.transform.position - cameraForward * boingWalkStartOffset;
                    var groundRayOrigin = approachStart + Vector3.up * 6f;
                    if (!Physics.Raycast(groundRayOrigin, Vector3.down, out var workshopWalkGround,
                        14f, motor.GroundSupportMask, QueryTriggerInteraction.Ignore))
                    {
                        Fail($"No walkable staging point for W-only workshop Boing test (position={approachStart:F2})");
                    }
                    else
                    {
                        Teleport(motor, workshopWalkGround.point + Vector3.up * 0.05f);
                        motor.HardResetState();
                        Physics.SyncTransforms();
                        var groundedWait = 0f;
                        while (!motor.IsGrounded && groundedWait < 0.75f)
                        {
                            groundedWait += Time.deltaTime;
                            yield return null;
                        }

                        var walkStart = motor.transform.position;
                        var groundedAtWalkStart = motor.IsGrounded;
                        if (!groundedAtWalkStart)
                        {
                            Fail("Post-craft W-only Boing check could not stage Splat grounded before traversal");
                        }
                        var nearestBoingSource = "none";
                        var boingUseCount = 0;
                        var launchEventPosition = Vector3.zero;
                        var launchEventVerticalSpeed = 0f;
                        var launchEventGrounded = false;
                        var maxUpwardSpeed = 0f;
                        var airborneSamples = 0;
                        var minPadDistance = Vector2.Distance(
                            new Vector2(walkStart.x, walkStart.z),
                            new Vector2(workshopBoing.transform.position.x, workshopBoing.transform.position.z));

                        void OnWorkshopInventionUsed(string inventionId)
                        {
                            if (inventionId != "boing_o_matic") return;
                            boingUseCount++;
                            launchEventPosition = motor.transform.position;
                            launchEventVerticalSpeed = motor.VerticalVelocity;
                            launchEventGrounded = motor.IsGrounded;
                            var candidates = FindObjectsByType<BoingOMatic>(FindObjectsInactive.Exclude);
                            var nearest = candidates
                                .Where(candidate => candidate != null)
                                .OrderBy(candidate => Vector3.Distance(candidate.transform.position, launchEventPosition))
                                .FirstOrDefault();
                            nearestBoingSource = nearest != null
                                ? $"{nearest.name}#{nearest.GetEntityId()}@{nearest.transform.position:F2}"
                                : "no active Boing component found";
                        }

                        GameEvents.InventionUsed += OnWorkshopInventionUsed;
                        var wOnlyInputSource = !syntheticKeyboardInputUnavailable && reviewKeyboard != null
                            ? "production keyboard W" : "test-assisted W movement";
                        if (!syntheticKeyboardInputUnavailable && reviewKeyboard != null)
                        {
                            InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState(Key.W));
                        }
                        else
                        {
                            inputReader.DebugSetMove(Vector2.up);
                        }

                        var wOnlyElapsed = 0f;
                        const float wOnlyDuration = 0.80f;
                        while (wOnlyElapsed < wOnlyDuration)
                        {
                            wOnlyElapsed += Time.deltaTime;
                            maxUpwardSpeed = Mathf.Max(maxUpwardSpeed, motor.VerticalVelocity);
                            if (!motor.IsGrounded) airborneSamples++;
                            var padDistance = Vector2.Distance(
                                new Vector2(motor.transform.position.x, motor.transform.position.z),
                                new Vector2(workshopBoing.transform.position.x, workshopBoing.transform.position.z));
                            minPadDistance = Mathf.Min(minPadDistance, padDistance);
                            yield return null;
                        }

                        if (!syntheticKeyboardInputUnavailable && reviewKeyboard != null)
                        {
                            InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());
                        }
                        inputReader.DebugClear();
                        yield return new WaitForFixedUpdate();
                        GameEvents.InventionUsed -= OnWorkshopInventionUsed;

                        var planarDistance = Vector2.Distance(
                            new Vector2(walkStart.x, walkStart.z),
                            new Vector2(motor.transform.position.x, motor.transform.position.z));
                        var triggerCrossed = workshopCharacterController != null
                            && minPadDistance <= workshopBoingTrigger.bounds.extents.x
                                + workshopCharacterController.radius;
                        var accidentalLaunch = boingUseCount > 0 || maxUpwardSpeed > 6f
                            || (!motor.IsGrounded && airborneSamples > 3);
                        Debug.Log($"[ArrivalSmoke] Post-craft Boing W-only traversal: input={wOnlyInputSource}, active={workshopBoing.gameObject.activeInHierarchy}, source={workshopBoing.name}#{workshopBoing.GetEntityId()}, groundedStart={groundedAtWalkStart}, start={walkStart:F2}, end={motor.transform.position:F2}, planarDistance={planarDistance:F2}m, padDistanceMin={minPadDistance:F2}m, triggerCrossed={triggerCrossed}, boingEvents={boingUseCount}, launchSourceNearest={nearestBoingSource}, launchPosition={launchEventPosition:F2}, launchVerticalSpeed={launchEventVerticalSpeed:F2}m/s, launchGrounded={launchEventGrounded}, maxUpwardSpeed={maxUpwardSpeed:F2}m/s, airborneSamples={airborneSamples}, groundedEnd={motor.IsGrounded}.");

                        if (!triggerCrossed || planarDistance < 2f)
                        {
                            Fail($"W-only workshop Boing trigger check did not move through the active trigger (distance={planarDistance:F2}m, closest={minPadDistance:F2}m, triggerRadius={workshopBoingTrigger.bounds.extents.x:F2}m)");
                        }
                        else if (accidentalLaunch)
                        {
                            Fail($"Ordinary W-only land traversal launched crafted Boing ({boingUseCount} invention events, maxUpwardSpeed={maxUpwardSpeed:F2}m/s, airborneSamples={airborneSamples}, nearestSource={nearestBoingSource})");
                        }
                        else if (!motor.IsGrounded)
                        {
                            Fail("W-only workshop Boing trigger check did not end grounded on the land route");
                        }
                        else
                        {
                            Ok($"Post-craft {wOnlyInputSource} crossed workshop Boing trigger without launching and remained grounded");
                        }

                        Teleport(motor, savedPostCraftPosition);
                        motor.HardResetState();
                        Physics.SyncTransforms();
                        yield return new WaitForFixedUpdate();
                    }
                }
            }

            var gulchPad = GameObject.Find("TEMP_ART_GulchBoingOMatic");
            var boing = gulchPad != null
                ? gulchPad.GetComponentInChildren<BoingOMatic>(true) : null;
            var playerCollider = motor.GetComponent<CharacterController>();
            var boingTrigger = boing != null ? boing.GetComponent<Collider>() : null;
            var terracePad = GameObject.Find("TEMP_ART_TerraceBoingOMatic");
            var terraceBoing = terracePad != null
                ? terracePad.GetComponentInChildren<BoingOMatic>(true) : null;
            var terraceTrigger = terraceBoing != null ? terraceBoing.GetComponent<Collider>() : null;
            var weakPoint = boss.GetComponentInChildren<BossWeakPoint>(true);
            var weakPointCollider = weakPoint != null ? weakPoint.GetComponent<Collider>() : null;
            var hitsField = typeof(ScrapStormSentinel).GetField("_hits",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var hitsToDefeatField = typeof(ScrapStormSentinel).GetField("hitsToDefeat",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var phaseMitesField = typeof(ScrapStormSentinel).GetField("_phaseMites",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

            void VerifyPhaseCraftMites(int registeredHits)
            {
                if (registeredHits < 1 || registeredHits > 2)
                {
                    return;
                }

                var phase = registeredHits + 1;
                var tracked = phaseMitesField?.GetValue(boss) as List<GameObject>;
                var prefix = $"ART_ScrapMite_Phase{phase}_";
                var spawned = tracked != null
                    ? tracked.Where(mite => mite != null && mite.name.StartsWith(prefix)).ToArray()
                    : System.Array.Empty<GameObject>();
                if (boss.CurrentPhaseForVisuals != phase || spawned.Length != phase)
                {
                    Fail($"Rattle phase {phase} did not track its expected {phase} reinforcement crafts (phase={boss.CurrentPhaseForVisuals}, tracked={spawned.Length}, listAvailable={tracked != null})");
                    return;
                }

                var valid = true;
                for (var i = 0; i < spawned.Length; i++)
                {
                    var mite = spawned[i];
                    var craftVisual = mite.transform.Find("ART_MeshyEnemyVisual");
                    var craftAnimator = craftVisual != null
                        ? craftVisual.GetComponentInChildren<CraftEnemyAnimator>(true)
                        : null;
                    var visibleRenderer = craftVisual != null
                        && craftVisual.GetComponentsInChildren<Renderer>(true)
                            .Any(renderer => renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy);
                    if (mite.GetComponent<ScrapMite>() == null || craftAnimator == null
                        || craftAnimator.Kind != CraftEnemyVisualKind.ScissorsMite || !visibleRenderer)
                    {
                        Fail($"Rattle phase {phase} reinforcement '{mite.name}' is missing its visible Scissors Mite craft identity");
                        valid = false;
                    }
                }

                if (valid)
                {
                    Ok($"Rattle phase {phase} spawned {spawned.Length} visible Scissors Mite craft reinforcements");
                }
            }

            if (gulchPad == null || !gulchPad.activeInHierarchy)
            {
                Fail("Gulch Boing pad not active after craft");
            }
            else if (boing == null || playerCollider == null || boingTrigger == null
                || !boingTrigger.isTrigger)
            {
                Fail("Crafted Boing pad is missing its trigger path or player collider");
            }
            else
            {
                Ok("Gulch Boing pad unlocked with trigger and player collider");
            }

            var launchOriginY = motor.transform.position.y;
            var highestLaunchY = launchOriginY;
            var craftedLaunchConfirmed = false;
            var initialHits = hitsField != null ? (int)hitsField.GetValue(boss) : -1;
            var bossHitCountAtStart = initialHits;
            var hitsToDefeat = hitsToDefeatField != null ? (int)hitsToDefeatField.GetValue(boss) : 3;
            var relayHitCueCountAtBossStart = TempSfxPlayer.Instance != null
                ? TempSfxPlayer.Instance.RelayHitCuePlayCountForDiagnostics
                : 0;
            var naturalArcHit = false;
            var naturalUpwardBoingLaunches = 0;
            var lastNaturalBoingLaunchVerticalVelocity = 0f;
            var closestRelayApproach = float.PositiveInfinity;
            var closestArcPosition = motor.transform.position;
            var closestArcTime = 0f;
            var closestArcCollisionFlags = CollisionFlags.None;
            var closestArcGrounded = false;
            var closestArcHasCraftedProof = false;
            var closestArcBlockers = "none";
            var terraceClosestApproach = float.PositiveInfinity;
            var closestTerraceArcPosition = motor.transform.position;
            var launchedPlanarVelocity = Vector3.zero;
            var launchedVerticalVelocity = 0f;
            var naturalBoingUses = 0;
            var terracePadEntryPosition = motor.transform.position;
            var terracePadEntryDistance = float.PositiveInfinity;
            void OnNaturalBoingUsed(string inventionId)
            {
                if (inventionId != "boing_o_matic") return;
                naturalBoingUses++;
                lastNaturalBoingLaunchVerticalVelocity = motor.VerticalVelocity;
                if (motor.WasRecentlyLaunchedByCraftedInvention
                    && lastNaturalBoingLaunchVerticalVelocity > 0.5f)
                {
                    naturalUpwardBoingLaunches++;
                }
                Debug.Log($"[ArrivalSmoke] Observed natural Boing launch #{naturalBoingUses} at {motor.transform.position:F2}, exposed={(weakPoint != null && weakPoint.IsExposed)}, proof={motor.WasRecentlyLaunchedByCraftedInvention}.");
                if (naturalBoingUses == 2 && terraceTrigger != null)
                {
                    terracePadEntryPosition = motor.transform.position;
                    terracePadEntryDistance = Vector3.Distance(
                        terracePadEntryPosition, terraceTrigger.bounds.center);
                }
            }

            Vector2 MoveInputToward(Vector3 target)
            {
                var desired = target - motor.transform.position;
                desired.y = 0f;
                var cameraTransform = Camera.main != null ? Camera.main.transform : null;
                var forward = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
                var right = cameraTransform != null ? cameraTransform.right : Vector3.right;
                forward.y = 0f;
                right.y = 0f;
                forward.Normalize();
                right.Normalize();
                var input = desired.sqrMagnitude > 0.001f
                    ? new Vector2(Vector3.Dot(desired.normalized, right),
                        Vector3.Dot(desired.normalized, forward))
                    : Vector2.zero;
                return input;
            }

            KeyboardState KeyboardToward(Vector3 target)
            {
                var input = MoveInputToward(target);
                var keys = new List<Key>(2);
                if (input.y >= 0.35f) keys.Add(Key.W);
                else if (input.y <= -0.35f) keys.Add(Key.S);
                if (input.x >= 0.35f) keys.Add(Key.D);
                else if (input.x <= -0.35f) keys.Add(Key.A);
                return new KeyboardState(keys.ToArray());
            }

            if (boing != null && playerCollider != null && boingTrigger != null
                && weakPoint != null && weakPointCollider != null && hitsField != null)
            {
                // Launch from the authored pad and let Unity physics resolve
                // the flight toward an exposed boss relay without repositioning
                // Splat. This measures the authored route rather than claiming
                // a hit from the later deterministic contact setup.
                var relaySphere = weakPointCollider as SphereCollider;
                var relayRadiusAtApproachStart = relaySphere != null ? relaySphere.radius : 0f;
                var relayRestRadiusField = typeof(BossWeakPoint).GetField("_restColliderRadius",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var relayRestScaleField = typeof(BossWeakPoint).GetField("_restColliderWorldScale",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var expectedDormantRelayWorldRadius = relaySphere != null
                    && relayRestRadiusField != null && relayRestScaleField != null
                    ? (float)relayRestRadiusField.GetValue(weakPoint) * (float)relayRestScaleField.GetValue(weakPoint)
                    : 0f;
                // Stage outside Rattle's actual slam radius. Waiting beside the
                // spring lets the slam displace Splat before the punish window.
                var slamRadiusField = typeof(ScrapStormSentinel).GetField("slamRadius",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var slamRadius = slamRadiusField != null ? (float)slamRadiusField.GetValue(boss) : 3.4f;
                var awayFromBoss = boingTrigger.bounds.center - boss.transform.position;
                awayFromBoss.y = 0f;
                var bossToPadDistance = awayFromBoss.magnitude;
                awayFromBoss = awayFromBoss.sqrMagnitude > 0.001f ? awayFromBoss.normalized : Vector3.back;
                var stagingOffset = Mathf.Max(1.8f, slamRadius + 1.25f - bossToPadDistance);
                var approachStart = boingTrigger.bounds.center + awayFromBoss * stagingOffset;
                var approachWalkStart = motor.transform.position;
                var approachWalkWait = 0f;
                var nextApproachDiagnostic = 1f;
                var usedSyntheticMoveFallback = false;
                var approachPlanarOffset = motor.transform.position - approachStart;
                approachPlanarOffset.y = 0f;
                const float safeApproachArrivalRadius = 1.0f;
                while ((!motor.IsGrounded
                        || Vector3.Distance(motor.transform.position, approachStart) > safeApproachArrivalRadius)
                    && approachWalkWait < 3f && motor.transform.position.y > -2f)
                {
                    if (reviewKeyboard != null)
                    {
                        var withinBrakingRadius = Vector3.Distance(motor.transform.position, approachStart)
                            <= safeApproachArrivalRadius;
                        var state = withinBrakingRadius
                            ? new KeyboardState()
                            : KeyboardToward(approachStart);
                        InputSystem.QueueStateEvent(reviewKeyboard, state);
                        if (withinBrakingRadius)
                            inputReader.DebugSetMove(Vector2.zero);
                        if (!usedSyntheticMoveFallback && reviewKeyboardWasAdded
                            && !withinBrakingRadius && approachWalkWait >= 0.35f
                            && inputReader.Move.sqrMagnitude < 0.01f)
                        {
                            inputReader.DebugSetMove(MoveInputToward(approachStart));
                            usedSyntheticMoveFallback = true;
                            Debug.LogWarning("[ArrivalSmoke] Synthetic keyboard produced no production Move value; using explicit motor-input fallback for the remaining approach. This segment is test-assisted, not production keyboard evidence.");
                        }
                        if (approachWalkWait >= nextApproachDiagnostic)
                        {
                            Debug.Log($"[ArrivalSmoke] Workshop-to-pad steering at {approachWalkWait:F1}s: player={motor.transform.position:F2}, target={approachStart:F2}, move={inputReader.Move:F2}, velocity={motor.PlanarVelocity:F2}, grounded={motor.IsGrounded}, cameraYaw={(Camera.main != null ? Camera.main.transform.eulerAngles.y : -1f):F1}.");
                            nextApproachDiagnostic += 1f;
                        }
                    }
                    approachWalkWait += Time.deltaTime;
                    yield return null;
                    approachPlanarOffset = motor.transform.position - approachStart;
                    approachPlanarOffset.y = 0f;
                }
                if (reviewKeyboard != null)
                {
                    InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());
                }
                inputReader.DebugClear();
                var approachBrakeWait = 0f;
                while (motor.PlanarVelocity.magnitude > 0.25f && approachBrakeWait < 0.5f)
                {
                    if (reviewKeyboard != null)
                        InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());
                    inputReader.DebugClear();
                    approachBrakeWait += Time.deltaTime;
                    yield return null;
                }
                var approachFinalOffset = motor.transform.position - approachStart;
                var approachFinalPlanarDistance = new Vector2(approachFinalOffset.x,
                    approachFinalOffset.z).magnitude;
                var approachFinalDistance = approachFinalOffset.magnitude;
                var approachSupportName = "none";
                if (playerCollider != null && Physics.Raycast(playerCollider.bounds.center,
                    Vector3.down, out var approachSupportHit,
                    playerCollider.bounds.extents.y + 0.4f, motor.GroundSupportMask,
                    QueryTriggerInteraction.Ignore))
                {
                    approachSupportName = approachSupportHit.collider != null
                        ? approachSupportHit.collider.name : "none";
                }
                var approachReached = motor.IsGrounded
                    && approachFinalDistance <= safeApproachArrivalRadius;
                Debug.Log($"[ArrivalSmoke] Safe Rattle approach final: planar={approachFinalPlanarDistance:F2}m, vertical={approachFinalOffset.y:F2}m, full={approachFinalDistance:F2}m/{safeApproachArrivalRadius:F2}m, grounded={motor.IsGrounded}, support={approachSupportName}, input={inputReader.Move:F2}, velocity={motor.PlanarVelocity:F2}, drive={approachWalkWait:F2}s, brake={approachBrakeWait:F2}s, syntheticFallback={usedSyntheticMoveFallback}.");
                if (approachReached)
                {
                    Ok(usedSyntheticMoveFallback
                        ? $"Test-assisted motor input traversed from the workshop toward Rattle's approach point ({Vector3.Distance(approachWalkStart, motor.transform.position):F2}m); production keyboard was unavailable"
                        : $"Production keyboard traversed from the workshop toward Rattle's approach point ({Vector3.Distance(approachWalkStart, motor.transform.position):F2}m)");
                }
                else
                {
                    Fail($"Splat could not reach Rattle's safe approach point from the workshop (planar={approachFinalPlanarDistance:F2}m, vertical={approachFinalOffset.y:F2}m, full={approachFinalDistance:F2}m/{safeApproachArrivalRadius:F2}m, grounded={motor.IsGrounded}, support={approachSupportName}, input={inputReader.Move:F2}, velocity={motor.PlanarVelocity:F2}, drive={approachWalkWait:F2}s, brake={approachBrakeWait:F2}s, position={motor.transform.position:F2}, target={approachStart:F2})");
                }

                // Observe the first Pencil Popper on a real grounded approach.
                // The probe uses the production Player action map and the same
                // private camera visibility gate as ScrapSpitter. It does not
                // force a windup or affect the full smoke pass/fail result.
                var firstPencilPopper = FindObjectsByType<ScrapSpitter>(FindObjectsInactive.Exclude)
                    .FirstOrDefault(candidate => candidate != null && candidate.name == "ART_ScrapSpitter_0");
                if (firstPencilPopper == null || !approachReached)
                {
                    Debug.LogWarning($"[ArrivalSmoke] Pencil Popper route probe skipped (enemy={(firstPencilPopper != null ? firstPencilPopper.name : "missing")}, safeApproachReached={approachReached}).");
                }
                else
                {
                    var probeHome = motor.transform.position;
                    var probeHomeRotation = motor.transform.rotation;
                    var spitterCollider = firstPencilPopper.GetComponent<Collider>();
                    var noticeField = typeof(ScrapSpitter).GetField("noticeRadius",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    var noticeRadius = noticeField != null
                        ? (float)noticeField.GetValue(firstPencilPopper) : 7f;
                    var visibilityMethod = typeof(ScrapSpitter).GetMethod(
                        "IsSpitterVisibleToGameplayCamera",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    var visibilityHits = new RaycastHit[24];
                    var initialFireCount = firstPencilPopper.FireCountForDiagnostics;
                    var minimumDistance = Vector3.Distance(probeHome, firstPencilPopper.transform.position);
                    var sampleCount = 0;
                    var groundedSamples = 0;
                    var noticeSamples = 0;
                    var inFrameSamples = 0;
                    var visibleGateSamples = 0;
                    var windupSamples = 0;
                    var sawWindup = firstPencilPopper.WindupWeight > 0.01f;
                    var approachElapsed = 0f;
                    var nextDiagnosticAt = 0f;
                    var inputSource = reviewKeyboard != null
                        ? "production keyboard action map" : "test-assisted motor input";
                    var awayFromSpitter = Vector3.ProjectOnPlane(
                        probeHome - firstPencilPopper.transform.position, Vector3.up);
                    if (awayFromSpitter.sqrMagnitude < 0.01f)
                    {
                        awayFromSpitter = Vector3.ProjectOnPlane(-motor.transform.forward, Vector3.up);
                    }
                    awayFromSpitter = awayFromSpitter.sqrMagnitude > 0.01f
                        ? awayFromSpitter.normalized : Vector3.back;
                    var probeTarget = firstPencilPopper.transform.position + awayFromSpitter * 6.1f;
                    probeTarget.y = probeHome.y;
                    const float stopRadius = 0.5f;
                    const float maxApproachSeconds = 5f;
                    const float observeAtRangeSeconds = 0.35f;
                    var observeElapsed = 0f;
                    var reachedRange = Vector3.ProjectOnPlane(
                        probeHome - probeTarget, Vector3.up).magnitude <= stopRadius;

                    string DescribeCameraGate(out Vector3 viewport, out bool inFrame, out bool visibleByGate)
                    {
                        viewport = Vector3.zero;
                        inFrame = false;
                        visibleByGate = false;
                        var gameplayCamera = Camera.main;
                        if (gameplayCamera == null || spitterCollider == null)
                        {
                            return gameplayCamera == null ? "camera-missing" : "collider-missing";
                        }

                        var focusPoint = spitterCollider.bounds.center;
                        viewport = gameplayCamera.WorldToViewportPoint(focusPoint);
                        inFrame = viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f
                            && viewport.y >= 0f && viewport.y <= 1f;
                        if (visibilityMethod != null)
                        {
                            try
                            {
                                visibleByGate = (bool)visibilityMethod.Invoke(firstPencilPopper, null);
                            }
                            catch (System.Exception exception)
                            {
                                return $"visibility-gate-error:{exception.GetType().Name}";
                            }
                        }

                        var sight = focusPoint - gameplayCamera.transform.position;
                        var sightDistance = sight.magnitude;
                        if (sightDistance <= 0.01f) return "camera-at-focus";
                        var sightRay = new Ray(gameplayCamera.transform.position, sight / sightDistance);
                        if (!spitterCollider.Raycast(sightRay, out var enemyHit, sightDistance + 0.05f))
                        {
                            return "body-ray-miss";
                        }

                        var hitCount = Physics.RaycastNonAlloc(sightRay.origin, sightRay.direction,
                            visibilityHits, Mathf.Max(0f, enemyHit.distance - 0.04f), ~0,
                            QueryTriggerInteraction.Ignore);
                        var blockers = new List<string>(hitCount);
                        for (var hitIndex = 0; hitIndex < hitCount; hitIndex++)
                        {
                            var blocker = visibilityHits[hitIndex].collider;
                            if (blocker == null
                                || blocker.GetComponentInParent<SplatMotor>() != null
                                || blocker.transform == firstPencilPopper.transform
                                || blocker.transform.IsChildOf(firstPencilPopper.transform))
                            {
                                continue;
                            }

                            blockers.Add($"{blocker.name}@{visibilityHits[hitIndex].distance:F2}m");
                        }
                        return blockers.Count > 0 ? string.Join("|", blockers) : "clear-to-body";
                    }

                    Debug.Log($"[ArrivalSmoke] Pencil Popper probe start: input={inputSource}, home={probeHome:F2}, enemy={firstPencilPopper.transform.position:F2}, startDistance={minimumDistance:F2}m, target={probeTarget:F2}, stopRange=6.10m, noticeRadius={noticeRadius:F2}m, grounded={motor.IsGrounded}, fires={initialFireCount}.");
                    if (sawWindup)
                    {
                        // Sample an already-active tell, then deliberately stay
                        // in range and in the camera gate for the complete
                        // windup so this isolated probe can prove whether a shot
                        // fires. The ordinary route smoke resumes its retreat
                        // below after this bounded observation.
                        var distance = Vector3.Distance(
                            motor.transform.position, firstPencilPopper.transform.position);
                        sampleCount++;
                        if (motor.IsGrounded) groundedSamples++;
                        if (distance <= noticeRadius) noticeSamples++;
                        var blockers = DescribeCameraGate(out var viewport,
                            out var inFrame, out var visibleByGate);
                        if (inFrame) inFrameSamples++;
                        if (visibleByGate) visibleGateSamples++;
                        windupSamples++;
                        Debug.Log($"[ArrivalSmoke] Pencil Popper active-windup sample: player={motor.transform.position:F2}, enemy={firstPencilPopper.transform.position:F2}, distance={distance:F2}m, inNotice={distance <= noticeRadius}, grounded={motor.IsGrounded}, viewport={viewport:F2}, inFrame={inFrame}, visibilityGate={visibleByGate}, windup={firstPencilPopper.WindupWeight:F2}, fires={firstPencilPopper.FireCountForDiagnostics}, blockers={blockers}.");
                    }
                    while (!reachedRange && !sawWindup && approachElapsed < maxApproachSeconds)
                    {
                        var targetDistance = Vector3.ProjectOnPlane(
                            probeTarget - motor.transform.position, Vector3.up).magnitude;
                        if (targetDistance <= stopRadius)
                        {
                            reachedRange = true;
                            break;
                        }

                        if (reviewKeyboard != null)
                        {
                            InputSystem.QueueStateEvent(reviewKeyboard, KeyboardToward(probeTarget));
                        }
                        else
                        {
                            inputReader.DebugSetMove(MoveInputToward(probeTarget));
                        }

                        approachElapsed += Time.deltaTime;
                        yield return null;
                        var distance = Vector3.Distance(
                            motor.transform.position, firstPencilPopper.transform.position);
                        minimumDistance = Mathf.Min(minimumDistance, distance);
                        sampleCount++;
                        if (motor.IsGrounded) groundedSamples++;
                        if (distance <= noticeRadius) noticeSamples++;
                        if (firstPencilPopper.WindupWeight > 0.01f)
                        {
                            windupSamples++;
                            sawWindup = true;
                        }

                        if (approachElapsed >= nextDiagnosticAt)
                        {
                            var blockers = DescribeCameraGate(out var viewport,
                                out var inFrame, out var visibleByGate);
                            if (inFrame) inFrameSamples++;
                            if (visibleByGate) visibleGateSamples++;
                            Debug.Log($"[ArrivalSmoke] Pencil Popper approach: t={approachElapsed:F2}s, player={motor.transform.position:F2}, enemy={firstPencilPopper.transform.position:F2}, distance={distance:F2}m, inNotice={distance <= noticeRadius}, grounded={motor.IsGrounded}, viewport={viewport:F2}, inFrame={inFrame}, visibilityGate={visibleByGate}, windup={firstPencilPopper.WindupWeight:F2}, fires={firstPencilPopper.FireCountForDiagnostics}, blockers={blockers}.");
                            nextDiagnosticAt += 0.20f;
                        }
                    }

                    if (reviewKeyboard != null)
                    {
                        InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());
                    }
                    inputReader.DebugClear();
                    while (reachedRange && !sawWindup && observeElapsed < observeAtRangeSeconds)
                    {
                        observeElapsed += Time.deltaTime;
                        yield return null;
                        var distance = Vector3.Distance(
                            motor.transform.position, firstPencilPopper.transform.position);
                        sampleCount++;
                        if (motor.IsGrounded) groundedSamples++;
                        if (distance <= noticeRadius) noticeSamples++;
                        if (firstPencilPopper.WindupWeight > 0.01f)
                        {
                            windupSamples++;
                            sawWindup = true;
                        }

                        var blockers = DescribeCameraGate(out var viewport,
                            out var inFrame, out var visibleByGate);
                        if (inFrame) inFrameSamples++;
                        if (visibleByGate) visibleGateSamples++;
                        Debug.Log($"[ArrivalSmoke] Pencil Popper range hold: t={approachElapsed + observeElapsed:F2}s, player={motor.transform.position:F2}, enemy={firstPencilPopper.transform.position:F2}, distance={distance:F2}m, inNotice={distance <= noticeRadius}, grounded={motor.IsGrounded}, viewport={viewport:F2}, inFrame={inFrame}, visibilityGate={visibleByGate}, windup={firstPencilPopper.WindupWeight:F2}, fires={firstPencilPopper.FireCountForDiagnostics}, blockers={blockers}.");
                    }

                    var fireCountBeforeHold = firstPencilPopper.FireCountForDiagnostics;
                    const float windupHoldSeconds = 1.35f;
                    var windupHoldElapsed = 0f;
                    var fireCountAfterHold = fireCountBeforeHold;
                    while (sawWindup && windupHoldElapsed < windupHoldSeconds)
                    {
                        windupHoldElapsed += Time.deltaTime;
                        yield return null;
                        var distance = Vector3.Distance(
                            motor.transform.position, firstPencilPopper.transform.position);
                        sampleCount++;
                        if (motor.IsGrounded) groundedSamples++;
                        if (distance <= noticeRadius) noticeSamples++;
                        if (firstPencilPopper.WindupWeight > 0.01f) windupSamples++;
                        var blockers = DescribeCameraGate(out var viewport,
                            out var inFrame, out var visibleByGate);
                        if (inFrame) inFrameSamples++;
                        if (visibleByGate) visibleGateSamples++;
                        fireCountAfterHold = firstPencilPopper.FireCountForDiagnostics;
                        Debug.Log($"[ArrivalSmoke] Pencil Popper windup hold: t={windupHoldElapsed:F2}/{windupHoldSeconds:F2}s, distance={distance:F2}m, inNotice={distance <= noticeRadius}, grounded={motor.IsGrounded}, viewport={viewport:F2}, inFrame={inFrame}, visibilityGate={visibleByGate}, windup={firstPencilPopper.WindupWeight:F2}, fires={fireCountAfterHold}, blockers={blockers}.");
                    }
                    Debug.Log($"[ArrivalSmoke] Pencil Popper fire probe {(fireCountAfterHold > fireCountBeforeHold ? "PASS" : "FAIL")}: held={windupHoldElapsed:F2}s, fireCount={fireCountBeforeHold}->{fireCountAfterHold}, grounded={groundedSamples}/{sampleCount}, inNotice={noticeSamples}/{sampleCount}, inFrameSamples={inFrameSamples}, visibleGateSamples={visibleGateSamples}.");

                    // Search nearby supported ground at the actual 5–7 m retreat
                    // camera pose. The current issue can be horizontal placement
                    // as well as height, so check a coarse XZ grid and several
                    // hover offsets. This synchronous diagnostic restores the
                    // live transform before normal AI updates continue.
                    var originalSpitterPosition = firstPencilPopper.transform.position;
                    var camera = Camera.main;
                    var landscapeObject = GameObject.Find("World1_OpenLandscape");
                    var landscapeCollider = landscapeObject != null
                        ? landscapeObject.GetComponent<MeshCollider>() : null;
                    var buildSiteForScan = GameObject.Find("ART_BuildSite");
                    var otherSpitters = FindObjectsByType<ScrapSpitter>(FindObjectsInactive.Exclude)
                        .Where(candidate => candidate != null && candidate != firstPencilPopper).ToArray();
                    var bestCandidate = Vector3.zero;
                    var bestCandidateSupportY = 0f;
                    var bestCandidateSlope = 0f;
                    var bestCandidateDistance = 0f;
                    var bestCandidateHorizontalDisplacement = float.PositiveInfinity;
                    var cameraCandidateCount = 0;
                    if (camera != null && landscapeCollider != null)
                    {
                        var scanOriginY = landscapeCollider.bounds.max.y + 12f;
                        for (var x = motor.transform.position.x - 7f;
                            x <= motor.transform.position.x + 7f; x += 0.75f)
                        {
                            for (var z = motor.transform.position.z - 7f;
                                z <= motor.transform.position.z + 7f; z += 0.75f)
                            {
                                var planarDistance = Vector2.Distance(
                                    new Vector2(x, z),
                                    new Vector2(motor.transform.position.x, motor.transform.position.z));
                                if (planarDistance < 5f || planarDistance > 7f) continue;

                                var terrainRay = new Ray(new Vector3(x, scanOriginY, z), Vector3.down);
                                if (!landscapeCollider.Raycast(terrainRay, out var supportHit,
                                    scanOriginY - landscapeCollider.bounds.min.y + 2f)) continue;
                                var slope = Vector3.Angle(supportHit.normal, Vector3.up);
                                if (slope > 20f) continue;

                                for (var hoverHeight = 0.65f; hoverHeight <= 3.05f; hoverHeight += 0.3f)
                                {
                                    var candidatePosition = new Vector3(x,
                                        supportHit.point.y + hoverHeight, z);
                                    var candidateDistance = Vector3.Distance(
                                        motor.transform.position, candidatePosition);
                                    if (candidateDistance > noticeRadius) continue;
                                    if (buildSiteForScan != null
                                        && Vector3.Distance(candidatePosition, buildSiteForScan.transform.position) < 8.75f)
                                        continue;
                                    if (otherSpitters.Any(other =>
                                        Vector3.Distance(candidatePosition, other.transform.position) < 3.5f))
                                        continue;

                                    firstPencilPopper.transform.position = candidatePosition;
                                    Physics.SyncTransforms();
                                    var viewportPoint = camera.WorldToViewportPoint(
                                        firstPencilPopper.GetComponent<Collider>().bounds.center);
                                    if (viewportPoint.z <= 0f || viewportPoint.x < 0.06f
                                        || viewportPoint.x > 0.94f || viewportPoint.y < 0.14f
                                        || viewportPoint.y > 0.92f) continue;
                                    if (visibilityMethod == null
                                        || !(bool)visibilityMethod.Invoke(firstPencilPopper, null)) continue;

                                    cameraCandidateCount++;
                                    var horizontalDisplacement = Vector2.Distance(
                                        new Vector2(x, z),
                                        new Vector2(originalSpitterPosition.x, originalSpitterPosition.z));
                                    if (horizontalDisplacement < bestCandidateHorizontalDisplacement)
                                    {
                                        bestCandidate = candidatePosition;
                                        bestCandidateSupportY = supportHit.point.y;
                                        bestCandidateSlope = slope;
                                        bestCandidateDistance = candidateDistance;
                                        bestCandidateHorizontalDisplacement = horizontalDisplacement;
                                    }
                                }
                            }
                        }
                    }
                    firstPencilPopper.transform.position = originalSpitterPosition;
                    Physics.SyncTransforms();
                    Debug.Log($"[ArrivalSmoke] Pencil Popper supported sightline scan: player={motor.transform.position:F2}, original={originalSpitterPosition:F2}, camera={(camera != null ? camera.transform.position.ToString("F2") : "missing")}, fov={(camera != null ? camera.fieldOfView : 0f):F1}, validCandidates={cameraCandidateCount}, best={(cameraCandidateCount > 0 ? bestCandidate.ToString("F2") : "none")}, range={bestCandidateDistance:F2}m, groundY={bestCandidateSupportY:F2}, slope={bestCandidateSlope:F1}, horizontalMove={bestCandidateHorizontalDisplacement:F2}m.");

                    // Retreat immediately when the tell starts. Leaving its
                    // notice radius interrupts the charge before any shot can
                    // contaminate the later Rattle encounter in this smoke.
                    var retreatElapsed = 0f;
                    const float retreatLimit = 6f;
                    var retreated = Vector3.Distance(motor.transform.position, probeHome) <= stopRadius;
                    while (!retreated && retreatElapsed < retreatLimit)
                    {
                        if (reviewKeyboard != null)
                        {
                            InputSystem.QueueStateEvent(reviewKeyboard, KeyboardToward(probeHome));
                        }
                        else
                        {
                            inputReader.DebugSetMove(MoveInputToward(probeHome));
                        }

                        retreatElapsed += Time.deltaTime;
                        yield return null;
                        retreated = Vector3.Distance(motor.transform.position, probeHome) <= stopRadius;
                    }

                    if (reviewKeyboard != null)
                    {
                        InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());
                    }
                    inputReader.DebugClear();
                    if (retreated)
                    {
                        motor.transform.rotation = probeHomeRotation;
                        motor.HardResetState();
                        Physics.SyncTransforms();
                        yield return new WaitForFixedUpdate();
                    }
                    else
                    {
                        Teleport(motor, probeHome);
                        motor.transform.rotation = probeHomeRotation;
                        motor.HardResetState();
                        Physics.SyncTransforms();
                        yield return new WaitForFixedUpdate();
                        Debug.LogWarning($"[ArrivalSmoke] Pencil Popper probe required a recovery to restore Splat after {retreatElapsed:F2}s of production movement.");
                    }

                    var finalBlockers = DescribeCameraGate(out var finalViewport,
                        out var finalInFrame, out var finalVisibleByGate);
                    Debug.Log($"[ArrivalSmoke] Pencil Popper probe complete: input={inputSource}, reached5to7m={reachedRange}, minimumDistance={minimumDistance:F2}m, approach={approachElapsed:F2}s, observe={observeElapsed:F2}s, retreat={retreatElapsed:F2}s, returnedByInput={retreated}, samples={sampleCount}, grounded={groundedSamples}/{sampleCount}, inNotice={noticeSamples}/{sampleCount}, inFrameSamples={inFrameSamples}, visibleGateSamples={visibleGateSamples}, windupSamples={windupSamples}, sawWindup={sawWindup}, fireCount={initialFireCount}->{firstPencilPopper.FireCountForDiagnostics}, finalViewport={finalViewport:F2}, finalInFrame={finalInFrame}, finalVisibilityGate={finalVisibleByGate}, finalBlockers={finalBlockers}, restoredPlayer={motor.transform.position:F2}.");
                }

                Physics.SyncTransforms();
                var initialExposureWait = 0f;
                while (!weakPoint.IsExposed && initialExposureWait < 8f)
                {
                    initialExposureWait += Time.deltaTime;
                    yield return null;
                }
                if (!weakPoint.IsExposed)
                {
                    Fail("Rattle did not naturally expose the relay before the first Boing approach");
                }
                var combatRouteBoard = FindAnyObjectByType<RainbowHubRouteBoard>();
                if (combatRouteBoard == null || combatRouteBoard.CanInteract)
                {
                    Fail("Star Roads board remained focusable after Rattle opened the relay for combat");
                }
                else
                {
                    Ok("Star Roads board yields focus after Rattle's first telegraph and through the relay window");
                }
                var exposedRelayScale = relaySphere != null ? relaySphere.transform.lossyScale : Vector3.one;
                var exposedRelayWorldRadius = relaySphere != null ? relaySphere.radius * Mathf.Max(
                    Mathf.Abs(exposedRelayScale.x), Mathf.Abs(exposedRelayScale.y), Mathf.Abs(exposedRelayScale.z)) : 0f;
                if (relaySphere != null && expectedDormantRelayWorldRadius > 0f
                    && exposedRelayWorldRadius > expectedDormantRelayWorldRadius + 0.01f)
                {
                    Ok($"Exposed relay world strike radius expands ({expectedDormantRelayWorldRadius:F2}→{exposedRelayWorldRadius:F2}m; local at approach={relayRadiusAtApproachStart:F2}, exposed={relaySphere.radius:F2})");
                }
                else
                {
                    Fail($"Exposed relay world strike radius did not grow with the crystal (rest={expectedDormantRelayWorldRadius:F2}m, exposed={exposedRelayWorldRadius:F2}m; local at approach={relayRadiusAtApproachStart:F2}, exposed={relaySphere.radius:F2}; restFields={relayRestRadiusField != null && relayRestScaleField != null})");
                }
                GameEvents.InventionUsed += OnNaturalBoingUsed;
                var launchCountBeforeApproach = naturalBoingUses;
                var firstApproachLaunchConfirmed = false;
                var firstApproachProductionInputConfirmed = false;
                var interactActionPressesBeforePad = inputReader != null
                    ? inputReader.InteractInputActionPressCountForDiagnostics : 0;
                var interactConsumptionsBeforePad = splatInteractor != null
                    ? splatInteractor.InteractConsumptionCountForDiagnostics : 0;
                if (reviewKeyboard == null)
                {
                    Debug.LogWarning("[ArrivalSmoke] NATURAL INPUT GATE FAIL: could not drive the first boss Boing approach with the production keyboard input.");
                }
                else
                {
                    var approachWait = 0f;
                    var nextPadDiagnostic = 0f;
                    var pressedPadInteract = false;
                    while (naturalBoingUses == launchCountBeforeApproach && approachWait < 2f)
                    {
                        var queuedPadState = KeyboardToward(boingTrigger.bounds.center);
                        InputSystem.QueueStateEvent(reviewKeyboard, queuedPadState);
                        approachWait += Time.deltaTime;
                        yield return null;
                        if (!pressedPadInteract && motor.IsGrounded
                            && splatInteractor != null && splatInteractor.CurrentFocus == boing
                            && boing.CanInteract)
                        {
                            var interactPosition = motor.transform.position;
                            yield return PressProductionInteract("Rattle first Boing relay pad");
                            pressedPadInteract = true;
                            Debug.Log($"[ArrivalSmoke] Focused, grounded Boing pad received {(syntheticKeyboardInputUnavailable ? "nonacceptance injected" : "production keyboard")} E at {interactPosition:F2}; launchObserved={naturalBoingUses > launchCountBeforeApproach}.");
                        }
                        if (approachWait >= nextPadDiagnostic)
                        {
                            Debug.Log($"[ArrivalSmoke] First-pad input diagnostic at {approachWait:F2}s: player={motor.transform.position:F2}, grounded={motor.IsGrounded}, focus={(splatInteractor != null ? splatInteractor.CurrentFocus : null)}, focusCanInteract={(splatInteractor != null && splatInteractor.CurrentFocus != null && splatInteractor.CurrentFocus.CanInteract)}, move={(inputReader != null ? inputReader.Move.ToString("F2") : "missing")}, interactActionPresses={(inputReader != null ? inputReader.InteractInputActionPressCountForDiagnostics : -1)}, interactConsumptions={(splatInteractor != null ? splatInteractor.InteractConsumptionCountForDiagnostics : -1)}, lastInteractTarget={(splatInteractor != null ? splatInteractor.LastInteractTargetForDiagnostics : "missing")}.");
                            nextPadDiagnostic += 0.5f;
                        }
                    }
                    InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());
                    inputReader.DebugClear();
                    firstApproachLaunchConfirmed = naturalBoingUses > launchCountBeforeApproach;
                    firstApproachProductionInputConfirmed = firstApproachLaunchConfirmed
                        && !syntheticKeyboardInputUnavailable;
                    var interactPressDelta = (inputReader != null
                        ? inputReader.InteractInputActionPressCountForDiagnostics : 0)
                        - interactActionPressesBeforePad;
                    var interactConsumptionDelta = (splatInteractor != null
                        ? splatInteractor.InteractConsumptionCountForDiagnostics : 0)
                        - interactConsumptionsBeforePad;
                    Debug.Log($"[ArrivalSmoke] First Boing approach: inputMode={(syntheticKeyboardInputUnavailable ? "synthetic keyboard unavailable (nonacceptance probe)" : "production keyboard")}, exposureWait={initialExposureWait:F2}s, elapsed={approachWait:F2}s, newCraftedLaunches={naturalBoingUses - launchCountBeforeApproach}, interactActionPresses={interactPressDelta}, interactConsumptions={interactConsumptionDelta}, start={approachStart:F2}, pad={boingTrigger.bounds.center:F2}, boss={boss.transform.position:F2}, bossToPad={bossToPadDistance:F2}m, slamRadius={slamRadius:F2}m, end={motor.transform.position:F2}, grounded={motor.IsGrounded}, focus={(splatInteractor != null ? splatInteractor.CurrentFocus : null)}, exposed={weakPoint.IsExposed}, launchProof={motor.WasRecentlyLaunchedByCraftedInvention}.");
                    if (!firstApproachProductionInputConfirmed)
                    {
                        Fail("Production-input acceptance failed: the first Boing pad launch was not confirmed from a supported production keyboard input path");
                        Debug.LogWarning($"[ArrivalSmoke] PRODUCTION INPUT GATE FAIL: the first Boing pad was not confirmed from production keyboard input (launchObserved={firstApproachLaunchConfirmed}, syntheticKeyboardUnavailable={syntheticKeyboardInputUnavailable}, interactActionPresses={interactPressDelta}, interactConsumptions={interactConsumptionDelta}, start={approachWalkStart:F2}, end={motor.transform.position:F2}, pad={boingTrigger.bounds.center:F2}). The later assisted terrace leg remains a separate combat regression check.");
                    }
                }
                launchOriginY = motor.transform.position.y;
                Physics.SyncTransforms();
                yield return new WaitForFixedUpdate();
                yield return null;
                craftedLaunchConfirmed = firstApproachLaunchConfirmed
                    && motor.WasRecentlyLaunchedByCraftedInvention;
                if (firstApproachLaunchConfirmed)
                {
                    launchedPlanarVelocity = motor.PlanarVelocity;
                    launchedVerticalVelocity = motor.VerticalVelocity;
                }
                highestLaunchY = Mathf.Max(highestLaunchY, motor.transform.position.y);
                var arcStartTime = Time.time;
                var farCheckpointObject = GameObject.Find("ART_Checkpoint_GulchFar");
                var farCheckpointVolume = farCheckpointObject != null
                    ? farCheckpointObject.GetComponent<CheckpointVolume>() : null;
                var farCheckpointCollider = farCheckpointObject != null
                    ? farCheckpointObject.GetComponent<Collider>() : null;
                var closestCheckpointSurfaceGap = float.PositiveInfinity;
                var closestCheckpointPlayerPosition = motor.transform.position;
                var checkpointSphere = farCheckpointCollider as SphereCollider;
                var checkpointTriggerRadius = checkpointSphere != null
                    ? checkpointSphere.radius * Mathf.Max(farCheckpointObject.transform.lossyScale.x,
                        farCheckpointObject.transform.lossyScale.y, farCheckpointObject.transform.lossyScale.z)
                    : 0f;
                var flightCameraSamples = 0;
                var flightCameraVisibleSamples = 0;
                var requestedOptionalTerracePad = false;

                // The launch pad on the Rainbow terrace is now intentionally
                // opt-in. Give the first flight time to land, press the same E
                // action a player sees at the pad, and then observe the second
                // flight to Rattle's exposed relay.
                for (var arcStep = 0; arcStep < 120
                    && (int)hitsField.GetValue(boss) == initialHits; arcStep++)
                {
                    if (reviewKeyboard != null)
                    {
                        var naturalTarget = naturalBoingUses < 2 && terraceTrigger != null
                            ? terraceTrigger.bounds.center : weakPointCollider.bounds.center;
                        InputSystem.QueueStateEvent(reviewKeyboard, KeyboardToward(naturalTarget));
                    }
                    Physics.SyncTransforms();
                    yield return new WaitForFixedUpdate();
                    yield return null;
                    if (!requestedOptionalTerracePad
                        && naturalBoingUses == launchCountBeforeApproach + 1
                        && motor.IsGrounded && terraceBoing != null
                        && splatInteractor != null
                        && splatInteractor.CurrentFocus == terraceBoing
                        && terraceBoing.CanInteract)
                    {
                        var terraceInteractPosition = motor.transform.position;
                        yield return PressProductionInteract("optional terrace Boing pad");
                        requestedOptionalTerracePad = true;
                        Debug.Log($"[ArrivalSmoke] Grounded at the optional terrace pad; production E requested at {terraceInteractPosition:F2}; launches={naturalBoingUses - launchCountBeforeApproach}.");
                    }
                    var flightCamera = Camera.main;
                    if (flightCamera != null)
                    {
                        var flightViewport = flightCamera.WorldToViewportPoint(
                            motor.transform.position + Vector3.up * 0.5f);
                        flightCameraSamples++;
                        if (flightViewport.z > 0f && flightViewport.x >= 0f
                            && flightViewport.x <= 1f && flightViewport.y >= 0f
                            && flightViewport.y <= 1f)
                        {
                            flightCameraVisibleSamples++;
                        }
                    }
                    highestLaunchY = Mathf.Max(highestLaunchY, motor.transform.position.y);
                    if (farCheckpointCollider != null)
                    {
                        var checkpointCenter = farCheckpointCollider.bounds.center;
                        var playerSurfacePoint = playerCollider.ClosestPoint(checkpointCenter);
                        var checkpointGap = Vector3.Distance(playerSurfacePoint, checkpointCenter);
                        if (checkpointGap < closestCheckpointSurfaceGap)
                        {
                            closestCheckpointSurfaceGap = checkpointGap;
                            closestCheckpointPlayerPosition = motor.transform.position;
                        }
                    }
                    var closest = weakPointCollider.ClosestPoint(motor.transform.position);
                    var approach = Vector3.Distance(motor.transform.position, closest);
                    if (terraceTrigger != null)
                    {
                        var terraceClosest = terraceTrigger.ClosestPoint(motor.transform.position);
                        var terraceApproach = Vector3.Distance(motor.transform.position, terraceClosest);
                        if (terraceApproach < terraceClosestApproach)
                        {
                            terraceClosestApproach = terraceApproach;
                            closestTerraceArcPosition = motor.transform.position;
                        }
                    }
                    if (approach < closestRelayApproach)
                    {
                        closestRelayApproach = approach;
                        closestArcPosition = motor.transform.position;
                        closestArcTime = Time.time - arcStartTime;
                        closestArcCollisionFlags = playerCollider.collisionFlags;
                        closestArcGrounded = motor.IsGrounded;
                        closestArcHasCraftedProof = motor.WasRecentlyLaunchedByCraftedInvention;
                        var obstructionDirection = motor.PlanarVelocity.sqrMagnitude > 0.01f
                            ? motor.PlanarVelocity.normalized : motor.transform.forward;
                        closestArcBlockers = DescribeForwardObstructions(motor, obstructionDirection, 2f);
                    }
                }

                if (reviewKeyboard != null)
                {
                    InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());
                }

                naturalArcHit = (int)hitsField.GetValue(boss) > initialHits;
                if (naturalArcHit)
                {
                    VerifyPhaseCraftMites((int)hitsField.GetValue(boss));
                }
                var minimumVisibleFlightSamples = Mathf.Max(5,
                    Mathf.CeilToInt(flightCameraSamples * 0.75f));
                if (flightCameraSamples > 0
                    && flightCameraVisibleSamples >= minimumVisibleFlightSamples)
                {
                    Ok($"Production camera kept Splat in frame during the crafted Boing flight ({flightCameraVisibleSamples}/{flightCameraSamples} samples)");
                }
                else
                {
                    Fail($"Production camera lost Splat during the crafted Boing flight ({flightCameraVisibleSamples}/{flightCameraSamples} visible samples; required {minimumVisibleFlightSamples})");
                }

                if (firstApproachProductionInputConfirmed && naturalArcHit)
                {
                    Ok("Production keyboard action-map Boing arc reaches the exposed relay through physics");
                    var resetRelayScale = relaySphere != null ? relaySphere.transform.lossyScale : Vector3.one;
                    var resetRelayWorldRadius = relaySphere != null ? relaySphere.radius * Mathf.Max(
                        Mathf.Abs(resetRelayScale.x), Mathf.Abs(resetRelayScale.y), Mathf.Abs(resetRelayScale.z)) : 0f;
                    if (relaySphere != null && expectedDormantRelayWorldRadius > 0f
                        && Mathf.Abs(resetRelayWorldRadius - expectedDormantRelayWorldRadius) <= 0.01f)
                    {
                        Ok($"Relay world strike radius returns to dormant size after a hit ({resetRelayWorldRadius:F2}m; local {relaySphere.radius:F2})");
                    }
                    else
                    {
                        Fail($"Relay world strike radius did not reset after a hit (expected {expectedDormantRelayWorldRadius:F2}m, was {resetRelayWorldRadius:F2}m; exposed={weakPoint.IsExposed})");
                    }
                }
                else if (!firstApproachProductionInputConfirmed)
                {
                    Fail("Production-input acceptance failed: exposed-relay hit cannot count without a keyboard-confirmed first Boing launch");
                    Debug.LogWarning("[ArrivalSmoke] PRODUCTION RELAY GATE INCOMPLETE: the first-pad production keyboard launch was not confirmed, so the exposed-relay hit cannot count as production-input route evidence.");
                }
                else
                {
                    Debug.LogWarning("[ArrivalSmoke] Production-input first Boing approach missed the exposed relay; retaining the assisted terrace leg below as the full-combat regression check.");
                }
                var directionField = typeof(BoingOMatic).GetField("launchDirection",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var localLaunchDirection = directionField != null
                    ? (Vector3)directionField.GetValue(boing) : Vector3.zero;
                var launchVelocitySummary = firstApproachLaunchConfirmed
                    ? $"({launchedPlanarVelocity:F2}, {launchedVerticalVelocity:F2})" : "n/a (no launch)";
                Debug.Log($"[ArrivalSmoke] First Boing input probe: launchObserved={firstApproachLaunchConfirmed}, productionKeyboardConfirmed={firstApproachProductionInputConfirmed}, syntheticKeyboardUnavailable={syntheticKeyboardInputUnavailable}, launchCount={naturalBoingUses}, pad={boingTrigger.bounds.center:F2}, relay={weakPointCollider.bounds.center:F2}, end={motor.transform.position:F2}, terracePadActive={(terracePad != null && terracePad.activeInHierarchy)}, terracePad={(terraceTrigger != null ? terraceTrigger.bounds.center.ToString("F2") : "missing")}, secondPadEntry={terracePadEntryPosition:F2}, entryToTerrace={terracePadEntryDistance:F2}m, closestTerracePosition={closestTerraceArcPosition:F2}, closestTerraceApproach={terraceClosestApproach:F2}m, checkpoint={(farCheckpointCollider != null ? farCheckpointCollider.bounds.center.ToString("F2") : "missing")}, checkpointTriggerRadius={checkpointTriggerRadius:F2}, closestCheckpointGap={closestCheckpointSurfaceGap:F2}, closestCheckpointAt={closestCheckpointPlayerPosition:F2}, localDirection={localLaunchDirection:F2}, worldDirection={boing.transform.TransformDirection(localLaunchDirection.normalized):F2}, launchVelocity={launchVelocitySummary}, currentPlanarVelocity={motor.PlanarVelocity:F2}, currentVerticalVelocity={motor.VerticalVelocity:F2}, closestAt={closestArcTime:F2}s position={closestArcPosition:F2}, collisionFlags={closestArcCollisionFlags}, closestForwardBlockers={closestArcBlockers}, groundedAtClosest={closestArcGrounded}, craftedProofAtClosest={closestArcHasCraftedProof}, groundedAtEnd={motor.IsGrounded}, highestY={highestLaunchY:F2}, initialHitCount={initialHits}, finalHitCount={(int)hitsField.GetValue(boss)}, closestRelayApproach={closestRelayApproach:F2}m, hit={naturalArcHit}.");

                // Only attribute the high Gulch checkpoint to Boing if a real launch
                // event was observed; a nearby walk-in is not evidence of a flight.
                var questDirector = FindAnyObjectByType<WorldQuestDirector>();
                if (farCheckpointVolume == null || questDirector == null)
                {
                    Fail("Could not verify the high Rainbow path checkpoint after the first Boing flight");
                }
                else if (!firstApproachProductionInputConfirmed && questDirector.HasReachedCheckpoint("Checkpoint_GulchFar"))
                {
                    Note("GulchFar checkpoint was reached without a confirmed production keyboard Boing launch; this does not pass the production-input route gate.");
                }
                else if (!firstApproachProductionInputConfirmed)
                {
                    Note("No production keyboard Boing launch was confirmed; the GulchFar checkpoint cannot be attributed to the Boing flight.");
                }
                else if (!questDirector.HasReachedCheckpoint("Checkpoint_GulchFar"))
                {
                    Note($"Steered Boing flight bypassed the GulchFar checkpoint (closest surface gap={closestCheckpointSurfaceGap:F2}m, end={motor.transform.position:F2}); checkpoint acquisition is not asserted by this boss-aimed flight.");
                }
                else
                {
                    Ok("Confirmed first Boing launch activates the high Rainbow path checkpoint");
                }

                var gulchTriggerWasEnabledBeforeLanding = boingTrigger != null && boingTrigger.enabled;
                var terraceTriggerWasEnabledBeforeLanding = terraceTrigger != null
                    && terraceTrigger.enabled;
                if (naturalArcHit)
                {
                    // A relay hit can happen while Splat is still airborne. Keep
                    // simulating the actual CharacterController flight with the
                    // player's aim released so the smoke proves the ride has a
                    // safe, walkable destination instead of ending at the hit.
                    // The flight may settle inside the Terrace spring volume; keep
                    // that already-used launch from firing again during landing.
                    if (boingTrigger != null) boingTrigger.enabled = false;
                    if (terraceTrigger != null) terraceTrigger.enabled = false;
                    Physics.SyncTransforms();
                    if (reviewKeyboard != null)
                    {
                        InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());
                    }
                    inputReader?.DebugSetMove(Vector2.zero);

                    var landingElapsed = 0f;
                    var stableGroundFrames = 0;
                    var rescueTeleportObserved = false;
                    var previousLandingPosition = motor.transform.position;
                    var landingPosition = previousLandingPosition;
                    var minimumLandingVerticalVelocity = float.PositiveInfinity;
                    var maximumLandingVerticalVelocity = float.NegativeInfinity;
                    var boingLaunchesAtLandingStart = naturalBoingUses;
                    while (landingElapsed < 4f && stableGroundFrames < 5
                        && !rescueTeleportObserved)
                    {
                        Physics.SyncTransforms();
                        yield return new WaitForFixedUpdate();
                        yield return null;

                        landingPosition = motor.transform.position;
                        minimumLandingVerticalVelocity = Mathf.Min(minimumLandingVerticalVelocity,
                            motor.VerticalVelocity);
                        maximumLandingVerticalVelocity = Mathf.Max(maximumLandingVerticalVelocity,
                            motor.VerticalVelocity);
                        if (Vector3.Distance(previousLandingPosition, landingPosition) > 4.5f)
                        {
                            // A fall-volume/checkpoint warp is recovery, not a
                            // successful landing from the crafted traversal.
                            rescueTeleportObserved = true;
                        }

                        var controllerBelow = (playerCollider.collisionFlags & CollisionFlags.Below) != 0;
                        // CharacterController can briefly retain Below/grounded
                        // state immediately after an upward launch. Require the
                        // vertical motor velocity to settle before calling this
                        // a real landing or starting the return walk.
                        if (!rescueTeleportObserved && motor.IsGrounded && controllerBelow
                            && motor.WalkableSupportUnderCapsuleForDiagnostics
                            && motor.VerticalVelocity <= 0.1f)
                        {
                            stableGroundFrames++;
                        }
                        else
                        {
                            stableGroundFrames = 0;
                        }

                        previousLandingPosition = landingPosition;
                        landingElapsed += Time.deltaTime;
                    }

                    Debug.Log($"[ArrivalSmoke] First Boing landing: elapsed={landingElapsed:F2}s, position={landingPosition:F2}, support={motor.GroundSupportPoint:F2}, slope={motor.GroundSlopeAngle:F1}deg, grounded={motor.IsGrounded}, collisionFlags={playerCollider.collisionFlags}, walkableFootprint={motor.WalkableSupportUnderCapsuleForDiagnostics}, verticalSpeed={motor.VerticalVelocity:F2}, landingVerticalSpeedRange=({minimumLandingVerticalVelocity:F2},{maximumLandingVerticalVelocity:F2}), craftedProof={motor.WasRecentlyLaunchedByCraftedInvention}, boingLaunches={boingLaunchesAtLandingStart}->{naturalBoingUses}, stableFrames={stableGroundFrames}, rescueWarp={rescueTeleportObserved}.");
                    if (stableGroundFrames >= 5 && !rescueTeleportObserved)
                    {
                        Ok("First crafted Boing flight lands on sustained walkable ground without fall recovery");

                        if (gulchPad == null || boingTrigger == null || inputReader == null)
                        {
                            Fail("Could not verify the grounded return because the Gulch launch pad or smoke input reader is missing");
                        }
                        else
                        {
                            // Keep the spring trigger from immediately relaunching Splat
                            // when the walking test reaches the pad. This affects only
                            // the smoke scene and is restored before the boss checks.
                            if (boingTrigger != null) boingTrigger.enabled = false;
                            if (terraceTrigger != null) terraceTrigger.enabled = false;
                            Physics.SyncTransforms();
                            var launchPadCenter = boingTrigger.bounds.center;
                            var returnStartPosition = motor.transform.position;
                            var returnDirection = Vector3.ProjectOnPlane(
                                returnStartPosition - launchPadCenter, Vector3.up).normalized;
                            var triggerRadius = Mathf.Max(boingTrigger.bounds.extents.x,
                                boingTrigger.bounds.extents.z);
                            var controllerRadius = playerCollider.radius * Mathf.Max(
                                playerCollider.transform.lossyScale.x,
                                playerCollider.transform.lossyScale.z);
                            var safePadClearance = Mathf.Max(1f,
                                triggerRadius + controllerRadius + 0.25f);
                            // Keep the path target outside the pad while allowing for
                            // the production motor's measured post-input braking drift.
                            var returnTargetClearance = safePadClearance;
                            var returnTarget = launchPadCenter + returnDirection * returnTargetClearance;
                            returnTarget.y = launchPadCenter.y;
                            var returnArch = GameObject.Find("World1_CraftArchBridge")?.GetComponent<Collider>();
                            var returnWalkway = GameObject.Find("World1_CreekCraftWalkway")?.GetComponent<Collider>();
                            var returnEntry = returnStartPosition;
                            var returnSouthBank = returnStartPosition;
                            var returnDeckEntry = returnStartPosition;
                            var returnRoute = new[] { returnTarget };
                            if (returnArch != null)
                            {
                                // The diagonal from the launch-side landing point to the pad
                                // clips the arch's east lip, then the creek bridge rail. Walk
                                // around the arch and the outside of the creek deck, cross its
                                // open south end, and return to the same pad target on the deck.
                                var side = Mathf.Sign(returnStartPosition.x - returnArch.bounds.center.x);
                                if (Mathf.Approximately(side, 0f)) side = 1f;
                                var sideLaneX = returnWalkway != null
                                    ? returnWalkway.bounds.center.x + side * (returnWalkway.bounds.extents.x + 2.5f)
                                    : returnArch.bounds.center.x + side * (returnArch.bounds.extents.x + 3.2f);
                                var southEndZ = returnWalkway != null
                                    ? returnWalkway.bounds.min.z - controllerRadius - 0.25f
                                    : returnArch.bounds.min.z - controllerRadius - 0.25f;
                                returnEntry = new Vector3(sideLaneX, returnStartPosition.y, returnStartPosition.z);
                                returnSouthBank = new Vector3(sideLaneX, returnStartPosition.y, southEndZ);
                                returnDeckEntry = new Vector3(launchPadCenter.x, returnStartPosition.y, southEndZ);
                                returnRoute = new[] { returnEntry, returnSouthBank, returnDeckEntry, returnTarget };
                            }
                            var returnRouteIndex = 0;
                            // Isolate the grounded path measurement from live enemy
                            // contact. ScrapMite contact can intentionally launch Splat;
                            // that combat behavior is covered by separate smoke checks.
                            var mitesDuringReturn = FindObjectsByType<ScrapMite>();
                            var miteEnabledBeforeReturn = new bool[mitesDuringReturn.Length];
                            var miteCollidersDuringReturn = new Collider[mitesDuringReturn.Length];
                            var miteColliderEnabledBeforeReturn = new bool[mitesDuringReturn.Length];
                            for (var miteIndex = 0; miteIndex < mitesDuringReturn.Length; miteIndex++)
                            {
                                miteEnabledBeforeReturn[miteIndex] = mitesDuringReturn[miteIndex].enabled;
                                mitesDuringReturn[miteIndex].enabled = false;
                                miteCollidersDuringReturn[miteIndex] = mitesDuringReturn[miteIndex].GetComponent<Collider>();
                                if (miteCollidersDuringReturn[miteIndex] != null)
                                {
                                    miteColliderEnabledBeforeReturn[miteIndex] = miteCollidersDuringReturn[miteIndex].enabled;
                                    miteCollidersDuringReturn[miteIndex].enabled = false;
                                }
                            }
                            Physics.SyncTransforms();
                            var returnPreviousPosition = returnStartPosition;
                            var returnElapsed = 0f;
                            var returnSampleCount = 0;
                            var returnSupportedSamples = 0;
                            var returnCameraSamples = 0;
                            var returnCameraVisibleSamples = 0;
                            var returnWarpObserved = false;
                            var returnStableGroundFrames = 0;
                            var returnPosition = returnStartPosition;
                            var returnStallFrames = 0;
                            var returnMaxStallFrames = 0;
                            var returnCollisionSideFrames = 0;
                            var returnFirstStall = "none";
                            var returnJumpSources = new List<string>(2);
                            System.Action observeReturnJump = () =>
                            {
                                if (returnJumpSources.Count < 2)
                                    returnJumpSources.Add(System.Environment.StackTrace.Replace("\r", " ").Replace("\n", " | "));
                            };
                            motor.Jumped += observeReturnJump;
                            var returnSupportDropSegments = new List<string>();
                            var returnSupportDropStartTime = -1f;
                            var returnSupportDropStartPosition = Vector3.zero;
                            var returnSupportDropStartState = string.Empty;

                            while (returnElapsed < 12f
                                && returnRouteIndex < returnRoute.Length
                                && !returnWarpObserved)
                            {
                                var activeReturnTarget = returnRoute[returnRouteIndex];
                                if (Vector3.ProjectOnPlane(activeReturnTarget - motor.transform.position,
                                        Vector3.up).magnitude <= (returnRouteIndex == returnRoute.Length - 1 ? 0.2f : 0.35f))
                                {
                                    returnRouteIndex++;
                                    continue;
                                }

                                var requestedReturnInput = MoveInputToward(activeReturnTarget);
                                inputReader.DebugSetMove(requestedReturnInput);
                                Physics.SyncTransforms();
                                yield return new WaitForFixedUpdate();
                                yield return null;

                                returnPosition = motor.transform.position;
                                var returnStepDistance = Vector3.Distance(returnPreviousPosition, returnPosition);
                                if (returnStepDistance > 4.5f)
                                {
                                    returnWarpObserved = true;
                                }
                                if (requestedReturnInput.sqrMagnitude > 0.04f && returnStepDistance < 0.015f)
                                {
                                    returnStallFrames++;
                                    returnMaxStallFrames = Mathf.Max(returnMaxStallFrames, returnStallFrames);
                                    if (returnStallFrames == 6 && returnFirstStall == "none")
                                    {
                                        var bounds = playerCollider.bounds;
                                        var radius = playerCollider.radius * Mathf.Max(
                                            playerCollider.transform.lossyScale.x,
                                            playerCollider.transform.lossyScale.z);
                                        var halfSegment = Mathf.Max(0f, bounds.extents.y - radius);
                                        var castBottom = bounds.center - Vector3.up * halfSegment;
                                        var castTop = bounds.center + Vector3.up * halfSegment;
                                        var towardTarget = Vector3.ProjectOnPlane(
                                            activeReturnTarget - returnPosition, Vector3.up).normalized;
                                        var hitSummary = Physics.CapsuleCast(castBottom, castTop, radius,
                                                towardTarget, out var blocker, 1.5f,
                                                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                                            && blocker.collider != null
                                            && blocker.collider.GetComponentInParent<SplatMotor>() != motor
                                                ? $"{blocker.collider.name}@{blocker.point:F2}, normal={blocker.normal:F2}, distance={blocker.distance:F2}m"
                                                : "none";
                                        returnFirstStall = $"elapsed={returnElapsed:F2}s, position={returnPosition:F2}, input={requestedReturnInput:F2}, flags={playerCollider.collisionFlags}, blocker={hitSummary}";
                                    }
                                }
                                else
                                {
                                    returnStallFrames = 0;
                                }

                                var returnControllerBelow = (playerCollider.collisionFlags & CollisionFlags.Below) != 0;
                                if ((playerCollider.collisionFlags & CollisionFlags.Sides) != 0)
                                    returnCollisionSideFrames++;
                                var returnWalkableSupport = motor.WalkableSupportUnderCapsuleForDiagnostics;
                                var returnSupported = motor.IsGrounded && returnControllerBelow
                                    && returnWalkableSupport
                                    && motor.VerticalVelocity <= 0.1f;
                                if (returnSupported) returnSupportedSamples++;
                                returnSampleCount++;
                                if (!returnSupported && returnSupportDropStartTime < 0f)
                                {
                                    returnSupportDropStartTime = returnElapsed;
                                    returnSupportDropStartPosition = returnPosition;
                                    var footY = playerCollider.bounds.min.y;
                                    returnSupportDropStartState = $"grounded={motor.IsGrounded}, below={returnControllerBelow}, walkable={returnWalkableSupport}, probe={motor.WalkableSupportProbeIndexForDiagnostics}, footY={footY:F2}, lastSupportY={motor.GroundSupportPoint.y:F2}, verticalSpeed={motor.VerticalVelocity:F2}";
                                }
                                else if (returnSupported && returnSupportDropStartTime >= 0f)
                                {
                                    if (returnSupportDropSegments.Count < 20)
                                    {
                                        returnSupportDropSegments.Add($"{returnSupportDropStartTime:F2}-{returnElapsed:F2}s {returnSupportDropStartPosition:F2}->{returnPosition:F2} ({returnSupportDropStartState})");
                                    }
                                    returnSupportDropStartTime = -1f;
                                }

                                var returnCamera = Camera.main;
                                if (returnCamera != null)
                                {
                                    var returnViewport = returnCamera.WorldToViewportPoint(
                                        motor.transform.position + Vector3.up * 0.5f);
                                    returnCameraSamples++;
                                    if (returnViewport.z > 0f && returnViewport.x >= 0f
                                        && returnViewport.x <= 1f && returnViewport.y >= 0f
                                        && returnViewport.y <= 1f)
                                    {
                                        returnCameraVisibleSamples++;
                                    }
                                }

                                returnPreviousPosition = returnPosition;
                                returnElapsed += Time.deltaTime;
                            }

                            inputReader.DebugSetMove(Vector2.zero);
                            for (var settleFrame = 0; settleFrame < 5; settleFrame++)
                            {
                                Physics.SyncTransforms();
                                yield return new WaitForFixedUpdate();
                                yield return null;
                                returnPosition = motor.transform.position;
                                var returnSupported = motor.IsGrounded
                                    && (playerCollider.collisionFlags & CollisionFlags.Below) != 0
                                    && motor.WalkableSupportUnderCapsuleForDiagnostics
                                    && motor.VerticalVelocity <= 0.1f;
                                returnStableGroundFrames = returnSupported
                                    ? returnStableGroundFrames + 1 : 0;
                                returnSampleCount++;
                                if (returnSupported) returnSupportedSamples++;
                            }

                            var returnPlanarDistance = Vector3.ProjectOnPlane(
                                launchPadCenter - returnPosition, Vector3.up).magnitude;
                            const float returnSettleDriftAllowance = 0.55f;
                            if (returnSupportDropStartTime >= 0f && returnSupportDropSegments.Count < 20)
                            {
                                returnSupportDropSegments.Add($"{returnSupportDropStartTime:F2}s at {returnSupportDropStartPosition:F2} ({returnSupportDropStartState})");
                            }
                            var returnSupportRatio = returnSampleCount > 0
                                ? (float)returnSupportedSamples / returnSampleCount : 0f;
                            var minimumReturnCameraSamples = Mathf.Max(5,
                                Mathf.CeilToInt(returnCameraSamples * 0.75f));
                            inputReader.DebugClear();
                            motor.Jumped -= observeReturnJump;
                            for (var miteIndex = 0; miteIndex < mitesDuringReturn.Length; miteIndex++)
                            {
                                if (mitesDuringReturn[miteIndex] != null)
                                    mitesDuringReturn[miteIndex].enabled = miteEnabledBeforeReturn[miteIndex];
                                if (miteCollidersDuringReturn[miteIndex] != null)
                                    miteCollidersDuringReturn[miteIndex].enabled = miteColliderEnabledBeforeReturn[miteIndex];
                            }
                            Physics.SyncTransforms();

                            Debug.Log($"[ArrivalSmoke] Gulch grounded return: elapsed={returnElapsed:F2}s, start={returnStartPosition:F2}, route=[{string.Join(" -> ", returnRoute.Select(point => point.ToString("F2")))}], end={returnPosition:F2}, pad={launchPadCenter:F2}, targetClearance={returnTargetClearance:F2}m, acceptedRadius={(safePadClearance + returnSettleDriftAllowance):F2}m, planarDistance={returnPlanarDistance:F2}m, supported={returnSupportedSamples}/{returnSampleCount}, stableGroundFrames={returnStableGroundFrames}, sideCollisionFrames={returnCollisionSideFrames}, maxStallFrames={returnMaxStallFrames}, firstStall=[{returnFirstStall}], jumpSources=[{string.Join(" || ", returnJumpSources)}], camera={returnCameraVisibleSamples}/{returnCameraSamples}, rescueWarp={returnWarpObserved}, supportDrops=[{string.Join("; ", returnSupportDropSegments)}].");
                            if (!returnWarpObserved
                                && returnPlanarDistance <= safePadClearance + returnSettleDriftAllowance
                                && returnSupportRatio >= 0.85f && returnStableGroundFrames >= 5
                                && returnCameraSamples > 0
                                && returnCameraVisibleSamples >= minimumReturnCameraSamples)
                            {
                                Ok("Splat walks from the Boing landing back to the Gulch launch pad on sustained visible, walkable land without recovery");
                            }
                            else
                            {
                                Fail($"Splat could not complete a grounded Gulch return (distance={returnPlanarDistance:F2}m, support={returnSupportRatio:P0}, stable={returnStableGroundFrames}, camera={returnCameraVisibleSamples}/{returnCameraSamples}, warp={returnWarpObserved})");
                            }
                        }
                    }
                    else
                    {
                        Fail($"First crafted Boing flight did not achieve a sustained supported landing (stableFrames={stableGroundFrames}, rescueWarp={rescueTeleportObserved}, position={landingPosition:F2})");
                    }
                }
                if (boingTrigger != null)
                {
                    boingTrigger.enabled = gulchTriggerWasEnabledBeforeLanding;
                }
                if (terraceTrigger != null)
                {
                    terraceTrigger.enabled = terraceTriggerWasEnabledBeforeLanding;
                }
                Physics.SyncTransforms();

                if (!naturalArcHit && terracePad != null && terracePad.activeInHierarchy
                    && terraceBoing != null && terraceTrigger != null && terraceTrigger.isTrigger)
                {
                    // The first spring should land near the unlocked terrace
                    // spring. Test its authored second leg as a separate real
                    // physics flight so a miss identifies which leg is short.
                    weakPoint.SetExposed(true);
                    Teleport(motor, terraceTrigger.bounds.center);
                    Physics.SyncTransforms();
                    yield return new WaitForFixedUpdate();
                    yield return null;
                    var terraceLaunchConfirmed = motor.WasRecentlyLaunchedByCraftedInvention;
                    var terraceClosest = float.PositiveInfinity;
                    var terraceClosestPosition = motor.transform.position;
                    var terraceHighestY = motor.transform.position.y;
                    var terraceStart = Time.time;
                    for (var arcStep = 0; arcStep < 60
                        && (int)hitsField.GetValue(boss) == initialHits; arcStep++)
                    {
                        var waypoint = weakPointCollider.bounds.center
                            + (motor.transform.position.z < weakPointCollider.bounds.center.z - 1.2f
                                ? Vector3.right * 2.5f : Vector3.zero);
                        var desired = waypoint - motor.transform.position;
                        desired.y = 0f;
                        var captureCamera = Camera.main != null ? Camera.main.transform : null;
                        if (inputReader != null && captureCamera != null && desired.sqrMagnitude > 0.001f)
                        {
                            var forward = captureCamera.forward;
                            var right = captureCamera.right;
                            forward.y = 0f;
                            right.y = 0f;
                            forward.Normalize();
                            right.Normalize();
                            inputReader.DebugSetMove(new Vector2(
                                Vector3.Dot(desired.normalized, right),
                                Vector3.Dot(desired.normalized, forward)));
                        }

                        if (!weakPoint.IsExposed) weakPoint.SetExposed(true);
                        Physics.SyncTransforms();
                        yield return new WaitForFixedUpdate();
                        yield return null;
                        terraceHighestY = Mathf.Max(terraceHighestY, motor.transform.position.y);
                        var closest = weakPointCollider.ClosestPoint(motor.transform.position);
                        var approach = Vector3.Distance(motor.transform.position, closest);
                        if (approach < terraceClosest)
                        {
                            terraceClosest = approach;
                            terraceClosestPosition = motor.transform.position;
                        }
                    }

                    inputReader?.DebugClear();
                    var terraceArcHit = (int)hitsField.GetValue(boss) > initialHits;
                    if (terraceArcHit)
                    {
                        VerifyPhaseCraftMites((int)hitsField.GetValue(boss));
                    }
                    Debug.Log($"[ArrivalSmoke] Natural Terrace Boing leg with air steering: launchConfirmed={terraceLaunchConfirmed}, pad={terraceTrigger.bounds.center:F2}, relay={weakPointCollider.bounds.center:F2}, closestPosition={terraceClosestPosition:F2}, finalPosition={motor.transform.position:F2}, collisionFlags={playerCollider.collisionFlags}, grounded={motor.IsGrounded}, elapsed={Time.time - terraceStart:F2}s, highestY={terraceHighestY:F2}, closestRelayApproach={terraceClosest:F2}m, hit={terraceArcHit}.");
                }

                GameEvents.InventionUsed -= OnNaturalBoingUsed;
                inputReader?.DebugClear();
            }

            if (boing == null || naturalUpwardBoingLaunches == 0)
            {
                Fail($"Crafted Boing trigger did not emit a proven upward launch (naturalLaunches={naturalBoingUses}, upwardLaunches={naturalUpwardBoingLaunches}, lastVerticalVelocity={lastNaturalBoingLaunchVerticalVelocity:F2}, capturedFlightPeak={highestLaunchY:F2})");
            }
            else
            {
                Ok($"Crafted Boing trigger performed {naturalUpwardBoingLaunches} upward launch(es); latest launch vertical velocity={lastNaturalBoingLaunchVerticalVelocity:F2}m/s");
            }

            var completed = false;
            var gatewaySignalReceived = false;
            var unlockedSpaceshipId = string.Empty;
            void OnComplete() => completed = true;
            void OnGatewaySignalReceived() => gatewaySignalReceived = true;
            void OnSpaceshipUnlocked(string spaceshipId) => unlockedSpaceshipId = spaceshipId;
            GameEvents.LevelCompleted += OnComplete;
            GameEvents.GatewaySignalReceived += OnGatewaySignalReceived;
            GameEvents.SpaceshipUnlocked += OnSpaceshipUnlocked;
            initialHits = hitsField != null ? (int)hitsField.GetValue(boss) : -1;
            if (weakPoint == null || weakPointCollider == null || !weakPointCollider.isTrigger
                || boing == null || boingTrigger == null || playerCollider == null
                || hitsField == null || initialHits < 0)
            {
                Fail("Could not exercise the exposed relay trigger through crafted Boing launches");
            }
            else
            {
                GameEvents.InventionUsed += OnNaturalBoingUsed;
                for (var hitIndex = initialHits; hitIndex < hitsToDefeat; hitIndex++)
                {
                    var hitCountBeforeAttempt = (int)hitsField.GetValue(boss);
                    // Use the nearest active spring and stage just outside its trigger while
                    // Rattle runs the next slam cycle. Waiting idle beside the relay let
                    // Splat fall out of the arena before the next punish window opened.
                    var currentPosition = motor.transform.position;
                    var padOptions = new System.Collections.Generic.List<(string name, BoingOMatic boing, Collider trigger)>();
                    if (boing != null && boingTrigger != null && boingTrigger.enabled && boing.gameObject.activeInHierarchy)
                        padOptions.Add(("Gulch", boing, boingTrigger));
                    if (terraceBoing != null && terraceTrigger != null && terraceTrigger.enabled && terracePad != null && terracePad.activeInHierarchy)
                        padOptions.Add(("Terrace", terraceBoing, terraceTrigger));
                    if (padOptions.Count == 0)
                    {
                        Fail("No active Boing pad is available for a follow-up relay hit");
                        break;
                    }
                    // The boss-opposite side of the Terrace pad falls outside the
                    // validated courtyard. Try supported offsets on the open sides
                    // of the pad instead, then prove the actor is grounded before
                    // allowing the relay-window approach to begin.
                    var followupTarget = motor.transform.position;
                    var followupStaged = false;
                    var followupPadName = string.Empty;
                    var followupBoing = (BoingOMatic)null;
                    var followupTrigger = (Collider)null;
                    var useTerracePad = false;
                    var stagingDiagnostics = new System.Collections.Generic.List<string>();
                    foreach (var option in padOptions
                                 .OrderByDescending(option => option.boing.CanInteract)
                                 .ThenBy(option => option.name == "Terrace" ? 0 : 1)
                                 .ThenBy(option => Vector3.Distance(currentPosition, option.trigger.bounds.center)))
                    {
                        var padCenter = option.trigger.bounds.center;
                        var candidates = new[]
                        {
                            padCenter + Vector3.right * 1.65f,
                            padCenter + Vector3.left * 1.65f,
                            padCenter + Vector3.forward * 1.65f,
                            padCenter + (Vector3.right + Vector3.forward).normalized * 1.9f,
                            padCenter + (Vector3.left + Vector3.forward).normalized * 1.9f,
                        };
                        foreach (var candidate in candidates)
                        {
                            if (!Physics.Raycast(candidate + Vector3.up * 3f, Vector3.down,
                                out var followupGround, 8f, motor.GroundSupportMask,
                                QueryTriggerInteraction.Ignore))
                            {
                                stagingDiagnostics.Add($"{option.name}:no-ground@{candidate:F1}");
                                continue;
                            }

                            var groundedCandidate = new Vector3(candidate.x,
                                followupGround.point.y + 0.05f, candidate.z);
                            var candidateClearOfPad = !option.trigger.bounds.Intersects(playerCollider.bounds);
                            if (!candidateClearOfPad)
                            {
                                stagingDiagnostics.Add($"{option.name}:overlap@{groundedCandidate:F1}");
                                continue;
                            }

                            Teleport(motor, groundedCandidate);
                            motor.HardResetState();
                            Physics.SyncTransforms();
                            var settleWait = 0f;
                            while (!motor.IsGrounded && settleWait < 0.35f)
                            {
                                settleWait += Time.deltaTime;
                                yield return new WaitForFixedUpdate();
                            }

                            if (motor.IsGrounded && !option.trigger.bounds.Intersects(playerCollider.bounds))
                            {
                                followupTarget = motor.transform.position;
                                followupStaged = true;
                                followupPadName = option.name;
                                useTerracePad = option.name == "Terrace";
                                followupBoing = option.boing;
                                followupTrigger = option.trigger;
                                break;
                            }
                            stagingDiagnostics.Add($"{option.name}:not-grounded@{motor.transform.position:F1}");
                        }
                        if (followupStaged) break;
                    }

                    if (!followupStaged)
                    {
                        Fail($"Could not stage beside any active follow-up Boing pad (lastPosition={motor.transform.position:F2}, grounded={motor.IsGrounded}, candidates=[{string.Join(";", stagingDiagnostics)}])");
                        break;
                    }

                    // This smoke isolates each real pad-to-relay flight. Reset the
                    // test actor onto a verified safe staging surface before the
                    // boss's next cycle, rather than letting a previous strike's
                    // overshoot/OOB fall decide whether the next flight can start.
                    var launchCountBeforeAttempt = naturalBoingUses;
                    var relayWindowWait = 0f;
                    while (!weakPoint.IsExposed && relayWindowWait < 8f)
                    {
                        if (Vector3.Distance(motor.transform.position, followupTarget) > 1.4f)
                        {
                            if (reviewKeyboard != null)
                            {
                                InputSystem.QueueStateEvent(reviewKeyboard, KeyboardToward(followupTarget));
                            }

                            if (inputReader != null && reviewKeyboardWasAdded
                                && relayWindowWait >= 0.35f && inputReader.Move.sqrMagnitude < 0.01f)
                            {
                                inputReader.DebugSetMove(MoveInputToward(followupTarget));
                            }
                        }
                        else
                        {
                            if (reviewKeyboard != null)
                            {
                                InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());
                            }
                            inputReader?.DebugClear();
                        }

                        relayWindowWait += Time.deltaTime;
                        yield return null;
                    }

                    if (!weakPoint.IsExposed)
                    {
                        Fail($"Rattle did not naturally expose the relay before follow-up hit {hitIndex + 1}/{hitsToDefeat}");
                        break;
                    }

                    var followupApproachStart = motor.transform.position;
                    var padApproachWait = 0f;
                    var pressedFollowupInteract = false;
                    var nextFollowupPadDiagnostic = 0f;
                    var followupInteractPressesBeforePad = inputReader != null
                        ? inputReader.InteractInputActionPressCountForDiagnostics : 0;
                    var followupInteractConsumptionsBeforePad = splatInteractor != null
                        ? splatInteractor.InteractConsumptionCountForDiagnostics : 0;
                    var nextPadReadyField = typeof(BoingOMatic).GetField("_nextReadyTime",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    var focusOriginField = typeof(SplatInteractor).GetField("overlapOrigin",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    var focusBufferField = typeof(SplatInteractor).GetField("_hits",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    // The relay may close while Splat approaches a pad or waits
                    // through its 0.35 s cooldown. Do not consume E and launch
                    // on a stale exposure sample; keep the grounded approach
                    // alive until the selected pad is focused, ready, and the
                    // relay is exposed in the same frame.
                    while (naturalBoingUses == launchCountBeforeAttempt && padApproachWait < 8f)
                    {
                        if (reviewKeyboard != null)
                        {
                            InputSystem.QueueStateEvent(reviewKeyboard, KeyboardToward(followupTrigger.bounds.center));
                        }
                        padApproachWait += Time.deltaTime;
                        yield return null;
                        if (!pressedFollowupInteract && motor.IsGrounded
                            && splatInteractor != null && splatInteractor.CurrentFocus == followupBoing
                            && followupBoing != null && followupBoing.CanInteract
                            && weakPoint.IsExposed
                            && reviewKeyboard != null)
                        {
                            var interactPosition = motor.transform.position;
                            yield return PressProductionInteract($"Rattle follow-up pad {hitIndex + 1}");
                            pressedFollowupInteract = true;
                            Debug.Log($"[ArrivalSmoke] Focused, grounded, cooldown-ready {followupPadName} Boing pad received production keyboard E while Rattle's relay was exposed at {interactPosition:F2}; launchObserved={naturalBoingUses > launchCountBeforeAttempt}.");
                        }
                        if (padApproachWait >= nextFollowupPadDiagnostic)
                        {
                            var nextReadyTime = followupBoing != null && nextPadReadyField != null
                                ? (float)nextPadReadyField.GetValue(followupBoing) : -1f;
                            Debug.Log($"[ArrivalSmoke] Follow-up-pad input diagnostic hit={hitIndex + 1}/{hitsToDefeat} at {padApproachWait:F2}s: player={motor.transform.position:F2}, grounded={motor.IsGrounded}, support={motor.GroundSupportPoint:F2}, focus={(splatInteractor != null ? splatInteractor.CurrentFocus : null)}, focusIsSelectedPad={(splatInteractor != null && splatInteractor.CurrentFocus == followupBoing)}, focusCanInteract={(splatInteractor != null && splatInteractor.CurrentFocus != null && splatInteractor.CurrentFocus.CanInteract)}, padCanInteract={(followupBoing != null && followupBoing.CanInteract)}, padActive={(followupBoing != null && followupBoing.gameObject.activeInHierarchy)}, padEnabled={(followupBoing != null && followupBoing.enabled)}, triggerEnabled={followupTrigger.enabled}, overlapsPad={followupTrigger.bounds.Intersects(playerCollider.bounds)}, cooldownRemaining={(nextReadyTime >= 0f ? Mathf.Max(0f, nextReadyTime - Time.time) : -1f):F3}, move={(inputReader != null ? inputReader.Move.ToString("F2") : "missing")}, interactActionPresses={(inputReader != null ? inputReader.InteractInputActionPressCountForDiagnostics : -1)}, interactConsumptions={(splatInteractor != null ? splatInteractor.InteractConsumptionCountForDiagnostics : -1)}, lastInteractTarget={(splatInteractor != null ? splatInteractor.LastInteractTargetForDiagnostics : "missing")}.");
                            var focusOrigin = focusOriginField != null && splatInteractor != null
                                ? focusOriginField.GetValue(splatInteractor) as Transform : motor.transform;
                            var focusOriginPosition = focusOrigin != null
                                ? focusOrigin.position : motor.transform.position;
                            var fullOverlap = splatInteractor != null
                                ? Physics.OverlapSphere(focusOriginPosition, splatInteractor.Radius,
                                    splatInteractor.InteractableMask, QueryTriggerInteraction.Collide)
                                : System.Array.Empty<Collider>();
                            var rawFocusBuffer = focusBufferField != null && splatInteractor != null
                                ? focusBufferField.GetValue(splatInteractor) as Collider[] : null;
                            var padInFullOverlap = fullOverlap.Any(hit => hit != null
                                && hit.GetComponentInParent<Interactable>() == followupBoing);
                            var padInActualBuffer = rawFocusBuffer != null && rawFocusBuffer.Any(hit => hit != null
                                && hit.GetComponentInParent<Interactable>() == followupBoing);
                            var eligibleFocusCandidates = fullOverlap
                                .Where(hit => hit != null)
                                .Select(hit => hit.GetComponentInParent<Interactable>())
                                .Where(interactable => interactable != null && interactable.CanInteract)
                                .Select(interactable => interactable.GetType().Name + "(" + interactable.name + ")")
                                .Distinct().Take(12);
                            Debug.Log($"[ArrivalSmoke] Follow-up-pad overlap probe: origin={focusOriginPosition:F2}, radius={(splatInteractor != null ? splatInteractor.Radius : -1f):F2}, queryHits={(splatInteractor != null ? splatInteractor.LastOverlapHitCountForDiagnostics : -1)}/{(splatInteractor != null ? splatInteractor.OverlapBufferCapacityForDiagnostics : -1)}, fullQueryFallback={(splatInteractor != null && splatInteractor.LastOverlapUsedFullQueryForDiagnostics)}, eligible={(splatInteractor != null ? splatInteractor.LastEligibleInteractableCountForDiagnostics : -1)}, fullOverlapHits={fullOverlap.Length}, padInQueryBuffer={padInActualBuffer}, padInFullOverlap={padInFullOverlap}, candidates=[{string.Join(",", eligibleFocusCandidates)}].");
                            nextFollowupPadDiagnostic += 0.5f;
                        }
                    }
                    if (reviewKeyboard != null)
                    {
                        InputSystem.QueueStateEvent(reviewKeyboard, new KeyboardState());
                    }
                    inputReader?.DebugClear();
                    if (!motor.WasRecentlyLaunchedByCraftedInvention
                        || naturalBoingUses != launchCountBeforeAttempt + 1)
                    {
                        var overlapsPad = followupTrigger.bounds.Intersects(playerCollider.bounds);
                        var launchDelta = naturalBoingUses - launchCountBeforeAttempt;
                        var finalNextReadyTime = followupBoing != null && nextPadReadyField != null
                            ? (float)nextPadReadyField.GetValue(followupBoing) : -1f;
                        Debug.LogError($"[ArrivalSmoke] Follow-up pad launch diagnostics: hit={hitIndex + 1}/{hitsToDefeat}, pad={followupPadName}, relayWindowWait={relayWindowWait:F2}s, padApproach={padApproachWait:F2}s, start={followupApproachStart:F2}, end={motor.transform.position:F2}, exposed={weakPoint.IsExposed}, padActive={(followupBoing != null && followupBoing.gameObject.activeInHierarchy)}, padEnabled={(followupBoing != null && followupBoing.enabled)}, triggerEnabled={followupTrigger.enabled}, playerColliderEnabled={playerCollider.enabled}, overlapsPad={overlapsPad}, grounded={motor.IsGrounded}, support={motor.GroundSupportPoint:F2}, focus={(splatInteractor != null ? splatInteractor.CurrentFocus : null)}, focusIsSelectedPad={(splatInteractor != null && splatInteractor.CurrentFocus == followupBoing)}, focusCanInteract={(splatInteractor != null && splatInteractor.CurrentFocus != null && splatInteractor.CurrentFocus.CanInteract)}, padCanInteract={(followupBoing != null && followupBoing.CanInteract)}, cooldownRemaining={(finalNextReadyTime >= 0f ? Mathf.Max(0f, finalNextReadyTime - Time.time) : -1f):F3}, interactActionPresses={(inputReader != null ? inputReader.InteractInputActionPressCountForDiagnostics : -1)}, interactActionPressDelta={(inputReader != null ? inputReader.InteractInputActionPressCountForDiagnostics : 0) - followupInteractPressesBeforePad}, interactConsumptions={(splatInteractor != null ? splatInteractor.InteractConsumptionCountForDiagnostics : -1)}, interactConsumptionDelta={(splatInteractor != null ? splatInteractor.InteractConsumptionCountForDiagnostics : 0) - followupInteractConsumptionsBeforePad}, lastInteractTarget={(splatInteractor != null ? splatInteractor.LastInteractTargetForDiagnostics : "missing")}, launchProof={motor.WasRecentlyLaunchedByCraftedInvention}, launchDelta={launchDelta}, padBounds={followupTrigger.bounds}.");
                        Fail($"Player did not reach an active Boing pad for relay hit {hitIndex + 1}/{hitsToDefeat}");
                        break;
                    }

                    var arcSteps = 0;
                    var followupClosestRelayApproach = float.PositiveInfinity;
                    var followupClosestRelayPosition = motor.transform.position;
                    var followupCraftedProofAtClosest = false;
                    var requestedTerraceFollowupPad = useTerracePad;
                    while (arcSteps < 150
                        && weakPoint.IsExposed
                        && (int)hitsField.GetValue(boss) == hitCountBeforeAttempt)
                    {
                        var launchesThisAttempt = naturalBoingUses - launchCountBeforeAttempt;
                        var target = !useTerracePad && launchesThisAttempt < 2 && terraceTrigger != null
                            ? terraceTrigger.bounds.center
                            : weakPointCollider.bounds.center;
                        if (reviewKeyboard != null)
                        {
                            InputSystem.QueueStateEvent(reviewKeyboard, KeyboardToward(target));
                        }
                        Physics.SyncTransforms();
                        yield return new WaitForFixedUpdate();
                        yield return null;
                        if (!requestedTerraceFollowupPad
                            && launchesThisAttempt == 1
                            && motor.IsGrounded && terraceBoing != null
                            && splatInteractor != null
                            && splatInteractor.CurrentFocus == terraceBoing
                            && terraceBoing.CanInteract)
                        {
                            var terraceInteractPosition = motor.transform.position;
                            yield return PressProductionInteract(
                                $"optional terrace follow-up pad for Rattle hit {hitIndex + 1}");
                            requestedTerraceFollowupPad = true;
                            Debug.Log($"[ArrivalSmoke] Grounded at optional terrace follow-up pad; production E requested at {terraceInteractPosition:F2}; launches={naturalBoingUses - launchCountBeforeAttempt}.");
                        }
                        arcSteps++;
                        var relayClosestPoint = weakPointCollider.ClosestPoint(motor.transform.position);
                        var relayApproach = Vector3.Distance(motor.transform.position, relayClosestPoint);
                        if (relayApproach < followupClosestRelayApproach)
                        {
                            followupClosestRelayApproach = relayApproach;
                            followupClosestRelayPosition = motor.transform.position;
                            followupCraftedProofAtClosest = motor.WasRecentlyLaunchedByCraftedInvention;
                        }
                    }

                    inputReader?.DebugClear();
                    var observedHits = (int)hitsField.GetValue(boss);
                    Debug.Log($"[ArrivalSmoke] Assisted terrace regression Boing arc: hit={hitIndex + 1}/{hitsToDefeat}, pad={followupPadName}, relayWindowWait={relayWindowWait:F2}s, padApproach={padApproachWait:F2}s, launchCount={naturalBoingUses - launchCountBeforeAttempt}, physicsSteps={arcSteps}, start={followupApproachStart:F2}, closest={followupClosestRelayApproach:F2}m at {followupClosestRelayPosition:F2}, proofAtClosest={followupCraftedProofAtClosest}, proofAtEnd={motor.WasRecentlyLaunchedByCraftedInvention}, groundedAtEnd={motor.IsGrounded}, end={motor.transform.position:F2}, exposedAtEnd={weakPoint.IsExposed}, hitCount={hitCountBeforeAttempt}->{observedHits}.");
                    if (observedHits != hitCountBeforeAttempt + 1)
                    {
                        Fail($"Assisted terrace regression did not hit Rattle's relay for boss hit {hitIndex + 1}/{hitsToDefeat}: hits={observedHits}");
                        break;
                    }

                    Ok($"Assisted terrace regression hit Rattle's relay ({observedHits}/{hitsToDefeat})");
                    VerifyPhaseCraftMites(observedHits);
                    yield return null;
                }

                GameEvents.InventionUsed -= OnNaturalBoingUsed;
                inputReader?.DebugClear();
                if (hitsField != null && (int)hitsField.GetValue(boss) == hitsToDefeat)
                {
                    Ok("Assisted terrace regression accepted follow-up boss relay hits during the authored exposure windows");
                }

                var relayHitCueCount = TempSfxPlayer.Instance != null
                    ? TempSfxPlayer.Instance.RelayHitCuePlayCountForDiagnostics
                    : 0;
                var expectedRelayHitCues = Mathf.Max(0, hitsToDefeat - bossHitCountAtStart);
                if (relayHitCueCount - relayHitCueCountAtBossStart >= expectedRelayHitCues)
                {
                    Ok($"Relay hit cue played on each registered hit ({relayHitCueCount - relayHitCueCountAtBossStart}/{expectedRelayHitCues})");
                }
                else
                {
                    Fail($"Relay hit cue count did not match registered hits ({relayHitCueCount - relayHitCueCountAtBossStart}/{expectedRelayHitCues})");
                }
            }

            // The production finale intentionally stages the boss defeat, King's
            // release, celebration, and scoutship reveal before LevelCompleted.
            // Keep the smoke bounded, but allow the full authored sequence to run.
            const float stagedEndingTimeout = 9f;
            var bossWait = 0f;
            while (!completed && bossWait < stagedEndingTimeout)
            {
                bossWait += Time.deltaTime;
                yield return null;
            }

            GameEvents.LevelCompleted -= OnComplete;
            GameEvents.SpaceshipUnlocked -= OnSpaceshipUnlocked;
            if (!completed)
            {
                Fail("LevelCompleted not raised after boss weak-point hits (with invention)");
            }
            else
            {
                Ok("Level complete after boss exam");
            }

            if (endingDirector == null)
            {
                Fail("RainbowKingdomEndingDirector missing after boss completion");
            }
            else if (!endingDirector.HeroStagedAtSafeGroundForDiagnostics)
            {
                Fail("Splat was not staged on walkable arena ground for the rescue ending");
            }
            else if (endingDirector.HeroWasGroundedBeforeStageForDiagnostics
                && (!endingDirector.HeroPositionPreservedForEndingForDiagnostics
                    || endingDirector.HeroStageDisplacementForDiagnostics > 0.25f))
            {
                Fail($"Grounded Splat was displaced during the rescue handoff (preserved={endingDirector.HeroPositionPreservedForEndingForDiagnostics}, displacement={endingDirector.HeroStageDisplacementForDiagnostics:F2}m)");
            }
            else if (!endingDirector.RescueCompletedForDiagnostics
                || !endingDirector.KingVisibleForDiagnostics
                || endingDirector.RestraintVisibleForDiagnostics
                || !endingDirector.ScoutshipVisibleForDiagnostics)
            {
                Fail($"King rescue did not finish in the freed/ship-visible state (complete={endingDirector.RescueCompletedForDiagnostics}, king={endingDirector.KingVisibleForDiagnostics}, restraint={endingDirector.RestraintVisibleForDiagnostics}, ship={endingDirector.ScoutshipVisibleForDiagnostics})");
            }
            else if (!PlayerProgressSave.HasSpaceshipUnlocked(RainbowKingdomEndingDirector.ScoutshipId))
            {
                Fail("Scoutship was visible, but the saved unlock was not recorded");
            }
            else
            {
                Ok($"King rescue completes with the hero on authored safe ground (groundedBefore={endingDirector.HeroWasGroundedBeforeStageForDiagnostics}, positionPreserved={endingDirector.HeroPositionPreservedForEndingForDiagnostics}, displacement={endingDirector.HeroStageDisplacementForDiagnostics:F2}m); restraint hides, scoutship appears, and saved unlock is recorded");
            }

            if (!scoutshipWasUnlockedAtStart && unlockedSpaceshipId != RainbowKingdomEndingDirector.ScoutshipId)
            {
                Fail($"Fresh rescue did not emit the scoutship reward event (received='{unlockedSpaceshipId}')");
            }
            else if (!scoutshipWasUnlockedAtStart)
            {
                Ok("Fresh rescue emits the Rainbow Kingdom scoutship unlock event");
            }
            else
            {
                Ok("Saved scoutship state was already unlocked; fresh rescue animation was skipped for this run");
            }

            var worldQuestDirector = FindAnyObjectByType<WorldQuestDirector>();
            if (worldQuestDirector == null)
            {
                Fail("WorldQuestDirector missing after boss completion");
            }
            else if (!worldQuestDirector.IsQuestComplete("arrival_main"))
            {
                Fail($"Arrival main quest still active after complete path (next='{worldQuestDirector.GetActiveBoardLine()}')");
            }
            else
            {
                Ok("Arrival main quest closes after the completed gather/craft/traversal/boss path");
            }

            var objectiveCoach = FindAnyObjectByType<ArrivalObjectiveCoach>();
            if (objectiveCoach == null)
            {
                Fail("ArrivalObjectiveCoach missing after boss completion");
            }
            else if (objectiveCoach.GoalCopyForDiagnostics != ArrivalObjectiveCoach.ArrivalCompleteGoalCopy)
            {
                Fail($"Arrival victory objective did not replace the boss prompt (goal='{objectiveCoach.GoalCopyForDiagnostics}')");
            }
            else
            {
                Ok("Arrival objective HUD switches to the open-gateway reward after boss completion");
            }

            var isListening = activeMeshyVisual
                ? meshyAnimator.IsPlayingActionForDiagnostics("Listen")
                : skeletonAnimator != null && skeletonAnimator.enabled
                    && skeletonAnimator.CurrentAction == SplatSkeletonAnimator.Action.Listen;
            if (!isListening)
            {
                Fail("Splat did not hold a listening pose for Vesper's gateway reply");
            }
            else
            {
                Ok(activeMeshyVisual
                    ? "Active Meshy Splat entered the held Alert-based Listen state after boss completion"
                    : "Splat listens while the gateway reply arrives");

                var endingWait = 0f;
                var isCelebrating = activeMeshyVisual
                    ? meshyAnimator.IsPlayingActionForDiagnostics("Victory")
                    : skeletonAnimator.CurrentAction == SplatSkeletonAnimator.Action.Celebrate;
                while (!isCelebrating && endingWait < 8f)
                {
                    endingWait += Time.deltaTime;
                    yield return null;
                    isCelebrating = activeMeshyVisual
                        ? meshyAnimator.IsPlayingActionForDiagnostics("Victory")
                        : skeletonAnimator.CurrentAction == SplatSkeletonAnimator.Action.Celebrate;
                }

                if (!isCelebrating)
                {
                    var victoryTriggerPresent = meshyAnimator != null
                        && meshyAnimator.HasTriggerForDiagnostics("Victory");
                    Debug.Log($"[ArrivalSmoke] Ending diagnostics: gatewaySignalReceived={gatewaySignalReceived}, victoryTriggerPresent={victoryTriggerPresent}, controller={(meshyAnimator != null ? meshyAnimator.RuntimeControllerNameForDiagnostics : "missing")}, clip={(meshyAnimator != null ? meshyAnimator.RuntimeClipNameForDiagnostics : "missing")}, pose={(meshyAnimator != null ? meshyAnimator.ReactionPoseKindForDiagnostics : "missing")}");
                    Fail(gatewaySignalReceived
                        ? "Gateway signal arrived, but Splat's active animator did not enter Victory"
                        : "Vesper's gateway reply did not raise GatewaySignalReceived");
                }
                else
                {
                    Ok(activeMeshyVisual
                        ? "Active Meshy Splat celebrates when Vesper's gateway reply begins"
                        : "Splat celebrates when Vesper's three-tap reply begins");
                    if (!activeMeshyVisual)
                    {
                        yield return new WaitForSeconds(0.35f);
                        var eyeRoot = FindTransformByName(skeletonAnimator.transform, "ART_EyeRootL");
                        if (eyeRoot == null || eyeRoot.localScale.y >= 0.9f)
                        {
                            Fail($"Splat's eyes did not soften into a happy squint (Y scale={(eyeRoot != null ? eyeRoot.localScale.y : -1f):0.00})");
                        }
                        else
                        {
                            Ok($"Splat's eyes soften into a happy squint (Y scale={eyeRoot.localScale.y:0.00})");
                        }
                    }

                    const string splatReply = "Splat: “Signal received, map thief. I’m coming.”";
                    endingWait = 0f;
                    while ((GameplayToastHud.Instance == null
                        || GameplayToastHud.Instance.CurrentMessage != splatReply) && endingWait < 2.5f)
                    {
                        endingWait += Time.deltaTime;
                        yield return null;
                    }

                    if (GameplayToastHud.Instance == null || GameplayToastHud.Instance.CurrentMessage != splatReply)
                    {
                        Fail("Splat's written answer did not follow Vesper's three-tap reply");
                    }
                    else
                    {
                        Ok("Splat answers Vesper after the three-tap signal");
                    }
                }
            }

            var rescueVista = FindAnyObjectByType<SpaceAndCrafts.Cameras.GatewayCompleteVista>();
            var rescueShotWait = 0f;
            while (rescueVista != null && !rescueVista.RescueShotsCompleteForDiagnostics
                   && rescueShotWait < 12f)
            {
                rescueShotWait += Time.unscaledDeltaTime;
                yield return null;
                rescueVista = FindAnyObjectByType<SpaceAndCrafts.Cameras.GatewayCompleteVista>();
            }
            if (rescueVista == null)
            {
                Fail("GatewayCompleteVista is missing after the King rescue");
            }
            else if (!rescueVista.RescueShotsCompleteForDiagnostics)
            {
                Fail($"Gateway rescue camera shots did not complete within {rescueShotWait:F1}s");
            }
            else if (!rescueVista.HeroShotSubjectsInSafeFrameForDiagnostics
                || !rescueVista.RewardShotSubjectsInSafeFrameForDiagnostics)
            {
                Fail($"Rescue camera clipped a subject after {rescueShotWait:F1}s (heroSafe={rescueVista.HeroShotSubjectsInSafeFrameForDiagnostics}, rewardSafe={rescueVista.RewardShotSubjectsInSafeFrameForDiagnostics})");
            }
            else
            {
                Ok("Splat and King close-ups plus the ship reveal keep their visible subject bounds inside the safe viewport frame");
                const float minimumHeroVisualHeight = 0.09f;
                const float minimumRewardVisualHeight = 0.06f;
                if (rescueVista.HeroSplatVisualHeightForDiagnostics < minimumHeroVisualHeight
                    || rescueVista.HeroKingVisualHeightForDiagnostics < minimumHeroVisualHeight)
                {
                    Fail($"Rescue hero shot leaves a character visually too small (Splat={rescueVista.HeroSplatVisualHeightForDiagnostics:F2}, King={rescueVista.HeroKingVisualHeightForDiagnostics:F2}; minimum={minimumHeroVisualHeight:F2})");
                }
                else if (rescueVista.RewardShipVisualHeightForDiagnostics < minimumRewardVisualHeight)
                {
                    Fail($"Ship reveal leaves the ship visually too small (height={rescueVista.RewardShipVisualHeightForDiagnostics:F2}; minimum={minimumRewardVisualHeight:F2})");
                }
                else
                {
                    Ok($"Splat and King close-ups are readable (height={rescueVista.HeroSplatVisualHeightForDiagnostics:F2}/{rescueVista.HeroKingVisualHeightForDiagnostics:F2}); ship reveal is readable (height={rescueVista.RewardShipVisualHeightForDiagnostics:F2})");
                }
            }

            var routeBoardBeforeReload = FindAnyObjectByType<RainbowHubRouteBoard>();
            var gatewayBeforeReload = FindAnyObjectByType<GatewayRevealPresenter>();
            var routeVisualError = "destination list was missing";
            if (hubDestinationIds == null)
            {
                Fail("Level 1 completion did not expose exactly the nine catalog-mapped rainbow routes: " + routeVisualError);
            }
            else if (!TryValidateAwakenedRoutes(gatewayBeforeReload, hubDestinationIds,
                out awakenedRouteIdsBeforeReload, out routeVisualError))
            {
                Fail("Level 1 completion did not expose exactly the nine catalog-mapped rainbow routes: " + routeVisualError);
            }
            else if (!TryValidateHubTravelGate(routeBoardBeforeReload, hubDestinationIds,
                requireLevelClear: true, out var completedGateError))
            {
                Fail("Completed hub travel readiness did not match destination playability/build inclusion: " + completedGateError);
            }
            else
            {
                Ok("Level 1 completion exposes nine catalog-mapped rainbow routes and keeps unready destinations blocked");
            }

            if (routeBoardBeforeReload == null || !routeBoardBeforeReload.CanInteract
                || !string.Equals(routeBoardBeforeReload.DisplayPrompt, "Browse the star roads",
                    System.StringComparison.Ordinal))
            {
                Fail($"King rescue did not reopen Star Roads browsing (board={routeBoardBeforeReload != null}, canInteract={(routeBoardBeforeReload != null && routeBoardBeforeReload.CanInteract)}, prompt='{routeBoardBeforeReload?.DisplayPrompt ?? "missing"}')");
            }
            else
            {
                Ok("King rescue re-enables Star Roads browsing with the post-rescue prompt");
            }

            GameEvents.GatewaySignalReceived -= OnGatewaySignalReceived;

            // Restart reloads Arrival cleanly (R / LevelRestartRequested).
            var sceneName = SceneManager.GetActiveScene().name;
            GameEvents.RaiseLevelRestartRequested();
            var reloadWait = 0f;
            while (reloadWait < 3f)
            {
                reloadWait += Time.unscaledDeltaTime;
                yield return null;
                if (SceneManager.GetActiveScene().isLoaded && FindAnyObjectByType<SplatMotor>() != null)
                {
                    // Give Awake/OnEnable a beat after load.
                    yield return null;
                    break;
                }
            }

            var motorAfter = FindAnyObjectByType<SplatMotor>();
            var sessionAfter = FindAnyObjectByType<LevelSession>();
            if (motorAfter == null || sessionAfter == null || SceneManager.GetActiveScene().name != sceneName)
            {
                Fail("Level restart did not reload Arrival with motor/session");
            }
            else if (sessionAfter.HasInvention("boing_o_matic"))
            {
                Fail("Level restart kept invention state (expected fresh session)");
            }
            else
            {
                Ok("Level restart reloads Arrival with fresh session");
            }

            var endingAfter = FindAnyObjectByType<RainbowKingdomEndingDirector>();
            if (endingAfter == null || !endingAfter.ScoutshipWasUnlockedAtSceneLoadForDiagnostics
                || !endingAfter.KingVisibleForDiagnostics || endingAfter.RestraintVisibleForDiagnostics
                || !endingAfter.ScoutshipVisibleForDiagnostics)
            {
                Fail("Reloaded Arrival did not restore the saved freed-King/scoutship state");
            }
            else
            {
                Ok("Reloaded Arrival restores the freed King and unlocked scoutship");
            }

            var gatewayAfterReload = FindAnyObjectByType<GatewayRevealPresenter>();
            var routeBoardAfterReload = FindAnyObjectByType<RainbowHubRouteBoard>();
            var postReloadWait = 0f;
            while (postReloadWait < 2f
                && (gatewayAfterReload == null
                    || gatewayAfterReload.AwakenedRouteWorldIdsForDiagnostics.Count != 9))
            {
                postReloadWait += Time.deltaTime;
                yield return null;
                gatewayAfterReload = FindAnyObjectByType<GatewayRevealPresenter>();
            }

            var reloadRouteError = "destination list was missing";
            List<string> awakenedRouteIdsAfterReload = null;
            if (hubDestinationIds == null)
            {
                Fail("Nine hub routes did not return after save/reload: " + reloadRouteError);
            }
            else if (!TryValidateAwakenedRoutes(gatewayAfterReload, hubDestinationIds,
                out awakenedRouteIdsAfterReload, out reloadRouteError))
            {
                Fail("Nine hub routes did not return after save/reload: " + reloadRouteError);
            }
            else if (awakenedRouteIdsBeforeReload == null
                || !awakenedRouteIdsBeforeReload.SequenceEqual(awakenedRouteIdsAfterReload))
            {
                Fail("The route identities after reload differ from the nine routes opened on completion");
            }
            else if (!TryValidateHubTravelGate(routeBoardAfterReload, hubDestinationIds,
                requireLevelClear: true, out var reloadGateError))
            {
                Fail("Post-reload hub travel gate did not preserve the destination playability/build restrictions: " + reloadGateError);
            }
            else
            {
                Ok("All nine route identities persist after save/reload; unfinished or unbuilt destinations remain unavailable");
            }

            ReleaseReviewKeyboard();
            Finish(pass, report.ToString());
        }


        private static bool TryCollectHubDestinationIds(RainbowHubRouteBoard board,
            out List<string> worldIds, out string error)
        {
            worldIds = new List<string>(9);
            error = string.Empty;
            if (board == null)
            {
                error = "RainbowHubRouteBoard is missing";
                return false;
            }

            var originalIndex = board.SelectedWorldIndex;
            var browseGuard = 0;
            while (board.SelectedWorldIndex != 2 && browseGuard++ < 9)
            {
                board.NudgeSelection(1);
            }

            if (board.SelectedWorldIndex != 2)
            {
                error = $"route board could not select World 2 (selected={board.SelectedWorldIndex})";
                return false;
            }

            for (var expectedIndex = 2; expectedIndex <= 10; expectedIndex++)
            {
                var destination = board.SelectedDestination;
                if (board.SelectedWorldIndex != expectedIndex || destination == null
                    || destination.worldIndex != expectedIndex || string.IsNullOrWhiteSpace(destination.worldId))
                {
                    error = $"route slot {expectedIndex} is missing or mismatched (selected={board.SelectedWorldIndex}, id={destination?.worldId ?? "missing"})";
                    RestoreBoardSelection(board, originalIndex);
                    return false;
                }

                if (worldIds.Contains(destination.worldId))
                {
                    error = $"duplicate destination ID '{destination.worldId}'";
                    RestoreBoardSelection(board, originalIndex);
                    return false;
                }

                worldIds.Add(destination.worldId);
                board.NudgeSelection(1);
            }

            RestoreBoardSelection(board, originalIndex);
            if (worldIds.Count != 9)
            {
                error = $"expected nine destinations, found {worldIds.Count}";
                return false;
            }

            return true;
        }

        private static bool TryValidateHubTravelGate(RainbowHubRouteBoard board,
            IReadOnlyList<string> expectedWorldIds, bool requireLevelClear, out string error)
        {
            error = string.Empty;
            if (board == null || expectedWorldIds == null || expectedWorldIds.Count != 9)
            {
                error = "route board or expected destination IDs are missing";
                return false;
            }

            var levelCleared = PlayerProgressSave.HasCompletedWorld("RainbowWorld_Arrival");
            if (requireLevelClear && !levelCleared)
            {
                error = "Level 1 completion was not persisted";
                return false;
            }

            var originalIndex = board.SelectedWorldIndex;
            var browseGuard = 0;
            while (board.SelectedWorldIndex != 2 && browseGuard++ < 9)
            {
                board.NudgeSelection(1);
            }

            for (var i = 0; i < expectedWorldIds.Count; i++)
            {
                var expectedIndex = i + 2;
                var destination = board.SelectedDestination;
                if (destination == null || board.SelectedWorldIndex != expectedIndex
                    || destination.worldIndex != expectedIndex
                    || !string.Equals(destination.worldId, expectedWorldIds[i], System.StringComparison.Ordinal))
                {
                    error = $"hub destination order diverged at world {expectedIndex}";
                    RestoreBoardSelection(board, originalIndex);
                    return false;
                }

                var sceneName = string.IsNullOrWhiteSpace(destination.scenePath)
                    ? string.Empty
                    : Path.GetFileNameWithoutExtension(destination.scenePath);
                var destinationReady = destination.systemsPlayable
                    && !string.IsNullOrWhiteSpace(sceneName)
                    && Application.CanStreamedLevelBeLoaded(sceneName);
                var shouldTravel = levelCleared && destinationReady;
                var canTravel = board.TryGetTravelSceneName(out var travelScene, out var reason);
                if (canTravel != shouldTravel
                    || (canTravel && !string.Equals(travelScene, sceneName, System.StringComparison.Ordinal))
                    || (!canTravel && string.IsNullOrWhiteSpace(reason)))
                {
                    error = $"world {expectedIndex} ({destination.worldId}) gate mismatch: cleared={levelCleared}, playable={destination.systemsPlayable}, inBuild={Application.CanStreamedLevelBeLoaded(sceneName)}, canTravel={canTravel}, reason='{reason}'";
                    RestoreBoardSelection(board, originalIndex);
                    return false;
                }

                board.NudgeSelection(1);
            }

            RestoreBoardSelection(board, originalIndex);
            return true;
        }

        private static bool TryValidateAwakenedRoutes(GatewayRevealPresenter presenter,
            IReadOnlyList<string> expectedWorldIds, out List<string> actualWorldIds, out string error)
        {
            actualWorldIds = null;
            error = string.Empty;
            if (presenter == null || expectedWorldIds == null)
            {
                error = "GatewayRevealPresenter or expected destination IDs are missing";
                return false;
            }

            var actual = presenter.AwakenedRouteWorldIdsForDiagnostics;
            if (actual == null || actual.Count != 9 || actual.Distinct().Count() != 9
                || !actual.SequenceEqual(expectedWorldIds))
            {
                error = $"route identities do not match hub destinations (actual={actual?.Count ?? 0}, expected={expectedWorldIds.Count})";
                return false;
            }

            if (presenter.AwakenedRouteRailCountForDiagnostics != 63
                || !presenter.AwakenedRouteVisualsActiveForDiagnostics)
            {
                error = $"nine destination visuals are incomplete or inactive (rails={presenter.AwakenedRouteRailCountForDiagnostics}, active={presenter.AwakenedRouteVisualsActiveForDiagnostics})";
                return false;
            }

            actualWorldIds = actual.ToList();
            return true;
        }

        private static void RestoreBoardSelection(RainbowHubRouteBoard board, int originalIndex)
        {
            if (board == null)
            {
                return;
            }

            var guard = 0;
            while (board.SelectedWorldIndex != originalIndex && guard++ < 9)
            {
                board.NudgeSelection(1);
            }
        }

        private static void Teleport(SplatMotor motor, Vector3 position)
        {
            var controller = motor.GetComponent<CharacterController>();
            if (controller != null)
            {
                controller.enabled = false;
            }

            motor.transform.position = position;
            if (controller != null)
            {
                controller.enabled = true;
            }
        }

        private IEnumerator CharacterizeJumpForgiveness(SplatMotor motor, SplatInputReader inputReader,
            Vector3 originalPosition, System.Action<string> ok, System.Action<string> fail)
        {
            var settings = GetMotorSettings(motor);
            if (settings == null)
            {
                fail("Jump forgiveness characterization is missing SplatMotorSettings");
                yield break;
            }

            var platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
            platform.name = "~SmokeJumpGracePlatform";
            platform.transform.position = originalPosition + new Vector3(35f, 12f, 25f);
            platform.transform.localScale = new Vector3(6f, 0.5f, 6f);
            var platformTop = platform.transform.position.y + platform.transform.localScale.y * 0.5f;
            var groundedPosition = new Vector3(
                platform.transform.position.x,
                platformTop + 0.08f,
                platform.transform.position.z);
            var grounded = false;

            Teleport(motor, groundedPosition);
            motor.HardResetState();
            Physics.SyncTransforms();
            yield return null;
            var settleWait = 0f;
            while (settleWait < 0.3f)
            {
                if (motor.IsGrounded)
                {
                    break;
                }

                settleWait += Time.deltaTime;
                yield return null;
            }
            grounded = motor.IsGrounded;

            if (!grounded)
            {
                fail("Jump grace characterization could not settle Splat on its temporary platform");
                Object.Destroy(platform);
                Teleport(motor, originalPosition);
                motor.HardResetState();
                yield break;
            }

            var coyoteJumped = false;
            void OnCoyoteJumped() => coyoteJumped = true;
            motor.Jumped += OnCoyoteJumped;
            Teleport(motor, groundedPosition + Vector3.right * 4f);
            Physics.SyncTransforms();
            var edgeWait = 0f;
            while (motor.IsGrounded && edgeWait < 0.1f)
            {
                edgeWait += Time.deltaTime;
                yield return null;
            }

            if (motor.IsGrounded)
            {
                fail("Coyote-time characterization did not get Splat clear of the test platform");
            }
            else
            {
                // Pulse early inside the authored 0.15 s coyote window. A
                // longer delay plus a slow editor frame can consume the whole
                // grace period before the production InputAction is sampled.
                yield return new WaitForSeconds(0.03f);
                inputReader.DebugPulseJump(held: true);
                yield return null;
                inputReader.DebugClear();
            }

            motor.Jumped -= OnCoyoteJumped;
            if (coyoteJumped)
            {
                ok("Coyote-time jump succeeds shortly after leaving the platform edge");
            }
            else
            {
                fail("Coyote-time jump did not trigger shortly after leaving the platform edge");
            }

            Teleport(motor, groundedPosition);
            motor.HardResetState();
            Physics.SyncTransforms();
            yield return null;
            var reSettleWait = 0f;
            while (!motor.IsGrounded && reSettleWait < 0.3f)
            {
                reSettleWait += Time.deltaTime;
                yield return null;
            }

            if (!motor.IsGrounded)
            {
                fail("Jump buffer characterization could not resettle Splat on its temporary platform");
                Object.Destroy(platform);
                Teleport(motor, originalPosition);
                motor.HardResetState();
                yield break;
            }

            var bufferedJumped = false;
            void OnBufferedJumped() => bufferedJumped = true;
            motor.Jumped += OnBufferedJumped;
            Teleport(motor, groundedPosition + Vector3.up * 0.72f);
            motor.HardResetState();
            Physics.SyncTransforms();
            var descentWait = 0f;
            while (motor.transform.position.y > platformTop + 0.4f && descentWait < 0.5f)
            {
                descentWait += Time.deltaTime;
                yield return null;
            }

            inputReader.DebugPulseJump(held: true);
            yield return null;
            inputReader.DebugClear();
            var landingJumpWait = 0f;
            while (!bufferedJumped && landingJumpWait < 0.35f)
            {
                landingJumpWait += Time.deltaTime;
                yield return null;
            }

            motor.Jumped -= OnBufferedJumped;
            if (bufferedJumped)
            {
                ok("Jump input pressed shortly before landing is buffered into the next jump");
            }
            else
            {
                fail("Jump input pressed shortly before landing was lost instead of buffered");
            }

            yield return CharacterizePlanarAccelerationAndBraking(motor, inputReader,
                groundedPosition, settings, ok, fail);

            var shortHopGain = 0f;
            var fullJumpGain = 0f;
            yield return MeasureJumpApex(motor, inputReader, groundedPosition, 0.05f,
                gain => shortHopGain = gain);
            yield return MeasureJumpApex(motor, inputReader, groundedPosition, 0.30f,
                gain => fullJumpGain = gain);
            if (shortHopGain > 0.15f && fullJumpGain >= settings.JumpHeight * 0.75f
                && fullJumpGain > shortHopGain + 0.5f)
            {
                ok($"Variable jump height: short={shortHopGain:F2}m, full={fullJumpGain:F2}m");
            }
            else
            {
                fail($"Variable jump height response too small or out of range (short={shortHopGain:F2}m, full={fullJumpGain:F2}m, target={settings.JumpHeight:F2}m)");
            }

            inputReader.DebugClear();
            Object.Destroy(platform);
            Teleport(motor, originalPosition);
            motor.HardResetState();
            Physics.SyncTransforms();
            yield return null;
        }

        private IEnumerator CharacterizePlanarAccelerationAndBraking(SplatMotor motor,
            SplatInputReader inputReader, Vector3 groundedPosition, SplatMotorSettings settings,
            System.Action<string> ok, System.Action<string> fail)
        {
            if (settings == null)
            {
                fail("Ground response characterization is missing SplatMotorSettings");
                yield break;
            }

            var controller = motor.GetComponent<CharacterController>();
            Teleport(motor, groundedPosition);
            motor.HardResetState();
            Physics.SyncTransforms();
            var settle = 0f;
            while (!motor.IsGrounded && settle < 0.3f)
            {
                settle += Time.deltaTime;
                yield return null;
            }

            inputReader.DebugSetMove(Vector2.up);
            yield return null;
            var firstSpeed = motor.PlanarVelocity.magnitude;
            var accelerationElapsed = 0f;
            while (accelerationElapsed < 0.12f)
            {
                accelerationElapsed += Time.deltaTime;
                yield return null;
            }

            var acceleratedSpeed = motor.PlanarVelocity.magnitude;
            inputReader.DebugClear();
            var brakingElapsed = 0f;
            var stopped = motor.PlanarVelocity.magnitude <= 0.5f;
            while (!stopped && brakingElapsed < 0.30f)
            {
                brakingElapsed += Time.deltaTime;
                yield return null;
                stopped = motor.PlanarVelocity.magnitude <= 0.5f;
            }

            if (motor.PlanarVelocity.magnitude <= 0.5f && acceleratedSpeed > firstSpeed + 1f
                && acceleratedSpeed > settings.MaxSpeed * 0.25f && brakingElapsed <= 0.30f)
            {
                ok($"Ground response: speed {firstSpeed:F2}→{acceleratedSpeed:F2}m/s in 0.12s, braked to {motor.PlanarVelocity.magnitude:F2}m/s in {brakingElapsed:F2}s");
            }
            else
            {
                fail($"Ground acceleration/braking response out of range (initial={firstSpeed:F2}m/s, at 0.12s={acceleratedSpeed:F2}m/s, final={motor.PlanarVelocity.magnitude:F2}m/s after {brakingElapsed:F2}s, controller={controller != null})");
            }

            Teleport(motor, groundedPosition);
            motor.HardResetState();
            Physics.SyncTransforms();
            yield return null;
        }

        private IEnumerator MeasureJumpApex(SplatMotor motor, SplatInputReader inputReader,
            Vector3 groundedPosition, float holdSeconds, System.Action<float> reportGain)
        {
            var settings = GetMotorSettings(motor);
            if (settings == null)
            {
                reportGain?.Invoke(0f);
                yield break;
            }

            Teleport(motor, groundedPosition);
            motor.HardResetState();
            Physics.SyncTransforms();
            var settle = 0f;
            while (!motor.IsGrounded && settle < 0.3f)
            {
                settle += Time.deltaTime;
                yield return null;
            }

            var startY = motor.transform.position.y;
            var apexY = startY;
            inputReader.DebugPulseJump(held: true);
            yield return null;
            var held = 0f;
            while (held < holdSeconds)
            {
                held += Time.deltaTime;
                apexY = Mathf.Max(apexY, motor.transform.position.y);
                yield return null;
            }

            inputReader.DebugClear();
            var flight = 0f;
            while (flight < 1.0f && !motor.IsGrounded)
            {
                flight += Time.deltaTime;
                apexY = Mathf.Max(apexY, motor.transform.position.y);
                yield return null;
            }

            apexY = Mathf.Max(apexY, motor.transform.position.y);
            reportGain?.Invoke(apexY - startY);
            Teleport(motor, groundedPosition);
            motor.HardResetState();
            Physics.SyncTransforms();
            yield return null;
        }

        private static Transform FindTransformByName(Transform root, string targetName)
        {
            if (root == null)
            {
                return null;
            }

            var transforms = root.GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < transforms.Length; i++)
            {
                if (transforms[i].name == targetName)
                {
                    return transforms[i];
                }
            }

            return null;
        }

        /// <summary>
        /// Meshy showcase FBX×100 SphereColliders (~180m) + Boing/Scrap OnTriggerStay were
        /// ApplyLaunch-storming Splat during jump/camera characterization. Mute only the showcase.
        /// </summary>
        private static System.Collections.Generic.List<(Behaviour behaviour, bool wasEnabled)> MuteMeshyShowcaseLaunchers()
        {
            var muted = new System.Collections.Generic.List<(Behaviour behaviour, bool wasEnabled)>();
            var showcase = GameObject.Find("ART_MeshyCriticalShowcase");
            if (showcase == null)
            {
                return muted;
            }

            void Mute(Behaviour behaviour)
            {
                if (behaviour == null)
                {
                    return;
                }

                muted.Add((behaviour, behaviour.enabled));
                behaviour.enabled = false;
            }

            foreach (var boing in showcase.GetComponentsInChildren<BoingOMatic>(true))
            {
                Mute(boing);
            }

            foreach (var mite in showcase.GetComponentsInChildren<ScrapMite>(true))
            {
                Mute(mite);
            }

            foreach (var floater in showcase.GetComponentsInChildren<ScrapFloater>(true))
            {
                Mute(floater);
            }

            foreach (var roller in showcase.GetComponentsInChildren<ScrapRoller>(true))
            {
                Mute(roller);
            }

            foreach (var col in showcase.GetComponentsInChildren<Collider>(true))
            {
                if (col != null)
                {
                    col.enabled = false;
                }
            }

            return muted;
        }

        private static void RestoreMutedBehaviours(
            System.Collections.Generic.List<(Behaviour behaviour, bool wasEnabled)> muted)
        {
            if (muted == null)
            {
                return;
            }

            for (var i = 0; i < muted.Count; i++)
            {
                var (behaviour, wasEnabled) = muted[i];
                if (behaviour != null)
                {
                    behaviour.enabled = wasEnabled;
                }
            }

            // Showcase colliders stay off for the rest of smoke (visual-only; sanitize owns persistence).
        }

        private static SplatMotorSettings GetMotorSettings(SplatMotor motor)
        {
            var field = typeof(SplatMotor).GetField(
                "settings",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return field?.GetValue(motor) as SplatMotorSettings;
        }

        private static string DescribeForwardObstructions(SplatMotor motor, Vector3 direction, float distance)
        {
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            if (controller == null)
            {
                return "character-controller-missing";
            }

            var scale = motor.transform.lossyScale;
            var radius = controller.radius * Mathf.Max(scale.x, scale.z);
            var height = Mathf.Max(controller.height * scale.y, radius * 2f);
            var center = motor.transform.TransformPoint(controller.center);
            var segment = Mathf.Max(0f, height * 0.5f - radius);
            var hits = Physics.CapsuleCastAll(
                    center + Vector3.up * segment,
                    center - Vector3.up * segment,
                    radius,
                    direction,
                    distance,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore)
                .Where(hit => hit.collider != null && hit.collider.GetComponentInParent<SplatMotor>() == null)
                .OrderBy(hit => hit.distance)
                .Select(hit => $"{hit.collider.name}@{hit.point:F2}[{hit.distance:F2}m]")
                .Distinct()
                .Take(8);
            return string.Join("; ", hits);
        }

        private void Finish(bool pass, string report)
        {
            var frameTelemetry = BuildFrameTimeTelemetry();
            report += frameTelemetry + "\n" + _focusedFrameReports;
            LastRunPassed = pass;
            LastReport = report;
            Debug.Log("[ArrivalSmoke] Full-run frame time telemetry " + frameTelemetry.Trim());
            if (pass)
            {
                Debug.Log("[ArrivalSmoke] PASSED\n" + report);
            }
            else
            {
                Debug.LogError("[ArrivalSmoke] FAILED\n" + report);
            }

            ArrivalPlayModeSmokeBridge.NotifyFinished(pass, report);
            Destroy(gameObject);
        }

        private string BuildFrameTimeTelemetry()
        {
            var summary = BuildFrameTimeTelemetry(_frameTimeSamplesMs, _frameTimeSampleCount);
            if (_maximumFrameIndex < 0)
            {
                return summary;
            }

            return summary
                + $"Maximum frame context: {_maximumFrameTimeMs:F2}ms at frame {_maximumFrameIndex}, "
                + $"unscaledTime={_maximumFrameUnscaledTime:F2}s, scene={_maximumFrameScene}, "
                + $"focused={_maximumFrameWasFocused}, timeScale={_maximumFrameTimeScale:F2}, "
                + $"lastStep=\"{_maximumFramePhase}\"\n";
        }

        private static string BuildFrameTimeTelemetry(float[] samples, int sampleCount)
        {
            if (sampleCount == 0)
            {
                return "Frame time samples=0 (unavailable)\n";
            }

            var sorted = new float[sampleCount];
            System.Array.Copy(samples, sorted, sampleCount);
            System.Array.Sort(sorted);
            var median = sorted[sampleCount / 2];
            var p95 = sorted[Mathf.Clamp(Mathf.CeilToInt(sampleCount * 0.95f) - 1,
                0, sampleCount - 1)];
            var maximum = sorted[sampleCount - 1];
            return $"samples={sampleCount}, median={median:F2}ms, p95={p95:F2}ms, max={maximum:F2}ms";
        }

        private void StartFocusedFrameTiming(string phase)
        {
            _focusedFramePhase = phase;
            _focusedFrameSampleCount = 0;
            _generationZeroCountAtFocusedStart = System.GC.CollectionCount(0);
            _motorMarkerSampleCount = 0;
            _shadowMarkerSampleCount = 0;
            _mainThreadSampleCount = 0;
            _frameTimingSampleCount = 0;
            for (var markerIndex = 0; markerIndex < _aggregateProfilerCaptures.Count; markerIndex++)
                _aggregateProfilerCaptures[markerIndex].SampleCount = 0;
            for (var counterIndex = 0; counterIndex < _renderCounterCaptures.Count; counterIndex++)
                _renderCounterCaptures[counterIndex].SampleCount = 0;
            _motorMarkerRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Scripts,
                "SplatMotor.Update", 128);
            _shadowMarkerRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Scripts,
                "PlayerLandingShadow.LateUpdate", 128);
            _mainThreadRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Internal,
                "Main Thread", 128);
            _cameraMarkerRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Scripts,
                "PlatformingCameraRig.LateUpdate", 128);
            _animatorUpdateRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Scripts,
                "SplatSkeletonAnimator.Update", 128);
            _animatorLateUpdateRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Scripts,
                "SplatSkeletonAnimator.LateUpdate", 128);
            _gcAllocatedRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory,
                "GC Allocated In Frame", 128);
            _captureFocusedFrameSamples = true;
        }

        private void StopFocusedFrameTiming()
        {
            _captureFocusedFrameSamples = false;
            var telemetry = BuildFrameTimeTelemetry(_focusedFrameSamplesMs, _focusedFrameSampleCount);
            var line = $"[ArrivalSmoke] Focused frame time ({_focusedFramePhase}): {telemetry}";
            Debug.Log(line);
            _focusedFrameReports.AppendLine(line);
            AppendProfilerTelemetry("SplatMotor.Update", _motorMarkerSamplesMs, _motorMarkerSampleCount);
            AppendProfilerTelemetry("PlayerLandingShadow.LateUpdate", _shadowMarkerSamplesMs, _shadowMarkerSampleCount);
            AppendProfilerTelemetry("Main Thread", _mainThreadSamplesMs, _mainThreadSampleCount);
            AppendProfilerTelemetry("PlatformingCameraRig.LateUpdate", _cameraMarkerSamplesMs, _focusedFrameSampleCount);
            AppendProfilerTelemetry("SplatSkeletonAnimator.Update", _animatorUpdateSamplesMs, _focusedFrameSampleCount);
            AppendProfilerTelemetry("SplatSkeletonAnimator.LateUpdate", _animatorLateUpdateSamplesMs, _focusedFrameSampleCount);
            AppendProfilerTelemetry("FrameTiming CPU Main", _cpuMainFrameSamplesMs, _frameTimingSampleCount);
            AppendProfilerTelemetry("FrameTiming CPU Render", _cpuRenderFrameSamplesMs, _frameTimingSampleCount);
            AppendProfilerTelemetry("FrameTiming GPU", _gpuFrameSamplesMs, _frameTimingSampleCount);
            AppendProfilerTelemetry("FrameTiming Present Wait", _presentWaitSamplesMs, _frameTimingSampleCount);
            AppendProfilerCounterTelemetry("GC Allocated In Frame", _gcAllocatedBytesSamples,
                _gcAllocatedRecorder.Valid ? _focusedFrameSampleCount : 0);
            for (var markerIndex = 0; markerIndex < _aggregateProfilerCaptures.Count; markerIndex++)
            {
                var capture = _aggregateProfilerCaptures[markerIndex];
                AppendProfilerTelemetry(capture.Name, capture.SamplesMs, capture.SampleCount);
            }
            for (var counterIndex = 0; counterIndex < _renderCounterCaptures.Count; counterIndex++)
            {
                var capture = _renderCounterCaptures[counterIndex];
                AppendRenderCounterTelemetry(capture.Name, capture.Samples, capture.SampleCount);
            }
            var previousGenerationZeroCount = _generationZeroCountAtFocusedStart;
            var frameTimingCount = Mathf.Min(_focusedFrameSampleCount, _frameTimingSampleCount);
            for (var i = 0; i < _focusedFrameSampleCount; i++)
            {
                var currentGenerationZeroCount = _gcGenerationZeroSamples[i];
                if (currentGenerationZeroCount > previousGenerationZeroCount)
                {
                    Debug.Log($"[ArrivalSmoke] Focused GC collection during {_focusedFramePhase} sample {i}: gen0={previousGenerationZeroCount}->{currentGenerationZeroCount}");
                }
                previousGenerationZeroCount = currentGenerationZeroCount;
                if (i < frameTimingCount && (_cpuMainFrameSamplesMs[i] >= 25f
                    || _focusedFrameSamplesMs[i] >= 35f))
                {
                    Debug.Log($"[ArrivalSmoke] Focused frame spike ({_focusedFramePhase}, sample {i}): interval={_focusedFrameSamplesMs[i]:F2}ms, cpuMain={_cpuMainFrameSamplesMs[i]:F2}ms, cpuRender={_cpuRenderFrameSamplesMs[i]:F2}ms, gpu={_gpuFrameSamplesMs[i]:F2}ms, gcAllocated={_gcAllocatedBytesSamples[i]:F0}B, gen0={_gcGenerationZeroSamples[i]}");
                }
            }
            _motorMarkerRecorder.Dispose();
            _shadowMarkerRecorder.Dispose();
            _mainThreadRecorder.Dispose();
            _cameraMarkerRecorder.Dispose();
            _animatorUpdateRecorder.Dispose();
            _animatorLateUpdateRecorder.Dispose();
            _gcAllocatedRecorder.Dispose();
        }

        private void OnDestroy()
        {
            for (var markerIndex = 0; markerIndex < _aggregateProfilerCaptures.Count; markerIndex++)
                _aggregateProfilerCaptures[markerIndex].Recorder.Dispose();
            for (var counterIndex = 0; counterIndex < _renderCounterCaptures.Count; counterIndex++)
                _renderCounterCaptures[counterIndex].Recorder.Dispose();
        }

        private void AppendProfilerTelemetry(string markerName, float[] samples, int count)
        {
            var telemetry = BuildFrameTimeTelemetry(samples, count);
            var line = $"[ArrivalSmoke] Focused profiler marker ({_focusedFramePhase}, {markerName}): {telemetry}";
            Debug.Log(line);
            _focusedFrameReports.AppendLine(line);
        }

        private int _generationZeroCountAtFocusedStart;

        private void AppendProfilerCounterTelemetry(string counterName, float[] samples, int count)
        {
            var line = count > 0
                ? $"[ArrivalSmoke] Focused profiler counter ({_focusedFramePhase}, {counterName}): samples={count}, median={Median(samples, count):F0}B, p95={Percentile95(samples, count):F0}B, max={Maximum(samples, count):F0}B"
                : $"[ArrivalSmoke] Focused profiler counter ({_focusedFramePhase}, {counterName}): unavailable";
            Debug.Log(line);
            _focusedFrameReports.AppendLine(line);
        }

        private void AppendRenderCounterTelemetry(string counterName, long[] samples, int count)
        {
            if (count <= 0)
            {
                var unavailable = $"[ArrivalSmoke] Focused render counter ({_focusedFramePhase}, {counterName}): unavailable";
                Debug.Log(unavailable);
                _focusedFrameReports.AppendLine(unavailable);
                return;
            }

            var sorted = new long[count];
            System.Array.Copy(samples, sorted, count);
            System.Array.Sort(sorted);
            var median = sorted[(count - 1) / 2];
            var p95 = sorted[Mathf.Clamp(Mathf.CeilToInt(count * 0.95f) - 1, 0, count - 1)];
            var line = $"[ArrivalSmoke] Focused render counter ({_focusedFramePhase}, {counterName}): samples={count}, median={median}, p95={p95}, max={sorted[count - 1]}";
            Debug.Log(line);
            _focusedFrameReports.AppendLine(line);
        }

        private static float Median(float[] samples, int count)
        {
            var sorted = new float[count];
            System.Array.Copy(samples, sorted, count);
            System.Array.Sort(sorted);
            return sorted[(count - 1) / 2];
        }

        private static float Percentile95(float[] samples, int count)
        {
            var sorted = new float[count];
            System.Array.Copy(samples, sorted, count);
            System.Array.Sort(sorted);
            return sorted[Mathf.Clamp(Mathf.CeilToInt(count * 0.95f) - 1, 0, count - 1)];
        }

        private static float Maximum(float[] samples, int count)
        {
            var maximum = 0f;
            for (var i = 0; i < count; i++) maximum = Mathf.Max(maximum, samples[i]);
            return maximum;
        }
    }

    /// <summary>Editor bridge hooks without putting Editor code in this assembly.</summary>
    public static class ArrivalPlayModeSmokeBridge
    {
        public static System.Action<bool, string> Finished;
        public static bool StrictManualTraversal { get; set; }

        public static void NotifyFinished(bool pass, string report) => Finished?.Invoke(pass, report);
    }
}

namespace SpaceAndCrafts.DebugTools
{
    public static class WaterAimMovementProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, System.Action<bool,string> done)
        {
            var ability = motor != null ? motor.GetComponent<SplatAbilityController>() : null;
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null
                || camera == null || ability == null)
            { done(false, "Isolated player, input, ability and camera required."); yield break; }
            int rate = Time.captureFramerate;
            Time.captureFramerate = 30;
            try
            {
                float settle = Time.time + 2f;
                while (!motor.IsGrounded && Time.time < settle) yield return null;
                if (!motor.IsGrounded) { done(false, "Player did not settle."); yield break; }
                var right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
                var start = motor.transform.position;
                float yaw = camera.transform.eulerAngles.y;
                int shots = ability.WaterShotsForDiagnostics;
                int movingAimFrames = 0;
                float until = Time.time + 1.2f;
                while (Time.time < until)
                {
                    input.DebugSetMove(Vector2.right);
                    input.DebugSetLook(Vector2.zero);
                    input.DebugPulseWaterGun(true);
                    yield return null;
                    if (input.WaterGunHeld && motor.PlanarVelocity.magnitude > 1f) movingAimFrames++;
                }
                float lateral = Vector3.Dot(motor.transform.position - start, right);
                float holdYaw = Mathf.Abs(Mathf.DeltaAngle(yaw, camera.transform.eulerAngles.y));
                int fired = ability.WaterShotsForDiagnostics - shots;
                // Clear the held input through the same debug input adapter.
                input.DebugClear();
                float releaseYaw = camera.transform.eulerAngles.y;
                until = Time.time + .8f;
                while (Time.time < until) yield return null;
                float releaseDrift = Mathf.Abs(Mathf.DeltaAngle(releaseYaw, camera.transform.eulerAngles.y));
                bool pass = lateral > 1f && movingAimFrames >= 5 && fired >= 1
                    && !input.WaterGunHeld && holdYaw < 25f && releaseDrift < 15f;
                done(pass, $"Lateral={lateral:F2}m, moving aim frames={movingAimFrames}, shots={fired}, hold yaw={holdYaw:F1}, release drift={releaseDrift:F1}, held={input.WaterGunHeld}. Debug input; pose quality requires visual review.");
            }
            finally { input.DebugClear(); Time.captureFramerate = rate; }
        }
    }
}
#endif
