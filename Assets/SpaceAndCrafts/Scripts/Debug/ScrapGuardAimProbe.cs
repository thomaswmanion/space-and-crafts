#if UNITY_EDITOR
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class ScrapGuardAimProbe
    {
        public static void Run(System.Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); return; }
            var start = Vector3.forward;
            var desired = Vector3.right;
            var tracked = ScrapButtonBoltGuard.UpdateTellAim(start, desired, .5f, .1f);
            var locked = ScrapButtonBoltGuard.UpdateTellAim(tracked, Vector3.left, .15f, .1f);
            var zero = ScrapButtonBoltGuard.UpdateTellAim(start, Vector3.zero, .5f, .1f);
            float angle = Vector3.Angle(start, tracked);
            bool pass = angle > 0f && angle <= 16.1f
                && Vector3.Angle(tracked, locked) < .01f
                && Vector3.Angle(start, zero) < .01f;
            done(pass, $"Early turn={angle:F2} degrees; final aim lock and missing-target hold checked. Helper-level test.");
        }
    }
}
#endif
