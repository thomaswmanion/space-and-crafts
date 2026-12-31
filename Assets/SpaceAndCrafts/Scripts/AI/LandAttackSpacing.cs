using System.Collections.Generic;
using UnityEngine;

namespace SpaceAndCrafts.AI
{
    /// <summary>Spaces committed attacks from nearby ground crafts so their tells remain readable.</summary>
    internal static class LandAttackSpacing
    {
        private struct Lease
        {
            public MonoBehaviour Owner;
            public float Until;
        }

        private static readonly List<Lease> Active = new();
        private const float LocalRangeSquared = 14f * 14f;
        private const float SharedGroundHeightTolerance = 2.5f;

        public static bool TryCommit(MonoBehaviour owner, float seconds)
        {
            float now = Time.time;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var lease = Active[i];
                if (lease.Owner == null || !lease.Owner.isActiveAndEnabled || lease.Until <= now)
                    Active.RemoveAt(i);
            }
            for (int i = 0; i < Active.Count; i++)
            {
                var lease = Active[i];
                if (lease.Owner == owner) return false;
                var delta = lease.Owner.transform.position - owner.transform.position;
                if (Mathf.Abs(delta.y) > SharedGroundHeightTolerance) continue;
                delta.y = 0f;
                if (delta.sqrMagnitude < LocalRangeSquared) return false;
            }
            Active.Add(new Lease
            {
                Owner = owner,
                Until = now + Mathf.Max(0.1f, seconds)
            });
            return true;
        }

        public static void Release(MonoBehaviour owner)
        {
            for (int i = Active.Count - 1; i >= 0; i--)
                if (Active[i].Owner == owner) Active.RemoveAt(i);
        }
    }
}
