#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Debugging;
using SpaceAndCrafts.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>
    /// Wave 10 visual capture runner: captures 1600x900 GPU-rendered PlayMode frames of
    /// World11_PaperSkiesObservatory, World12_RibbonRidgeCanyon, and RainbowWorld_Arrival
    /// with SpaceAndCraftsDevConsole open (IMGUI captured via ScreenCapture).
    /// Invoke without -quit and without -nographics:
    /// -executeMethod SpaceAndCrafts.EditorTools.Wave10CaptureCli.RunCaptureSuite
    /// </summary>
    [InitializeOnLoad]
    public static class Wave10CaptureCli
    {
        private const string World11Scene = "Assets/SpaceAndCrafts/Scenes/Worlds/World11_PaperSkiesObservatory.unity";
        private const string World12Scene = "Assets/SpaceAndCrafts/Scenes/Worlds/World12_RibbonRidgeCanyon.unity";
        private const string ArrivalScene = "Assets/SpaceAndCrafts/Scenes/RainbowWorld/RainbowWorld_Arrival.unity";

        private const string ActiveKey = "Wave10Capture.Active";
        private const string StageKey = "Wave10Capture.Stage";
        private const string OutputDirKey = "Wave10Capture.OutputDir";
        private const string WaitFramesKey = "Wave10Capture.WaitFrames";
        private const string StartTimeKey = "Wave10Capture.StartTime";
        private const string ScreenshotPendingPathKey = "Wave10Capture.PendingScreenshot";

        private const int Width = 1600;
        private const int Height = 900;

        static Wave10CaptureCli()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;
        }

        [MenuItem("Space & Crafts/Swarm/Run Wave 10 Visual Capture")]
        public static void RunCaptureSuite()
        {
            var outputDir = Environment.GetEnvironmentVariable("WAVE10_CAPTURE_DIR");
            if (string.IsNullOrWhiteSpace(outputDir))
            {
                outputDir = Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, "Logs", "wave10-captures");
            }

            Directory.CreateDirectory(outputDir);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(StageKey, 0);
            SessionState.SetString(OutputDirKey, outputDir);
            SessionState.SetInt(WaitFramesKey, 0);
            SessionState.SetString(ScreenshotPendingPathKey, string.Empty);
            SessionState.SetFloat(StartTimeKey, (float)EditorApplication.timeSinceStartup);

            OpenSceneAndEnterPlayMode(World11Scene);
        }

        private static void OpenSceneAndEnterPlayMode(string scenePath)
        {
            Debug.Log($"[Wave10Capture] Opening {scenePath} and entering PlayMode...");
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            SessionState.SetInt(WaitFramesKey, 0);
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;

            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                Time.maximumDeltaTime = 0.033f;
                Application.targetFrameRate = 60;
                SessionState.SetInt(WaitFramesKey, 0);
                return;
            }

            if (state == PlayModeStateChange.EnteredEditMode)
            {
                var stage = SessionState.GetInt(StageKey, 0);
                if (stage == 1)
                {
                    OpenSceneAndEnterPlayMode(World12Scene);
                }
                else if (stage == 2)
                {
                    OpenSceneAndEnterPlayMode(ArrivalScene);
                }
                else if (stage >= 3)
                {
                    Finish(0);
                }
            }
        }

        private static void OnEditorUpdate()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;

            var startTime = SessionState.GetFloat(StartTimeKey, 0f);
            if (EditorApplication.timeSinceStartup - startTime > 300f)
            {
                Debug.LogError("[Wave10Capture] Timed out after 300s.");
                Finish(1);
                return;
            }

            if (!EditorApplication.isPlaying) return;

            var waitFrames = SessionState.GetInt(WaitFramesKey, 0) + 1;
            SessionState.SetInt(WaitFramesKey, waitFrames);

            var stage = SessionState.GetInt(StageKey, 0);
            var outputDir = SessionState.GetString(OutputDirKey, string.Empty);

            // Stage 0: World 11 (spawn vista + boss closeup)
            if (stage == 0 && waitFrames >= 25)
            {
                CaptureWorldShots(outputDir, "wave10_w11_paper_skies");
                SessionState.SetInt(StageKey, 1);
                EditorApplication.ExitPlaymode();
                return;
            }

            // Stage 1: World 12 (spawn vista + boss closeup)
            if (stage == 1 && waitFrames >= 25)
            {
                CaptureWorldShots(outputDir, "wave10_w12_ribbon_ridge");
                SessionState.SetInt(StageKey, 2);
                EditorApplication.ExitPlaymode();
                return;
            }

            // Stage 2: RainbowWorld_Arrival with Dev Console open (capture IMGUI via ScreenCapture)
            if (stage == 2)
            {
                if (waitFrames == 15)
                {
                    TrySetGameViewSize(Width, Height);
                    var console = Object.FindAnyObjectByType<SpaceAndCraftsDevConsole>();
                    if (console != null)
                    {
                        console.SetOpen(true);
                        Debug.Log("[Wave10Capture] Opened SpaceAndCraftsDevConsole for screenshot.");
                    }
                    else
                    {
                        Debug.LogWarning("[Wave10Capture] SpaceAndCraftsDevConsole not found in scene!");
                    }
                    return;
                }

                if (waitFrames == 30)
                {
                    var path = Path.Combine(outputDir, "wave10_arrival_dev_console.png");
                    SessionState.SetString(ScreenshotPendingPathKey, path);
                    ScreenCapture.CaptureScreenshot(path);
                    Debug.Log($"[Wave10Capture] Requested ScreenCapture to {path}");
                    return;
                }

                if (waitFrames >= 45)
                {
                    var path = SessionState.GetString(ScreenshotPendingPathKey, string.Empty);
                    if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    {
                        Debug.Log($"[Wave10Capture] Captured {path} ({new FileInfo(path).Length} bytes)");
                    }
                    else
                    {
                        Debug.LogWarning($"[Wave10Capture] ScreenCapture did not write {path}; falling back to RenderCameraToPng.");
                        var cam = FindGameplayCamera();
                        if (cam != null && !string.IsNullOrEmpty(path))
                        {
                            RenderCameraToPng(cam, path, true);
                        }
                    }

                    SessionState.SetInt(StageKey, 3);
                    EditorApplication.ExitPlaymode();
                }
            }
        }

        private static void CaptureWorldShots(string outputDir, string prefix)
        {
            var cam = FindGameplayCamera();
            if (cam == null)
            {
                Debug.LogError($"[Wave10Capture] No camera found for {prefix}!");
                return;
            }

            // Shot 1: gameplay vista
            var vistaPath = Path.Combine(outputDir, $"{prefix}_vista.png");
            RenderCameraToPng(cam, vistaPath, true);
            Debug.Log($"[Wave10Capture] Captured {vistaPath}");

            // Shot 2: boss close-up using a temporary camera
            var boss = Object.FindAnyObjectByType<WorldBossExam>();
            if (boss != null)
            {
                var origPos = cam.transform.position;
                var origRot = cam.transform.rotation;
                try
                {
                    var bossPos = boss.transform.position + Vector3.up * 1.8f;
                    var focusPos = bossPos;
                    var renderers = boss.GetComponentsInChildren<Renderer>();
                    if (renderers.Length > 0)
                    {
                        var bounds = renderers[0].bounds;
                        for (var i = 1; i < renderers.Length; i++)
                        {
                            bounds.Encapsulate(renderers[i].bounds);
                        }
                        focusPos = bounds.center;
                        var radius = Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z);
                        var dist = Mathf.Clamp(radius * 3.1f, 5.0f, 12.0f);
                        var player = Object.FindAnyObjectByType<SplatMotor>();
                        var dir = player != null ? (player.transform.position - focusPos) : Vector3.back;
                        dir.y = 0f;
                        if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
                        dir.Normalize();
                        cam.transform.position = focusPos + dir * dist + Vector3.up * (radius * 0.55f);
                    }
                    else
                    {
                        cam.transform.position = focusPos + new Vector3(0f, 2.2f, -7.5f);
                    }
                    cam.transform.LookAt(focusPos);
                    var bossPath = Path.Combine(outputDir, $"{prefix}_boss.png");
                    RenderCameraToPng(cam, bossPath, false);
                    Debug.Log($"[Wave10Capture] Captured {bossPath}");
                }
                finally
                {
                    cam.transform.position = origPos;
                    cam.transform.rotation = origRot;
                }
            }
            else
            {
                Debug.LogWarning($"[Wave10Capture] No WorldBossExam found for {prefix}.");
            }
        }

        private static Camera FindGameplayCamera()
        {
            if (Camera.main != null) return Camera.main;
            var cams = Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude);
            return cams.Length > 0 ? cams[0] : null;
        }

        private static void TrySetGameViewSize(int width, int height)
        {
            try
            {
                var gameViewType = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView");
                if (gameViewType == null) return;
                var gameView = EditorWindow.GetWindow(gameViewType);
                if (gameView == null) return;
                gameView.position = new Rect(0, 0, width, height + 21);
                gameView.Repaint();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Wave10Capture] TrySetGameViewSize failed: {ex.Message}");
            }
        }

        private static void RenderCameraToPng(Camera camera, string outputPath, bool includeOverlayUi)
        {
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            var prevActive = RenderTexture.active;
            var prevTarget = camera.targetTexture;
            var prevAspect = camera.aspect;

            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude);
            var origModes = new RenderMode[canvases.Length];
            var origCams = new Camera[canvases.Length];
            var origDist = new float[canvases.Length];
            var origEnabled = new bool[canvases.Length];

            try
            {
                for (var i = 0; i < canvases.Length; i++)
                {
                    var c = canvases[i];
                    origModes[i] = c.renderMode;
                    origCams[i] = c.worldCamera;
                    origDist[i] = c.planeDistance;
                    origEnabled[i] = c.enabled;

                    if (!includeOverlayUi)
                    {
                        if (c.renderMode == RenderMode.ScreenSpaceOverlay || c.renderMode == RenderMode.ScreenSpaceCamera)
                            c.enabled = false;
                    }
                    else if (c.renderMode == RenderMode.ScreenSpaceOverlay)
                    {
                        c.renderMode = RenderMode.ScreenSpaceCamera;
                        c.worldCamera = camera;
                        c.planeDistance = Mathf.Max(1.0f, camera.nearClipPlane + 0.15f);
                    }
                }

                Canvas.ForceUpdateCanvases();
                rt.Create();
                camera.targetTexture = rt;
                camera.aspect = (float)Width / Height;
                camera.ResetWorldToCameraMatrix();
                camera.ResetProjectionMatrix();

                if (GraphicsSettings.currentRenderPipeline != null)
                {
                    var request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
                    RenderPipeline.SubmitRenderRequest(camera, request);
                }
                else
                {
                    camera.Render();
                }

                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
                tex.Apply(false, false);
                Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
                File.WriteAllBytes(outputPath, tex.EncodeToPNG());
            }
            finally
            {
                for (var i = 0; i < canvases.Length; i++)
                {
                    var c = canvases[i];
                    if (c == null) continue;
                    c.renderMode = origModes[i];
                    c.worldCamera = origCams[i];
                    c.planeDistance = origDist[i];
                    c.enabled = origEnabled[i];
                }
                camera.targetTexture = prevTarget;
                camera.aspect = prevAspect;
                RenderTexture.active = prevActive;
                Object.DestroyImmediate(tex);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        private static void Finish(int exitCode)
        {
            SessionState.SetBool(ActiveKey, false);
            Debug.Log($"[Wave10Capture] Finished with exitCode={exitCode}");
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(exitCode);
            }
        }
    }
}
#endif
