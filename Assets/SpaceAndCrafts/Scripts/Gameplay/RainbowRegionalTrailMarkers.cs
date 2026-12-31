using System.Collections.Generic;
using SpaceAndCrafts.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Approach markers echo the regional landmarks at the outer trail edges.</summary>
    public sealed class RainbowRegionalTrailMarkers : MonoBehaviour
    {
        private readonly List<Mesh> meshes = new();
        private Material surface;
        private static readonly Color[] Tints = {
            new(.20f,.65f,.54f), new(.85f,.50f,.20f), new(.62f,.38f,.83f),
            new(.24f,.67f,.83f), new(.94f,.63f,.26f), new(.70f,.41f,.83f) };
        private static readonly string[] Symbols = { "Ribbon", "Spool", "Wind", "Prism", "Lantern", "Loom" };

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowRegionalTrailMarkers") != null) return;
            var go = new GameObject("RainbowRegionalTrailMarkers");
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.AddComponent<RainbowRegionalTrailMarkers>().Build();
        }

        private void Build()
        {
            surface = RuntimeSurfaceMaterials.CreateOpaque("Trail marker pigments", Color.white);
            if (surface == null) return;
            // Place paired approach markers clear of the existing central sculptures.
            for (int region = 0; region < RainbowExpanseLandmarks.RegionCount; region++)
            {
                Vector3 center = RainbowExpanseLandmarks.RegionCenter(region);
                Vector3 toward = Vector3.ProjectOnPlane(RainbowExpanseLandmarks.RegionCenter(0) - center, Vector3.up);
                if (toward.sqrMagnitude < 1f) toward = Vector3.forward;
                toward.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, toward);
                for (int flank = -1; flank <= 1; flank += 2)
                {
                    Vector3 pos = center + toward * (region == 0 ? 18f : 52f) + side * flank * 5f;
                    pos.y = RainbowExpanseTerrain.HeightAt(pos.x, pos.z) - .10f;
                    var marker = new GameObject(Symbols[region] + " approach");
                    marker.transform.SetParent(transform, true);
                    marker.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(toward));
                    BuildMarker(marker.transform, region, flank);
                }
            }
        }

        private void BuildMarker(Transform root, int region, int flank)
        {
            var wood = new Color(.33f,.17f,.08f);
            var gold = new Color(.88f,.65f,.32f);
            var shapes = new List<CombineInstance>[3] { new(), new(), new() };
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = temp.GetComponent<MeshFilter>().sharedMesh;
            temp.GetComponent<Collider>().enabled = false;
            Destroy(temp);
            void Add(Vector3 p, Vector3 scale, int pigment, Quaternion? rotation = null)
            {
                shapes[pigment].Add(new CombineInstance { mesh = cube,
                    transform = Matrix4x4.TRS(p, rotation ?? Quaternion.identity, scale) });
            }
            Add(new(0,.12f,0),new(1.05f,.24f,.85f),0);
            Add(new(0,1.13f,0),new(.21f,2.1f,.21f),0);
            Add(new(0,2.13f,0),new(1.28f,1.18f,.22f),0);
            Add(new(0,2.13f,.13f),new(1.10f,1.00f,.08f),2);
            Add(new(0,2.76f,0),new(1.42f,.13f,.40f),1);
            // Each region has a different geometric emblem on the painted face.
            float z = .20f;
            if (region == 0 || region == 2 || region == 5)
            {
                int bars = region == 0 ? 2 : region == 2 ? 4 : 3;
                for (int i = 0; i < bars; i++)
                    Add(new((i-(bars-1)*.5f)*.22f,2.13f,z),new(.11f,.70f,.06f),1,
                        Quaternion.Euler(0,0,region == 2 ? -28f : 20f));
            }
            else
            {
                Add(new(0,2.13f,z),new(.56f,.56f,.06f),1,Quaternion.Euler(0,0,45));
                Add(new(0,2.13f,z+.04f),new(.25f,.25f,.05f),0,Quaternion.Euler(0,0,45));
            }
            // A pointer underneath faces toward the region center.
            Add(new(0,1.34f,0),new(.87f,.19f,.30f),1);
            Add(new(-flank*.38f,1.34f,0),new(.22f,.19f,.34f),1,Quaternion.Euler(0,45,0));
            Color[] colors = { wood, gold, Tints[region] };
            for (int i = 0; i < shapes.Length; i++)
            {
                var mesh = new Mesh { name = "Regional trail joinery" };
                mesh.CombineMeshes(shapes[i].ToArray(), true, true);
                meshes.Add(mesh);
                var part = new GameObject("Pigment " + i);
                part.transform.SetParent(root, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = surface;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", colors[i]); block.SetColor("_Color", colors[i]);
                renderer.SetPropertyBlock(block);
            }
        }

        private void OnDestroy()
        {
            foreach (var mesh in meshes) if (mesh != null) Destroy(mesh);
            if (surface != null) Destroy(surface);
        }
    }
}
