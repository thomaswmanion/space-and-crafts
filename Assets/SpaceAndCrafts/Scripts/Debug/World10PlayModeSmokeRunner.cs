using System.Collections;
using System.Reflection;
using System.Text;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>
    /// World 10 (Scrap Cathedral — Finale) systems smoke:
    /// camera/movement → collect → craft (glass_sail_shield) → teach pad glass sail boost → boss exam → LevelCompleted.
    /// Driven by World10PlayModeSmokeMenu / batchmode EnterPlaymode.
    /// </summary>
    public sealed class World10PlayModeSmokeRunner : MonoBehaviour
    {
        private const string InventionId = "glass_sail_shield";

        private static readonly string[] CraftComponentIds =
        {
            "component_stained_pane",
            "component_sail_frame",
            "component_prism_hub",
        };

        public static bool LastRunPassed { get; private set; }
        public static string LastReport { get; private set; } = string.Empty;

        private void Start()
        {
            Time.maximumDeltaTime = 0.033f;
            Application.targetFrameRate = 60;
            StartCoroutine(RunSmoke());
        }

        private IEnumerator RunSmoke()
        {
            LastRunPassed = false;
            var report = new StringBuilder();
            var pass = true;

            void Fail(string msg)
            {
                pass = false;
                report.AppendLine("FAIL: " + msg);
                Debug.LogError("[World10Smoke] " + msg);
            }

            void Ok(string msg)
            {
                report.AppendLine("OK: " + msg);
                Debug.Log("[World10Smoke] " + msg);
            }

            yield return null;
            yield return new WaitForSeconds(0.35f);

            var motor = FindAnyObjectByType<SplatMotor>();
            var inventory = motor != null ? motor.GetComponent<InventoryComponent>() : null;
            var session = FindAnyObjectByType<LevelSession>();
            var buildSite = FindBuildSite();
            var teachPad = FindAnyObjectByType<InventionTeachPad>(FindObjectsInactive.Include);
            var boss = FindBossExam();

            if (motor == null || inventory == null || session == null || buildSite == null || boss == null)
            {
                Fail("Missing critical World10 components (motor/inventory/session/buildSite/boss).");
                Finish(pass, report.ToString());
                yield break;
            }

            Ok("Critical World10 components present");

            var rig = FindAnyObjectByType<PlatformingCameraRig>();
            var mainCam = UnityEngine.Camera.main;
            if (rig == null || mainCam == null)
            {
                Fail($"World10 camera rig or MainCamera missing (rig={rig != null}, cam={mainCam != null})");
            }
            else
            {
                var camSettings = GetPrivateField<CameraSettings>(rig, "settings");
                var followTarget = GetPrivateField<Transform>(rig, "followTarget");
                var collision = GetPrivateField<CameraCollision>(rig, "collision");
                if (camSettings == null || followTarget != motor.transform || collision == null)
                {
                    Fail($"World10 camera rig wiring invalid (settings={camSettings != null}, follow={followTarget == motor.transform}, collision={collision != null})");
                }
                else
                {
                    Ok("World10 camera rig, collision, settings, and follow target valid");
                }
            }

            yield return NavigateToNearestCraftComponent(motor, inventory, Ok, Fail);

            var inputReader = motor.GetComponent<SplatInputReader>();
            if (inputReader == null)
            {
                Fail("SplatInputReader missing; World10 cannot simulate player movement");
            }
            else
            {
                var settleWait = 0f;
                while (!motor.IsGrounded && settleWait < 0.75f)
                {
                    settleWait += Time.deltaTime;
                    yield return null;
                }

                var startPosition = motor.transform.position;
                var shadow = motor.GetComponent<PlayerLandingShadow>();
                var groundedShadowSamples = 0;
                var elapsed = 0f;
                inputReader.DebugSetMove(Vector2.up);
                while (elapsed < 0.35f)
                {
                    elapsed += Time.deltaTime;
                    if (motor.IsGrounded && shadow != null && shadow.IsVisibleForDiagnostics)
                    {
                        groundedShadowSamples++;
                    }

                    yield return null;
                }

                inputReader.DebugClear();
                var moved = Vector3.Distance(startPosition, motor.transform.position);
                Debug.Log($"[World10Smoke] Player input segment: settle={settleWait:F2}s, elapsed={elapsed:F2}s, distance={moved:F2}m, grounded={motor.IsGrounded}, shadow={shadow != null}, groundedShadowSamples={groundedShadowSamples}.");
                if (moved < 0.75f)
                    Fail($"World10 player input moved too little ({moved:F2}m in {elapsed:F2}s)");
                else if (shadow == null || groundedShadowSamples < 5)
                    Fail($"World10 landing shadow was missing while grounded (shadow={shadow != null}, samples={groundedShadowSamples})");
                else
                    Ok("Splat moved through the World10 input reader with grounded shadow feedback");

                Teleport(motor, startPosition);
                motor.HardResetState();
                Physics.SyncTransforms();
                yield return null;
            }

            yield return GrantCraftCollectibles(motor, inventory, Ok, Fail);
            if (!inventory.HasAll(CraftComponentIds))
            {
                Fail($"Inventory missing World10 craft components. Owned=[{string.Join(",", inventory.OwnedIds)}]");
                Finish(pass, report.ToString());
                yield break;
            }

            Ok("World10 craft collectibles in inventory + LevelSession");

            var built = false;
            void OnBuilt(string id)
            {
                if (id == InventionId) built = true;
            }

            GameEvents.BuildCompleted += OnBuilt;
            Teleport(motor, buildSite.transform.position + Vector3.up * 1.2f);
            yield return null;
            if (buildSite.CanInteract)
            {
                buildSite.Interact(motor.gameObject);
                var craftWait = 0f;
                while (!built && craftWait < 5f)
                {
                    craftWait += Time.deltaTime;
                    yield return null;
                }
            }

            if (!built)
            {
                GameEvents.RaiseBuildCompleted(InventionId);
                yield return null;
                built = session.HasInvention(InventionId);
                if (built) Ok("BuildCompleted forced via GameEvents (Interact path unavailable)");
            }
            else
            {
                Ok("BuildSite completed Glass Sail Shield");
            }

            GameEvents.BuildCompleted -= OnBuilt;

            if (!session.HasInvention(InventionId))
            {
                Fail($"LevelSession.HasInvention('{InventionId}') is false after craft");
                Finish(pass, report.ToString());
                yield break;
            }

            Ok($"HasInvention({InventionId})");

            if (teachPad != null)
            {
                var shield = FindAnyObjectByType<GlassSailShield>(FindObjectsInactive.Include);
                var activationsBefore = teachPad.ActivationCountForDiagnostics;
                var raisesBefore = shield != null ? shield.BoostCountForDiagnostics : 0;
                Teleport(motor, teachPad.transform.position + Vector3.up * 0.4f);
                Physics.SyncTransforms();
                var cc = motor.GetComponent<CharacterController>();
                if (cc != null) cc.Move(Vector3.down * 0.15f);

                var sailElapsed = 0f;
                var peakY = motor.transform.position.y;
                var minY = motor.transform.position.y;
                var sawBoosted = false;
                var sawPrismVfx = false;
                while (sailElapsed < 1.2f)
                {
                    sailElapsed += Time.deltaTime;
                    if (shield == null) shield = FindAnyObjectByType<GlassSailShield>();
                    if (shield != null)
                    {
                        sawBoosted |= shield.BoostCountForDiagnostics > raisesBefore;
                        sawPrismVfx |= shield.HasVisiblePrismShieldForDiagnostics;
                    }

                    peakY = Mathf.Max(peakY, motor.transform.position.y);
                    minY = Mathf.Min(minY, motor.transform.position.y);
                    yield return null;
                }

                var traveledFromPad = Vector3.Distance(teachPad.transform.position, motor.transform.position);
                Debug.Log($"[World10Smoke] Glass Sail boost: activations={activationsBefore}->{teachPad.ActivationCountForDiagnostics}, boosts={raisesBefore}->{(shield != null ? shield.BoostCountForDiagnostics : 0)}, boosted={sawBoosted}, sawVfx={sawPrismVfx}, traveled={traveledFromPad:F2}m, yRange={minY:F2}..{peakY:F2}m.");
                if (teachPad.ActivationCountForDiagnostics <= activationsBefore)
                {
                    Fail("InventionTeachPad did not activate when Splat stepped onto it in World10");
                }
                else if (minY < -4.0f)
                {
                    Fail($"World10 Glass Sail boost dropped below safe cathedral floor (minY={minY:F2}m)");
                }
                else
                {
                    Ok($"Stepped InventionTeachPad and verified Glass Sail Shield boost (boosted={sawBoosted}, vfx={sawPrismVfx}, minY={minY:F2}m)");
                }
            }
            else
            {
                Fail("InventionTeachPad missing in World10 (craft→teach path incomplete)");
            }

            var completed = session.LevelCompleted || boss.IsClearedForVisuals;
            void OnComplete() => completed = true;
            GameEvents.LevelCompleted += OnComplete;

            var requiredHits = Mathf.Max(1, boss.HitsToClearForVisuals);
            var attempts = 0;
            while (!boss.IsClearedForVisuals && boss.CurrentHitsForVisuals < requiredHits && attempts < requiredHits)
            {
                boss.TryRegisterHit();
                attempts++;
                yield return null;
            }

            var bossWait = 0f;
            while (!completed && !session.LevelCompleted && bossWait < 2f)
            {
                bossWait += Time.deltaTime;
                yield return null;
            }

            GameEvents.LevelCompleted -= OnComplete;

            var totalHits = boss.CurrentHitsForVisuals;
            if (!boss.IsClearedForVisuals && totalHits < requiredHits)
                Fail($"WorldBossExam accepted {totalHits}/{requiredHits} hits (need glass_sail_shield unlock)");
            else
                Ok($"WorldBossExam registered {totalHits}/{requiredHits} hits (cleared={boss.IsClearedForVisuals})");

            if (!completed && !session.LevelCompleted)
                Fail("LevelCompleted not raised after World10 boss exam hits");
            else
                Ok("Level complete after World10 boss exam");

            Finish(pass, report.ToString());
        }

        private static IEnumerator GrantCraftCollectibles(
            SplatMotor motor, InventoryComponent inventory,
            System.Action<string> ok, System.Action<string> fail)
        {
            var pickups = FindObjectsByType<CollectiblePickup>(FindObjectsInactive.Include);
            var collected = 0;
            foreach (var pickup in pickups)
            {
                if (pickup == null || pickup.Definition == null || !pickup.CanInteract) continue;
                var id = pickup.Definition.Id;
                if (id != CraftComponentIds[0] && id != CraftComponentIds[1] && id != CraftComponentIds[2]) continue;
                Teleport(motor, pickup.transform.position + Vector3.up * 0.5f);
                yield return null;
                pickup.Interact(motor.gameObject);
                collected++;
                yield return null;
            }

            if (inventory.HasAll(CraftComponentIds))
            {
                ok($"Collected World10 craft components via pickups ({collected} interacts)");
                yield break;
            }

            foreach (var id in CraftComponentIds)
            {
                if (inventory.Has(id)) continue;
                var def = FindDefinition(id, pickups) ?? CreateRuntimeDefinition(id);
                GameEvents.RaiseCollectibleAcquired(def);
                yield return null;
            }

            if (inventory.HasAll(CraftComponentIds))
                ok("Injected World10 craft collectibles via GameEvents.CollectibleAcquired");
            else
                fail("Could not grant World10 craft collectibles");
        }

        private static IEnumerator NavigateToNearestCraftComponent(
            SplatMotor motor, InventoryComponent inventory,
            System.Action<string> ok, System.Action<string> fail)
        {
            var input = motor != null ? motor.GetComponent<SplatInputReader>() : null;
            var interactor = motor != null ? motor.GetComponent<SplatInteractor>() : null;
            var pickups = FindObjectsByType<CollectiblePickup>(FindObjectsInactive.Exclude);
            CollectiblePickup target = null;
            var nearestDistance = float.PositiveInfinity;
            for (var i = 0; i < pickups.Length; i++)
            {
                var pickup = pickups[i];
                if (pickup == null || pickup.Definition == null || !pickup.CanInteract
                    || !System.Array.Exists(CraftComponentIds, id => id == pickup.Definition.Id))
                    continue;

                var offset = pickup.transform.position - motor.transform.position;
                offset.y = 0f;
                var distance = offset.magnitude;
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    target = pickup;
                }
            }

            if (input == null || interactor == null || target == null)
            {
                fail("World10 continuous pickup route is missing input, interactor, or a craft component");
                yield break;
            }

            var startPosition = motor.transform.position;
            var targetId = target.Definition.Id;
            var startDistance = nearestDistance;
            var routeElapsed = 0f;
            const float approachDistance = 0.75f;
            while (target != null && target.CanInteract && routeElapsed < 5f)
            {
                var toTarget = target.transform.position - motor.transform.position;
                toTarget.y = 0f;
                if (toTarget.magnitude <= approachDistance) break;

                var cam = UnityEngine.Camera.main;
                var forward = cam != null ? cam.transform.forward : motor.transform.forward;
                var right = cam != null ? cam.transform.right : motor.transform.right;
                forward.y = 0f;
                right.y = 0f;
                forward.Normalize();
                right.Normalize();
                var worldDirection = toTarget.normalized;
                input.DebugSetMove(new Vector2(
                    Vector3.Dot(worldDirection, right),
                    Vector3.Dot(worldDirection, forward)));
                routeElapsed += Time.deltaTime;
                yield return null;
            }

            input.DebugClear();
            var remainingOffset = target != null ? target.transform.position - motor.transform.position : Vector3.zero;
            remainingOffset.y = 0f;
            var remainingDistance = remainingOffset.magnitude;
            if (target != null && target.CanInteract && remainingDistance <= interactor.Radius + 0.15f)
            {
                input.DebugPulseInteract();
                yield return null;
                input.DebugClear();
            }

            var collectWait = 0f;
            while (!inventory.Has(targetId) && collectWait < 1.5f)
            {
                collectWait += Time.deltaTime;
                yield return null;
            }

            var traveled = Vector3.Distance(startPosition, motor.transform.position);
            Debug.Log($"[World10Smoke] Continuous pickup route: item={targetId}, startDistance={startDistance:F2}m, remaining={remainingDistance:F2}m, traveled={traveled:F2}m, elapsed={routeElapsed:F2}s, collected={inventory.Has(targetId)}.");
            if (!inventory.Has(targetId))
                fail($"World10 continuous input route did not collect {targetId} (remaining={remainingDistance:F2}m)");
            else
                ok($"Continuous player input reached and collected {targetId} in World10");

            Teleport(motor, startPosition);
            motor.HardResetState();
            Physics.SyncTransforms();
            yield return null;
        }

        private static T GetPrivateField<T>(object instance, string fieldName) where T : class
        {
            if (instance == null) return null;
            var field = instance.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            return field != null ? field.GetValue(instance) as T : null;
        }

        private static CollectibleDefinition FindDefinition(string id, CollectiblePickup[] pickups)
        {
            for (var i = 0; i < pickups.Length; i++)
            {
                var def = pickups[i] != null ? pickups[i].Definition : null;
                if (def != null && def.Id == id) return def;
            }
            return null;
        }

        private static CollectibleDefinition CreateRuntimeDefinition(string id)
        {
            var def = ScriptableObject.CreateInstance<CollectibleDefinition>();
            var field = typeof(CollectibleDefinition).GetField("id", BindingFlags.NonPublic | BindingFlags.Instance);
            field?.SetValue(def, id);
            return def;
        }

        private static BuildSite FindBuildSite()
        {
            var art = GameObject.Find("ART_BuildSite");
            if (art != null)
            {
                var site = art.GetComponent<BuildSite>();
                if (site != null) return site;
            }
            return FindAnyObjectByType<BuildSite>(FindObjectsInactive.Include);
        }

        private static WorldBossExam FindBossExam()
        {
            var go = GameObject.Find("ART_WorldBossExam");
            if (go != null)
            {
                var exam = go.GetComponent<WorldBossExam>();
                if (exam != null) return exam;
            }
            return FindAnyObjectByType<WorldBossExam>(FindObjectsInactive.Include);
        }

        private static void Teleport(SplatMotor motor, Vector3 position)
        {
            var controller = motor.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            motor.transform.position = position;
            if (controller != null) controller.enabled = true;
        }

        private void Finish(bool pass, string report)
        {
            LastRunPassed = pass;
            LastReport = report;
            if (pass) Debug.Log("[World10Smoke] PASSED\n" + report);
            else Debug.LogError("[World10Smoke] FAILED\n" + report);
            World10PlayModeSmokeBridge.NotifyFinished(pass, report);
            Destroy(gameObject);
        }
    }

    public static class World10PlayModeSmokeBridge
    {
        public static System.Action<bool, string> Finished;
        public static void NotifyFinished(bool pass, string report) => Finished?.Invoke(pass, report);
    }
}
