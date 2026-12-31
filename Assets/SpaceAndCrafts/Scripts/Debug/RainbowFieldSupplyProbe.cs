#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowFieldSupplyProbe
    {
        private static bool Grounded(Vector3 p)
        {
            return Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var hit, 5f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                && hit.normal.y > .72f && Mathf.Abs(hit.point.y - p.y) < 1f;
        }

        // Calls the production interaction handlers. Travel is staged, not walked.
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool,string> done)
        {
            var expedition = UnityEngine.Object.FindAnyObjectByType<RainbowFieldSupplyExpedition>();
            var workshop = UnityEngine.Object.FindAnyObjectByType<RainbowMaterialWorkshop>();
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || expedition == null
                || workshop == null || expedition.Stage != 0)
            { done(false, "Fresh isolated expedition and player required."); yield break; }

            for (int i = 0; i < workshop.MaterialNodeCount; i++)
                workshop.MaterialNode(i).Interact(motor.gameObject);
            for (int i = -1; i < 3; i++)
                if (!Grounded(expedition.SitePosition(i)))
                { done(false, $"Site {i} lacks supporting ground."); yield break; }

            var player = motor.gameObject;
            var hub = expedition.Site(-1);
            var first = expedition.Site(2);
            if (hub == null || first == null)
            { done(false, "Interaction surfaces missing."); yield break; }

            first.Interact(player);
            bool invalidRejected = expedition.DeliveredMask == 0 && !expedition.HasKit;
            hub.Interact(player);
            bool assembled = expedition.HasKit;
            if (!invalidRejected || !assembled)
            { done(false, $"Invalid rejected={invalidRejected}, assembled={assembled}."); yield break; }

            int[] order = { 2, 0, 1 };
            int mask = 0;
            foreach (int index in order)
            {
                var site = expedition.Site(index);
                if (site == null) { done(false, "Missing depot."); yield break; }
                site.Interact(player);
                mask |= 1 << index;
                if (expedition.DeliveredMask != mask)
                { done(false, $"Depot {index}: expected {mask}, got {expedition.DeliveredMask}."); yield break; }
                site.Interact(player);
                if (expedition.DeliveredMask != mask)
                { done(false, "Duplicate delivery changed progress."); yield break; }
                yield return null;
            }
            hub.Interact(player);
            var disk = PlayerProgressSave.Load();
            bool saved = disk.claimedWonderIds != null && disk.claimedWonderIds.Contains(RainbowFieldSupplyExpedition.RewardId);
            done(expedition.IsComplete && saved, $"Invalid rejected={invalidRejected}, assembled={assembled}, mask={expedition.DeliveredMask}, complete={expedition.IsComplete}, saved={saved}. Production handlers and ground rays; travel not walked.");
        }
    }
}
#endif
