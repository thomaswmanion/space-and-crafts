#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>
    /// Auto-bootstrapped in-game Developer Console (Editor / Development builds only).
    /// Hidden by default so gameplay UI stays spotless; toggle with F1 or Backtick (`).
    /// </summary>
    public sealed class SpaceAndCraftsDevConsole : MonoBehaviour
    {
        private static readonly string[] KnownScenes =
        {
            "HomeMenu",
            "WorkshopHub",
            "RainbowWorld_Arrival",
            "World02_CorkscrewCanopy",
            "World03_MagnetMarsh",
            "World04_BubbleBazaar",
            "World05_ClockworkCrater",
            "World06_FrostedFilament",
            "World07_EchoAtelier",
            "World08_TideTinkerYard",
            "World09_NebulaNursery",
            "World10_ScrapCathedral",
            "World11_PaperSkiesObservatory",
            "World12_RibbonRidgeCanyon",
            "ArtPlayground",
            "MechanicsPlayground",
            "PlayerPlayground",
        };

        private static readonly string[] KnownInventionIds =
        {
            "boing_o_matic",
            "ribbon_bridge",
            "vine_spooler",
            "junk_magnet_gauntlet",
            "paint_bubble_raft",
            "windup_bridge_bug",
            "heat_tape_torch",
            "boom_dish_redirector",
            "vacuum_skimmer",
            "star_seed_planter",
            "glass_sail_shield",
        };

        private static SpaceAndCraftsDevConsole _instance;

        private bool _isOpen;
        private Vector2 _scroll;
        private float _smoothedFps = 60f;
        private float _smoothedFrameMs = 16.6f;
        private bool _lowGravity;
        private bool _speedBoost;
        private bool _hudHidden;
        private readonly List<Canvas> _hiddenCanvases = new();
        private Vector3 _spawnPosition;
        private bool _hasSpawnPosition;
        private string _lastSceneName;
        private string _statusMessage = "Ready. Press F1 or ` to toggle.";

        private GUIStyle _windowStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _activeButtonStyle;
        private Texture2D _bgTex;
        private Texture2D _btnTex;
        private Texture2D _btnActiveTex;

        public bool IsOpen => _isOpen;

        public void SetOpen(bool open)
        {
            _isOpen = open;
            if (_isOpen)
            {
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            Ensure();
        }

        public static SpaceAndCraftsDevConsole Ensure()
        {
            if (_instance != null)
            {
                return _instance;
            }

            var existing = FindAnyObjectByType<SpaceAndCraftsDevConsole>();
            if (existing != null)
            {
                _instance = existing;
                DontDestroyOnLoad(existing.gameObject);
                return existing;
            }

            var go = new GameObject("SYS_SpaceAndCraftsDevConsole");
            var console = go.AddComponent<SpaceAndCraftsDevConsole>();
            _instance = console;
            DontDestroyOnLoad(go);
            return console;
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            CaptureSpawnIfNeeded();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            RestoreHiddenHud();
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }

            DestroyTex(ref _bgTex);
            DestroyTex(ref _btnTex);
            DestroyTex(ref _btnActiveTex);
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _hasSpawnPosition = false;
            _lastSceneName = scene.name;
            _hudHidden = false;
            _hiddenCanvases.Clear();
            CaptureSpawnIfNeeded();
        }

        private void CaptureSpawnIfNeeded()
        {
            var sceneName = SceneManager.GetActiveScene().name;
            if (_hasSpawnPosition && _lastSceneName == sceneName)
            {
                return;
            }

            var motor = FindAnyObjectByType<SplatMotor>();
            if (motor != null)
            {
                _spawnPosition = motor.transform.position;
                _hasSpawnPosition = true;
                _lastSceneName = sceneName;
            }
        }

        private void Update()
        {
            var dt = Mathf.Max(0.0001f, Time.unscaledDeltaTime);
            var fps = 1f / dt;
            var ms = dt * 1000f;
            _smoothedFps = Mathf.Lerp(_smoothedFps, fps, 0.1f);
            _smoothedFrameMs = Mathf.Lerp(_smoothedFrameMs, ms, 0.1f);

            CaptureSpawnIfNeeded();

            if (WasTogglePressed())
            {
                SetOpen(!_isOpen);
            }

            if (_lowGravity || _speedBoost)
            {
                var motor = FindAnyObjectByType<SplatMotor>();
                if (motor != null)
                {
                    if (_speedBoost)
                    {
                        motor.ApplyTemporaryMoveBoost(1.65f, 0.35f);
                    }

                    if (_lowGravity && !motor.IsGrounded)
                    {
                        motor.ApplyBriefFloat(0.18f, 1.8f);
                    }
                }
            }
        }

        private static bool WasTogglePressed()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.f1Key.wasPressedThisFrame || kb.backquoteKey.wasPressedThisFrame)
                {
                    return true;
                }
            }

            return Input.GetKeyDown(KeyCode.F1) || Input.GetKeyDown(KeyCode.BackQuote);
        }

        private void OnGUI()
        {
            if (!_isOpen)
            {
                return;
            }

            EnsureStyles();

            var width = Mathf.Min(560f, Screen.width - 24f);
            var height = Mathf.Min(680f, Screen.height - 24f);
            var rect = new Rect(12f, 12f, width, height);
            var isNarrow = width < 460f;
            var contentWidth = Mathf.Max(180f, width - 44f);

            GUI.Box(rect, GUIContent.none, _windowStyle);
            GUILayout.BeginArea(new Rect(rect.x + 12f, rect.y + 10f, rect.width - 24f, rect.height - 20f));

            GUILayout.BeginHorizontal();
            GUILayout.Label("SPACE & CRAFTS · DEV CONSOLE (F1 / `)", _headerStyle);
            if (GUILayout.Button("X", _buttonStyle, GUILayout.Width(30f)))
            {
                SetOpen(false);
            }
            GUILayout.EndHorizontal();

            DrawTelemetry();
            GUILayout.Space(6f);

            _scroll = GUILayout.BeginScrollView(_scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);

            DrawQuickActions(isNarrow, contentWidth);
            GUILayout.Space(8f);
            DrawTimeScaleRow(isNarrow, contentWidth);
            GUILayout.Space(8f);
            DrawCheckpoints(isNarrow, contentWidth);
            GUILayout.Space(8f);
            DrawWorldSwitcher(isNarrow, contentWidth);

            GUILayout.EndScrollView();

            GUILayout.Space(4f);
            GUILayout.Label(_statusMessage, _labelStyle);
            GUILayout.EndArea();
        }

        private void DrawTelemetry()
        {
            var scene = SceneManager.GetActiveScene().name;
            var motor = FindAnyObjectByType<SplatMotor>();
            var inventory = motor != null ? motor.GetComponent<InventoryComponent>() : FindAnyObjectByType<InventoryComponent>();
            var session = FindAnyObjectByType<LevelSession>();
            var animator = motor != null ? motor.GetComponentInChildren<Animator>() : null;

            var posText = motor != null
                ? $"({motor.transform.position.x:F1}, {motor.transform.position.y:F1}, {motor.transform.position.z:F1})"
                : "n/a";
            var groundedText = motor != null ? (motor.IsGrounded ? "YES" : "NO") : "n/a";
            var animText = ResolveAnimatorState(animator);
            var partsCount = inventory != null ? inventory.OwnedIds.Count : 0;
            var invCount = session != null ? session.CompletedInventionIds.Count : 0;

            GUILayout.Label(
                $"FPS: {_smoothedFps:F0} ({_smoothedFrameMs:F1} ms)  |  Scene: {scene}  |  Time: {Time.timeScale:F2}x",
                _labelStyle);
            GUILayout.Label(
                $"Pos: {posText}  |  Grounded: {groundedText}  |  Anim: {animText}",
                _labelStyle);
            GUILayout.Label(
                $"Parts: {partsCount}  |  Inventions: {invCount}  |  Complete: {(session != null && session.LevelCompleted ? "YES" : "NO")}",
                _labelStyle);
        }

        private static string ResolveAnimatorState(Animator animator)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
            {
                return "none";
            }

            var clips = animator.GetCurrentAnimatorClipInfo(0);
            if (clips != null && clips.Length > 0 && clips[0].clip != null)
            {
                return clips[0].clip.name;
            }

            var info = animator.GetCurrentAnimatorStateInfo(0);
            return $"hash:{info.shortNameHash}";
        }

        private void DrawQuickActions(bool isNarrow, float contentWidth)
        {
            GUILayout.Label("ACTIONS", _headerStyle);

            var tpCols = isNarrow ? 2 : 4;
            var tpW = (contentWidth - (tpCols - 1) * 4f) / tpCols;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("TP Spawn", _buttonStyle, GUILayout.Width(tpW))) TeleportToSpawn();
            if (GUILayout.Button("TP BuildSite", _buttonStyle, GUILayout.Width(tpW))) TeleportToTarget<BuildSite>(Vector3.up * 1.2f, "BuildSite");
            if (isNarrow)
            {
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
            }
            if (GUILayout.Button("TP Boss", _buttonStyle, GUILayout.Width(tpW))) TeleportToBoss();
            if (GUILayout.Button("Restart", _buttonStyle, GUILayout.Width(tpW))) RestartLevel();
            GUILayout.EndHorizontal();

            var halfW = (contentWidth - 4f) * 0.5f;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Grant All Parts", _buttonStyle, GUILayout.Width(halfW))) GrantAllCraftParts();
            if (GUILayout.Button("Unlock Inventions", _buttonStyle, GUILayout.Width(halfW))) UnlockAllInventions();
            GUILayout.EndHorizontal();

            if (isNarrow)
            {
                if (GUILayout.Button(_lowGravity ? "Low-Gravity: ON" : "Low-Gravity: OFF", _lowGravity ? _activeButtonStyle : _buttonStyle, GUILayout.Width(contentWidth)))
                {
                    _lowGravity = !_lowGravity;
                    _statusMessage = $"Low-Gravity {(_lowGravity ? "enabled" : "disabled")}.";
                }
                if (GUILayout.Button(_speedBoost ? "Speed Boost: ON" : "Speed Boost: OFF", _speedBoost ? _activeButtonStyle : _buttonStyle, GUILayout.Width(contentWidth)))
                {
                    _speedBoost = !_speedBoost;
                    _statusMessage = $"Speed Boost {(_speedBoost ? "enabled" : "disabled")}.";
                }
                if (GUILayout.Button(_hudHidden ? "HUD: HIDDEN" : "HUD: VISIBLE", _hudHidden ? _activeButtonStyle : _buttonStyle, GUILayout.Width(contentWidth)))
                {
                    ToggleHudVisibility();
                }
            }
            else
            {
                var thirdW = (contentWidth - 8f) / 3f;
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(_lowGravity ? "Low-Gravity: ON" : "Low-Gravity: OFF", _lowGravity ? _activeButtonStyle : _buttonStyle, GUILayout.Width(thirdW)))
                {
                    _lowGravity = !_lowGravity;
                    _statusMessage = $"Low-Gravity {(_lowGravity ? "enabled" : "disabled")}.";
                }
                if (GUILayout.Button(_speedBoost ? "Speed Boost: ON" : "Speed Boost: OFF", _speedBoost ? _activeButtonStyle : _buttonStyle, GUILayout.Width(thirdW)))
                {
                    _speedBoost = !_speedBoost;
                    _statusMessage = $"Speed Boost {(_speedBoost ? "enabled" : "disabled")}.";
                }
                if (GUILayout.Button(_hudHidden ? "HUD: HIDDEN" : "HUD: VISIBLE", _hudHidden ? _activeButtonStyle : _buttonStyle, GUILayout.Width(thirdW)))
                {
                    ToggleHudVisibility();
                }
                GUILayout.EndHorizontal();
            }
        }

        private void DrawTimeScaleRow(bool isNarrow, float contentWidth)
        {
            GUILayout.Label("TIME SCALE", _headerStyle);
            var cols = isNarrow ? 2 : 4;
            var btnW = (contentWidth - (cols - 1) * 4f) / cols;
            GUILayout.BeginHorizontal();
            DrawTimeScaleButton(0.25f, btnW);
            DrawTimeScaleButton(0.5f, btnW);
            if (isNarrow)
            {
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
            }
            DrawTimeScaleButton(1f, btnW);
            DrawTimeScaleButton(2f, btnW);
            GUILayout.EndHorizontal();
        }

        private void DrawTimeScaleButton(float scale, float width)
        {
            var isCurrent = Mathf.Approximately(Time.timeScale, scale);
            if (GUILayout.Button($"{scale:0.##}x", isCurrent ? _activeButtonStyle : _buttonStyle, GUILayout.Width(width)))
            {
                Time.timeScale = scale;
                _statusMessage = $"Time scale set to {scale:0.##}x.";
            }
        }

        private void DrawCheckpoints(bool isNarrow, float contentWidth)
        {
            var checkpoints = FindObjectsByType<CheckpointVolume>();
            if (checkpoints == null || checkpoints.Length == 0)
            {
                return;
            }

            GUILayout.Label($"CHECKPOINTS ({checkpoints.Length})", _headerStyle);
            var cols = isNarrow ? 1 : 2;
            var btnW = (contentWidth - (cols - 1) * 4f) / cols;
            for (var i = 0; i < checkpoints.Length; i += cols)
            {
                GUILayout.BeginHorizontal();
                for (var j = 0; j < cols && i + j < checkpoints.Length; j++)
                {
                    var cp = checkpoints[i + j];
                    if (cp == null) continue;
                    var cpName = string.IsNullOrWhiteSpace(cp.StableId) ? cp.name : cp.name;
                    if (GUILayout.Button(cpName, _buttonStyle, GUILayout.Width(btnW)))
                    {
                        var pose = cp.Pose != null ? cp.Pose.position : cp.transform.position;
                        TeleportMotor(pose + Vector3.up * 0.6f, $"Checkpoint {cp.name}");
                    }
                }
                GUILayout.EndHorizontal();
            }
        }

        private void DrawWorldSwitcher(bool isNarrow, float contentWidth)
        {
            GUILayout.Label("WORLD SWITCHER", _headerStyle);
            var active = SceneManager.GetActiveScene().name;
            var cols = isNarrow ? 1 : 2;
            var btnW = (contentWidth - (cols - 1) * 4f) / cols;
            for (var i = 0; i < KnownScenes.Length; i += cols)
            {
                GUILayout.BeginHorizontal();
                for (var j = 0; j < cols && i + j < KnownScenes.Length; j++)
                {
                    var sceneName = KnownScenes[i + j];
                    var isCurrent = sceneName == active;
                    var inBuild = Application.CanStreamedLevelBeLoaded(sceneName);
                    var label = inBuild ? sceneName : $"{sceneName} (unregistered)";
                    if (GUILayout.Button(label, isCurrent ? _activeButtonStyle : _buttonStyle, GUILayout.Width(btnW)))
                    {
                        LoadSceneSafe(sceneName);
                    }
                }
                GUILayout.EndHorizontal();
            }
        }

        private void TeleportToSpawn()
        {
            if (_hasSpawnPosition)
            {
                TeleportMotor(_spawnPosition + Vector3.up * 0.4f, "Spawn");
            }
            else
            {
                _statusMessage = "No spawn position captured yet.";
            }
        }

        private void TeleportToTarget<T>(Vector3 offset, string label) where T : Component
        {
            var target = FindAnyObjectByType<T>();
            if (target == null)
            {
                _statusMessage = $"No {label} found in active scene.";
                return;
            }

            TeleportMotor(target.transform.position + offset, label);
        }

        private void TeleportToBoss()
        {
            var bossExam = FindAnyObjectByType<WorldBossExam>();
            if (bossExam != null)
            {
                TeleportMotor(bossExam.transform.position + new Vector3(0f, 1.2f, -5.5f), "WorldBossExam");
                return;
            }

            var sentinel = FindAnyObjectByType<ScrapStormSentinel>();
            if (sentinel != null)
            {
                TeleportMotor(sentinel.transform.position + new Vector3(0f, 1.2f, -6.5f), "ScrapStormSentinel");
                return;
            }

            _statusMessage = "No boss found in active scene.";
        }

        private void TeleportMotor(Vector3 position, string label)
        {
            var motor = FindAnyObjectByType<SplatMotor>();
            if (motor == null)
            {
                _statusMessage = "No SplatMotor found in active scene.";
                return;
            }

            var cc = motor.GetComponent<CharacterController>();
            var wasEnabled = cc != null && cc.enabled;
            if (cc != null) cc.enabled = false;
            motor.transform.position = position;
            motor.HardResetState();
            if (cc != null) cc.enabled = wasEnabled;
            _statusMessage = $"Teleported Splat to {label}.";
        }

        private void GrantAllCraftParts()
        {
            var pickups = FindObjectsByType<CollectiblePickup>(FindObjectsInactive.Include);
            var granted = 0;
            for (var i = 0; i < pickups.Length; i++)
            {
                var def = pickups[i] != null ? pickups[i].Definition : null;
                if (def == null || string.IsNullOrWhiteSpace(def.Id))
                {
                    continue;
                }

                GameEvents.RaiseCollectibleAcquired(def);
                granted++;
            }

            _statusMessage = $"Granted {granted} craft pickups in active scene.";
        }

        private void UnlockAllInventions()
        {
            for (var i = 0; i < KnownInventionIds.Length; i++)
            {
                GameEvents.RaiseBuildCompleted(KnownInventionIds[i]);
            }

            _statusMessage = $"Unlocked {KnownInventionIds.Length} campaign inventions.";
        }

        private void RestartLevel()
        {
            Time.timeScale = 1f;
            var active = SceneManager.GetActiveScene().name;
            SceneManager.LoadScene(active);
            _statusMessage = $"Reloading {active}...";
        }

        private void LoadSceneSafe(string sceneName)
        {
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                _statusMessage = $"Scene '{sceneName}' is not in Build Settings yet.";
                return;
            }

            Time.timeScale = 1f;
            SceneManager.LoadScene(sceneName);
            _statusMessage = $"Loading {sceneName}...";
        }

        private void ToggleHudVisibility()
        {
            if (!_hudHidden)
            {
                _hiddenCanvases.Clear();
                var canvases = FindObjectsByType<Canvas>();
                for (var i = 0; i < canvases.Length; i++)
                {
                    if (canvases[i] != null && canvases[i].enabled)
                    {
                        canvases[i].enabled = false;
                        _hiddenCanvases.Add(canvases[i]);
                    }
                }

                _hudHidden = true;
                _statusMessage = $"Hidden {_hiddenCanvases.Count} HUD canvas(es).";
            }
            else
            {
                RestoreHiddenHud();
                _statusMessage = "HUD visibility restored.";
            }
        }

        private void RestoreHiddenHud()
        {
            for (var i = 0; i < _hiddenCanvases.Count; i++)
            {
                if (_hiddenCanvases[i] != null)
                {
                    _hiddenCanvases[i].enabled = true;
                }
            }

            _hiddenCanvases.Clear();
            _hudHidden = false;
        }

        private void EnsureStyles()
        {
            if (_windowStyle != null)
            {
                return;
            }

            _bgTex = MakeSolidTex(new Color(0.08f, 0.10f, 0.18f, 0.92f));
            _btnTex = MakeSolidTex(new Color(0.18f, 0.22f, 0.36f, 0.95f));
            _btnActiveTex = MakeSolidTex(new Color(0.95f, 0.64f, 0.20f, 0.98f));

            _windowStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = _bgTex }
            };

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, 0.86f, 0.36f) }
            };

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = new Color(0.92f, 0.95f, 1f) }
            };

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                normal = { background = _btnTex, textColor = Color.white },
                hover = { background = _btnActiveTex, textColor = new Color(0.10f, 0.08f, 0.04f) },
                padding = new RectOffset(6, 6, 4, 4)
            };

            _activeButtonStyle = new GUIStyle(_buttonStyle)
            {
                fontStyle = FontStyle.Bold,
                normal = { background = _btnActiveTex, textColor = new Color(0.10f, 0.08f, 0.04f) }
            };
        }

        private static Texture2D MakeSolidTex(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private static void DestroyTex(ref Texture2D tex)
        {
            if (tex != null)
            {
                Destroy(tex);
                tex = null;
            }
        }
    }
}
#endif
