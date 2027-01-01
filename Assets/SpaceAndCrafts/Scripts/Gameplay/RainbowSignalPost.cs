using SpaceAndCrafts.Core;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Optional Vesper signal network. Each repair is independently persistent.</summary>
    public sealed class RainbowSignalPost : Interactable
    {
        private const string PinId = "arrival_signal_pinwheel";
        private const string BridgeId = "arrival_signal_bridge";
        private const string FinalId = "arrival_signal_vesper";
        private int _stage;
        private SecretWonderBeacon _record;
        private LevelSession _session;
        private Transform _rotor;
        private Renderer _lamp;
        private Transform _readyMarker;
        private MaterialPropertyBlock _properties;
        private bool _lit;
        private SecretWonderRegistry _registry;
        private LineRenderer[] _links;
        private Material _linkMaterial;
        private Player.SplatMotor _player;
        private Transform _returnArrow;
        private Vector3 _returnJunction;
        public string PostId => _stage == 0 ? PinId : _stage == 1 ? BridgeId : FinalId;
        private float _refreshAt;

        public static void Create(Transform parent, Vector3 pinwheelPost, Vector3 bridgePost, Vector3 finalPost)
        {
            if (parent.Find("VesperSignalNetwork") != null) return;
            var network = new GameObject("VesperSignalNetwork").transform;
            network.SetParent(parent, false);
            Make(network, pinwheelPost, 0, PinId, "Pinwheel signal repaired!");
            Make(network, bridgePost, 1, BridgeId, "Bridge signal repaired!");
            Make(network, finalPost, 2, FinalId, "Vesper's signal is restored!");
        }

        private static void Make(Transform parent, Vector3 position, int stage, string id, string toast)
        {
            var go = new GameObject("SignalPost" + stage);
            go.SetActive(false);
            go.transform.SetParent(parent, true);
            go.transform.position = position;
            var post = go.AddComponent<RainbowSignalPost>();
            post._stage = stage;
            var record = new GameObject("SignalRecord");
            record.SetActive(false);
            record.transform.SetParent(go.transform, false);
            post._record = record.AddComponent<SecretWonderBeacon>();
            post._record.ConfigureManual(id, toast);
            record.SetActive(true);

            var trigger = go.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 1.35f;
            trigger.center = Vector3.up * 0.8f;
            var wood = new Color(0.52f, 0.29f, 0.14f);
            Piece(go.transform, PrimitiveType.Cylinder, Vector3.up * 0.1f, new Vector3(0.48f, 0.1f, 0.48f), wood);
            Piece(go.transform, PrimitiveType.Cylinder, Vector3.up * 0.8f, new Vector3(0.12f, 0.75f, 0.12f), wood);
            // Raised shapes identify the required invention without relying on color.
            var sign = new GameObject("CraftSymbol").transform;
            sign.SetParent(go.transform, false);
            sign.localPosition = new Vector3(0f, 0.88f, -0.15f);
            var ink = new Color(1f, 0.83f, 0.45f);
            Piece(sign, PrimitiveType.Cube, Vector3.zero, new Vector3(0.66f, 0.55f, 0.09f), wood);
            if (stage == 0)
            {
                for (int i = 0; i < 4; i++)
                {
                    var blade = new GameObject("PinwheelBlade").transform;
                    blade.SetParent(sign, false);
                    blade.localRotation = Quaternion.Euler(0f, 0f, i * 90f);
                    Piece(blade, PrimitiveType.Cube, new Vector3(0.06f, 0.11f, -0.065f),
                        new Vector3(0.11f, 0.17f, 0.04f), ink);
                }
            }
            else if (stage == 1)
            {
                for (int i = -1; i <= 1; i++)
                    Piece(sign, PrimitiveType.Cube, new Vector3(i * 0.17f, 0f, -0.065f),
                        new Vector3(0.12f, 0.37f, 0.04f), ink);
            }
            else
            {
                for (int i = -1; i <= 1; i++)
                    Piece(sign, PrimitiveType.Sphere, new Vector3(i * 0.18f, 0f, -0.07f),
                        Vector3.one * 0.13f, ink);
            }
            post._readyMarker = new GameObject("ReadyFlag").transform;
            post._readyMarker.SetParent(go.transform, false);
            post._readyMarker.localPosition = new Vector3(0.48f, 1.45f, 0f);
            Piece(post._readyMarker, PrimitiveType.Cube, Vector3.zero,
                new Vector3(0.48f, 0.21f, 0.07f), ink);
            post._readyMarker.gameObject.SetActive(false);
            post._rotor = new GameObject("SignalWheel").transform;
            post._rotor.SetParent(go.transform, false);
            post._rotor.localPosition = Vector3.up * 1.65f;
            for (var i = 0; i < 4; i++)
            {
                var arm = new GameObject("Fold").transform;
                arm.SetParent(post._rotor, false);
                arm.localRotation = Quaternion.Euler(0, 0, i * 90);
                Piece(arm, PrimitiveType.Cube, new Vector3(0.13f, 0.28f, 0),
                    new Vector3(0.21f, 0.43f, 0.07f), Color.HSVToRGB(i / 4f, 0.65f, 1f));
            }
            post._lamp = Piece(post._rotor, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.24f,
                new Color(1f, 0.72f, 0.24f));
            if (stage == 0)
            {
                // The regional trail begins at the central junction near Creekside.
                var junction = RainbowExpanseWayfinding.TrailPoint(0, 0f);
                post._returnJunction = new Vector3(junction.x, position.y, junction.y);
                post._returnArrow = new GameObject("CentralTrailArrow").transform;
                post._returnArrow.SetParent(go.transform, false);
                post._returnArrow.localPosition = Vector3.up * 2.05f;
                var direction = Vector3.ProjectOnPlane(post._returnJunction - position, Vector3.up);
                if (direction.sqrMagnitude > 0.01f)
                    post._returnArrow.rotation = Quaternion.LookRotation(direction, Vector3.up);
                Piece(post._returnArrow, PrimitiveType.Cube, Vector3.back * 0.2f,
                    new Vector3(0.12f, 0.09f, 0.65f), ink);
                for (int side = -1; side <= 1; side += 2)
                {
                    var wing = new GameObject("ArrowWing").transform;
                    wing.SetParent(post._returnArrow, false);
                    wing.localPosition = new Vector3(side * 0.14f, 0f, 0.11f);
                    wing.localRotation = Quaternion.Euler(0f, -side * 42f, 0f);
                    Piece(wing, PrimitiveType.Cube, Vector3.zero, new Vector3(0.1f, 0.09f, 0.4f), ink);
                }
                post._returnArrow.gameObject.SetActive(false);
            }
            post._properties = new MaterialPropertyBlock();
            go.SetActive(true);
        }

        private static Renderer Piece(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = pos;
            obj.transform.localScale = scale;
            var col = obj.GetComponent<Collider>();
            if (col != null) { col.enabled = false; Destroy(col); }
            var props = new MaterialPropertyBlock();
            props.SetColor("_BaseColor", color);
            props.SetColor("_Color", color);
            var renderer = obj.GetComponent<Renderer>();
            if (SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate != null)
                renderer.sharedMaterial = SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate;
            renderer.SetPropertyBlock(props);
            return renderer;
        }

        private SecretWonderRegistry Registry => _registry != null ? _registry
            : (_registry = SecretWonderRegistry.Ensure());
        private bool Repaired => Registry.HasClaimed(PostId);

        private bool Ready
        {
            get
            {
                if (_session == null) _session = FindAnyObjectByType<LevelSession>();
                if (_stage == 2)
                {
                    var registry = Registry;
                    return registry.HasClaimed(PinId) && registry.HasClaimed(BridgeId);
                }
                return _session != null && _session.HasInvention(_stage == 0
                    ? "craft_pinwheel_boost" : "craft_ribbon_bridge");
            }
        }

        public override string DisplayPrompt
        {
            get
            {
                if (Repaired) return _stage == 0 ? "Signal powered · Central trail this way"
                    : _stage == 2 ? "Vesper signal restored" : "Signal repaired";
                if (Ready) return _stage == 0 ? "Power post with Paper Pinwheel"
                    : _stage == 2 ? "Restore Vesper's signal" : "Repair signal post";
                return _stage == 0 ? "Signal needs Paper Pinwheel"
                    : _stage == 1 ? "Signal needs Rainbow Ribbon Bridge" : "Repair both signal posts first";
            }
        }

        protected override void HandleInteract(GameObject interactor)
        {
            if (Repaired || _record == null) return;
            if (!Ready)
            {
                GameplayFeedback.Toast(_stage == 0 ? "Build a Paper Pinwheel at the Workshop."
                    : _stage == 1 ? "Build a Rainbow Ribbon Bridge at the Workshop."
                    : "Repair the Pinwheel and Bridge posts to restore Vesper's signal.");
                return;
            }
            if (!_record.ClaimManually()) return;
            _refreshAt = 0f;
            if (_stage == 0)
            {
                GameplayFeedback.Toast("Pinwheel signal powered! Follow the gold arrow back to the central trail.");
                return;
            }
            GameplayFeedback.Toast(_stage == 2 ? "Vesper's three-tap signal is restored!"
                : "Signal restored! The Castle gate has power.");
        }

        private void Update()
        {
            if (_rotor == null) return;
            if (Time.unscaledTime >= _refreshAt)
            {
                _refreshAt = Time.unscaledTime + 0.4f;
                _lit = Repaired;
                if (_returnArrow != null) _returnArrow.gameObject.SetActive(_lit);
                if (_readyMarker != null) _readyMarker.gameObject.SetActive(!_lit && Ready);
                if (_lamp != null && _properties != null)
                {
                    _lamp.GetPropertyBlock(_properties);
                    var color = _lit ? new Color(0.4f, 1f, 0.74f) : new Color(1f, 0.66f, 0.22f);
                    _properties.SetColor("_BaseColor", color);
                    _properties.SetColor("_Color", color);
                    _lamp.SetPropertyBlock(_properties);
                }
            }
            _rotor.Rotate(0f, 0f, (_lit ? 160f : 24f) * Time.deltaTime, Space.Self);
            if (_stage == 2) UpdateLinks();
        }

        private void UpdateLinks()
        {
            if (_links == null)
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) return;
                _linkMaterial = new Material(shader) { name = "VesperSignalLink" };
                _links = new LineRenderer[2];
                var posts = transform.parent.GetComponentsInChildren<RainbowSignalPost>(true);
                foreach (var post in posts)
                {
                    if (post._stage < 0 || post._stage > 1) continue;
                    var obj = new GameObject("SignalLink");
                    obj.transform.SetParent(transform, false);
                    var line = obj.AddComponent<LineRenderer>();
                    line.sharedMaterial = _linkMaterial;
                    line.useWorldSpace = true;
                    line.loop = true;
                    line.positionCount = 25;
                    line.startWidth = 0.045f;
                    line.endWidth = 0.045f;
                    line.startColor = new Color(0.4f, 0.95f, 0.8f, 0.72f);
                    line.endColor = new Color(1f, 0.77f, 0.3f, 0.9f);
                    line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    line.receiveShadows = false;
                    _links[post._stage] = line;
                    for (var i = 0; i < 25; i++)
                    {
                        var t = i / 24f;
                        // Two small rings around the final wheel record the
                        // repaired signals without cutting across the courtyard.
                        var angle = t * Mathf.PI * 2f;
                        var radius = 0.42f + post._stage * 0.13f;
                        line.SetPosition(i, transform.position + Vector3.up * (1.65f + post._stage * 0.1f)
                            + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
                    }
                }
            }
            if (_player == null) _player = FindAnyObjectByType<Player.SplatMotor>();
            var nearby = _player != null && (_player.transform.position - transform.position).sqrMagnitude < 81f;
            if (_links[0] != null) _links[0].enabled = nearby && Registry.HasClaimed(PinId);
            if (_links[1] != null) _links[1].enabled = nearby && Registry.HasClaimed(BridgeId);
        }

        private void OnDestroy()
        {
            if (_linkMaterial != null) Destroy(_linkMaterial);
        }
    }
}
