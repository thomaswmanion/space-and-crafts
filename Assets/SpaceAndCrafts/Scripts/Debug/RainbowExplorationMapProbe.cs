#if UNITY_EDITOR
using System.Collections.Generic;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowExplorationMapProbe
    {
        public static bool Run(out string report)
        {
            var cells = new List<int>();
            var map = new RainbowExplorationMap(cells);
            float dx = (RainbowExplorationMap.MaxX - RainbowExplorationMap.MinX) / RainbowExplorationMap.Width;
            float dz = (RainbowExplorationMap.MaxZ - RainbowExplorationMap.MinZ) / RainbowExplorationMap.Height;
            bool bounds = RainbowExplorationMap.CellIndex(new Vector3(RainbowExplorationMap.MinX - 1, 0, 0)) == -1
                && RainbowExplorationMap.CellIndex(new Vector3(RainbowExplorationMap.MaxX + 1, 0, 0)) == -1
                && RainbowExplorationMap.CellIndex(new Vector3(-500, 0, RainbowExplorationMap.MinZ - 1)) == -1
                && RainbowExplorationMap.CellIndex(new Vector3(-500, 0, RainbowExplorationMap.MaxZ + 1)) == -1;
            bool grid = true;
            for (int x = 0; x < RainbowExplorationMap.Width; x++)
            for (int z = 0; z < RainbowExplorationMap.Height; z++)
            {
                var p = new Vector3(RainbowExplorationMap.MinX + (x + .5f) * dx, 0,
                    RainbowExplorationMap.MinZ + (z + .5f) * dz);
                int before = map.Count;
                bool changed = map.Reveal(p);
                grid &= RainbowExplorationMap.CellIndex(p) >= 0 && map.IsRevealed(x, z)
                    && (changed ? map.Count > before : map.Count == before);
                int after = map.Count;
                grid &= !map.Reveal(p) && map.Count == after;
            }
            var edgeMap = new RainbowExplorationMap(new List<int>());
            bool edge = edgeMap.Reveal(Vector3.zero)
                && !edgeMap.Reveal(new Vector3(RainbowExplorationMap.MaxX + 100, 0, 0));
            bool outside = !map.Reveal(new Vector3(RainbowExplorationMap.MinX - 100, 0, 0));
            var oldCells = new List<int> { 0, 43, 44, 1583, -1, 1584 };
            PlayerProgressSave.MigrateRainbowSurveyV9(oldCells);
            bool migration = oldCells.Count == 4 && oldCells[0] == 0 && oldCells[1] == 43
                && oldCells[2] == 50 && oldCells[3] == 1793;
            var restored = new RainbowExplorationMap(new List<int>(cells));
            bool persistence = restored.Count == map.Count && restored.Count == RainbowExplorationMap.Width * RainbowExplorationMap.Height;
            for (int x = 0; x < RainbowExplorationMap.Width; x++)
            for (int z = 0; z < RainbowExplorationMap.Height; z++)
                persistence &= restored.IsRevealed(x, z);
            report = $"Bounds={bounds}, grid and duplicate reveal={grid}, hub reveal={edge}, migration={migration}, outside rejection={outside}, copied-list restore={persistence}, cells={map.Count}.";
            return bounds && grid && edge && migration && outside && persistence;
        }
    }
}
#endif
