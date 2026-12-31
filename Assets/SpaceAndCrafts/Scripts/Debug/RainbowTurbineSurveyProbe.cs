#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowTurbineSurveyProbe
    {
        public static IEnumerator Run(SplatMotor motor, Action<bool,string> done)
        {
            var survey = UnityEngine.Object.FindAnyObjectByType<RainbowTurbineSurvey>();
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || survey == null
                || survey.IsComplete || PlayerProgressSave.GetFieldQuestStage(RainbowTurbineSurvey.RewardId) != 0)
            { done(false, "Fresh isolated turbine survey required."); yield break; }

            for (int i = 0; i < 3; i++)
            {
                var unit = survey.transform.Find("Survey turbine " + (i + 1));
                if (unit == null || !Physics.Raycast(unit.position + Vector3.up * 5f, Vector3.down,
                    out var hit, 10f, SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                    || hit.normal.y < .65f || Mathf.Abs(hit.point.y - unit.position.y) > .3f)
                { done(false, "Turbine ground support failed at " + i); yield break; }
            }

            int[] order = { 2, 0, 1 };
            int[] masks = { 4, 5, 7 };
            for (int i = 0; i < order.Length; i++)
            {
                bool activated = survey.Activate(order[i]);
                bool duplicateRejected = !survey.Activate(order[i]);
                int saved = PlayerProgressSave.GetFieldQuestStage(RainbowTurbineSurvey.RewardId);
                if (!activated || !duplicateRejected || saved != masks[i] || survey.IsComplete != (i == 2))
                { done(false, "Turbine activation or saved mask failed at " + i + " · " + saved); yield break; }
                yield return null;
            }

            bool claim = SecretWonderRegistry.Ensure().HasClaimed(RainbowTurbineSurvey.RewardId);
            done(claim, "Turbines activated 3/1/2; masks 4/5/7, duplicates rejected, ground supported, claim=" + claim
                + ". Production activation called directly; water and launch input not tested.");
        }
    }
}
#endif
