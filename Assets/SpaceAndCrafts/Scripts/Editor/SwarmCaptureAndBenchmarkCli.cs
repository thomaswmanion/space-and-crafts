#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Crafting;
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
    /// Reusable batch-mode visual capture & diagnostic suite for the QA/Benchmark swarm.
    /// Captures 1600x900 GPU-rendered Play Mode frames across HomeMenu, WorkshopHub,
    /// and RainbowWorld_Arrival (spawn vista, Splat close-ups, mid-route/platforms,
    /// enemies, BuildSite/Gulch, and Boss arena), plus runs ArrivalSceneValidator.
    /// Configure output via env vars SWARM_CAPTURE_DIR and SWARM_CAPTURE_PREFIX.
    /// Invoke without -quit and without -nographics:
    /// -executeMethod SpaceAndCrafts.EditorTools.SwarmCaptureAndBenchmarkCli.RunCaptureSuite
    /// </summary>
    [InitializeOnLoad]
    public static class SwarmCaptureAndBenchmarkCli
    {
        private const string HomeMenuScene = "Assets/SpaceAndCrafts/Scenes/Menus/HomeMenu.unity";
        private const string WorkshopHubScene = "Assets/SpaceAndCrafts/Scenes/Menus/WorkshopHub.unity";
        private const string ArrivalScene = "Assets/SpaceAndCrafts/Scenes/RainbowWorld/RainbowWorld_Arrival.unity";

        private const string ActiveKey = "SwarmCapture.Active";
        private const string StageKey = "SwarmCapture.Stage";
        private const string OutputDirKey = "SwarmCapture.OutputDir";
        private const string PrefixKey = "SwarmCapture.Prefix";
        private const string WaitFramesKey = "SwarmCapture.WaitFrames";
        private const string PendingSceneKey = "SwarmCapture.PendingScene";
        private const string StartTimeKey = "SwarmCapture.StartTime";

        private const int Width = 1600;
        private const int Height = 900;

        static SwarmCaptureAndBenchmarkCli()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;
        }

        [MenuItem("Space & Crafts/Swarm/Run Full Visual Capture Suite")]
        public static void RunCaptureSuite()
        {
            var outputDir = Environment.GetEnvironmentVariable("SWARM_CAPTURE_DIR");
            if (string.IsNullOrWhiteSpace(outputDir))
            {
                outputDir = Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, "Logs", "swarm-captures");
            }

            var prefix = Environment.GetEnvironmentVariable("SWARM_CAPTURE_PREFIX");
            if (string.IsNullOrWhiteSpace(prefix))
            {
                prefix = "baseline";
            }

            Directory.CreateDirectory(outputDir);
            var logsDir = Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, "Logs");
            Directory.CreateDirectory(logsDir);

            // Step 0: Run ArrivalSceneValidator in EditMode and persist report
            try
            {
                var valid = ArrivalSceneValidator.Validate(out var report);
                var validatorPath = Path.Combine(logsDir, $"swarm-{prefix}-validator.txt");
                File.WriteAllText(validatorPath, $"VALID={valid}\n{report}");
                Debug.Log($"[SwarmCapture] ArrivalSceneValidator VALID={valid}. Saved to {validatorPath}\n{report}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SwarmCapture] ArrivalSceneValidator threw exception: {ex}");
            }

            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(StageKey, 0);
            SessionState.SetString(OutputDirKey, outputDir);
            SessionState.SetString(PrefixKey, prefix);
            SessionState.SetInt(WaitFramesKey, 0);
            SessionState.SetString(PendingSceneKey, HomeMenuScene);
            SessionState.SetFloat(StartTimeKey, (float)EditorApplication.timeSinceStartup);

            OpenSceneAndEnterPlayMode(HomeMenuScene);
        }

        private static void OpenSceneAndEnterPlayMode(string scenePath)
        {
            Debug.Log($"[SwarmCapture] Opening scene {scenePath} and entering PlayMode...");
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            SessionState.SetInt(WaitFramesKey, 0);
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(ActiveKey, false))
            {
                return;
            }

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
                    OpenSceneAndEnterPlayMode(WorkshopHubScene);
                }
                else if (stage == 2)
                {
                    OpenSceneAndEnterPlayMode(ArrivalScene);
                }
                else if (stage >= 3)
                {
                    FinishSuite(0);
                }
            }
        }

        private static void OnEditorUpdate()
        {
            if (!SessionState.GetBool(ActiveKey, false))
            {
                return;
            }

            var elapsed = (float)EditorApplication.timeSinceStartup - SessionState.GetFloat(StartTimeKey, 0f);
            if (elapsed > 240f)
            {
                Debug.LogError("[SwarmCapture] Safety timeout exceeded (240s). Aborting.");
                FinishSuite(2);
                return;
            }

            if (!EditorApplication.isPlaying)
            {
                return;
            }

            var stage = SessionState.GetInt(StageKey, 0);
            var waited = SessionState.GetInt(WaitFramesKey, 0) + 1;
            SessionState.SetInt(WaitFramesKey, waited);

            var requiredFrames = stage == 2 ? 95 : 30;
            if (waited < requiredFrames)
            {
                return;
            }

            var outputDir = SessionState.GetString(OutputDirKey, string.Empty);
            var prefix = SessionState.GetString(PrefixKey, "baseline");

            try
            {
                if (stage == 0)
                {
                    CaptureHomeMenu(outputDir, prefix);
                    SessionState.SetInt(StageKey, 1);
                    EditorApplication.ExitPlaymode();
                }
                else if (stage == 1)
                {
                    CaptureWorkshopHub(outputDir, prefix);
                    SessionState.SetInt(StageKey, 2);
                    EditorApplication.ExitPlaymode();
                }
                else if (stage == 2)
                {
                    CaptureArrivalViews(outputDir, prefix);
                    SessionState.SetInt(StageKey, 3);
                    EditorApplication.ExitPlaymode();
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SwarmCapture] Stage {stage} failed: {ex}");
                FinishSuite(1);
            }
        }

        private static void FinishSuite(int exitCode)
        {
            SessionState.SetBool(ActiveKey, false);
            Debug.Log($"[SwarmCapture] Finished capture suite with exitCode={exitCode}.");
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(exitCode);
            }
        }

        private static void CaptureHomeMenu(string outputDir, string prefix)
        {
            var cam = FindActiveCamera();
            var path = Path.Combine(outputDir, $"{prefix}_01_homemenu.png");
            RenderCameraToPng(cam, path, includeOverlayUi: true);
            Debug.Log($"[SwarmCapture] Saved {path} (cam={cam?.name})");
            LogSceneAudit("HomeMenu");
        }

        private static void CaptureWorkshopHub(string outputDir, string prefix)
        {
            var cam = FindActiveCamera();
            var path = Path.Combine(outputDir, $"{prefix}_02_workshophub.png");
            RenderCameraToPng(cam, path, includeOverlayUi: true);
            Debug.Log($"[SwarmCapture] Saved {path} (cam={cam?.name})");
            LogSceneAudit("WorkshopHub");
        }

        private static void CaptureArrivalViews(string outputDir, string prefix)
        {
            var mainCam = FindActiveCamera();
            var diag = new StringBuilder();
            diag.AppendLine("=== RAINBOW WORLD ARRIVAL DIAGNOSTICS ===");
            diag.AppendLine($"MainCamera: {(mainCam != null ? $"{mainCam.name} pos={mainCam.transform.position:F2} rot={mainCam.transform.eulerAngles:F1} fov={mainCam.fieldOfView:F1}" : "NULL")}");

            // 1. Live spawn vista with gameplay camera & HUD
            var spawnPath = Path.Combine(outputDir, $"{prefix}_03_arrival_spawn_vista.png");
            RenderCameraToPng(mainCam, spawnPath, includeOverlayUi: true);
            Debug.Log($"[SwarmCapture] Saved {spawnPath}");

            // Create a dedicated temporary camera matching MainCamera's URP settings for diagnostic framing
            var tempCamGo = new GameObject("~SwarmDiagnosticCamera");
            var tempCam = tempCamGo.AddComponent<Camera>();
            if (mainCam != null)
            {
                tempCam.CopyFrom(mainCam);
            }
            else
            {
                tempCam.fieldOfView = 55f;
                tempCam.nearClipPlane = 0.05f;
                tempCam.farClipPlane = 500f;
            }
            var mainData = mainCam != null ? mainCam.GetUniversalAdditionalCameraData() : null;
            var tempData = tempCam.GetUniversalAdditionalCameraData();
            if (mainData != null && tempData != null)
            {
                tempData.renderPostProcessing = mainData.renderPostProcessing;
                tempData.antialiasing = mainData.antialiasing;
            }

            try
            {
                // 2 & 3. Splat close-ups (front 3/4 and side profile)
                var splatMotor = Object.FindAnyObjectByType<SplatMotor>();
                var splatGo = splatMotor != null ? splatMotor.gameObject : GameObject.FindGameObjectWithTag("Player");
                if (splatGo != null)
                {
                    var splatBounds = ComputeCombinedBounds(splatGo, out var rendererSummary);
                    var groundInfo = "none";
                    var groundOrigin = new Vector3(splatBounds.center.x,
                        splatBounds.max.y + 0.25f, splatBounds.center.z);
                    var groundMask = splatMotor != null ? splatMotor.GroundSupportMask : ~0;
                    var groundHits = Physics.RaycastAll(groundOrigin, Vector3.down, 5f,
                        groundMask, QueryTriggerInteraction.Ignore);
                    Array.Sort(groundHits, (left, right) => left.distance.CompareTo(right.distance));
                    var playerRoot = splatMotor != null ? splatMotor.transform : splatGo.transform;
                    for (var hitIndex = 0; hitIndex < groundHits.Length; hitIndex++)
                    {
                        var groundHit = groundHits[hitIndex];
                        if (groundHit.collider == null
                            || groundHit.collider.transform == playerRoot
                            || groundHit.collider.transform.IsChildOf(playerRoot)
                            || groundHit.collider.GetComponentInParent<SplatMotor>() != null)
                        {
                            continue;
                        }

                        var boundsFloorDeltaMm = (splatBounds.min.y - groundHit.point.y) * 1000f;
                        groundInfo = $"hit={groundHit.collider.name} floorY={groundHit.point.y:F4} boundsFloorDeltaMm={boundsFloorDeltaMm:+0.0;-0.0;0.0}mm";
                        break;
                    }
                    diag.AppendLine($"Splat root={splatGo.name} pos={splatGo.transform.position:F3} scale={splatGo.transform.localScale:F3} boundsCenter={splatBounds.center:F3} boundsSize={splatBounds.size:F3} boundsMinY={splatBounds.min.y:F4} ground=[{groundInfo}]");
                    diag.AppendLine(rendererSummary);

                    var fwd = splatGo.transform.forward;
                    if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                    fwd.y = 0f;
                    fwd.Normalize();
                    var right = Vector3.Cross(Vector3.up, fwd).normalized;
                    var focus = splatBounds.center;
                    var radius = Mathf.Max(0.75f, splatBounds.extents.magnitude);

                    // Front 3/4 close-up
                    tempCam.fieldOfView = 36f;
                    tempCam.transform.position = focus + fwd * (radius * 2.4f) + right * (radius * 0.9f) + Vector3.up * (radius * 0.35f);
                    tempCam.transform.LookAt(focus + Vector3.up * 0.02f);
                    var splatFrontPath = Path.Combine(outputDir, $"{prefix}_04_arrival_splat_closeup_front.png");
                    RenderCameraToPng(tempCam, splatFrontPath, includeOverlayUi: false);
                    Debug.Log($"[SwarmCapture] Saved {splatFrontPath}");

                    // Side contact close-up (low angle to inspect feet on ground)
                    tempCam.fieldOfView = 34f;
                    tempCam.transform.position = focus + right * (radius * 2.5f) + Vector3.up * (-splatBounds.extents.y * 0.15f);
                    tempCam.transform.LookAt(new Vector3(focus.x, splatBounds.min.y + splatBounds.size.y * 0.42f, focus.z));
                    var splatSidePath = Path.Combine(outputDir, $"{prefix}_05_arrival_splat_closeup_side.png");
                    RenderCameraToPng(tempCam, splatSidePath, includeOverlayUi: false);
                    Debug.Log($"[SwarmCapture] Saved {splatSidePath}");
                }
                else
                {
                    diag.AppendLine("WARNING: Splat player object not found in Arrival!");
                }

                // 4. Mid-route & platforms vista
                var arrivalRoot = GameObject.Find("TEMP_ART_ArrivalWorld")?.transform;
                Vector3 ToWorld(Vector3 authored) => arrivalRoot != null ? arrivalRoot.TransformPoint(authored) : authored;

                tempCam.fieldOfView = 58f;
                var midCamPos = ToWorld(new Vector3(-16f, 15f, 10f));
                var midTarget = ToWorld(new Vector3(0f, 1.5f, 38f));
                tempCam.transform.position = midCamPos;
                tempCam.transform.LookAt(midTarget);
                var midRoutePath = Path.Combine(outputDir, $"{prefix}_06_arrival_midroute_platforms.png");
                RenderCameraToPng(tempCam, midRoutePath, includeOverlayUi: false);
                Debug.Log($"[SwarmCapture] Saved {midRoutePath}");

                // 5. Enemies close-up (ScrapMite & others)
                var mites = Object.FindObjectsByType<ScrapMite>(FindObjectsInactive.Exclude);
                diag.AppendLine($"ScrapMite count (active)={mites.Length}");
                if (mites.Length > 0)
                {
                    CaptureEnemyCloseup(tempCam, mites[0].gameObject, "ScrapMite[0]", Path.Combine(outputDir, $"{prefix}_07_arrival_enemies_closeup.png"), diag);
                }

                var floaters = Object.FindObjectsByType<ScrapFloater>(FindObjectsInactive.Exclude);
                diag.AppendLine($"ScrapFloater count (active)={floaters.Length}");
                if (floaters.Length > 0)
                {
                    CaptureEnemyCloseup(tempCam, floaters[0].gameObject, "ScrapFloater[0]", Path.Combine(outputDir, $"{prefix}_12_enemy_floater.png"), diag);
                }

                var rollers = Object.FindObjectsByType<ScrapRoller>(FindObjectsInactive.Exclude);
                diag.AppendLine($"ScrapRoller count (active)={rollers.Length}");
                if (rollers.Length > 0)
                {
                    CaptureEnemyCloseup(tempCam, rollers[0].gameObject, "ScrapRoller[0]", Path.Combine(outputDir, $"{prefix}_13_enemy_roller.png"), diag);
                }

                var spitters = Object.FindObjectsByType<ScrapSpitter>(FindObjectsInactive.Exclude);
                diag.AppendLine($"ScrapSpitter count (active)={spitters.Length}");
                if (spitters.Length > 0)
                {
                    var spitterTarget = spitters[spitters.Length - 1];
                    CaptureEnemyCloseup(tempCam, spitterTarget.gameObject, "ScrapSpitter", Path.Combine(outputDir, $"{prefix}_14_enemy_spitter.png"), diag);
                }

                // 6. BuildSite & Launch Meadow
                var buildSite = Object.FindAnyObjectByType<BuildSite>();
                if (buildSite != null)
                {
                    var bsPos = buildSite.transform.position;
                    diag.AppendLine($"BuildSite={buildSite.name} pos={bsPos:F3}");
                    tempCam.fieldOfView = 52f;
                    tempCam.transform.position = bsPos + new Vector3(-7.5f, 5.2f, -8.5f);
                    tempCam.transform.LookAt(bsPos + new Vector3(0f, 1.0f, 3.5f));
                    var buildPath = Path.Combine(outputDir, $"{prefix}_08_arrival_buildsite.png");
                    RenderCameraToPng(tempCam, buildPath, includeOverlayUi: false);
                    Debug.Log($"[SwarmCapture] Saved {buildPath}");
                }

                // 7. Boss Rattle / Scrap-Storm Sentinel arena (front-facing from player approach side)
                var sentinel = Object.FindAnyObjectByType<ScrapStormSentinel>();
                if (sentinel != null)
                {
                    var bossBounds = ComputeCombinedBounds(sentinel.gameObject, out var bossSummary);
                    diag.AppendLine($"Boss={sentinel.name} pos={sentinel.transform.position:F3} rot={sentinel.transform.eulerAngles:F1} boundsCenter={bossBounds.center:F3} boundsSize={bossBounds.size:F3}");
                    diag.AppendLine(bossSummary);

                    tempCam.fieldOfView = 48f;
                    var bPos = bossBounds.center;
                    tempCam.transform.position = bPos + new Vector3(-3.2f, 2.2f, -7.2f);
                    tempCam.transform.LookAt(bPos + Vector3.up * 0.25f);
                    var bossPath = Path.Combine(outputDir, $"{prefix}_09_arrival_boss_rattle.png");
                    RenderCameraToPng(tempCam, bossPath, includeOverlayUi: false);
                    Debug.Log($"[SwarmCapture] Saved {bossPath}");
                }

                // 8. High overview of entire Arrival landmass (open-world peninsula check)
                tempCam.fieldOfView = 60f;
                tempCam.transform.position = new Vector3(-34f, 34f, 18f);
                tempCam.transform.LookAt(new Vector3(0f, 0.5f, 24f));
                var overviewPath = Path.Combine(outputDir, $"{prefix}_10_arrival_world_overview.png");
                RenderCameraToPng(tempCam, overviewPath, includeOverlayUi: false);
                Debug.Log($"[SwarmCapture] Saved {overviewPath}");

                // 9. Rainbow Creek valley, switchback ramp, High Bluff & Secret Shrine Gazebo
                tempCam.fieldOfView = 55f;
                tempCam.transform.position = new Vector3(-13f, 8.5f, 25f);
                tempCam.transform.LookAt(new Vector3(2f, 0.5f, 35.5f));
                var creekPath = Path.Combine(outputDir, $"{prefix}_11_arrival_creek_and_bluff.png");
                RenderCameraToPng(tempCam, creekPath, includeOverlayUi: false);
                Debug.Log($"[SwarmCapture] Saved {creekPath}");

                // Audit pink/broken materials and lights
                AuditMaterialsAndLights(diag);
            }
            finally
            {
                Object.DestroyImmediate(tempCamGo);
            }

            var logsDir = Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, "Logs");
            var diagPath = Path.Combine(logsDir, $"swarm-{prefix}-arrival-diagnostics.txt");
            File.WriteAllText(diagPath, diag.ToString());
            Debug.Log($"[SwarmCapture] Saved diagnostics to {diagPath}\n{diag}");
        }

        [MenuItem("Space & Crafts/Swarm/Build WebGL Player (Builds/WebGL)")]
        public static string BuildWebGLPlayer()
        {
            const string outputDir = "Builds/WebGL";
            Directory.CreateDirectory(outputDir);
            var enabledScenes = new List<string>();
            foreach (var scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled && File.Exists(scene.path))
                {
                    enabledScenes.Add(scene.path);
                }
            }

            if (enabledScenes.Count == 0)
            {
                throw new InvalidOperationException("No enabled scenes found in EditorBuildSettings.");
            }

            var options = new BuildPlayerOptions
            {
                scenes = enabledScenes.ToArray(),
                locationPathName = outputDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            var msg = $"WebGL result={s.result} sizeMB={s.totalSize / (1024f * 1024f):F1} time={s.totalTime.TotalSeconds:F1}s errors={s.totalErrors} warnings={s.totalWarnings} path={Path.GetFullPath(outputDir)}";
            if (s.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                Debug.Log("[SwarmCapture] " + msg);
            }
            else
            {
                Debug.LogError("[SwarmCapture] " + msg);
            }
            return msg;
        }

        private static void CaptureEnemyCloseup(Camera tempCam, GameObject enemyGo, string label, string outPath, StringBuilder diag)
        {
            var bounds = ComputeCombinedBounds(enemyGo, out var summary);
            diag.AppendLine($"{label}={enemyGo.name} pos={enemyGo.transform.position:F3} boundsCenter={bounds.center:F3} boundsSize={bounds.size:F3}");
            diag.AppendLine(summary);

            var fwd = enemyGo.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = -Vector3.forward;
            fwd.Normalize();
            var right = Vector3.Cross(Vector3.up, fwd).normalized;
            var rad = Mathf.Max(0.65f, bounds.extents.magnitude);

            tempCam.fieldOfView = 40f;
            tempCam.transform.position = bounds.center + fwd * (rad * 2.4f) + right * (rad * 1.1f) + Vector3.up * (rad * 0.65f);
            tempCam.transform.LookAt(bounds.center);
            RenderCameraToPng(tempCam, outPath, includeOverlayUi: false);
            Debug.Log($"[SwarmCapture] Saved {outPath}");
        }

        private static void AuditMaterialsAndLights(StringBuilder sb)
        {
            var renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            var pinkCount = 0;
            var missingMatCount = 0;
            var standardShaderCount = 0;
            var pinkSamples = new List<string>();
            foreach (var r in renderers)
            {
                if (!r.enabled) continue;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    missingMatCount++;
                    continue;
                }
                foreach (var m in mats)
                {
                    if (m == null)
                    {
                        missingMatCount++;
                        continue;
                    }
                    var sh = m.shader != null ? m.shader.name : "NULL";
                    if (sh.Contains("Error") || sh == "NULL")
                    {
                        pinkCount++;
                        if (pinkSamples.Count < 15) pinkSamples.Add($"{r.name}({sh})");
                    }
                    else if (sh == "Standard" || sh.StartsWith("Legacy Shaders"))
                    {
                        standardShaderCount++;
                        if (pinkSamples.Count < 15) pinkSamples.Add($"{r.name}({sh})");
                    }
                }
            }
            sb.AppendLine($"Renderers={renderers.Length}, Error/NullShaders={pinkCount}, NonURPStandardShaders={standardShaderCount}, MissingMats={missingMatCount}");
            if (pinkSamples.Count > 0)
            {
                sb.AppendLine("Problem shader samples: " + string.Join(", ", pinkSamples));
            }

            var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude);
            sb.AppendLine($"Active Lights={lights.Length}");
            foreach (var l in lights)
            {
                sb.AppendLine($"  Light {l.name}: type={l.type} color={l.color} intensity={l.intensity:F2} shadows={l.shadows} rot={l.transform.eulerAngles:F1}");
            }
            sb.AppendLine($"RenderSettings: ambientMode={RenderSettings.ambientMode} ambientLight={RenderSettings.ambientLight} skybox={(RenderSettings.skybox != null ? RenderSettings.skybox.name : "NULL")} fog={RenderSettings.fog}");
        }

        private static void LogSceneAudit(string label)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"=== {label} AUDIT ===");
            AuditMaterialsAndLights(sb);
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude);
            sb.AppendLine($"Active Canvases={canvases.Length}");
            foreach (var c in canvases)
            {
                sb.AppendLine($"  Canvas {c.name}: mode={c.renderMode} active={c.isActiveAndEnabled}");
            }
            Debug.Log(sb.ToString());
        }

        private static Bounds ComputeCombinedBounds(GameObject root, out string summary)
        {
            var sb = new StringBuilder();
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            var hasBounds = false;
            var combined = new Bounds(root.transform.position, Vector3.one * 0.5f);
            foreach (var r in renderers)
            {
                var matNames = new List<string>();
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) matNames.Add("NULL");
                    else matNames.Add($"{m.name}[{(m.shader != null ? m.shader.name : "NULL")}]");
                }
                var active = r.gameObject.activeInHierarchy && r.enabled;
                var triCount = 0;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null) triCount = smr.sharedMesh.triangles.Length / 3;
                else if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null) triCount = mf.sharedMesh.triangles.Length / 3;

                sb.AppendLine($"  Renderer '{GetPath(r.transform, root.transform)}' type={r.GetType().Name} active={active} tris={triCount} boundsMin={r.bounds.min:F3} boundsMax={r.bounds.max:F3} mats=[{string.Join(", ", matNames)}]");
                if (!active) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (r.name.IndexOf("Shadow", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (r.bounds.size.sqrMagnitude < 0.0001f) continue;

                if (!hasBounds)
                {
                    combined = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(r.bounds);
                }
            }
            summary = sb.ToString();
            return combined;
        }

        private static string GetPath(Transform t, Transform root)
        {
            var stack = new Stack<string>();
            var cur = t;
            while (cur != null && cur != root)
            {
                stack.Push(cur.name);
                cur = cur.parent;
            }
            return stack.Count == 0 ? root.name : string.Join("/", stack);
        }

        private static Camera FindActiveCamera()
        {
            if (Camera.main != null && Camera.main.isActiveAndEnabled) return Camera.main;
            var cams = Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude);
            foreach (var c in cams)
            {
                if (c.isActiveAndEnabled) return c;
            }
            return cams.Length > 0 ? cams[0] : null;
        }

        private static void RenderCameraToPng(Camera camera, string outputPath, bool includeOverlayUi)
        {
            if (camera == null)
            {
                Debug.LogError($"[SwarmCapture] Cannot capture {outputPath}: camera is null!");
                return;
            }

            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 4
            };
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
                        {
                            c.enabled = false;
                        }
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
                    var request = new UniversalRenderPipeline.SingleCameraRequest
                    {
                        destination = rt
                    };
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
    }
}
#endif
