using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using SpaceAndCrafts.Rendering;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    public sealed class RainbowGreenwayWindSurvey : MonoBehaviour
    {
        public const string Title = "Greenway Wind Survey";
        public const string RewardId = "rainbow_greenway_wind_survey";
        private readonly GreenwayWindSite[] sites = new GreenwayWindSite[3];
        public int SampleMask { get; private set; }
        public bool IsComplete { get; private set; }
        public Interactable Site(int i) => i >= 0 && i < sites.Length ? sites[i] : null;
        public string Instruction => IsComplete ? "Wind survey recorded"
            : SampleMask == 3 ? "Report your wind readings at Ribbon Landing"
            : "Spray the first vane and ride a fitted pinwheel at the second";
        private SplatMotor player;
        public Vector3 TargetPosition
        {
            get
            {
                if (sites[2] == null) return transform.position;
                if (SampleMask == 3 || IsComplete) return sites[2].transform.position;
                if (player == null) player = FindAnyObjectByType<SplatMotor>();
                if (SampleMask == 0 && player != null && sites[1] != null
                    && (sites[1].transform.position - player.transform.position).sqrMagnitude
                    < (sites[0].transform.position - player.transform.position).sqrMagnitude)
                    return sites[1].transform.position;
                return sites[(SampleMask & 1) == 0 ? 0 : 1].transform.position;
            }
        }

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowGreenwayWindSurvey") != null) return;
            var host = new GameObject("RainbowGreenwayWindSurvey");
            host.transform.SetParent(parent, false);
            var survey = host.AddComponent<RainbowGreenwayWindSurvey>();
            survey.Build();
        }

        private void Build()
        {
            IsComplete = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            SampleMask = IsComplete ? 3 : PlayerProgressSave.ShouldRestoreSessionProgress
                ? Mathf.Clamp(PlayerProgressSave.GetFieldQuestStage(RewardId), 0, 3) : 0;
            float[] stops = { .38f, .72f, .08f };
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject(i == 2 ? "Wind survey report" : "Wind sampling vane " + (i + 1));
                go.transform.SetParent(transform, false);
                go.transform.position = RainbowSpoolGreenwayLand.Point(stops[i]);
                sites[i] = go.AddComponent<GreenwayWindSite>();
                sites[i].Setup(this, i);
            }
            Refresh();
        }

        private void Refresh()
        {
            for (int i = 0; i < sites.Length; i++)
                if (sites[i] != null) sites[i].SetRecorded(i == 2 ? IsComplete : (SampleMask & (1 << i)) != 0);
        }

        public bool Sample(int i)
        {
            if (i < 0 || i > 1 || IsComplete || (SampleMask & (1 << i)) != 0) return false;
            SampleMask |= 1 << i;
            PlayerProgressSave.RecordFieldQuestStage(RewardId, SampleMask);
            Refresh();
            GameplayFeedback.Toast(SampleMask == 3 ? "Both readings recorded. Return to Ribbon Landing."
                : "Wind reading recorded. Find the other vane.");
            return true;
        }

        public bool Report()
        {
            if (IsComplete || SampleMask != 3) return false;
            ProgressSaveBridge.Ensure();
            if (!SecretWonderRegistry.Ensure().TryClaim(RewardId)) return false;
            IsComplete = true;
            Refresh();
            GameplayFeedback.Toast("Greenway wind survey recorded!");
            return true;
        }
    }

    public sealed class GreenwayWindSite : Interactable, IWaterReactiveCraft
    {
        private RainbowGreenwayWindSurvey owner;
        private int index;
        private Transform rotor;
        private readonly Renderer[] markers = new Renderer[3];
        private GameObject fitted;
        private MaterialPropertyBlock tint;
        private bool recorded;

        public override bool CanInteract => base.CanInteract && index != 0 && !recorded;
        public override string DisplayPrompt => index == 2 ? "Report wind readings"
            : index == 1 ? "Fit the Paper Pinwheel" : "Spray the wind vane";

        public void Setup(RainbowGreenwayWindSurvey survey, int i)
        {
            owner = survey; index = i;
            tint = new MaterialPropertyBlock();
            var hit = gameObject.AddComponent<SphereCollider>();
            hit.isTrigger = true; hit.center = Vector3.up * 1.25f; hit.radius = .9f;
            KinematicTriggerBody.EnsureFor(hit);
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .12f, new Vector3(.8f,.12f,.8f));
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .9f, new Vector3(.18f,.8f,.18f));
            rotor = new GameObject("Paper wind rotor").transform;
            rotor.SetParent(transform, false); rotor.localPosition = Vector3.up * 1.65f;
            for (int n = 0; n < 3; n++)
            {
                var arm = new GameObject("Folded blade").transform;
                arm.SetParent(rotor, false); arm.localRotation = Quaternion.Euler(0, n * 120f, 0);
                markers[n] = Piece(arm, PrimitiveType.Cube, new Vector3(.15f,0,.42f), new Vector3(.30f,.07f,.68f));
            }
            {
                var label = new GameObject("Survey sign").AddComponent<TextMesh>();
                label.transform.SetParent(transform, false); label.transform.localPosition = Vector3.up * 2.2f;
                label.text = i == 2 ? "Wind survey · Report"
                    : i == 0 ? "Wind reading · Spray" : "Wind reading · Fit pinwheel"; label.fontSize = 40; label.characterSize = .045f;
                label.anchor = TextAnchor.MiddleCenter;
                label.gameObject.AddComponent<ScreenSafeWorldLabel>();
            }
        }

        private Renderer Piece(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false); go.transform.localPosition = pos; go.transform.localScale = scale;
            var c = go.GetComponent<Collider>(); c.enabled = false; Destroy(c);
            var r = go.GetComponent<Renderer>(); r.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            return r;
        }

        public void SetRecorded(bool value)
        {
            recorded = value;
            if (tint == null) return;
            tint.Clear(); tint.SetColor("_BaseColor", value ? new Color(.3f,.85f,.62f) : new Color(.96f,.65f,.24f));
            foreach (var marker in markers) if (marker != null) marker.SetPropertyBlock(tint);
        }

        public bool ReceiveWaterShot(Vector3 point, Vector3 direction, float stagger)
        {
            if (index != 0 || owner == null || !owner.Sample(index)) return false;
            if (rotor != null) rotor.Rotate(Vector3.up, 45f);
            return true;
        }

        protected override void HandleInteract(GameObject interactor)
        {
            if (owner == null) return;
            if (index == 2) { if (!owner.Report()) GameplayFeedback.Toast(owner.Instruction); return; }
            if (index != 1 || fitted != null) return;
            var session = FindAnyObjectByType<LevelSession>();
            if (session == null || !session.HasInvention("craft_pinwheel_boost"))
            { GameplayFeedback.Toast("Craft the Paper Pinwheel first."); return; }
            fitted = new GameObject("QuestPinwheel");
            fitted.SetActive(false);
            fitted.transform.SetParent(transform, false);
            fitted.transform.localPosition = Vector3.forward * 1.8f;
            var trigger = fitted.AddComponent<SphereCollider>();
            trigger.isTrigger = true; trigger.radius = 1.35f; trigger.center = Vector3.up * .9f;
            var boost = fitted.AddComponent<CraftPinwheelBoost>();
            boost.SetInventionId("craft_pinwheel_boost");
            boost.Boosted += _ => { if (owner != null) owner.Sample(1); };
            fitted.SetActive(true);
            GameplayFeedback.Toast("Step into the pinwheel to record the wind reading.");
        }

        private void Update()
        {
            if (rotor != null) rotor.Rotate(Vector3.up, (recorded ? 95f : 24f) * Time.deltaTime);
        }
    }
}
