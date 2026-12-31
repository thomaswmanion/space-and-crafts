using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.VFX
{
    /// <summary>Projects the expanding warning and full danger boundary onto nearby walkable ground.</summary>
    public sealed class BossSlamGroundTelegraph : MonoBehaviour
    {
        private const int Segments = 48;
        private const float RefreshInterval = 0.08f;
        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private readonly Vector3[] _vertices = new Vector3[Segments * 9];
        private readonly Color[] _colors = new Color[Segments * 9];
        private readonly int[] _indices = new int[Segments * 15];
        private readonly Vector3[] _directions = new Vector3[Segments];
        private readonly Vector3[] _innerGround = new Vector3[Segments];
        private readonly Vector3[] _outerGround = new Vector3[Segments];
        private readonly bool[] _innerValid = new bool[Segments];
        private readonly bool[] _outerValid = new bool[Segments];
        private Transform _owner;
        private Mesh _mesh;
        private Material _material;
        private MeshRenderer _renderer;
        private float _nextRefresh;
        private float _lastRadius = -1f;
        private float _lastMax = -1f;

        public static BossSlamGroundTelegraph Create(Transform owner)
        {
            if (owner == null) return null;
            // The resource keeps the vertex-color shader in WebGL builds.
            var shader = Resources.Load<Shader>("Rendering/TrailPaint");
            if (shader == null) return null;
            var go = new GameObject("FX_RattleSlamTelegraph");
            go.transform.SetParent(owner, false);
            var telegraph = go.AddComponent<BossSlamGroundTelegraph>();
            telegraph._owner = owner;
            telegraph._material = new Material(shader) { name = "RattleSlamWarning" };
            telegraph._mesh = new Mesh { name = "RattleSlamWarning" };
            telegraph._mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = telegraph._mesh;
            telegraph._renderer = go.AddComponent<MeshRenderer>();
            telegraph._renderer.sharedMaterial = telegraph._material;
            telegraph._renderer.shadowCastingMode = ShadowCastingMode.Off;
            telegraph._renderer.receiveShadows = false;
            telegraph._renderer.enabled = false;
            return telegraph;
        }

        public void Hide()
        {
            if (_renderer != null) _renderer.enabled = false;
            _lastRadius = -1f;
        }

        public void SetRadius(float radius, float maxRadius)
        {
            if (_owner == null || _mesh == null || maxRadius <= 0f) return;
            // Runtime arrays are rebuilt on a Unity domain reload.
            if (_directions[0].sqrMagnitude < 0.5f)
            {
                for (var i = 0; i < Segments; i++)
                {
                    var a = i * Mathf.PI * 2f / Segments;
                    _directions[i] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                }
            }
            _renderer.enabled = true;
            radius = Mathf.Clamp(radius, 0.05f, maxRadius);
            var refresh = _lastRadius < 0f || Time.time >= _nextRefresh
                || !Mathf.Approximately(maxRadius, _lastMax);
            if (refresh)
            {
                _nextRefresh = Time.time + RefreshInterval;
                SampleRing(radius, _innerGround, _innerValid);
                SampleRing(maxRadius, _outerGround, _outerValid);
            }
            else if (Mathf.Approximately(radius, _lastRadius)) return;

            // Move the expanding edge every frame while bounding terrain queries
            // to the refresh interval. The fixed boundary remains visible throughout.
            _lastRadius = radius;
            _lastMax = maxRadius;
            var count = 0;
            AddRing(radius, 0.12f, new Color(1f, 0.48f, 0.16f, 0.88f), _innerGround, _innerValid, ref count);
            AddRing(maxRadius, 0.055f, new Color(1f, 0.67f, 0.26f, 0.72f), _outerGround, _outerValid, ref count);
            AddBoundaryTicks(maxRadius, ref count);
            _mesh.Clear();
            _mesh.vertices = _vertices;
            _mesh.colors = _colors;
            _mesh.SetTriangles(_indices, 0, count, 0, false);
            _mesh.RecalculateBounds();
        }

        private void SampleRing(float radius, Vector3[] ground, bool[] valid)
        {
            var center = _owner.position;
            for (var i = 0; i < Segments; i++)
                valid[i] = TryGround(center + _directions[i] * radius, out ground[i]);
        }

        // Fixed inward ticks distinguish the actual damage radius from the
        // moving countdown edge, including during the quick follow-up slam.
        private void AddBoundaryTicks(float radius, ref int count)
        {
            var color = new Color(1f, 0.79f, 0.32f, 0.9f);
            for (int i = 0; i < Segments; i += 4)
            {
                if (!_outerValid[i]) continue;
                var p = _outerGround[i];
                var inward = -_directions[i];
                var side = Vector3.Cross(Vector3.up, inward) * 0.065f;
                var tip = p + inward * Mathf.Min(0.38f, radius * 0.15f);
                int v = (count / 6) * 4;
                if (v + 3 >= _vertices.Length || count + 5 >= _indices.Length) break;
                _vertices[v] = transform.InverseTransformPoint(p - side);
                _vertices[v + 1] = transform.InverseTransformPoint(p + side);
                _vertices[v + 2] = transform.InverseTransformPoint(tip + side);
                _vertices[v + 3] = transform.InverseTransformPoint(tip - side);
                for (int j = 0; j < 4; j++) _colors[v + j] = color;
                _indices[count++] = v; _indices[count++] = v + 2; _indices[count++] = v + 1;
                _indices[count++] = v; _indices[count++] = v + 3; _indices[count++] = v + 2;
            }
        }

        private void AddRing(float radius, float width, Color color, Vector3[] ground, bool[] valid, ref int count)
        {
            var center = _owner.position;
            for (var i = 0; i < Segments; i++)
            {
                var next = (i + 1) % Segments;
                if (!valid[i] || !valid[next] || Mathf.Abs(ground[i].y - ground[next].y) > 0.65f) continue;
                var da = _directions[i];
                var db = _directions[next];
                var pa = center + da * radius;
                var pb = center + db * radius;
                pa.y = ground[i].y;
                pb.y = ground[next].y;
                var v = (count / 6) * 4;
                if (v + 3 >= _vertices.Length) break;
                _vertices[v] = transform.InverseTransformPoint(pa - da * width * 0.5f);
                _vertices[v + 1] = transform.InverseTransformPoint(pa + da * width * 0.5f);
                _vertices[v + 2] = transform.InverseTransformPoint(pb + db * width * 0.5f);
                _vertices[v + 3] = transform.InverseTransformPoint(pb - db * width * 0.5f);
                for (var j = 0; j < 4; j++) _colors[v + j] = color;
                _indices[count++] = v;
                _indices[count++] = v + 2;
                _indices[count++] = v + 1;
                _indices[count++] = v;
                _indices[count++] = v + 3;
                _indices[count++] = v + 2;
            }
        }

        private bool TryGround(Vector3 p, out Vector3 ground)
        {
            ground = p;
            var n = Physics.RaycastNonAlloc(p + Vector3.up * 1.3f, Vector3.down, _hits,
                2.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var best = float.PositiveInfinity;
            for (var i = 0; i < n; i++)
            {
                var hit = _hits[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(_owner)
                    || hit.normal.y < 0.65f || Mathf.Abs(hit.point.y - _owner.position.y) > 1.25f
                    || hit.collider.GetComponentInParent<SpaceAndCrafts.Player.SplatMotor>() != null)
                    continue;
                var distance = Mathf.Abs(hit.point.y - _owner.position.y);
                if (distance >= best) continue;
                best = distance;
                ground = hit.point + Vector3.up * 0.045f;
            }
            return !float.IsPositiveInfinity(best);
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }
    }
}

