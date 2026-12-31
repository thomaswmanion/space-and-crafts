using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.Gameplay;
using UnityEngine;

namespace SpaceAndCrafts.Crafting
{
    /// <summary>A walkable meadow overlook reached by pinwheel or its broad ramp.</summary>
    public static class MeadowCraftOverlook
    {
        public static void Create(Transform parent, Vector3 ground, Vector3 rampFoot)
        {
            if (GameObject.Find("ART_MeadowCraftOverlook") != null) return;
            var root = new GameObject("ART_MeadowCraftOverlook").transform;
            root.SetParent(parent, true);
            root.position = ground;
            const float height = 1.65f;
            var wood = new Color(0.58f, 0.34f, 0.19f);
            var paper = new Color(0.94f, 0.71f, 0.39f);
            var ribbon = new Color(0.27f, 0.76f, 0.73f);

            // A single solid deck gives the player continuous support under the planks.
            Box(root, "DeckSupport", new Vector3(0f, height - 0.15f, 0f),
                new Vector3(3.2f, 0.3f, 3.2f), Quaternion.identity, wood, true);
            for (var i = 0; i < 7; i++)
            {
                var x = Mathf.Lerp(-1.35f, 1.35f, i / 6f);
                Box(root, "DeckPlank", new Vector3(x, height + 0.012f, 0f),
                    new Vector3(0.41f, 0.025f, 3.16f), Quaternion.identity,
                    i % 2 == 0 ? paper : wood, false);
            }

            // The return ramp is accessible from ground level without a precision jump.
            var top = ground + new Vector3(0f, height, 1.52f);
            var span = top - rampFoot;
            if (span.sqrMagnitude > 1f)
            {
                var rotation = Quaternion.LookRotation(span.normalized, Vector3.up);
                var normal = rotation * Vector3.up;
                var center = (top + rampFoot) * 0.5f - normal * 0.11f;
                BoxWorld(root, "RampSupport", center, new Vector3(2f, 0.22f, span.magnitude + 0.18f),
                    rotation, wood, true);
                for (var i = 1; i < 7; i++)
                {
                    var p = Vector3.Lerp(rampFoot, top, i / 7f) + normal * 0.012f;
                    BoxWorld(root, "RampBinding", p, new Vector3(1.94f, 0.025f, 0.065f),
                        rotation, ribbon, false);
                }
            }

            for (var side = -1; side <= 1; side += 2)
            {
                for (var end = -1; end <= 1; end += 2)
                {
                    Box(root, "CornerPost", new Vector3(side * 1.52f, height + 0.32f, end * 1.48f),
                        new Vector3(0.12f, 0.7f, 0.12f), Quaternion.identity, wood, false);
                }
                Box(root, "SideRibbon", new Vector3(side * 1.52f, height + 0.56f, 0f),
                    new Vector3(0.07f, 0.08f, 3.05f), Quaternion.identity, ribbon, false);
            }

            RainbowTrailDiscovery.Create(root, ground + new Vector3(1.02f, height + 0.04f, 0f),
                "arrival_meadow_overlook", "Paperwind Overlook discovered!");
        }

        private static void Box(Transform parent, string label, Vector3 position, Vector3 size,
            Quaternion rotation, Color color, bool solid)
        {
            BoxWorld(parent, label, parent.TransformPoint(position), size,
                parent.rotation * rotation, color, solid);
        }

        private static void BoxWorld(Transform parent, string label, Vector3 position, Vector3 size,
            Quaternion rotation, Color color, bool solid)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = label;
            obj.transform.SetParent(parent, true);
            obj.transform.SetPositionAndRotation(position, rotation);
            obj.transform.localScale = size;
            if (!solid)
            {
                var collider = obj.GetComponent<Collider>();
                collider.enabled = false;
                Object.Destroy(collider);
            }
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color);
            properties.SetColor("_Color", color);
            var renderer = obj.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null)
                renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            renderer.SetPropertyBlock(properties);
        }
    }
}
