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
    public static class RainbowMeasuredPortableProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera, Action<bool,string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null || camera == null)
            { done(false, "Isolated player required."); yield break; }
            var mixer = UnityEngine.Object.FindAnyObjectByType<RainbowMaterialMixer>();
            var workshop = UnityEngine.Object.FindAnyObjectByType<RainbowMaterialWorkshop>();
            var inventory = UnityEngine.Object.FindAnyObjectByType<InventoryComponent>();
            var kit = UnityEngine.Object.FindAnyObjectByType<RainbowPortableCraftKit>();
            var session = UnityEngine.Object.FindAnyObjectByType<LevelSession>();
            var controller = motor.GetComponent<CharacterController>();
            const string id = RainbowFieldPairInventions.SlingId;
            if (mixer == null || workshop == null || inventory == null || kit == null || session == null
                || controller == null || session.HasInvention(id))
            { done(false, "Fresh mixer, sling and player required."); yield break; }
            ProgressSaveBridge.Ensure();
            var original = motor.transform.position;
            try
            {
                bool locked = !mixer.TryAssembleMeasuredPortable(motor.gameObject, id);
                foreach (int index in new[] { 0, 2 })
                {
                    string material = RainbowMaterialMixer.MaterialId(index);
                    for (int n = 0; n < workshop.MaterialNodeCount && !inventory.Has(material); n++)
                    {
                        var node = workshop.MaterialNode(n);
                        if (node.MaterialId == material) node.Interact(inventory.gameObject);
                    }
                    if (!inventory.Has(material)) { done(false, "Material gathering failed."); yield break; }
                }
                for (int i = 0; i < 6 && mixer.SelectedIndex(0) != 0; i++) mixer.SelectNextMaterial(0);
                for (int i = 0; i < 6 && mixer.SelectedIndex(1) != 2; i++) mixer.SelectNextMaterial(1);
                if (mixer.SelectedIndex(0) != 0 || mixer.SelectedIndex(1) != 2)
                { done(false, "Fiber and Coil selection failed."); yield break; }
                if (!mixer.ReceiveWaterShot(mixer.transform.position, Vector3.forward, 0f))
                { done(false, "Water test rejected."); yield break; }
                float deadline = Time.realtimeSinceStartup + 12f;
                while (mixer.IsRunning && Time.realtimeSinceStartup < deadline) yield return null;
                // The presentation refreshes its selected design on a short interval.
                float displayDeadline = Time.realtimeSinceStartup + 3f;
                while (Time.realtimeSinceStartup < displayDeadline)
                {
                    bool ready = false;
                    foreach (var c in mixer.GetComponentsInChildren<RainbowMaterialMixerAssemblyControl>())
                        ready |= c.CanInteract && c.DisplayPrompt == "Assemble Elastic Sling";
                    if (ready) break;
                    yield return null;
                }
                RainbowMaterialMixerAssemblyControl assemble = null;
                foreach (var control in mixer.GetComponentsInChildren<RainbowMaterialMixerAssemblyControl>())
                    if (control.CanInteract && control.DisplayPrompt == "Assemble Elastic Sling") assemble = control;
                if (assemble != null && mixer.IsDiscovered) assemble.Interact(motor.gameObject);
                bool built = assemble != null && session.HasInvention(id);
                bool duplicate = !mixer.TryAssembleMeasuredPortable(motor.gameObject, id);
                var saved = PlayerProgressSave.Load();
                bool persisted = saved.unlockedInventionIds.Contains(id)
                    && saved.fieldAssembledInventionIds.Contains(id)
                    && PlayerProgressSave.GetFieldQuestStage(RainbowMaterialMixer.DiscoveryKey(0, 2)) > 0;
                if (!built || !session.HasInvention(id) || !RainbowPortableCraftKit.Supports(id))
                { done(false, "Measured sling did not unlock."); yield break; }
                var p = RainbowMaterialWorkshop.Ground(-490f, 65f);
                if (Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out var hit, 40f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) p.y = hit.point.y + .1f;
                controller.enabled = false; motor.transform.position = p; controller.enabled = true;
                motor.HardResetState(); Physics.SyncTransforms();
                int count = kit.PlacementCount;
                if (!kit.BeginPlacement(id)) { done(false, "Placement rejected."); yield break; }
                yield return null; yield return null;
                if (!kit.PreviewValid) { done(false, "Preview invalid."); yield break; }
                input.DebugPulseInteract();
                yield return null; yield return null;
                var record = PlayerProgressSave.Load().portableCrafts.FindLast(r => r != null && r.id == id);
                CraftPinwheelBoost boost = null;
                if (record != null)
                    foreach (var candidate in UnityEngine.Object.FindObjectsByType<CraftPinwheelBoost>())
                        if (candidate.InventionId == id && Vector3.Distance(candidate.transform.position, record.position) < .1f)
                            boost = candidate;
                if (boost == null || kit.PlacementCount != count + 1)
                { done(false, "Placement or saved record missing."); yield break; }
                bool launched = false;
                void OnBoost(SplatMotor m) { if (m == motor) launched = true; }
                boost.Boosted += OnBoost;
                try
                {
                    controller.enabled = false;
                    motor.transform.position = record.position - Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized * 3f + Vector3.up * .1f;
                    controller.enabled = true; motor.HardResetState(); Physics.SyncTransforms();
                    deadline = Time.time + 6f;
                    while (!launched && Time.time < deadline)
                    {
                        var dir = record.position - motor.transform.position; dir.y = 0f; dir.Normalize();
                        var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                        var right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
                        input.DebugSetMove(new Vector2(Vector3.Dot(dir, right), Vector3.Dot(dir, forward)));
                        yield return null;
                    }
                }
                finally { if (boost != null) boost.Boosted -= OnBoost; }
                done(locked && duplicate && persisted && launched,
                    $"Locked rejected={locked}, assembled={built}, duplicate rejected={duplicate}, disk unlock={persisted}, placed=True, launch={launched}. Inventory, selection and approach staged; full scene reload untested.");
            }
            finally
            {
                input.DebugClear();
                if (kit != null && kit.IsPlacing) kit.CancelPlacement();
                controller.enabled = false; motor.transform.position = original; controller.enabled = true;
                motor.HardResetState();
            }
        }
    }
}
#endif
