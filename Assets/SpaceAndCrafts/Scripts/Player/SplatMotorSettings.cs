using UnityEngine;

namespace SpaceAndCrafts.Player
{
    [CreateAssetMenu(
        fileName = "SplatMotorSettings",
        menuName = "Space & Crafts/Player/Splat Motor Settings")]
    public sealed class SplatMotorSettings : ScriptableObject
    {
        [Header("Move")]
        public float MaxSpeed = 8.2f;
        public float Acceleration = 48f;
        public float Deceleration = 64f;
        [Range(1f, 3f)] public float TurnAroundBoost = 1.85f;
        public float AirControlPercent = 0.78f;
        public float TurnSpeedDegrees = 840f;
        [Tooltip("Airborne speed lost per second with the stick released.")]
        [Min(0f)] public float AirDriftDeceleration = 3.5f;
        [Tooltip("Airborne steering rate in degrees per second.")]
        [Min(0f)] public float AirSteeringDegrees = 260f;

        [Header("Jump")]
        public float JumpHeight = 2.55f;
        public float Gravity = -46f;
        public float JumpCutGravityMultiplier = 2.45f;
        [Range(0.3f, 1f)] public float ApexGravityMultiplier = 0.58f;
        public float ApexHangVelocityThreshold = 3.2f;
        [Range(1f, 1.5f)] public float ApexAirControlMultiplier = 1.18f;
        [Range(1f, 1.6f)] public float FallGravityMultiplier = 1.16f;
        public float CoyoteTime = 0.15f;
        public float JumpBufferTime = 0.15f;
        public float StompBounceHeight = 2.1f;
        [Range(1f, 1.8f)] public float StompBounceHoldMultiplier = 1.35f;
        [Range(0f, 1f)] public float GroundPoundPlanarCarry = 0.82f;
        [Range(0f, 1f)] public float GroundPoundLandingCarry = 0.65f;

        [Header("Ground")]
        public float GroundedStickForce = -5.5f;
        public float SlopeStickForce = -11f;
        public LayerMask GroundMask = 1 << 0;
    }
}
