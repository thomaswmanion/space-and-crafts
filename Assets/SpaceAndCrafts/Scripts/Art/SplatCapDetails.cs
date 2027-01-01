using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Art
{
    /// <summary>Seams and top button fitted to the organic Splat cap.</summary>
    [DisallowMultipleComponent]
    public sealed class SplatCapDetails : MonoBehaviour
    {
        private Mesh _mesh;

        public static void Install(Transform visual)
        {
            if (visual == null) return;
            foreach (var part in visual.GetComponentsInChildren<Transform>(true))
            {
                if (part.name != "ART_BackwardsCap") continue;
                if (part.GetComponentInChildren<SplatCapDetails>(true) != null) return;
                var capRenderer = part.GetComponent<Renderer>();
                if (capRenderer == null || capRenderer.sharedMaterial == null) return;
                var detail = new GameObject("Sewn cap panels");
                detail.transform.SetParent(part, false);
                detail.AddComponent<SplatCapDetails>().Build(capRenderer.sharedMaterial);
                return;
            }
        }

        private void Build(Material capMaterial)
        {
            var pieces = new List<CombineInstance>();
            var temporary = new List<Mesh>();
            // Match the crown profile in BackwardsBaseballCap. The tiny raised
            // thread stays on the crown when the head turns in gameplay.
            var profile = new[] { new Vector2(.035f, .396f), new Vector2(.065f, .392f),
                new Vector2(.15f, .344f), new Vector2(.235f, .256f),
                new Vector2(.292f, .148f), new Vector2(.312f, .045f) };
            for (var panel = 0; panel < 6; panel++)
            {
                var angle = (panel + .5f) * Mathf.PI / 3f;
                var radial = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                var path = new List<Vector3>(30);
                for (var i = 0; i < profile.Length - 1; i++)
                for (var step = 0; step < 5; step++)
                {
                    var p = Vector2.Lerp(profile[i], profile[i + 1], step / 5f);
                    path.Add(radial * (p.y + .002f) + Vector3.up * (p.x + .001f));
                }
                path.Add(radial * .047f + Vector3.up * .313f);
                var seam = OrganicMeshFactory.TubeAlongPath(path, .0045f, 6, "Splat cap seam");
                temporary.Add(seam);
                pieces.Add(new CombineInstance { mesh = seam, transform = Matrix4x4.identity });
                // Short cross stitches follow each panel seam on the crown.
                // Their offset keeps the thread clear of the cloth surface.
                var tangent = new Vector3(radial.z, 0f, -radial.x);
                for (int i = 3; i < path.Count - 2; i += 3)
                {
                    var center = path[i] + radial * .0015f;
                    var stitch = OrganicMeshFactory.TubeAlongPath(new List<Vector3> {
                        center - tangent * .008f - Vector3.up * .0015f,
                        center + radial * .001f,
                        center + tangent * .008f + Vector3.up * .0015f
                    }, .0018f, 5, "Cap cross stitch");
                    temporary.Add(stitch);
                    pieces.Add(new CombineInstance { mesh = stitch, transform = Matrix4x4.identity });
                }
            }
            var button = OrganicMeshFactory.SoftBlob(2, .043f, 1f, 0f);
            temporary.Add(button);
            pieces.Add(new CombineInstance { mesh = button, transform = Matrix4x4.TRS(
                Vector3.up * .319f, Quaternion.identity, new Vector3(1f, .47f, 1f)) });
            _mesh = new Mesh { name = "Splat cap stitching and button" };
            _mesh.CombineMeshes(pieces.ToArray(), true, true);
            foreach (var mesh in temporary) DisposeMesh(mesh);
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = capMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            var cloth = capMaterial.HasProperty("_BaseColor") ? capMaterial.GetColor("_BaseColor") : new Color(.56f, .38f, .76f);
            block.SetColor("_BaseColor", Color.Lerp(cloth, new Color(.85f, .73f, .92f), .23f));
            renderer.SetPropertyBlock(block);
        }

        private static void DisposeMesh(Mesh mesh)
        {
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }

        private void OnDestroy() => DisposeMesh(_mesh);
    }
}
