using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.AI
{
    /// <summary>Ground-following warning for the guard's committed shove lane.</summary>
    public sealed class GuardShoveCue : MonoBehaviour
    {
        private const int Samples = 9;
        private LineRenderer _left, _right, _end;
        private Material _ink;
        private float _nextGeometryUpdate;

        public static GuardShoveCue Create(Transform parent)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;
            var go = new GameObject("Guard shove warning");
            go.transform.SetParent(parent, false);
            var cue = go.AddComponent<GuardShoveCue>();
            cue._ink = new Material(shader) { name = "Guard warning ink" };
            cue._left = cue.MakeLine("Left", Samples);
            cue._right = cue.MakeLine("Right", Samples);
            cue._end = cue.MakeLine("End", 3);
            cue.Hide();
            return cue;
        }

        private LineRenderer MakeLine(string label, int count)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = _ink;
            line.useWorldSpace = true;
            line.positionCount = count;
            line.startWidth = .055f;
            line.endWidth = .035f;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        public void Show(Vector3 position, Vector3 direction, Vector3 origin, float radius, float distance, float tell)
        {
            if (_left == null || direction.sqrMagnitude < .01f) return;
            // Ground sampling is bounded during a tell even on high-refresh displays.
            if (Time.time >= _nextGeometryUpdate || !_left.enabled)
            {
                _nextGeometryUpdate = Time.time + .075f;
                UpdateGeometry(position, direction, origin, radius, distance);
            }
            var color = Color.Lerp(new Color(1f, .72f, .18f, .38f), new Color(1f, .30f, .08f, .92f), Mathf.Clamp01(tell));
            _left.startColor = _left.endColor = color;
            _right.startColor = _right.endColor = color;
            _end.startColor = _end.endColor = color;
        }

        private void UpdateGeometry(Vector3 position, Vector3 direction, Vector3 origin, float radius, float distance)
        {
            _left.positionCount = _right.positionCount = Samples;
            direction.y = 0f;
            direction.Normalize();
            var side = Vector3.Cross(Vector3.up, direction);
            Vector3 lastLeft = position, lastRight = position;
            int used = 0;
            for (int i = 0; i < Samples; i++)
            {
                float t = i / (Samples - 1f);
                var center = position + direction * (distance * t);
                var offset = center - origin;
                offset.y = 0f;
                if (offset.magnitude > radius + .02f) break;
                float width = Mathf.Lerp(.30f, .48f, t);
                var left = center - side * width;
                var right = center + side * width;
                if (!Ground(ref left, position.y) || !Ground(ref right, position.y)) break;
                _left.SetPosition(used, left);
                _right.SetPosition(used, right);
                lastLeft = left;
                lastRight = right;
                used++;
            }
            if (used < 2) { Hide(); return; }
            _left.positionCount = used;
            _right.positionCount = used;
            _end.SetPosition(0, lastLeft);
            _end.SetPosition(1, (lastLeft + lastRight) * .5f + direction * .12f);
            _end.SetPosition(2, lastRight);
            _left.enabled = _right.enabled = _end.enabled = true;
        }

        private static bool Ground(ref Vector3 point, float referenceY)
        {
            point.y = referenceY + .65f;
            if (!Physics.Raycast(point, Vector3.down, out var hit, 1.4f, SplatMotor.DefaultWalkableGroundMask,
                QueryTriggerInteraction.Ignore) || hit.normal.y < .6f || Mathf.Abs(hit.point.y - referenceY) > .6f) return false;
            point.y = hit.point.y + .035f;
            return true;
        }

        public void Hide()
        {
            if (_left != null) _left.enabled = false;
            if (_right != null) _right.enabled = false;
            if (_end != null) _end.enabled = false;
        }

        private void OnDisable() => Hide();
        private void OnDestroy() { if (_ink != null) Destroy(_ink); }
    }
}
