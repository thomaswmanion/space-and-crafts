#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.Debugging
{
    // Run only in an isolated Editor save session with the Rainbow scene loaded.
    public sealed class StarloomSpringAcceptanceProbe : MonoBehaviour
    {
        private IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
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
            var camera = Camera.main;
            if (camera == null) { done(false, "Main camera required."); yield break; }
            var cameraRotation = camera.transform.rotation;
            var kit = UnityEngine.Object.FindAnyObjectByType<RainbowPortableCraftKit>();
            if (kit == null) { done(false, "Portable kit required."); yield break; }
            PortableCraftRecord placed = null, restored = null;
            GameObject host = null;
            int originalCount = kit.PlacementCount;
            bool reload = false;
            string sceneName = SceneManager.GetActiveScene().name;
            Vector3 savedPosition = Vector3.zero;
            try
            {
                var target = quest.ReceiverPosition;
                GameEvents.RaiseBuildCompleted(RainbowFieldPairInventions.JetId);
                controller.enabled = false;
                motor.transform.position = target + Vector3.right * 9.5f - Vector3.up * 1.1f;
                motor.transform.rotation = Quaternion.LookRotation(Vector3.left);
                controller.enabled = true;
                motor.HardResetState();
                camera.transform.rotation = Quaternion.LookRotation(Vector3.left);
                Physics.SyncTransforms();
                int before = kit.PlacementCount;
                if (!kit.BeginPlacement(RainbowFieldPairInventions.JetId) || !kit.PreviewValid
                    || !kit.ConfirmPlacement() || kit.PlacementCount != before + 1)
                { done(false, "Production jet placement rejected: " + kit.PlacementHint); yield break; }
                var placementSave = PlayerProgressSave.Load();
                placed = placementSave.portableCrafts?.Find(r => r != null && r.id == RainbowFieldPairInventions.JetId);
                if (placed == null) { done(false, "Placed jet missing from disk."); yield break; }
                host = kit.PlacementObjectAt(kit.PlacementCount - 1);
                var jet = host != null ? host.GetComponent<RainbowPressureJet>() : null;
                if (jet == null || !jet.IsPortable)
                { done(false, "Managed portable jet missing."); yield break; }
                if (quest.TryActivateJet(jet))
                { done(false, "Jet accepted before valves."); yield break; }
                for (int i = 0; i < 3; i++)
                    if (!quest.Water(i) || quest.Water(i))
                    { done(false, "Valve or duplicate rejection failed at " + i); yield break; }
                if (quest.Progress != 3 || quest.IsComplete)
                { done(false, "Premature completion or missing valve."); yield break; }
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
                var savedJet = saved.portableCrafts?.Find(r => r != null && r.id == RainbowFieldPairInventions.JetId);
                if (savedJet == null)
                { done(false, "Portable jet absent from disk."); yield break; }
                savedPosition = savedJet.position;
                reload = true;
            }
            finally
            {
                if (kit != null && kit.IsPlacing) kit.CancelPlacement();
                if (camera != null) camera.transform.rotation = cameraRotation;
                if (controller != null && motor != null)
                {
                    controller.enabled = false;
                    motor.transform.SetPositionAndRotation(originalPosition, originalRotation);
                    controller.enabled = true;
                    motor.HardResetState();
                    Physics.SyncTransforms();
                }
                if (!reload && kit != null && kit.PlacementCount > originalCount)
                    kit.RemoveLastPlacement();
            }

            // The host survives the scene change. Continue mode restores the
            // isolated save through the normal scene initialization path.
            if (!reload) yield break;
            PlayerProgressSave.BeginContinueSession();
            PlayerProgressSave.Load();
            SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (SceneManager.GetActiveScene().name != sceneName) continue;
                quest = UnityEngine.Object.FindAnyObjectByType<RainbowExpanseDiscoveryQuest>();
                kit = UnityEngine.Object.FindAnyObjectByType<RainbowPortableCraftKit>();
                if (quest == null || !quest.IsComplete || kit == null) continue;
                for (int i = 0; i < kit.PlacementCount; i++)
                {
                    var obj = kit.PlacementObjectAt(i);
                    if (kit.PlacementIdAt(i) == RainbowFieldPairInventions.JetId
                        && obj != null && obj.GetComponent<RainbowPressureJet>() != null
                        && Vector3.Distance(obj.transform.position, savedPosition) < .05f)
                    {
                        done(true, "Valves, managed jet launch, saved reward and scene-reloaded jet and discovery passed. Production placement preview and confirmation passed; mixer crafting and keyboard input are staged.");
                        yield break;
                    }
                }
            }
            done(false, "Scene reload did not restore the Starloom reward and placed jet.");
        }
    }
}
#endif
