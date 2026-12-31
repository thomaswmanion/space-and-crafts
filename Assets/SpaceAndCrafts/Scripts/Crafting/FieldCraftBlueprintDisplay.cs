using System.Collections.Generic;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Crafting
{
    /// <summary>World-space plan and material sockets for a field workbench.</summary>
    public sealed class FieldCraftBlueprintDisplay : MonoBehaviour
    {
        private Mesh _linkMesh;
        private MeshRenderer _linkRenderer;
        private SplatMotor _player;
        private readonly RaycastHit[] _groundHits = new RaycastHit[12];
        private GameObject _display;
        private Transform _result;
        private Transform[] _filledSockets;
        private Material _material;
        private int _signature = int.MinValue;
        private float _nextRefresh;

        public void Invalidate() => _signature = int.MinValue;

        public void Refresh(IList<string> parts, InventoryComponent inventory, bool built,
            bool pinwheel, Color accent, Transform resultTarget)
        {
            if (built)
            {
                if (_display != null) _display.SetActive(false);
                return;
            }

            if (Time.unscaledTime < _nextRefresh && _signature != int.MinValue) return;
            _nextRefresh = Time.unscaledTime + 0.25f;
            var count = Mathf.Clamp(parts != null ? parts.Count : 0, 0, 6);
            var mask = 0;
            for (var i = 0; i < count; i++)
                if (inventory != null && inventory.Has(parts[i])) mask |= 1 << i;

            var signature = (count << 8) | mask | (pinwheel ? 1 << 16 : 0);
            if (_signature != int.MinValue && signature == _signature) return;
            _signature = signature;

            if (_display != null) Destroy(_display);
            if (_linkMesh != null) Destroy(_linkMesh);
            _linkMesh = null;
            _linkRenderer = null;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            if (_material == null) _material = new Material(shader) { name = "FieldCraftPlanLines" };

            _display = new GameObject("~FieldCraftPlan");
            _display.transform.SetParent(transform, false);
            _result = new GameObject("ResultPlan").transform;
            _result.SetParent(_display.transform, false);
            _result.localPosition = Vector3.up * 1.55f;
            var planColor = Color.Lerp(accent, Color.white, 0.25f);
            if (resultTarget != null) CreateResultLink(resultTarget, planColor);
            if (pinwheel) DrawPinwheel(_result, planColor);
            else DrawBridge(_result, planColor);

            // Filled diamonds mark owned parts. Hollow sockets remain visible until
            // the matching material is collected, even when the player is away.
            _filledSockets = new Transform[count];
            for (var i = 0; i < count; i++)
            {
                var angle = (i / (float)Mathf.Max(1, count) * 2f * Mathf.PI) + Mathf.PI * 0.5f;
                var center = new Vector3(Mathf.Cos(angle) * 0.56f, 0.91f, Mathf.Sin(angle) * 0.40f);
                var socket = new GameObject("PartSocket" + i).transform;
                socket.SetParent(_display.transform, false);
                socket.localPosition = center;
                var owned = (mask & (1 << i)) != 0;
                var rim = owned ? planColor : new Color(1f, 0.66f, 0.29f, 0.9f);
                Line(socket, rim, 0.035f, true,
                    new Vector3(-0.13f, 0f, 0f), new Vector3(0f, 0f, 0.12f),
                    new Vector3(0.13f, 0f, 0f), new Vector3(0f, 0f, -0.12f));
                var fill = new GameObject("PartPresent").transform;
                fill.SetParent(socket, false);
                Line(fill, planColor, 0.035f, true,
                    new Vector3(0f, 0.15f, 0f), new Vector3(-0.065f, 0.045f, 0f),
                    new Vector3(0f, 0.025f, 0.065f), new Vector3(0.065f, 0.045f, 0f));
                fill.gameObject.SetActive(owned);
                _filledSockets[i] = fill;
            }
        }

        private void Update()
        {
            if (_result == null) return;
            if (_linkRenderer != null)
            {
                if (_player == null) _player = FindAnyObjectByType<SplatMotor>();
                _linkRenderer.enabled = _player != null
                    && (_player.transform.position - transform.position).sqrMagnitude < 81f;
            }
            var t = Time.time;
            _result.localPosition = Vector3.up * (1.55f + Mathf.Sin(t * 2f) * 0.035f);
            _result.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 0.8f) * 9f, 0f);
        }

        private void DrawBridge(Transform parent, Color color)
        {
            for (var side = -1; side <= 1; side += 2)
            {
                var z = side * 0.18f;
                Line(parent, color, 0.035f, false, new Vector3(-0.48f, 0f, z),
                    new Vector3(-0.24f, 0.09f, z), new Vector3(0f, 0.12f, z),
                    new Vector3(0.24f, 0.09f, z), new Vector3(0.48f, 0f, z));
            }
            for (var i = 0; i <= 4; i++)
            {
                var x = Mathf.Lerp(-0.48f, 0.48f, i / 4f);
                var y = Mathf.Sin(i / 4f * Mathf.PI) * 0.12f;
                Line(parent, color, 0.03f, false, new Vector3(x, y, -0.18f), new Vector3(x, y, 0.18f));
            }
        }

        private void DrawPinwheel(Transform parent, Color color)
        {
            for (var i = 0; i < 4; i++)
            {
                var rotation = Quaternion.Euler(0f, 0f, i * 90f);
                Line(parent, color, 0.035f, true, Vector3.zero,
                    rotation * new Vector3(0.04f, 0.42f, 0f),
                    rotation * new Vector3(0.28f, 0.3f, 0f),
                    rotation * new Vector3(0.12f, 0.08f, 0f));
            }
        }

        private void Line(Transform parent, Color color, float width, bool loop, params Vector3[] points)
        {
            var obj = new GameObject("PlanLine");
            obj.transform.SetParent(parent, false);
            var line = obj.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.sharedMaterial = _material;
            line.startColor = color;
            line.endColor = color;
            line.startWidth = width;
            line.endWidth = width;
            line.positionCount = points.Length;
            line.loop = loop;
            line.numCornerVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.SetPositions(points);
        }

        // Ground-projected chevrons connect the plan to its actual contraption.
        // Missing support leaves a gap rather than painting over open air.
        private void CreateResultLink(Transform target, Color color)
        {
            var delta = Vector3.ProjectOnPlane(target.position - transform.position, Vector3.up);
            var distance = delta.magnitude;
            if (distance < 1.5f) return;
            var forward = delta / distance;
            var right = Vector3.Cross(Vector3.up, forward);
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            var count = Mathf.Clamp(Mathf.FloorToInt(distance / 0.7f), 2, 6);
            for (var i = 1; i <= count; i++)
            {
                var center = transform.position + forward * Mathf.Lerp(0.9f, distance - 0.35f, i / (float)count);
                var hits = Physics.RaycastNonAlloc(center + Vector3.up * 2f, Vector3.down,
                    _groundHits, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                var closest = float.PositiveInfinity;
                var ground = default(RaycastHit);
                for (var h = 0; h < hits; h++)
                {
                    var hit = _groundHits[h];
                    if (hit.collider == null || hit.collider is CharacterController
                        || hit.collider.transform.IsChildOf(transform) || hit.normal.y < 0.7f
                        || hit.distance >= closest) continue;
                    closest = hit.distance;
                    ground = hit;
                }
                if (float.IsPositiveInfinity(closest)) continue;
                var point = ground.point + ground.normal * 0.045f;
                var tangent = Vector3.ProjectOnPlane(forward, ground.normal).normalized;
                var side = Vector3.Cross(ground.normal, tangent).normalized;
                var tip = point + tangent * 0.16f;
                AddLinkStroke(point - tangent * 0.10f - side * 0.19f, tip, ground.normal,
                    color, vertices, colors, triangles);
                AddLinkStroke(tip, point - tangent * 0.10f + side * 0.19f, ground.normal,
                    color, vertices, colors, triangles);
            }
            if (vertices.Count == 0) return;
            var link = new GameObject("ResultTrail");
            link.transform.SetParent(_display.transform, false);
            _linkMesh = new Mesh { name = "FieldCraftResultTrail" };
            _linkMesh.SetVertices(vertices);
            _linkMesh.SetColors(colors);
            _linkMesh.SetTriangles(triangles, 0);
            _linkMesh.RecalculateBounds();
            link.AddComponent<MeshFilter>().sharedMesh = _linkMesh;
            _linkRenderer = link.AddComponent<MeshRenderer>();
            _linkRenderer.sharedMaterial = _material;
            _linkRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _linkRenderer.receiveShadows = false;
            _linkRenderer.enabled = false;
        }

        private void AddLinkStroke(Vector3 a, Vector3 b, Vector3 normal, Color color,
            List<Vector3> vertices, List<Color> colors, List<int> triangles)
        {
            var side = Vector3.Cross(normal, (b - a).normalized) * 0.025f;
            var first = vertices.Count;
            vertices.Add(_display.transform.InverseTransformPoint(a - side));
            vertices.Add(_display.transform.InverseTransformPoint(a + side));
            vertices.Add(_display.transform.InverseTransformPoint(b + side));
            vertices.Add(_display.transform.InverseTransformPoint(b - side));
            for (var i = 0; i < 4; i++) colors.Add(color);
            triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
            triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 3);
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
            if (_linkMesh != null) Destroy(_linkMesh);
        }
    }
}
