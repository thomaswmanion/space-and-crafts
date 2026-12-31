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
        [Serializable] private class Snapshot
        {
            public string scene;
            public bool hasPlayer;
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
            public bool grounded;
            public float verticalVelocity;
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
            public bool isPlacing;
            public bool previewValid;
            public string selectedId;
            public Vector3 previewPosition;
            public int placementCount;
        }

        [Serializable] private class CameraView
        {
            public Vector3 cameraPosition;
            public Vector3 playerViewport;
            public string armBlocker;
            public string finalBlocker;
            public List<SightHit> sightHits = new();
            public int clearSamples;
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
                if (distance < .01f) { view.clearSamples++; continue; }
                int count = Physics.RaycastNonAlloc(camera.transform.position, delta / distance,
                    sightBuffer, distance, ~0, QueryTriggerInteraction.Ignore);
                int nearest = -1;
                for (int j = 0; j < count; j++)
                {
                    var hit = sightBuffer[j];
                    if (hit.collider == null || hit.collider.GetComponentInParent<SplatMotor>() != null) continue;
                    if (nearest < 0 || hit.distance < sightBuffer[nearest].distance) nearest = j;
                }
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

        private float nextSample;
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
            data.cameraView = ReadCameraView(camera, motor);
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
            data.ownedFieldIds = ownedFieldIds.ToArray();
            var focus = motor != null ? motor.GetComponent<SplatInteractor>()?.CurrentFocus : null;
            data.focusType = focus != null ? focus.GetType().Name : "";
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
                        foreach (var station in FindObjectsByType<SpaceAndCrafts.Crafting.FieldCraftStation>())
                            if (station.InventionIdForDiagnostics == "craft_pinwheel_boost")
                                data.storyTargets.Add(new Target { id = "pinwheel_station", position = station.transform.position });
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
