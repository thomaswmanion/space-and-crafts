#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowPulleyReplayProbe
    {
        public static IEnumerator Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); yield break; }
            var yard = UnityEngine.Object.FindAnyObjectByType<RainbowPulleyYard>();
            if (yard == null || yard.IsComplete)
            { done(false, "Fresh pulley yard required."); yield break; }
            yard.SelectRatio();
            bool Shot() => yard.ReceiveWaterShot(yard.transform.position, Vector3.forward, 1f);
            for (int i = 0; i < 8; i++)
            {
                if (!Shot()) { done(false, "Initial shot rejected."); yield break; }
                yield return new WaitForSeconds(.36f);
            }
            bool delivered = yard.IsComplete && SecretWonderRegistry.Ensure().HasClaimed(RainbowPulleyYard.RewardId);
            yard.SelectRatio();
            bool replay = yard.IsComplete && yard.IsReplaying && yard.Ratio == 1 && yard.Lift == 0f;
            bool heavy = Shot() && yard.Lift == 0f;
            yield return new WaitForSeconds(.36f);
            yard.SelectRatio();
            for (int i = 0; i < 8; i++)
            {
                if (!Shot()) { done(false, "Replay shot rejected."); yield break; }
                yield return new WaitForSeconds(.36f);
            }
            done(delivered && replay && heavy && yard.IsComplete && !yard.IsReplaying
                && SecretWonderRegistry.Ensure().HasClaimed(RainbowPulleyYard.RewardId),
                $"Delivery={delivered}, replay={replay}, heavy load={heavy}, final lift={yard.Lift:F1}. Direct callbacks.");
        }
    }
}
#endif
