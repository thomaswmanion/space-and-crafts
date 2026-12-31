using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>An optional field request with two lasting ways to help Breezewick.</summary>
    public sealed class RainbowBreezewickQuest : MonoBehaviour
    {
        public const string Title = "Breezewick Crossing";
        public const string RewardId = "rainbow_breezewick_crossing";
        public const string LiftBlueprint = "rainbow_windcloth_lift";
        public const string SpanBlueprint = "rainbow_spring_span";
        public int Stage { get; private set; }
        public int Choice { get; private set; }
        public Interactable Request { get; private set; }
        public Interactable LiftChoice { get; private set; }
        public Interactable SpanChoice { get; private set; }
        public CraftPinwheelBoost Lift { get; private set; }
        public CraftBridgeContraption Span { get; private set; }
        public Vector3 Target => Stage == 0 ? Request.transform.position
            : Stage == 2 ? transform.position
            : Choice == 1 && Lift != null ? Lift.transform.position
            : Choice == 2 && Span != null ? Span.transform.position
            : transform.position + Vector3.back * 3f;

        private RainbowBreezewickPresentation presentation;
        private LevelSession session;
        private SplatMotor motor;
        private CharacterController controller;
        private SplatMotor rider;
        private Vector3 spanStart;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowBreezewickQuest") != null) return;
            var host = new GameObject("RainbowBreezewickQuest");
            host.transform.SetParent(parent, true);
            host.transform.position = RainbowMaterialWorkshop.Ground(-550f, 48f);
            host.AddComponent<RainbowBreezewickQuest>().Build();
        }

        private void Build()
        {
            session = FindAnyObjectByType<LevelSession>();
            bool claimed = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            if (PlayerProgressSave.ShouldRestoreSessionProgress)
            {
                Stage = Mathf.Clamp(PlayerProgressSave.GetFieldQuestStage(RewardId), 0, 2);
                Choice = Mathf.Clamp(PlayerProgressSave.GetFieldDialAngle(RewardId), 0, 2);
            }
            if (claimed) Stage = 2;
            presentation = RainbowBreezewickPresentation.Create(transform, transform.position);
            Request = MakeInteraction("Breezewick keeper", Vector3.zero, 0);
            LiftChoice = MakeInteraction("Windcloth Lift plan", new Vector3(-3, 0, -3), 1);
            SpanChoice = MakeInteraction("Spring Span plan", new Vector3(3, 0, -3), 2);
            if (Choice != 0) Deploy(true);
            Refresh();
        }

        private RainbowBreezewickInteract MakeInteraction(string title, Vector3 offset, int kind)
        {
            var go = new GameObject(title);
            go.transform.SetParent(transform, true);
            var p = transform.position + offset;
            go.transform.position = RainbowMaterialWorkshop.Ground(p.x, p.z);
            var sensor = go.AddComponent<SphereCollider>();
            sensor.isTrigger = true;
            sensor.center = Vector3.up * .8f;
            sensor.radius = 1.25f;
            KinematicTriggerBody.EnsureFor(sensor);
            if (kind != 0) MakePlanStand(go.transform, kind);
            var interaction = go.AddComponent<RainbowBreezewickInteract>();
            interaction.Bind(this, kind);
            return interaction;
        }

        private static void MakePlanStand(Transform parent, int kind)
        {
            Color color = kind == 1 ? new Color(.25f,.82f,.66f) : new Color(1f,.69f,.25f);
            RainbowMaterialWorkshop.Piece(parent, PrimitiveType.Cylinder, Vector3.up * .1f,
                new Vector3(1.1f,.12f,1.1f), new Color(.49f,.28f,.14f), null);
            RainbowMaterialWorkshop.Piece(parent, PrimitiveType.Cube, Vector3.up * .44f,
                new Vector3(.23f,.7f,.23f), new Color(.49f,.28f,.14f), null);
            RainbowMaterialWorkshop.Piece(parent, PrimitiveType.Cube, Vector3.up * .83f,
                new Vector3(1.15f,.16f,.8f), color, null);
            var sign = new GameObject("Plan label");
            sign.transform.SetParent(parent, false);
            sign.transform.localPosition = Vector3.up * 1.25f;
            var text = sign.AddComponent<TextMesh>();
            text.text = kind == 1 ? "Wind lift" : "Spring span";
            text.fontSize = 48;
            text.characterSize = .018f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = Color.white;
            sign.AddComponent<TrialLabelFacing>();
        }

        internal bool Available(int kind) => kind == 0 ? Stage == 0 : Stage == 1 && Choice == 0;
        internal string Prompt(int kind)
        {
            if (kind == 0) return "Ask the Breezewick keeper";
            return kind == 1 ? "Choose Windcloth Lift" : "Choose Spring Span";
        }

        internal void Interact(int kind)
        {
            if (!Available(kind)) return;
            ProgressSaveBridge.Ensure();
            if (kind == 0)
            {
                Stage = 1;
                PlayerProgressSave.RecordFieldDial(RewardId, Stage, Choice);
                GameplayFeedback.Toast("The keeper needs a crossing. Choose a wind lift or a spring span.");
            }
            else
            {
                if (session == null) session = FindAnyObjectByType<LevelSession>();
                string blueprint = kind == 1 ? LiftBlueprint : SpanBlueprint;
                if (session == null || !session.HasInvention(blueprint))
                {
                    GameplayFeedback.Toast("Craft the " + (kind == 1 ? "Windcloth Lift" : "Spring Span") + " blueprint first.");
                    return;
                }
                Choice = kind;
                PlayerProgressSave.RecordFieldDial(RewardId, Stage, Choice);
                Deploy(false);
                GameplayFeedback.Toast(kind == 1 ? "Try the lift to help the keeper." : "Walk across the new span to help the keeper.");
            }
            Refresh();
        }

        private void Deploy(bool immediate)
        {
            if (Choice == 1 && Lift == null)
            {
                var go = new GameObject("Breezewick wind lift");
                go.transform.SetParent(transform, true);
                var p = transform.position;
                go.transform.position = RainbowMaterialWorkshop.Ground(p.x, p.z + 9f);
                var trigger = go.AddComponent<SphereCollider>();
                trigger.isTrigger = true; trigger.radius = 1.35f; trigger.center = Vector3.up * .9f;
                Lift = go.AddComponent<CraftPinwheelBoost>();
                Lift.SetInventionId("rainbow_breezewick_lift");
                Lift.Boosted += OnBoost;
            }
            else if (Choice == 2 && Span == null)
            {
                var go = new GameObject("Breezewick spring span");
                go.SetActive(false);
                go.transform.SetParent(transform, true);
                var p = transform.position;
                var a = RainbowMaterialWorkshop.Ground(p.x + 8f, p.z + 5.25f);
                var b = RainbowMaterialWorkshop.Ground(p.x + 8f, p.z + 12.75f);
                Span = go.AddComponent<CraftBridgeContraption>();
                Span.SetInventionId("rainbow_breezewick_span");
                Span.ConfigureSpan(a + Vector3.up * .12f, b + Vector3.up * .12f);
                go.SetActive(true);
                Span.Deploy(immediate);
            }
        }

        private void OnBoost(SplatMotor boosted)
        {
            if (boosted != null && Choice == 1) Finish();
        }

        private void Update()
        {
            if (Stage != 1 || Choice != 2 || Span == null || !Span.IsDeployed) return;
            if (motor == null)
            {
                motor = FindAnyObjectByType<SplatMotor>();
                if (motor != null) controller = motor.GetComponent<CharacterController>();
            }
            if (motor == null || controller == null || !motor.IsGrounded) { rider = null; return; }
            var feet = motor.transform.position;
            feet.y = controller.bounds.min.y;
            bool supported = Physics.Raycast(feet + Vector3.up * .2f, Vector3.down, out var hit,
                .8f, ~0, QueryTriggerInteraction.Ignore) && hit.transform.IsChildOf(Span.transform);
            if (!supported) { rider = null; return; }
            if (rider != motor) { rider = motor; spanStart = motor.transform.position; return; }
            if (Mathf.Abs(Vector3.Dot(motor.transform.position - spanStart, Span.transform.forward)) >= 2.5f)
                Finish();
        }

        private void Finish()
        {
            if (Stage != 1) return;
            Stage = 2;
            ProgressSaveBridge.Ensure();
            PlayerProgressSave.RecordFieldDial(RewardId, Stage, Choice);
            SecretWonderRegistry.Ensure().TryClaim(RewardId);
            Refresh();
            GameplayFeedback.Toast(Choice == 1 ? "Breezewick has a working wind lift!" : "Breezewick has a sturdy spring span!");
        }

        private void Refresh()
        {
            if (presentation == null) return;
            if (Choice != 0) presentation.SetChoice(Choice == 1);
            presentation.SetRestored(Stage == 2);
        }

        private void OnDestroy()
        {
            if (Lift != null) Lift.Boosted -= OnBoost;
        }
    }

    public sealed class RainbowBreezewickInteract : Interactable
    {
        private RainbowBreezewickQuest owner;
        private int kind;
        internal void Bind(RainbowBreezewickQuest quest, int type) { owner = quest; kind = type; }
        public override bool CanInteract => base.CanInteract && owner != null && owner.Available(kind);
        public override string DisplayPrompt => owner != null ? owner.Prompt(kind) : "Interact";
        protected override void HandleInteract(GameObject interactor) => owner?.Interact(kind);
    }
}
