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
    /// Bootstraps and dresses World 11 (Paper-Skies Observatory) as a continuous, zero-void
    /// origami-paper archipelago terrace realm with wide safe paper bridges, golden star-chart
    /// observatory pillars, floating astrolabe rings, Rainbow Gateway landmark, and twilight-dawn lighting.
    /// </summary>
    public static class World11OpenLandBuilder
    {
        private const string TemplateScenePath = "Assets/SpaceAndCrafts/Scenes/Worlds/World09_NebulaNursery.unity";
        private const string ScenePath = "Assets/SpaceAndCrafts/Scenes/Worlds/World11_PaperSkiesObservatory.unity";
        private const string TexDir = "Assets/SpaceAndCrafts/Art/Environment/RainbowKingdom/Textures";
        private const string ModelPath = "Assets/SpaceAndCrafts/Art/Environment/PaperSkiesObservatory/Models/World11_OpenPaperLandscape.fbx";
        private const string MatDir = "Assets/SpaceAndCrafts/Art/Environment/PaperSkiesObservatory/Materials";
        private const string PillarMeshAssetPath = "Assets/SpaceAndCrafts/Art/Environment/PaperSkiesObservatory/Models/Generated_World11_StarChartPillar.asset";
        private const string GatewayPrefabPath = "Assets/SpaceAndCrafts/Art/Commissioned/Landmarks/RainbowGateway_URP.prefab";
        private const string VolumeProfilePath = "Assets/Settings/World11_PaperSkies_VolumeProfile.asset";
        private const string OpenLandRootName = "World11_OpenLandRoot";

        [MenuItem("Space & Crafts/Build World 11 Open Land (Paper-Skies Observatory)")]
        public static void ApplyToSavedWorld11()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // Bootstrap World 11 scene from verified World 09 template if not yet created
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

            // Remove template open-land root & previous W11 root idempotently
            var templateRoot = GameObject.Find("World9_OpenLandRoot");
            if (templateRoot != null) UnityEngine.Object.DestroyImmediate(templateRoot);
            var oldRoot = GameObject.Find(OpenLandRootName);
            if (oldRoot != null) UnityEngine.Object.DestroyImmediate(oldRoot);

            var root = new GameObject(OpenLandRootName);
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (fbx == null) throw new InvalidOperationException($"Missing {ModelPath}");

            var landscape = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            landscape.name = "World11_OpenPaperLandscape";
            foreach (var mr in landscape.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null) continue;
                mr.sharedMaterial = materials["World11_PaperTerrainSplat"];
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

            var legacyFloors = new[] { "ART_WorldFloor", "ART_Zone_Approach_Floor", "ART_Zone_Mid_Floor", "ART_Zone_BossLane_Floor", "TEMP_ART_BANNER_WORLD09", "TEMP_ART_BANNER_WORLD11", "ART_WorldLandmark" };
            for (var i = 0; i < legacyFloors.Length; i++)
            {
                var go = GameObject.Find(legacyFloors[i]);
                if (go == null) continue;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (r != null) r.enabled = false;
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = false;
            }
            // Hide inherited W09 floating cloud/disc traversal pads that overlap the owl boss & vista
            foreach (var tr in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (tr == null) continue;
                if (tr.name.StartsWith("ART_TraversalPad_", StringComparison.Ordinal))
                {
                    foreach (var r in tr.GetComponentsInChildren<Renderer>(true)) if (r != null) r.enabled = false;
                    foreach (var c in tr.GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = false;
                }
            }

            // Wide safe origami paper bridges joining flanking terraces (textured + side rails)
            BuildPaperBridge(root.transform, "World11_PaperBridge_West", new Vector3(-8.2f, 0.42f, 6.5f), new Vector3(0f, 0f, -10f), new Vector3(5.6f, 0.28f, 3.6f), materials["World11_OrigamiPaper"], materials["World11_StarChartGold"]);
            BuildPaperBridge(root.transform, "World11_PaperBridge_East", new Vector3(8.2f, 0.42f, 6.5f), new Vector3(0f, 0f, 10f), new Vector3(5.6f, 0.28f, 3.6f), materials["World11_OrigamiPaper"], materials["World11_StarChartGold"]);

            // Golden star-chart observatory pillars & floating astrolabe rings
            var mesh = GetOrCreateCrystalMesh();
            var group = new GameObject("ObservatoryLandmarks").transform;
            group.SetParent(root.transform, false);
            var specs = new (float x, float z, float h, float yaw, bool gold)[]
            {
                (-6.8f, -1.5f, 2.8f, 15f, true), (6.8f, -1.0f, 2.8f, -20f, false),
                (-8.6f, 12.0f, 3.8f, 12f, false), (8.6f, 12.5f, 3.8f, -15f, true),
                (-7.6f, 19.5f, 3.2f, 45f, true), (7.6f, 19.5f, 3.2f, -45f, false),
                (-5.2f, 24.5f, 4.0f, 20f, false), (5.2f, 24.5f, 4.0f, -20f, true),
            };
            for (var i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                var go = new GameObject($"World11_StarChartPillar_{i:00}");
                go.transform.SetParent(group, false);
                go.transform.position = new Vector3(s.x, 0.25f, s.z);
                go.transform.rotation = Quaternion.Euler(0f, s.yaw, 0f);
                go.transform.localScale = new Vector3(1.15f, s.h, 1.15f);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = s.gold ? materials["World11_StarChartGold"] : materials["World11_TwilightPeriwinkle"];
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Floating golden astrolabe ring arches framing the sky
            BuildAstrolabeRing(group, "World11_AstrolabeRing_Main", new Vector3(0f, 8.2f, 18.0f), new Vector3(14f, 0f, 0f), 6.5f, materials["World11_StarChartGold"]);
            BuildAstrolabeRing(group, "World11_AstrolabeRing_North", new Vector3(0f, 10.0f, 26.0f), new Vector3(-22f, 32f, 0f), 8.2f, materials["World11_TwilightPeriwinkle"]);

            // Hero Rainbow Gateway framing the northern observatory terrace
            var gatewayPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GatewayPrefabPath);
            if (gatewayPrefab != null)
            {
                var gw = (GameObject)PrefabUtility.InstantiatePrefab(gatewayPrefab, group);
                gw.name = "World11_RainbowGateway";
                gw.transform.position = new Vector3(0f, 0.15f, 25.5f);
                gw.transform.rotation = Quaternion.identity;
                gw.transform.localScale = Vector3.one * 1.15f;
            }

            // Update opening vista toast copy
            foreach (var vista in UnityEngine.Object.FindObjectsByType<WorldOpeningVista>(FindObjectsInactive.Include))
            {
                if (vista == null) continue;
                var so = new SerializedObject(vista);
                var toastProp = so.FindProperty("toast");
                if (toastProp != null) toastProp.stringValue = "Paper-Skies Observatory — chart the twilight terraces!";
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // Twilight-dawn directional lighting
            var sun = RenderSettings.sun;
            if (sun == null)
            {
                var keyGo = GameObject.Find("ART_KeyLight");
                if (keyGo != null) sun = keyGo.GetComponentInChildren<Light>(true);
            }
            if (sun != null)
            {
                sun.color = new Color(1.00f, 0.84f, 0.72f, 1f);
                sun.intensity = 1.35f;
                sun.transform.rotation = Quaternion.Euler(26f, -32f, 0f);
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.60f, 0.88f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.84f, 0.70f, 0.74f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.34f, 0.48f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.76f, 0.70f, 0.86f, 1f);
            RenderSettings.fogStartDistance = 42f;
            RenderSettings.fogEndDistance = 165f;

            // URP Volume + Camera Post-Processing
            var volGo = new GameObject("World11_GlobalPostProcessVolume");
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
                cam.backgroundColor = new Color(0.62f, 0.62f, 0.88f, 1f);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[World11OpenLandBuilder] Paper-Skies Observatory open-land realm created and saved cleanly.");
        }

        public static void ApplyToSavedWorld11Batch()
        {
            try { ApplyToSavedWorld11(); EditorApplication.Exit(0); }
            catch (Exception ex) { Debug.LogError($"[World11OpenLandBuilder] FAILED: {ex}"); EditorApplication.Exit(1); }
        }

        private static void BuildPaperBridge(Transform parent, string name, Vector3 pos, Vector3 euler, Vector3 scale, Material deckMat, Material railMat)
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
                rail.transform.localScale = new Vector3(scale.x, 0.18f, 0.18f);
                var rmr = rail.GetComponent<MeshRenderer>();
                if (rmr != null) { rmr.sharedMaterial = railMat; rmr.shadowCastingMode = ShadowCastingMode.Off; }
            }
        }

        private static void BuildAstrolabeRing(Transform parent, string name, Vector3 pos, Vector3 euler, float radius, Material mat)
        {
            var ring = new GameObject(name).transform;
            ring.SetParent(parent, false);
            ring.position = pos;
            ring.rotation = Quaternion.Euler(euler);
            const int segs = 16;
            for (var i = 0; i < segs; i++)
            {
                var a = (i / (float)segs) * Mathf.PI * 2f;
                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.name = $"Seg_{i:00}";
                var c = seg.GetComponent<Collider>();
                if (c != null) UnityEngine.Object.DestroyImmediate(c);
                seg.transform.SetParent(ring, false);
                seg.transform.localPosition = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
                seg.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
                seg.transform.localScale = new Vector3(0.28f, (2f * Mathf.PI * radius / segs) * 1.08f, 0.28f);
                var mr = seg.GetComponent<MeshRenderer>();
                if (mr != null) { mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off; }
            }
        }

        private static Mesh GetOrCreateCrystalMesh()
        {
            var generated = OrganicMeshFactory.CrystalFacet(1.0f, 0.36f, 6);
            generated.name = "Generated_World11_StarChartPillar";
            var asset = AssetDatabase.LoadAssetAtPath<Mesh>(PillarMeshAssetPath);
            if (asset == null) { AssetDatabase.CreateAsset(generated, PillarMeshAssetPath); asset = generated; }
            else { EditorUtility.CopySerialized(generated, asset); UnityEngine.Object.DestroyImmediate(generated); EditorUtility.SetDirty(asset); }
            return asset;
        }

        private static Dictionary<string, Material> BuildMaterials()
        {
            if (!AssetDatabase.IsValidFolder("Assets/SpaceAndCrafts/Art/Environment/PaperSkiesObservatory"))
                AssetDatabase.CreateFolder("Assets/SpaceAndCrafts/Art/Environment", "PaperSkiesObservatory");
            if (!AssetDatabase.IsValidFolder(MatDir))
                AssetDatabase.CreateFolder("Assets/SpaceAndCrafts/Art/Environment/PaperSkiesObservatory", "Materials");

            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var splatShader = Shader.Find("SpaceAndCrafts/World1TerrainSplat") ?? urpLit;

            var splatPath = $"{MatDir}/World11_PaperTerrainSplat.mat";
            var splatMat = AssetDatabase.LoadAssetAtPath<Material>(splatPath);
            if (splatMat == null) { splatMat = new Material(splatShader) { name = "World11_PaperTerrainSplat" }; AssetDatabase.CreateAsset(splatMat, splatPath); }
            else if (splatMat.shader != splatShader) splatMat.shader = splatShader;

            var grassTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowMeadow_Grass_Albedo.png");
            var trailTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowTrail_Cobble_Albedo_Soft.png") ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowTrail_Cobble_Albedo.png");
            var cliffTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowCliff_Slate_Albedo.png");
            var courtTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowCourtyard_Stone_Albedo.png");
            if (splatMat.HasProperty("_GrassMap") && grassTex != null) splatMat.SetTexture("_GrassMap", grassTex);
            if (splatMat.HasProperty("_TrailMap") && trailTex != null) splatMat.SetTexture("_TrailMap", trailTex);
            if (splatMat.HasProperty("_CliffMap") && cliffTex != null) splatMat.SetTexture("_CliffMap", cliffTex);
            if (splatMat.HasProperty("_CourtyardMap") && courtTex != null) splatMat.SetTexture("_CourtyardMap", courtTex);
            if (splatMat.HasProperty("_GrassTint")) splatMat.SetColor("_GrassTint", new Color(0.86f, 0.84f, 0.96f, 1f));
            if (splatMat.HasProperty("_TrailTint")) splatMat.SetColor("_TrailTint", new Color(1.00f, 0.94f, 0.82f, 1f));
            if (splatMat.HasProperty("_CliffTint")) splatMat.SetColor("_CliffTint", new Color(0.54f, 0.56f, 0.78f, 1f));
            if (splatMat.HasProperty("_CourtyardTint")) splatMat.SetColor("_CourtyardTint", new Color(1.00f, 0.96f, 0.90f, 1f));
            EditorUtility.SetDirty(splatMat);
            map["World11_PaperTerrainSplat"] = splatMat;

            Material MakeMat(string name, Color baseCol, Color emitCol, float smoothness = 0.78f, float metallic = 0.1f)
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
            var paperMat = MakeMat("World11_OrigamiPaper", new Color(0.98f, 0.94f, 0.88f, 1f), new Color(0.06f, 0.05f, 0.08f, 1f), 0.25f, 0f);
            var timberTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowCraft_Timber_Albedo.png");
            if (timberTex != null && paperMat.HasProperty("_BaseMap")) { paperMat.SetTexture("_BaseMap", timberTex); paperMat.SetTextureScale("_BaseMap", new Vector2(2f, 2f)); EditorUtility.SetDirty(paperMat); }
            MakeMat("World11_StarChartGold", new Color(1.00f, 0.84f, 0.34f, 1f), new Color(0.82f, 0.60f, 0.16f, 1f), 0.82f, 0.45f);
            MakeMat("World11_TwilightPeriwinkle", new Color(0.58f, 0.66f, 1.00f, 1f), new Color(0.28f, 0.34f, 0.82f, 1f), 0.78f, 0.15f);
            return map;
        }

        private static VolumeProfile CreateOrUpdateVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, VolumeProfilePath); }
            T GetOrAdd<T>() where T : VolumeComponent => profile.TryGet<T>(out var e) ? e : profile.Add<T>(true);
            var t = GetOrAdd<Tonemapping>(); t.active = true; t.mode.Override(TonemappingMode.ACES);
            var b = GetOrAdd<Bloom>(); b.active = true; b.threshold.Override(0.96f); b.intensity.Override(0.38f);
            var c = GetOrAdd<ColorAdjustments>(); c.active = true; c.postExposure.Override(0.14f); c.contrast.Override(8f); c.saturation.Override(10f);
            var wb = GetOrAdd<WhiteBalance>(); wb.active = true; wb.temperature.Override(4f); wb.tint.Override(6f);
            EditorUtility.SetDirty(profile);
            return profile;
        }
    }
}
#endif
