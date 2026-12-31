#if UNITY_EDITOR
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Steers the production motor through the three Arrival parts in an isolated save.</summary>
    public sealed class ArrivalFirstPartsRouteProbe : MonoBehaviour
    {
        private SplatInputReader _input;

        private IEnumerator Start()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Debug.LogError("[FirstPartsRoute] Refused outside an isolated Arrival session.");
                Destroy(gameObject);
                yield break;
            }

            var motor = FindAnyObjectByType<SplatMotor>();
            var inventory = FindAnyObjectByType<InventoryComponent>();
            var camera = Camera.main;
            _input = motor != null ? motor.GetComponent<SplatInputReader>() : null;
            if (motor == null || inventory == null || camera == null || _input == null)
            {
                Debug.LogError("[FirstPartsRoute] Missing motor, inventory, camera or input.");
                Destroy(gameObject);
                yield break;
            }

            var ids = new[] { "component_spring", "component_metal_dish", "component_power_crystal" };
            foreach (var id in ids)
            {
                if (inventory.Has(id))
                {
                    Debug.LogError("[FirstPartsRoute] Requires a fresh isolated save: " + id);
                    _input.DebugClear();
                    Destroy(gameObject);
                    yield break;
                }

                CollectiblePickup target = null;
                foreach (var pickup in FindObjectsByType<CollectiblePickup>())
                    if (pickup.Definition != null && pickup.Definition.Id == id) { target = pickup; break; }

                if (target == null)
                {
                    Debug.LogError("[FirstPartsRoute] Missing pickup " + id);
                    _input.DebugClear();
                    Destroy(gameObject);
                    yield break;
                }

                var start = motor.transform.position;
                var deadline = Time.unscaledTime + 15f;
                var groundedFrames = 0;
                while (!inventory.Has(id) && Time.unscaledTime < deadline && target != null)
                {
                    var delta = target.transform.position - motor.transform.position;
                    delta.y = 0f;
                    var distance = delta.magnitude;
                    var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    var right = Vector3.Cross(Vector3.up, forward);
                    var direction = distance > 0.01f ? delta / distance : Vector3.zero;
                    var move = new Vector2(Vector3.Dot(direction, right), Vector3.Dot(direction, forward));
                    _input.DebugSetMove(move * Mathf.Clamp01(distance / 1.2f));
                    if (distance < 0.6f) _input.DebugPulseInteract();
                    if (motor.IsGrounded) groundedFrames++;
                    yield return null;
                }

                if (!inventory.Has(id))
                {
                    Debug.LogError("[FirstPartsRoute] FAIL " + id + " at " + motor.transform.position.ToString("F2"));
                    _input.DebugClear();
                    Destroy(gameObject);
                    yield break;
                }
                Debug.Log("[FirstPartsRoute] Collected " + id + " from " + start.ToString("F2")
                    + " to " + motor.transform.position.ToString("F2") + ", grounded frames=" + groundedFrames);
            }

            var interactor = motor.GetComponent<SplatInteractor>();
            var session = FindAnyObjectByType<LevelSession>();
            SpaceAndCrafts.Crafting.BuildSite site = null;
            foreach (var candidate in FindObjectsByType<SpaceAndCrafts.Crafting.BuildSite>())
            {
                var recipe = candidate.GetSelectedRecipe();
                if (recipe != null && SpaceAndCrafts.Crafting.InventionCompatibility.Satisfies(
                    "boing_o_matic", recipe.inventionId)) { site = candidate; break; }
            }
            if (site == null || interactor == null || session == null)
            {
                Debug.LogError("[FirstPartsRoute] FAIL missing workshop, interaction or session.");
                _input.DebugClear();
                Destroy(gameObject);
                yield break;
            }

            var approachDeadline = Time.unscaledTime + 15f;
            while (interactor.CurrentFocus != site && Time.unscaledTime < approachDeadline)
            {
                var delta = Vector3.ProjectOnPlane(site.transform.position - motor.transform.position, Vector3.up);
                var distance = delta.magnitude;
                var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                var right = Vector3.Cross(Vector3.up, forward);
                var direction = distance > 0.01f ? delta / distance : Vector3.zero;
                _input.DebugSetMove(new Vector2(Vector3.Dot(direction, right), Vector3.Dot(direction, forward))
                    * Mathf.Clamp01(distance / 1.5f));
                yield return null;
            }
            if (interactor.CurrentFocus != site)
            {
                Debug.LogError("[FirstPartsRoute] FAIL workshop focus at " + motor.transform.position.ToString("F2")
                    + ", site=" + site.transform.position.ToString("F2"));
                _input.DebugClear();
                Destroy(gameObject);
                yield break;
            }

            _input.DebugSetMove(Vector2.zero);
            _input.DebugPulseInteract();
            var buildDeadline = Time.unscaledTime + 10f;
            var sawFlourish = false;
            while (!session.HasInvention("boing_o_matic") && Time.unscaledTime < buildDeadline)
            {
                if (FindAnyObjectByType<SpaceAndCrafts.VFX.BoingAssemblyFlourish>() != null) sawFlourish = true;
                yield return null;
            }
            if (FindAnyObjectByType<SpaceAndCrafts.VFX.BoingAssemblyFlourish>() != null) sawFlourish = true;
            var built = session.HasInvention("boing_o_matic");
            if (!built || !sawFlourish)
            {
                Debug.LogError("[FirstPartsRoute] FAIL workshop build: built=" + built + ", flourish=" + sawFlourish);
                _input.DebugClear();
                Destroy(gameObject);
                yield break;
            }

            var pad = site.GetComponentInChildren<SpaceAndCrafts.Crafting.BoingOMatic>(true);
            var focusDeadline = Time.unscaledTime + 8f;
            while (pad != null && (!motor.IsGrounded || (interactor.CurrentFocus != pad && interactor.CurrentFocus != site))
                && Time.unscaledTime < focusDeadline)
            {
                _input.DebugSetMove(Vector2.zero);
                yield return null;
            }
            if (pad == null || !motor.IsGrounded || (interactor.CurrentFocus != pad && interactor.CurrentFocus != site))
            {
                Debug.LogError("[FirstPartsRoute] FAIL could not focus grounded crafted pad.");
                _input.DebugClear();
                Destroy(gameObject);
                yield break;
            }

            var launchStart = motor.transform.position;
            var priorLanding = motor.LastLandingSequenceId;
            _input.DebugSetMove(Vector2.zero);
            _input.DebugPulseInteract();
            var landDeadline = Time.unscaledTime + 10f;
            var peakY = launchStart.y;
            var airborneFrames = 0;
            var launchProven = false;
            var warp = false;
            var previous = launchStart;
            while (Time.unscaledTime < landDeadline)
            {
                yield return null;
                var position = motor.transform.position;
                if ((position - previous).magnitude > 2f) warp = true;
                previous = position;
                peakY = Mathf.Max(peakY, position.y);
                launchProven |= motor.WasRecentlyLaunchedByCraftedInvention;
                if (!motor.IsGrounded) airborneFrames++;
                if (airborneFrames > 0 && motor.IsGrounded && motor.LastLandingSequenceId > priorLanding) break;
            }
            var travel = Vector3.ProjectOnPlane(motor.transform.position - launchStart, Vector3.up).magnitude;
            var landed = motor.IsGrounded && motor.LastLandingSequenceId > priorLanding
                && motor.WalkableSupportUnderCapsuleForDiagnostics;
            _input.DebugClear();
            if (launchProven && airborneFrames > 0 && peakY - launchStart.y > 1f && travel > 3f && landed && !warp)
                Debug.Log("[FirstPartsRoute] PASS continuous parts, workshop, Boing launch and supported landing. "
                    + "Travel=" + travel.ToString("F2") + "m, rise=" + (peakY - launchStart.y).ToString("F2")
                    + "m, airFrames=" + airborneFrames + ", landing=" + motor.transform.position.ToString("F2"));
            else
                Debug.LogError("[FirstPartsRoute] FAIL launch: proven=" + launchProven + ", airFrames=" + airborneFrames
                    + ", rise=" + (peakY - launchStart.y).ToString("F2") + ", travel=" + travel.ToString("F2")
                    + ", landed=" + landed + ", warp=" + warp);
            if (launchProven && airborneFrames > 0 && peakY - launchStart.y > 1f && travel > 3f && landed && !warp)
            {
                var quest = FindAnyObjectByType<WorldQuestDirector>();
                var checkpoint = GameObject.Find("ART_Checkpoint_GulchFar");
                if (quest == null || checkpoint == null)
                {
                    Debug.LogError("[FirstPartsRoute] FAIL missing Gulch checkpoint or quest.");
                    Destroy(gameObject);
                    yield break;
                }

                var destination = checkpoint.transform.position;
                destination.x = -1.2f;
                var routeDeadline = Time.unscaledTime + 16f;
                var lastPosition = motor.transform.position;
                var routeWarp = false;
                var groundedSamples = 0;
                while (!quest.HasReachedCheckpoint("Checkpoint_GulchFar") && Time.unscaledTime < routeDeadline)
                {
                    var delta = Vector3.ProjectOnPlane(destination - motor.transform.position, Vector3.up);
                    var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    var right = Vector3.Cross(Vector3.up, forward);
                    var direction = delta.sqrMagnitude > 0.01f ? delta.normalized : Vector3.zero;
                    _input.DebugSetMove(new Vector2(Vector3.Dot(direction, right), Vector3.Dot(direction, forward))
                        * Mathf.Clamp01(delta.magnitude / 1.2f));
                    yield return null;
                    var position = motor.transform.position;
                    routeWarp |= Vector3.Distance(position, lastPosition) > 2f;
                    lastPosition = position;
                    if (motor.IsGrounded && motor.WalkableSupportUnderCapsuleForDiagnostics) groundedSamples++;
                }
                _input.DebugClear();
                if (quest.HasReachedCheckpoint("Checkpoint_GulchFar") && !routeWarp && groundedSamples > 0)
                    Debug.Log("[FirstPartsRoute] PASS post-launch land route earned GulchFar; groundedSamples=" + groundedSamples
                        + ", position=" + motor.transform.position.ToString("F2"));
                else
                    Debug.LogError("[FirstPartsRoute] FAIL post-launch Gulch route: checkpoint="
                        + quest.HasReachedCheckpoint("Checkpoint_GulchFar") + ", warp=" + routeWarp
                        + ", groundedSamples=" + groundedSamples + ", position=" + motor.transform.position.ToString("F2"));
            }
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_input != null) _input.DebugClear();
        }
    }
}
#endif
