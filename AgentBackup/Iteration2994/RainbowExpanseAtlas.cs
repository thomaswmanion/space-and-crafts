using SpaceAndCrafts.Player;
using System.Collections;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Map, activity index and live waypoints for the Rainbow outer lands.</summary>
    public sealed class RainbowExpanseAtlas : MonoBehaviour
    {
        private enum Section { Regions, Quests, Materials, Benches }
        private static readonly string[] Tabs = { "Regions", "Quests", "Materials", "Benches" };
        private static readonly string[] Compass = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        private SplatMotor player;
        private Camera viewCamera;
        private Texture2D terrainMap;
        private RainbowExpanseQuests quests;
        private RainbowExpanseDiscoveryQuest discovery;
        private RainbowFieldInventionTrials trials;
        private RainbowWaterWheelLab waterWheel;
        private RainbowPortableSpanSites spanSites;
        private RainbowExpansePatrols patrols;
        private RainbowBreezewickQuest breezewick;
        private RainbowPortableCrossing portableCrossing;
        private RainbowCreekSurveyQuest creekSurvey;
        private RainbowBalanceGarden balanceGarden;
        private RainbowMaterialWorkshop workshop;
        private RainbowFieldDeposits deposits;
        private InventoryComponent inventory;
        private bool open;
        private Section section, waypointSection;
        private int selected = 1, waypoint = -1;
        private readonly bool[] visited = new bool[RainbowExpanseLandmarks.RegionCount];
        private GUIStyle heading, label, button;
        private Texture2D panelSurface, buttonSurface;
        private float nextScan;
        private float nextTrailUpdate;
        private Vector3 trailSteeringPoint;
        private bool followingTrail;
        private SplatInteractor interactor;
        private SplatAbilityController abilities;
        private GameplayPauseMenu pause;
        private bool motorEnabled, interactorEnabled, abilitiesEnabled, pauseEnabled, closing;
        private float oldTime;
        private CursorLockMode oldLock;
        private bool oldVisible;
        private Vector2 listScroll;
        private int lastListSelection = -1;
        private Section lastListSection;
        private bool hasMaterialWaypoint;
        private Vector3 materialWaypoint;

        public bool IsOpen => open;
        public static RainbowExpanseAtlas Create(Transform parent)
        {
            var existing = parent.Find("RainbowExpanseAtlas");
            if (existing != null) return existing.GetComponent<RainbowExpanseAtlas>();
            var go = new GameObject("RainbowExpanseAtlas");
            go.transform.SetParent(parent, false);
            return go.AddComponent<RainbowExpanseAtlas>();
        }
        public void OpenMap()
        {
            if (open || closing || player == null || Time.timeScale <= 0f || GameplayPauseMenu.IsPaused) return;
            var waystones = FindAnyObjectByType<RainbowWaystones>();
            if (waystones != null && waystones.IsOpen) return;
            var table = FindAnyObjectByType<RainbowCombinationTable>();
            if (table != null && table.IsOpen) return;
            if (terrainMap == null) terrainMap = RainbowAtlasTerrainMap.Create();
            interactor = FindAnyObjectByType<SplatInteractor>();
            abilities = FindAnyObjectByType<SplatAbilityController>();
            pause = FindAnyObjectByType<GameplayPauseMenu>();
            motorEnabled = player.enabled;
            interactorEnabled = interactor != null && interactor.enabled;
            abilitiesEnabled = abilities != null && abilities.enabled;
            pauseEnabled = pause != null && pause.enabled;
            oldTime = Time.timeScale; oldLock = Cursor.lockState; oldVisible = Cursor.visible;
            if (interactorEnabled) interactor.enabled = false;
            if (motorEnabled) player.enabled = false;
            if (abilitiesEnabled) abilities.enabled = false;
            if (pauseEnabled) pause.enabled = false;
            Time.timeScale = 0f; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            open = true;
        }
        public void CloseMap()
        {
            if (!open || closing) return;
            open = false; closing = true;
            StartCoroutine(RestoreNextFrame());
        }
        private IEnumerator RestoreNextFrame()
        {
            yield return null;
            RestoreControls();
        }
        private void RestoreControls()
        {
            if (!open && !closing) return;
            Time.timeScale = oldTime; Cursor.lockState = oldLock; Cursor.visible = oldVisible;
            if (motorEnabled && player != null) player.enabled = true;
            if (interactorEnabled && interactor != null) interactor.enabled = true;
            if (abilitiesEnabled && abilities != null) abilities.enabled = true;
            if (pauseEnabled && pause != null) pause.enabled = true;
            open = closing = false;
        }
        private void OnDestroy()
        {
            RestoreControls();
            RainbowWaypointIndicator.Release();
            if (terrainMap != null) Destroy(terrainMap);
            if (panelSurface != null) Destroy(panelSurface);
            if (buttonSurface != null) Destroy(buttonSurface);
        }

        private int Count(Section s)
        {
            switch (s)
            {
                case Section.Regions: return RainbowExpanseLandmarks.RegionCount;
                case Section.Quests: return (quests != null ? quests.RouteCount : 0) + (discovery != null ? 1 : 0) + (trials != null ? 2 : 0) + (waterWheel != null ? 1 : 0) + (spanSites != null ? spanSites.SiteCount : 0) + (patrols != null ? patrols.PatrolCount : 0) + (breezewick != null ? 1 : 0) + (portableCrossing != null ? 1 : 0) + (creekSurvey != null ? 1 : 0) + (balanceGarden != null ? 1 : 0);
                case Section.Materials: return workshop != null ? workshop.MaterialNodeCount : 0;
                case Section.Benches: return workshop != null ? workshop.RecipeCount : 0;
                default: return 0;
            }
        }
        private static string MaterialName(string id)
        {
            if (id == RainbowMaterialWorkshop.Fiber) return "Ribbon Fiber";
            if (id == RainbowMaterialWorkshop.Resin) return "Prism Resin";
            if (id == RainbowMaterialWorkshop.Coil) return "Spring Coil";
            if (id == RainbowMaterialWorkshop.Petal) return "Wind Petal";
            return id;
        }
        private static string BenchName(string id)
        {
            if (id == "rainbow_field_ribbon_span") return "Ribbon Span";
            if (id == "rainbow_field_wind_lift") return "Wind Lift";
            return id;
        }
        private bool FindMaterialTarget(int index, out Vector3 target)
        {
            target = default;
            if (workshop == null || index < 0 || index >= workshop.MaterialNodeCount) return false;
            var node = workshop.MaterialNode(index);
            if (node.Collected) return false;
            target = node.transform.position;
            if (deposits != null && player != null && deposits.TryNearest(node.MaterialId, player.transform.position, out var field)
                && (field - player.transform.position).sqrMagnitude < (target - player.transform.position).sqrMagnitude)
                target = field;
            return true;
        }
        public bool TrackMaterial(string id)
        {
            if (workshop == null) workshop = FindAnyObjectByType<RainbowMaterialWorkshop>();
            if (deposits == null) deposits = FindAnyObjectByType<RainbowFieldDeposits>();
            if (player == null) player = FindAnyObjectByType<SplatMotor>();
            if (workshop == null || player == null) return false;
            for (int i = 0; i < workshop.MaterialNodeCount; i++)
            {
                if (workshop.MaterialNode(i).MaterialId != id || !FindMaterialTarget(i, out var target)) continue;
                waypoint = i; waypointSection = Section.Materials;
                materialWaypoint = target; hasMaterialWaypoint = true;
                nextTrailUpdate = 0f; followingTrail = false;
                if (open) CloseMap();
                return true;
            }
            return false;
        }
        public bool TryGetTrackedMaterial(out string id, out Vector3 target)
        {
            id = null; target = default;
            if (!hasMaterialWaypoint || waypointSection != Section.Materials || waypoint < 0
                || workshop == null || waypoint >= workshop.MaterialNodeCount) return false;
            id = workshop.MaterialNode(waypoint).MaterialId; target = materialWaypoint;
            return true;
        }
        private Vector3 WaypointPosition() => waypointSection == Section.Materials && hasMaterialWaypoint
            ? materialWaypoint : Position(waypointSection, waypoint);
        private bool IsWaterWheel(int i) => waterWheel != null
            && i == (quests != null ? quests.RouteCount : 0) + (discovery != null ? 1 : 0) + (trials != null ? 2 : 0);
        private int SpanIndex(int i) => i - (quests != null ? quests.RouteCount : 0)
            - (discovery != null ? 1 : 0) - (trials != null ? 2 : 0) - (waterWheel != null ? 1 : 0);
        private bool IsSpan(int i) => spanSites != null && SpanIndex(i) >= 0 && SpanIndex(i) < spanSites.SiteCount;
        private int PatrolIndex(int i) => SpanIndex(i) - (spanSites != null ? spanSites.SiteCount : 0);
        private bool IsPatrol(int i) => patrols != null && PatrolIndex(i) >= 0 && PatrolIndex(i) < patrols.PatrolCount;
        private bool IsBreezewick(int i) => breezewick != null
            && PatrolIndex(i) == (patrols != null ? patrols.PatrolCount : 0);
        private bool IsPortableCrossing(int i) => portableCrossing != null
            && PatrolIndex(i) == (patrols != null ? patrols.PatrolCount : 0) + (breezewick != null ? 1 : 0);
        private bool IsCreekSurvey(int i) => creekSurvey != null
            && PatrolIndex(i) == (patrols != null ? patrols.PatrolCount : 0)
                + (breezewick != null ? 1 : 0) + (portableCrossing != null ? 1 : 0);
        private bool IsBalanceGarden(int i) => balanceGarden != null && i == Count(Section.Quests) - 1;
        private int TrialIndex(int i) => i - (quests != null ? quests.RouteCount : 0) - (discovery != null ? 1 : 0);
        private string Title(Section s, int i)
        {
            switch (s)
            {
                case Section.Regions: return RainbowExpanseLandmarks.RegionName(i);
                case Section.Quests:
                    if (IsBalanceGarden(i)) return RainbowBalanceGarden.Title;
                    if (IsCreekSurvey(i)) return RainbowCreekSurveyQuest.Title;
                    if (IsPortableCrossing(i)) return RainbowPortableCrossing.Title;
                    if (IsBreezewick(i)) return RainbowBreezewickQuest.Title;
                    if (IsPatrol(i)) return patrols.PatrolName(PatrolIndex(i));
                    if (IsWaterWheel(i)) return "Water Wheel Lab";
                    if (IsSpan(i)) return "Field Span · " + spanSites.SiteName(SpanIndex(i));
                    if (quests != null && i < quests.RouteCount) return quests.RouteName(i);
                    if (discovery != null && TrialIndex(i) < 0) return RainbowExpanseDiscoveryQuest.QuestName;
                    return RainbowFieldInventionTrials.Title(TrialIndex(i));
                case Section.Materials: return MaterialName(workshop.MaterialNode(i).MaterialId);
                case Section.Benches: return workshop.Recipe(i).Title;
                default: return "";
            }
        }
        private Vector3 Position(Section s, int i)
        {
            switch (s)
            {
                case Section.Regions: return RainbowExpanseLandmarks.RegionCenter(i);
                case Section.Quests:
                    if (IsBalanceGarden(i)) return balanceGarden.TargetPosition;
                    if (IsCreekSurvey(i)) return portableCrossing != null && !portableCrossing.IsComplete ? portableCrossing.TargetPosition : creekSurvey.TargetPosition;
                    if (IsPortableCrossing(i)) return portableCrossing.TargetPosition;
                    if (IsBreezewick(i)) return breezewick.Target;
                    if (IsPatrol(i)) return patrols.PatrolCenter(PatrolIndex(i));
                    if (IsWaterWheel(i)) return waterWheel.TargetPosition;
                    if (IsSpan(i)) return spanSites.Target(SpanIndex(i));
                    if (quests != null && i < quests.RouteCount) return quests.RouteTarget(i);
                    if (discovery != null && TrialIndex(i) < 0) return discovery.Target;
                    return trials.Target(TrialIndex(i));
                case Section.Materials: return FindMaterialTarget(i, out var target) ? target : workshop.MaterialNode(i).transform.position;
                case Section.Benches: return workshop.Recipe(i).transform.position;
                default: return Vector3.zero;
            }
        }
        private string Status(Section s, int i)
        {
            switch (s)
            {
                case Section.Regions: return visited[i] ? "Visited" : "Landmark";
                case Section.Quests:
                    if (IsBalanceGarden(i)) return balanceGarden.Instruction;
                    if (IsCreekSurvey(i))
                    {
                        if (creekSurvey.IsComplete) return "Survey complete";
                        if (portableCrossing != null && !portableCrossing.IsComplete) return "Complete the creek span crossing first";
                        int mask = creekSurvey.SurveyMask;
                        int count = (mask & 1) + ((mask >> 1) & 1) + ((mask >> 2) & 1);
                        return "Survey stations · " + count + "/3";
                    }
                    if (IsPortableCrossing(i)) return portableCrossing.IsComplete ? "Crossing explored" : "Place a Spring Span and walk across";
                    if (IsBreezewick(i))
                    {
                        if (breezewick.Stage >= 2) return "Crossing restored";
                        if (breezewick.Stage == 0) return "Ask the keeper for a request";
                        if (breezewick.Choice == 1) return "Step onto the Windcloth Lift";
                        if (breezewick.Choice == 2) return "Walk across the Spring Span";
                        return "Choose an owned craft at a plan stand";
                    }
                    if (IsPatrol(i)) return patrols.PatrolInstruction(PatrolIndex(i));
                    if (IsSpan(i)) return spanSites.IsActivated(SpanIndex(i)) ? "Span deployed" : "Deploy the Spring Span blueprint here";
                    if (IsWaterWheel(i)) return waterWheel.Stage >= 3 ? "Calibrated · 3/3" : "Water dial · " + waterWheel.Stage + "/3";
                    if (quests != null && i < quests.RouteCount)
                    {
                        int stage = quests.RouteStage(i);
                        return stage >= 3 ? "Complete · 3/3" : (stage + 1) + "/3 · " + quests.RouteInstruction(i);
                    }
                    if (discovery != null && TrialIndex(i) < 0)
                        return discovery.Progress >= 3 ? "Complete · 3/3" : "Water valves · " + discovery.Progress + "/3";
                    return trials.Completed(TrialIndex(i)) ? "Trial complete"
                        : TrialIndex(i) == 0 ? "Use Windcloth Lift to reach the landing" : "Walk across the Spring Span deck";
                case Section.Materials: return workshop.MaterialNode(i).Collected ? "Gathered" : "Gather with interact";
                case Section.Benches:
                    var pad = workshop.Recipe(i);
                    if (pad.Built) return "Built";
                    var parts = pad.RequiredMaterials;
                    if (parts == null) return "Recipe unavailable";
                    int owned = 0;
                    string names = "";
                    for (int n = 0; n < parts.Count; n++)
                    {
                        if (inventory != null && inventory.Has(parts[n])) owned++;
                        names += (n == 0 ? "" : " + ") + MaterialName(parts[n]);
                    }
                    return owned + "/" + parts.Count + " materials · " + names;
                default: return "";
            }
        }
        private void Update()
        {
            if (GameplayPauseMenu.IsPaused) return;
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 1f;
                if (player == null) player = FindAnyObjectByType<SplatMotor>();
                if (quests == null) quests = FindAnyObjectByType<RainbowExpanseQuests>();
                if (discovery == null) discovery = FindAnyObjectByType<RainbowExpanseDiscoveryQuest>();
                if (trials == null) trials = FindAnyObjectByType<RainbowFieldInventionTrials>();
                if (waterWheel == null) waterWheel = FindAnyObjectByType<RainbowWaterWheelLab>();
                if (spanSites == null) spanSites = FindAnyObjectByType<RainbowPortableSpanSites>();
                if (patrols == null) patrols = FindAnyObjectByType<RainbowExpansePatrols>();
                if (breezewick == null) breezewick = FindAnyObjectByType<RainbowBreezewickQuest>();
                if (portableCrossing == null) portableCrossing = FindAnyObjectByType<RainbowPortableCrossing>();
                if (creekSurvey == null) creekSurvey = FindAnyObjectByType<RainbowCreekSurveyQuest>();
                if (balanceGarden == null) balanceGarden = FindAnyObjectByType<RainbowBalanceGarden>();
                if (workshop == null) workshop = FindAnyObjectByType<RainbowMaterialWorkshop>();
                if (deposits == null) deposits = FindAnyObjectByType<RainbowFieldDeposits>();
                if (inventory == null) inventory = FindAnyObjectByType<InventoryComponent>();
                if (player != null)
                    for (int i = 0; i < visited.Length; i++)
                        if (Vector3.Distance(player.transform.position, RainbowExpanseLandmarks.RegionCenter(i)) < 18f)
                            visited[i] = true;
            }
            if (player == null) return;
            if (hasMaterialWaypoint && waypointSection == Section.Materials && waypoint >= 0
                && workshop != null && waypoint < workshop.MaterialNodeCount && workshop.MaterialNode(waypoint).Collected)
            { waypoint = -1; hasMaterialWaypoint = false; followingTrail = false; }
            if (!open && waypoint >= 0 && waypoint < Count(waypointSection)
                && Time.unscaledTime >= nextTrailUpdate)
            {
                nextTrailUpdate = Time.unscaledTime + .3f;
                var target = WaypointPosition();
                followingTrail = RainbowTrailNavigator.TryGetSteeringPoint(player.transform.position, target, out trailSteeringPoint)
                    && Vector3.ProjectOnPlane(target - player.transform.position, Vector3.up).sqrMagnitude > 35f * 35f;
            }
            var k = Keyboard.current;
            var g = Gamepad.current;
            var reader = player.GetComponent<SplatInputReader>();
            if (k != null && k.anyKey.wasPressedThisFrame) reader?.NotifyInputDeviceUsed(k);
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) reader?.NotifyInputDeviceUsed(Mouse.current);
            if (g != null && (g.selectButton.wasPressedThisFrame || g.startButton.wasPressedThisFrame
                || g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame
                || g.dpad.up.wasPressedThisFrame || g.dpad.down.wasPressedThisFrame
                || g.dpad.left.wasPressedThisFrame || g.dpad.right.wasPressedThisFrame)) reader?.NotifyInputDeviceUsed(g);
            if ((k != null && k.mKey.wasPressedThisFrame) || (g != null && g.selectButton.wasPressedThisFrame))
            {
                if (open) CloseMap(); else OpenMap();
            }
            if (!open) return;
            if ((k != null && k.pageUpKey.wasPressedThisFrame) || (g != null && g.dpad.left.wasPressedThisFrame))
                ChangeSection(-1);
            if ((k != null && k.pageDownKey.wasPressedThisFrame) || (g != null && g.dpad.right.wasPressedThisFrame))
                ChangeSection(1);
            if ((k != null && (k.leftArrowKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame))
                || (g != null && g.dpad.up.wasPressedThisFrame))
                Move(-1);
            if ((k != null && (k.rightArrowKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame))
                || (g != null && g.dpad.down.wasPressedThisFrame))
                Move(1);
            if ((k != null && k.enterKey.wasPressedThisFrame) || (g != null && g.buttonSouth.wasPressedThisFrame))
                SetWaypoint();
            if ((k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.buttonEast.wasPressedThisFrame)) CloseMap();
        }
        private void ChangeSection(int direction)
        {
            section = (Section)(((int)section + direction + Tabs.Length) % Tabs.Length);
            selected = 0;
        }
        private void Move(int direction)
        {
            int count = Count(section);
            if (count > 0) selected = (selected + direction + count) % count;
        }
        private void SetWaypoint()
        {
            if (selected < 0 || selected >= Count(section)) return;
            if (section == Section.Materials)
            {
                if (!TrackMaterial(workshop.MaterialNode(selected).MaterialId)) return;
                return;
            }
            hasMaterialWaypoint = false;
            waypoint = selected;
            waypointSection = section;
            nextTrailUpdate = 0f;
            followingTrail = false;
            CloseMap();
        }
        private void Styles()
        {
            if (heading != null) return;
            heading = new GUIStyle(GUI.skin.label) { fontSize = 23, fontStyle = FontStyle.Bold };
            heading.normal.textColor = new Color(1f,.79f,.34f);
            label = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
            label.normal.textColor = Color.white;
            panelSurface = Surface("Atlas panel", new Color(.055f,.09f,.17f,1f));
            buttonSurface = Surface("Atlas button", new Color(.16f,.23f,.36f,1f));
            button = new GUIStyle(GUI.skin.button) { fontSize = 15, wordWrap = false, alignment = TextAnchor.MiddleCenter };
            button.normal.background = buttonSurface;
            button.hover.background = buttonSurface;
            button.active.background = buttonSurface;
            button.focused.background = buttonSurface;
            button.normal.textColor = button.hover.textColor = button.active.textColor = Color.white;
        }
        private static Texture2D Surface(string name, Color color)
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.name = name;
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
        private static Vector2 MapPoint(Vector3 p, Rect r) => new Vector2(
            r.x + Mathf.InverseLerp(RainbowExpanseTerrain.MinX, RainbowExpanseTerrain.MaxX, p.x)*r.width,
            r.yMax - Mathf.InverseLerp(RainbowExpanseTerrain.MinZ, RainbowExpanseTerrain.MaxZ, p.z)*r.height);
        private static string Bearing(Vector3 d)
            => Compass[Mathf.RoundToInt(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg / 45f) & 7];
        private string DistanceText(Vector3 point)
        {
            var delta = point - player.transform.position;
            return Bearing(delta) + " · " + Mathf.RoundToInt(new Vector2(delta.x, delta.z).magnitude) + " m";
        }
        private void OnGUI()
        {
            if (player == null || GameplayPauseMenu.IsPaused) return;
            Styles();
            var old = GUI.matrix;
            var oldColor = GUI.color;
            float scale = Mathf.Min(Screen.width / 900f, Screen.height / 560f);
            if (scale <= 0) return;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            float w = Screen.width / scale, h = Screen.height / scale;
            if (!open)
            {
                if (Time.timeScale <= 0f) { GUI.matrix = old; return; }
                if (waypoint >= 0 && waypoint < Count(waypointSection))
                {
                    var point = WaypointPosition();
                    if (viewCamera == null) viewCamera = Camera.main;
                    RainbowWaypointIndicator.Draw(viewCamera, followingTrail ? trailSteeringPoint : point, w, h);
                    float boxWidth = Mathf.Min(480f, w - 30f);
                    float left = (w - boxWidth) * .5f;
                    GUI.DrawTexture(new Rect(left,h-109,boxWidth,56), panelSurface);
                    GUI.Label(new Rect(left+10,h-106,boxWidth-20,25),
                        (followingTrail ? "Follow trail · " : "") + Title(waypointSection, waypoint) + " · " + DistanceText(point), label);
                    GUI.Label(new Rect(left+10,h-82,boxWidth-20,25), Status(waypointSection, waypoint), label);
                }
                GUI.Label(new Rect(w-180,12,175,28), "M / Select · Atlas", label);
                GUI.matrix = old;
                return;
            }
            var panel = new Rect((w-860)*.5f,(h-520)*.5f,860,520);
            GUI.DrawTexture(panel, panelSurface);
            GUI.Label(new Rect(panel.x+18,panel.y+8,800,32), "RAINBOW KINGDOM ATLAS", heading);
            for (int i = 0; i < Tabs.Length; i++)
            {
                GUI.color = (int)section == i ? new Color(1f,.77f,.3f) : oldColor;
                if (GUI.Button(new Rect(panel.x+18+i*207,panel.y+44,198,32), Tabs[i], button))
                { section = (Section)i; selected = 0; }
            }
            GUI.color = oldColor;
            var map = new Rect(panel.x+20,panel.y+92,470,350);
            GUI.color = terrainMap != null ? Color.white : new Color(.16f,.34f,.29f);
            GUI.DrawTexture(map, terrainMap != null ? terrainMap : Texture2D.whiteTexture, ScaleMode.StretchToFill);
            GUI.color = oldColor;
            int count = Count(section);
            for (int i = 0; i < count; i++)
            {
                var p = MapPoint(Position(section,i),map);
                GUI.color = i == selected ? new Color(1f,.77f,.26f) : oldColor;
                if (GUI.Button(new Rect(Mathf.Clamp(p.x-12,map.x,map.xMax-24),Mathf.Clamp(p.y-12,map.y,map.yMax-24),24,24), (i+1).ToString(), button)) selected = i;
            }
            GUI.color = new Color(.28f,.9f,1f);
            var here = MapPoint(player.transform.position,map);
            GUI.DrawTexture(new Rect(here.x-4,here.y-4,8,8),Texture2D.whiteTexture);
            GUI.color = oldColor;
            GUI.Label(new Rect(map.x,map.yMax+4,map.width,26), "Blue · Splat    Gold · Selected    Lines · Trails", label);
            float x = panel.x+510;
            if (count == 0) GUI.Label(new Rect(x,map.y,325,60), "No sites available yet.", label);
            const float rowStep = 33f, listHeight = 200f;
            if (lastListSection != section || lastListSelection != selected)
            {
                float top = selected * rowStep;
                if (lastListSection != section) listScroll = Vector2.zero;
                if (top < listScroll.y) listScroll.y = top;
                else if (top + 30f > listScroll.y + listHeight)
                    listScroll.y = top + 30f - listHeight;
                lastListSection = section;
                lastListSelection = selected;
            }
            float contentHeight = Mathf.Max(listHeight, count * rowStep);
            listScroll = GUI.BeginScrollView(new Rect(x,map.y,326,listHeight), listScroll,
                new Rect(0,0,count * rowStep > listHeight ? 304 : 326,contentHeight));
            for (int i = 0; i < count; i++)
            {
                GUI.color = i == selected ? new Color(1f,.77f,.26f) : oldColor;
                if (GUI.Button(new Rect(0,i*rowStep,count * rowStep > listHeight ? 304 : 326,30),
                    (i == selected ? "› " : "") + (i+1) + " · " + Title(section,i), button)) selected = i;
            }
            GUI.EndScrollView();
            GUI.color = oldColor;
            if (selected >= 0 && selected < count)
            {
                GUI.Label(new Rect(x,map.y+210,326,60), Status(section,selected) + "\n" + DistanceText(Position(section,selected)), label);
                if (GUI.Button(new Rect(x,map.y+276,155,34), "Set waypoint", button)) SetWaypoint();
            }
            if (GUI.Button(new Rect(x+165,map.y+276,161,34), "Clear waypoint", button)) waypoint = -1;
            if (GUI.Button(new Rect(x,map.y+316,326,34), "Close atlas", button)) CloseMap();
            GUI.Label(new Rect(panel.x+18,panel.y+480,825,34),
                "PgUp/PgDn or D-pad L/R · Section    ↑/↓ · Choose    Enter/A · Set    Esc/B · Close", label);
            GUI.color = oldColor;
            GUI.matrix = old;
        }
    }
}
