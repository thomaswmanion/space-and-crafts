#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.DebugTools;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Isolated route check for field crafts and the optional meadow discovery.</summary>
    public sealed class ArrivalLandBatchProbe : MonoBehaviour
    {
        private SplatMotor _motor;
        private SplatInputReader _input;
        private SplatInteractor _interactor;
        private Camera _camera;
        private bool _arrived;
        private bool _warped;

        private IEnumerator Start()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Finish(false, "Isolated save required.");
                yield break;
            }

            _motor = FindAnyObjectByType<SplatMotor>();
            _input = _motor != null ? _motor.GetComponent<SplatInputReader>() : null;
            _interactor = _motor != null ? _motor.GetComponent<SplatInteractor>() : null;
            _camera = Camera.main;
            var inventory = FindAnyObjectByType<InventoryComponent>();
            var session = FindAnyObjectByType<LevelSession>();
            if (_motor == null || _input == null || _interactor == null || _camera == null
                || inventory == null || session == null)
            {
                Finish(false, "Missing player or session.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowAtlasZoom", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowAtlasZoom");
                bool passed = RainbowAtlasZoomProbe.Run(out var report);
                Finish(passed, report);
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.SplatRendererContinuity", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.SplatRendererContinuity");
                bool passed = false; string report = null;
                yield return SplatRendererContinuityProbe.Run(_motor.transform,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Splat continuity did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowHubJetExperiment", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowHubJetExperiment");
                bool passed = false; string report = null;
                yield return RainbowHubJetExperimentProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Hub jet experiment did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowTurbineSurvey", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowTurbineSurvey");
                if (!RainbowExplorationMapProbe.Run(out var mapReport))
                { Finish(false, "Exploration map: " + mapReport); yield break; }
                bool passed = false; string report = null;
                yield return RainbowTurbinePhysicalProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                if (!passed)
                { Finish(false, mapReport + " " + (report ?? "Turbine input did not finish.")); yield break; }
                float area = 0f; string areaReport = null;
                yield return RainbowWalkableAreaProbe.Run(_motor, (value, msg) => { area = value; areaReport = msg; });
                Finish(area >= 714000f, mapReport + " " + report + " " + areaReport);
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowFieldSupply", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowFieldSupply");
                bool passed = false; string report = null;
                yield return RainbowFieldSupplyProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Field supply did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowPressureLab", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowPressureLab");
                bool passed = false; string report = null;
                yield return RainbowPressureLabProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Pressure lab did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowLandmarkWalk", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowLandmarkWalk");
                bool passed = false; string report = null;
                yield return RainbowLandmarkWalkProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Landmark walk did not finish.");
                yield break;
            }
            int castleChoice = UnityEditor.SessionState.GetInt("SpaceAndCrafts.CastleCraftChoice", 0);
            if (castleChoice != 0)
            {
                UnityEditor.SessionState.EraseInt("SpaceAndCrafts.CastleCraftChoice");
                bool passed = false; string report = null;
                yield return RainbowContinuousRouteProbe.RunCastleChoice(_motor, _input, _camera,
                    castleChoice == 2, (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Castle craft choice did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowCastleLand", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowCastleLand");
                bool passed = false; string report = null;
                yield return RainbowCastleLandProbe.Run(_motor, _input, _camera, (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Castle land approach did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.StoryRouteAndCraft", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.StoryRouteAndCraft");
                bool relay = false, choice = false, occlusion = false;
                string rr = null, cr = null, occlusionReport = null;
                ScrapRelayCountdownProbe.Run((ok, msg) => { relay = ok; rr = msg; });
                RainbowCombinationChoiceProbe.Run((ok, msg) => { choice = ok; cr = msg; });
                SplatBossVisualOcclusionProbe.Run((ok, msg) => { occlusion = ok; occlusionReport = msg; });
                bool centered = !SpaceAndCrafts.UI.RattleRelayDirectionMarker.TryGetDirection(
                    new Vector3(.5f, .5f, 1f), Vector3.forward, out _);
                bool right = SpaceAndCrafts.UI.RattleRelayDirectionMarker.TryGetDirection(
                    new Vector3(1.2f, .5f, 1f), Vector3.right, out var rightDirection)
                    && rightDirection.x > .99f;
                bool behind = SpaceAndCrafts.UI.RattleRelayDirectionMarker.TryGetDirection(
                    new Vector3(.5f, .5f, -1f), new Vector3(-1f, 0f, -1f), out var behindDirection)
                    && behindDirection.x < -.99f;
                bool presentation = false; string presentationReport = null;
                RainbowPresentationProbe.Run((ok, msg) => { presentation = ok; presentationReport = msg; });
                bool assembly = false; string assemblyReport = null;
                RainbowPortableAssemblyProbe.Run(_motor.gameObject, (ok, msg) => { assembly = ok; assemblyReport = msg; });
                bool seam = false; string seamReport = null;
                RainbowHubConnectionProbe.Run((ok, msg) => { seam = ok; seamReport = msg; });
                Finish(relay && choice && occlusion && centered && right && behind && presentation && assembly && seam,
                    $"Relay={relay}: {rr} Choice={choice}: {cr} Occlusion={occlusion}: {occlusionReport} Marker centered/right/behind={centered}/{right}/{behind}. Presentation={presentation}: {presentationReport} Assembly={assembly}: {assemblyReport} Seam={seam}: {seamReport}");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.PlayerRouteAndCombat", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.PlayerRouteAndCombat");
                bool cover = false;
                string report = null;
                ScrapSpitterCancelProbe.Run((ok, msg) => { cover = ok; report = msg; });
                Finish(cover, $"Spitter cancellation={cover}: {report}");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.HomecomingAndCombat", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.HomecomingAndCombat");
                bool home = false, cover = false, jet = false, camera = false;
                string hr = null, cr = null, jr = null, ar = null;
                RainbowBeaconHomecomingProbe.Run((ok, msg) => { home = ok; hr = msg; });
                ScrapDoomOrbCoverProbe.Run((ok, msg) => { cover = ok; cr = msg; });
                RainbowJetPreviewProbe.Run((ok, msg) => { jet = ok; jr = msg; });
                SplatCameraOwnershipProbe.Run((ok, msg) => { camera = ok; ar = msg; });
                Finish(home && cover && jet && camera,
                    $"Homecoming={home}: {hr} Cover={cover}: {cr} Jet={jet}: {jr} Camera={camera}: {ar}");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowFeelAndTerrain", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowFeelAndTerrain");
                bool landing = false, surface = false, terrain = false, vista = false, motion = false, garden = false;
                string lr = null, sr = null, tr = null, vr = null, mr = null, gr = null;
                SplatLandingWeightProbe.Run((ok, msg) => { landing = ok; lr = msg; });
                SplatSurfaceFinishProbe.Run(_motor.transform, (ok, msg) => { surface = ok; sr = msg; });
                RainbowMagneticPuckTerrainProbe.Run((ok, msg) => { terrain = ok; tr = msg; });
                RainbowVistaLabelProbe.Run((ok, msg) => { vista = ok; vr = msg; });
                yield return SplatMotionStabilityProbe.Run(_motor, _input, _camera, (ok, msg) => { motion = ok; mr = msg; });
                yield return RainbowMagnetGardenProbe.Run(_motor, _input, _camera, (ok, msg) => { garden = ok; gr = msg; });
                Finish(landing && surface && terrain && vista && motion && garden,
                    $"Landing={landing}: {lr} Surface={surface}: {sr} Terrain={terrain}: {tr} Vista={vista}: {vr} Motion={motion}: {mr} Garden={garden}: {gr}");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.FieldExperimentPolish", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.FieldExperimentPolish");
                bool guard = false, jet = false, pulley = false;
                string gr = null, jr = null, pr = null;
                ScrapGuardAimProbe.Run((ok, msg) => { guard = ok; gr = msg; });
                yield return RainbowJetStreamProbe.Run((ok, msg) => { jet = ok; jr = msg; });
                yield return RainbowPulleyReplayProbe.Run((ok, msg) => { pulley = ok; pr = msg; });
                Finish(guard && jet && pulley, $"Guard={guard}: {gr} Jet={jet}: {jr} Pulley={pulley}: {pr}");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RescueCraftReadability", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RescueCraftReadability");
                bool bounds = false, cover = false, guide = false, sound = false;
                string br = null, cr = null, gr = null, sr = null;
                yield return SplatVisualBoundsProbe.Run(_motor.transform, (ok, msg) => { bounds = ok; br = msg; });
                yield return ScrapSpitterCoverProbe.Run((ok, msg) => { cover = ok; cr = msg; });
                RainbowHubGuideProbe.Run((ok, msg) => { guide = ok; gr = msg; });
                yield return RainbowCraftSoundscapeProbe.Run((ok, msg) => { sound = ok; sr = msg; });
                Finish(bounds && cover && guide && sound,
                    $"Bounds={bounds}: {br} Cover={cover}: {cr} Guide={guide}: {gr} Sound={sound}: {sr}");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.OpenLandControls", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.OpenLandControls");
                bool vista = false, water = false, portable = false;
                string vr = null, wr = null, pr = null;
                yield return RainbowVistaNavigationProbe.Run((ok, msg) => { vista = ok; vr = msg; });
                var abilities = _motor.GetComponent<SplatAbilityController>();
                yield return SplatWaterTapBufferProbe.Run(_input, abilities, (ok, msg) => { water = ok; wr = msg; });
                yield return RainbowPortableCraftProbe.Run(_motor, _input, Camera.main,
                    (ok, msg) => { portable = ok; pr = msg; });
                Finish(vista && water && portable, $"Vista={vista}: {vr} Water={water}: {wr} Portable={portable}: {pr}");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowFieldSystems", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowFieldSystems");
                bool passed = false; string report = null;
                yield return RainbowPulleyYardProbe.Run((ok, msg) => { passed = ok; report = msg; });
                if (!passed) { Finish(false, report ?? "Pulley Yard did not finish."); yield break; }
                string pulleyReport = report;
                passed = false; report = null;
                yield return RainbowMagnetGardenProbe.Run(_motor, _input, _camera, (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, pulleyReport + " " + (report ?? "Magnet Garden did not finish."));
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowMagnetGarden", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowMagnetGarden");
                bool passed = false; string report = null;
                yield return RainbowMagnetGardenProbe.Run(_motor, _input, _camera, (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Magnet Garden did not finish.");
                yield break;
            }
            int relayChoice = UnityEditor.SessionState.GetInt("SpaceAndCrafts.RainbowSignalRelay", 0);
            if (relayChoice != 0)
            {
                UnityEditor.SessionState.EraseInt("SpaceAndCrafts.RainbowSignalRelay");
                bool passed = false; string report = null;
                if (relayChoice == 1)
                    yield return RainbowPlacedPrismProbe.Run(_motor, _input, _camera,
                        (ok, msg) => { passed = ok; report = msg; });
                else
                    yield return RainbowSignalRelayProbe.Run(_motor, _input, _camera,
                        (ok, msg) => { passed = ok; report = msg; }, relayChoice);
                Finish(passed, report ?? "Signal Meadow did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowBalanceGarden", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowBalanceGarden");
                bool passed = false; string report = null;
                yield return RainbowBalanceGardenProbe.Run(_motor, _input, _camera, (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Balance Garden did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowConnectedLand", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowConnectedLand");
                float area = 0f; string report = null;
                yield return RainbowWalkableAreaProbe.Run(_motor, (value, msg) => { area = value; report = msg; });
                Finish(area >= 714000f, report ?? "Connected land measurement did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowPressureJet", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowPressureJet");
                bool passed = false; string report = null;
                yield return RainbowPressureBatchProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Pressure Jet did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowFieldExploration", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowFieldExploration");
                bool passed = false; string report = null;
                yield return RainbowFieldExplorationProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                if (!passed) { Finish(false, report ?? "Field exploration did not finish."); yield break; }
                bool dodge = false; string dodgeReport = null;
                yield return RainbowPencilDodgeProbe.Run(_motor, _input,
                    (ok, msg) => { dodge = ok; dodgeReport = msg; });
                Finish(dodge, report + " " + dodgeReport);
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowLandCombat", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowLandCombat");
                bool passed = false; string report = null;
                yield return RainbowLandCombatProbe.RunPatrol(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Land combat did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.CraftMotion", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.CraftMotion");
                bool passed = false; string report = null;
                yield return SplatTraversalPresentationProbe.Run(_motor, _input, _camera, (ok, msg) => { passed = ok; report = msg; });
                if (!passed) { Finish(false, report ?? "Splat motion did not finish."); yield break; }
                string motionReport = report; passed = false; report = null;
                _camera = Camera.main;
                if (_camera == null) { Finish(false, "Gameplay camera unavailable after motion test."); yield break; }
                yield return RainbowPortableCraftProbe.Run(_motor, _input, _camera, (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, motionReport + " " + (report ?? "Portable craft did not finish."));
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.SplatTraversalPresentation", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.SplatTraversalPresentation");
                bool passed = false; string report = null;
                yield return SplatTraversalPresentationProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Traversal presentation did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowCreekSurvey", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowCreekSurvey");
                bool passed = false; string report = null;
                yield return RainbowCreekSurveyProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Creek survey did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowCreekTrail", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowCreekTrail");
                bool passed = false; string report = null;
                yield return RainbowCreekTrailProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Creek trail did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowPortableCrossing", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowPortableCrossing");
                bool passed = false; string report = null;
                yield return RainbowPortableCrossingProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Portable crossing did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowPortableCraft", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowPortableCraft");
                bool passed = false; string report = null;
                yield return RainbowPortableCraftProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Portable craft probe did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowSummitCoach", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowSummitCoach");
                bool selector = false, live = false, near = false;
                string a = "", b = "", c = "";
                yield return RainbowSummitCoachProbe.Run((ok, msg) => { selector = ok; a = msg; });
                yield return RainbowSummitCoachProbe.RunLive((ok, msg) => { live = ok; b = msg; });
                yield return RainbowSummitCoachProbe.RunNear((ok, msg) => { near = ok; c = msg; });
                Finish(selector && live && near, a + " " + b + " " + c);
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowCounterweight", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowCounterweight");
                bool passed = false; string report = null;
                yield return RainbowCounterweightProbe.Run((ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Counterweight crossing did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowSailLab", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowSailLab");
                bool passed = false; string report = null;
                yield return RainbowSailLabProbe.Run((ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Sail lab did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowSummitWindSurvey", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowSummitWindSurvey");
                bool passed = false; string report = null;
                yield return RainbowSummitWindSurveyProbe.Run(_motor, _input, _camera, (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Summit survey did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowLostCourier", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowLostCourier");
                bool passed = false; string report = null;
                yield return RainbowLostCourierProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Lost Courier did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowCastleBridgeWalk", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowCastleBridgeWalk");
                bool passed = false; string report = null;
                yield return RainbowCastleBridgeWalkProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Castle bridge walk did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowFieldPairs", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowFieldPairs");
                bool passed = false; string report = null;
                yield return RainbowFieldPairProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Field pair probe did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowMaterialsAndLand", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowMaterialsAndLand");
                bool materialPassed = false, landPassed = false;
                string materialReport = null, landReport = null;
                yield return RainbowMaterialPropertiesProbe.Run((ok, msg) => { materialPassed = ok; materialReport = msg; });
                yield return RainbowConnectedLandProbe.Run((ok, msg) => { landPassed = ok; landReport = msg; });
                Finish(materialPassed && landPassed, materialReport + " " + landReport);
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.ArrivalCameraBounds", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.ArrivalCameraBounds");
                bool passed = false; string report = null;
                yield return ArrivalCameraBoundsProbe.Run((ok, msg) => { passed = ok; report = msg; });
                if (passed)
                {
                    passed = SplatContactFeedbackProbe.Run(_motor, out var contactReport);
                    report += " " + contactReport;
                }
                Finish(passed, report ?? "Camera bounds probe did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.ArrivalAudio", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.ArrivalAudio");
                bool passed = false; string report = null;
                yield return ArrivalAudioAcceptanceProbe.Run((ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Audio probe did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.CraftEnemyTiming", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.CraftEnemyTiming");
                bool passed = false; string report = null;
                yield return CraftEnemyTimingProbe.Run((ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Craft enemy timing did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.SplatMotionStability", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.SplatMotionStability");
                bool passed = false; string report = null;
                yield return SplatMotionStabilityProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Motion stability probe did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowBreezewickRoute", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowBreezewickRoute");
                bool passed = false; string report = null;
                yield return RainbowBreezewickRouteProbe.Run((ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Breezewick route did not finish.");
                yield break;
            }
            int breezewickChoice = UnityEditor.SessionState.GetInt("SpaceAndCrafts.RainbowBreezewickChoice", 0);
            if (breezewickChoice != 0)
            {
                UnityEditor.SessionState.EraseInt("SpaceAndCrafts.RainbowBreezewickChoice");
                bool passed = false; string report = null;
                yield return RainbowBreezewickQuestProbe.Run(_motor, _input, breezewickChoice,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Breezewick quest did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowEncounterOnly", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowEncounterOnly");
                bool passed = false; string report = null;
                yield return RainbowEncounterFieldProbe.Run(_motor, _input, _camera, (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Field encounter did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowDepositsOnly", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowDepositsOnly");
                bool passed = false; string report = null;
                yield return RainbowFieldDepositProbe.Run(_motor, _input, (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Field deposit probe did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowFieldSitesOnly", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowFieldSitesOnly");
                bool passed = false; string report = null;
                yield return RainbowWaterWheelProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                if (!passed) { Finish(false, report ?? "Water wheel did not finish."); yield break; }
                Debug.Log("[RainbowFieldSites] " + report);
                passed = false; report = null;
                yield return RainbowPortableSpanProbe.Run(_motor, _input,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Portable span did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowContinuousWalk", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowContinuousWalk");
                bool passed = false; string report = null;
                yield return RainbowContinuousRouteProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Continuous regional walk did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowAtlasControllerOnly", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowAtlasControllerOnly");
                bool passed = false; string report = null;
                yield return RainbowAtlasControllerProbe.Run(_motor, _input,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Atlas controller probe did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowDensityOnly", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowDensityOnly");
                RainbowActivityDensityProbe.Measure();
                Finish(RainbowActivityDensityProbe.LastActivityCount > 0,
                    "Rainbow activity density sampled " + RainbowActivityDensityProbe.LastActivityCount + " selected roots.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowThreadLoomOnly", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowThreadLoomOnly");
                bool passed = false; string report = null;
                yield return RainbowThreadLoomProbe.Run((ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Thread loom probe did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowWildlifeOnly", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowWildlifeOnly");
                bool passed = false; string report = null;
                yield return RainbowCraftWildlifeProbe.Run((ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Wildlife probe did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RainbowWaystoneOnly", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RainbowWaystoneOnly");
                bool passed = false; string report = null;
                yield return RainbowWaystoneProbe.Run(_motor, _input,
                    (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Waystone probe did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.RegionalQuestOnly", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.RegionalQuestOnly");
                GameEvents.RaiseBuildCompleted("craft_pinwheel_boost");
                GameEvents.RaiseBuildCompleted("craft_ribbon_bridge");
                bool passed = false; string report = null;
                yield return RainbowRegionalQuestProbe.Run(_motor, _input, _camera, (ok, msg) => { passed = ok; report = msg; });
                Finish(passed, report ?? "Regional quest probe did not finish.");
                yield break;
            }
            if (UnityEditor.SessionState.GetBool("SpaceAndCrafts.FieldUseOnly", false))
            {
                UnityEditor.SessionState.EraseBool("SpaceAndCrafts.FieldUseOnly");
                var fieldWorkshop = FindAnyObjectByType<RainbowMaterialWorkshop>();
                if (fieldWorkshop == null) { Finish(false, "Field fieldWorkshop missing."); yield break; }
                for (int i = 0; i < fieldWorkshop.MaterialNodeCount; i++)
                    fieldWorkshop.MaterialNode(i).Interact(_motor.gameObject);
                for (int i = 2; i < fieldWorkshop.RecipeCount; i++)
                {
                    var recipe = fieldWorkshop.Recipe(i);
                    recipe.Interact(_motor.gameObject);
                    float deadline = Time.unscaledTime + 20f;
                    while (!recipe.Built && Time.unscaledTime < deadline) yield return null;
                    if (!recipe.Built) { Finish(false, "Field recipe failed: " + recipe.RecipeId); yield break; }
                }
                bool passed = false;
                yield return VerifyFieldInventions(fieldWorkshop, ok => passed = ok);
                Finish(passed, "Physical field invention trials=" + passed);
                yield break;
            }
            if (!OptionalPlaytimeLedgerProbe.Run(out var timingReport))
            { Finish(false, timingReport); yield break; }

            yield return null;
            if (!RainbowExpanseAcceptanceProbe.Run(out var expanseReport))
            { Finish(false, expanseReport); yield break; }
            Debug.Log("[RainbowExpanse] " + expanseReport);
            var castleGate = FindAnyObjectByType<CastlePowerGate>();
            var gateBlocker = castleGate != null ? castleGate.GetComponent<BoxCollider>() : null;
            if (castleGate == null || castleGate.IsPowered || gateBlocker == null || !gateBlocker.enabled)
            { Finish(false, "Fresh Castle power gate missing or already open."); yield break; }

            if (!SplatContactFeedbackProbe.Run(_motor, out var feedbackReport))
            { Finish(false, "Splat contact feedback: " + feedbackReport); yield break; }
            // The promoted hero uses a single authored skinned cap. The organic
            // fallback instead has a separate cap and sewn-panel mesh.
            var hero = SpaceAndCrafts.Art.SplatMeshyVisualMode.ResolveVisual(_motor.transform);
            var organic = _motor.transform.Find(SpaceAndCrafts.Art.OrganicSplatBuilder.VisualRootName);
            var activeHero = hero != null && hero.gameObject.activeInHierarchy;
            var activeOrganic = organic != null && organic.gameObject.activeInHierarchy;
            var skinOk = false;
            if (activeHero)
            {
                foreach (var skin in hero.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (skin.enabled && skin.gameObject.activeInHierarchy && skin.sharedMesh != null
                        && skin.sharedMesh.vertexCount > 0 && skin.bones.Length > 0
                        && skin.localBounds.size.sqrMagnitude > 0f && skin.sharedMaterial != null
                        && skin.sharedMaterial.shader.isSupported) skinOk = true;
            }
            var capCount = 0;
            if (activeOrganic)
                foreach (var detail in organic.GetComponentsInChildren<SpaceAndCrafts.Art.SplatCapDetails>(true))
                    if (detail.gameObject.activeInHierarchy) capCount++;
            if (activeHero == activeOrganic || (activeHero && !skinOk) || (activeOrganic && capCount != 1))
            { Finish(false, $"Splat visual invalid: hero={activeHero}, skin={skinOk}, organic={activeOrganic}, capDetails={capCount}."); yield break; }
            Debug.Log($"[SplatVisualGate] hero={activeHero}, skin={skinOk}, organic={activeOrganic}, capDetails={capCount}; {feedbackReport}");

            // The banner presses require the workshop's Boing invention.
            // Earn it through the same pickup and interaction path as a player.
            foreach (var id in new[] { "component_spring", "component_metal_dish", "component_power_crystal" })
            {
                if (inventory.Has(id)) continue;
                CollectiblePickup pickup = null;
                foreach (var candidate in FindObjectsByType<CollectiblePickup>())
                    if (candidate.Definition != null && candidate.Definition.Id == id) { pickup = candidate; break; }
                if (pickup == null) { Finish(false, "Missing Boing part " + id); yield break; }
                yield return WalkTo(pickup.transform, () => inventory.Has(id), null);
                if (!_arrived || _warped) { Finish(false, "Boing part unreachable: " + id); yield break; }
            }
            var workshop = FindAnyObjectByType<BuildSite>();
            if (workshop == null) { Finish(false, "Boing workshop missing."); yield break; }
            yield return WalkTo(workshop.transform, () => _interactor.CurrentFocus == workshop, workshop);
            if (!_arrived || _warped) { Finish(false, "Boing workshop unreachable."); yield break; }
            _input.DebugSetMove(Vector2.zero);
            _input.DebugPulseInteract();
            var boingDeadline = Time.unscaledTime + 15f;
            while (!session.HasInvention("boing_o_matic") && Time.unscaledTime < boingDeadline) yield return null;
            if (!session.HasInvention("boing_o_matic")) { Finish(false, "Boing craft failed."); yield break; }

            var partsField = typeof(FieldCraftStation).GetField("requiredCollectibleIds",
                BindingFlags.Instance | BindingFlags.NonPublic);
            var stations = FindObjectsByType<FieldCraftStation>();
            System.Array.Sort(stations, (a, b) => string.CompareOrdinal(
                a.InventionIdForDiagnostics, b.InventionIdForDiagnostics));
            var crafts = 0;
            foreach (var station in stations)
            {
                var parts = partsField?.GetValue(station) as List<string>;
                var display = station.GetComponent<FieldCraftBlueprintDisplay>();
                if (parts == null || display == null || station.InventionIdForDiagnostics == null)
                {
                    Finish(false, "Missing field station plan.");
                    yield break;
                }
                if (station.GetComponentsInChildren<LineRenderer>(true).Length == 0)
                {
                    Finish(false, "Field plan lines missing: " + station.name);
                    yield break;
                }

                foreach (var id in parts)
                {
                    if (inventory.Has(id)) continue;
                    CollectiblePickup pickup = null;
                    var nearest = float.PositiveInfinity;
                    foreach (var candidate in FindObjectsByType<CollectiblePickup>())
                    {
                        if (candidate.Definition == null || candidate.Definition.Id != id) continue;
                        var distance = Vector3.Distance(candidate.transform.position, _motor.transform.position);
                        if (distance < nearest) { nearest = distance; pickup = candidate; }
                    }
                    if (pickup == null)
                    {
                        Finish(false, "Missing material " + id);
                        yield break;
                    }
                    yield return WalkTo(pickup.transform, () => inventory.Has(id), null);
                    if (!_arrived || _warped)
                    {
                        Finish(false, "Could not collect " + id);
                        yield break;
                    }
                }

                yield return WalkTo(station.transform, () => _interactor.CurrentFocus == station, station);
                if (!_arrived || _warped)
                {
                    Finish(false, "Could not focus " + station.name);
                    yield break;
                }
                _input.DebugSetMove(Vector2.zero);
                _input.DebugPulseInteract();
                var deadline = Time.unscaledTime + 12f;
                while (!session.HasInvention(station.InventionIdForDiagnostics) && Time.unscaledTime < deadline)
                    yield return null;
                if (!session.HasInvention(station.InventionIdForDiagnostics)
                    || (station.BridgeTargetForDiagnostics != null && !station.BridgeTargetForDiagnostics.IsDeployed)
                    || (station.PinwheelTargetForDiagnostics != null && !station.PinwheelTargetForDiagnostics.IsUnlocked))
                {
                    Finish(false, "Field craft failed: " + station.name);
                    yield break;
                }
                crafts++;
            }

            var kite = FindAnyObjectByType<MeadowKiteExcursion>();
            var kiteStations = FindObjectsByType<MeadowKiteStation>();
            if (kite == null || kiteStations.Length != 3)
            { Finish(false, "Supported meadow kite excursion missing."); yield break; }
            System.Array.Sort(kiteStations, (a, b) => string.CompareOrdinal(a.name, b.name));
            var kiteApproach = new GameObject("~KiteApproach");
            kiteApproach.transform.position = new Vector3(10f, 0f, 5f);
            yield return WalkTo(kiteApproach.transform, () => Vector3.ProjectOnPlane(
                kiteApproach.transform.position - _motor.transform.position, Vector3.up).magnitude < .8f, null, false);
            Destroy(kiteApproach);
            if (!_arrived || _warped) { Finish(false, "Kite ridge approach failed."); yield break; }
            foreach (var station in kiteStations)
            {
                yield return WalkTo(station.transform, () => _interactor.CurrentFocus == station, station);
                if (!_arrived || _warped) { Finish(false, "Kite station unreachable: " + station.name); yield break; }
                _input.DebugSetMove(Vector2.zero);
                _input.DebugPulseInteract();
                var kiteDeadline = Time.unscaledTime + 3f;
                while (station.CanInteract && Time.unscaledTime < kiteDeadline) yield return null;
                if (station.CanInteract) { Finish(false, "Kite step failed: " + station.name); yield break; }
            }
            if (!SecretWonderRegistry.Ensure().HasClaimed(MeadowKiteExcursion.RewardId))
            { Finish(false, "Kite discovery was not recorded."); yield break; }
            var stars = FindAnyObjectByType<SpaceAndCrafts.UI.ArrivalStarMesh>();
            var starMesh = stars != null ? stars.GetComponent<MeshFilter>() : null;
            var starRenderer = stars != null ? stars.GetComponent<MeshRenderer>() : null;
            if (starMesh == null || starMesh.sharedMesh == null || starRenderer == null ||
                starRenderer.sharedMaterial == null || !starRenderer.sharedMaterial.shader.isSupported)
            { Finish(false, "Arrival star mesh or shader unavailable."); yield break; }

            var chart = FindAnyObjectByType<CreekWindChart>();
            if (chart == null || !session.HasInvention("craft_pinwheel_boost"))
            { Finish(false, "Creek wind chart or pinwheel missing."); yield break; }
            var approach = new GameObject("~WindChartApproach");
            approach.transform.position = new Vector3(10f, 0f, 20.5f);
            yield return WalkTo(approach.transform, () => Vector3.ProjectOnPlane(
                approach.transform.position - _motor.transform.position, Vector3.up).magnitude < .8f, null, false);
            if (!_arrived || _warped) { Destroy(approach); Finish(false, "Wind chart approach failed."); yield break; }
            approach.transform.position = new Vector3(10f, 0f, 22.5f);
            yield return WalkTo(approach.transform, () => Vector3.ProjectOnPlane(
                approach.transform.position - _motor.transform.position, Vector3.up).magnitude < .8f, null, false);
            Destroy(approach);
            if (!_arrived || _warped) { Finish(false, "Wind chart ramp failed."); yield break; }
            yield return WalkTo(chart.transform, () => _interactor.CurrentFocus == chart, chart);
            if (!_arrived || _warped) { Finish(false, "Wind chart focus failed."); yield break; }
            _input.DebugSetMove(Vector2.zero);
            _input.DebugPulseInteract();
            var chartDeadline = Time.unscaledTime + 3f;
            var chartRegistry = SecretWonderRegistry.Ensure();
            while (!chartRegistry.HasClaimed(CreekWindChart.RewardId) && Time.unscaledTime < chartDeadline)
                yield return null;
            if (!chartRegistry.HasClaimed(CreekWindChart.RewardId))
            { Finish(false, "Wind chart interaction failed."); yield break; }

            var beacon = FindBeacon("arrival_meadow_windwheel");
            if (beacon == null)
            {
                Finish(false, "Meadow windwheel missing.");
                yield break;
            }
            var beaconTransform = beacon.transform;
            var registry = SecretWonderRegistry.Ensure();
            yield return WalkTo(beaconTransform, () => registry.HasClaimed("arrival_meadow_windwheel"), null);
            var discovery = _arrived && !_warped && registry.HasClaimed("arrival_meadow_windwheel");

            var foldTrail = FindAnyObjectByType<MeadowFoldTrail>();
            var signs = FindObjectsByType<MeadowFoldSign>();
            if (foldTrail == null || signs.Length != 3) { Finish(false, "Meadow fold trail missing."); yield break; }
            System.Array.Sort(signs, (a, b) => string.CompareOrdinal(a.name, b.name));
            for (var i = 0; i < signs.Length; i++)
            {
                var sign = signs[i];
                yield return WalkTo(sign.transform, () => _interactor.CurrentFocus == sign, sign);
                if (!_arrived || _warped) { Finish(false, "Meadow sign unreachable: " + sign.name); yield break; }
                _input.DebugSetMove(Vector2.zero);
                _input.DebugPulseInteract();
                var foldDeadline = Time.unscaledTime + 3f;
                while (foldTrail.FoldedCount <= i && Time.unscaledTime < foldDeadline) yield return null;
                if (foldTrail.FoldedCount != i + 1) { Finish(false, "Meadow fold failed: " + sign.name); yield break; }
            }
            var foldsPassed = registry.HasClaimed(MeadowFoldTrail.RewardId);
            if (!foldsPassed) { Finish(false, "Meadow map reward missing."); yield break; }

            var footbridge = FindAnyObjectByType<GulchFootbridge>();
            var deck = footbridge != null ? footbridge.transform.Find("Walkable deck") : null;
            if (deck == null) { Finish(false, "West Gulch footbridge missing."); yield break; }
            var bridgeTarget = new GameObject("~WestBridgeRouteTarget");
            var deckHalf = deck.forward * (deck.localScale.z * 0.5f - 0.3f);
            bridgeTarget.transform.position = deck.position - deckHalf;
            yield return WalkTo(bridgeTarget.transform, () => Vector3.ProjectOnPlane(
                bridgeTarget.transform.position - _motor.transform.position, Vector3.up).magnitude < 0.75f, null, false);
            var westApproach = _arrived && !_warped;
            bridgeTarget.transform.position = deck.position;
            yield return WalkTo(bridgeTarget.transform, () => _motor.IsGrounded && Physics.Raycast(
                _motor.transform.position + Vector3.up * 0.3f, Vector3.down, out var hit, 1.5f,
                _motor.GroundSupportMask, QueryTriggerInteraction.Ignore) && hit.collider.transform == deck
                && Vector3.ProjectOnPlane(bridgeTarget.transform.position - _motor.transform.position, Vector3.up).magnitude < 0.75f,
                null, false);
            var westDeck = _arrived && !_warped;
            bridgeTarget.transform.position = deck.position + deckHalf;
            yield return WalkTo(bridgeTarget.transform, () => _motor.IsGrounded && Vector3.ProjectOnPlane(
                bridgeTarget.transform.position - _motor.transform.position, Vector3.up).magnitude < 0.75f, null, false);
            var westExit = _arrived && !_warped;
            // Return over the same deck to continue the meadow route.
            bridgeTarget.transform.position = deck.position - deckHalf;
            yield return WalkTo(bridgeTarget.transform, () => _motor.IsGrounded && Vector3.ProjectOnPlane(
                bridgeTarget.transform.position - _motor.transform.position, Vector3.up).magnitude < 0.75f, null, false);
            var westReturn = _arrived && !_warped;
            Destroy(bridgeTarget);
            if (!westApproach || !westDeck || !westExit || !westReturn)
            { Finish(false, $"West bridge traversal failed: approach={westApproach}, deck={westDeck}, exit={westExit}, return={westReturn}."); yield break; }

            var overlook = GameObject.Find("ART_MeadowCraftOverlook");
            if (overlook == null)
            {
                Finish(false, "Meadow overlook missing.");
                yield break;
            }
            var foot = new GameObject("~OverlookRouteTarget");
            foot.transform.position = overlook.transform.position + Vector3.forward * 5.2f;
            yield return WalkTo(foot.transform, () => Vector3.ProjectOnPlane(
                foot.transform.position - _motor.transform.position, Vector3.up).magnitude < 0.65f, null);
            var footReached = _arrived && !_warped;
            foot.transform.position = overlook.transform.position;
            yield return WalkTo(foot.transform, () => _motor.IsGrounded
                && _motor.transform.position.y > overlook.transform.position.y + 1.4f
                && Vector3.ProjectOnPlane(foot.transform.position - _motor.transform.position, Vector3.up).magnitude < 0.7f, null);
            var overlookReached = footReached && _arrived && !_warped;
            Destroy(foot);
            var overlookBeacon = FindBeacon("arrival_meadow_overlook");
            if (overlookReached && overlookBeacon != null && !registry.HasClaimed("arrival_meadow_overlook"))
            {
                yield return WalkTo(overlookBeacon.transform, () => registry.HasClaimed("arrival_meadow_overlook"), null);
                overlookReached &= _arrived && !_warped;
            }
            var overlookDiscovery = registry.HasClaimed("arrival_meadow_overlook");

            var posts = FindObjectsByType<RainbowSignalPost>();
            var pinPost = FindPost(posts, "arrival_signal_pinwheel");
            var bridgePost = FindPost(posts, "arrival_signal_bridge");
            var finalPost = FindPost(posts, "arrival_signal_vesper");
            if (pinPost == null || bridgePost == null || finalPost == null)
            {
                Finish(false, "Vesper signal posts missing.");
                yield break;
            }
            yield return RepairPost(pinPost, registry);
            if (!_arrived || _warped) { Finish(false, "Pinwheel signal repair failed."); yield break; }
            var gateDeadline = Time.unscaledTime + 8f;
            while (!castleGate.IsOpen && Time.unscaledTime < gateDeadline) yield return null;
            if (!castleGate.IsPowered || !castleGate.IsOpen || gateBlocker.enabled)
            { Finish(false, "Pinwheel signal did not open the Castle gate."); yield break; }

            var routePoint = new GameObject("~SignalRoutePoint");
            routePoint.transform.position = new Vector3(4.8f, 0f, 29.6f);
            yield return WalkTo(routePoint.transform, () => Vector3.ProjectOnPlane(
                routePoint.transform.position - _motor.transform.position, Vector3.up).magnitude < 0.7f, null, false);
            var nearBank = _arrived && !_warped;
            routePoint.transform.position = new Vector3(7f, 0f, 34.4f);
            yield return WalkTo(routePoint.transform, () => Vector3.ProjectOnPlane(
                routePoint.transform.position - _motor.transform.position, Vector3.up).magnitude < 0.7f, null, false);
            var farBank = _arrived && !_warped;
            Destroy(routePoint);
            if (!nearBank || !farBank) { Finish(false, "Crafted bridge signal route failed."); yield break; }
            yield return RepairPost(bridgePost, registry);
            if (!_arrived || _warped) { Finish(false, "Bridge signal repair failed."); yield break; }
            var courtyardPoint = new GameObject("~CourtyardSignalRoute");
            courtyardPoint.transform.position = new Vector3(6.5f, 0f, 42.5f);
            yield return WalkTo(courtyardPoint.transform, () => Vector3.ProjectOnPlane(
                courtyardPoint.transform.position - _motor.transform.position, Vector3.up).magnitude < 0.8f, null, false);
            var courtyardEast = _arrived && !_warped;
            if (!courtyardEast) { Destroy(courtyardPoint); Finish(false, "Castle east approach failed."); yield break; }
            var mosaic = FindAnyObjectByType<CastleMosaicPuzzle>();
            if (mosaic == null) { Destroy(courtyardPoint); Finish(false, "Castle mosaic missing."); yield break; }
            yield return RestoreMosaic(mosaic);
            if (mosaic.Stage != 3) { Destroy(courtyardPoint); Finish(false, "Castle mosaic stopped at stage " + mosaic.Stage); yield break; }
            courtyardPoint.transform.position = new Vector3(6.5f, 0f, 42.5f);
            yield return WalkTo(courtyardPoint.transform, () => Vector3.ProjectOnPlane(
                courtyardPoint.transform.position - _motor.transform.position, Vector3.up).magnitude < 0.8f, null, false);
            courtyardEast = _arrived && !_warped;
            courtyardPoint.transform.position = new Vector3(-6.1f, 0f, 42.5f);
            yield return WalkTo(courtyardPoint.transform, () => Vector3.ProjectOnPlane(
                courtyardPoint.transform.position - _motor.transform.position, Vector3.up).magnitude < 0.8f, null, false);
            var courtyardWest = _arrived && !_warped;
            Destroy(courtyardPoint);
            if (!courtyardEast || !courtyardWest) { Finish(false, "Castle west approach failed."); yield break; }
            var yard = FindAnyObjectByType<GulchSalvageEncounter>();
            if (yard == null || !yard.HasFieldPower) { Finish(false, "Powered salvage yard missing."); yield break; }
            var yardRoute = new GameObject("~SalvageRoute");
            foreach (var p in new[] { new Vector3(-7f, 0f, 36f), new Vector3(-7f, 0f, 30f), yard.Center })
            {
                yardRoute.transform.position = p;
                yield return WalkTo(yardRoute.transform, () => Vector3.ProjectOnPlane(
                    yardRoute.transform.position - _motor.transform.position, Vector3.up).magnitude < .8f, null, false);
                if (!_arrived || _warped) { Destroy(yardRoute); Finish(false, "Salvage yard approach blocked at " + p); yield break; }
            }
            var yardDeadline = Time.unscaledTime + 8f;
            while (yard.Stage == 0 && Time.unscaledTime < yardDeadline) yield return null;
            if (yard.Stage != 1) { Destroy(yardRoute); Finish(false, "Salvage squad did not spawn."); yield break; }
            string yardFailure = null;
            yield return GulchSalvageAcceptanceProbe.Clear(yard, _motor, message => yardFailure = message);
            if (yardFailure != null || yard.Stage != 2)
            { Destroy(yardRoute); Finish(false, yardFailure ?? "Salvage clear failed."); yield break; }
            // Return to the bridge's near bank before crossing its deck.
            // The side of the elevated deck is not a walkable entrance.
            foreach (var p in new[] { new Vector3(-10.5f, 0f, 28f), new Vector3(-7f, 0f, 26.5f),
                         deck.position, deck.position + deckHalf, new Vector3(-6.1f, 0f, 42.5f) })
            {
                yardRoute.transform.position = p;
                yield return WalkTo(yardRoute.transform, () => Vector3.ProjectOnPlane(
                    yardRoute.transform.position - _motor.transform.position, Vector3.up).magnitude < .8f, null, false);
                if (!_arrived || _warped) { Destroy(yardRoute); Finish(false, "Salvage return blocked at " + p); yield break; }
            }
            Destroy(yardRoute);

            var bunting = FindAnyObjectByType<KingdomWindBunting>();
            var cloth = bunting != null ? bunting.GetComponent<MeshRenderer>() : null;
            if (bunting == null || bunting.SpanCount < 2 || cloth == null
                || cloth.sharedMaterial == null || !cloth.sharedMaterial.shader.isSupported)
            { Finish(false, "Supported wind bunting missing."); yield break; }
            var press = FindAnyObjectByType<CastleBannerPress>();
            if (press == null) { Finish(false, "Castle banner presses missing."); yield break; }
            var pressPoint = new GameObject("~BannerPressApproach");
            for (var i = 0; i < 3; i++)
            {
                pressPoint.transform.position = press.SitePosition(i);
                yield return WalkTo(pressPoint.transform, () => _motor.IsGrounded && Vector3.ProjectOnPlane(
                    pressPoint.transform.position - _motor.transform.position, Vector3.up).magnitude < .98f, null, false);
                if (!_arrived || _warped) { Destroy(pressPoint); Finish(false, "Banner press approach failed."); yield break; }
                _input.DebugSetMove(Vector2.zero);
                _input.DebugPulseJump();
                var jumpDeadline = Time.unscaledTime + 2f;
                while (_motor.IsGrounded && Time.unscaledTime < jumpDeadline) yield return null;
                var jumped = !_motor.IsGrounded;
                _input.DebugSetJumpHeld(false);
                _input.DebugSetMove(Vector2.down);
                _input.DebugPulseJump(false);
                yield return null;
                var poundStarted = _motor.IsGroundPounding;
                _input.DebugSetMove(Vector2.zero);
                // Slow Editor frames can outlast the motor's capped simulation
                // step. Allow the landing lockout to finish before judging it.
                var stampDeadline = Time.unscaledTime + 15f;
                while (press.CompletedStages <= i && Time.unscaledTime < stampDeadline) yield return null;
                if (press.CompletedStages != i + 1)
                { Destroy(pressPoint); Finish(false, $"Banner ground-pound failed at press {i + 1}: jumped={jumped}, pound={poundStarted}, grounded={_motor.IsGrounded}, landings={press.PoundLandingsForDiagnostics}, rejection={press.LastRejectionForDiagnostics}, position={_motor.transform.position}."); yield break; }
            }
            Destroy(pressPoint);
            yield return RepairPost(finalPost, registry);
            if (!_arrived || _warped) { Finish(false, "Vesper signal repair failed at " + _motor.transform.position
                + ", focus=" + (_interactor.CurrentFocus != null ? _interactor.CurrentFocus.name : "none")
                + ", prompt=" + finalPost.DisplayPrompt); yield break; }
            var signals = registry.HasClaimed("arrival_signal_pinwheel")
                && registry.HasClaimed("arrival_signal_bridge") && registry.HasClaimed("arrival_signal_vesper");

            var cue = CraftDiveCue.Create(_motor.transform);
            var target = _motor.transform.position + Vector3.forward * 2f;
            if (cue != null)
            {
                cue.Show(_motor.transform.position + Vector3.up, target, 0.5f, false);
                yield return null;
            }
            var cueVisible = cue != null && cue.GetComponentsInChildren<LineRenderer>().Length == 2;
            if (cue != null) { cue.Hide(); Destroy(cue.gameObject); }
            if (!signals) { Finish(false, "Signal registry incomplete."); yield break; }
            var circuit = FindAnyObjectByType<RainbowTrailCircuit>();
            var wheelObject = GameObject.Find("ART_TrailCraft_PinwheelBoost");
            var wheel = wheelObject != null ? wheelObject.GetComponent<CraftPinwheelBoost>() : null;
            if (circuit == null || wheel == null) { Finish(false, "Trail circuit missing."); yield break; }
            var waypoint = new GameObject("~CircuitRoutePoint");
            // Follow the already-walked courtyard and bridge lanes back to the meadow.
            var returnRoute = new[]
            {
                new Vector3(-6.1f, 0f, 42.5f), new Vector3(6.5f, 0f, 42.5f),
                new Vector3(7f, 0f, 35.6f), new Vector3(4.8f, 0f, 29.6f),
                new Vector3(-6f, 0f, 15f), new Vector3(8.1f, 0f, 20.8f),
                new Vector3(11.6f, 0f, 18.8f), new Vector3(11.6f, 0f, 8.8f)
            };
            foreach (var point in returnRoute)
            {
                waypoint.transform.position = point;
                yield return WalkTo(waypoint.transform, () => Vector3.ProjectOnPlane(
                    waypoint.transform.position - _motor.transform.position, Vector3.up).magnitude < 0.8f, null, false);
                if (!_arrived || _warped)
                {
                    Destroy(waypoint);
                    Finish(false, "Circuit return lane blocked at " + point + ", player=" + _motor.transform.position);
                    yield break;
                }
            }
            yield return WalkTo(wheel.transform, () => wheel.WasBoostedRecentlyBy(_motor), null, false);
            var launched = _arrived && !_warped;
            waypoint.transform.position = circuit.Waypoint(0);
            yield return WalkTo(waypoint.transform, () => circuit.Stage >= 1, null, false);
            var firstRing = _arrived && !_warped;
            if (!firstRing)
            {
                Destroy(waypoint);
                Finish(false, "Pinwheel landed off first ring: player=" + _motor.transform.position + ", grounded=" + _motor.IsGrounded);
                yield break;
            }
            waypoint.transform.position = circuit.Waypoint(1);
            yield return WalkTo(waypoint.transform, () => circuit.Stage >= 2, null, false);
            var bridgeRing = _arrived && !_warped;
            waypoint.transform.position = circuit.Waypoint(2);
            yield return WalkTo(waypoint.transform, () => circuit.IsComplete, null, false);
            var circuitPassed = launched && firstRing && bridgeRing && _arrived && !_warped
                && registry.HasClaimed(RainbowTrailCircuit.RewardId);
            Destroy(waypoint);
            if (!circuitPassed) { Finish(false, $"Trail circuit failed: launch={launched}, first={firstRing}, bridge={bridgeRing}, stage={circuit.Stage}."); yield break; }
            var respawn = _motor.GetComponent<PlayerRespawn>();
            if (respawn == null) { Finish(false, "Player respawn missing."); yield break; }
            var checkpoint = respawn.CheckpointPosition;
            respawn.RespawnAtCheckpoint();
            var recoveryPassed = Vector3.Distance(_motor.transform.position, checkpoint) < 0.25f
                && respawn.IsInvulnerable && GameObject.Find("CheckpointRecoveryCard") != null;
            if (!recoveryPassed) { Finish(false, "Checkpoint recovery or HUD missing."); yield break; }
            var pause = FindAnyObjectByType<SpaceAndCrafts.UI.GameplayPauseMenu>();
            if (pause == null) { Finish(false, "Pause menu missing."); yield break; }
            pause.OpenPause();
            var journalButton = GameObject.Find("JournalBtn");
            if (journalButton == null) { pause.Resume(); Finish(false, "Journal button missing."); yield break; }
            journalButton.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            var journal = GameObject.Find("ArrivalFieldJournal");
            if (journal == null) { pause.Resume(); Finish(false, "Journal did not open."); yield break; }
            journal.transform.Find("NextPage").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            journal.transform.Find("NextPage").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            var journalPassed = journal.transform.Find("Notes").GetComponent<UnityEngine.UI.Text>().text.Contains("Creek Wind Chart");
            journal.transform.Find("TrackDiscovery").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            var trackingPassed = !SpaceAndCrafts.UI.GameplayPauseMenu.IsPaused && GameObject.Find("TrackedDiscovery") != null;
            if (!trackingPassed) { pause.Resume(); Finish(false, "Journal tracking failed."); yield break; }
            pause.Resume();
            if (!journalPassed) { Finish(false, "Journal discovery page missing."); yield break; }
            // Walk from the existing hub to the outer meadow using production movement.
            var entry = new GameObject("~ExpanseEntryProbe");
            foreach (var point in new[] { new Vector3(-12f,0f,31f), new Vector3(-62f,0f,31f) })
            {
                entry.transform.position = point;
                yield return WalkTo(entry.transform, () => _motor.IsGrounded &&
                    Vector3.ProjectOnPlane(_motor.transform.position - point, Vector3.up).magnitude < 1.5f,
                    null, false);
                if (!_arrived || _warped)
                { Destroy(entry); Finish(false, "Rainbow expanse entrance walk failed."); yield break; }
            }
            Destroy(entry);
            RainbowExpanseVisualReview.Capture();
            var patrols = FindAnyObjectByType<RainbowExpansePatrols>();
            var controller = _motor.GetComponent<CharacterController>();
            if (patrols == null || controller == null)
            { Finish(false, "Rainbow patrol system missing."); yield break; }
            var returnPosition = _motor.transform.position;
            for (int i = 0; i < patrols.PatrolCount; i++)
            {
                var center = patrols.PatrolCenter(i);
                controller.enabled = false;
                _motor.transform.position = center + new Vector3(20f, 2f, 0f);
                controller.enabled = true;
                _motor.HardResetState();
                yield return new WaitForSeconds(1f);
                if (!patrols.IsSpawned(i))
                { Finish(false, "Field patrol failed to spawn: " + i); yield break; }
            }
            controller.enabled = false;
            _motor.transform.position = returnPosition;
            controller.enabled = true;
            _motor.HardResetState();
            yield return new WaitForSeconds(1f);
            for (int i = 0; i < patrols.PatrolCount; i++)
                if (patrols.IsSpawned(i))
                { Finish(false, "Field patrol failed to reset: " + i); yield break; }
            if (FindAnyObjectByType<RainbowExpanseQuests>() == null
                || FindAnyObjectByType<RainbowExpanseAtlas>() == null
                || FindAnyObjectByType<RainbowFieldExperiments>() == null)
            { Finish(false, "Rainbow exploration systems missing."); yield break; }
            // Stage the real gather and craft handlers to check recipe dependencies and saves.
            var workshopField = FindAnyObjectByType<RainbowMaterialWorkshop>();
            if (workshopField == null || workshopField.MaterialNodeCount != 4 || workshopField.RecipeCount != 4)
            { Finish(false, "Rainbow material workshop missing."); yield break; }
            for (int i = 0; i < workshopField.MaterialNodeCount; i++)
            {
                var node = workshopField.MaterialNode(i);
                node.Interact(_motor.gameObject);
                if (!node.Collected || !inventory.Has(node.MaterialId))
                { Finish(false, "Field material gather failed: " + node.MaterialId); yield break; }
            }
            var table = FindAnyObjectByType<RainbowCombinationTable>();
            var atlas = FindAnyObjectByType<RainbowExpanseAtlas>();
            if (atlas == null) { Finish(false, "Atlas missing."); yield break; }
            atlas.OpenMap();
            if (!atlas.IsOpen || Time.timeScale != 0f)
            { Finish(false, "Atlas did not pause."); yield break; }
            atlas.CloseMap();
            yield return null;
            yield return null;
            if (atlas.IsOpen || Time.timeScale <= 0f || !_motor.enabled)
            { Finish(false, "Atlas failed to restore controls."); yield break; }
            if (table == null) { Finish(false, "Combination table missing."); yield break; }
            for (int i = 0; i < workshopField.RecipeCount; i++)
            {
                var recipe = workshopField.Recipe(i);
                table.Interact(_motor.gameObject);
                if (!table.IsOpen || Time.timeScale != 0f)
                { Finish(false, "Combination table did not pause."); yield break; }
                if (i == 0)
                {
                    table.Select(0); table.Select(2); table.Test();
                    if (!table.IsOpen) { Finish(false, "Invalid material pairing accepted."); yield break; }
                    table.Select(0); table.Select(2);
                }
                var materialIds = new[] { RainbowMaterialWorkshop.Fiber, RainbowMaterialWorkshop.Resin,
                    RainbowMaterialWorkshop.Coil, RainbowMaterialWorkshop.Petal };
                int first = System.Array.IndexOf(materialIds, recipe.RequiredMaterials[0]);
                int second = System.Array.IndexOf(materialIds, recipe.RequiredMaterials[1]);
                if (first < 0 || second < 0) { Finish(false, "Unknown recipe material."); yield break; }
                table.Select(second); table.Select(first);
                table.Test();
                var until = Time.unscaledTime + 20f;
                while (!recipe.Built && Time.unscaledTime < until) yield return null;
                if (!recipe.Built || table.IsOpen || Time.timeScale <= 0f || !session.HasInvention(recipe.RecipeId))
                { Finish(false, "Field recipe failed: " + recipe.RecipeId); yield break; }
            }
            bool fieldUsePassed = false;
            yield return VerifyFieldInventions(workshopField, ok => fieldUsePassed = ok);
            if (!fieldUsePassed) { Finish(false, "Physical field invention trials failed."); yield break; }
            // Exercise water handlers in a non-sequential order and retain partial progress.
            var fieldQuests = FindAnyObjectByType<RainbowExpanseQuests>();
            var springs = FindAnyObjectByType<RainbowExpanseDiscoveryQuest>();
            if (fieldQuests == null || springs == null) { Finish(false, "Field quests missing."); yield break; }
            var valves = FindObjectsByType<StarloomSpringValve>(FindObjectsSortMode.None);
            System.Array.Sort(valves, (a, b) => a.Index.CompareTo(b.Index));
            if (valves.Length != 3 || !valves[2].ReceiveWaterShot(Vector3.zero, Vector3.forward, 1f)
                || !valves[0].ReceiveWaterShot(Vector3.zero, Vector3.forward, 1f)
                || valves[0].ReceiveWaterShot(Vector3.zero, Vector3.forward, 1f) || springs.Progress != 2)
            { Finish(false, "Spring partial progress failed."); yield break; }
            var orchard = fieldQuests.RouteStation(2, 0) as IWaterReactiveCraft;
            if (orchard == null || !orchard.ReceiveWaterShot(Vector3.zero, Vector3.forward, 1f)
                || fieldQuests.RouteStage(2) != 1)
            { Finish(false, "Orchard partial progress failed."); yield break; }
            // Reload the isolated save and scene to verify the repairs survive.
            DontDestroyOnLoad(gameObject);
            _input.DebugClear();
            PlayerProgressSave.BeginContinueSession();
            PlayerProgressSave.Load();
            var scene = SceneManager.GetActiveScene().name;
            SceneManager.LoadScene(scene, LoadSceneMode.Single);
            yield return null;
            yield return null;
            var restored = SecretWonderRegistry.Ensure();
            var persisted = restored.HasClaimed("arrival_signal_pinwheel")
                && restored.HasClaimed("arrival_signal_bridge") && restored.HasClaimed("arrival_signal_vesper")
                && restored.HasClaimed(MeadowFoldTrail.RewardId) && restored.HasClaimed(RainbowTrailCircuit.RewardId)
                && restored.HasClaimed(CreekWindChart.RewardId) && restored.HasClaimed(MeadowKiteExcursion.RewardId)
                && restored.HasClaimed("arrival_castle_press_1") && restored.HasClaimed("arrival_castle_press_2")
                && restored.HasClaimed("arrival_castle_press_3") && restored.HasClaimed(CastleMosaicPuzzle.RewardId)
                && restored.HasClaimed(GulchSalvageEncounter.RewardId);
            var restoredField = FindAnyObjectByType<RainbowMaterialWorkshop>();
            var restoredSession = FindAnyObjectByType<LevelSession>();
            if (restoredField == null || restoredSession == null) persisted = false;
            else
            {
                for (int i = 0; i < restoredField.MaterialNodeCount; i++)
                    persisted &= restoredField.MaterialNode(i).Collected;
                for (int i = 0; i < restoredField.RecipeCount; i++)
                    persisted &= restoredField.Recipe(i).Built && restoredSession.HasInvention(restoredField.Recipe(i).RecipeId);
            }
            var restoredQuests = FindAnyObjectByType<RainbowExpanseQuests>();
            var restoredSprings = FindAnyObjectByType<RainbowExpanseDiscoveryQuest>();
            bool fieldQuestsPassed = restoredQuests != null && restoredSprings != null
                && restoredQuests.RouteStage(2) == 1 && restoredSprings.Progress == 2;
            if (fieldQuestsPassed)
            {
                foreach (var valve in FindObjectsByType<StarloomSpringValve>())
                    if (valve.Index == 1) fieldQuestsPassed &= valve.ReceiveWaterShot(Vector3.zero, Vector3.forward, 1f);
                _motor = FindAnyObjectByType<SplatMotor>();
                _input = _motor != null ? _motor.GetComponent<SplatInputReader>() : null;
                _camera = Camera.main;
                bool routesPassed = false; string routeReport = null;
                yield return RainbowRegionalQuestProbe.Run(_motor, _input, _camera,
                    (ok, msg) => { routesPassed = ok; routeReport = msg; });
                yield return null;
                fieldQuestsPassed &= routesPassed && restoredQuests.RouteStage(2) == 3 && restoredSprings.Progress == 3
                    && restored.HasClaimed(RainbowExpanseDiscoveryQuest.RewardId)
                    && GameObject.Find("Restored Prism Orchard") != null;
                if (!routesPassed) Debug.LogWarning("[RegionalQuests] " + routeReport);
            }
            persisted &= restored.HasClaimed(RainbowFieldInventionTrials.LiftReward)
                && restored.HasClaimed(RainbowFieldInventionTrials.SpanReward)
                && restored.HasClaimed(RainbowFieldLearning.LiftReward)
                && restored.HasClaimed(RainbowFieldLearning.SpanReward);
            var success = crafts >= 2 && discovery && overlookReached && overlookDiscovery && cueVisible && persisted
                && signals && circuitPassed && foldsPassed && westDeck && westExit && westReturn
                && recoveryPassed && journalPassed && trackingPassed && fieldQuestsPassed;
            Finish(success, $"Crafts={crafts}, kite=true, bannerPress=true, windBunting=true, starMesh=true, windChart=true, meadowDiscovery={discovery}, overlookRamp={overlookReached}, overlookDiscovery={overlookDiscovery}, stagedDiveCue={cueVisible}, signals={signals}, circuit={circuitPassed}, folds={foldsPassed}, westBridge={westDeck && westExit && westReturn}, recovery={recoveryPassed}, journal={journalPassed}, tracking={trackingPassed}, reload={persisted}, fieldQuests={fieldQuestsPassed}, fieldUse={fieldUsePassed}.");
        }

        private static SecretWonderBeacon FindBeacon(string id)
        {
            foreach (var beacon in FindObjectsByType<SecretWonderBeacon>())
                if (beacon.WonderId == id) return beacon;
            return null;
        }

        private static RainbowSignalPost FindPost(RainbowSignalPost[] posts, string id)
        {
            foreach (var post in posts) if (post.PostId == id) return post;
            return null;
        }

        private IEnumerator RestoreMosaic(CastleMosaicPuzzle mosaic)
        {
            var marker = new GameObject("~MosaicRoute");
            var rig = FindAnyObjectByType<PlatformingCameraRig>();
            if (rig == null || !mosaic.HasFieldPower) { Destroy(marker); yield break; }
            marker.transform.position = mosaic.Position(0) + Vector3.right * 1.8f;
            yield return WalkTo(marker.transform, () => Vector3.ProjectOnPlane(
                marker.transform.position - _motor.transform.position, Vector3.up).magnitude < .55f, null, false);
            if (!_arrived || _warped) { Destroy(marker); yield break; }
            var aim = mosaic.Position(0) + Vector3.up * .7f;
            rig.GuideLookAt(aim, 15f, 10f);
            var deadline = Time.unscaledTime + 10f;
            var nextShot = Time.unscaledTime + 1f;
            while (mosaic.Stage == 0 && Time.unscaledTime < deadline)
            {
                var viewport = _camera.WorldToViewportPoint(aim);
                if (viewport.z > 0f)
                {
                    float vf = _camera.fieldOfView * Mathf.Deg2Rad * .5f;
                    float yaw = Mathf.Atan((viewport.x - .5f) * 2f * Mathf.Tan(vf) * _camera.aspect);
                    float pitch = Mathf.Atan((.5f - viewport.y) * 2f * Mathf.Tan(vf)) * Mathf.Rad2Deg;
                    var right = Vector3.ProjectOnPlane(_camera.transform.right, Vector3.up).normalized;
                    var distance = Vector3.ProjectOnPlane(aim - rig.transform.position, Vector3.up).magnitude;
                    rig.GuideLookAt(aim + right * (distance * Mathf.Tan(yaw)), 15f, Mathf.Clamp(10f + pitch, 5f, 24f));
                    if (Time.unscaledTime >= nextShot)
                    { _input.DebugPulseWaterGun(); nextShot = Time.unscaledTime + .6f; }
                }
                yield return null;
            }
            if (mosaic.Stage != 1) { Destroy(marker); yield break; }
            var station = mosaic.transform.Find("MosaicStation2").GetComponent<CastleMosaicStation>();
            yield return WalkTo(station.transform, () => _interactor.CurrentFocus == station, station);
            if (!_arrived || _warped) { Destroy(marker); yield break; }
            _input.DebugSetMove(Vector2.zero);
            _input.DebugPulseInteract();
            deadline = Time.unscaledTime + 4f;
            while (mosaic.Stage == 1 && Time.unscaledTime < deadline) yield return null;
            if (mosaic.Stage != 2) { Destroy(marker); yield break; }
            marker.transform.position = mosaic.Position(2);
            yield return WalkTo(marker.transform, () => _motor.IsGrounded && Vector3.ProjectOnPlane(
                marker.transform.position - _motor.transform.position, Vector3.up).magnitude < .7f, null, false);
            Destroy(marker);
            if (!_arrived || _warped) yield break;
            _input.DebugSetMove(Vector2.zero);
            _input.DebugPulseJump();
            deadline = Time.unscaledTime + 2f;
            while (_motor.IsGrounded && Time.unscaledTime < deadline) yield return null;
            _input.DebugSetJumpHeld(false);
            _input.DebugSetMove(Vector2.down);
            _input.DebugPulseJump(false);
            yield return null;
            _input.DebugSetMove(Vector2.zero);
            deadline = Time.unscaledTime + 15f;
            while (mosaic.Stage == 2 && Time.unscaledTime < deadline) yield return null;
        }

        private IEnumerator RepairPost(RainbowSignalPost post, SecretWonderRegistry registry)
        {
            yield return WalkTo(post.transform, () => _interactor.CurrentFocus == post, post);
            if (!_arrived || _warped) yield break;
            _input.DebugSetMove(Vector2.zero);
            _input.DebugPulseInteract();
            var deadline = Time.unscaledTime + 3f;
            while (!registry.HasClaimed(post.PostId) && Time.unscaledTime < deadline) yield return null;
            _arrived = registry.HasClaimed(post.PostId);
        }

        private IEnumerator VerifyFieldInventions(RainbowMaterialWorkshop workshop, System.Action<bool> result)
        {
            var trials = FindAnyObjectByType<RainbowFieldInventionTrials>();
            var lift = workshop.transform.Find("Windcloth Lift Field Invention");
            var span = workshop.transform.Find("Spring Span Field Invention");
            var registry = SecretWonderRegistry.Ensure();
            var controller = _motor.GetComponent<CharacterController>();
            if (trials == null || lift == null || span == null || controller == null) { result(false); yield break; }
            var boost = lift.GetComponent<CraftPinwheelBoost>();
            var landing = trials.transform.Find("Boost onto the landing");
            var crossing = trials.transform.Find("Cross the span to here");
            if (boost == null || landing == null || crossing == null) { result(false); yield break; }
            // Let the observation and trial listeners bind before entering the triggers.
            yield return new WaitForSecondsRealtime(2.5f);
            PlaceOnGround(controller, lift.position - lift.forward * 3.5f);
            yield return new WaitForSeconds(.3f);
            yield return WalkTo(lift, () => boost.WasBoostedRecentlyBy(_motor), null, false);
            if (!_arrived || _warped) { Debug.LogWarning("[FieldUse] Lift trigger failed."); result(false); yield break; }
            yield return WalkTo(landing, () => trials.Completed(0), null, false);
            if (!_arrived || _warped || !registry.HasClaimed(RainbowFieldInventionTrials.LiftReward)
                || !registry.HasClaimed(RainbowFieldLearning.LiftReward))
            {
                Debug.LogWarning($"[FieldUse] Landing failed: player={_motor.transform.position}, goal={landing.position}, grounded={_motor.IsGrounded}, trial={trials.Completed(0)}, observed={registry.HasClaimed(RainbowFieldLearning.LiftReward)}, sample={trials.LastLandingSample}, feet={controller.bounds.min.y:F2}.");
                result(false); yield break;
            }
            Physics.SyncTransforms();
            for (int i = -3; i <= 3; i += 3)
            {
                var sample = span.position + span.forward * i;
                if (Physics.Raycast(sample + Vector3.up * 5f, Vector3.down, out var hit, 12f,
                        ~0, QueryTriggerInteraction.Ignore))
                    Debug.Log($"[FieldUse] Span sample {i}: hit={hit.transform.name}, onSpan={hit.transform.IsChildOf(span)}, surface={hit.point.y:F2}, center={sample.y:F2}.");
            }
            PlaceOnGround(controller, span.position - span.forward * 5f);
            yield return new WaitForSeconds(.3f);
            yield return WalkTo(crossing, () => trials.Completed(1), null, false);
            bool passed = _arrived && !_warped && registry.HasClaimed(RainbowFieldInventionTrials.SpanReward)
                && registry.HasClaimed(RainbowFieldLearning.SpanReward);
            if (!passed) Debug.LogWarning($"[FieldUse] Span failed: player={_motor.transform.position}, goal={crossing.position}, grounded={_motor.IsGrounded}, trial={trials.Completed(1)}, observed={registry.HasClaimed(RainbowFieldLearning.SpanReward)}.");
            result(passed);
        }

        private void PlaceOnGround(CharacterController controller, Vector3 point)
        {
            if (Physics.Raycast(point + Vector3.up * 30f, Vector3.down, out var hit, 70f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                point.y = hit.point.y + .25f;
            controller.enabled = false;
            _motor.transform.position = point;
            controller.enabled = true;
            _motor.HardResetState();
        }

        private IEnumerator WalkTo(Transform target, System.Func<bool> done, Interactable focus, bool pulseNear = true)
        {
            _arrived = false;
            _warped = false;
            var deadline = Time.unscaledTime + 20f;
            var previous = _motor.transform.position;
            while (Time.unscaledTime < deadline)
            {
                if (done()) { _arrived = true; break; }
                if (target == null) break;
                var delta = Vector3.ProjectOnPlane(target.position - _motor.transform.position, Vector3.up);
                var forward = Vector3.ProjectOnPlane(_camera.transform.forward, Vector3.up).normalized;
                var right = Vector3.Cross(Vector3.up, forward);
                var direction = delta.sqrMagnitude > 0.01f ? delta.normalized : Vector3.zero;
                _input.DebugSetMove(new Vector2(Vector3.Dot(direction, right), Vector3.Dot(direction, forward))
                    * Mathf.Clamp01(delta.magnitude / 1.2f));
                if (pulseNear && focus == null && delta.magnitude < 0.7f) _input.DebugPulseInteract();
                yield return null;
                var position = _motor.transform.position;
                _warped |= Vector3.Distance(position, previous) > Mathf.Max(2f, 35f * Time.deltaTime + .5f);
                previous = position;
            }
            _input.DebugSetMove(Vector2.zero);
            if (!_arrived || _warped)
                Debug.LogWarning($"[ArrivalLandBatch] Walk failed: target={target?.position}, player={_motor.transform.position}, warp={_warped}.");
        }

        private void Finish(bool pass, string message)
        {
            if (_input != null) _input.DebugClear();
            Debug.Log($"[ArrivalLandBatch] {(pass ? "PASS" : "FAIL")}: {message}");
            ArrivalPlayModeSmokeBridge.NotifyFinished(pass, message);
            Destroy(gameObject);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_input != null) _input.DebugClear();
        }
    }
}
#endif
