#if UNITY_EDITOR
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.EditorTools
{
    public static class InstallRainbowHubRouteBoard
    {
        private const string ArrivalScenePath = "Assets/SpaceAndCrafts/Scenes/RainbowWorld/RainbowWorld_Arrival.unity";
        private const string CatalogPath = "Assets/SpaceAndCrafts/ScriptableObjects/Worlds/WorldCatalog.asset";
        private const string TimberMaterialPath = "Assets/SpaceAndCrafts/Art/Environment/RainbowKingdom/Materials/World1_CraftTimber.mat";
        private const string PlaqueInkMaterialPath = "Assets/SpaceAndCrafts/Art/Enemies/CraftPack/Materials/Mat_Rattle_DarkNavy.mat";
        private const string GatewayName = "TEMP_ART_RainbowGateway_Primary";
        private const string BoardAnchorName = "ART_RainbowStarRoadsBoardAnchor";
        private const string BoardName = "ART_RainbowStarRoadsBoard";

        [MenuItem("Space & Crafts/Install Rainbow Star Roads Board")]
        public static void Install()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != ArrivalScenePath)
            {
                Debug.LogError("[Space & Crafts] Open the saved Rainbow Kingdom Arrival scene before installing the star roads board.");
                return;
            }

            var gatewayObject = GameObject.Find(GatewayName);
            var gateway = gatewayObject != null ? gatewayObject.transform : null;
            if (gateway == null || gateway.gameObject.scene != scene)
            {
                Debug.LogError($"[Space & Crafts] Primary gateway not found: {GatewayName}");
                return;
            }

            var catalog = AssetDatabase.LoadAssetAtPath<WorldCatalog>(CatalogPath);
            if (catalog == null || catalog.worlds == null || catalog.worlds.Count < 2)
            {
                Debug.LogError("[Space & Crafts] World catalog is missing destinations; route board was not installed.");
                return;
            }

            var timberMaterial = AssetDatabase.LoadAssetAtPath<Material>(TimberMaterialPath);
            var plaqueInkMaterial = AssetDatabase.LoadAssetAtPath<Material>(PlaqueInkMaterialPath);
            if (timberMaterial == null || plaqueInkMaterial == null)
            {
                Debug.LogError("[Space & Crafts] Rainbow timber or craft-ink material is missing; route plaque was not installed.");
                return;
            }

            var existingAnchor = gateway.Find(BoardAnchorName);
            if (existingAnchor != null)
            {
                Undo.DestroyObjectImmediate(existingAnchor.gameObject);
            }

            var legacyBoard = gateway.Find(BoardName);
            if (legacyBoard != null)
            {
                Undo.DestroyObjectImmediate(legacyBoard.gameObject);
            }

            // The commissioned gateway anchor is intentionally scaled down to fit
            // the mesh. Give the route sign an unscaled child so its text and
            // interaction volume are authored in useful world-sized units.
            var signAnchor = new GameObject(BoardAnchorName);
            Undo.RegisterCreatedObjectUndo(signAnchor, "Install Rainbow Star Roads sign anchor");
            signAnchor.transform.SetParent(gateway, false);
            signAnchor.transform.position = gateway.position
                + gateway.right * 5.5f
                + gateway.up * 0.06f
                - gateway.forward * 2f;
            signAnchor.transform.rotation = gateway.rotation;
            var parentScale = gateway.lossyScale;
            signAnchor.transform.localScale = new Vector3(
                1f / Mathf.Max(0.001f, parentScale.x),
                1f / Mathf.Max(0.001f, parentScale.y),
                1f / Mathf.Max(0.001f, parentScale.z));

            var board = new GameObject(BoardName);
            Undo.RegisterCreatedObjectUndo(board, "Install Rainbow Star Roads Board");
            board.transform.SetParent(signAnchor.transform, false);
            board.transform.localRotation = Quaternion.identity;
            var trigger = board.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(2f, 2.5f, 1.8f);

            var routeBoard = board.AddComponent<RainbowHubRouteBoard>();
            var serialized = new SerializedObject(routeBoard);
            serialized.FindProperty("worldCatalog").objectReferenceValue = catalog;
            serialized.FindProperty("selectedWorldIndex").intValue = 2;

            var plaque = new GameObject("ART_StarRoadsPlaque");
            Undo.RegisterCreatedObjectUndo(plaque, "Create Rainbow Star Roads plaque");
            plaque.transform.SetParent(board.transform, false);
            plaque.transform.localPosition = Vector3.zero;
            plaque.transform.localRotation = Quaternion.identity;

            CreatePlaquePiece(plaque.transform, "ART_PlaqueTimber", new Vector3(0f, 0.31f, -0.04f), new Vector3(0.82f, 0.50f, 0.08f), timberMaterial);
            CreatePlaquePiece(plaque.transform, "ART_PlaqueInk", new Vector3(0f, 0.31f, 0.002f), new Vector3(0.77f, 0.45f, 0.006f), plaqueInkMaterial);

            var labelObject = new GameObject("ART_RouteName");
            Undo.RegisterCreatedObjectUndo(labelObject, "Create Rainbow Star Roads label");
            labelObject.transform.SetParent(plaque.transform, false);
            labelObject.transform.localPosition = new Vector3(0f, 0.31f, 0.01f);
            // Keep the label on the side craft panel with the mesh's authored
            // orientation. A 180-degree yaw made the letters read backwards from
            // the south approach.
            labelObject.transform.localRotation = Quaternion.identity;
            labelObject.transform.localScale = Vector3.one;
            var label = labelObject.AddComponent<TextMesh>();
            label.fontSize = 64;
            label.characterSize = 0.034f;
            label.fontStyle = FontStyle.Bold;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.richText = false;
            label.text = "STAR ROADS";
            label.color = new Color(1f, 0.86f, 0.48f);
            serialized.FindProperty("destinationLabel").objectReferenceValue = label;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(routeBoard);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[Space & Crafts] Installed star roads route board at {board.transform.position:F2} with {catalog.worlds.Count - 1} catalog destinations.");
        }

        private static void CreatePlaquePiece(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Material material)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(piece, $"Create {name}");
            piece.name = name;
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = localPosition;
            piece.transform.localRotation = Quaternion.identity;
            piece.transform.localScale = localScale;

            var renderer = piece.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = true;
            }

            var collider = piece.GetComponent<Collider>();
            if (collider != null)
            {
                Undo.DestroyObjectImmediate(collider);
            }
        }
    }
}
#endif
