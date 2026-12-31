using System.Collections.Generic;
using SpaceAndCrafts.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>A freestanding ribbon sculpture beside Ribbon Landing.</summary>
    public sealed class RainbowRibbonSculpture : MonoBehaviour
    {
        private Material surface;
        private readonly List<Mesh> ribbons = new List<Mesh>();
        public static Vector3 Location => new Vector3(-76f, RainbowExpanseTerrain.HeightAt(-76f, 47f), 47f);

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RibbonLandingSculpture") != null) return;
            var root = new GameObject("RibbonLandingSculpture");
            root.transform.SetParent(parent, true);
            root.transform.position = Location;
            root.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
            root.AddComponent<RainbowRibbonSculpture>().Build();
        }

        private void Build()
        {
            surface = RuntimeSurfaceMaterials.CreateOpaque("Ribbon sculpture pigments", Color.white);
            if (surface == null) return;
            var wood = new Color(.35f,.18f,.09f);
            var gold = new Color(.9f,.61f,.24f);
            Piece(PrimitiveType.Cylinder, new Vector3(0,.12f,0), new Vector3(4.2f,.18f,4.2f), Quaternion.identity, wood);
            Piece(PrimitiveType.Cylinder, new Vector3(0,.34f,0), new Vector3(3.9f,.08f,3.9f), Quaternion.identity, gold);
            // Continuous folded strips keep the silhouette readable at a distance
            // and use one renderer per ribbon.
            var colors = new[] { new Color(.9f,.3f,.31f), new Color(.13f,.68f,.65f), new Color(.53f,.36f,.82f) };
            for (int band = 0; band < 3; band++)
            {
                BuildRibbon(band, colors[band]);
            }
            Piece(PrimitiveType.Sphere, new Vector3(0,6.12f,0), Vector3.one*.55f, Quaternion.identity, gold);
        }

        private void BuildRibbon(int band, Color color)
        {
            const int segments = 32;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            Vector3[] previous = null;
            for (int step = 0; step <= segments; step++)
            {
                float t = step / (float)segments;
                float angle = t * Mathf.PI * 2.1f + band * Mathf.PI * 2f / 3f;
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var tangent = new Vector3(-radial.z, 0f, radial.x);
                var center = radial * (1.05f * (1f - .52f * t)) + Vector3.up * (.45f + 5.6f * t);
                var width = tangent * (.13f + .035f * Mathf.Sin(t * Mathf.PI));
                var thickness = radial * .045f;
                var ring = new[] { center - width - thickness, center + width - thickness,
                    center + width + thickness, center - width + thickness };
                if (previous != null)
                {
                    for (int face = 0; face < 4; face++)
                    {
                        int next = (face + 1) % 4, start = vertices.Count;
                        vertices.Add(previous[face]); vertices.Add(previous[next]);
                        vertices.Add(ring[next]); vertices.Add(ring[face]);
                        triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                        triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
                    }
                }
                previous = ring;
            }
            var mesh = new Mesh { name = "Ribbon Landing band " + band };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            ribbons.Add(mesh);
            var go = new GameObject("Folded ribbon " + band);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = surface;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }

        private void Piece(PrimitiveType type, Vector3 position, Vector3 scale, Quaternion rotation, Color color)
        {
            var piece = GameObject.CreatePrimitive(type);
            piece.transform.SetParent(transform, false);
            piece.transform.localPosition = position;
            piece.transform.localRotation = rotation;
            piece.transform.localScale = scale;
            var collider = piece.GetComponent<Collider>();
            if (collider != null) { collider.enabled = false; Destroy(collider); }
            var renderer = piece.GetComponent<Renderer>();
            renderer.sharedMaterial = surface;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }

        private void OnDestroy()
        {
            foreach (var ribbon in ribbons) if (ribbon != null) Destroy(ribbon);
            if (surface != null) Destroy(surface);
        }
    }
}
