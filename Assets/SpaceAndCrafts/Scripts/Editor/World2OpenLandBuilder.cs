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
    /// Upgrades World 2 (World02_CorkscrewCanopy — Beeping Caves Kingdom / Chime Hollows)
    /// to a continuous, zero-void, sunlit-crystal-cavern open-land layout with cohesive
    /// URP splat terrain, glowing cyan ping-ring anchors, and ACES/Bloom post-processing.
    /// </summary>
    public static class World2OpenLandBuilder
    {
        private const string ScenePath = "Assets/SpaceAndCrafts/Scenes/Worlds/World02_CorkscrewCanopy.unity";
        private const string TexDir = "Assets/SpaceAndCrafts/Art/Environment/RainbowKingdom/Textures";
        private const string ModelPath = "Assets/SpaceAndCrafts/Art/Environment/BeepingCaves/Models/World2_OpenCaveLandscape.fbx";
        private const string MatDir = "Assets/SpaceAndCrafts/Art/Environment/BeepingCaves/Materials";
        private const string CrystalMeshAssetPath = "Assets/SpaceAndCrafts/Art/Environment/BeepingCaves/Models/Generated_World2_ChimeCrystal.asset";
        private const string VolumeProfilePath = "Assets/Settings/World2_BeepingCaves_VolumeProfile.asset";
        private const string OpenLandRootName = "World2_OpenLandRoot";

        [MenuItem("Space & Crafts/Build World 2 Open Land (Beeping Caves)")]
        public static void ApplyToSavedWorld2()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer != null && !importer.isReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }

            var materials = BuildCaveMaterials();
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

            // 1. Continuous sculpted Chime Hollows cave floor + MeshCollider
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (fbx == null)
            {
                throw new InvalidOperationException($"Missing {ModelPath}");
            }

            var landscape = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            landscape.name = "World2_OpenCaveLandscape";
            landscape.transform.localPosition = Vector3.zero;
            landscape.transform.localRotation = Quaternion.identity;
            landscape.transform.localScale = Vector3.one;

            foreach (var mr in landscape.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null) continue;
                mr.sharedMaterial = materials["World2_CaveTerrainSplat"];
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

            // 2. Disable cramped legacy graybox floor slabs (continuous landscape replaces them cleanly)
            var legacyFloors = new[]
            {
                "ART_ResonantCaveFloor",
                "ART_Zone_Approach_Floor",
                "ART_Zone_Mid_Floor",
                "ART_Zone_BossLane_Floor",
                "TEMP_ART_BANNER_WORLD02",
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

            // 3. Resonant crystal clusters framing the open cavern flanks
            var crystalMesh = GetOrCreateCrystalMesh();
            var crystalGroup = new GameObject("ChimeCrystals").transform;
            crystalGroup.SetParent(root.transform, false);

            var crystalSpecs = new (float x, float z, float h, float yaw, bool cyan)[]
            {
                (-6.8f, -1.5f, 2.8f, 15f, true),
                (6.8f, -1.0f, 2.6f, -20f, false),
                (-7.6f, 5.0f, 3.2f, 40f, false),
                (7.6f, 5.5f, 3.0f, -35f, true),
                (-8.2f, 12.0f, 3.6f, 10f, true),
                (8.2f, 12.5f, 3.4f, -15f, false),
                (-7.4f, 19.5f, 3.1f, 55f, false),
                (7.4f, 19.5f, 3.1f, -55f, true),
                (-4.8f, 23.5f, 3.8f, 20f, true),
                (4.8f, 23.5f, 3.8f, -20f, false),
            };
            for (var i = 0; i < crystalSpecs.Length; i++)
            {
                var spec = crystalSpecs[i];
                var go = new GameObject($"World2_ChimeCrystalCluster_{i:00}");
                go.transform.SetParent(crystalGroup, false);
                go.transform.position = new Vector3(spec.x, 0.25f, spec.z);
                go.transform.rotation = Quaternion.Euler(0f, spec.yaw, 0f);
                go.transform.localScale = new Vector3(1.2f, spec.h, 1.2f);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = crystalMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = spec.cyan ? materials["World2_ChimeCrystalCyan"] : materials["World2_ChimeCrystalViolet"];
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // 4. Visible glowing cyan ping-ring halos on every ART_GrappleAnchor
            var allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
            for (var i = 0; i < allTransforms.Length; i++)
            {
                var tr = allTransforms[i];
                if (tr == null || tr.name != "ART_GrappleAnchor") continue;
                var existingRing = tr.Find("World2_PingAnchorCrystal");
                if (existingRing != null) UnityEngine.Object.DestroyImmediate(existingRing.gameObject);

                var ring = new GameObject("World2_PingAnchorCrystal");
                ring.transform.SetParent(tr, false);
                ring.transform.localPosition = Vector3.zero;
                ring.transform.localScale = new Vector3(0.95f, 1.35f, 0.95f);
                ring.AddComponent<MeshFilter>().sharedMesh = crystalMesh;
                var mr = ring.AddComponent<MeshRenderer>();
                mr.sharedMaterial = materials["World2_ChimeCrystalCyan"];
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // 5. URP Volume + Camera Post-Processing
            var volGo = new GameObject("World2_GlobalPostProcessVolume");
            volGo.transform.SetParent(root.transform, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.sharedProfile = volumeProfile;

            var cam = Camera.main;
            if (cam != null)
            {
                var uacd = cam.GetComponent<UniversalAdditionalCameraData>();
                if (uacd != null)
                {
                    uacd.renderPostProcessing = true;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[World2OpenLandBuilder] Beeping Caves open-land cavern applied and saved cleanly.");
        }

        public static void ApplyToSavedWorld2Batch()
        {
            try
            {
                ApplyToSavedWorld2();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[World2OpenLandBuilder] FAILED: {ex}");
                EditorApplication.Exit(1);
            }
        }

        private static Mesh GetOrCreateCrystalMesh()
        {
            var generated = OrganicMeshFactory.CrystalFacet(1.0f, 0.36f, 6);
            generated.name = "Generated_World2_ChimeCrystal";
            var asset = AssetDatabase.LoadAssetAtPath<Mesh>(CrystalMeshAssetPath);
            if (asset == null)
            {
                AssetDatabase.CreateAsset(generated, CrystalMeshAssetPath);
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

        private static Dictionary<string, Material> BuildCaveMaterials()
        {
            if (!AssetDatabase.IsValidFolder("Assets/SpaceAndCrafts/Art/Environment/BeepingCaves"))
                AssetDatabase.CreateFolder("Assets/SpaceAndCrafts/Art/Environment", "BeepingCaves");
            if (!AssetDatabase.IsValidFolder(MatDir))
                AssetDatabase.CreateFolder("Assets/SpaceAndCrafts/Art/Environment/BeepingCaves", "Materials");

            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var splatShader = Shader.Find("SpaceAndCrafts/World1TerrainSplat") ?? urpLit;

            var splatPath = $"{MatDir}/World2_CaveTerrainSplat.mat";
            var splatMat = AssetDatabase.LoadAssetAtPath<Material>(splatPath);
            if (splatMat == null)
            {
                splatMat = new Material(splatShader) { name = "World2_CaveTerrainSplat" };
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

            if (splatMat.HasProperty("_GrassTint")) splatMat.SetColor("_GrassTint", new Color(0.42f, 0.86f, 0.78f, 1f));
            if (splatMat.HasProperty("_TrailTint")) splatMat.SetColor("_TrailTint", new Color(0.92f, 0.88f, 0.82f, 1f));
            if (splatMat.HasProperty("_CliffTint")) splatMat.SetColor("_CliffTint", new Color(0.44f, 0.50f, 0.78f, 1f));
            if (splatMat.HasProperty("_CourtyardTint")) splatMat.SetColor("_CourtyardTint", new Color(0.76f, 0.74f, 0.96f, 1f));
            EditorUtility.SetDirty(splatMat);
            map["World2_CaveTerrainSplat"] = splatMat;

            Material MakeCrystalMat(string name, Color baseCol, Color emitCol)
            {
                var p = $"{MatDir}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (m == null)
                {
                    m = new Material(urpLit) { name = name };
                    AssetDatabase.CreateAsset(m, p);
                }
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.82f);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.1f);
                if (m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", emitCol);
                }
                EditorUtility.SetDirty(m);
                map[name] = m;
                return m;
            }

            MakeCrystalMat("World2_ChimeCrystalCyan", new Color(0.28f, 0.92f, 1.0f, 1f), new Color(0.22f, 0.85f, 1.15f, 1f));
            MakeCrystalMat("World2_ChimeCrystalViolet", new Color(0.68f, 0.45f, 1.0f, 1f), new Color(0.45f, 0.28f, 0.95f, 1f));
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
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.42f);
            bloom.scatter.Override(0.65f);

            var color = GetOrAdd<ColorAdjustments>();
            color.postExposure.Override(0.15f);
            color.contrast.Override(8f);
            color.saturation.Override(10f);

            EditorUtility.SetDirty(profile);
            return profile;
        }
    }
}
#endif
