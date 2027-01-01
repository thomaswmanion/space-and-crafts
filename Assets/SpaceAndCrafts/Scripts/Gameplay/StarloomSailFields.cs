using System.Collections.Generic;
using SpaceAndCrafts.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Wind-woven survey sails at the edges of the Starloom uplands.</summary>
    public sealed class StarloomSailFields : MonoBehaviour
    {
        private Material surface;
        private readonly List<Mesh> meshes = new();
        private static readonly Color[] Colors = {
            new(.38f,.21f,.12f), new(.91f,.65f,.29f),
            new(.27f,.70f,.67f), new(.62f,.43f,.79f), new(.89f,.74f,.47f)
        };

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find(nameof(StarloomSailFields)) != null) return;
            var root = new GameObject(nameof(StarloomSailFields));
            root.transform.SetParent(parent, true);
            root.AddComponent<StarloomSailFields>().Build();
        }

        private static Vector3 Ground(float x, float z)
            => new Vector3(x, RainbowExpanseTerrain.HeightAt(x, z), z);

        private void Build()
        {
            surface = RuntimeSurfaceMaterials.CreateOpaque("Starloom woven pigments", Color.white);
            if (surface == null) return;
            var source = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var cube = source.GetComponent<MeshFilter>().sharedMesh;
            source.SetActive(false);
            Destroy(source);
            var groups = new List<CombineInstance>[Colors.Length];
            for (int i = 0; i < groups.Length; i++) groups[i] = new List<CombineInstance>();
            void Board(Vector3 a, Vector3 b, float width, float depth, int pigment)
            {
                Vector3 d = b - a;
                if (d.sqrMagnitude < .0001f) return;
                var matrix = Matrix4x4.TRS((a+b)*.5f, Quaternion.FromToRotation(Vector3.up,d.normalized),
                    new Vector3(width,d.magnitude,depth));
                groups[pigment].Add(new CombineInstance { mesh = cube, transform = matrix });
            }

            // Keep the summit approach and the central loom clear. The two
            // staggered banks sit off the approach, facing the hub.
            for (int bank = 0; bank < 2; bank++)
            for (int panel = 0; panel < 3; panel++)
            {
                float x = -1020f + (bank == 0 ? -34f : 33f) + panel * 5.5f;
                float z = 160f + (bank == 0 ? -27f : 26f) + panel * 2f;
                Vector3 p = Ground(x,z);
                Vector3 left = p + Vector3.left * 2f, right = p + Vector3.right * 2f;
                left.y = Ground(left.x,left.z).y - .15f;
                right.y = Ground(right.x,right.z).y - .15f;
                // Only the timber uprights block movement. The banks remain
                // open around the edges and the approach stays unobstructed.
                PostCollider(left);
                PostCollider(right);
                Board(left,left+Vector3.up*4.1f,.20f,.20f,0);
                Board(right,right+Vector3.up*4.1f,.20f,.20f,0);
                Board(left+Vector3.up*4f,right+Vector3.up*4f,.18f,.18f,1);
                Board(left+Vector3.up*.65f,right+Vector3.up*.65f,.16f,.16f,0);
                // Woven strips leave small gaps and alternate thread colors.
                for (int stripe = 0; stripe < 7; stripe++)
                {
                    float sx = x - 1.56f + stripe * .52f;
                    float bow = Mathf.Sin(stripe * Mathf.PI / 6f) * .28f;
                    Vector3 low = new Vector3(sx,p.y+.9f,z);
                    Vector3 mid = new Vector3(sx,p.y+2.35f,z+bow);
                    Vector3 high = new Vector3(sx,p.y+3.8f,z);
                    int color = (stripe+panel+bank)%3+2;
                    Board(low,mid,.40f,.075f,color);
                    Board(mid,high,.40f,.075f,color);
                }
                // Fine weft crosses the colored warp in alternating rows.
                for (int row = 0; row < 6; row++)
                {
                    float y = p.y + 1.08f + row * .49f;
                    for (int stripe = 0; stripe < 6; stripe++)
                    {
                        float x0 = x - 1.68f + stripe * .56f;
                        float z0 = z + (((stripe + row) & 1) == 0 ? .25f : -.04f);
                        float z1 = z + (((stripe + row) & 1) == 0 ? -.04f : .25f);
                        Board(new Vector3(x0,y,z0), new Vector3(x0+.56f,y,z1), .045f,.045f,4);
                    }
                }
                Board(left+Vector3.up*3.95f,right+Vector3.up*.7f,.055f,.055f,4);
            }
            for (int i = 0; i < groups.Length; i++)
            {
                var mesh = new Mesh { name = "Starloom woven bank " + i, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(groups[i].ToArray(), true, true);
                meshes.Add(mesh);
                var go = new GameObject("Woven bank " + i);
                go.transform.SetParent(transform, false);
                go.transform.position = Vector3.zero;
                go.transform.rotation = Quaternion.identity;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = surface;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", Colors[i]); block.SetColor("_Color", Colors[i]);
                renderer.SetPropertyBlock(block);
            }
        }

        private void PostCollider(Vector3 foot)
        {
            var go = new GameObject("Timber post collision");
            go.transform.SetParent(transform, true);
            go.transform.position = foot + Vector3.up * 2.05f;
            var collider = go.AddComponent<BoxCollider>();
            collider.size = new Vector3(.22f, 4.1f, .22f);
        }

        private void OnDestroy()
        {
            foreach (var mesh in meshes) if (mesh != null) Destroy(mesh);
            if (surface != null) Destroy(surface);
        }
    }
}
