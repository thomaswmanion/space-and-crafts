#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Art;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>
    /// Builds vibrant URP Lit craft materials + reusable prefabs from the Blender-sculpted
    /// handmade craft enemy & boss FBXs, then installs them cleanly into RainbowWorld_Arrival.unity.
    /// Guarantees upright +Y / forward +Z orientation via landmark axis-alignment search,
    /// enforces exact Nintendo heights via Renderer.bounds, purges legacy 402k-tri spider &
    /// 297k-tri boss visuals recursively, moves Tape Roller clear of props, and ensures the
    /// grounded optional Craft Doom Orb passes ArrivalSceneValidator.
    /// </summary>
    public static class CraftEnemiesSceneInstaller
    {
        private const int CameraOccluderLayer = 31;
        private const string ScenePath = "Assets/SpaceAndCrafts/Scenes/RainbowWorld/RainbowWorld_Arrival.unity";
        private const string CraftArtFolder = "Assets/SpaceAndCrafts/Art/Enemies/CraftPack";
        private const string CraftTexFolder = CraftArtFolder + "/Textures";
        private const string CraftMatFolder = CraftArtFolder + "/Materials";
        private const string CraftPrefabFolder = "Assets/SpaceAndCrafts/Prefabs/Enemies/Craft";
        private const string DoomOrbPrefabPath = CraftPrefabFolder + "/CraftDoomOrb_Visual.prefab";
        private const string ButtonBoltVisualPrefabPath = CraftPrefabFolder + "/CraftButtonBoltGuard_Visual.prefab";
        private const string ButtonBoltActorPrefabPath = CraftPrefabFolder + "/CraftButtonBoltGuard.prefab";

        private struct MatSpec
        {
            public Color Color;
            public float Metallic;
            public float Smoothness;
            public string TextureFile;
            public Color Emission;

            public MatSpec(Color c, float met, float smooth, string tex = null, Color? emit = null)
            {
                Color = c;
                Metallic = met;
                Smoothness = smooth;
                TextureFile = tex;
                Emission = emit ?? Color.black;
            }
        }

        [MenuItem("Space & Crafts/Install Handmade Craft Enemies & Boss (World 1)")]
        public static void InstallAllMenu()
        {
            InstallAll();
        }

        [MenuItem("Space & Crafts/Install Button-Bolt Guard Only (World 1)")]
        public static void InstallButtonBoltGuardOnlyMenu()
        {
            EnsureFolder(CraftPrefabFolder);
            var materials = new Dictionary<string, Material>();
            var materialNames = new[]
            {
                "Mat_Craft_BrushedSteel", "Mat_Craft_CardboardKraft", "Mat_Craft_ButtonCoral",
                "Mat_Rattle_RelayCrystal", "Mat_Craft_WoodDowel", "Mat_Craft_CorkPad",
                "Mat_Craft_WashiTape", "Mat_Craft_BrassMetal"
            };
            foreach (var name in materialNames)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>($"{CraftMatFolder}/{name}.mat");
                if (material == null)
                {
                    Debug.LogError($"[CraftEnemiesSceneInstaller] Button-Bolt Guard requires existing CraftPack material {name}.");
                    return;
                }
                materials[name] = material;
            }

            var visualPrefab = BuildButtonBoltGuardVisualPrefab(materials);
            var guardPrefab = BuildButtonBoltGuardActorPrefab(visualPrefab);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EnsureButtonBoltGuardEncounter(guardPrefab);
        }

        [MenuItem("Space & Crafts/Refresh Pencil Popper Visuals Only (World 1)")]
        public static void InstallPencilPopperVisualsOnlyMenu()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != ScenePath)
            {
                Debug.LogError($"[CraftEnemiesSceneInstaller] Open {ScenePath} before refreshing Pencil Popper visuals.");
                return;
            }

            if (scene.isDirty)
            {
                Debug.LogError("[CraftEnemiesSceneInstaller] Save the current Arrival edits before the Pencil-only refresh; no changes were made.");
                return;
            }

            const string pencilPrefabPath = CraftPrefabFolder + "/CraftPencilPopper_Visual.prefab";
            var pencilPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(pencilPrefabPath);
            if (pencilPrefab == null)
            {
                Debug.LogError($"[CraftEnemiesSceneInstaller] Missing Pencil Popper visual prefab at {pencilPrefabPath}; no scene changes were made.");
                return;
            }

            var spitters = Object.FindObjectsByType<ScrapSpitter>(FindObjectsInactive.Include);
            var group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Refresh Pencil Popper visuals only");
            var refreshed = 0;
            for (var i = 0; i < spitters.Length; i++)
            {
                var spitter = spitters[i];
                if (spitter == null || IsUnderShowcase(spitter.transform)) continue;

                Undo.RegisterFullObjectHierarchyUndo(spitter.gameObject, "Refresh Pencil Popper visual");
                PurgeLegacyEnemyVisuals(spitter.transform);
                var rootRenderer = spitter.GetComponent<MeshRenderer>();
                if (rootRenderer != null) rootRenderer.enabled = false;
                DisableLegacyChildren(spitter.transform, "ART_SpitterMouth");

                var visual = AttachAndNormalizeVisual(spitter.transform, pencilPrefab, "ART_MeshyEnemyVisual",
                    targetWorldHeight: 1.15f, seatBottomToRoot: true);
                if (visual == null) continue;

                Undo.RegisterCreatedObjectUndo(visual, "Create Pencil Popper visual");
                EditorUtility.SetDirty(spitter.gameObject);
                refreshed++;
            }

            if (refreshed == 0)
            {
                Undo.RevertAllDownToGroup(group);
                Debug.LogWarning("[CraftEnemiesSceneInstaller] No Arrival ScrapSpitters were found; no scene changes were saved.");
                return;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                Undo.RevertAllDownToGroup(group);
                Debug.LogError("[CraftEnemiesSceneInstaller] Failed to save the Pencil-only visual refresh; changes were reverted.");
                return;
            }

            Undo.CollapseUndoOperations(group);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CraftEnemiesSceneInstaller] Refreshed {refreshed} ScrapSpitter actors with the Pencil Popper visual. Actor roots and route placements were left unchanged.");
        }

        /// <summary>Batchmode entry point for @qa-verifier.</summary>
        public static void InstallAllBatch()
        {
            InstallAll();
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(0);
            }
        }

        public static void InstallAll()
        {
            EnsureFolder(CraftMatFolder);
            EnsureFolder(CraftPrefabFolder);

            ConfigureTextureImporters();
            ConfigureFbxImporters();
            var materials = BuildUrpCraftMaterials();

            // Build all 5 handmade craft prefabs with landmark-verified upright (+Y) & forward (+Z) alignment!
            var scissorsPrefab = BuildEnemyPrefab("CraftScissorsMite", CraftEnemyVisualKind.ScissorsMite, materials,
                topPart: "Craft_EyeL", bottomPart: "FootPad_0", frontPart: "Craft_BladeTop_BladeTip", centerPart: "BellyPod");
            var pinwheelPrefab = BuildEnemyPrefab("CraftPinwheelOrb", CraftEnemyVisualKind.PinwheelOrb, materials,
                topPart: "Craft_PinwheelRotor", bottomPart: "PaperclipTail", frontPart: "Craft_ButtonEye", centerPart: "FeltOrb");
            var tapePrefab = BuildEnemyPrefab("CraftTapeRoller", CraftEnemyVisualKind.TapeRoller, materials,
                topPart: "Craft_EyeL", bottomPart: "Craft_TapeWheel", frontPart: "CapBrim", centerPart: "Craft_TapeWheel");
            var pencilPrefab = BuildEnemyPrefab("CraftPencilPopper", CraftEnemyVisualKind.PencilPopper, materials,
                topPart: "PinkEraser", bottomPart: "CupBaseRim", frontPart: "PencilLeadTip", centerPart: "CraftCup");
            var rattlePrefab = BuildEnemyPrefab("CraftRattleBoss", CraftEnemyVisualKind.RattleBoss, materials,
                topPart: "HeadBucket", bottomPart: "BootPink_L", frontPart: "RelayCrystalGem", centerPart: "TinBarrel");
            var buttonBoltVisualPrefab = BuildButtonBoltGuardVisualPrefab(materials);
            var buttonBoltPrefab = BuildButtonBoltGuardActorPrefab(buttonBoltVisualPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            InstallIntoArrivalScene(scissorsPrefab, pinwheelPrefab, tapePrefab, pencilPrefab, rattlePrefab, materials);
            EnsureButtonBoltGuardEncounter(buttonBoltPrefab);

            Debug.Log("[CraftEnemiesSceneInstaller] Handmade Craft Enemies, Doom Orb & Rattle Boss installed cleanly!");
        }

        private static void ConfigureTextureImporters()
        {
            if (!Directory.Exists(CraftTexFolder)) return;
            foreach (var file in Directory.GetFiles(CraftTexFolder, "*.png"))
            {
                var assetPath = file.Replace('\\', '/');
                var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (imp == null) continue;
                var dirty = false;
                if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; dirty = true; }
                if (!imp.sRGBTexture) { imp.sRGBTexture = true; dirty = true; }
                if (imp.maxTextureSize > 512) { imp.maxTextureSize = 512; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }
        }

        private static void ConfigureFbxImporters()
        {
            var names = new[]
            {
                "CraftScissorsMite.fbx",
                "CraftPinwheelOrb.fbx",
                "CraftTapeRoller.fbx",
                "CraftPencilPopper.fbx",
                "CraftRattleBoss.fbx"
            };
            foreach (var f in names)
            {
                var path = $"{CraftArtFolder}/{f}";
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null)
                {
                    Debug.LogWarning($"[CraftEnemiesSceneInstaller] Missing FBX at {path}");
                    continue;
                }
                var dirty = false;
                if (!Mathf.Approximately(imp.globalScale, 1f)) { imp.globalScale = 1f; dirty = true; }
                if (!imp.useFileScale) { imp.useFileScale = true; dirty = true; }
                // IMPORTANT: keep bakeAxisConversion = false so Blender's nested Empty hierarchy
                // (arms, legs, wings, eyes, clamps) stays 100% locked together without double-rotation!
                if (imp.bakeAxisConversion) { imp.bakeAxisConversion = false; dirty = true; }
                if (!imp.isReadable) { imp.isReadable = true; dirty = true; }
                if (imp.animationType != ModelImporterAnimationType.None)
                {
                    imp.animationType = ModelImporterAnimationType.None;
                    dirty = true;
                }
                if (imp.importAnimation) { imp.importAnimation = false; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }
        }

        private static Dictionary<string, Material> BuildUrpCraftMaterials()
        {
            var specs = new Dictionary<string, MatSpec>
            {
                // Shared Googly Eyes & Metal
                ["Mat_Craft_GooglyWhite"]   = new MatSpec(new Color(0.99f, 0.99f, 1.00f), 0.00f, 0.85f),
                ["Mat_Craft_GooglyRim"]     = new MatSpec(new Color(0.18f, 0.16f, 0.24f), 0.05f, 0.55f),
                ["Mat_Craft_GlossyBlack"]   = new MatSpec(new Color(0.03f, 0.02f, 0.06f), 0.00f, 0.92f),
                ["Mat_Craft_EyeGlint"]      = new MatSpec(Color.white, 0.00f, 0.95f, null, Color.white * 0.7f),
                ["Mat_Craft_BrushedSteel"]  = new MatSpec(new Color(0.90f, 0.94f, 0.99f), 0.78f, 0.74f, "Craft_BrushedSteel_Albedo.png"),
                ["Mat_Craft_BrassMetal"]    = new MatSpec(new Color(0.96f, 0.76f, 0.24f), 0.82f, 0.72f),
                ["Mat_Craft_DarkBrass"]     = new MatSpec(new Color(0.38f, 0.26f, 0.10f), 0.65f, 0.50f),
                ["Mat_Craft_WashiTape"]     = new MatSpec(Color.white, 0.00f, 0.42f, "Craft_WashiTape_Albedo.png"),

                // Scissors Mite
                ["Mat_Craft_CoralPlastic"]    = new MatSpec(new Color(0.98f, 0.22f, 0.26f), 0.00f, 0.72f),
                ["Mat_Craft_SunshinePlastic"] = new MatSpec(new Color(1.00f, 0.78f, 0.10f), 0.00f, 0.72f),
                ["Mat_Craft_PaperclipWire"]   = new MatSpec(new Color(0.24f, 0.56f, 0.96f), 0.45f, 0.68f),
                ["Mat_Craft_CorkPad"]         = new MatSpec(new Color(0.88f, 0.66f, 0.40f), 0.00f, 0.24f, "Craft_Wood_Albedo.png"),
                ["Mat_Craft_RedFelt"]         = new MatSpec(new Color(0.88f, 0.14f, 0.22f), 0.00f, 0.15f, "Craft_Felt_Albedo.png"),

                // Pinwheel Button-Orb
                ["Mat_Craft_IndigoFelt"]     = new MatSpec(new Color(0.30f, 0.22f, 0.76f), 0.00f, 0.18f, "Craft_Felt_Albedo.png"),
                ["Mat_Craft_ButtonCoral"]    = new MatSpec(new Color(1.00f, 0.34f, 0.16f), 0.00f, 0.80f, null, new Color(1.0f, 0.35f, 0.10f) * 0.22f),
                ["Mat_Craft_ButtonHole"]     = new MatSpec(new Color(0.14f, 0.05f, 0.08f), 0.00f, 0.40f),
                ["Mat_Craft_GoldThread"]     = new MatSpec(new Color(1.00f, 0.86f, 0.20f), 0.00f, 0.35f),
                ["Mat_Craft_OrigamiCream"]   = new MatSpec(new Color(1.00f, 0.96f, 0.86f), 0.00f, 0.25f, "Craft_Felt_Albedo.png"),
                ["Mat_Craft_WoodDowel"]      = new MatSpec(new Color(0.92f, 0.74f, 0.46f), 0.00f, 0.35f, "Craft_Wood_Albedo.png"),
                ["Mat_Craft_PinwheelRed"]    = new MatSpec(new Color(0.98f, 0.22f, 0.28f), 0.00f, 0.52f),
                ["Mat_Craft_PinwheelYellow"] = new MatSpec(new Color(1.00f, 0.84f, 0.12f), 0.00f, 0.52f),
                ["Mat_Craft_PinwheelTeal"]   = new MatSpec(new Color(0.12f, 0.86f, 0.76f), 0.00f, 0.52f),
                ["Mat_Craft_PinwheelViolet"] = new MatSpec(new Color(0.74f, 0.30f, 0.98f), 0.00f, 0.52f),

                // Tape Roller
                ["Mat_Craft_MaskingTape"]    = new MatSpec(new Color(1.00f, 0.96f, 0.82f), 0.00f, 0.32f, "Craft_MaskingTape_Albedo.png"),
                ["Mat_Craft_CardboardKraft"] = new MatSpec(new Color(0.92f, 0.76f, 0.54f), 0.00f, 0.20f, "Craft_Cardboard_Albedo.png"),
                ["Mat_Craft_RollerRed"]      = new MatSpec(new Color(0.96f, 0.22f, 0.24f), 0.00f, 0.66f),
                ["Mat_Craft_RollerTeal"]     = new MatSpec(new Color(0.12f, 0.76f, 0.82f), 0.00f, 0.66f),
                ["Mat_Craft_WoodButton"]     = new MatSpec(new Color(0.94f, 0.74f, 0.44f), 0.00f, 0.48f, "Craft_Wood_Albedo.png"),
                ["Mat_Craft_NavyFelt"]       = new MatSpec(new Color(0.14f, 0.18f, 0.42f), 0.00f, 0.18f, "Craft_Felt_Albedo.png"),

                // Pencil Popper
                ["Mat_Craft_StarCup"]       = new MatSpec(Color.white, 0.00f, 0.42f, "Craft_StarPaper_Albedo.png"),
                ["Mat_Craft_CupRimGold"]    = new MatSpec(new Color(1.00f, 0.80f, 0.14f), 0.10f, 0.64f),
                ["Mat_Craft_PencilYellow"]  = new MatSpec(new Color(1.00f, 0.78f, 0.06f), 0.00f, 0.68f),
                ["Mat_Craft_CedarWood"]     = new MatSpec(new Color(0.96f, 0.78f, 0.54f), 0.00f, 0.28f, "Craft_Wood_Albedo.png"),
                ["Mat_Craft_GraphiteTip"]   = new MatSpec(new Color(0.18f, 0.18f, 0.24f), 0.30f, 0.62f),
                ["Mat_Craft_BrassFerrule"]  = new MatSpec(new Color(0.96f, 0.78f, 0.26f), 0.84f, 0.76f),
                ["Mat_Craft_PinkEraser"]    = new MatSpec(new Color(0.99f, 0.48f, 0.64f), 0.00f, 0.26f),
                ["Mat_Craft_CrayonCoral"]   = new MatSpec(new Color(0.98f, 0.26f, 0.34f), 0.00f, 0.58f),
                ["Mat_Craft_CrayonGreen"]   = new MatSpec(new Color(0.20f, 0.84f, 0.44f), 0.00f, 0.58f),
                ["Mat_Craft_DarkFelt"]      = new MatSpec(new Color(0.16f, 0.14f, 0.30f), 0.00f, 0.16f, "Craft_Felt_Albedo.png"),

                // Rattle Boss
                ["Mat_Rattle_TinTeal"]        = new MatSpec(new Color(0.14f, 0.68f, 0.78f), 0.38f, 0.64f, "Craft_PaintedTin_Albedo.png"),
                ["Mat_Rattle_TinCoral"]       = new MatSpec(new Color(0.95f, 0.24f, 0.24f), 0.32f, 0.62f, "Craft_PaintedTin_Albedo.png"),
                ["Mat_Rattle_Cardboard"]      = new MatSpec(new Color(0.94f, 0.78f, 0.54f), 0.00f, 0.20f, "Craft_Cardboard_Albedo.png"),
                ["Mat_Rattle_RulerWood"]      = new MatSpec(new Color(1.00f, 0.94f, 0.76f), 0.00f, 0.48f, "Craft_RulerWood_Albedo.png"),
                ["Mat_Rattle_ClothespinWood"] = new MatSpec(new Color(0.95f, 0.76f, 0.46f), 0.00f, 0.42f, "Craft_Wood_Albedo.png"),
                ["Mat_Rattle_Brass"]          = new MatSpec(new Color(0.96f, 0.78f, 0.24f), 0.85f, 0.76f),
                ["Mat_Rattle_BrushedSteel"]   = new MatSpec(new Color(0.90f, 0.92f, 0.97f), 0.80f, 0.72f, "Craft_BrushedSteel_Albedo.png"),
                ["Mat_Rattle_WashiTape"]      = new MatSpec(Color.white, 0.00f, 0.42f, "Craft_WashiTape_Albedo.png"),
                ["Mat_Rattle_MaskingTape"]    = new MatSpec(new Color(1.00f, 0.96f, 0.82f), 0.00f, 0.34f, "Craft_MaskingTape_Albedo.png"),
                ["Mat_Rattle_EraserPink"]     = new MatSpec(new Color(0.99f, 0.46f, 0.62f), 0.00f, 0.24f),
                ["Mat_Rattle_EraserBlue"]     = new MatSpec(new Color(0.20f, 0.54f, 0.98f), 0.00f, 0.24f),
                ["Mat_Rattle_YarnGold"]       = new MatSpec(new Color(1.00f, 0.84f, 0.14f), 0.00f, 0.16f, "Craft_Felt_Albedo.png"),
                ["Mat_Rattle_YarnPurple"]     = new MatSpec(new Color(0.64f, 0.28f, 0.94f), 0.00f, 0.16f, "Craft_Felt_Albedo.png"),
                ["Mat_Rattle_DarkNavy"]       = new MatSpec(new Color(0.12f, 0.15f, 0.28f), 0.12f, 0.52f),
                ["Mat_Rattle_EyeGlow"]        = new MatSpec(new Color(1.00f, 0.76f, 0.18f), 0.00f, 0.85f, null, new Color(1.0f, 0.72f, 0.14f) * 1.4f),
                ["Mat_Rattle_Pupil"]          = new MatSpec(new Color(0.03f, 0.02f, 0.08f), 0.00f, 0.92f),
                ["Mat_Rattle_Glint"]          = new MatSpec(Color.white, 0.00f, 0.96f, null, Color.white * 1.0f),
                ["Mat_Rattle_RelayCrystal"]   = new MatSpec(new Color(0.20f, 0.95f, 1.00f), 0.10f, 0.90f, null, new Color(0.15f, 0.92f, 1.00f) * 1.8f),
                ["Mat_Rattle_RelayPipOn"]     = new MatSpec(new Color(1.00f, 0.86f, 0.18f), 0.00f, 0.85f, null, new Color(1.00f, 0.82f, 0.14f) * 1.6f),
                ["Mat_Rattle_PenRed"]         = new MatSpec(new Color(0.98f, 0.24f, 0.28f), 0.00f, 0.64f),
                ["Mat_Rattle_PenYellow"]      = new MatSpec(new Color(1.00f, 0.82f, 0.10f), 0.00f, 0.64f),
                ["Mat_Rattle_PenGreen"]       = new MatSpec(new Color(0.20f, 0.84f, 0.44f), 0.00f, 0.64f),
                ["Mat_Rattle_CapWhite"]       = new MatSpec(new Color(0.98f, 0.98f, 1.00f), 0.00f, 0.72f),
            };

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var result = new Dictionary<string, Material>(specs.Count);
            foreach (var kvp in specs)
            {
                var matPath = $"{CraftMatFolder}/{kvp.Key}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(shader) { name = kvp.Key };
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    mat.shader = shader;
                }

                var s = kvp.Value;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", s.Color);
                mat.color = s.Color;
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", s.Metallic);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", s.Smoothness);

                if (!string.IsNullOrEmpty(s.TextureFile))
                {
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CraftTexFolder}/{s.TextureFile}");
                    if (tex != null)
                    {
                        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                        mat.mainTexture = tex;
                    }
                }
                else
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", null);
                    mat.mainTexture = null;
                }

                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", s.Emission);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }

                EditorUtility.SetDirty(mat);
                result[kvp.Key] = mat;
            }
            return result;
        }

        private static GameObject BuildEnemyPrefab(
            string fbxBaseName,
            CraftEnemyVisualKind kind,
            Dictionary<string, Material> materials,
            string topPart,
            string bottomPart,
            string frontPart,
            string centerPart)
        {
            var fbxPath = $"{CraftArtFolder}/{fbxBaseName}.fbx";
            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxAsset == null)
            {
                Debug.LogError($"[CraftEnemiesSceneInstaller] Could not load FBX asset: {fbxPath}");
                return null;
            }

            var prefabPath = $"{CraftPrefabFolder}/{fbxBaseName}_Visual.prefab";
            var wrapper = new GameObject(fbxBaseName + "_Visual");
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, wrapper.transform);
                model.name = "Model";

                // Remap every MeshRenderer material slot to our crisp URP craft material!
                var renderers = model.GetComponentsInChildren<MeshRenderer>(true);
                for (var i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    var shared = r.sharedMaterials;
                    var replaced = new Material[shared.Length];
                    for (var m = 0; m < shared.Length; m++)
                    {
                        var origName = shared[m] != null ? shared[m].name : string.Empty;
                        var dot = origName.IndexOf('.');
                        var cleanName = dot > 0 ? origName.Substring(0, dot) : origName;
                        if (materials.TryGetValue(cleanName, out var urpMat))
                            replaced[m] = urpMat;
                        else if (materials.TryGetValue(origName, out var exactMat))
                            replaced[m] = exactMat;
                        else
                            replaced[m] = materials["Mat_Craft_CardboardKraft"];
                    }
                    r.sharedMaterials = replaced;
                }

                foreach (var col in wrapper.GetComponentsInChildren<Collider>(true))
                {
                    Object.DestroyImmediate(col);
                }

                // Mathematically guarantee exact upright (+Y) and forward (+Z) orientation!
                AlignModelUprightAndForward(wrapper.transform, model.transform, topPart, bottomPart, frontPart, centerPart);

                // Seat model bottom to wrapper local Y = 0 so dynamic spawns (e.g. Rattle phase mites) are grounded too!
                var naturalBounds = ComputeWorldBounds(wrapper);
                if (naturalBounds.size.sqrMagnitude > 0.0001f)
                {
                    model.transform.position += Vector3.up * (-naturalBounds.min.y);
                }

                var anim = wrapper.AddComponent<CraftEnemyAnimator>();
                anim.Kind = kind;

                var saved = PrefabUtility.SaveAsPrefabAsset(wrapper, prefabPath);
                var b = ComputeWorldBounds(wrapper);
                Debug.Log($"[CraftEnemiesSceneInstaller] Saved craft prefab: {prefabPath} ({renderers.Length} renderers, modelEuler={model.transform.localEulerAngles:F1}, naturalBounds={b.size:F3}, minY={b.min.y:F3})");
                return saved;
            }
            finally
            {
                Object.DestroyImmediate(wrapper);
            }
        }

        /// <summary>
        /// Assembles a small, intentionally handmade tin-and-cardboard automaton from
        /// the same CraftPack materials used by the authored enemy family.
        /// </summary>
        private static GameObject BuildButtonBoltGuardVisualPrefab(Dictionary<string, Material> materials)
        {
            var wrapper = new GameObject("CraftButtonBoltGuard_Visual");
            try
            {
                var body = RobotPart(wrapper.transform, "Robot_BodyPivot", new Vector3(0f, 0.84f, 0f), Vector3.one, null);
                RobotPart(body.transform, "TinCanTorso", new Vector3(0f, 0f, 0f), new Vector3(0.54f, 0.52f, 0.42f), materials["Mat_Craft_BrushedSteel"]);
                RobotPart(body.transform, "KraftChestPatch", new Vector3(0f, -0.06f, 0.222f), new Vector3(0.36f, 0.24f, 0.025f), materials["Mat_Craft_CardboardKraft"]);
                RobotPart(body.transform, "ButtonNavel", new Vector3(0f, -0.04f, 0.246f), new Vector3(0.10f, 0.10f, 0.06f), materials["Mat_Craft_ButtonCoral"]);
                RobotPart(body.transform, "Robot_Head", new Vector3(0f, 0.43f, 0.015f), new Vector3(0.37f, 0.30f, 0.34f), materials["Mat_Craft_BrushedSteel"]);
                RobotPart(body.transform, "Robot_EyeGlow", new Vector3(0f, 0.43f, 0.195f), new Vector3(0.12f, 0.075f, 0.05f), materials["Mat_Rattle_RelayCrystal"]);
                RobotPart(body.transform, "Robot_BrowCard", new Vector3(0f, 0.57f, 0.195f), new Vector3(0.31f, 0.045f, 0.03f), materials["Mat_Craft_CardboardKraft"]);
                RobotPart(body.transform, "ButtonEar_L", new Vector3(-0.225f, 0.42f, 0f), new Vector3(0.09f, 0.15f, 0.12f), materials["Mat_Craft_ButtonCoral"]);
                RobotPart(body.transform, "ButtonEar_R", new Vector3(0.225f, 0.42f, 0f), new Vector3(0.09f, 0.15f, 0.12f), materials["Mat_Craft_ButtonCoral"]);

                var armL = RobotPart(wrapper.transform, "Robot_Arm_L", new Vector3(-0.35f, 0.83f, 0f), Vector3.one, null);
                RobotPart(armL.transform, "WashiArm_L", new Vector3(-0.04f, -0.08f, 0f), new Vector3(0.17f, 0.35f, 0.17f), materials["Mat_Craft_WashiTape"]);
                RobotPart(armL.transform, "TinFist_L", new Vector3(-0.04f, -0.28f, 0.01f), new Vector3(0.20f, 0.14f, 0.20f), materials["Mat_Craft_BrushedSteel"]);
                var armR = RobotPart(wrapper.transform, "Robot_Arm_R", new Vector3(0.35f, 0.83f, 0f), Vector3.one, null);
                RobotPart(armR.transform, "WashiArm_R", new Vector3(0.04f, -0.08f, 0f), new Vector3(0.17f, 0.35f, 0.17f), materials["Mat_Craft_WashiTape"]);
                RobotPart(armR.transform, "TinFist_R", new Vector3(0.04f, -0.28f, 0.01f), new Vector3(0.20f, 0.14f, 0.20f), materials["Mat_Craft_BrushedSteel"]);

                var legL = RobotPart(wrapper.transform, "Robot_Leg_L", new Vector3(-0.17f, 0.34f, 0f), Vector3.one, null);
                RobotPart(legL.transform, "RulerLeg_L", Vector3.zero, new Vector3(0.15f, 0.38f, 0.15f), materials["Mat_Craft_WoodDowel"]);
                RobotPart(legL.transform, "RubberFoot_L", new Vector3(0f, -0.20f, 0.04f), new Vector3(0.25f, 0.09f, 0.34f), materials["Mat_Craft_CorkPad"]);
                var legR = RobotPart(wrapper.transform, "Robot_Leg_R", new Vector3(0.17f, 0.34f, 0f), Vector3.one, null);
                RobotPart(legR.transform, "RulerLeg_R", Vector3.zero, new Vector3(0.15f, 0.38f, 0.15f), materials["Mat_Craft_WoodDowel"]);
                RobotPart(legR.transform, "RubberFoot_R", new Vector3(0f, -0.20f, 0.04f), new Vector3(0.25f, 0.09f, 0.34f), materials["Mat_Craft_CorkPad"]);

                // A bent paperclip aerial and a striped washi band give the silhouette a
                // recognizable classroom-made finish from a normal gameplay distance.
                var wire = materials["Mat_Craft_BrassMetal"];
                RobotWireSegment(wrapper.transform, "PaperclipAntenna_Stem", new Vector3(-0.04f, 1.27f, 0f), new Vector3(-0.04f, 1.53f, 0f), 0.022f, wire);
                RobotWireSegment(wrapper.transform, "PaperclipAntenna_Bend", new Vector3(-0.04f, 1.53f, 0f), new Vector3(0.13f, 1.53f, 0f), 0.022f, wire);
                RobotWireSegment(wrapper.transform, "PaperclipAntenna_Return", new Vector3(0.13f, 1.53f, 0f), new Vector3(0.13f, 1.39f, 0f), 0.022f, wire);
                RobotPart(wrapper.transform, "WashiBelt", new Vector3(0f, 0.60f, 0f), new Vector3(0.58f, 0.10f, 0.46f), materials["Mat_Craft_WashiTape"]);
                var saved = PrefabUtility.SaveAsPrefabAsset(wrapper, ButtonBoltVisualPrefabPath);
                Debug.Log($"[CraftEnemiesSceneInstaller] Saved handmade Button-Bolt Guard visual: {ButtonBoltVisualPrefabPath}");
                return saved;
            }
            finally { Object.DestroyImmediate(wrapper); }
        }

        private static GameObject BuildButtonBoltGuardActorPrefab(GameObject visualPrefab)
        {
            if (visualPrefab == null)
            {
                Debug.LogError("[CraftEnemiesSceneInstaller] Cannot build Button-Bolt Guard actor prefab without its visual prefab.");
                return null;
            }

            var root = new GameObject("CraftButtonBoltGuard");
            try
            {
                var trigger = root.AddComponent<CapsuleCollider>();
                trigger.isTrigger = true;
                trigger.center = new Vector3(0f, 0.68f, 0f);
                trigger.height = 1.36f;
                trigger.radius = 0.42f;
                var body = root.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                var guard = root.AddComponent<ScrapButtonBoltGuard>();

                var visual = (GameObject)PrefabUtility.InstantiatePrefab(visualPrefab, root.transform);
                if (visual == null)
                {
                    Debug.LogError("[CraftEnemiesSceneInstaller] Could not add the visual prefab to Button-Bolt Guard actor.");
                    return null;
                }
                visual.name = "ART_ButtonBoltGuard";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;

                var all = visual.GetComponentsInChildren<Transform>(true);
                Transform Find(string name)
                {
                    for (var i = 0; i < all.Length; i++)
                    {
                        if (all[i].name == name) return all[i];
                    }
                    return null;
                }

                var bodyPivot = Find("Robot_BodyPivot");
                var armL = Find("Robot_Arm_L");
                var armR = Find("Robot_Arm_R");
                var legL = Find("Robot_Leg_L");
                var legR = Find("Robot_Leg_R");
                var eyeGlow = Find("Robot_EyeGlow");
                if (bodyPivot == null || armL == null || armR == null
                    || legL == null || legR == null || eyeGlow == null)
                {
                    Debug.LogError("[CraftEnemiesSceneInstaller] Button-Bolt Guard actor visual is missing articulated parts.");
                    return null;
                }

                guard.BindArt(bodyPivot, armL, armR, legL, legR, eyeGlow);
                EditorUtility.SetDirty(guard);
                var saved = PrefabUtility.SaveAsPrefabAsset(root, ButtonBoltActorPrefabPath);
                if (saved == null)
                    Debug.LogError($"[CraftEnemiesSceneInstaller] Could not save Button-Bolt Guard actor prefab at {ButtonBoltActorPrefabPath}.");
                else
                    Debug.Log($"[CraftEnemiesSceneInstaller] Saved reusable Button-Bolt Guard actor: {ButtonBoltActorPrefabPath}");
                return saved;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static GameObject RobotPart(Transform parent, string name, Vector3 localPosition,
            Vector3 localScale, Material material)
        {
            // Articulated pivots are hierarchy nodes only. Creating a primitive for
            // their null material leaves a full-size default cube visible behind
            // the smaller authored robot pieces (and can cover Splat at close range).
            var part = material != null
                ? GameObject.CreatePrimitive(PrimitiveType.Cube)
                : new GameObject(name);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            if (material != null)
            {
                var collider = part.GetComponent<Collider>();
                if (collider != null) Object.DestroyImmediate(collider);
                var renderer = part.GetComponent<MeshRenderer>();
                if (renderer != null) renderer.sharedMaterial = material;
            }
            return part;
        }

        private static GameObject RobotWireSegment(Transform parent, string name, Vector3 localA,
            Vector3 localB, float radius, Material material)
        {
            var wire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            wire.name = name;
            wire.transform.SetParent(parent, false);
            wire.transform.localPosition = (localA + localB) * 0.5f;
            var delta = localB - localA;
            wire.transform.localRotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
            wire.transform.localScale = new Vector3(radius * 2f, delta.magnitude * 0.5f, radius * 2f);
            var collider = wire.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
            var renderer = wire.GetComponent<MeshRenderer>();
            if (renderer != null && material != null) renderer.sharedMaterial = material;
            return wire;
        }

        private static void EnsureButtonBoltGuardEncounter(GameObject actorPrefab)
        {
            if (actorPrefab == null)
            {
                Debug.LogError($"[CraftEnemiesSceneInstaller] Missing reusable Button-Bolt Guard actor at {ButtonBoltActorPrefabPath}.");
                return;
            }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) return;
            Physics.SyncTransforms();
            var landscape = GameObject.Find("World1_OpenLandRoot/World1_OpenLandscape");
            var arrivalWorld = GameObject.Find("TEMP_ART_ArrivalWorld");
            if (landscape == null)
            {
                Debug.LogError("[CraftEnemiesSceneInstaller] Cannot install Button-Bolt Guard because the Arrival open landscape is missing.");
                return;
            }

            var candidates = new[]
            {
                new Vector2(-5.2f, 22f),
                new Vector2(4.2f, 22f),
                new Vector2(4.8f, 26f),
                new Vector2(-4.5f, 17.5f)
            };

            var chosen = new Vector3(4.2f, 0f, 22f);
            var safe = false;
            foreach (var candidate in candidates)
            {
                if (!TrySampleLandscapeY(landscape.transform, candidate.x, candidate.y, out var groundY)) continue;
                var supported = true;
                var minY = groundY;
                var maxY = groundY;
                const int supportSamples = 16;
                const float patrolRadius = 1.8f;
                var supportRadius = patrolRadius + ScrapButtonBoltGuard.SupportMarginMeters;
                for (var i = 0; i < supportSamples; i++)
                {
                    var angle = i / (float)supportSamples * Mathf.PI * 2f;
                    var sx = candidate.x + Mathf.Cos(angle) * supportRadius;
                    var sz = candidate.y + Mathf.Sin(angle) * supportRadius;
                    if (!TrySampleLandscapeY(landscape.transform, sx, sz, out var sampleY)
                        || Mathf.Abs(sampleY - groundY) > 0.45f)
                    {
                        supported = false;
                        break;
                    }
                    minY = Mathf.Min(minY, sampleY);
                    maxY = Mathf.Max(maxY, sampleY);
                }
                if (!supported || maxY - minY > 0.45f) continue;
                chosen = new Vector3(candidate.x, groundY, candidate.y);
                safe = true;
                break;
            }

            if (!safe)
            {
                Debug.LogError("[CraftEnemiesSceneInstaller] No broad supported meadow site passed the Button-Bolt Guard patrol-ring check; scene was left unchanged.");
                return;
            }

            var guardObject = arrivalWorld != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(actorPrefab, arrivalWorld.transform)
                : (GameObject)PrefabUtility.InstantiatePrefab(actorPrefab);
            if (guardObject == null)
            {
                Debug.LogError("[CraftEnemiesSceneInstaller] Could not instantiate the Button-Bolt Guard actor prefab; scene was left unchanged.");
                return;
            }

            var existing = Object.FindObjectsByType<ScrapButtonBoltGuard>(FindObjectsInactive.Include);
            for (var i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null && existing[i].gameObject != guardObject)
                    Object.DestroyImmediate(existing[i].gameObject);
            }

            guardObject.name = "ART_ButtonBoltGuard_Intro";
            guardObject.transform.position = chosen;
            guardObject.transform.rotation = Quaternion.identity;
            guardObject.transform.localScale = ComputeLocalScaleForWorldUnit(guardObject.transform.parent, 1f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(guardObject.transform);
            EditorUtility.SetDirty(guardObject);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[CraftEnemiesSceneInstaller] Installed reusable Button-Bolt Guard actor on broad supported meadow ground at {chosen:F2}.");
        }

        /// <summary>
        /// Evaluates all 24 axis-aligned 90-degree rotations on the imported FBX child and selects
        /// the unique rotation where (top - bottom) points +Y (UP) and (front - center) points +Z (FORWARD).
        /// </summary>
        private static void AlignModelUprightAndForward(
            Transform wrapperRoot,
            Transform modelRoot,
            string topPartName,
            string bottomPartName,
            string frontPartName,
            string centerPartName)
        {
            var topT = FindNamedPart(modelRoot, topPartName);
            var botT = FindNamedPart(modelRoot, bottomPartName);
            var frontT = FindNamedPart(modelRoot, frontPartName);
            var centerT = FindNamedPart(modelRoot, centerPartName);
            if (topT == null || botT == null || frontT == null || centerT == null)
            {
                Debug.LogWarning($"[CraftEnemiesSceneInstaller] Landmark lookup incomplete on {wrapperRoot.name}: top={topT!=null}, bot={botT!=null}, front={frontT!=null}, center={centerT!=null}");
                return;
            }

            var cardinalDirs = new[]
            {
                Vector3.right, Vector3.left,
                Vector3.up, Vector3.down,
                Vector3.forward, Vector3.back
            };

            var bestRot = modelRoot.localRotation;
            var bestScore = float.NegativeInfinity;

            for (var f = 0; f < cardinalDirs.Length; f++)
            {
                for (var u = 0; u < cardinalDirs.Length; u++)
                {
                    if (Mathf.Abs(Vector3.Dot(cardinalDirs[f], cardinalDirs[u])) > 0.5f) continue;
                    var candidate = Quaternion.LookRotation(cardinalDirs[f], cardinalDirs[u]);
                    modelRoot.localRotation = candidate;

                    var upVec = (GetPartWorldCenter(topT) - GetPartWorldCenter(botT));
                    var fwdVec = (GetPartWorldCenter(frontT) - GetPartWorldCenter(centerT));
                    if (upVec.sqrMagnitude < 0.00001f || fwdVec.sqrMagnitude < 0.00001f) continue;

                    var upDir = upVec.normalized;
                    var fwdDir = fwdVec.normalized;
                    // Strongly prioritize +Y up and +Z forward!
                    var score = upDir.y * 2.5f + fwdDir.z * 2.0f - Mathf.Abs(upDir.x) * 0.5f - Mathf.Abs(fwdDir.x) * 0.5f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestRot = candidate;
                    }
                }
            }

            modelRoot.localRotation = bestRot;
            var finalUp = (GetPartWorldCenter(topT) - GetPartWorldCenter(botT)).normalized;
            var finalFwd = (GetPartWorldCenter(frontT) - GetPartWorldCenter(centerT)).normalized;
            Debug.Log($"[CraftEnemiesSceneInstaller] Aligned {wrapperRoot.name}: rot={bestRot.eulerAngles:F1}, upDir={finalUp:F2}, fwdDir={finalFwd:F2}");
        }

        private static Transform FindNamedPart(Transform root, string partName)
        {
            var all = root.GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < all.Length; i++)
            {
                if (all[i].name == partName) return all[i];
            }
            return null;
        }

        private static Vector3 GetPartWorldCenter(Transform t)
        {
            var r = t.GetComponent<Renderer>();
            if (r != null) return r.bounds.center;
            var childR = t.GetComponentInChildren<Renderer>(true);
            return childR != null ? childR.bounds.center : t.position;
        }

        private static void InstallIntoArrivalScene(
            GameObject scissorsPrefab,
            GameObject pinwheelPrefab,
            GameObject tapePrefab,
            GameObject pencilPrefab,
            GameObject rattlePrefab,
            Dictionary<string, Material> materials)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError($"[CraftEnemiesSceneInstaller] Failed to open scene {ScenePath}");
                return;
            }

            Physics.SyncTransforms();

            // 1. Upgrade ALL ScrapMites (purge stacked 402k-tri Spider + old Mite -> clean upright 0.88m Scissors Mite!)
            var mites = Object.FindObjectsByType<ScrapMite>(FindObjectsInactive.Include);
            var miteCount = 0;
            foreach (var mite in mites)
            {
                if (IsUnderShowcase(mite.transform)) continue;
                PurgeLegacyEnemyVisuals(mite.transform);
                DisableLegacyChildren(mite.transform, "ART_Mite");
                SeatRootOnGround(mite.transform, 0.0f);
                var visual = AttachAndNormalizeVisual(mite.transform, scissorsPrefab, "ART_MeshyEnemyVisual",
                    targetWorldHeight: 0.88f, seatBottomToRoot: true);
                if (visual != null) miteCount++;
                EditorUtility.SetDirty(mite.gameObject);
            }

            // 2. Upgrade ALL ScrapFloaters (-> upright 1.15m Pinwheel Button-Orb!)
            var floaters = Object.FindObjectsByType<ScrapFloater>(FindObjectsInactive.Include);
            var floaterCount = 0;
            foreach (var floater in floaters)
            {
                if (IsUnderShowcase(floater.transform)) continue;
                PurgeLegacyEnemyVisuals(floater.transform);
                DisableLegacyChildren(floater.transform, "ART_FloaterBody", "ART_FloaterEye", "ART_FloaterRing");
                SeatRootOnGround(floater.transform, 1.35f);
                var visual = AttachAndNormalizeVisual(floater.transform, pinwheelPrefab, "ART_MeshyEnemyVisual",
                    targetWorldHeight: 1.15f, seatBottomToRoot: false);
                if (visual != null) floaterCount++;
                EditorUtility.SetDirty(floater.gameObject);
            }

            // 3. Upgrade ALL ScrapRollers (-> upright 1.05m Masking-Tape Roller Charger, moved clear of orange pedestal!)
            var rollers = Object.FindObjectsByType<ScrapRoller>(FindObjectsInactive.Include);
            var rollerCount = 0;
            foreach (var roller in rollers)
            {
                if (IsUnderShowcase(roller.transform)) continue;
                PurgeLegacyEnemyVisuals(roller.transform);
                DisableLegacyChildren(roller.transform, "ART_Roller");
                // Keep Tape Roller cleanly out in open East Ridge meadow grass (clear of props/platform lips).
                var p = roller.transform.position;
                if (Mathf.Abs(p.x - 7.68f) < 3.2f && Mathf.Abs(p.z - 10.02f) < 3.2f)
                {
                    roller.transform.position = new Vector3(11.4f, p.y, 12.2f);
                }
                SeatRootOnGround(roller.transform, 0.0f);
                var visual = AttachAndNormalizeVisual(roller.transform, tapePrefab, "ART_MeshyEnemyVisual",
                    targetWorldHeight: 1.05f, seatBottomToRoot: true);
                if (visual != null) rollerCount++;
                EditorUtility.SetDirty(roller.gameObject);
            }

            // 4. Upgrade ALL ScrapSpitters (-> upright 1.15m Yellow #2 Pencil-Pot Popper!)
            var spitters = Object.FindObjectsByType<ScrapSpitter>(FindObjectsInactive.Include);
            var spitterCount = 0;
            foreach (var spitter in spitters)
            {
                if (IsUnderShowcase(spitter.transform)) continue;
                PurgeLegacyEnemyVisuals(spitter.transform);
                var rootRend = spitter.GetComponent<MeshRenderer>();
                if (rootRend != null) rootRend.enabled = false;
                SeatRootOnGround(spitter.transform, 0.0f);
                var visual = AttachAndNormalizeVisual(spitter.transform, pencilPrefab, "ART_MeshyEnemyVisual",
                    targetWorldHeight: 1.15f, seatBottomToRoot: true);
                var mouth = spitter.transform.Find("ART_SpitterMouth");
                if (mouth != null)
                {
                    var mouthRend = mouth.GetComponent<MeshRenderer>();
                    if (mouthRend != null) mouthRend.enabled = false;
                    var invScale = ComputeLocalScaleForWorldUnit(spitter.transform, 1.0f);
                    mouth.localPosition = new Vector3(0f, 0.24f * invScale.y, 0.56f * invScale.z);
                }
                if (visual != null) spitterCount++;
                EditorUtility.SetDirty(spitter.gameObject);
            }

            // 5. Ensure optional grounded ScrapDoomOrb is present on safe supported open land!
            EnsureOptionalDoomOrbOnOpenLand();

            // 6. Upgrade RATTLE BOSS (ScrapStormSentinel -> towering upright 3.25m Tin-Craft & Cardboard Gatekeeper Boss!)
            var bosses = Object.FindObjectsByType<ScrapStormSentinel>(FindObjectsInactive.Include);
            var bossCount = 0;
            foreach (var boss in bosses)
            {
                if (IsUnderShowcase(boss.transform)) continue;
                PurgeLegacyEnemyVisuals(boss.transform);
                DisableLegacyChildren(boss.transform, "ART_ScrapStormBody", "ART_ScrapStormWeakPerch");

                // Face Rattle directly toward Splat approaching from the south Terrace Boing-O-Matic!
                boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                SeatRootOnGround(boss.transform, 0.0f);

                var visual = AttachAndNormalizeVisual(boss.transform, rattlePrefab, "ART_MeshyBossVisual",
                    targetWorldHeight: 3.25f, seatBottomToRoot: true);
                if (visual != null) bossCount++;

                // Wire weakPoint squarely onto Rattle's front chest Relay Crystal (boss +Z = world -Z facing Splat!)
                var weakPoint = boss.GetComponentInChildren<BossWeakPoint>(true);
                if (weakPoint != null)
                {
                    var invParentScale = ComputeLocalScaleForWorldUnit(boss.transform, 1.0f);
                    weakPoint.transform.localPosition = new Vector3(0f, 1.82f * invParentScale.y, 1.25f * invParentScale.z);
                    weakPoint.transform.localRotation = Quaternion.identity;
                    weakPoint.transform.localScale = invParentScale;

                    var wpCol = weakPoint.GetComponent<SphereCollider>();
                    if (wpCol != null)
                    {
                        wpCol.isTrigger = true;
                        wpCol.radius = 0.85f;
                    }

                    var wpSo = new SerializedObject(weakPoint);
                    var existingVis = wpSo.FindProperty("visualRoot").objectReferenceValue as GameObject;
                    if (existingVis == null)
                    {
                        var beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        beacon.name = "ART_RelayTargetBeacon";
                        Object.DestroyImmediate(beacon.GetComponent<Collider>());
                        beacon.transform.SetParent(weakPoint.transform, false);
                        beacon.transform.localPosition = Vector3.zero;
                        beacon.transform.localScale = Vector3.one * 0.48f;
                        var mr = beacon.GetComponent<MeshRenderer>();
                        if (mr != null && materials.TryGetValue("Mat_Rattle_RelayCrystal", out var relayMat))
                            mr.sharedMaterial = relayMat;
                        wpSo.FindProperty("visualRoot").objectReferenceValue = beacon;
                    }
                    else
                    {
                        var mr = existingVis.GetComponentInChildren<MeshRenderer>(true);
                        if (mr != null && materials.TryGetValue("Mat_Rattle_RelayCrystal", out var relayMat))
                            mr.sharedMaterial = relayMat;
                    }
                    wpSo.FindProperty("exposedVisualScale").floatValue = 1.9f;
                    wpSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(weakPoint.gameObject);
                }

                var bossSo = new SerializedObject(boss);
                if (visual != null) bossSo.FindProperty("body").objectReferenceValue = visual.transform;
                if (scissorsPrefab != null) bossSo.FindProperty("commissionedPhaseMiteVisualPrefab").objectReferenceValue = scissorsPrefab;
                bossSo.FindProperty("hitsToDefeat").intValue = 3;
                bossSo.FindProperty("weakPointWindow").floatValue = 3.8f;
                bossSo.FindProperty("slamHeight").floatValue = 2.0f;
                bossSo.FindProperty("slamRadius").floatValue = 3.6f;
                bossSo.FindProperty("telegraphDuration").floatValue = 1.15f;
                bossSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(boss.gameObject);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[CraftEnemiesSceneInstaller] Arrival scene updated & saved: {miteCount} ScissorsMites, {floaterCount} PinwheelOrbs, {rollerCount} TapeRollers, {spitterCount} PencilPoppers, {bossCount} RattleBoss.");
        }

        private static void EnsureOptionalDoomOrbOnOpenLand()
        {
            var existing = Object.FindAnyObjectByType<ScrapDoomOrb>(FindObjectsInactive.Include);
            var doomPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DoomOrbPrefabPath);
            if (doomPrefab == null)
            {
                Debug.LogWarning($"[CraftEnemiesSceneInstaller] Missing Doom Orb prefab at {DoomOrbPrefabPath}");
                return;
            }

            var landscape = GameObject.Find("World1_OpenLandRoot/World1_OpenLandscape");
            var candidates = new[]
            {
                // Keep the optional Orb off the Crystal approach camera corridor and clear
                // of nearby boulder clusters so its ground danger ring remains readable.
                // The validator still confirms blast-ring support and the three route lanes.
                new Vector2(7.0f, 19.0f),
                new Vector2(9.0f, 16.5f),
                new Vector2(6.8f, 16.5f),
                new Vector2(6.5f, 14.2f),
                new Vector2(6.2f, 25.0f),
            };

            const float blastRadius = 2.0f;
            const float fuseSeconds = 1.40f;
            var chosenPos = new Vector3(7.0f, 0.25f, 19.0f);
            var foundSafe = false;

            if (landscape != null)
            {
                for (var c = 0; c < candidates.Length; c++)
                {
                    var cx = candidates[c].x;
                    var cz = candidates[c].y;
                    if (!TrySampleLandscapeY(landscape.transform, cx, cz, out var centerY)) continue;

                    var supportRadius = blastRadius + 0.55f;
                    var minY = centerY;
                    var maxY = centerY;
                    var ok = true;
                    for (var i = 0; i < 12; i++)
                    {
                        var ang = i / 12f * Mathf.PI * 2f;
                        var sx = cx + Mathf.Cos(ang) * supportRadius;
                        var sz = cz + Mathf.Sin(ang) * supportRadius;
                        if (!TrySampleLandscapeY(landscape.transform, sx, sz, out var sy))
                        {
                            ok = false;
                            break;
                        }
                        minY = Mathf.Min(minY, sy);
                        maxY = Mathf.Max(maxY, sy);
                    }
                    if (!ok || maxY - minY > 0.55f) continue;

                    for (var lane = -1; lane <= 1; lane++)
                    {
                        if (!TrySampleLandscapeY(landscape.transform, lane, cz, out var laneY)
                            || Mathf.Abs(laneY - centerY) > 0.55f)
                        {
                            ok = false;
                            break;
                        }
                    }
                    if (!ok) continue;

                    chosenPos = new Vector3(cx, centerY, cz);
                    foundSafe = true;
                    break;
                }
            }

            GameObject orbGo;
            if (existing != null)
            {
                orbGo = existing.gameObject;
                orbGo.SetActive(true);
            }
            else
            {
                var arrivalWorld = GameObject.Find("TEMP_ART_ArrivalWorld");
                orbGo = new GameObject("ART_ScrapDoomOrb");
                if (arrivalWorld != null) orbGo.transform.SetParent(arrivalWorld.transform, true);
                var col = orbGo.AddComponent<SphereCollider>();
                col.isTrigger = true;
                col.radius = 0.7f;
                col.center = new Vector3(0f, 0.55f, 0f);
                orbGo.AddComponent<ScrapDoomOrb>();
            }

            orbGo.transform.position = chosenPos;
            orbGo.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
            orbGo.transform.localScale = ComputeLocalScaleForWorldUnit(orbGo.transform.parent, 1.0f);

            var orbComp = orbGo.GetComponent<ScrapDoomOrb>();
            var so = new SerializedObject(orbComp);
            var brProp = so.FindProperty("blastRadius");
            if (brProp != null) brProp.floatValue = blastRadius;
            var fsProp = so.FindProperty("fuseSeconds");
            if (fsProp != null) fsProp.floatValue = fuseSeconds;
            so.ApplyModifiedPropertiesWithoutUndo();

            var existingAnim = orbGo.GetComponentInChildren<CraftEnemyAnimator>(true);
            if (existingAnim == null)
            {
                var vis = (GameObject)PrefabUtility.InstantiatePrefab(doomPrefab, orbGo.transform);
                vis.name = "ART_MeshyEnemyVisual";
                vis.transform.localPosition = Vector3.zero;
                vis.transform.localRotation = Quaternion.identity;
                vis.transform.localScale = Vector3.one;
                existingAnim = vis.GetComponentInChildren<CraftEnemyAnimator>(true);
            }

            EnsureDoomOrbBodyCameraFade(existingAnim != null ? existingAnim.transform : null);

            EditorUtility.SetDirty(orbGo);
            Debug.Log($"[CraftEnemiesSceneInstaller] Ensured grounded ScrapDoomOrb at {chosenPos:F2} (landscapeVerified={foundSafe}).");
        }

        /// <summary>
        /// Lets the camera hide only the solid body mesh when it crosses Splat's view.
        /// The fuse, flame, eyes, tape bands, and blast ring stay visible as attack/readability cues.
        /// </summary>
        private static void EnsureDoomOrbBodyCameraFade(Transform visualRoot)
        {
            if (visualRoot == null) return;
            var nodes = visualRoot.GetComponentsInChildren<Transform>(true);
            Transform bodyMesh = null;
            for (var i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] != null && nodes[i].name == "Craft_DoomOrbMesh")
                {
                    bodyMesh = nodes[i];
                    break;
                }
            }

            if (bodyMesh == null) return;
            var mesh = bodyMesh.GetComponent<MeshFilter>();
            if (mesh == null || mesh.sharedMesh == null) return;

            bodyMesh.gameObject.layer = CameraOccluderLayer;
            var proxy = bodyMesh.GetComponent<BoxCollider>();
            if (proxy == null) proxy = bodyMesh.gameObject.AddComponent<BoxCollider>();
            proxy.center = mesh.sharedMesh.bounds.center;
            proxy.size = mesh.sharedMesh.bounds.size * 1.05f;
            proxy.isTrigger = true;
            EditorUtility.SetDirty(bodyMesh.gameObject);
        }

        private static bool TrySampleLandscapeY(Transform landscape, float x, float z, out float y)
        {
            y = 0f;
            var hits = Physics.RaycastAll(new Vector3(x, 12f, z), Vector3.down, 24f, ~0, QueryTriggerInteraction.Ignore);
            var bestDist = float.PositiveInfinity;
            var found = false;
            for (var i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.normal.y < 0.65f) continue;
                if (h.collider.transform != landscape && !h.collider.transform.IsChildOf(landscape)) continue;
                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    y = h.point.y;
                    found = true;
                }
            }
            return found;
        }

        private static GameObject AttachAndNormalizeVisual(
            Transform aiRoot,
            GameObject prefab,
            string childName,
            float targetWorldHeight,
            bool seatBottomToRoot)
        {
            if (prefab == null) return null;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, aiRoot);
            inst.name = childName;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            var bounds = ComputeWorldBounds(inst);
            if (bounds.size.y > 0.0001f)
            {
                var factor = targetWorldHeight / bounds.size.y;
                inst.transform.localScale = Vector3.one * factor;
            }
            else
            {
                inst.transform.localScale = ComputeLocalScaleForWorldUnit(aiRoot, targetWorldHeight);
            }

            bounds = ComputeWorldBounds(inst);
            if (seatBottomToRoot && bounds.size.sqrMagnitude > 0.00001f)
            {
                var dy = aiRoot.position.y - bounds.min.y;
                inst.transform.position += Vector3.up * dy;
                bounds = ComputeWorldBounds(inst);
            }
            else if (!seatBottomToRoot && bounds.size.sqrMagnitude > 0.00001f)
            {
                var dy = aiRoot.position.y - bounds.center.y;
                inst.transform.position += Vector3.up * dy;
                bounds = ComputeWorldBounds(inst);
            }

            Debug.Log($"[CraftEnemiesSceneInstaller] Seated {aiRoot.name}/{childName}: worldBoundsSize={bounds.size:F3}, minY={bounds.min.y:F3}, rootY={aiRoot.position.y:F3}");
            return inst;
        }

        private static Bounds ComputeWorldBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            var hasBounds = false;
            var combined = new Bounds(root.transform.position, Vector3.zero);
            for (var i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled) continue;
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
            return combined;
        }

        private static Vector3 ComputeLocalScaleForWorldUnit(Transform parent, float desiredWorldScale)
        {
            var ls = parent != null ? parent.lossyScale : Vector3.one;
            return new Vector3(
                desiredWorldScale / Mathf.Max(0.01f, Mathf.Abs(ls.x)),
                desiredWorldScale / Mathf.Max(0.01f, Mathf.Abs(ls.y)),
                desiredWorldScale / Mathf.Max(0.01f, Mathf.Abs(ls.z)));
        }

        private static void SeatRootOnGround(Transform root, float hoverOffset)
        {
            var pos = root.position;
            var origin = new Vector3(pos.x, pos.y + 4.0f, pos.z);
            var hits = Physics.RaycastAll(origin, Vector3.down, 12.0f, 1 << 0, QueryTriggerInteraction.Ignore);
            var bestDist = float.PositiveInfinity;
            var bestY = float.NaN;
            for (var i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.normal.y < 0.65f) continue;
                if (h.collider.transform == root || h.collider.transform.IsChildOf(root)) continue;
                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    bestY = h.point.y;
                }
            }
            if (!float.IsNaN(bestY))
            {
                root.position = new Vector3(pos.x, bestY + hoverOffset, pos.z);
            }
        }

        private static void PurgeLegacyEnemyVisuals(Transform root)
        {
            var toDestroy = new List<GameObject>();
            var all = root.GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < all.Length; i++)
            {
                var t = all[i];
                if (t == null || t == root) continue;
                var n = t.name;
                if (n == "ART_MeshyEnemyVisual"
                    || n == "ART_MeshyBossVisual"
                    || n == "ART_CraftEnemyVisual"
                    || n == "ART_CraftBossVisual"
                    || n == "ART_EnemyFaceTell"
                    || n.Contains("RainbowKingdomSpider")
                    || n.Contains("ScrapMite_Rigged")
                    || n.Contains("ChromaticRegent")
                    || n.Contains("ScrapFloater_URP")
                    || n.Contains("ScrapRoller_URP")
                    || n.Contains("ScrapStormSentinel_URP"))
                {
                    toDestroy.Add(t.gameObject);
                }
            }

            for (var i = 0; i < toDestroy.Count; i++)
            {
                if (toDestroy[i] != null)
                {
                    Object.DestroyImmediate(toDestroy[i]);
                }
            }
        }

        private static void DisableLegacyChildren(Transform root, params string[] prefixes)
        {
            var all = root.GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < all.Length; i++)
            {
                var child = all[i];
                if (child == null || child == root) continue;
                for (var p = 0; p < prefixes.Length; p++)
                {
                    if (child.name.StartsWith(prefixes[p], System.StringComparison.Ordinal))
                    {
                        child.gameObject.SetActive(false);
                        break;
                    }
                }
            }
        }

        private static bool IsUnderShowcase(Transform t)
        {
            while (t != null)
            {
                if (t.name.Contains("Showcase") || t.name.Contains("MeshyCritical")) return true;
                t = t.parent;
            }
            return false;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            var leaf = Path.GetFileName(folder);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
#endif
