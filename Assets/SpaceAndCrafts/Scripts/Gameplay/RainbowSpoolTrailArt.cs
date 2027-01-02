using System.Collections.Generic;
using SpaceAndCrafts.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Non-colliding woven ground trails between the meadow stations.</summary>
    public sealed class RainbowSpoolTrailArt : MonoBehaviour
    {
        private readonly List<Mesh> meshes = new List<Mesh>();
        private MeshRenderer[] branches;
        private MaterialPropertyBlock block;

        public static RainbowSpoolTrailArt Create(Transform parent, Vector3[] positions)
        {
            var root = new GameObject("Spool Meadow woven trails");
            root.transform.SetParent(parent, false);
            var art = root.AddComponent<RainbowSpoolTrailArt>();
            art.Build(positions);
            return art;
        }

        private void Build(Vector3[] positions)
        {
            block = new MaterialPropertyBlock();
            if (positions == null || positions.Length == 0) return;
            var center = Vector3.zero;
            foreach (var p in positions) center += p;
            center /= positions.Length;
            branches = new MeshRenderer[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                var end = positions[i];
                var direction = end - center;
                direction.y = 0f;
                if (direction.sqrMagnitude < .1f) continue;
                var side = Vector3.Cross(Vector3.up, direction.normalized);
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                int count = Mathf.CeilToInt(direction.magnitude / 1.5f);
                for (int step = 1; step < count; step++)
                {
                    var p = Vector3.Lerp(center, end, step / (float)count);
                    // Two alternating diagonal strands suggest woven thread.
                    for (int strand = -1; strand <= 1; strand += 2)
                    {
                        var q = p + side * strand * .19f;
                        if (!Physics.Raycast(q + Vector3.up * 6f, Vector3.down, out var hit, 14f,
                            SpaceAndCrafts.Player.SplatMotor.DefaultWalkableGroundMask,
                            QueryTriggerInteraction.Ignore) || hit.normal.y < .75f) continue;
                        var along = (direction.normalized + side * strand * .65f);
                        along = Vector3.ProjectOnPlane(along, hit.normal).normalized * .38f;
                        var across = Vector3.Cross(hit.normal, along).normalized * .065f;
                        var point = transform.InverseTransformPoint(hit.point + hit.normal * .035f);
                        var localAlong = transform.InverseTransformVector(along);
                        var localAcross = transform.InverseTransformVector(across);
                        int n = vertices.Count;
                        vertices.Add(point - localAlong - localAcross);
                        vertices.Add(point - localAlong + localAcross);
                        vertices.Add(point + localAlong + localAcross);
                        vertices.Add(point + localAlong - localAcross);
                        triangles.Add(n); triangles.Add(n + 2); triangles.Add(n + 1);
                        triangles.Add(n); triangles.Add(n + 3); triangles.Add(n + 2);
                    }
                }
                var mesh = new Mesh { name = "Meadow woven thread" };
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                meshes.Add(mesh);
                var branch = new GameObject("Woven branch " + (i + 1));
                branch.transform.SetParent(transform, false);
                branch.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = branch.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                branches[i] = renderer;
            }
            SetMask(0);
        }

        public void SetMask(int mask)
        {
            if (branches == null) return;
            for (int i = 0; i < branches.Length; i++)
            {
                if (branches[i] == null) continue;
                var color = (mask & (1 << i)) != 0
                    ? new Color(.35f, .90f, .73f)
                    : new Color(.77f, .61f, .34f);
                block.Clear();
                block.SetColor("_BaseColor", color);
                block.SetColor("_Color", color);
                branches[i].SetPropertyBlock(block);
            }
        }

        private void OnDestroy()
        {
            foreach (var mesh in meshes)
                if (mesh != null) Destroy(mesh);
            meshes.Clear();
        }
    }
}
