using SpaceAndCrafts.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Small painted chevrons guide the first craft-part detours.</summary>
    public sealed class ArrivalCraftTrailMarkers : MonoBehaviour
    {
        private Mesh _mesh;
        private Material _material;
        private string _collectibleId;

        private void OnEnable() => GameEvents.CollectibleAcquired += HandleCollected;
        private void OnDisable() => GameEvents.CollectibleAcquired -= HandleCollected;

        private void HandleCollected(CollectibleDefinition definition)
        {
            if (definition != null && definition.Id == _collectibleId)
                gameObject.SetActive(false);
        }

        // Positions are world-space. Supply the actual landscape collider so
        // paint never lands on actors, pickups, or decorative objects.
        public static void Create(Transform parent, Collider ground,
            Vector3 start, Vector3[] targets, string[] collectibleIds)
        {
            if (parent == null || ground == null || targets == null || collectibleIds == null
                || targets.Length != collectibleIds.Length) return;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            var edgeColor = new Color(0.28f, 0.21f, 0.43f, 0.72f);
            var paintColor = new Color(0.45f, 0.82f, 0.77f, 0.86f);
            var centers = new System.Collections.Generic.List<Vector3>();
            for (var branch = 0; branch < targets.Length; branch++)
            {
                if (string.IsNullOrEmpty(collectibleIds[branch])) continue;
                var direction = targets[branch] - start;
                direction.y = 0f;
                var distance = direction.magnitude;
                if (distance < 3f) continue;
                direction /= distance;
                var side = Vector3.Cross(Vector3.up, direction);
                var go = new GameObject("Arrival craft trail - " + collectibleIds[branch]);
                go.transform.SetParent(parent, false);
                var trail = go.AddComponent<ArrivalCraftTrailMarkers>();
                trail._collectibleId = collectibleIds[branch];
                var vertices = new System.Collections.Generic.List<Vector3>();
                var colors = new System.Collections.Generic.List<Color>();
                var triangles = new System.Collections.Generic.List<int>();
                for (var d = 3.1f; d < distance - 1f; d += 4.4f)
                {
                    var center = start + direction * d;
                    // Keep nearby branches visually distinct. Skip overlapping
                    // marks close to the common starting point.
                    var crowded = false;
                    foreach (var existing in centers)
                    {
                        var delta = center - existing;
                        delta.y = 0f;
                        if (delta.sqrMagnitude < 3.24f) { crowded = true; break; }
                    }
                    if (crowded) continue;
                    centers.Add(center);
                    var left = center - side * 0.32f - direction * 0.18f;
                    var tip = center + direction * 0.18f;
                    var right = center + side * 0.32f - direction * 0.18f;
                    // A dark painted edge keeps the trail readable over the pale road.
                    AddStroke(left, tip, ground, go.transform, vertices, colors, triangles, edgeColor, 0.058f, 0.035f);
                    AddStroke(tip, right, ground, go.transform, vertices, colors, triangles, edgeColor, 0.058f, 0.035f);
                    AddStroke(left, tip, ground, go.transform, vertices, colors, triangles, paintColor, 0.029f, 0.045f);
                    AddStroke(tip, right, ground, go.transform, vertices, colors, triangles, paintColor, 0.029f, 0.045f);
                }
                trail._mesh = new Mesh { name = "Arrival craft trail paint" };
                trail._mesh.SetVertices(vertices);
                trail._mesh.SetColors(colors);
                trail._mesh.SetTriangles(triangles, 0);
                trail._mesh.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh = trail._mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                trail._material = new Material(shader) { name = "Arrival trail paint" };
                renderer.sharedMaterial = trail._material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        private static void AddStroke(Vector3 a, Vector3 b, Collider ground, Transform local,
            System.Collections.Generic.List<Vector3> vertices,
            System.Collections.Generic.List<Color> colors,
            System.Collections.Generic.List<int> triangles, Color color, float width, float lift)
        {
            var direction = (b - a).normalized;
            var side = Vector3.Cross(Vector3.up, direction) * width;
            var points = new[] { a - side, a + side, b + side, b - side };
            for (var i = 0; i < points.Length; i++)
            {
                var ray = new Ray(points[i] + Vector3.up * 40f, Vector3.down);
                if (!ground.Raycast(ray, out var hit, 80f) || hit.normal.y < 0.7f) return;
                points[i] = local.InverseTransformPoint(hit.point + Vector3.up * lift);
            }
            var n = vertices.Count;
            vertices.AddRange(points);
            for (var i = 0; i < 4; i++) colors.Add(color);
            triangles.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }
    }
}
