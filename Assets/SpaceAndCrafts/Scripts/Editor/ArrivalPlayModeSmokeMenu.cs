#if UNITY_EDITOR
using System;
using System.IO;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.DebugTools;
using SpaceAndCrafts.Debugging;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>
    /// Batchmode: run without -quit; exits the Editor with 0/1 when smoke finishes.
    /// </summary>
    public static class ArrivalPlayModeSmokeMenu
    {
        private const string ScenePath = "Assets/SpaceAndCrafts/Scenes/RainbowWorld/RainbowWorld_Arrival.unity";
        private const string SessionKey = "SpaceAndCrafts.ArrivalPlayModeSmoke";
        private const string PassKey = "SpaceAndCrafts.ArrivalPlayModeSmoke.Pass";
        private const string DoneKey = "SpaceAndCrafts.ArrivalPlayModeSmoke.Done";
        private const string ReportKey = "SpaceAndCrafts.ArrivalPlayModeSmoke.Report";
        private const string RootKey = "SpaceAndCrafts.ArrivalPlayModeSmoke.Root";
        private const string RunSmokeKey = "SpaceAndCrafts.ArrivalPlayModeSmoke.RunSmoke";
        private const string StrictTraversalKey = "SpaceAndCrafts.ArrivalPlayModeSmoke.StrictTraversal";
        private const string PortablePuckProbeKey = "SpaceAndCrafts.ArrivalPlayModeSmoke.PortablePuckProbe";
        private const string MeasuredPortableProbeKey = "SpaceAndCrafts.ArrivalPlayModeSmoke.MeasuredPortableProbe";
        private const string MaterialMixerProbeKey = "SpaceAndCrafts.ArrivalPlayModeSmoke.MaterialMixerProbe";
        private const string WaterAimProbeKey = "SpaceAndCrafts.ArrivalPlayModeSmoke.WaterAimProbe";
        private const string BridgeLandingProbeKey = "SpaceAndCrafts.ArrivalPlayModeSmoke.BridgeLandingProbe";
        private const string PhaseGateProbeKey = "SpaceAndCrafts.ArrivalPlayModeSmoke.PhaseGateProbe";
        private const string BossImpactProbeKey = "SpaceAndCrafts.ArrivalBossImpactProbe";
        private const string BossImpactNeutralRecoveryKey = "SpaceAndCrafts.ArrivalBossImpactProbe.NeutralRecovery";
        private const string BossImpactBackstepRecoveryKey = "SpaceAndCrafts.ArrivalBossImpactProbe.BackstepRecovery";
        private const string GroundPoundProbeKey = "SpaceAndCrafts.ArrivalGroundPoundProbe";
        private const string GulchBoingRelayProbeKey = "SpaceAndCrafts.ArrivalGulchBoingRelayProbe";
        private const string BossEndingProbeKey = "SpaceAndCrafts.ArrivalBossEndingAcceptanceProbe";
        private const string SafeApproachProbeKey = "SpaceAndCrafts.ArrivalSafeApproachProbe";
        private const string RattleCameraApproachProbeKey = "SpaceAndCrafts.ArrivalRattleCameraApproachProbe";
        private const string ButtonBoltProbeKey = "SpaceAndCrafts.ArrivalButtonBoltGuardProbe";
        private const string DoomOrbWaterProbeKey = "SpaceAndCrafts.ArrivalDoomOrbWaterProbe";
        private const string MiteFairnessProbeKey = "SpaceAndCrafts.ArrivalScrapMiteFairnessProbe";
        private const string MiteFairnessModeKey = "SpaceAndCrafts.ArrivalScrapMiteFairnessProbe.Mode";
        private const string GulchLandRouteProbeKey = "SpaceAndCrafts.ArrivalGulchLandRouteProbe";
        private const string LandBatchProbeKey = "SpaceAndCrafts.ArrivalLandBatchProbe";
        private const string ContinuousRouteProbeKey = "SpaceAndCrafts.ArrivalContinuousRouteProbe";
        private const string PriorBoundSlotKey = "SpaceAndCrafts.ArrivalPlayModeSmoke.PriorBoundSlot";
        private const string PriorRestoreSessionKey = "SpaceAndCrafts.ArrivalPlayModeSmoke.PriorRestoreSession";
        private const string PriorProgressCacheKey = "SpaceAndCrafts.ArrivalPlayModeSmoke.PriorProgressCache";
        private const string PriorIndexCacheKey = "SpaceAndCrafts.ArrivalPlayModeSmoke.PriorIndexCache";
        private const string PriorStateCapturedKey = "SpaceAndCrafts.ArrivalPlayModeSmoke.PriorStateCaptured";

        [MenuItem("Space & Crafts/Run Arrival PlayMode Smoke %&#m")]
        public static void Run() => StartIsolatedArrival(runSmoke: true);

        [MenuItem("Space & Crafts/Run Arrival Unassisted Course Gate")]
        public static void RunStrictManualCourseGate() => StartIsolatedArrival(runSmoke: true, strictManualTraversal: true);

        [MenuItem("Space & Crafts/Smoke/Portable Puck Probe")]
        public static void RunPortablePuckProbe() => StartIsolatedArrival(runSmoke: false, runPortablePuckProbe: true);

        [MenuItem("Space & Crafts/Run Measured Portable Probe (Isolated Save)")]
        public static void RunMeasuredPortableProbe() => StartIsolatedArrival(runSmoke: false, runMeasuredPortableProbe: true);

        [MenuItem("Space & Crafts/Run Material Mixer Probe (Isolated Save)")]
        public static void RunMaterialMixerProbe() => StartIsolatedArrival(runSmoke: false, runMaterialMixerProbe: true);

        [MenuItem("Space & Crafts/Run Water Aim Movement Probe (Isolated Save)")]
        public static void RunWaterAimProbe() => StartIsolatedArrival(runSmoke: false, runWaterAimProbe: true);

        [MenuItem("Space & Crafts/Run Ribbon Bridge Landing Probe (Isolated Save)")]
        public static void RunBridgeLandingProbe() => StartIsolatedArrival(
            runSmoke: false, runBridgeLandingProbe: true);

        [MenuItem("Space & Crafts/Run Secret Nook Phase Gate Probe (Isolated Save)")]
        public static void RunSecretNookPhaseGateProbe() => StartIsolatedArrival(
            runSmoke: false, runPhaseGateProbe: true);

        [MenuItem("Space & Crafts/Preview Arrival (Isolated Save)")]
        public static void PreviewArrival() => StartIsolatedArrival(runSmoke: false);

        [MenuItem("Space & Crafts/Run Arrival Boss Impact Probe (Isolated Save)")]
        public static void RunBossImpactProbe() => StartIsolatedArrival(runSmoke: false, runBossImpactProbe: true);

        [MenuItem("Space & Crafts/Run Arrival Boss Impact Probe (Neutral Recovery)")]
        public static void RunBossImpactNeutralRecoveryProbe() => StartIsolatedArrival(
            runSmoke: false, runBossImpactProbe: true, neutralRecoveryProbe: true);

        [MenuItem("Space & Crafts/Run Arrival Boss Impact Probe (Neutral + Backstep)")]
        public static void RunBossImpactNeutralBackstepProbe() => StartIsolatedArrival(
            runSmoke: false, runBossImpactProbe: true, neutralRecoveryProbe: true,
            backstepAfterNeutral: true);

        [MenuItem("Space & Crafts/Run Arrival Ground Pound Relay Probe (Isolated Save)")]
        public static void RunGroundPoundRelayProbe() => StartIsolatedArrival(runSmoke: false, runGroundPoundProbe: true);

        [MenuItem("Space & Crafts/Run Gulch Boing Relay Probe (Isolated Save)")]
        public static void RunGulchBoingRelayProbe() => StartIsolatedArrival(runSmoke: false, runGulchBoingRelayProbe: true);

        [MenuItem("Space & Crafts/Run Arrival Rattle to Hub Acceptance (Isolated Save)")]
        public static void RunBossEndingAcceptanceProbe() => StartIsolatedArrival(
            runSmoke: false, runBossEndingAcceptanceProbe: true);

        [MenuItem("Space & Crafts/Run Hub Return Acceptance (Isolated Save)")]
        public static void RunHubReturnAcceptance()
        {
            StartIsolatedArrival(runSmoke: false);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.HubReturnAcceptance", true);
        }

        [MenuItem("Space & Crafts/Run Arrival Safe Boss Approach Probe (Isolated Save)")]
        public static void RunSafeApproachProbe() => StartIsolatedArrival(runSmoke: false, runSafeApproachProbe: true);

        [MenuItem("Space & Crafts/Run Arrival Rattle Camera Approach Probe (Isolated Save)")]
        public static void RunRattleCameraApproachProbe() =>
            StartIsolatedArrival(runSmoke: false, runRattleCameraApproachProbe: true);

        [MenuItem("Space & Crafts/Run Button-Bolt Guard Acceptance (Isolated Save)")]
        public static void RunButtonBoltGuardProbe() => StartIsolatedArrival(runSmoke: false, runButtonBoltProbe: true);

        [MenuItem("Space & Crafts/Run Doom Orb Water Aim Acceptance (Isolated Save)")]
        public static void RunDoomOrbWaterProbe() => StartIsolatedArrival(runSmoke: false, runDoomOrbWaterProbe: true);

        [MenuItem("Space & Crafts/Run Mite Baseline Fairness Probe (Isolated Save)")]
        public static void RunMiteBaselineFairnessProbe() => StartIsolatedArrival(runSmoke: false, miteFairnessMode: 0);

        [MenuItem("Space & Crafts/Run Mite Jump-in-Place Fairness Probe (Isolated Save)")]
        public static void RunMiteJumpInPlaceFairnessProbe() => StartIsolatedArrival(runSmoke: false, miteFairnessMode: 1);

        [MenuItem("Space & Crafts/Run Mite Jump-Over Fairness Probe (Isolated Save)")]
        public static void RunMiteJumpOverFairnessProbe() => StartIsolatedArrival(runSmoke: false, miteFairnessMode: 2);

        [MenuItem("Space & Crafts/Run Mite Sidestep Fairness Probe (Isolated Save)")]
        public static void RunMiteSidestepFairnessProbe() => StartIsolatedArrival(runSmoke: false, miteFairnessMode: 3);

        [MenuItem("Space & Crafts/Run Gulch Land Route Probe (Isolated Save)")]
        public static void RunGulchLandRouteProbe() => StartIsolatedArrival(
            runSmoke: false, runGulchLandRouteProbe: true);

        [MenuItem("Space & Crafts/Run Regional Quests (Isolated Save)")]
        public static void RunRegionalQuestProbe()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RegionalQuestOnly", true);
        }

        [MenuItem("Space & Crafts/Run Field Invention Use (Isolated Save)")]
        public static void RunFieldInventionUseProbe()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.FieldUseOnly", true);
        }

        [MenuItem("Space & Crafts/Run Rainbow Land Batch (Isolated Save)")]
        public static void RunLandBatchProbe() => StartIsolatedArrival(
            runSmoke: false, runLandBatchProbe: true);

        [MenuItem("Space & Crafts/Run Rainbow Continuous Region Walk (Isolated Save)")]
        public static void RunRainbowContinuousWalk()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowContinuousWalk", true);
        }

        [MenuItem("Space & Crafts/Run Signal Meadow Prism (Isolated Save)")]
        public static void RunSignalMeadowPrism() => RunSignalMeadow(1);

        [MenuItem("Space & Crafts/Run Signal Meadow Jet (Isolated Save)")]
        public static void RunSignalMeadowJet() => RunSignalMeadow(2);

        private static void RunSignalMeadow(int choice)
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetInt("SpaceAndCrafts.RainbowSignalRelay", choice);
        }

        [MenuItem("Space & Crafts/Run Atlas Zoom (Isolated Save)")]
        public static void RunAtlasZoom()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowAtlasZoom", true);
        }

        [MenuItem("Space & Crafts/Run Splat Continuity (Isolated Save)")]
        public static void RunSplatContinuity()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.SplatRendererContinuity", true);
        }

        [MenuItem("Space & Crafts/Run Hub Jet Experiment (Isolated Save)")]
        public static void RunHubJetExperiment()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowHubJetExperiment", true);
        }

        [MenuItem("Space & Crafts/Run Field Supply Expedition (Isolated Save)")]
        public static void RunFieldSupply()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowFieldSupply", true);
        }

        [MenuItem("Space & Crafts/Run Pressure Routing Lab (Isolated Save)")]
        public static void RunPressureLab()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowPressureLab", true);
        }

        [MenuItem("Space & Crafts/Run Ribbon Landmark Walk (Isolated Save)")]
        public static void RunRibbonLandmarkWalk()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowLandmarkWalk", true);
        }

        [MenuItem("Space & Crafts/Run Castle Bridge Choice (Isolated Save)")]
        public static void RunCastleBridgeChoice() => RunCastleChoice(2);

        [MenuItem("Space & Crafts/Run Castle Pinwheel Choice (Isolated Save)")]
        public static void RunCastlePinwheelChoice() => RunCastleChoice(1);

        private static void RunCastleChoice(int choice)
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetInt("SpaceAndCrafts.CastleCraftChoice", choice);
        }

        [MenuItem("Space & Crafts/Run Counterweight Crossing (Isolated Save)")]
        public static void RunCounterweightCrossing()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowCounterweight", true);
        }

        [MenuItem("Space & Crafts/Run Sail Cart Lab (Isolated Save)")]
        public static void RunSailCartLab()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowSailLab", true);
        }

        [MenuItem("Space & Crafts/Run Summit Wind Survey (Isolated Save)")]
        public static void RunSummitWindSurvey()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowSummitWindSurvey", true);
        }

        [MenuItem("Space & Crafts/Run Lost Courier (Isolated Save)")]
        public static void RunLostCourier()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowLostCourier", true);
        }

        [MenuItem("Space & Crafts/Run Castle Bridge Walk (Isolated Save)")]
        public static void RunCastleBridgeWalk()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowCastleBridgeWalk", true);
        }

        [MenuItem("Space & Crafts/Run Castle Land Approach (Isolated Save)")]
        public static void RunCastleLandApproach()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowCastleLand", true);
        }

        [MenuItem("Space & Crafts/Run Turbine Survey and Map (Isolated Save)")]
        public static void RunTurbineSurveyAndMap()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowTurbineSurvey", true);
        }

        [MenuItem("Space & Crafts/Run Story Route and Craft (Isolated Save)")]
        public static void RunStoryRouteAndCraft()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.StoryRouteAndCraft", true);
        }

        [MenuItem("Space & Crafts/Run Player Route and Combat (Isolated Save)")]
        public static void RunPlayerRouteAndCombat()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.PlayerRouteAndCombat", true);
        }

        [MenuItem("Space & Crafts/Run Homecoming and Combat (Isolated Save)")]
        public static void RunHomecomingAndCombat()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.HomecomingAndCombat", true);
        }

        [MenuItem("Space & Crafts/Run Rainbow Feel and Terrain (Isolated Save)")]
        public static void RunRainbowFeelAndTerrain()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowFeelAndTerrain", true);
        }

        [MenuItem("Space & Crafts/Run Field Experiment Polish (Isolated Save)")]
        public static void RunFieldExperimentPolish()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.FieldExperimentPolish", true);
        }

        [MenuItem("Space & Crafts/Run Rescue and Craft Readability (Isolated Save)")]
        public static void RunRescueCraftReadability()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RescueCraftReadability", true);
        }

        [MenuItem("Space & Crafts/Run Open Land Controls (Isolated Save)")]
        public static void RunOpenLandControls()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.OpenLandControls", true);
        }

        [MenuItem("Space & Crafts/Run Field Systems (Isolated Save)")]
        public static void RunFieldSystems()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowFieldSystems", true);
        }

        [MenuItem("Space & Crafts/Run Magnet Garden (Isolated Save)")]
        public static void RunMagnetGarden()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowMagnetGarden", true);
        }

        [MenuItem("Space & Crafts/Run Balance Garden (Isolated Save)")]
        public static void RunBalanceGarden()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowBalanceGarden", true);
        }

        [MenuItem("Space & Crafts/Measure Connected Land (Isolated Save)")]
        public static void RunConnectedLand()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowConnectedLand", true);
        }

        [MenuItem("Space & Crafts/Run Pressure Jet (Isolated Save)")]
        public static void RunPressureJet()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowPressureJet", true);
        }

        [MenuItem("Space & Crafts/Run Field Exploration (Isolated Save)")]
        public static void RunFieldExploration()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowFieldExploration", true);
        }

        [MenuItem("Space & Crafts/Run Land Combat (Isolated Save)")]
        public static void RunLandCombat()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowLandCombat", true);
        }

        [MenuItem("Space & Crafts/Run Craft Motion (Isolated Save)")]
        public static void RunCraftMotion()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.CraftMotion", true);
        }

        [MenuItem("Space & Crafts/Run Splat Traversal Presentation (Isolated Save)")]
        public static void RunSplatTraversalPresentation()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SessionState.SetBool("SpaceAndCrafts.SplatTraversalPresentation", true);
                SessionState.SetBool("SpaceAndCrafts.CaptureTraversalFrames", true);
            }
        }

        [MenuItem("Space & Crafts/Run Creek Survey (Isolated Save)")]
        public static void RunCreekSurvey()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowCreekSurvey", true);
        }

        [MenuItem("Space & Crafts/Run Creek Trail (Isolated Save)")]
        public static void RunCreekTrail()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowCreekTrail", true);
        }

        [MenuItem("Space & Crafts/Run Portable Crossing (Isolated Save)")]
        public static void RunPortableCrossing()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowPortableCrossing", true);
        }

        [MenuItem("Space & Crafts/Run Portable Craft (Isolated Save)")]
        public static void RunPortableCraft()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowPortableCraft", true);
        }
        [MenuItem("Space & Crafts/Run Rainbow Field Pairs (Isolated Save)")]
        public static void RunRainbowFieldPairs()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowFieldPairs", true);
        }
        [MenuItem("Space & Crafts/Run Rainbow Materials and Connected Land (Isolated Save)")]
        public static void RunRainbowMaterialsAndLand()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowMaterialsAndLand", true);
        }

        [MenuItem("Space & Crafts/Run Arrival Camera Bounds (Isolated Save)")]
        public static void RunArrivalCameraBounds()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.ArrivalCameraBounds", true);
        }

        [MenuItem("Space & Crafts/Run Arrival Audio (Isolated Save)")]
        public static void RunArrivalAudio()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.ArrivalAudio", true);
        }

        [MenuItem("Space & Crafts/Run Craft Enemy Timing (Isolated Save)")]
        public static void RunCraftEnemyTiming()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.CraftEnemyTiming", true);
        }

        [MenuItem("Space & Crafts/Run Splat Motion Stability (Isolated Save)")]
        public static void RunSplatMotionStability()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.SplatMotionStability", true);
        }

        [MenuItem("Space & Crafts/Run Breezewick Route (Isolated Save)")]
        public static void RunBreezewickRoute()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowBreezewickRoute", true);
        }

        [MenuItem("Space & Crafts/Run Breezewick Lift (Isolated Save)")]
        public static void RunBreezewickLift() => RunBreezewick(1);

        [MenuItem("Space & Crafts/Run Breezewick Span (Isolated Save)")]
        public static void RunBreezewickSpan() => RunBreezewick(2);

        private static void RunBreezewick(int choice)
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetInt("SpaceAndCrafts.RainbowBreezewickChoice", choice);
        }

        [MenuItem("Space & Crafts/Run Rainbow Encounter (Isolated Save)")]
        public static void RunRainbowEncounter()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowEncounterOnly", true);
        }

        [MenuItem("Space & Crafts/Run Rainbow Deposits (Isolated Save)")]
        public static void RunRainbowDeposits()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowDepositsOnly", true);
        }

        [MenuItem("Space & Crafts/Run Rainbow Field Sites (Isolated Save)")]
        public static void RunRainbowFieldSites()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowFieldSitesOnly", true);
        }

        [MenuItem("Space & Crafts/Run Rainbow Atlas Controller (Isolated Save)")]
        public static void RunRainbowAtlasController()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowAtlasControllerOnly", true);
        }

        [MenuItem("Space & Crafts/Measure Rainbow Activity Density (Isolated Save)")]
        public static void RunRainbowDensity()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowDensityOnly", true);
        }

        [MenuItem("Space & Crafts/Run Thread Loom (Isolated Save)")]
        public static void RunThreadLoom()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowThreadLoomOnly", true);
        }

        [MenuItem("Space & Crafts/Run Rainbow Wildlife (Isolated Save)")]
        public static void RunRainbowWildlife()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowWildlifeOnly", true);
        }

        [MenuItem("Space & Crafts/Run Rainbow Waystones (Isolated Save)")]
        public static void RunRainbowWaystones()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowWaystoneOnly", true);
        }

        [MenuItem("Space & Crafts/Run Summit Coach (Isolated Save)")]
        public static void RunSummitCoach()
        {
            StartIsolatedArrival(runSmoke: false, runLandBatchProbe: true);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool("SpaceAndCrafts.RainbowSummitCoach", true);
        }

        [MenuItem("Space & Crafts/Run Continuous Rainbow Route (Isolated Save)")]
        public static void RunContinuousRouteProbe() => StartIsolatedArrival(
            runSmoke: false, runContinuousRouteProbe: true);

        private static void StartIsolatedArrival(bool runSmoke, bool strictManualTraversal = false,
            bool runBossImpactProbe = false, bool runGroundPoundProbe = false,
            bool runGulchBoingRelayProbe = false,
            bool runSafeApproachProbe = false, bool runRattleCameraApproachProbe = false,
            bool neutralRecoveryProbe = false,
            bool backstepAfterNeutral = false, bool runButtonBoltProbe = false,
            bool runDoomOrbWaterProbe = false, bool runBossEndingAcceptanceProbe = false,
            bool runGulchLandRouteProbe = false,
            bool runContinuousRouteProbe = false, bool runLandBatchProbe = false,
            bool runPortablePuckProbe = false,
            bool runMeasuredPortableProbe = false,
            bool runMaterialMixerProbe = false,
            bool runWaterAimProbe = false,
            bool runPhaseGateProbe = false, bool runBridgeLandingProbe = false,
            int miteFairnessMode = -1)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[ArrivalSmoke] Already in play mode.");
                return;
            }

            if (SessionState.GetBool(SessionKey, false)
                || PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                CleanupIsolatedSession();
            }

            try
            {
                // A unique project Temp root isolates this smoke from the legacy
                // save and all user slots. Keep it as an artifact after the run.
                var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                var runId = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N");
                var isolatedRoot = Path.Combine(projectRoot, "Temp", "ArrivalFreshSaveAcceptance", runId);

                SessionState.SetInt(PriorBoundSlotKey, PlayerProgressSave.BoundSlotForEditorTesting);
                SessionState.SetBool(PriorRestoreSessionKey, PlayerProgressSave.ShouldRestoreSessionProgress);
                SessionState.SetString(PriorProgressCacheKey,
                    PlayerProgressSave.CaptureEditorCacheJsonForTesting());
                SessionState.SetString(PriorIndexCacheKey,
                    GameSlotStore.CaptureEditorIndexCacheJsonForTesting());
                SessionState.SetBool(PriorStateCapturedKey, true);
                SessionState.SetString(RootKey, isolatedRoot);
                SessionState.SetBool(SessionKey, true);
                SessionState.SetBool(RunSmokeKey, runSmoke);
                SessionState.SetBool(StrictTraversalKey, strictManualTraversal);
                SessionState.SetBool(PortablePuckProbeKey, runPortablePuckProbe);
                SessionState.SetBool(MeasuredPortableProbeKey, runMeasuredPortableProbe);
                SessionState.SetBool(MaterialMixerProbeKey, runMaterialMixerProbe);
                SessionState.SetBool(WaterAimProbeKey, runWaterAimProbe);
                SessionState.SetBool(BridgeLandingProbeKey, runBridgeLandingProbe);
                SessionState.SetBool(PhaseGateProbeKey, runPhaseGateProbe);
                SessionState.SetBool(BossImpactProbeKey, runBossImpactProbe);
                SessionState.SetBool(BossImpactNeutralRecoveryKey, neutralRecoveryProbe);
                SessionState.SetBool(BossImpactBackstepRecoveryKey,
                    neutralRecoveryProbe && backstepAfterNeutral);
                SessionState.SetBool(GroundPoundProbeKey, runGroundPoundProbe);
                SessionState.SetBool(GulchBoingRelayProbeKey, runGulchBoingRelayProbe);
                SessionState.SetBool(BossEndingProbeKey, runBossEndingAcceptanceProbe);
                SessionState.SetBool(SafeApproachProbeKey, runSafeApproachProbe);
                SessionState.SetBool(RattleCameraApproachProbeKey, runRattleCameraApproachProbe);
                SessionState.SetBool(ButtonBoltProbeKey, runButtonBoltProbe);
                SessionState.SetBool(DoomOrbWaterProbeKey, runDoomOrbWaterProbe);
                SessionState.SetBool(MiteFairnessProbeKey, miteFairnessMode >= 0);
                SessionState.SetInt(MiteFairnessModeKey, Mathf.Max(0, miteFairnessMode));
                SessionState.SetBool(GulchLandRouteProbeKey, runGulchLandRouteProbe);
                SessionState.SetBool(ContinuousRouteProbeKey, runContinuousRouteProbe);
                SessionState.SetBool(LandBatchProbeKey, runLandBatchProbe);
                SessionState.SetBool(DoneKey, false);
                SessionState.SetBool(PassKey, false);
                SessionState.SetString(ReportKey, string.Empty);

                PersistentStoragePaths.BeginEditorIsolatedSession(isolatedRoot);
                if (Directory.GetFiles(isolatedRoot, "*", SearchOption.AllDirectories).Length != 0)
                {
                    throw new IOException("The unique isolated save root was not empty before smoke startup.");
                }

                PlayerProgressSave.BindSlot(-1);
                PlayerProgressSave.BeginFreshSession();
                PlayerProgressSave.Load();
                GameSlotStore.LoadIndex();
                ValidateIsolatedPaths();

                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                EditorApplication.EnterPlaymode();
                EditorApplication.delayCall += CheckCancelledPlayModeEntry;
            }
            catch (Exception exception)
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPlaying)
                {
                    PersistentStoragePaths.DisableEditorIsolatedRoot();
                    EditorApplication.ExitPlaymode();
                }
                else
                {
                    CleanupIsolatedSession();
                }

                Debug.LogError("[ArrivalSmoke] Could not start isolated fresh-save smoke; user saves were not used. " + exception);
            }
        }

        [InitializeOnLoadMethod]
        private static void HookPlayMode()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            ArrivalPlayModeSmokeBridge.Finished -= OnSmokeFinished;
            ArrivalPlayModeSmokeBridge.Finished += OnSmokeFinished;
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;

            if (!SessionState.GetBool(SessionKey, false)
                && PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                CleanupIsolatedSession();
            }
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(SessionKey, false))
            {
                try
                {
                    ValidateIsolatedPaths();
                    PlayerProgressSave.BindSlot(-1);
                    PlayerProgressSave.BeginFreshSession();
                    PlayerProgressSave.Load();
                    GameSlotStore.LoadIndex();

                    if (SessionState.GetBool("SpaceAndCrafts.HubReturnAcceptance", false))
                    {
                        var host = new GameObject("~HubReturnAcceptanceProbe");
                        UnityEngine.Object.DontDestroyOnLoad(host);
                        host.AddComponent<HubReturnAcceptanceProbe>();
                    }
                    else if (SessionState.GetBool(BossEndingProbeKey, false))
                    {
                        var host = new GameObject("~ArrivalBossEndingAcceptanceProbe");
                        UnityEngine.Object.DontDestroyOnLoad(host);
                        host.AddComponent<ArrivalBossEndingAcceptanceProbe>();
                    }
                    else if (SessionState.GetBool(PortablePuckProbeKey, false))
                    {
                        ArrivalPlayModeSmokeRunner.StartPortablePuckProbeForTesting();
                    }
                    else if (SessionState.GetBool(MeasuredPortableProbeKey, false))
                    {
                        ArrivalPlayModeSmokeRunner.StartMeasuredPortableProbeForTesting();
                    }
                    else if (SessionState.GetBool(MaterialMixerProbeKey, false))
                    {
                        ArrivalPlayModeSmokeRunner.StartMaterialMixerProbeForTesting();
                    }
                    else if (SessionState.GetBool(WaterAimProbeKey, false))
                    {
                        ArrivalPlayModeSmokeRunner.StartWaterAimProbeForTesting();
                    }
                    else if (SessionState.GetBool(BridgeLandingProbeKey, false))
                    {
                        ArrivalPlayModeSmokeRunner.StartBridgeLandingProbeForTesting();
                    }
                    else if (SessionState.GetBool(PhaseGateProbeKey, false))
                    {
                        ArrivalPlayModeSmokeRunner.StartPhaseGateProbeForTesting();
                    }
                    else if (SessionState.GetBool(RunSmokeKey, false))
                    {
                        ArrivalPlayModeSmokeBridge.StrictManualTraversal =
                            SessionState.GetBool(StrictTraversalKey, false);
                        var host = new GameObject("~ArrivalPlayModeSmoke");
                        UnityEngine.Object.DontDestroyOnLoad(host);
                        host.AddComponent<ArrivalPlayModeSmokeRunner>();
                    }
                    else if (SessionState.GetBool(BossImpactProbeKey, false))
                    {
                        var host = new GameObject("~ArrivalBossImpactProbe");
                        UnityEngine.Object.DontDestroyOnLoad(host);
                        var probe = host.AddComponent<ArrivalBossImpactProbe>();
                        probe.ConfigureRecoveryObservation(
                            SessionState.GetBool(BossImpactNeutralRecoveryKey, false),
                            SessionState.GetBool(BossImpactBackstepRecoveryKey, false));
                    }
                    else if (SessionState.GetBool(GroundPoundProbeKey, false))
                    {
                        var host = new GameObject("~ArrivalGroundPoundProbe");
                        UnityEngine.Object.DontDestroyOnLoad(host);
                        host.AddComponent<ArrivalGroundPoundProbe>();
                    }
                    else if (SessionState.GetBool(GulchBoingRelayProbeKey, false))
                    {
                        var host = new GameObject("~ArrivalGulchBoingRelayProbe");
                        UnityEngine.Object.DontDestroyOnLoad(host);
                        host.AddComponent<ArrivalGulchBoingRelayProbe>();
                    }
                    else if (SessionState.GetBool(SafeApproachProbeKey, false))
                    {
                        var host = new GameObject("~ArrivalSafeApproachProbe");
                        UnityEngine.Object.DontDestroyOnLoad(host);
                        host.AddComponent<ArrivalSafeApproachProbe>();
                    }
                    else if (SessionState.GetBool(RattleCameraApproachProbeKey, false))
                    {
                        var host = new GameObject("~ArrivalRattleCameraApproachProbe");
                        UnityEngine.Object.DontDestroyOnLoad(host);
                        host.AddComponent<ArrivalRattleCameraApproachProbe>();
                    }
                    else if (SessionState.GetBool(ButtonBoltProbeKey, false))
                    {
                        var host = new GameObject("~ArrivalButtonBoltGuardProbe");
                        UnityEngine.Object.DontDestroyOnLoad(host);
                        host.AddComponent<ArrivalButtonBoltGuardProbe>();
                    }
                    else if (SessionState.GetBool(DoomOrbWaterProbeKey, false))
                    {
                        var host = new GameObject("~ArrivalDoomOrbWaterProbe");
                        UnityEngine.Object.DontDestroyOnLoad(host);
                        host.AddComponent<ArrivalDoomOrbWaterProbe>();
                    }
                    else if (SessionState.GetBool(MiteFairnessProbeKey, false))
                    {
                        var host = new GameObject("~ArrivalScrapMiteFairnessProbe");
                        UnityEngine.Object.DontDestroyOnLoad(host);
                        host.AddComponent<ArrivalScrapMiteFairnessProbe>()
                            .ConfigureResponseMode(SessionState.GetInt(MiteFairnessModeKey, 0));
                    }
                    else if (SessionState.GetBool(GulchLandRouteProbeKey, false))
                    {
                        var host = new GameObject("~ArrivalGulchLandRouteProbe");
                        UnityEngine.Object.DontDestroyOnLoad(host);
                        host.AddComponent<ArrivalGulchLandRouteProbe>();
                    }
                    else if (SessionState.GetBool(LandBatchProbeKey, false))
                    {
                        var host = new GameObject("~ArrivalLandBatchProbe");
                        UnityEngine.Object.DontDestroyOnLoad(host);
                        host.AddComponent<ArrivalLandBatchProbe>();
                    }
                    else if (SessionState.GetBool(ContinuousRouteProbeKey, false))
                    {
                        var host = new GameObject("~ArrivalContinuousRouteProbe");
                        UnityEngine.Object.DontDestroyOnLoad(host);
                        host.AddComponent<ArrivalContinuousRouteProbe>();
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogError("[ArrivalSmoke] Isolated save preflight failed closed. " + exception);
                    PersistentStoragePaths.DisableEditorIsolatedRoot();
                    EditorApplication.ExitPlaymode();
                }

                return;
            }

            if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(SessionKey, false))
            {
                var done = SessionState.GetBool(DoneKey, false);
                var pass = SessionState.GetBool(PassKey, false);
                var wasSmokeRun = SessionState.GetBool(RunSmokeKey, false);
                var wasPhaseGateProbe = SessionState.GetBool(PhaseGateProbeKey, false);
                var wasBossImpactProbe = SessionState.GetBool(BossImpactProbeKey, false);
                var wasGroundPoundProbe = SessionState.GetBool(GroundPoundProbeKey, false);
                var wasGulchBoingRelayProbe = SessionState.GetBool(GulchBoingRelayProbeKey, false);
                var wasBossEndingProbe = SessionState.GetBool(BossEndingProbeKey, false);
                var wasSafeApproachProbe = SessionState.GetBool(SafeApproachProbeKey, false);
                var wasRattleCameraApproachProbe = SessionState.GetBool(RattleCameraApproachProbeKey, false);
                var wasButtonBoltProbe = SessionState.GetBool(ButtonBoltProbeKey, false);
                var wasDoomOrbWaterProbe = SessionState.GetBool(DoomOrbWaterProbeKey, false);
                var wasMiteFairnessProbe = SessionState.GetBool(MiteFairnessProbeKey, false);
                var wasGulchLandRouteProbe = SessionState.GetBool(GulchLandRouteProbeKey, false);
                var report = SessionState.GetString(ReportKey, string.Empty);
                var isolatedRoot = SessionState.GetString(RootKey, string.Empty);
                CleanupIsolatedSession();

                if (!done)
                {
                    var label = wasBossEndingProbe ? "Rattle-to-hub acceptance probe was cancelled"
                        : wasPhaseGateProbe ? "Secret Nook Phase gate probe was cancelled"
                        : wasGroundPoundProbe ? "Isolated ground-pound relay probe was cancelled"
                        : wasGulchBoingRelayProbe ? "Gulch Boing relay probe was cancelled"
                        : wasBossImpactProbe ? "Isolated boss impact probe was cancelled"
                        : wasButtonBoltProbe ? "Button-Bolt Guard acceptance was cancelled"
                        : wasDoomOrbWaterProbe ? "Doom Orb water aim acceptance was cancelled"
                        : wasMiteFairnessProbe ? "Scrap Mite fairness probe was cancelled"
                        : wasGulchLandRouteProbe ? "Gulch land route probe was cancelled"
                        : wasRattleCameraApproachProbe ? "Rattle camera approach probe was cancelled"
                        : wasSafeApproachProbe ? "Isolated safe approach probe was cancelled"
                        : wasSmokeRun ? "Isolated smoke was cancelled" : "Isolated Arrival preview ended";
                    Debug.Log("[ArrivalSmoke] " + label + ". User progress remains unchanged. Test data: " + isolatedRoot);
                    return;
                }

                SessionState.SetBool(DoneKey, false);
                if (!Application.isBatchMode)
                {
                    var runLabel = wasBossEndingProbe ? "Rattle-to-hub acceptance probe"
                        : wasPhaseGateProbe ? "Secret Nook Phase gate probe"
                        : wasGroundPoundProbe ? "Ground-pound relay probe"
                        : wasGulchBoingRelayProbe ? "Gulch Boing relay probe"
                        : wasBossImpactProbe ? "Boss impact probe"
                        : wasButtonBoltProbe ? "Button-Bolt Guard acceptance"
                        : wasDoomOrbWaterProbe ? "Doom Orb water aim acceptance"
                        : wasMiteFairnessProbe ? "Scrap Mite fairness probe"
                        : wasGulchLandRouteProbe ? "Gulch land route probe"
                        : wasRattleCameraApproachProbe ? "Rattle camera approach probe"
                        : wasSafeApproachProbe ? "Safe approach probe" : "Isolated smoke";
                    if (pass)
                    {
                        Debug.Log("[ArrivalSmoke] " + runLabel + " finished; Unity remains open. Isolated save artifacts: " + isolatedRoot + "\n" + report);
                    }
                    else
                    {
                        Debug.LogError("[ArrivalSmoke] " + runLabel + " failed; Unity remains open. Isolated save artifacts: " + isolatedRoot + "\n" + report);
                    }
                }
                else if (pass)
                {
                    Debug.Log("[ArrivalSmoke] Batch exit 0\n" + report);
                    EditorApplication.Exit(0);
                }
                else
                {
                    Debug.LogError("[ArrivalSmoke] Batch exit 1\n" + report);
                    EditorApplication.Exit(1);
                }
            }
        }

        private static void OnSmokeFinished(bool pass, string report)
        {
            SessionState.SetBool(PassKey, pass);
            SessionState.SetString(ReportKey, report ?? string.Empty);
            SessionState.SetBool(DoneKey, true);
            if (EditorApplication.isPlaying)
            {
                EditorApplication.ExitPlaymode();
            }
        }

        private static void CheckCancelledPlayModeEntry()
        {
            if (!SessionState.GetBool(SessionKey, false)
                || EditorApplication.isPlaying
                || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            var isolatedRoot = SessionState.GetString(RootKey, string.Empty);
            var wasSmokeRun = SessionState.GetBool(RunSmokeKey, false);
            var wasBossImpactProbe = SessionState.GetBool(BossImpactProbeKey, false);
            var wasGroundPoundProbe = SessionState.GetBool(GroundPoundProbeKey, false);
            var wasGulchBoingRelayProbe = SessionState.GetBool(GulchBoingRelayProbeKey, false);
            var wasBossEndingProbe = SessionState.GetBool(BossEndingProbeKey, false);
            var wasSafeApproachProbe = SessionState.GetBool(SafeApproachProbeKey, false);
            var wasRattleCameraApproachProbe = SessionState.GetBool(RattleCameraApproachProbeKey, false);
            var wasButtonBoltProbe = SessionState.GetBool(ButtonBoltProbeKey, false);
            var wasDoomOrbWaterProbe = SessionState.GetBool(DoomOrbWaterProbeKey, false);
            var wasMiteFairnessProbe = SessionState.GetBool(MiteFairnessProbeKey, false);
            var wasGulchLandRouteProbe = SessionState.GetBool(GulchLandRouteProbeKey, false);
            CleanupIsolatedSession();
            var label = wasBossEndingProbe ? "Rattle-to-hub acceptance probe entry was cancelled"
                : wasGroundPoundProbe ? "Ground-pound relay probe entry was cancelled"
                : wasGulchBoingRelayProbe ? "Gulch Boing relay probe entry was cancelled"
                : wasBossImpactProbe ? "Boss impact probe entry was cancelled"
                : wasButtonBoltProbe ? "Button-Bolt Guard acceptance entry was cancelled"
                : wasDoomOrbWaterProbe ? "Doom Orb water aim acceptance entry was cancelled"
                : wasMiteFairnessProbe ? "Scrap Mite fairness probe entry was cancelled"
                : wasGulchLandRouteProbe ? "Gulch land route probe entry was cancelled"
                : wasRattleCameraApproachProbe ? "Rattle camera approach probe entry was cancelled"
                : wasSafeApproachProbe ? "Safe approach probe entry was cancelled"
                : wasSmokeRun ? "Play Mode smoke entry was cancelled" : "Isolated preview entry was cancelled";
            Debug.LogWarning("[ArrivalSmoke] " + label + ". User progress remains unchanged. Isolated data: " + isolatedRoot);
        }

        private static void OnBeforeAssemblyReload()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                return;
            }

            // Entering Play Mode performs a normal domain reload. Preserve the
            // isolated root only for that transition; all other reloads fail closed.
            var enteringPlayMode = EditorApplication.isPlayingOrWillChangePlaymode
                && !EditorApplication.isPlaying;
            if (!enteringPlayMode)
            {
                if (EditorApplication.isPlaying)
                {
                    PersistentStoragePaths.DisableEditorIsolatedRoot();
                }
                else
                {
                    CleanupIsolatedSession();
                }
            }
        }

        private static void ValidateIsolatedPaths()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                throw new InvalidOperationException("The isolated save sentinel is not active.");
            }

            if (!PersistentStoragePaths.IsWithinRoot(PlayerProgressSave.SavePath)
                || !PersistentStoragePaths.IsWithinRoot(GameSlotStore.IndexPath)
                || !PersistentStoragePaths.IsWithinRoot(GameSlotStore.SlotProgressPath(0)))
            {
                throw new InvalidOperationException("Legacy, slot-index, or slot-progress path escaped the isolated Temp root.");
            }
        }

        private static void CleanupIsolatedSession()
        {
            var restoreStateCaptured = SessionState.GetBool(PriorStateCapturedKey, false);
            var priorBoundSlot = SessionState.GetInt(PriorBoundSlotKey, -1);
            var priorRestoreSession = SessionState.GetBool(PriorRestoreSessionKey, false);

            // Clear the test root before restoring the user's saved slot context.
            PersistentStoragePaths.EndEditorIsolatedSession();
            SessionState.SetBool(SessionKey, false);
            SessionState.SetBool(RunSmokeKey, false);
            SessionState.SetBool(StrictTraversalKey, false);
            SessionState.SetBool(PortablePuckProbeKey, false);
            SessionState.SetBool(MeasuredPortableProbeKey, false);
            SessionState.SetBool(MaterialMixerProbeKey, false);
            SessionState.SetBool(WaterAimProbeKey, false);
            SessionState.SetBool(BridgeLandingProbeKey, false);
            SessionState.SetBool(PhaseGateProbeKey, false);
            SessionState.SetBool(BossImpactProbeKey, false);
            SessionState.SetBool(GroundPoundProbeKey, false);
            SessionState.SetBool(GulchBoingRelayProbeKey, false);
            SessionState.SetBool(BossEndingProbeKey, false);
            SessionState.SetBool("SpaceAndCrafts.HubReturnAcceptance", false);
            SessionState.SetBool(SafeApproachProbeKey, false);
            SessionState.SetBool(RattleCameraApproachProbeKey, false);
            SessionState.SetBool(ButtonBoltProbeKey, false);
            SessionState.SetBool(DoomOrbWaterProbeKey, false);
            SessionState.SetBool(MiteFairnessProbeKey, false);
            SessionState.SetBool(GulchLandRouteProbeKey, false);
            SessionState.SetBool(ContinuousRouteProbeKey, false);
            SessionState.SetBool(LandBatchProbeKey, false);
            SessionState.SetBool("SpaceAndCrafts.RainbowContinuousWalk", false);
            SessionState.SetBool("SpaceAndCrafts.RainbowDensityOnly", false);
            SessionState.SetBool("SpaceAndCrafts.RainbowThreadLoomOnly", false);
            SessionState.SetBool("SpaceAndCrafts.RainbowWildlifeOnly", false);
            SessionState.SetBool("SpaceAndCrafts.RainbowWaystoneOnly", false);
            SessionState.SetBool("SpaceAndCrafts.RainbowAtlasControllerOnly", false);
            SessionState.SetBool("SpaceAndCrafts.RainbowFieldSitesOnly", false);
            SessionState.SetBool("SpaceAndCrafts.RainbowDepositsOnly", false);
            SessionState.EraseBool("SpaceAndCrafts.OpenLandControls");
            SessionState.EraseBool("SpaceAndCrafts.RescueCraftReadability");
            SessionState.EraseBool("SpaceAndCrafts.FieldExperimentPolish");
            SessionState.EraseBool("SpaceAndCrafts.RainbowFeelAndTerrain");
            SessionState.EraseBool("SpaceAndCrafts.HomecomingAndCombat");
            SessionState.EraseBool("SpaceAndCrafts.PlayerRouteAndCombat");
            SessionState.EraseBool("SpaceAndCrafts.StoryRouteAndCraft");
            SessionState.EraseBool("SpaceAndCrafts.CraftMotion");
            SessionState.EraseBool("SpaceAndCrafts.SplatTraversalPresentation");
            SessionState.EraseBool("SpaceAndCrafts.RainbowLandCombat");
            SessionState.EraseBool("SpaceAndCrafts.RainbowFieldExploration");
            SessionState.EraseBool("SpaceAndCrafts.RainbowPressureJet");
            SessionState.EraseBool("SpaceAndCrafts.RainbowConnectedLand");
            SessionState.EraseBool("SpaceAndCrafts.RainbowFieldSupply");
            SessionState.EraseBool("SpaceAndCrafts.RainbowHubJetExperiment");
            SessionState.EraseBool("SpaceAndCrafts.SplatRendererContinuity");
            SessionState.EraseBool("SpaceAndCrafts.RainbowAtlasZoom");
            SessionState.EraseBool("SpaceAndCrafts.RainbowPressureLab");
            SessionState.EraseBool("SpaceAndCrafts.RainbowLandmarkWalk");
            SessionState.EraseInt("SpaceAndCrafts.CastleCraftChoice");
            SessionState.EraseBool("SpaceAndCrafts.RainbowCastleLand");
            SessionState.EraseBool("SpaceAndCrafts.RainbowBalanceGarden");
            SessionState.EraseBool("SpaceAndCrafts.RainbowFieldSystems");
            SessionState.EraseBool("SpaceAndCrafts.RainbowMagnetGarden");
            SessionState.EraseInt("SpaceAndCrafts.RainbowSignalRelay");
            SessionState.EraseBool("SpaceAndCrafts.CaptureTraversalFrames");
            SessionState.EraseBool("SpaceAndCrafts.RainbowCreekSurvey");
            SessionState.EraseBool("SpaceAndCrafts.RainbowCreekTrail");
            SessionState.EraseBool("SpaceAndCrafts.RainbowPortableCrossing");
            SessionState.EraseBool("SpaceAndCrafts.RainbowPortableCraft");
            SessionState.EraseBool("SpaceAndCrafts.RainbowFieldPairs");
            SessionState.EraseBool("SpaceAndCrafts.RainbowCastleBridgeWalk");
            SessionState.EraseBool("SpaceAndCrafts.RainbowLostCourier");
            SessionState.EraseBool("SpaceAndCrafts.SplatMotionStability");
            SessionState.EraseBool("SpaceAndCrafts.RainbowBreezewickRoute");
            SessionState.EraseInt("SpaceAndCrafts.RainbowBreezewickChoice");
            SessionState.SetBool("SpaceAndCrafts.RainbowEncounterOnly", false);
            SessionState.EraseInt(MiteFairnessModeKey);
            ArrivalPlayModeSmokeBridge.StrictManualTraversal = false;
            SessionState.SetBool(DoneKey, false);
            SessionState.EraseBool(PassKey);
            SessionState.EraseString(ReportKey);

            try
            {
                if (restoreStateCaptured)
                {
                    PlayerProgressSave.RestoreEditorSessionStateForTesting(priorBoundSlot,
                        priorRestoreSession, SessionState.GetString(PriorProgressCacheKey, string.Empty));
                    GameSlotStore.RestoreEditorIndexCacheForTesting(
                        SessionState.GetString(PriorIndexCacheKey, string.Empty));
                }
            }
            catch (Exception exception)
            {
                Debug.LogError("[ArrivalSmoke] Test root was cleared, but cached user save context could not be restored: " + exception);
            }
            finally
            {
                SessionState.SetBool(PriorStateCapturedKey, false);
                SessionState.EraseString(RootKey);
                SessionState.EraseString(PriorProgressCacheKey);
                SessionState.EraseString(PriorIndexCacheKey);
                SessionState.EraseInt(PriorBoundSlotKey);
                SessionState.EraseBool(PriorRestoreSessionKey);
            }
        }
    }
}
#endif
