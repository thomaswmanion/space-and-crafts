#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using SpaceAndCrafts.Art;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SpaceAndCrafts.EditorTools
{
    public static class World4OpenLandBuilder
    {
        private const string ScenePath = "Assets/SpaceAndCrafts/Scenes/Worlds/World04_BubbleBazaar.unity";
        private const string TexDir = "Assets/SpaceAndCrafts/Art/Environment/RainbowKingdom/Textures";
        private const string ModelPath = "Assets/SpaceAndCrafts/Art/Environment/BubbleBazaar/Models/World4_OpenBazaarLandscape.fbx";
        private const string MatDir = "Assets/SpaceAndCrafts/Art/Environment/BubbleBazaar/Materials";
        private const string LanternMeshAssetPath = "Assets/SpaceAndCrafts/Art/Environment/BubbleBazaar/Models/Generated_World4_BubbleLantern.asset";
        private const string VolumeProfilePath = "Assets/Settings/World4_BubbleBazaar_VolumeProfile.asset";
        private const string OpenLandRootName = "World4_OpenLandRoot";

        [MenuItem("Space & Crafts/Build World 4 Open Land (Bubble Bazaar)")]
        public static void ApplyToSavedWorld4()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer != null && !importer.isReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }

            var materials = BuildBazaarMaterials();
            var volumeProfile = CreateOrUpdateVolumeProfile();

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new InvalidOperationException($"Failed to open {ScenePath}");

            var oldRoot = GameObject.Find(OpenLandRootName);
            if (oldRoot != null) UnityEngine.Object.DestroyImmediate(oldRoot);

            var root = new GameObject(OpenLandRootName);
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (fbx == null) throw new InvalidOperationException($"Missing {ModelPath}");

            var landscape = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            landscape.name = "World4_OpenBazaarLandscape";
            foreach (var mr in landscape.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null) continue;
                mr.sharedMaterial = materials["World4_BazaarTerrainSplat"];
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

            var legacyFloors = new[] { "ART_WorldFloor", "ART_Zone_Approach_Floor", "ART_Zone_Mid_Floor", "ART_Zone_BossLane_Floor", "TEMP_ART_BANNER_WORLD04" };
            for (var i = 0; i < legacyFloors.Length; i++)
            {
                var go = GameObject.Find(legacyFloors[i]);
                if (go == null) continue;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (r != null) r.enabled = false;
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = false;
            }

            var lanternMesh = GetOrCreateLanternMesh();
            var group = new GameObject("BubbleLanterns").transform;
            group.SetParent(root.transform, false);
            var specs = new (float x, float z, float h, float yaw, bool coral)[]
            {
                (-6.8f, -1.5f, 2.6f, 15f, false), (6.8f, -1.0f, 2.5f, -20f, true),
                (-7.6f, 5.0f, 3.0f, 40f, true), (7.6f, 5.5f, 2.9f, -35f, false),
                (-8.0f, 12.0f, 3.4f, 12f, false), (8.0f, 12.5f, 3.2f, -15f, true),
                (-7.2f, 19.5f, 3.0f, 50f, true), (7.2f, 19.5f, 3.0f, -50f, false),
                (-4.8f, 23.5f, 3.5f, 20f, false), (4.8f, 23.5f, 3.5f, -20f, true),
            };
            for (var i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                var go = new GameObject($"World4_BubbleLantern_{i:00}");
                go.transform.SetParent(group, false);
                go.transform.position = new Vector3(s.x, 0.25f, s.z);
                go.transform.rotation = Quaternion.Euler(0f, s.yaw, 0f);
                go.transform.localScale = new Vector3(1.15f, s.h, 1.15f);
                go.AddComponent<MeshFilter>().sharedMesh = lanternMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = s.coral ? materials["World4_CoralPearl"] : materials["World4_AquaPearl"];
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }

            var volGo = new GameObject("World4_GlobalPostProcessVolume");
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
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[World4OpenLandBuilder] Bubble Bazaar open-land plaza applied and saved cleanly.");
        }

        public static void ApplyToSavedWorld4Batch()
        {
            try { ApplyToSavedWorld4(); EditorApplication.Exit(0); }
            catch (Exception ex) { Debug.LogError($"[World4OpenLandBuilder] FAILED: {ex}"); EditorApplication.Exit(1); }
        }

        private static Mesh GetOrCreateLanternMesh()
        {
            var generated = OrganicMeshFactory.CrystalFacet(1.0f, 0.36f, 6);
            generated.name = "Generated_World4_BubbleLantern";
            var asset = AssetDatabase.LoadAssetAtPath<Mesh>(LanternMeshAssetPath);
            if (asset == null) { AssetDatabase.CreateAsset(generated, LanternMeshAssetPath); asset = generated; }
            else { EditorUtility.CopySerialized(generated, asset); UnityEngine.Object.DestroyImmediate(generated); EditorUtility.SetDirty(asset); }
            return asset;
        }

        private static Dictionary<string, Material> BuildBazaarMaterials()
        {
            if (!AssetDatabase.IsValidFolder("Assets/SpaceAndCrafts/Art/Environment/BubbleBazaar"))
                AssetDatabase.CreateFolder("Assets/SpaceAndCrafts/Art/Environment", "BubbleBazaar");
            if (!AssetDatabase.IsValidFolder(MatDir))
                AssetDatabase.CreateFolder("Assets/SpaceAndCrafts/Art/Environment/BubbleBazaar", "Materials");

            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var splatShader = Shader.Find("SpaceAndCrafts/World1TerrainSplat") ?? urpLit;

            var splatPath = $"{MatDir}/World4_BazaarTerrainSplat.mat";
            var splatMat = AssetDatabase.LoadAssetAtPath<Material>(splatPath);
            if (splatMat == null) { splatMat = new Material(splatShader) { name = "World4_BazaarTerrainSplat" }; AssetDatabase.CreateAsset(splatMat, splatPath); }
            else if (splatMat.shader != splatShader) splatMat.shader = splatShader;

            var grassTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowMeadow_Grass_Albedo.png");
            var trailTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowTrail_Cobble_Albedo_Soft.png") ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowTrail_Cobble_Albedo.png");
            var cliffTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowCliff_Slate_Albedo.png");
            var courtTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowCourtyard_Stone_Albedo.png");
            if (splatMat.HasProperty("_GrassMap") && grassTex != null) splatMat.SetTexture("_GrassMap", grassTex);
            if (splatMat.HasProperty("_TrailMap") && trailTex != null) splatMat.SetTexture("_TrailMap", trailTex);
            if (splatMat.HasProperty("_CliffMap") && cliffTex != null) splatMat.SetTexture("_CliffMap", cliffTex);
            if (splatMat.HasProperty("_CourtyardMap") && courtTex != null) splatMat.SetTexture("_CourtyardMap", courtTex);
            if (splatMat.HasProperty("_GrassTint")) splatMat.SetColor("_GrassTint", new Color(0.55f, 0.94f, 0.88f, 1f));
            if (splatMat.HasProperty("_TrailTint")) splatMat.SetColor("_TrailTint", new Color(1.00f, 0.92f, 0.86f, 1f));
            if (splatMat.HasProperty("_CliffTint")) splatMat.SetColor("_CliffTint", new Color(0.86f, 0.64f, 0.72f, 1f));
            if (splatMat.HasProperty("_CourtyardTint")) splatMat.SetColor("_CourtyardTint", new Color(0.96f, 0.92f, 1.00f, 1f));
            EditorUtility.SetDirty(splatMat);
            map["World4_BazaarTerrainSplat"] = splatMat;

            Material MakeMat(string name, Color baseCol, Color emitCol)
            {
                var p = $"{MatDir}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(p) ?? new Material(urpLit) { name = name };
                if (!AssetDatabase.Contains(m)) AssetDatabase.CreateAsset(m, p);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.85f);
                if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emitCol); }
                EditorUtility.SetDirty(m);
                map[name] = m;
                return m;
            }
            MakeMat("World4_AquaPearl", new Color(0.32f, 0.94f, 0.98f, 1f), new Color(0.20f, 0.72f, 0.88f, 1f));
            MakeMat("World4_CoralPearl", new Color(1.00f, 0.56f, 0.72f, 1f), new Color(0.82f, 0.34f, 0.52f, 1f));
            return map;
        }

        private static VolumeProfile CreateOrUpdateVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath) ?? ScriptableObject.CreateInstance<VolumeProfile>();
            if (!AssetDatabase.Contains(profile)) AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            T GetOrAdd<T>() where T : VolumeComponent => profile.TryGet<T>(out var e) ? e : profile.Add<T>(true);
            var t = GetOrAdd<Tonemapping>(); t.active = true; t.mode.Override(TonemappingMode.ACES);
            var b = GetOrAdd<Bloom>(); b.active = true; b.threshold.Override(0.98f); b.intensity.Override(0.38f);
            var c = GetOrAdd<ColorAdjustments>(); c.active = true; c.postExposure.Override(0.12f); c.contrast.Override(8f); c.saturation.Override(10f);
            EditorUtility.SetDirty(profile);
            return profile;
        }
    }
}
#endif
