using System.Collections.Generic;
using SpaceAndCrafts.Rendering;
using UnityEngine;

namespace SpaceAndCrafts.Crafting
{
    /// <summary>Grounded shoulder beside a deployed bridge. Built inactive until deployment.</summary>
    public sealed class CraftBridgeLandReturn : MonoBehaviour
    {
        public IReadOnlyList<Vector3> Centerline { get; private set; }
        private Mesh _mesh;
        private Material _material;

        public static GameObject Build(Transform parent, Vector3 start, Vector3 end, float width)
        {
            var flat = Vector3.ProjectOnPlane(end - start, Vector3.up);
            float length = flat.magnitude;
            if (parent == null || length < 1f || width <= 0f) return null;
            var forward = flat / length;
            var right = Vector3.Cross(forward, Vector3.up);
            const int columns = 6;
            float[] offsets = { -.45f, .30f, 1.05f, 1.8f, 2.55f, 3.3f };
            int rows = Mathf.CeilToInt((length + 4f) / .65f) + 1;
            var points = new Vector3[rows * columns];
            var centerPoints = new List<Vector3>();
            for (int row = 0; row < rows; row++)
            {
                float distance = Mathf.Lerp(-2f, length + 2f, row / (float)(rows - 1));
                float t = Mathf.Clamp01(distance / length);
                float bank = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(distance + 2f, length + 2f - distance) / 2f));
                float deckY = Mathf.Lerp(start.y, end.y, t) + .16f;
                for (int col = 0; col < columns; col++)
                {
                    var p = start + forward * distance + right * (width * .5f + offsets[col]);
                    if (!TryGround(p, deckY, parent, out float ground)) return null;
                    float shoulder = 1f - Mathf.SmoothStep(0f, 1f, col / (float)(columns - 1));
                    p.y = ground + .025f + Mathf.Max(0f, deckY - ground) * bank * shoulder;
                    points[row * columns + col] = p;
                }
                centerPoints.Add(points[row * columns + 2]);
            }
            // Reject steep transitions instead of creating an inaccessible return.
            for (int row = 0; row < rows; row++)
            for (int col = 0; col < columns; col++)
            {
                var p = points[row * columns + col];
                if (row > 0 && TooSteep(p, points[(row - 1) * columns + col])) return null;
                if (col > 0 && TooSteep(p, points[row * columns + col - 1])) return null;
            }

            var root = new GameObject("RibbonBridgeLandReturn");
            root.SetActive(false);
            root.transform.SetParent(parent, false);
            var component = root.AddComponent<CraftBridgeLandReturn>();
            var local = new Vector3[points.Length];
            for (int i = 0; i < points.Length; i++) local[i] = root.transform.InverseTransformPoint(points[i]);
            var triangles = new List<int>();
            for (int row = 0; row < rows - 1; row++)
            for (int col = 0; col < columns - 1; col++)
            {
                int a = row * columns + col, b = a + columns;
                triangles.Add(a); triangles.Add(a + 1); triangles.Add(b);
                triangles.Add(a + 1); triangles.Add(b + 1); triangles.Add(b);
            }
            component._mesh = new Mesh { name = "RibbonBridgeEarthShoulder" };
            component._mesh.vertices = local;
            component._mesh.SetTriangles(triangles, 0);
            component._mesh.RecalculateNormals();
            component._mesh.RecalculateBounds();
            root.AddComponent<MeshFilter>().sharedMesh = component._mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            var template = RuntimeSurfaceMaterials.OpaqueTemplate;
            if (template != null)
            {
                component._material = new Material(template) { name = "RibbonBridgeEarth" };
                var color = new Color(.48f, .59f, .28f);
                if (component._material.HasProperty("_BaseColor")) component._material.SetColor("_BaseColor", color);
                else component._material.color = color;
                renderer.sharedMaterial = component._material;
            }
            root.AddComponent<MeshCollider>().sharedMesh = component._mesh;
            component.Centerline = centerPoints;
            CraftBridgeReturnCues.Create(root.transform, centerPoints);
            return root;
        }

        private static bool TooSteep(Vector3 a, Vector3 b)
        {
            return Mathf.Abs(a.y - b.y) > Vector3.ProjectOnPlane(a - b, Vector3.up).magnitude * .8f;
        }

        private static bool TryGround(Vector3 p, float expectedY, Transform parent, out float height)
        {
            height = 0f;
            float best = 3f;
            bool found = false;
            foreach (var hit in Physics.RaycastAll(new Vector3(p.x, expectedY + 4f, p.z), Vector3.down, 9f,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == null || hit.collider.transform.IsChildOf(parent) || hit.normal.y <= 0f) continue;
                if (!(hit.collider is MeshCollider)) continue;
                float difference = Mathf.Abs(hit.point.y - expectedY);
                if (difference >= best) continue;
                best = difference;
                height = hit.point.y;
                found = true;
            }
            return found;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }
    }
}
