#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowCastleLandProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera,
            Action<bool, string> done)
        {
            var gate = UnityEngine.Object.FindAnyObjectByType<CastlePowerGate>();
            var registry = UnityEngine.Object.FindAnyObjectByType<SecretWonderRegistry>();
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null
                || input == null || camera == null || gate == null || registry == null)
            { done(false, "Isolated player, gate and registry required."); yield break; }
            if (gate.IsPowered || gate.HasPassed)
            { done(false, "Fresh unpowered gate required."); yield break; }
            // Stage the earned signal only. Movement and gate crossing use live input.
            registry.TryClaim(CastlePowerGate.PinwheelSignal);
            float deadline = Time.unscaledTime + 5f;
            while (!gate.IsOpen && Time.unscaledTime < deadline) yield return null;
            if (!gate.IsPowered || !gate.IsOpen)
            { done(false, "Claimed signal did not open gate."); yield break; }

            var points = new[] {
                new Vector3(10f,0,20.5f), new Vector3(4f,0,20.5f),
                new Vector3(-3.2f,0,22f), new Vector3(-6f,0,26f),
                new Vector3(-7f,0,30f), new Vector3(-7f,0,36f),
                new Vector3(-6f,0,38f), new Vector3(-3f,0,40f),
                new Vector3(-6.5f,0,42.5f), new Vector3(-6.5f,0,46f),
                new Vector3(-3.5f,0,46.8f), new Vector3(-1f,0,46.8f),
                new Vector3(0f,0,48.5f)
            };
            int waypoint = 0, samples = 0, supported = 0;
            float maxStep = 0f;
            var previous = motor.transform.position;
            deadline = Time.unscaledTime + 45f;
            try
            {
                while (waypoint < points.Length && Time.unscaledTime < deadline)
                {
                    var position = motor.transform.position;
                    var delta = Vector3.ProjectOnPlane(points[waypoint] - position, Vector3.up);
                    if (delta.magnitude < .75f) { waypoint++; continue; }
                    var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    var right = Vector3.Cross(Vector3.up, forward);
                    delta.Normalize();
                    input.DebugSetMove(new Vector2(Vector3.Dot(delta, right), Vector3.Dot(delta, forward)));
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    position = motor.transform.position;
                    maxStep = Mathf.Max(maxStep, Vector3.Distance(position, previous));
                    previous = position;
                    samples++;
                    if (motor.IsGrounded && motor.WalkableSupportUnderCapsuleForDiagnostics) supported++;
                }
            }
            finally { input.DebugClear(); }
            bool pass = waypoint == points.Length && gate.HasPassed && maxStep < 2f
                && samples > 0 && supported >= samples * .8f;
            done(pass, $"Castle land waypoints={waypoint}/{points.Length}, gate crossed={gate.HasPassed}, "
                + $"support={supported}/{samples}, max step={maxStep:F2}m. Signal staged; live motor steering.");
        }
    }
}
#endif
