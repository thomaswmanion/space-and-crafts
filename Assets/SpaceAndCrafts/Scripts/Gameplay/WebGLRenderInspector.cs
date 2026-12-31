using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceAndCrafts.Rendering
{
    /// <summary>Opt-in player rendering diagnostics. Enable with ?renderprobe=1.</summary>
    public sealed class WebGLRenderInspector : MonoBehaviour
    {
        private const string Flag = "renderprobe=1";
        private string _report = "Click a visible surface to inspect its renderers.";
        private Vector2 _scroll;
        private readonly MaterialPropertyBlock _block = new();
        private readonly List<Hit> _hits = new();

        private struct Hit
        {
            public Renderer renderer;
            public float depth;
            public bool triangle;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (string.IsNullOrEmpty(Application.absoluteURL) ||
                Application.absoluteURL.IndexOf(Flag, StringComparison.OrdinalIgnoreCase) < 0)
                return;
            var host = new GameObject("WebGL Render Inspector");
            DontDestroyOnLoad(host);
            var inspector = host.AddComponent<WebGLRenderInspector>();
#if UNITY_WEBGL && !UNITY_EDITOR
            if (Application.absoluteURL.IndexOf("inspectscene=arrival", StringComparison.OrdinalIgnoreCase) >= 0 &&
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "RainbowWorld_Arrival")
                inspector.StartCoroutine(inspector.LoadInspectionScene());
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        private System.Collections.IEnumerator LoadInspectionScene()
        {
            // Let the initial scene finish initialization before changing scenes.
            yield return null;
            var load = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("RainbowWorld_Arrival");
            if (load != null) yield return load;
            Debug.Log("[WebGLRenderInspector] Arrival inspection scene loaded.");
        }
#endif

        private void OnGUI()
        {
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 &&
                e.mousePosition.x > 370 && Camera.main != null)
            {
                Inspect(new Vector2(e.mousePosition.x, Screen.height - e.mousePosition.y));
            }
            GUILayout.BeginArea(new Rect(8, 8, 350, Mathf.Min(320, Screen.height - 16)), GUI.skin.box);
            GUILayout.Label("Render inspector  |  Click scene");
            _scroll = GUILayout.BeginScrollView(_scroll);
            GUILayout.TextArea(_report);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        // Unity SendMessage("WebGL Render Inspector", "InspectNormalized", "0.25,0.60").
        // Coordinates are viewport fractions measured from the bottom left.
        [UnityEngine.Scripting.Preserve]
        public void InspectNormalized(string coordinates)
        {
            var parts = (coordinates ?? "").Split(',');
            if (parts.Length != 2 ||
                !float.TryParse(parts[0], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var x) ||
                !float.TryParse(parts[1], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var y) ||
                Camera.main == null)
            {
                Debug.LogWarning("[WebGLRenderInspector] Expected normalized x,y and a main camera.");
                return;
            }
            Inspect(new Vector2(Mathf.Clamp01(x) * Screen.width, Mathf.Clamp01(y) * Screen.height));
        }

        private void Inspect(Vector2 point)
        {
            var camera = Camera.main;
            var ray = camera.ScreenPointToRay(point);
            _hits.Clear();
            foreach (var renderer in FindObjectsByType<Renderer>())
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                    renderer is ParticleSystemRenderer || renderer is TrailRenderer ||
                    renderer is LineRenderer || renderer.bounds.size.magnitude > 40f ||
                    (camera.cullingMask & (1 << renderer.gameObject.layer)) == 0)
                    continue;
                if (!renderer.bounds.IntersectRay(ray, out var depth) || depth < 0f) continue;
                bool triangle = TryMeshHit(renderer, ray, out var meshDepth);
                // Readable meshes that miss the ray are not visible at this point.
                if (!triangle && CanReadMesh(renderer)) continue;
                _hits.Add(new Hit { renderer = renderer, depth = triangle ? meshDepth : depth, triangle = triangle });
            }
            _hits.Sort((a, b) => a.triangle != b.triangle
                ? (a.triangle ? -1 : 1) : a.depth.CompareTo(b.depth));
            var report = new System.Text.StringBuilder();
            report.AppendLine("Screen " + point + " | bounds candidates " + _hits.Count);
            for (var i = 0; i < _hits.Count; i++)
            {
                var hit = _hits[i];
                var renderer = hit.renderer;
                report.AppendLine((hit.triangle ? "mesh " : "bounds ") +
                    hit.depth.ToString("F2") + "m " + HierarchyPath(renderer.transform));
                _block.Clear();
                renderer.GetPropertyBlock(_block);
                if (!_block.isEmpty)
                {
                    report.Append("  renderer propertyBlock=true");
                    if (_block.HasColor("_BaseColor")) report.Append(" base=" + _block.GetColor("_BaseColor"));
                    if (_block.HasColor("_Color")) report.Append(" color=" + _block.GetColor("_Color"));
                    report.AppendLine();
                }
                var materials = renderer.sharedMaterials;
                for (var slot = 0; slot < materials.Length; slot++)
                {
                    var mat = materials[slot];
                    var shader = mat != null ? mat.shader : null;
                    report.Append("  [" + slot + "] " + (mat != null ? mat.name : "<null>"));
                    report.Append(" shader=" + (shader != null ? shader.name : "<null>"));
                    if (shader != null) report.Append(" supported=" + shader.isSupported + " passes=" + shader.passCount);
                    if (mat != null && mat.HasProperty("_BaseColor"))
                        report.Append(" base=" + mat.GetColor("_BaseColor"));
                    _block.Clear();
                    renderer.GetPropertyBlock(_block, slot);
                    if (!_block.isEmpty)
                    {
                        report.Append(" propertyBlock=true");
                        if (_block.HasColor("_BaseColor")) report.Append(" blockBase=" + _block.GetColor("_BaseColor"));
                        if (_block.HasColor("_Color")) report.Append(" blockColor=" + _block.GetColor("_Color"));
                    }
                    report.AppendLine();
                }
            }
            _report = report.ToString();
            _scroll = Vector2.zero;
            Debug.Log("[WebGLRenderInspector] " + _report);
        }

        private static Mesh ReadableMesh(Renderer renderer)
        {
            var filter = renderer.GetComponent<MeshFilter>();
            var mesh = filter != null ? filter.sharedMesh : null;
            return mesh != null && mesh.isReadable && mesh.vertexCount <= 30000 ? mesh : null;
        }

        private static bool CanReadMesh(Renderer renderer) => ReadableMesh(renderer) != null;

        private static bool TryMeshHit(Renderer renderer, Ray ray, out float distance)
        {
            distance = float.PositiveInfinity;
            var mesh = ReadableMesh(renderer);
            if (mesh == null) return false;
            var inverse = renderer.transform.worldToLocalMatrix;
            var origin = inverse.MultiplyPoint3x4(ray.origin);
            var direction = inverse.MultiplyVector(ray.direction);
            var vertices = mesh.vertices;
            var indices = mesh.triangles;
            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                var a = vertices[indices[i]];
                var edge1 = vertices[indices[i + 1]] - a;
                var edge2 = vertices[indices[i + 2]] - a;
                var p = Vector3.Cross(direction, edge2);
                var determinant = Vector3.Dot(edge1, p);
                if (Mathf.Abs(determinant) < 0.0000001f) continue;
                var inv = 1f / determinant;
                var t = origin - a;
                var u = Vector3.Dot(t, p) * inv;
                if (u < 0f || u > 1f) continue;
                var q = Vector3.Cross(t, edge1);
                var v = Vector3.Dot(direction, q) * inv;
                if (v < 0f || u + v > 1f) continue;
                var d = Vector3.Dot(edge2, q) * inv;
                if (d >= 0f && d < distance) distance = d;
            }
            return !float.IsPositiveInfinity(distance);
        }

        private static string HierarchyPath(Transform node)
        {
            var path = node.name;
            while (node.parent != null)
            {
                node = node.parent;
                path = node.name + "/" + path;
            }
            return path;
        }
    }
}
