using System.Collections.Generic;
using SpaceAndCrafts.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Painted fiber paths across the existing walkable meadow terrain.</summary>
    public sealed class RainbowSpoolGreenwayLand : MonoBehaviour
    {
        private static readonly Vector2[] Main = {
            new(-75,42), new(-110,67), new(-140,100), new(-175,125), new(-210,160)
        };
        private static readonly Vector2[] Branch = {
            new(-126,84), new(-145,130), new(-175,125)
        };
        private readonly List<Mesh> meshes = new();
        private Material pigment;
        private Material markerMaterial;

        public static Vector3 Point(float t, bool northBranch = false)
        {
            var points = northBranch ? Branch : Main;
            float f = Mathf.Clamp01(t) * (points.Length - 1);
            int i = Mathf.Min(Mathf.FloorToInt(f), points.Length - 2);
            var p = Vector2.Lerp(points[i], points[i + 1], f - i);
            float y = RainbowExpanseTerrain.HeightAt(p.x, p.y);
            if (Physics.Raycast(new Vector3(p.x, y + 30f, p.y), Vector3.down, out var hit, 65f,
                1 << 0, QueryTriggerInteraction.Ignore)) y = hit.point.y;
            return new Vector3(p.x, y, p.y);
        }

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowSpoolGreenwayLand") != null) return;
            var go = new GameObject("RainbowSpoolGreenwayLand");
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.AddComponent<RainbowSpoolGreenwayLand>().Build();
        }

        private void Build()
        {
            var shader = Resources.Load<Shader>("Rendering/RainbowExpanseGround");
            if (shader != null)
            {
                pigment = new Material(shader) { name = "Greenway fiber pigments" };
                pigment.SetFloat("_TerrainSurface", 1f);
            }
            if (pigment == null) return;
            BuildPath(false);
            BuildPath(true);
            markerMaterial = RuntimeSurfaceMaterials.CreateOpaque("Greenway wood", new Color(.55f,.32f,.13f));
            if (markerMaterial != null)
                for (int i = 1; i <= 3; i++) Marker(i / 4f);
            BuildRestPatch(.5f);
        }

        private void Marker(float t)
        {
            var p = Point(t);
            var direction = Point(Mathf.Min(1f, t + .01f)) - Point(t);
            direction.y = 0f;
            direction.Normalize();
            p += Vector3.Cross(Vector3.up, direction) * 3.8f;
            if (Physics.Raycast(p + Vector3.up * 10f, Vector3.down, out var hit, 22f,
                1 << 0, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
            var root = new GameObject("Handmade greenway marker").transform;
            root.SetParent(transform, true);
            root.SetPositionAndRotation(p, Quaternion.LookRotation(direction));
            void Piece(Vector3 position, Vector3 scale, Quaternion rotation)
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.transform.SetParent(root, false);
                part.transform.localPosition = position;
                part.transform.localScale = scale;
                part.transform.localRotation = rotation;
                var collider = part.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                part.GetComponent<Renderer>().sharedMaterial = markerMaterial;
            }
            Piece(new Vector3(0,.9f,0), new Vector3(.16f,1.8f,.16f), Quaternion.identity);
            Piece(new Vector3(0,1.55f,0), new Vector3(.95f,.47f,.17f), Quaternion.identity);
            Piece(new Vector3(.13f,1.55f,.11f), new Vector3(.35f,.12f,.08f), Quaternion.Euler(0,0,35));
            Piece(new Vector3(.13f,1.55f,.11f), new Vector3(.35f,.12f,.08f), Quaternion.Euler(0,0,-35));
            var sign = new GameObject("Carved trail directions").transform;
            sign.SetParent(root, false);
            sign.localPosition = new Vector3(0, 2.15f, 0);
            var label = sign.gameObject.AddComponent<TextMesh>();
            label.text = t < .4f ? "Ribbon Landing / Greenway" : t < .6f ? "Meadow branch / Spool" : "Spool Meadow";
            label.fontSize = 48;
            label.characterSize = .028f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = new Color(1f,.89f,.62f);
            sign.gameObject.AddComponent<ScreenSafeWorldLabel>();
        }

        // Ground-following woven rest area at the branch junction.
        private void BuildRestPatch(float t)
        {
            var center = Point(t);
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            const int rings = 4, segments = 32;
            for (int r = 0; r <= rings; r++)
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                float radius = 4.5f * r / rings;
                var p = center + new Vector3(Mathf.Cos(angle)*radius, 0, Mathf.Sin(angle)*radius*.72f);
                if (Physics.Raycast(p + Vector3.up * 10f, Vector3.down, out var hit, 22f,
                    1 << 0, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
                p.y += .052f;
                vertices.Add(p);
                var weave = ((i + r) & 1) == 0 ? new Color(.67f,.48f,.26f) : new Color(.73f,.55f,.30f);
                colors.Add(Color.Lerp(weave, new Color(.38f,.47f,.23f), r == rings ? 1f : 0f));
                if (r == 0) continue;
                int a = (r-1)*segments+i, b = (r-1)*segments+(i+1)%segments;
                int c = r*segments+i, d = r*segments+(i+1)%segments;
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(b); triangles.Add(d); triangles.Add(c);
            }
            var mesh = new Mesh { name = "Woven junction rest patch" };
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); meshes.Add(mesh);
            var go = new GameObject("Greenway junction rest patch");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = pigment;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void BuildPath(bool branch)
        {
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            int count = branch ? 70 : 150;
            for (int i = 0; i <= count; i++)
            {
                float t = i / (float)count;
                var p = Point(t, branch);
                var tangent = Point(Mathf.Min(1f, t + .008f), branch) - Point(Mathf.Max(0f, t - .008f), branch);
                tangent.y = 0;
                var side = Vector3.Cross(Vector3.up, tangent.normalized);
                float width = (branch ? 1.65f : 2.7f) + .28f * Mathf.Sin(t * 31f);
                for (int j = 0; j < 5; j++)
                {
                    float u = (j - 2) / 2f;
                    var q = p + side * u * width;
                    if (Physics.Raycast(q + Vector3.up * 10f, Vector3.down, out var hit, 22f,
                        1 << 0, QueryTriggerInteraction.Ignore)) q.y = hit.point.y;
                    q.y += .045f;
                    vertices.Add(q);
                    float grain = Mathf.PerlinNoise(q.x * .4f, q.z * .4f);
                    var edge = new Color(.38f,.47f,.23f);
                    var center = Color.Lerp(new Color(.62f,.47f,.25f), new Color(.72f,.57f,.32f), grain);
                    colors.Add(Color.Lerp(center, edge, Mathf.Pow(Mathf.Abs(u), 4f)));
                }
                if (i == 0) continue;
                for (int j = 0; j < 4; j++)
                {
                    int a = (i - 1) * 5 + j, b = i * 5 + j;
                    triangles.Add(a); triangles.Add(b); triangles.Add(a + 1);
                    triangles.Add(a + 1); triangles.Add(b); triangles.Add(b + 1);
                }
            }
            var mesh = new Mesh { name = "Woven meadow path" };
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); meshes.Add(mesh);
            var go = new GameObject(branch ? "Meadow branch" : "Meadow greenway");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = pigment;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void OnDestroy()
        {
            foreach (var mesh in meshes) if (mesh != null) Destroy(mesh);
            if (pigment != null) Destroy(pigment);
            if (markerMaterial != null) Destroy(markerMaterial);
        }
    }
}
