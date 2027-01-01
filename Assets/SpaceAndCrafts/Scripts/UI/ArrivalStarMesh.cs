using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.UI
{
    /// <summary>One static sky mesh. Twinkle is evaluated by the shader.</summary>
    public sealed class ArrivalStarMesh : MonoBehaviour
    {
        private const int StarCount = 6500;
        private Mesh _mesh;
        private Material _material;

        public bool Build(Camera camera, float radius)
        {
            var shader = Resources.Load<Shader>("Rendering/ArrivalStarField");
            if (shader == null || camera == null) return false;
            _material = new Material(shader) { name = "Arrival Star Field" };
            var vertices = new Vector3[StarCount * 4];
            var uv = new Vector2[StarCount * 4];
            var variation = new Vector2[StarCount * 4];
            var colors = new Color32[StarCount * 4];
            var indices = new int[StarCount * 6];
            var random = new System.Random(193721);
            // A loose diagonal band of dust follows the opening view. Its
            // orientation is captured once and remains fixed as the camera turns.
            var bandNormal = Vector3.Cross(
                camera.ViewportPointToRay(new Vector3(.12f, .84f, 1)).direction,
                camera.ViewportPointToRay(new Vector3(.88f, .99f, 1)).direction).normalized;
            // Small stellar nurseries in the upper sky, anchored in world space.
            var clusterDirections = new Vector3[5];
            for (var c = 0; c < clusterDirections.Length; c++)
                clusterDirections[c] = camera.ViewportPointToRay(new Vector3(
                    .12f + .19f * c, .87f + .09f * (c % 2), 1f)).direction.normalized;
            for (var i = 0; i < StarCount; i++)
            {
                Vector3 direction;
                if (i >= StarCount - 320)
                {
                    var clusterCenter = clusterDirections[(i - (StarCount - 320)) / 64];
                    var offset = new Vector3((float)random.NextDouble() - .5f,
                        (float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f);
                    direction = (clusterCenter + offset * .13f).normalized;
                }
                else do
                {
                    var y = Mathf.Lerp(-.3f, 1f, (float)random.NextDouble());
                    var angle = (float)random.NextDouble() * Mathf.PI * 2f;
                    var ring = Mathf.Sqrt(1f - y * y);
                    direction = new Vector3(Mathf.Cos(angle) * ring, y, Mathf.Sin(angle) * ring);
                    // One quarter of the stars occupy a gently scattered band.
                } while (i >= 4200 && Mathf.Abs(Vector3.Dot(direction, bandNormal)) >
                         Mathf.Lerp(.025f, .14f, (float)random.NextDouble()));
                var glint = i % 13 == 0;
                var size = radius * (glint
                    ? Mathf.Lerp(.017f, .030f, (float)random.NextDouble())
                    : Mathf.Lerp(.0035f, .009f, (float)random.NextDouble()));
                var center = direction * radius * Mathf.Lerp(.975f, 1f, (float)random.NextDouble());
                var right = Vector3.Cross(Vector3.up, direction);
                if (right.sqrMagnitude < .001f) right = Vector3.right;
                right.Normalize();
                var up = Vector3.Cross(direction, right).normalized;
                var tint = i % 4 == 0 ? new Color(.94f, .65f, .28f)
                    : i % 4 == 1 ? new Color(.33f, .76f, .91f)
                    : i % 4 == 2 ? new Color(.65f, .49f, .92f) : new Color(.95f, .88f, .68f);
                var color = (Color32)tint;
                color.a = (byte)(glint ? 255 : 224);
                var phase = new Vector2((float)random.NextDouble() * 30f, glint ? 1f : 0f);
                var n = i * 4;
                vertices[n] = center - right * size - up * size;
                vertices[n+1] = center + right * size - up * size;
                vertices[n+2] = center + right * size + up * size;
                vertices[n+3] = center - right * size + up * size;
                uv[n] = Vector2.zero; uv[n+1] = Vector2.right;
                uv[n+2] = Vector2.one; uv[n+3] = Vector2.up;
                for (var j = 0; j < 4; j++) { colors[n+j] = color; variation[n+j] = phase; }
                var k = i * 6;
                indices[k] = n; indices[k+1] = n+1; indices[k+2] = n+2;
                indices[k+3] = n; indices[k+4] = n+2; indices[k+5] = n+3;
            }
            _mesh = new Mesh { name = "Arrival Celestial Dust" };
            _mesh.vertices = vertices;
            _mesh.uv = uv;
            _mesh.uv2 = variation;
            _mesh.colors32 = colors;
            _mesh.triangles = indices;
            _mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return true;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }
    }
}

