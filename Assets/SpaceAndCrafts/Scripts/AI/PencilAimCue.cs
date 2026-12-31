using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.AI
{
    /// <summary>Shows the committed pencil shot's ballistic path during its hold.</summary>
    public sealed class PencilAimCue : MonoBehaviour
    {
        private const int PathSamples = 13;
        private LineRenderer _line;
        private LineRenderer _lockMarker;
        private Material _material;

        public static PencilAimCue Create(Transform parent)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;
            var go = new GameObject("PencilAimCue");
            go.transform.SetParent(parent, false);
            var cue = go.AddComponent<PencilAimCue>();
            cue._material = new Material(shader) { name = "PencilAimInk" };
            cue._line = go.AddComponent<LineRenderer>();
            cue._line.sharedMaterial = cue._material;
            cue._line.useWorldSpace = true;
            cue._line.positionCount = PathSamples;
            cue._line.startWidth = 0.055f;
            cue._line.endWidth = 0.018f;
            cue._line.startColor = new Color(1f, 0.67f, 0.15f, 0.85f);
            cue._line.endColor = new Color(1f, 0.34f, 0.08f, 0.08f);
            cue._line.shadowCastingMode = ShadowCastingMode.Off;
            cue._line.receiveShadows = false;
            cue._line.enabled = false;
            // The diamond stays at the committed impact point while Splat moves.
            // It makes the pencil's aim lock legible even against busy scenery.
            var marker = new GameObject("Committed pencil aim");
            marker.transform.SetParent(go.transform, false);
            cue._lockMarker = marker.AddComponent<LineRenderer>();
            cue._lockMarker.sharedMaterial = cue._material;
            cue._lockMarker.useWorldSpace = true;
            cue._lockMarker.positionCount = 4;
            cue._lockMarker.loop = true;
            cue._lockMarker.startWidth = 0.035f;
            cue._lockMarker.endWidth = 0.035f;
            cue._lockMarker.startColor = new Color(1f, .76f, .24f, .9f);
            cue._lockMarker.endColor = cue._lockMarker.startColor;
            cue._lockMarker.shadowCastingMode = ShadowCastingMode.Off;
            cue._lockMarker.receiveShadows = false;
            cue._lockMarker.enabled = false;
            return cue;
        }

        public void Show(Vector3 muzzle, Vector3 target, Vector3 launchVelocity)
        {
            if (_line == null) return;
            var horizontalSpeed = Vector3.ProjectOnPlane(launchVelocity, Vector3.up).magnitude;
            var horizontalDistance = Vector3.ProjectOnPlane(target - muzzle, Vector3.up).magnitude;
            var duration = horizontalSpeed > 0.05f
                ? horizontalDistance / horizontalSpeed
                : Vector3.Distance(muzzle, target) / Mathf.Max(0.05f, launchVelocity.magnitude);
            duration = Mathf.Min(duration, 1.25f);
            if (duration < 0.01f) { Hide(); return; }
            _line.enabled = true;
            for (var i = 0; i < PathSamples; i++)
            {
                var t = duration * i / (PathSamples - 1f);
                var position = muzzle + launchVelocity * t
                    + Vector3.down * (0.5f * ScrapSpitProjectile.Gravity * t * t);
                _line.SetPosition(i, position);
            }
            if (_lockMarker != null)
            {
                var camera = Camera.main;
                var right = camera != null ? camera.transform.right : Vector3.right;
                var up = camera != null ? camera.transform.up : Vector3.up;
                const float radius = .23f;
                _lockMarker.SetPosition(0, target + up * radius);
                _lockMarker.SetPosition(1, target + right * radius);
                _lockMarker.SetPosition(2, target - up * radius);
                _lockMarker.SetPosition(3, target - right * radius);
                _lockMarker.enabled = true;
            }
        }

        public void Hide()
        {
            if (_line != null) _line.enabled = false;
            if (_lockMarker != null) _lockMarker.enabled = false;
        }
        private void OnDestroy() { if (_material != null) Destroy(_material); }
    }
}
