using SpaceAndCrafts.Core;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>A field instrument powered by a nearby placed, lit Prism Beacon.</summary>
    public sealed class RainbowPrismSurveyDial : MonoBehaviour
    {
        public const string RewardId = "rainbow_prism_survey_dial";
        public const string Title = "Prism Survey Dial";
        public bool IsComplete { get; private set; }
        public bool IsCacheCollected => cache != null && cache.IsCollected;
        public Vector3 CachePosition => cache != null ? cache.transform.position : Vector3.zero;
        private RainbowPrismSurveyCache cache;
        public Vector3 TargetPosition => transform.position;
        public string Instruction => IsComplete ? "Survey dial illuminated"
            : "Place and spray a Prism Beacon beside the dial";

        private Transform dial;
        private GameObject spectrum;
        private float nextCheck;
        private TextMesh caption;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowPrismSurveyDial") != null) return;
            var p = RainbowMaterialWorkshop.Ground(-685f, 110f);
            if (!Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out var hit, 35f,
                SpaceAndCrafts.Player.SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) return;
            var host = new GameObject("RainbowPrismSurveyDial");
            host.transform.SetParent(parent, true);
            host.transform.position = hit.point;
            host.AddComponent<RainbowPrismSurveyDial>().Build();
        }

        private static void Piece(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<Collider>().enabled = false;
            var renderer = go.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null) renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var props = new MaterialPropertyBlock();
            props.SetColor("_BaseColor", color); props.SetColor("_Color", color);
            renderer.SetPropertyBlock(props);
        }

        private void Build()
        {
            var wood = new Color(.52f,.30f,.16f);
            var brass = new Color(.98f,.70f,.24f);
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .12f, new Vector3(2.3f,.12f,2.3f), wood);
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .55f, new Vector3(.48f,.42f,.48f), brass);
            dial = new GameObject("Survey compass").transform;
            dial.SetParent(transform, false); dial.localPosition = Vector3.up * 1.05f;
            Piece(dial, PrimitiveType.Cylinder, Vector3.zero, new Vector3(1.8f,.10f,1.8f), brass);
            Piece(dial, PrimitiveType.Cube, Vector3.up * .14f, new Vector3(.22f,.10f,1.4f), new Color(.25f,.75f,.85f));
            spectrum = new GameObject("Survey spectrum");
            spectrum.transform.SetParent(transform, false);
            spectrum.transform.localPosition = Vector3.up * 1.5f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                Piece(spectrum.transform, PrimitiveType.Sphere, new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)),
                    Vector3.one * .24f, Color.HSVToRGB(i / 8f,.73f,1f));
            }
            var sign = new GameObject("Survey instructions");
            sign.transform.SetParent(transform, false);
            sign.transform.localPosition = new Vector3(0,1.8f,-1.6f);
            caption = sign.AddComponent<TextMesh>();
            caption.fontSize = 44; caption.characterSize = .023f; caption.color = brass;
            caption.anchor = TextAnchor.MiddleCenter; caption.alignment = TextAlignment.Center;
            sign.AddComponent<TrialLabelFacing>();
            IsComplete = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            Refresh();
            if (IsComplete) RevealCache();
        }

        private void RevealCache()
        {
            if (cache != null) return;
            cache = RainbowPrismSurveyCache.Create(transform);
            if (cache != null) RainbowPrismSurveyGuidance.Create(transform, cache.transform.position);
        }

        private void Refresh()
        {
            if (spectrum != null) spectrum.SetActive(IsComplete);
            if (caption != null) caption.text = IsComplete ? "Survey recorded" : "PRISM SURVEY DIAL\nPlace + spray a beacon nearby";
        }

        private void Update()
        {
            if (IsComplete)
            {
                if (cache == null && Time.time >= nextCheck)
                {
                    nextCheck = Time.time + 1f;
                    RevealCache();
                }
                if (dial != null) dial.Rotate(0, 35f * Time.deltaTime, 0);
                return;
            }
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + .3f;
            if (!RainbowPlacedBeaconUtility.TryFindLit(TargetPosition, 3.5f, out _)) return;
            IsComplete = true;
            SecretWonderRegistry.Ensure().TryClaim(RewardId);
            Refresh();
            RevealCache();
            GameplayFeedback.Toast("Survey recorded! Follow the spectrum to the prism cache.");
        }
    }
}
