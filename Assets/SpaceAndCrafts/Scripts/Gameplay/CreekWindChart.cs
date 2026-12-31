using SpaceAndCrafts.Core;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>A pinwheel-powered wind reading at the creek lookout.</summary>
    public sealed class CreekWindChart : Interactable
    {
        public const string RewardId = "arrival_creek_wind_chart";
        private LevelSession _session;
        private Transform _vane;
        private bool _recorded;
        private float _spin;

        private bool Powered => _session != null && _session.HasInvention("craft_pinwheel_boost");
        public override bool CanInteract => base.CanInteract && !_recorded;
        public override string DisplayPrompt => _recorded ? "Wind chart recorded"
            : Powered ? "Chart the creek wind" : "Craft the pinwheel first";

        public static void Create(Transform parent)
        {
            if (parent.Find("CreekWindChart") != null) return;
            var lookout = parent.Find("CraftCreekLookout");
            if (lookout == null || !Physics.Raycast(new Vector3(9.2f, 12f, 26.1f), Vector3.down,
                    out var hit, 28f, ~0, QueryTriggerInteraction.Ignore)
                || !hit.collider.transform.IsChildOf(lookout) || hit.normal.y < .7f) return;
            var root = new GameObject("CreekWindChart");
            root.SetActive(false);
            root.transform.SetParent(parent, true);
            root.transform.position = hit.point;
            var chart = root.AddComponent<CreekWindChart>();
            chart.Build();
            root.SetActive(true);
        }

        private void Build()
        {
            var trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.center = Vector3.up * .9f;
            trigger.radius = .75f;
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .08f, new Vector3(.35f,.08f,.35f),
                new Color(.5f,.29f,.14f));
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .8f, new Vector3(.09f,.75f,.09f),
                new Color(.6f,.34f,.16f));
            _vane = new GameObject("PaperWindVane").transform;
            _vane.SetParent(transform, false);
            _vane.localPosition = Vector3.up * 1.55f;
            Piece(_vane, PrimitiveType.Sphere, Vector3.zero, Vector3.one * .2f, new Color(1f,.75f,.24f));
            Piece(_vane, PrimitiveType.Cube, Vector3.forward * .32f, new Vector3(.07f,.07f,.7f),
                new Color(.25f,.8f,.68f));
            Piece(_vane, PrimitiveType.Cube, Vector3.back * .38f + Vector3.up * .12f,
                new Vector3(.08f,.38f,.35f), new Color(.9f,.42f,.32f));
            _recorded = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            if (_recorded) _vane.localRotation = Quaternion.Euler(0, 45, 0);
        }

        private void Start() => _session = FindAnyObjectByType<LevelSession>();

        private void Update()
        {
            if (_vane == null || _recorded) return;
            if (_session == null) _session = FindAnyObjectByType<LevelSession>();
            var target = Powered ? 130f : 25f;
            _spin = Mathf.MoveTowards(_spin, target, 120f * Time.deltaTime);
            _vane.Rotate(0, _spin * Time.deltaTime, 0, Space.Self);
        }

        protected override void HandleInteract(GameObject interactor)
        {
            if (_recorded) return;
            if (!Powered)
            {
                GameplayFeedback.Toast("Craft the meadow pinwheel to chart the wind.");
                return;
            }
            ProgressSaveBridge.Ensure();
            var registry = SecretWonderRegistry.Ensure();
            _recorded = registry.TryClaim(RewardId) || registry.HasClaimed(RewardId);
            if (_recorded)
            {
                if (_vane != null) _vane.localRotation = Quaternion.Euler(0, 45, 0);
                GameplayFeedback.Toast("Wind chart recorded! Creek routes added to discoveries.");
            }
        }

        private static void Piece(Transform parent, PrimitiveType type, Vector3 position, Vector3 size, Color color)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = size;
            var col = obj.GetComponent<Collider>();
            col.enabled = false;
            Destroy(col);
            var renderer = obj.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null)
                renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }
    }
}
