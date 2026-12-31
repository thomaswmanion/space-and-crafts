using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Player
{
    /// <summary>Renders a lightweight, translucent echo of Splat during abilities.</summary>
    public sealed class SplatShimmerPresentation : MonoBehaviour
    {
        private readonly List<GameObject> _copies = new();
        private Material _material;
        private Material _ringMaterial;
        private LineRenderer _ring;
        private bool _initialized;
        private bool _active;

        public void Initialize(IReadOnlyList<Renderer> sources)
        {
            if (_initialized) return;
            _initialized = true;
            var shader = Resources.Load<Shader>("Rendering/SplatShimmer");
            if (shader == null) return;
            _material = new Material(shader) { name = "Splat Ability Shimmer" };
            SetColor(new Color(.32f, .88f, 1f, .34f));
            if (sources != null)
            {
                foreach (var source in sources)
                {
                    if (source == null || !source.enabled || source.forceRenderingOff
                        || source is ParticleSystemRenderer || source is LineRenderer
                        || source is TrailRenderer) continue;
                    var skinned = source as SkinnedMeshRenderer;
                    var mesh = source as MeshRenderer;
                    var filter = mesh != null ? mesh.GetComponent<MeshFilter>() : null;
                    if ((skinned == null || skinned.sharedMesh == null)
                        && (filter == null || filter.sharedMesh == null)) continue;
                    var copy = new GameObject("AbilityEcho");
                    copy.transform.SetParent(source.transform, false);
                    Renderer renderer;
                    if (skinned != null)
                    {
                        var echo = copy.AddComponent<SkinnedMeshRenderer>();
                        echo.sharedMesh = skinned.sharedMesh;
                        echo.bones = skinned.bones;
                        echo.rootBone = skinned.rootBone;
                        echo.localBounds = skinned.localBounds;
                        echo.updateWhenOffscreen = skinned.updateWhenOffscreen;
                        renderer = echo;
                    }
                    else
                    {
                        copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                        renderer = copy.AddComponent<MeshRenderer>();
                    }
                    var materials = new Material[Mathf.Max(1, source.sharedMaterials.Length)];
                    for (var i = 0; i < materials.Length; i++) materials[i] = _material;
                    renderer.sharedMaterials = materials;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    copy.SetActive(false);
                    _copies.Add(copy);
                }
            }
            var ringObject = new GameObject("AbilityGroundRing");
            ringObject.transform.SetParent(transform, false);
            _ring = ringObject.AddComponent<LineRenderer>();
            var ringShader = Resources.Load<Shader>("Rendering/TrailPaint");
            if (ringShader != null)
            {
                _ringMaterial = new Material(ringShader) { name = "Splat Ability Ground Ring" };
                _ring.sharedMaterial = _ringMaterial;
            }
            _ring.useWorldSpace = true;
            _ring.loop = true;
            _ring.positionCount = 48;
            _ring.startWidth = .035f;
            _ring.endWidth = .035f;
            _ring.shadowCastingMode = ShadowCastingMode.Off;
            _ring.receiveShadows = false;
            ringObject.SetActive(false);
        }

        public void SetState(bool active, bool phased, Vector3 feet, Vector3 normal, bool grounded, float remaining)
        {
            if (_material == null) return;
            if (_active != active)
            {
                _active = active;
                foreach (var copy in _copies) if (copy != null) copy.SetActive(active);
            }
            if (!active)
            {
                if (_ring != null) _ring.gameObject.SetActive(false);
                return;
            }
            var color = phased ? new Color(.74f, .42f, 1f, .38f) : new Color(.25f, .88f, 1f, .32f);
            color.a *= Mathf.Lerp(.65f, 1f, Mathf.Clamp01(remaining));
            SetColor(color);
            if (_ring == null) return;
            _ring.startColor = color;
            _ring.endColor = color;
            _ring.gameObject.SetActive(grounded);
            if (!grounded) return;
            var up = normal.sqrMagnitude > .01f ? normal.normalized : Vector3.up;
            var tangent = Vector3.Cross(up, Vector3.forward);
            if (tangent.sqrMagnitude < .01f) tangent = Vector3.Cross(up, Vector3.right);
            tangent.Normalize();
            var bitangent = Vector3.Cross(up, tangent);
            for (var i = 0; i < 48; i++)
            {
                var angle = i * Mathf.PI * 2f / 48f;
                var radius = .53f + .025f * Mathf.Sin(Time.time * 4f);
                _ring.SetPosition(i, feet + up * .035f
                    + radius * (tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle)));
            }
        }

        private void SetColor(Color color)
        {
            if (_material.HasProperty("_BaseColor")) _material.SetColor("_BaseColor", color);
            if (_material.HasProperty("_Color")) _material.SetColor("_Color", color);
        }

        private void OnDestroy()
        {
            foreach (var copy in _copies) if (copy != null) Destroy(copy);
            if (_ring != null) Destroy(_ring.gameObject);
            if (_material != null) Destroy(_material);
            if (_ringMaterial != null) Destroy(_ringMaterial);
        }
    }
}
