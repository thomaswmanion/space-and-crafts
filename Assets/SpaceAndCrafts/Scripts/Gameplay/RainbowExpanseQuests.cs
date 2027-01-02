using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Independent, land-first field activities across the Rainbow expanse.</summary>
    public sealed class RainbowExpanseQuests : MonoBehaviour
    {
        private enum Action { Water, Pinwheel, Bridge, Pound, Phase, Visit }
        private sealed class Route
        {
            public string id, title;
            public Vector2 center;
            public Action[] actions;
            public int stage;
            public int mask;
            public bool AnyOrder;
            public Vector3[] positions = new Vector3[3];
            public ExpanceNode[] nodes = new ExpanceNode[3];
        }
        private readonly Route[] routes = new Route[4];
        private SplatMotor motor;
        private SplatAbilityController abilities;
        private LevelSession session;
        private SecretWonderRegistry registry;
        private RainbowSpoolLoom spoolLoom;
        private RainbowPaperwindSails paperwindSails;

        public int RouteCount => routes.Length;
        public string RouteName(int index) => routes[index]?.title;
        public int RouteStage(int index) => routes[index]?.stage ?? 0;
        public int RouteMask(int index) => routes[index]?.mask ?? 0;
        private static bool Ready(Route route, int i) => route.AnyOrder
            ? (route.mask & (1 << i)) == 0 : route.stage == i;
        public string RouteActionLabel(int route, int stage) => routes[route].actions[stage] switch
        {
            Action.Water => "Spray water", Action.Pinwheel => "Fit and ride the pinwheel",
            Action.Bridge => "Fit and cross the bridge", Action.Pound => "Ground pound",
            Action.Phase => "Phase through the station", _ => "Visit the station"
        };
        public string RouteInstruction(int index)
        {
            var route = routes[index];
            if (route == null || route.stage >= 3) return "Restored";
            if (route.AnyOrder) return "Choose any station · " + route.stage + "/3 restored";
            return RouteActionLabel(index, route.stage);
        }
        public Interactable RouteStation(int route, int stage) => routes[route]?.nodes[stage];
        public Vector3 RouteTarget(int index)
        {
            var route = routes[index];
            if (route == null) return transform.position;
            if (route.AnyOrder && route.stage < 3)
            {
                int best = -1;
                float distance = float.PositiveInfinity;
                for (int i = 0; i < 3; i++)
                {
                    if (!Ready(route, i)) continue;
                    float d = motor != null ? (motor.transform.position - route.positions[i]).sqrMagnitude : i;
                    if (d < distance) { best = i; distance = d; }
                }
                if (best >= 0) return route.positions[best];
            }
            return route.positions[Mathf.Min(route.stage, 2)];
        }

        public static void Create(Transform parent)
        {
            if (parent.Find("RainbowExpanseQuests") != null) return;
            var host = new GameObject("RainbowExpanseQuests");
            host.transform.SetParent(parent, true);
            var quests = host.AddComponent<RainbowExpanseQuests>();
            quests.Build();
        }

        private void Build()
        {
            registry = SecretWonderRegistry.Ensure();
            routes[0] = Make("arrival_expanse_spool", "Spool Meadow Loom", -210, 160,
                Action.Visit, Action.Pinwheel, Action.Pound);
            routes[0].AnyOrder = true;
            routes[1] = Make("arrival_expanse_sails", "Paperwind Sailworks", -420, -180,
                Action.Water, Action.Bridge, Action.Visit);
            routes[1].AnyOrder = true;
            routes[2] = Make("arrival_expanse_orchard", "Prism Orchard", -620, 230,
                Action.Water, Action.Water, Action.Pinwheel);
            routes[3] = Make("arrival_expanse_lantern", "Lantern Basin Lights", -820, -160,
                Action.Phase, Action.Water, Action.Pound);
            for (int r = 0; r < routes.Length; r++)
            {
                var route = routes[r];
                bool claimed = registry.RestoreSavedClaim(route.id);
                int saved = PlayerProgressSave.ShouldRestoreSessionProgress
                    ? PlayerProgressSave.GetFieldQuestStage(route.id) : 0;
                if (route.AnyOrder)
                {
                    // Legacy route stages remain readable. New station masks use a separate key.
                    int mask = PlayerProgressSave.ShouldRestoreSessionProgress
                        ? PlayerProgressSave.GetFieldQuestStage(route.id + "_stations") : 0;
                    route.mask = claimed ? 7 : mask != 0 ? mask
                        : (1 << Mathf.Clamp(saved, 0, 3)) - 1;
                    for (int i = 0; i < 3; i++)
                        if ((route.mask & (1 << i)) != 0) route.stage++;
                }
                else
                {
                    route.stage = claimed ? 3 : Mathf.Clamp(saved, 0, 3);
                    route.mask = (1 << route.stage) - 1;
                }
                for (int i = 0; i < 3; i++)
                {
                    float x = route.center.x + (i - 1) * 14f;
                    float z = route.center.y + (i == 1 ? 7f : 0f);
                    float y = RainbowExpanseTerrain.HeightAt(x, z);
                    var point = new Vector3(x, y, z);
                    if (Physics.Raycast(point + Vector3.up * 30f, Vector3.down, out var hit, 70f,
                            SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                        point = hit.point;
                    route.positions[i] = point;
                    var node = new GameObject(route.title + " " + (i + 1));
                    node.transform.SetParent(transform, true);
                    node.transform.position = point;
                    route.nodes[i] = node.AddComponent<ExpanceNode>();
                    route.nodes[i].Setup(this, r, i, route.title, route.actions[i]);
                    route.nodes[i].Show((route.mask & (1 << i)) != 0 ? 2 : Ready(route, i) ? 1 : 0);
                }
                if (r == 0)
                {
                    var art = RainbowSpoolTrailArt.Create(transform, route.positions);
                    art.SetMask(route.mask);
                    var center = new Vector3(route.center.x, RainbowExpanseTerrain.HeightAt(route.center.x, route.center.y),
                        route.center.y + 3f);
                    if (Physics.Raycast(center + Vector3.up * 20f, Vector3.down, out var ground, 45f,
                        SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                        center = ground.point;
                    spoolLoom = RainbowSpoolLoom.Create(transform, center);
                    spoolLoom.SetMask(route.mask);
                }
                if (r == 1)
                {
                    var center = new Vector3(route.center.x, RainbowExpanseTerrain.HeightAt(route.center.x, route.center.y),
                        route.center.y + 3f);
                    if (Physics.Raycast(center + Vector3.up * 20f, Vector3.down, out var ground, 45f,
                        SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                        center = ground.point;
                    paperwindSails = RainbowPaperwindSails.Create(transform, center);
                    paperwindSails.SetMask(route.mask);
                }
            }
        }

        private static Route Make(string id, string title, float x, float z, params Action[] actions)
            => new Route { id = id, title = title, center = new Vector2(x, z), actions = actions };

        private void OnEnable()
        {
            motor = FindAnyObjectByType<SplatMotor>();
            if (motor != null) motor.Landed += OnLanded;
        }
        private void OnDisable() { if (motor != null) motor.Landed -= OnLanded; }
        private void Update()
        {
            if (motor == null)
            {
                motor = FindAnyObjectByType<SplatMotor>();
                if (motor != null) motor.Landed += OnLanded;
            }
            if (motor == null) return;
            if (abilities == null) abilities = motor.GetComponent<SplatAbilityController>();
            if (session == null) session = FindAnyObjectByType<LevelSession>();
            for (int r = 0; r < routes.Length; r++)
            {
                var route = routes[r];
                if (route == null || route.stage >= 3) continue;
                for (int i = 0; i < 3; i++)
                {
                    if (!Ready(route, i)) continue;
                    var action = route.actions[i];
                    if (action == Action.Phase)
                    {
                        if (route.nodes[i].HasPhasedAcross(motor, abilities)) Advance(r, i, action);
                        continue;
                    }
                    if (action != Action.Visit || !motor.IsGrounded) continue;
                    var delta = motor.transform.position - route.positions[i];
                    if (Mathf.Abs(motor.GroundSupportPoint.y - route.positions[i].y) < 1.8f
                        && Vector3.ProjectOnPlane(delta, Vector3.up).sqrMagnitude < 2.25f)
                        Advance(r, i, action);
                }
            }
        }
        private void OnLanded()
        {
            if (motor == null || !motor.IsGroundPounding) return;
            for (int r = 0; r < routes.Length; r++)
            {
                var route = routes[r];
                if (route == null || route.stage >= 3) continue;
                for (int i = 0; i < 3; i++)
                {
                    if (!Ready(route, i) || route.actions[i] != Action.Pound) continue;
                    var delta = motor.transform.position - route.positions[i];
                    if (Mathf.Abs(motor.GroundSupportPoint.y - route.positions[i].y) < 1.8f
                        && Vector3.ProjectOnPlane(delta, Vector3.up).sqrMagnitude < 2.25f)
                        Advance(r, i, Action.Pound);
                }
            }
        }
        private bool Advance(int r, int i, Action action)
        {
            var route = routes[r];
            if (!Ready(route, i) || route.actions[i] != action) return false;
            if (action == Action.Pinwheel || action == Action.Bridge)
            {
                if (session == null) session = FindAnyObjectByType<LevelSession>();
                string invention = action == Action.Pinwheel ? "craft_pinwheel_boost" : "craft_ribbon_bridge";
                if (session == null || !session.HasInvention(invention))
                {
                    GameplayFeedback.Toast(action == Action.Pinwheel ? "Craft the Paper Pinwheel first." : "Craft the Ribbon Bridge first.");
                    return false;
                }
            }
            if (route.stage == 0) LocalPlayClock.BeginOptionalActivity(route.id, route.positions[i]);
            route.mask |= 1 << i;
            route.stage++;
            PlayerProgressSave.RecordFieldQuestStage(route.AnyOrder ? route.id + "_stations" : route.id, route.AnyOrder ? route.mask : route.stage);
            if (route.stage == 3)
            {
                ProgressSaveBridge.Ensure();
                registry.TryClaim(route.id);
                LocalPlayClock.CompleteOptionalActivity(route.id);
                GameplayFeedback.Toast(route.title + " restored! Discovery recorded.");
            }
            else
            {
                LocalPlayClock.BeginOptionalActivity(route.id, RouteTarget(r));
                GameplayFeedback.Toast(route.title + (route.AnyOrder
                    ? " · Choose another gold station." : " · Follow the next gold marker."));
            }
            for (int n = 0; n < 3; n++)
                route.nodes[n].Show((route.mask & (1 << n)) != 0 ? 2 : Ready(route, n) ? 1 : 0);
            if (route.AnyOrder)
            {
                if (r == 0) GetComponentInChildren<RainbowSpoolTrailArt>()?.SetMask(route.mask);
                if (r == 0) spoolLoom?.SetMask(route.mask);
                if (r == 1) paperwindSails?.SetMask(route.mask);
            }
            return true;
        }

        private sealed class ExpanceNode : Interactable, IWaterReactiveCraft
        {
            private RainbowExpanseQuests owner;
            private int route, index, state = -1;
            private Action action;
            private Renderer marker;
            private TextMesh label;
            private MaterialPropertyBlock block;
            private Transform vane;
            public override bool CanInteract => base.CanInteract && state == 1
                && (action == Action.Pinwheel || action == Action.Bridge);
            public override string DisplayPrompt => action == Action.Pinwheel ? "Fit the Paper Pinwheel" : "Fit the Ribbon Bridge";
            public void Setup(RainbowExpanseQuests host, int r, int i, string title, Action kind)
            {
                owner = host; route = r; index = i; action = kind;
                var collider = gameObject.AddComponent<SphereCollider>();
                collider.isTrigger = true; collider.center = Vector3.up * .85f; collider.radius = 1.2f;
                var basePiece = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                basePiece.name = "Field station base";
                basePiece.transform.SetParent(transform, false);
                basePiece.transform.localPosition = Vector3.up * .07f;
                basePiece.transform.localScale = new Vector3(1.2f,.07f,1.2f);
                basePiece.GetComponent<Collider>().enabled = false;
                var template = RuntimeSurfaceMaterials.OpaqueTemplate;
                if (template != null) basePiece.GetComponent<Renderer>().sharedMaterial = template;
                vane = new GameObject("Field station vane").transform;
                vane.SetParent(transform, false);
                vane.localPosition = Vector3.up * 1.3f;
                var gem = GameObject.CreatePrimitive(PrimitiveType.Cube);
                gem.transform.SetParent(vane, false);
                gem.transform.localRotation = Quaternion.Euler(25, 45, 45);
                gem.transform.localScale = Vector3.one * .65f;
                gem.GetComponent<Collider>().enabled = false;
                marker = gem.GetComponent<Renderer>();
                if (template != null) marker.sharedMaterial = template;
                block = new MaterialPropertyBlock();
                var text = new GameObject("Station instruction").transform;
                text.SetParent(transform, false);
                text.localPosition = Vector3.up * 2.3f;
                label = text.gameObject.AddComponent<TextMesh>();
                label.text = title + "\n" + (index + 1) + " · " + KindText(kind);
                label.fontSize = 48; label.characterSize = .035f;
                label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center;
                var backing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                backing.name = "Instruction backing";
                backing.transform.SetParent(text, false);
                backing.transform.localPosition = new Vector3(0f, 0f, .06f);
                backing.transform.localScale = new Vector3(4.4f, .85f, .025f);
                backing.GetComponent<Collider>().enabled = false;
                var backingRenderer = backing.GetComponent<Renderer>();
                if (template != null) backingRenderer.sharedMaterial = template;
                var backingColor = new MaterialPropertyBlock();
                backingColor.SetColor("_BaseColor", new Color(.07f,.10f,.17f));
                backingColor.SetColor("_Color", new Color(.07f,.10f,.17f));
                backingRenderer.SetPropertyBlock(backingColor);
                text.gameObject.AddComponent<ScreenSafeWorldLabel>();
                if (kind == Action.Phase) BuildPhaseGate(template);
            }

            private int phaseSide;
            private void BuildPhaseGate(Material template)
            {
                var gate = new GameObject("Paper phase gate").transform;
                gate.SetParent(transform, false);
                var collider = gate.gameObject.AddComponent<BoxCollider>();
                collider.center = Vector3.up * 1.3f;
                collider.size = new Vector3(3.2f, 2.6f, .22f);
                for (int i = -2; i <= 2; i++)
                {
                    var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    panel.transform.SetParent(gate, false);
                    panel.transform.localPosition = new Vector3(i * .62f, 1.3f, 0f);
                    panel.transform.localScale = new Vector3(.56f, 2.5f, .16f);
                    panel.GetComponent<Collider>().enabled = false;
                    var renderer = panel.GetComponent<Renderer>();
                    if (template != null) renderer.sharedMaterial = template;
                    var tint = new MaterialPropertyBlock();
                    tint.SetColor("_BaseColor", new Color(.54f,.39f,.83f));
                    tint.SetColor("_Color", new Color(.54f,.39f,.83f));
                    renderer.SetPropertyBlock(tint);
                }
                gate.gameObject.AddComponent<PhaseableCraftBarrier>();
            }

            public bool HasPhasedAcross(SplatMotor player, SplatAbilityController skill)
            {
                if (player == null || skill == null || !skill.IsPhased)
                { phaseSide = 0; return false; }
                var delta = player.transform.position - transform.position;
                if (Mathf.Abs(player.GroundSupportPoint.y - transform.position.y) > 2f
                    || Mathf.Abs(delta.x) > 1.5f || Mathf.Abs(delta.z) > 2.3f)
                { phaseSide = 0; return false; }
                if (phaseSide == 0 && Mathf.Abs(delta.z) > .55f)
                    phaseSide = delta.z > 0f ? 1 : -1;
                // A fast crossing can skip the narrow center band between Updates.
                // Both sides must still be observed within the gate's width while phased.
                return phaseSide != 0 && delta.z * phaseSide < -.55f;
            }
            private static string KindText(Action kind) => kind == Action.Water ? "Water"
                : kind == Action.Pinwheel ? "Pinwheel" : kind == Action.Bridge ? "Bridge"
                : kind == Action.Pound ? "Ground pound" : kind == Action.Phase ? "Phase" : "Visit";
            public void Show(int value)
            {
                state = value;
                if (value == 2 && owner != null && owner.routes[route].AnyOrder && fitted == null)
                {
                    if (action == Action.Pinwheel) CreatePinwheel();
                    if (action == Action.Bridge) CreateBridge();
                }
                if (marker == null) return;
                var color = value == 1 ? new Color(1f,.72f,.2f) : value == 2
                    ? new Color(.22f,.85f,.65f) : new Color(.38f,.43f,.56f);
                block.SetColor("_BaseColor", color); block.SetColor("_Color", color);
                marker.SetPropertyBlock(block);
                if (label != null) label.color = value == 1 ? new Color(1f,.82f,.35f)
                    : value == 2 ? new Color(.48f,1f,.77f) : new Color(1f,.92f,.72f);
            }
            private GameObject fitted;
            private bool entered, crossed;
            protected override void HandleInteract(GameObject interactor)
            {
                if (fitted != null) return;
                string id = action == Action.Pinwheel ? "craft_pinwheel_boost" : "craft_ribbon_bridge";
                if (owner.session == null) owner.session = FindAnyObjectByType<LevelSession>();
                if (owner.session == null || !owner.session.HasInvention(id))
                {
                    GameplayFeedback.Toast("Craft the " + (action == Action.Pinwheel ? "Paper Pinwheel" : "Ribbon Bridge") + " first.");
                    return;
                }
                if (action == Action.Pinwheel)
                {
                    CreatePinwheel();
                }
                else
                {
                    CreateBridge();
                }
                fitted.SetActive(true);
                GameplayFeedback.Toast(action == Action.Pinwheel ? "Step into the pinwheel to ride it." : "Walk from one end of the bridge to the other.");
            }
            private void CreateBridge()
            {
                fitted = new GameObject("QuestBridge");
                fitted.SetActive(false);
                fitted.transform.SetParent(transform, false);
                var bridge = fitted.AddComponent<CraftBridgeContraption>();
                bridge.SetInventionId("craft_ribbon_bridge");
                var a = StationSurface(transform.position - Vector3.forward * 3.5f);
                var b = StationSurface(transform.position + Vector3.forward * 3.5f);
                var middle = StationSurface(transform.position);
                a.y += .06f; b.y += .06f;
                float clearance = Mathf.Clamp(middle.y - (a.y + b.y) * .5f + .02f, 0f, .25f);
                a.y += clearance; b.y += clearance;
                bridge.ConfigureSpan(a, b);
                fitted.SetActive(true);
                bridge.Deploy(true);
            }
            private void CreatePinwheel()
            {
                fitted = new GameObject("QuestPinwheel");
                fitted.SetActive(false);
                fitted.transform.SetParent(transform, false);
                fitted.transform.localPosition = Vector3.up * .15f + Vector3.forward * .5f;
                var trigger = fitted.AddComponent<SphereCollider>();
                trigger.isTrigger = true; trigger.radius = 1.35f; trigger.center = Vector3.up * .9f;
                var boost = fitted.AddComponent<CraftPinwheelBoost>();
                boost.SetInventionId("craft_pinwheel_boost");
                boost.Boosted += OnQuestBoost;
                fitted.SetActive(true);
            }
            private static Vector3 StationSurface(Vector3 point)
            {
                if (Physics.Raycast(point + Vector3.up * 5f, Vector3.down, out var hit, 12f,
                        SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                    point.y = hit.point.y;
                return point;
            }
            private void OnQuestBoost(SplatMotor who)
            {
                if (who == owner.motor) owner.Advance(route, index, Action.Pinwheel);
            }
            private void CheckBridge()
            {
                if (action != Action.Bridge || fitted == null || owner.motor == null || !owner.motor.IsGrounded) return;
                var motor = owner.motor;
                var cc = motor.GetComponent<CharacterController>();
                if (cc == null) return;
                var feet = motor.transform.position;
                feet.y = cc.bounds.min.y;
                if (!Physics.Raycast(feet + Vector3.up * .2f, Vector3.down, out var hit, .8f, ~0,
                    QueryTriggerInteraction.Ignore) || !hit.transform.IsChildOf(fitted.transform)) return;
                float along = Vector3.Dot(feet - transform.position, Vector3.forward);
                if (along < -1.8f) entered = true;
                if (entered && Mathf.Abs(along) < 1f) crossed = true;
                if (crossed && along > 1.8f) owner.Advance(route, index, Action.Bridge);
            }
            public bool ReceiveWaterShot(Vector3 point, Vector3 direction, float stagger)
                => owner != null && owner.Advance(route, index, Action.Water);
            private void Update()
            {
                if (state == 1) CheckBridge();
                if (vane != null && state == 1) vane.Rotate(0, 65f * Time.deltaTime, 0, Space.Self);

            }
        }
    }
}
