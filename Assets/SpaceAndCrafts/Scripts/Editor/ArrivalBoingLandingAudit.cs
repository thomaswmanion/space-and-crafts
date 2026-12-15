#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>
    /// Read-only estimate of every saved Arrival Boing launch under the motor's actual
    /// gravity and planar air-control rules. This is a trajectory check, not a PlayMode test.
    /// </summary>
    public static class ArrivalBoingLandingAudit
    {
        private const string ArrivalScenePath =
            "Assets/SpaceAndCrafts/Scenes/RainbowWorld/RainbowWorld_Arrival.unity";
        private const string MotorSettingsPath = "Assets/SpaceAndCrafts/ScriptableObjects/SplatMotorSettings.asset";
        private const float CourtyardMinX = -10f;
        private const float CourtyardMaxX = 10f;
        private const float CourtyardMinZ = 39f;
        private const float CourtyardMaxZ = 53f;
        private const float MinimumWalkableNormalY = 0.65f;
        private const float DefaultFootOffset = -0.02f;
        private const float SampleStep = 1f / 120f;
        private const float MaximumFlightSeconds = 4f;
        private const float GroundProbeHeight = 12f;
        private const float GroundProbeDistance = 48f;
        private const float LandingTolerance = 0.035f;
        private const float FootprintSupportTolerance = 0.35f;
        private const int RaycastBufferSize = 64;

        private static readonly RaycastHit[] GroundHits = new RaycastHit[RaycastBufferSize];
        private static readonly Vector2[] FootprintOffsets =
        {
            Vector2.zero,
            new Vector2(-0.7f, -0.7f),
            new Vector2(-0.7f, 0.7f),
            new Vector2(0.7f, -0.7f),
            new Vector2(0.7f, 0.7f)
        };

        private sealed class GroundSample
        {
            public Vector3 Point;
            public Vector3 Normal;
            public Collider Collider;
        }

        private sealed class ArcResult
        {
            public string Scenario;
            public Vector3 Start;
            public Vector3 Landing;
            public float FlightSeconds;
            public float PeakHeight;
            public float MinimumGroundClearance = float.PositiveInfinity;
            public float SupportHeightSpread;
            public int Samples;
            public int SupportedFootprintSamples;
            public bool Landed;
            public bool SafeFootprint;
            public bool InsideCourtyard;
            public bool HadWalkableGroundUnderArc;
            public string ColliderName = "none";
        }

        private sealed class SpeedVariant
        {
            public string Name;
            public float Speed;
            public Vector3 LocalDirection;
        }

        [MenuItem("Space & Crafts/Audit Arrival Boing Landing Arcs")]
        public static void AuditMenu() => AuditAndLog();

        public static void AuditAndLog()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[BoingLandingAudit] Stop Play Mode before running this read-only saved-scene audit.");
                return;
            }

            var scene = FindLoadedArrivalScene();
            var openedTemporarily = false;
            try
            {
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    scene = EditorSceneManager.OpenScene(ArrivalScenePath, OpenSceneMode.Additive);
                    openedTemporarily = scene.IsValid() && scene.isLoaded;
                }

                if (!scene.IsValid() || !scene.isLoaded)
                {
                    Debug.LogError("[BoingLandingAudit] Could not load the saved Arrival scene.");
                    return;
                }

                var supported = ValidateLoadedScene(scene, out var report);
                var message = "[BoingLandingAudit] Saved Arrival launch estimate (read-only; not runtime proof).\n" + report;
                if (supported) Debug.Log(message);
                else Debug.LogError(message);
            }
            finally
            {
                if (openedTemporarily && scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static Scene FindLoadedArrivalScene()
        {
            var active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.isLoaded && active.name == "RainbowWorld_Arrival")
            {
                return active;
            }

            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.IsValid() && scene.isLoaded && scene.name == "RainbowWorld_Arrival")
                {
                    return scene;
                }
            }

            return default;
        }

        /// <summary>
        /// Checks an already-loaded Arrival scene without opening, saving, or closing it.
        /// This motor-aware trajectory estimate is a preflight, not a CharacterController
        /// landing test; a failure requires runtime verification before geometry changes.
        /// </summary>
        public static bool ValidateLoadedScene(Scene scene, out string report)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene.path != ArrivalScenePath)
            {
                report = "FAIL: a loaded saved RainbowWorld_Arrival scene is required.";
                return false;
            }

            Physics.SyncTransforms();
            report = BuildReport(scene, out var allSupported);
            return allSupported;
        }

        private static string BuildReport(Scene scene, out bool allSupported)
        {
            allSupported = false;
            var report = new StringBuilder();
            report.AppendLine($"Scene: {scene.path}");
            report.AppendLine($"Safe courtyard envelope: x={CourtyardMinX:0.#}..{CourtyardMaxX:0.#}, z={CourtyardMinZ:0.#}..{CourtyardMaxZ:0.#}");

            var settings = AssetDatabase.LoadAssetAtPath<SplatMotorSettings>(MotorSettingsPath);
            if (settings == null)
            {
                report.AppendLine("FAIL: SplatMotorSettings asset is missing.");
                return report.ToString();
            }

            report.AppendLine($"Motor model: gravity={settings.Gravity:0.##}, fall multiplier={settings.FallGravityMultiplier:0.##}, apex multiplier={settings.ApexGravityMultiplier:0.##}, air control={settings.AirControlPercent:0.##}, deceleration={settings.Deceleration:0.##}, max speed={settings.MaxSpeed:0.##}.");

            var motor = FindInScene<SplatMotor>(scene);
            var controller = motor != null ? motor.GetComponent<CharacterController>() : null;
            var footOffset = DefaultFootOffset;
            var radius = 0.29f;
            var capsuleHeight = 0.7f;
            if (motor != null && controller != null)
            {
                footOffset = controller.bounds.min.y - motor.transform.position.y;
                radius = Mathf.Max(controller.bounds.extents.x, controller.bounds.extents.z);
                capsuleHeight = Mathf.Max(controller.bounds.size.y, radius * 2f);
            }

            report.AppendLine($"Splat capsule model: radius={radius:0.##} m, height={capsuleHeight:0.##} m, root-to-feet={footOffset:0.###} m{(motor == null || controller == null ? " (fallback dimensions; scene motor unavailable)" : string.Empty)}.");

            var pads = FindAllInScene<BoingOMatic>(scene);
            report.AppendLine($"Serialized Boing pads found: {pads.Count} (inactive unlockable pads included).");
            if (pads.Count == 0)
            {
                report.AppendLine("FAIL: no BoingOMatic was found in the saved Arrival scene.");
                return report.ToString();
            }

            var groundMask = settings.GroundMask.value != 0
                ? settings.GroundMask.value
                : SplatMotor.DefaultWalkableGroundMask;
            var anyUnsupported = false;
            var courtyardLandingCount = 0;
            var supportedLandingCount = 0;
            var totalArcCount = 0;
            var site = FindInScene<BuildSite>(scene);
            var buildSiteSerialized = site != null ? new SerializedObject(site) : null;
            var assembledRootProperty = buildSiteSerialized?.FindProperty("assembledInventionRoot");
            var assembledRoot = assembledRootProperty != null
                ? assembledRootProperty.objectReferenceValue as GameObject
                : null;
            var recipeSpeedVariants = ReadRecipeSpeedVariants(buildSiteSerialized);
            var assembledBoing = assembledRoot != null
                ? assembledRoot.GetComponentInChildren<BoingOMatic>(true)
                : null;
            if (recipeSpeedVariants.Count > 0)
            {
                report.Append("BuildSite recipe launch overrides: ");
                for (var i = 0; i < recipeSpeedVariants.Count; i++)
                {
                    if (i > 0) report.Append(", ");
                    report.Append(recipeSpeedVariants[i].Name).Append('=').Append(recipeSpeedVariants[i].Speed.ToString("0.##"))
                        .Append("m/s dir=").Append(recipeSpeedVariants[i].LocalDirection.ToString("F2"));
                }
                report.AppendLine(" (local vector).");
            }

            for (var i = 0; i < pads.Count; i++)
            {
                var pad = pads[i];
                var serialized = new SerializedObject(pad);
                var speedProperty = serialized.FindProperty("launchSpeed");
                var directionProperty = serialized.FindProperty("launchDirection");
                if (speedProperty == null || directionProperty == null)
                {
                    report.AppendLine($"FAIL: {pad.name} has no serialized launch speed/direction.");
                    anyUnsupported = true;
                    continue;
                }

                var speed = Mathf.Max(0f, speedProperty.floatValue);
                var localDirection = directionProperty.vector3Value;
                if (localDirection.sqrMagnitude < 0.0001f)
                {
                    localDirection = Vector3.up;
                }

                var launchDirection = pad.transform.TransformDirection(localDirection.normalized).normalized;
                var support = FindPadSupport(pad, scene, groundMask);
                if (support == null)
                {
                    report.AppendLine($"FAIL: {pad.name} ({(pad.gameObject.activeInHierarchy ? "active" : "inactive")}) at {pad.transform.position:F2}; no walkable ground under pad origin.");
                    anyUnsupported = true;
                    continue;
                }

                var rootStart = support.Point - Vector3.up * footOffset;
                report.AppendLine($"\n{pad.name} ({(pad.gameObject.activeInHierarchy ? "active" : "inactive/unlockable")}) pos={pad.transform.position:F2}, support={support.Point:F2}, initial direction={launchDirection:F2}, speed={speed:0.##} m/s.");

                var speedsToAudit = new List<SpeedVariant> { new SpeedVariant { Name = "serialized", Speed = speed, LocalDirection = localDirection } };
                if (pad == assembledBoing)
                {
                    for (var variantIndex = 0; variantIndex < recipeSpeedVariants.Count; variantIndex++)
                    {
                        var variant = recipeSpeedVariants[variantIndex];
                        var duplicate = false;
                        for (var existingIndex = 0; existingIndex < speedsToAudit.Count; existingIndex++)
                        {
                            if (Mathf.Abs(speedsToAudit[existingIndex].Speed - variant.Speed) < 0.001f &&
                                (variant.LocalDirection.sqrMagnitude < 0.0001f || Vector3.Angle(speedsToAudit[existingIndex].LocalDirection, variant.LocalDirection) < 0.1f))
                            {
                                duplicate = true;
                                break;
                            }
                        }

                        if (!duplicate) speedsToAudit.Add(variant);
                    }
                }

                for (var speedIndex = 0; speedIndex < speedsToAudit.Count; speedIndex++)
                {
                    var variant = speedsToAudit[speedIndex];
                    var variantSpeed = variant.Speed > 0f ? variant.Speed : speed;
                    var variantLocalDirection = variant.LocalDirection.sqrMagnitude > 0.0001f
                        ? variant.LocalDirection.normalized
                        : localDirection.normalized;
                    var variantDirection = pad.transform.TransformDirection(variantLocalDirection).normalized;
                    var neutral = SimulateArc(pad, scene, settings, groundMask, rootStart,
                        variantDirection * variantSpeed, footOffset, radius, $"{variant.Name}; neutral input");
                    var aligned = SimulateArc(pad, scene, settings, groundMask, rootStart,
                        variantDirection * variantSpeed, footOffset, radius, $"{variant.Name}; hold launch direction");
                    AppendArcReport(report, neutral);
                    AppendArcReport(report, aligned);
                    totalArcCount += 2;
                    if (IsSupported(neutral)) supportedLandingCount++;
                    else anyUnsupported = true;
                    if (neutral.InsideCourtyard) courtyardLandingCount++;
                    if (IsSupported(aligned)) supportedLandingCount++;
                    else anyUnsupported = true;
                    if (aligned.InsideCourtyard) courtyardLandingCount++;
                }
            }

            var relay = FindInScene<BossWeakPoint>(scene);
            report.AppendLine($"\nSummary: {supportedLandingCount}/{totalArcCount} scenarios predict a full supported capsule footprint; {courtyardLandingCount}/{totalArcCount} finish inside the Rattle courtyard envelope. Pads before the courtyard are expected to land on earlier route ground/bridge, so outside-courtyard results are spatial notes, not automatic failures.");
            report.AppendLine("Supported-footprint verdict: " + (anyUnsupported
                ? "at least one estimate missed a landing, had incomplete footprint support, or exceeded the slope-height tolerance. Confirm its trajectory in Play Mode before changing geometry."
                : "all simulated scenarios land with walkable support across the capsule footprint."));
            report.AppendLine("Limits: sampled offline in the loaded scene. The estimate uses motor air braking/gravity and serialized recipe launch speeds, but does not run CharacterController sweeps, account for input directions that differ from the pad vector, or activate the boss-relay launch assist" + (relay != null ? " (a weak point exists in this scene)" : "") + ". Dynamic obstacles, trigger timing, and actual player landing still require Play Mode.");
            allSupported = !anyUnsupported && totalArcCount > 0;
            return report.ToString();
        }

        private static List<SpeedVariant> ReadRecipeSpeedVariants(SerializedObject buildSite)
        {
            var variants = new List<SpeedVariant>();
            var recipes = buildSite?.FindProperty("recipes");
            if (recipes == null || !recipes.isArray)
            {
                return variants;
            }

            for (var i = 0; i < recipes.arraySize; i++)
            {
                var recipe = recipes.GetArrayElementAtIndex(i);
                var name = recipe.FindPropertyRelative("displayName");
                var speed = recipe.FindPropertyRelative("launchSpeedOverride");
                var direction = recipe.FindPropertyRelative("launchDirectionOverride");
                var directionValue = direction != null ? direction.vector3Value : Vector3.zero;
                if ((speed == null || speed.floatValue <= 0f) && directionValue.sqrMagnitude < 0.0001f) continue;
                variants.Add(new SpeedVariant
                {
                    Name = name != null && !string.IsNullOrEmpty(name.stringValue)
                        ? name.stringValue
                        : $"Recipe {i + 1}",
                    Speed = speed != null && speed.floatValue > 0f ? speed.floatValue : 0f,
                    LocalDirection = directionValue
                });
            }

            return variants;
        }

        private static ArcResult SimulateArc(BoingOMatic pad, Scene scene, SplatMotorSettings settings,
            int groundMask, Vector3 rootStart, Vector3 initialVelocity, float footOffset,
            float capsuleRadius, string scenario)
        {
            var result = new ArcResult
            {
                Scenario = scenario,
                Start = rootStart,
                PeakHeight = rootStart.y,
                Landing = rootStart
            };
            var position = rootStart;
            var velocity = initialVelocity;
            var previousFeetY = position.y + footOffset;
            var launched = false;
            var stepCount = Mathf.CeilToInt(MaximumFlightSeconds / SampleStep);
            var launchPlanar = new Vector3(initialVelocity.x, 0f, initialVelocity.z);
            var alignedDesired = launchPlanar.sqrMagnitude > 0.001f
                ? launchPlanar.normalized * Mathf.Max(0f, settings.MaxSpeed)
                : Vector3.zero;

            for (var step = 0; step < stepCount; step++)
            {
                var dt = SampleStep;
                if (launched)
                {
                    var currentPlanar = new Vector3(velocity.x, 0f, velocity.z);
                    var desiredPlanar = scenario.Contains("hold launch direction") ? alignedDesired : Vector3.zero;
                    var accel = desiredPlanar.sqrMagnitude > currentPlanar.sqrMagnitude
                        ? settings.Acceleration
                        : settings.Deceleration;
                    accel *= Mathf.Clamp(settings.AirControlPercent, 0f, 1f);
                    if (Mathf.Abs(velocity.y) <= Mathf.Max(0.1f, settings.ApexHangVelocityThreshold))
                    {
                        accel *= Mathf.Max(1f, settings.ApexAirControlMultiplier);
                    }

                    currentPlanar = Vector3.MoveTowards(currentPlanar, desiredPlanar, accel * dt);
                    velocity.x = currentPlanar.x;
                    velocity.z = currentPlanar.z;
                }

                position += velocity * dt;
                result.Samples++;
                result.PeakHeight = Mathf.Max(result.PeakHeight, position.y);
                var currentFeetY = position.y + footOffset;
                result.FlightSeconds = (step + 1) * dt;

                var ground = FindGround(scene, position, groundMask, pad.transform);
                if (ground != null)
                {
                    result.HadWalkableGroundUnderArc = true;
                    var clearance = currentFeetY - ground.Point.y;
                    if (clearance >= -LandingTolerance)
                    {
                        result.MinimumGroundClearance = Mathf.Min(result.MinimumGroundClearance, Mathf.Max(0f, clearance));
                    }

                    if (launched && velocity.y < 0f && previousFeetY > ground.Point.y + LandingTolerance
                        && currentFeetY <= ground.Point.y + LandingTolerance)
                    {
                        result.Landed = true;
                        result.Landing = position;
                        result.ColliderName = ground.Collider != null ? ground.Collider.name : "unknown";
                        MeasureLandingFootprint(result, scene, position, ground, groundMask, capsuleRadius);
                        break;
                    }
                }

                var gravity = settings.Gravity;
                var apexThreshold = Mathf.Max(0.1f, settings.ApexHangVelocityThreshold);
                if (Mathf.Abs(velocity.y) <= apexThreshold)
                {
                    gravity *= Mathf.Clamp(settings.ApexGravityMultiplier, 0.35f, 1f);
                }
                else if (velocity.y < -apexThreshold)
                {
                    gravity *= Mathf.Clamp(settings.FallGravityMultiplier, 1f, 1.5f);
                }

                velocity.y += gravity * dt;
                velocity.y = Mathf.Max(velocity.y, -28f);
                previousFeetY = currentFeetY;
                launched = true; // ApplyLaunch skips gravity for its first motor frame.
            }

            if (float.IsNaN(result.MinimumGroundClearance) || float.IsInfinity(result.MinimumGroundClearance))
            {
                result.MinimumGroundClearance = -1f;
            }

            return result;
        }

        private static void MeasureLandingFootprint(ArcResult result, Scene scene, Vector3 rootPosition,
            GroundSample centerGround, int groundMask, float capsuleRadius)
        {
            var minY = centerGround.Point.y;
            var maxY = centerGround.Point.y;
            var valid = 0;
            for (var i = 0; i < FootprintOffsets.Length; i++)
            {
                var offset = FootprintOffsets[i] * (capsuleRadius * 0.7f);
                var probe = rootPosition + new Vector3(offset.x, 0f, offset.y);
                var support = i == 0 ? centerGround : FindGround(scene, probe, groundMask, null);
                if (support == null || support.Normal.y < MinimumWalkableNormalY)
                {
                    continue;
                }

                valid++;
                minY = Mathf.Min(minY, support.Point.y);
                maxY = Mathf.Max(maxY, support.Point.y);
            }

            result.SupportedFootprintSamples = valid;
            result.SupportHeightSpread = maxY - minY;
            var xMargin = capsuleRadius * 0.7f;
            var zMargin = capsuleRadius * 0.7f;
            var hasFullFootprint = valid == FootprintOffsets.Length
                && result.SupportHeightSpread <= FootprintSupportTolerance;
            var inside = rootPosition.x - xMargin >= CourtyardMinX
                && rootPosition.x + xMargin <= CourtyardMaxX
                && rootPosition.z - zMargin >= CourtyardMinZ
                && rootPosition.z + zMargin <= CourtyardMaxZ;
            result.SafeFootprint = hasFullFootprint;
            result.InsideCourtyard = inside;
        }

        private static GroundSample FindPadSupport(BoingOMatic pad, Scene scene, int groundMask)
        {
            var origin = pad.transform.position + Vector3.up * 10f;
            var count = Physics.RaycastNonAlloc(origin, Vector3.down, GroundHits, 48f, groundMask,
                QueryTriggerInteraction.Ignore);
            GroundSample best = null;
            var bestVerticalDistance = float.PositiveInfinity;
            for (var i = 0; i < count; i++)
            {
                var hit = GroundHits[i];
                if (!IsSceneWalkableHit(hit, scene, null)) continue;
                var verticalDistance = Mathf.Abs(hit.point.y - pad.transform.position.y);
                if (hit.point.y > pad.transform.position.y + 0.5f || verticalDistance >= bestVerticalDistance) continue;
                bestVerticalDistance = verticalDistance;
                best = ToSample(hit);
            }

            return best;
        }

        private static GroundSample FindGround(Scene scene, Vector3 position, int groundMask, Transform ignoredRoot)
        {
            var origin = position + Vector3.up * GroundProbeHeight;
            var count = Physics.RaycastNonAlloc(origin, Vector3.down, GroundHits, GroundProbeDistance, groundMask,
                QueryTriggerInteraction.Ignore);
            GroundSample best = null;
            var bestDistance = float.PositiveInfinity;
            for (var i = 0; i < count; i++)
            {
                var hit = GroundHits[i];
                if (!IsSceneWalkableHit(hit, scene, ignoredRoot)) continue;
                if (hit.distance >= bestDistance) continue;
                bestDistance = hit.distance;
                best = ToSample(hit);
            }

            return best;
        }

        private static bool IsSceneWalkableHit(RaycastHit hit, Scene scene, Transform ignoredRoot)
        {
            var collider = hit.collider;
            if (collider == null || collider.isTrigger || collider.gameObject.scene != scene
                || hit.normal.y < MinimumWalkableNormalY)
            {
                return false;
            }

            if (ignoredRoot != null && (collider.transform == ignoredRoot || collider.transform.IsChildOf(ignoredRoot)))
            {
                return false;
            }

            if (collider.GetComponentInParent<SplatMotor>() != null)
            {
                return false;
            }

            return true;
        }

        private static GroundSample ToSample(RaycastHit hit)
        {
            return new GroundSample { Point = hit.point, Normal = hit.normal, Collider = hit.collider };
        }

        private static void AppendArcReport(StringBuilder report, ArcResult arc)
        {
            if (!arc.Landed)
            {
                report.AppendLine($"  {arc.Scenario}: NO LANDING after {MaximumFlightSeconds:0.##} s; peak={arc.PeakHeight:0.##} m, ground-sampled={arc.HadWalkableGroundUnderArc}, samples={arc.Samples}.");
                return;
            }

            var verdict = !arc.SafeFootprint
                ? "INSUFFICIENT FOOTPRINT SUPPORT"
                : arc.InsideCourtyard
                    ? "SAFE COURTYARD LANDING"
                    : "SAFE WALKABLE LAND (outside courtyard)";
            report.AppendLine($"  {arc.Scenario}: {verdict}; t={arc.FlightSeconds:0.###} s, root landing=({arc.Landing.x:0.##},{arc.Landing.y:0.##},{arc.Landing.z:0.##}), peak={arc.PeakHeight:0.##} m, ground clearance min={arc.MinimumGroundClearance:0.###} m, supported footprint={arc.SupportedFootprintSamples}/{FootprintOffsets.Length}, support spread={arc.SupportHeightSpread:0.###} m, inside courtyard={arc.InsideCourtyard}, collider={arc.ColliderName}.");
        }

        private static bool IsSupported(ArcResult result)
        {
            return result.Landed && result.SafeFootprint;
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            var all = Resources.FindObjectsOfTypeAll<T>();
            for (var i = 0; i < all.Length; i++)
            {
                var component = all[i];
                if (component != null && component.gameObject.scene == scene)
                {
                    return component;
                }
            }

            return null;
        }

        private static List<T> FindAllInScene<T>(Scene scene) where T : Component
        {
            var all = Resources.FindObjectsOfTypeAll<T>();
            var found = new List<T>();
            for (var i = 0; i < all.Length; i++)
            {
                var component = all[i];
                if (component != null && component.gameObject.scene == scene)
                {
                    found.Add(component);
                }
            }

            found.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return found;
        }
    }
}
#endif
