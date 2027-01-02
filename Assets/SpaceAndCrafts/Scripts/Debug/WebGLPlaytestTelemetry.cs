#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.Cameras;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Opt-in local browser diagnostics. Never modifies gameplay state.</summary>
    public sealed class WebGLPlaytestTelemetry : MonoBehaviour
    {
        [DllImport("__Internal")] private static extern int SAC_PlaytestEnabled();
        [DllImport("__Internal")] private static extern void SAC_PlaytestPublish(string json);
        [Serializable] private class Target
        {
            public string id;
            public Vector3 position;
            public Vector3 steeringPosition;
        }
        [Serializable] private class WaystoneTarget
        {
            public int index;
            public Vector3 position, steeringPosition;
            public bool awakened;
        }
        [Serializable] private class WildlifeTarget
        {
            public int index;
            public string name;
            public Vector3 position, viewport;
            public bool revealed, recorded;
        }
        [Serializable] private class SplatSurface
        {
            public string renderer, material, shader, texture;
            public bool shaderSupported;
            public Color color;
        }
        [Serializable] private class Snapshot
        {
            public string scene;
            public bool hasPlayer;
            public string splatVisualName;
            public int splatSkinnedCount;
            public List<SplatSurface> splatSurfaces = new();
            public Vector3 position;
            public float cameraYaw;
            public string[] collected;
            public string[] crafted;
            public List<Target> parts = new();
            public bool hasWorkshop;
            public Vector3 workshop;
            public List<Target> storyTargets = new();
            public bool castlePowered;
            public bool gatePassed;
            public bool bossActive;
            public bool bossDefeated;
            public bool weakPointExposed;
            public int bossHits;
            public bool rescueCompleted;
            public bool hubUnlocked;
            public int hubBoardSelectedWorldIndex;
            public bool hubBoardCanTravel, hubBoardPreviewOpen;
            public string hubBoardTravelReason;
            public bool hasArrivalAmbience;
            public float arrivalWindGain, arrivalCreekGain, arrivalCreekBlend;
            public bool abilityInvisible, abilityPhaseActive, abilityPhaseTarget, abilityCloakReady;
            public float abilityCooldown;
            public string abilityFeedback;
            public bool grounded;
            public bool bridgeReturnActive;
            public Vector3 bridgeDeckStart, bridgeDeckEnd;
            public Vector3[] bridgeReturnCenterline = Array.Empty<Vector3>();
            public float verticalVelocity;
            public int landingSequence;
            public float landingImpactSpeed, landingPoseWeight;
            public float landingFeedback;
            public Vector3 requestedMove;
            public Vector3 appliedMove;
            public string obstruction;
            public Vector3 obstructionNormal;
            public float obstructionAge;
            public string focusType;
            public CameraView cameraView;
            public bool fieldTableOpen;
            public List<Target> fieldNodes = new();
            public string[] ownedFieldIds;
            public int starloomProgress = -1, starloomJetLaunchCount;
            public bool starloomReady, starloomComplete, starloomJetUnlocked, starloomJetPlaced;
            public Vector3 starloomTarget, starloomSteering, starloomReceiver, starloomViewport;
            public Vector3 starloomJetPosition, starloomJetForward, starloomJetViewport;
            public Vector3[] starloomTargets = Array.Empty<Vector3>();
            public bool isPlacing;
            public bool previewValid;
            public string selectedId;
            public Vector3 previewPosition;
            public int placementCount;
            public int courierStage = -1;
            public Vector3 courierPosition;
            public Vector3 courierDepot;
            public Vector3 courierGuidePosition;
            public Vector3 courierSteeringPosition;
            public Vector3 courierViewport;
            public Vector3 courierDepotViewport;
            public string courierGuideInstruction;
            public bool courierRepairPlaced;
            public bool courierFocus;
            public bool courierDepotFocus;
            public bool courierHasLeader;
            public float courierBlockedSeconds;
            public string courierLastRejection;
            public string journalTrackedId;
            public int summitSurveyProgress;
            public Vector3 summitSurveyTarget;
            public bool summitSurveyFocus;
            public List<Target> summitStations = new();
            public bool[] summitMeasured = Array.Empty<bool>();
            public bool[] summitRecentUse = Array.Empty<bool>();
            public int pressureLabStage = -1, pressureLabRoute, pressureLabRequired = -1, pressureLabFocus = -1, pressureLabMask;
            public float pressureLabPressure;
            public int pressureLabSightClear;
            public string pressureLabSightBlocker;
            public bool pressureLabVenting, pressureLabComplete;
            public Vector3[] pressureLabValves = Array.Empty<Vector3>(), pressureLabSteering = Array.Empty<Vector3>();
            public Vector3 pressureLabInlet, pressureLabViewport;
            public Vector3 sailLabTarget, sailLabAngleControl, sailLabLaunchControl;
            public int sailLabAngle, sailLabTrials = -1;
            public float sailLabDistance;
            public bool sailLabRunning, sailLabComplete;
            public Vector3 counterweightTarget, counterweightLeftControl, counterweightRightControl, counterweightFinish;
            public int counterweightLeft = -1;
            public bool counterweightRight, counterweightBalanced, counterweightComplete;
            public List<WaystoneTarget> waystones = new();
            public bool waystoneMenuOpen;
            public Vector3[] loomTargets = Array.Empty<Vector3>();
            public Vector3[] loomSteering = Array.Empty<Vector3>();
            public int[] loomDirections = Array.Empty<int>();
            public bool loomComplete;
            public Vector3 loomTestTarget, loomTestSteering;
            public List<Target> restStops = new();
            public Vector3 checkpointPosition;
            public List<WildlifeTarget> wildlife = new();
            public int wildlifeProgress;
            public bool materialMixerRunning, materialMixerDiscovered;
            public float materialMixerProgress;
            public int materialMixerA = -1, materialMixerB = -1, materialMixerFocus = -1;
            public Vector3 materialMixerInlet, materialMixerViewport;
            public Vector3[] materialMixerSockets = Array.Empty<Vector3>();
            public Vector3[] materialMixerSocketViewports = Array.Empty<Vector3>();
            public Vector3 materialMixerAssembly, materialMixerAssemblyViewport;
            public Vector3 materialMixerChoose, materialMixerChooseViewport;
            public bool materialMixerChooseFocus;
            public bool materialMixerAssemblyFocus, craftedLaunch;
            public Vector3 surveyDialPosition, surveyCachePosition, surveyBeaconTarget, surveyBeaconPosition, surveyBeaconViewport;
            public bool surveyDialComplete, surveyCacheCollected, surveyBeaconPlaced, surveyBeaconLit;
            public Vector3 mitePosition, miteTargetPosition, miteViewport;
            public bool miteStrikeActive, miteWaterInterrupted, miteDefeated;
            public int miteInterruptCount;
            public int wallKickCount;
            public bool wallKickActive, wallKickComplete;
            public Vector3 wallKickSitePosition, wallKickEntryPosition, wallKickWallContact, wallKickRewardPosition;
            public string materialMixerDesign;
            public Vector3 materialLabTarget, materialLabViewport;
            public int materialLabSelected = -1, materialLabMeasured = -1;
            public bool materialLabRunning, materialLabComplete;
            public bool materialLabLabelVisible;
            public Vector4 materialLabLabelBounds;
            public bool cameraGuideActive;
            public float cameraPitch;
            public int waterShots;
            public bool waterHeld;
            public float waterAimBlend, cameraFieldOfView;
            public Vector3 splatFacing;
            public string waterSelectedCollider;
            public string waterTargetType;
            public bool waterShotAccepted;
            public Vector3 waterRayOrigin;
            public Vector3 waterRayDirection;
            public Vector3 waterHitPoint;
        }

        [Serializable] private class CameraView
        {
            public Vector3 cameraPosition;
            public Vector3 playerViewport;
            public string armBlocker;
            public string finalBlocker;
            public List<SightHit> sightHits = new();
            public int clearSamples;
            public int renderedClearSamples;
        }

        [Serializable] private class SightHit
        {
            public string collider;
            public Vector3 point;
            public float distance;
        }

        private readonly RaycastHit[] sightBuffer = new RaycastHit[32];

        private CameraView ReadCameraView(Camera camera, SplatMotor motor)
        {
            if (camera == null || motor == null) return null;
            var collision = camera.GetComponentInParent<CameraCollision>();
            var view = new CameraView {
                cameraPosition = camera.transform.position,
                playerViewport = camera.WorldToViewportPoint(motor.transform.position + Vector3.up * 1.05f),
                armBlocker = collision != null ? collision.LastResolveBlockingColliderNameForDiagnostics : "",
                finalBlocker = collision != null ? collision.LastFinalBlockingColliderNameForDiagnostics : ""
            };
            // Sample the player silhouette. A collider hit is evidence of physical
            // obstruction only; renderer-only geometry may still occlude the view.
            for (int i = 0; i < 3; i++)
            {
                var target = motor.transform.position + Vector3.up * (.55f + i * .5f);
                var delta = target - camera.transform.position;
                float distance = delta.magnitude;
                if (distance < .01f) { view.clearSamples++; view.renderedClearSamples++; continue; }
                int count = Physics.RaycastNonAlloc(camera.transform.position, delta / distance,
                    sightBuffer, distance, ~0, QueryTriggerInteraction.Ignore);
                int nearest = -1;
                bool renderedBlocked = false;
                for (int j = 0; j < count; j++)
                {
                    var hit = sightBuffer[j];
                    if (hit.collider == null || hit.collider.GetComponentInParent<SplatMotor>() != null) continue;
                    var fade = hit.collider.GetComponentInParent<CameraOcclusionFadeTarget>();
                    if (fade == null || !fade.IsVisuallyOccluded) renderedBlocked = true;
                    if (nearest < 0 || hit.distance < sightBuffer[nearest].distance) nearest = j;
                }
                if (!renderedBlocked) view.renderedClearSamples++;
                if (nearest < 0) { view.clearSamples++; continue; }
                var blocker = sightBuffer[nearest];
                view.sightHits.Add(new SightHit { collider = blocker.collider.name,
                    point = blocker.point, distance = blocker.distance });
            }
            return view;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (SAC_PlaytestEnabled() == 0) return;
            var root = new GameObject("WebGL playtest telemetry");
            DontDestroyOnLoad(root);
            root.AddComponent<WebGLPlaytestTelemetry>();
        }

        private ScrapMite trackedMite;
        private string trackedMiteScene;
        private bool trackedMiteDefeated;
        private Vector3 trackedMitePosition;
        private int trackedMiteInterrupts;
        private float nextSample;
        private float nextSurfaceSample;
        private readonly List<SplatSurface> surfaceSamples = new();
        private readonly MaterialPropertyBlock surfaceBlock = new();
        private string visualName = "";
        private int skinnedCount;

        private void ReadSplatSurfaces(SplatMotor motor, Snapshot data)
        {
            if (Time.unscaledTime >= nextSurfaceSample)
            {
                nextSurfaceSample = Time.unscaledTime + 2f;
                surfaceSamples.Clear();
                visualName = "";
                skinnedCount = 0;
                var visual = motor != null ? motor.transform.Find("ART_MeshySplatVisual") : null;
                if (visual != null && visual.gameObject.activeInHierarchy)
                {
                    visualName = visual.name;
                    var renderers = visual.GetComponentsInChildren<Renderer>();
                    // Sample the authored body before accessory pieces fill the cap.
                    System.Array.Sort(renderers, (a, b) => (b is SkinnedMeshRenderer).CompareTo(a is SkinnedMeshRenderer));
                    foreach (var renderer in renderers)
                    {
                        if (!renderer.enabled || renderer.forceRenderingOff) continue;
                        if (renderer is SkinnedMeshRenderer) skinnedCount++;
                        var materials = renderer.sharedMaterials;
                        for (int i = 0; i < materials.Length && surfaceSamples.Count < 64; i++)
                        {
                            var material = materials[i];
                            if (material == null) continue;
                            surfaceBlock.Clear();
                            renderer.GetPropertyBlock(surfaceBlock, i);
                            if (surfaceBlock.isEmpty) renderer.GetPropertyBlock(surfaceBlock);
                            int baseColor = Shader.PropertyToID("_BaseColor");
                            int color = Shader.PropertyToID("_Color");
                            Color tint = surfaceBlock.HasColor(baseColor) ? surfaceBlock.GetColor(baseColor)
                                : surfaceBlock.HasColor(color) ? surfaceBlock.GetColor(color)
                                : material.HasProperty(baseColor) ? material.GetColor(baseColor)
                                : material.HasProperty(color) ? material.GetColor(color) : Color.white;
                            Texture texture = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : null;
                            if (texture == null && material.HasProperty("_MainTex")) texture = material.GetTexture("_MainTex");
                            surfaceSamples.Add(new SplatSurface {
                                renderer = renderer.name, material = material.name,
                                shader = material.shader != null ? material.shader.name : "",
                                shaderSupported = material.shader != null && material.shader.isSupported,
                                texture = texture != null ? texture.name : "", color = tint
                            });
                        }
                    }
                }
            }
            data.splatVisualName = visualName;
            data.splatSkinnedCount = skinnedCount;
            data.splatSurfaces = surfaceSamples;
        }
        private void Update()
        {
            if (Time.unscaledTime < nextSample) return;
            nextSample = Time.unscaledTime + .25f;
            var motor = FindAnyObjectByType<SplatMotor>();
            var session = FindAnyObjectByType<LevelSession>();
            var camera = Camera.main;
            var data = new Snapshot {
                scene = SceneManager.GetActiveScene().name,
                hasPlayer = motor != null,
                position = motor != null ? motor.transform.position : Vector3.zero,
                cameraYaw = camera != null ? camera.transform.eulerAngles.y : 0f,
                grounded = motor != null && motor.IsGrounded,
                verticalVelocity = motor != null ? motor.VerticalVelocity : 0f,
                requestedMove = motor != null ? motor.RequestedMoveForDiagnostics : Vector3.zero,
                appliedMove = motor != null ? motor.LastAppliedMoveForDiagnostics : Vector3.zero,
                obstruction = motor != null ? motor.LastObstructionForDiagnostics : "",
                obstructionNormal = motor != null ? motor.LastObstructionNormalForDiagnostics : Vector3.zero,
                obstructionAge = motor != null ? Time.time - motor.LastObstructionTimeForDiagnostics : -1f,
                collected = session != null ? Copy(session.AcquiredCollectibleIds) : Array.Empty<string>(),
                crafted = session != null ? Copy(session.CompletedInventionIds) : Array.Empty<string>()
            };
            if (motor != null)
            {
                data.landingSequence = motor.LastLandingSequenceId;
                data.landingImpactSpeed = motor.LastLandingImpactSpeed;
                var pose = SplatMeshyAnimatorDriver.FindForPlayer(motor.transform);
                data.landingPoseWeight = pose != null ? pose.LandingPoseStrengthForDiagnostics : 0f;
                var shadow = motor.GetComponent<PlayerLandingShadow>();
                data.landingFeedback = shadow != null ? shadow.LandingFeedbackIntensity : 0f;
            }
            ReadSplatSurfaces(motor, data);
            data.craftedLaunch = motor != null && motor.WasRecentlyLaunchedByCraftedInvention;
            // Report the nearest deployed bridge for physical-input recovery tests.
            if (motor != null)
            {
                SpaceAndCrafts.Crafting.CraftBridgeContraption nearestBridge = null;
                float nearestDistance = float.PositiveInfinity;
                foreach (var bridge in FindObjectsByType<SpaceAndCrafts.Crafting.CraftBridgeContraption>(FindObjectsSortMode.None))
                {
                    if (!bridge.IsDeployed || bridge.LandReturn == null) continue;
                    float distance = (bridge.transform.position - motor.transform.position).sqrMagnitude;
                    if (distance < nearestDistance) { nearestDistance = distance; nearestBridge = bridge; }
                }
                var shoulder = nearestBridge != null ? nearestBridge.LandReturn.GetComponent<SpaceAndCrafts.Crafting.CraftBridgeLandReturn>() : null;
                if (shoulder != null && shoulder.Centerline != null)
                {
                    data.bridgeReturnActive = nearestBridge.LandReturn.activeInHierarchy;
                    data.bridgeDeckStart = nearestBridge.SpanStartForDiagnostics;
                    data.bridgeDeckEnd = nearestBridge.SpanEndForDiagnostics;
                    data.bridgeReturnCenterline = new Vector3[shoulder.Centerline.Count];
                    for (int i = 0; i < shoulder.Centerline.Count; i++) data.bridgeReturnCenterline[i] = shoulder.Centerline[i];
                }
            }
            var abilities = motor != null ? motor.GetComponent<SplatAbilityController>() : null;
            if (abilities != null)
            {
                data.abilityInvisible = abilities.IsInvisible;
                data.abilityPhaseActive = abilities.IsPhased;
                data.abilityPhaseTarget = abilities.HasPhaseTargetInReachForHud;
                data.abilityCloakReady = abilities.IsInvisibilityReady;
                data.abilityCooldown = abilities.InvisibilityCooldownRemaining;
                data.abilityFeedback = abilities.AbilityFeedbackForHud;
            }
            var ambience = FindAnyObjectByType<SpaceAndCrafts.Audio.ArrivalFjordAmbience>();
            if (ambience != null)
            {
                data.hasArrivalAmbience = true;
                data.arrivalWindGain = ambience.WindGainForDiagnostics;
                data.arrivalCreekGain = ambience.CreekGainForDiagnostics;
                data.arrivalCreekBlend = ambience.CreekBlendForDiagnostics;
            }
            data.cameraView = ReadCameraView(camera, motor);
            var tracker = FindAnyObjectByType<SpaceAndCrafts.UI.ArrivalJournalTracker>();
            data.journalTrackedId = tracker != null ? tracker.TrackedIdForDiagnostics : "";
            var pressureLab = FindAnyObjectByType<RainbowPressureLab>();
            if (pressureLab != null)
            {
                data.pressureLabStage = pressureLab.Stage;
                data.pressureLabRoute = pressureLab.Route;
                data.pressureLabRequired = pressureLab.RequiredRoute;
                data.pressureLabPressure = pressureLab.Pressure;
                data.pressureLabVenting = pressureLab.IsVenting;
                data.pressureLabComplete = pressureLab.IsComplete;
                data.pressureLabMask = pressureLab.CalibratedMask;
                data.pressureLabInlet = pressureLab.InletPosition;
                if (camera != null)
                {
                    data.pressureLabViewport = camera.WorldToViewportPoint(pressureLab.InletPosition);
                    // Physical occlusion samples for the inlet; renderer-only props
                    // still require a visual review of the captured view.
                    for (int sample = 0; sample < 3; sample++)
                    {
                        var target = pressureLab.InletPosition + Vector3.up * ((sample - 1) * .22f);
                        var delta = target - camera.transform.position;
                        float distance = delta.magnitude;
                        if (distance < .01f) { data.pressureLabSightClear++; continue; }
                        int count = Physics.RaycastNonAlloc(camera.transform.position, delta / distance,
                            sightBuffer, distance, ~0, QueryTriggerInteraction.Ignore);
                        int nearest = -1;
                        for (int hitIndex = 0; hitIndex < count; hitIndex++)
                        {
                            var collider = sightBuffer[hitIndex].collider;
                            if (collider == null || collider.GetComponentInParent<RainbowPressureLab>() != null
                                || collider.GetComponentInParent<SplatMotor>() != null) continue;
                            if (nearest < 0 || sightBuffer[hitIndex].distance < sightBuffer[nearest].distance)
                                nearest = hitIndex;
                        }
                        if (nearest < 0) data.pressureLabSightClear++;
                        else data.pressureLabSightBlocker = sightBuffer[nearest].collider.name;
                    }
                }
                data.pressureLabValves = new Vector3[3];
                data.pressureLabSteering = new Vector3[3];
                var pressureFocus = motor != null ? motor.GetComponent<SplatInteractor>()?.CurrentFocus : null;
                for (int i = 0; i < 3; i++)
                {
                    var valve = pressureLab.Valve(i);
                    if (valve == null) continue;
                    var point = valve.transform.position + Vector3.back * .75f;
                    data.pressureLabValves[i] = point;
                    data.pressureLabSteering[i] = point;
                    if (pressureFocus == valve) data.pressureLabFocus = i;
                    if (motor != null && RainbowTrailNavigator.TryGetSteeringPoint(motor.transform.position, point, out var steering))
                        data.pressureLabSteering[i] = steering;
                }
            }
            var sailLab = FindAnyObjectByType<RainbowSailLab>();
            if (sailLab != null)
            {
                data.sailLabTarget = sailLab.TargetTransform.position;
                data.sailLabAngle = sailLab.SailAngle;
                data.sailLabTrials = sailLab.TrialCount;
                data.sailLabDistance = sailLab.CartDistance;
                data.sailLabRunning = sailLab.IsRunning;
                data.sailLabComplete = sailLab.IsComplete;
                var angleControl = sailLab.transform.Find("Sail angle");
                var launchControl = sailLab.transform.Find("Launch cart");
                if (angleControl != null) data.sailLabAngleControl = angleControl.position;
                if (launchControl != null) data.sailLabLaunchControl = launchControl.position;
            }
            var loom = FindAnyObjectByType<RainbowThreadLoom>();
            if (loom != null)
            {
                data.loomTargets = new Vector3[3];
                data.loomSteering = new Vector3[3];
                data.loomDirections = new int[3];
                data.loomComplete = loom.IsComplete;
                data.loomTestTarget = loom.TestTarget;
                data.loomTestSteering = loom.TestTarget;
                if (motor != null && RainbowTrailNavigator.TryGetSteeringPoint(motor.transform.position, loom.TestTarget, out var testSteering))
                    data.loomTestSteering = testSteering;
                for (int i = 0; i < 3; i++)
                {
                    var point = loom.Target(i);
                    data.loomTargets[i] = point;
                    data.loomSteering[i] = point;
                    data.loomDirections[i] = loom.GuideDirection(i);
                    if (motor != null && RainbowTrailNavigator.TryGetSteeringPoint(motor.transform.position, point, out var steering))
                        data.loomSteering[i] = steering;
                }
            }
            var respawn = FindAnyObjectByType<PlayerRespawn>();
            if (respawn != null) data.checkpointPosition = respawn.CheckpointPosition;
            foreach (var stop in FindObjectsByType<RainbowExpanseRestStop>())
            {
                var target = new Target { id = stop.name, position = stop.transform.position, steeringPosition = stop.transform.position };
                if (motor != null && RainbowTrailNavigator.TryGetSteeringPoint(motor.transform.position, target.position, out var steering))
                    target.steeringPosition = steering;
                data.restStops.Add(target);
            }
            var stones = FindAnyObjectByType<RainbowWaystones>();
            if (stones != null)
            {
                data.waystoneMenuOpen = stones.IsOpen;
                for (int i = 0; i < RainbowWaystones.Count; i++)
                    if (stones.TryGetStonePosition(i, out var point))
                    {
                        var target = new WaystoneTarget { index = i, position = point, steeringPosition = point, awakened = stones.IsAwakened(i) };
                        if (motor != null && RainbowTrailNavigator.TryGetSteeringPoint(motor.transform.position, point, out var steering))
                            target.steeringPosition = steering;
                        data.waystones.Add(target);
                    }
            }
            var wildlife = FindAnyObjectByType<RainbowCraftWildlife>();
            if (wildlife != null)
            {
                data.wildlifeProgress = wildlife.Progress;
                for (int i = 0; i < RainbowCraftWildlife.Count; i++)
                {
                    if (wildlife.Subject(i) == null) continue;
                    var target = wildlife.Target(i);
                    data.wildlife.Add(new WildlifeTarget {
                        index = i, name = RainbowCraftWildlife.Name(i), position = target,
                        viewport = camera != null ? camera.WorldToViewportPoint(target) : Vector3.zero,
                        revealed = wildlife.IsRevealed(i), recorded = wildlife.IsRecorded(i)
                    });
                }
            }
            if (trackedMiteScene != data.scene)
            {
                trackedMiteScene = data.scene;
                trackedMite = null;
                trackedMiteDefeated = false;
                trackedMiteInterrupts = 0;
            }
            if (trackedMite == null && !trackedMiteDefeated && motor != null)
            {
                float best = float.PositiveInfinity;
                foreach (var mite in FindObjectsByType<ScrapMite>())
                {
                    if (mite.IsDefeated) continue;
                    float distance = (mite.transform.position - motor.transform.position).sqrMagnitude;
                    if (distance >= best) continue;
                    best = distance;
                    trackedMite = mite;
                }
            }
            if (trackedMite != null)
            {
                trackedMitePosition = trackedMite.transform.position;
                trackedMiteInterrupts = trackedMite.WaterStrikeInterruptCountForDiagnostics;
                trackedMiteDefeated = trackedMite.IsDefeated;
                var body = trackedMite.GetComponent<Collider>();
                data.miteTargetPosition = body != null ? body.bounds.center : trackedMitePosition + Vector3.up * .55f;
                data.miteStrikeActive = trackedMite.IsWaterInterruptibleStrike;
                data.miteWaterInterrupted = trackedMite.IsWaterStrikeRecovery;
            }
            if (trackedMite != null || trackedMiteDefeated)
            {
                data.mitePosition = trackedMitePosition;
                data.miteInterruptCount = trackedMiteInterrupts;
                data.miteDefeated = trackedMiteDefeated;
                if (camera != null) data.miteViewport = camera.WorldToViewportPoint(data.miteTargetPosition);
            }
            var wallGarden = FindAnyObjectByType<RainbowWallKickGarden>();
            if (motor != null)
            {
                data.wallKickCount = motor.WallKickCountForDiagnostics;
                data.wallKickActive = motor.WallKickActiveForDiagnostics;
            }
            if (wallGarden != null)
            {
                data.wallKickSitePosition = wallGarden.SitePosition;
                data.wallKickEntryPosition = wallGarden.EntryPosition;
                data.wallKickWallContact = wallGarden.WallContactPosition;
                data.wallKickRewardPosition = wallGarden.RewardPosition;
                data.wallKickComplete = wallGarden.IsComplete;
            }
            var surveyDial = FindAnyObjectByType<RainbowPrismSurveyDial>();
            if (surveyDial != null)
            {
                data.surveyDialPosition = surveyDial.transform.position;
                data.surveyCachePosition = surveyDial.CachePosition;
                data.surveyDialComplete = surveyDial.IsComplete;
                data.surveyCacheCollected = surveyDial.IsCacheCollected;
                float nearest = float.PositiveInfinity;
                foreach (var beacon in FindObjectsByType<RainbowPrismBeacon>())
                {
                    if (!beacon.IsPortable) continue;
                    float distance = (beacon.transform.position - surveyDial.transform.position).sqrMagnitude;
                    if (distance >= nearest) continue;
                    nearest = distance;
                    data.surveyBeaconPlaced = true;
                    data.surveyBeaconLit = beacon.IsLit;
                    data.surveyBeaconPosition = beacon.transform.position;
                    data.surveyBeaconTarget = beacon.TargetPosition;
                    if (camera != null) data.surveyBeaconViewport = camera.WorldToViewportPoint(beacon.TargetPosition);
                }
            }
            var mixer = FindAnyObjectByType<RainbowMaterialMixer>();
            if (mixer != null)
            {
                data.materialMixerRunning = mixer.IsRunning;
                data.materialMixerDiscovered = mixer.IsDiscovered;
                data.materialMixerProgress = mixer.Progress;
                data.materialMixerA = mixer.SelectedIndex(0);
                data.materialMixerB = mixer.SelectedIndex(1);
                data.materialMixerInlet = mixer.transform.TransformPoint(new Vector3(0f, 1.25f, -.65f));
                if (camera != null) data.materialMixerViewport = camera.WorldToViewportPoint(data.materialMixerInlet);
                data.materialMixerSockets = new[] {
                    mixer.transform.TransformPoint(new Vector3(-1.25f, .8f, .25f)),
                    mixer.transform.TransformPoint(new Vector3(1.25f, .8f, .25f))
                };
                if (camera != null) data.materialMixerSocketViewports = new[] {
                    camera.WorldToViewportPoint(data.materialMixerSockets[0]), camera.WorldToViewportPoint(data.materialMixerSockets[1])
                };
                var controls = mixer.GetComponentsInChildren<RainbowMaterialMixerAssemblyControl>();
                foreach (var control in controls)
                {
                    if (control.DisplayPrompt == "Choose field design")
                    {
                        data.materialMixerChoose = control.transform.position;
                        if (camera != null) data.materialMixerChooseViewport = camera.WorldToViewportPoint(control.transform.position);
                    }
                    if (!control.DisplayPrompt.StartsWith("Assemble ")) continue;
                    data.materialMixerAssembly = control.transform.position;
                    if (camera != null) data.materialMixerAssemblyViewport = camera.WorldToViewportPoint(control.transform.position);
                    data.materialMixerDesign = control.GetComponentInParent<RainbowMaterialMixerVisual>()?.SelectedRecipe ?? "";
                    break;
                }
                var mixerFocus = motor != null ? motor.GetComponent<SplatInteractor>()?.CurrentFocus : null;
                data.materialMixerAssemblyFocus = mixerFocus is RainbowMaterialMixerAssemblyControl && mixerFocus.DisplayPrompt.StartsWith("Assemble ");
                data.materialMixerChooseFocus = mixerFocus is RainbowMaterialMixerAssemblyControl && mixerFocus.DisplayPrompt == "Choose field design";
                if (mixerFocus is RainbowMaterialMixerSocket)
                    data.materialMixerFocus = Vector3.Distance(mixerFocus.transform.position, data.materialMixerSockets[0])
                        < Vector3.Distance(mixerFocus.transform.position, data.materialMixerSockets[1]) ? 0 : 1;
            }
            var materialLab = FindAnyObjectByType<RainbowMaterialBendLab>();
            if (materialLab != null)
            {
                data.materialLabTarget = materialLab.Target;
                if (camera != null) data.materialLabViewport = camera.WorldToViewportPoint(materialLab.Target);
                data.materialLabSelected = materialLab.SelectedMode;
                data.materialLabMeasured = materialLab.MeasuredCount;
                data.materialLabRunning = materialLab.IsRunning;
                data.materialLabComplete = materialLab.Completed;
                var label = materialLab.transform.Find("Lab guide");
                var labelRenderer = label != null ? label.GetComponent<Renderer>() : null;
                if (camera != null && labelRenderer != null && labelRenderer.enabled)
                {
                    var bounds = labelRenderer.bounds;
                    // Include the backing panel as well as the text.
                    for (int child = 0; child < label.childCount; child++)
                    {
                        var panel = label.GetChild(child).GetComponent<Renderer>();
                        if (panel != null && panel.enabled) bounds.Encapsulate(panel.bounds);
                    }
                    var min = bounds.min;
                    var max = bounds.max;
                    float left = 1f, bottom = 1f, right = 0f, top = 0f;
                    bool inFront = true;
                    for (int corner = 0; corner < 8; corner++)
                    {
                        var point = camera.WorldToViewportPoint(new Vector3(
                            (corner & 1) == 0 ? min.x : max.x,
                            (corner & 2) == 0 ? min.y : max.y,
                            (corner & 4) == 0 ? min.z : max.z));
                        inFront &= point.z > 0f;
                        left = Mathf.Min(left, point.x); right = Mathf.Max(right, point.x);
                        bottom = Mathf.Min(bottom, point.y); top = Mathf.Max(top, point.y);
                    }
                    data.materialLabLabelBounds = new Vector4(left, bottom, right, top);
                    data.materialLabLabelVisible = inFront;
                }
            }
            var counterweight = FindAnyObjectByType<RainbowCounterweightCrossing>();
            if (counterweight != null)
            {
                data.counterweightTarget = counterweight.TargetTransform.position;
                data.counterweightLeftControl = counterweight.LeftControlPosition;
                data.counterweightRightControl = counterweight.RightControlPosition;
                data.counterweightFinish = counterweight.FinishPosition;
                data.counterweightLeft = counterweight.LeftPosition;
                data.counterweightRight = counterweight.RightLoaded;
                data.counterweightBalanced = counterweight.IsBalanced;
                data.counterweightComplete = counterweight.IsComplete;
            }
            var summit = FindAnyObjectByType<RainbowSummitWindSurvey>();
            data.summitSurveyProgress = summit != null ? summit.Progress : -1;
            if (summit != null)
            {
                data.summitSurveyTarget = summit.Target;
                data.summitMeasured = new bool[RainbowSummitWindSurvey.StationCount];
                data.summitRecentUse = new bool[RainbowSummitWindSurvey.StationCount];
                for (int i = 0; i < RainbowSummitWindSurvey.StationCount; i++)
                {
                    var position = summit.StationPosition(i);
                    data.summitStations.Add(new Target {
                        id = i.ToString(), position = position, steeringPosition = position
                    });
                    data.summitMeasured[i] = summit.IsMeasured(i);
                    data.summitRecentUse[i] = summit.HasRecentUse(i);
                }
            }
            var rig = FindAnyObjectByType<PlatformingCameraRig>();
            data.cameraGuideActive = rig != null && rig.GuideActiveForDiagnostics;
            data.cameraPitch = rig != null ? rig.PitchForDiagnostics : 0f;
            if (abilities != null)
            {
                data.waterHeld = motor.GetComponent<SplatInputReader>()?.WaterGunHeld ?? false;
                data.splatFacing = motor.transform.forward;
                var visual = SplatMeshyAnimatorDriver.FindForPlayer(motor.transform);
                data.waterAimBlend = visual != null ? visual.WaterAimBlendForDiagnostics : 0f;
                data.cameraFieldOfView = camera != null ? camera.fieldOfView : 0f;
                data.waterShots = abilities.WaterShotsForDiagnostics;
                data.waterSelectedCollider = abilities.LastWaterSelectedColliderNameForDiagnostics;
                data.waterTargetType = abilities.LastWaterReactiveTargetTypeForDiagnostics;
                data.waterShotAccepted = abilities.LastWaterReceiveWaterShotAcceptedForDiagnostics;
                data.waterRayOrigin = abilities.LastWaterRayOriginForDiagnostics;
                data.waterRayDirection = abilities.LastWaterRayDirectionForDiagnostics;
                data.waterHitPoint = abilities.LastWaterHitPointForDiagnostics;
            }
            var fieldTable = FindAnyObjectByType<RainbowCombinationTable>();
            data.fieldTableOpen = fieldTable != null && fieldTable.IsOpen;
            var kit = FindAnyObjectByType<RainbowPortableCraftKit>();
            if (kit != null)
            {
                data.isPlacing = kit.IsPlacing;
                data.previewValid = kit.PreviewValid;
                data.selectedId = kit.SelectedId;
                data.previewPosition = kit.PreviewPosition;
                data.placementCount = kit.PlacementCount;
            }
            var starloom = FindAnyObjectByType<RainbowExpanseDiscoveryQuest>();
            if (starloom != null)
            {
                data.starloomProgress = starloom.Progress;
                data.starloomReady = starloom.IsReady;
                data.starloomComplete = starloom.IsComplete;
                data.starloomTarget = starloom.Target;
                data.starloomReceiver = starloom.ReceiverPosition;
                data.starloomViewport = camera != null ? camera.WorldToViewportPoint(
                    starloom.Target + (starloom.IsReady ? Vector3.zero : Vector3.up * .9f)) : Vector3.zero;
                data.starloomSteering = starloom.Target;
                if (motor != null && RainbowTrailNavigator.TryGetSteeringPoint(motor.transform.position,
                        starloom.Target, out var starloomSteering))
                    data.starloomSteering = starloomSteering;
                data.starloomTargets = new Vector3[3];
                for (int i = 0; i < 3; i++) data.starloomTargets[i] = starloom.ValvePosition(i);
                data.starloomJetUnlocked = session != null && session.HasInvention(RainbowFieldPairInventions.JetId);
                float nearestJet = float.PositiveInfinity;
                if (kit != null)
                {
                    for (int i = 0; i < kit.PlacementCount; i++)
                    {
                        var go = kit.PlacementObjectAt(i);
                        var jet = go != null ? go.GetComponentInChildren<RainbowPressureJet>() : null;
                        if (jet == null || !jet.IsPortable) continue;
                        float distance = (jet.TargetPosition - starloom.ReceiverPosition).sqrMagnitude;
                        if (distance >= nearestJet) continue;
                        nearestJet = distance;
                        data.starloomJetPlaced = true;
                        data.starloomJetPosition = jet.TargetPosition;
                        data.starloomJetForward = jet.LaunchDirection;
                        data.starloomJetLaunchCount = jet.LaunchCountForDiagnostics;
                        data.starloomJetViewport = camera != null ? camera.WorldToViewportPoint(jet.TargetPosition) : Vector3.zero;
                    }
                }
            }
            var ownedFieldIds = new List<string>();
            var inventory = FindAnyObjectByType<InventoryComponent>();
            foreach (var node in FindObjectsByType<RainbowMaterialNode>())
            {
                string id = node.MaterialId;
                if (string.IsNullOrEmpty(id)) continue;
                if (node.Collected || inventory != null && inventory.Has(id))
                {
                    if (!ownedFieldIds.Contains(id)) ownedFieldIds.Add(id);
                }
                else data.fieldNodes.Add(new Target { id = id, position = node.transform.position });
            }
            var deposits = FindAnyObjectByType<RainbowFieldDeposits>();
            if (deposits != null && motor != null)
            {
                string[] materials = { RainbowMaterialWorkshop.Fiber, RainbowMaterialWorkshop.Petal,
                    RainbowMaterialWorkshop.Resin, RainbowMaterialWorkshop.Coil, RainbowMaterialWorkshop.Iron };
                foreach (string id in materials)
                {
                    if (ownedFieldIds.Contains(id) || inventory != null && inventory.Has(id)) continue;
                    if (deposits.TryNearest(id, motor.transform.position, out var point))
                        data.fieldNodes.Add(new Target { id = id, position = point });
                }
            }
            data.ownedFieldIds = ownedFieldIds.ToArray();
            var focus = motor != null ? motor.GetComponent<SplatInteractor>()?.CurrentFocus : null;
            data.focusType = focus != null ? focus.GetType().Name : "";
            data.summitSurveyFocus = focus is SummitWindSurveyStation focusedSummitStation && focusedSummitStation.Owner == summit;
            foreach (var pickup in FindObjectsByType<CollectiblePickup>())
            {
                if (pickup.Definition == null) continue;
                string id = pickup.Definition.Id;
                if (id != "component_spring" && id != "component_metal_dish"
                    && id != "component_power_crystal") continue;
                if (session != null && session.HasCollectible(id)) continue;
                data.parts.Add(new Target { id = id, position = pickup.transform.position });
            }
            SpaceAndCrafts.Crafting.BuildSite site = null;
            foreach (var candidate in FindObjectsByType<SpaceAndCrafts.Crafting.BuildSite>())
            {
                if (candidate.ContainsRecipeForDiagnostics("boing_o_matic"))
                {
                    site = candidate;
                    break;
                }
            }
            if (site != null) { data.hasWorkshop = true; data.workshop = site.transform.position; }
            if (data.scene == "RainbowWorld_Arrival")
            {
                var courier = FindAnyObjectByType<RainbowLostCourier>();
                if (courier != null)
                {
                    data.courierStage = courier.Stage;
                    data.courierHasLeader = courier.HasEscortLeader;
                    data.courierBlockedSeconds = courier.EscortBlockedSeconds;
                    data.courierLastRejection = courier.LastEscortRejection;
                    data.courierPosition = courier.CourierPosition;
                    data.courierDepot = courier.DepotPosition;
                    data.courierGuidePosition = RainbowCourierGuide.Resolve(courier, data.position, out var instruction);
                    data.courierGuideInstruction = instruction;
                    data.courierSteeringPosition = data.courierGuidePosition;
                    if (motor != null && RainbowTrailNavigator.TryGetSteeringPoint(motor.transform.position,
                        data.courierGuidePosition, out var courierSteering))
                        data.courierSteeringPosition = courierSteering;
                    data.courierRepairPlaced = courier.Stage == 1 && courier.HasNearbyRepairPlacement();
                    data.courierFocus = focus is LostCourierInteract;
                    data.courierDepotFocus = focus is LostCourierDepot;
                    if (camera != null)
                    {
                        data.courierViewport = camera.WorldToViewportPoint(data.courierPosition + Vector3.up * .7f);
                        data.courierDepotViewport = camera.WorldToViewportPoint(data.courierDepot + Vector3.up);
                    }
                }
                var quests = FindAnyObjectByType<WorldQuestDirector>();
                var gate = FindAnyObjectByType<CastlePowerGate>();
                // The boss disables its root after the defeat animation.
                var boss = FindAnyObjectByType<ScrapStormSentinel>()
                    ?? FindAnyObjectByType<ScrapStormSentinel>(FindObjectsInactive.Include);
                var relay = FindAnyObjectByType<BossWeakPoint>();
                var ending = FindAnyObjectByType<RainbowKingdomEndingDirector>();
                var board = FindAnyObjectByType<RainbowHubRouteBoard>();
                data.castlePowered = gate != null && gate.IsPowered;
                data.gatePassed = gate != null && gate.HasPassed;
                data.bossActive = boss != null && !boss.IsDefeatedForDiagnostics && boss.IsEncounterActive;
                data.bossDefeated = boss != null && boss.IsDefeatedForDiagnostics;
                data.bossHits = boss != null ? boss.CurrentHitsForVisuals : 0;
                data.weakPointExposed = relay != null && relay.IsExposed;
                data.rescueCompleted = ending != null && ending.RescueCompletedForDiagnostics;
                data.hubUnlocked = PlayerProgressSave.HasCompletedWorld(data.scene);
                if (board != null)
                {
                    data.hubBoardSelectedWorldIndex = board.SelectedWorldIndex;
                    data.hubBoardCanTravel = board.TryGetTravelSceneName(out _, out var travelReason);
                    data.hubBoardTravelReason = travelReason;
                    data.hubBoardPreviewOpen = board.IsPreviewOpen;
                }
                if (!data.castlePowered)
                {
                    var registry = FindAnyObjectByType<SecretWonderRegistry>();
                    foreach (var post in FindObjectsByType<RainbowSignalPost>())
                        if ((post.PostId == CastlePowerGate.PinwheelSignal || post.PostId == CastlePowerGate.BridgeSignal)
                            && (registry == null || !registry.HasClaimed(post.PostId)))
                            data.storyTargets.Add(new Target { id = post.PostId, position = post.transform.position });
                    if (session != null && !session.HasInvention("craft_pinwheel_boost"))
                    {
                        const string goo = "material_rainbow_goo";
                        if (!session.HasCollectible(goo))
                        {
                            foreach (var pickup in FindObjectsByType<CollectiblePickup>())
                                if (pickup.Definition != null && pickup.Definition.Id == goo)
                                    data.storyTargets.Add(new Target { id = "pinwheel_material:" + goo,
                                        position = pickup.transform.position });
                        }
                        foreach (var fieldCraftStation in FindObjectsByType<SpaceAndCrafts.Crafting.FieldCraftStation>())
                            if (fieldCraftStation.InventionIdForDiagnostics == "craft_pinwheel_boost")
                                data.storyTargets.Add(new Target { id = "pinwheel_station", position = fieldCraftStation.transform.position });
                    }
                }
                foreach (var checkpoint in FindObjectsByType<CheckpointVolume>())
                    if (checkpoint.QuestProgressId == "Checkpoint_GulchFar"
                        && (quests == null || !quests.HasReachedCheckpoint(checkpoint.QuestProgressId)))
                        data.storyTargets.Add(new Target { id = checkpoint.QuestProgressId, position = checkpoint.Pose.position });
                if (gate != null && !data.gatePassed)
                    data.storyTargets.Add(new Target { id = "castle_gate", position = gate.transform.position });
                if (boss != null && !data.bossDefeated)
                {
                    data.storyTargets.Add(new Target { id = "castle_boss", position = boss.transform.position });
                    data.storyTargets.Add(new Target { id = "boss_front",
                        position = boss.transform.position + boss.transform.forward * 4.2f });
                }
                if (relay != null && relay.IsExposed)
                    data.storyTargets.Add(new Target { id = "boss_relay", position = relay.transform.position });
                if (ending != null && ending.KingRootForCamera != null)
                    data.storyTargets.Add(new Target { id = "rainbow_king", position = ending.KingRootForCamera.position });
                if (board != null)
                    data.storyTargets.Add(new Target { id = "hub_board", position = board.transform.position });
            }
            foreach (var target in data.storyTargets)
            {
                target.steeringPosition = target.position;
                if (motor != null && RainbowTrailNavigator.TryGetSteeringPoint(motor.transform.position,
                    target.position, out var steering)) target.steeringPosition = steering;
            }
            foreach (var target in data.fieldNodes)
            {
                target.steeringPosition = target.position;
                if (motor != null && RainbowTrailNavigator.TryGetSteeringPoint(motor.transform.position,
                    target.position, out var steering)) target.steeringPosition = steering;
            }
            SAC_PlaytestPublish(JsonUtility.ToJson(data));
        }

        private static string[] Copy(IReadOnlyList<string> source)
        {
            var result = new string[source.Count];
            for (int i = 0; i < result.Length; i++) result[i] = source[i];
            return result;
        }
    }
}
#endif
