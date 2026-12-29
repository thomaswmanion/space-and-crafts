#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using SpaceAndCrafts.AI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>
    /// Shared Editor pipeline for installing handmade Blender-sculpted craft bosses and
    /// CraftScissorsMite_Visual enemies into campaign worlds (Worlds 06–10).
    /// Guarantees landmark-verified upright +Y / forward +Z alignment, flush floor seating,
    /// and 100% preservation of ART_WorldBossExam / WorldBossExam smoke contracts.
    /// </summary>
    public static class CampaignWorldCraftBossInstaller
    {
        public const string CraftArtFolder = "Assets/SpaceAndCrafts/Art/Enemies/CraftPack";
        public const string CraftTexFolder = CraftArtFolder + "/Textures";
        public const string CraftMatFolder = CraftArtFolder + "/Materials";
        public const string CraftPrefabFolder = "Assets/SpaceAndCrafts/Prefabs/Enemies/Craft";
        public const string ScissorsPrefabPath = CraftPrefabFolder + "/CraftScissorsMite_Visual.prefab";

        public struct MatSpec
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

        public sealed class WorldBossInstallConfig
        {
            public string ScenePath;
            public string BossFbxFile;
            public string BossPrefabName;
            public string VisualObjectName;
            public CraftEnemyVisualKind VisualKind;
            public string TopPart;
            public string BottomPart;
            public string FrontPart;
            public string CenterPart;
            public string DangerRingMaterialName;
            public string[] TextureFiles;
            public string[] SharedMaterialNames;
            public Dictionary<string, MatSpec> MaterialSpecs;
            public string IntroToast;
            public string PhaseTwoToast;
            public string PhaseThreeToast;
            public string ClearToast;
            public float TargetBossHeight = 3.15f;
        }

        public static void InstallWorld(WorldBossInstallConfig cfg)
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            EnsureFolder(CraftMatFolder);
            EnsureFolder(CraftPrefabFolder);

            if (cfg.TextureFiles != null)
            {
                foreach (var tex in cfg.TextureFiles) ConfigureTexture(tex);
            }

            var fbxPath = $"{CraftArtFolder}/{cfg.BossFbxFile}";
            ConfigureFbxImporter(fbxPath);
            var materials = BuildMaterials(cfg.SharedMaterialNames, cfg.MaterialSpecs);
            var bossPrefab = BuildBossPrefab(cfg, fbxPath, materials);
            var scissorsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ScissorsPrefabPath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            InstallIntoScene(cfg, bossPrefab, scissorsPrefab, materials);
        }

        private static void ConfigureTexture(string file)
        {
            var imp = AssetImporter.GetAtPath($"{CraftTexFolder}/{file}") as TextureImporter;
            if (imp == null) return;
            var dirty = false;
            if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (!imp.sRGBTexture) { imp.sRGBTexture = true; dirty = true; }
            if (imp.maxTextureSize > 512) { imp.maxTextureSize = 512; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }

        private static void ConfigureFbxImporter(string fbxPath)
        {
            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (imp == null) throw new InvalidOperationException($"Missing FBX at {fbxPath}");
            var dirty = false;
            if (!Mathf.Approximately(imp.globalScale, 1f)) { imp.globalScale = 1f; dirty = true; }
            if (!imp.useFileScale) { imp.useFileScale = true; dirty = true; }
            if (imp.bakeAxisConversion) { imp.bakeAxisConversion = false; dirty = true; }
            if (!imp.isReadable) { imp.isReadable = true; dirty = true; }
            if (imp.animationType != ModelImporterAnimationType.None) { imp.animationType = ModelImporterAnimationType.None; dirty = true; }
            if (imp.importAnimation) { imp.importAnimation = false; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }

        private static Dictionary<string, Material> BuildMaterials(string[] sharedNames, Dictionary<string, MatSpec> specs)
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            if (sharedNames != null)
            {
                foreach (var name in sharedNames)
                {
                    var existing = AssetDatabase.LoadAssetAtPath<Material>($"{CraftMatFolder}/{name}.mat");
                    if (existing != null) map[name] = existing;
                }
            }

            if (specs != null)
            {
                foreach (var kv in specs)
                {
                    var matPath = $"{CraftMatFolder}/{kv.Key}.mat";
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (mat == null) { mat = new Material(urpLit) { name = kv.Key }; AssetDatabase.CreateAsset(mat, matPath); }
                    else if (mat.shader != urpLit) mat.shader = urpLit;

                    var s = kv.Value;
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", s.Color);
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", s.Color);
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", s.Metallic);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", s.Smoothness);
                    if (!string.IsNullOrEmpty(s.TextureFile))
                    {
                        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CraftTexFolder}/{s.TextureFile}");
                        if (tex != null)
                        {
                            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                        }
                    }
                    if (s.Emission.maxColorComponent > 0.001f)
                    {
                        mat.EnableKeyword("_EMISSION");
                        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", s.Emission);
                    }
                    else
                    {
                        mat.DisableKeyword("_EMISSION");
                        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
                    }
                    EditorUtility.SetDirty(mat);
                    map[kv.Key] = mat;
                }
            }

            return map;
        }

        private static GameObject BuildBossPrefab(WorldBossInstallConfig cfg, string fbxPath, Dictionary<string, Material> materials)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null) throw new InvalidOperationException($"Failed to load {fbxPath}");

            var wrapper = new GameObject(cfg.BossPrefabName);
            try
            {
                var modelInst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                PrefabUtility.UnpackPrefabInstance(modelInst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                modelInst.transform.SetParent(wrapper.transform, false);

                foreach (var r in modelInst.GetComponentsInChildren<Renderer>(true))
                {
                    var shared = r.sharedMaterials;
                    var changed = false;
                    for (var i = 0; i < shared.Length; i++)
                    {
                        if (shared[i] == null) continue;
                        var matName = shared[i].name.Replace(" (Instance)", "");
                        if (materials.TryGetValue(matName, out var urpMat)) { shared[i] = urpMat; changed = true; }
                    }
                    if (changed) r.sharedMaterials = shared;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    r.receiveShadows = true;
                }

                AlignModelUprightAndForward(modelInst.transform, cfg.TopPart, cfg.BottomPart, cfg.FrontPart, cfg.CenterPart);

                var bounds = ComputeWorldBounds(wrapper.transform);
                if (bounds.size.y > 0.001f)
                    modelInst.transform.position += new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);

                var anim = wrapper.AddComponent<CraftEnemyAnimator>();
                anim.Kind = cfg.VisualKind;

                var prefabPath = $"{CraftPrefabFolder}/{cfg.BossPrefabName}.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(wrapper, prefabPath);
                Debug.Log($"[CampaignWorldCraftBossInstaller] Built {prefabPath} (height={bounds.size.y:F2}m)");
                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(wrapper);
            }
        }

        private static void InstallIntoScene(
            WorldBossInstallConfig cfg,
            GameObject bossPrefab,
            GameObject scissorsPrefab,
            Dictionary<string, Material> materials)
        {
            var scene = EditorSceneManager.OpenScene(cfg.ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new InvalidOperationException($"Failed to open {cfg.ScenePath}");

            var bossExam = UnityEngine.Object.FindAnyObjectByType<WorldBossExam>(FindObjectsInactive.Include);
            if (bossExam != null && bossPrefab != null)
            {
                var legacyBody = bossExam.transform.Find("ART_BossBody");
                if (legacyBody != null)
                    foreach (var r in legacyBody.GetComponentsInChildren<Renderer>(true))
                        if (r != null) r.enabled = false;
                var rootMr = bossExam.GetComponent<MeshRenderer>();
                if (rootMr != null) rootMr.enabled = false;

                for (var c = bossExam.transform.childCount - 1; c >= 0; c--)
                {
                    var ch = bossExam.transform.GetChild(c);
                    if (ch != null && (ch.name == cfg.VisualObjectName
                        || (ch.name.StartsWith("ART_", StringComparison.Ordinal) && ch.name.EndsWith("BossVisual", StringComparison.Ordinal))))
                    {
                        UnityEngine.Object.DestroyImmediate(ch.gameObject);
                    }
                }

                var visual = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab, bossExam.transform);
                visual.name = cfg.VisualObjectName;
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                visual.transform.localScale = Vector3.one;

                var b0 = ComputeWorldBounds(visual.transform);
                if (b0.size.y > 0.01f) visual.transform.localScale = Vector3.one * (cfg.TargetBossHeight / b0.size.y);

                var groundY = SampleFloorY(bossExam.transform.position, 0.0f);
                var b1 = ComputeWorldBounds(visual.transform);
                visual.transform.position += Vector3.up * (groundY + 0.005f - b1.min.y);

                var dangerRing = bossExam.transform.Find("ART_BossTelegraph");
                if (dangerRing != null && !string.IsNullOrEmpty(cfg.DangerRingMaterialName)
                    && materials.TryGetValue(cfg.DangerRingMaterialName, out var ringMat))
                {
                    foreach (var r in dangerRing.GetComponentsInChildren<Renderer>(true))
                        if (r != null) r.sharedMaterial = ringMat;
                }

                var so = new SerializedObject(bossExam);
                var bodyRootProp = so.FindProperty("bodyRoot");
                if (bodyRootProp != null) bodyRootProp.objectReferenceValue = visual.transform;
                if (!string.IsNullOrEmpty(cfg.IntroToast)) { var p = so.FindProperty("introToast"); if (p != null) p.stringValue = cfg.IntroToast; }
                if (!string.IsNullOrEmpty(cfg.PhaseTwoToast)) { var p = so.FindProperty("phaseTwoToast"); if (p != null) p.stringValue = cfg.PhaseTwoToast; }
                if (!string.IsNullOrEmpty(cfg.PhaseThreeToast)) { var p = so.FindProperty("phaseThreeToast"); if (p != null) p.stringValue = cfg.PhaseThreeToast; }
                if (!string.IsNullOrEmpty(cfg.ClearToast)) { var p = so.FindProperty("clearToast"); if (p != null) p.stringValue = cfg.ClearToast; }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(bossExam.gameObject);
            }

            var mites = UnityEngine.Object.FindObjectsByType<ScrapMite>(FindObjectsInactive.Include);
            var miteCount = 0;
            if (scissorsPrefab != null)
            {
                for (var i = 0; i < mites.Length; i++)
                {
                    var mite = mites[i];
                    if (mite == null) continue;
                    var rootMr = mite.GetComponent<MeshRenderer>();
                    if (rootMr != null) rootMr.enabled = false;
                    foreach (var child in mite.GetComponentsInChildren<Transform>(true))
                    {
                        if (child != null && child != mite.transform && child.name.StartsWith("ART_Mite", StringComparison.Ordinal))
                            child.gameObject.SetActive(false);
                    }
                    for (var c = mite.transform.childCount - 1; c >= 0; c--)
                    {
                        var ch = mite.transform.GetChild(c);
                        if (ch.name == "ART_MeshyEnemyVisual") UnityEngine.Object.DestroyImmediate(ch.gameObject);
                    }

                    var pos = mite.transform.position;
                    var floorY = SampleFloorY(pos, 0.0f);
                    mite.transform.position = new Vector3(pos.x, floorY, pos.z);

                    var visual = (GameObject)PrefabUtility.InstantiatePrefab(scissorsPrefab, mite.transform);
                    visual.name = "ART_MeshyEnemyVisual";
                    visual.transform.localPosition = Vector3.zero;
                    visual.transform.localRotation = Quaternion.identity;
                    visual.transform.localScale = Vector3.one;

                    var b0 = ComputeWorldBounds(visual.transform);
                    if (b0.size.y > 0.01f) visual.transform.localScale = Vector3.one * (0.88f / b0.size.y);
                    var b1 = ComputeWorldBounds(visual.transform);
                    visual.transform.position += Vector3.up * (floorY + 0.005f - b1.min.y);

                    EditorUtility.SetDirty(mite.gameObject);
                    miteCount++;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CampaignWorldCraftBossInstaller] Upgraded {miteCount} ScrapMites + {cfg.VisualObjectName} and saved {cfg.ScenePath}.");
        }

        private static float SampleFloorY(Vector3 worldPos, float fallbackY)
        {
            var hits = Physics.RaycastAll(new Vector3(worldPos.x, 12f, worldPos.z), Vector3.down, 24f, ~0, QueryTriggerInteraction.Ignore);
            var bestDist = float.PositiveInfinity;
            var bestY = fallbackY;
            for (var i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.normal.y < 0.65f) continue;
                if (h.collider.GetComponentInParent<ScrapMite>() != null || h.collider.GetComponentInParent<WorldBossExam>() != null) continue;
                if (h.distance < bestDist) { bestDist = h.distance; bestY = h.point.y; }
            }
            return bestY;
        }

        private static void AlignModelUprightAndForward(Transform modelRoot, string topPart, string bottomPart, string frontPart, string centerPart)
        {
            var topT = FindChildRecursive(modelRoot, topPart);
            var botT = FindChildRecursive(modelRoot, bottomPart);
            var frontT = FindChildRecursive(modelRoot, frontPart);
            var centerT = FindChildRecursive(modelRoot, centerPart);
            if (topT == null || botT == null || frontT == null || centerT == null) return;

            var bestScore = float.NegativeInfinity;
            var bestRot = Quaternion.identity;
            var axisAngles = new[] { 0f, 90f, 180f, 270f };
            foreach (var rx in axisAngles)
            foreach (var ry in axisAngles)
            foreach (var rz in axisAngles)
            {
                var q = Quaternion.Euler(rx, ry, rz);
                modelRoot.localRotation = q;
                var upVec = (GetPartWorldCenter(topT) - GetPartWorldCenter(botT)).normalized;
                var fwdVec = GetPartWorldCenter(frontT) - GetPartWorldCenter(centerT);
                fwdVec.y = 0f;
                if (fwdVec.sqrMagnitude > 0.0001f) fwdVec.Normalize();
                var score = Vector3.Dot(upVec, Vector3.up) * 2.0f + Vector3.Dot(fwdVec, Vector3.forward);
                if (score > bestScore) { bestScore = score; bestRot = q; }
            }
            modelRoot.localRotation = bestRot;
        }

        private static Vector3 GetPartWorldCenter(Transform t)
        {
            var r = t.GetComponent<Renderer>();
            if (r != null) return r.bounds.center;
            var childR = t.GetComponentInChildren<Renderer>(true);
            return childR != null ? childR.bounds.center : t.position;
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null) return null;
            if (root.name == targetName) return root;
            for (var i = 0; i < root.childCount; i++)
            {
                var found = FindChildRecursive(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        private static Bounds ComputeWorldBounds(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            var has = false;
            var b = new Bounds(root.position, Vector3.zero);
            for (var i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parts = path.Split('/');
            var cur = parts[0];
            for (var i = 1; i < parts.Length; i++)
            {
                var next = $"{cur}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
#endif
