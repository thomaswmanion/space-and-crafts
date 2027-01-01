using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Crafting
{
    /// <summary>Shared trim for one bridge. Attach to the scaled deck cube.</summary>
    public sealed class CraftBridgeDress : IDisposable
    {
        private Mesh _mesh;
        private Material[] _materials;

        public void Attach(Transform deck, int index)
        {
            if (deck == null || !EnsureResources()) return;
            var trim = new GameObject("RibbonWrapAndWoodGrain");
            trim.transform.SetParent(deck, false);
            trim.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = trim.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = _materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private bool EnsureResources()
        {
            if (_mesh != null) return true;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return false;
            _materials = new[]
            {
                MakeMaterial(shader, "Ribbon binding", new Color(0.96f, 0.83f, 0.48f)),
                MakeMaterial(shader, "Wood grain", new Color(0.48f, 0.25f, 0.12f))
            };
            var vertices = new List<Vector3>();
            var bindings = new List<int>();
            var grain = new List<int>();
            void Quad(List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                var n = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                triangles.Add(n); triangles.Add(n + 1); triangles.Add(n + 2);
                triangles.Add(n); triangles.Add(n + 2); triangles.Add(n + 3);
            }
            // Two narrow bands turn over the front and back edges of each deck.
            foreach (var x in new[] { -0.39f, 0.39f })
            {
                float l = x - 0.025f, r = x + 0.025f, y = 0.505f;
                Quad(bindings, new Vector3(l,y,-.505f), new Vector3(l,y,.505f),
                    new Vector3(r,y,.505f), new Vector3(r,y,-.505f));
                Quad(bindings, new Vector3(l,-.5f,-.505f), new Vector3(l,y,-.505f),
                    new Vector3(r,y,-.505f), new Vector3(r,-.5f,-.505f));
                Quad(bindings, new Vector3(r,-.5f,.505f), new Vector3(r,y,.505f),
                    new Vector3(l,y,.505f), new Vector3(l,-.5f,.505f));
                // Small dark pin heads fasten the ribbon near each edge.
                foreach (var z in new[] { -.40f, .40f })
                {
                    const float h = .509f, radius = .018f;
                    Quad(grain, new Vector3(x-radius,h,z), new Vector3(x,h,z+radius),
                        new Vector3(x+radius,h,z), new Vector3(x,h,z-radius));
                }
            }
            // A stitched diamond marks the walkable center from either approach.
            // Keep the edge bands clear and the motif flush with the plank top.
            const float stitchY = .511f;
            var north = new Vector3(0f, stitchY, .24f);
            var east = new Vector3(.13f, stitchY, 0f);
            var south = new Vector3(0f, stitchY, -.24f);
            var west = new Vector3(-.13f, stitchY, 0f);
            var innerNorth = new Vector3(0f, stitchY, .16f);
            var innerEast = new Vector3(.08f, stitchY, 0f);
            var innerSouth = new Vector3(0f, stitchY, -.16f);
            var innerWest = new Vector3(-.08f, stitchY, 0f);
            Quad(bindings, east, innerEast, innerNorth, north);
            Quad(bindings, south, innerSouth, innerEast, east);
            Quad(bindings, west, innerWest, innerSouth, south);
            Quad(bindings, north, innerNorth, innerWest, west);
            // Tapered grain marks sit beside the center stitch.
            for (var i = 0; i < 3; i++)
            {
                float z = -.30f + i * .28f;
                Quad(grain, new Vector3(-.30f,.504f,z), new Vector3(-.24f,.504f,z+.025f),
                    new Vector3(-.17f,.504f,z+.008f), new Vector3(-.24f,.504f,z+.012f));
                Quad(grain, new Vector3(.17f,.504f,z), new Vector3(.24f,.504f,z+.025f),
                    new Vector3(.30f,.504f,z+.008f), new Vector3(.24f,.504f,z+.012f));
            }
            _mesh = new Mesh { name = "RibbonBridgeDeckTrim" };
            _mesh.SetVertices(vertices);
            _mesh.subMeshCount = 2;
            _mesh.SetTriangles(bindings, 0);
            _mesh.SetTriangles(grain, 1);
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
            return true;
        }

        private static Material MakeMaterial(Shader shader, string name, Color color)
        {
            var material = new Material(shader) { name = name };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            else material.color = color;
            return material;
        }

        public void Dispose()
        {
            if (_mesh != null) UnityEngine.Object.Destroy(_mesh);
            if (_materials != null)
                foreach (var material in _materials)
                    if (material != null) UnityEngine.Object.Destroy(material);
            _mesh = null;
            _materials = null;
        }
    }
}
