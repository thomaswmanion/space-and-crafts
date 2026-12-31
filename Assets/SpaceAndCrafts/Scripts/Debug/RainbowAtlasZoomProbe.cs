#if UNITY_EDITOR
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowAtlasZoomProbe
    {
        private static Vector3 World(float u, float v) => new Vector3(
            Mathf.Lerp(RainbowExplorationMap.MinX, RainbowExplorationMap.MaxX, u), 0f,
            Mathf.Lerp(RainbowExplorationMap.MaxZ, RainbowExplorationMap.MinZ, v));

        public static bool Run(out string report)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { report = "Isolated Arrival session required."; return false; }
            var viewport = new Rect(30f, 50f, 470f, 350f);
            var selected = new Vector2(.7f, .3f);
            var whole = RainbowExpanseAtlas.MapTextureRect(viewport, selected, 1f);
            var zoomed = RainbowExpanseAtlas.MapTextureRect(viewport, selected, 4f);
            var edge = RainbowExpanseAtlas.MapTextureRect(viewport, new Vector2(-5f, 8f), 2f);
            var marker = RainbowExpanseAtlas.MapPoint(World(selected.x, selected.y), zoomed);
            var sample = RainbowExpanseAtlas.MapPoint(World(.62f, .36f), zoomed);
            float u = (sample.x - zoomed.xMin) / zoomed.width;
            float v = (sample.y - zoomed.yMin) / zoomed.height;
            bool reset = Vector2.Distance(whole.min, viewport.min) < .01f
                && Vector2.Distance(whole.size, viewport.size) < .01f;
            bool centered = Vector2.Distance(marker, viewport.center) < .05f && viewport.Contains(marker);
            bool clamped = edge.xMin <= viewport.xMin + .01f && edge.xMax >= viewport.xMax - .01f
                && edge.yMin <= viewport.yMin + .01f && edge.yMax >= viewport.yMax - .01f;
            bool roundTrip = Mathf.Abs(u - .62f) < .0001f && Mathf.Abs(v - .36f) < .0001f;
            report = $"Atlas zoom reset={reset}, selected centered={centered}, edge clamped={clamped}, coordinate round trip={roundTrip}. Geometry only; UI input untested.";
            return reset && centered && clamped && roundTrip;
        }
    }
}
#endif
