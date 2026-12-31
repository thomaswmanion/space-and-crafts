using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Small folded-paper birds circling the regional landmarks.</summary>
    public sealed class RainbowPaperFlocks : MonoBehaviour
    {
        private const int FlocksPerRegion = 3, BirdsPerFlock = 5;
        private static readonly Color[] Colors = {
            new(.97f,.66f,.25f), new(.32f,.78f,.57f), new(.26f,.73f,.88f),
            new(.75f,.46f,.94f), new(.98f,.43f,.46f), new(.95f,.81f,.46f)
        };
        private static readonly Vector3[] Body = {
            new(0,0,.42f), new(-.14f,0,0), new(.14f,0,0),
            new(0,.18f,-.02f), new(0,-.10f,0), new(0,.02f,-.48f)
        };
        private static readonly int[] BodyTriangles = {
            0,1,3, 0,3,2, 0,4,1, 0,2,4, 1,5,3, 3,5,2, 1,4,5, 2,5,4
        };
        private static readonly Vector3[] Wing = {
            new(0,0,.15f), new(.35f,.09f,.12f), new(.86f,.03f,-.18f),
            new(.28f,.01f,-.24f), new(0,0,-.15f)
        };
        private static readonly int[] WingTriangles = { 0,1,4, 1,3,4, 1,2,3 };
        private const int VerticesPerBird = 16;
        private sealed class Flock
        {
            public Vector3 center;
            public float phase, radius, height, speed;
            public int region;
            public GameObject root;
            public Mesh mesh;
            public readonly Vector3[] vertices = new Vector3[BirdsPerFlock * VerticesPerBird];
            public readonly Vector3[] normals = new Vector3[BirdsPerFlock * VerticesPerBird];
        }
        private Flock[] flocks;
        private Material material;
        private Transform player;
        private Camera view;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowPaperFlocks") != null) return;
            var root = new GameObject("RainbowPaperFlocks");
            root.transform.SetParent(parent, false);
            root.AddComponent<RainbowPaperFlocks>();
        }

        private void Awake()
        {
            // The terrain shader is included in Resources and accepts vertex pigments.
            // Ordinary mesh rendering avoids instancing variant stripping in WebGL.
            var shader = Resources.Load<Shader>("Rendering/RainbowExpanseGround");
            if (shader == null) return;
            material = new Material(shader) { name = "Folded paper pigments" };
            material.SetFloat("_TerrainSurface", 0f);
            flocks = new Flock[RainbowExpanseLandmarks.RegionCount * FlocksPerRegion];
            var rng = new System.Random(92173);
            for (int r = 0; r < RainbowExpanseLandmarks.RegionCount; r++)
            for (int j = 0; j < FlocksPerRegion; j++)
            {
                float angle = j * 2.0944f + r * .73f;
                var center = RainbowExpanseLandmarks.RegionCenter(r)
                    + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (25f + j * 14f);
                center.y = RainbowExpanseTerrain.HeightAt(center.x, center.z);
                var flock = new Flock {
                    center = center, phase = angle, radius = 15f + (float)rng.NextDouble()*12f,
                    height = 10f + (float)rng.NextDouble()*7f,
                    speed = .18f + (float)rng.NextDouble()*.12f, region = r
                };
                flocks[r * FlocksPerRegion + j] = flock;
                BuildMesh(flock);
            }
        }

        private void BuildMesh(Flock flock)
        {
            flock.root = new GameObject("Paper flock " + flock.region);
            flock.root.transform.SetParent(transform, true);
            flock.root.transform.position = flock.center;
            flock.mesh = new Mesh { name = "Animated paper flock" };
            flock.mesh.MarkDynamic();
            var colors = new Color[flock.vertices.Length];
            var triangles = new System.Collections.Generic.List<int>();
            for (int j = 0; j < BirdsPerFlock; j++)
            {
                int offset = j * VerticesPerBird;
                for (int k = 0; k < VerticesPerBird; k++) colors[offset+k] = Colors[flock.region];
                foreach (int t in BodyTriangles) triangles.Add(offset+t);
                // Both wing faces are visible with the terrain shader's backface culling.
                for (int side = 0; side < 2; side++)
                {
                    int w = offset + Body.Length + side * Wing.Length;
                    for (int k = 0; k < WingTriangles.Length; k += 3)
                    {
                        int a = w+WingTriangles[k], b = w+WingTriangles[k+1], c = w+WingTriangles[k+2];
                        if (side == 0) { triangles.Add(a); triangles.Add(b); triangles.Add(c); }
                        else { triangles.Add(a); triangles.Add(c); triangles.Add(b); }
                        triangles.Add(a); triangles.Add(side == 0 ? c : b); triangles.Add(side == 0 ? b : c);
                    }
                }
            }
            flock.mesh.vertices = flock.vertices;
            flock.mesh.normals = flock.normals;
            flock.mesh.colors = colors;
            flock.mesh.SetTriangles(triangles, 0);
            flock.mesh.bounds = new Bounds(new Vector3(0, flock.height, 0),
                new Vector3(70, 35, 70));
            flock.root.AddComponent<MeshFilter>().sharedMesh = flock.mesh;
            var renderer = flock.root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            flock.root.SetActive(false);
        }

        private static void Append(Flock flock, int offset, Vector3[] source,
            Vector3 position, Quaternion rotation, Vector3 scale)
        {
            for (int k = 0; k < source.Length; k++)
            {
                flock.vertices[offset+k] = position + rotation * Vector3.Scale(source[k], scale);
                // Opposite wing faces share vertices. Explicit normals prevent
                // their opposing triangles from cancelling during recalculation.
                Vector3 normal = source == Body
                    ? new Vector3(source[k].x * 3f, source[k].y * 5f, source[k].z).normalized
                    : Vector3.up;
                flock.normals[offset+k] = rotation * normal;
            }
        }

        private void LateUpdate()
        {
            if (material == null || flocks == null) return;
            if (player == null) player = FindAnyObjectByType<SpaceAndCrafts.Player.SplatMotor>()?.transform;
            if (view == null) view = Camera.main;
            if (view == null) return;
            Vector3 eye = view.transform.position;
            float time = Time.time;
            for (int i = 0; i < flocks.Length; i++)
            {
                var f = flocks[i];
                bool visible = (f.center - eye).sqrMagnitude <= 105f * 105f;
                if (f.root.activeSelf != visible) f.root.SetActive(visible);
                if (!visible) continue;
                for (int j = 0; j < BirdsPerFlock; j++)
                {
                    float a = time * f.speed + f.phase - j * .13f;
                    float height = f.height + Mathf.Sin(a * 2f + j*.7f)*1.1f + j*.24f;
                    var pos = new Vector3(Mathf.Cos(a)*f.radius, height, Mathf.Sin(a)*f.radius*.72f);
                    var away = f.center + pos - (player != null ? player.position : f.center - Vector3.up*100f);
                    float distance = away.magnitude;
                    if (distance < 8f) pos.y += (8f-distance)*.6f;
                    var forward = new Vector3(-Mathf.Sin(a), .08f*Mathf.Cos(a*2f), Mathf.Cos(a)*.72f).normalized;
                    var rotation = Quaternion.LookRotation(forward, Vector3.up)
                        * Quaternion.Euler(0, 0, -18f + Mathf.Sin(a*2f)*7f);
                    float size = .78f + .055f*j;
                    int offset = j * VerticesPerBird;
                    Append(f, offset, Body, pos, rotation, Vector3.one*size);
                    float flap = Mathf.Sin(time * (7f + i*.08f) + j*.9f)*29f;
                    var joint = pos + rotation * (Vector3.up * .025f * size);
                    Append(f, offset+Body.Length, Wing, joint,
                        rotation * Quaternion.Euler(0,0,flap), Vector3.one*size);
                    Append(f, offset+Body.Length+Wing.Length, Wing, joint,
                        rotation * Quaternion.Euler(0,0,-flap), new Vector3(-size,size,size));
                }
                f.mesh.vertices = f.vertices;
                f.mesh.normals = f.normals;
                // Keep the conservative flight bounds established during construction.
                f.mesh.bounds = new Bounds(new Vector3(0, f.height, 0), new Vector3(70,35,70));
            }
        }

        private void OnDestroy()
        {
            if (flocks != null)
                foreach (var flock in flocks)
                    if (flock?.mesh != null) Destroy(flock.mesh);
            if (material != null) Destroy(material);
        }
    }
}
