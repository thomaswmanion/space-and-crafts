using SpaceAndCrafts.Rendering;
using System.Collections;
using System.Collections.Generic;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Crafting
{
    /// <summary>
    /// On-the-trail mini craft workbench ("doing crafts in the platformer along the way").
    /// Distinct from the primary workshop BuildSite so critical-path BuildSite queries stay unambiguous.
    /// Assembles optional on-land inventions like CraftBridgeContraption or CraftPinwheelBoost.
    /// </summary>
    public sealed class FieldCraftStation : Interactable
    {
        [SerializeField] private string displayName = "Craft Invention";
        [SerializeField] private string inventionId = "trail_craft";
        [SerializeField] private List<string> requiredCollectibleIds = new();
        [SerializeField] private Color accentColor = new(0.32f, 0.92f, 1f);
        [SerializeField] private CraftBridgeContraption targetBridge;
        [SerializeField] private CraftPinwheelBoost targetPinwheel;
        [SerializeField] private InventoryComponent inventory;

        private bool _building;
        private bool _built;
        private BuildAssemblyPresenter _presenter;
        private FieldCraftBlueprintDisplay _blueprint;
        private Transform _ring;
        private Mesh _ringMesh;
        private Material _ringMat;
        private float _nextSparkTime;

        public string InventionIdForDiagnostics => inventionId;
        public CraftBridgeContraption BridgeTargetForDiagnostics => targetBridge;
        public CraftPinwheelBoost PinwheelTargetForDiagnostics => targetPinwheel;

        public override bool CanInteract => base.CanInteract && !_building && !_built;

        public override string DisplayPrompt
        {
            get
            {
                if (_built) return $"{displayName} built";
                var result = targetPinwheel != null ? "Updraft"
                    : targetBridge != null ? "Walkable crossing" : string.Empty;
                var suffix = string.IsNullOrEmpty(result) ? string.Empty : $" · {result}";
                if (HasRequiredParts())
                {
                    var parts = requiredCollectibleIds != null && requiredCollectibleIds.Count > 0
                        ? CollectibleNaming.PrettyId(requiredCollectibleIds[0]) : "Ready";
                    if (requiredCollectibleIds != null && requiredCollectibleIds.Count > 1)
                        parts += $" +{requiredCollectibleIds.Count - 1}";
                    return $"Craft {displayName} · {parts}{suffix}";
                }
                var missing = CollectibleNaming.BuildMissingMessage(requiredCollectibleIds, HasId);
                return $"Craft {displayName} — {missing}{suffix}";
            }
        }

        public void Configure(
            string title,
            string id,
            IEnumerable<string> requiredIds,
            Color tint,
            CraftBridgeContraption bridge = null,
            CraftPinwheelBoost pinwheel = null)
        {
            displayName = title;
            inventionId = id;
            requiredCollectibleIds = requiredIds != null ? new List<string>(requiredIds) : new List<string>();
            accentColor = tint;
            targetBridge = bridge;
            targetPinwheel = pinwheel;
            _blueprint?.Invalidate();
            RestoreCompletedInvention();
        }

        private void Awake()
        {
            if (inventory == null)
            {
                inventory = FindAnyObjectByType<InventoryComponent>();
            }

            _presenter = GetComponent<BuildAssemblyPresenter>() ?? gameObject.AddComponent<BuildAssemblyPresenter>();
            EnsureStationColliderAndVisual();
            CreateReadinessRing();
            _blueprint = GetComponent<FieldCraftBlueprintDisplay>() ?? gameObject.AddComponent<FieldCraftBlueprintDisplay>();
            RestoreCompletedInvention();
        }

        private void OnDestroy()
        {
            if (_ringMesh != null) Destroy(_ringMesh);
            if (_ringMat != null) Destroy(_ringMat);
        }

        private void Update()
        {
            _blueprint?.Refresh(requiredCollectibleIds, inventory, _built, targetPinwheel != null, accentColor,
                targetPinwheel != null ? targetPinwheel.transform : targetBridge != null ? targetBridge.transform : null);
            if (_ring == null || _ringMat == null)
            {
                return;
            }

            if (_built)
            {
                if (_ring.gameObject.activeSelf) _ring.gameObject.SetActive(false);
                return;
            }

            var ready = HasRequiredParts();
            var col = ready ? accentColor : new Color(1f, 0.72f, 0.30f, 0.75f);
            _ring.Rotate(0f, (ready ? 70f : 22f) * Time.deltaTime, 0f, Space.Self);
            var pulse = 1f + Mathf.Sin(Time.time * (ready ? 5f : 2.2f)) * (ready ? 0.08f : 0.03f);
            _ring.localScale = Vector3.one * pulse;

            if (_ringMat.HasProperty("_BaseColor")) _ringMat.SetColor("_BaseColor", col);
            else _ringMat.color = col;
            if (_ringMat.HasProperty("_EmissionColor")) _ringMat.SetColor("_EmissionColor", col * (ready ? 1.45f : 0.45f));

            if (ready && !_building && Time.time >= _nextSparkTime)
            {
                TempCraftSparkBurst.Spawn(transform.position + Vector3.up * 0.75f, 3, 0.24f);
                _nextSparkTime = Time.time + 1.5f;
            }
        }

        protected override void HandleInteract(GameObject interactor)
        {
            if (inventory == null && interactor != null)
            {
                inventory = interactor.GetComponentInParent<InventoryComponent>();
            }

            if (!HasRequiredParts())
            {
                var missing = CollectibleNaming.BuildMissingMessage(requiredCollectibleIds, HasId);
                GameplayFeedback.Toast($"{displayName}: {missing}");
                TempCraftSparkBurst.Spawn(transform.position + Vector3.up * 0.7f, 5, 0.25f);
                return;
            }

            StartCoroutine(BuildRoutine(interactor != null ? interactor.transform : null));
        }

        private IEnumerator BuildRoutine(Transform builderTransform)
        {
            _building = true;
            var recipe = new BuildRecipe
            {
                displayName = displayName,
                inventionId = inventionId,
                requiredCollectibleIds = new List<string>(requiredCollectibleIds),
                accentTint = accentColor
            };

            var cam = FindAnyObjectByType<PlatformingCameraRig>();
            cam?.SetSoftFramingHint(transform.position + Vector3.up * 0.9f, 1.5f, 0.5f, 0.4f, 2f);

            _presenter.PlayAssembly(recipe, builderTransform);
            while (_presenter.IsAssembling)
            {
                yield return null;
            }

            if (targetBridge != null)
            {
                targetBridge.Deploy(immediate: false);
            }

            if (targetPinwheel != null)
            {
                targetPinwheel.Unlock();
            }

            _built = true;
            _building = false;
            SetCanInteract(false);
            GameEvents.RaiseBuildCompleted(inventionId);
            TempCraftSparkBurst.Spawn(transform.position + Vector3.up * 0.8f, 14, 0.55f);
            var payoff = targetPinwheel != null
                ? "Step onto the pinwheel to catch its updraft."
                : targetBridge != null
                    ? "Watch the planks unfold."
                    : "Ready to use.";
            GameplayFeedback.Toast($"{displayName} crafted! {payoff}");
        }

        private void RestoreCompletedInvention()
        {
            if (_built || string.IsNullOrWhiteSpace(inventionId))
            {
                return;
            }

            var session = FindAnyObjectByType<LevelSession>();
            if (session == null || !session.HasInvention(inventionId))
            {
                return;
            }

            _built = true;
            _building = false;
            SetCanInteract(false);
            targetBridge?.Deploy(immediate: true);
            targetPinwheel?.Unlock();
        }

        private bool HasRequiredParts()
        {
            if (requiredCollectibleIds == null || requiredCollectibleIds.Count == 0)
            {
                return true;
            }

            return inventory != null && inventory.HasAll(requiredCollectibleIds);
        }

        private bool HasId(string id) => inventory != null && inventory.Has(id);

        private void EnsureStationColliderAndVisual()
        {
            if (GetComponent<Collider>() == null)
            {
                var trigger = gameObject.AddComponent<SphereCollider>();
                trigger.isTrigger = true;
                trigger.radius = 1.45f;
                trigger.center = Vector3.up * 0.6f;
            }

            if (GetComponentInChildren<Renderer>() != null)
            {
                return;
            }

            var template = RuntimeSurfaceMaterials.OpaqueTemplate;
            if (template == null) return;

            var stool = RuntimeCylinderVisual.Create("CraftBenchStump");
            stool.transform.SetParent(transform, false);
            stool.transform.localPosition = new Vector3(0f, 0.34f, 0f);
            stool.transform.localScale = new Vector3(0.92f, 0.34f, 0.92f);
            var woodMat = new Material(template) { name = "Mat_FieldCraftWood" };
            var woodCol = new Color(0.76f, 0.53f, 0.31f);
            if (woodMat.HasProperty("_BaseColor")) woodMat.SetColor("_BaseColor", woodCol);
            else woodMat.color = woodCol;
            stool.GetComponent<Renderer>().sharedMaterial = woodMat;

            var cloth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cloth.name = "CraftBlueprintMat";
            Destroy(cloth.GetComponent<Collider>());
            cloth.transform.SetParent(transform, false);
            cloth.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            cloth.transform.localScale = new Vector3(0.72f, 0.04f, 0.56f);
            var bpMat = new Material(template) { name = "Mat_FieldCraftBlueprint" };
            var bpCol = new Color(0.24f, 0.58f, 0.94f);
            if (bpMat.HasProperty("_BaseColor")) bpMat.SetColor("_BaseColor", bpCol);
            else bpMat.color = bpCol;
            cloth.GetComponent<Renderer>().sharedMaterial = bpMat;
        }

        private void CreateReadinessRing()
        {
            var template = RuntimeSurfaceMaterials.OpaqueTemplate;
            if (template == null) return;

            var ringObj = new GameObject("~FieldCraftRing");
            ringObj.transform.SetParent(transform, false);
            ringObj.transform.localPosition = Vector3.up * 0.1f;
            _ringMesh = OrganicMeshFactory.Torus(1.05f, 0.045f, 28, 10);
            ringObj.AddComponent<MeshFilter>().sharedMesh = _ringMesh;
            var renderer = ringObj.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _ringMat = new Material(template) { name = "~FieldCraftRingMat" };
            if (_ringMat.HasProperty("_EmissionColor")) _ringMat.EnableKeyword("_EMISSION");
            renderer.sharedMaterial = _ringMat;
            _ring = ringObj.transform;
        }
    }
}
