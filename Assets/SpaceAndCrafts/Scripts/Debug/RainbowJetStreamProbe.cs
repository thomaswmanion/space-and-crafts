#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowJetStreamProbe
    {
        public static IEnumerator Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); yield break; }
            var motor = UnityEngine.Object.FindAnyObjectByType<SplatMotor>();
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            if (motor == null || controller == null)
            { done(false, "Player missing."); yield break; }
            var root = new GameObject("Jet stream probe");
            root.transform.position = Vector3.up * 2000f;
            var jet = root.AddComponent<RainbowPressureJet>();
            var field = typeof(RainbowPressureJet).GetField("_stream", BindingFlags.Instance | BindingFlags.NonPublic);
            var stream = field?.GetValue(jet) as Transform[];
            var position = motor.transform.position;
            bool enabled = controller.enabled, motorEnabled = motor.enabled;
            try
            {
                if (stream == null || stream.Length != 5 || stream[0] == null)
                { done(false, "Jet stream pieces missing."); yield break; }
                motor.transform.position = root.transform.position;
                if (!jet.ReceiveWaterShot(root.transform.position, Vector3.forward, .8f))
                { done(false, "Jet rejected staged launch."); yield break; }
                motor.enabled = false;
                controller.enabled = false;
                yield return new WaitForSeconds(.18f);
                float first = stream[0].localScale.magnitude;
                float last = stream[4].localScale.magnitude;
                float moved = stream[0].localPosition.z;
                yield return new WaitForSeconds(.5f);
                bool hidden = !stream[0].parent.gameObject.activeSelf;
                done(first > last && moved > 1f && hidden,
                    $"First/last size={first:F3}/{last:F3}, forward={moved:F3}, hidden={hidden}. Staged launch; visual quality unreviewed.");
            }
            finally
            {
                if (motor != null) motor.transform.position = position;
                if (controller != null) controller.enabled = enabled;
                if (motor != null) { motor.HardResetState(); motor.enabled = motorEnabled; }
                UnityEngine.Object.Destroy(root);
                Physics.SyncTransforms();
            }
        }
    }
}
#endif
