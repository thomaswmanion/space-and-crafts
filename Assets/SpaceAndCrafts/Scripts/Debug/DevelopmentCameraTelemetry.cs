#if DEVELOPMENT_BUILD
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>
    /// Temporary, development-build-only readout for camera and safe-route captures.
    /// F8 toggles it. The type is omitted entirely from release builds.
    /// </summary>
    internal sealed class DevelopmentCameraTelemetry : MonoBehaviour
    {
        private static DevelopmentCameraTelemetry _instance;

        private SplatMotor _motor;
        private PlatformingCameraRig _cameraRig;
        private CameraCollision _cameraCollision;
        private Camera _camera;
        private float _nextRefresh;
        private bool _visible;
        private string _support = "none";
        private string _leftSupport = "none";
        private string _rightSupport = "none";
        private float _supportGap = float.PositiveInfinity;
        private float _leftSupportGap = float.PositiveInfinity;
        private float _rightSupportGap = float.PositiveInfinity;
        private Vector3 _viewport;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (_instance != null)
                return;

            var host = new GameObject("[Development] Camera and Route Telemetry");
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<DevelopmentCameraTelemetry>();
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame)
                _visible = !_visible;

            if (Time.unscaledTime < _nextRefresh)
                return;

            _nextRefresh = Time.unscaledTime + 0.12f;
            _motor = FindAnyObjectByType<SplatMotor>();
            _cameraRig = FindAnyObjectByType<PlatformingCameraRig>();
            _cameraCollision = FindAnyObjectByType<CameraCollision>();
            _camera = Camera.main;
            RefreshSupport();
            RefreshViewport();
        }

        private void RefreshSupport()
        {
            _support = "none";
            _leftSupport = "none";
            _rightSupport = "none";
            _supportGap = float.PositiveInfinity;
            _leftSupportGap = float.PositiveInfinity;
            _rightSupportGap = float.PositiveInfinity;
            if (_motor == null)
                return;

            var origin = _motor.transform.position + Vector3.up * 0.2f;
            var forward = _motor.transform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            ProbeSupport(origin, Vector3.zero, out _support, out _supportGap);
            ProbeSupport(origin, -right * 0.55f, out _leftSupport, out _leftSupportGap);
            ProbeSupport(origin, right * 0.55f, out _rightSupport, out _rightSupportGap);
        }

        private void ProbeSupport(Vector3 origin, Vector3 offset, out string colliderName, out float gap)
        {
            if (Physics.Raycast(origin + offset, Vector3.down, out var hit, 5f,
                    _motor.GroundSupportMask, QueryTriggerInteraction.Ignore))
            {
                colliderName = hit.collider != null ? hit.collider.name : "none";
                gap = hit.distance;
                return;
            }

            colliderName = "NO WALKABLE HIT";
            gap = float.PositiveInfinity;
        }

        private void RefreshViewport()
        {
            _viewport = Vector3.zero;
            if (_motor == null || _camera == null)
                return;

            _viewport = _camera.WorldToViewportPoint(_motor.transform.position + Vector3.up * 0.65f);
        }

        private void OnGUI()
        {
            if (!_visible)
                return;

            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                wordWrap = true,
                richText = false,
                normal = { textColor = Color.white }
            };
            var rect = new Rect(12f, 136f, Mathf.Min(575f, Screen.width - 24f), 252f);
            GUI.Box(rect, "DEVELOPMENT CAMERA / SAFE-ROUTE TELEMETRY  (F8 hides)");
            GUILayout.BeginArea(new Rect(rect.x + 10f, rect.y + 26f, rect.width - 20f, rect.height - 32f));

            if (_motor == null)
            {
                GUILayout.Label("Waiting for SplatMotor...", style);
                GUILayout.EndArea();
                return;
            }

            GUILayout.Label($"Splat pos {_motor.transform.position:F2} | grounded={_motor.IsGrounded} | vy={_motor.VerticalVelocity:F2} | slope={_motor.GroundSlopeAngle:F1} | stomp={_motor.IsGroundPounding}", style);
            GUILayout.Label($"Support center={_support} ({FormatGap(_supportGap)}m) | left={_leftSupport} ({FormatGap(_leftSupportGap)}m) | right={_rightSupport} ({FormatGap(_rightSupportGap)}m)", style);
            GUILayout.Label($"Splat viewport={_viewport:F2} | camera pos={(_camera != null ? _camera.transform.position : Vector3.zero):F2}", style);

            if (_cameraRig != null)
                GUILayout.Label($"Rig yaw={_cameraRig.YawForDiagnostics:F1} pitch={_cameraRig.PitchForDiagnostics:F1} arm={_cameraRig.CameraArmDistanceForDiagnostics:F2} desired={_cameraRig.OrbitDistanceForDiagnostics:F2}", style);

            if (_cameraCollision != null)
            {
                GUILayout.Label($"Resolve blocker={_cameraCollision.LastResolveBlockingColliderNameForDiagnostics} at {_cameraCollision.LastResolveBlockingPointForDiagnostics:F2}; arm {_cameraCollision.LastResolveDesiredDistanceForDiagnostics:F2}->{_cameraCollision.LastResolveResolvedDistanceForDiagnostics:F2}", style);
                GUILayout.Label($"Final blocker={_cameraCollision.LastFinalBlockingColliderNameForDiagnostics} at {_cameraCollision.LastFinalBlockingPointForDiagnostics:F2}; arm {_cameraCollision.LastFinalDesiredDistanceForDiagnostics:F2}->{_cameraCollision.LastFinalResolvedDistanceForDiagnostics:F2}", style);
                GUILayout.Label($"Alternate orbit tried={_cameraCollision.LastAlternateOrbitAttemptedForDiagnostics} used={_cameraCollision.LastAlternateOrbitUsedForDiagnostics} reason={_cameraCollision.LastAlternateOrbitRecoveryReasonForDiagnostics} blocker={_cameraCollision.LastAlternateOrbitBlockerNameForDiagnostics}", style);
            }

            GUILayout.EndArea();
        }

        private static string FormatGap(float value)
        {
            return float.IsPositiveInfinity(value) ? "none" : value.ToString("F2");
        }
    }
}
#endif
