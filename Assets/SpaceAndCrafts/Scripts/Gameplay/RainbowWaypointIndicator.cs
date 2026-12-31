using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Optional atlas waypoint projected into the player's view.</summary>
    public static class RainbowWaypointIndicator
    {
        private static Texture2D arrow, ring;

        private static Texture2D MakeIcon(bool direction)
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = direction ? "Waypoint direction" : "Waypoint ring";
            texture.hideFlags = HideFlags.HideAndDontSave;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + .5f - size * .5f) / (size * .5f);
                float dy = (y + .5f - size * .5f) / (size * .5f);
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                bool ink = direction
                    ? dy >= -.72f && dy <= .85f && Mathf.Abs(dx) <= (.85f - dy) * .52f
                    : (r > .68f && r < .88f) || r < .18f;
                pixels[y * size + x] = ink ? new Color32(255,255,255,255) : new Color32(255,255,255,0);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            texture.filterMode = FilterMode.Bilinear;
            return texture;
        }

        public static void Draw(Camera camera, Vector3 target, float width, float height)
        {
            if (camera == null) return;
            var view = camera.WorldToViewportPoint(target + Vector3.up * 1.5f);
            var safe = Rect.MinMaxRect(42f, 90f, width - 42f, height - 115f);
            var center = safe.center;
            var screen = new Vector2(view.x * width, (1f - view.y) * height);
            bool visible = view.z > 0f && safe.Contains(screen);
            var oldMatrix = GUI.matrix;
            var oldColor = GUI.color;
            GUI.color = new Color(1f, .79f, .28f);
            if (visible)
            {
                if (ring == null) ring = MakeIcon(false);
                GUI.DrawTexture(new Rect(screen.x-12f, screen.y-12f, 24f, 24f), ring);
            }
            else
            {
                var direction = screen - center;
                if (view.z <= 0f)
                {
                    var local = camera.transform.InverseTransformPoint(target);
                    direction = new Vector2(local.x, Mathf.Min(-.6f, -Mathf.Abs(local.y)));
                }
                if (direction.sqrMagnitude < .001f) direction = Vector2.down;
                float sx = Mathf.Abs(direction.x) > .001f ? safe.width * .5f / Mathf.Abs(direction.x) : float.PositiveInfinity;
                float sy = Mathf.Abs(direction.y) > .001f ? safe.height * .5f / Mathf.Abs(direction.y) : float.PositiveInfinity;
                var edge = center + direction * Mathf.Min(sx, sy);
                float angle = Mathf.Atan2(direction.x, -direction.y) * Mathf.Rad2Deg;
                GUIUtility.RotateAroundPivot(angle, edge);
                if (arrow == null) arrow = MakeIcon(true);
                GUI.DrawTexture(new Rect(edge.x-15f, edge.y-15f, 30f, 30f), arrow);
            }
            GUI.matrix = oldMatrix;
            GUI.color = oldColor;
        }

        public static void Release()
        {
            if (arrow != null) Object.Destroy(arrow);
            if (ring != null) Object.Destroy(ring);
            arrow = ring = null;
        }
    }
}
