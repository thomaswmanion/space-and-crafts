using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Safe land trials for the two field inventions beside the workshop.</summary>
    public sealed class RainbowFieldInventionTrials : MonoBehaviour
    {
        public const string LiftReward = "rainbow_windcloth_landing";
        public const string SpanReward = "rainbow_spring_span_crossing";
        private SplatMotor motor;
        private CharacterController motorController;
        private CraftPinwheelBoost lift;
        private CraftBridgeContraption span;
        private RainbowMaterialWorkshop workshop;
        private float nextLookup;
        private Vector3 liftGoal, spanGoal;
        private float boostedAt = -100f;
        private Collider landingSurface;
#if UNITY_EDITOR
        public string LastLandingSample { get; private set; } = "No boosted landing sample";
#endif
        private bool liftDone, spanStarted, spanMidpoint, spanDone;
        public bool Completed(int index) => index == 0 ? liftDone : spanDone;
        public Vector3 Target(int index) => index == 0 ? liftGoal : spanGoal;
        public static string Title(int index) => index == 0 ? "Windcloth Landing" : "Spring Span Crossing";

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowFieldInventionTrials") != null) return;
            var go = new GameObject("RainbowFieldInventionTrials");
            go.transform.SetParent(parent, true);
            go.AddComponent<RainbowFieldInventionTrials>().Build();
        }

        private void Build()
        {
            var registry = SecretWonderRegistry.Ensure();
            liftDone = registry.RestoreSavedClaim(LiftReward);
            spanDone = registry.RestoreSavedClaim(SpanReward);
            var liftBase = RainbowMaterialWorkshop.Ground(-508f, 17f);
            Physics.SyncTransforms();
            liftGoal = liftBase + new Vector3(0, 0f, 2.7f);
            if (Physics.Raycast(liftGoal + Vector3.up * 30f, Vector3.down, out var ground, 70f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                liftGoal.y = ground.point.y;
            // The platform sits above the local terrain even where the field slopes.
            liftGoal.y = Mathf.Max(liftGoal.y + 1.5f, liftBase.y + 1.8f);
            var spanBase = RainbowMaterialWorkshop.Ground(-533f, 17f);
            spanGoal = spanBase + Vector3.right * 3.3f + Vector3.up * .45f;
            Marker(liftGoal, "Boost onto the landing", new Color(.3f,.85f,.82f), true);
            Marker(spanGoal, "Cross the span to here", new Color(1f,.70f,.25f), false);
        }

        private void Marker(Vector3 position, string title, Color color, bool landing)
        {
            var root = new GameObject(title).transform;
            root.SetParent(transform, true);
            root.position = position;
            var shape = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shape.transform.SetParent(root, false);
            shape.transform.localPosition = Vector3.down * .16f;
            shape.transform.localScale = new Vector3(landing ? 2.8f : 1.3f, .16f, landing ? 2.8f : 1.3f);
            if (!landing) shape.GetComponent<Collider>().enabled = false;
            else landingSurface = shape.GetComponent<Collider>();
            var surface = RuntimeSurfaceMaterials.OpaqueTemplate;
            if (surface != null) shape.GetComponent<Renderer>().sharedMaterial = surface;
            if (landing)
            {
                for (int i = 0; i < 3; i++)
                {
                    float angle = i * Mathf.PI * 2f / 3f;
                    var leg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    leg.name = "Landing support";
                    leg.transform.SetParent(root, false);
                    leg.transform.localPosition = new Vector3(Mathf.Cos(angle)*.8f, -1.55f, Mathf.Sin(angle)*.8f);
                    leg.transform.localScale = new Vector3(.18f, 1.35f, .18f);
                    leg.GetComponent<Collider>().enabled = false;
                    if (surface != null) leg.GetComponent<Renderer>().sharedMaterial = surface;
                }
            }
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color); block.SetColor("_Color", color);
            shape.GetComponent<Renderer>().SetPropertyBlock(block);
            var label = new GameObject("Guide").transform;
            label.SetParent(root, false);
            label.localPosition = Vector3.up * 1.6f;
            var text = label.gameObject.AddComponent<TextMesh>();
            text.text = title;
            text.fontSize = 40; text.characterSize = .025f;
            text.anchor = TextAnchor.MiddleCenter; text.color = color;
            label.gameObject.AddComponent<TrialLabelFacing>();
        }

        private void OnBoost(SplatMotor who)
        {
            if (who == motor) boostedAt = Time.time;
        }

        private void Update()
        {
            if (motor == null)
            {
                motor = FindAnyObjectByType<SplatMotor>();
                if (motor != null) motorController = motor.GetComponent<CharacterController>();
            }
            if (motor == null || motorController == null) return;
            if (Time.unscaledTime >= nextLookup && (lift == null || span == null))
            {
                nextLookup = Time.unscaledTime + 1f;
                if (workshop == null) workshop = FindAnyObjectByType<RainbowMaterialWorkshop>();
                if (workshop != null)
                {
                    if (lift == null)
                    {
                        var obj = workshop.transform.Find("Windcloth Lift Field Invention");
                        if (obj != null) { lift = obj.GetComponent<CraftPinwheelBoost>(); if (lift != null) lift.Boosted += OnBoost; }
                    }
                    if (span == null)
                    {
                        var obj = workshop.transform.Find("Spring Span Field Invention");
                        if (obj != null) span = obj.GetComponent<CraftBridgeContraption>();
                    }
                }
            }
            var p = motor.transform.position;
            p.y = motorController.bounds.min.y;
            float boostAge = Time.time - boostedAt;
#if UNITY_EDITOR
            if (boostAge < 4f && Horizontal(p, liftGoal) < 2f)
                LastLandingSample = $"age={boostAge:F2}, feet={p.y:F2}, goal={liftGoal.y:F2}, grounded={motor.IsGrounded}, support={motor.GroundSupportPoint}";
#endif
            bool onLanding = motor.IsGrounded && landingSurface != null
                && Physics.Raycast(p + Vector3.up * .3f, Vector3.down, out var landingHit,
                    .8f, ~0, QueryTriggerInteraction.Ignore) && landingHit.collider == landingSurface;
            if (!liftDone && boostAge < 4f && onLanding && Horizontal(p, liftGoal) < 1.8f)
            {
                liftDone = true;
                SecretWonderRegistry.Ensure().TryClaim(LiftReward);
                GameplayFeedback.Toast("Windcloth landing reached!");
            }
            if (!spanDone && span != null && span.IsDeployed && motor.IsGrounded)
            {
                // Enter the west end, then reach the east end on the deployed deck.
                bool onDeck = Physics.Raycast(p + Vector3.up * .35f, Vector3.down, out var hit,
                    1.2f, ~0, QueryTriggerInteraction.Ignore) && hit.transform.IsChildOf(span.transform);
                float along = Vector3.Dot(p - span.transform.position, span.transform.forward);
                if (onDeck && along < -1.8f) { spanStarted = true; spanMidpoint = false; }
                if (onDeck && spanStarted && Mathf.Abs(along) < 1f) spanMidpoint = true;
                if (onDeck && spanMidpoint && along > 1.8f && Horizontal(p, spanGoal) < 1.5f)
                {
                    spanDone = true;
                    SecretWonderRegistry.Ensure().TryClaim(SpanReward);
                    GameplayFeedback.Toast("Spring Span crossing complete!");
                }
                if (Horizontal(p, span.transform.position) > 8f) spanStarted = spanMidpoint = false;
            }
        }

        private static float Horizontal(Vector3 a, Vector3 b)
            => new Vector2(a.x-b.x, a.z-b.z).magnitude;

        private void OnDestroy() { if (lift != null) lift.Boosted -= OnBoost; }
    }

    public sealed class TrialLabelFacing : MonoBehaviour
    {
        private Camera view;
        private void LateUpdate()
        {
            if (view == null) view = Camera.main;
            if (view == null) return;
            var delta = transform.position - view.transform.position;
            if (delta.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(delta);
        }
    }
}
