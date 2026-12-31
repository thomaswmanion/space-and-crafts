#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>Stages gravity-driven stomps after the yard is entered on foot.</summary>
    public static class GulchSalvageAcceptanceProbe
    {
        public static IEnumerator Clear(GulchSalvageEncounter yard, SplatMotor motor, Action<string> fail)
        {
            var controller = motor.GetComponent<CharacterController>();
            if (controller == null) { fail("Character controller missing."); yield break; }
            for (int i = 0; i < 3; i++)
            {
                var enemy = yard.EnemyForDiagnostics(i);
                if (enemy == null) { fail("Squad member missing: " + i); yield break; }
                var collider = enemy.GetComponent<Collider>();
                if (collider == null) { fail("Squad collider missing: " + i); yield break; }
                using (new IsolateTarget(enemy))
                {
                var bounds = collider.bounds;
                var rootToFeet = motor.transform.position.y - controller.bounds.min.y;
                if (!Physics.Raycast(bounds.center + Vector3.up * 5f, Vector3.down, out var ground, 12f,
                        motor.GroundSupportMask, QueryTriggerInteraction.Ignore))
                { fail("No supported staging ground for squad member " + i); yield break; }
                // Establish a grounded motor state before the fall, so the
                // production motor opens a fresh airborne stomp sequence.
                collider.enabled = false;
                Place(motor, controller, ground.point + Vector3.up * (rootToFeet + .08f));
                float settle = Time.unscaledTime + 5f;
                yield return null;
                while (!motor.IsGrounded && Time.unscaledTime < settle) yield return null;
                if (!motor.IsGrounded) { collider.enabled = true; fail("Staging ground did not settle: " + i); yield break; }
                // Staging changes the starting position only. The production
                // motor falls and the enemy's normal contact handler resolves it.
                Place(motor, controller, new Vector3(bounds.center.x, bounds.max.y + 1.6f + rootToFeet, bounds.center.z));
                collider.enabled = true;
                float deadline = Time.unscaledTime + 8f;
                while (yard.EnemyForDiagnostics(i) != null && Time.unscaledTime < deadline)
                {
                    if (i == 0 && enemy.GetComponent<SpaceAndCrafts.AI.ScrapMite>()?.IsDefeated == true
                        || i == 1 && enemy.GetComponent<SpaceAndCrafts.AI.ScrapButtonBoltGuard>()?.IsDefeated == true
                        || i == 2 && enemy.GetComponent<SpaceAndCrafts.AI.ScrapSpitter>()?.IsDefeatedForDiagnostics == true) break;
                    yield return null;
                }
                if (Time.unscaledTime >= deadline)
                { fail($"Gravity stomp failed on squad member {i}: player={motor.transform.position}, target={enemy.transform.position}, grounded={motor.IsGrounded}, vy={motor.VerticalVelocity:F2}, collider={collider.enabled}."); yield break; }
                }
            }
            float clearDeadline = Time.unscaledTime + 5f;
            while (yard.Stage != 2 && Time.unscaledTime < clearDeadline) yield return null;
            if (yard.Stage != 2) fail("Yard clear did not register.");
        }

        private static void Place(SplatMotor motor, CharacterController controller, Vector3 position)
        {
            controller.enabled = false;
            motor.transform.position = position;
            motor.HardResetState();
            Physics.SyncTransforms();
            controller.enabled = true;
        }

        // The staged contact test isolates one target from other attackers.
        // Disabled behaviours still receive trigger callbacks in Unity.
        private sealed class IsolateTarget : IDisposable
        {
            private readonly List<Behaviour> behaviours = new();
            private readonly List<Collider> colliders = new();
            public IsolateTarget(GameObject target)
            {
                foreach (var ai in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                {
                    if (ai is not IWaterReactiveCraft || !ai.enabled) continue;
                    behaviours.Add(ai);
                    ai.enabled = false;
                    if (ai.gameObject == target) continue;
                    foreach (var collider in ai.GetComponentsInChildren<Collider>())
                        if (collider.enabled) { colliders.Add(collider); collider.enabled = false; }
                }
            }
            public void Dispose()
            {
                foreach (var collider in colliders) if (collider != null) collider.enabled = true;
                foreach (var behaviour in behaviours) if (behaviour != null) behaviour.enabled = true;
            }
        }
    }
}
#endif
