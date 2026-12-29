#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpaceAndCrafts.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>
    /// Unified Unity Editor Developer Control Center for Space &amp; Crafts.
    /// Provides one-click scene navigation, Build Settings toggles, validators &amp; PlayMode
    /// smoke launchers, save slot inspection/reset, and quick Windows/WebGL builds.
    /// </summary>
    public sealed class SpaceAndCraftsControlCenterWindow : EditorWindow
    {
        private readonly struct SceneEntry
        {
            public readonly string Label;
            public readonly string Group;
            public readonly string Path;
            public readonly string Hint;

            public SceneEntry(string label, string group, string path, string hint = "")
            {
                Label = label;
                Group = group;
                Path = path;
                Hint = hint;
            }
        }

        private static readonly string[] Tabs = { "Scenes", "Validate & Smoke", "Saves", "Builds" };

        private static readonly SceneEntry[] KnownScenes =
        {
            // Menus & Hub
            new("Home Menu", "Menus & Hub", "Assets/SpaceAndCrafts/Scenes/Menus/HomeMenu.unity", "Title & slot select"),
            new("Workshop Hub", "Menus & Hub", "Assets/SpaceAndCrafts/Scenes/Menus/WorkshopHub.unity", "Trophy & world preview hub"),
            new("W01 · Rainbow Arrival", "Menus & Hub", "Assets/SpaceAndCrafts/Scenes/RainbowWorld/RainbowWorld_Arrival.unity", "Vertical slice / Hub"),

            // Main Campaign (WorldCatalog 2–10)
            new("W02 · Beeping Caves", "Campaign (W02–W10)", "Assets/SpaceAndCrafts/Scenes/Worlds/World02_CorkscrewCanopy.unity", "Pingline Spooler"),
            new("W03 · Magnet Marsh", "Campaign (W02–W10)", "Assets/SpaceAndCrafts/Scenes/Worlds/World03_MagnetMarsh.unity", "Junk Magnet Gauntlet"),
            new("W04 · Bubble Bazaar", "Campaign (W02–W10)", "Assets/SpaceAndCrafts/Scenes/Worlds/World04_BubbleBazaar.unity", "Paint Bubble Raft"),
            new("W05 · Clockwork Crater", "Campaign (W02–W10)", "Assets/SpaceAndCrafts/Scenes/Worlds/World05_ClockworkCrater.unity", "Wind-Up Bridge Bug"),
            new("W06 · Frosted Filament", "Campaign (W02–W10)", "Assets/SpaceAndCrafts/Scenes/Worlds/World06_FrostedFilament.unity", "Heat-Tape Torch"),
            new("W07 · Echo Atelier", "Campaign (W02–W10)", "Assets/SpaceAndCrafts/Scenes/Worlds/World07_EchoAtelier.unity", "Boom Dish Redirector"),
            new("W08 · Tide Tinker Yard", "Campaign (W02–W10)", "Assets/SpaceAndCrafts/Scenes/Worlds/World08_TideTinkerYard.unity", "Vacuum Skimmer"),
            new("W09 · Nebula Nursery", "Campaign (W02–W10)", "Assets/SpaceAndCrafts/Scenes/Worlds/World09_NebulaNursery.unity", "Star Seed Planter"),
            new("W10 · Scrap Cathedral", "Campaign (W02–W10)", "Assets/SpaceAndCrafts/Scenes/Worlds/World10_ScrapCathedral.unity", "Glass Sail Shield"),

            // Bonus Realms (stored outside WorldCatalog to preserve 10-world invariants)
            new("W11 · Paper-Skies Observatory", "Bonus Realms (W11–W12)", "Assets/SpaceAndCrafts/Scenes/Worlds/World11_PaperSkiesObservatory.unity", "Origami Astrolabe Owl"),
            new("W12 · Ribbon-Ridge Canyon", "Bonus Realms (W11–W12)", "Assets/SpaceAndCrafts/Scenes/Worlds/World12_RibbonRidgeCanyon.unity", "Spool-Weaver Titan"),

            // Development Playgrounds
            new("Art Playground", "Development", "Assets/SpaceAndCrafts/Scenes/Development/ArtPlayground.unity", "Asset look-dev"),
            new("Mechanics Playground", "Development", "Assets/SpaceAndCrafts/Scenes/Development/MechanicsPlayground.unity", "Craft & physics sandbox"),
            new("Player Playground", "Development", "Assets/SpaceAndCrafts/Scenes/Development/PlayerPlayground.unity", "Movement tuning"),
        };

        private static readonly string[] SliceScenePaths =
        {
            "Assets/SpaceAndCrafts/Scenes/Menus/HomeMenu.unity",
            "Assets/SpaceAndCrafts/Scenes/RainbowWorld/RainbowWorld_Arrival.unity",
            "Assets/SpaceAndCrafts/Scenes/Menus/WorkshopHub.unity",
        };

        private const string PendingPlaySceneKey = "SpaceAndCrafts.ControlCenter.PendingPlayScene";
        private const string BonusRealmsFolder = "Assets/SpaceAndCrafts/ScriptableObjects/Worlds/BonusRealms";

        private int _selectedTab;
        private Vector2 _scroll;
        private string _sceneFilter = string.Empty;
        private string _lastStatus = string.Empty;
        private readonly string[] _slotDetails = new string[GameSlotStore.SlotCount];
        private bool _slotDetailsDirty = true;

        [MenuItem("Space & Crafts/Dev Control Center", priority = 10)]
        public static void OpenWindow()
        {
            var window = GetWindow<SpaceAndCraftsControlCenterWindow>("S&C Dev Center");
            window.minSize = new Vector2(540f, 460f);
            window.Show();
        }

        private void OnEnable()
        {
            _slotDetailsDirty = true;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseString(PendingPlaySceneKey);
            }
        }

        private void OnGUI()
        {
            DrawHeader();
            _selectedTab = GUILayout.Toolbar(_selectedTab, Tabs, GUILayout.Height(26f));
            EditorGUILayout.Space(6f);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            switch (_selectedTab)
            {
                case 0:
                    DrawScenesTab();
                    break;
                case 1:
                    DrawValidateAndSmokeTab();
                    break;
                case 2:
                    DrawSavesTab();
                    break;
                case 3:
                    DrawBuildsTab();
                    break;
            }
            EditorGUILayout.EndScrollView();

            if (!string.IsNullOrEmpty(_lastStatus))
            {
                EditorGUILayout.HelpBox(_lastStatus, MessageType.None);
            }
        }

        private void DrawHeader()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Space & Crafts · Dev Control Center", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                var activeScene = EditorSceneManager.GetActiveScene();
                var sceneName = activeScene.IsValid() && !string.IsNullOrEmpty(activeScene.name)
                    ? activeScene.name
                    : "(unsaved)";
                GUILayout.Label($"Active: {sceneName}", EditorStyles.miniLabel);
                if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(58f)))
                {
                    _slotDetailsDirty = true;
                    Repaint();
                }
            }
        }

        private void DrawScenesTab()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Filter", GUILayout.Width(42f));
                _sceneFilter = EditorGUILayout.TextField(_sceneFilter);
                if (GUILayout.Button("Clear", GUILayout.Width(48f)))
                {
                    _sceneFilter = string.Empty;
                    GUI.FocusControl(null);
                }
            }

            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Sync Build Settings: Slice Only (3)"))
                {
                    SetBuildSettingsScenes(SliceScenePaths);
                    _lastStatus = "Synced EditorBuildSettings to Slice scenes (HomeMenu, Arrival, WorkshopHub).";
                }

                if (GUILayout.Button("Enable All Existing Worlds (1–12)"))
                {
                    var paths = KnownScenes
                        .Where(s => s.Group != "Development" && File.Exists(s.Path))
                        .Select(s => s.Path)
                        .ToArray();
                    SetBuildSettingsScenes(paths);
                    _lastStatus = $"Enabled {paths.Length} existing menu/campaign/bonus scenes in EditorBuildSettings.";
                }
            }

            EditorGUILayout.Space(6f);
            var buildMap = EditorBuildSettings.scenes
                .Where(s => !string.IsNullOrEmpty(s.path))
                .GroupBy(s => s.path, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().enabled, StringComparer.OrdinalIgnoreCase);

            var activePath = EditorSceneManager.GetActiveScene().path;
            string currentGroup = null;
            var filter = _sceneFilter.Trim();

            for (var i = 0; i < KnownScenes.Length; i++)
            {
                var entry = KnownScenes[i];
                if (!string.IsNullOrEmpty(filter)
                    && entry.Label.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0
                    && entry.Path.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0
                    && entry.Hint.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                if (!string.Equals(currentGroup, entry.Group, StringComparison.Ordinal))
                {
                    currentGroup = entry.Group;
                    EditorGUILayout.Space(4f);
                    EditorGUILayout.LabelField(currentGroup, EditorStyles.boldLabel);
                }

                var exists = File.Exists(entry.Path);
                var isActive = string.Equals(activePath, entry.Path, StringComparison.OrdinalIgnoreCase);
                var inBuild = buildMap.TryGetValue(entry.Path, out var buildEnabled) && buildEnabled;

                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    var newEnabled = GUILayout.Toggle(inBuild, GUIContent.none, GUILayout.Width(18f));
                    if (newEnabled != inBuild)
                    {
                        ToggleBuildSetting(entry.Path, newEnabled);
                    }

                    var badge = !exists ? "[MISSING] " : isActive ? "● " : "";
                    GUILayout.Label($"{badge}{entry.Label}", isActive ? EditorStyles.boldLabel : EditorStyles.label, GUILayout.Width(215f));
                    GUILayout.Label(entry.Hint, EditorStyles.miniLabel);
                    GUILayout.FlexibleSpace();

                    using (new EditorGUI.DisabledScope(!exists || EditorApplication.isPlayingOrWillChangePlaymode))
                    {
                        if (GUILayout.Button("Open", GUILayout.Width(50f)))
                        {
                            OpenSceneSafe(entry.Path, playAfterOpen: false);
                        }

                        if (GUILayout.Button("Play", GUILayout.Width(46f)))
                        {
                            OpenSceneSafe(entry.Path, playAfterOpen: true);
                        }
                    }
                }
            }

            EditorGUILayout.Space(6f);
            DrawBonusRealmAssetsNote();
        }

        private void DrawBonusRealmAssetsNote()
        {
            var bonusCount = AssetDatabase.IsValidFolder(BonusRealmsFolder)
                ? AssetDatabase.FindAssets("t:WorldDefinition", new[] { BonusRealmsFolder }).Length
                : 0;
            EditorGUILayout.HelpBox(
                $"WorldCatalog.asset remains locked at 10 entries (W01–W10) to preserve WorldCatalogCampaignValidator and RainbowHubRouteBoard 9-road invariants. Bonus realm WorldDefinitions found in {BonusRealmsFolder}: {bonusCount}.",
                MessageType.Info);
        }

        private void DrawValidateAndSmokeTab()
        {
            EditorGUILayout.LabelField("Edit-Mode Validators", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Validate Arrival Scene"))
                    {
                        RunSafe("ArrivalSceneValidator.ValidateOrThrow", ArrivalSceneValidator.ValidateOrThrow);
                    }

                    if (GUILayout.Button("Validate Ten Worlds Readiness"))
                    {
                        RunSafe("TenWorldsReadinessValidator.ValidateMenu", TenWorldsReadinessValidator.ValidateMenu);
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Validate 10-World Catalog"))
                    {
                        RunSafe("WorldCatalogCampaignValidator.ValidateMenu", WorldCatalogCampaignValidator.ValidateMenu);
                    }

                    if (GUILayout.Button("Validate Gamepad Bindings"))
                    {
                        RunSafe("GamepadBindingsValidator.ValidateOrThrow", GamepadBindingsValidator.ValidateOrThrow);
                    }
                }
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("PlayMode Smoke Suites", EditorStyles.boldLabel);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("Exit Play Mode before launching a PlayMode smoke suite.", MessageType.Warning);
            }

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (GUILayout.Button("Run W01 Arrival PlayMode Smoke (Isolated Save)", GUILayout.Height(26f)))
                {
                    RunSafe("ArrivalPlayModeSmokeMenu.Run", ArrivalPlayModeSmokeMenu.Run);
                }

                EditorGUILayout.Space(4f);
                var smokes = new (string label, Action action)[]
                {
                    ("W02 Smoke", World02PlayModeSmokeMenu.Run),
                    ("W03 Smoke", World03PlayModeSmokeMenu.Run),
                    ("W04 Smoke", World04PlayModeSmokeMenu.Run),
                    ("W05 Smoke", World05PlayModeSmokeMenu.Run),
                    ("W06 Smoke", World06PlayModeSmokeMenu.Run),
                    ("W07 Smoke", World07PlayModeSmokeMenu.Run),
                    ("W08 Smoke", World08PlayModeSmokeMenu.Run),
                    ("W09 Smoke", World09PlayModeSmokeMenu.Run),
                    ("W10 Smoke", World10PlayModeSmokeMenu.Run),
                };

                for (var i = 0; i < smokes.Length; i += 3)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        for (var j = i; j < i + 3 && j < smokes.Length; j++)
                        {
                            var smoke = smokes[j];
                            if (GUILayout.Button(smoke.label))
                            {
                                RunSafe(smoke.label, smoke.action);
                            }
                        }
                    }
                }

                EditorGUILayout.Space(4f);
                if (GUILayout.Button("Run Worlds 02–10 Combined Smoke"))
                {
                    RunSafe("WorldsPlayModeSmokeMenu.Run", WorldsPlayModeSmokeMenu.Run);
                }
            }
        }

        private void DrawSavesTab()
        {
            if (_slotDetailsDirty)
            {
                RefreshSlotDetails();
            }

            EditorGUILayout.LabelField("Persistent Save Storage", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Root Path", PersistentStoragePaths.RootPath, EditorStyles.miniLabel);
                EditorGUILayout.LabelField("Index File", GameSlotStore.IndexPath, EditorStyles.miniLabel);
                EditorGUILayout.LabelField("Active Slot", GameSlotStore.ActiveSlot >= 0 ? $"Slot {GameSlotStore.ActiveSlot + 1}" : "None / Legacy");
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Reveal Save Folder"))
                    {
                        RevealOrCreateFolder(PersistentStoragePaths.RootPath);
                    }

                    if (GUILayout.Button("Refresh Slots"))
                    {
                        _slotDetailsDirty = true;
                        RefreshSlotDetails();
                    }
                }
            }

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Save Slots (0–2)", EditorStyles.boldLabel);
            for (var slot = 0; slot < GameSlotStore.SlotCount; slot++)
            {
                var path = GameSlotStore.SlotProgressPath(slot);
                var exists = File.Exists(path);
                var sizeText = exists ? $"{new FileInfo(path).Length:N0} bytes" : "no file";

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(GameSlotStore.DescribeSlot(slot), EditorStyles.boldLabel);
                        GUILayout.FlexibleSpace();
                        GUILayout.Label(sizeText, EditorStyles.miniLabel);
                    }

                    if (!string.IsNullOrEmpty(_slotDetails[slot]))
                    {
                        EditorGUILayout.LabelField(_slotDetails[slot], EditorStyles.wordWrappedMiniLabel);
                    }

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Bind Active", GUILayout.Width(92f)))
                        {
                            GameSlotStore.SelectSlot(slot);
                            _slotDetailsDirty = true;
                            _lastStatus = $"Bound active save slot to Slot {slot + 1}.";
                        }

                        using (new EditorGUI.DisabledScope(!exists))
                        {
                            if (GUILayout.Button("Reveal JSON", GUILayout.Width(92f)))
                            {
                                EditorUtility.RevealInFinder(path);
                            }
                        }

                        GUILayout.FlexibleSpace();
                        var prevBg = GUI.backgroundColor;
                        GUI.backgroundColor = new Color(1f, 0.58f, 0.56f);
                        if (GUILayout.Button("Reset Slot", GUILayout.Width(90f)))
                        {
                            ResetSlotWithConfirm(slot);
                        }
                        GUI.backgroundColor = prevBg;
                    }
                }
            }
        }

        private void DrawBuildsTab()
        {
            EditorGUILayout.LabelField("Quick Builds", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Active Build Target", EditorUserBuildSettings.activeBuildTarget.ToString());
                var enabledScenes = EditorBuildSettings.scenes.Where(s => s.enabled).ToArray();
                EditorGUILayout.LabelField($"Enabled Scenes ({enabledScenes.Length}):", EditorStyles.miniBoldLabel);
                for (var i = 0; i < enabledScenes.Length; i++)
                {
                    EditorGUILayout.LabelField($"  {i}. {enabledScenes[i].path}", EditorStyles.miniLabel);
                }

                EditorGUILayout.Space(6f);
                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (GUILayout.Button("Build Windows x64 (Windowed Review)", GUILayout.Height(28f)))
                    {
                        RunSafe("BuildWindowsReviewPlayer.Build", BuildWindowsReviewPlayer.Build);
                    }

                    if (GUILayout.Button("Build WebGL Player (Builds/WebGL)", GUILayout.Height(28f)))
                    {
                        RunSafe("SwarmCaptureAndBenchmarkCli.BuildWebGLPlayer", () =>
                        {
                            var result = SwarmCaptureAndBenchmarkCli.BuildWebGLPlayer();
                            _lastStatus = result;
                        });
                    }
                }

                EditorGUILayout.Space(4f);
                if (GUILayout.Button("Reveal Builds/ Folder"))
                {
                    RevealOrCreateFolder("Builds");
                }
            }
        }

        private void RefreshSlotDetails()
        {
            _slotDetailsDirty = false;
            GameSlotStore.LoadIndex();
            for (var slot = 0; slot < GameSlotStore.SlotCount; slot++)
            {
                if (PlayerProgressSave.TryLoadSlot(slot, out var data) && data != null)
                {
                    _slotDetails[slot] =
                        $"v{data.version} · Worlds done: {data.completedWorldIds?.Count ?? 0} · " +
                        $"Inventions: {data.unlockedInventionIds?.Count ?? 0} · " +
                        $"Components: {data.acquiredComponentIds?.Count ?? 0} · " +
                        $"Wonders: {data.claimedWonderIds?.Count ?? 0} · " +
                        $"Ships: {data.unlockedSpaceshipIds?.Count ?? 0}";
                }
                else
                {
                    _slotDetails[slot] = "No valid progress JSON loaded.";
                }
            }
        }

        private void ResetSlotWithConfirm(int slot)
        {
            var confirm = EditorUtility.DisplayDialog(
                $"Reset Save Slot {slot + 1}?",
                $"This will delete the progress files for Slot {slot + 1} and mark it Empty. Continue?",
                "Reset Slot",
                "Cancel");
            if (!confirm)
            {
                return;
            }

            try
            {
                var basePath = GameSlotStore.SlotProgressPath(slot);
                foreach (var suffix in new[] { "", ".tmp", ".bak" })
                {
                    var candidate = basePath + suffix;
                    if (File.Exists(candidate))
                    {
                        File.Delete(candidate);
                    }
                }

                var index = GameSlotStore.Index;
                index.slots[slot] = new GameSlotMeta();
                if (index.activeSlot == slot)
                {
                    index.activeSlot = -1;
                }

                GameSlotStore.SaveIndex();
                _slotDetailsDirty = true;
                RefreshSlotDetails();
                _lastStatus = $"Reset Slot {slot + 1} to Empty.";
            }
            catch (Exception ex)
            {
                _lastStatus = $"Reset failed for Slot {slot + 1}: {ex.Message}";
                Debug.LogError($"[DevControlCenter] {_lastStatus}");
            }
        }

        private void OpenSceneSafe(string path, bool playAfterOpen)
        {
            if (!File.Exists(path))
            {
                _lastStatus = $"Missing scene: {path}";
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            _lastStatus = $"Opened {Path.GetFileNameWithoutExtension(path)}.";
            if (playAfterOpen)
            {
                SessionState.SetString(PendingPlaySceneKey, path);
                EditorApplication.isPlaying = true;
            }
        }

        private static void ToggleBuildSetting(string path, bool enabled)
        {
            var list = EditorBuildSettings.scenes.ToList();
            var idx = list.FindIndex(s => string.Equals(s.path, path, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
            {
                list[idx] = new EditorBuildSettingsScene(path, enabled);
            }
            else if (enabled && File.Exists(path))
            {
                list.Add(new EditorBuildSettingsScene(path, true));
            }

            EditorBuildSettings.scenes = list.ToArray();
        }

        private static void SetBuildSettingsScenes(string[] scenePaths)
        {
            EditorBuildSettings.scenes = scenePaths
                .Where(File.Exists)
                .Select(p => new EditorBuildSettingsScene(p, true))
                .ToArray();
        }

        private static void RevealOrCreateFolder(string path)
        {
            var full = Path.GetFullPath(path);
            if (!Directory.Exists(full))
            {
                Directory.CreateDirectory(full);
            }

            EditorUtility.RevealInFinder(full);
        }

        private void RunSafe(string label, Action action)
        {
            try
            {
                action?.Invoke();
                _lastStatus = $"Ran: {label}";
            }
            catch (Exception ex)
            {
                _lastStatus = $"FAILED {label}: {ex.Message}";
                Debug.LogException(ex);
            }
        }
    }
}
#endif
