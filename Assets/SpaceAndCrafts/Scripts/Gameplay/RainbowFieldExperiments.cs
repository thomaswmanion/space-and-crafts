using System.Collections;
using System.Collections.Generic;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Optional field observations become recipes for useful inventions on open land.</summary>
    public sealed class RainbowFieldExperiments : MonoBehaviour
    {
        private Material _surface;
        private readonly List<RainbowExperimentBench> _benches = new();
        public int ExperimentCount => _benches.Count;
        public RainbowExperimentBench Experiment(int index) => _benches[index];

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowFieldExperiments") != null) return;
            var host = new GameObject("RainbowFieldExperiments");
            host.transform.SetParent(parent, true);
            var field = host.AddComponent<RainbowFieldExperiments>();
            var template = RuntimeSurfaceMaterials.OpaqueTemplate;
            if (template != null) field._surface = new Material(template) { name = "FieldExperimentSurface" };
            field.AddExperiment(new Vector2(-325f, 105f), "rainbow_field_tide", "Ribbon Span",
                "Water lens", "Folded reed", "Water bends light through the clear lens.",
                "Folded reeds spread weight across a span.", new Color(.25f, .84f, .74f), false);
            field.AddExperiment(new Vector2(-735f, 280f), "rainbow_field_wind", "Wind Lift",
                "Wind vane", "Spring coil", "The vane turns with the wind.",
                "A coiled spring stores energy when bent.", new Color(1f, .70f, .26f), true);
        }

        private void AddExperiment(Vector2 center, string id, string title, string first, string second,
            string firstNote, string secondNote, Color tint, bool lift)
        {
            var station = new GameObject(title + " Workshop");
            station.transform.SetParent(transform, true);
            station.transform.position = Ground(center.x, center.y);
            var bench = station.AddComponent<RainbowExperimentBench>();
            bench.Setup(this, id, title, first, second, tint, lift);
            _benches.Add(bench);
            AddObservation(bench, center + new Vector2(-9f, 5f), 0, first, firstNote, tint, !lift);
            AddObservation(bench, center + new Vector2(9f, 5f), 1, second, secondNote, tint, false);
        }

        private void AddObservation(RainbowExperimentBench bench, Vector2 point, int index,
            string title, string note, Color tint, bool water)
        {
            var obj = new GameObject(title + " Sample");
            obj.transform.SetParent(transform, true);
            obj.transform.position = Ground(point.x, point.y);
            var observation = obj.AddComponent<RainbowFieldObservation>();
            observation.Setup(bench, index, title, note, tint, water, _surface);
        }

        internal static Vector3 Ground(float x, float z)
            => new Vector3(x, RainbowExpanseTerrain.HeightAt(x, z) + .08f, z);

        internal void Piece(Transform parent, PrimitiveType shape, Vector3 position, Vector3 scale,
            Color color, bool solid = false, Quaternion? rotation = null)
            => Piece(parent, shape, position, scale, color, solid, _surface, rotation);

        internal static void Piece(Transform parent, PrimitiveType shape, Vector3 position, Vector3 scale,
            Color color, bool solid, Material surface, Quaternion? rotation = null)
        {
            var piece = GameObject.CreatePrimitive(shape);
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = position;
            piece.transform.localScale = scale;
            if (rotation.HasValue) piece.transform.localRotation = rotation.Value;
            var collider = piece.GetComponent<Collider>();
            if (!solid && collider != null) Destroy(collider);
            var renderer = piece.GetComponent<Renderer>();
            if (surface != null) renderer.sharedMaterial = surface;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }

        private void OnDestroy() { if (_surface != null) Destroy(_surface); }
    }

    public sealed class RainbowFieldObservation : Interactable, IWaterReactiveCraft
    {
        private RainbowExperimentBench _bench;
        private int _index;
        private string _title, _note;
        private bool _water;
        private Transform _sample;
        private bool _observed;

        public void Setup(RainbowExperimentBench bench, int index, string title, string note,
            Color tint, bool water, Material surface)
        {
            _bench = bench;
            _index = index;
            _title = title;
            _note = note;
            _water = water;
            _observed = bench.Observed(index);
            var collider = gameObject.AddComponent<SphereCollider>();
            collider.center = Vector3.up * 1.05f;
            collider.radius = .8f;
            collider.isTrigger = true;
            KinematicTriggerBody.EnsureFor(collider);
            var wood = new Color(.57f, .34f, .20f);
            RainbowFieldExperiments.Piece(transform, PrimitiveType.Cylinder, new Vector3(0,.12f,0),
                new Vector3(1.2f,.12f,1.2f), wood, false, surface);
            RainbowFieldExperiments.Piece(transform, PrimitiveType.Cylinder, new Vector3(0,.5f,0),
                new Vector3(.24f,.45f,.24f), wood, false, surface);
            _sample = new GameObject("Sample").transform;
            _sample.SetParent(transform, false);
            _sample.localPosition = Vector3.up * 1.12f;
            RainbowFieldExperiments.Piece(_sample, water ? PrimitiveType.Sphere : PrimitiveType.Cube,
                Vector3.zero, water ? Vector3.one : new Vector3(.70f,.70f,.70f), tint, false, surface);
        }

        public override string DisplayPrompt => _observed ? _title + " recorded"
            : _water ? "Spray the " + _title : "Study the " + _title;
        protected override void HandleInteract(GameObject interactor)
        {
            if (_water) { GameplayFeedback.Toast("Spray the " + _title + " to study it."); return; }
            Observe();
        }
        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
            => _water && Observe();

        private bool Observe()
        {
            if (_observed || _bench == null || !_bench.Record(_index)) return false;
            _observed = true;
            TempCraftSparkBurst.Spawn(transform.position + Vector3.up, 10, .4f);
            GameplayFeedback.Toast(_note + " Sample recorded.");
            return true;
        }

        private void Update()
        {
            if (_sample == null) return;
            _sample.localRotation = Quaternion.Euler(0f, Time.time * 38f, 0f);
        }
    }

    public sealed class RainbowExperimentBench : Interactable
    {
        private RainbowFieldExperiments _field;
        private string _id, _title, _first, _second;
        private Color _tint;
        private bool _lift, _built, _building;
        private readonly bool[] _observed = new bool[2];
        private BuildAssemblyPresenter _presenter;
        private Transform _reward;
        private LevelSession _session;
        private SecretWonderRegistry _registry;

        public string ExperimentId => _id;
        public bool Built => _built;
        public bool Observed(int index) => index >= 0 && index < 2 && _observed[index];
        public override bool CanInteract => base.CanInteract && !_built && !_building;
        public override string DisplayPrompt => _built ? _title + " built"
            : !_observed[0] ? _title + " · study " + _first
            : !_observed[1] ? _title + " · study " + _second : "Craft " + _title;

        internal void Setup(RainbowFieldExperiments field, string id, string title, string first,
            string second, Color tint, bool lift)
        {
            _field = field; _id = id; _title = title; _first = first; _second = second; _tint = tint; _lift = lift;
            _registry = SecretWonderRegistry.Ensure();
            _session = FindAnyObjectByType<LevelSession>();
            for (var i = 0; i < 2; i++)
                _observed[i] = _registry.RestoreSavedClaim(ObservationId(i)) || _registry.HasClaimed(ObservationId(i));
            _presenter = gameObject.AddComponent<BuildAssemblyPresenter>();
            var trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true; trigger.center = Vector3.up * .8f; trigger.radius = 1.5f;
            _field.Piece(transform, PrimitiveType.Cube, new Vector3(0,.65f,0), new Vector3(1.8f,.24f,1.3f), _tint);
            for (var i = -1; i <= 1; i += 2)
                _field.Piece(transform, PrimitiveType.Cylinder, new Vector3(i * .65f,.3f,0),
                    new Vector3(.19f,.3f,.19f), new Color(.57f,.34f,.20f));
            _field.Piece(transform, PrimitiveType.Cube, new Vector3(0,.82f,0), new Vector3(1.45f,.08f,1f),
                new Color(.18f,.45f,.76f));
            if (_session != null && _session.HasInvention(_id)) { _built = true; Deploy(true); }
        }

        private string ObservationId(int index) => _id + "_sample_" + index;
        internal bool Record(int index)
        {
            if (index < 0 || index >= 2 || _observed[index] || !_registry.TryClaim(ObservationId(index))) return false;
            _observed[index] = true;
            return true;
        }

        protected override void HandleInteract(GameObject interactor)
        {
            if (!_observed[0] || !_observed[1])
            {
                GameplayFeedback.Toast("Study both nearby samples to unlock " + _title + ".");
                return;
            }
            StartCoroutine(Craft(interactor != null ? interactor.transform : null));
        }

        private IEnumerator Craft(Transform builder)
        {
            _building = true;
            var recipe = new BuildRecipe { displayName = _title, inventionId = _id, accentTint = _tint,
                requiredCollectibleIds = new List<string> { ObservationId(0), ObservationId(1) } };
            _presenter.PlayAssembly(recipe, builder);
            while (_presenter.IsAssembling) yield return null;
            _built = true; _building = false;
            Deploy(false);
            GameEvents.RaiseBuildCompleted(_id);
            GameplayFeedback.Toast(_title + " assembled! Try it nearby.");
        }

        private void Deploy(bool immediate)
        {
            if (_reward != null) return;
            var p = transform.position;
            var root = new GameObject(_title + " Invention");
            root.transform.SetParent(_field.transform, true);
            _reward = root.transform;
            if (_lift)
            {
                _reward.position = RainbowFieldExperiments.Ground(p.x, p.z + 10f);
                _reward.rotation = Quaternion.LookRotation(Vector3.forward);
                var trigger = root.AddComponent<SphereCollider>();
                trigger.isTrigger = true; trigger.radius = 1.35f; trigger.center = Vector3.up * .9f;
                root.AddComponent<CraftPinwheelBoost>();
            }
            else
            {
                root.SetActive(false);
                var bridge = root.AddComponent<CraftBridgeContraption>();
                var a = RainbowFieldExperiments.Ground(p.x - 3.5f, p.z + 10f) + Vector3.up * .45f;
                var b = RainbowFieldExperiments.Ground(p.x + 3.5f, p.z + 10f) + Vector3.up * .45f;
                bridge.ConfigureSpan(a, b);
                root.SetActive(true);
                bridge.Deploy(immediate);
            }
        }
    }
}
