#if UNITY_EDITOR
using System.Reflection;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Checks runtime contact geometry and bounded reuse in an isolated scene.</summary>
    public static class SplatContactFeedbackProbe
    {
        public static bool Run(SplatMotor motor, out string report)
        {
            report = "Missing motor or walkable support.";
            if (motor == null) return false;
            var controller = motor.GetComponent<CharacterController>();
            var feet = controller != null ? controller.bounds.min.y : motor.transform.position.y;
            var origin = new Vector3(motor.transform.position.x, feet + .35f, motor.transform.position.z);
            if (!Physics.Raycast(origin, Vector3.down, out var hit, 1.5f,
                    motor.GroundSupportMask, QueryTriggerInteraction.Ignore)) return false;

            // A separate host prevents the check from disturbing the player's live pool.
            var host = new GameObject("~ContactFeedbackProbe");
            var feedback = host.AddComponent<SplatContactFeedback>();
            try
            {
                var poolField = typeof(SplatContactFeedback).GetField("_pool", BindingFlags.Instance | BindingFlags.NonPublic);
                var pool = poolField?.GetValue(feedback) as System.Array;
                if (pool == null || pool.Length == 0) { report = "Contact pool unavailable."; return false; }
                feedback.Landing(hit.point, hit.normal, 1f, true);
                var first = pool.GetValue(0);
                if (first == null) { report = "Landing did not create a ripple."; return false; }
                var rootField = first.GetType().GetField("Root");
                var root = rootField?.GetValue(first) as GameObject;
                var renderer = root != null ? root.GetComponent<MeshRenderer>() : null;
                var mesh = root != null ? root.GetComponent<MeshFilter>()?.sharedMesh : null;
                var aligned = root != null && Vector3.Dot(root.transform.up, hit.normal) > .99f;
                var visible = root != null && root.activeSelf && renderer != null
                    && renderer.sharedMaterial != null && renderer.sharedMaterial.shader.isSupported
                    && mesh != null && mesh.vertexCount > 0;
                var colors = mesh != null ? mesh.colors : null;
                var feathered = colors != null && colors.Length >= 3
                    && colors.Length % 3 == 0 && colors[1].a > colors[0].a
                    && colors[1].a > colors[2].a;
                feedback.Water(hit.point, hit.normal);
                feedback.AbilityPulse(motor, false);
                feedback.AbilityPulse(motor, true);
                var abilityCount = 0;
                for (var i = 0; i < pool.Length; i++) if (pool.GetValue(i) != null) abilityCount++;
                for (var i = 0; i < pool.Length; i++) feedback.Water(hit.point, hit.normal);
                var reused = ReferenceEquals(first, pool.GetValue(0));
                report = $"contactMesh={visible}, feathered={feathered}, surfaceAligned={aligned}, activeSlotsAfterAbilities={abilityCount}, boundedReuse={reused}.";
                return visible && feathered && aligned && abilityCount >= 4 && reused;
            }
            finally
            {
                Object.Destroy(host);
            }
        }
    }
}
#endif
