using UnityEngine;

namespace SpaceAndCrafts.Player
{
    /// <summary>Brief reticle feedback for a water reaction or a blocked craft hit.</summary>
    [DisallowMultipleComponent]
    public sealed class WaterHitConfirmation : MonoBehaviour
    {
        private float _until;
        private bool _accepted;

        public void Show(bool accepted)
        {
            _accepted = accepted;
            _until = Time.unscaledTime + 0.18f;
        }

        private void OnGUI()
        {
            var remaining = _until - Time.unscaledTime;
            if (remaining <= 0f || Event.current.type != EventType.Repaint) return;

            var previousMatrix = GUI.matrix;
            var previousColor = GUI.color;
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            var scale = Mathf.Clamp(Screen.height / 720f, 0.75f, 2f);
            var fade = Mathf.Clamp01(remaining / 0.09f);
            var color = _accepted ? new Color(0.50f, 0.96f, 1f) : new Color(1f, 0.70f, 0.32f);
            color.a = fade;
            GUI.color = color;
            var gap = (_accepted ? 10f : 13f) * scale;
            for (var i = 0; i < 4; i++)
            {
                GUI.matrix = previousMatrix;
                GUIUtility.RotateAroundPivot(45f + i * 90f, center);
                GUI.DrawTexture(new Rect(center.x + gap, center.y - scale, 6f * scale, 2f * scale), Texture2D.whiteTexture);
            }
            GUI.matrix = previousMatrix;
            GUI.color = previousColor;
        }
    }
}
