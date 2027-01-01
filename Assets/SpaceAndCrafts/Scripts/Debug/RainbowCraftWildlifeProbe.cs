#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Staged isolated-save checks for the regional wildlife discoveries.</summary>
    public static class RainbowCraftWildlifeProbe
    {
        public static IEnumerator Run(Action<bool, string> done)
        {
            if (!Application.isPlaying || !PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated Play Mode required."); yield break; }
            yield return null;
            var wildlife = UnityEngine.Object.FindAnyObjectByType<RainbowCraftWildlife>();
            var motor = UnityEngine.Object.FindAnyObjectByType<SplatMotor>();
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            if (wildlife == null || motor == null || controller == null)
            { done(false, "Wildlife or player missing."); yield break; }

            Vector3 original = motor.transform.position;
            bool wasEnabled = controller.enabled;
            try
            {
                controller.enabled = false;
                for (int i = 0; i < RainbowCraftWildlife.Count; i++)
                {
                    var subject = wildlife.Subject(i);
                    if (subject == null) { done(false, "Missing habitat " + i); yield break; }
                    Vector3 at = wildlife.Target(i);
                    if (!Physics.Raycast(at + Vector3.up * 8f, Vector3.down, out var hit, 20f,
                        SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                        || hit.normal.y < .75f || Mathf.Abs(hit.point.y - at.y) > 2f)
                    { done(false, "Ungrounded habitat " + i); yield break; }
                    motor.transform.position = at + Vector3.back * 2f + Vector3.up;
                    if (!wildlife.IsRevealed(i)) subject.ReceiveWaterShot(at, Vector3.forward, 0f);
                    yield return null;
                    if (!wildlife.IsRevealed(i)) { done(false, "Water response failed " + i); yield break; }
                    motor.transform.position = at + Vector3.back * 12f;
                    subject.Interact(motor.gameObject);
                    if (wildlife.IsRecorded(i)) { done(false, "Distant recording accepted " + i); yield break; }
                    motor.transform.position = subject.transform.position + Vector3.back * 2f + Vector3.up;
                    subject.Interact(motor.gameObject);
                    yield return null;
                    if (!wildlife.IsRecorded(i)) { done(false, "Recording failed " + i); yield break; }
                    int progress = wildlife.Progress;
                    subject.Interact(motor.gameObject);
                    if (wildlife.Progress != progress)
                    { done(false, "Duplicate recording " + i); yield break; }
                }
                var loaded = PlayerProgressSave.Load();
                if (loaded?.claimedWonderIds == null || wildlife.Progress != RainbowCraftWildlife.Count)
                { done(false, "Progress or save missing."); yield break; }
                // A fresh game deliberately suppresses restoration. Simulate the
                // Continue session flag while checking the disk-loaded claims.
                bool wasContinuing = PlayerProgressSave.ShouldRestoreSessionProgress;
                PlayerProgressSave.BeginContinueSession();
                try
                {
                    var registry = SecretWonderRegistry.Ensure();
                    for (int i = 0; i < RainbowCraftWildlife.Count; i++)
                        if (!loaded.claimedWonderIds.Contains(RainbowCraftWildlife.ClaimId(i))
                            || !registry.RestoreSavedClaim(RainbowCraftWildlife.ClaimId(i)))
                        { done(false, "Saved claim missing " + i); yield break; }
                }
                finally
                {
                    if (!wasContinuing) PlayerProgressSave.BeginFreshSession();
                }
                done(true, "Six grounded habitats, staged water and close recording, duplicate rejection and disk claims passed. Natural discovery and visual quality remain untested.");
            }
            finally
            {
                motor.transform.position = original;
                controller.enabled = wasEnabled;
                motor.HardResetState();
            }
        }
    }
}
#endif
