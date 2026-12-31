using SpaceAndCrafts.Rendering;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Broad walkable shoulder between the Arrival hub and western lands.</summary>
    public sealed class RainbowHubLandConnection : MonoBehaviour
    {
        private Mesh _mesh;
        private Material _material;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowHubLandConnection") != null) return;
            var root = new GameObject("RainbowHubLandConnection");
            root.transform.SetParent(parent, true);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            root.AddComponent<RainbowHubLandConnection>().Build();
        }

        private static float Ground(Collider landscape, float x, float z)
        {
            float y = x <= -50f ? RainbowExpanseTerrain.HeightAt(x, z) : .3f;
            if (landscape != null && landscape.Raycast(new Ray(new Vector3(x, 100f, z), Vector3.down),
                out var hit, 150f)) y = Mathf.Max(y, hit.point.y);
            return y;
        }

        private void Build()
        {
            const int rows = 101, columns = 87;
            const float slope = .32f;
            var landscapeObject = GameObject.Find("World1_OpenLandscape");
            var landscape = landscapeObject != null ? landscapeObject.GetComponent<Collider>() : null;
            if (landscape == null) Debug.LogWarning("[RainbowHubLandConnection] Hub landscape collider was not found.");
            var vertices = new Vector3[rows * columns];
            var colors = new Color[vertices.Length];
            var triangles = new int[(rows - 1) * (columns - 1) * 6];
            var heights = new float[rows, columns];
            var original = new float[rows, columns];
            for (int i = 0; i < rows; i++)
            for (int j = 0; j < columns; j++)
                original[i,j] = heights[i,j] = Ground(landscape, -8f - i, -12f + j);
            // Raise the shoulder to a slope-limited envelope in both axes.
            for (int pass = 0; pass < 4; pass++)
            {
                bool rx = (pass & 1) != 0, rz = (pass & 2) != 0;
                for (int a = 0; a < rows; a++)
                for (int b = 0; b < columns; b++)
                {
                    int i = rx ? rows - 1 - a : a, j = rz ? columns - 1 - b : b;
                    int px = i + (rx ? 1 : -1), pz = j + (rz ? 1 : -1);
                    if (px >= 0 && px < rows) heights[i,j] = Mathf.Max(heights[i,j], heights[px,j] - slope);
                    if (pz >= 0 && pz < columns) heights[i,j] = Mathf.Max(heights[i,j], heights[i,pz] - slope);
                }
            }
            for (int i = 0; i < rows; i++)
            for (int j = 0; j < columns; j++)
            {
                // The envelope already limits the approach grade. Blending its
                // height back toward the old floor along X steepens that grade.
                float end = Mathf.Clamp01(Mathf.Min(i, rows - 1 - i) / 2f);
                float side = Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01(Mathf.Min(j, columns - 1 - j) / 12f));
                float y = Mathf.Lerp(original[i,j] - .10f, heights[i,j] + .04f, side)
                    + Mathf.Lerp(-.14f, 0f, end);
                vertices[i * columns + j] = new Vector3(-8f - i, y, -12f + j);
                float wash = Mathf.PerlinNoise((-8f-i)*.07f+17f, (-12f+j)*.07f+8f);
                colors[i * columns + j] = Color.Lerp(new Color(.32f,.48f,.23f),
                    new Color(.43f,.53f,.26f), wash);
            }
            int n = 0;
            for (int i = 0; i < rows - 1; i++)
            for (int j = 0; j < columns - 1; j++)
            {
                int a = i * columns + j, b = a + columns;
                triangles[n++] = a; triangles[n++] = b; triangles[n++] = a + 1;
                triangles[n++] = a + 1; triangles[n++] = b; triangles[n++] = b + 1;
            }
            _mesh = new Mesh { name = "Western meadow shoulder", vertices = vertices, colors = colors, triangles = triangles };
            _mesh.RecalculateNormals(); _mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            var shader = Resources.Load<Shader>("Rendering/RainbowExpanseGround");
            if (shader != null)
            {
                _material = new Material(shader) { name = "Western meadow shoulder" };
                _material.SetFloat("_TerrainSurface", 1f);
                renderer.sharedMaterial = _material;
            }
            else if (RuntimeSurfaceMaterials.OpaqueTemplate != null)
                renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            gameObject.AddComponent<MeshCollider>().sharedMesh = _mesh;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }
    }
}
