#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Staged approach, real interaction and physical deck in an isolated save.</summary>
    public static class RainbowPortableSpanProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated save required."); yield break; }
            var sites = UnityEngine.Object.FindAnyObjectByType<RainbowPortableSpanSites>();
            var session = UnityEngine.Object.FindAnyObjectByType<LevelSession>();
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            var interactor = motor != null ? motor.GetComponent<SplatInteractor>() : null;
            if (sites == null || sites.SiteCount == 0 || session == null || controller == null || input == null || interactor == null)
            { done(false, "Missing sockets, session or player."); yield break; }
            if (session.HasInvention(RainbowPortableSpanSites.Blueprint) || sites.IsActivated(0))
            { done(false, "Fresh locked blueprint and socket required."); yield break; }
            var target = sites.Target(0);
            if (!Physics.Raycast(target + Vector3.up * 10f, Vector3.down, out var ground, 25f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
            { done(false, "Socket has no approach ground."); yield break; }
            try
            {
                float bottom = (controller.center.y - controller.height * .5f) * motor.transform.lossyScale.y;
                controller.enabled = false;
                motor.transform.position = ground.point + Vector3.up * (-bottom + controller.skinWidth + .1f);
                controller.enabled = true;
                motor.HardResetState();
                Physics.SyncTransforms();
                yield return null;
                yield return null;
                input.DebugPulseInteract();
                yield return null;
                yield return null;
                if (sites.IsActivated(0) || interactor.CurrentFocus == null)
                { done(false, "Locked socket activated or interaction focus missing."); yield break; }
                GameEvents.RaiseBuildCompleted(RainbowPortableSpanSites.Blueprint);
                input.DebugPulseInteract();
                yield return null;
                yield return null;
                if (!sites.IsActivated(0))
                { done(false, "Unlocked socket did not activate through interaction."); yield break; }
                float until = Time.unscaledTime + 5f;
                bool deck = false;
                while (Time.unscaledTime < until)
                {
                    if (Physics.Raycast(target + Vector3.up * 4f, Vector3.down, out var hit, 8f, ~0,
                        QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<CraftBridgeContraption>() != null)
                    { deck = true; break; }
                    yield return null;
                }
                if (!deck) { done(false, "Deployed deck did not provide physical support."); yield break; }
                var before = PlayerProgressSave.Current;
                var loaded = PlayerProgressSave.Load();
                string id = sites.SiteClaimId(0);
                bool wasRestoring = PlayerProgressSave.ShouldRestoreSessionProgress;
                bool restored;
                PlayerProgressSave.BeginContinueSession();
                try { restored = SecretWonderRegistry.Ensure().RestoreSavedClaim(id); }
                finally { if (!wasRestoring) PlayerProgressSave.BeginFreshSession(); }
                if (ReferenceEquals(before, loaded) || loaded.claimedWonderIds == null || !loaded.claimedWonderIds.Contains(id) || !restored)
                { done(false, $"Socket claim reload failed: disk={loaded.claimedWonderIds?.Contains(id)}, restored={restored}."); yield break; }
                done(true, "Locked interaction rejected; unlock and interaction deployed a raycast-supported deck; claim survived isolated disk reload. Approach staged, scene reconstruction untested.");
            }
            finally { input.DebugClear(); }
        }
    }
}
#endif
