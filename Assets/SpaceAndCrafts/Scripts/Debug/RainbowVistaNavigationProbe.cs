#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowVistaNavigationProbe
    {
        public static IEnumerator Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); yield break; }
            var stations = UnityEngine.Object.FindObjectsByType<RainbowVistaTelescope>();
            var atlas = UnityEngine.Object.FindAnyObjectByType<RainbowExpanseAtlas>();
            if (stations.Length != 3 || atlas == null)
            { done(false, $"Expected 3 telescopes and atlas, got {stations.Length}/{atlas != null}."); yield break; }
            var registry = SecretWonderRegistry.Ensure();
            foreach (var station in stations)
            {
                station.Interact(null);
                int first = station.FirstRegion, second = station.SecondRegion;
                if (station.SelectedRegion != first || !registry.HasClaimed(station.DiscoveryId(first)))
                { done(false, "First telescope discovery failed."); yield break; }
                station.Interact(null);
                if (station.SelectedRegion != second || !registry.HasClaimed(station.DiscoveryId(second)))
                { done(false, "Second telescope discovery failed."); yield break; }
                var saved = PlayerProgressSave.Load().claimedWonderIds;
                if (saved == null || !saved.Contains(station.DiscoveryId(first)) || !saved.Contains(station.DiscoveryId(second)))
                { done(false, "Telescope discoveries missing from disk."); yield break; }
                if (!atlas.TryTrackRegion(second) || !atlas.TryGetTrackedRegion(out int tracked) || tracked != second)
                { done(false, "Atlas rejected regional waypoint."); yield break; }
            }
            Vector2 mid = RainbowPulleyTrail.TrailPoint(.5f);
            Vector2 end = RainbowPulleyTrail.TrailPoint(1f);
            var from = new Vector3(mid.x, 0, mid.y);
            var to = new Vector3(end.x, 0, end.y);
            bool forward = RainbowTrailNavigator.TryGetSteeringPoint(from, to, out var forwardPoint);
            var other = RainbowExpanseLandmarks.RegionCenter(5);
            bool reverse = RainbowTrailNavigator.TryGetSteeringPoint(from, other, out var reversePoint);
            var tangent = new Vector3(end.x - mid.x, 0, end.y - mid.y);
            bool directions = Vector3.Dot(forwardPoint - from, tangent) > 0f
                && Vector3.Dot(reversePoint - from, tangent) < 0f;
            done(forward && reverse && directions,
                $"Three telescopes, six saved discoveries and regional waypoints checked. Pulley forward={forward}, reverse={reverse}, directions={directions}. Direct interaction and navigation calls.");
            yield return null;
        }
    }
}
#endif
