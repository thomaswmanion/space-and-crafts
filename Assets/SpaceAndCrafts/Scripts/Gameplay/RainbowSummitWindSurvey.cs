using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Test portable inventions at three independent summit survey stations.</summary>
    public sealed class RainbowSummitWindSurvey : MonoBehaviour
    {
        public const string RewardId = "rainbow_summit_wind_survey";
        public const string Title = "Summit Wind Survey";
        public const int StationCount = 3;
        private static readonly Vector2[] Sites =
        {
            new(-1058f, 207f), new(-1020f, 224f), new(-980f, 207f)
        };
        private static readonly string[] Names = { "Sheltered vane", "Crest vane", "Leeward vane" };
        private static readonly string[] Notes =
        {
            "The sheltered side loses wind. Compare how far the cloth lifts.",
            "The crest catches stronger wind. Compare lift with a supported span.",
            "The leeward side catches less wind. A span carries weight across its supports."
        };
        private readonly bool[] measured = new bool[StationCount];
        private readonly Transform[] stations = new Transform[StationCount];
        private Material surface;
        private SplatMotor motor;
        private CharacterController controller;
        private RainbowPortableCraftKit kit;
        private CraftBridgeContraption ridingSpan;
        private Vector3 spanStart;
        private float lastDeckTime = -100f;
        private readonly float[] useTime = { -100f, -100f, -100f };
        private readonly bool[] usedLift = new bool[StationCount];
        private float nextScan;
        public int Progress { get; private set; }
        public bool IsComplete => Progress == StationCount;
        public Transform TargetTransform
        {
            get
            {
                for (int i = 0; i < StationCount; i++)
                    if (!measured[i] && stations[i] != null) return stations[i];
                return stations[0];
            }
        }
        public Vector3 Target
        {
            get
            {
                for (int i = 0; i < StationCount; i++)
                    if (!measured[i]) return StationPosition(i);
                return StationPosition(0);
            }
        }

        public Vector3 StationPosition(int index)
        {
            var p = Sites[Mathf.Clamp(index, 0, StationCount - 1)];
            return new Vector3(p.x, RainbowExpanseTerrain.HeightAt(p.x, p.y), p.y);
        }

        public bool IsMeasured(int index) => index >= 0 && index < StationCount && measured[index];

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowSummitWindSurvey") != null) return;
            var host = new GameObject("RainbowSummitWindSurvey");
            host.transform.SetParent(parent, true);
            host.AddComponent<RainbowSummitWindSurvey>().Build();
        }

        private void Build()
        {
            var template = RuntimeSurfaceMaterials.OpaqueTemplate;
            if (template != null) surface = new Material(template) { name = "Summit survey pigments" };
            bool claimed = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            int mask = claimed ? 7 : PlayerProgressSave.ShouldRestoreSessionProgress
                ? PlayerProgressSave.GetFieldQuestStage(RewardId) : 0;
            int liftMask = PlayerProgressSave.ShouldRestoreSessionProgress
                ? PlayerProgressSave.GetFieldQuestStage(RewardId + "_lift") : 0;
            for (int i = 0; i < StationCount; i++)
            {
                measured[i] = (mask & (1 << i)) != 0;
                if (measured[i]) Progress++;
                var station = new GameObject(Names[i]);
                stations[i] = station.transform;
                station.transform.SetParent(transform, true);
                station.transform.position = StationPosition(i);
                RainbowSummitWindSurveyVisual.BuildStation(station.transform, i, surface);
                Vector3 next = StationPosition((i + 1) % StationCount);
                RainbowSummitWindSurveyVisual.BuildGroundCues(station.transform, next, surface);
                RainbowSummitWindSurveyVisual.SetMeasured(station.transform, measured[i]);
                if (measured[i]) RainbowSummitWindSurveyVisual.SetResult(station.transform, (liftMask & (1 << i)) != 0);
                var collider = station.AddComponent<SphereCollider>();
                collider.isTrigger = true;
                collider.center = Vector3.up * .8f;
                collider.radius = 1.4f;
                var interact = station.AddComponent<SummitWindSurveyStation>();
                interact.Owner = this;
                interact.Index = i;
            }
        }

        private void ReleaseSpanAfterGrace()
        {
            // CharacterController grounding can flicker across adjacent planks.
            // Preserve the start of a crossing through brief seam contacts.
            if (Time.time - lastDeckTime > .4f) ridingSpan = null;
        }

        private void Update()
        {
            if (IsComplete) return;
            if (motor == null)
            {
                motor = FindAnyObjectByType<SplatMotor>();
                if (motor != null) controller = motor.GetComponent<CharacterController>();
            }
            if (kit == null) kit = FindAnyObjectByType<RainbowPortableCraftKit>();
            if (motor == null || kit == null) return;
            // Observe the actual launch event and the actual grounded deck crossing.
            // A placed but unused invention cannot produce a reading.
            if (Time.time >= nextScan)
            {
                nextScan = Time.time + .15f;
                for (int i = 0; i < kit.ManagedCount; i++)
                {
                    var placed = kit.PlacementObjectAt(i);
                    var lift = placed != null ? placed.GetComponent<CraftPinwheelBoost>() : null;
                    if (lift != null && lift.WasBoostedRecentlyBy(motor))
                        RecordUse(lift.transform.position, true);
                }
            }
            if (controller == null || !motor.IsGrounded)
            {
                ReleaseSpanAfterGrace();
                return;
            }
            Vector3 feet = motor.transform.position;
            feet.y = controller.bounds.min.y;
            if (!Physics.Raycast(feet + Vector3.up * .2f, Vector3.down, out var hit, .8f,
                ~0, QueryTriggerInteraction.Ignore))
            {
                ReleaseSpanAfterGrace();
                return;
            }
            var span = hit.collider.GetComponentInParent<CraftBridgeContraption>();
            if (span == null || !span.IsDeployed || !kit.OwnsPlacement(span.transform))
            {
                ReleaseSpanAfterGrace();
                return;
            }
            lastDeckTime = Time.time;
            if (ridingSpan != span) { ridingSpan = span; spanStart = motor.transform.position; return; }
            if (Mathf.Abs(Vector3.Dot(motor.transform.position - spanStart, span.transform.forward)) >= 2.5f)
            {
                RecordUse(span.transform.position, false);
                spanStart = motor.transform.position;
            }
        }

        private void RecordUse(Vector3 position, bool lift)
        {
            for (int i = 0; i < StationCount; i++)
            {
                if (measured[i]) continue;
                Vector3 delta = position - StationPosition(i);
                if (Mathf.Abs(delta.y) > 3f || Vector3.ProjectOnPlane(delta, Vector3.up).sqrMagnitude > 36f) continue;
                bool newlyReady = !HasRecentUse(i);
                useTime[i] = Time.time;
                usedLift[i] = lift;
                if (newlyReady)
                    GameplayFeedback.Toast(Names[i] + " is ready! Return to the vane and record your reading.");
            }
        }

        public bool HasRecentUse(int index) => index >= 0 && index < StationCount
            && Time.time - useTime[index] <= 15f;

        public bool TryMeasure(int index)
        {
            if (index < 0 || index >= StationCount || measured[index]) return false;
            if (!HasRecentUse(index))
            {
                GameplayFeedback.Toast("Use a placed Windcloth Lift or cross a Spring Span near this vane, then test it.");
                return false;
            }
            string used = usedLift[index] ? "rainbow_windcloth_lift" : "rainbow_spring_span";
            measured[index] = true;
            Progress++;
            int mask = 0;
            for (int i = 0; i < StationCount; i++) if (measured[i]) mask |= 1 << i;
            PlayerProgressSave.RecordFieldQuestStage(RewardId, mask);
            RainbowSummitWindSurveyVisual.SetMeasured(stations[index], true);
            bool isLift = used == "rainbow_windcloth_lift";
            int liftMask = PlayerProgressSave.GetFieldQuestStage(RewardId + "_lift");
            if (isLift) PlayerProgressSave.RecordFieldQuestStage(RewardId + "_lift", liftMask | (1 << index));
            RainbowSummitWindSurveyVisual.SetResult(stations[index], isLift);
            string result = used == "rainbow_windcloth_lift"
                ? "The cloth catches the wind." : "The span spreads weight across its supports.";
            GameplayFeedback.Toast(Names[index] + ": " + result + " " + Notes[index]);
            if (Progress == StationCount)
            {
                ProgressSaveBridge.Ensure();
                SecretWonderRegistry.Ensure().TryClaim(RewardId);
                GameplayFeedback.Toast("Summit Wind Survey complete! All three readings recorded.");
            }
            return true;
        }

        public string Prompt(int index) => IsMeasured(index) ? Names[index] + " measured"
            : HasRecentUse(index) ? "Record " + Names[index] + " reading"
            : "Place a Windcloth Lift or Spring Span by the teal ring at " + Names[index];

        private void OnDestroy() { if (surface != null) Destroy(surface); }
    }

    public sealed class SummitWindSurveyStation : Interactable
    {
        public RainbowSummitWindSurvey Owner;
        public int Index;
        public override bool CanInteract => base.CanInteract && Owner != null;
        public override string DisplayPrompt => Owner != null ? Owner.Prompt(Index) : "Wind survey";
        protected override void HandleInteract(GameObject interactor)
        {
            if (Owner == null) return;
            if (Owner.IsMeasured(Index)) GameplayFeedback.Toast("Reading already recorded.");
            else Owner.TryMeasure(Index);
        }
    }
}


