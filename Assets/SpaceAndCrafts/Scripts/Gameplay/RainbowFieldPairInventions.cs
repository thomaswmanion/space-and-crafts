using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.UI;
using SpaceAndCrafts.Rendering;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    public static class RainbowFieldPairInventions
    {
        public const string SlingId = "rainbow_elastic_sling";
        public const string PrismId = "rainbow_prism_beacon";
        public const string JetId = "rainbow_pressure_jet";

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowFieldPairInventions") != null) return;
            var workshop = Object.FindAnyObjectByType<RainbowMaterialWorkshop>();
            if (workshop == null) return;
            var root = new GameObject("RainbowFieldPairInventions").transform;
            root.SetParent(parent, true);
            Add(root, workshop, -526, 31, "Elastic Sling", SlingId,
                new[] { RainbowMaterialWorkshop.Fiber, RainbowMaterialWorkshop.Coil }, new Color(.3f,.8f,.5f));
            Add(root, workshop, -514, 31, "Prism Beacon", PrismId,
                new[] { RainbowMaterialWorkshop.Resin, RainbowMaterialWorkshop.Petal }, new Color(.75f,.47f,.96f));
            Add(root, workshop, -502, 31, "Pressure Jet", JetId,
                new[] { RainbowMaterialWorkshop.Resin, RainbowMaterialWorkshop.Coil }, new Color(.24f,.72f,.94f));
            Add(root, workshop, -490, 31, "Magnet Reel", RainbowMagnetReel.Id,
                new[] { RainbowMaterialWorkshop.Coil, RainbowMaterialWorkshop.Iron }, new Color(.91f,.42f,.65f));
        }

        private static void Add(Transform root, RainbowMaterialWorkshop workshop, float x, float z,
            string title, string id, string[] parts, Color color)
        {
            var go = new GameObject(title + " Bench");
            go.transform.SetParent(root, true);
            go.transform.position = RainbowMaterialWorkshop.Ground(x,z);
            var pad = go.AddComponent<RainbowMaterialRecipePad>();
            pad.Setup(workshop, title, id, parts, color, false, RuntimeSurfaceMaterials.OpaqueTemplate);
            workshop.RegisterRecipe(pad);
            var label = new GameObject("Recipe label");
            label.transform.SetParent(go.transform, false);
            label.transform.localPosition = Vector3.up * 1.8f;
            var text = label.AddComponent<TextMesh>();
            text.text = title + (id == SlingId ? "\nFiber + Coil" : id == JetId ? "\nResin + Coil"
                : id == RainbowMagnetReel.Id ? "\nCoil + Iron · includes puck and socket" : "\nResin + Petal");
            text.fontSize = 48; text.characterSize = .021f;
            text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center;
            text.color = color;
            go.AddComponent<FieldCraftLessonBillboard>().Target = label.transform;
        }

        internal static void Deploy(GameObject result, Vector3 bench, string id)
        {
            result.transform.position = RainbowMaterialWorkshop.Ground(bench.x, bench.z + 9f);
            if (id == SlingId)
            {
                var trigger = result.AddComponent<SphereCollider>();
                trigger.isTrigger = true; trigger.radius = 1.35f; trigger.center = Vector3.up * .9f;
                result.AddComponent<CraftPinwheelBoost>().SetInventionId(id);
                RainbowFieldPairPresentation.HideDefaultVisuals(result.transform);
                RainbowFieldPairPresentation.Create(result.transform, false).SetActiveResult(true);
            }
            else if (id == RainbowMagnetReel.Id) result.AddComponent<RainbowMagnetReel>();
            else if (id == JetId) result.AddComponent<RainbowPressureJet>();
            else result.AddComponent<RainbowPrismBeacon>();
        }

        internal static void Piece(Transform root, PrimitiveType shape, Vector3 p, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.transform.SetParent(root, false);
            go.transform.localPosition = p; go.transform.localScale = scale;
            go.GetComponent<Collider>().enabled = false;
            var r = go.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null) r.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color); block.SetColor("_Color", color);
            r.SetPropertyBlock(block);
        }
    }

    public sealed class RainbowPrismBeacon : MonoBehaviour, IWaterReactiveCraft
    {
        public const string RewardId = "rainbow_prism_beacon_lit";
        public bool IsLit { get; private set; }
        public bool IsPortable;
        private PortableCraftRecord portableRecord;
        public void BindPortableRecord(PortableCraftRecord record)
        {
            IsPortable = true;
            portableRecord = record;
        }
        public Vector3 TargetPosition => transform.position + Vector3.up * 1.35f;
        private GameObject lightRoot;
        private RainbowFieldPairPresentation view;

        private void Awake()
        {
            var hit = gameObject.AddComponent<SphereCollider>();
            hit.center = Vector3.up * 1.35f; hit.radius = .8f;
            view = RainbowFieldPairPresentation.Create(transform, true);
            lightRoot = new GameObject("Prism spectrum");
            lightRoot.transform.SetParent(transform, false);
            lightRoot.transform.localPosition = Vector3.up * 1.8f;
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                RainbowFieldPairInventions.Piece(lightRoot.transform, PrimitiveType.Sphere,
                    new Vector3(Mathf.Cos(a), .25f, Mathf.Sin(a)), Vector3.one * .25f,
                    Color.HSVToRGB(i / 6f, .75f, 1f));
            }
            bool restored = IsPortable ? portableRecord != null && portableRecord.prismLit
                : SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            SetLit(restored);
        }

        private void SetLit(bool value)
        {
            IsLit = value;
            if (view != null) view.SetActiveResult(value);
            if (lightRoot != null) lightRoot.SetActive(value);
        }

        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
        {
            if (IsLit) return false;
            ProgressSaveBridge.Ensure();
            if (IsPortable && !PlayerProgressSave.SetPortablePrismLit(portableRecord)) return false;
            SetLit(true);
            if (!IsPortable) SecretWonderRegistry.Ensure().TryClaim(RewardId);
            GameplayFeedback.Toast("Prism lit! Resin holds the petal that spreads the spectrum.");
            return true;
        }

        private void OnEnable()
        {
            if (IsPortable) RainbowPlacedBeaconUtility.Register(this);
        }

        private void OnDisable()
        {
            if (IsPortable) RainbowPlacedBeaconUtility.Unregister(this);
        }

        private void Update()
        {
            if (IsLit && lightRoot != null) lightRoot.transform.Rotate(0, 50f * Time.deltaTime, 0);
        }
    }
}
