#if UNITY_EDITOR
using System;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowBeaconHomecomingProbe
    {
        public static void Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); return; }
            var beacon = UnityEngine.Object.FindAnyObjectByType<RainbowBeaconHomecoming>();
            if (beacon == null) { done(false, "Homecoming beacon missing."); return; }
            var registry = SecretWonderRegistry.Ensure();
            beacon.Interact(null);
            bool premature = registry.HasClaimed(RainbowBeaconHomecoming.RewardId);
            registry.TryClaim(RainbowMagnetGarden.RewardId);
            int partial = beacon.DiscoveryMask;
            registry.TryClaim(RainbowPulleyYard.RewardId);
            registry.TryClaim(RainbowExpanseDiscoveryQuest.RewardId);
            bool ready = beacon.DiscoveryMask == 7;
            beacon.Interact(null);
            bool claimed = registry.HasClaimed(RainbowBeaconHomecoming.RewardId);
            var save = PlayerProgressSave.Load();
            bool saved = save != null && save.claimedWonderIds != null
                && save.claimedWonderIds.Contains(RainbowBeaconHomecoming.RewardId);
            bool restoreEnabled = PlayerProgressSave.ShouldRestoreSessionProgress;
            bool restored = restoreEnabled && registry.RestoreSavedClaim(RainbowBeaconHomecoming.RewardId);
            done(!premature && (partial & 2) != 0 && ready && claimed && saved && (!restoreEnabled || restored),
                $"Premature={premature}, partial={partial}, ready={ready}, claimed={claimed}, saved={saved}, restore lookup={restored}. Staged claims; full scene reload untested.");
        }
    }
}
#endif
