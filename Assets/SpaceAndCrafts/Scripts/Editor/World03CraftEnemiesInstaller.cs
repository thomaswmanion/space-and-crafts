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
    /// Builds URP Lit craft materials + reusable prefab for World 3's handmade magnet-and-leaf
    /// boss (Ferro-Frond / Marsh Magnet Warden) and installs handmade craft enemies (Scissors Mites)
    /// & Ferro-Frond cleanly into World03_MagnetMarsh.unity (Leaf Lands — Magnet Marsh).
    /// Preserves 100% of ART_WorldBossExam / WorldBossExam / World03 smoke contracts.
    /// </summary>
    public static class World03CraftEnemiesInstaller
    {
        private const string ScenePath = "Assets/SpaceAndCrafts/Scenes/Worlds/World03_MagnetMarsh.unity";
        private const string CraftArtFolder = "Assets/SpaceAndCrafts/Art/Enemies/CraftPack";
        private const string CraftTexFolder = CraftArtFolder + "/Textures";
        private const string CraftMatFolder = CraftArtFolder + "/Materials";
        private const string CraftPrefabFolder = "Assets/SpaceAndCrafts/Prefabs/Enemies/Craft";
        private const string MagnetBossFbxPath = CraftArtFolder + "/CraftMagnetMarshBoss.fbx";
        private const string MagnetBossPrefabPath = CraftPrefabFolder + "/CraftMagnetMarshBoss_Visual.prefab";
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

        [MenuItem("Space & Crafts/Install World 3 Craft Enemies & Magnet Marsh Boss")]
        public static void InstallAllMenu()
        {
            InstallAll();
        }

        public static void InstallAllBatch()
        {
            try
            {
                InstallAll();
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(0);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[World03CraftEnemiesInstaller] FAILED: {ex}");
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
                throw;
            }
        }

        public static void InstallAll()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            EnsureFolder(CraftMatFolder);
            EnsureFolder(CraftPrefabFolder);

            ConfigureMarshTextures();
            ConfigureMarshBossFbxImporter();
            var materials = BuildMarshBossMaterials();
            var bossPrefab = BuildMarshBossPrefab(materials);
            var scissorsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ScissorsPrefabPath);
            if (scissorsPrefab == null)
            {
                Debug.LogWarning($"[World03CraftEnemiesInstaller] Missing {ScissorsPrefabPath}; run CraftEnemiesSceneInstaller first.");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            InstallIntoWorld03Scene(bossPrefab, scissorsPrefab, materials);
            Debug.Log("[World03CraftEnemiesInstaller] Magnet Marsh Boss & World 3 Craft Scissors Mites installed cleanly!");
        }

        private static void ConfigureMarshTextures()
        {
            var files = new[] { "Craft_LeafFelt_Albedo.png", "Craft_MagnetRed_Albedo.png" };
            foreach (var f in files)
            {
                var path = $"{CraftTexFolder}/{f}";
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                var dirty = false;
                if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; dirty = true; }
                if (!imp.sRGBTexture) { imp.sRGBTexture = true; dirty = true; }
                if (imp.maxTextureSize > 512) { imp.maxTextureSize = 512; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }
        }

        private static void ConfigureMarshBossFbxImporter()
        {
            var imp = AssetImporter.GetAtPath(MagnetBossFbxPath) as ModelImporter;
            if (imp == null)
            {
                throw new InvalidOperationException($"Missing Magnet Marsh Boss FBX at {MagnetBossFbxPath}");
            }

            var dirty = false;
            if (!Mathf.Approximately(imp.globalScale, 1f)) { imp.globalScale = 1f; dirty = true; }
            if (!imp.useFileScale) { imp.useFileScale = true; dirty = true; }
            // Keep bakeAxisConversion = false so Blender's nested Empty hierarchy stays 100% locked together!
            if (imp.bakeAxisConversion) { imp.bakeAxisConversion = false; dirty = true; }
            if (!imp.isReadable) { imp.isReadable = true; dirty = true; }
            if (imp.animationType != ModelImporterAnimationType.None) { imp.animationType = ModelImporterAnimationType.None; dirty = true; }
            if (imp.importAnimation) { imp.importAnimation = false; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }

        private static Dictionary<string, Material> BuildMarshBossMaterials()
        {
            var specs = new Dictionary<string, MatSpec>
            {
                { "Mat_Marsh_LeafFelt", new MatSpec(new Color(0.95f, 1.0f, 0.95f), 0.0f, 0.28f, "Craft_LeafFelt_Albedo.png") },
                { "Mat_Marsh_LimeLeaf", new MatSpec(new Color(0.48f, 0.85f, 0.28f), 0.0f, 0.36f) },
                { "Mat_Marsh_MagnetRed", new MatSpec(new Color(1.0f, 0.96f, 0.96f), 0.14f, 0.66f, "Craft_MagnetRed_Albedo.png") },
                { "Mat_Marsh_CopperCoil", new MatSpec(new Color(0.86f, 0.46f, 0.22f), 0.72f, 0.68f) },
                { "Mat_Marsh_LodestoneGlow", new MatSpec(new Color(0.32f, 1.0f, 0.66f), 0.12f, 0.86f, null, new Color(0.32f, 1.0f, 0.66f) * 1.55f) },
                { "Mat_Marsh_EyeGlow", new MatSpec(new Color(1.0f, 0.86f, 0.22f), 0.05f, 0.82f, null, new Color(1.0f, 0.86f, 0.22f) * 1.75f) },
                { "Mat_Marsh_PipBulb", new MatSpec(new Color(0.32f, 1.0f, 0.66f), 0.05f, 0.80f, null, new Color(0.32f, 1.0f, 0.66f) * 1.65f) },
                { "Mat_Marsh_DangerRing", new MatSpec(new Color(1.0f, 0.34f, 0.26f), 0.0f, 0.55f, null, new Color(1.0f, 0.34f, 0.26f) * 1.55f) },
            };

            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

            foreach (var sharedName in new[] { "Mat_Craft_CardboardKraft", "Mat_Craft_WoodDowel", "Mat_Craft_BrassMetal", "Mat_Craft_BrushedSteel", "Mat_Craft_Charcoal" })
            {
                var existing = AssetDatabase.LoadAssetAtPath<Material>($"{CraftMatFolder}/{sharedName}.mat");
                if (existing != null) map[sharedName] = existing;
            }

            foreach (var kv in specs)
            {
                var matPath = $"{CraftMatFolder}/{kv.Key}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(urpLit) { name = kv.Key };
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else if (mat.shader != urpLit)
                {
                    mat.shader = urpLit;
                }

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

        private static GameObject BuildMarshBossPrefab(Dictionary<string, Material> materials)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(MagnetBossFbxPath);
            if (fbx == null)
            {
                throw new InvalidOperationException($"Failed to load {MagnetBossFbxPath}");
            }

            var wrapper = new GameObject("CraftMagnetMarshBoss_Visual");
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
                        if (materials.TryGetValue(matName, out var urpMat))
                        {
                            shared[i] = urpMat;
                            changed = true;
                        }
                    }
                    if (changed) r.sharedMaterials = shared;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    r.receiveShadows = true;
                }

                // Landmark-verified upright (+Y) and forward (+Z) orientation!
                AlignModelUprightAndForward(modelInst.transform,
                    topPart: "MagnetCrown_Tip_L",
                    bottomPart: "MossBoot_L",
                    frontPart: "MagnetCoreGem",
                    centerPart: "MossBarrel");

                var bounds = ComputeWorldBounds(wrapper.transform);
                if (bounds.size.y > 0.001f)
                {
                    modelInst.transform.position += new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
                }

                var anim = wrapper.AddComponent<CraftEnemyAnimator>();
                anim.Kind = CraftEnemyVisualKind.MagnetMarshBoss;

                var prefab = PrefabUtility.SaveAsPrefabAsset(wrapper, MagnetBossPrefabPath);
                Debug.Log($"[World03CraftEnemiesInstaller] Built {MagnetBossPrefabPath} (height={bounds.size.y:F2}m)");
                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(wrapper);
            }
        }

        private static void InstallIntoWorld03Scene(
            GameObject bossPrefab,
            GameObject scissorsPrefab,
            Dictionary<string, Material> materials)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                throw new InvalidOperationException($"Failed to open {ScenePath}");
            }

            // 1. Upgrade ART_WorldBossExam -> Handmade Magnet-Leaf Craft Boss (Ferro-Frond)!
            var bossExam = UnityEngine.Object.FindAnyObjectByType<WorldBossExam>(FindObjectsInactive.Include);
            if (bossExam != null && bossPrefab != null)
            {
                var legacyBody = bossExam.transform.Find("ART_BossBody");
                if (legacyBody != null)
                {
                    foreach (var r in legacyBody.GetComponentsInChildren<Renderer>(true))
                        if (r != null) r.enabled = false;
                }
                var rootMr = bossExam.GetComponent<MeshRenderer>();
                if (rootMr != null) rootMr.enabled = false;

                var existingVisual = bossExam.transform.Find("ART_MagnetMarshBossVisual");
                if (existingVisual != null) UnityEngine.Object.DestroyImmediate(existingVisual.gameObject);

                var visual = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab, bossExam.transform);
                visual.name = "ART_MagnetMarshBossVisual";
                visual.transform.localPosition = Vector3.zero;
                // Face -Z directly toward Splat approaching from z=-2 toward boss at z=16!
                visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                visual.transform.localScale = Vector3.one;

                var b0 = ComputeWorldBounds(visual.transform);
                if (b0.size.y > 0.01f)
                {
                    visual.transform.localScale = Vector3.one * (3.15f / b0.size.y);
                }

                var groundY = SampleMarshFloorY(bossExam.transform.position, 0.0f);
                var b1 = ComputeWorldBounds(visual.transform);
                visual.transform.position += Vector3.up * (groundY + 0.005f - b1.min.y);

                var dangerRing = bossExam.transform.Find("ART_BossTelegraph");
                if (dangerRing != null && materials.TryGetValue("Mat_Marsh_DangerRing", out var ringMat))
                {
                    foreach (var r in dangerRing.GetComponentsInChildren<Renderer>(true))
                        if (r != null) r.sharedMaterial = ringMat;
                }

                var so = new SerializedObject(bossExam);
                var bodyRootProp = so.FindProperty("bodyRoot");
                if (bodyRootProp != null) bodyRootProp.objectReferenceValue = visual.transform;
                var introProp = so.FindProperty("introToast");
                if (introProp != null) introProp.stringValue = "Ferro-Frond locks the marsh — use your Junk Magnet Gauntlet!";
                var p2Prop = so.FindProperty("phaseTwoToast");
                if (p2Prop != null) p2Prop.stringValue = "Ferro-Frond reverses polarity — watch the magnet slam!";
                var p3Prop = so.FindProperty("phaseThreeToast");
                if (p3Prop != null) p3Prop.stringValue = "Final magnetic surge — flip the last core!";
                var clearProp = so.FindProperty("clearToast");
                if (clearProp != null) clearProp.stringValue = "Ferro-Frond calms — the Leaf Lands gateway blooms open!";
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(bossExam.gameObject);

                var bFinal = ComputeWorldBounds(visual.transform);
                Debug.Log($"[World03CraftEnemiesInstaller] Installed Magnet Marsh Boss on {bossExam.name} (height={bFinal.size.y:F2}m, minY={bFinal.min.y:F3}m, groundY={groundY:F3}m)");
            }
            else
            {
                Debug.LogWarning("[World03CraftEnemiesInstaller] ART_WorldBossExam not found in World03_MagnetMarsh!");
            }

            // 2. Upgrade ALL 7 World 3 ScrapMites to Handmade Craft Scissors Mites seated on the marsh floor!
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
                        if (child == null || child == mite.transform) continue;
                        if (child.name.StartsWith("ART_Mite", StringComparison.Ordinal))
                        {
                            child.gameObject.SetActive(false);
                        }
                    }

                    for (var c = mite.transform.childCount - 1; c >= 0; c--)
                    {
                        var ch = mite.transform.GetChild(c);
                        if (ch.name == "ART_MeshyEnemyVisual")
                            UnityEngine.Object.DestroyImmediate(ch.gameObject);
                    }

                    var pos = mite.transform.position;
                    var floorY = SampleMarshFloorY(pos, 0.0f);
                    mite.transform.position = new Vector3(pos.x, floorY, pos.z);

                    var visual = (GameObject)PrefabUtility.InstantiatePrefab(scissorsPrefab, mite.transform);
                    visual.name = "ART_MeshyEnemyVisual";
                    visual.transform.localPosition = Vector3.zero;
                    visual.transform.localRotation = Quaternion.identity;
                    visual.transform.localScale = Vector3.one;

                    var b0 = ComputeWorldBounds(visual.transform);
                    if (b0.size.y > 0.01f)
                    {
                        visual.transform.localScale = Vector3.one * (0.88f / b0.size.y);
                    }
                    var b1 = ComputeWorldBounds(visual.transform);
                    visual.transform.position += Vector3.up * (floorY + 0.005f - b1.min.y);

                    EditorUtility.SetDirty(mite.gameObject);
                    miteCount++;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[World03CraftEnemiesInstaller] Upgraded {miteCount} World 3 ScrapMites + Magnet Marsh Boss and saved {ScenePath}.");
        }

        private static float SampleMarshFloorY(Vector3 worldPos, float fallbackY)
        {
            var hits = Physics.RaycastAll(new Vector3(worldPos.x, 12f, worldPos.z), Vector3.down, 24f, ~0, QueryTriggerInteraction.Ignore);
            var bestDist = float.PositiveInfinity;
            var bestY = fallbackY;
            for (var i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.normal.y < 0.65f) continue;
                if (h.collider.GetComponentInParent<ScrapMite>() != null) continue;
                if (h.collider.GetComponentInParent<WorldBossExam>() != null) continue;
                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    bestY = h.point.y;
                }
            }
            return bestY;
        }

        private static void AlignModelUprightAndForward(
            Transform modelRoot,
            string topPart,
            string bottomPart,
            string frontPart,
            string centerPart)
        {
            var topT = FindChildRecursive(modelRoot, topPart);
            var botT = FindChildRecursive(modelRoot, bottomPart);
            var frontT = FindChildRecursive(modelRoot, frontPart);
            var centerT = FindChildRecursive(modelRoot, centerPart);
            if (topT == null || botT == null || frontT == null || centerT == null)
            {
                Debug.LogWarning($"[World03CraftEnemiesInstaller] Landmark missing on {modelRoot.name}: top={topT!=null} bot={botT!=null} front={frontT!=null} center={centerT!=null}");
                return;
            }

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
                if (score > bestScore)
                {
                    bestScore = score;
                    bestRot = q;
                }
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
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
#endif
