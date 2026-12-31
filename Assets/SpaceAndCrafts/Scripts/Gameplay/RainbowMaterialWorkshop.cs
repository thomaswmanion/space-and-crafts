using System;
using System.Collections;
using System.Collections.Generic;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Optional gathering and recipe choices on the Rainbow open land.</summary>
    public sealed class RainbowMaterialWorkshop : MonoBehaviour
    {
        [Serializable]
        private sealed class DefinitionData
        {
            public string id, displayName, description;
            public CollectibleCategory category;
        }

        public const string Fiber = "material_rainbow_field_fiber";
        public const string Resin = "material_rainbow_field_resin";
        public const string Coil = "material_rainbow_field_coil";
        public const string Iron = "material_rainbow_field_iron";
        public const string Petal = "material_rainbow_field_petal";
        private readonly List<CollectibleDefinition> _definitions = new();
        private Material _surface;
        private readonly List<RainbowMaterialNode> _nodes = new();
        private readonly List<RainbowMaterialRecipePad> _pads = new();
        public int MaterialNodeCount => _nodes.Count;
        public int RecipeCount => _pads.Count;
        public RainbowMaterialNode MaterialNode(int index) => _nodes[index];
        public RainbowMaterialRecipePad Recipe(int index) => _pads[index];
        internal void RegisterRecipe(RainbowMaterialRecipePad pad) => _pads.Add(pad);

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowMaterialWorkshop") != null) return;
            var host = new GameObject("RainbowMaterialWorkshop");
            host.transform.SetParent(parent, true);
            var workshop = host.AddComponent<RainbowMaterialWorkshop>();
            workshop.Build();
        }

        private void Build()
        {
            var template = RuntimeSurfaceMaterials.OpaqueTemplate;
            if (template != null) _surface = new Material(template) { name = "RainbowFieldWorkshopSurface" };
            var center = new Vector2(-520f, 20f);
            AddNode(Fiber, "Ribbon Fiber", center + new Vector2(-31, -17),
                new Color(.28f, .82f, .54f), PrimitiveType.Cube);
            AddNode(Resin, "Prism Resin", new Vector2(-85f, 8f),
                new Color(.98f, .47f, .29f), PrimitiveType.Sphere, true);
            AddNode(Coil, "Spring Coil", new Vector2(-105f, 50f),
                new Color(.98f, .74f, .26f), PrimitiveType.Cylinder, true);
            AddNode(Petal, "Wind Petal", center + new Vector2(34, 18),
                new Color(.58f, .48f, .98f), PrimitiveType.Sphere);
            AddNode(Iron, "Iron Pebble", center + new Vector2(8, -38),
                new Color(.42f, .53f, .63f), PrimitiveType.Sphere);
            AddPad(center + new Vector2(-3f, 0f), "Ribbon Span", "rainbow_field_ribbon_span",
                new[] { Fiber, Resin }, new Color(.27f, .85f, .70f), false);
            AddPad(center + new Vector2(3f, 0f), "Wind Lift", "rainbow_field_wind_lift",
                new[] { Coil, Petal }, new Color(1f, .72f, .25f), true);
        }

        private void AddNode(string id, string title, Vector2 point, Color color, PrimitiveType shape,
            bool snapToWalkable = false)
        {
            var def = ScriptableObject.CreateInstance<CollectibleDefinition>();
            // CollectibleDefinition exposes serialized fields through its asset inspector.
            // Populate the same fields for runtime-created field material definitions.
            var data = new DefinitionData { id = id, displayName = title,
                description = title + " for field inventions.", category = CollectibleCategory.Material };
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(data), def);
            _definitions.Add(def);
            var node = new GameObject(title + " Patch");
            node.transform.SetParent(transform, true);
            var position = Ground(point.x, point.y);
            if (snapToWalkable) position = FindWalkablePatch(position);
            node.transform.position = position;
            var component = node.AddComponent<RainbowMaterialNode>();
            component.Setup(def, color, shape, _surface);
            _nodes.Add(component);
        }

        private static Vector3 FindWalkablePatch(Vector3 origin)
        {
            // Prefer the authored position, then nearby clear ground if scenery overlaps it.
            for (int i = 0; i < 9; i++)
            {
                float angle = (i - 1) * Mathf.PI / 4f;
                var p = origin + (i == 0 ? Vector3.zero :
                    new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 3f);
                if (!Physics.Raycast(p + Vector3.up * 35f, Vector3.down, out var hit, 80f,
                    SpaceAndCrafts.Player.SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                    || hit.normal.y < .78f) continue;
                p.y = hit.point.y;
                if (!Physics.CheckSphere(p + Vector3.up * 1.1f, .8f, ~0, QueryTriggerInteraction.Ignore))
                    return p + Vector3.up * .08f;
            }
            return origin;
        }

        private void AddPad(Vector2 point, string title, string id, string[] parts, Color color, bool lift)
        {
            var pad = new GameObject(title + " Bench");
            pad.transform.SetParent(transform, true);
            pad.transform.position = Ground(point.x, point.y);
            var component = pad.AddComponent<RainbowMaterialRecipePad>();
            component.Setup(this, title, id, parts, color, lift, _surface);
            _pads.Add(component);
        }

        internal static Vector3 Ground(float x, float z)
            => new Vector3(x, RainbowExpanseTerrain.HeightAt(x, z) + .08f, z);

        internal static void Piece(Transform parent, PrimitiveType shape, Vector3 local, Vector3 scale,
            Color color, Material surface)
        {
            var piece = GameObject.CreatePrimitive(shape);
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = local;
            piece.transform.localScale = scale;
            var collider = piece.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = piece.GetComponent<Renderer>();
            if (surface != null) renderer.sharedMaterial = surface;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }

        private void OnDestroy()
        {
            foreach (var def in _definitions) if (def != null) Destroy(def);
            if (_surface != null) Destroy(_surface);
        }
    }

    public sealed class RainbowMaterialNode : Interactable
    {
        private CollectibleDefinition _definition;
        private InventoryComponent _inventory;
        private Transform _art;
        private Collider _sensor;
        private Transform _discoveryCue;
        private bool _collected;
        public string MaterialId => _definition != null ? _definition.Id : string.Empty;
        public bool Collected => _collected;
        public override bool CanInteract => base.CanInteract && !_collected;
        public override string DisplayPrompt => _definition == null ? "Gather material" : "Gather " + _definition.DisplayName;

        private void OnEnable() => GameEvents.CollectibleAcquired += HandleMaterialAcquired;
        private void OnDisable() => GameEvents.CollectibleAcquired -= HandleMaterialAcquired;
        private void HandleMaterialAcquired(CollectibleDefinition definition)
        {
            if (definition != null && definition.Id == MaterialId) SetCollected(true);
        }

        internal void Setup(CollectibleDefinition definition, Color color, PrimitiveType shape, Material surface)
        {
            _definition = definition;
            _inventory = FindAnyObjectByType<InventoryComponent>();
            _art = new GameObject("Material Patch").transform;
            _art.SetParent(transform, false);
            var wood = new Color(.52f, .29f, .16f);
            RainbowMaterialWorkshop.Piece(_art, PrimitiveType.Cylinder, new Vector3(0,.1f,0),
                new Vector3(1.45f,.1f,1.45f), wood, surface);
            for (var i = 0; i < 3; i++)
            {
                var angle = i * Mathf.PI * 2f / 3f;
                RainbowMaterialWorkshop.Piece(_art, shape,
                    new Vector3(Mathf.Cos(angle)*.38f,.55f + i*.12f,Mathf.Sin(angle)*.38f),
                    new Vector3(.48f,.72f,.48f), color, surface);
            }
            if (MaterialId == RainbowMaterialWorkshop.Resin || MaterialId == RainbowMaterialWorkshop.Coil)
            {
                _discoveryCue = new GameObject("Starter material discovery cue").transform;
                _discoveryCue.SetParent(_art, false);
                var jewel = new GameObject("Floating material sign").transform;
                jewel.SetParent(_discoveryCue, false);
                jewel.localRotation = Quaternion.Euler(0f, 0f, 45f);
                RainbowMaterialWorkshop.Piece(jewel, PrimitiveType.Cube, Vector3.zero,
                    new Vector3(.25f, .25f, .25f), color, surface);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * .5f;
                    RainbowMaterialWorkshop.Piece(_discoveryCue, PrimitiveType.Sphere,
                        new Vector3(Mathf.Cos(a) * .46f, -.23f, Mathf.Sin(a) * .46f),
                        Vector3.one * .09f, color, surface);
                }
            }
            var trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true; trigger.center = Vector3.up * .65f; trigger.radius = 1.05f;
            _sensor = trigger;
            KinematicTriggerBody.EnsureFor(trigger);
            var restored = _inventory != null && _inventory.Has(MaterialId);
            if (!restored && PlayerProgressSave.ShouldRestoreSessionProgress)
                restored = PlayerProgressSave.Current.acquiredMaterialIds.Contains(MaterialId);
            SetCollected(restored);
        }

        private void Update()
        {
            if (_discoveryCue == null || _collected) return;
            float phase = Time.time * 1.6f + transform.position.x * .13f;
            _discoveryCue.localPosition = Vector3.up * (1.65f + Mathf.Sin(phase) * .12f);
            _discoveryCue.localRotation = Quaternion.Euler(0f, Time.time * 38f, 0f);
        }

        protected override void HandleInteract(GameObject interactor)
        {
            if (_definition == null || _collected) return;
            if (_inventory == null && interactor != null) _inventory = interactor.GetComponentInParent<InventoryComponent>();
            if (_inventory == null) _inventory = FindAnyObjectByType<InventoryComponent>();
            if (_inventory == null) { GameplayFeedback.Toast("Inventory is not ready."); return; }
            if (!_inventory.Has(MaterialId))
            {
                ProgressSaveBridge.Ensure();
                GameEvents.RaiseCollectibleAcquired(_definition);
                GameplayFeedback.Toast(_definition.DisplayName + " gathered. Open field crafting with B or Y.");
            }
            SetCollected(true);
        }

        private void SetCollected(bool value)
        {
            _collected = value;
            if (_art != null) _art.gameObject.SetActive(!value);
            if (_sensor != null) _sensor.enabled = !value;
        }
    }

    public sealed class RainbowMaterialRecipePad : Interactable
    {
        private RainbowMaterialWorkshop _workshop;
        private InventoryComponent _inventory;
        private LevelSession _session;
        private BuildAssemblyPresenter _presenter;
        private string _title, _id;
        private string[] _parts;
        private Color _color;
        private bool _lift, _built, _building;
        private GameObject _result;
        public string RecipeId => _id;
        public string Title => _title;
        public IReadOnlyList<string> RequiredMaterials => _parts;
        public bool Built => _built;
        public override bool CanInteract => base.CanInteract && !_built && !_building;
        public override string DisplayPrompt => _built ? _title + " built"
            : Ready() ? "Craft " + _title
            : _title + " · " + CollectibleNaming.BuildMissingMessage(_parts, Has);

        internal void Setup(RainbowMaterialWorkshop workshop, string title, string id,
            string[] parts, Color color, bool lift, Material surface)
        {
            _workshop = workshop; _title = title; _id = id; _parts = parts; _color = color; _lift = lift;
            _inventory = FindAnyObjectByType<InventoryComponent>();
            _session = FindAnyObjectByType<LevelSession>();
            _presenter = gameObject.AddComponent<BuildAssemblyPresenter>();
            var trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true; trigger.center = Vector3.up * .7f; trigger.radius = 1.25f;
            RainbowMaterialWorkshop.Piece(transform, PrimitiveType.Cylinder, new Vector3(0,.15f,0),
                new Vector3(1.65f,.15f,1.65f), new Color(.49f,.28f,.14f), surface);
            RainbowMaterialWorkshop.Piece(transform, PrimitiveType.Cube, new Vector3(0,.66f,0),
                new Vector3(1.5f,.23f,1.2f), color, surface);
            if (_session != null && _session.HasInvention(_id))
            {
                _built = true;
                if (!PlayerProgressSave.WasFieldAssembled(_id)) Deploy(true);
            }
        }

        private bool Has(string id) => _inventory != null && _inventory.Has(id);
        private bool Ready() => _inventory != null && _parts != null && _inventory.HasAll(_parts);

        // Field assembly unlocks the portable design without deploying the bench's
        // demonstration object at a distant location. BuildCompleted persists the
        // same invention unlock used by the normal bench and portable kit.
        public bool TryAssemblePortable(GameObject builder)
        {
            if (builder == null || _built || _building || !RainbowPortableCraftKit.Supports(_id)) return false;
            if (_inventory == null) _inventory = builder.GetComponentInParent<InventoryComponent>();
            if (_session == null) _session = FindAnyObjectByType<LevelSession>();
            if (_session == null || _session.HasInvention(_id) || !Ready()) return false;
            _built = true;
            PlayerProgressSave.MarkFieldAssembled(_id);
            GameEvents.RaiseBuildCompleted(_id);
            GameplayFeedback.Toast(_title + " assembled! Choose a place for it.");
            return true;
        }

        protected override void HandleInteract(GameObject interactor)
        {
            if (_inventory == null && interactor != null) _inventory = interactor.GetComponentInParent<InventoryComponent>();
            if (!Ready()) { GameplayFeedback.Toast(CollectibleNaming.BuildMissingMessage(_parts, Has)); return; }
            StartCoroutine(Assemble(interactor != null ? interactor.transform : null));
        }

        private IEnumerator Assemble(Transform builder)
        {
            _building = true;
            var recipe = new BuildRecipe { displayName = _title, inventionId = _id,
                requiredCollectibleIds = new List<string>(_parts), accentTint = _color };
            _presenter.PlayAssembly(recipe, builder);
            while (_presenter.IsAssembling) yield return null;
            _built = true; _building = false;
            Deploy(false);
            GameEvents.RaiseBuildCompleted(_id);
            GameplayFeedback.Toast(_title + " assembled! Try it nearby.");
        }

        private static Vector3 SurfaceAt(float x, float z)
        {
            var p = RainbowMaterialWorkshop.Ground(x, z);
            if (Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out var hit, 70f,
                    SpaceAndCrafts.Player.SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                p.y = hit.point.y;
            return p;
        }

        private void Deploy(bool immediate)
        {
            if (_result != null) return;
            var p = transform.position;
            _result = new GameObject(_title + " Field Invention");
            _result.transform.SetParent(_workshop.transform, true);
            if (_id == RainbowFieldPairInventions.SlingId || _id == RainbowFieldPairInventions.PrismId
                || _id == RainbowFieldPairInventions.JetId || _id == RainbowMagnetReel.Id)
            {
                if (_id == RainbowMagnetReel.Id)
                {
                    _result.transform.position = RainbowMaterialWorkshop.Ground(p.x, p.z + 9f);
                    _result.AddComponent<RainbowMagnetReel>();
                }
                else RainbowFieldPairInventions.Deploy(_result, p, _id);
                return;
            }
            if (_lift)
            {
                _result.transform.position = RainbowMaterialWorkshop.Ground(p.x, p.z + 9f);
                var trigger = _result.AddComponent<SphereCollider>();
                trigger.isTrigger = true; trigger.radius = 1.35f; trigger.center = Vector3.up * .9f;
                _result.AddComponent<CraftPinwheelBoost>().SetInventionId(_id);
            }
            else
            {
                _result.SetActive(false);
                var bridge = _result.AddComponent<CraftBridgeContraption>();
                bridge.SetInventionId(_id);
                Physics.SyncTransforms();
                var a = SurfaceAt(p.x - 3.5f, p.z + 9f) + Vector3.up * .06f;
                var b = SurfaceAt(p.x + 3.5f, p.z + 9f) + Vector3.up * .06f;
                var middle = SurfaceAt(p.x, p.z + 9f);
                float clearance = Mathf.Clamp(middle.y - (a.y + b.y) * .5f + .02f, 0f, .25f);
                a.y += clearance; b.y += clearance;
                bridge.ConfigureSpan(a, b);
                _result.SetActive(true);
                bridge.Deploy(immediate);
            }
            FieldInventionMotion.Attach(_result, _lift);
            if (_id == "rainbow_windcloth_lift" || _id == "rainbow_spring_span")
                RainbowFieldLearning.Attach(_result, _lift);
        }
    }
}
