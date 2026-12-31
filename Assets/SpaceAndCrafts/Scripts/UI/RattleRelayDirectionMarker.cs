using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using UnityEngine;

namespace SpaceAndCrafts.UI
{
    /// <summary>Shows a screen-edge direction only while the relay is exposed offscreen.</summary>
    public sealed class RattleRelayDirectionMarker : MonoBehaviour
    {
        private BossWeakPoint _relay;
        private Camera _camera;
        private GUIStyle _label;
        private GUIStyle _arrow;
        private float _scale;

        public void Configure(BossWeakPoint relay) => _relay = relay;

        // Direction is in screen coordinates, where positive Y points down.
        public static bool TryGetDirection(Vector3 viewport, Vector3 cameraLocal, out Vector2 direction)
        {
            direction = Vector2.zero;
            if (viewport.z > 0f && viewport.x >= .12f && viewport.x <= .88f
                && viewport.y >= .12f && viewport.y <= .88f) return false;
            direction = viewport.z > 0f
                ? new Vector2(viewport.x - .5f, .5f - viewport.y)
                : new Vector2(cameraLocal.x, -cameraLocal.y);
            if (direction.sqrMagnitude < .0001f) direction = Vector2.down;
            direction.Normalize();
            return true;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || _relay == null || !_relay.IsExposed
                || GameplayPauseMenu.IsPaused) return;
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;
            var point = _relay.transform.position;
            if (!TryGetDirection(_camera.WorldToViewportPoint(point),
                _camera.transform.InverseTransformPoint(point), out var direction)) return;

            float scale = Mathf.Clamp(AccessibilityPreferences.TextScale, 1f, 2f)
                * Mathf.Clamp(Screen.height / 900f, .7f, 1.5f);
            if (_label == null || !Mathf.Approximately(scale, _scale))
            {
                _scale = scale;
                _label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter,
                    fontSize = Mathf.RoundToInt(15 * scale), fontStyle = FontStyle.Bold };
                _label.normal.textColor = Color.white;
                _arrow = new GUIStyle(_label) { fontSize = Mathf.RoundToInt(23 * scale) };
            }
            float width = 100 * scale, height = 38 * scale;
            float rx = Mathf.Max(0, Screen.width * .5f - width * .6f);
            float ry = Mathf.Max(0, Screen.height * .5f - height * .9f);
            float t = Mathf.Min(rx / Mathf.Max(.0001f, Mathf.Abs(direction.x)),
                ry / Mathf.Max(.0001f, Mathf.Abs(direction.y)));
            Vector2 center = new Vector2(Screen.width * .5f, Screen.height * .5f) + direction * t;
            var rect = new Rect(center.x - width * .5f, center.y - height * .5f, width, height);
            var oldColor = GUI.color;
            GUI.color = new Color(.045f, .09f, .16f, .94f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = new Color(.35f, 1f, .83f, 1f);
            var matrix = GUI.matrix;
            var arrowCenter = new Vector2(rect.x + 17 * scale, center.y);
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            GUIUtility.RotateAroundPivot(angle, arrowCenter);
            GUI.Label(new Rect(arrowCenter.x - 12 * scale, arrowCenter.y - height * .5f,
                24 * scale, height), ">", _arrow);
            GUI.matrix = matrix;
            GUI.Label(new Rect(rect.x + 30 * scale, rect.y, 66 * scale, height), "RELAY", _label);
            GUI.color = oldColor;
        }
    }
}
