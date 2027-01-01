using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Crafting
{
    // Visual-only markings. The caller supplies ground-sampled world positions
    // ordered toward the safe bank.
    public sealed class CraftBridgeReturnCues : MonoBehaviour
    {
        private Mesh mesh;
        private Material material;

        public static void Create(Transform parent, IReadOnlyList<Vector3> points)
        {
            if (parent == null || points == null || points.Count < 2) return;
            var root = new GameObject("WovenReturnMarks");
            root.transform.SetParent(parent, false);
            var cues = root.AddComponent<CraftBridgeReturnCues>();
            cues.Build(points);
        }

        private void Build(IReadOnlyList<Vector3> points)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return;
            material = new Material(shader) { name = "Woven return gold" };
            var color = new Color(.98f, .79f, .35f);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            else material.color = color;

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            void Strip(Vector3 a, Vector3 b, float width)
            {
                var side = Vector3.Cross(Vector3.up, b - a).normalized * width;
                int n = vertices.Count;
                vertices.Add(transform.InverseTransformPoint(a - side));
                vertices.Add(transform.InverseTransformPoint(a + side));
                vertices.Add(transform.InverseTransformPoint(b + side));
                vertices.Add(transform.InverseTransformPoint(b - side));
                triangles.Add(n); triangles.Add(n + 2); triangles.Add(n + 1);
                triangles.Add(n); triangles.Add(n + 3); triangles.Add(n + 2);
            }
            for (int i = 1; i < points.Count; i++)
            {
                var direction = Vector3.ProjectOnPlane(points[i] - points[i - 1], Vector3.up).normalized;
                if (direction.sqrMagnitude < .5f) continue;
                var side = Vector3.Cross(Vector3.up, direction);
                var tip = points[i] + Vector3.up * .065f;
                var back = tip - direction * .48f;
                Strip(back - side * .24f, tip, .045f);
                Strip(tip, back + side * .30f, .065f);
                Strip(back, tip - direction * .14f, .045f);
            }
            mesh = new Mesh { name = "Woven return chevrons" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }
    }
}
