#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RibbonBridgeLandingProbe
    {
        // Call after a Ribbon Bridge has been deployed on supported ground.
        public static IEnumerator Run(CraftBridgeContraption bridge, SplatMotor motor,
            SplatInputReader input, Camera camera, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || bridge == null ||
                !bridge.IsDeployed || motor == null || input == null || camera == null)
            { done(false, "Isolated session, deployed bridge and player required."); yield break; }
            var controller = motor.GetComponent<CharacterController>();
            var planks = bridge.GetComponentsInChildren<BoxCollider>();
            BoxCollider first = null, middle = null, last = null;
            foreach (var plank in planks)
            {
                if (plank.name != "PlankDeck") continue;
                float z = bridge.transform.InverseTransformPoint(plank.bounds.center).z;
                if (first == null || z < bridge.transform.InverseTransformPoint(first.bounds.center).z) first = plank;
                if (last == null || z > bridge.transform.InverseTransformPoint(last.bounds.center).z) last = plank;
                if (middle == null || Mathf.Abs(z) < Mathf.Abs(bridge.transform.InverseTransformPoint(middle.bounds.center).z)) middle = plank;
            }
            if (controller == null || first == null || middle == null || last == null || first == last)
            { done(false, "Missing deployed plank colliders or controller."); yield break; }
            float centerWidth = middle.transform.lossyScale.x;
            float firstWidth = first.transform.lossyScale.x;
            float lastWidth = last.transform.lossyScale.x;
            bool EdgeSupported(BoxCollider plank)
            {
                var t = plank.transform;
                var point = t.TransformPoint(new Vector3(.47f, .5f, 0f));
                return plank.Raycast(new Ray(point + t.up * 2f, -t.up), out _, 3f);
            }
            if (firstWidth < centerWidth * 1.18f || lastWidth < centerWidth * 1.18f ||
                !EdgeSupported(first) || !EdgeSupported(last))
            { done(false, $"Landing flare failed: widths {firstWidth:F2}/{centerWidth:F2}/{lastWidth:F2}."); yield break; }
            var start = last.transform.TransformPoint(new Vector3(.43f, .5f, 0f));
            // Stop before the first plank, which overlaps the authored Pinwheel updraft.
            var goal = first.bounds.center + bridge.transform.forward * (first.transform.lossyScale.z / 1.22f);
            int oldRate = Time.captureFramerate;
            Time.captureFramerate = 30;
            try
            {
                controller.enabled = false;
                motor.transform.position = start + Vector3.up * .12f;
                controller.enabled = true;
                motor.HardResetState();
                Physics.SyncTransforms();
                yield return null;
                float deadline = Time.time + 10f;
                while (Time.time < deadline)
                {
                    var p = motor.transform.position;
                    var delta = Vector3.ProjectOnPlane(goal - p, Vector3.up);
                    if (delta.magnitude < .65f && motor.IsGrounded)
                    { done(true, $"Flared widths {firstWidth:F2}/{centerWidth:F2}/{lastWidth:F2}; edge raycasts and staged motor crossing passed."); yield break; }
                    if (p.y < Mathf.Min(start.y, goal.y) - 3f) break;
                    var dir = delta.normalized;
                    var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    input.DebugSetMove(new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, forward)), Vector3.Dot(dir, forward)));
                    yield return null;
                }
                done(false, $"Staged bridge crossing stalled at {motor.transform.position:F2}, goal={goal:F2}.");
            }
            finally { input.DebugClear(); Time.captureFramerate = oldRate; }
        }
    }
}
#endif
