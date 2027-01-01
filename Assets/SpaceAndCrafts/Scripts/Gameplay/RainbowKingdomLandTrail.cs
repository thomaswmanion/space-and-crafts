using System.Collections.Generic;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Grounded wayfinding from the meadow through the Gulch to the Castle.</summary>
    public sealed class RainbowKingdomLandTrail : MonoBehaviour
    {
        private Mesh _paint;
        private Material _material;
        private Material _signTextMaterial;
        private Font _signFont;
        private readonly List<Vector3> _vertices = new();
        private readonly List<Color> _colors = new();
        private readonly List<int> _triangles = new();
        private static readonly Color Gold = new(1f, .76f, .29f, .88f);
        private static readonly Color Mint = new(.27f, .88f, .75f, .85f);

        public static void Create(Transform parent)
        {
            if (parent.Find("KingdomLandTrail") != null) return;
            var root = new GameObject("KingdomLandTrail");
            root.transform.SetParent(parent, false);
            root.AddComponent<RainbowKingdomLandTrail>().Build();
        }

        private static bool Ground(Vector3 point, out RaycastHit hit)
        {
            return Physics.Raycast(new Vector3(point.x, 12f, point.z), Vector3.down,
                out hit, 28f, SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                && hit.normal.y >= .7f;
        }

        private void Build()
        {
            // The shader is a Resources asset so WebGL retains its vertex-color pass.
            var shader = Resources.Load<Shader>("Rendering/TrailPaint");
            if (shader == null) return;
            _material = new Material(shader) { name = "Kingdom path paint" };
            // Keep the center of the path clear. Separate strokes mark its edges
            // without creating an invisible floor or covering the terrain.
            var route = new[]
            {
                new Vector3(0, 0, 1), new Vector3(0, 0, 8),
                new Vector3(0, 0, 17), new Vector3(0, 0, 23),
                new Vector3(0, 0, 28), new Vector3(0, 0, 35)
            };
            for (var i = 1; i < route.Length; i++)
                PaintSegment(route[i - 1], route[i]);
            // The low west path provides a second approach to the Gulch.
            var west = new[] { new Vector3(-3, 0, 22), new Vector3(-6, 0, 26),
                new Vector3(-7, 0, 30), new Vector3(-7, 0, 36),
                new Vector3(-6, 0, 38), new Vector3(-3, 0, 40) };
            for (var i = 1; i < west.Length; i++)
                PaintSegment(west[i - 1], west[i]);

            // Follow the meadow to the field bench. The bridge itself supplies the
            // crossing after crafting, so leave its span free of ground arrows.
            var creekApproach = new[] { new Vector3(1.7f, 0, 22),
                new Vector3(4.2f, 0, 25.5f), new Vector3(4.8f, 0, 29.6f) };
            for (var i = 1; i < creekApproach.Length; i++)
                PaintSegment(creekApproach[i - 1], creekApproach[i]);
            // The Pinwheel signal is an independent field objective. Mark the
            // return to the creek lane so players can rejoin the Castle route
            // without cutting across the steep bank.
            for (var i = 1; i <= 4; i++)
            {
                var a = RainbowTrailNavigator.SignalReturnPoint((i - 1) / 4f);
                var b = RainbowTrailNavigator.SignalReturnPoint(i / 4f);
                PaintSegment(new Vector3(a.x, 0, a.y), new Vector3(b.x, 0, b.y));
            }

            var nookApproach = new[] { new Vector3(7f, 0, 34.4f), new Vector3(7.2f, 0, 35.8f) };
            PaintSegment(nookApproach[0], nookApproach[1]);

            Sign(new Vector3(-3.2f, 0, 5), "Meadow", "Workshop ahead", Gold);
            Sign(new Vector3(-3.2f, 0, 19), "Gulch", "Low trail west", Mint);
            Sign(new Vector3(6.8f, 0, 26.4f), "Creek", "Craft bridge", Mint);
            CraftCreekLookout.Create(transform);
            Physics.SyncTransforms();
            CreekSurveyStation.Create(transform);
            CreekWindChart.Create(transform);
            if (MeadowKiteExcursion.Create(transform))
            {
                Sign(new Vector3(10, 0, 5), "Kite ridge", "Follow work 1-3", Gold);
                var kiteRoute = new[] { new Vector3(10, 0, 5), new Vector3(13, 0, 5),
                    new Vector3(18, 0, 9), new Vector3(20, 0, 14), new Vector3(16, 0, 18) };
                for (var i = 1; i < kiteRoute.Length; i++)
                    PaintSegment(kiteRoute[i - 1], kiteRoute[i]);
            }
            if (transform.Find("CreekSurveyStation") != null)
                Sign(new Vector3(8.1f, 0, 20.2f), "Lookout", "Survey & wind chart", Mint);
            Sign(new Vector3(-3.2f, 0, 36), "Castle", "Courtyard ahead", Gold);
            KingdomWindBunting.Create(transform);
            if (_triangles.Count == 0) return;
            _paint = new Mesh { name = "Kingdom path strokes" };
            _paint.SetVertices(_vertices);
            _paint.SetColors(_colors);
            _paint.SetTriangles(_triangles, 0);
            _paint.RecalculateBounds();
            var obj = new GameObject("PathPaint");
            obj.transform.SetParent(transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = _paint;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void PaintSegment(Vector3 start, Vector3 end)
        {
            var direction = (end - start).normalized;
            var side = Vector3.Cross(Vector3.up, direction);
            var length = Vector3.Distance(start, end);
            for (var d = 1.1f; d < length - .3f; d += 2.1f)
            {
                for (var s = -1; s <= 1; s += 2)
                {
                    var p = start + direction * d + side * (s * 1.65f);
                    var tip = p + direction * .19f;
                    Stroke(p - direction * .16f - side * .24f, tip, s > 0 ? Gold : Mint);
                    Stroke(tip, p - direction * .16f + side * .24f, s > 0 ? Gold : Mint);
                }
            }
        }

        private void Stroke(Vector3 a, Vector3 b, Color color)
        {
            var side = Vector3.Cross(Vector3.up, (b - a).normalized) * .035f;
            var points = new[] { a - side, a + side, b + side, b - side };
            for (var i = 0; i < points.Length; i++)
            {
                if (!Ground(points[i], out var hit)) return;
                points[i] = transform.InverseTransformPoint(hit.point + hit.normal * .055f);
            }
            var n = _vertices.Count;
            _vertices.AddRange(points);
            for (var i = 0; i < 4; i++) _colors.Add(color);
            _triangles.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
        }

        private void Sign(Vector3 point, string title, string subtitle, Color accent)
        {
            if (!Ground(point, out var hit)) return;
            var root = new GameObject(title + " sign").transform;
            root.SetParent(transform, true);
            root.position = hit.point;
            Piece(root, PrimitiveType.Cylinder, Vector3.up * .7f, new Vector3(.11f, .7f, .11f), new Color(.52f,.3f,.16f));
            Piece(root, PrimitiveType.Cube, Vector3.up * 1.45f, new Vector3(1.55f,.72f,.13f), accent);
            SignLabel(root, title, subtitle, false);
            SignLabel(root, title, subtitle, true);
        }

        private void SignLabel(Transform root, string title, string subtitle, bool reverse)
        {
            var label = new GameObject(reverse ? "Back label" : "Front label").transform;
            label.SetParent(root, false);
            label.localPosition = new Vector3(0, 1.45f, reverse ? .075f : -.075f);
            label.localRotation = reverse ? Quaternion.Euler(0, 180, 0) : Quaternion.identity;
            var text = label.gameObject.AddComponent<TextMesh>();
            if (_signFont == null)
            {
                _signFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                var shader = Resources.Load<Shader>("Rendering/WorldSignText");
                if (_signFont != null && shader != null)
                {
                    _signTextMaterial = new Material(shader) { name = "Depth-tested trail sign text" };
                    _signTextMaterial.mainTexture = _signFont.material.mainTexture;
                    Font.textureRebuilt += RefreshSignFont;
                }
            }
            if (_signFont != null) text.font = _signFont;
            text.text = title + "\n" + subtitle;
            text.fontSize = 48;
            text.characterSize = .026f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = new Color(.19f,.11f,.29f);
            if (_signTextMaterial != null) label.GetComponent<Renderer>().sharedMaterial = _signTextMaterial;
            // Keep both labels inside the board. Oversized glyphs extend past
            // its edges and show reversed text when viewed from behind.
            var bounds = label.GetComponent<Renderer>().bounds;
            if (bounds.size.x > 0f && bounds.size.y > 0f)
            {
                float fit = Mathf.Min(1f, 1.35f / bounds.size.x, .58f / bounds.size.y);
                label.localScale = Vector3.one * fit;
            }
        }

        private void RefreshSignFont(Font font)
        {
            if (font == _signFont && _signTextMaterial != null)
                _signTextMaterial.mainTexture = font.material.mainTexture;
        }

        private static void Piece(Transform root, PrimitiveType type, Vector3 position, Vector3 size, Color color)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.transform.SetParent(root, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = size;
            var collider = obj.GetComponent<Collider>();
            if (collider != null) { collider.enabled = false; Destroy(collider); }
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            var renderer = obj.GetComponent<Renderer>();
            var template = SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate;
            if (template != null) renderer.sharedMaterial = template;
            renderer.SetPropertyBlock(block);
        }

        private void OnDestroy()
        {
            if (_paint != null) Destroy(_paint);
            if (_material != null) Destroy(_material);
            if (_signTextMaterial != null)
            {
                Font.textureRebuilt -= RefreshSignFont;
                Destroy(_signTextMaterial);
            }
        }
    }
}
