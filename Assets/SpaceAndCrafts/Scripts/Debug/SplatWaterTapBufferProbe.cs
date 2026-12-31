#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class SplatWaterTapBufferProbe
    {
        public static IEnumerator Run(SplatInputReader input, SplatAbilityController abilities,
            Action<bool, string> finish)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || input == null || abilities == null
                || !abilities.isActiveAndEnabled || Time.timeScale <= 0f)
            {
                finish(false, "An active isolated player is required.");
                yield break;
            }

            try
            {
                input.DebugClear();
                yield return new WaitForSeconds(0.4f);
                int start = abilities.WaterShotsForDiagnostics;
                input.DebugPulseWaterGun();
                float deadline = Time.time + 1f;
                while (abilities.WaterShotsForDiagnostics == start && Time.time < deadline)
                    yield return null;
                if (abilities.WaterShotsForDiagnostics != start + 1)
                { finish(false, "Initial water tap did not fire once."); yield break; }

                input.DebugPulseWaterGun();
                deadline = Time.time + 1f;
                while (abilities.WaterShotsForDiagnostics == start + 1 && Time.time < deadline)
                    yield return null;
                if (abilities.WaterShotsForDiagnostics != start + 2)
                { finish(false, "Cooldown tap did not fire once."); yield break; }
                yield return new WaitForSeconds(0.65f);
                if (abilities.WaterShotsForDiagnostics != start + 2)
                { finish(false, "Released tap continued firing."); yield break; }

                input.DebugPulseWaterGun();
                deadline = Time.time + 1f;
                while (abilities.WaterShotsForDiagnostics == start + 2 && Time.time < deadline)
                    yield return null;
                if (abilities.WaterShotsForDiagnostics != start + 3)
                { finish(false, "Setup shot did not fire."); yield break; }

                input.DebugPulseWaterGun();
                // Let the production input and ability updates consume the tap.
                yield return null;
                yield return new WaitForEndOfFrame();
                if (abilities.WaterShotsForDiagnostics != start + 3)
                { finish(false, "Disable test missed the cooldown window."); yield break; }
                abilities.enabled = false;
                input.DebugClear();
                yield return null;
                abilities.enabled = true;
                yield return new WaitForSeconds(0.65f);
                bool cleared = abilities.WaterShotsForDiagnostics == start + 3;
                finish(cleared, cleared
                    ? "Buffered tap fired once after cooldown; release and disable cleared further fire."
                    : "Water fired after disabling the controller.");
            }
            finally
            {
                input.DebugClear();
                if (abilities != null) abilities.enabled = true;
            }
        }
    }
}
#endif
