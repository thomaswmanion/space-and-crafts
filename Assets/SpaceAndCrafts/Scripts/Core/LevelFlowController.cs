using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;

namespace SpaceAndCrafts.Core
{
    /// <summary>
    /// Scene-level restart / complete glue. Not a god GameManager.
    /// </summary>
    public sealed class LevelFlowController : MonoBehaviour
    {
        [SerializeField] private string workshopSceneName = "WorkshopHub";
        [SerializeField] private string rainbowKingdomSceneName = "RainbowWorld_Arrival";
        [SerializeField] private float returnToHubDelay = 7.1f;

        private bool _returning;
        private static bool _pendingHubReturn;
        private static bool _hubLoadRequested;
        public static bool LastHubReturnPlacedForDiagnostics { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetReturnState()
        {
            _pendingHubReturn = false;
            _hubLoadRequested = false;
            LastHubReturnPlacedForDiagnostics = false;
        }

        private System.Collections.IEnumerator Start()
        {
            if (!_pendingHubReturn || SceneManager.GetActiveScene().name != rainbowKingdomSceneName)
                yield break;
            _pendingHubReturn = false;
            _hubLoadRequested = false;
            // Let the player and respawn components restore their scene state first.
            yield return null;
            LastHubReturnPlacedForDiagnostics = PlacePlayerNearHubRoutes();
        }

        private static bool PlacePlayerNearHubRoutes()
        {
            var board = FindAnyObjectByType<RainbowHubRouteBoard>();
            var motor = FindAnyObjectByType<SplatMotor>();
            if (board == null || motor == null) return false;
            var controller = motor.GetComponent<CharacterController>();
            if (controller == null) return false;
            var forward = Vector3.ProjectOnPlane(board.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .5f) forward = Vector3.back;
            var scale = motor.transform.lossyScale;
            float radius = controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float height = Mathf.Max(radius * 2f, controller.height * Mathf.Abs(scale.y));
            float bottom = (controller.center.y - controller.height * .5f) * scale.y;
            for (int ring = 0; ring < 3; ring++)
            for (int direction = 0; direction < 8; direction++)
            {
                var offset = Quaternion.Euler(0, direction * 45f, 0) * forward * (2.8f + ring * 1.3f);
                var point = board.transform.position + offset;
                var hits = Physics.RaycastAll(point + Vector3.up * 5f, Vector3.down, 12f,
                    motor.GroundSupportMask, QueryTriggerInteraction.Ignore);
                RaycastHit support = default;
                float nearest = float.PositiveInfinity;
                foreach (var hit in hits)
                {
                    if (hit.collider == null || hit.collider.transform.IsChildOf(motor.transform)
                        || hit.normal.y < .7f || hit.distance >= nearest
                        || Mathf.Abs(hit.point.y - board.transform.position.y) > 4f) continue;
                    nearest = hit.distance;
                    support = hit;
                }
                if (float.IsPositiveInfinity(nearest)) continue;
                point.y = support.point.y - bottom + controller.skinWidth;
                var facing = Vector3.ProjectOnPlane(board.transform.position - point, Vector3.up).normalized;
                if (facing.sqrMagnitude < .5f) continue;
                var rotation = Quaternion.LookRotation(facing, Vector3.up);
                var center = point + rotation * Vector3.Scale(controller.center, scale);
                var up = Vector3.up * Mathf.Max(0f, height * .5f - radius);
                var overlaps = Physics.OverlapCapsule(center - up, center + up, radius * .92f,
                    ~0, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                foreach (var collider in overlaps)
                {
                    if (collider == support.collider || collider.transform.IsChildOf(motor.transform)) continue;
                    blocked = true;
                    break;
                }
                if (blocked) continue;
                controller.enabled = false;
                motor.transform.SetPositionAndRotation(point, rotation);
                controller.enabled = true;
                motor.HardResetState();
                var respawn = motor.GetComponent<PlayerRespawn>();
                if (respawn != null) respawn.SetCheckpoint(point, rotation);
                var camera = FindAnyObjectByType<PlatformingCameraRig>();
                if (camera != null) camera.RecenterBehindPlayer();
                Physics.SyncTransforms();
                return true;
            }
            return false;
        }

        private void OnEnable()
        {
            GameEvents.LevelRestartRequested += ReloadActiveScene;
            GameEvents.LevelCompleted += HandleLevelCompleted;
            ProgressSaveBridge.Ensure();
        }

        private void OnDisable()
        {
            GameEvents.LevelRestartRequested -= ReloadActiveScene;
            GameEvents.LevelCompleted -= HandleLevelCompleted;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
            {
                GameEvents.RaiseLevelRestartRequested();
            }
        }

        private void ReloadActiveScene()
        {
            var scene = SceneManager.GetActiveScene();
            PlayerProgressSave.BeginFreshSession();
            SceneManager.LoadScene(scene.name);
        }

        private void HandleLevelCompleted()
        {
            if (string.Equals(SceneManager.GetActiveScene().name, rainbowKingdomSceneName,
                    System.StringComparison.Ordinal))
            {
                // The first kingdom is also the game's space crossroads. Its
                // finale opens the destinations here, so keep the player in
                // the world instead of sending them back to the Workshop menu.
                _returning = true;
                Debug.Log("[Space & Crafts] Rainbow Kingdom complete — the opened crossroads remain available.");
                return;
            }

            Debug.Log("[Space & Crafts] Kingdom complete — returning to the Rainbow Kingdom crossroads.");
            if (_returning)
            {
                return;
            }

            _returning = true;
            Invoke(nameof(ReturnToRainbowHub), Mathf.Max(0.5f, returnToHubDelay));
        }

        private void ReturnToRainbowHub()
        {
            if (Application.CanStreamedLevelBeLoaded(rainbowKingdomSceneName))
            {
                LastHubReturnPlacedForDiagnostics = false;
                _pendingHubReturn = true;
                SceneManager.LoadScene(rainbowKingdomSceneName);
                return;
            }

            // Keep a menu fallback for a build that accidentally omits the hub.
            if (Application.CanStreamedLevelBeLoaded(workshopSceneName))
            {
                SceneManager.LoadScene(workshopSceneName);
                return;
            }

            if (Application.CanStreamedLevelBeLoaded("HomeMenu"))
            {
                SceneManager.LoadScene("HomeMenu");
            }
        }

        /// <summary>Return from a kingdom through the pause menu, preserving progress.</summary>
        public static bool TryReturnFromPause()
        {
            const string hub = "RainbowWorld_Arrival";
            if (_hubLoadRequested || SceneManager.GetActiveScene().name == hub
                || !PlayerProgressSave.HasCompletedWorld(hub)
                || !Application.CanStreamedLevelBeLoaded(hub)) return false;
            if (!PlayerProgressSave.Save()) return false;
            _hubLoadRequested = true;
            _pendingHubReturn = true;
            SceneManager.LoadSceneAsync(hub);
            PlayerProgressSave.RecordWorldStart(hub);
            return true;
        }
    }
}
