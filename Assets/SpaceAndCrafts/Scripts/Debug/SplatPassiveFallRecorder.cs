#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Collections;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>
    /// Passive, Editor-only telemetry for an ordinary Splat movement/fall trace.
    /// It never drives input, moves the player, changes a save, or edits a scene asset.
    /// </summary>
    public sealed class SplatPassiveFallRecorder : MonoBehaviour
    {
        private const float CaptureTimeoutSeconds = 120f;
        private const float PostTerminalTailSeconds = 0.3f;
        private const float SupportRayDistance = 100f;
        private const float RespawnDiscontinuityMeters = 12f;

        private static SplatPassiveFallRecorder s_active;

        public static string LastOutputPathForDiagnostics { get; private set; } = string.Empty;
        public static string LastStatusForDiagnostics { get; private set; } = string.Empty;
        public static bool IsRecording => s_active != null && !s_active._finished;

        private SplatMotor _motor;
        private SplatMeshyAnimatorDriver _driver;
        private Animator _animator;
        private CharacterController _controller;
        private Camera _camera;
        private SkinnedMeshRenderer[] _renderers = Array.Empty<SkinnedMeshRenderer>();
        private StreamWriter _writer;
        private readonly StringBuilder _row = new StringBuilder(1024);
        private bool _finished;
        private bool _sawAirborne;
        private bool _sawFalling;
        private bool _landedPending;
        private bool _respawnPending;
        private bool _previousGrounded;
        private bool _terminalTailActive;
        private bool _sawAnySample;
        private Vector3 _previousPosition;
        private float _startedUnscaledTime;
        private float _terminalTailRemaining;
        private int _sampleCount;
        private int _respawnCount;
        private int _flushCountdown;

        /// <summary>
        /// Starts a passive recorder only after entering an isolated-save Editor Play Mode.
        /// Invoke after the project has completed its domain reload and the sentinel is active.
        /// </summary>
        public static bool StartPassiveCaptureForTesting()
        {
            if (!Application.isEditor || !EditorApplication.isPlaying
                || !PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Debug.LogError("[SplatPassiveFallRecorder] Refusing to start: requires Editor Play Mode with the isolated-save sentinel active.");
                return false;
            }

            if (IsRecording)
            {
                Debug.LogWarning("[SplatPassiveFallRecorder] A passive capture is already running.");
                return false;
            }

            var host = new GameObject("~SplatPassiveFallRecorder");
            DontDestroyOnLoad(host);
            s_active = host.AddComponent<SplatPassiveFallRecorder>();
            return s_active != null && !s_active._finished;
        }

        /// <summary>Ends the current capture without affecting the player or the running scene.</summary>
        public static void StopPassiveCaptureForTesting()
        {
            if (s_active != null)
                s_active.Finish("manual-stop");
        }

        private void Start()
        {
            if (!Application.isEditor || !EditorApplication.isPlaying
                || !PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Finish("safety-sentinel-lost-before-start");
                return;
            }

            _motor = FindAnyObjectByType<SplatMotor>();
            _driver = _motor != null ? SplatMeshyAnimatorDriver.FindForPlayer(_motor.transform) : null;
            _animator = FindActiveAnimator(_driver);
            _controller = _motor != null ? _motor.GetComponent<CharacterController>() : null;
            _camera = Camera.main;
            var visual = _motor != null ? SplatMeshyVisualMode.ResolveVisual(_motor.transform) : null;
            _renderers = visual != null
                ? visual.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                : Array.Empty<SkinnedMeshRenderer>();

            if (_motor == null || _driver == null || _animator == null || _camera == null)
            {
                Debug.LogError("[SplatPassiveFallRecorder] Cannot bind telemetry: player motor, active Odyssey animator, or main camera is missing.");
                Finish("bind-failed");
                return;
            }

            if (!TryOpenOutput(out var outputPath, out var outputWriter, out var error))
            {
                Debug.LogError("[SplatPassiveFallRecorder] " + error);
                Finish("output-failed");
                return;
            }

            LastOutputPathForDiagnostics = outputPath;
            LastStatusForDiagnostics = "recording";
            _writer = outputWriter;
            _startedUnscaledTime = Time.unscaledTime;
            _previousGrounded = _motor.IsGrounded;
            _previousPosition = _motor.transform.position;
            _sawAirborne = !_previousGrounded;
            _respawnCount = 0;
            _writer.WriteLine("utc,frame,time,unscaledTime,event,position,grounded,verticalVelocity,groundSupportPoint,walkableSupport,probeIndex,supportRayHit,supportRayCollider,supportRayDistance,animatorController,currentStateHash,currentStateNormalizedTime,nextStateHash,nextStateNormalizedTime,animatorTransition,currentClip,nextClip,descentBraceWeight,rootViewport,rendererWorldBoundsMin,rendererWorldBoundsMax,rendererViewportMin,rendererViewportMax,respawnCount");
            _writer.Flush();
            _motor.Landed += OnLanded;
            GameEvents.PlayerRespawned += OnPlayerRespawned;

            Debug.Log($"[SplatPassiveFallRecorder] Recording passively to {outputPath}. It will not inject input or move Splat.");
            StartCoroutine(CaptureLoop());
        }

        private static Animator FindActiveAnimator(SplatMeshyAnimatorDriver driver)
        {
            if (driver == null)
                return null;

            var expectedControllerName = driver.RuntimeControllerNameForDiagnostics;
            var candidates = driver.GetComponentsInChildren<Animator>(true);
            for (var i = 0; i < candidates.Length; i++)
            {
                var candidate = candidates[i];
                if (candidate != null && candidate.isActiveAndEnabled
                    && candidate.gameObject.activeInHierarchy
                    && candidate.runtimeAnimatorController != null
                    && string.Equals(candidate.runtimeAnimatorController.name, expectedControllerName, StringComparison.Ordinal))
                    return candidate;
            }

            return null;
        }

        private static bool TryOpenOutput(out string outputPath, out StreamWriter writer, out string error)
        {
            outputPath = string.Empty;
            writer = null;
            error = string.Empty;
            try
            {
                var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                var tempRoot = Path.GetFullPath(Path.Combine(projectRoot, "Temp"));
                var rootPrefix = projectRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    + Path.DirectorySeparatorChar;
                var tempPrefix = tempRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    + Path.DirectorySeparatorChar;
                if (!tempRoot.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    error = "Refusing output path outside the project Temp folder.";
                    return false;
                }

                Directory.CreateDirectory(tempRoot);
                var fileName = "SplatPassiveFall_" + DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture) + ".csv";
                outputPath = Path.GetFullPath(Path.Combine(tempRoot, fileName));
                if (!outputPath.StartsWith(tempPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    outputPath = string.Empty;
                    error = "Refusing output file outside the project Temp folder.";
                    return false;
                }

                // Use a small, explicit stream so the capture is durable in chunks
                // without flushing every frame and distorting frame-time evidence.
                var stream = new FileStream(outputPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
                writer = new StreamWriter(stream, new UTF8Encoding(false));
                return true;
            }
            catch (Exception exception)
            {
                outputPath = string.Empty;
                error = "Unable to create the Temp-only CSV: " + exception.GetType().Name;
                return false;
            }
        }

        private void OnLanded()
        {
            _landedPending = true;
        }

        private void OnPlayerRespawned()
        {
            _respawnPending = true;
            _respawnCount++;
        }

        private IEnumerator CaptureLoop()
        {
            while (!_finished)
            {
                yield return new WaitForEndOfFrame();
                if (_motor == null)
                {
                    Finish("player-lost");
                    yield break;
                }

                RecordSample();
                var elapsed = Time.unscaledTime - _startedUnscaledTime;
                if (_terminalTailActive)
                {
                    _terminalTailRemaining -= Time.unscaledDeltaTime;
                    if (_terminalTailRemaining <= 0f)
                    {
                        Finish(_respawnCount > 0 ? "respawn-captured" : "landing-captured");
                        yield break;
                    }
                }
                else if (elapsed >= CaptureTimeoutSeconds)
                {
                    Finish(_sawAirborne ? "timeout-before-landing" : "timeout-waiting-for-airborne");
                    yield break;
                }
            }
        }

        private void RecordSample()
        {
            var grounded = _motor.IsGrounded;
            var position = _motor.transform.position;
            var verticalVelocity = _motor.VerticalVelocity;
            var eventName = "frame";

            if (!grounded && !_sawAirborne)
            {
                _sawAirborne = true;
                eventName = "airborne-start";
            }

            if (_sawAirborne && !grounded && verticalVelocity < -0.05f && !_sawFalling)
            {
                _sawFalling = true;
                eventName = "falling-start";
            }

            if (_sawAirborne && _previousGrounded && grounded && !_respawnPending)
            {
                eventName = _landedPending ? "landed-event" : "grounded-after-airborne";
                BeginTerminalTail();
            }

            var positionDelta = Vector3.Distance(position, _previousPosition);
            if (_sawAirborne && !_respawnPending && positionDelta >= RespawnDiscontinuityMeters)
            {
                eventName = "respawn-position-discontinuity";
                _respawnCount++;
                _respawnPending = true;
            }

            if (_respawnPending)
            {
                eventName = "respawn-event";
                _respawnPending = false;
                BeginTerminalTail();
            }

            if (_landedPending)
            {
                if (grounded)
                {
                    eventName = "landed-event";
                    BeginTerminalTail();
                }
                _landedPending = false;
            }

            var supportRayHit = Physics.Raycast(
                position + Vector3.up * 0.05f,
                Vector3.down,
                out var supportHit,
                SupportRayDistance,
                _motor.GroundSupportMask,
                QueryTriggerInteraction.Ignore)
                && supportHit.normal.y >= 0.65f;
            var currentState = _animator.GetCurrentAnimatorStateInfo(0);
            var transitioning = _animator.IsInTransition(0);
            var nextState = transitioning ? _animator.GetNextAnimatorStateInfo(0) : default;
            var currentClip = GetClipName(_animator.GetCurrentAnimatorClipInfo(0));
            var nextClip = transitioning ? GetClipName(_animator.GetNextAnimatorClipInfo(0)) : string.Empty;
            var worldBounds = CalculateWorldBounds(out var hasBounds);
            var viewportBounds = hasBounds ? CalculateViewportBounds(worldBounds, _camera) : new Bounds();
            var rootViewport = _camera.WorldToViewportPoint(position);

            _row.Clear();
            AppendField(_row, DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            AppendField(_row, Time.frameCount.ToString(CultureInfo.InvariantCulture));
            AppendField(_row, F(Time.time));
            AppendField(_row, F(Time.unscaledTime));
            AppendField(_row, eventName);
            AppendField(_row, V3(position));
            AppendField(_row, grounded.ToString());
            AppendField(_row, F(verticalVelocity));
            AppendField(_row, V3(_motor.GroundSupportPoint));
            AppendField(_row, (_motor.WalkableSupportProbeIndexForDiagnostics >= 0).ToString());
            AppendField(_row, _motor.WalkableSupportProbeIndexForDiagnostics.ToString(CultureInfo.InvariantCulture));
            AppendField(_row, supportRayHit.ToString());
            AppendField(_row, supportRayHit && supportHit.collider != null ? supportHit.collider.name : string.Empty);
            AppendField(_row, supportRayHit ? F(supportHit.distance) : string.Empty);
            AppendField(_row, _driver.RuntimeControllerNameForDiagnostics);
            AppendField(_row, currentState.fullPathHash.ToString(CultureInfo.InvariantCulture));
            AppendField(_row, F(currentState.normalizedTime));
            AppendField(_row, transitioning ? nextState.fullPathHash.ToString(CultureInfo.InvariantCulture) : string.Empty);
            AppendField(_row, transitioning ? F(nextState.normalizedTime) : string.Empty);
            AppendField(_row, transitioning.ToString());
            AppendField(_row, currentClip);
            AppendField(_row, nextClip);
            AppendField(_row, F(_driver.DescentPoseWeightForDiagnostics));
            AppendField(_row, V3(rootViewport));
            AppendField(_row, hasBounds ? V3(worldBounds.min) : string.Empty);
            AppendField(_row, hasBounds ? V3(worldBounds.max) : string.Empty);
            AppendField(_row, hasBounds ? V3(viewportBounds.min) : string.Empty);
            AppendField(_row, hasBounds ? V3(viewportBounds.max) : string.Empty);
            AppendField(_row, _respawnCount.ToString(CultureInfo.InvariantCulture));
            _writer.WriteLine(_row.ToString());

            _sampleCount++;
            _flushCountdown++;
            if (_flushCountdown >= 15)
            {
                _writer.Flush();
                _flushCountdown = 0;
            }

            _previousGrounded = grounded;
            _previousPosition = position;
            _sawAnySample = true;
        }

        private void BeginTerminalTail()
        {
            if (_terminalTailActive)
                return;
            _terminalTailActive = true;
            _terminalTailRemaining = PostTerminalTailSeconds;
        }

        private Bounds CalculateWorldBounds(out bool found)
        {
            found = false;
            var bounds = new Bounds();
            for (var i = 0; i < _renderers.Length; i++)
            {
                var renderer = _renderers[i];
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                    continue;
                if (!found)
                {
                    bounds = renderer.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }
            return bounds;
        }

        private static Bounds CalculateViewportBounds(Bounds worldBounds, Camera camera)
        {
            var first = true;
            var result = new Bounds();
            for (var mask = 0; mask < 8; mask++)
            {
                var corner = new Vector3(
                    (mask & 1) == 0 ? worldBounds.min.x : worldBounds.max.x,
                    (mask & 2) == 0 ? worldBounds.min.y : worldBounds.max.y,
                    (mask & 4) == 0 ? worldBounds.min.z : worldBounds.max.z);
                var viewport = camera.WorldToViewportPoint(corner);
                if (first)
                {
                    result = new Bounds(viewport, Vector3.zero);
                    first = false;
                }
                else
                {
                    result.Encapsulate(viewport);
                }
            }
            return result;
        }

        private static string GetClipName(AnimatorClipInfo[] clips)
        {
            return clips != null && clips.Length > 0 && clips[0].clip != null
                ? clips[0].clip.name
                : string.Empty;
        }

        private static void AppendField(StringBuilder builder, string value)
        {
            if (builder.Length > 0)
                builder.Append(',');
            builder.Append(EscapeCsv(value));
        }

        private static string EscapeCsv(string value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;
            if (value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0)
                return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static string F(float value) => value.ToString("F4", CultureInfo.InvariantCulture);
        private static string V3(Vector3 value) =>
            F(value.x) + ";" + F(value.y) + ";" + F(value.z);

        private void Finish(string status)
        {
            if (_finished)
                return;
            _finished = true;
            LastStatusForDiagnostics = status;
            if (_motor != null)
                _motor.Landed -= OnLanded;
            GameEvents.PlayerRespawned -= OnPlayerRespawned;
            try
            {
                if (_writer != null)
                {
                    _writer.Flush();
                    _writer.Dispose();
                    _writer = null;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[SplatPassiveFallRecorder] CSV close failed: " + exception.GetType().Name);
            }

            if (s_active == this)
                s_active = null;
            if (_sawAnySample)
                Debug.Log($"[SplatPassiveFallRecorder] Finished status={status}, samples={_sampleCount}, sawAirborne={_sawAirborne}, sawFalling={_sawFalling}, path={LastOutputPathForDiagnostics}");
            else
                Debug.Log($"[SplatPassiveFallRecorder] Finished status={status}, no samples recorded, path={LastOutputPathForDiagnostics}");

            if (Application.isPlaying)
                Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (!_finished)
                Finish("destroyed");
        }
    }
}
#endif
