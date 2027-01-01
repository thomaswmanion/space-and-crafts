#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowMaterialPropertiesProbe
    {
        public static IEnumerator Run(Action<bool, string> done)
        {
            if (!Application.isPlaying || !PersistentStoragePaths.IsEditorIsolatedSessionActive
                || SceneManager.GetActiveScene().name != "RainbowWorld_Arrival")
            {
                done(false, "Isolated Rainbow Play Mode required.");
                yield break;
            }
            yield return null;
            string fiber = RainbowMaterialWorkshop.Fiber, coil = RainbowMaterialWorkshop.Coil;
            string resin = RainbowMaterialWorkshop.Resin, iron = RainbowMaterialWorkshop.Iron;
            var combined = CraftMaterialProperties.Combine(fiber, coil);
            var baseTraits = CraftMaterialProperties.Get(fiber) | CraftMaterialProperties.Get(coil);
            bool union = CraftMaterialProperties.Has(combined, baseTraits | CraftMaterialTrait.SpringLatch);
            bool symmetric = combined == CraftMaterialProperties.Combine(coil, fiber);
            bool distinct = CraftMaterialProperties.Combine(resin, iron) != combined;
            bool unknown = CraftMaterialProperties.Get("missing_material") == CraftMaterialTrait.None
                && CraftMaterialProperties.Combine(fiber, "missing_material") == CraftMaterialTrait.None
                && CraftMaterialProperties.Combine(fiber, fiber) == CraftMaterialTrait.None;
            bool magnetic = CraftMaterialProperties.Has(CraftMaterialProperties.Combine(resin, iron),
                CraftMaterialTrait.MagneticLatch)
                && CraftMaterialProperties.Has(CraftMaterialProperties.Combine(fiber, RainbowMaterialWorkshop.Petal),
                    CraftMaterialTrait.LightGuide);
            bool labModes = CraftMaterialProperties.Has(RainbowMaterialBendLab.Evaluate(0), CraftMaterialTrait.SpringLatch)
                && CraftMaterialProperties.Has(RainbowMaterialBendLab.Evaluate(1), CraftMaterialTrait.MagneticLatch)
                && CraftMaterialProperties.Has(RainbowMaterialBendLab.Evaluate(2), CraftMaterialTrait.LightGuide);
            var lab = UnityEngine.Object.FindAnyObjectByType<RainbowMaterialBendLab>();
            bool fresh = lab != null && !lab.Completed;
            Vector3 target = lab != null ? lab.Target : Vector3.zero;
            bool finite = !float.IsNaN(target.x) && !float.IsInfinity(target.x)
                && !float.IsNaN(target.y) && !float.IsInfinity(target.y)
                && !float.IsNaN(target.z) && !float.IsInfinity(target.z);
            bool modelOk = union && symmetric && distinct && unknown && magnetic && labModes && fresh && finite;
            if (!modelOk)
            {
                done(false, $"Material model or lab readiness failed. Union={union}, symmetry={symmetric}, distinct={distinct}, "
                    + $"unknown={unknown}, interactions={magnetic}, modes={labModes}, fresh={fresh}, finite={finite}.");
                yield break;
            }
            var workshop = UnityEngine.Object.FindAnyObjectByType<RainbowMaterialWorkshop>();
            var inventory = UnityEngine.Object.FindAnyObjectByType<InventoryComponent>();
            if (workshop == null || inventory == null)
            {
                done(false, "Workshop or inventory missing.");
                yield break;
            }
            ProgressSaveBridge.Ensure();
            bool rejected = !lab.ReceiveWaterShot(lab.Target, Vector3.forward, 0f);
            string[] needed = { fiber, coil, resin, iron };
            foreach (string id in needed)
            {
                for (int i = 0; i < workshop.MaterialNodeCount && !inventory.Has(id); i++)
                {
                    var node = workshop.MaterialNode(i);
                    if (node.MaterialId == id) node.Interact(inventory.gameObject);
                }
                if (!inventory.Has(id)) { done(false, "Could not stage material " + id); yield break; }
            }
            bool responses = rejected;
            for (int mode = 0; mode < 3; mode++)
            {
                if (mode > 0) lab.Interact(inventory.gameObject);
                responses &= lab.SelectedMode == mode && lab.ReceiveWaterShot(lab.Target, Vector3.forward, 0f);
                responses &= !lab.ReceiveWaterShot(lab.Target, Vector3.forward, 0f);
                yield return new WaitForSeconds(1f);
                var position = lab.ResponsePositionForDiagnostics;
                if (mode == 0) responses &= position.y > 1.8f;
                if (mode == 1) responses &= position.x > .8f;
                if (mode == 2) responses &= lab.LightBeamActiveForDiagnostics
                    && Quaternion.Angle(lab.ResponseRotationForDiagnostics, Quaternion.identity) > 40f;
                float deadline = Time.realtimeSinceStartup + 6f;
                while (lab.IsRunning && Time.realtimeSinceStartup < deadline) yield return null;
                responses &= !lab.IsRunning && lab.MeasuredCount == mode + 1;
            }
            var save = PlayerProgressSave.Current;
            bool saved = save.claimedWonderIds != null && save.claimedWonderIds.Contains(RainbowMaterialBendLab.RewardId);
            done(responses && lab.Completed && saved,
                $"Material union={union}, symmetric={symmetric}, distinct={distinct}, unknown={unknown}, "
                + $"derived interactions={magnetic}, staged responses={responses}, complete={lab.Completed}, saved={saved}. "
                + "Gathering and water calls are staged; natural aiming and discovery remain untested.");
        }
    }
}
#endif
