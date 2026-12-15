using UnityEngine;

namespace SpaceAndCrafts.AI
{
    /// <summary>
    /// Gives transform-driven craft a physics body so trigger contacts work with
    /// Splat's CharacterController without making the craft physics-driven.
    /// </summary>
    internal static class KinematicTriggerBody
    {
        public static Rigidbody EnsureFor(Collider trigger)
        {
            if (trigger == null || !trigger.isTrigger)
            {
                return null;
            }

            var body = trigger.attachedRigidbody;
            if (body != null && body.transform != trigger.transform)
            {
                // A child trigger already participates in its parent's physics
                // body. Reuse it without changing a potentially authored,
                // physics-driven parent into a kinematic body.
                return body;
            }

            // During Awake a just-added body is not always exposed through
            // Collider.attachedRigidbody until the physics scene syncs.
            if (body == null) body = trigger.GetComponent<Rigidbody>();
            if (body == null) body = trigger.gameObject.AddComponent<Rigidbody>();

            if (body == null) return null;
            body.isKinematic = true;
            body.useGravity = false;
            body.detectCollisions = true;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            return body;
        }
    }
}
