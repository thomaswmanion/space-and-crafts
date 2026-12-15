#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Text;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>
    /// Read-only development overlay for validating the first-time craft-part route.
    /// It reports the same target and camera-relative sector as ArrivalObjectiveCoach,
    /// alongside world positions and actual Splat support/input telemetry.
    /// </summary>
    internal sealed class ArrivalWayfinderTelemetry : MonoBehaviour
    {
        private static readonly string[] PartIds =
        {
            "component_spring", "component_metal_dish", "component_power_crystal"
        };

        private static ArrivalWayfinderTelemetry _instance;
        private readonly RaycastHit[] _supportHits = new RaycastHit[16];
        private SplatMotor _motor;
        private SplatInputReader _input;
        private ArrivalObjectiveCoach _coach;
        private CameraCollision _cameraCollision;
        private PlatformingCameraRig _cameraRig;
        private Vector3 _feetViewport;
        private Vector3 _torsoViewport;
        private Vector3 _headViewport;
        private CollectiblePickup _target;
        private string _targetId = "none";
        private string _supportName = "none";
        private float _supportGap = float.NaN;
        private float _planarDistance = float.NaN;
        private float _bearingAngle = float.NaN;
        private int _sector;
        private float _nextRefresh;
        private GUIStyle _style;
        private bool _showTelemetry;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (_instance != null)
                return;

            var host = new GameObject("[Dev] Arrival Wayfinder Telemetry");
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<ArrivalWayfinderTelemetry>();
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame)
                _showTelemetry = !_showTelemetry;

            if (!_showTelemetry)
                return;

            if (Time.unscaledTime < _nextRefresh)
                return;

            _nextRefresh = Time.unscaledTime + 0.2f;
            _motor = FindAnyObjectByType<SplatMotor>();
            _input = FindAnyObjectByType<SplatInputReader>();
            _coach = FindAnyObjectByType<ArrivalObjectiveCoach>();
            RefreshTarget();
            RefreshSupport();
            RefreshCamera();
        }

        private void RefreshTarget()
        {
            _target = null;
            _targetId = "none";
            _planarDistance = float.NaN;
            _bearingAngle = float.NaN;
            if (_motor == null)
                return;

            var inventory = FindAnyObjectByType<InventoryComponent>();
            foreach (var id in PartIds)
            {
                var alreadyOwned = false;
                if (inventory != null)
                {
                    foreach (var ownedId in inventory.OwnedIds)
                    {
                        if (ownedId != id)
                            continue;
                        alreadyOwned = true;
                        break;
                    }
                }

                if (alreadyOwned)
                    continue;

                foreach (var pickup in FindObjectsByType<CollectiblePickup>())
                {
                    if (pickup == null || pickup.Definition == null || pickup.Definition.Id != id)
                        continue;

                    _target = pickup;
                    _targetId = id;
                    break;
                }

                break;
            }

            if (_target == null)
                return;

            var delta = _target.transform.position - _motor.transform.position;
            delta.y = 0f;
            _planarDistance = delta.magnitude;
            var camera = Camera.main;
            var forward = camera != null ? camera.transform.forward : _motor.transform.forward;
            forward.y = 0f;
            forward.Normalize();
            if (forward.sqrMagnitude < 0.01f)
            {
                forward = _motor.transform.forward;
                forward.y = 0f;
                forward.Normalize();
            }

            var right = Vector3.Cross(Vector3.up, forward).normalized;
            var direction = delta.sqrMagnitude > 0.01f ? delta.normalized : forward;
            _bearingAngle = Mathf.Atan2(Vector3.Dot(direction, right), Vector3.Dot(direction, forward))
                * Mathf.Rad2Deg;
            _sector = Mathf.RoundToInt(_bearingAngle / 45f);
        }

        private void RefreshSupport()
        {
            _supportName = "none";
            _supportGap = float.NaN;
            if (_motor == null)
                return;

            var origin = _motor.transform.position + Vector3.up * 0.2f;
            var count = Physics.RaycastNonAlloc(origin, Vector3.down, _supportHits, 4f,
                _motor.GroundSupportMask, QueryTriggerInteraction.Ignore);
            var nearest = float.PositiveInfinity;
            for (var i = 0; i < count; i++)
            {
                var hit = _supportHits[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(_motor.transform))
                    continue;
                if (hit.distance >= nearest)
                    continue;
                nearest = hit.distance;
                _supportName = hit.collider.name;
                _supportGap = hit.distance;
            }
        }

        private void RefreshCamera()
        {
            _cameraCollision = FindAnyObjectByType<CameraCollision>();
            _cameraRig = FindAnyObjectByType<PlatformingCameraRig>();
            var camera = Camera.main;
            if (_motor == null || camera == null)
                return;

            var controller = _motor.GetComponent<CharacterController>();
            var bounds = controller != null
                ? controller.bounds
                : new Bounds(_motor.transform.position + Vector3.up * 0.8f, Vector3.one);
            var halfHeight = Mathf.Max(0.2f, bounds.extents.y);
            _feetViewport = camera.WorldToViewportPoint(bounds.center - Vector3.up * halfHeight * 0.8f);
            _torsoViewport = camera.WorldToViewportPoint(bounds.center);
            _headViewport = camera.WorldToViewportPoint(bounds.center + Vector3.up * halfHeight * 0.8f);
        }

        private void OnGUI()
        {
            if (!_showTelemetry || _motor == null)
                return;

            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    richText = false,
                    normal = { textColor = Color.white }
                };
            }

            var text = new StringBuilder(512)
                .AppendLine("ARRIVAL WAYFINDER TELEMETRY  [Development build, F9 toggles]")
                .AppendLine($"HUD: {_coach?.GoalCopyForDiagnostics ?? "(coach unavailable)"}")
                .AppendLine($"Splat: {_motor.transform.position:F2}  grounded={_motor.IsGrounded}  walkableBelow={_motor.WalkableSupportUnderCapsuleForDiagnostics}  vY={_motor.VerticalVelocity:F2}")
                .AppendLine($"Input: {_input?.Move.ToString("F2") ?? "(unavailable)"}  moveWorld={_motor.LastAppliedMoveForDiagnostics:F2}")
                .AppendLine($"Target: {_targetId}  pos={(_target != null ? _target.transform.position.ToString("F2") : "none")}  planar={_planarDistance:F2}m")
                .AppendLine($"Bearing: {_bearingAngle:F1} deg, rounded sector={_sector}  cameraYaw={(Camera.main != null ? Camera.main.transform.eulerAngles.y.ToString("F1") : "fallback")}")
                .AppendLine($"Support ray: {_supportName} at {_supportGap:F2}m")
                .AppendLine($"Camera: arm={_cameraRig?.CameraArmDistanceForDiagnostics:F2}m resolve={_cameraCollision?.LastResolveDesiredDistanceForDiagnostics:F2}->{_cameraCollision?.LastResolveResolvedDistanceForDiagnostics:F2}m resolveBlocker={_cameraCollision?.LastResolveBlockingColliderNameForDiagnostics ?? "none"} finalBlocker={_cameraCollision?.LastFinalBlockingColliderNameForDiagnostics ?? "none"}")
                .AppendLine($"Recovery: alternate={_cameraCollision?.LastAlternateOrbitUsedForDiagnostics} candidate={_cameraCollision?.LastAlternateOrbitCandidateIndexForDiagnostics} reason={_cameraCollision?.LastAlternateOrbitRecoveryReasonForDiagnostics ?? "none"}")
                .Append($"Splat viewport feet={_feetViewport:F2} torso={_torsoViewport:F2} head={_headViewport:F2}");

            var box = new Rect(10, 10, Mathf.Min(Screen.width - 20, 920), 190);
            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(box.x + 8, box.y + 6, box.width - 16, box.height - 10), text.ToString(), _style);
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }
    }
}
#endif
