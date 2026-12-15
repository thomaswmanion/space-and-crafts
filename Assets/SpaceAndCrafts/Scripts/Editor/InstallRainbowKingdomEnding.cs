#if UNITY_EDITOR
using System;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>
    /// Idempotently installs the review-only rescue studies into Arrival, after
    /// verifying that every footprint is supported by walkable scene ground.
    /// </summary>
    public static class InstallRainbowKingdomEnding
    {
        private const string ScenePath = "Assets/SpaceAndCrafts/Scenes/RainbowWorld/RainbowWorld_Arrival.unity";
        private const string AssetRoot = "Assets/SpaceAndCrafts/Art/Environment/RainbowKingdom/RoyalRescueConcepts/";
        private const string RestraintMaterialPath = AssetRoot + "Materials/ReviewOnly_WashiBinding.mat";
        private const string RootName = "ART_RainbowKingdomEnding_ReviewStudies";
        private const float WalkableNormalY = 0.65f;

        [MenuItem("Space & Crafts/Install Rainbow Kingdom Ending Studies %#&k")]
        public static void InstallMenu() => InstallAndLog();

        public static void InstallAndLog()
        {
            try
            {
                Install();
            }
            catch (Exception exception)
            {
                Debug.LogError("[RainbowKingdomEnding] Install failed: " + exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        public static void Install()
        {
            if (!System.IO.File.Exists(ScenePath)) throw new InvalidOperationException("Arrival scene is missing.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var boss = UnityEngine.Object.FindAnyObjectByType<ScrapStormSentinel>(FindObjectsInactive.Include);
            if (boss == null) throw new InvalidOperationException("Rattle/ScrapStormSentinel is missing from Arrival.");

            var kingAsset = LoadStudy("RainbowKing_RescueCharacter_Study.fbx");
            var castleAsset = LoadStudy("RainbowGatehouse_CastleLandmark_Study.fbx");
            var shipAsset = LoadStudy("RainbowScoutship_SmallCraft_Study.fbx");

            var systems = GameObject.Find("ArrivalSystems");
            if (systems == null) throw new InvalidOperationException("ArrivalSystems is missing; install Arrival gameplay systems first.");

            var gateway = GameObject.Find("TEMP_ART_RainbowGateway_Primary");
            var forward = gateway != null ? boss.transform.position - gateway.transform.position : Vector3.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            Physics.SyncTransforms();
            if (!TryFindGroundedPair(boss.transform.position, forward, right, out var castlePosition, out var shipPosition))
                throw new InvalidOperationException("No supported ground footprint found near Rattle for both studies. Scene was not modified.");

            var oldRoot = GameObject.Find(RootName);
            if (oldRoot != null) UnityEngine.Object.DestroyImmediate(oldRoot);
            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Install Rainbow Kingdom ending studies");
            root.transform.position = Vector3.zero;

            var castle = SpawnStudy(castleAsset, "RainbowGatehouse_CastleLandmark_Study", root.transform,
                castlePosition, Quaternion.LookRotation(-forward, Vector3.up), 1f);
            var king = new GameObject("RainbowKing_RescueRoot");
            Undo.RegisterCreatedObjectUndo(king, "Place Rainbow King rescue root");
            king.transform.SetParent(castle.transform, false);
            king.transform.localPosition = new Vector3(0f, 0f, -0.16f);
            var kingVisual = SpawnStudy(kingAsset, "RainbowKing_RescueCharacter_Study", king.transform,
                Vector3.zero, Quaternion.Euler(90f, 0f, 0f), 0.62f);
            var restraint = CreateRestraint(king.transform);
            restraint.transform.localScale = Vector3.one * 0.62f;
            restraint.transform.localRotation = kingVisual.transform.localRotation;
            var ship = SpawnStudy(shipAsset, "RainbowScoutship_SmallCraft_Study", root.transform,
                shipPosition, Quaternion.LookRotation(forward, Vector3.up), 0.82f);
            ship.SetActive(false);

            var director = systems.GetComponent<RainbowKingdomEndingDirector>();
            if (director == null) director = Undo.AddComponent<RainbowKingdomEndingDirector>(systems);
            var serialized = new SerializedObject(director);
            serialized.FindProperty("requiredBossId").stringValue = RainbowKingdomEndingDirector.RattleBossId;
            serialized.FindProperty("spaceshipId").stringValue = RainbowKingdomEndingDirector.ScoutshipId;
            serialized.FindProperty("kingRoot").objectReferenceValue = king.transform;
            serialized.FindProperty("kingVisualRoot").objectReferenceValue = kingVisual.transform;
            serialized.FindProperty("restraintRoot").objectReferenceValue = restraint.transform;
            serialized.FindProperty("shipRoot").objectReferenceValue = ship.transform;
            serialized.FindProperty("kingLeftArm").objectReferenceValue = FindDescendantContaining(kingVisual.transform, "King_TealFeltSleeve_L");
            serialized.FindProperty("kingRightArm").objectReferenceValue = FindDescendantContaining(kingVisual.transform, "King_TealFeltSleeve_R");
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Unity reported that the Arrival scene could not be saved.");
            AssetDatabase.SaveAssets();
            Debug.Log($"[RainbowKingdomEnding] Installed unapproved King/gatehouse/ship studies on sampled ground near Rattle. Gatehouse={castle.transform.position:F2}, scoutship={ship.transform.position:F2}. Review root: {RootName}. This is scene wiring, not runtime verification.");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static GameObject LoadStudy(string filename)
        {
            var path = AssetRoot + filename;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || asset.GetComponentInChildren<Renderer>(true) == null)
                throw new InvalidOperationException("Missing model or renderers: " + path);
            return asset;
        }

        private static Transform FindDescendantContaining(Transform root, string nameFragment)
        {
            for (var i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                if (child.name.IndexOf(nameFragment, StringComparison.OrdinalIgnoreCase) >= 0) return child;
                var nested = FindDescendantContaining(child, nameFragment);
                if (nested != null) return nested;
            }
            return null;
        }

        private static bool TryFindGroundedPair(Vector3 bossPosition, Vector3 forward, Vector3 right,
            out Vector3 castlePosition, out Vector3 shipPosition)
        {
            // Search modestly around the arena instead of assuming graybox coordinates
            // or placing any rescue prop over a drop.
            // Keep the rescue landmark clearly beyond Rattle's strike space so
            // the boss and captive do not collapse into one foreground silhouette.
            // Still walk the candidates inward as a fallback when outer ground is sloped.
            var alongOffsets = new[] { 7.2f, 6.4f, 8.0f, 4.8f, 3.4f };
            var sideOffsets = new[] { 0f, -1.5f, 1.5f, -3.0f, 3.0f };
            foreach (var along in alongOffsets)
            foreach (var side in sideOffsets)
            {
                var castleProbe = bossPosition - forward * along + right * side;
                if (!TryGround(castleProbe, out var castleGround)) continue;
                var shipProbe = castleGround + right * 6.4f + forward * 0.4f;
                if (!TryGround(shipProbe, out var shipGround)) continue;
                if (!FootprintSupported(castleGround, right, forward, 2.05f, 1.1f)) continue;
                if (!FootprintSupported(shipGround, right, forward, 1.91f, 1.82f)) continue;
                castlePosition = castleGround;
                shipPosition = shipGround;
                return true;
            }

            castlePosition = shipPosition = default;
            return false;
        }

        private static bool FootprintSupported(Vector3 center, Vector3 right, Vector3 forward, float halfWidth, float halfDepth)
        {
            var corners = new[]
            {
                center + right * halfWidth + forward * halfDepth,
                center + right * halfWidth - forward * halfDepth,
                center - right * halfWidth + forward * halfDepth,
                center - right * halfWidth - forward * halfDepth,
                center + right * halfWidth,
                center - right * halfWidth,
                center + forward * halfDepth,
                center - forward * halfDepth,
            };
            var minY = float.PositiveInfinity;
            var maxY = float.NegativeInfinity;
            foreach (var corner in corners)
            {
                if (!TryGround(corner, out var ground)) return false;
                minY = Mathf.Min(minY, ground.y);
                maxY = Mathf.Max(maxY, ground.y);
            }
            return maxY - minY <= 0.65f;
        }

        private static bool TryGround(Vector3 point, out Vector3 ground)
        {
            var origin = point + Vector3.up * 12f;
            var hits = Physics.RaycastAll(origin, Vector3.down, 36f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.normal.y < WalkableNormalY) continue;
                if (hit.collider.GetComponentInParent<ScrapStormSentinel>() != null) continue;
                ground = hit.point;
                return true;
            }
            ground = default;
            return false;
        }

        private static GameObject SpawnStudy(GameObject asset, string objectName, Transform parent,
            Vector3 position, Quaternion rotation, float scale)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            Undo.RegisterCreatedObjectUndo(instance, "Place " + objectName);
            instance.name = objectName;
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = position;
            instance.transform.localRotation = rotation;
            instance.transform.localScale = Vector3.one * scale;
            return instance;
        }

        private static GameObject CreateRestraint(Transform king)
        {
            var restraint = new GameObject("ReviewOnly_CardstockRestraints");
            restraint.transform.SetParent(king, false);
            restraint.transform.localPosition = new Vector3(0f, 0.92f, 0.35f);
            var material = AssetDatabase.LoadAssetAtPath<Material>(RestraintMaterialPath);
            if (material == null)
            {
                var folder = AssetRoot + "Materials";
                if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(AssetRoot.TrimEnd('/'), "Materials");
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader == null) throw new InvalidOperationException("Could not find a shader for the review restraint material.");
                material = new Material(shader)
                {
                    name = "ReviewOnly_WashiBinding",
                    color = new Color(0.96f, 0.56f, 0.30f, 1f)
                };
                AssetDatabase.CreateAsset(material, RestraintMaterialPath);
            }
            for (var i = 0; i < 3; i++)
            {
                var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = "WashiBinding_" + (i + 1);
                strip.transform.SetParent(restraint.transform, false);
                strip.transform.localPosition = new Vector3(0f, (i - 1) * 0.24f, 0f);
                strip.transform.localRotation = Quaternion.Euler(0f, 0f, i == 1 ? 0f : (i == 0 ? 14f : -14f));
                strip.transform.localScale = new Vector3(1.08f, 0.095f, 0.055f);
                UnityEngine.Object.DestroyImmediate(strip.GetComponent<Collider>());
                strip.GetComponent<Renderer>().sharedMaterial = material;
            }
            return restraint;
        }
    }
}
#endif
