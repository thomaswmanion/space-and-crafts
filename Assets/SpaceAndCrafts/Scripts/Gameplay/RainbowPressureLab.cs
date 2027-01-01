using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Route water through a selectable channel to pressurize a field gauge.</summary>
    public sealed class RainbowPressureLab : MonoBehaviour, IWaterReactiveCraft
    {
        public const string RewardId = "rainbow_pressure_lab";
        public const string Title = "Pressure Routing Lab";
        public static readonly Vector3 SiteAnchor = new Vector3(-18f, 0f, 12f);
        private static readonly int[] Destinations = { 1, 0, 2 };
        public int Stage { get; private set; }
        public int Route { get; private set; }
        public float Pressure { get; private set; }
        public bool IsVenting => Time.time < ventUntil;
        public int CalibratedMask
        {
            get
            {
                int mask = 0;
                for (int i = 0; i < Stage; i++) mask |= 1 << Destinations[i];
                return mask;
            }
        }
        public string GoalName => IsComplete ? "Calibrated" :
            Stage == 0 ? "Lift piston" : Stage == 1 ? "Turn wheel" : "Fill reservoir";
        public bool IsComplete => Stage >= Destinations.Length;
        public int RequiredRoute => IsComplete ? -1 : Destinations[Stage];
        public Vector3 TargetPosition => transform.position + Vector3.back * 2f;
        public Vector3 InletPosition => transform.TransformPoint(new Vector3(0f, 1.1f, -1.3f));
        private RainbowPressureValve[] valves;
        public RainbowPressureValve Valve(int index) => valves != null && index >= 0 && index < valves.Length ? valves[index] : null;
        public string Instruction => IsComplete ? "Pressure routes calibrated" :
            $"Route {Stage + 1}/3 · Select channel {RequiredRoute + 1}, then spray the inlet";
        private float nextShot, ventUntil;
        private TextMesh label;
        private RainbowPressureLabVisual visual;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowPressureLab") != null) return;
            var p = SiteAnchor;
            if (!Physics.Raycast(p + Vector3.up * 25f, Vector3.down, out var hit, 55f,
                SpaceAndCrafts.Player.SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                || hit.normal.y < .72f) return;
            var root = new GameObject("RainbowPressureLab");
            root.transform.SetParent(parent, true);
            root.transform.position = hit.point;
            root.AddComponent<RainbowPressureLab>().Build();
        }

        private void Build()
        {
            valves = new RainbowPressureValve[3];
            visual = RainbowPressureLabVisual.Create(transform);
            Stage = PlayerProgressSave.ShouldRestoreSessionProgress
                ? Mathf.Clamp(PlayerProgressSave.GetFieldQuestStage(RewardId), 0, 3) : 0;
            if (SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId)) Stage = 3;
            // A separate collider on the inlet is the only water target.
            var inlet = new GameObject("Water inlet");
            inlet.transform.SetParent(transform, false);
            inlet.transform.localPosition = new Vector3(0f, 1.1f, -1.3f);
            var hit = inlet.AddComponent<SphereCollider>();
            hit.radius = .42f;
            for (int i = 0; i < 3; i++)
            {
                var valve = new GameObject("Channel " + (i + 1));
                valve.transform.SetParent(transform, false);
                valve.transform.localPosition = new Vector3((i - 1) * 1.5f, 0f, .2f);
                valves[i] = valve.AddComponent<RainbowPressureValve>();
                valves[i].Configure(this, i);
                var trigger = valve.AddComponent<SphereCollider>();
                trigger.isTrigger = true; trigger.center = Vector3.up * .8f; trigger.radius = .65f;
            }
            var sign = new GameObject("Instructions");
            sign.transform.SetParent(transform, false);
            sign.transform.localPosition = Vector3.up * 3.4f;
            label = sign.AddComponent<TextMesh>();
            label.fontSize = 48; label.characterSize = .07f;
            label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center;
            label.color = new Color(1f, .86f, .42f);
            sign.AddComponent<ScreenSafeWorldLabel>();
            var backing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backing.name = "Pressure guide backing";
            backing.transform.SetParent(sign.transform, false);
            backing.transform.localPosition = new Vector3(0f, 0f, .06f);
            backing.transform.localScale = new Vector3(4.2f, 1.2f, .025f);
            backing.GetComponent<Collider>().enabled = false;
            var backingRenderer = backing.GetComponent<Renderer>();
            backingRenderer.sharedMaterial = SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate;
            var backingColor = new MaterialPropertyBlock();
            backingColor.SetColor("_BaseColor", new Color(.07f, .10f, .17f));
            backingColor.SetColor("_Color", new Color(.07f, .10f, .17f));
            backingRenderer.SetPropertyBlock(backingColor);
            backingRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Refresh();
        }

        public void Select(int route)
        {
            if (IsComplete || route < 0 || route > 2) return;
            if (Route == route) return;
            Route = route;
            Pressure = 0f;
            ventUntil = 0f;
            Refresh();
            GameplayFeedback.Toast($"Channel {Route + 1} selected. Spray the inlet.");
        }

        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
        {
            if (IsComplete || Time.time < nextShot) return false;
            nextShot = Time.time + .5f;
            if (Route != RequiredRoute)
            {
                Pressure = 0f;
                ventUntil = Time.time + 1.2f;
                GameplayFeedback.Toast($"Channel {Route + 1} vents. {GoalName} needs channel {RequiredRoute + 1}.");
                Refresh();
                return true;
            }
            ventUntil = 0f;
            Pressure = Mathf.Min(1f, Pressure + .25f);
            if (Pressure >= 1f)
            {
                Stage++;
                PlayerProgressSave.RecordFieldQuestStage(RewardId, Stage);
                Pressure = 0f;
                if (IsComplete)
                {
                    ProgressSaveBridge.Ensure();
                    SecretWonderRegistry.Ensure().TryClaim(RewardId);
                    GameplayFeedback.Toast("All channels calibrated! Water pressure reached each gauge.");
                }
                else GameplayFeedback.Toast("Gauge filled. Select the next channel.");
            }
            Refresh();
            return true;
        }

        private void Update()
        {
            if (ventUntil > 0f && Time.time >= ventUntil)
            {
                ventUntil = 0f;
                Refresh();
            }
        }

        private void Refresh()
        {
            if (label != null) label.text = IsComplete ? "Pressure lab complete" :
                $"Pressure lab {Stage + 1}/3 · {GoalName}\nTarget {RequiredRoute + 1} · Selected {Route + 1}\n{(IsVenting ? "Venting · change channel" : $"Spray inlet · {Mathf.RoundToInt(Pressure * 100)}%")}";
            if (visual != null) visual.SetRouting(Route, Pressure, IsComplete, IsVenting, CalibratedMask);
        }
    }

    public sealed class RainbowPressureValve : Interactable
    {
        private RainbowPressureLab lab;
        private int index;
        public void Configure(RainbowPressureLab owner, int channel) { lab = owner; index = channel; }
        public override string DisplayPrompt => "Select channel " + (index + 1);
        protected override void HandleInteract(GameObject interactor) { if (lab != null) lab.Select(index); }
    }
}
