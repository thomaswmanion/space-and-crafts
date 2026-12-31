using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Optional field experiment for a player-placed pressure jet near the hub.</summary>
    public sealed class RainbowHubJetExperiment : MonoBehaviour
    {
        public const string RewardId = "rainbow_hub_jet_landing";
        private const float LandingRadius = 2.4f;
        public bool IsComplete { get; private set; }
        public bool HasLanding => landing != null;
        public Vector3 LandingPosition { get; private set; }
        private RainbowPressureJet jet;
        private SplatMotor motor;
        private GameObject landing;
        private float nextLookup;

        private void OnEnable() => RainbowPressureJet.Launched += OnJetLaunched;
        private void OnDisable() => RainbowPressureJet.Launched -= OnJetLaunched;

        private bool IsHubJet(RainbowPressureJet candidate)
        {
            if (candidate == null || !candidate.IsPortable) return false;
            var p = candidate.transform.position;
            return p.x >= -115f && p.x <= -65f && p.z >= -8f && p.z <= 65f;
        }

        private void OnJetLaunched(RainbowPressureJet candidate)
        {
            // A newly fired portable jet takes precedence over an earlier placement.
            if (IsComplete || !IsHubJet(candidate) || candidate == jet || !TryLanding(candidate, out var point)) return;
            if (landing != null) Destroy(landing);
            jet = candidate;
            ShowLanding(point);
        }

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowHubJetExperiment") != null) return;
            var root = new GameObject("RainbowHubJetExperiment");
            root.transform.SetParent(parent, true);
            root.AddComponent<RainbowHubJetExperiment>();
        }

        private void Start()
        {
            RainbowHubJetSign.Create(transform);
            IsComplete = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            motor = FindAnyObjectByType<SplatMotor>();
        }

        private bool TryLanding(RainbowPressureJet candidate, out Vector3 point)
        {
            // Match the jet's short ballistic arc on level ground.
            point = candidate.transform.position + candidate.LaunchDirection * 3f;
            if (!Physics.Raycast(point + Vector3.up * 3f, Vector3.down, out var hit, 7f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                || hit.normal.y < .85f) return false;
            point = hit.point;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                var sample = point + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * LandingRadius;
                if (!Physics.Raycast(sample + Vector3.up * 2f, Vector3.down, out var h, 4f,
                        SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                    || h.normal.y < .8f || Mathf.Abs(h.point.y - point.y) > .8f) return false;
            }
            return true;
        }

        private void ShowLanding(Vector3 point)
        {
            LandingPosition = point;
            landing = new GameObject("Pressure landing circle");
            landing.transform.SetParent(transform, true);
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                var piece = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                piece.transform.SetParent(landing.transform, true);
                piece.transform.position = point + new Vector3(Mathf.Cos(a) * LandingRadius, .08f, Mathf.Sin(a) * LandingRadius);
                piece.transform.localScale = new Vector3(.38f, .10f, .38f);
                piece.GetComponent<Collider>().enabled = false;
                var block = new MaterialPropertyBlock();
                var renderer = piece.GetComponent<Renderer>();
                if (RuntimeSurfaceMaterials.OpaqueTemplate != null)
                    renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
                block.SetColor("_BaseColor", new Color(1f, .75f, .22f));
                block.SetColor("_Color", new Color(1f, .75f, .22f));
                renderer.SetPropertyBlock(block);
            }
            GameplayFeedback.Toast("Pressure experiment · Spray your jet and land inside the gold circle.");
        }

        private void Update()
        {
            if (IsComplete) return;
            if (Time.unscaledTime >= nextLookup)
            {
                nextLookup = Time.unscaledTime + .5f;
                if (motor == null) motor = FindAnyObjectByType<SplatMotor>();
                if (jet == null)
                {
                    if (landing != null) Destroy(landing);
                    foreach (var candidate in FindObjectsByType<RainbowPressureJet>())
                    {
                        if (!IsHubJet(candidate)) continue;
                        if (!TryLanding(candidate, out var point)) continue;
                        jet = candidate;
                        ShowLanding(point);
                        break;
                    }
                }
            }
            if (motor == null || jet == null || landing == null || !motor.IsGrounded
                || !motor.LastLandingFromCraftedLaunch || Time.time - motor.LastLandingTime > .35f
                || Time.time - jet.LastLaunchTimeForDiagnostics > 2.5f) return;
            var offset = motor.LastLandingPosition - LandingPosition;
            if (new Vector2(offset.x, offset.z).sqrMagnitude > LandingRadius * LandingRadius || Mathf.Abs(offset.y) > 2f) return;
            IsComplete = true;
            SecretWonderRegistry.Ensure().TryClaim(RewardId);
            GameplayFeedback.Toast("Experiment complete! Water pressure pushed you toward the landing circle.");
        }
    }
}
