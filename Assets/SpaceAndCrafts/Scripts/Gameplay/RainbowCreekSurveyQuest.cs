using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Explore three creek habitats in any order after building the crossing.</summary>
    public sealed class RainbowCreekSurveyQuest : MonoBehaviour
    {
        public const string Title = "Creekside Field Survey";
        public const string RewardId = "rainbow_creekside_field_survey";
        public const int StationCount = 3;
        public int SurveyMask { get; private set; }
        public bool IsComplete { get; private set; }
        public Vector3 TargetPosition
        {
            get
            {
                for (int i = 0; i < StationCount; i++)
                    if ((SurveyMask & (1 << i)) == 0) return stations[i];
                return transform.position;
            }
        }
        private readonly Vector3[] stations = new Vector3[StationCount];
        private readonly GameObject[] blooms = new GameObject[StationCount];
        private GameObject canopy;
        private readonly RainbowCreekSurveyStation[] interactors = new RainbowCreekSurveyStation[StationCount];
        public Interactable Station(int index) => interactors[index];
        private static readonly string[] Observations = {
            "Roots hold soil along the bank and slow erosion.",
            "Shallow water moves around stones and slows down.",
            "Plants take up water and help keep the creek bank stable."
        };
        public bool Available(int i) => i >= 0 && i < StationCount && crossing != null
            && crossing.IsComplete && (SurveyMask & (1 << i)) == 0;
        public string Prompt(int i) => new[] { "Measure bank roots", "Measure water flow", "Measure wetland plants" }[i];
        private RainbowPortableCrossing crossing;
        public Vector3 StationPosition(int index) => stations[index];

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowCreekSurveyQuest") != null) return;
            var host = new GameObject("RainbowCreekSurveyQuest");
            host.transform.SetParent(parent, true);
            host.AddComponent<RainbowCreekSurveyQuest>().Build();
        }

        private void Build()
        {
            crossing = FindAnyObjectByType<RainbowPortableCrossing>();
            if (crossing == null) { gameObject.SetActive(false); return; }
            transform.position = crossing.Center;
            var offsets = new[] { new Vector2(-12, 10), new Vector2(0, 18), new Vector2(13, 9) };
            for (int i = 0; i < StationCount; i++)
            {
                var p = crossing.Center + new Vector3(offsets[i].x, 0, offsets[i].y);
                stations[i] = RainbowMaterialWorkshop.Ground(p.x, p.z);
                var post = new GameObject("Survey station " + i);
                post.transform.SetParent(transform, true);
                post.transform.position = stations[i];
                var sensor = post.AddComponent<SphereCollider>();
                sensor.isTrigger = true; sensor.center = Vector3.up * .8f; sensor.radius = 1.7f;
                KinematicTriggerBody.EnsureFor(sensor);
                interactors[i] = post.AddComponent<RainbowCreekSurveyStation>();
                interactors[i].Bind(this, i);
                Piece(post.transform, PrimitiveType.Cylinder, Vector3.up * .12f,
                    new Vector3(.8f,.12f,.8f), new Color(.48f,.28f,.14f));
                Piece(post.transform, PrimitiveType.Cylinder, Vector3.up * .58f,
                    new Vector3(.14f,.55f,.14f), new Color(.58f,.34f,.17f));
                Piece(post.transform, PrimitiveType.Cube, Vector3.up * 1.1f,
                    new Vector3(.72f,.34f,.15f), new Color(.95f,.68f,.23f));
                var sign = new GameObject("Survey label");
                sign.transform.SetParent(post.transform, false);
                sign.transform.localPosition = Vector3.up * 1.55f;
                var label = sign.AddComponent<TextMesh>();
                label.text = new[] { "Bank roots", "Water flow", "Wetland plants" }[i];
                label.fontSize = 48; label.characterSize = .018f;
                label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center;
                label.color = Color.white;
                sign.AddComponent<TrialLabelFacing>();
                var bloom = new GameObject("Recorded bloom");
                bloom.transform.SetParent(post.transform, false);
                blooms[i] = bloom;
                for (int j = 0; j < 5; j++)
                {
                    float a = j * Mathf.PI * 2f / 5f;
                    Piece(bloom.transform, PrimitiveType.Sphere,
                        new Vector3(Mathf.Cos(a)*.27f,1.45f,Mathf.Sin(a)*.27f),
                        new Vector3(.25f,.32f,.25f), Color.HSVToRGB(i*.25f+.08f,.65f,1f));
                }
            }
            canopy = new GameObject("Survey garden");
            canopy.transform.SetParent(transform, true);
            canopy.transform.position = stations[1];
            for (int j = 0; j < 8; j++)
            {
                float angle = j * Mathf.PI / 4f;
                Piece(canopy.transform, PrimitiveType.Sphere,
                    new Vector3(Mathf.Cos(angle)*1.3f,.25f,Mathf.Sin(angle)*1.3f),
                    new Vector3(.45f,.38f,.45f), Color.HSVToRGB(j/8f,.65f,1f));
            }
            if (PlayerProgressSave.ShouldRestoreSessionProgress)
                SurveyMask = Mathf.Clamp(PlayerProgressSave.GetFieldQuestStage(RewardId), 0, 7);
            IsComplete = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            if (IsComplete) SurveyMask = 7;
            for (int i = 0; i < StationCount; i++) blooms[i].SetActive((SurveyMask & (1 << i)) != 0);
            canopy.SetActive(IsComplete);
        }

        private static void Piece(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            RainbowMaterialWorkshop.Piece(parent, type, pos, scale, color, null);
        }

        public bool Measure(int i)
        {
            if (!Available(i)) return false;
            SurveyMask |= 1 << i;
            ProgressSaveBridge.Ensure();
            PlayerProgressSave.RecordFieldQuestStage(RewardId, SurveyMask);
            blooms[i].SetActive(true);
            GameplayFeedback.Toast(Observations[i]);
            if (SurveyMask == 7)
            {
                IsComplete = true;
                SecretWonderRegistry.Ensure().TryClaim(RewardId);
                canopy.SetActive(true);
                GameplayFeedback.Toast("Creekside survey complete! The field garden is restored.");
            }
            return true;
        }
    }

    public sealed class RainbowCreekSurveyStation : Interactable
    {
        private RainbowCreekSurveyQuest owner;
        private int index;
        internal void Bind(RainbowCreekSurveyQuest quest, int i) { owner = quest; index = i; }
        public override bool CanInteract => base.CanInteract && owner != null && owner.Available(index);
        public override string DisplayPrompt => owner != null ? owner.Prompt(index) : "Measure";
        protected override void HandleInteract(GameObject interactor) => owner?.Measure(index);
    }
}
