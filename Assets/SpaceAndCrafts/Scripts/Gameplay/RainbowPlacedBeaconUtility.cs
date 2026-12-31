using System.Collections.Generic;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Tracks portable beacons so field devices can share the same light interaction.</summary>
    public static class RainbowPlacedBeaconUtility
    {
        private static readonly HashSet<RainbowPrismBeacon> Beacons = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Beacons.Clear();

        internal static void Register(RainbowPrismBeacon beacon) => Beacons.Add(beacon);
        internal static void Unregister(RainbowPrismBeacon beacon) => Beacons.Remove(beacon);

        public static bool TryFindLit(Vector3 position, float radius, out RainbowPrismBeacon beacon)
        {
            beacon = null;
            float best = radius * radius;
            foreach (var candidate in Beacons)
            {
                if (candidate == null || !candidate.isActiveAndEnabled || !candidate.IsPortable || !candidate.IsLit) continue;
                var delta = candidate.transform.position - position;
                if (Mathf.Abs(delta.y) > 2.5f) continue;
                float distance = delta.x * delta.x + delta.z * delta.z;
                if (distance > best) continue;
                best = distance;
                beacon = candidate;
            }
            return beacon != null;
        }
    }

}
