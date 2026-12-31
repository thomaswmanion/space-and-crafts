using UnityEngine;
using SpaceAndCrafts.Player;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Topographic atlas image based on the same land and trails as the world.</summary>
    public static class RainbowAtlasTerrainMap
    {
        // The authored hub sits east of the generated outer terrain. Sample its
        // actual ground once when opening the atlas, at a coarser resolution.
        private struct HubSample { public bool land; public float height; }
        private const int HubColumns = 16, HubRows = 91;
        private static HubSample[,] SampleHub()
        {
            var samples = new HubSample[HubColumns, HubRows];
            for (int z = 0; z < HubRows; z++)
            for (int x = 0; x < HubColumns; x++)
            {
                var origin = new Vector3(RainbowExpanseTerrain.MaxX + x * 10f, 40f,
                    RainbowExplorationMap.MinZ + z * 10f);
                float lowest = float.PositiveInfinity;
                foreach (var hit in Physics.RaycastAll(origin, Vector3.down, 55f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                {
                    if (hit.normal.y < .7f || hit.collider.GetComponentInParent<SplatMotor>() != null) continue;
                    lowest = Mathf.Min(lowest, hit.point.y);
                }
                if (!float.IsInfinity(lowest)) samples[x,z] = new HubSample { land = true, height = lowest };
            }
            return samples;
        }

        private static Color HubColor(HubSample[,] samples, float x, float z)
        {
            float fx = Mathf.Clamp((x - RainbowExpanseTerrain.MaxX) / 10f, 0, HubColumns - 1);
            float fz = Mathf.Clamp((z - RainbowExplorationMap.MinZ) / 10f, 0, HubRows - 1);
            int x0 = Mathf.FloorToInt(fx), z0 = Mathf.FloorToInt(fz);
            int x1 = Mathf.Min(x0 + 1, HubColumns - 1), z1 = Mathf.Min(z0 + 1, HubRows - 1);
            float tx = fx - x0, tz = fz - z0, land = 0f, height = 0f;
            void Add(int ix, int iz, float weight)
            {
                var sample = samples[ix,iz];
                if (!sample.land) return;
                land += weight; height += sample.height * weight;
            }
            Add(x0,z0,(1-tx)*(1-tz)); Add(x1,z0,tx*(1-tz));
            Add(x0,z1,(1-tx)*tz); Add(x1,z1,tx*tz);
            if (land > .001f) height /= land;
            var grass = Color.Lerp(new Color(.25f,.42f,.24f), new Color(.43f,.49f,.28f), Mathf.Clamp01(height / 18f));
            return Color.Lerp(new Color(.07f,.12f,.20f), grass, Mathf.SmoothStep(0f, 1f, land));
        }

        public static Texture2D Create()
        {
            const int width = 400, height = 288;
            var pixels = new Color32[width * height];
            var hub = SampleHub();
            var low = new Color(.16f,.32f,.25f);
            var meadow = new Color(.34f,.48f,.27f);
            var ridge = new Color(.47f,.40f,.30f);
            float dx = (RainbowExplorationMap.MaxX - RainbowExplorationMap.MinX) / (width - 1);
            float dz = (RainbowExplorationMap.MaxZ - RainbowExplorationMap.MinZ) / (height - 1);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float wx = RainbowExplorationMap.MinX + x * dx;
                float wz = RainbowExplorationMap.MinZ + y * dz;
                if (wx > RainbowExpanseTerrain.MaxX)
                {
                    pixels[y*width+x] = HubColor(hub, wx, wz);
                    continue;
                }
                float h = RainbowExpanseTerrain.HeightAt(wx, wz);
                float east = RainbowExpanseTerrain.HeightAt(wx+dx, wz);
                float north = RainbowExpanseTerrain.HeightAt(wx, wz+dz);
                var color = Color.Lerp(low, meadow, Mathf.Clamp01((h-3f)/15f));
                color = Color.Lerp(color, ridge, Mathf.Clamp01((h-19f)/24f));
                float shade = Mathf.Clamp(1f + (h-east)*.045f + (h-north)*.035f, .72f, 1.20f);
                float contour = Mathf.Abs(Mathf.Repeat(h + 2f, 4f) - 2f);
                if (contour < .18f) shade *= .86f;
                pixels[y*width+x] = color * shade;
                pixels[y*width+x].a = 255;
            }
            var trail = new Color32(210,174,102,255);
            for (int n = 0; n < RainbowExpanseWayfinding.TrailCount; n++)
            {
                for (int step = 1; step <= 1000; step++)
                {
                    var next = RainbowExpanseWayfinding.TrailPoint(n, step / 1000f);
                    float px = (next.x - RainbowExplorationMap.MinX) / dx;
                    float py = (next.y - RainbowExplorationMap.MinZ) / dz;
                    int ix = Mathf.Clamp(Mathf.RoundToInt(px), 0, width-1);
                    int iy = Mathf.Clamp(Mathf.RoundToInt(py), 0, height-1);
                    pixels[iy*width+ix] = trail;
                    if (ix + 1 < width) pixels[iy*width+ix+1] = trail;
                    if (iy + 1 < height) pixels[(iy+1)*width+ix] = trail;
                }
            }
            // The hub's authored path joins the outer trail at Ribbon Landing.
            void MarkHubTrail(Vector2 a, Vector2 b)
            {
                int steps = Mathf.CeilToInt(Vector2.Distance(a, b) / dx);
                for (int i = 0; i <= steps; i++)
                {
                    var p = Vector2.Lerp(a, b, i / (float)Mathf.Max(1, steps));
                    int x = Mathf.Clamp(Mathf.RoundToInt((p.x - RainbowExplorationMap.MinX) / dx), 0, width-1);
                    int y = Mathf.Clamp(Mathf.RoundToInt((p.y - RainbowExplorationMap.MinZ) / dz), 0, height-1);
                    pixels[y*width+x] = trail;
                }
            }
            MarkHubTrail(new Vector2(0,1), new Vector2(0,35));
            MarkHubTrail(new Vector2(0,35), new Vector2(-65,31));
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = "Rainbow topographic atlas";
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
