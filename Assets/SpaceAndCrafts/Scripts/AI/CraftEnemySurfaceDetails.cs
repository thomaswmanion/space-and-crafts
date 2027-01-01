using UnityEngine;

namespace SpaceAndCrafts.AI
{
    /// <summary>Small attached craft fittings for the imported enemy models.</summary>
    public static class CraftEnemySurfaceDetails
    {
        private static Mesh washer, screw;
        private static Material brass, ink;

        public static void Attach(Transform root, CraftEnemyVisualKind kind)
        {
            foreach (var part in root.GetComponentsInChildren<Transform>(true))
                if (part.name == "Craft fittings") return;
            string anchorName;
            switch (kind)
            {
                case CraftEnemyVisualKind.ScissorsMite: anchorName = "Craft_BladeTop"; break;
                case CraftEnemyVisualKind.PencilPopper: anchorName = "Craft_PencilCannon"; break;
                case CraftEnemyVisualKind.DoomOrb: anchorName = "Craft_DoomOrbFuse"; break;
                default: return;
            }
            Transform anchor = null;
            foreach (var part in root.GetComponentsInChildren<Transform>(true))
                if (part.name == anchorName) { anchor = part; break; }
            if (anchor == null) return;
            var renderers = anchor.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            if (bounds.size.sqrMagnitude < .0001f) return;
            EnsureAssets();
            var host = new GameObject("Craft fittings");
            host.transform.SetParent(anchor, true);
            host.transform.position = bounds.center;
            host.transform.rotation = root.rotation;
            float radius = Mathf.Clamp(bounds.size.magnitude * .065f, .018f, .065f);
            // A pair of riveted washers on the visible faces of each moving component.
            Vector3 axis = root.forward;
            float extent = Mathf.Abs(axis.x)*bounds.extents.x + Mathf.Abs(axis.y)*bounds.extents.y
                + Mathf.Abs(axis.z)*bounds.extents.z;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var normal = axis * sign;
                var pos = bounds.center + normal * (extent + radius * .08f);
                Add(host.transform, washer, brass, pos, Quaternion.FromToRotation(Vector3.up, normal),
                    new Vector3(radius*2f, radius*.13f, radius*2f));
                Add(host.transform, screw, ink, pos + normal * radius*.15f,
                    Quaternion.FromToRotation(Vector3.up, normal), new Vector3(radius*1.12f,radius*.12f,radius*.19f));
            }
            if (kind == CraftEnemyVisualKind.PencilPopper)
            {
                // Metal ferrules move with the animated pencil barrel.
                var rotation = Quaternion.FromToRotation(Vector3.up, axis);
                float cross = Mathf.Max(radius * 2f, Mathf.Min(bounds.size.x, bounds.size.y) * 1.04f);
                for (int i = 0; i < 2; i++)
                {
                    var pos = bounds.center + axis * extent * (-.55f + i * .15f);
                    Add(host.transform, washer, brass, pos, rotation, new Vector3(cross, radius*.12f, cross));
                }
            }
        }

        private static void Add(Transform parent, Mesh mesh, Material material, Vector3 position,
            Quaternion rotation, Vector3 scale)
        {
            var go = new GameObject("Riveted fitting");
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = scale;
            go.transform.SetParent(parent, true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void EnsureAssets()
        {
            if (washer != null) return;
            var temporary = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            washer = temporary.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(temporary);
            temporary = GameObject.CreatePrimitive(PrimitiveType.Cube);
            screw = temporary.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(temporary);
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            brass = new Material(shader) { name = "Craft fitting brass" };
            ink = new Material(shader) { name = "Craft fitting ink" };
            brass.SetColor("_BaseColor", new Color(.77f,.48f,.17f));
            ink.SetColor("_BaseColor", new Color(.16f,.12f,.24f));
            brass.SetFloat("_Smoothness", .32f);
            ink.SetFloat("_Smoothness", .12f);
        }
    }
}
