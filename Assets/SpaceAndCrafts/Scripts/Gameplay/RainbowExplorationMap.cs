using System.Collections.Generic;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Surveyed atlas cells. Reveals follow the player's actual position.</summary>
    public sealed class RainbowExplorationMap
    {
        // Include the permanent hub east of the outer terrain. Cells remain 25 m wide.
        public const float MinX = RainbowExpanseTerrain.MinX, MaxX = 100f;
        public const float MinZ = RainbowExpanseTerrain.MinZ, MaxZ = RainbowExpanseTerrain.MaxZ;
        public const int Width = 50, Height = 36;
        private const float RevealRadius = 55f;
        private readonly List<int> cells;
        private readonly HashSet<int> revealed = new();

        public RainbowExplorationMap(List<int> savedCells)
        {
            cells = savedCells ?? new List<int>();
            for (int i = cells.Count - 1; i >= 0; i--)
            {
                int cell = cells[i];
                if (cell < 0 || cell >= Width * Height || !revealed.Add(cell)) cells.RemoveAt(i);
            }
        }

        public int Count => revealed.Count;

        public static int CellIndex(Vector3 position)
        {
            if (float.IsNaN(position.x) || float.IsNaN(position.z)
                || position.x < MinX || position.x > MaxX
                || position.z < MinZ || position.z > MaxZ)
                return -1;
            int x = Mathf.Min(Width - 1, Mathf.FloorToInt(Mathf.InverseLerp(
                MinX, MaxX, position.x) * Width));
            int z = Mathf.Min(Height - 1, Mathf.FloorToInt(Mathf.InverseLerp(
                MinZ, MaxZ, position.z) * Height));
            return z * Width + x;
        }

        public bool IsRevealed(int x, int z)
            => x >= 0 && x < Width && z >= 0 && z < Height && revealed.Contains(z * Width + x);

        public bool Reveal(Vector3 position)
        {
            int center = CellIndex(position);
            // The hub approach begins just beyond the mapped rectangle. Reveal
            // nearby edge cells as the player approaches, without recording a
            // distant teleport or changing the coordinate contract of CellIndex.
            if (center < 0)
            {
                if (float.IsNaN(position.x) || float.IsNaN(position.z)) return false;
                var edge = new Vector3(Mathf.Clamp(position.x, MinX, MaxX),
                    position.y, Mathf.Clamp(position.z, MinZ, MaxZ));
                float ex = position.x - edge.x, ez = position.z - edge.z;
                if (ex * ex + ez * ez > RevealRadius * RevealRadius) return false;
                center = CellIndex(edge);
            }
            int cx = center % Width, cz = center / Width;
            float dx = (MaxX - MinX) / Width;
            float dz = (MaxZ - MinZ) / Height;
            int rx = Mathf.CeilToInt(RevealRadius / dx) + 1;
            int rz = Mathf.CeilToInt(RevealRadius / dz) + 1;
            bool changed = false;
            for (int z = Mathf.Max(0, cz - rz); z <= Mathf.Min(Height - 1, cz + rz); z++)
            for (int x = Mathf.Max(0, cx - rx); x <= Mathf.Min(Width - 1, cx + rx); x++)
            {
                float wx = MinX + (x + .5f) * dx;
                float wz = MinZ + (z + .5f) * dz;
                float ax = wx - position.x, az = wz - position.z;
                int index = z * Width + x;
                if (index != center && ax * ax + az * az > RevealRadius * RevealRadius) continue;
                if (!revealed.Add(index)) continue;
                cells.Add(index);
                changed = true;
            }
            return changed;
        }

        public void PaintOverlay(Texture2D texture)
        {
            if (texture == null || texture.width != Width || texture.height != Height) return;
            var pixels = new Color32[Width * Height];
            var shade = new Color32(15, 28, 49, 75);
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = revealed.Contains(i) ? new Color32(15, 28, 49, 0) : shade;
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
        }
    }
}
