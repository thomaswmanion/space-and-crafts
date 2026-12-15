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
    /// <summary>
    /// Upgrades World 3 (World03_MagnetMarsh — Leaf Lands / Magnet Marsh)
    /// to a continuous, zero-void, sunlit wetland/meadow open-land layout with
    /// cohesive URP splat terrain, leafy foil craft landmarks, and ACES/Bloom.
    /// </summary>
    public static class World3OpenLandBuilder
    {
        private const string ScenePath = "Assets/SpaceAndCrafts/Scenes/Worlds/World03_MagnetMarsh.unity";
        private const string TexDir = "Assets/SpaceAndCrafts/Art/Environment/RainbowKingdom/Textures";
        private const string ModelPath = "Assets/SpaceAndCrafts/Art/Environment/MagnetMarsh/Models/World3_OpenMarshLandscape.fbx";
        private const string MatDir = "Assets/SpaceAndCrafts/Art/Environment/MagnetMarsh/Materials";
        private const string FoilMeshAssetPath = "Assets/SpaceAndCrafts/Art/Environment/MagnetMarsh/Models/Generated_World3_LeafyFoilShard.asset";
        private const string VolumeProfilePath = "Assets/Settings/World3_MagnetMarsh_VolumeProfile.asset";
        private const string OpenLandRootName = "World3_OpenLandRoot";

        [MenuItem("Space & Crafts/Build World 3 Open Land (Magnet Marsh)")]
        public static void ApplyToSavedWorld3()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer != null && !importer.isReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }

            var materials = BuildMarshMaterials();
            var volumeProfile = CreateOrUpdateVolumeProfile();

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                throw new InvalidOperationException($"Failed to open {ScenePath}");
            }

            var oldRoot = GameObject.Find(OpenLandRootName);
            if (oldRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(oldRoot);
            }

            var root = new GameObject(OpenLandRootName);
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (fbx == null)
            {
                throw new InvalidOperationException($"Missing {ModelPath}");
            }

            var landscape = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            landscape.name = "World3_OpenMarshLandscape";
            landscape.transform.localPosition = Vector3.zero;
            landscape.transform.localRotation = Quaternion.identity;
            landscape.transform.localScale = Vector3.one;

            foreach (var mr in landscape.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null) continue;
                mr.sharedMaterial = materials["World3_MarshTerrainSplat"];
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

            // Disable cramped legacy graybox floor slabs
            var legacyFloors = new[]
            {
                "ART_WorldFloor",
                "ART_Zone_Approach_Floor",
                "ART_Zone_Mid_Floor",
                "ART_Zone_BossLane_Floor",
                "TEMP_ART_BANNER_WORLD03",
            };
            for (var i = 0; i < legacyFloors.Length; i++)
            {
                var go = GameObject.Find(legacyFloors[i]);
                if (go == null) continue;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    if (r != null) r.enabled = false;
                foreach (var c in go.GetComponentsInChildren<Collider>(true))
                    if (c != null) c.enabled = false;
            }

            // Leafy foil craft landmarks framing the marsh route
            var foilMesh = GetOrCreateFoilMesh();
            var foilGroup = new GameObject("LeafyFoilLandmarks").transform;
            foilGroup.SetParent(root.transform, false);

            var foilSpecs = new (float x, float z, float h, float yaw, bool gold)[]
            {
                (-6.8f, -1.5f, 2.6f, 18f, false),
                (6.8f, -1.0f, 2.5f, -22f, true),
                (-7.6f, 5.0f, 3.0f, 40f, true),
                (7.6f, 5.5f, 2.9f, -35f, false),
                (-8.0f, 12.0f, 3.4f, 12f, false),
                (8.0f, 12.5f, 3.2f, -15f, true),
                (-7.2f, 19.5f, 3.0f, 50f, true),
                (7.2f, 19.5f, 3.0f, -50f, false),
                (-4.8f, 23.5f, 3.6f, 20f, false),
                (4.8f, 23.5f, 3.6f, -20f, true),
            };
            for (var i = 0; i < foilSpecs.Length; i++)
            {
                var spec = foilSpecs[i];
                var go = new GameObject($"World3_LeafyFoilPillar_{i:00}");
                go.transform.SetParent(foilGroup, false);
                go.transform.position = new Vector3(spec.x, 0.25f, spec.z);
                go.transform.rotation = Quaternion.Euler(0f, spec.yaw, 0f);
                go.transform.localScale = new Vector3(1.15f, spec.h, 1.15f);
                go.AddComponent<MeshFilter>().sharedMesh = foilMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = spec.gold ? materials["World3_GoldFoil"] : materials["World3_EmeraldFoil"];
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Glowing amber-gold beacon on ART_MagnetTarget
            var magnetTarget = GameObject.Find("ART_MagnetTarget");
            if (magnetTarget != null)
            {
                var existing = magnetTarget.transform.Find("World3_MagnetBeacon");
                if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);
                var beacon = new GameObject("World3_MagnetBeacon");
                beacon.transform.SetParent(magnetTarget.transform, false);
                beacon.transform.localPosition = Vector3.zero;
                beacon.transform.localScale = new Vector3(0.9f, 1.25f, 0.9f);
                beacon.AddComponent<MeshFilter>().sharedMesh = foilMesh;
                var mr = beacon.AddComponent<MeshRenderer>();
                mr.sharedMaterial = materials["World3_GoldFoil"];
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // URP Volume + Camera Post-Processing
            var volGo = new GameObject("World3_GlobalPostProcessVolume");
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
            Debug.Log("[World3OpenLandBuilder] Magnet Marsh open-land wetland applied and saved cleanly.");
        }

        public static void ApplyToSavedWorld3Batch()
        {
            try
            {
                ApplyToSavedWorld3();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[World3OpenLandBuilder] FAILED: {ex}");
                EditorApplication.Exit(1);
            }
        }

        private static Mesh GetOrCreateFoilMesh()
        {
            var generated = OrganicMeshFactory.CrystalFacet(1.0f, 0.36f, 6);
            generated.name = "Generated_World3_LeafyFoilShard";
            var asset = AssetDatabase.LoadAssetAtPath<Mesh>(FoilMeshAssetPath);
            if (asset == null)
            {
                AssetDatabase.CreateAsset(generated, FoilMeshAssetPath);
                asset = generated;
            }
            else
            {
                EditorUtility.CopySerialized(generated, asset);
                UnityEngine.Object.DestroyImmediate(generated);
                EditorUtility.SetDirty(asset);
            }
            return asset;
        }

        private static Dictionary<string, Material> BuildMarshMaterials()
        {
            if (!AssetDatabase.IsValidFolder("Assets/SpaceAndCrafts/Art/Environment/MagnetMarsh"))
                AssetDatabase.CreateFolder("Assets/SpaceAndCrafts/Art/Environment", "MagnetMarsh");
            if (!AssetDatabase.IsValidFolder(MatDir))
                AssetDatabase.CreateFolder("Assets/SpaceAndCrafts/Art/Environment/MagnetMarsh", "Materials");

            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var splatShader = Shader.Find("SpaceAndCrafts/World1TerrainSplat") ?? urpLit;

            var splatPath = $"{MatDir}/World3_MarshTerrainSplat.mat";
            var splatMat = AssetDatabase.LoadAssetAtPath<Material>(splatPath);
            if (splatMat == null)
            {
                splatMat = new Material(splatShader) { name = "World3_MarshTerrainSplat" };
                AssetDatabase.CreateAsset(splatMat, splatPath);
            }
            else if (splatMat.shader != splatShader)
            {
                splatMat.shader = splatShader;
            }

            var grassTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowMeadow_Grass_Albedo.png");
            var trailTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowTrail_Cobble_Albedo_Soft.png")
                ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowTrail_Cobble_Albedo.png");
            var cliffTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowCliff_Slate_Albedo.png");
            var courtTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/RainbowCourtyard_Stone_Albedo.png");

            if (splatMat.HasProperty("_GrassMap") && grassTex != null) splatMat.SetTexture("_GrassMap", grassTex);
            if (splatMat.HasProperty("_TrailMap") && trailTex != null) splatMat.SetTexture("_TrailMap", trailTex);
            if (splatMat.HasProperty("_CliffMap") && cliffTex != null) splatMat.SetTexture("_CliffMap", cliffTex);
            if (splatMat.HasProperty("_CourtyardMap") && courtTex != null) splatMat.SetTexture("_CourtyardMap", courtTex);

            if (splatMat.HasProperty("_GrassTint")) splatMat.SetColor("_GrassTint", new Color(0.56f, 0.94f, 0.44f, 1f));
            if (splatMat.HasProperty("_TrailTint")) splatMat.SetColor("_TrailTint", new Color(0.96f, 0.90f, 0.76f, 1f));
            if (splatMat.HasProperty("_CliffTint")) splatMat.SetColor("_CliffTint", new Color(0.52f, 0.62f, 0.56f, 1f));
            if (splatMat.HasProperty("_CourtyardTint")) splatMat.SetColor("_CourtyardTint", new Color(0.94f, 0.86f, 0.68f, 1f));
            EditorUtility.SetDirty(splatMat);
            map["World3_MarshTerrainSplat"] = splatMat;

            Material MakeFoilMat(string name, Color baseCol, Color emitCol)
            {
                var p = $"{MatDir}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (m == null)
                {
                    m = new Material(urpLit) { name = name };
                    AssetDatabase.CreateAsset(m, p);
                }
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.78f);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.35f);
                if (m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", emitCol);
                }
                EditorUtility.SetDirty(m);
                map[name] = m;
                return m;
            }

            MakeFoilMat("World3_EmeraldFoil", new Color(0.24f, 0.88f, 0.52f, 1f), new Color(0.14f, 0.55f, 0.28f, 1f));
            MakeFoilMat("World3_GoldFoil", new Color(1.0f, 0.80f, 0.26f, 1f), new Color(0.85f, 0.58f, 0.14f, 1f));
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
                var added = profile.Add<T>(true);
                added.active = true;
                return added;
            }

            var tonemap = GetOrAdd<Tonemapping>();
            tonemap.mode.Override(TonemappingMode.ACES);

            var bloom = GetOrAdd<Bloom>();
            bloom.threshold.Override(0.98f);
            bloom.intensity.Override(0.36f);
            bloom.scatter.Override(0.65f);

            var color = GetOrAdd<ColorAdjustments>();
            color.postExposure.Override(0.12f);
            color.contrast.Override(8f);
            color.saturation.Override(10f);

            EditorUtility.SetDirty(profile);
            return profile;
        }
    }
}
#endif
