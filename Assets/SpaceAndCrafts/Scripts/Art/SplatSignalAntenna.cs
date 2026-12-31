using UnityEngine;

namespace SpaceAndCrafts.Art
{
    // Runtime accessory attached to the animated cap. Uses the character's
    // rendered height so the signal stays proportional across scene scales.
    public static class SplatSignalAntenna
    {
        private const string RootName = "ART_SplatSignalAntenna";

        public static void Ensure(Transform cap, Transform visual, SkinnedMeshRenderer[] renderers)
        {
            if (cap == null || visual == null || cap.Find(RootName) != null) return;
            if (renderers == null || renderers.Length == 0) return;
            var bounds = new Bounds();
            bool found = false;
            foreach (var renderer in renderers)
            {
                if (renderer == null || !renderer.enabled) continue;
                if (!found) { bounds = renderer.bounds; found = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            if (!found || bounds.size.y < 0.01f) return;

            float h = bounds.size.y;
            Vector3 back = Vector3.ProjectOnPlane(-visual.forward, Vector3.up).normalized;
            if (back.sqrMagnitude < 0.5f) back = Vector3.back;
            Vector3 right = Vector3.Cross(Vector3.up, back).normalized;
            Vector3 basePoint = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z)
                + back * (h * 0.10f) - Vector3.up * (h * 0.08f);
            var root = new GameObject(RootName);
            root.transform.position = basePoint;
            root.transform.SetParent(cap, true);

            var stemMat = MakeMaterial(new Color(0.38f, 0.13f, 0.68f), false);
            var tipMat = MakeMaterial(new Color(0.95f, 0.32f, 0.045f), true);
            if (stemMat == null || tipMat == null) { Object.Destroy(root); return; }
            var path = new Vector3[9];
            Vector3 end = Vector3.zero;
            for (int i = 0; i < 9; i++)
            {
                float t = i / 8f;
                end = basePoint + Vector3.up * (h * 0.24f * Mathf.Sin(t * 1.25f))
                    + back * (h * 0.11f * t * t) + right * (h * 0.06f * t * t);
                path[i] = root.transform.InverseTransformPoint(end);
            }
            // A lit tube retains its volume from every camera angle.
            var stem = OrganicMeshFactory.TubeAlongPath(path, h * 0.023f, 10, "Splat_SignalStem");
            root.AddComponent<MeshFilter>().sharedMesh = stem;
            root.AddComponent<MeshRenderer>().sharedMaterial = stemMat;
            var tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            tip.name = "SignalTip";
            var collider = tip.GetComponent<Collider>();
            if (collider != null) { collider.enabled = false; Object.Destroy(collider); }
            tip.transform.position = end;
            tip.transform.localScale = Vector3.one * (h * 0.115f);
            tip.transform.SetParent(root.transform, true);
            tip.GetComponent<Renderer>().sharedMaterial = tipMat;
            var cleanup = root.AddComponent<SplatSignalAntennaCleanup>();
            cleanup.SetResources(stemMat, tipMat, stem);
        }

        private static Material MakeMaterial(Color color, bool glow)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return null;
            var mat = new Material(shader);
            mat.color = color;
            if (glow)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 0.18f);
            }
            return mat;
        }
    }

    internal sealed class SplatSignalAntennaCleanup : MonoBehaviour
    {
        private Material _stem, _tip;
        private Mesh _mesh;
        public void SetResources(Material stem, Material tip, Mesh mesh) { _stem = stem; _tip = tip; _mesh = mesh; }
        private void OnDestroy()
        {
            if (_stem != null) Destroy(_stem);
            if (_tip != null) Destroy(_tip);
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
