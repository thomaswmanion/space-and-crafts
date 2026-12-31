using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Connects field invention use to short observations and saved discoveries.</summary>
    public static class RainbowFieldLearning
    {
        public const string LiftReward = "arrival_windcloth_observation";
        public const string SpanReward = "arrival_springspan_observation";

        public static void Attach(GameObject result, bool lift)
        {
            var observation = result.AddComponent<RainbowInventionObservation>();
            observation.Bind(lift ? result.GetComponent<CraftPinwheelBoost>() : null,
                lift ? null : result.GetComponent<CraftBridgeContraption>());
        }
    }

    public sealed class RainbowInventionObservation : MonoBehaviour
    {
        private CraftPinwheelBoost boost;
        private CraftBridgeContraption span;
        private SplatMotor rider;
        private SplatMotor motor;
        private CharacterController motorController;
        private Vector3 start;
        private bool finished;

        public void Bind(CraftPinwheelBoost lift, CraftBridgeContraption bridge)
        {
            boost = lift;
            span = bridge;
            if (boost != null) boost.Boosted += OnBoost;
            string id = boost != null ? RainbowFieldLearning.LiftReward : RainbowFieldLearning.SpanReward;
            finished = SecretWonderRegistry.Ensure().RestoreSavedClaim(id);
        }

        private void OnBoost(SplatMotor motor)
        {
            if (finished || motor == null) return;
            finished = true;
            if (SecretWonderRegistry.Ensure().TryClaim(RainbowFieldLearning.LiftReward))
                GameplayFeedback.Toast("Windcloth observation: broad fabric catches moving air and lifts you.");
        }

        private void Update()
        {
            if (finished || span == null || !span.IsDeployed) return;
            if (motor == null)
            {
                motor = FindAnyObjectByType<SplatMotor>();
                if (motor != null) motorController = motor.GetComponent<CharacterController>();
            }
            if (motor == null || motorController == null || !motor.IsGrounded) { rider = null; return; }
            var feet = motor.transform.position;
            feet.y = motorController.bounds.min.y;
            bool onSpan = Physics.Raycast(feet + Vector3.up * .2f, Vector3.down,
                out var hit, .8f, ~0, QueryTriggerInteraction.Ignore)
                && hit.transform.IsChildOf(span.transform);
            if (!onSpan) { rider = null; return; }
            if (rider != motor) { rider = motor; start = motor.transform.position; return; }
            if (Mathf.Abs(Vector3.Dot(motor.transform.position - start, span.transform.forward)) < 2.5f) return;
            finished = true;
            if (SecretWonderRegistry.Ensure().TryClaim(RainbowFieldLearning.SpanReward))
                GameplayFeedback.Toast("Span observation: the linked deck spreads your weight across the supports.");
        }

        private void OnDestroy()
        {
            if (boost != null) boost.Boosted -= OnBoost;
        }
    }
}
