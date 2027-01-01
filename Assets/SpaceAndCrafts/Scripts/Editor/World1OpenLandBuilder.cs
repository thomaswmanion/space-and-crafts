#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>
    /// Transforms World 1 (RainbowWorld_Arrival) from disconnected graybox slabs over water
    /// into a cohesive, sunlit World-of-Warcraft / Super Mario Odyssey continuous open-world
    /// peninsula with sculpted terrain, craft architecture, painterly PBR materials, and URP
    /// lighting + HDR ACES/Bloom post-processing.
    /// Preserves all gameplay anchors, quests, pickups, checkpoints, and smoke hooks.
    /// </summary>
    public static class World1OpenLandBuilder
    {
        private const string ScenePath = "Assets/SpaceAndCrafts/Scenes/RainbowWorld/RainbowWorld_Arrival.unity";
        private const string TexDir = "Assets/SpaceAndCrafts/Art/Environment/RainbowKingdom/Textures";
        private const string ModelDir = "Assets/SpaceAndCrafts/Art/Environment/RainbowKingdom/Models";
        private const string MatDir = "Assets/SpaceAndCrafts/Art/Environment/RainbowKingdom/Materials";
        private const string CreekWalkwayMeshAssetPath = ModelDir + "/Generated_World1_CreekCraftWalkway.asset";
        private const string CreekWalkwayGuardrailRootName = "ART_CreekBridge_Guardrails_Iter2290";
        private const string LandscapeCollisionMeshAssetPath = ModelDir + "/Generated_World1_OpenLandscape_Collision.asset";
        private const string GatewayBeaconMeshAssetPath = ModelDir + "/Generated_World1_GatewayBeaconCrystal.asset";
        private const string VolumeProfilePath = "Assets/Settings/World1_Arrival_VolumeProfile.asset";

        private const string TreePrefabPath = "Assets/SpaceAndCrafts/Art/Commissioned/Environments/RainbowCraftTree_URP.prefab";
        private const string TreeOptFbxPath = ModelDir + "/World1_CraftTree_Opt.fbx";
        private const string TreeUrpMatPath = "Assets/SpaceAndCrafts/Art/Commissioned/Environments/RainbowCraftTree/RainbowCraftTree_URP.mat";
        private const string RockPrefabPath = "Assets/SpaceAndCrafts/Art/Commissioned/Environments/ScrapRockCluster_URP.prefab";
        private const string RockOptFbxPath = ModelDir + "/World1_Boulder_Opt.fbx";
        private const string RockUrpMatPath = "Assets/SpaceAndCrafts/Art/Commissioned/Environments/ScrapRockCluster/ScrapRockCluster_URP.mat";
        private const string GatewayPrefabPath = "Assets/SpaceAndCrafts/Art/Commissioned/Landmarks/RainbowGateway_URP.prefab";
        private const string CliffLedgeFbxPath = "Assets/SpaceAndCrafts/Art/Commissioned/Environments/MeshySpenddown/FjordKit_Iter1842/Fjord_Cliff_Ledge_Module_Iter1842.fbx";
        private const string CliffOptFbxPath = ModelDir + "/World1_CliffButtress_Opt.fbx";
        private const string CliffLedgeMatPath = "Assets/SpaceAndCrafts/Art/Commissioned/Environments/MeshySpenddown/FjordKit_Iter1842/Mat_FjordCliffLedge_Cool_Iter2153.mat";

        private const string OpenLandRootName = "World1_OpenLandRoot";
        private const string CreekWalkwayName = "World1_CreekCraftWalkway";
        private const string OptionalCraftStepCourseRootName = "World1_OptionalCraftStepCourse";
        private const string RainbowGooDefinitionPath = "Assets/SpaceAndCrafts/ScriptableObjects/Collectibles/material_rainbow_goo.asset";
        private const float OptionalCourseGooLocalY = 0.65f;
        private const float OptionalCourseGooBobAmplitude = 0.05f;
        internal const int OptionalCraftStepDeckCount = 5;
        internal const float OptionalCourseGooContactRadius = 0.58f;
        private static Transform _openLandscapeTransform;

        [MenuItem("Space & Crafts/Build World 1 Open Land (Rainbow Kingdom) %#b")]
        public static void ApplyToSavedArrival()
        {
            ConfigureImportedAssets();
            var materials = BuildCohesiveMaterials();
            var volumeProfile = CreateOrUpdateVolumeProfile();

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                throw new InvalidOperationException($"Failed to open {ScenePath}");
            }

            // Reauthor the required craft-before-Gulch quest while preserving the
            // land route as the safe alternative to the optional Boing launch.
            ArrivalOdysseyBootstrap.EnsureArrivalQuestData();
            ArrivalOdysseyBootstrap.EnsureArrivalLandFirstBoingInteractions();

            // Validate the landmark dependency before destroying the previous generated
            // root. The later placement guard remains as defense in depth.
            ValidateRequiredGatewayInputs();

            // Rebuild idempotently while preserving any ScrapDoomOrb enemy that may have been parented under oldRoot
            var oldRoot = GameObject.Find(OpenLandRootName);
            if (oldRoot != null)
            {
                var existingOrbs = oldRoot.GetComponentsInChildren<SpaceAndCrafts.AI.ScrapDoomOrb>(true);
                for (var i = 0; i < existingOrbs.Length; i++)
                {
                    if (existingOrbs[i] != null && existingOrbs[i].transform != null)
                    {
                        existingOrbs[i].transform.SetParent(null, true);
                    }
                }
                UnityEngine.Object.DestroyImmediate(oldRoot);
            }

            var root = new GameObject(OpenLandRootName);
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            // 1. Sculpted continuous open-world peninsula terrain + collider
            var landscape = SpawnModel("World1_OpenLandscape", root.transform, Vector3.zero, Quaternion.identity, Vector3.one, materials, addMeshCollider: true, castShadows: false);
            if (landscape == null)
            {
                throw new InvalidOperationException("World1_OpenLandscape.fbx could not be loaded.");
            }
            _openLandscapeTransform = landscape.transform;

            // 2. Rainbow Creek sparkling stream ribbon
            var creek = SpawnModel("World1_CreekStreamRibbon", root.transform, Vector3.zero, Quaternion.identity, Vector3.one, materials, addMeshCollider: false, castShadows: false);
            if (creek != null)
            {
                creek.AddComponent<ArrivalFjordWaterAnimator>();
            }

            // 3. Sculpted handmade craft architecture (Workshop Arch, High Bluff Bridge, Secret Gazebo, Courtyard Ring, Paintfall Fountain)
            var archGroup = new GameObject("Architecture").transform;
            archGroup.SetParent(root.transform, false);

            var workshopArch = SpawnModel("World1_WorkshopCraftArch", archGroup,
                new Vector3(2f, 0.24f, 18.6f), Quaternion.identity, Vector3.one * 0.65f,
                materials, addMeshCollider: false, castShadows: true);
            // Keep this handmade landmark on the right edge of the arrival view
            // so the workshop approach and creek route remain open around Splat.
            if (workshopArch != null) AddCameraFadeProxy(workshopArch);
            var craftArchBridge = SpawnModel("World1_CraftArchBridge", archGroup, new Vector3(0f, 1.46f, 38.8f), Quaternion.identity, Vector3.one, materials, addMeshCollider: true, castShadows: true);
            // Preserve the bridge's gameplay collider while the camera fades its nearby mesh.
            if (craftArchBridge != null) AddCameraFadeProxy(craftArchBridge, separateProxyChild: true);
            BuildCreekCraftWalkway(archGroup, materials);
            var secretShrineGazebo = SpawnModel("World1_SecretShrineGazebo", archGroup,
                new Vector3(7.20f, 1.48f, 34.80f), Quaternion.Euler(0f, -24f, 0f),
                Vector3.one, materials, addMeshCollider: false, castShadows: true);
            // This tall side landmark sits directly behind Splat at the east edge
            // of the paved approach. Give only its renderers a camera-only fade
            // volume; keep the decorative root on its normal gameplay layer.
            if (secretShrineGazebo != null)
            {
                AddCameraFadeProxy(secretShrineGazebo, separateProxyChild: true);
            }
            var courtyardStoneRing = SpawnModel("World1_CourtyardStoneRing", archGroup, new Vector3(0f, 1.48f, 45.2f), Quaternion.identity, Vector3.one, materials, addMeshCollider: false, castShadows: true);
            if (courtyardStoneRing != null) AddCameraFadeProxy(courtyardStoneRing);
            // Keep the tall fountain clear of the launch-side camera corridor while
            // leaving it visible as a side landmark from the open Rainbow trail.
            var fountain = SpawnModel("World1_PaintfallFountain", archGroup, new Vector3(10f, 0.24f, 9.8f), Quaternion.Euler(0f, -20f, 0f), Vector3.one * 0.95f, materials, addMeshCollider: false, castShadows: true);
            if (fountain != null)
            {
                var life = fountain.AddComponent<MeshyPropLife>();
                life.ConfigureForArrival(fountain.transform);
            }

            // Sculpted stone pedestal ring around BuildSite so it feels anchored as a real workshop bench
            BuildWorkshopPlazaAccent(archGroup, materials);

            // 4. Disable obsolete floating graybox slabs, dark walls, and old showcase clutter
            DisableObsoleteGrayboxSlabs(materials);
            PolishCourtyardBackdropProps(materials);
            EnsureRainbowHubRouteBoard(materials);

            // The Gulch Boing ghost previews the optional shortcut before it is built.
            // It sits directly across the low-bank camera sightline, so give only its
            // renderers a camera-only trigger proxy. Keep the unlocker and eventual pad
            // root on their gameplay layer; BoingPadUnlocker already hides this ghost
            // when the invention is complete.
            var gulchBoingGhost = GameObject.Find("ART_GulchBoingGhost");
            if (gulchBoingGhost != null
                && gulchBoingGhost.transform.Find("ART_GulchBoingGhost_CameraFadeProxy") == null)
            {
                AddCameraFadeProxy(gulchBoingGhost, separateProxyChild: true);
            }

            // 5. Place commissioned Rainbow Gateway (hero primary + 3 grounded fjord sea-stack distant gateways)
            PlaceHeroAndDistantGateways(root.transform);

            // 6. Place commissioned RainbowCraftTree groves, ScrapRockCluster boulders, and Fjord Cliff buttresses
            PlaceTreesAndRocks(root.transform);

            // 7. Place storybook trail lanterns, overlook rail fences with bunting, and cheerful wildflower patches
            PlaceTrailDetailsAndFoliage(root.transform, materials);
            PlaceOnLandCraftContraptions(root.transform, materials);
            BuildOptionalCraftStepCourse(root.transform, materials);

            // 8. Cohesive Mario-Odyssey / sunlit fjord URP lighting, fog, camera HDR + Global Volume
            ConfigureLightingAndVolume(root.transform, volumeProfile);

            // 9. Ground-verify gameplay anchors (keep smoke coordinates cleanly seated on terrain)
            Physics.SyncTransforms();
            VerifyAndSeatGameplayAnchors();
            Physics.SyncTransforms();
            VerifyMainWalkableRoute();
            VerifyWalkableSideBranchesAndRecovery();
            VerifyOptionalCraftStepCourse();
            VerifyBossCourtyardLandingArea();
            VerifyRattleRecoveryReturnArrows(landscape.transform);

            EditorSceneManager.MarkSceneDirty(scene);
            var saved = EditorSceneManager.SaveScene(scene);
            if (!saved)
            {
                throw new InvalidOperationException($"Failed to save Arrival scene: {ScenePath}");
            }

            // The optional Doom Orb is parented under the generated land root. Rebuilding
            // that root removes its actor, so reinstall the authored craft roster after the
            // new terrain and gameplay anchors have been saved.
            CraftEnemiesSceneInstaller.InstallAll();

            AssetDatabase.SaveAssets();
            Debug.Log("[World1OpenLandBuilder] Open-world Rainbow Kingdom peninsula applied and saved.");
        }

        public static void ApplyToSavedArrivalBatch()
        {
            try
            {
                ApplyToSavedArrival();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[World1OpenLandBuilder] FAILED: {ex}");
                EditorApplication.Exit(1);
            }
        }

        private static void ConfigureImportedAssets()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // Ensure Normal maps are imported as NormalMap and Albedos as sRGB Repeat with aniso
            var texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir });
            foreach (var guid in texGuids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                var dirty = false;
                var isNormal = path.EndsWith("_Normal.png", StringComparison.OrdinalIgnoreCase);
                if (isNormal && importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    dirty = true;
                }
                else if (!isNormal && importer.textureType != TextureImporterType.Default)
                {
                    importer.textureType = TextureImporterType.Default;
                    dirty = true;
                }

                if (importer.wrapMode != TextureWrapMode.Repeat)
                {
                    importer.wrapMode = TextureWrapMode.Repeat;
                    dirty = true;
                }

                if (importer.anisoLevel < 4)
                {
                    importer.anisoLevel = 4;
                    dirty = true;
                }

                if (dirty)
                {
                    importer.SaveAndReimport();
                }
            }

            // Ensure landscape & bridge FBXs are readable for reliable MeshCollider baking
            foreach (var modelName in new[] { "World1_OpenLandscape.fbx", "World1_CraftArchBridge.fbx" })
            {
                var path = $"{ModelDir}/{modelName}";
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer != null && !importer.isReadable)
                {
                    importer.isReadable = true;
                    importer.SaveAndReimport();
                }
            }
        }

        private static Dictionary<string, Material> BuildCohesiveMaterials()
        {
            EnsureFolder(MatDir);
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

            Material MakeUrpMat(string matName, Color tint, float smoothness, float metallic,
                string albedoFile = null, string normalFile = null, float bumpScale = 0.85f,
                Vector2? tiling = null, Color? emission = null)
            {
                var path = $"{MatDir}/{matName}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(urpLit) { name = matName };
                    AssetDatabase.CreateAsset(mat, path);
                }
                else if (mat.shader != urpLit)
                {
                    mat.shader = urpLit;
                }

                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

                if (!string.IsNullOrEmpty(albedoFile))
                {
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{albedoFile}");
                    if (tex != null)
                    {
                        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                        if (tiling.HasValue)
                        {
                            if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", tiling.Value);
                            mat.mainTextureScale = tiling.Value;
                        }
                    }
                }

                if (!string.IsNullOrEmpty(normalFile))
                {
                    var norm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{normalFile}");
                    if (norm != null && mat.HasProperty("_BumpMap"))
                    {
                        mat.EnableKeyword("_NORMALMAP");
                        mat.SetTexture("_BumpMap", norm);
                        if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
                    }
                }

                if (emission.HasValue && mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", emission.Value);
                }
                else if (mat.HasProperty("_EmissionColor"))
                {
                    mat.DisableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", Color.black);
                }

                EditorUtility.SetDirty(mat);
                map[matName] = mat;
                return mat;
            }

            // Primary landscape biomes
            MakeUrpMat("World1_MeadowGrass", new Color(0.96f, 1.00f, 0.94f, 1f), 0.12f, 0.0f,
                "RainbowMeadow_Grass_Albedo.png", "RainbowMeadow_Grass_Normal.png", 0.65f, new Vector2(1.2f, 1.2f));
            MakeUrpMat("World1_CobbleTrail", new Color(1.00f, 0.98f, 0.94f, 1f), 0.22f, 0.02f,
                "RainbowTrail_Cobble_Albedo.png", "RainbowTrail_Cobble_Normal.png", 0.95f, new Vector2(1.8f, 1.8f));
            // Keep the landscape route legible without letting its dark seams dominate Splat
            // and nearby craft pickups. The creek walkway retains the original higher-contrast mat.
            MakeUrpMat("World1_OpenLandTrail", new Color(1.00f, 0.98f, 0.94f, 1f), 0.16f, 0.0f,
                "RainbowTrail_Cobble_Albedo_Soft.png", null, 0.55f, new Vector2(1.8f, 1.8f));
            MakeUrpMat("World1_CliffSlate", new Color(0.90f, 0.95f, 1.00f, 1f), 0.16f, 0.03f,
                "RainbowCliff_Slate_Albedo.png", "RainbowCliff_Slate_Normal.png", 1.15f, new Vector2(1.0f, 1.0f));
            MakeUrpMat("World1_CourtyardStone", new Color(0.98f, 0.96f, 1.02f, 1f), 0.28f, 0.04f,
                "RainbowCourtyard_Stone_Albedo.png", "RainbowCourtyard_Stone_Normal.png", 0.80f, new Vector2(1.4f, 1.4f));
            MakeUrpMat("World1_CoveSand", new Color(0.98f, 0.96f, 0.92f, 1f), 0.18f, 0.0f,
                "RainbowCove_Sand_Albedo.png", null, 0.5f, new Vector2(1.6f, 1.6f));
            MakeUrpMat("World1_CraftTimber", new Color(1.00f, 0.95f, 0.90f, 1f), 0.24f, 0.02f,
                "RainbowCraft_Timber_Albedo.png", "RainbowCraft_Timber_Normal.png", 0.85f, new Vector2(1.2f, 1.2f));

            // Sparkling Rainbow Creek water
            var waterMat = MakeUrpMat("World1_CreekWater", new Color(0.28f, 0.84f, 0.96f, 1f), 0.82f, 0.06f,
                emission: new Color(0.06f, 0.28f, 0.36f, 1f));
            var creekTex = Resources.Load<Texture2D>("Environment/ArrivalFjordWaterCalmV2");
            if (creekTex != null && waterMat.HasProperty("_BaseMap"))
            {
                waterMat.SetTexture("_BaseMap", creekTex);
                waterMat.SetTextureScale("_BaseMap", new Vector2(3f, 1.5f));
            }

            // Handmade craft bunting, lantern glow, flowers, and paintfall
            MakeUrpMat("World1_BuntingRed", new Color(0.96f, 0.30f, 0.40f, 1f), 0.36f, 0.02f);
            MakeUrpMat("World1_BuntingGold", new Color(1.00f, 0.82f, 0.22f, 1f), 0.42f, 0.08f, emission: new Color(0.32f, 0.22f, 0.04f, 1f));
            MakeUrpMat("World1_BuntingAqua", new Color(0.24f, 0.86f, 0.90f, 1f), 0.40f, 0.04f);
            MakeUrpMat("World1_BuntingViolet", new Color(0.62f, 0.40f, 0.96f, 1f), 0.38f, 0.04f);
            MakeUrpMat("World1_LanternGlow", new Color(1.00f, 0.94f, 0.72f, 1f), 0.75f, 0.05f, emission: new Color(2.4f, 1.85f, 0.82f, 1f));

            MakeUrpMat("World1_FlowerStem", new Color(0.25f, 0.64f, 0.30f, 1f), 0.16f, 0.0f);
            MakeUrpMat("World1_FlowerCoral", new Color(1.00f, 0.42f, 0.56f, 1f), 0.35f, 0.0f);
            MakeUrpMat("World1_FlowerGold", new Color(1.00f, 0.88f, 0.24f, 1f), 0.38f, 0.0f);
            MakeUrpMat("World1_FlowerSky", new Color(0.38f, 0.82f, 1.00f, 1f), 0.35f, 0.0f);
            MakeUrpMat("World1_FlowerLavender", new Color(0.78f, 0.54f, 0.98f, 1f), 0.35f, 0.0f);

            MakeUrpMat("World1_PaintPink", new Color(1.00f, 0.36f, 0.70f, 1f), 0.78f, 0.05f, emission: new Color(0.95f, 0.24f, 0.60f, 1f));
            MakeUrpMat("World1_PaintAqua", new Color(0.24f, 0.90f, 0.98f, 1f), 0.78f, 0.05f, emission: new Color(0.18f, 0.78f, 0.92f, 1f));
            MakeUrpMat("World1_PaintGold", new Color(1.00f, 0.84f, 0.24f, 1f), 0.78f, 0.08f, emission: new Color(0.90f, 0.68f, 0.15f, 1f));

            // Smooth vertex-color 5-biome URP splat material (eliminates stair-stepped cliff/trail edges!)
            var splatShader = Shader.Find("SpaceAndCrafts/World1TerrainSplat") ?? urpLit;
            var splatPath = $"{MatDir}/World1_TerrainSplat.mat";
            var splatMat = AssetDatabase.LoadAssetAtPath<Material>(splatPath);
            if (splatMat == null)
            {
                splatMat = new Material(splatShader) { name = "World1_TerrainSplat" };
                AssetDatabase.CreateAsset(splatMat, splatPath);
            }
            else if (splatMat.shader != splatShader)
            {
                splatMat.shader = splatShader;
            }
            var grassTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowMeadow_Grass_Albedo.png");
            var grassNorm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowMeadow_Grass_Normal.png");
            var trailTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowTrail_Cobble_Albedo_Soft.png")
                ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowTrail_Cobble_Albedo.png");
            var trailNorm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowTrail_Cobble_Normal.png");
            var cliffTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowCliff_Slate_Albedo.png");
            var cliffNorm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowCliff_Slate_Normal.png");
            var courtTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowCourtyard_Stone_Albedo.png");
            var courtNorm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowCourtyard_Stone_Normal.png");
            var sandTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowCove_Sand_Albedo.png");
            if (splatMat.HasProperty("_GrassMap") && grassTex != null) splatMat.SetTexture("_GrassMap", grassTex);
            if (splatMat.HasProperty("_GrassNormal") && grassNorm != null) splatMat.SetTexture("_GrassNormal", grassNorm);
            if (splatMat.HasProperty("_TrailMap") && trailTex != null) splatMat.SetTexture("_TrailMap", trailTex);
            if (splatMat.HasProperty("_TrailNormal") && trailNorm != null) splatMat.SetTexture("_TrailNormal", trailNorm);
            if (splatMat.HasProperty("_CliffMap") && cliffTex != null) splatMat.SetTexture("_CliffMap", cliffTex);
            if (splatMat.HasProperty("_CliffNormal") && cliffNorm != null) splatMat.SetTexture("_CliffNormal", cliffNorm);
            if (splatMat.HasProperty("_CourtyardMap") && courtTex != null) splatMat.SetTexture("_CourtyardMap", courtTex);
            if (splatMat.HasProperty("_CourtyardNormal") && courtNorm != null) splatMat.SetTexture("_CourtyardNormal", courtNorm);
            if (splatMat.HasProperty("_SandMap") && sandTex != null) splatMat.SetTexture("_SandMap", sandTex);
            EditorUtility.SetDirty(splatMat);
            map["World1_TerrainSplat"] = splatMat;

            return map;
        }

        private static VolumeProfile CreateOrUpdateVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            T GetOrAdd<T>() where T : VolumeComponent
            {
                if (profile.TryGet<T>(out var existing))
                {
                    existing.active = true;
                    return existing;
                }

                var comp = profile.Add<T>(overrides: true);
                AssetDatabase.AddObjectToAsset(comp, profile);
                return comp;
            }

            var tonemapping = GetOrAdd<Tonemapping>();
            tonemapping.mode.overrideState = true;
            tonemapping.mode.value = TonemappingMode.ACES;

            var bloom = GetOrAdd<Bloom>();
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.05f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.32f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.65f;

            var colorAdj = GetOrAdd<ColorAdjustments>();
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.12f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 8f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 8f;

            var whiteBal = GetOrAdd<WhiteBalance>();
            whiteBal.temperature.overrideState = true;
            whiteBal.temperature.value = 4f;
            whiteBal.tint.overrideState = true;
            whiteBal.tint.value = 2f;

            var vignette = GetOrAdd<Vignette>();
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.16f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.45f;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static GameObject SpawnModel(string modelBaseName, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale,
            Dictionary<string, Material> materials, bool addMeshCollider, bool castShadows)
        {
            var path = $"{ModelDir}/{modelBaseName}.fbx";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning($"[World1OpenLandBuilder] Missing model: {path}");
                return null;
            }

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            // FBX model instances reject runtime component overrides on imported renderer nodes.
            // This builder owns the scene instance, so unpack it before assigning scene-specific
            // MeshColliders; the source model asset remains untouched.
            if (PrefabUtility.IsPartOfPrefabInstance(inst))
            {
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }
            inst.name = modelBaseName;
            inst.transform.SetParent(parent, false);
            inst.transform.SetPositionAndRotation(pos, rot);
            inst.transform.localScale = scale;

            foreach (var rend in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (rend == null) continue;
                var srcMats = rend.sharedMaterials;
                var newMats = new Material[srcMats.Length];
                for (var i = 0; i < srcMats.Length; i++)
                {
                    var slotName = srcMats[i] != null ? srcMats[i].name : string.Empty;
                    if (modelBaseName == "World1_OpenLandscape"
                        && slotName.Equals("World1_CobbleTrail", StringComparison.OrdinalIgnoreCase))
                    {
                        newMats[i] = materials["World1_OpenLandTrail"];
                        continue;
                    }

                    if (materials.TryGetValue(slotName, out var replacement))
                    {
                        newMats[i] = replacement;
                    }
                    else
                    {
                        // Match prefix if Unity appended " (Instance)" or suffix
                        Material matched = null;
                        foreach (var kv in materials)
                        {
                            if (slotName.StartsWith(kv.Key, StringComparison.OrdinalIgnoreCase))
                            {
                                matched = kv.Value;
                                break;
                            }
                        }

                        newMats[i] = matched != null ? matched : (srcMats[i] ?? materials["World1_CourtyardStone"]);
                    }
                }

                rend.sharedMaterials = newMats;
                rend.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                rend.receiveShadows = true;

                if (addMeshCollider)
                {
                    var mf = rend.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        if (PrefabUtility.IsPartOfPrefabInstance(rend.gameObject))
                        {
                            throw new InvalidOperationException(
                                $"Cannot attach a scene collider while '{rend.gameObject.name}' in '{modelBaseName}' remains a prefab instance.");
                        }
                        var mc = rend.GetComponent<MeshCollider>();
                        if (mc == null) mc = rend.gameObject.AddComponent<MeshCollider>();
                        if (mc == null) mc = rend.GetComponent<MeshCollider>();
                        if (mc == null)
                        {
                            throw new InvalidOperationException(
                                $"Cannot attach a MeshCollider to imported mesh '{rend.gameObject.name}' in '{modelBaseName}'.");
                        }
                        mc.convex = false;
                        var meshForRenderAndCollision = modelBaseName == "World1_OpenLandscape"
                            ? CreateUpwardFacingLandscapeMesh(mf.sharedMesh)
                            : mf.sharedMesh;
                        if (modelBaseName == "World1_OpenLandscape")
                        {
                            // The source FBX's terrain faces are wound downward. The collision
                            // copy already corrected that winding, but leaving the MeshFilter on
                            // the FBX made Unity cull the walkable surface from above and reveal
                            // the fjord water below. Render and collide against the same corrected
                            // mesh so the visible land and the playable support agree.
                            mf.sharedMesh = meshForRenderAndCollision;
                        }
                        mc.sharedMesh = meshForRenderAndCollision;
                    }
                }
            }

            return inst;
        }

        private static Mesh CreateUpwardFacingLandscapeMesh(Mesh source)
        {
            // The authored landscape FBX has every quad wound downward. Reverse its triangles
            // and normals in a persistent scene mesh so the surface renders from above and
            // player contacts/raycasts agree with the rendered terrain.
            var collisionMesh = AssetDatabase.LoadAssetAtPath<Mesh>(LandscapeCollisionMeshAssetPath);
            if (collisionMesh == null)
            {
                collisionMesh = new Mesh { name = "World1_OpenLandscape_Collision" };
                AssetDatabase.CreateAsset(collisionMesh, LandscapeCollisionMeshAssetPath);
            }

            collisionMesh.Clear();
            collisionMesh.indexFormat = source.indexFormat;
            collisionMesh.vertices = source.vertices;
            collisionMesh.uv = source.uv;
            collisionMesh.uv2 = source.uv2;
            collisionMesh.uv3 = source.uv3;
            collisionMesh.uv4 = source.uv4;
            collisionMesh.colors = source.colors;
            collisionMesh.tangents = source.tangents;
            collisionMesh.subMeshCount = source.subMeshCount;
            for (var subMesh = 0; subMesh < source.subMeshCount; subMesh++)
            {
                var triangles = source.GetTriangles(subMesh);
                for (var i = 0; i + 2 < triangles.Length; i += 3)
                {
                    var swap = triangles[i + 1];
                    triangles[i + 1] = triangles[i + 2];
                    triangles[i + 2] = swap;
                }
                collisionMesh.SetTriangles(triangles, subMesh, false);
            }
            var normals = source.normals;
            if (normals != null && normals.Length == source.vertexCount)
            {
                for (var i = 0; i < normals.Length; i++) normals[i] = -normals[i];
                collisionMesh.normals = normals;
            }
            else
            {
                collisionMesh.RecalculateNormals();
            }
            var tangents = collisionMesh.tangents;
            if (tangents != null && tangents.Length == source.vertexCount)
            {
                for (var i = 0; i < tangents.Length; i++) tangents[i].w = -tangents[i].w;
                collisionMesh.tangents = tangents;
            }
            collisionMesh.RecalculateBounds();
            EditorUtility.SetDirty(collisionMesh);
            return collisionMesh;
        }

        private static void BuildWorkshopPlazaAccent(Transform parent, Dictionary<string, Material> materials)
        {
            var site = UnityEngine.Object.FindAnyObjectByType<BuildSite>();
            if (site == null) return;

            var pos = site.transform.position;
            var ring = OrganicMeshFactory.CreateMeshObject(
                "World1_BuildSiteStoneRing",
                OrganicMeshFactory.Torus(1.45f, 0.14f, 32, 12),
                parent,
                new Vector3(pos.x, 0.28f, pos.z),
                Vector3.one,
                materials["World1_CourtyardStone"]);
            var rend = ring.GetComponent<MeshRenderer>();
            if (rend != null)
            {
                rend.shadowCastingMode = ShadowCastingMode.On;
                rend.receiveShadows = true;
            }
        }

        private static void BuildCreekCraftWalkway(Transform parent, Dictionary<string, Material> materials)
        {
            const float startZ = 29.5f;
            const float endZ = 36.8f;
            // Give the basin crossing the same generous feel as the approach trail:
            // a 7.6 m grounded craft deck leaves room to steer around enemies and
            // collectibles without brushing the creek edge.
            const float halfWidth = 3.8f;
            const int widthSegments = 15;
            const int approachSegments = 4;
            const int lengthSegments = 14 + 2 * approachSegments;
            const float approachLength = 2f;
            const float deckLift = 0.025f;
            const float deckThickness = 0.18f;
            const float maxBankCrossStep = 0.65f;

            // The offline mesh study shows a deep, steep valley from roughly z=31.5–35.5.
            // Sample both banks through the landscape collider before constructing the bridge;
            // if the authored terrain cannot supply those samples, abort rather than inventing
            // a fallback height that could leave the walkway floating.
            Physics.SyncTransforms();
            var startBank = new float[widthSegments + 1];
            var endBank = new float[widthSegments + 1];
            for (var column = 0; column <= widthSegments; column++)
            {
                var x = Mathf.Lerp(-halfWidth, halfWidth, column / (float)widthSegments);
                if (!TrySampleLandscapeY(x, startZ, out startBank[column]))
                {
                    throw new InvalidOperationException(
                        $"Cannot build {CreekWalkwayName}: the World1_OpenLandscape collider did not support the west bank at ({x:F2}, {startZ:F2}). " +
                        "Repair the landscape collider/winding before generating a bridge; no fallback height was used.");
                }
                if (!TrySampleLandscapeY(x, endZ, out endBank[column]))
                {
                    throw new InvalidOperationException(
                        $"Cannot build {CreekWalkwayName}: the World1_OpenLandscape collider did not support the east bank at ({x:F2}, {endZ:F2}). " +
                        "Repair the landscape collider/winding before generating a bridge; no fallback height was used.");
                }

                if (column > 0)
                {
                    if (Mathf.Abs(startBank[column] - startBank[column - 1]) > maxBankCrossStep)
                    {
                        throw new InvalidOperationException(
                            $"Cannot ground {CreekWalkwayName}: west-bank support changes by more than {maxBankCrossStep:F2} m across the sampled width.");
                    }
                    if (Mathf.Abs(endBank[column] - endBank[column - 1]) > maxBankCrossStep)
                    {
                        throw new InvalidOperationException(
                            $"Cannot ground {CreekWalkwayName}: east-bank support changes by more than {maxBankCrossStep:F2} m across the sampled width.");
                    }
                }
            }

            var columns = widthSegments + 1;
            var rows = lengthSegments + 1;
            var surfaceVertexCount = columns * rows;
            var vertices = new Vector3[surfaceVertexCount * 2];
            var uvs = new Vector2[surfaceVertexCount * 2];
            for (var row = 0; row < rows; row++)
            {
                var along = row / (float)lengthSegments;
                var z = row < approachSegments
                    ? Mathf.Lerp(startZ - approachLength, startZ, row / (float)approachSegments)
                    : row > lengthSegments - approachSegments
                        ? Mathf.Lerp(endZ, endZ + approachLength,
                            (row - (lengthSegments - approachSegments)) / (float)approachSegments)
                        : Mathf.Lerp(startZ, endZ, (row - approachSegments) / 14f);
                for (var column = 0; column < columns; column++)
                {
                    var across = column / (float)widthSegments;
                    var x = Mathf.Lerp(-halfWidth, halfWidth, across);
                    var deckAlong = Mathf.Clamp01((z - startZ) / (endZ - startZ));
                    var bankY = Mathf.Lerp(startBank[column], endBank[column], deckAlong);
                    // Extend both caps onto the sampled terrain so a grounded player
                    // can walk onto the deck without climbing its vertical lip.
                    if (z < startZ || z > endZ)
                    {
                        if (!TrySampleLandscapeY(x, z, out var terrainY))
                            throw new InvalidOperationException($"Cannot ground {CreekWalkwayName} approach at ({x:F2}, {z:F2}).");
                        var distanceFromBank = z < startZ ? startZ - z : z - endZ;
                        var blend = Mathf.SmoothStep(0f, 1f, distanceFromBank / approachLength);
                        bankY = Mathf.Lerp(bankY, terrainY, blend);
                    }
                    var topIndex = row * columns + column;
                    vertices[topIndex] = new Vector3(x, bankY + deckLift, z);
                    vertices[surfaceVertexCount + topIndex] = new Vector3(x, bankY + deckLift - deckThickness, z);
                    // World-scale planar UVs so plank grain & seams read crisply instead of flat cream!
                    var uv = new Vector2(across * 1.4f, along * 2.4f);
                    uvs[topIndex] = uv;
                    uvs[surfaceVertexCount + topIndex] = uv;
                }
            }

            var triangles = new List<int>(lengthSegments * widthSegments * 12 + widthSegments * 12 + lengthSegments * 12);
            for (var row = 0; row < lengthSegments; row++)
            {
                for (var column = 0; column < widthSegments; column++)
                {
                    var a = row * columns + column;
                    var b = a + 1;
                    var c = a + columns;
                    var d = c + 1;
                    // Increasing z crossed with increasing x gives upward-facing top triangles.
                    triangles.Add(a); triangles.Add(c); triangles.Add(b);
                    triangles.Add(b); triangles.Add(c); triangles.Add(d);

                    var bottom = surfaceVertexCount;
                    triangles.Add(bottom + a); triangles.Add(bottom + b); triangles.Add(bottom + c);
                    triangles.Add(bottom + b); triangles.Add(bottom + d); triangles.Add(bottom + c);
                }
            }

            void AddSide(int topA, int topB)
            {
                var bottom = surfaceVertexCount;
                triangles.Add(topA); triangles.Add(bottom + topA); triangles.Add(topB);
                triangles.Add(topB); triangles.Add(bottom + topA); triangles.Add(bottom + topB);
            }

            for (var column = 0; column < widthSegments; column++)
            {
                // The start cap faces toward -Z and the end cap faces toward +Z.
                // AddSide's winding faces +Z when its edge runs +X, so reverse the
                // start edge and keep the end edge running +X.
                AddSide(column + 1, column);
                AddSide(lengthSegments * columns + column, lengthSegments * columns + column + 1);
            }
            for (var row = 0; row < lengthSegments; row++)
            {
                AddSide(row * columns, (row + 1) * columns);
                AddSide((row + 1) * columns + widthSegments, row * columns + widthSegments);
            }

            var walkway = new GameObject(CreekWalkwayName);
            walkway.transform.SetParent(parent, false);
            walkway.transform.localPosition = Vector3.zero;
            walkway.transform.localRotation = Quaternion.identity;
            walkway.transform.localScale = Vector3.one;
            // Keep Unity's serialized object name aligned with the asset filename so
            // saving the regenerated Arrival scene does not emit a name-mismatch warning.
            var generatedMesh = new Mesh { name = "Generated_World1_CreekCraftWalkway" };
            generatedMesh.vertices = vertices;
            generatedMesh.uv = uvs;
            generatedMesh.triangles = triangles.ToArray();
            generatedMesh.RecalculateNormals();
            generatedMesh.RecalculateBounds();

            // Keep the generated collision mesh as a normal project asset so the saved
            // scene never depends on a transient editor-only Mesh instance.
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(CreekWalkwayMeshAssetPath);
            if (mesh == null)
            {
                AssetDatabase.CreateAsset(generatedMesh, CreekWalkwayMeshAssetPath);
                mesh = generatedMesh;
            }
            else
            {
                EditorUtility.CopySerialized(generatedMesh, mesh);
                UnityEngine.Object.DestroyImmediate(generatedMesh);
                EditorUtility.SetDirty(mesh);
            }

            walkway.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = walkway.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials["World1_CraftTimber"];
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            var collider = walkway.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = false;
            walkway.AddComponent<CameraCastIgnore>();

            // Short, waist-low timber rails turn the broad bridge into an obvious
            // safe walking lane while preserving the open view over Rainbow Creek.
            BuildCreekWalkwayBuntingRails(walkway.transform.parent, collider, halfWidth,
                startZ, endZ, materials);

            // The bridge deck remains a solid walkable gameplay mesh, but its
            // thin renderer bounds also need the camera's trigger-only occlusion
            // proxy so a lower creek landing cannot leave the view pressed into it.
            AddCameraFadeMeshCellProxy(walkway, vertices, columns, rows, surfaceVertexCount);

            Debug.Log(
                $"[World1OpenLandBuilder] Created {CreekWalkwayName}: grounded banks z={startZ:F2} y=[{startBank.Min():F2},{startBank.Max():F2}] to z={endZ:F2} y=[{endBank.Min():F2},{endBank.Max():F2}], width={halfWidth * 2f:F2} m.");
        }

        private static void BuildCreekWalkwayBuntingRails(Transform parent, MeshCollider deck,
            float deckHalfWidth, float startZ, float endZ, Dictionary<string, Material> materials)
        {
            const float segmentLength = 2.42f;
            const float deckEdgeInset = 0.28f;
            var fencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}/World1_TrailFenceBunting.fbx");
            var fenceRenderer = fencePrefab != null ? fencePrefab.GetComponentInChildren<Renderer>(true) : null;
            if (fencePrefab == null || fenceRenderer == null)
                throw new InvalidOperationException("Existing World1_TrailFenceBunting model or renderer is missing.");

            var sourceBounds = fenceRenderer.localBounds;
            if (sourceBounds.size.x <= 0.1f || sourceBounds.size.y <= 0.1f)
                throw new InvalidOperationException($"Bunting fence source dimensions are invalid: {sourceBounds.size}.");

            var existing = parent.Find(CreekWalkwayGuardrailRootName);
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing.gameObject);

            var group = new GameObject(CreekWalkwayGuardrailRootName).transform;
            group.SetParent(parent, false);
            group.localPosition = Vector3.zero;
            group.localRotation = Quaternion.identity;
            group.localScale = Vector3.one;

            var span = endZ - startZ;
            var segmentCount = Mathf.CeilToInt(span / segmentLength);
            var step = span / segmentCount;
            var sideX = deckHalfWidth - deckEdgeInset;
            var made = 0;
            for (var sideIndex = -1; sideIndex <= 1; sideIndex += 2)
            {
                for (var index = 0; index < segmentCount; index++)
                {
                    var z0 = startZ + index * step;
                    var z1 = startZ + (index + 1) * step;
                    var z = (z0 + z1) * 0.5f;
                    var x = sideIndex * sideX;
                    if (!TrySampleCreekDeckY(deck, x, z0, out var y0)
                        || !TrySampleCreekDeckY(deck, x, z1, out var y1)
                        || !TrySampleCreekDeckY(deck, x, z, out var deckY))
                    {
                        throw new InvalidOperationException(
                            $"Creek deck did not support bunting rail {sideIndex}/{index} at x={x:F2}, z={z:F2}.");
                    }

                    var instance = SpawnModel("World1_TrailFenceBunting", group,
                        new Vector3(x, deckY, z), Quaternion.identity,
                        new Vector3(step / sourceBounds.size.x, 1f, 1f),
                        materials, addMeshCollider: false, castShadows: true);
                    if (instance == null)
                        throw new InvalidOperationException("Could not instantiate the existing bunting fence model.");
                    instance.name = $"ART_CreekBridge_BuntingRail_{(sideIndex < 0 ? "L" : "R")}_{index + 1:00}";

                    var direction = new Vector3(0f, y1 - y0, z1 - z0).normalized;
                    instance.transform.rotation = Quaternion.LookRotation(direction, Vector3.up)
                        * Quaternion.Euler(0f, -90f, 0f);
                    var renderer = instance.GetComponentInChildren<Renderer>(true);
                    if (renderer == null)
                        throw new InvalidOperationException($"Bunting rail '{instance.name}' lost its renderer during setup.");
                    instance.transform.position += Vector3.up * (deckY - renderer.bounds.min.y);

                    var barrier = instance.AddComponent<BoxCollider>();
                    barrier.center = sourceBounds.center;
                    barrier.size = new Vector3(sourceBounds.size.x,
                        Mathf.Max(0.82f, sourceBounds.size.y), Mathf.Max(0.30f, sourceBounds.size.z));
                    barrier.isTrigger = false;

                    var railBounds = barrier.bounds;
                    if (railBounds.min.x <= -deckHalfWidth + 0.05f
                        || railBounds.max.x >= deckHalfWidth - 0.05f)
                    {
                        throw new InvalidOperationException(
                            $"Rail '{instance.name}' transformed bounds {railBounds} exceed the widened {deckHalfWidth * 2f:F2} m deck.");
                    }

                    // Keep the camera-only trigger off the solid rail object. The
                    // camera occluder layer is excluded from player collision.
                    AddCameraFadeProxy(instance, separateProxyChild: true);
                    made++;
                }
            }

            if (made != segmentCount * 2)
                throw new InvalidOperationException($"Expected {segmentCount * 2} creek bunting rails, created {made}.");

            Debug.Log(
                $"[World1OpenLandBuilder] Created {made} grounded bunting rails on the widened {deckHalfWidth * 2f:F2} m creek deck.");
        }

        private static bool TrySampleCreekDeckY(MeshCollider deck, float x, float z, out float y)
        {
            var bounds = deck.bounds;
            var origin = new Vector3(x, bounds.max.y + 2f, z);
            if (deck.Raycast(new Ray(origin, Vector3.down), out var hit, bounds.size.y + 4f)
                && hit.normal.y >= 0.62f)
            {
                y = hit.point.y;
                return true;
            }

            y = 0f;
            return false;
        }

        private static void DisableObsoleteGrayboxSlabs(Dictionary<string, Material> materials)
        {
            var disableCompletely = new HashSet<string>(StringComparer.Ordinal)
            {
                "ART_ShelfFloor", "ART_GladeFloor", "ART_WorkshopFloor",
                "ART_GulchNear", "ART_GulchFar", "ART_TerraceFloor",
                "ART_NookFloor", "ART_SpurGround", "ART_CuriositySpur",
                "ART_NurseryA", "ART_NurseryB", "ART_NurseryC",
                "ART_VistaLedge", "ART_VistaRailL", "ART_VistaRailR",
                "ART_ArchLeft", "ART_ArchRight", "ART_ArchTopLeft", "ART_ArchTopRight",
                "ART_NookWallBack", "ART_NookWallL", "ART_NookWallR", "ART_NookPedestal",
                "ART_ArenaRingN", "ART_ArenaRingS", "ART_ArenaRingL", "ART_ArenaRingR",
                "ART_CosmicBackdrop", "ART_HorizonRibbon", "ART_AmbientHorizonPulse",
                "ART_PaintPool", "ART_UpwardPaintfall",
                "ART_Prop_ClayBits", "ART_Prop_PaintDrips", "ART_Prop_CardboardJunk",
                "ART_Prop_BoltPile", "ART_Prop_FoilScrap", "ART_EastOverlook",
                "ART_FjordLedgeModules_Iter2148",
                "ART_GatewayArchTube", "ART_GatewayPillarL", "ART_GatewayPillarR",
                "ART_GatewayKeystone", "ART_GatewayThreshold",
            };

            foreach (var tr in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (tr == null) continue;
                var n = tr.name;
                if (n.StartsWith("World1_", StringComparison.Ordinal)) continue;

                if (disableCompletely.Contains(n)
                    || n.StartsWith("ART_VistaStar_", StringComparison.Ordinal)
                    || n.StartsWith("ART_RainbowBead_", StringComparison.Ordinal)
                    || n.StartsWith("ART_NookStar_", StringComparison.Ordinal))
                {
                    foreach (var r in tr.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r != null) r.enabled = false;
                    }
                    foreach (var c in tr.GetComponentsInChildren<Collider>(true))
                    {
                        if (c != null) c.enabled = false;
                    }
                }
            }

            // Hide showcase prop aisle renderers/colliders cleanly
            var showcase = GameObject.Find("ART_MeshyCriticalShowcase");
            if (showcase != null)
            {
                foreach (var r in showcase.GetComponentsInChildren<Renderer>(true))
                    if (r != null) r.enabled = false;
                foreach (var c in showcase.GetComponentsInChildren<Collider>(true))
                    if (c != null) c.enabled = false;
                // The showcase is hidden, decorative source art. Its enemy
                // prototypes sit beside the Shelf spawn and must not get an AI
                // Update before ArrivalMeshyPathDress strips them at runtime.
                // Disable only showcase brains; route enemies remain active.
                foreach (var enemy in showcase.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (enemy == null) continue;
                    var ns = enemy.GetType().Namespace ?? string.Empty;
                    if (ns.StartsWith("SpaceAndCrafts.AI", StringComparison.Ordinal)
                        || ns.StartsWith("SpaceAndCrafts.Gameplay", StringComparison.Ordinal)
                        || enemy is CollectiblePickup)
                    {
                        enemy.enabled = false;
                    }
                }
            }

            // Keep TempArtBanner inactive (ArrivalSceneValidator uses FindObjectsInactive.Include!)
            foreach (var banner in UnityEngine.Object.FindObjectsByType<TempArtBanner>(FindObjectsInactive.Include))
            {
                if (banner != null)
                {
                    banner.gameObject.SetActive(false);
                }
            }

            // Refine ART_GatewayBeacon into a sleek glowing faceted crystal inside our hero Rainbow Gateway
            var beacon = GameObject.Find("ART_GatewayBeacon");
            if (beacon != null)
            {
                beacon.transform.position = new Vector3(0f, 6.2f, 49.5f);
                beacon.transform.rotation = Quaternion.identity;
                beacon.transform.localScale = Vector3.one;

                var generatedCrystal = OrganicMeshFactory.CrystalFacet(1.15f, 0.34f, 6);
                generatedCrystal.name = "Generated_World1_GatewayBeaconCrystal";
                var crystalAsset = AssetDatabase.LoadAssetAtPath<Mesh>(GatewayBeaconMeshAssetPath);
                if (crystalAsset == null)
                {
                    AssetDatabase.CreateAsset(generatedCrystal, GatewayBeaconMeshAssetPath);
                    crystalAsset = generatedCrystal;
                }
                else
                {
                    EditorUtility.CopySerialized(generatedCrystal, crystalAsset);
                    UnityEngine.Object.DestroyImmediate(generatedCrystal);
                    EditorUtility.SetDirty(crystalAsset);
                }

                var beaconFilter = beacon.GetComponent<MeshFilter>();
                if (beaconFilter != null) beaconFilter.sharedMesh = crystalAsset;
                var beaconRend = beacon.GetComponent<Renderer>();
                if (beaconRend != null)
                {
                    beaconRend.enabled = true;
                    beaconRend.shadowCastingMode = ShadowCastingMode.Off;
                    if (materials != null && materials.TryGetValue("World1_LanternGlow", out var glowMat) && glowMat != null)
                    {
                        beaconRend.sharedMaterial = glowMat;
                    }
                }
            }
        }

        private static void PolishCourtyardBackdropProps(Dictionary<string, Material> materials)
        {
            if (materials == null) return;
            materials.TryGetValue("World1_CourtyardStone", out var stoneMat);
            materials.TryGetValue("World1_CraftTimber", out var timberMat);
            materials.TryGetValue("World1_BuntingGold", out var goldMat);

            var courtyardProps = new[] { "RainbowGatehouse_CastleLandmark_Study", "RainbowScoutship_SmallCraft_Study" };
            for (var i = 0; i < courtyardProps.Length; i++)
            {
                var go = GameObject.Find(courtyardProps[i]);
                if (go == null) continue;

                // Ground cleanly onto the courtyard stone surface
                var pos = go.transform.position;
                if (TrySampleDecorGroundY(courtyardProps[i], pos.x, pos.z, out var groundY))
                {
                    go.transform.position = new Vector3(pos.x, groundY - 0.02f, pos.z);
                }

                // Replace any plain untextured cream/white study materials with handcrafted courtyard materials
                foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr == null) continue;
                    var shared = mr.sharedMaterial;
                    var isPlain = shared == null
                        || shared.name.StartsWith("Default", StringComparison.OrdinalIgnoreCase)
                        || (shared.HasProperty("_BaseMap") && shared.GetTexture("_BaseMap") == null
                            && shared.HasProperty("_MainTex") && shared.GetTexture("_MainTex") == null);
                    if (!isPlain) continue;

                    var n = mr.gameObject.name;
                    if (n.IndexOf("Timber", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Wood", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Post", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Door", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (timberMat != null) mr.sharedMaterial = timberMat;
                    }
                    else if (n.IndexOf("Trim", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Gold", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Crown", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (goldMat != null) mr.sharedMaterial = goldMat;
                    }
                    else if (stoneMat != null)
                    {
                        mr.sharedMaterial = stoneMat;
                    }
                }
            }
        }

        private static void EnsureRainbowHubRouteBoard(Dictionary<string, Material> materials)
        {
            var existing = UnityEngine.Object.FindAnyObjectByType<RainbowHubRouteBoard>(FindObjectsInactive.Include);
            if (existing != null)
            {
                existing.gameObject.SetActive(true);
                return;
            }

            var anchor = GameObject.Find("ART_RainbowStarRoadsBoardAnchor");
            if (anchor == null)
            {
                anchor = new GameObject("ART_RainbowStarRoadsBoardAnchor");
                var primaryAnchor = GameObject.Find("TEMP_ART_RainbowGateway_Primary");
                if (primaryAnchor != null)
                {
                    anchor.transform.SetParent(primaryAnchor.transform, false);
                }
                anchor.transform.position = new Vector3(4.2f, 1.50f, 48.0f);
                anchor.transform.rotation = Quaternion.Euler(0f, -18f, 0f);
                anchor.transform.localScale = Vector3.one;
            }

            var boardGo = anchor.transform.Find("ART_RainbowStarRoadsBoard")?.gameObject;
            if (boardGo == null)
            {
                boardGo = new GameObject("ART_RainbowStarRoadsBoard");
                boardGo.transform.SetParent(anchor.transform, false);
                boardGo.transform.localPosition = Vector3.zero;
                boardGo.transform.localRotation = Quaternion.identity;
                boardGo.transform.localScale = Vector3.one;
            }

            var col = boardGo.GetComponent<BoxCollider>();
            if (col == null) col = boardGo.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 1.0f, 0f);
            col.size = new Vector3(1.8f, 2.2f, 1.8f);

            var labelGo = boardGo.transform.Find("ART_RouteName")?.gameObject;
            if (labelGo == null)
            {
                labelGo = new GameObject("ART_RouteName");
                labelGo.transform.SetParent(boardGo.transform, false);
                labelGo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
                labelGo.transform.localRotation = Quaternion.identity;
                labelGo.transform.localScale = Vector3.one * 0.12f;
            }

            var tm = labelGo.GetComponent<TextMesh>();
            if (tm == null) tm = labelGo.AddComponent<TextMesh>();
            tm.alignment = TextAlignment.Center;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.fontSize = 36;
            tm.characterSize = 0.25f;

            var board = boardGo.GetComponent<RainbowHubRouteBoard>();
            if (board == null) board = boardGo.AddComponent<RainbowHubRouteBoard>();
            var so = new SerializedObject(board);
            var catalogProp = so.FindProperty("worldCatalog");
            if (catalogProp != null && catalogProp.objectReferenceValue == null)
            {
                var guids = AssetDatabase.FindAssets("t:WorldCatalog");
                if (guids != null && guids.Length > 0)
                {
                    var catPath = AssetDatabase.GUIDToAssetPath(guids[0]);
                    catalogProp.objectReferenceValue = AssetDatabase.LoadAssetAtPath<SpaceAndCrafts.Core.WorldCatalog>(catPath);
                }
            }
            var labelProp = so.FindProperty("destinationLabel");
            if (labelProp != null) labelProp.objectReferenceValue = tm;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(boardGo);
        }

        private static void PlaceHeroAndDistantGateways(Transform parent)
        {
            ValidateRequiredGatewayInputs();
            var gatewayPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GatewayPrefabPath);

            var group = new GameObject("Gateways").transform;
            group.SetParent(parent, false);

            // 1. Hero Primary Rainbow Gateway proudly framing the northern edge of Gateway Courtyard
            var primary = InstantiateCommissionedProp(gatewayPrefab, "World1_PrimaryRainbowGateway", group,
                new Vector3(0f, 1.50f, 49.5f), Quaternion.identity, targetSize: 9.2f, castShadows: true);
            if (primary == null)
            {
                throw new InvalidOperationException("Failed to instantiate the primary Rainbow Gateway landmark.");
            }
            // Keep ArrivalOpeningVista's lookTarget anchor aligned to the hero gateway.
            var primaryAnchor = GameObject.Find("TEMP_ART_RainbowGateway_Primary");
            primaryAnchor.transform.position = new Vector3(0f, 2.2f, 49.5f);

            // 2. Three Distant Dormant Rainbow Gateways grounded on the 3 sculpted fjord sea-stack islets!
            var isletSpecs = new[]
            {
                (name: "World1_DistantGateway_West", pos: new Vector3(-8.4f, 1.80f, 58.0f), yaw: 14f, size: 6.4f),
                (name: "World1_DistantGateway_East", pos: new Vector3(8.4f, 2.30f, 60.0f), yaw: -14f, size: 6.8f),
                (name: "World1_DistantGateway_North", pos: new Vector3(0.0f, 3.20f, 64.5f), yaw: 0f, size: 7.6f),
            };

            var revealRenderers = new List<Renderer>();
            foreach (var spec in isletSpecs)
            {
                var inst = InstantiateCommissionedProp(gatewayPrefab, spec.name, group,
                    spec.pos, Quaternion.Euler(0f, spec.yaw, 0f), targetSize: spec.size, castShadows: false);
                if (inst == null) continue;
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    if (r != null) revealRenderers.Add(r);
                }
            }

            // Update MultiGatewayReveal focus position & wire dormant renderers into GatewayRevealPresenter
            var multiReveal = GameObject.Find("TEMP_ART_MultiGatewayReveal");
            if (multiReveal != null)
            {
                multiReveal.transform.position = new Vector3(0f, 4.0f, 60.0f);
            }

            var presenter = UnityEngine.Object.FindAnyObjectByType<GatewayRevealPresenter>();
            if (presenter != null)
            {
                var so = new SerializedObject(presenter);
                var catalogProp = so.FindProperty("worldCatalog");
                if (catalogProp != null && catalogProp.objectReferenceValue == null)
                {
                    var catalogGuids = AssetDatabase.FindAssets("t:WorldCatalog");
                    if (catalogGuids != null && catalogGuids.Length > 0)
                    {
                        var catalogPath = AssetDatabase.GUIDToAssetPath(catalogGuids[0]);
                        catalogProp.objectReferenceValue = AssetDatabase.LoadAssetAtPath<SpaceAndCrafts.Core.WorldCatalog>(catalogPath);
                    }
                }
                var arr = so.FindProperty("dormantGatewayRenderers");
                if (arr != null && revealRenderers.Count > 0)
                {
                    arr.arraySize = revealRenderers.Count;
                    for (var i = 0; i < revealRenderers.Count; i++)
                    {
                        arr.GetArrayElementAtIndex(i).objectReferenceValue = revealRenderers[i];
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(presenter);
            }
        }

        private static void ValidateRequiredGatewayInputs()
        {
            var gatewayPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GatewayPrefabPath);
            if (gatewayPrefab == null)
            {
                throw new InvalidOperationException(
                    $"Required primary Rainbow Gateway prefab is missing: {GatewayPrefabPath}. " +
                    "The open-land route must end at a visible landmark; refusing to replace the current generated root.");
            }

            if (gatewayPrefab.GetComponentsInChildren<Renderer>(true).Length == 0)
            {
                throw new InvalidOperationException(
                    $"Required primary Rainbow Gateway prefab has no visible renderers: {GatewayPrefabPath}. " +
                    "Refusing to replace the current generated root.");
            }

            if (GameObject.Find("TEMP_ART_RainbowGateway_Primary") == null)
            {
                throw new InvalidOperationException(
                    "Required TEMP_ART_RainbowGateway_Primary focus anchor is missing. " +
                    "Refusing to replace the current generated root.");
            }
        }

        private static void PlaceTreesAndRocks(Transform parent)
        {
            var treePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TreeOptFbxPath)
                ?? AssetDatabase.LoadAssetAtPath<GameObject>(TreePrefabPath);
            var treeMat = AssetDatabase.LoadAssetAtPath<Material>(TreeUrpMatPath);
            var rockPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RockOptFbxPath)
                ?? AssetDatabase.LoadAssetAtPath<GameObject>(RockPrefabPath);
            var rockMat = AssetDatabase.LoadAssetAtPath<Material>(RockUrpMatPath);
            var cliffPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CliffOptFbxPath)
                ?? AssetDatabase.LoadAssetAtPath<GameObject>(CliffLedgeFbxPath);
            var cliffMat = AssetDatabase.LoadAssetAtPath<Material>(CliffLedgeMatPath);

            var floraGroup = new GameObject("TreesAndRocks").transform;
            floraGroup.SetParent(parent, false);

            // Thoughtful Mario Odyssey / WoW groves framing hills, meadows, glades, and courtyard edges
            // while keeping the central Arrival -> Gateway sightline (|x| < 5.2) wide open!
            var treePlacements = new (float x, float z, float size, float yaw)[]
            {
                // Arrival Meadow framing groves
                (-8.5f, -5.5f, 4.8f, 25f),
                (-12.5f, -1.0f, 5.6f, 110f),
                (8.8f, -5.0f, 4.6f, -40f),
                (12.2f, -0.5f, 5.4f, 65f),
                (-16.0f, 3.5f, 6.2f, 185f),
                (15.5f, 4.5f, 5.8f, 310f),

                // West Meadow Spur & rolling west hills
                (-15.5f, 9.5f, 5.4f, 42f),
                (-18.5f, 15.5f, 6.4f, 145f),
                (-11.5f, 15.0f, 4.4f, 220f),
                (-17.0f, 23.0f, 6.0f, 80f),

                // East Overlook Knoll & rolling east hills
                (16.0f, 12.5f, 5.6f, 195f),
                (13.5f, 17.5f, 4.8f, 35f),
                (18.5f, 21.5f, 6.2f, 270f),

                // Junk Arch Workshop & Launch Meadow flanks
                (-9.5f, 21.5f, 4.5f, 15f),
                (9.2f, 23.0f, 4.7f, 160f),
                (-14.5f, 29.5f, 5.5f, 95f),
                (13.5f, 29.0f, 5.0f, 240f),

                // High Rainbow Bluff & Secret Nook overlook trees
                (-12.0f, 37.5f, 5.2f, 55f),
                (13.5f, 37.0f, 5.0f, 130f),

                // Gateway Courtyard amphitheater backdrop framing
                (-12.8f, 44.0f, 5.4f, 200f),
                (12.8f, 44.5f, 5.4f, 35f),
                (-10.5f, 50.0f, 4.6f, 88f),
                (10.5f, 50.0f, 4.8f, 275f),

                // South backdrop behind spawn
                (-6.5f, -11.5f, 5.5f, 12f),
                (6.8f, -11.0f, 5.2f, 145f),
                (0.5f, -14.0f, 6.0f, 250f),
            };

            if (treePrefab != null)
            {
                for (var i = 0; i < treePlacements.Length; i++)
                {
                    var t = treePlacements[i];
                    if (!TrySampleDecorGroundY($"Rainbow craft tree {i:00}", t.x, t.z, out var y)) continue;
                    // Keep near/mid trail trees casting soft shadows; far perimeter hill trees skip shadow pass for 60 FPS WebGL
                    var castTreeShadow = Mathf.Abs(t.x) < 14.5f && t.z > -8f && t.z < 46f;
                    var inst = InstantiateCommissionedProp(treePrefab, $"World1_CraftTree_{i:00}", floraGroup,
                        new Vector3(t.x, y - 0.30f, t.z), Quaternion.Euler(0f, t.yaw, 0f), t.size, castShadows: castTreeShadow);
                    if (inst != null)
                    {
                        if (treeMat != null)
                        {
                            foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                                if (mr != null) mr.sharedMaterial = treeMat;
                        }
                        AddCameraFadeProxy(inst);
                        var life = inst.GetComponent<MeshyPropLife>() ?? inst.AddComponent<MeshyPropLife>();
                        life.ConfigureForArrival(inst.transform);
                    }
                }
            }

            // Natural ScrapRockCluster boulders grounding cliffs, creek banks, and hill toes
            var rockPlacements = new (float x, float z, float size, float yaw)[]
            {
                (-6.8f, -3.2f, 2.2f, 18f),
                (7.2f, -2.5f, 2.0f, 125f),
                (-11.2f, 3.8f, 2.8f, 70f),
                (9.2f, 5.2f, 2.4f, 210f),
                (-6.2f, 13.8f, 2.5f, 305f),
                (7.4f, 14.5f, 2.3f, 45f),
                (-8.5f, 19.0f, 2.6f, 160f),
                (11.0f, 18.8f, 2.4f, 280f),
                (-7.2f, 26.8f, 2.5f, 92f),
                (12.5f, 24.5f, 2.2f, 195f),
                // Creek valley boulders
                (-4.8f, 32.8f, 2.1f, 30f),
                (3.6f, 33.4f, 1.9f, 140f),
                // High cliff base & Secret Nook rocky rim
                (-5.8f, 35.6f, 2.9f, 65f),
                (11.0f, 34.5f, 2.6f, 225f),
                (-9.5f, 41.5f, 3.0f, 115f),
                (9.8f, 41.5f, 2.8f, 340f),
                (-10.8f, 48.2f, 2.7f, 20f),
                (10.8f, 48.0f, 2.7f, 175f),
            };

            if (rockPrefab != null)
            {
                for (var i = 0; i < rockPlacements.Length; i++)
                {
                    var r = rockPlacements[i];
                    if (!TrySampleDecorGroundY($"Scrap rock {i:00}", r.x, r.z, out var y)) continue;
                    var boulder = InstantiateCommissionedProp(rockPrefab, $"World1_Boulder_{i:00}", floraGroup,
                        new Vector3(r.x, y - 0.25f, r.z), Quaternion.Euler(0f, r.yaw, 0f), r.size, castShadows: i < 8);
                    if (boulder != null && rockMat != null)
                    {
                        foreach (var mr in boulder.GetComponentsInChildren<MeshRenderer>(true))
                            if (mr != null) mr.sharedMaterial = rockMat;
                    }
                    var isNearRouteCameraRock = i < 4 || i == 6 || i == 8 || (i >= 10 && i <= 13);
                    if (isNearRouteCameraRock)
                    {
                        // Decorative rocks near arrival, the west meadow, the Gulch, and the
                        // Workshop-to-bridge transition have no gameplay colliders. Preserve their authored root
                        // layer and isolate the camera visibility trigger to a child proxy.
                        AddCameraFadeProxy(boulder, separateProxyChild: true);
                    }
                    else if (i >= 14)
                    {
                        // Preserve the existing distant-cliff occluder setup.
                        AddCameraFadeProxy(boulder);
                    }
                }
            }

            // Sculpted cliff ledge buttresses accentuating the High Rainbow Bluff escarpment
            if (cliffPrefab != null)
            {
                var cliffSpecs = new (float x, float y, float z, float yaw, float size)[]
                {
                    (-4.2f, -0.4f, 34.8f, 180f, 3.6f),
                    (3.8f, -0.4f, 34.9f, 175f, 3.4f),
                    (-13.8f, 0.2f, 47.0f, 95f, 5.2f),
                    (13.8f, 0.2f, 47.0f, -95f, 5.2f),
                    (-6.5f, 0.0f, 52.8f, 15f, 4.8f),
                    (6.5f, 0.0f, 52.8f, -15f, 4.8f),
                };
                for (var i = 0; i < cliffSpecs.Length; i++)
                {
                    var c = cliffSpecs[i];
                    var inst = InstantiateCommissionedProp(cliffPrefab, $"World1_CliffButtress_{i:00}", floraGroup,
                        new Vector3(c.x, c.y, c.z), Quaternion.Euler(0f, c.yaw, 0f), c.size, castShadows: i < 2);
                    if (i < 2)
                    {
                        // These two creek-bank buttresses bracket the deep crossing
                        // and can cover Splat from a lower landing; keep their root
                        // layer untouched and fade only on camera sightline hits.
                        AddCameraFadeProxy(inst, separateProxyChild: true);
                    }
                    else
                    {
                        // Preserve the existing far-courtyard cliff occluders.
                        AddCameraFadeProxy(inst);
                    }
                    if (inst != null && cliffMat != null)
                    {
                        foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            if (mr != null) mr.sharedMaterial = cliffMat;
                        }
                    }
                }
            }
        }

        private static void PlaceTrailDetailsAndFoliage(Transform parent, Dictionary<string, Material> materials)
        {
            var detailGroup = new GameObject("TrailDetails").transform;
            detailGroup.SetParent(parent, false);

            // Warm storybook trail lanterns guiding Splat from Arrival Meadow -> Gateway Courtyard
            var lanternCoords = new (float x, float z, float yaw, bool addLight)[]
            {
                (-3.0f, 1.5f, 0f, true),
                (-3.0f, 5.5f, 0f, false),
                (-3.0f, 14.5f, 0f, true),
                (3.2f, 24.0f, 180f, true),
                (-3.0f, 28.5f, 0f, false),
                (3.0f, 36.2f, 180f, true),
                (-3.4f, 41.2f, 0f, false),
                (3.4f, 41.2f, 180f, true),
                // Keep the required open-land approach legible between the last
                // Gulch markers and the courtyard pair; these posts stay beside
                // the supported trail and add no collision or jump requirement.
                (-4.1f, 44.7f, 0f, false),
                (4.1f, 44.7f, 180f, true),
                (-4.8f, 48.2f, 35f, true),
                (4.8f, 48.2f, 145f, false),
                // Side spur trail markers
                (-5.6f, 6.5f, 45f, false),
                (6.4f, 10.6f, 135f, false),
            };

            for (var i = 0; i < lanternCoords.Length; i++)
            {
                var lc = lanternCoords[i];
                if (!TrySampleDecorGroundY($"Lantern {i:00}", lc.x, lc.z, out var y)) continue;
                var post = SpawnModel("World1_CraftLanternPost", detailGroup,
                    new Vector3(lc.x, y - 0.04f, lc.z), Quaternion.Euler(0f, lc.yaw, 0f), Vector3.one * 0.92f,
                    materials, addMeshCollider: false, castShadows: false);
                if (post != null)
                {
                    AddCameraFadeProxy(post);
                }

                if (post != null && lc.addLight)
                {
                    var lightGo = new GameObject("WarmLanternGlow");
                    lightGo.transform.SetParent(post.transform, false);
                    lightGo.transform.localPosition = new Vector3(0.72f, 2.22f, 0f);
                    var pt = lightGo.AddComponent<Light>();
                    pt.type = LightType.Point;
                    pt.color = new Color(1.0f, 0.86f, 0.56f);
                    pt.intensity = 2.6f;
                    pt.range = 8.5f;
                    pt.shadows = LightShadows.None;
                }
            }

            PlaceRattleRecoveryReturnArrows(detailGroup, materials);

            // Cozy rustic overlook rail fences with colorful bunting
            var fenceCoords = new (float x, float z, float yaw)[]
            {
                (-5.2f, -3.5f, 78f),
                (5.2f, -3.5f, -78f),
                (-5.4f, 1.0f, 88f),
                (5.4f, 1.0f, -88f),
                (-5.8f, 21.8f, 82f),
                (8.8f, 21.8f, -82f),
            };
            for (var i = 0; i < fenceCoords.Length; i++)
            {
                var fc = fenceCoords[i];
                if (!TrySampleDecorGroundY($"Trail fence {i:00}", fc.x, fc.z, out var y)) continue;
                var fence = SpawnModel("World1_TrailFenceBunting", detailGroup,
                    new Vector3(fc.x, y - 0.03f, fc.z), Quaternion.Euler(0f, fc.yaw, 0f), Vector3.one,
                    materials, addMeshCollider: false, castShadows: false);
                if (fence != null)
                {
                    AddCameraFadeProxy(fence);
                }
            }

            // Cheerful wildflower & grass tuft patches dotting the sunny meadows
            var flowerCoords = new (float x, float z, float scale, float yaw)[]
            {
                (-3.8f, -1.2f, 1.1f, 15f), (4.0f, -0.8f, 1.0f, 85f),
                (-4.6f, 3.8f, 1.2f, 140f), (4.4f, 4.2f, 1.1f, 220f),
                // Keep the west-meadow craft-step course and its approach clear.
                // Move these existing wildflower patches to open shoulder ground.
                (4.2f, 20.5f, 1.25f, 30f), (-12.5f, 7.5f, 1.15f, 110f),
                (4.2f, 14.5f, 1.0f, 260f), (6.5f, 8.6f, 1.15f, 45f),
                (11.4f, 9.5f, 1.2f, 175f), (8.2f, 13.0f, 1.05f, 295f),
                (4.2f, 19.2f, 1.0f, 60f), (11.4f, 13.5f, 1.1f, 195f),
                (-5.4f, 16.2f, 1.15f, 10f), (10.0f, 21.0f, 1.15f, 130f),
                (-6.5f, 24.5f, 1.2f, 245f), (10.5f, 26.0f, 1.1f, 320f),
                (-4.4f, 28.2f, 1.05f, 75f), (7.5f, 30.0f, 1.15f, 165f),
                // Creek valley wildflowers
                (-3.2f, 32.0f, 1.1f, 20f), (2.4f, 32.2f, 1.05f, 150f),
                (-8.6f, 30.8f, 1.2f, 210f),
                // High Bluff, Secret Nook, and Courtyard perimeter meadows
                (-4.6f, 36.8f, 1.15f, 40f), (4.4f, 36.4f, 1.1f, 190f),
                (9.2f, 33.4f, 1.2f, 105f), (9.0f, 36.8f, 1.15f, 255f),
                (-9.8f, 43.2f, 1.25f, 35f), (9.8f, 43.5f, 1.25f, 145f),
                (-8.5f, 48.8f, 1.2f, 280f), (8.5f, 48.8f, 1.2f, 80f),
            };
            for (var i = 0; i < flowerCoords.Length; i++)
            {
                var fl = flowerCoords[i];
                if (!TrySampleDecorGroundY($"Wildflower patch {i:00}", fl.x, fl.z, out var y)) continue;
                var flowers = SpawnModel("World1_WildflowerPatch", detailGroup,
                    new Vector3(fl.x, y - 0.03f, fl.z), Quaternion.Euler(0f, fl.yaw, 0f), Vector3.one * fl.scale,
                    materials, addMeshCollider: false, castShadows: false);
                if (flowers != null)
                {
                    AddCameraFadeProxy(flowers);
                    flowers.AddComponent<MeadowFlowerSway>();
                }
            }
        }

        private static void PlaceRattleRecoveryReturnArrows(Transform parent, Dictionary<string, Material> materials)
        {
            // Ground-level paint arrows make a gentle return from either lower grass
            // shoulder toward the paved approach and its existing lanterns. These are
            // cosmetic only: no jump, collider, or extra gameplay route is introduced.
            var trail = new GameObject("ART_RattleRecoveryReturnTrail").transform;
            trail.SetParent(parent, false);

            var markers = new[]
            {
                (name: "ART_RattleReturnArrow_West_01", x: -7.2f, z: 43.0f, yaw: 122f, mat: "World1_PaintGold"),
                (name: "ART_RattleReturnArrow_West_02", x: -5.9f, z: 42.0f, yaw: 122f, mat: "World1_PaintAqua"),
                (name: "ART_RattleReturnArrow_West_03", x: -4.5f, z: 41.3f, yaw: 122f, mat: "World1_PaintGold"),
                (name: "ART_RattleReturnArrow_East_01", x: 7.2f, z: 43.0f, yaw: -122f, mat: "World1_PaintGold"),
                (name: "ART_RattleReturnArrow_East_02", x: 5.9f, z: 42.0f, yaw: -122f, mat: "World1_PaintAqua"),
                (name: "ART_RattleReturnArrow_East_03", x: 4.5f, z: 41.3f, yaw: -122f, mat: "World1_PaintGold"),
            };

            foreach (var marker in markers)
            {
                var groundY = SampleGameplayGroundY(marker.name, marker.x, marker.z);
                var arrow = new GameObject(marker.name).transform;
                arrow.SetParent(trail, false);
                arrow.localPosition = new Vector3(marker.x, groundY + 0.025f, marker.z);
                arrow.localRotation = Quaternion.Euler(0f, marker.yaw, 0f);

                var paint = materials[marker.mat];
                CreateCuePart(arrow, "PaintArrowStem", Vector3.zero,
                    new Vector3(0.13f, 0.035f, 0.52f), paint);
                CreateCuePart(arrow, "PaintArrowHead_Left", new Vector3(-0.10f, 0f, 0.17f),
                    new Vector3(0.12f, 0.035f, 0.25f), paint, new Vector3(0f, 45f, 0f));
                CreateCuePart(arrow, "PaintArrowHead_Right", new Vector3(0.10f, 0f, 0.17f),
                    new Vector3(0.12f, 0.035f, 0.25f), paint, new Vector3(0f, -45f, 0f));
            }
        }

        private static void PlaceOnLandCraftContraptions(Transform parent, Dictionary<string, Material> materials)
        {
            var group = new GameObject("CraftContraptions").transform;
            group.SetParent(parent, false);

            // 1. Playful paper pinwheel updraft boosting Splat up the southeast slope to Secret Nook Shrine!
            CreatePinwheel(group, "World1_Pinwheel_SecretNookAscent",
                new Vector3(ArrivalTrailCraftLayout.SecretNookPinwheelX,
                    SampleGameplayGroundY("Secret Nook pinwheel", ArrivalTrailCraftLayout.SecretNookPinwheelX,
                        ArrivalTrailCraftLayout.SecretNookPinwheelZ), ArrivalTrailCraftLayout.SecretNookPinwheelZ),
                Quaternion.Euler(0f, ArrivalTrailCraftLayout.SecretNookPinwheelYaw, 0f), lift: 13.5f, forward: 6.2f);

            // 2. Cozy Creek Valley pinwheel updraft boosting Splat smoothly back up onto Launch Meadow!
            CreatePinwheel(group, "World1_Pinwheel_CreekRescue",
                new Vector3(-5.0f, SampleGameplayGroundY("Creek rescue pinwheel", -5.0f, 32.8f), 32.8f),
                Quaternion.Euler(0f, 180f, 0f), lift: 17.5f, forward: 6.8f);
            BuildCreekRescueCue(group, materials);

            // Optional mastery gate to the Secret Nook's east-side spur.
            // Sample this gameplay feature strictly and keep it outside the bridge corridor.
            var phaseGateX = ArrivalTrailCraftLayout.SecretNookPhaseGateX;
            var phaseGateZ = ArrivalTrailCraftLayout.SecretNookPhaseGateZ;
            var phaseGateGroundY = SampleGameplayGroundY("Secret Nook phase gate", phaseGateX, phaseGateZ);
            var phaseGate = SpawnModel("World1_TrailFenceBunting", group,
                new Vector3(phaseGateX, phaseGateGroundY - 0.03f, phaseGateZ), Quaternion.identity,
                Vector3.one * 1.35f, materials, addMeshCollider: true, castShadows: true);
            if (phaseGate != null)
            {
                phaseGate.name = "World1_PhaseableShrineGate";
                if (phaseGate.GetComponentsInChildren<Collider>(true).Length == 0)
                {
                    var collider = phaseGate.AddComponent<BoxCollider>();
                    collider.center = new Vector3(0f, 0.85f, 0f);
                    collider.size = new Vector3(2.7f, 1.7f, 0.28f);
                }
                phaseGate.AddComponent<PhaseableCraftBarrier>();
                // This is a real optional phase gate with a solid gameplay
                // collider. Its visual can obscure Splat from the close
                // follow camera, so add a separate non-blocking camera-only
                // trigger without changing the barrier's collision behavior.
                AddCameraFadeProxy(phaseGate, separateProxyChild: true);
            }
        }

        private static void CreatePinwheel(Transform parent, string name, Vector3 pos, Quaternion rot, float lift, float forward)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            var col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = ArrivalTrailCraftLayout.SecretNookPinwheelTriggerRadius;
            col.center = new Vector3(0f, 0.85f, 0f);
            var pin = go.AddComponent<CraftPinwheelBoost>();
            var so = new SerializedObject(pin);
            so.FindProperty("liftSpeed").floatValue = lift;
            so.FindProperty("forwardBoost").floatValue = forward;
            so.FindProperty("startUnlocked").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildCreekRescueCue(Transform parent, Dictionary<string, Material> materials)
        {
            // A small paper trail pennant sits between the basin center and the
            // intentionally tucked-away recovery pinwheel. Its broad left-pointing
            // arrow leads toward x=-5 without changing the walkable basin or trigger.
            const float x = -1.60f;
            const float z = 32.8f;
            var groundY = SampleGameplayGroundY("Creek rescue pennant", x, z);
            var cue = new GameObject("ART_CreekRescue_Pennant").transform;
            cue.SetParent(parent, false);
            cue.localPosition = new Vector3(x, groundY, z);

            CreateCuePart(cue, "TimberStake", new Vector3(0f, 0.95f, 0f),
                new Vector3(0.11f, 1.9f, 0.11f), materials["World1_CraftTimber"]);
            CreateCuePart(cue, "TimberPointer", new Vector3(-0.34f, 1.48f, 0f),
                new Vector3(0.72f, 0.12f, 0.12f), materials["World1_CraftTimber"]);
            CreateCuePart(cue, "TimberArrowHead_Upper", new Vector3(-0.73f, 1.60f, 0f),
                new Vector3(0.34f, 0.11f, 0.11f), materials["World1_CraftTimber"],
                new Vector3(0f, 0f, 37f));
            CreateCuePart(cue, "TimberArrowHead_Lower", new Vector3(-0.73f, 1.36f, 0f),
                new Vector3(0.34f, 0.11f, 0.11f), materials["World1_CraftTimber"],
                new Vector3(0f, 0f, -37f));

            var cloth = new[]
            {
                materials["World1_BuntingGold"],
                materials["World1_BuntingAqua"],
                materials["World1_BuntingViolet"]
            };
            for (var i = 0; i < cloth.Length; i++)
            {
                CreateCuePart(cue, $"BuntingTab_{i + 1:00}",
                    new Vector3(0.09f + i * 0.23f, 1.24f, 0.05f),
                    new Vector3(0.22f, 0.48f, 0.05f), cloth[i]);
            }

            cue.gameObject.AddComponent<ArrivalOptionalCourseCueAnimator>();
            AddCameraFadeProxy(cue.gameObject, separateProxyChild: true);
        }

        private static void BuildOptionalCraftStepCourse(Transform parent, Dictionary<string, Material> materials)
        {
            var gooDefinition = AssetDatabase.LoadAssetAtPath<CollectibleDefinition>(RainbowGooDefinitionPath);
            if (gooDefinition == null || gooDefinition.Category != CollectibleCategory.Material)
            {
                throw new InvalidOperationException(
                    $"The optional meadow craft-step payoff requires the Material collectible at {RainbowGooDefinitionPath}.");
            }

            var course = new GameObject(OptionalCraftStepCourseRootName).transform;
            course.SetParent(parent, false);
            course.localPosition = Vector3.zero;
            course.localRotation = Quaternion.identity;
            course.localScale = Vector3.one;

            BuildOptionalCourseDiscoveryCue(course, materials);
            BuildOptionalCourseLeadInMarkers(course, materials);

            // A five-hop curiosity route crosses the west meadow shoulder, opposite
            // the east-side BuildSite/workshop approach. Spreading the pads across the
            // view prevents them stacking over the workshop planks from the spawn path.
            // Keep every rise low and retain recoverable grass beneath each landing.
            var steps = new[]
            {
                (name: "World1_MeadowStepPlatform_01", x: -3.6f, z: 8.0f, rise: 0.55f, trim: "World1_PaintGold"),
                (name: "World1_MeadowStepPlatform_02", x: -5.95f, z: 8.35f, rise: 0.72f, trim: "World1_PaintAqua"),
                (name: "World1_MeadowStepPlatform_03", x: -8.3f, z: 8.70f, rise: 0.89f, trim: "World1_PaintPink"),
                (name: "World1_MeadowStepPlatform_04", x: -10.65f, z: 9.05f, rise: 1.06f, trim: "World1_PaintGold"),
                (name: "World1_MeadowStepPlatform_05", x: -13.0f, z: 9.40f, rise: 1.23f, trim: "World1_PaintAqua"),
            };

            // Slightly wider treads make these low land steps easier to read and land on
            // without closing the small gaps between the westward stair-stepped pads.
            const float width = 2.15f;
            const float depth = 1.9f;
            const float thickness = 0.22f;
            const float postInsetX = 0.64f;
            const float postInsetZ = 0.56f;
            const float postThickness = 0.12f;
            const float sampledStepRise = 0.17f;
            var platformRoots = new Transform[steps.Length];
            var topHeights = new float[steps.Length];

            for (var i = 0; i < steps.Length; i++)
            {
                var step = steps[i];
                var groundY = SampleGameplayGroundY($"Optional craft step {i + 1:00}", step.x, step.z);
                // Let later decks follow a consistent, low stair rise even when
                // the authored meadow itself climbs between sample points.
                var topY = i == 0 ? groundY + step.rise : topHeights[i - 1] + sampledStepRise;
                var deckBottomY = topY - thickness;
                if (deckBottomY <= groundY + 0.05f)
                {
                    throw new InvalidOperationException($"{step.name} leaves no room for grounded craft supports.");
                }

                var platform = new GameObject(step.name).transform;
                platform.SetParent(course, false);
                platform.SetPositionAndRotation(new Vector3(step.x, topY, step.z), Quaternion.identity);
                platformRoots[i] = platform;
                topHeights[i] = topY;

                var deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
                deck.name = step.name + "_Deck";
                deck.transform.SetParent(platform, false);
                deck.transform.localPosition = new Vector3(0f, -thickness * 0.5f, 0f);
                deck.transform.localScale = new Vector3(width, thickness, depth);
                var deckRenderer = deck.GetComponent<MeshRenderer>();
                deckRenderer.sharedMaterial = materials["World1_CraftTimber"];
                deckRenderer.shadowCastingMode = ShadowCastingMode.On;
                deckRenderer.receiveShadows = true;
                var deckCollider = deck.GetComponent<BoxCollider>();
                deckCollider.isTrigger = false;

                // A large painted paper face makes each separate landing read as a
                // crafted step at the spawn camera, while the timber edge and supports
                // keep the handmade build language. This veneer has no collider.
                var paintedTop = GameObject.CreatePrimitive(PrimitiveType.Cube);
                paintedTop.name = "PaintedPadTop";
                paintedTop.transform.SetParent(platform, false);
                paintedTop.transform.localPosition = new Vector3(0f, 0.025f, 0f);
                paintedTop.transform.localScale = new Vector3(width - 0.12f, 0.04f, depth - 0.12f);
                var paintedTopRenderer = paintedTop.GetComponent<MeshRenderer>();
                paintedTopRenderer.sharedMaterial = materials[step.trim];
                paintedTopRenderer.shadowCastingMode = ShadowCastingMode.Off;
                paintedTopRenderer.receiveShadows = true;
                UnityEngine.Object.DestroyImmediate(paintedTop.GetComponent<Collider>());

                // Four short wooden pegs make the height readable as an intentional
                // handmade step while seating each foot against the sampled landscape.
                var postOffsets = new[]
                {
                    new Vector2(-postInsetX, -postInsetZ),
                    new Vector2(-postInsetX, postInsetZ),
                    new Vector2(postInsetX, -postInsetZ),
                    new Vector2(postInsetX, postInsetZ),
                };
                for (var postIndex = 0; postIndex < postOffsets.Length; postIndex++)
                {
                    var offset = postOffsets[postIndex];
                    var postGroundY = SampleGameplayGroundY(
                        $"{step.name} support {postIndex + 1}", step.x + offset.x, step.z + offset.y);
                    var postHeight = deckBottomY - postGroundY;
                    if (postHeight < 0.05f || postHeight > 1.5f)
                    {
                        throw new InvalidOperationException(
                            $"{step.name} support {postIndex + 1} is not a short grounded post ({postHeight:F2} m).");
                    }

                    var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    post.name = $"Post_{postIndex + 1}";
                    post.transform.SetParent(platform, false);
                    post.transform.localPosition = new Vector3(
                        offset.x,
                        postGroundY + postHeight * 0.5f - topY,
                        offset.y);
                    post.transform.localScale = new Vector3(postThickness, postHeight, postThickness);
                    post.GetComponent<MeshRenderer>().sharedMaterial = materials["World1_CraftTimber"];
                    UnityEngine.Object.DestroyImmediate(post.GetComponent<Collider>());
                }

                // A continuous painted rim makes the raised deck silhouette clear
                // from the trail while keeping the broad ground route untouched.
                var trimParts = new[]
                {
                    (name: "PaintedRibbonEdge_Near", position: new Vector3(0f, 0.035f, -depth * 0.5f + 0.07f), scale: new Vector3(width, 0.07f, 0.14f)),
                    (name: "PaintedRibbonEdge_Far", position: new Vector3(0f, 0.035f, depth * 0.5f - 0.07f), scale: new Vector3(width, 0.07f, 0.14f)),
                    (name: "PaintedRibbonEdge_Left", position: new Vector3(-width * 0.5f + 0.07f, 0.035f, 0f), scale: new Vector3(0.14f, 0.07f, depth - 0.18f)),
                    (name: "PaintedRibbonEdge_Right", position: new Vector3(width * 0.5f - 0.07f, 0.035f, 0f), scale: new Vector3(0.14f, 0.07f, depth - 0.18f)),
                };
                foreach (var trimPart in trimParts)
                {
                    var ribbonTrim = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    ribbonTrim.name = trimPart.name;
                    ribbonTrim.transform.SetParent(platform, false);
                    ribbonTrim.transform.localPosition = trimPart.position;
                    ribbonTrim.transform.localScale = trimPart.scale;
                    var trimRenderer = ribbonTrim.GetComponent<MeshRenderer>();
                    trimRenderer.sharedMaterial = materials[step.trim];
                    trimRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    trimRenderer.receiveShadows = true;
                    UnityEngine.Object.DestroyImmediate(ribbonTrim.GetComponent<Collider>());
                }

                // These low west-meadow steps sit beside the player's early route.
                // Keep their solid decks on the gameplay layer, but let the camera
                // hide the visual assembly when a close follow orbit crosses it.
                AddCameraFadeProxy(platform.gameObject, separateProxyChild: true);
            }

            const float maxStepRise = 0.36f;
            for (var i = 1; i < topHeights.Length; i++)
            {
                var rise = topHeights[i] - topHeights[i - 1];
                if (rise <= 0f || rise > maxStepRise)
                {
                    throw new InvalidOperationException(
                        $"Optional craft step rise {i:00} is {rise:F2} m; expected 0..{maxStepRise:F2} m.");
                }
            }

            var gooPickup = new GameObject("ART_Pickup_MeadowCraftStep_RainbowGoo");
            gooPickup.transform.SetParent(platformRoots[platformRoots.Length - 1], false);
            gooPickup.transform.localPosition = new Vector3(0f, OptionalCourseGooLocalY, 0f);
            var gooMesh = OrganicMeshFactory.CreateMeshObject(
                "ART_MeadowCraftStep_GooVisual",
                OrganicMeshFactory.CrystalFacet(0.68f, 0.32f, 6),
                gooPickup.transform,
                Vector3.zero,
                Vector3.one,
                materials["World1_PaintAqua"]);
            gooMesh.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var gooTrigger = gooPickup.AddComponent<SphereCollider>();
            gooTrigger.isTrigger = true;
            gooTrigger.radius = OptionalCourseGooContactRadius;
            var gooMotion = gooPickup.AddComponent<PickupMotion>();
            var motionData = new SerializedObject(gooMotion);
            motionData.FindProperty("bobAmplitude").floatValue = OptionalCourseGooBobAmplitude;
            motionData.ApplyModifiedPropertiesWithoutUndo();
            var pickup = gooPickup.AddComponent<CollectiblePickup>();
            var pickupData = new SerializedObject(pickup);
            pickupData.FindProperty("definition").objectReferenceValue = gooDefinition;
            pickupData.FindProperty("collectOnTriggerEnter").boolValue = true;
            pickupData.FindProperty("disableAfterCollect").boolValue = true;
            pickupData.FindProperty("requireTriggerContact").boolValue = true;
            // This is the payoff for a raised optional platform route. Do not let
            // the default near-miss assist or material magnet pull it down to Splat
            // while the player walks on the grass underneath the course.
            pickupData.FindProperty("proximityAssistRadius").floatValue = 0f;
            pickupData.FindProperty("materialMagnetRadius").floatValue = 0f;
            pickupData.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildOptionalCourseDiscoveryCue(Transform course, Dictionary<string, Material> materials)
        {
            // A taller handmade course flag rises above the meadow decoration. Keep its
            // colored tabs narrow enough to clear the main 3 m trail's west edge (x=-1.5).
            const float x = -2.65f;
            const float z = 4.5f;
            var groundY = SampleGameplayGroundY("Optional craft course pennant", x, z);
            var cue = new GameObject("ART_OptionalCraftCourse_Pennant").transform;
            cue.SetParent(course, false);
            cue.localPosition = new Vector3(x, groundY, z);

            CreateCuePart(cue, "TimberStake", new Vector3(0f, 1.60f, 0f),
                new Vector3(0.13f, 3.2f, 0.13f), materials["World1_CraftTimber"]);
            // The first pad is west of the flag. A shaft and two diagonal bars make
            // the direction unambiguous while every arrow piece stays collider-free.
            CreateCuePart(cue, "TimberPointer", new Vector3(-0.50f, 2.68f, 0f),
                new Vector3(1.08f, 0.14f, 0.14f), materials["World1_CraftTimber"]);
            CreateCuePart(cue, "TimberArrowHead_Upper", new Vector3(-1.08f, 2.81f, 0f),
                new Vector3(0.46f, 0.14f, 0.14f), materials["World1_CraftTimber"],
                new Vector3(0f, 0f, 37f));
            CreateCuePart(cue, "TimberArrowHead_Lower", new Vector3(-1.08f, 2.55f, 0f),
                new Vector3(0.46f, 0.14f, 0.14f), materials["World1_CraftTimber"],
                new Vector3(0f, 0f, -37f));

            // Keep the original tab width: the eastern edge is only 0.195 m from the trail.
            // Increase height so the colored pennant reads above nearby garden props.
            // The existing violet bunting supplies a distinct third color without a new asset.
            var clothMaterials = new[]
            {
                materials["World1_BuntingGold"],
                materials["World1_BuntingAqua"],
                materials["World1_BuntingViolet"],
            };
            for (var i = 0; i < clothMaterials.Length; i++)
            {
                CreateCuePart(cue, $"BuntingTab_{i + 1:00}",
                    new Vector3(0.12f + i * 0.34f, 2.18f, 0.05f),
                    new Vector3(0.31f, 1.18f, 0.055f), clothMaterials[i]);
            }

            // The tall, collider-free pennant is close to the west edge of the main
            // trail. Fade its renderers if the follow camera passes through its broad
            // silhouette, without adding gameplay collision to the landmark.
            AddCameraFadeProxy(cue.gameObject, separateProxyChild: true);
        }

        private static void BuildOptionalCourseLeadInMarkers(Transform course, Dictionary<string, Material> materials)
        {
            // Flat painted pavers curve from the west trail shoulder to pad 01. They
            // are decoration only: no collider, no raised step, and no route gap.
            var markers = new[]
            {
                (name: "ART_CraftCourseTrailMarker_01", x: -1.95f, z: 5.35f, yaw: -22f, material: "World1_PaintGold"),
                (name: "ART_CraftCourseTrailMarker_02", x: -2.35f, z: 5.95f, yaw: -28f, material: "World1_PaintAqua"),
                (name: "ART_CraftCourseTrailMarker_03", x: -2.95f, z: 6.45f, yaw: -25f, material: "World1_PaintPink"),
                (name: "ART_CraftCourseTrailMarker_04", x: -3.60f, z: 6.78f, yaw: -5f, material: "World1_PaintGold"),
            };

            foreach (var marker in markers)
            {
                var groundY = SampleGameplayGroundY(marker.name, marker.x, marker.z);
                CreateCuePart(course, marker.name,
                    new Vector3(marker.x, groundY + 0.021f, marker.z),
                    new Vector3(0.52f, 0.028f, 0.32f), materials[marker.material],
                    new Vector3(0f, marker.yaw, 0f));
            }
        }

        private static void CreateCuePart(Transform parent, string name, Vector3 localPosition,
            Vector3 localScale, Material material, Vector3? localEuler = null)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localRotation = localEuler.HasValue
                ? Quaternion.Euler(localEuler.Value)
                : Quaternion.identity;
            part.transform.localScale = localScale;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
        }

        private static void ConfigureLightingAndVolume(Transform parent, VolumeProfile volumeProfile)
        {
            // Clean atmospheric fog blending the lush peninsula into the painted fjord panorama
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.67f, 0.78f, 0.90f, 1f);
            RenderSettings.fogStartDistance = 58f;
            RenderSettings.fogEndDistance = 210f;

            // Sunlit Trilight ambient: cerulean sky, warm golden-peach horizon, cool mossy ground bounce
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.47f, 0.66f, 0.91f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.84f, 0.73f, 0.63f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.34f, 0.36f, 1f);
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.reflectionIntensity = 0.65f;

            // Tune main Directional Key Light + disable redundant old fill lights that washed out contrast
            Light mainSun = null;
            foreach (var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (light == null) continue;
                var n = light.gameObject.name;
                if (n == "TEMP_ART_KeyLight" || (light.type == LightType.Directional && mainSun == null && !n.Contains("VistaFill")))
                {
                    mainSun = light;
                    light.enabled = true;
                    light.type = LightType.Directional;
                    light.color = new Color(1.0f, 0.94f, 0.83f, 1f);
                    light.intensity = 1.38f;
                    light.shadows = LightShadows.Soft;
                    light.shadowStrength = 0.72f;
                    light.shadowBias = 0.05f;
                    light.shadowNormalBias = 0.35f;
                    light.transform.rotation = Quaternion.Euler(42f, -32f, 0f);
                }
                else if (n.Contains("VistaFill"))
                {
                    light.enabled = false;
                }
                else if (n.StartsWith("ART_Zone", StringComparison.Ordinal))
                {
                    // Soften legacy neon magenta/purple zone spots so natural sunlit meadows lead
                    light.intensity = Mathf.Min(light.intensity, 0.85f);
                }
            }

            if (mainSun == null)
            {
                var sunGo = new GameObject("World1_SunKeyLight");
                sunGo.transform.SetParent(parent, false);
                sunGo.transform.rotation = Quaternion.Euler(42f, -32f, 0f);
                mainSun = sunGo.AddComponent<Light>();
                mainSun.type = LightType.Directional;
                mainSun.color = new Color(1.0f, 0.94f, 0.83f, 1f);
                mainSun.intensity = 1.38f;
                mainSun.shadows = LightShadows.Soft;
                mainSun.shadowStrength = 0.72f;
            }
            RenderSettings.sun = mainSun;

            // Add Global URP Volume (ACES Tonemapping, HDR Bloom, Color Adjustments, White Balance, Vignette)
            var volGo = new GameObject("World1_GlobalPostProcessVolume");
            volGo.transform.SetParent(parent, false);
            volGo.layer = 0; // Default layer (included in camera volumeLayerMask)
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.weight = 1f;
            vol.sharedProfile = volumeProfile;

            // Enable HDR + Post-Processing on all scene cameras (especially GameCamera / Main Camera!)
            foreach (var cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            {
                if (cam == null) continue;
                cam.allowHDR = true;
                cam.farClipPlane = Mathf.Max(cam.farClipPlane, 600f);
                var camData = cam.GetComponent<UniversalAdditionalCameraData>() ?? cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                camData.renderPostProcessing = true;
                camData.volumeLayerMask = ~0;
            }
        }

        private static void VerifyAndSeatGameplayAnchors()
        {
            // Keep Splat starting cleanly over Arrival Meadow
            var splat = GameObject.Find("Splat_TEMP");
            if (splat != null)
            {
                var p = splat.transform.position;
                var gy = SampleGameplayGroundY("Splat spawn", p.x, p.z);
                splat.transform.position = new Vector3(p.x, gy + 0.12f, p.z);
            }

            // Ensure FallVolume sits cleanly under fjord water
            var fall = UnityEngine.Object.FindAnyObjectByType<FallVolume>();
            if (fall != null)
            {
                var fp = fall.transform.position;
                fall.transform.position = new Vector3(fp.x, -7.3f, fp.z);
            }

            // Seat BuildSite cleanly on Workshop plaza stone
            var site = UnityEngine.Object.FindAnyObjectByType<BuildSite>();
            if (site != null)
            {
                var p = site.transform.position;
                var gy = SampleGameplayGroundY("BuildSite", p.x, p.z);
                site.transform.position = new Vector3(p.x, gy + 0.08f, p.z);

                // The workbench is a broad foreground silhouette on the close
                // Workshop/Gulch camera orbit. Keep its gameplay collider and
                // interaction intact, but let CameraCollision hide the visual
                // subtree when the bench blocks Splat's silhouette.
                var fadeProxyName = $"{site.name}_CameraFadeProxy";
                if (site.transform.Find(fadeProxyName) == null)
                {
                    AddCameraFadeProxy(site.gameObject, separateProxyChild: true);
                }
            }

            // Seat Gulch & Terrace Boing unlockers cleanly on their ground surfaces
            foreach (var padName in new[] { "TEMP_ART_GulchBoingUnlocker", "TEMP_ART_TerraceBoingUnlocker", "ART_SpringTeachPad" })
            {
                var go = GameObject.Find(padName);
                if (go == null) continue;
                var p = go.transform.position;
                var gy = SampleGameplayGroundY(padName, p.x, p.z);
                var lift = padName == "TEMP_ART_TerraceBoingUnlocker" ? 0.36f : 0.14f;
                go.transform.position = new Vector3(p.x, gy + lift, p.z);
            }

            // Seat Checkpoints cleanly at ankle/hover height over terrain
            foreach (var cp in UnityEngine.Object.FindObjectsByType<CheckpointVolume>(FindObjectsInactive.Include))
            {
                if (cp == null) continue;
                var p = cp.transform.position;
                var gy = SampleGameplayGroundY("Checkpoint " + cp.name, p.x, p.z);
                cp.transform.position = new Vector3(p.x, gy + 0.30f, p.z);
            }

            // Seat pickups cleanly at a crisp readable hover height above the meadow/flagstone ground
            var optionalCraftStepCourse = GameObject.Find(OptionalCraftStepCourseRootName);
            foreach (var pickup in UnityEngine.Object.FindObjectsByType<CollectiblePickup>(FindObjectsInactive.Include))
            {
                if (pickup == null || pickup.transform.root.name.Contains("Showcase")) continue;
                if (optionalCraftStepCourse != null && pickup.transform.IsChildOf(optionalCraftStepCourse.transform))
                {
                    // This material pickup belongs on the final raised course pad, not at grass height.
                    continue;
                }
                var p = pickup.transform.position;
                var gy = SampleGameplayGroundY("Pickup " + pickup.name, p.x, p.z);
                pickup.transform.position = new Vector3(p.x, gy + 0.55f, p.z);
            }

            // Seat Wonder beacons cleanly above West Meadow Spur & East Overlook Knoll
            foreach (var wonder in UnityEngine.Object.FindObjectsByType<SecretWonderBeacon>(FindObjectsInactive.Include))
            {
                if (wonder == null) continue;
                var p = wonder.transform.position;
                var gy = SampleGameplayGroundY("Wonder beacon " + wonder.name, p.x, p.z);
                wonder.transform.position = new Vector3(p.x, gy + 0.85f, p.z);
            }

            // Ensure Secret Nook pickup sits cleanly inside the Secret Shrine Gazebo
            var nookBadge = GameObject.Find("ART_Pickup_discovery_badge_secret_nook");
            if (nookBadge != null)
            {
                var gy = SampleGameplayGroundY("Secret shrine pickup", 7.20f, 34.80f);
                nookBadge.transform.position = new Vector3(7.20f, gy + 0.95f, 34.80f);
            }
        }

        private static GameObject InstantiateCommissionedProp(GameObject prefab, string name, Transform parent,
            Vector3 pos, Quaternion rot, float targetSize, bool castShadows)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (inst == null) return null;
            inst.name = name;
            inst.transform.SetParent(parent, false);
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            inst.transform.localScale = Vector3.one;

            // Strip any accidental gameplay scripts/colliders from decorative props
            foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(c);

            // Normalize scale cleanly to targetSize (enable renderers first so bounds are accurate!)
            var rends = inst.GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                foreach (var r in rends)
                {
                    if (r == null) continue;
                    r.enabled = true;
                    r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    r.receiveShadows = true;
                }

                var b = rends[0].bounds;
                for (var i = 1; i < rends.Length; i++)
                {
                    if (rends[i] != null) b.Encapsulate(rends[i].bounds);
                }
                var maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (maxDim > 0.001f)
                {
                    inst.transform.localScale = Vector3.one * (targetSize / maxDim);
                }

                // Re-measure after scaling and seat bottom flush to pos.y
                inst.transform.rotation = rot;
                b = rends[0].bounds;
                for (var i = 1; i < rends.Length; i++)
                {
                    if (rends[i] != null) b.Encapsulate(rends[i].bounds);
                }
                inst.transform.position = new Vector3(pos.x, pos.y - b.min.y, pos.z);
            }
            else
            {
                inst.transform.SetPositionAndRotation(pos, rot);
            }

            return inst;
        }

        private static void AddCameraFadeProxy(GameObject prop, bool separateProxyChild = false)
        {
            if (prop == null) return;
            const int cameraOccluderLayer = 31;
            var renderers = prop.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            var worldBounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                if (renderers[i] != null) worldBounds.Encapsulate(renderers[i].bounds);
            }

            // The trigger is queried by CameraCollision's visibility rays only. Camera
            // collision casts ignore triggers, and the proxy remains non-blocking gameplay scenery.
            var boundsInLocal = TransformBoundsToLocal(worldBounds, prop.transform);
            var proxyObject = prop;
            if (separateProxyChild)
            {
                proxyObject = new GameObject($"{prop.name}_CameraFadeProxy");
                proxyObject.transform.SetParent(prop.transform, false);
            }

            // InstantiateCommissionedProp strips prefab colliders immediately before this
            // helper, so always add a fresh proxy instead of trusting a stale prefab lookup.
            var proxy = proxyObject.AddComponent<BoxCollider>();
            if (proxy == null)
            {
                throw new InvalidOperationException($"Could not add a camera fade proxy to '{prop.name}'.");
            }
            proxy.center = boundsInLocal.center;
            proxy.size = boundsInLocal.size;
            proxy.isTrigger = true;
            proxyObject.layer = cameraOccluderLayer;
        }

        private static void AddCameraFadeMeshCellProxy(GameObject prop, Vector3[] vertices,
            int columns, int rows, int surfaceVertexCount)
        {
            if (prop == null || vertices == null || vertices.Length < surfaceVertexCount * 2) return;
            const int cameraOccluderLayer = 31;

            // A single AABB would fade the creek deck through empty air above and
            // below its slope. Use one small trigger per authored mesh cell so the
            // occlusion volume closely follows the real slab while remaining a
            // non-blocking, camera-only proxy.
            var proxyObject = new GameObject($"{prop.name}_CameraFadeProxy");
            proxyObject.transform.SetParent(prop.transform, false);
            proxyObject.layer = cameraOccluderLayer;

            var cellCount = 0;
            for (var row = 0; row < rows - 1; row++)
            for (var column = 0; column < columns - 1; column++)
            {
                var min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
                var max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
                for (var rowCorner = row; rowCorner <= row + 1; rowCorner++)
                for (var columnCorner = column; columnCorner <= column + 1; columnCorner++)
                {
                    var topIndex = rowCorner * columns + columnCorner;
                    Encapsulate(vertices[topIndex], ref min, ref max);
                    Encapsulate(vertices[surfaceVertexCount + topIndex], ref min, ref max);
                }

                var proxy = proxyObject.AddComponent<BoxCollider>();
                if (proxy == null)
                {
                    throw new InvalidOperationException($"Could not add a camera fade cell to '{prop.name}'.");
                }

                // Small seams prevent gaps from floating-point mesh cooking while
                // keeping the trigger close to the visible/collidable deck volume.
                proxy.center = (min + max) * 0.5f;
                proxy.size = max - min + Vector3.one * 0.02f;
                proxy.isTrigger = true;
                cellCount++;
            }

            if (cellCount == 0)
            {
                throw new InvalidOperationException($"No camera fade cells were created for '{prop.name}'.");
            }
        }

        private static void Encapsulate(Vector3 point, ref Vector3 min, ref Vector3 max)
        {
            min = Vector3.Min(min, point);
            max = Vector3.Max(max, point);
        }

        private static Bounds TransformBoundsToLocal(Bounds worldBounds, Transform root)
        {
            var min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            var worldMin = worldBounds.min;
            var worldMax = worldBounds.max;
            for (var x = 0; x < 2; x++)
            for (var y = 0; y < 2; y++)
            for (var z = 0; z < 2; z++)
            {
                var worldCorner = new Vector3(
                    x == 0 ? worldMin.x : worldMax.x,
                    y == 0 ? worldMin.y : worldMax.y,
                    z == 0 ? worldMin.z : worldMax.z);
                var localCorner = root.InverseTransformPoint(worldCorner);
                min = Vector3.Min(min, localCorner);
                max = Vector3.Max(max, localCorner);
            }

            return new Bounds((min + max) * 0.5f, max - min);
        }

        private static bool TrySampleDecorGroundY(string propName, float x, float z, out float y)
        {
            if (TrySampleLandscapeY(x, z, out y)) return true;
            Debug.LogWarning($"[World1OpenLandBuilder] Skipping optional decoration '{propName}' at ({x:F2}, {z:F2}); no landscape surface was found.");
            return false;
        }

        private static float SampleGameplayGroundY(string anchorName, float x, float z)
        {
            if (!TrySampleLandscapeY(x, z, out var y))
            {
                throw new InvalidOperationException(
                    $"Cannot seat gameplay anchor '{anchorName}' at ({x:F2}, {z:F2}): " +
                    "the World1_OpenLandscape collider was not hit. Refusing to save an ungrounded route.");
            }
            return y;
        }

        private static bool TrySampleLandscapeY(float x, float z, out float y)
        {
            y = 0f;
            var hits = Physics.RaycastAll(new Vector3(x, 30f, z), Vector3.down, 50f, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (var i = 0; i < hits.Length; i++)
            {
                var colliderTransform = hits[i].collider != null ? hits[i].collider.transform : null;
                if (colliderTransform != null && _openLandscapeTransform != null
                    && (colliderTransform == _openLandscapeTransform || colliderTransform.IsChildOf(_openLandscapeTransform)))
                {
                    y = hits[i].point.y;
                    return true;
                }
            }
            return false;
        }

        private static void VerifyMainWalkableRoute()
        {
            var freshSpawn = GameObject.Find("ART_Checkpoint_Shelf");
            var gatewayFocus = GameObject.Find("TEMP_ART_RainbowGateway_Primary");
            if (freshSpawn == null || gatewayFocus == null)
            {
                throw new InvalidOperationException("Cannot verify the main route: fresh Shelf checkpoint or primary gateway focus is missing.");
            }

            // PlayerRespawn places a fresh-run Splat at the Shelf checkpoint in Awake;
            // Splat_TEMP's saved transform is a staging pose later on the route. Start
            // at the actual fresh spawn or this validation silently skips most of the level.
            // The authored spine must be safe walkable land from spawn to the gateway courtyard.
            // The Craft Arch Bridge is the only explicit platform exception; no unmarked death gaps
            // are permitted in this open-land route. Sample a 3 m corridor at half-meter intervals.
            var explicitPlatformNames = new HashSet<string>(StringComparer.Ordinal)
            {
                "World1_CraftArchBridge",
                CreekWalkwayName,
            };
            var from = freshSpawn.transform.position;
            var to = gatewayFocus.transform.position;
            var flatDelta = new Vector3(to.x - from.x, 0f, to.z - from.z);
            var length = flatDelta.magnitude;
            if (length < 1f)
            {
                throw new InvalidOperationException("Main route is too short to validate; check spawn and gateway focus placement.");
            }

            var direction = flatDelta / length;
            var side = new Vector3(-direction.z, 0f, direction.x);
            // Sample more densely than a typical terrain triangle width so a short
            // steep lip cannot be hidden between route probes.
            const float sampleSpacing = 0.1f;
            const float halfCorridorWidth = 1.5f;
            // A CharacterController with a 0.30 m step offset cannot walk up a
            // 0.65 m ledge. Keep the open route inside that real traversal limit.
            const float maxAdjacentHeightChange = 0.30f;
            const float minWalkableNormalDot = 0.62f;
            var offsets = new[] { -halfCorridorWidth, -0.75f, 0f, 0.75f, halfCorridorWidth };
            var previousHeights = new float[offsets.Length];
            var currentLaneHeights = new float[offsets.Length];
            var hasPrevious = false;

            for (var distance = 0f; distance <= length + 0.001f; distance += sampleSpacing)
            {
                var center = Vector3.Lerp(from, to, Mathf.Min(1f, distance / length));
                for (var lane = 0; lane < offsets.Length; lane++)
                {
                    var probe = center + side * offsets[lane];
                    if (!TrySampleWalkableRouteSupport(probe.x, probe.z, explicitPlatformNames, out var supportY, out var normal, out var supportName))
                    {
                        throw new InvalidOperationException(
                            $"Main route has a walkable-surface gap at ({probe.x:F2}, {probe.z:F2}) in lane {lane}. " +
                            "Add a real grounded platform or reshape the land; decorative fallback heights are not valid support.");
                    }

                    if (Vector3.Dot(normal, Vector3.up) < minWalkableNormalDot)
                    {
                        throw new InvalidOperationException(
                            $"Main route surface '{supportName}' is too steep at ({probe.x:F2}, {probe.z:F2}); " +
                            $"up-normal dot is {Vector3.Dot(normal, Vector3.up):F2}.");
                    }

                    if (hasPrevious && Mathf.Abs(supportY - previousHeights[lane]) > maxAdjacentHeightChange)
                    {
                        throw new InvalidOperationException(
                            $"Main route has an unsafe height step at ({probe.x:F2}, {probe.z:F2}) in lane {lane}: " +
                            $"{Mathf.Abs(supportY - previousHeights[lane]):F2} m over {sampleSpacing:F2} m. " +
                            "Flatten the land or add a continuous walkable ramp/platform.");
                    }
                    currentLaneHeights[lane] = supportY;
                    previousHeights[lane] = supportY;
                }

                // A supported center line is not enough for a forgiving open route:
                // reject sudden shelves across the 2 m corridor as well as forward steps.
                for (var lane = 1; lane < currentLaneHeights.Length; lane++)
                {
                    var crossStep = Mathf.Abs(currentLaneHeights[lane] - currentLaneHeights[lane - 1]);
                    if (crossStep > maxAdjacentHeightChange)
                    {
                        throw new InvalidOperationException(
                            $"Main route has an unsafe cross-lane step near ({center.x:F2}, {center.z:F2}): " +
                            $"{crossStep:F2} m over {offsets[lane] - offsets[lane - 1]:F2} m. " +
                            "Flatten the land or widen the continuous ramp/platform.");
                    }
                }
                hasPrevious = true;
            }
        }

        private static void VerifyWalkableSideBranchesAndRecovery()
        {
            VerifySecretNookPinwheelBridgeClearance();

            var freshSpawn = GameObject.Find("ART_Checkpoint_Shelf");
            var gatewayFocus = GameObject.Find("TEMP_ART_RainbowGateway_Primary");
            if (freshSpawn == null || gatewayFocus == null)
            {
                throw new InvalidOperationException(
                    "Cannot validate meadow branches: fresh Shelf checkpoint or primary gateway focus is missing.");
            }

            // Use the runtime fresh-session origin, matching VerifyMainWalkableRoute.
            var mainStart = freshSpawn.transform.position;
            var mainDelta = gatewayFocus.transform.position - mainStart;
            mainDelta.y = 0f;
            var mainLength = mainDelta.magnitude;
            if (mainLength < 1f)
            {
                throw new InvalidOperationException("Cannot validate meadow branches: the main route axis is too short.");
            }

            var mainDirection = mainDelta / mainLength;
            var allowedPlatforms = new HashSet<string>(StringComparer.Ordinal)
            {
                "World1_CraftArchBridge",
                CreekWalkwayName,
            };

            // The two named side meadows are ground-exploration branches. Anchor the
            // connector to their actual saved beacon transforms and the closest point
            // on the main route rather than duplicating approximate world coordinates.
            VerifyWalkableMeadowBranch(
                "West Meadow Spur",
                GameObject.Find("ART_Wonder_wonder_west_spur"),
                mainStart,
                mainDirection,
                mainLength,
                allowedPlatforms);
            VerifyWalkableMeadowBranch(
                "East Overlook Knoll",
                GameObject.Find("ART_Wonder_wonder_east_spur"),
                mainStart,
                mainDirection,
                mainLength,
                allowedPlatforms);

            // This optional enemy must be reachable as a land-side excursion, not
            // merely happen to stand on a supported point. Validate a full loop from
            // the main spine through both patrol bounds and the mite's home position.
            VerifyOptionalLandSideMitePatrolLoop(
                GameObject.Find("TEMP_ART_ArrivalWorld")?.transform,
                mainStart,
                mainDirection,
                mainLength,
                allowedPlatforms);

            // The creek pinwheel is a recovery basin at the low point, not a required
            // ground route through the valley. Check its local landing/support area and
            // trigger wiring only; the launch to the meadow stays an intentional jump.
            VerifyPinwheelRecoveryBasin("World1_Pinwheel_CreekRescue");

            // Do not connect the Secret Nook shrine to the ground-route validator. Its
            // authored pinwheel launch and phaseable paper gate are optional mastery play.
        }

        private static void VerifySecretNookPinwheelBridgeClearance()
        {
            var pinwheel = GameObject.Find("World1_Pinwheel_SecretNookAscent");
            var trigger = pinwheel != null ? pinwheel.GetComponent<SphereCollider>() : null;
            var splatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SpaceAndCrafts/Prefabs/Characters/Splat_TEMP.prefab");
            var playerController = splatPrefab != null ? splatPrefab.GetComponent<CharacterController>() : null;
            if (pinwheel == null || trigger == null || playerController == null)
            {
                throw new InvalidOperationException("Cannot validate Secret Nook Pinwheel clearance: pinwheel trigger or Splat controller prefab is missing.");
            }

            var scale = trigger.transform.lossyScale;
            var triggerRadius = trigger.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            var playerScale = playerController.transform.lossyScale;
            var playerRadius = playerController.radius * Mathf.Max(Mathf.Abs(playerScale.x), Mathf.Abs(playerScale.z));
            var distance = ArrivalTrailCraftLayout.PlanarDistanceToRibbonBridge(pinwheel.transform.position);
            var required = ArrivalTrailCraftLayout.RequiredPinwheelBridgeClearance(triggerRadius, playerRadius);
            if (distance < required)
            {
                throw new InvalidOperationException($"Secret Nook Pinwheel trigger overlaps the crafted bridge travel envelope: {distance:F2} m from centerline, {required:F2} m required.");
            }

            Debug.Log($"[World1OpenLandBuilder] Secret Nook Pinwheel clears the full Ribbon Bridge corridor ({distance:F2} m >= {required:F2} m).");
        }

        private static void VerifyOptionalCraftStepCourse()
        {
            var course = GameObject.Find(OptionalCraftStepCourseRootName);
            if (course == null)
            {
                throw new InvalidOperationException("The optional meadow craft-step course root is missing.");
            }

            var decks = course.GetComponentsInChildren<BoxCollider>(true)
                .Where(collider => collider != null
                    && collider.gameObject.name.EndsWith("_Deck", StringComparison.Ordinal))
                .OrderBy(collider => collider.gameObject.name, StringComparer.Ordinal)
                .ToArray();
            if (decks.Length != 5)
            {
                throw new InvalidOperationException(
                    $"Expected five grounded optional craft-step decks; found {decks.Length}.");
            }

            var previousTop = float.NegativeInfinity;
            var previousCenter = Vector3.zero;
            for (var i = 0; i < decks.Length; i++)
            {
                var deck = decks[i];
                if (deck.isTrigger)
                {
                    throw new InvalidOperationException($"Optional craft-step deck '{deck.name}' must be solid.");
                }

                var center = deck.bounds.center;
                var top = deck.bounds.max.y;
                var bounds = deck.bounds;
                const float mainTrailHalfWidth = 1.5f;
                const float trailClearance = 0.5f;
                var outsideTrail = bounds.max.x <= -(mainTrailHalfWidth + trailClearance)
                    || bounds.min.x >= mainTrailHalfWidth + trailClearance;
                var groundY = SampleGameplayGroundY($"{deck.name} recovery grass", center.x, center.z);
                var dropToGrass = top - groundY;
                if (!outsideTrail || dropToGrass < 0.4f || dropToGrass > 1.3f)
                {
                    throw new InvalidOperationException(
                        $"Optional deck '{deck.name}' is not a safe side platform " +
                        $"(bounds x=[{bounds.min.x:F2},{bounds.max.x:F2}], grass below={dropToGrass:F2} m; " +
                        $"expected full bounds outside the 3 m trail with {trailClearance:F1} m clearance " +
                        "and a <=1.3 m recovery drop).");
                }

                var platform = deck.transform.parent;
                var postCount = 0;
                foreach (Transform child in platform)
                {
                    if (!child.name.StartsWith("Post_", StringComparison.Ordinal)) continue;
                    postCount++;
                    var footGround = SampleGameplayGroundY(
                        $"{deck.name} {child.name}", child.position.x, child.position.z);
                    var footBottom = child.position.y - child.lossyScale.y * 0.5f;
                    if (Mathf.Abs(footBottom - footGround) > 0.08f)
                    {
                        throw new InvalidOperationException(
                            $"Optional deck support '{child.name}' is not seated on landscape " +
                            $"({footBottom:F2} m bottom vs {footGround:F2} m ground).");
                    }
                }

                if (postCount != 4)
                {
                    throw new InvalidOperationException($"Optional deck '{deck.name}' has {postCount}/4 grounded craft posts.");
                }

                if (i > 0)
                {
                    var rise = top - previousTop;
                    var distance = Vector3.Distance(
                        new Vector3(center.x, 0f, center.z),
                        new Vector3(previousCenter.x, 0f, previousCenter.z));
                    if (rise <= 0f || rise > 0.36f || distance > 2.6f)
                    {
                        throw new InvalidOperationException(
                            $"Optional course step {i:00} is not a low, reachable hop " +
                            $"(rise={rise:F2} m, center distance={distance:F2} m).");
                    }
                }

                previousTop = top;
                previousCenter = center;
            }

            var goo = course.GetComponentInChildren<CollectiblePickup>(true);
            if (goo == null || goo.Definition == null || goo.Definition.Category != CollectibleCategory.Material
                || goo.transform.parent != decks[decks.Length - 1].transform.parent)
            {
                throw new InvalidOperationException(
                    "Optional craft-step course must end with its Rainbow Goo material pickup on the final pad.");
            }

            var gooTrigger = goo.GetComponent<SphereCollider>();
            var gooMotion = goo.GetComponent<PickupMotion>();
            var motionData = gooMotion != null ? new SerializedObject(gooMotion) : null;
            var bobProperty = motionData?.FindProperty("bobAmplitude");
            var deckBounds = decks[decks.Length - 1].bounds;
            var bobbedTriggerBottom = goo.transform.localPosition.y
                - (bobProperty != null ? bobProperty.floatValue : float.PositiveInfinity)
                - (gooTrigger != null ? gooTrigger.radius : float.PositiveInfinity);
            var padHalfDepth = deckBounds.extents.z;
            if (gooTrigger == null || !gooTrigger.isTrigger || gooMotion == null || bobProperty == null
                || Mathf.Abs(gooTrigger.radius - OptionalCourseGooContactRadius) > 0.001f
                || Mathf.Abs(goo.transform.localPosition.y - OptionalCourseGooLocalY) > 0.001f
                || bobProperty.floatValue > OptionalCourseGooBobAmplitude + 0.001f
                || bobbedTriggerBottom < 0.01f
                || gooTrigger.radius > padHalfDepth - 0.05f)
            {
                throw new InvalidOperationException(
                    "Rainbow Goo contact must be forgiving on the final pad while its bobbed trigger stays above " +
                    $"the deck and inside the pad (radius={gooTrigger?.radius:F2} m, " +
                    $"bobbed bottom={bobbedTriggerBottom:F3} m, half-depth={padHalfDepth:F2} m).");
            }
        }

        private static void VerifyWalkableMeadowBranch(string label, GameObject beaconObject,
            Vector3 mainStart, Vector3 mainDirection, float mainLength, HashSet<string> allowedPlatforms)
        {
            if (beaconObject == null || beaconObject.GetComponent<SecretWonderBeacon>() == null)
            {
                throw new InvalidOperationException(
                    $"Cannot validate {label}: its named SecretWonderBeacon is missing.");
            }

            var destination = beaconObject.transform.position;
            var alongMain = Mathf.Clamp(Vector3.Dot(destination - mainStart, mainDirection), 0f, mainLength);
            var branchStart = mainStart + mainDirection * alongMain;
            branchStart.y = destination.y;
            var flatDelta = destination - branchStart;
            flatDelta.y = 0f;
            var branchLength = flatDelta.magnitude;
            if (branchLength < 2f || branchLength > 22f)
            {
                throw new InvalidOperationException(
                    $"{label} connector is outside its expected bounded side-branch length (" +
                    $"{branchLength:F2} m; expected 2-22 m). Check its beacon placement or main route axis.");
            }

            VerifyWalkableSideBranchCorridor(label, branchStart, destination, allowedPlatforms);
        }

        private static void VerifyOptionalLandSideMitePatrolLoop(Transform arrivalWorld,
            Vector3 mainStart, Vector3 mainDirection, float mainLength, HashSet<string> allowedPlatforms)
        {
            if (arrivalWorld == null)
            {
                throw new InvalidOperationException(
                    "Cannot validate Optional Scrap Mite Patrol: TEMP_ART_ArrivalWorld is missing.");
            }

            var mites = arrivalWorld.GetComponentsInChildren<ScrapMite>(true);
            ScrapMite sideMite = null;
            var greatestSideDistance = 3f;
            var branchStart = Vector3.zero;
            for (var i = 0; i < mites.Length; i++)
            {
                var mite = mites[i];
                if (mite == null) continue;

                var flatOffset = mite.transform.position - mainStart;
                flatOffset.y = 0f;
                var alongMain = Mathf.Clamp(Vector3.Dot(flatOffset, mainDirection), 0f, mainLength);
                var closestMainPoint = mainStart + mainDirection * alongMain;
                var sideOffset = mite.transform.position - closestMainPoint;
                sideOffset.y = 0f;
                var sideDistance = sideOffset.magnitude;
                if (sideDistance <= greatestSideDistance) continue;

                greatestSideDistance = sideDistance;
                sideMite = mite;
                branchStart = closestMainPoint;
            }

            if (sideMite == null)
            {
                throw new InvalidOperationException(
                    "Cannot validate Optional Scrap Mite Patrol: no off-route Scrap Mite is at least 3 m from the main spine.");
            }

            var serializedMite = new SerializedObject(sideMite);
            var pointA = serializedMite.FindProperty("pointA")?.objectReferenceValue as Transform;
            var pointB = serializedMite.FindProperty("pointB")?.objectReferenceValue as Transform;
            if (pointA == null || pointB == null)
            {
                var patrolAxis = mainDirection;
                patrolAxis.y = 0f;
                patrolAxis.Normalize();
                if (patrolAxis.sqrMagnitude < 0.001f)
                {
                    throw new InvalidOperationException(
                        $"Cannot author Optional Scrap Mite Patrol '{sideMite.name}': main route direction is invalid.");
                }

                // This Mite is deliberately off the critical spine. Author a short out-and-back
                // patrol parallel to that spine, with each endpoint snapped to the actual
                // generated landscape. Runtime's generic ±2 m X fallback can cross the spine
                // or leave the safe side route, so make this optional challenge explicit.
                pointA ??= CreateGroundedMitePatrolEndpoint(arrivalWorld, sideMite,
                    "PatrolPointA", sideMite.transform.position - patrolAxis, allowedPlatforms);
                pointB ??= CreateGroundedMitePatrolEndpoint(arrivalWorld, sideMite,
                    "PatrolPointB", sideMite.transform.position + patrolAxis, allowedPlatforms);
                serializedMite.FindProperty("pointA").objectReferenceValue = pointA;
                serializedMite.FindProperty("pointB").objectReferenceValue = pointB;
                serializedMite.ApplyModifiedPropertiesWithoutUndo();
            }

            if (pointA == null || pointB == null)
            {
                throw new InvalidOperationException(
                    $"Optional Scrap Mite Patrol '{sideMite.name}' could not be assigned both grounded endpoints.");
            }

            var mitePosition = sideMite.transform.position;
            if (Vector3.Distance(pointA.position, mitePosition) > 1.5f
                || Vector3.Distance(pointB.position, mitePosition) > 1.5f)
            {
                throw new InvalidOperationException(
                    $"Optional Scrap Mite Patrol '{sideMite.name}' does not begin within 1.5 m of both patrol endpoints.");
            }

            var connectorLength = Vector3.Distance(
                new Vector3(branchStart.x, 0f, branchStart.z),
                new Vector3(pointA.position.x, 0f, pointA.position.z));
            if (connectorLength < 2f || connectorLength > 22f)
            {
                throw new InvalidOperationException(
                    $"Optional Scrap Mite Patrol connector is {connectorLength:F2} m from the main spine; expected 2-22 m.");
            }

            branchStart.y = mitePosition.y;
            // Treat the two endpoints and current actor pose as one complete out-and-back
            // land loop. Each segment is checked as a 3 m-wide five-lane corridor at
            // half-meter intervals for real support, slope, and step continuity.
            VerifyWalkableSideBranchCorridor("Optional Scrap Mite approach", branchStart, pointA.position, allowedPlatforms);
            VerifyWalkableSideBranchCorridor("Optional Scrap Mite patrol A to actor", pointA.position, mitePosition, allowedPlatforms);
            VerifyWalkableSideBranchCorridor("Optional Scrap Mite patrol actor to B", mitePosition, pointB.position, allowedPlatforms);
            VerifyWalkableSideBranchCorridor("Optional Scrap Mite return", pointB.position, branchStart, allowedPlatforms);
        }

        private static Transform CreateGroundedMitePatrolEndpoint(Transform arrivalWorld, ScrapMite sideMite,
            string endpointLabel, Vector3 candidate, HashSet<string> allowedPlatforms)
        {
            if (arrivalWorld == null || sideMite == null)
            {
                throw new InvalidOperationException("Cannot create a grounded optional Scrap Mite patrol endpoint without its scene root and actor.");
            }

            if (!TrySampleWalkableRouteSupport(candidate.x, candidate.z, allowedPlatforms,
                    out var groundY, out _, out var supportName))
            {
                throw new InvalidOperationException(
                    $"Cannot author Optional Scrap Mite Patrol '{sideMite.name}' {endpointLabel}: " +
                    $"no walkable support under ({candidate.x:F2}, {candidate.z:F2}).");
            }

            var endpointName = $"{sideMite.name}_{endpointLabel}";
            var endpoint = arrivalWorld.Find(endpointName);
            if (endpoint == null)
            {
                endpoint = new GameObject(endpointName).transform;
                endpoint.SetParent(arrivalWorld, true);
            }

            endpoint.position = new Vector3(candidate.x, groundY, candidate.z);
            Debug.Log($"[World1OpenLandBuilder] Authored grounded optional Scrap Mite patrol endpoint '{endpointName}' on {supportName}.");
            return endpoint;
        }

        private static void VerifyWalkableSideBranchCorridor(string label, Vector3 start, Vector3 end,
            HashSet<string> allowedPlatforms)
        {
            const float sampleSpacing = 0.5f;
            const float halfCorridorWidth = 1.5f;
            const float maxAdjacentHeightChange = 0.45f;
            const float minWalkableNormalDot = 0.72f;
            var flatDelta = end - start;
            flatDelta.y = 0f;
            var length = flatDelta.magnitude;
            if (length < sampleSpacing)
            {
                return;
            }

            var direction = flatDelta / length;
            var side = new Vector3(-direction.z, 0f, direction.x);
            var offsets = new[] { -halfCorridorWidth, -0.75f, 0f, 0.75f, halfCorridorWidth };
            var previousHeights = new float[offsets.Length];
            var laneHeights = new float[offsets.Length];
            var sampleCount = Mathf.CeilToInt(length / sampleSpacing);
            var hasPrevious = false;

            for (var sample = 0; sample <= sampleCount; sample++)
            {
                var distance = Mathf.Min(length, sample * sampleSpacing);
                var center = Vector3.Lerp(start, end, distance / length);
                for (var lane = 0; lane < offsets.Length; lane++)
                {
                    var probe = center + side * offsets[lane];
                    if (!TrySampleWalkableRouteSupport(
                            probe.x, probe.z, allowedPlatforms, out var supportY, out var normal, out var supportName))
                    {
                        throw new InvalidOperationException(
                            $"{label} has no walkable support at ({probe.x:F2}, {probe.z:F2}) in lane {lane}. " +
                            "Keep the optional meadow route on real ground or an authored walkable craft platform.");
                    }

                    if (Vector3.Dot(normal, Vector3.up) < minWalkableNormalDot)
                    {
                        throw new InvalidOperationException(
                            $"{label} becomes too steep on '{supportName}' at ({probe.x:F2}, {probe.z:F2}); " +
                            $"up-normal dot {Vector3.Dot(normal, Vector3.up):F2} is below {minWalkableNormalDot:F2}.");
                    }

                    if (hasPrevious && Mathf.Abs(supportY - previousHeights[lane]) > maxAdjacentHeightChange)
                    {
                        throw new InvalidOperationException(
                            $"{label} has an unsafe step in lane {lane} at ({probe.x:F2}, {probe.z:F2}): " +
                            $"{Mathf.Abs(supportY - previousHeights[lane]):F2} m over at most {sampleSpacing:F2} m.");
                    }

                    laneHeights[lane] = supportY;
                    previousHeights[lane] = supportY;
                }

                for (var lane = 1; lane < laneHeights.Length; lane++)
                {
                    var crossStep = Mathf.Abs(laneHeights[lane] - laneHeights[lane - 1]);
                    if (crossStep > maxAdjacentHeightChange)
                    {
                        throw new InvalidOperationException(
                            $"{label} has an abrupt cross-slope at ({center.x:F2}, {center.z:F2}): " +
                            $"{crossStep:F2} m across {offsets[lane] - offsets[lane - 1]:F2} m.");
                    }
                }

                hasPrevious = true;
            }

            Debug.Log(
                $"[World1OpenLandBuilder] {label} supported branch verified: {length:F2} m, " +
                $"3 m wide {offsets.Length}-lane corridor, {sampleSpacing:F2} m samples, " +
                $"normal dot >= {minWalkableNormalDot:F2}.");
        }

        private static void VerifyPinwheelRecoveryBasin(string pinwheelName)
        {
            var pinwheel = GameObject.Find(pinwheelName);
            var boost = pinwheel != null ? pinwheel.GetComponent<CraftPinwheelBoost>() : null;
            var trigger = pinwheel != null ? pinwheel.GetComponent<SphereCollider>() : null;
            if (pinwheel == null || boost == null || trigger == null || !trigger.isTrigger || !trigger.enabled)
            {
                throw new InvalidOperationException(
                    $"Creek recovery basin '{pinwheelName}' needs an enabled CraftPinwheelBoost trigger.");
            }

            const float sampleRadius = 0.8f;
            const float minWalkableNormalDot = 0.62f;
            const float maxHeightDeltaFromCenter = 0.65f;
            if (!TrySampleWalkableRouteSupport(
                    pinwheel.transform.position.x, pinwheel.transform.position.z,
                    new HashSet<string>(StringComparer.Ordinal), out var centerY, out var centerNormal, out var centerName))
            {
                throw new InvalidOperationException(
                    $"Creek recovery basin '{pinwheelName}' has no landscape support at its center.");
            }

            if (Vector3.Dot(centerNormal, Vector3.up) < minWalkableNormalDot)
            {
                throw new InvalidOperationException(
                    $"Creek recovery basin '{pinwheelName}' center on '{centerName}' is too steep to stand on.");
            }

            const int ringSamples = 8;
            for (var i = 0; i < ringSamples; i++)
            {
                var angle = i * (Mathf.PI * 2f / ringSamples);
                var x = pinwheel.transform.position.x + Mathf.Cos(angle) * sampleRadius;
                var z = pinwheel.transform.position.z + Mathf.Sin(angle) * sampleRadius;
                if (!TrySampleWalkableRouteSupport(
                        x, z, new HashSet<string>(StringComparer.Ordinal), out var supportY, out var normal, out var supportName))
                {
                    throw new InvalidOperationException(
                        $"Creek recovery basin '{pinwheelName}' has no landing support at ({x:F2}, {z:F2}).");
                }

                if (Vector3.Dot(normal, Vector3.up) < minWalkableNormalDot
                    || Mathf.Abs(supportY - centerY) > maxHeightDeltaFromCenter)
                {
                    throw new InvalidOperationException(
                        $"Creek recovery basin '{pinwheelName}' is not safely standable around its trigger at " +
                        $"({x:F2}, {z:F2}); surface '{supportName}' delta={Mathf.Abs(supportY - centerY):F2} m.");
                }
            }

            Debug.Log(
                $"[World1OpenLandBuilder] Creek recovery basin verified around '{pinwheelName}': " +
                $"{ringSamples} supported samples at {sampleRadius:F2} m radius; pinwheel launch remains optional.");
        }

        private static void VerifyBossCourtyardLandingArea()
        {
            var landscape = GameObject.Find("World1_OpenLandscape");
            if (landscape == null)
            {
                throw new InvalidOperationException("Cannot validate the Rattle courtyard: World1_OpenLandscape is missing.");
            }

            // Rattle's relay flights and the rescue staging area sit inside this broad,
            // level courtyard. Validate its filled footprint, not just a thin line between
            // spawn and gate; the dormant gateways beyond z=53 are scenic sea-stack islands.
            const float minX = -10f;
            const float maxX = 10f;
            const float minZ = 39f;
            const float maxZ = 53f;
            const float sampleSpacing = 0.5f;
            const float maxAdjacentHeightChange = 0.35f;
            const float minWalkableNormalDot = 0.65f;
            const int columns = 41;
            const int rows = 29;
            var previousRow = new float[columns];
            var currentRow = new float[columns];
            var minSupportY = float.PositiveInfinity;
            var maxSupportY = float.NegativeInfinity;
            var hasPreviousRow = false;

            for (var row = 0; row < rows; row++)
            {
                var z = minZ + row * sampleSpacing;
                for (var column = 0; column < columns; column++)
                {
                    var x = minX + column * sampleSpacing;
                    var hits = Physics.RaycastAll(new Vector3(x, 30f, z), Vector3.down, 50f,
                        ~0, QueryTriggerInteraction.Ignore);
                    Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                    var foundLandscapeSupport = false;
                    for (var hitIndex = 0; hitIndex < hits.Length; hitIndex++)
                    {
                        var hit = hits[hitIndex];
                        var hitTransform = hit.collider != null ? hit.collider.transform : null;
                        if (hitTransform == null
                            || (hitTransform != landscape.transform && !hitTransform.IsChildOf(landscape.transform))
                            || hit.normal.y < minWalkableNormalDot)
                        {
                            continue;
                        }

                        var supportY = hit.point.y;
                        if (column > 0 && Mathf.Abs(supportY - currentRow[column - 1]) > maxAdjacentHeightChange)
                        {
                            throw new InvalidOperationException(
                                $"Rattle courtyard has a cross-lane height step of {Mathf.Abs(supportY - currentRow[column - 1]):F2} m " +
                                $"at ({x:F2}, {z:F2}); keep the boss and reward landing area gently walkable.");
                        }
                        if (hasPreviousRow && Mathf.Abs(supportY - previousRow[column]) > maxAdjacentHeightChange)
                        {
                            throw new InvalidOperationException(
                                $"Rattle courtyard has a forward height step of {Mathf.Abs(supportY - previousRow[column]):F2} m " +
                                $"at ({x:F2}, {z:F2}); keep the boss and reward landing area gently walkable.");
                        }

                        currentRow[column] = supportY;
                        minSupportY = Mathf.Min(minSupportY, supportY);
                        maxSupportY = Mathf.Max(maxSupportY, supportY);
                        foundLandscapeSupport = true;
                        break;
                    }

                    if (!foundLandscapeSupport)
                    {
                        throw new InvalidOperationException(
                            $"Rattle courtyard has no walkable landscape support at ({x:F2}, {z:F2}); " +
                            "do not count rocks, props, or distant gateway islands as the boss landing floor.");
                    }
                }

                Array.Copy(currentRow, previousRow, columns);
                hasPreviousRow = true;
            }

            Debug.Log($"[World1OpenLandBuilder] Rattle courtyard landing area verified: {columns * rows} supported samples over " +
                $"x={minX:F1}..{maxX:F1}, z={minZ:F1}..{maxZ:F1}; support y={minSupportY:F2}..{maxSupportY:F2}, " +
                $"spacing={sampleSpacing:F2} m, max adjacent step={maxAdjacentHeightChange:F2} m.");
        }

        private static void VerifyRattleRecoveryReturnArrows(Transform landscape)
        {
            var trail = GameObject.Find("ART_RattleRecoveryReturnTrail");
            if (trail == null)
            {
                throw new InvalidOperationException("The Rattle recovery return trail is missing.");
            }

            foreach (var side in new[] { "West", "East" })
            {
                var arrows = trail.GetComponentsInChildren<Transform>(true)
                    .Where(transform => transform.name.StartsWith($"ART_RattleReturnArrow_{side}_", StringComparison.Ordinal))
                    .OrderBy(transform => transform.name, StringComparer.Ordinal)
                    .ToArray();
                if (arrows.Length != 3)
                {
                    throw new InvalidOperationException($"Expected three grounded Rattle return arrows on the {side} side; found {arrows.Length}.");
                }

                for (var i = 0; i < arrows.Length; i++)
                {
                    var arrow = arrows[i];
                    if (arrow.GetComponentsInChildren<Collider>(true).Length != 0)
                    {
                        throw new InvalidOperationException($"Rattle return arrow '{arrow.name}' must not add gameplay collision.");
                    }

                    var pieces = arrow.GetComponentsInChildren<MeshRenderer>(true);
                    if (pieces.Length != 3 || pieces.Any(renderer => renderer.sharedMaterial == null
                        || (renderer.sharedMaterial.name != "World1_PaintGold"
                            && renderer.sharedMaterial.name != "World1_PaintAqua")))
                    {
                        throw new InvalidOperationException($"Rattle return arrow '{arrow.name}' is missing its palette paint strokes.");
                    }

                    var position = arrow.position;
                    if (position.x < -10f || position.x > 10f || position.z < 39f || position.z > 53f
                        || !TrySampleLandscapeY(position.x, position.z, out var groundY)
                        || Mathf.Abs(position.y - (groundY + 0.025f)) > 0.005f)
                    {
                        throw new InvalidOperationException($"Rattle return arrow '{arrow.name}' is outside the supported Rattle courtyard or not seated on the grass.");
                    }
                }

                var walksTowardPaving = side == "West"
                    ? arrows[0].position.x < arrows[1].position.x && arrows[1].position.x < arrows[2].position.x
                    : arrows[0].position.x > arrows[1].position.x && arrows[1].position.x > arrows[2].position.x;
                walksTowardPaving &= arrows[0].position.z > arrows[1].position.z
                    && arrows[1].position.z > arrows[2].position.z
                    && Mathf.Abs(arrows[2].position.x) <= 5f;
                if (!walksTowardPaving)
                {
                    throw new InvalidOperationException($"Rattle return arrows on the {side} side do not lead inward toward the paved route.");
                }
            }

            Debug.Log("[World1OpenLandBuilder] Rattle grass return arrows verified: six collider-free palette markers seated on validated courtyard ground and leading inward to the trail lanterns.");
        }

        private static bool TrySampleWalkableRouteSupport(float x, float z, HashSet<string> explicitPlatformNames,
            out float y, out Vector3 normal, out string supportName)
        {
            y = 0f;
            normal = Vector3.up;
            supportName = string.Empty;
            var hits = Physics.RaycastAll(new Vector3(x, 30f, z), Vector3.down, 50f, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (var i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                var colliderTransform = hit.collider != null ? hit.collider.transform : null;
                if (colliderTransform == null || Vector3.Dot(hit.normal, Vector3.up) < 0.62f) continue;

                var isLandscape = _openLandscapeTransform != null
                    && (colliderTransform == _openLandscapeTransform || colliderTransform.IsChildOf(_openLandscapeTransform));
                var isNamedPlatform = false;
                for (var ancestor = colliderTransform; ancestor != null; ancestor = ancestor.parent)
                {
                    if (explicitPlatformNames.Contains(ancestor.name))
                    {
                        isNamedPlatform = true;
                        break;
                    }
                }
                if (!isLandscape && !isNamedPlatform) continue;

                y = hit.point.y;
                normal = hit.normal;
                supportName = isLandscape ? "World1_OpenLandscape" : colliderTransform.name;
                return true;
            }
            return false;
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            var parts = assetFolderPath.Split('/');
            var current = parts[0];
            for (var i = 1; i < parts.Length; i++)
            {
                var next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
#endif
