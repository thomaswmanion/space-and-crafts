using UnityEngine;
using UnityEngine.Rendering;
using Unity.Profiling;

namespace SpaceAndCrafts.Player
{
    /// <summary>Projects a soft ground marker below Splat so jump landings stay readable.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerLandingShadow : MonoBehaviour
    {
        private static readonly ProfilerMarker LateUpdateMarker = new ProfilerMarker("PlayerLandingShadow.LateUpdate");
        private const int Segments = 32;
        private const float MaximumProjectionDistance = 60f;
        private static readonly Color ShadowTint = new(0.04f, 0.03f, 0.08f, 1f);

        [SerializeField, Min(0.05f)] private float groundRadius = 0.58f;
        [SerializeField, Min(0.1f)] private float maximumVisibleHeight = 18f;
        [SerializeField, Range(0f, 1f)] private float maximumOpacity = 0.62f;

        private SplatMotor _motor;
        private Transform _shadowTransform;
        private MeshRenderer _renderer;
        private Material _material;
        private Mesh _mesh;
        private Collider _groundSurface;
        private readonly RaycastHit[] _groundHits = new RaycastHit[16];

        private GameObject _impactObject;
        private MeshRenderer _impactRenderer;
        private Mesh _impactMesh;
        private Material _impactMaterial;
        private int _impactSequence = -1;
        private float _impactStrength;
        private float _impactStart = -1f;
        private Quaternion _impactRotation;

        public float LandingFeedbackIntensity => !LandingFeedbackActive ? 0f
            : _impactStrength * (1f - Mathf.Clamp01((Time.time - _impactStart) / .34f));
        public bool LandingFeedbackActive => _impactRenderer != null && _impactRenderer.enabled;

        public bool IsVisibleForDiagnostics => _renderer != null && _renderer.enabled;
        public Vector3 GroundPointForDiagnostics => _shadowTransform != null
            ? _shadowTransform.position
            : Vector3.zero;
        public string GroundSurfaceNameForDiagnostics => _groundSurface != null
            ? _groundSurface.name
            : "none";
        public float VerticalGapForDiagnostics => _shadowTransform != null
            ? transform.position.y - _shadowTransform.position.y
            : 0f;

        private void Awake()
        {
            _motor = GetComponent<SplatMotor>();
            CreateShadow();
            CreateImpact();
        }

        private void LateUpdate()
        {
            using var markerScope = LateUpdateMarker.Auto();
            if (_renderer == null || _motor == null)
            {
                return;
            }

            UpdateImpact();

            var origin = transform.position + Vector3.up * 0.2f;
            var hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, _groundHits,
                MaximumProjectionDistance, _motor.GroundSupportMask, QueryTriggerInteraction.Ignore);
            var nearestDistance = float.PositiveInfinity;
            var nearestHit = default(RaycastHit);
            for (var i = 0; i < hitCount; i++)
            {
                var hit = _groundHits[i];
                if (hit.collider == null || hit.collider.GetComponentInParent<SplatMotor>() != null
                    || hit.normal.y < 0.45f || hit.distance >= nearestDistance)
                {
                    continue;
                }

                nearestDistance = hit.distance;
                nearestHit = hit;
            }

            if (float.IsPositiveInfinity(nearestDistance))
            {
                _groundSurface = null;
                _renderer.enabled = false;
                return;
            }

            var height = Mathf.Max(0f, nearestHit.distance - 0.2f);
            if (height > maximumVisibleHeight)
            {
                _renderer.enabled = false;
                return;
            }

            _renderer.enabled = true;
            _groundSurface = nearestHit.collider;
            _shadowTransform.position = nearestHit.point + nearestHit.normal * 0.025f;
            _shadowTransform.rotation = Quaternion.FromToRotation(Vector3.up, nearestHit.normal);
            // A normal jump should visibly soften the shadow before the
            // projection reaches its maximum visible distance.
            var height01 = Mathf.Clamp01(height / Mathf.Min(6f, maximumVisibleHeight));
            var size = groundRadius * Mathf.Lerp(1f, 1.35f, height01);
            _shadowTransform.localScale = new Vector3(size * 1.25f, 1f, size);
            var opacity = maximumOpacity * (1f - height01 * 0.55f);
            opacity *= 1f - Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(0.7f, 1f, height / maximumVisibleHeight));
            if (_motor.IsGrounded)
            {
                opacity *= 0.92f;
            }

            _material.color = new Color(ShadowTint.r, ShadowTint.g, ShadowTint.b, opacity);
        }

        private void UpdateImpact()
        {
            if (_impactRenderer == null || _motor == null) return;
            int sequence = _motor.LastLandingSequenceId;
            if (sequence != _impactSequence)
            {
                _impactSequence = sequence;
                float strength = Mathf.InverseLerp(3f, 13f, _motor.LastLandingImpactSpeed);
                _impactStrength = 0f;
                _impactRenderer.enabled = false;
                if (sequence > 0 && strength > 0f)
                {
                    var point = _motor.LastLandingPosition;
                    var count = Physics.RaycastNonAlloc(point + Vector3.up * .5f, Vector3.down,
                        _groundHits, 2f, _motor.GroundSupportMask, QueryTriggerInteraction.Ignore);
                    float closest = float.PositiveInfinity;
                    RaycastHit surface = default;
                    for (int i = 0; i < count; i++)
                    {
                        var hit = _groundHits[i];
                        if (hit.collider == null || hit.collider.GetComponentInParent<SplatMotor>() != null
                            || hit.normal.y < .45f || hit.distance >= closest) continue;
                        closest = hit.distance;
                        surface = hit;
                    }
                    if (!float.IsPositiveInfinity(closest))
                    {
                        _impactStrength = strength;
                        _impactStart = Time.time;
                        _impactObject.transform.position = surface.point + surface.normal * .035f;
                        Vector3 heading = Vector3.ProjectOnPlane(_motor.LastLandingPlanarVelocity, surface.normal);
                        if (heading.sqrMagnitude < .1f) heading = Vector3.ProjectOnPlane(transform.forward, surface.normal);
                        _impactRotation = Quaternion.LookRotation(heading.normalized, surface.normal);
                    }
                }
            }
            if (_impactStrength <= 0f) return;
            float age = Mathf.Clamp01((Time.time - _impactStart) / .34f);
            if (age >= 1f)
            {
                _impactStrength = 0f;
                _impactRenderer.enabled = false;
                return;
            }
            float spread = 1f - Mathf.Pow(1f - age, 2f);
            float radius = Mathf.Lerp(.38f, .85f + .65f * _impactStrength, spread);
            _impactObject.transform.rotation = _impactRotation;
            _impactObject.transform.localScale = new Vector3(radius, 1f, radius * (1f + .22f * _impactStrength));
            _impactMaterial.color = new Color(1f, .79f, .44f, .38f * _impactStrength * (1f - age));
            _impactRenderer.enabled = true;
        }

        private void CreateImpact()
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            _impactObject = new GameObject("Splat Landing Ripple");
            _impactMesh = new Mesh { name = "Splat Landing Ripple" };
            var vertices = new Vector3[(Segments + 1) * 2];
            var triangles = new int[Segments * 6];
            for (int i = 0; i <= Segments; i++)
            {
                float a = i * Mathf.PI * 2f / Segments;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                // Small gaps give the ripple the appearance of a stitched ring.
                vertices[i * 2] = dir * .91f;
                vertices[i * 2 + 1] = dir;
                if (i == Segments || i % 8 == 7) continue;
                int v = i * 2, t = i * 6;
                triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }
            _impactMesh.vertices = vertices;
            _impactMesh.triangles = triangles;
            _impactMesh.RecalculateBounds();
            _impactObject.AddComponent<MeshFilter>().sharedMesh = _impactMesh;
            _impactRenderer = _impactObject.AddComponent<MeshRenderer>();
            _impactRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _impactRenderer.receiveShadows = false;
            _impactRenderer.lightProbeUsage = LightProbeUsage.Off;
            _impactRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _impactMaterial = new Material(shader) { name = "Splat Landing Ripple (Runtime)" };
            _impactRenderer.sharedMaterial = _impactMaterial;
            _impactRenderer.enabled = false;
        }

        private void OnDisable()
        {
            if (_impactRenderer != null) _impactRenderer.enabled = false;
            _impactStrength = 0f;
        }

        private void OnDestroy()
        {
            if (_impactObject != null) Destroy(_impactObject);
            if (_impactMesh != null) Destroy(_impactMesh);
            if (_impactMaterial != null) Destroy(_impactMaterial);
            if (_mesh != null)
            {
                Destroy(_mesh);
            }

            if (_material != null)
            {
                Destroy(_material);
            }

            if (_shadowTransform != null)
            {
                Destroy(_shadowTransform.gameObject);
            }
        }

        private void CreateShadow()
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                return;
            }

            var shadow = new GameObject("Splat Landing Shadow");
            _shadowTransform = shadow.transform;
            _shadowTransform.SetParent(null, true);
            _mesh = BuildSoftDisc();
            var filter = shadow.AddComponent<MeshFilter>();
            filter.sharedMesh = _mesh;
            _renderer = shadow.AddComponent<MeshRenderer>();
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _material = new Material(shader) { name = "Splat Landing Shadow (Runtime)" };
            _material.color = new Color(ShadowTint.r, ShadowTint.g, ShadowTint.b, 0f);
            _renderer.sharedMaterial = _material;
            _renderer.enabled = false;
        }

        private static Mesh BuildSoftDisc()
        {
            // Two-ring radial falloff disc: rich soft core (r=0..0.44) feathering
            // smoothly to transparent at r=1.0 so Splat's Mario-style contact shadow
            // stays unmistakable even on bright sunlit flagstones and meadow grass.
            const float innerRatio = 0.44f;
            const float innerAlpha = 0.88f;
            var mesh = new Mesh { name = "Splat Soft Landing Shadow" };
            var ringVertCount = Segments + 1;
            var vertices = new Vector3[1 + ringVertCount * 2];
            var colors = new Color[vertices.Length];
            var triangles = new int[Segments * 9];

            vertices[0] = Vector3.zero;
            colors[0] = Color.white;

            for (var i = 0; i <= Segments; i++)
            {
                var angle = i * Mathf.PI * 2f / Segments;
                // Unit-radius disc: local scale specifies the world-space radius.
                var cos = Mathf.Cos(angle);
                var sin = Mathf.Sin(angle);

                var innerIdx = 1 + i;
                var outerIdx = 1 + ringVertCount + i;
                vertices[innerIdx] = new Vector3(cos * innerRatio, 0f, sin * innerRatio);
                colors[innerIdx] = new Color(1f, 1f, 1f, innerAlpha);
                vertices[outerIdx] = new Vector3(cos, 0f, sin);
                colors[outerIdx] = new Color(1f, 1f, 1f, 0f);

                if (i < Segments)
                {
                    var t = i * 9;
                    // Center fan
                    triangles[t] = 0;
                    triangles[t + 1] = innerIdx + 1;
                    triangles[t + 2] = innerIdx;
                    // Outer feather quad
                    triangles[t + 3] = innerIdx;
                    triangles[t + 4] = innerIdx + 1;
                    triangles[t + 5] = outerIdx;
                    triangles[t + 6] = innerIdx + 1;
                    triangles[t + 7] = outerIdx + 1;
                    triangles[t + 8] = outerIdx;
                }
            }

            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
