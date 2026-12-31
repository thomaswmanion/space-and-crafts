using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Land on a small platform using the crafted pressure jet.</summary>
    public sealed class RainbowPressureTrial : MonoBehaviour
    {
        public const string RewardId = "rainbow_pressure_jet_landing";
        private RainbowPressureJet jet;
        private SplatMotor motor;
        private CharacterController controller;
        private Collider landing;
        private GameObject platform;
        private bool complete;
        private float nextLookup;
        public bool IsComplete => complete;
        public Vector3 LandingPosition => platform != null ? platform.transform.position : Vector3.zero;
        public RainbowPressureJet Jet => jet;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowPressureTrial") != null) return;
            var root = new GameObject("RainbowPressureTrial");
            root.transform.SetParent(parent, true);
            root.AddComponent<RainbowPressureTrial>();
        }

        private void Start()
        {
            complete = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
        }

        private void BuildLanding()
        {
            Vector3 p = jet.transform.position + jet.LaunchDirection * 2.3f;
            if (!Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out var ground, 12f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) return;
            platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
            platform.name = "Pressure landing";
            platform.transform.SetParent(transform, true);
            platform.transform.position = ground.point + Vector3.up * .08f;
            platform.transform.rotation = Quaternion.LookRotation(jet.LaunchDirection);
            platform.transform.localScale = new Vector3(2.2f, .28f, 3.2f);
            landing = platform.GetComponent<Collider>();
            var template = RuntimeSurfaceMaterials.OpaqueTemplate;
            if (template != null) platform.GetComponent<Renderer>().sharedMaterial = template;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", new Color(.24f, .76f, .94f));
            properties.SetColor("_Color", new Color(.24f, .76f, .94f));
            platform.GetComponent<Renderer>().SetPropertyBlock(properties);
            var label = new GameObject("Pressure landing instruction");
            label.transform.SetParent(transform, true);
            label.transform.position = ground.point + Vector3.right * 1.6f + Vector3.up * 1.3f;
            var text = label.AddComponent<TextMesh>();
            text.text = "Stand behind and spray\nLand on the pad";
            text.fontSize = 40; text.characterSize = .025f;
            text.anchor = TextAnchor.MiddleCenter;
            text.color = new Color(1f, .85f, .4f);
            label.AddComponent<TrialLabelFacing>();
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextLookup)
            {
                nextLookup = Time.unscaledTime + .5f;
                if (jet == null)
                {
                    // The trial belongs to the workshop jet. Portable jets can
                    // be placed anywhere and must not move the trial.
                    foreach (var candidate in FindObjectsByType<RainbowPressureJet>())
                    {
                        var offset = candidate.transform.position - new Vector3(-502f, 0f, 40f);
                        offset.y = 0f;
                        if (offset.sqrMagnitude < 1f) { jet = candidate; break; }
                    }
                }
                if (motor == null)
                {
                    motor = FindAnyObjectByType<SplatMotor>();
                    if (motor != null) controller = motor.GetComponent<CharacterController>();
                }
                if (jet != null && platform == null) BuildLanding();
            }
            if (complete || motor == null || controller == null || jet == null || landing == null
                || !motor.IsGrounded || !motor.LastLandingFromCraftedLaunch
                || Time.time - motor.LastLandingTime > .35f
                || Time.time - jet.LastLaunchTimeForDiagnostics > 2.5f) return;
            var feet = controller.bounds.center;
            feet.y = controller.bounds.min.y + .2f;
            if (Physics.Raycast(feet, Vector3.down, out var hit, .5f, ~0,
                    QueryTriggerInteraction.Ignore) && hit.collider == landing)
            {
                complete = true;
                SecretWonderRegistry.Ensure().TryClaim(RewardId);
                GameplayFeedback.Toast("Pressure landing complete! Water pressure moved Splat forward.");
            }
        }

        private void OnDestroy()
        {
            if (platform != null) Destroy(platform);
        }
    }
}
