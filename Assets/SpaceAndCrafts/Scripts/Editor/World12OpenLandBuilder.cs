#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Cameras;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>
    /// Bootstraps and dresses World 12 (Ribbon-Ridge Canyon) as a continuous, zero-void
    /// woven-ribbon canyon terrace realm with canyon-span craft bridges, towering thread-spool
    /// landmarks, Rainbow Gateway overlook, and golden-hour lighting.
    /// </summary>
    public static class World12OpenLandBuilder
    {
        private const string TemplateScenePath = "Assets/SpaceAndCrafts/Scenes/Worlds/World10_ScrapCathedral.unity";
        private const string ScenePath = "Assets/SpaceAndCrafts/Scenes/Worlds/World12_RibbonRidgeCanyon.unity";
        private const string TexDir = "Assets/SpaceAndCrafts/Art/Environment/RainbowKingdom/Textures";
        private const string ModelPath = "Assets/SpaceAndCrafts/Art/Environment/RibbonRidgeCanyon/Models/World12_OpenCanyonLandscape.fbx";
        private const string MatDir = "Assets/SpaceAndCrafts/Art/Environment/RibbonRidgeCanyon/Materials";
        private const string SpoolMeshAssetPath = "Assets/SpaceAndCrafts/Art/Environment/RibbonRidgeCanyon/Models/Generated_World12_RibbonMarker.asset";
        private const string GatewayPrefabPath = "Assets/SpaceAndCrafts/Art/Commissioned/Landmarks/RainbowGateway_URP.prefab";
        private const string VolumeProfilePath = "Assets/Settings/World12_RibbonRidge_VolumeProfile.asset";
        private const string OpenLandRootName = "World12_OpenLandRoot";

        [MenuItem("Space & Crafts/Build World 12 Open Land (Ribbon-Ridge Canyon)")]
        public static void ApplyToSavedWorld12()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            if (!System.IO.File.Exists(ScenePath))
            {
                if (!AssetDatabase.CopyAsset(TemplateScenePath, ScenePath))
                {
                    throw new InvalidOperationException($"Failed to copy {TemplateScenePath} to {ScenePath}");
                }
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer != null && !importer.isReadable) { importer.isReadable = true; importer.SaveAndReimport(); }

            var materials = BuildMaterials();
            var volumeProfile = CreateOrUpdateVolumeProfile();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new InvalidOperationException($"Failed to open {ScenePath}");

            var templateRoot = GameObject.Find("World10_OpenLandRoot");
            if (templateRoot != null) UnityEngine.Object.DestroyImmediate(templateRoot);
            var oldRoot = GameObject.Find(OpenLandRootName);
            if (oldRoot != null) UnityEngine.Object.DestroyImmediate(oldRoot);

            var root = new GameObject(OpenLandRootName);
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (fbx == null) throw new InvalidOperationException($"Missing {ModelPath}");

            var landscape = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            landscape.name = "World12_OpenCanyonLandscape";
            foreach (var mr in landscape.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null) continue;
                mr.sharedMaterial = materials["World12_CanyonTerrainSplat"];
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
            foreach (var mf in landscape.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var col = mf.gameObject.GetComponent<MeshCollider>();
                if (col == null) col = mf.gameObject.AddComponent<MeshCollider>();
                col.sharedMesh = mf.sharedMesh;
                col.convex = false;
            }

            var legacyFloors = new[] { "ART_WorldFloor", "ART_Zone_Approach_Floor", "ART_Zone_Mid_Floor", "ART_Zone_BossLane_Floor", "TEMP_ART_BANNER_WORLD10", "TEMP_ART_BANNER_WORLD12", "ART_WorldLandmark" };
            for (var i = 0; i < legacyFloors.Length; i++)
            {
                var go = GameObject.Find(legacyFloors[i]);
                if (go == null) continue;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (r != null) r.enabled = false;
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = false;
            }
            // Hide inherited W10 low stone-arch traversal pads that clip near spawn & block boss sightline
            foreach (var tr in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (tr == null) continue;
                if (tr.name.StartsWith("ART_TraversalPad_", StringComparison.Ordinal))
                {
                    foreach (var r in tr.GetComponentsInChildren<Renderer>(true)) if (r != null) r.enabled = false;
                    foreach (var c in tr.GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = false;
                }
            }

            // Wide safe woven-ribbon canyon bridges (textured + timber side rails)
            BuildRibbonBridge(root.transform, "World12_RibbonBridge_West", new Vector3(-8.2f, 0.45f, 7.0f), new Vector3(0f, 0f, -10f), new Vector3(5.8f, 0.28f, 3.8f), materials["World12_RibbonCoral"], materials["World12_SpoolTimber"]);
            BuildRibbonBridge(root.transform, "World12_RibbonBridge_East", new Vector3(8.2f, 0.45f, 7.0f), new Vector3(0f, 0f, 10f), new Vector3(5.8f, 0.28f, 3.8f), materials["World12_RibbonTeal"], materials["World12_SpoolTimber"]);

            // Towering thread-spool canyon landmarks
            var group = new GameObject("CanyonSpools").transform;
            group.SetParent(root.transform, false);
            var spoolSpecs = new (float x, float z, float h, Material threadMat)[]
            {
                (-9.2f, 0.5f, 4.6f, materials["World12_RibbonCoral"]),
                (9.2f, 1.5f, 5.2f, materials["World12_RibbonTeal"]),
                (-10.0f, 14.0f, 6.0f, materials["World12_RibbonGold"]),
                (10.0f, 14.0f, 5.6f, materials["World12_RibbonCoral"]),
                (-7.8f, 23.5f, 6.5f, materials["World12_RibbonTeal"]),
                (7.8f, 23.5f, 6.5f, materials["World12_RibbonGold"]),
            };
            for (var i = 0; i < spoolSpecs.Length; i++)
            {
                var sp = spoolSpecs[i];
                BuildSpoolTower(group, $"World12_SpoolTower_{i:00}", new Vector3(sp.x, 0.25f, sp.z), sp.h, materials["World12_SpoolTimber"], sp.threadMat);
            }

            // Faceted canyon trail markers along the main lane
            var markerMesh = GetOrCreateMarkerMesh();
            for (var i = 0; i < 6; i++)
            {
                var z = -1.0f + i * 4.5f;
                var side = (i % 2 == 0) ? -5.8f : 5.8f;
                var go = new GameObject($"World12_RibbonMarker_{i:00}");
                go.transform.SetParent(group, false);
                go.transform.position = new Vector3(side, 0.15f, z);
                go.transform.localScale = new Vector3(0.95f, 2.2f, 0.95f);
                go.AddComponent<MeshFilter>().sharedMesh = markerMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = (i % 3 == 0) ? materials["World12_RibbonCoral"] : (i % 3 == 1) ? materials["World12_RibbonGold"] : materials["World12_RibbonTeal"];
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Hero Rainbow Gateway framing the northern canyon overlook
            var gatewayPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GatewayPrefabPath);
            if (gatewayPrefab != null)
            {
                var gw = (GameObject)PrefabUtility.InstantiatePrefab(gatewayPrefab, group);
                gw.name = "World12_RainbowGateway";
                gw.transform.position = new Vector3(0f, 0.15f, 25.5f);
                gw.transform.rotation = Quaternion.identity;
                gw.transform.localScale = Vector3.one * 1.15f;
            }

            foreach (var vista in UnityEngine.Object.FindObjectsByType<WorldOpeningVista>(FindObjectsInactive.Include))
            {
                if (vista == null) continue;
                var so = new SerializedObject(vista);
                var toastProp = so.FindProperty("toast");
                if (toastProp != null) toastProp.stringValue = "Ribbon-Ridge Canyon — weave across the golden mesas!";
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // Golden-hour directional lighting
            var sun = RenderSettings.sun;
            if (sun == null)
            {
                var keyGo = GameObject.Find("ART_KeyLight");
                if (keyGo != null) sun = keyGo.GetComponentInChildren<Light>(true);
            }
            if (sun != null)
            {
                sun.color = new Color(1.00f, 0.80f, 0.56f, 1f);
                sun.intensity = 1.48f;
                sun.transform.rotation = Quaternion.Euler(22f, 38f, 0f);
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.92f, 0.72f, 0.58f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.96f, 0.74f, 0.52f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.46f, 0.30f, 0.24f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.96f, 0.78f, 0.62f, 1f);
            RenderSettings.fogStartDistance = 42f;
            RenderSettings.fogEndDistance = 165f;

            var volGo = new GameObject("World12_GlobalPostProcessVolume");
            volGo.transform.SetParent(root.transform, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.sharedProfile = volumeProfile;

            var cam = Camera.main;
            if (cam != null)
            {
                var uacd = cam.GetComponent<UniversalAdditionalCameraData>();
                if (uacd != null) uacd.renderPostProcessing = true;
                cam.backgroundColor = new Color(0.95f, 0.74f, 0.52f, 1f);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[World12OpenLandBuilder] Ribbon-Ridge Canyon open-land realm created and saved cleanly.");
        }

        public static void ApplyToSavedWorld12Batch()
        {
            try { ApplyToSavedWorld12(); EditorApplication.Exit(0); }
            catch (Exception ex) { Debug.LogError($"[World12OpenLandBuilder] FAILED: {ex}"); EditorApplication.Exit(1); }
        }

        private static void BuildRibbonBridge(Transform parent, string name, Vector3 pos, Vector3 euler, Vector3 scale, Material deckMat, Material railMat)
        {
            var bridge = new GameObject(name).transform;
            bridge.SetParent(parent, false);
            bridge.position = pos;
            bridge.rotation = Quaternion.Euler(euler);

            var deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name = "Deck";
            deck.transform.SetParent(bridge, false);
            deck.transform.localPosition = Vector3.zero;
            deck.transform.localScale = scale;
            var mr = deck.GetComponent<MeshRenderer>();
            if (mr != null) { mr.sharedMaterial = deckMat; mr.shadowCastingMode = ShadowCastingMode.Off; }

            foreach (var zSign in new[] { -1f, 1f })
            {
                var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rail.name = zSign < 0f ? "RailSouth" : "RailNorth";
                var c = rail.GetComponent<Collider>(); if (c != null) UnityEngine.Object.DestroyImmediate(c);
                rail.transform.SetParent(bridge, false);
                rail.transform.localPosition = new Vector3(0f, scale.y * 0.9f, zSign * (scale.z * 0.46f));
                rail.transform.localScale = new Vector3(scale.x, 0.20f, 0.20f);
                var rmr = rail.GetComponent<MeshRenderer>();
                if (rmr != null) { rmr.sharedMaterial = railMat; rmr.shadowCastingMode = ShadowCastingMode.Off; }
            }
        }

        private static void BuildSpoolTower(Transform parent, string name, Vector3 pos, float height, Material woodMat, Material threadMat)
        {
            var tower = new GameObject(name).transform;
            tower.SetParent(parent, false);
            tower.position = pos;

            var core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            core.name = "ThreadCore";
            var c1 = core.GetComponent<Collider>(); if (c1 != null) UnityEngine.Object.DestroyImmediate(c1);
            core.transform.SetParent(tower, false);
            core.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            core.transform.localScale = new Vector3(1.8f, height * 0.44f, 1.8f);
            var mr1 = core.GetComponent<MeshRenderer>();
            if (mr1 != null) { mr1.sharedMaterial = threadMat; mr1.shadowCastingMode = ShadowCastingMode.Off; }

            var bot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bot.name = "BottomFlange";
            var c2 = bot.GetComponent<Collider>(); if (c2 != null) UnityEngine.Object.DestroyImmediate(c2);
            bot.transform.SetParent(tower, false);
            bot.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            bot.transform.localScale = new Vector3(2.8f, 0.25f, 2.8f);
            var mr2 = bot.GetComponent<MeshRenderer>();
            if (mr2 != null) { mr2.sharedMaterial = woodMat; mr2.shadowCastingMode = ShadowCastingMode.Off; }

            var top = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            top.name = "TopFlange";
            var c3 = top.GetComponent<Collider>(); if (c3 != null) UnityEngine.Object.DestroyImmediate(c3);
            top.transform.SetParent(tower, false);
            top.transform.localPosition = new Vector3(0f, height, 0f);
            top.transform.localScale = new Vector3(2.8f, 0.25f, 2.8f);
            var mr3 = top.GetComponent<MeshRenderer>();
            if (mr3 != null) { mr3.sharedMaterial = woodMat; mr3.shadowCastingMode = ShadowCastingMode.Off; }
        }

        private static Mesh GetOrCreateMarkerMesh()
        {
            var generated = OrganicMeshFactory.CrystalFacet(1.0f, 0.36f, 6);
            generated.name = "Generated_World12_RibbonMarker";
            var asset = AssetDatabase.LoadAssetAtPath<Mesh>(SpoolMeshAssetPath);
            if (asset == null) { AssetDatabase.CreateAsset(generated, SpoolMeshAssetPath); asset = generated; }
            else { EditorUtility.CopySerialized(generated, asset); UnityEngine.Object.DestroyImmediate(generated); EditorUtility.SetDirty(asset); }
            return asset;
        }

        private static Dictionary<string, Material> BuildMaterials()
        {
            if (!AssetDatabase.IsValidFolder("Assets/SpaceAndCrafts/Art/Environment/RibbonRidgeCanyon"))
                AssetDatabase.CreateFolder("Assets/SpaceAndCrafts/Art/Environment", "RibbonRidgeCanyon");
            if (!AssetDatabase.IsValidFolder(MatDir))
                AssetDatabase.CreateFolder("Assets/SpaceAndCrafts/Art/Environment/RibbonRidgeCanyon", "Materials");

            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var splatShader = Shader.Find("SpaceAndCrafts/World1TerrainSplat") ?? urpLit;

            var splatPath = $"{MatDir}/World12_CanyonTerrainSplat.mat";
            var splatMat = AssetDatabase.LoadAssetAtPath<Material>(splatPath);
            if (splatMat == null) { splatMat = new Material(splatShader) { name = "World12_CanyonTerrainSplat" }; AssetDatabase.CreateAsset(splatMat, splatPath); }
            else if (splatMat.shader != splatShader) splatMat.shader = splatShader;

            var grassTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowMeadow_Grass_Albedo.png");
            var trailTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowTrail_Cobble_Albedo_Soft.png") ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowTrail_Cobble_Albedo.png");
            var cliffTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowCliff_Slate_Albedo.png");
            var courtTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowCourtyard_Stone_Albedo.png");
            if (splatMat.HasProperty("_GrassMap") && grassTex != null) splatMat.SetTexture("_GrassMap", grassTex);
            if (splatMat.HasProperty("_TrailMap") && trailTex != null) splatMat.SetTexture("_TrailMap", trailTex);
            if (splatMat.HasProperty("_CliffMap") && cliffTex != null) splatMat.SetTexture("_CliffMap", cliffTex);
            if (splatMat.HasProperty("_CourtyardMap") && courtTex != null) splatMat.SetTexture("_CourtyardMap", courtTex);
            if (splatMat.HasProperty("_GrassTint")) splatMat.SetColor("_GrassTint", new Color(0.96f, 0.72f, 0.52f, 1f));
            if (splatMat.HasProperty("_TrailTint")) splatMat.SetColor("_TrailTint", new Color(1.00f, 0.90f, 0.72f, 1f));
            if (splatMat.HasProperty("_CliffTint")) splatMat.SetColor("_CliffTint", new Color(0.82f, 0.44f, 0.34f, 1f));
            if (splatMat.HasProperty("_CourtyardTint")) splatMat.SetColor("_CourtyardTint", new Color(1.00f, 0.84f, 0.62f, 1f));
            EditorUtility.SetDirty(splatMat);
            map["World12_CanyonTerrainSplat"] = splatMat;

            Material MakeMat(string name, Color baseCol, Color emitCol, float smoothness = 0.65f, float metallic = 0.08f)
            {
                var p = $"{MatDir}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (m == null) { m = new Material(urpLit) { name = name }; AssetDatabase.CreateAsset(m, p); }
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
                if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emitCol); }
                EditorUtility.SetDirty(m);
                map[name] = m;
                return m;
            }
            var timberTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowCraft_Timber_Albedo.png");
            var timberMat = MakeMat("World12_SpoolTimber", new Color(0.76f, 0.50f, 0.28f, 1f), Color.black, 0.22f, 0f);
            var coralMat = MakeMat("World12_RibbonCoral", new Color(0.98f, 0.46f, 0.50f, 1f), new Color(0.18f, 0.06f, 0.08f, 1f), 0.52f, 0.05f);
            var tealMat = MakeMat("World12_RibbonTeal", new Color(0.26f, 0.86f, 0.84f, 1f), new Color(0.06f, 0.20f, 0.18f, 1f), 0.52f, 0.05f);
            if (timberTex != null)
            {
                foreach (var bm in new[] { timberMat, coralMat, tealMat })
                {
                    if (bm.HasProperty("_BaseMap")) { bm.SetTexture("_BaseMap", timberTex); bm.SetTextureScale("_BaseMap", new Vector2(2f, 2f)); EditorUtility.SetDirty(bm); }
                }
            }
            MakeMat("World12_RibbonGold", new Color(1.00f, 0.82f, 0.28f, 1f), new Color(0.55f, 0.38f, 0.08f, 1f), 0.78f, 0.35f);
            return map;
        }

        private static VolumeProfile CreateOrUpdateVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, VolumeProfilePath); }
            T GetOrAdd<T>() where T : VolumeComponent => profile.TryGet<T>(out var e) ? e : profile.Add<T>(true);
            var t = GetOrAdd<Tonemapping>(); t.active = true; t.mode.Override(TonemappingMode.ACES);
            var b = GetOrAdd<Bloom>(); b.active = true; b.threshold.Override(0.96f); b.intensity.Override(0.38f);
            var c = GetOrAdd<ColorAdjustments>(); c.active = true; c.postExposure.Override(0.14f); c.contrast.Override(10f); c.saturation.Override(12f);
            var wb = GetOrAdd<WhiteBalance>(); wb.active = true; wb.temperature.Override(10f); wb.tint.Override(2f);
            EditorUtility.SetDirty(profile);
            return profile;
        }
    }
}
#endif
