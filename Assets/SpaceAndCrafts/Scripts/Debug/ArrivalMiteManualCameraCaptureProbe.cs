#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Text;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>Captures Splat and the nearest Scrap Mite through the actual follow camera.</summary>
    public sealed class ArrivalMiteManualCameraCaptureProbe : MonoBehaviour
    {
        private const string CaptureDirectory = "Logs/MiteCameraCaptures";
        private SplatMotor _motor;
        private CharacterController _controller;
        private Camera _camera;
        private PlatformingCameraRig _rig;
        private CameraCollision _collision;
        private int _captureIndex;

        private void Start()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Debug.LogError("[MiteManualCameraCapture] Refused: use the isolated Arrival preview.");
                Destroy(this);
                return;
            }

            _motor = FindAnyObjectByType<SplatMotor>();
            _controller = _motor != null ? _motor.GetComponent<CharacterController>() : null;
            _camera = Camera.main;
            _rig = FindAnyObjectByType<PlatformingCameraRig>();
            _collision = FindAnyObjectByType<CameraCollision>();
            if (_motor == null || _controller == null || _camera == null || _rig == null || _collision == null)
            {
                Debug.LogError("[MiteManualCameraCapture] Missing required objects: "
                    + $"Splat={_motor != null}, controller={_controller != null}, camera={_camera != null}, "
                    + $"rig={_rig != null}, collision={_collision != null}.");
                Destroy(this);
                return;
            }

            Debug.Log("[MiteManualCameraCapture] Ready. Reach the Mite encounter and press F9 to capture "
                + "the current follow-camera frame and diagnostics.");
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame)
                CaptureCurrentView();
        }

        private void CaptureCurrentView()
        {
            if (_motor == null || _controller == null || _camera == null || _rig == null || _collision == null)
            {
                Debug.LogError("[MiteManualCameraCapture] A required gameplay object disappeared.");
                return;
            }

            var mite = FindObjectsByType<ScrapMite>()
                .Where(candidate => candidate != null && candidate.isActiveAndEnabled)
                .OrderBy(candidate => Vector3.Distance(_motor.transform.position, candidate.transform.position))
                .FirstOrDefault();
            var splatBounds = _controller.bounds;
            var splatViewport = GetViewportBounds(splatBounds);
            var miteBounds = mite != null ? GetRendererBounds(mite.transform) : new Bounds();
            var miteViewport = mite != null ? GetViewportBounds(miteBounds).ToString() : "none";
            var miteDistance = mite != null
                ? Vector3.Distance(_motor.transform.position, mite.transform.position)
                : float.PositiveInfinity;
            var proxy = mite != null ? FindFadeProxy(mite) : null;
            var fadeTarget = proxy != null ? proxy.GetComponentInParent<CameraOcclusionFadeTarget>() : null;
            var hiddenMiteRenderers = mite != null
                ? mite.GetComponentsInChildren<Renderer>(true).Count(renderer => renderer != null && renderer.forceRenderingOff)
                : 0;
            var animator = _motor.GetComponentsInChildren<Animator>(true)
                .FirstOrDefault(candidate => candidate != null && candidate.isActiveAndEnabled
                    && candidate.runtimeAnimatorController != null);
            var animatorState = "none";
            var activeClips = "none";
            var hitState = false;
            if (animator != null)
            {
                var state = animator.GetCurrentAnimatorStateInfo(0);
                var clips = animator.GetCurrentAnimatorClipInfo(0);
                animatorState = $"hash={state.fullPathHash}, normalized={state.normalizedTime:F2}, transitioning={animator.IsInTransition(0)}";
                activeClips = clips.Length > 0
                    ? string.Join(",", clips.Select(info => info.clip != null ? info.clip.name : "null"))
                    : "none";
                hitState = state.IsName("Hit") || state.IsName("Base Layer.Hit")
                    || (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName("Hit"));
            }

            var outputDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", CaptureDirectory));
            Directory.CreateDirectory(outputDirectory);
            _captureIndex++;
            var screenshotPath = Path.Combine(outputDirectory,
                $"MiteFollowCamera-F{Time.frameCount:D7}-{_captureIndex:D2}.png");
            ScreenCapture.CaptureScreenshot(screenshotPath);

            var report = new StringBuilder(1024);
            report.Append("[MiteManualCameraCapture] ");
            report.Append($"frame={Time.frameCount} time={Time.time:F2}s screenshot='{screenshotPath}' ");
            report.Append($"Splat pos={_motor.transform.position:F3} yaw={_motor.transform.eulerAngles.y:F1}deg ");
            report.Append($"grounded={_motor.IsGrounded} flags={_controller.collisionFlags} ");
            report.Append($"verticalSpeed={_motor.VerticalVelocity:F2} planarSpeed={_motor.PlanarVelocity.magnitude:F2}m/s ");
            report.Append($"animatorState=[{animatorState}] clips=[{activeClips}] hitState={hitState} ");
            report.Append($"SplatViewport={splatViewport} cameraPos={_camera.transform.position:F3} ");
            report.Append($"rigYaw={_rig.YawForDiagnostics:F1} rigPitch={_rig.PitchForDiagnostics:F1} ");
            report.Append($"arm={_collision.LastFinalResolvedDistanceForDiagnostics:F2}/"
                + $"{_collision.LastFinalDesiredDistanceForDiagnostics:F2}m ");
            report.Append($"finalBlocker='{_collision.LastFinalBlockingColliderNameForDiagnostics}' ");
            report.Append($"resolveBlocker='{_collision.LastResolveBlockingColliderNameForDiagnostics}' ");
            report.Append($"cameraFadeProxy='{DescribeCollider(_collision.LastFadeProxyColliderForDiagnostics)}' ");
            report.Append($"fadeTarget='{(fadeTarget != null ? GetHierarchyPath(fadeTarget.transform) : "none")}' ");
            report.Append($"hiddenMiteRenderers={hiddenMiteRenderers} ");
            report.Append($"nearestMite='{(mite != null ? GetHierarchyPath(mite.transform) : "none")}' ");
            report.Append($"miteDistance={(float.IsPositiveInfinity(miteDistance) ? "n/a" : miteDistance.ToString("F2") + "m")} ");
            report.Append($"miteBounds={miteBounds} miteViewport={miteViewport} ");
            report.Append($"miteFadeProxy='{DescribeCollider(proxy)}' ");
            report.Append($"alternateOrbitAttempted={_collision.LastAlternateOrbitAttemptedForDiagnostics} ");
            report.Append($"alternateOrbitUsed={_collision.LastAlternateOrbitUsedForDiagnostics} ");
            report.Append($"alternateOrbitBlocker='{_collision.LastAlternateOrbitBlockerNameForDiagnostics}'");
            Debug.Log(report.ToString());
        }

        private static Collider FindFadeProxy(ScrapMite mite) => mite.GetComponentsInChildren<Collider>(true)
            .FirstOrDefault(collider => collider != null && collider.gameObject.layer == 31
                && collider.isTrigger && collider.gameObject.name == "CameraOcclusionFadeProxy");

        private static string DescribeCollider(Collider collider) => collider != null
            ? $"{collider.name}@{collider.bounds.center:F2} size={collider.bounds.size:F2} enabled={collider.enabled}"
            : "none";

        private static Bounds GetRendererBounds(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true)
                .Where(renderer => renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy)
                .ToArray();
            if (renderers.Length == 0) return new Bounds(root.position, Vector3.zero);
            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private ViewportBounds GetViewportBounds(Bounds bounds)
        {
            var min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            for (var i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    (i & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (i & 2) == 0 ? bounds.min.y : bounds.max.y,
                    (i & 4) == 0 ? bounds.min.z : bounds.max.z);
                var point = _camera.WorldToViewportPoint(corner);
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }
            var inFrame = max.z > 0f && max.x >= 0f && min.x <= 1f && max.y >= 0f && min.y <= 1f;
            return new ViewportBounds(min, max, inFrame);
        }

        private static string GetHierarchyPath(Transform transform)
        {
            if (transform == null) return string.Empty;
            var path = transform.name;
            while (transform.parent != null)
            {
                transform = transform.parent;
                path = transform.name + "/" + path;
            }
            return path;
        }

        private readonly struct ViewportBounds
        {
            private readonly Vector3 _min;
            private readonly Vector3 _max;
            private readonly bool _overlapsViewport;

            public ViewportBounds(Vector3 min, Vector3 max, bool overlapsViewport)
            {
                _min = min;
                _max = max;
                _overlapsViewport = overlapsViewport;
            }

            public override string ToString() => $"min={_min:F2} max={_max:F2} overlapsViewport={_overlapsViewport}";
        }
    }
}
#endif
