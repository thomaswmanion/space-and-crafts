#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>
    /// Adds low, collidable bunting rails to the existing grounded Rainbow Creek bridge.
    /// They mark the safe line across the valley and keep the bridge an ordinary walk,
    /// while leaving its authored land route, deck, and craft interaction unchanged.
    /// </summary>
    public static class InstallCreekBridgeGuardrailsIter2290
    {
        private const string ScenePath = "Assets/SpaceAndCrafts/Scenes/RainbowWorld/RainbowWorld_Arrival.unity";
        private const string FenceModelPath = "Assets/SpaceAndCrafts/Art/Environment/RainbowKingdom/Models/World1_TrailFenceBunting.fbx";
        private const string RootName = "ART_CreekBridge_Guardrails_Iter2290";
        private const float StartZ = 29.5f;
        private const float EndZ = 36.8f;
        private const float SideX = 1.85f;
        private const float DeckHalfWidth = 2.25f;
        private const float SegmentLength = 2.42f;

        [MenuItem("Space & Crafts/Install Rainbow Creek Bridge Guardrails (Iter 2290)")]
        public static void Install()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != ScenePath)
                throw new InvalidOperationException("Open the saved Rainbow Kingdom Arrival scene before installing the bridge rails.");

            var walkway = GameObject.Find("World1_CreekCraftWalkway");
            var deck = walkway != null ? walkway.GetComponent<MeshCollider>() : null;
            if (walkway == null || deck == null || !deck.enabled || deck.sharedMesh == null)
                throw new InvalidOperationException("Rainbow Creek's deployed walk mesh is missing; refusing to place rails without verified deck support.");

            var fencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FenceModelPath);
            var sample = fencePrefab != null ? fencePrefab.GetComponentInChildren<Renderer>(true) : null;
            if (fencePrefab == null || sample == null)
                throw new InvalidOperationException("Existing World1_TrailFenceBunting model or renderer is missing.");

            var sourceBounds = sample.localBounds;
            if (sourceBounds.size.x <= 0.1f || sourceBounds.size.y <= 0.1f)
                throw new InvalidOperationException($"Bunting fence source dimensions are invalid: {sourceBounds.size}.");

            var parent = walkway.transform.parent;
            if (parent == null || parent.gameObject.scene != scene)
                throw new InvalidOperationException("Rainbow Creek bridge is not in the saved Arrival scene hierarchy.");

            var existing = parent.Find(RootName);
            if (existing != null)
                Undo.DestroyObjectImmediate(existing.gameObject);

            var group = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(group, "Install Rainbow Creek bridge guardrails");
            group.transform.SetParent(parent, false);
            group.transform.localPosition = Vector3.zero;
            group.transform.localRotation = Quaternion.identity;
            group.transform.localScale = Vector3.one;

            var span = EndZ - StartZ;
            var segmentCount = Mathf.CeilToInt(span / SegmentLength);
            var step = span / segmentCount;
            var made = 0;
            for (var sideIndex = -1; sideIndex <= 1; sideIndex += 2)
            {
                for (var index = 0; index < segmentCount; index++)
                {
                    var z0 = StartZ + index * step;
                    var z1 = StartZ + (index + 1) * step;
                    var z = (z0 + z1) * 0.5f;
                    var x = sideIndex * SideX;
                    if (!TryDeckY(deck, x, z0, out var y0) || !TryDeckY(deck, x, z1, out var y1)
                        || !TryDeckY(deck, x, z, out var deckY))
                        throw new InvalidOperationException($"Bridge collider did not support rail {sideIndex}/{index} within its authored deck at x={x:F2}, z={z:F2}.");

                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(fencePrefab, scene);
                    if (instance == null)
                        throw new InvalidOperationException("Could not instantiate the existing bunting fence model.");
                    PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    Undo.RegisterCreatedObjectUndo(instance, "Create Rainbow Creek bridge rail segment");
                    instance.name = $"ART_CreekBridge_BuntingRail_{(sideIndex < 0 ? "L" : "R")}_{index + 1:00}";
                    instance.transform.SetParent(group.transform, false);

                    var direction = new Vector3(0f, y1 - y0, z1 - z0).normalized;
                    var rotation = Quaternion.LookRotation(direction, Vector3.up) * Quaternion.Euler(0f, -90f, 0f);
                    instance.transform.SetPositionAndRotation(new Vector3(x, deckY, z), rotation);
                    instance.transform.localScale = new Vector3(step / sourceBounds.size.x, 1f, 1f);

                    var renderer = instance.GetComponentInChildren<Renderer>(true);
                    if (renderer == null)
                        throw new InvalidOperationException($"Bunting rail '{instance.name}' lost its renderer during setup.");
                    // Seat the existing model's lower edge directly on the sampled deck.
                    instance.transform.position += Vector3.up * (deckY - renderer.bounds.min.y);

                    var barrier = instance.AddComponent<BoxCollider>();
                    barrier.center = new Vector3(sourceBounds.center.x, sourceBounds.center.y, sourceBounds.center.z);
                    barrier.size = new Vector3(sourceBounds.size.x, Mathf.Max(0.82f, sourceBounds.size.y), Mathf.Max(0.30f, sourceBounds.size.z));

                    var railBounds = barrier.bounds;
                    if (railBounds.min.x <= -DeckHalfWidth + 0.05f || railBounds.max.x >= DeckHalfWidth - 0.05f)
                        throw new InvalidOperationException($"Rail '{instance.name}' transformed bounds {railBounds} exceed the authored deck width.");
                    made++;
                }
            }

            if (made != segmentCount * 2)
                throw new InvalidOperationException($"Expected {segmentCount * 2} creek bridge rails, created {made}.");

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Failed to save Rainbow Kingdom after installing bridge guardrails.");
            Debug.Log($"[Iter2290BridgeRails] Installed {made} grounded, collidable bunting segments on both sides of Rainbow Creek; deck remains {DeckHalfWidth * 2f:F2} m wide.");
        }

        private static bool TryDeckY(Collider deck, float x, float z, out float y)
        {
            var origin = new Vector3(x, deck.bounds.max.y + 2f, z);
            if (deck.Raycast(new Ray(origin, Vector3.down), out var hit, deck.bounds.size.y + 4f))
            {
                y = hit.point.y;
                return true;
            }

            y = 0f;
            return false;
        }
    }
}
#endif
