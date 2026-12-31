using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Small handmade windwheel landmarks marking optional meadow discoveries.</summary>
    public static class RainbowTrailDiscovery
    {
        public static void Create(Transform parent, Vector3 ground, string id, string toast)
        {
            if (GameObject.Find("ART_" + id) != null) return;
            var root = new GameObject("ART_" + id).transform;
            root.SetParent(parent, true);
            root.position = ground;
            var wood = new Color(0.57f, 0.32f, 0.17f);
            Piece(root, PrimitiveType.Cylinder, new Vector3(0, 0.85f, 0), new Vector3(.11f, .85f, .11f), wood);
            Piece(root, PrimitiveType.Cylinder, new Vector3(0, .06f, 0), new Vector3(.65f, .06f, .65f), wood);
            var wheel = new GameObject("PaperWindwheel").transform;
            wheel.SetParent(root, false);
            wheel.localPosition = new Vector3(0, 1.85f, 0);
            var colors = new[] { new Color(1, .36f, .31f), new Color(1, .76f, .24f),
                new Color(.25f, .83f, .73f), new Color(.58f, .46f, 1) };
            for (var i = 0; i < 4; i++)
            {
                var arm = new GameObject("Fold").transform;
                arm.SetParent(wheel, false);
                arm.localRotation = Quaternion.Euler(0, 0, i * 90);
                Piece(arm, PrimitiveType.Cube, new Vector3(.18f, .38f, 0),
                    new Vector3(.28f, .7f, .06f), colors[i], -28);
            }
            Piece(wheel, PrimitiveType.Sphere, Vector3.zero, Vector3.one * .27f, new Color(1, .87f, .46f));
            wheel.gameObject.AddComponent<WindwheelTurn>();
            var marker = new GameObject("Discovery").transform;
            marker.SetParent(root, false);
            marker.localPosition = new Vector3(0, .9f, 0);
            marker.gameObject.AddComponent<SecretWonderBeacon>().Configure(id, toast);
        }

        private static void Piece(Transform parent, PrimitiveType type, Vector3 position,
            Vector3 scale, Color color, float angle = 0)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = scale;
            obj.transform.localRotation = Quaternion.Euler(0, 0, angle);
            var collider = obj.GetComponent<Collider>();
            if (collider != null) Object.Destroy(collider);
            var renderer = obj.GetComponent<Renderer>();
            if (SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate != null)
                renderer.sharedMaterial = SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color);
            properties.SetColor("_Color", color);
            renderer.SetPropertyBlock(properties);
        }
    }

    public sealed class WindwheelTurn : MonoBehaviour
    {
        private void Update() => transform.Rotate(0, 0, 55f * Time.deltaTime, Space.Self);
    }
}
