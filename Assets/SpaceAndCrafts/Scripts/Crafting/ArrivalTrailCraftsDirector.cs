using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.Crafting
{
    /// <summary>Shared authored coordinates for Arrival's optional land-craft route.</summary>
    public static class ArrivalTrailCraftLayout
    {
        public const float SecretNookPinwheelX = 9.6f;
        public const float SecretNookPinwheelZ = 29.6f;
        public const float SecretNookPinwheelYaw = -24f;
        public const float SecretNookPhaseGateX = 12f;
        public const float SecretNookPhaseGateZ = 32.2f;
        public const float SecretShrineX = 7.2f;
        public const float SecretShrineZ = 34.8f;
        public const float SecretShrineYaw = -24f;

        public const float RibbonBridgeStartX = 5.6f;
        public const float RibbonBridgeStartZ = 30.2f;
        public const float RibbonBridgeEndX = 7.0f;
        public const float RibbonBridgeEndZ = 34.4f;
        public const float RibbonBridgeWidth = 3.6f;
        public const float SecretNookPinwheelTriggerRadius = 1.15f;
        public const float PinwheelClearanceMargin = 0.25f;

        public static float PlanarDistanceToRibbonBridge(Vector3 position)
        {
            var start = new Vector3(RibbonBridgeStartX, 0f, RibbonBridgeStartZ);
            var end = new Vector3(RibbonBridgeEndX, 0f, RibbonBridgeEndZ);
            var segment = end - start;
            var planarOffset = Vector3.ProjectOnPlane(position - start, Vector3.up);
            var planarSegment = Vector3.ProjectOnPlane(segment, Vector3.up);
            var t = Mathf.Clamp01(Vector3.Dot(planarOffset, planarSegment)
                / Mathf.Max(0.001f, planarSegment.sqrMagnitude));
            return Vector3.ProjectOnPlane(position - (start + planarSegment * t), Vector3.up).magnitude;
        }

        public static float RequiredPinwheelBridgeClearance(float triggerRadius, float playerRadius)
        {
            return RibbonBridgeWidth * 0.5f + triggerRadius + playerRadius + PinwheelClearanceMargin;
        }

        public static bool RibbonBridgeIntersectsExpandedBounds(Bounds bounds, float clearance)
        {
            var minX = bounds.min.x - clearance;
            var maxX = bounds.max.x + clearance;
            var minZ = bounds.min.z - clearance;
            var maxZ = bounds.max.z + clearance;
            var startX = RibbonBridgeStartX;
            var startZ = RibbonBridgeStartZ;
            var deltaX = RibbonBridgeEndX - startX;
            var deltaZ = RibbonBridgeEndZ - startZ;
            var enter = 0f;
            var exit = 1f;
            return ClipBridgeAxis(-deltaX, startX - minX, ref enter, ref exit)
                && ClipBridgeAxis(deltaX, maxX - startX, ref enter, ref exit)
                && ClipBridgeAxis(-deltaZ, startZ - minZ, ref enter, ref exit)
                && ClipBridgeAxis(deltaZ, maxZ - startZ, ref enter, ref exit);
        }

        private static bool ClipBridgeAxis(float p, float q, ref float enter, ref float exit)
        {
            if (Mathf.Abs(p) < 0.0001f) return q >= 0f;
            var t = q / p;
            if (p < 0f)
            {
                if (t > exit) return false;
                if (t > enter) enter = t;
            }
            else
            {
                if (t < enter) return false;
                if (t < exit) exit = t;
            }
            return enter <= exit;
        }
    }

    /// <summary>
    /// Populates RainbowWorld_Arrival with joyful optional on-land craft challenges along the open
    /// meadow route (keeping the center critical path, Boing-O-Matic BuildSite, and gap probes untouched):
    /// 1. East Meadow Pinwheel Craft Station — craft a Paper Pinwheel updraft with Rainbow Goo.
    /// 2. East Creek Ribbon Bridge Station — craft a colorful plank bridge toward Secret Nook Overlook.
    /// 3. Soft Mario Odyssey landmark CameraFramingZones around the Workshop and Gateway Courtyard.
    /// </summary>
    public sealed class ArrivalTrailCraftsDirector : MonoBehaviour
    {
        private const int CameraOccluderLayer = 31;
        private const string GatewayPillarCameraProxyName = "CAM_GatewayPillarOcclusionProxy";
        private const string PrimaryGatewayCameraProxyPrefix = "CAM_PrimaryGatewayOcclusionProxy";
        private bool _initialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneLoaded()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureForScene(scene);
        }

        public static void EnsureForArrival() => EnsureForScene(SceneManager.GetActiveScene());

        private static void EnsureForScene(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || !scene.name.Contains("Arrival"))
                return;

            foreach (var director in FindObjectsByType<ArrivalTrailCraftsDirector>())
                if (director.gameObject.scene == scene) return;

            var host = new GameObject("SYS_ArrivalTrailCrafts");
            if (host.scene != scene) SceneManager.MoveGameObjectToScene(host, scene);
            host.AddComponent<ArrivalTrailCraftsDirector>();
        }

        private void Start()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            SpawnEastMeadowPinwheelChallenge();
            SpawnEastCreekBridgeChallenge();
            var bridge = GameObject.Find("ART_TrailCraft_RibbonBridge");
            var overlook = GameObject.Find("ART_MeadowCraftOverlook");
            var wheel = GameObject.Find("ART_TrailCraft_PinwheelBoost");
            if (bridge != null && overlook != null && wheel != null
                && TrySnapToGround(new Vector3(7f, 0f, 35.6f), out var circuitFinish))
            {
                var circuitStart = overlook.transform.position + Vector3.up * 1.675f;
                RainbowTrailCircuit.Create(transform, circuitStart, bridge.transform.position + Vector3.up * 0.2f,
                    circuitFinish, wheel.GetComponent<CraftPinwheelBoost>(), bridge.GetComponent<CraftBridgeContraption>());
            }
            SpawnSoftLandmarkFramingZones();
            RainbowCastleApproach.Create(transform);
            RainbowKingdomLandTrail.Create(transform);
            RainbowExpanseTerrain.Create(transform);
            RainbowHubLandConnection.Create(transform);
            RainbowExpanseLandmarks.Create(transform);
            StarloomSailFields.Create(transform);
            RainbowWindMarkers.Create(transform);
            RainbowVistaStations.Create(transform);
            RainbowRegionalTrailMarkers.Create(transform);
            RainbowRibbonSculpture.Create(transform);
            RainbowJunctionSigns.Create(transform);
            RainbowExpanseQuests.Create(transform);
            RainbowSpoolGreenwayLand.Create(transform);
            RainbowGreenwayWindSurvey.Create(transform);
            RainbowGreenwayRestStop.Create(transform);
            RainbowQuestGroundGuides.Create(transform);
            RainbowExpanseQuestPayoffs.Create(transform);
            RainbowExpanseDiscoveryQuest.Create(transform);
            RainbowSpectrumTerrace.Create(transform);
            RainbowLostCourier.Create(transform);
            RainbowSummitWindSurvey.Create(transform);
            RainbowSailLab.Create(transform);
            RainbowCounterweightCrossing.Create(transform);
            RainbowSummitTrail.Create(transform);
            RainbowBeaconHomecoming.Create(transform);
            RainbowExpanseAtlas.Create(transform);
            RainbowFieldExperiments.Create(transform);
            RainbowExpanseWayfinding.Create(transform);
            RainbowBreezewickTrail.Create(transform);
            RainbowMaterialWorkshop.Create(transform);
            RainbowPressureLab.Create(transform);
            RainbowFieldSupplyExpedition.Create(transform);
            RainbowTurbineSurvey.Create(transform);
            RainbowFieldDeposits.Create(transform);
            RainbowAdvancedFieldCrafts.Create(transform);
            RainbowFieldPairInventions.Create(transform);
            RainbowMaterialBendLab.Create(transform);
            RainbowMaterialMixer.Create(transform);
            RainbowPressureTrial.Create(transform);
            RainbowHubJetExperiment.Create(transform);
            RainbowBalanceGarden.Create(transform);
            RainbowPulleyYard.Create(transform);
            SpaceAndCrafts.Audio.RainbowCraftSoundscape.Create(transform);
            RainbowPulleyTrail.Create(transform);
            RainbowBalanceTrail.Create(transform);
            RainbowSignalRelay.Create(transform);
            RainbowSignalRelayTrail.Create(transform);
            RainbowPrismSurveyDial.Create(transform);
            RainbowWallKickGarden.Create(transform);
            RainbowMagnetGarden.Create(transform);
            RainbowMagnetGardenTrail.Create(transform);
            RainbowPortableCraftKit.Create(transform);
            if (RainbowPortableCrossing.Create(transform) != null)
            {
                RainbowCreekTrail.Create(transform);
                RainbowCreekSurveyQuest.Create(transform);
            }
            RainbowFieldInventionTrials.Create(transform);
            RainbowBreezewickQuest.Create(transform);
            RainbowWaterWheelLab.Create(transform);
            RainbowPortableSpanSites.Create(transform);
            RainbowCombinationTable.Create(transform);
            RainbowFieldTableAccess.Create(transform);
            RainbowExpanseEcology.Create(transform);
            RainbowPaperFlocks.Create(transform);
            RainbowRegionalOutcrops.Create(transform);
            RainbowExpanseGroves.Create(transform);
            RainbowExpansePatrols.Create(transform);
            RainbowWaystones.Create(transform);
            RainbowCraftWildlife.Create(transform);
            RainbowThreadLoom.Create(transform);
            GulchFootbridge.Create(transform);
            GulchSalvageEncounter.Create(transform);
            if (TrySnapToGround(new Vector3(-10f, 0f, 8f), out var firstBloom)
                && TrySnapToGround(new Vector3(-12f, 0f, 15f), out var secondBloom)
                && TrySnapToGround(new Vector3(-10f, 0f, 21f), out var thirdBloom))
                RainbowWaterGarden.Create(transform, firstBloom, secondBloom, thirdBloom);
            if (TrySnapToGround(new Vector3(10.8f, 0f, 17.2f), out var meadowSignal)
                && TrySnapToGround(new Vector3(5f, 0f, 36.5f), out var creekSignal)
                && TrySnapToGround(new Vector3(-4f, 0f, 44.8f), out var castleSignal))
            {
                RainbowSignalPost.Create(transform, meadowSignal, creekSignal, castleSignal);
                CastlePowerGate.Create(transform);
            }
            CreateFirstPartsTrail();
            if (TrySnapToGround(new Vector3(-8f, 0f, 20f), out var foldStart)
                && TrySnapToGround(new Vector3(-10f, 0f, 23f), out var foldMiddle)
                && TrySnapToGround(new Vector3(-7f, 0f, 26f), out var foldFinish))
                MeadowFoldTrail.Create(transform, foldStart, foldMiddle, foldFinish);
            // Optional discoveries sit off the main lane on supported ground.
            if (TrySnapToGround(new Vector3(-6f, 0f, 15f), out var meadowWonder))
                RainbowTrailDiscovery.Create(transform, meadowWonder, "arrival_meadow_windwheel",
                    "Meadow Windwheel discovered!");
            if (TrySnapToGround(new Vector3(-7f, 0f, 42f), out var ridgeWonder))
                RainbowTrailDiscovery.Create(transform, ridgeWonder, "arrival_gulch_windwheel",
                    "Gulch Windwheel discovered!");
            RainbowExpanseRestStops.Create(transform);
        }

        private void CreateFirstPartsTrail()
        {
            var landscape = GameObject.Find("World1_OpenLandscape");
            var ground = landscape != null ? landscape.GetComponent<Collider>() : null;
            if (ground == null) return;

            var ids = new[] { "component_spring", "component_metal_dish", "component_power_crystal" };
            var targets = new Vector3[ids.Length];
            var activeIds = new string[ids.Length];
            var pickups = FindObjectsByType<CollectiblePickup>();
            for (var i = 0; i < ids.Length; i++)
            {
                foreach (var pickup in pickups)
                {
                    if (pickup.Definition == null || pickup.Definition.Id != ids[i]) continue;
                    targets[i] = pickup.transform.position;
                    activeIds[i] = ids[i];
                    break;
                }
            }
            ArrivalCraftTrailMarkers.Create(transform, ground, new Vector3(0f, 0f, -1.1f), targets, activeIds);
        }

        private void SpawnEastMeadowPinwheelChallenge()
        {
            if (GameObject.Find("ART_TrailCraft_PinwheelStation") != null)
            {
                return;
            }

            if (!TrySnapToGround(new Vector3(7.4f, 0.25f, 10.2f), out var stationPos)
                || !TrySnapToGround(new Vector3(9.4f, 0.25f, 11.4f), out var pinwheelPos))
            {
                Debug.LogWarning("[ArrivalTrailCraftsDirector] Skipped the east meadow pinwheel challenge because its anchors are not over walkable ground.");
                return;
            }

            var pinwheelObj = new GameObject("ART_TrailCraft_PinwheelBoost");
            pinwheelObj.transform.position = pinwheelPos;
            pinwheelObj.transform.rotation = Quaternion.LookRotation(new Vector3(-0.35f, 0f, 1f).normalized, Vector3.up);
            var trigger = pinwheelObj.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 1.35f;
            trigger.center = Vector3.up * 0.9f;
            var pinwheel = pinwheelObj.AddComponent<CraftPinwheelBoost>();
            pinwheel.SetLocked();

            var stationObj = new GameObject("ART_TrailCraft_PinwheelStation");
            stationObj.transform.position = stationPos;
            var station = stationObj.AddComponent<FieldCraftStation>();
            // The pinwheel reaches this broad overlook. A rear ramp also keeps
            // the discovery accessible to players who prefer the land route.
            if (TrySnapToGround(new Vector3(8.1f, 0f, 15.6f), out var overlook)
                && TrySnapToGround(new Vector3(8.1f, 0f, 20.8f), out var rampFoot))
                MeadowCraftOverlook.Create(transform, overlook, rampFoot);

            station.Configure(
                title: "Paper Pinwheel Booster",
                id: "craft_pinwheel_boost",
                requiredIds: new[] { "material_rainbow_goo" },
                tint: new Color(1f, 0.78f, 0.28f),
                pinwheel: pinwheel);
        }

        private void SpawnEastCreekBridgeChallenge()
        {
            if (GameObject.Find("ART_TrailCraft_CreekBridgeStation") != null)
            {
                return;
            }

            // Offset well east (x=5.6) so ArrivalSceneValidator's center gulch probe (x=0, z=32.4) stays 100% open!
            if (!TrySnapToGround(new Vector3(4.8f, 0.25f, 29.6f), out var stationPos)
                || !TrySnapToGround(new Vector3(ArrivalTrailCraftLayout.RibbonBridgeStartX, 0.25f,
                    ArrivalTrailCraftLayout.RibbonBridgeStartZ), out var bridgeStart)
                || !TrySnapToGround(new Vector3(ArrivalTrailCraftLayout.RibbonBridgeEndX, 1.50f,
                    ArrivalTrailCraftLayout.RibbonBridgeEndZ), out var bridgeEnd))
            {
                Debug.LogWarning("[ArrivalTrailCraftsDirector] Skipped the creek bridge challenge because its station or endpoint is not over walkable ground.");
                return;
            }
            var bridgeObj = new GameObject("ART_TrailCraft_RibbonBridge");
            bridgeObj.SetActive(false);
            var bridge = bridgeObj.AddComponent<CraftBridgeContraption>();
            if (!bridge.ConfigureSpan(bridgeStart, bridgeEnd))
            {
                Destroy(bridgeObj);
                Debug.LogWarning("[ArrivalTrailCraftsDirector] Skipped the creek bridge challenge because its grounded span is too short to configure.");
                return;
            }
            bridgeObj.SetActive(true);

            var stationObj = new GameObject("ART_TrailCraft_CreekBridgeStation");
            stationObj.transform.position = stationPos;
            var station = stationObj.AddComponent<FieldCraftStation>();
            station.Configure(
                title: "Rainbow Ribbon Bridge",
                id: "craft_ribbon_bridge",
                requiredIds: new[] { "component_spring" },
                tint: new Color(0.38f, 0.92f, 0.74f),
                bridge: bridge);
        }

        private void SpawnSoftLandmarkFramingZones()
        {
            var gateway = GameObject.Find("TEMP_ART_RainbowGateway_Primary");
            // The visible commissioned gateway is a separate, single-mesh object;
            // the TEMP anchor's pillar meshes are disabled framing placeholders.
            // Give the actual arch hollow camera-fade coverage so its side/top
            // surfaces can disappear when they fill the player sightline.
            EnsurePrimaryGatewayCameraProxies(GameObject.Find("World1_PrimaryRainbowGateway"));
            EnsureGatewayPillarCameraProxies(gateway);
            if (gateway != null && GameObject.Find("CAM_FramingZone_Courtyard") == null)
            {
                var zoneObj = new GameObject("CAM_FramingZone_Courtyard");
                zoneObj.transform.position = new Vector3(0f, 2.5f, 43.5f);
                var box = zoneObj.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(16f, 6f, 12f);
                var zone = zoneObj.AddComponent<CameraFramingZone>();
                // The Star Roads plaque sits beside the arch. Aim the courtyard soft
                // landmark hint at the interactive board so the sign enters the forward
                // view on approach; keep the gateway as a safe fallback for older scenes.
                var board = gateway.transform.Find("ART_RainbowStarRoadsBoardAnchor/ART_RainbowStarRoadsBoard");
                zone.Configure(board != null ? board : gateway.transform,
                    weight: 0.42f, addDistance: 1.1f, addFov: 3.5f);
            }
        }

        private static void EnsurePrimaryGatewayCameraProxies(GameObject gateway)
        {
            if (gateway == null) return;

            var meshFilter = gateway.GetComponent<MeshFilter>();
            var mesh = meshFilter != null ? meshFilter.sharedMesh : null;
            if (mesh == null) return;

            var bounds = mesh.bounds;
            var width = bounds.size.x;
            var height = bounds.size.y;
            var depth = Mathf.Max(bounds.size.z * 1.1f, 0.12f);
            if (width <= 0.01f || height <= 0.01f) return;

            // Three independent trigger volumes approximate a hollow arch: two
            // uprights and the crown. Keeping the center clear avoids fading the
            // landmark merely because the camera looks through its opening.
            const float uprightWidthRatio = 0.28f;
            const float crownHeightRatio = 0.32f;
            var uprightWidth = width * uprightWidthRatio;
            var uprightCenterOffset = (width - uprightWidth) * 0.5f;
            EnsureGatewayFadeBox(gateway.transform, 0, "Left", new Vector3(
                bounds.center.x - uprightCenterOffset, bounds.center.y, bounds.center.z),
                new Vector3(uprightWidth, height, depth));
            EnsureGatewayFadeBox(gateway.transform, 1, "Right", new Vector3(
                bounds.center.x + uprightCenterOffset, bounds.center.y, bounds.center.z),
                new Vector3(uprightWidth, height, depth));

            var crownHeight = height * crownHeightRatio;
            EnsureGatewayFadeBox(gateway.transform, 2, "Crown", new Vector3(
                bounds.center.x, bounds.max.y - crownHeight * 0.5f, bounds.center.z),
                new Vector3(width, crownHeight, depth));
        }

        private static void EnsureGatewayFadeBox(Transform gateway, int index, string part,
            Vector3 center, Vector3 size)
        {
            var proxyName = $"{PrimaryGatewayCameraProxyPrefix}_{part}";
            var proxy = gateway.Find(proxyName);
            if (proxy == null)
            {
                var proxyObject = new GameObject(proxyName)
                {
                    layer = CameraOccluderLayer
                };
                proxyObject.transform.SetParent(gateway, false);
                proxy = proxyObject.transform;
            }

            proxy.gameObject.layer = CameraOccluderLayer;
            proxy.localPosition = center;
            proxy.localRotation = Quaternion.identity;
            proxy.localScale = Vector3.one;
            var box = proxy.GetComponent<BoxCollider>();
            if (box == null) box = proxy.gameObject.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = size;
            box.isTrigger = true;
        }

        private static void EnsureGatewayPillarCameraProxies(GameObject gateway)
        {
            if (gateway == null) return;

            EnsureGatewayPillarCameraProxy(gateway.transform.Find("ART_GatewayPillarL"));
            EnsureGatewayPillarCameraProxy(gateway.transform.Find("ART_GatewayPillarR"));
        }

        private static void EnsureGatewayPillarCameraProxy(Transform pillar)
        {
            if (pillar == null) return;

            var meshFilter = pillar.GetComponent<MeshFilter>();
            var mesh = meshFilter != null ? meshFilter.sharedMesh : null;
            if (mesh == null) return;

            var proxy = pillar.Find(GatewayPillarCameraProxyName);
            if (proxy == null)
            {
                var proxyObject = new GameObject(GatewayPillarCameraProxyName)
                {
                    layer = CameraOccluderLayer
                };
                proxyObject.transform.SetParent(pillar, false);
                proxy = proxyObject.transform;
            }

            proxy.gameObject.layer = CameraOccluderLayer;
            var box = proxy.GetComponent<BoxCollider>();
            if (box == null) box = proxy.gameObject.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center;
            box.size = mesh.bounds.size * 1.05f;
            box.isTrigger = true;
        }

        private static bool TrySnapToGround(Vector3 candidate, out Vector3 groundedPosition)
        {
            var probeOrigin = new Vector3(candidate.x, candidate.y + 6f, candidate.z);
            if (Physics.Raycast(probeOrigin, Vector3.down, out var hit, 14f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.normal.y >= 0.55f)
                {
                    groundedPosition = new Vector3(candidate.x, hit.point.y, candidate.z);
                    return true;
                }
            }

            groundedPosition = default;
            return false;
        }
    }
}
