#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowFieldDepositProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated save required."); yield break; }
            var deposits = UnityEngine.Object.FindAnyObjectByType<RainbowFieldDeposits>();
            var workshop = UnityEngine.Object.FindAnyObjectByType<RainbowMaterialWorkshop>();
            var inventory = UnityEngine.Object.FindAnyObjectByType<InventoryComponent>();
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            var interactor = motor != null ? motor.GetComponent<SplatInteractor>() : null;
            if (deposits == null || workshop == null || inventory == null || controller == null || input == null || interactor == null)
            { done(false, "Missing deposits, workshop or player."); yield break; }

            if (deposits.SiteCount < 5)
            { done(false, $"Only {deposits.SiteCount}/5 field sites grounded."); yield break; }
            string[] materials = { RainbowMaterialWorkshop.Fiber, RainbowMaterialWorkshop.Resin,
                RainbowMaterialWorkshop.Coil, RainbowMaterialWorkshop.Petal };
            foreach (string material in materials)
                if (!deposits.TryNearest(material, motor.transform.position, out _))
                { done(false, "No field source for " + material); yield break; }

            int site = -1, node = -1;
            for (int i = 0; i < deposits.SiteCount && site < 0; i++)
            {
                if (deposits.Collected(i)) continue;
                for (int j = 0; j < workshop.MaterialNodeCount; j++)
                {
                    var candidate = workshop.MaterialNode(j);
                    if (candidate.DisplayPrompt == "Gather " + deposits.SiteName(i) && !candidate.Collected && !inventory.Has(candidate.MaterialId))
                    { site = i; node = j; break; }
                }
            }
            if (site < 0) { done(false, "No fresh matching material deposit."); yield break; }
            string id = workshop.MaterialNode(node).MaterialId;
            var target = deposits.Target(site);
            if (!Physics.Raycast(target + Vector3.up * 10f, Vector3.down, out var hit, 25f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
            { done(false, "Deposit has no ground."); yield break; }
            try
            {
                // Stage the approach; the collection itself uses normal interaction input.
                float bottom = (controller.center.y - controller.height * .5f) * motor.transform.lossyScale.y;
                controller.enabled = false;
                motor.transform.position = hit.point + Vector3.up * (-bottom + controller.skinWidth + .1f);
                controller.enabled = true;
                motor.HardResetState();
                Physics.SyncTransforms();
                var atlas = UnityEngine.Object.FindAnyObjectByType<RainbowExpanseAtlas>();
                if (atlas == null || !atlas.TrackMaterial(id) || !atlas.TryGetTrackedMaterial(out var trackedId, out var trackedTarget)
                    || trackedId != id || Vector3.Distance(trackedTarget, target) > 1f)
                { done(false, "Atlas did not track the nearby deposit."); yield break; }
                yield return null;
                yield return null;
                if (interactor.CurrentFocus == null)
                { done(false, "No interaction focus at deposit."); yield break; }
                input.DebugPulseInteract();
                yield return null;
                yield return null;
                bool synced = deposits.Collected(site) && workshop.MaterialNode(node).Collected && inventory.Has(id);
                for (int i = 0; i < deposits.SiteCount; i++)
                    if (deposits.SiteName(i) == deposits.SiteName(site)) synced &= deposits.Collected(i);
                var loaded = PlayerProgressSave.Load();
                bool saved = loaded.acquiredMaterialIds != null && loaded.acquiredMaterialIds.Contains(id);
                yield return null;
                bool cleared = !atlas.TryGetTrackedMaterial(out _, out _);
                done(synced && saved && cleared, $"Field material {id}: collected and synced={synced}, disk reload={saved}. Approach staged.");
            }
            finally { input.DebugClear(); }
        }
    }
}
#endif
