#if UNITY_EDITOR
using System;
using System.Reflection;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowHubGuideProbe
    {
        public static void Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); return; }
            var coach = UnityEngine.Object.FindAnyObjectByType<ArrivalObjectiveCoach>();
            var motor = UnityEngine.Object.FindAnyObjectByType<SplatMotor>();
            var board = UnityEngine.Object.FindAnyObjectByType<RainbowHubRouteBoard>();
            var refresh = typeof(ArrivalObjectiveCoach).GetMethod("RefreshHubWayfinder",
                BindingFlags.NonPublic | BindingFlags.Instance);
            if (coach == null || motor == null || board == null || refresh == null)
            { done(false, "Hub guide components missing."); return; }
            var controller = motor.GetComponent<CharacterController>();
            Vector3 original = motor.transform.position;
            bool enabled = controller != null && controller.enabled;
            try
            {
                PlayerProgressSave.RecordWorldComplete("RainbowWorld_Arrival");
                if (controller != null) controller.enabled = false;
                motor.transform.position = board.transform.position + Vector3.right * 30f;
                refresh.Invoke(coach, null);
                string far = coach.HubGuideTextForDiagnostics;
                motor.transform.position = board.transform.position + Vector3.right * 2f;
                refresh.Invoke(coach, null);
                string near = coach.HubGuideTextForDiagnostics;
                bool pass = far.Contains("Hub board") && far.Contains("Follow trail")
                    && near.Contains("Star-road board") && near.Contains("choose");
                done(pass, $"Far: {far}; near: {near}. Staged unlock and positions.");
            }
            finally
            {
                motor.transform.position = original;
                if (controller != null) controller.enabled = enabled;
            }
        }
    }
}
#endif
