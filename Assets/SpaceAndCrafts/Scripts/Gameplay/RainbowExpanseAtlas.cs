using SpaceAndCrafts.Player;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.UI;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Map, activity index and live waypoints for the Rainbow outer lands.</summary>
    public sealed class RainbowExpanseAtlas : MonoBehaviour
    {
        private enum Section { Regions, Quests, Materials, Benches, Wildlife }
        private static readonly string[] Tabs = { "Regions", "Quests", "Materials", "Benches", "Wildlife" };
        private static readonly string[] Compass = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        private SplatMotor player;
        private Camera viewCamera;
        private Texture2D terrainMap;
        private Texture2D surveyOverlay;
        private RainbowExplorationMap survey;
        private PlayerProgressData surveyData;
        private bool surveyDirty;
        private float nextSurveySave;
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
        private RainbowPulleyYard pulleyYard;
        private RainbowSignalRelay signalRelay;
        private RainbowPrismSurveyDial prismDial;
        private RainbowMagnetGarden magnetGarden;
        private RainbowPressureLab pressureLab;
        private RainbowHubJetExperiment hubJet;
        private RainbowSpectrumTerrace spectrumTerrace;
        private RainbowLostCourier lostCourier;
        private RainbowSummitWindSurvey summitSurvey;
        private RainbowSailLab sailLab;
        private RainbowCounterweightCrossing counterweight;
        private RainbowThreadLoom threadLoom;
        private RainbowMaterialBendLab materialLab;
        private RainbowWaystones waystones;
        private RainbowCraftWildlife wildlife;
        private RainbowFieldSupplyExpedition fieldSupply;
        private RainbowTurbineSurvey turbine;
        private RainbowGreenwayWindSurvey greenway;
        private RainbowMaterialWorkshop workshop;
        private RainbowFieldDeposits deposits;
        private InventoryComponent inventory;
        private bool open;
        private Section section, waypointSection;
        private int selected = 1, waypoint = -1;
        private readonly bool[] visited = new bool[RainbowExpanseLandmarks.RegionCount];
        private GUIStyle heading, label, button, atlasEntry;
        private Texture2D panelSurface, buttonSurface;
        private float nextScan;
        private float nextTrailUpdate;
        private Vector3 trailSteeringPoint;
        private bool followingTrail;
        private bool regionArrivalAnnounced;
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
            if (open || closing || player == null || Time.timeScale <= 0f || GameplayPauseMenu.IsPaused
                || GameplayCinematicHudVisibility.IsHidden) return;
            var waystones = FindAnyObjectByType<RainbowWaystones>();
            if (waystones != null && waystones.IsOpen) return;
            var table = FindAnyObjectByType<RainbowCombinationTable>();
            if (table != null && table.IsOpen) return;
            if (terrainMap == null) terrainMap = RainbowAtlasTerrainMap.Create();
            UpdateSurvey();
            if (surveyOverlay == null)
            {
                surveyOverlay = new Texture2D(RainbowExplorationMap.Width, RainbowExplorationMap.Height,
                    TextureFormat.RGBA32, false) { name = "Rainbow survey overlay", hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                survey?.PaintOverlay(surveyOverlay);
            }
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
        private void FlushSurvey()
        {
            if (!surveyDirty || surveyData == null || !ReferenceEquals(surveyData, PlayerProgressSave.Current)) return;
            if (PlayerProgressSave.Save()) surveyDirty = false;
            nextSurveySave = Time.unscaledTime + 12f;
        }

        private void UpdateSurvey()
        {
            if (waypointSection == Section.Quests && waypoint >= 0 && IsThreadLoom(waypoint) && threadLoom.IsComplete)
            { waypoint = -1; followingTrail = false; }
            if (waypointSection == Section.Quests && waypoint >= 0 && IsMaterialLab(waypoint) && materialLab.Completed)
            { waypoint = -1; followingTrail = false; }
            if (player == null) return;
            if (waypointSection == Section.Quests && waypoint >= 0 && IsSpectrumTerrace(waypoint) && spectrumTerrace.IsComplete)
            { waypoint = -1; followingTrail = false; }
            if (waypointSection == Section.Quests && waypoint >= 0 && IsLostCourier(waypoint) && lostCourier.IsComplete)
            { waypoint = -1; followingTrail = false; }
            if (waypointSection == Section.Quests && waypoint >= 0 && IsCounterweight(waypoint) && counterweight.IsComplete)
            { waypoint = -1; followingTrail = false; }
            if (hubJet != null && hubJet.IsComplete && waypointSection == Section.Quests && waypoint >= 0 && IsHubJet(waypoint))
            { waypoint = -1; followingTrail = false; }
            var data = PlayerProgressSave.Current;
            if (!ReferenceEquals(data, surveyData))
            {
                surveyData = data;
                data.rainbowSurveyCells ??= new System.Collections.Generic.List<int>();
                survey = new RainbowExplorationMap(data.rainbowSurveyCells);
                surveyDirty = false;
                nextSurveySave = Time.unscaledTime + 12f;
                survey?.PaintOverlay(surveyOverlay);
            }
            if (survey.Reveal(player.transform.position))
            {
                surveyDirty = true;
                survey.PaintOverlay(surveyOverlay);
            }
            if (surveyDirty && Time.unscaledTime >= nextSurveySave) FlushSurvey();
        }

        private void OnApplicationPause(bool paused) { if (paused) FlushSurvey(); }
        private void OnDisable() => FlushSurvey();

        private void OnDestroy()
        {
            FlushSurvey();
            if (surveyOverlay != null) Destroy(surveyOverlay);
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
                case Section.Quests: return (quests != null ? quests.RouteCount : 0) + (discovery != null ? 1 : 0) + (trials != null ? 2 : 0) + (waterWheel != null ? 1 : 0) + (spanSites != null ? spanSites.SiteCount : 0) + (patrols != null ? patrols.PatrolCount : 0) + (breezewick != null ? 1 : 0) + (portableCrossing != null ? 1 : 0) + (creekSurvey != null ? 1 : 0) + (balanceGarden != null ? 1 : 0) + (signalRelay != null ? 1 : 0) + (prismDial != null ? 1 : 0) + (magnetGarden != null ? 1 : 0) + (pressureLab != null ? 1 : 0) + (fieldSupply != null ? 1 : 0) + (turbine != null ? 1 : 0) + (pulleyYard != null ? 1 : 0) + (hubJet != null ? 1 : 0) + (spectrumTerrace != null ? 1 : 0) + (lostCourier != null ? 1 : 0) + (summitSurvey != null ? 1 : 0) + (sailLab != null ? 1 : 0) + (counterweight != null ? 1 : 0) + (materialLab != null ? 1 : 0) + (threadLoom != null ? 1 : 0) + (greenway != null ? 1 : 0);
                case Section.Materials: return workshop != null ? workshop.MaterialNodeCount : 0;
                case Section.Benches: return workshop != null ? workshop.RecipeCount : 0;
                case Section.Wildlife: return wildlife != null ? RainbowCraftWildlife.Count : 0;
                default: return 0;
            }
        }
        private static string MaterialName(string id)
        {
            if (id == RainbowMaterialWorkshop.Fiber) return "Ribbon Fiber";
            if (id == RainbowMaterialWorkshop.Resin) return "Prism Resin";
            if (id == RainbowMaterialWorkshop.Coil) return "Spring Coil";
            if (id == RainbowMaterialWorkshop.Petal) return "Wind Petal";
            if (id == RainbowMaterialWorkshop.Iron) return "Iron Pebble";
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
        /// <summary>Mark a district from a field telescope or other world interaction.</summary>
        public bool TryTrackHubJetExperiment()
        {
            if (hubJet == null || hubJet.IsComplete) return false;
            waypointSection = Section.Quests;
            waypoint = ExistingQuestEnd - 1;
            hasMaterialWaypoint = false;
            followingTrail = false;
            return true;
        }

        public bool TryGetTrackedHubJetExperiment(out Vector3 target)
        {
            target = Vector3.zero;
            if (hubJet == null || waypointSection != Section.Quests || waypoint < 0 || !IsHubJet(waypoint)) return false;
            target = Position(Section.Quests, waypoint);
            return true;
        }

        public bool TryTrackRegion(int index)
        {
            if (index < 0 || index >= RainbowExpanseLandmarks.RegionCount || player == null) return false;
            regionArrivalAnnounced = false;
            hasMaterialWaypoint = false;
            waypoint = index;
            waypointSection = Section.Regions;
            nextTrailUpdate = 0f;
            followingTrail = false;
            if (open) CloseMap();
            return true;
        }
        public bool TryGetTrackedRegion(out int index)
        {
            index = waypoint;
            return waypointSection == Section.Regions && index >= 0
                && index < RainbowExpanseLandmarks.RegionCount;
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
        private int ExistingQuestEnd => Count(Section.Quests) - (threadLoom != null ? 1 : 0) - (spectrumTerrace != null ? 1 : 0) - (lostCourier != null ? 1 : 0) - (summitSurvey != null ? 1 : 0) - (sailLab != null ? 1 : 0) - (counterweight != null ? 1 : 0) - (materialLab != null ? 1 : 0) - (greenway != null ? 1 : 0);
        private bool IsGreenway(int i) => greenway != null && i == Count(Section.Quests) - 1;
        private bool IsThreadLoom(int i) => threadLoom != null && i == Count(Section.Quests) - 1 - (greenway != null ? 1 : 0);
        private bool IsMaterialLab(int i) => materialLab != null && i == ExistingQuestEnd + (spectrumTerrace != null ? 1 : 0) + (lostCourier != null ? 1 : 0) + (summitSurvey != null ? 1 : 0) + (sailLab != null ? 1 : 0) + (counterweight != null ? 1 : 0);
        private bool IsCounterweight(int i) => counterweight != null && i == ExistingQuestEnd - 1 - (materialLab != null ? 1 : 0);
        private bool IsSailLab(int i) => sailLab != null && i == ExistingQuestEnd - 1 - (counterweight != null ? 1 : 0) - (materialLab != null ? 1 : 0);
        private bool IsSummitSurvey(int i) => summitSurvey != null && i == ExistingQuestEnd - 1 - (sailLab != null ? 1 : 0) - (counterweight != null ? 1 : 0) - (materialLab != null ? 1 : 0);
        private bool IsLostCourier(int i) => lostCourier != null && i == ExistingQuestEnd - 1 - (summitSurvey != null ? 1 : 0) - (sailLab != null ? 1 : 0) - (counterweight != null ? 1 : 0) - (materialLab != null ? 1 : 0);
        private bool IsSpectrumTerrace(int i) => spectrumTerrace != null && i == ExistingQuestEnd;
        private int LegacyQuestCount => ExistingQuestEnd - (pressureLab != null ? 1 : 0) - (fieldSupply != null ? 1 : 0) - (turbine != null ? 1 : 0) - (pulleyYard != null ? 1 : 0) - (hubJet != null ? 1 : 0);
        private bool IsHubJet(int i) => hubJet != null && i == ExistingQuestEnd - 1;
        private bool IsPressureLab(int i) => pressureLab != null && i == LegacyQuestCount;
        private bool IsFieldSupply(int i) => fieldSupply != null && i == LegacyQuestCount + (pressureLab != null ? 1 : 0);
        private bool IsPulley(int i) => pulleyYard != null && i == ExistingQuestEnd - 1 - (hubJet != null ? 1 : 0);
        private bool IsTurbine(int i) => turbine != null && i == ExistingQuestEnd - 1 - (pulleyYard != null ? 1 : 0) - (hubJet != null ? 1 : 0);
        private bool IsMagnetGarden(int i) => magnetGarden != null && i == LegacyQuestCount - 1;
        private bool IsPrismDial(int i) => prismDial != null && i == LegacyQuestCount - 1 - (magnetGarden != null ? 1 : 0);
        private bool IsSignalRelay(int i) => signalRelay != null && i == LegacyQuestCount - 1 - (prismDial != null ? 1 : 0) - (magnetGarden != null ? 1 : 0);
        private bool IsBalanceGarden(int i) => balanceGarden != null && i == LegacyQuestCount - 1 - (signalRelay != null ? 1 : 0) - (prismDial != null ? 1 : 0) - (magnetGarden != null ? 1 : 0);
        private int TrialIndex(int i) => i - (quests != null ? quests.RouteCount : 0) - (discovery != null ? 1 : 0);
        private string Title(Section s, int i)
        {
            switch (s)
            {
                case Section.Regions: return RainbowExpanseLandmarks.RegionName(i);
                case Section.Quests:
                    if (IsGreenway(i)) return RainbowGreenwayWindSurvey.Title;
                    if (IsThreadLoom(i)) return "Thread Loom";
                    if (IsMaterialLab(i)) return "Material Bend Lab";
                    if (IsCounterweight(i)) return "Counterweight Crossing";
                    if (IsSailLab(i)) return "Sail Cart Lab";
                    if (IsSummitSurvey(i)) return "Summit Wind Survey";
                    if (IsLostCourier(i)) return "Lost Courier";
                    if (IsHubJet(i)) return "Hub Pressure Experiment";
                    if (IsSpectrumTerrace(i)) return "Spectrum Terrace";
                    if (IsPulley(i)) return RainbowPulleyYard.Title;
                    if (IsTurbine(i)) return "Turbine Survey";
                    if (IsFieldSupply(i)) return RainbowFieldSupplyExpedition.Title;
                    if (IsPressureLab(i)) return RainbowPressureLab.Title;
                    if (IsMagnetGarden(i)) return RainbowMagnetGarden.Title;
                    if (IsPrismDial(i)) return RainbowPrismSurveyDial.Title;
                    if (IsSignalRelay(i)) return RainbowSignalRelay.Title;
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
                case Section.Wildlife: return RainbowCraftWildlife.Name(i);
                case Section.Materials: return MaterialName(workshop.MaterialNode(i).MaterialId);
                case Section.Benches: return workshop.Recipe(i).Title;
                default: return "";
            }
        }
        private Vector3 RegionDestination(int i)
        {
            if (waystones != null && waystones.TryGetStonePosition(i, out var stone)) return stone;
            return i == 0 ? RainbowRibbonSculpture.Location : RainbowExpanseLandmarks.RegionCenter(i);
        }

        private Vector3 Position(Section s, int i)
        {
            switch (s)
            {
                case Section.Regions: return RegionDestination(i);
                case Section.Quests:
                    if (IsHubJet(i)) return hubJet.HasLanding ? hubJet.LandingPosition : workshop != null && workshop.MaterialNodeCount > 1 ? workshop.MaterialNode(1).transform.position : Vector3.zero;
                    if (IsGreenway(i)) return greenway.TargetPosition;
                    if (IsThreadLoom(i)) return threadLoom.TargetPosition;
                    if (IsMaterialLab(i)) return materialLab.Target;
                    if (IsCounterweight(i)) return counterweight.TargetTransform.position;
                    if (IsSailLab(i)) return sailLab.TargetTransform.position;
                    if (IsSummitSurvey(i)) return summitSurvey.Target;
                    if (IsLostCourier(i)) return RainbowCourierGuide.Resolve(lostCourier, player != null ? player.transform.position : lostCourier.CourierPosition, out _);
                    if (IsSpectrumTerrace(i)) return spectrumTerrace.TargetPosition;
                    if (IsPulley(i)) return pulleyYard.TargetPosition;
                    if (IsTurbine(i)) return turbine.transform.position;
                    if (IsFieldSupply(i)) return fieldSupply.TargetPosition;
                    if (IsPressureLab(i)) return pressureLab.TargetPosition;
                    if (IsMagnetGarden(i)) return magnetGarden.TargetPosition;
                    if (IsPrismDial(i)) return prismDial.TargetPosition;
                    if (IsSignalRelay(i)) return signalRelay.TargetPosition;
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
                case Section.Wildlife: return wildlife.Target(i);
                case Section.Materials: return FindMaterialTarget(i, out var target) ? target : workshop.MaterialNode(i).transform.position;
                case Section.Benches: return workshop.Recipe(i).transform.position;
                default: return Vector3.zero;
            }
        }
        private string Status(Section s, int i)
        {
            switch (s)
            {
                case Section.Regions:
                    if (waystones != null && waystones.TryGetStonePosition(i, out _))
                        return waystones.IsAwakened(i) ? "Waystone awakened · travel available" : "Find and awaken the waystone";
                    return visited[i] ? "Visited" : i == 0 ? "Ribbon sculpture · landmark" : "Landmark";
                case Section.Quests:
                    if (IsGreenway(i)) return greenway.Instruction;
                    if (IsThreadLoom(i)) return threadLoom.Instruction;
                    if (IsMaterialLab(i)) return materialLab.Instruction;
                    if (IsHubJet(i)) return hubJet.IsComplete ? "Experiment complete" : hubJet.HasLanding ? "Spray your Jet and land in the gold circle" : "Combine Resin + Coil, then place a Jet on level hub ground";
                    if (IsCounterweight(i)) return counterweight.Instruction;
                    if (IsSailLab(i)) return sailLab.Instruction;
                    if (IsSummitSurvey(i)) return summitSurvey.IsComplete ? "Survey complete" : "Use a Windcloth Lift or cross a Spring Span · " + summitSurvey.Progress + "/3";
                    if (IsLostCourier(i)) { RainbowCourierGuide.Resolve(lostCourier, player != null ? player.transform.position : lostCourier.CourierPosition, out var instruction); return instruction; }
                    if (IsSpectrumTerrace(i)) return spectrumTerrace.Instruction;
                    if (IsPulley(i)) return pulleyYard.Instruction;
                    if (IsTurbine(i)) return turbine.IsComplete ? "Survey complete" : "Spray inlets or land with a crafted launch";
                    if (IsFieldSupply(i)) return fieldSupply.Instruction;
                    if (IsPressureLab(i)) return pressureLab.Instruction;
                    if (IsMagnetGarden(i)) return magnetGarden.Instruction;
                    if (IsPrismDial(i)) return prismDial.Instruction;
                    if (IsSignalRelay(i)) return signalRelay.Instruction;
                    if (IsBalanceGarden(i)) return balanceGarden.Instruction;
                    if (IsCreekSurvey(i))
                    {
                        if (creekSurvey.IsComplete) return "Survey complete";
                        if (portableCrossing != null && !portableCrossing.IsComplete) return "Complete the creek span crossing first";
                        int mask = creekSurvey.SurveyMask;
                        int count = (mask & 1) + ((mask >> 1) & 1) + ((mask >> 2) & 1);
                        return "Survey stations · " + count + "/3";
                    }
                    if (IsPortableCrossing(i)) return portableCrossing.SampleCollected ? "Sample recorded"
                        : portableCrossing.SampleAvailable ? "Collect the far-bank material sample" : "Place a Spring Span and walk across";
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
                        if ((i == 0 || i == 1) && stage < 3) return quests.RouteInstruction(i);
                        return stage >= 3 ? "Complete · 3/3" : (stage + 1) + "/3 · " + quests.RouteInstruction(i);
                    }
                    if (discovery != null && TrialIndex(i) < 0)
                        return discovery.IsComplete ? "Complete · 3/3" : discovery.IsReady
                        ? "Aim and fire a portable Pressure Jet" : "Water valves · " + discovery.Progress + "/3";
                    return trials.Completed(TrialIndex(i)) ? "Trial complete"
                        : TrialIndex(i) == 0 ? "Use Windcloth Lift to reach the landing" : "Walk across the Spring Span deck";
                case Section.Wildlife: return wildlife.Status(i);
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
                if (pulleyYard == null) pulleyYard = FindAnyObjectByType<RainbowPulleyYard>();
                if (balanceGarden == null) balanceGarden = FindAnyObjectByType<RainbowBalanceGarden>();
                if (signalRelay == null) signalRelay = FindAnyObjectByType<RainbowSignalRelay>();
                if (prismDial == null) prismDial = FindAnyObjectByType<RainbowPrismSurveyDial>();
                if (magnetGarden == null) magnetGarden = FindAnyObjectByType<RainbowMagnetGarden>();
                if (pressureLab == null) pressureLab = FindAnyObjectByType<RainbowPressureLab>();
                if (hubJet == null) hubJet = FindAnyObjectByType<RainbowHubJetExperiment>();
                if (spectrumTerrace == null) spectrumTerrace = FindAnyObjectByType<RainbowSpectrumTerrace>();
                if (lostCourier == null) lostCourier = FindAnyObjectByType<RainbowLostCourier>();
                if (summitSurvey == null) summitSurvey = FindAnyObjectByType<RainbowSummitWindSurvey>();
                if (sailLab == null) sailLab = FindAnyObjectByType<RainbowSailLab>();
                if (threadLoom == null) threadLoom = FindAnyObjectByType<RainbowThreadLoom>();
                if (counterweight == null) counterweight = FindAnyObjectByType<RainbowCounterweightCrossing>();
                if (materialLab == null) materialLab = FindAnyObjectByType<RainbowMaterialBendLab>();
                if (waystones == null) waystones = FindAnyObjectByType<RainbowWaystones>();
                if (wildlife == null) wildlife = FindAnyObjectByType<RainbowCraftWildlife>();
                if (fieldSupply == null) fieldSupply = FindAnyObjectByType<RainbowFieldSupplyExpedition>();
                if (turbine == null) turbine = FindAnyObjectByType<RainbowTurbineSurvey>();
                if (greenway == null) greenway = FindAnyObjectByType<RainbowGreenwayWindSurvey>();
                if (workshop == null) workshop = FindAnyObjectByType<RainbowMaterialWorkshop>();
                if (deposits == null) deposits = FindAnyObjectByType<RainbowFieldDeposits>();
                if (inventory == null) inventory = FindAnyObjectByType<InventoryComponent>();
                if (player != null) UpdateSurvey();
                if (player != null)
                    for (int i = 0; i < visited.Length; i++)
                        if (Vector3.Distance(player.transform.position, RegionDestination(i)) < 18f)
                            visited[i] = true;
            }
            if (player == null) return;
            if (waypointSection == Section.Wildlife && wildlife != null && waypoint >= 0
                && waypoint < RainbowCraftWildlife.Count && wildlife.IsRecorded(waypoint))
            { waypoint = -1; followingTrail = false; }
            if (waypointSection == Section.Regions && waypoint >= 0
                && waypoint < visited.Length && !regionArrivalAnnounced
                && Vector3.ProjectOnPlane(RegionDestination(waypoint) - player.transform.position, Vector3.up).sqrMagnitude < 18f * 18f)
            {
                regionArrivalAnnounced = true;
                followingTrail = false;
                GameplayFeedback.Toast("Arrived at " + RainbowExpanseLandmarks.RegionName(waypoint) + ". Explore at your own pace.", 3f);
            }
            if (hasMaterialWaypoint && waypointSection == Section.Materials && waypoint >= 0
                && workshop != null && waypoint < workshop.MaterialNodeCount && workshop.MaterialNode(waypoint).Collected)
            { waypoint = -1; hasMaterialWaypoint = false; followingTrail = false; }
            if (!open && !(waypointSection == Section.Regions && regionArrivalAnnounced)
                && waypoint >= 0 && waypoint < Count(waypointSection)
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
            regionArrivalAnnounced = false;
            if (section == Section.Wildlife && wildlife.IsRecorded(selected)) return;
            if (section == Section.Quests && IsThreadLoom(selected) && threadLoom.IsComplete) return;
            if (section == Section.Quests && IsHubJet(selected) && hubJet.IsComplete) return;
            if (section == Section.Quests && IsSpectrumTerrace(selected) && spectrumTerrace.IsComplete) return;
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
            atlasEntry = new GUIStyle(button)
            {
                fontSize = 14, fontStyle = FontStyle.Bold,
                padding = new RectOffset(4, 4, 0, 0)
            };
            atlasEntry.normal.background = panelSurface;
            atlasEntry.normal.textColor = new Color(1f, .83f, .45f);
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
        public static Rect MapTextureRect(Rect viewport, Vector2 center, float zoom)
        {
            zoom = Mathf.Clamp(zoom, 1f, 4f);
            float half = .5f / zoom;
            center.x = Mathf.Clamp(center.x, half, 1f - half);
            center.y = Mathf.Clamp(center.y, half, 1f - half);
            float width = viewport.width * zoom, height = viewport.height * zoom;
            return new Rect(viewport.x + viewport.width * .5f - center.x * width,
                viewport.y + viewport.height * .5f - center.y * height, width, height);
        }
        private float mapZoom = 1f;
        private Vector2 mapCenter = new Vector2(.5f, .5f);
        private void FocusMap(Vector3 position)
        {
            mapCenter = new Vector2(Mathf.InverseLerp(RainbowExplorationMap.MinX, RainbowExplorationMap.MaxX, position.x),
                1f - Mathf.InverseLerp(RainbowExplorationMap.MinZ, RainbowExplorationMap.MaxZ, position.z));
        }
        public static Vector2 MapPoint(Vector3 p, Rect r) => new Vector2(
            r.x + Mathf.InverseLerp(RainbowExplorationMap.MinX, RainbowExplorationMap.MaxX, p.x)*r.width,
            r.yMax - Mathf.InverseLerp(RainbowExplorationMap.MinZ, RainbowExplorationMap.MaxZ, p.z)*r.height);
        private static string Bearing(Vector3 d)
            => Compass[Mathf.RoundToInt(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg / 45f) & 7];
        private string DistanceText(Vector3 point)
        {
            var delta = point - player.transform.position;
            return Bearing(delta) + " · " + Mathf.RoundToInt(new Vector2(delta.x, delta.z).magnitude) + " m";
        }
        private void OnGUI()
        {
            if (player == null || GameplayPauseMenu.IsPaused || GameplayCinematicHudVisibility.IsHidden) return;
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
                    bool arrived = waypointSection == Section.Regions && regionArrivalAnnounced;
                    if (!arrived) RainbowWaypointIndicator.Draw(viewCamera, followingTrail ? trailSteeringPoint : point, w, h);
                    float boxWidth = Mathf.Min(350f, w - 30f);
                    float left = w - boxWidth - 15f;
                    float top = h * .15f;
                    GUI.DrawTexture(new Rect(left,top,boxWidth,88), panelSurface);
                    GUI.Label(new Rect(left+10,top+3,boxWidth-20,25),
                        (followingTrail ? "Trail · " : "") + Title(waypointSection, waypoint), label);
                    GUI.Label(new Rect(left+10,top+29,boxWidth-20,56), arrived ? "Arrived · Free exploration" : DistanceText(point) + " · " + Status(waypointSection, waypoint), label);
                }
                // The pause chip occupies the top-right corner. Keep the atlas
                // affordance directly beneath it, with its own clickable target.
                var entry = new Rect(w * .79f, h * .095f, w * .19f, Mathf.Max(28f, h * .05f));
                if (GUI.Button(entry, "ATLAS · M / SELECT", atlasEntry)) OpenMap();
                GUI.color = new Color(1f, .77f, .3f, .9f);
                GUI.DrawTexture(new Rect(entry.x, entry.y + 5f, 3f, entry.height - 10f), Texture2D.whiteTexture);
                GUI.color = oldColor;
                GUI.matrix = old;
                return;
            }
            var panel = new Rect((w-860)*.5f,(h-520)*.5f,860,520);
            GUI.DrawTexture(panel, panelSurface);
            GUI.Label(new Rect(panel.x+18,panel.y+8,800,32), "RAINBOW KINGDOM ATLAS", heading);
            for (int i = 0; i < Tabs.Length; i++)
            {
                GUI.color = (int)section == i ? new Color(1f,.77f,.3f) : oldColor;
                if (GUI.Button(new Rect(panel.x+18+i*(824f/Tabs.Length),panel.y+44,824f/Tabs.Length-8f,32), Tabs[i], button))
                { section = (Section)i; selected = 0; }
            }
            GUI.color = oldColor;
            var map = new Rect(panel.x+20,panel.y+92,470,350);
            var textureRect = MapTextureRect(map, mapCenter, mapZoom);
            // Clip the enlarged map and its markers to the viewport.
            GUI.BeginGroup(map);
            var localTexture = new Rect(textureRect.x - map.x, textureRect.y - map.y, textureRect.width, textureRect.height);
            GUI.color = terrainMap != null ? Color.white : new Color(.16f,.34f,.29f);
            GUI.DrawTexture(localTexture, terrainMap != null ? terrainMap : Texture2D.whiteTexture, ScaleMode.StretchToFill);
            GUI.color = Color.white;
            if (surveyOverlay != null) GUI.DrawTexture(localTexture, surveyOverlay, ScaleMode.StretchToFill, true);
            GUI.color = oldColor;
            int count = Count(section);
            for (int i = 0; i < count; i++)
            {
                var p = MapPoint(Position(section,i),localTexture);
                if (p.x < 0 || p.y < 0 || p.x > map.width || p.y > map.height) continue;
                GUI.color = i == selected ? new Color(1f,.77f,.26f) : oldColor;
                if (GUI.Button(new Rect(Mathf.Clamp(p.x-12,0,map.width-24),Mathf.Clamp(p.y-12,0,map.height-24),24,24), (i+1).ToString(), button)) selected = i;
            }
            GUI.color = new Color(.28f,.9f,1f);
            var here = MapPoint(player.transform.position,localTexture);
            GUI.DrawTexture(new Rect(here.x-4,here.y-4,8,8),Texture2D.whiteTexture);
            GUI.EndGroup();
            GUI.color = oldColor;
            float percent = survey == null ? 0f : 100f * survey.Count / (RainbowExplorationMap.Width * RainbowExplorationMap.Height);
            string coverage = "Survey " + (percent > 0f && percent < 1f ? "<1%" : Mathf.FloorToInt(percent) + "%");
            GUI.Label(new Rect(map.x,map.yMax+4,125,26), coverage, label);
            if (GUI.Button(new Rect(map.x+125,map.yMax+3,65,28), "-", button)) mapZoom = Mathf.Max(1f, mapZoom * .5f);
            if (GUI.Button(new Rect(map.x+193,map.yMax+3,65,28), "+", button))
            {
                mapZoom = Mathf.Min(4f, mapZoom * 2f);
                if (selected >= 0 && selected < Count(section)) FocusMap(Position(section, selected));
                else FocusMap(player.transform.position);
            }
            if (GUI.Button(new Rect(map.x+261,map.yMax+3,85,28), "Player", button)) { mapZoom = Mathf.Max(2f, mapZoom); FocusMap(player.transform.position); }
            if (GUI.Button(new Rect(map.x+349,map.yMax+3,115,28), "Reset map", button)) { mapZoom = 1f; mapCenter = Vector2.one * .5f; }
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
