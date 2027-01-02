#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    // Run only in an isolated Editor save session with the Rainbow scene loaded.
    public sealed class StarloomSpringAcceptanceProbe : MonoBehaviour
    {
        private IEnumerator Start()
        {
            yield return Run((pass, detail) => Debug.Log("[StarloomProbe] " + (pass ? "PASS: " : "FAIL: ") + detail));
            Destroy(gameObject);
        }

        public static IEnumerator Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated save required."); yield break; }
            var quest = UnityEngine.Object.FindAnyObjectByType<RainbowExpanseDiscoveryQuest>();
            if (quest == null || quest.Progress != 0)
            { done(false, "Fresh Starloom quest required."); yield break; }

            var motor = UnityEngine.Object.FindAnyObjectByType<SplatMotor>();
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            if (motor == null || controller == null || !controller.enabled)
            { done(false, "Active player required."); yield break; }
            var originalPosition = motor.transform.position;
            var originalRotation = motor.transform.rotation;
            var host = new GameObject("Starloom probe jet");
            try
            {
                var jet = host.AddComponent<RainbowPressureJet>();
                jet.BindPortableRecord(new PortableCraftRecord());
                if (quest.TryActivateJet(jet))
                { done(false, "Jet accepted before valves."); yield break; }
                for (int i = 0; i < 3; i++)
                    if (!quest.Water(i) || quest.Water(i))
                    { done(false, "Valve or duplicate rejection failed at " + i); yield break; }
                if (quest.Progress != 3 || quest.IsComplete)
                { done(false, "Premature completion or missing valve."); yield break; }
                var target = quest.ReceiverPosition;
                host.transform.position = target + Vector3.right * 6f - Vector3.up * 1.1f;
                host.transform.rotation = Quaternion.LookRotation(Vector3.right);
                if (quest.TryActivateJet(jet))
                { done(false, "Backward jet accepted."); yield break; }
                host.transform.rotation = Quaternion.LookRotation(Vector3.left);
                controller.enabled = false;
                motor.transform.position = host.transform.position + Vector3.right * 2f;
                controller.enabled = true;
                motor.HardResetState();
                Physics.SyncTransforms();
                // ReceiveWaterShot launches the player and raises Launched synchronously.
                bool fired = jet.ReceiveWaterShot(jet.TargetPosition, Vector3.left, 0f);
                if (!fired || jet.LaunchCountForDiagnostics != 1 || !quest.IsComplete || quest.TryActivateJet(jet))
                { done(false, "Aimed portable jet event or duplicate rejection failed."); yield break; }
                var saved = PlayerProgressSave.Load();
                if (saved.claimedWonderIds == null || !saved.claimedWonderIds.Contains(RainbowExpanseDiscoveryQuest.RewardId))
                { done(false, "Reward absent from persisted save."); yield break; }
                done(true, "Three valves, aimed portable jet, duplicate rejection and saved reward passed. Placement input and scene reload not exercised.");
            }
            finally
            {
                if (controller != null && motor != null)
                {
                    controller.enabled = false;
                    motor.transform.SetPositionAndRotation(originalPosition, originalRotation);
                    controller.enabled = true;
                    motor.HardResetState();
                    Physics.SyncTransforms();
                }
                UnityEngine.Object.Destroy(host);
            }
        }
    }
}
#endif
