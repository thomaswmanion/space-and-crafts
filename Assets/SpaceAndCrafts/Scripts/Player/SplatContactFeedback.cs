using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Player
{
    /// <summary>Bounded, world-space contact ripples for landings and water impacts.</summary>
    public sealed class SplatContactFeedback : MonoBehaviour
    {
        private sealed class Ripple
        {
            public GameObject Root;
            public Mesh Mesh;
            public Color[] Colors;
            public Color Tint;
            public float Start, Duration, Radius;
        }

        private const int Segments = 32;
        private readonly Ripple[] _pool = new Ripple[8];
        private Material _material;
        private int _next;

        public static SplatContactFeedback Ensure(GameObject player)
        {
            return player.GetComponent<SplatContactFeedback>() ?? player.AddComponent<SplatContactFeedback>();
        }

        public void Landing(Vector3 point, Vector3 normal, float weight, bool pound)
        {
            if (!pound && weight < .12f) return;
            Emit(point, normal, pound ? 1.65f : Mathf.Lerp(.35f, 1.05f, weight),
                pound ? .38f : .26f, new Color(1f, .78f, .41f, .7f));
        }

        public void Water(Vector3 point, Vector3 normal)
        {
            Emit(point, normal, .36f, .26f, new Color(.32f, .88f, 1f, .8f));
        }

        public void AbilityPulse(SplatMotor motor, bool phase)
        {
            if (motor == null) return;
            var controller = motor.GetComponent<CharacterController>();
            var feet = controller != null ? controller.bounds.min.y : motor.transform.position.y;
            var origin = new Vector3(motor.transform.position.x, feet + .3f, motor.transform.position.z);
            if (!Physics.Raycast(origin, Vector3.down, out var hit, 1.2f,
                    motor.GroundSupportMask, QueryTriggerInteraction.Ignore)) return;
            Emit(hit.point, hit.normal, phase ? 1.25f : .9f, .42f,
                phase ? new Color(.37f, .95f, .85f, .75f) : new Color(.73f, .48f, 1f, .75f));
        }

        private void Emit(Vector3 point, Vector3 normal, float radius, float duration, Color tint)
        {
            if (_material == null)
            {
                var shader = Resources.Load<Shader>("Rendering/TrailPaint");
                if (shader == null) return;
                _material = new Material(shader) { name = "Splat contact ripples" };
            }
            var slot = _next++ % _pool.Length;
            var ripple = _pool[slot] ?? (_pool[slot] = CreateRipple());
            ripple.Root.transform.position = point + normal * .025f;
            ripple.Root.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal);
            ripple.Start = Time.time;
            ripple.Duration = duration;
            ripple.Radius = radius;
            ripple.Tint = tint;
            ripple.Root.SetActive(true);
            Animate(ripple, 0f);
        }

        private Ripple CreateRipple()
        {
            var root = new GameObject("Splat contact ripple");
            var mesh = new Mesh { name = "Contact ring" };
            var vertices = new Vector3[Segments * 2];
            var triangles = new int[Segments * 6];
            for (var i = 0; i < Segments; i++)
            {
                var angle = i * Mathf.PI * 2f / Segments;
                var dir = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                vertices[i * 2] = dir * .88f;
                vertices[i * 2 + 1] = dir;
                var a = i * 2;
                var b = ((i + 1) % Segments) * 2;
                var t = i * 6;
                triangles[t] = a; triangles[t + 1] = b; triangles[t + 2] = a + 1;
                triangles[t + 3] = a + 1; triangles[t + 4] = b; triangles[t + 5] = b + 1;
            }
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return new Ripple { Root = root, Mesh = mesh, Colors = new Color[Segments * 2] };
        }

        private static void Animate(Ripple ripple, float t)
        {
            var radius = ripple.Radius * Mathf.Lerp(.15f, 1f, 1f - (1f - t) * (1f - t));
            ripple.Root.transform.localScale = Vector3.one * radius;
            var color = ripple.Tint;
            color.a *= (1f - t) * (1f - t);
            for (var i = 0; i < ripple.Colors.Length; i++) ripple.Colors[i] = color;
            ripple.Mesh.colors = ripple.Colors;
        }

        private void Update()
        {
            foreach (var ripple in _pool)
            {
                if (ripple == null || !ripple.Root.activeSelf) continue;
                var t = (Time.time - ripple.Start) / ripple.Duration;
                if (t >= 1f) ripple.Root.SetActive(false);
                else Animate(ripple, Mathf.Clamp01(t));
            }
        }

        private void OnDestroy()
        {
            foreach (var ripple in _pool)
            {
                if (ripple == null) continue;
                Destroy(ripple.Root);
                Destroy(ripple.Mesh);
            }
            if (_material != null) Destroy(_material);
        }
    }
}
