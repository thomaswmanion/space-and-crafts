#if UNITY_EDITOR
using System;
using SpaceAndCrafts.Art;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>
    /// Copies the reviewed Iter2280 bill into production art and attaches it to
    /// any installed Meshy Splat cap. The Organic fallback already has its own
    /// authored backwards cap and is intentionally left unchanged.
    /// </summary>
    public static class SplatBackwardCapBillProduction
    {
        public const string ReviewMeshPath =
            "Assets/SpaceAndCrafts/Art/Characters/Splat/ReviewOnly/Iter2280_BackwardCapBill/Splat_BackwardCapBill_Candidate_Iter2280.asset";
        public const string ProductionMeshPath =
            "Assets/SpaceAndCrafts/Art/Characters/Splat/OdysseyHero/Splat_BackwardCapBill_Iter2280.asset";
        public const string ProductionPrefabPath =
            "Assets/SpaceAndCrafts/Art/Characters/Splat/OdysseyHero/Splat_BackwardCapBill_Iter2280.prefab";
        public const string BillObjectName = "ART_SplatBackwardCapBill";

        private const string CapMaterialPath =
            "Assets/SpaceAndCrafts/Art/Characters/Splat/OdysseyHero/Materials/Mat_Splat_Cap.mat";
        private const string StrapMaterialPath =
            "Assets/SpaceAndCrafts/Art/Characters/Splat/OdysseyHero/Materials/Mat_Splat_CapStrap.mat";

        public static void EnsureProductionAssets()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ProductionMeshPath);
            if (mesh == null)
            {
                if (AssetDatabase.LoadAssetAtPath<Mesh>(ReviewMeshPath) == null)
                    throw new InvalidOperationException("Reviewed Iter2280 cap bill mesh is missing: " + ReviewMeshPath);
                if (!AssetDatabase.CopyAsset(ReviewMeshPath, ProductionMeshPath))
                    throw new InvalidOperationException("Could not copy reviewed bill mesh into production art.");
                AssetDatabase.ImportAsset(ProductionMeshPath, ImportAssetOptions.ForceSynchronousImport);
                mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ProductionMeshPath);
            }

            var capMaterial = AssetDatabase.LoadAssetAtPath<Material>(CapMaterialPath);
            var strapMaterial = AssetDatabase.LoadAssetAtPath<Material>(StrapMaterialPath);
            if (mesh == null || mesh.vertexCount < 3 || mesh.bounds.size.sqrMagnitude < 1e-6f
                || capMaterial == null || strapMaterial == null)
                throw new InvalidOperationException("Production bill mesh or approved cap materials are unavailable.");

            var existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProductionPrefabPath);
            if (existingPrefab != null)
            {
                var prefabContents = PrefabUtility.LoadPrefabContents(ProductionPrefabPath);
                try
                {
                    ConfigureBillPrefab(prefabContents, mesh, capMaterial, strapMaterial);
                    if (PrefabUtility.SaveAsPrefabAsset(prefabContents, ProductionPrefabPath) == null)
                        throw new InvalidOperationException("Could not refresh production cap bill prefab.");
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(prefabContents);
                }
            }
            else
            {
                var prefabRoot = new GameObject(BillObjectName, typeof(MeshFilter), typeof(MeshRenderer));
                try
                {
                    prefabRoot.GetComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = prefabRoot.GetComponent<MeshRenderer>();
                    renderer.sharedMaterials = new[] { capMaterial, strapMaterial, strapMaterial };
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    renderer.receiveShadows = true;
                    if (PrefabUtility.SaveAsPrefabAsset(prefabRoot, ProductionPrefabPath) == null)
                        throw new InvalidOperationException("Could not create production cap bill prefab.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(prefabRoot);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static void AttachToMeshyVisual(Transform visualRoot)
        {
            if (visualRoot == null)
                throw new ArgumentNullException(nameof(visualRoot));

            EnsureProductionAssets();
            var capBone = FindCapBone(visualRoot);
            if (capBone == null)
                throw new InvalidOperationException("Meshy Splat visual has no Cap bone: " + visualRoot.name);

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ProductionMeshPath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProductionPrefabPath);
            var capMaterial = AssetDatabase.LoadAssetAtPath<Material>(CapMaterialPath);
            var strapMaterial = AssetDatabase.LoadAssetAtPath<Material>(StrapMaterialPath);
            Transform kept = null;
            for (var i = capBone.childCount - 1; i >= 0; i--)
            {
                var child = capBone.GetChild(i);
                if (child.name != BillObjectName)
                    continue;

                if (kept == null)
                    kept = child;
                else
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
            }

            if (kept == null)
            {
                var instance = PrefabUtility.InstantiatePrefab(prefab, capBone) as GameObject;
                if (instance == null)
                    throw new InvalidOperationException("Could not instance production cap bill prefab under the Cap bone.");
                kept = instance.transform;
            }

            kept.name = BillObjectName;
            kept.localPosition = Vector3.zero;
            kept.localRotation = Quaternion.identity;
            kept.localScale = Vector3.one;
            var filter = kept.GetComponent<MeshFilter>() ?? kept.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = kept.GetComponent<MeshRenderer>() ?? kept.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { capMaterial, strapMaterial, strapMaterial };
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
            if (kept.GetComponent<Collider>() != null)
                UnityEngine.Object.DestroyImmediate(kept.GetComponent<Collider>());
        }

        private static void ConfigureBillPrefab(GameObject root, Mesh mesh, Material capMaterial, Material strapMaterial)
        {
            root.name = BillObjectName;
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            var filter = root.GetComponent<MeshFilter>();
            if (filter == null)
                filter = root.AddComponent<MeshFilter>();
            if (filter == null || filter.gameObject != root)
                throw new InvalidOperationException("Could not add the production MeshFilter to " + root.name);
            filter.sharedMesh = mesh;
            var renderer = root.GetComponent<MeshRenderer>();
            if (renderer == null)
                renderer = root.AddComponent<MeshRenderer>();
            if (renderer == null || renderer.gameObject != root)
                throw new InvalidOperationException("Could not add the production MeshRenderer to " + root.name);
            renderer.sharedMaterials = new[] { capMaterial, strapMaterial, strapMaterial };
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
            var collider = root.GetComponent<Collider>();
            if (collider != null)
                UnityEngine.Object.DestroyImmediate(collider);
        }

        private static Transform FindCapBone(Transform visualRoot)
        {
            foreach (var child in visualRoot.GetComponentsInChildren<Transform>(true))
                if (child.name == "Cap") return child;
            return null;
        }
    }
}
#endif
