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
    /// Builds URP Lit craft materials + reusable prefab for World 4's handmade Bubble Bazaar
    /// boss (Suds-Pop Sultan) and installs handmade craft enemies (Scissors Mites) & Suds-Pop
    /// Sultan cleanly into World04_BubbleBazaar.unity.
    /// Preserves 100% of ART_WorldBossExam / WorldBossExam / World04 smoke contracts.
    /// </summary>
    public static class World04CraftEnemiesInstaller
    {
        private const string ScenePath = "Assets/SpaceAndCrafts/Scenes/Worlds/World04_BubbleBazaar.unity";
        private const string CraftArtFolder = "Assets/SpaceAndCrafts/Art/Enemies/CraftPack";
        private const string CraftTexFolder = CraftArtFolder + "/Textures";
        private const string CraftMatFolder = CraftArtFolder + "/Materials";
        private const string CraftPrefabFolder = "Assets/SpaceAndCrafts/Prefabs/Enemies/Craft";
        private const string BossFbxPath = CraftArtFolder + "/CraftBubbleBazaarBoss.fbx";
        private const string BossPrefabPath = CraftPrefabFolder + "/CraftBubbleBazaarBoss_Visual.prefab";
        private const string ScissorsPrefabPath = CraftPrefabFolder + "/CraftScissorsMite_Visual.prefab";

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

        [MenuItem("Space & Crafts/Install World 4 Craft Enemies & Bubble Bazaar Boss")]
        public static void InstallAllMenu() => InstallAll();

        public static void InstallAllBatch()
        {
            try
            {
                InstallAll();
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[World04CraftEnemiesInstaller] FAILED: {ex}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        public static void InstallAll()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            EnsureFolder(CraftMatFolder);
            EnsureFolder(CraftPrefabFolder);

            ConfigureTexture("Craft_BazaarStripe_Albedo.png");
            ConfigureFbxImporter(BossFbxPath);
            var materials = BuildBossMaterials();
            var bossPrefab = BuildBossPrefab(materials);
            var scissorsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ScissorsPrefabPath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            InstallIntoWorld04Scene(bossPrefab, scissorsPrefab, materials);
            Debug.Log("[World04CraftEnemiesInstaller] Suds-Pop Sultan & World 4 Craft Scissors Mites installed cleanly!");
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

        private static Dictionary<string, Material> BuildBossMaterials()
        {
            var specs = new Dictionary<string, MatSpec>
            {
                { "Mat_Bazaar_StripePaper", new MatSpec(Color.white, 0.0f, 0.36f, "Craft_BazaarStripe_Albedo.png") },
                { "Mat_Bazaar_AquaCraft", new MatSpec(new Color(0.20f, 0.82f, 0.90f), 0.06f, 0.56f) },
                { "Mat_Bazaar_MagentaFelt", new MatSpec(new Color(0.92f, 0.30f, 0.64f), 0.0f, 0.34f) },
                { "Mat_Bazaar_BubblePearl", new MatSpec(new Color(0.62f, 0.96f, 1.0f), 0.14f, 0.90f, null, new Color(0.45f, 0.90f, 1.0f) * 1.45f) },
                { "Mat_Bazaar_EyeGlow", new MatSpec(new Color(1.0f, 0.88f, 0.32f), 0.05f, 0.82f, null, new Color(1.0f, 0.88f, 0.32f) * 1.75f) },
                { "Mat_Bazaar_PipBulb", new MatSpec(new Color(1.0f, 0.48f, 0.84f), 0.05f, 0.80f, null, new Color(1.0f, 0.48f, 0.84f) * 1.65f) },
                { "Mat_Bazaar_DangerRing", new MatSpec(new Color(0.96f, 0.38f, 0.78f), 0.0f, 0.55f, null, new Color(0.96f, 0.38f, 0.78f) * 1.55f) },
            };

            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            foreach (var sharedName in new[] { "Mat_Craft_BrassMetal", "Mat_Craft_WoodDowel", "Mat_Craft_Charcoal" })
            {
                var existing = AssetDatabase.LoadAssetAtPath<Material>($"{CraftMatFolder}/{sharedName}.mat");
                if (existing != null) map[sharedName] = existing;
            }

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
            return map;
        }

        private static GameObject BuildBossPrefab(Dictionary<string, Material> materials)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(BossFbxPath);
            if (fbx == null) throw new InvalidOperationException($"Failed to load {BossFbxPath}");

            var wrapper = new GameObject("CraftBubbleBazaarBoss_Visual");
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

                AlignModelUprightAndForward(modelInst.transform,
                    topPart: "BubbleWandCrown",
                    bottomPart: "BubbleBoot_L",
                    frontPart: "WardenChimeCrystal",
                    centerPart: "BazaarLanternBody");

                var bounds = ComputeWorldBounds(wrapper.transform);
                if (bounds.size.y > 0.001f)
                    modelInst.transform.position += new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);

                var anim = wrapper.AddComponent<CraftEnemyAnimator>();
                anim.Kind = CraftEnemyVisualKind.BubbleBazaarBoss;

                var prefab = PrefabUtility.SaveAsPrefabAsset(wrapper, BossPrefabPath);
                Debug.Log($"[World04CraftEnemiesInstaller] Built {BossPrefabPath} (height={bounds.size.y:F2}m)");
                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(wrapper);
            }
        }

        private static void InstallIntoWorld04Scene(GameObject bossPrefab, GameObject scissorsPrefab, Dictionary<string, Material> materials)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new InvalidOperationException($"Failed to open {ScenePath}");

            var bossExam = UnityEngine.Object.FindAnyObjectByType<WorldBossExam>(FindObjectsInactive.Include);
            if (bossExam != null && bossPrefab != null)
            {
                var legacyBody = bossExam.transform.Find("ART_BossBody");
                if (legacyBody != null)
                    foreach (var r in legacyBody.GetComponentsInChildren<Renderer>(true))
                        if (r != null) r.enabled = false;
                var rootMr = bossExam.GetComponent<MeshRenderer>();
                if (rootMr != null) rootMr.enabled = false;

                var existingVisual = bossExam.transform.Find("ART_BubbleBazaarBossVisual");
                if (existingVisual != null) UnityEngine.Object.DestroyImmediate(existingVisual.gameObject);

                var visual = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab, bossExam.transform);
                visual.name = "ART_BubbleBazaarBossVisual";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                visual.transform.localScale = Vector3.one;

                var b0 = ComputeWorldBounds(visual.transform);
                if (b0.size.y > 0.01f) visual.transform.localScale = Vector3.one * (3.15f / b0.size.y);

                var groundY = SampleFloorY(bossExam.transform.position, 0.0f);
                var b1 = ComputeWorldBounds(visual.transform);
                visual.transform.position += Vector3.up * (groundY + 0.005f - b1.min.y);

                var dangerRing = bossExam.transform.Find("ART_BossTelegraph");
                if (dangerRing != null && materials.TryGetValue("Mat_Bazaar_DangerRing", out var ringMat))
                    foreach (var r in dangerRing.GetComponentsInChildren<Renderer>(true))
                        if (r != null) r.sharedMaterial = ringMat;

                var so = new SerializedObject(bossExam);
                var bodyRootProp = so.FindProperty("bodyRoot");
                if (bodyRootProp != null) bodyRootProp.objectReferenceValue = visual.transform;
                var introProp = so.FindProperty("introToast");
                if (introProp != null) introProp.stringValue = "Suds-Pop Sultan guards the market — ride your Paint Bubble Raft!";
                var p2Prop = so.FindProperty("phaseTwoToast");
                if (p2Prop != null) p2Prop.stringValue = "Suds-Pop Sultan swirls faster — dodge the bubble slam!";
                var p3Prop = so.FindProperty("phaseThreeToast");
                if (p3Prop != null) p3Prop.stringValue = "Final soap storm — pop the last bubble pearl!";
                var clearProp = so.FindProperty("clearToast");
                if (clearProp != null) clearProp.stringValue = "Bazaar winds calm — the rainbow to Clockwork Crater opens!";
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
            Debug.Log($"[World04CraftEnemiesInstaller] Upgraded {miteCount} World 4 ScrapMites + Suds-Pop Sultan and saved {ScenePath}.");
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
