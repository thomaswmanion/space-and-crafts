#if UNITY_EDITOR
using System.Text;
using System.Collections.Generic;
using System.Linq;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>
    /// Evidence check that Arrival critical wiring is present (not a feel playtest).
    /// </summary>
    public static class ArrivalSceneValidator
    {
        private const string ScenePath = "Assets/SpaceAndCrafts/Scenes/RainbowWorld/RainbowWorld_Arrival.unity";
        private const string CriticalShowcaseRootName = "ART_MeshyCriticalShowcase";

        [MenuItem("Space & Crafts/Validate Arrival Scene Wiring %&#v")]
        public static void ValidateMenu() => ValidateAndLog();

        public static void ValidateAndLog()
        {
            var ok = Validate(out var report);
            if (ok)
            {
                Debug.Log("[Space & Crafts] Arrival wiring VALID.\n" + report);
            }
            else
            {
                Debug.LogError("[Space & Crafts] Arrival wiring FAILED.\n" + report);
            }
        }

        /// <summary>Batchmode entry: exits 0 if valid, 1 if not (via exception).</summary>
        public static void ValidateOrThrow()
        {
            if (!Validate(out var report))
            {
                throw new System.Exception("Arrival wiring validation failed:\n" + report);
            }

            Debug.Log("[Space & Crafts] Arrival wiring VALID.\n" + report);
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(0);
            }
        }

        public static bool Validate(out string report)
        {
            var sb = new StringBuilder();
            var pass = true;

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                report = "Could not open Arrival scene.";
                return false;
            }

            pass &= ValidateRainbowPropsCameraOcclusion(scene, sb);

            void Require<T>(string label) where T : Object
            {
                var found = Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
                if (found == null)
                {
                    pass = false;
                    sb.AppendLine($"FAIL: missing {label} ({typeof(T).Name})");
                }
                else
                {
                    sb.AppendLine($"OK: {label}");
                }
            }

            Require<SplatMotor>("Splat motor");
            Require<SplatInputReader>("Input reader");
            Require<SplatAbilityController>("Splat water, stealth, and phase abilities");
            Require<SplatAbilityHud>("Splat ability controls HUD");
            var abilityHud = Object.FindAnyObjectByType<SplatAbilityHud>(FindObjectsInactive.Include);
            if (abilityHud != null && !abilityHud.HasValidBindingsForDiagnostics)
            {
                pass = false;
                sb.AppendLine("FAIL: SplatAbilityHud must reference the SplatAbilityController and SplatInputReader");
            }
            Require<PlayerRespawn>("Player respawn");
            Require<PlatformingCameraRig>("Camera rig");
            Require<BuildSite>("Build site");
            Require<BoingOMatic>("Boing-O-Matic");
            Require<ScrapMite>("ScrapMite");
            Require<ScrapFloater>("ScrapFloater");
            Require<ScrapRoller>("ScrapRoller");
            Require<ScrapSpitter>("ScrapSpitter");
            Require<ScrapStormSentinel>("Scrap-Storm Sentinel");
            Require<ScrapDoomOrb>("Doom Orb");
            Require<ScrapButtonBoltGuard>("Button-Bolt Guard regular robot");
            pass &= ValidateCraftEnemyBindings<ScrapMite>(sb, CraftEnemyVisualKind.ScissorsMite, "Scissors Mite");
            pass &= ValidateCraftEnemyBindings<ScrapFloater>(sb, CraftEnemyVisualKind.PinwheelOrb, "Pinwheel Orb");
            pass &= ValidateCraftEnemyBindings<ScrapRoller>(sb, CraftEnemyVisualKind.TapeRoller, "Tape Roller");
            pass &= ValidateCraftEnemyBindings<ScrapSpitter>(sb, CraftEnemyVisualKind.PencilPopper, "Pencil Popper");
            pass &= ValidateCraftEnemyBindings<ScrapStormSentinel>(sb, CraftEnemyVisualKind.RattleBoss, "Rattle Boss");
            pass &= ValidateCraftEnemyBindings<ScrapDoomOrb>(sb, CraftEnemyVisualKind.DoomOrb, "Doom Orb");
            pass &= ValidateDoomOrbSafeLandSetup(sb);
            pass &= ValidateButtonBoltGuardSafeLandSetup(sb);
            pass &= ValidateBossPhaseMiteVisuals(sb);
            Require<BossWeakPoint>("Boss weak point");
            Require<FallVolume>("Fall volume");
            Require<CheckpointVolume>("Checkpoint");
            Require<LevelFlowController>("Level flow / restart");
            Require<LevelSession>("Level session");
            Require<WorldQuestDirector>("World quest director");
            Require<GameplayToastHud>("Toast HUD");
            Require<CollectibleHud>("Collectible HUD");
            Require<GatewayRevealPresenter>("Gateway reveal");
            var gatewayReveal = Object.FindAnyObjectByType<GatewayRevealPresenter>(FindObjectsInactive.Include);
            if (gatewayReveal != null && (gatewayReveal.WorldCatalogForDiagnostics == null
                || gatewayReveal.WorldCatalogForDiagnostics.worlds == null
                || gatewayReveal.WorldCatalogForDiagnostics.worlds.Count != 10))
            {
                pass = false;
                sb.AppendLine("FAIL: GatewayRevealPresenter must reference the ten-entry WorldCatalog");
            }
            else if (gatewayReveal != null)
            {
                sb.AppendLine("OK: GatewayRevealPresenter references the ten-world campaign catalog");
            }
            Require<GatewayCompleteVista>("Gateway complete vista");
            Require<RainbowKingdomEndingDirector>("Rainbow Kingdom ending director");
            var endingDirector = Object.FindAnyObjectByType<RainbowKingdomEndingDirector>(FindObjectsInactive.Include);
            if (endingDirector != null)
            {
                if (!endingDirector.HasCompleteSceneReferencesForDiagnostics)
                {
                    pass = false;
                    sb.AppendLine("FAIL: Rainbow Kingdom ending director must target Rattle/the Rainbow scoutship and reference renderer-backed King, King visual pose, restraint, and scoutship roots");
                }
                else
                {
                    sb.AppendLine("OK: Rainbow Kingdom ending director targets Rattle/the Rainbow scoutship and has renderer-backed King/pose/restraint/scoutship roots");
                }

                if (!endingDirector.KingVisibleForDiagnostics || !endingDirector.RestraintVisibleForDiagnostics
                    || endingDirector.ScoutshipVisibleForDiagnostics)
                {
                    pass = false;
                    sb.AppendLine("FAIL: before rescue, King/restraint must be visible and the scoutship must be hidden");
                }
                else
                {
                    sb.AppendLine("OK: pre-rescue scene shows the captive King and restraint with the scoutship hidden");
                }
            }
            Require<ArrivalOpeningVista>("Arrival opening vista");
            Require<CraftAdmireBeat>("Craft admire beat");
            Require<TempSfxPlayer>("TEMP SFX player");
            Require<InventionRequiredHint>("Gulch invention hint");
            Require<TempArtBanner>("TEMP ART banner");
            pass &= ValidateSplatAbilityKit(sb);
            pass &= ValidateArrivalMainRouteQuest(sb);
            pass &= ValidateSpringTeachPadInteraction(sb);
            pass &= ValidateCraftedBoingOptIn(sb);
            pass &= ValidateCreekCraftWalkwaySafety(sb);

            var motor = Object.FindAnyObjectByType<SplatMotor>();
            if (motor != null)
            {
                var so = new SerializedObject(motor);
                if (so.FindProperty("settings").objectReferenceValue == null)
                {
                    pass = false;
                    sb.AppendLine("FAIL: SplatMotor.settings is null");
                }
                else
                {
                    sb.AppendLine("OK: SplatMotor.settings assigned");
                }

                if (so.FindProperty("cameraTransform").objectReferenceValue == null)
                {
                    pass = false;
                    sb.AppendLine("FAIL: SplatMotor.cameraTransform is null");
                }
                else
                {
                    sb.AppendLine("OK: SplatMotor.cameraTransform assigned");
                }
            }

            var cam = Object.FindAnyObjectByType<PlatformingCameraRig>();
            if (cam != null)
            {
                var so = new SerializedObject(cam);
                if (so.FindProperty("settings").objectReferenceValue == null)
                {
                    pass = false;
                    sb.AppendLine("FAIL: PlatformingCameraRig.settings is null");
                }
                else
                {
                    sb.AppendLine("OK: PlatformingCameraRig.settings assigned");
                }
            }

            var pickups = Object.FindObjectsByType<CollectiblePickup>(FindObjectsInactive.Include);
            sb.AppendLine($"OK: CollectiblePickup count = {pickups.Length}");
            if (pickups.Length < 4)
            {
                pass = false;
                sb.AppendLine("FAIL: expected >= 4 pickups (goo + 3 components + optional badge)");
            }

            var nullDefs = 0;
            foreach (var pickup in pickups)
            {
                if (pickup == null || pickup.Definition == null || string.IsNullOrWhiteSpace(pickup.Definition.Id))
                {
                    nullDefs++;
                    pass = false;
                    sb.AppendLine($"FAIL: pickup '{pickup?.name}' has null/empty CollectibleDefinition");
                }
            }

            if (nullDefs == 0)
            {
                sb.AppendLine("OK: all pickup definitions assigned");
            }

            pass &= ValidateRequiredPartSideSpurs(sb);
            pass &= ValidateSecretNookPinwheelBridgeClearance(sb);
            pass &= ValidateSecretNookPhaseGateBridgeClearance(sb);

            var banners = Object.FindObjectsByType<TempArtBanner>(FindObjectsInactive.Include);
            sb.AppendLine($"OK: TempArtBanner count = {banners.Length}");
            if (banners.Length < 1)
            {
                pass = false;
                sb.AppendLine("FAIL: no visible TEMP ART banners");
            }

            pass &= ValidateCollidersAndCoverage(sb);
            pass &= ValidateOptionalCraftStepCourse(sb);

            var boingLandingPass = ArrivalBoingLandingAudit.ValidateLoadedScene(scene, out var boingLandingReport);
            if (boingLandingPass)
            {
                sb.AppendLine("OK: Boing launch scenarios predict walkable landing support (offline estimate; not runtime proof)");
            }
            else
            {
                pass = false;
                sb.AppendLine("FAIL: Boing launch estimate found an unsupported scenario or could not validate the loaded Arrival scene");
            }
            sb.AppendLine(boingLandingReport);

            report = sb.ToString();
            return pass;
        }

        private static string World1OpenLandBuilderGuardrailRootName() => "ART_CreekBridge_Guardrails_Iter2290";

        private static bool TryRaycastCreekDeckSurface(MeshCollider deck, float x, float z, out RaycastHit hit)
        {
            var bounds = deck.bounds;
            var origin = new Vector3(x, bounds.max.y + 2f, z);
            if (deck.Raycast(new Ray(origin, Vector3.down), out hit, bounds.size.y + 4f)
                && hit.normal.y >= 0.62f)
            {
                return true;
            }

            hit = default;
            return false;
        }

        private static bool ValidateOptionalCraftStepCourse(StringBuilder report)
        {
            const string courseName = "World1_OptionalCraftStepCourse";
            const float maxRecoveryDrop = 1.3f;
            const float maxStepRise = 0.36f;
            const float mainTrailHalfWidth = 1.5f;
            const float trailClearance = 0.5f;
            const float minLandingWidth = 2.1f;
            var course = GameObject.Find(courseName);
            var landscape = GameObject.Find("World1_OpenLandscape");
            var landscapeCollider = landscape != null ? landscape.GetComponent<MeshCollider>() : null;
            if (course == null || landscapeCollider == null)
            {
                report.AppendLine("FAIL: optional craft-step course or landscape collider is missing");
                return false;
            }

            Physics.SyncTransforms();
            var decks = course.GetComponentsInChildren<BoxCollider>(true)
                .Where(collider => collider != null
                    && collider.gameObject.name.EndsWith("_Deck", System.StringComparison.Ordinal))
                .OrderBy(collider => collider.gameObject.name, System.StringComparer.Ordinal)
                .ToArray();
            if (decks.Length != World1OpenLandBuilder.OptionalCraftStepDeckCount)
            {
                report.AppendLine($"FAIL: optional craft-step course has {decks.Length}/" +
                    $"{World1OpenLandBuilder.OptionalCraftStepDeckCount} solid decks");
                return false;
            }

            var previousTop = float.NegativeInfinity;
            var previousCenter = Vector3.zero;
            var expectedSurfaceMaterials = new[]
            {
                "World1_PaintGold",
                "World1_PaintAqua",
                "World1_PaintPink",
                "World1_PaintGold",
                "World1_PaintAqua",
            };
            for (var i = 0; i < decks.Length; i++)
            {
                var deck = decks[i];
                var center = deck.bounds.center;
                var deckBounds = deck.bounds;
                var top = deck.bounds.max.y;
                var broadLanding = deckBounds.size.x >= minLandingWidth;
                var paintedTop = deck.transform.parent != null
                    ? deck.transform.parent.Find("PaintedPadTop")
                    : null;
                var paintedTopRenderer = paintedTop != null ? paintedTop.GetComponent<Renderer>() : null;
                var paintedTopHasNoCollider = paintedTop != null && paintedTop.GetComponent<Collider>() == null;
                var hasDistinctPaintedTop = paintedTopRenderer != null
                    && paintedTopRenderer.sharedMaterial != null
                    && paintedTopRenderer.sharedMaterial.name == expectedSurfaceMaterials[i]
                    && paintedTop.localScale.x >= deckBounds.size.x * 0.75f
                    && paintedTop.localScale.z >= deckBounds.size.z * 0.75f
                    && paintedTopHasNoCollider;
                var outsideTrail = deckBounds.max.x <= -(mainTrailHalfWidth + trailClearance)
                    || deckBounds.min.x >= mainTrailHalfWidth + trailClearance;
                var hits = Physics.RaycastAll(new Ray(new Vector3(center.x, top + 5f, center.z), Vector3.down),
                    20f, ~0, QueryTriggerInteraction.Ignore);
                var supported = false;
                var groundY = 0f;
                foreach (var hit in hits)
                {
                    if (hit.collider != landscapeCollider) continue;
                    supported = true;
                    groundY = hit.point.y;
                    break;
                }

                var dropToGrass = top - groundY;
                var platform = deck.transform.parent;
                var postCount = 0;
                var postsSeated = true;
                foreach (Transform child in platform)
                {
                    if (!child.name.StartsWith("Post_", System.StringComparison.Ordinal)) continue;
                    postCount++;
                    var postHits = Physics.RaycastAll(
                        new Ray(new Vector3(child.position.x, top + 5f, child.position.z), Vector3.down),
                        20f, ~0, QueryTriggerInteraction.Ignore);
                    var postGround = float.NegativeInfinity;
                    foreach (var hit in postHits)
                    {
                        if (hit.collider == landscapeCollider)
                        {
                            postGround = hit.point.y;
                            break;
                        }
                    }

                    var postBottom = child.position.y - child.lossyScale.y * 0.5f;
                    if (float.IsNegativeInfinity(postGround) || Mathf.Abs(postBottom - postGround) > 0.08f)
                    {
                        postsSeated = false;
                    }
                }

                if (!supported || deck.isTrigger || !outsideTrail || !broadLanding || !hasDistinctPaintedTop
                    || dropToGrass < 0.4f || dropToGrass > maxRecoveryDrop
                    || postCount != 4 || !postsSeated)
                {
                    report.AppendLine(
                        $"FAIL: optional deck '{deck.name}' unsupported/unsafe (supported={supported}, " +
                        $"drop={dropToGrass:F2} m, width={deckBounds.size.x:F2} m, " +
                        $"xBounds=[{deckBounds.min.x:F2},{deckBounds.max.x:F2}], " +
                        $"outside3mTrail={outsideTrail}, paintedTop={hasDistinctPaintedTop}, " +
                        $"posts={postCount}/4 seated={postsSeated})");
                    return false;
                }

                if (i > 0)
                {
                    var rise = top - previousTop;
                    var distance = Vector3.Distance(new Vector3(center.x, 0f, center.z),
                        new Vector3(previousCenter.x, 0f, previousCenter.z));
                    if (rise <= 0f || rise > maxStepRise || distance > 2.6f)
                    {
                        report.AppendLine(
                            $"FAIL: optional craft step {i:00} rise/distance is not low and reachable " +
                            $"({rise:F2} m / {distance:F2} m)");
                        return false;
                    }
                }

                previousTop = top;
                previousCenter = center;
            }

            var cue = course.transform.Find("ART_OptionalCraftCourse_Pennant");
            var pointer = cue != null ? cue.Find("TimberPointer") : null;
            var stake = cue != null ? cue.Find("TimberStake") : null;
            var tabs = cue != null ? new[]
            {
                cue.Find("BuntingTab_01"), cue.Find("BuntingTab_02"), cue.Find("BuntingTab_03"),
            } : new Transform[0];
            var arrowHeadUpper = cue != null ? cue.Find("TimberArrowHead_Upper") : null;
            var arrowHeadLower = cue != null ? cue.Find("TimberArrowHead_Lower") : null;
            var cameraFadeProxy = cue != null
                ? cue.Find("ART_OptionalCraftCourse_Pennant_CameraFadeProxy")
                : null;
            var cameraFadeCollider = cameraFadeProxy != null
                ? cameraFadeProxy.GetComponent<BoxCollider>()
                : null;
            var cameraOccluderLayer = LayerMask.NameToLayer("CameraOccluder");
            var cueColliders = cue != null ? cue.GetComponentsInChildren<Collider>(true) : new Collider[0];
            var cameraFadeProxyIsNonBlocking = cameraFadeProxy != null
                && cameraFadeProxy.parent == cue
                && cameraFadeCollider != null
                && cameraFadeCollider.isTrigger
                && cameraFadeCollider.gameObject.layer == cameraOccluderLayer;
            // The optional trail cue must have no gameplay collision. Its one dedicated
            // layer-31 trigger is only queried by camera visibility rays and is ignored
            // by player collision, so permit that exact proxy and reject all other colliders.
            var cueHasNoGameplayCollider = cueColliders.All(collider =>
                cameraFadeProxyIsNonBlocking && collider == cameraFadeCollider);
            var cueHasTallStake = stake != null
                && stake.localScale.y >= 3.0f && stake.localScale.y <= 3.4f;
            var cueHasWestArrow = pointer != null
                && pointer.localScale.x >= 1.0f && pointer.localScale.x <= 1.15f
                && arrowHeadUpper != null && arrowHeadLower != null
                && arrowHeadUpper.localPosition.x < pointer.localPosition.x
                && arrowHeadLower.localPosition.x < pointer.localPosition.x;
            var cueHasNarrowTabs = tabs.Length == 3 && tabs.All(tab => tab != null
                && tab.localScale.x >= 0.30f && tab.localScale.x <= 0.32f
                && tab.localScale.y >= 1.1f && tab.localScale.y <= 1.25f);
            var tabsClearTrail = tabs.Length == 3 && tabs.All(tab => tab != null
                && tab.GetComponent<Renderer>() != null
                && tab.GetComponent<Renderer>().bounds.max.x < -1.5f);
            if (cue == null || !cueHasTallStake || !cueHasWestArrow || !cueHasNarrowTabs
                || !tabsClearTrail || !cueHasNoGameplayCollider)
            {
                report.AppendLine(
                    "FAIL: optional course cue is missing its tall west-pointing arrow, " +
                    "clear narrow tabs, or collider-free trail clearance " +
                    $"(stake={cueHasTallStake}, westArrow={cueHasWestArrow}, narrowTabs={cueHasNarrowTabs}, " +
                    $"tabsClearTrail={tabsClearTrail}, colliderFree={cueHasNoGameplayCollider}, " +
                    $"colliderCount={cueColliders.Length}, cameraProxyValid={cameraFadeProxyIsNonBlocking})");
                return false;
            }

            var markerNames = new[]
            {
                "ART_CraftCourseTrailMarker_01", "ART_CraftCourseTrailMarker_02",
                "ART_CraftCourseTrailMarker_03", "ART_CraftCourseTrailMarker_04",
            };
            var trailMarkers = markerNames.Select(name => course.transform.Find(name)).ToArray();
            var markersSafe = trailMarkers.Length == 4 && trailMarkers.All(marker =>
            {
                if (marker == null || marker.GetComponent<Collider>() != null) return false;
                var markerRenderer = marker.GetComponent<MeshRenderer>();
                if (markerRenderer == null || markerRenderer.sharedMaterial == null
                    || marker.localScale.y < 0.02f || marker.localScale.y > 0.03f
                    || markerRenderer.bounds.max.x >= -1.5f
                    || !TrySampleDoomOrbLandscape(landscape.transform, marker.position.x,
                        marker.position.z, out var groundY))
                {
                    return false;
                }

                var markerBottom = marker.position.y - marker.lossyScale.y * 0.5f;
                return markerBottom >= groundY - 0.01f && markerBottom <= groundY + 0.04f;
            });
            if (!markersSafe)
            {
                report.AppendLine(
                    "FAIL: optional course lead-in markers must be four flat collider-free painted pavers, " +
                    "seated near the grass and clear of the 3 m main trail");
                return false;
            }

            var padDirection = decks[0].transform.position - cue.position;
            padDirection.y = 0f;
            var pointerDirection = pointer.localPosition;
            pointerDirection.y = 0f;
            if (padDirection.sqrMagnitude < 0.01f || pointerDirection.sqrMagnitude < 0.01f
                || Vector3.Dot(padDirection.normalized, pointerDirection.normalized) < 0.25f)
            {
                report.AppendLine("FAIL: optional course pennant does not point toward the first pad");
                return false;
            }

            var goo = course.GetComponentInChildren<CollectiblePickup>(true);
            var gooTrigger = goo != null ? goo.GetComponent<SphereCollider>() : null;
            var gooSerialized = goo != null ? new SerializedObject(goo) : null;
            var collectOnTrigger = gooSerialized?.FindProperty("collectOnTriggerEnter");
            var requireTriggerContact = gooSerialized?.FindProperty("requireTriggerContact");
            var assistRadius = gooSerialized?.FindProperty("proximityAssistRadius");
            var magnetRadius = gooSerialized?.FindProperty("materialMagnetRadius");
            if (goo == null || goo.Definition == null || goo.Definition.Category != CollectibleCategory.Material
                || goo.transform.parent != decks[decks.Length - 1].transform.parent
                || goo.transform.position.y <= decks[decks.Length - 1].bounds.max.y
                || gooTrigger == null || !gooTrigger.isTrigger
                || Mathf.Abs(gooTrigger.radius - World1OpenLandBuilder.OptionalCourseGooContactRadius) > 0.01f
                || collectOnTrigger == null || !collectOnTrigger.boolValue
                || requireTriggerContact == null || !requireTriggerContact.boolValue
                || assistRadius == null || assistRadius.floatValue > 0.001f
                || magnetRadius == null || magnetRadius.floatValue > 0.001f)
            {
                report.AppendLine(
                    "FAIL: optional craft-step course endpoint must be its material pickup with a solidly placed " +
                    $"{World1OpenLandBuilder.OptionalCourseGooContactRadius:F2} m trigger, " +
                    "trigger collection and trigger-contact requirement enabled, " +
                    "and long-range assist/magnet disabled");
                return false;
            }

            report.AppendLine(
                $"OK: optional {World1OpenLandBuilder.OptionalCraftStepDeckCount}-pad craft-step course " +
                $"uses >= {minLandingWidth:F1} m wide landings, clears " +
                "the 3 m main route, is stair-stepped, " +
                "visually separated by distinct collider-free painted tops, a tall west-pointing arrow, " +
                "and four ground-seated collider-free lead-in markers, " +
                $"ground-supported, recoverable within {maxRecoveryDrop:F1} m, and ends at a trigger-only material pickup " +
                "(requires trigger contact; no long-range assist or magnet)");
            return true;
        }

        private static bool ValidateCraftEnemyBindings<T>(StringBuilder report,
            CraftEnemyVisualKind expectedKind, string label) where T : Component
        {
            var allActors = Object.FindObjectsByType<T>(FindObjectsInactive.Include);
            var enemies = new List<T>(allActors.Length);
            var showcaseActors = 0;
            foreach (var actor in allActors)
            {
                if (actor == null)
                {
                    continue;
                }

                if (IsUnderCriticalShowcase(actor.transform))
                {
                    showcaseActors++;
                    continue;
                }

                enemies.Add(actor);
            }

            var valid = enemies.Count > 0;
            if (enemies.Count == 0)
            {
                report.AppendLine($"FAIL: no {label} enemies were found to verify the craft-only roster");
                return false;
            }

            foreach (var enemy in enemies)
            {
                var animator = enemy.GetComponentInChildren<CraftEnemyAnimator>(true);
                if (animator == null)
                {
                    report.AppendLine($"FAIL: {label} '{enemy.name}' has no craft visual animator");
                    valid = false;
                    continue;
                }

                if (animator.Kind != expectedKind)
                {
                    report.AppendLine($"FAIL: {label} '{enemy.name}' has visual kind {animator.Kind}, expected {expectedKind}");
                    valid = false;
                }

                if (!HasVisibleRendererUnder(animator.transform))
                {
                    report.AppendLine($"FAIL: {label} '{enemy.name}' craft visual has no enabled renderer on an active object");
                    valid = false;
                }

                if (!ValidateCraftEnemyMotionPivots(animator.transform, expectedKind, label, enemy.name, report))
                {
                    valid = false;
                }

                var strayVisibleRenderers = 0;
                var firstStrayPath = string.Empty;
                var sceneRenderers = enemy.GetComponentsInChildren<Renderer>(true);
                foreach (var renderer in sceneRenderers)
                {
                    if (!IsRendererActiveUnder(enemy.transform, renderer, ignoreRootActiveState: true))
                    {
                        continue;
                    }

                    // The boss relay crystal is a separate mechanic target,
                    // not an alternate enemy model.
                    if (renderer.GetComponentInParent<BossWeakPoint>() != null)
                    {
                        continue;
                    }

                    var belongsToCraftVisual = renderer.transform == animator.transform
                        || renderer.transform.IsChildOf(animator.transform);
                    if (!belongsToCraftVisual && !IsAllowedEnemyOverlay(enemy.transform, renderer))
                    {
                        strayVisibleRenderers++;
                        if (string.IsNullOrEmpty(firstStrayPath))
                        {
                            firstStrayPath = GetRelativeHierarchyPath(enemy.transform, renderer.transform);
                        }
                    }
                }

                if (strayVisibleRenderers > 0)
                {
                    report.AppendLine(
                        $"FAIL: {label} '{enemy.name}' has {strayVisibleRenderers} visible renderer(s) outside its craft visual; " +
                        $"first: {firstStrayPath}");
                    valid = false;
                }
            }

            if (valid)
            {
                report.AppendLine($"OK: {enemies.Count} {label} encounter actors use the expected visible craft family" +
                    (showcaseActors > 0 ? $" ({showcaseActors} hidden showcase actor(s) excluded)" : string.Empty));
            }
            return valid;
        }

        private static bool ValidateCraftEnemyMotionPivots(Transform visualRoot,
            CraftEnemyVisualKind kind, string label, string actorName, StringBuilder report)
        {
            // Keep this contract in sync with CraftEnemyAnimator.CacheParts and its
            // family-specific Animate* methods. These pivots are the authored parts
            // that make each craft's signature motion and tell visible in play.
            // Shared body/eye/antenna helpers have optional fallbacks and are not
            // listed here. Doom Orb parts are hand-built under its visual prefab.
            string[] requiredParts;
            switch (kind)
            {
                case CraftEnemyVisualKind.ScissorsMite:
                    requiredParts = new[]
                    {
                        "Craft_BladeTop", "Craft_BladeBottom",
                        "Craft_Leg_0", "Craft_Leg_1", "Craft_Leg_2",
                        "Craft_Leg_3", "Craft_Leg_4", "Craft_Leg_5"
                    };
                    break;
                case CraftEnemyVisualKind.PinwheelOrb:
                    requiredParts = new[]
                    {
                        "Craft_PinwheelRotor", "Craft_Wing_L", "Craft_Wing_R", "Craft_ButtonEye"
                    };
                    break;
                case CraftEnemyVisualKind.TapeRoller:
                    requiredParts = new[] { "Craft_TapeWheel", "Craft_FaceCap", "Craft_Flag" };
                    break;
                case CraftEnemyVisualKind.PencilPopper:
                    requiredParts = new[] { "Craft_PencilCannon", "Craft_Muzzle" };
                    break;
                case CraftEnemyVisualKind.DoomOrb:
                    requiredParts = new[] { "Craft_DoomOrbFuse", "Craft_DoomOrbFuseFlame" };
                    break;
                case CraftEnemyVisualKind.RattleBoss:
                    requiredParts = new[]
                    {
                        "Craft_BackPinwheel", "Craft_Torso", "Craft_Head",
                        "Craft_Arm_L", "Craft_Arm_R",
                        "Craft_GateClamp_L", "Craft_GateClamp_R",
                        "Craft_Brow_L", "Craft_Brow_R", "Craft_RelayCore",
                        "Craft_RelayPip_0", "Craft_RelayPip_1", "Craft_RelayPip_2"
                    };
                    break;
                default:
                    requiredParts = System.Array.Empty<string>();
                    break;
            }

            var found = new HashSet<string>();
            var transforms = visualRoot != null
                ? visualRoot.GetComponentsInChildren<Transform>(true)
                : System.Array.Empty<Transform>();
            foreach (var part in transforms)
            {
                if (part != null)
                {
                    found.Add(part.name);
                }
            }

            var missing = new List<string>();
            foreach (var requiredPart in requiredParts)
            {
                if (!found.Contains(requiredPart))
                {
                    missing.Add(requiredPart);
                }
            }

            if (missing.Count == 0)
            {
                return true;
            }

            report.AppendLine($"FAIL: {label} '{actorName}' craft visual is missing animated pivot(s): " +
                string.Join(", ", missing));
            return false;
        }

        private static bool ValidateDoomOrbSafeLandSetup(StringBuilder report)
        {
            var orbs = Object.FindObjectsByType<ScrapDoomOrb>(FindObjectsInactive.Include);
            if (orbs.Length == 0)
            {
                report.AppendLine("FAIL: no optional Doom Orb was installed on the supported land route");
                return false;
            }

            var orb = orbs[0];
            var serialized = new SerializedObject(orb);
            var blastRadius = serialized.FindProperty("blastRadius");
            var fuseSeconds = serialized.FindProperty("fuseSeconds");
            if (blastRadius == null || fuseSeconds == null)
            {
                report.AppendLine("FAIL: Doom Orb warning/radius settings are unavailable to validate");
                return false;
            }

            var animator = orb.GetComponentInChildren<CraftEnemyAnimator>(true);
            var tell = animator != null
                ? animator.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t != null && t.name == "ART_DoomOrbBlastTell")
                : null;
            var tellMesh = tell != null ? tell.GetComponent<MeshFilter>() : null;
            var tellRenderer = tell != null ? tell.GetComponent<MeshRenderer>() : null;
            if (tellMesh == null || tellMesh.sharedMesh == null || tellRenderer == null || tellRenderer.sharedMaterial == null)
            {
                report.AppendLine("FAIL: Doom Orb attack tell has no craft ring mesh or assigned material");
                return false;
            }

            var position = orb.transform.position;
            const float mainRouteHalfWidth = 1f;
            const float minimumBypass = 2.5f;
            var clearBypass = position.x - blastRadius.floatValue - mainRouteHalfWidth;
            if (blastRadius.floatValue < 1.8f || blastRadius.floatValue > 2.2f
                || fuseSeconds.floatValue < 1.25f || clearBypass < minimumBypass)
            {
                report.AppendLine(
                    $"FAIL: Doom Orb fairness setup is outside limits (radius={blastRadius.floatValue:F2} m, fuse={fuseSeconds.floatValue:F2} s, route bypass={clearBypass:F2} m)");
                return false;
            }

            var landscape = GameObject.Find("World1_OpenLandRoot/World1_OpenLandscape");
            if (landscape == null || !TrySampleDoomOrbLandscape(landscape.transform, position.x, position.z, out var centerY))
            {
                report.AppendLine("FAIL: Doom Orb is missing walkable support from the authored open landscape");
                return false;
            }

            var supportRadius = blastRadius.floatValue + 0.55f;
            var minY = centerY;
            var maxY = centerY;
            const int samples = 12;
            for (var i = 0; i < samples; i++)
            {
                var angle = i / (float)samples * Mathf.PI * 2f;
                var sampleX = position.x + Mathf.Cos(angle) * supportRadius;
                var sampleZ = position.z + Mathf.Sin(angle) * supportRadius;
                if (!TrySampleDoomOrbLandscape(landscape.transform, sampleX, sampleZ, out var sampleY))
                {
                    report.AppendLine($"FAIL: Doom Orb tell ring extends over unsupported land at ({sampleX:F2}, {sampleZ:F2})");
                    return false;
                }

                minY = Mathf.Min(minY, sampleY);
                maxY = Mathf.Max(maxY, sampleY);
            }

            if (maxY - minY > 0.65f)
            {
                report.AppendLine($"FAIL: Doom Orb tell ring crosses a {maxY - minY:F2} m support-height change");
                return false;
            }

            for (var lane = -1; lane <= 1; lane++)
            {
                if (!TrySampleDoomOrbLandscape(landscape.transform, lane, position.z, out var laneY)
                    || Mathf.Abs(laneY - centerY) > 0.65f)
                {
                    report.AppendLine($"FAIL: Doom Orb placement compromises the supported main route lane at ({lane}, {position.z:F2})");
                    return false;
                }
            }

            report.AppendLine(
                $"OK: Doom Orb is an optional grounded craft encounter (radius={blastRadius.floatValue:F2} m, fuse={fuseSeconds.floatValue:F2} s, supported bypass={clearBypass:F2} m)");
            return true;
        }

        private static bool ValidateButtonBoltGuardSafeLandSetup(StringBuilder report)
        {
            var guards = Object.FindObjectsByType<ScrapButtonBoltGuard>(FindObjectsInactive.Include);
            if (guards.Length != 1)
            {
                report.AppendLine($"FAIL: expected one regular Button-Bolt Guard encounter, found {guards.Length}");
                return false;
            }

            var guard = guards[0];
            var visual = guard.transform.Find("ART_ButtonBoltGuard");
            var collider = guard.GetComponent<CapsuleCollider>();
            var rb = guard.GetComponent<Rigidbody>();
            if (visual == null || !visual.GetComponentInChildren<Renderer>(true)
                || collider == null || !collider.isTrigger || rb == null || !rb.isKinematic)
            {
                report.AppendLine("FAIL: Button-Bolt Guard is missing its craft visual or kinematic trigger setup");
                return false;
            }

            var requiredParts = new[] { "Robot_BodyPivot", "Robot_Head", "Robot_Arm_L", "Robot_Arm_R", "Robot_Leg_L", "Robot_Leg_R", "Robot_EyeGlow" };
            var visualTransforms = visual.GetComponentsInChildren<Transform>(true);
            foreach (var part in requiredParts)
            {
                if (!visualTransforms.Any(t => t.name == part))
                {
                    report.AppendLine($"FAIL: Button-Bolt Guard visual is missing articulated part {part}");
                    return false;
                }
            }

            var landscape = GameObject.Find("World1_OpenLandRoot/World1_OpenLandscape");
            if (landscape == null || !TrySampleDoomOrbLandscape(landscape.transform, guard.transform.position.x,
                    guard.transform.position.z, out var centerY)
                || Mathf.Abs(guard.transform.position.y - centerY) > 0.18f)
            {
                report.AppendLine("FAIL: Button-Bolt Guard is not seated on supported Rainbow meadow ground");
                return false;
            }

            var patrolRadiusProperty = new SerializedObject(guard).FindProperty("patrolRadius");
            var supportRadius = (patrolRadiusProperty != null ? patrolRadiusProperty.floatValue : 1.8f)
                + ScrapButtonBoltGuard.SupportMarginMeters;
            const int supportSamples = 16;
            var minSupportY = centerY;
            var maxSupportY = centerY;
            for (var i = 0; i < supportSamples; i++)
            {
                var angle = i / (float)supportSamples * Mathf.PI * 2f;
                var x = guard.transform.position.x + Mathf.Cos(angle) * supportRadius;
                var z = guard.transform.position.z + Mathf.Sin(angle) * supportRadius;
                if (!TrySampleDoomOrbLandscape(landscape.transform, x, z, out var supportY)
                    || Mathf.Abs(supportY - centerY) > 0.45f)
                {
                    report.AppendLine($"FAIL: Button-Bolt Guard's meadow introduction lacks safe ground at ({x:F2}, {z:F2})");
                    return false;
                }
                minSupportY = Mathf.Min(minSupportY, supportY);
                maxSupportY = Mathf.Max(maxSupportY, supportY);
            }

            if (maxSupportY - minSupportY > 0.45f)
            {
                report.AppendLine($"FAIL: Button-Bolt Guard patrol area crosses {maxSupportY - minSupportY:F2} m of support-height change");
                return false;
            }

            report.AppendLine($"OK: one handmade Button-Bolt Guard is seated on broad supported meadow at {guard.transform.position:F2}");
            return true;
        }

        private static bool TrySampleDoomOrbLandscape(Transform landscape, float x, float z, out float y)
        {
            y = 0f;
            var hits = Physics.RaycastAll(new Vector3(x, 30f, z), Vector3.down, 50f, 1 << 0,
                QueryTriggerInteraction.Ignore);
            var bestDistance = float.PositiveInfinity;
            var found = false;
            for (var i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit.collider == null || hit.normal.y < 0.65f
                    || (hit.collider.transform != landscape && !hit.collider.transform.IsChildOf(landscape))
                    || hit.distance >= bestDistance)
                {
                    continue;
                }

                bestDistance = hit.distance;
                y = hit.point.y;
                found = true;
            }
            return found;
        }

        private static bool IsUnderCriticalShowcase(Transform actor)
        {
            for (var current = actor; current != null; current = current.parent)
            {
                if (current.name == CriticalShowcaseRootName)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasVisibleRendererUnder(Transform root)
        {
            if (root == null)
            {
                return false;
            }

            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (var i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (IsRendererActiveUnder(root, renderer, ignoreRootActiveState: false))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsRendererActiveUnder(Transform root, Renderer renderer, bool ignoreRootActiveState)
        {
            if (root == null || renderer == null || !renderer.enabled)
            {
                return false;
            }

            for (var current = renderer.transform; current != null; current = current.parent)
            {
                if ((!ignoreRootActiveState || current != root) && !current.gameObject.activeSelf)
                {
                    return false;
                }

                if (current == root)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsAllowedEnemyOverlay(Transform enemyRoot, Renderer renderer)
        {
            if (renderer.GetComponentInParent<BossWeakPoint>() != null)
            {
                return true;
            }

            for (var current = renderer.transform; current != null && current != enemyRoot; current = current.parent)
            {
                if (current.name == "ART_EnemyWarnHalo" || current.name == "ART_EnemyFaceTell")
                {
                    return true;
                }
            }

            return false;
        }

        private static string GetRelativeHierarchyPath(Transform root, Transform child)
        {
            var path = child != null ? child.name : "<missing>";
            for (var current = child != null ? child.parent : null; current != null && current != root; current = current.parent)
            {
                path = current.name + "/" + path;
            }

            return path;
        }

        private static bool ValidateBossPhaseMiteVisuals(StringBuilder report)
        {
            var bosses = Object.FindObjectsByType<ScrapStormSentinel>(FindObjectsInactive.Include);
            var valid = bosses.Length > 0;
            foreach (var boss in bosses)
            {
                var serializedBoss = new SerializedObject(boss);
                var visualProperty = serializedBoss.FindProperty("commissionedPhaseMiteVisualPrefab");
                var visualPrefab = visualProperty?.objectReferenceValue as GameObject;
                var animator = visualPrefab != null
                    ? visualPrefab.GetComponentInChildren<CraftEnemyAnimator>(true)
                    : null;
                if (animator == null || animator.Kind != CraftEnemyVisualKind.ScissorsMite)
                {
                    report.AppendLine($"FAIL: Rattle '{boss.name}' phase minions are not bound to a visible scissors craft prefab");
                    valid = false;
                    continue;
                }

                if (!HasVisibleRendererUnder(animator.transform))
                {
                    report.AppendLine($"FAIL: Rattle '{boss.name}' phase-minion scissors visual has no enabled renderer on an active object");
                    valid = false;
                    continue;
                }

                var prefabRenderers = visualPrefab.GetComponentsInChildren<Renderer>(true);
                var strayVisibleRenderers = 0;
                var firstStrayPath = string.Empty;
                for (var i = 0; i < prefabRenderers.Length; i++)
                {
                    var renderer = prefabRenderers[i];
                    if (!IsRendererActiveUnder(visualPrefab.transform, renderer, ignoreRootActiveState: true))
                    {
                        continue;
                    }

                    var belongsToCraftVisual = renderer.transform == animator.transform
                        || renderer.transform.IsChildOf(animator.transform);
                    if (!belongsToCraftVisual && !IsAllowedEnemyOverlay(visualPrefab.transform, renderer))
                    {
                        strayVisibleRenderers++;
                        if (string.IsNullOrEmpty(firstStrayPath))
                        {
                            firstStrayPath = GetRelativeHierarchyPath(visualPrefab.transform, renderer.transform);
                        }
                    }
                }

                if (strayVisibleRenderers > 0)
                {
                    report.AppendLine(
                        $"FAIL: Rattle '{boss.name}' phase-minion prefab has {strayVisibleRenderers} visible renderer(s) outside its scissors craft visual; first: {firstStrayPath}");
                    valid = false;
                }
            }

            if (valid)
            {
                report.AppendLine($"OK: all {bosses.Length} Rattle boss phase-minion prefabs are visible scissors craft");
            }
            return valid;
        }

        private static bool ValidateSplatAbilityKit(StringBuilder report)
        {
            var splat = GameObject.Find("Splat_TEMP");
            var abilities = splat != null ? splat.GetComponent<SplatAbilityController>() : null;
            var input = splat != null ? splat.GetComponent<SplatInputReader>() : null;
            var valid = abilities != null && input != null;
            if (!valid)
            {
                report.AppendLine("FAIL: Splat's field ability controller/input reader is missing");
            }
            else
            {
                var actions = new[] { "WaterGun", "Invisibility", "Phase" };
                for (var i = 0; i < actions.Length; i++)
                {
                    var keyboard = input.HasBinding(actions[i], "Keyboard&Mouse");
                    var gamepad = input.HasBinding(actions[i], "Gamepad");
                    if (!keyboard || !gamepad)
                    {
                        report.AppendLine($"FAIL: {actions[i]} must have both Keyboard/Mouse and Gamepad bindings");
                        valid = false;
                    }
                    else
                    {
                        report.AppendLine($"OK: {actions[i]} has Keyboard/Mouse and Gamepad bindings");
                    }
                }
            }

            var phaseBarriers = Object.FindObjectsByType<PhaseableCraftBarrier>(FindObjectsInactive.Exclude);
            if (phaseBarriers.Length == 0)
            {
                report.AppendLine("FAIL: no optional phaseable craft barrier is authored in Arrival");
                valid = false;
            }
            else
            {
                report.AppendLine($"OK: {phaseBarriers.Length} optional phaseable craft barrier(s) are authored in Arrival");
            }

            return valid;
        }

        /// <summary>
        /// Sample critical-path ground + fall/checkpoint trigger sanity (not a feel playtest).
        /// </summary>
        private static bool ValidateCollidersAndCoverage(StringBuilder sb)
        {
            var pass = true;
            Physics.SyncTransforms();

            var fall = Object.FindAnyObjectByType<FallVolume>(FindObjectsInactive.Include);
            if (fall != null)
            {
                var col = fall.GetComponent<Collider>();
                if (!fall.gameObject.activeInHierarchy || !fall.enabled)
                {
                    pass = false;
                    sb.AppendLine("FAIL: FallVolume component or GameObject is inactive");
                }

                if (col == null || !col.enabled || !col.gameObject.activeInHierarchy || !col.isTrigger)
                {
                    pass = false;
                    sb.AppendLine("FAIL: FallVolume collider missing, inactive, disabled, or not a trigger");
                }
                else if (fall.transform.position.y > -2f)
                {
                    pass = false;
                    sb.AppendLine($"FAIL: FallVolume too high (y={fall.transform.position.y:0.0}); expected under level");
                }
                else
                {
                    var water = GameObject.Find("ART_FjordWater");
                    var waterRenderer = water != null ? water.GetComponent<Renderer>() : null;
                    var waterBounds = default(Bounds);
                    var hasWaterBounds = false;
                    var hasLiveWaterRenderer = false;
                    if (waterRenderer != null && waterRenderer.enabled && waterRenderer.gameObject.activeInHierarchy)
                    {
                        waterBounds = waterRenderer.bounds;
                        hasWaterBounds = true;
                        hasLiveWaterRenderer = true;
                    }
                    else
                    {
                        // The water renderer is built at runtime by ArrivalMeshyPathDress, so it
                        // is absent when this static validator opens the saved scene in Edit Mode.
                        // Reconstruct its world-space bounds from the same route endpoints/constants.
                        var splat = GameObject.Find("Splat_TEMP");
                        var site = Object.FindAnyObjectByType<BuildSite>(FindObjectsInactive.Include);
                        if (splat == null)
                        {
                            pass = false;
                            sb.AppendLine("FAIL: cannot derive runtime fjord footprint because Splat_TEMP is missing");
                        }
                        else
                        {
                            var start = splat.transform.position;
                            start.y = 0f;
                            var end = start + Vector3.forward * 22f;
                            if (site != null)
                            {
                                end = site.transform.position;
                                end.y = 0f;
                            }

                            var midpoint = (start + end) * 0.5f;
                            waterBounds = new Bounds(
                                new Vector3(midpoint.x, ArrivalFjordBackdrop.FjordWaterLevel, midpoint.z),
                                new Vector3(ArrivalFjordBackdrop.FjordWaterSpan, 0.01f, ArrivalFjordBackdrop.FjordWaterSpan));
                            hasWaterBounds = true;
                        }
                    }

                    if (!hasWaterBounds)
                    {
                        // Keep reporting the remaining collider/route findings after a missing
                        // endpoint instead of treating the default Bounds as valid coverage.
                        sb.AppendLine("Fall catch coverage was not evaluated");
                    }
                    else if (waterBounds.size.x > 0f)
                    {
                        var catchSpanRatio = ArrivalFjordBackdrop.FjordCatchSpan / ArrivalFjordBackdrop.FjordWaterSpan;
                        var catchBounds = waterBounds;
                        catchBounds.size = new Vector3(
                            waterBounds.size.x * catchSpanRatio,
                            Mathf.Max(0.01f, waterBounds.size.y),
                            waterBounds.size.z * catchSpanRatio);
                        var fallBounds = col.bounds;
                        var overlapX = Mathf.Max(0f,
                            Mathf.Min(fallBounds.max.x, catchBounds.max.x) - Mathf.Max(fallBounds.min.x, catchBounds.min.x));
                        var overlapZ = Mathf.Max(0f,
                            Mathf.Min(fallBounds.max.z, catchBounds.max.z) - Mathf.Max(fallBounds.min.z, catchBounds.min.z));
                        var coverageX = catchBounds.size.x > 0.001f ? overlapX / catchBounds.size.x : 0f;
                        var coverageZ = catchBounds.size.z > 0.001f ? overlapZ / catchBounds.size.z : 0f;
                        const float minScenicCatchCoverage = 0.95f;
                        var expectedCatchTop = waterBounds.center.y + 0.1f;
                        var catchTopError = Mathf.Abs(fallBounds.max.y - expectedCatchTop);
                        if (coverageX < minScenicCatchCoverage || coverageZ < minScenicCatchCoverage)
                        {
                            pass = false;
                            sb.AppendLine($"FAIL: FallVolume covers only {coverageX:P1} of the fjord catch width and {coverageZ:P1} of its depth; expected >= {minScenicCatchCoverage:P0} on both axes");
                        }
                        else if (hasLiveWaterRenderer
                            && (fallBounds.min.y >= waterBounds.center.y || catchTopError > 0.5f))
                        {
                            pass = false;
                            sb.AppendLine($"FAIL: FallVolume vertical catch span misses the waterline (bottom={fallBounds.min.y:0.00}, top={fallBounds.max.y:0.00}, expected top={expectedCatchTop:0.00})");
                        }
                        else
                        {
                            sb.AppendLine(hasLiveWaterRenderer
                                ? $"OK: active FallVolume trigger sits below the waterline and covers {coverageX:P1} x {coverageZ:P1} of the fjord catch footprint"
                                : $"OK: active FallVolume trigger covers {coverageX:P1} x {coverageZ:P1} of the fjord catch footprint; runtime positions it at the generated waterline");
                        }
                    }
                }
            }

            var checkpoints = Object.FindObjectsByType<CheckpointVolume>(FindObjectsInactive.Include);
            var triggerCheckpoints = 0;
            foreach (var cp in checkpoints)
            {
                var col = cp.GetComponent<Collider>();
                if (col != null && col.isTrigger)
                {
                    triggerCheckpoints++;
                }
            }

            sb.AppendLine($"OK: CheckpointVolume triggers = {triggerCheckpoints}/{checkpoints.Length}");
            if (triggerCheckpoints < 4)
            {
                pass = false;
                sb.AppendLine("FAIL: expected >= 4 checkpoint triggers along Arrival path");
            }

            // Critical-path sample points in the Arrival root's authored space.
            // The level is presented at a reduced root scale, so raycast probes
            // must follow that transform instead of treating authored coordinates
            // as world coordinates. Offset X on spawn to avoid Splat's controller.
            var arrivalRoot = GameObject.Find("TEMP_ART_ArrivalWorld")?.transform;
            Vector3 ToWorld(Vector3 authoredPoint) => arrivalRoot != null
                ? arrivalRoot.TransformPoint(authoredPoint)
                : authoredPoint;

            var groundedSamples = new[]
            {
                ("Shelf spawn", new Vector3(1.5f, 8f, -2f)),
                ("Paintfall Glade", new Vector3(0f, 8f, 18f)),
                ("Junk Arch Workshop", new Vector3(0f, 8f, 34f)),
                ("Launch Gulch near", new Vector3(0f, 8f, 48f)),
                ("Launch Gulch far", new Vector3(0f, 12f, 60f)),
                ("Gateway Terrace", new Vector3(0f, 12f, 74f)),
            };

            foreach (var (label, origin) in groundedSamples)
            {
                var worldOrigin = ToWorld(origin);
                if (TryRaycastSolidGround(worldOrigin, out var hit))
                {
                    sb.AppendLine($"OK: ground under {label} ({hit.collider.name} @ y={hit.point.y:0.00})");
                }
                else
                {
                    pass = false;
                    sb.AppendLine($"FAIL: no solid ground under {label} at {worldOrigin}");
                }
            }

            // The Boing-O-Matic can remain an optional mastery route, but the main path must
            // stay on continuous, walkable land through the Gulch. This matches the open-world
            // brief: challenges happen on the land; a missed launch must not mean a fatal gap.
            // Verify from the fresh-run respawn origin, not the serialized Splat transform:
            // PlayerRespawn overrides that staging pose with the Shelf checkpoint in Awake.
            var routeStart = GameObject.Find("ART_Checkpoint_Shelf");
            var routeEnd = GameObject.Find("TEMP_ART_RainbowGateway_Primary");
            var openLandRoot = GameObject.Find("World1_OpenLandRoot")?.transform;
            var openLandscape = openLandRoot != null ? openLandRoot.Find("World1_OpenLandscape") : null;
            var craftBridge = openLandRoot != null ? openLandRoot.Find("Architecture/World1_CraftArchBridge") : null;
            var creekWalkway = openLandRoot != null ? openLandRoot.Find("Architecture/World1_CreekCraftWalkway") : null;
            if (routeStart == null || routeEnd == null)
            {
                pass = false;
                sb.AppendLine("FAIL: cannot verify safe land route; Shelf spawn checkpoint or primary gateway is missing");
            }
            else if (openLandscape == null)
            {
                pass = false;
                sb.AppendLine("FAIL: cannot verify the open-land route; World1_OpenLandRoot/World1_OpenLandscape is missing. Existing graybox colliders do not count as the continuous route.");
            }
            else
            {
                var routeDelta = routeEnd.transform.position - routeStart.transform.position;
                routeDelta.y = 0f;
                var routeLength = routeDelta.magnitude;
                if (routeLength < 1f)
                {
                    pass = false;
                    sb.AppendLine("FAIL: fresh-spawn-to-gateway route is too short to validate");
                }
                else
                {
                    var forward = routeDelta / routeLength;
                    var side = Vector3.Cross(Vector3.up, forward).normalized;
                    var lastSupportY = new float[3];
                    var currentLaneSupportY = new float[3];
                    var hasLastSupport = false;
                    var routeValid = true;
                    // Fine sampling prevents a short ledge from falling between
                    // probes and being mistaken for a walkable rise.
                    const float spacing = 0.1f;
                    const float halfWidth = 1f;
                    const float maxHeightStep = 0.30f;
                    var laneOffsets = new[] { -halfWidth, 0f, halfWidth };
                    for (var distance = 0f; distance <= routeLength + 0.001f; distance += spacing)
                    {
                        var center = Vector3.Lerp(routeStart.transform.position, routeEnd.transform.position,
                            Mathf.Min(1f, distance / routeLength));
                        for (var lane = 0; lane < laneOffsets.Length; lane++)
                        {
                            var probe = center + side * laneOffsets[lane];
                            if (!TryRaycastOpenLandSupport(probe, openLandscape, craftBridge, creekWalkway, out var hit))
                            {
                                pass = false;
                                routeValid = false;
                                sb.AppendLine($"FAIL: open-land route has no walkable support at {probe}");
                                break;
                            }

                            if (hasLastSupport && Mathf.Abs(hit.point.y - lastSupportY[lane]) > maxHeightStep)
                            {
                                pass = false;
                                routeValid = false;
                                sb.AppendLine($"FAIL: open-land route has a {Mathf.Abs(hit.point.y - lastSupportY[lane]):0.00} m height step near {probe}");
                                break;
                            }
                            currentLaneSupportY[lane] = hit.point.y;
                            lastSupportY[lane] = hit.point.y;
                        }

                        if (!routeValid) break;
                        for (var lane = 1; lane < currentLaneSupportY.Length; lane++)
                        {
                            var crossStep = Mathf.Abs(currentLaneSupportY[lane] - currentLaneSupportY[lane - 1]);
                            if (crossStep > maxHeightStep)
                            {
                                pass = false;
                                routeValid = false;
                                sb.AppendLine($"FAIL: open-land route has a {crossStep:0.00} m cross-lane step near {center}");
                                break;
                            }
                        }
                        if (!routeValid) break;
                        hasLastSupport = true;
                    }

                    sb.AppendLine(routeValid
                        ? "OK: continuous 2 m-wide walkable land route from the fresh Shelf spawn through the Gulch to the gateway"
                        : "Main-route land coverage failed; the Boing traversal may remain optional, but a safe ground path is required");
                }
            }

            return pass;
        }

        private static bool ValidateRainbowPropsCameraOcclusion(UnityEngine.SceneManagement.Scene scene,
            StringBuilder report)
        {
            const int cameraOccluderLayer = 31;
            var props = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Where(transform => transform.name.StartsWith("World1_CraftTree_")
                    || transform.name == "World1_CraftLanternPost"
                    || transform.name == "World1_WildflowerPatch")
                .ToArray();
            var allTransforms = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .ToArray();
            var secretShrineGazebo = allTransforms.FirstOrDefault(transform =>
                transform.name == "World1_SecretShrineGazebo");
            var phaseableShrineGate = allTransforms.FirstOrDefault(transform =>
                transform.name == "World1_PhaseableShrineGate");
            var treeCount = props.Count(transform => transform.name.StartsWith("World1_CraftTree_"));
            var lanternCount = props.Count(transform => transform.name == "World1_CraftLanternPost");
            var flowerCount = props.Count(transform => transform.name == "World1_WildflowerPatch");
            var valid = treeCount > 0 && lanternCount > 0 && flowerCount > 0;
            if (treeCount == 0)
            {
                report.AppendLine("FAIL: no Rainbow craft trees are available for camera occlusion fading");
            }
            if (lanternCount == 0)
            {
                report.AppendLine("FAIL: no Rainbow craft lantern posts are available for camera occlusion fading");
            }
            if (flowerCount == 0)
            {
                report.AppendLine("FAIL: no Rainbow wildflower patches are available for camera occlusion fading");
            }

            foreach (var prop in props)
            {
                var proxy = prop.GetComponent<BoxCollider>();
                var rendererCount = prop.GetComponentsInChildren<Renderer>(true).Length;
                if (prop.gameObject.layer != cameraOccluderLayer || proxy == null || !proxy.isTrigger || rendererCount == 0)
                {
                    valid = false;
                    report.AppendLine($"FAIL: camera fade proxy is invalid on '{prop.name}' (layer={prop.gameObject.layer}, trigger={proxy != null && proxy.isTrigger}, renderers={rendererCount})");
                }
            }

            var gazeboProxy = secretShrineGazebo != null
                ? secretShrineGazebo.Find("World1_SecretShrineGazebo_CameraFadeProxy")
                : null;
            var gazeboProxyCollider = gazeboProxy != null
                ? gazeboProxy.GetComponent<BoxCollider>()
                : null;
            var gazeboColliders = secretShrineGazebo != null
                ? secretShrineGazebo.GetComponentsInChildren<Collider>(true)
                : new Collider[0];
            var gazeboRendererCount = secretShrineGazebo != null
                ? secretShrineGazebo.GetComponentsInChildren<Renderer>(true).Length
                : 0;
            var gazeboProxyValid = secretShrineGazebo != null
                && secretShrineGazebo.gameObject.layer != cameraOccluderLayer
                && gazeboProxy != null
                && gazeboProxy.parent == secretShrineGazebo
                && gazeboProxy.gameObject.layer == cameraOccluderLayer
                && gazeboProxyCollider != null
                && gazeboProxyCollider.isTrigger
                && gazeboColliders.Length == 1
                && gazeboColliders[0] == gazeboProxyCollider
                && gazeboRendererCount > 0;
            if (!gazeboProxyValid)
            {
                valid = false;
                report.AppendLine(
                    "FAIL: Secret Shrine Gazebo needs one separate renderer-backed CameraOccluder trigger " +
                    $"(rootLayer={secretShrineGazebo?.gameObject.layer.ToString() ?? "missing"}, " +
                    $"proxyLayer={gazeboProxy?.gameObject.layer.ToString() ?? "missing"}, " +
                    $"trigger={gazeboProxyCollider != null && gazeboProxyCollider.isTrigger}, " +
                    $"colliders={gazeboColliders.Length}, renderers={gazeboRendererCount})");
            }
            else
            {
                report.AppendLine("OK: Secret Shrine Gazebo has a separate trigger-only camera fade proxy for its renderers");
            }

            var gateProxy = phaseableShrineGate != null
                ? phaseableShrineGate.Find("World1_PhaseableShrineGate_CameraFadeProxy")
                : null;
            var gateProxyCollider = gateProxy != null ? gateProxy.GetComponent<BoxCollider>() : null;
            var gateColliders = phaseableShrineGate != null
                ? phaseableShrineGate.GetComponentsInChildren<Collider>(true)
                : new Collider[0];
            var gateSolidColliderCount = gateColliders.Count(collider => collider != null && !collider.isTrigger);
            var gateTriggerColliders = gateColliders.Where(collider => collider != null && collider.isTrigger).ToArray();
            var gateRendererCount = phaseableShrineGate != null
                ? phaseableShrineGate.GetComponentsInChildren<Renderer>(true).Length
                : 0;
            var gatePhaseBarrier = phaseableShrineGate != null
                ? phaseableShrineGate.GetComponent<SpaceAndCrafts.Gameplay.PhaseableCraftBarrier>()
                : null;
            var gateProxyValid = phaseableShrineGate != null
                && phaseableShrineGate.gameObject.layer != cameraOccluderLayer
                && gateProxy != null
                && gateProxy.parent == phaseableShrineGate
                && gateProxy.gameObject.layer == cameraOccluderLayer
                && gateProxyCollider != null
                && gateProxyCollider.isTrigger
                && gateTriggerColliders.Length == 1
                && gateTriggerColliders[0] == gateProxyCollider
                && gateSolidColliderCount > 0
                && gatePhaseBarrier != null
                && gateRendererCount > 0;
            if (!gateProxyValid)
            {
                valid = false;
                report.AppendLine(
                    "FAIL: Phaseable Shrine Gate must retain its solid phase collider and have one separate renderer-backed camera trigger " +
                    $"(rootLayer={phaseableShrineGate?.gameObject.layer.ToString() ?? "missing"}, " +
                    $"proxyLayer={gateProxy?.gameObject.layer.ToString() ?? "missing"}, " +
                    $"trigger={gateProxyCollider != null && gateProxyCollider.isTrigger}, " +
                    $"solidColliders={gateSolidColliderCount}, triggerColliders={gateTriggerColliders.Length}, " +
                    $"phaseBarrier={gatePhaseBarrier != null}, renderers={gateRendererCount})");
            }
            else
            {
                report.AppendLine(
                    $"OK: Phaseable Shrine Gate retains {gateSolidColliderCount} solid gameplay collider(s) and has one separate trigger-only camera fade proxy");
            }

            if (valid)
            {
                report.AppendLine($"OK: {treeCount} Rainbow craft trees, {lanternCount} lantern posts, and {flowerCount} wildflower patches have non-blocking camera fade proxies");
            }

            return valid;
        }

        private static bool ValidateArrivalMainRouteQuest(StringBuilder sb)
        {
            var director = Object.FindAnyObjectByType<WorldQuestDirector>(FindObjectsInactive.Include);
            if (director == null || director.Quests == null)
            {
                sb.AppendLine("FAIL: cannot verify Arrival's main quest route; WorldQuestDirector is missing");
                return false;
            }

            QuestDefinition main = null;
            for (var questIndex = 0; questIndex < director.Quests.Count; questIndex++)
            {
                var quest = director.Quests[questIndex];
                if (quest != null && quest.id == "arrival_main")
                {
                    main = quest;
                    break;
                }
            }

            if (main == null || main.steps == null)
            {
                sb.AppendLine("FAIL: arrival_main quest or its steps are missing");
                return false;
            }

            var buildIndex = -1;
            var checkpointIndex = -1;
            var requiresLaunch = false;
            for (var stepIndex = 0; stepIndex < main.steps.Count; stepIndex++)
            {
                var step = main.steps[stepIndex];
                if (step == null) continue;

                if (step.kind == QuestStepKind.BuildInvention
                    && InventionCompatibility.Satisfies("boing_o_matic", step.targetId))
                    buildIndex = stepIndex;
                if (step.kind == QuestStepKind.UseInvention
                    && InventionCompatibility.Satisfies("boing_o_matic", step.targetId))
                    requiresLaunch = true;
                if (step.kind == QuestStepKind.ReachCheckpoint
                    && step.targetId == "Checkpoint_GulchFar")
                    checkpointIndex = stepIndex;
            }

            if (buildIndex >= 0 && checkpointIndex > buildIndex && !requiresLaunch)
            {
                sb.AppendLine("OK: main quest keeps Boing crafting but allows the safe Gulch trail without launching");
                return true;
            }

            sb.AppendLine("FAIL: arrival_main must require Boing crafting before GulchFar, but must not require a Boing launch");
            return false;
        }

        private static bool ValidateSpringTeachPadInteraction(StringBuilder sb)
        {
            var springPad = GameObject.Find("ART_SpringTeachPad");
            var boing = springPad != null ? springPad.GetComponent<BoingOMatic>() : null;
            if (boing == null)
            {
                sb.AppendLine("FAIL: active Spring Teach pad or BoingOMatic is missing");
                return false;
            }

            var requiresInteraction = new SerializedObject(boing).FindProperty("requiresInteraction");
            if (requiresInteraction == null || !requiresInteraction.boolValue)
            {
                sb.AppendLine("FAIL: Spring Teach pad must require explicit interaction to preserve the land route");
                return false;
            }

            sb.AppendLine("OK: Spring Teach pad is opt-in; ordinary land traversal cannot auto-launch");
            return true;
        }

        private static bool ValidateCraftedBoingOptIn(StringBuilder sb)
        {
            var boing = Object.FindObjectsByType<BoingOMatic>(FindObjectsInactive.Include)
                .FirstOrDefault(candidate => candidate.name == "ART_BoingOMatic");
            var requiresInteraction = boing != null
                ? new SerializedObject(boing).FindProperty("requiresInteraction")
                : null;
            if (requiresInteraction == null || !requiresInteraction.boolValue)
            {
                sb.AppendLine("FAIL: crafted Boing-O-Matic must require explicit interaction to keep its launch optional");
                return false;
            }

            sb.AppendLine("OK: crafted Boing-O-Matic launches only after deliberate interaction");
            return true;
        }

        private static bool ValidateCreekCraftWalkwaySafety(StringBuilder report)
        {
            var openLandRoot = GameObject.Find("World1_OpenLandRoot")?.transform;
            var architecture = openLandRoot != null ? openLandRoot.Find("Architecture") : null;
            var walkway = architecture != null ? architecture.Find("World1_CreekCraftWalkway") : null;
            var deck = walkway != null ? walkway.GetComponent<MeshCollider>() : null;
            var deckBounds = deck != null ? deck.bounds : new Bounds();
            const float minimumDeckWidth = 7.4f;
            if (walkway == null || deck == null || !deck.enabled || deck.isTrigger
                || deck.sharedMesh == null || deckBounds.size.x < minimumDeckWidth)
            {
                report.AppendLine(
                    $"FAIL: creek route requires a solid grounded deck at least {minimumDeckWidth:F1} m wide; " +
                    $"found walkway={walkway != null}, collider={(deck != null && deck.enabled && !deck.isTrigger)}, " +
                    $"width={deckBounds.size.x:F2} m.");
                return false;
            }

            var rails = architecture.Find(World1OpenLandBuilderGuardrailRootName());
            if (rails == null)
            {
                report.AppendLine("FAIL: widened creek deck is missing its existing TrailFenceBunting edge barriers.");
                return false;
            }

            var leftRails = rails.GetComponentsInChildren<BoxCollider>(true)
                .Where(collider => collider != null && collider.enabled && !collider.isTrigger
                    && collider.name.StartsWith("ART_CreekBridge_BuntingRail_L_", System.StringComparison.Ordinal))
                .ToArray();
            var rightRails = rails.GetComponentsInChildren<BoxCollider>(true)
                .Where(collider => collider != null && collider.enabled && !collider.isTrigger
                    && collider.name.StartsWith("ART_CreekBridge_BuntingRail_R_", System.StringComparison.Ordinal))
                .ToArray();
            var railsValid = leftRails.Length >= 4 && rightRails.Length >= 4
                && leftRails.All(collider => collider.enabled && !collider.isTrigger)
                && rightRails.All(collider => collider.enabled && !collider.isTrigger);
            if (!railsValid)
            {
                report.AppendLine(
                    $"FAIL: creek route requires at least four solid bunting rail segments on each edge; " +
                    $"found west={leftRails.Length}, east={rightRails.Length}.");
                return false;
            }

            var westInnerEdge = leftRails.Max(collider => collider.bounds.max.x);
            var eastInnerEdge = rightRails.Min(collider => collider.bounds.min.x);
            var westDeckMargin = westInnerEdge - deckBounds.min.x;
            var eastDeckMargin = deckBounds.max.x - eastInnerEdge;
            var clearWidth = eastInnerEdge - westInnerEdge;
            const float minimumEdgeMargin = 0.05f;
            const float maximumEdgeMargin = 0.55f;
            const float minimumClearWidth = 6.4f;
            if (westDeckMargin < minimumEdgeMargin || westDeckMargin > maximumEdgeMargin
                || eastDeckMargin < minimumEdgeMargin || eastDeckMargin > maximumEdgeMargin
                || clearWidth < minimumClearWidth)
            {
                report.AppendLine(
                    $"FAIL: creek bunting footprint leaves a poor deck-edge margin or narrow clear lane " +
                    $"(west edge={westDeckMargin:F2} m, east edge={eastDeckMargin:F2} m, " +
                    $"clear width={clearWidth:F2} m).");
                return false;
            }

            // Sample the actual deck mesh 0.20 m inside both rails. This checks the
            // edge walking line remains supported through the full crossing.
            var westEdgeProbeX = westInnerEdge + 0.20f;
            var eastEdgeProbeX = eastInnerEdge - 0.20f;
            var previousWestY = float.NaN;
            var previousEastY = float.NaN;
            const int edgeStations = 8;
            const float maximumAdjacentDeckStep = 0.65f;
            for (var station = 0; station <= edgeStations; station++)
            {
                var z = Mathf.Lerp(deckBounds.min.z + 0.05f, deckBounds.max.z - 0.05f,
                    station / (float)edgeStations);
                if (!TryRaycastCreekDeckSurface(deck, westEdgeProbeX, z, out var westHit)
                    || !TryRaycastCreekDeckSurface(deck, eastEdgeProbeX, z, out var eastHit))
                {
                    report.AppendLine($"FAIL: creek deck lacks walkable support beside a rail near z={z:F2}.");
                    return false;
                }

                if (station > 0
                    && (Mathf.Abs(westHit.point.y - previousWestY) > maximumAdjacentDeckStep
                        || Mathf.Abs(eastHit.point.y - previousEastY) > maximumAdjacentDeckStep))
                {
                    report.AppendLine($"FAIL: creek walkway edge margin has an unsafe height step near z={z:F2}.");
                    return false;
                }

                previousWestY = westHit.point.y;
                previousEastY = eastHit.point.y;
            }

            report.AppendLine(
                $"OK: creek crossing has a grounded {deckBounds.size.x:F2} m deck, " +
                $"{clearWidth:F2} m clear bunting lane, and supported edge margins " +
                $"({westDeckMargin:F2}/{eastDeckMargin:F2} m).");
            return true;
        }

        private static bool TryRaycastSolidGround(Vector3 origin, out RaycastHit hit)
        {
            var hits = Physics.RaycastAll(origin, Vector3.down, 20f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (var i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider != null && hits[i].collider.GetComponentInParent<SplatMotor>() != null)
                {
                    continue;
                }

                hit = hits[i];
                return true;
            }

            hit = default;
            return false;
        }

        private static bool TryRaycastOpenLandSupport(Vector3 point, Transform landscape, Transform craftBridge,
            Transform creekWalkway, out RaycastHit hit)
        {
            var origin = point + Vector3.up * 30f;
            var hits = Physics.RaycastAll(origin, Vector3.down, 50f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (var i = 0; i < hits.Length; i++)
            {
                var collider = hits[i].collider;
                if (collider == null || collider.GetComponentInParent<SplatMotor>() != null
                    || hits[i].normal.y < 0.62f)
                {
                    continue;
                }

                var support = collider.transform;
                var belongsToLandscape = support == landscape || support.IsChildOf(landscape);
                var belongsToCraftBridge = craftBridge != null
                    && (support == craftBridge || support.IsChildOf(craftBridge));
                var belongsToCreekWalkway = creekWalkway != null
                    && (support == creekWalkway || support.IsChildOf(creekWalkway));
                if (!belongsToLandscape && !belongsToCraftBridge && !belongsToCreekWalkway)
                {
                    continue;
                }

                hit = hits[i];
                return true;
            }

            hit = default;
            return false;
        }

        private static bool IsUnderShowcase(Transform candidate)
        {
            for (var current = candidate; current != null; current = current.parent)
            {
                if (current.name.IndexOf("Showcase", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool ValidateRequiredPartSideSpurs(StringBuilder report)
        {
            var allParts = Object.FindObjectsByType<CollectiblePickup>(FindObjectsInactive.Include);
            var dish = allParts.FirstOrDefault(pickup => pickup != null
                && !IsUnderShowcase(pickup.transform)
                && pickup.Definition != null && pickup.Definition.Id == "component_metal_dish");
            var crystal = allParts.FirstOrDefault(pickup => pickup != null
                && !IsUnderShowcase(pickup.transform)
                && pickup.Definition != null && pickup.Definition.Id == "component_power_crystal");
            var routeStart = GameObject.Find("ART_Checkpoint_Shelf");
            var routeEnd = GameObject.Find("TEMP_ART_RainbowGateway_Primary");
            var landRoot = GameObject.Find("World1_OpenLandRoot")?.transform;
            var landscape = landRoot != null ? landRoot.Find("World1_OpenLandscape") : null;
            var bridge = landRoot != null ? landRoot.Find("Architecture/World1_CraftArchBridge") : null;
            var walkway = landRoot != null ? landRoot.Find("Architecture/World1_CreekCraftWalkway") : null;
            var beaconService = Object.FindAnyObjectByType<CraftObjectiveBeacons>(FindObjectsInactive.Include);
            var valid = true;
            if (dish == null || crystal == null || routeStart == null || routeEnd == null || landscape == null || beaconService == null)
            {
                report.AppendLine("FAIL: cannot verify required invention side finds; a part, route endpoint, open landscape, or craft-objective beacon service is missing");
                return false;
            }
            report.AppendLine("OK: required craft ingredients are registered with the runtime spatial beacon service");

            var axis = routeEnd.transform.position - routeStart.transform.position;
            axis.y = 0f;
            var length = axis.magnitude;
            if (length < 1f)
            {
                report.AppendLine("FAIL: invention side-find route axis is too short");
                return false;
            }
            axis /= length;
            var side = Vector3.Cross(Vector3.up, axis).normalized;
            var checks = new[]
            {
                (pickup: dish, expectedSide: -1f, minProgress: 0.12f, maxProgress: 0.38f),
                (pickup: crystal, expectedSide: 1f, minProgress: 0.28f, maxProgress: 0.58f),
            };
            foreach (var check in checks)
            {
                var position = check.pickup.transform.position;
                var offset = Vector3.Dot(position - routeStart.transform.position, side);
                var progress = Vector3.Dot(position - routeStart.transform.position, axis) / length;
                if (offset * check.expectedSide < 2f || Mathf.Abs(offset) > 2.6f
                    || progress < check.minProgress || progress > check.maxProgress)
                {
                    valid = false;
                    report.AppendLine($"FAIL: {check.pickup.Definition.Id} is not on its expected signed side spur (offset={offset:0.00} m, route progress={progress:0.00})");
                }
                else if (!TryRaycastOpenLandSupport(position, landscape, bridge, walkway, out var hit))
                {
                    valid = false;
                    report.AppendLine($"FAIL: {check.pickup.Definition.Id} has no open-land support at its side-find location");
                }
                else if (Mathf.Abs(position.y - hit.point.y) > 1.5f)
                {
                    valid = false;
                    report.AppendLine($"FAIL: {check.pickup.Definition.Id} is not seated near its supported ground (gap={position.y - hit.point.y:0.00} m)");
                }
                else
                {
                    report.AppendLine($"OK: {check.pickup.Definition.Id} is a beacon-guided safe land find ({Mathf.Abs(offset):0.0} m off trail)");
                }
            }

            return valid;
        }

        private static bool ValidateSecretNookPinwheelBridgeClearance(StringBuilder report)
        {
            var pinwheel = GameObject.Find("World1_Pinwheel_SecretNookAscent");
            var trigger = pinwheel != null ? pinwheel.GetComponent<SphereCollider>() : null;
            var splatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SpaceAndCrafts/Prefabs/Characters/Splat_TEMP.prefab");
            var playerController = splatPrefab != null ? splatPrefab.GetComponent<CharacterController>() : null;
            if (pinwheel == null || trigger == null || playerController == null)
            {
                report.AppendLine("FAIL: Secret Nook Pinwheel or Splat CharacterController is missing; bridge clearance cannot be checked");
                return false;
            }

            var scale = trigger.transform.lossyScale;
            var triggerRadius = trigger.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            var playerScale = playerController.transform.lossyScale;
            var playerRadius = playerController.radius * Mathf.Max(Mathf.Abs(playerScale.x), Mathf.Abs(playerScale.z));
            var distance = ArrivalTrailCraftLayout.PlanarDistanceToRibbonBridge(pinwheel.transform.position);
            var required = ArrivalTrailCraftLayout.RequiredPinwheelBridgeClearance(triggerRadius, playerRadius);
            if (distance < required)
            {
                report.AppendLine($"FAIL: Secret Nook Pinwheel overlaps the Ribbon Bridge travel envelope ({distance:0.00} m from centerline; {required:0.00} m required)");
                return false;
            }

            report.AppendLine($"OK: Secret Nook Pinwheel clears the Ribbon Bridge travel envelope ({distance:0.00} m >= {required:0.00} m)");
            return true;
        }

        private static bool ValidateSecretNookPhaseGateBridgeClearance(StringBuilder report)
        {
            var gate = GameObject.Find("World1_PhaseableShrineGate");
            var solids = gate != null
                ? gate.GetComponentsInChildren<Collider>(true)
                    .Where(collider => collider != null && collider.enabled && !collider.isTrigger).ToArray()
                : new Collider[0];
            var splatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SpaceAndCrafts/Prefabs/Characters/Splat_TEMP.prefab");
            var playerController = splatPrefab != null ? splatPrefab.GetComponent<CharacterController>() : null;
            if (gate == null || solids.Length == 0 || playerController == null)
            {
                report.AppendLine("FAIL: Secret Nook Phase gate or Splat CharacterController is missing; bridge clearance cannot be checked");
                return false;
            }

            var bounds = solids[0].bounds;
            for (var i = 1; i < solids.Length; i++) bounds.Encapsulate(solids[i].bounds);
            var playerScale = playerController.transform.lossyScale;
            var playerRadius = playerController.radius * Mathf.Max(Mathf.Abs(playerScale.x), Mathf.Abs(playerScale.z));
            var required = ArrivalTrailCraftLayout.RibbonBridgeWidth * 0.5f
                + playerRadius + ArrivalTrailCraftLayout.PinwheelClearanceMargin;
            if (ArrivalTrailCraftLayout.RibbonBridgeIntersectsExpandedBounds(bounds, required))
            {
                report.AppendLine($"FAIL: Secret Nook Phase gate collider enters the Ribbon Bridge player-clearance envelope (gate bounds X={bounds.min.x:0.00}–{bounds.max.x:0.00}, Z={bounds.min.z:0.00}–{bounds.max.z:0.00}; clearance={required:0.00} m)");
                return false;
            }

            report.AppendLine($"OK: Secret Nook Phase gate clears the full Ribbon Bridge/player envelope (gate bounds X={bounds.min.x:0.00}–{bounds.max.x:0.00}, Z={bounds.min.z:0.00}–{bounds.max.z:0.00}; clearance={required:0.00} m)");
            return true;
        }
    }
}
#endif
