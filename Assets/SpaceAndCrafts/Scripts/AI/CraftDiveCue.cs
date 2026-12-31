using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.AI
{
    /// <summary>Shows the locked dive lane and its landing footprint.</summary>
    public sealed class CraftDiveCue : MonoBehaviour
    {
        private const int ArcSamples = 17;
        private const int RingSamples = 32;
        private LineRenderer _arc;
        private LineRenderer _ring;
        private Material _material;
        private Vector3 _lastTarget;
        private Vector3 _ground;
        private bool _hasGround;
        private bool _sampledTarget;
        private readonly RaycastHit[] _hits = new RaycastHit[12];

        public static CraftDiveCue Create(Transform parent)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null || parent == null) return null;
            var root = new GameObject("FX_FloaterDiveCue");
            root.transform.SetParent(parent, false);
            var cue = root.AddComponent<CraftDiveCue>();
            cue._material = new Material(shader);
            cue._arc = cue.MakeLine("CommittedDive", ArcSamples, 0.055f, false);
            cue._ring = cue.MakeLine("DiveLanding", RingSamples, 0.085f, true);
            cue.Hide();
            return cue;
        }

        private LineRenderer MakeLine(string label, int count, float width, bool loop)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var line = child.AddComponent<LineRenderer>();
            line.sharedMaterial = _material;
            line.useWorldSpace = true;
            line.positionCount = count;
            line.loop = loop;
            line.widthMultiplier = width;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.numCapVertices = 2;
            return line;
        }

        public void Show(Vector3 start, Vector3 target, float progress, bool diving)
        {
            if (!_sampledTarget || (target - _lastTarget).sqrMagnitude > 0.01f)
            {
                _sampledTarget = true;
                _lastTarget = target;
                _hasGround = false;
                var count = Physics.RaycastNonAlloc(target + Vector3.up * 2f, Vector3.down,
                    _hits, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                var nearest = float.PositiveInfinity;
                for (var i = 0; i < count; i++)
                {
                    var hit = _hits[i];
                    if (hit.collider == null || hit.collider is CharacterController
                        || hit.collider.GetComponentInParent<ScrapFloater>() != null
                        || hit.normal.y <= 0.65f || hit.distance >= nearest) continue;
                    nearest = hit.distance;
                    _ground = hit.point + hit.normal * 0.04f;
                    _hasGround = true;
                }
            }
            _arc.enabled = true;
            _ring.enabled = _hasGround;
            var color = Color.Lerp(new Color(1f, 0.76f, 0.25f, 0.45f),
                new Color(1f, 0.30f, 0.12f, 0.9f), diving ? 1f : progress);
            _arc.startColor = color;
            _arc.endColor = new Color(color.r, color.g, color.b, color.a * 0.3f);
            _ring.startColor = color;
            _ring.endColor = color;
            for (var i = 0; i < ArcSamples; i++)
            {
                var t = i / (float)(ArcSamples - 1);
                _arc.SetPosition(i, Vector3.Lerp(start, target, t)
                    + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.45f));
            }
            if (!_hasGround) return;
            var radius = Mathf.Lerp(1.05f, 0.68f, progress);
            for (var i = 0; i < RingSamples; i++)
            {
                var angle = i * Mathf.PI * 2f / RingSamples;
                _ring.SetPosition(i, _ground + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
            }
        }

        public void Hide()
        {
            _sampledTarget = false;
            if (_arc != null) _arc.enabled = false;
            if (_ring != null) _ring.enabled = false;
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
