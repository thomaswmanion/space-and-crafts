#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>
    /// Captures the current Rattle camera angle without steering the player or changing camera behavior.
    /// Attach only during the isolated Arrival Play Mode preview, then press F8 at the obstructed view.
    /// </summary>
    public sealed class ArrivalRattleManualCameraCaptureProbe : MonoBehaviour
    {
        private const string CaptureDirectory = "Logs/RattleCameraCaptures";

        private SplatMotor _motor;
        private CharacterController _controller;
        private Camera _camera;
        private PlatformingCameraRig _rig;
        private CameraCollision _collision;
        private ScrapStormSentinel _boss;
        private int _captureIndex;

        private void Start()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Debug.LogError("[RattleManualCameraCapture] Refused: use the isolated Arrival preview.");
                Destroy(this);
                return;
            }

            _motor = FindAnyObjectByType<SplatMotor>();
            _controller = _motor != null ? _motor.GetComponent<CharacterController>() : null;
            _camera = Camera.main;
            _rig = FindAnyObjectByType<PlatformingCameraRig>();
            _collision = FindAnyObjectByType<CameraCollision>();
            _boss = FindAnyObjectByType<ScrapStormSentinel>();
            if (_motor == null || _controller == null || _camera == null || _rig == null
                || _collision == null || _boss == null)
            {
                Debug.LogError("[RattleManualCameraCapture] Missing required objects: "
                    + $"Splat={_motor != null}, controller={_controller != null}, camera={_camera != null}, "
                    + $"rig={_rig != null}, collision={_collision != null}, Rattle={_boss != null}.");
                Destroy(this);
                return;
            }

            Debug.Log("[RattleManualCameraCapture] Ready. Manually reach the blocked Rattle view and press F8. "
                + "The probe will not move Splat or tune the camera.");
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame)
            {
                CaptureCurrentView();
            }
        }

        private void CaptureCurrentView()
        {
            if (_motor == null || _controller == null || _camera == null || _rig == null
                || _collision == null || _boss == null)
            {
                Debug.LogError("[RattleManualCameraCapture] A required gameplay object disappeared.");
                return;
            }

            var rattleBounds = GetRendererBounds(_boss.transform.Find("ART_MeshyBossVisual"), _boss.transform);
            var splatBounds = _controller.bounds;
            var splatViewport = GetViewportBounds(splatBounds);
            var rattleViewport = GetViewportBounds(rattleBounds);
            var finalBlocker = _collision.LastFinalBlockingColliderForDiagnostics;
            var resolveBlocker = _collision.LastResolveBlockingColliderForDiagnostics;
            var fadeProxy = _collision.LastFadeProxyColliderForDiagnostics;
            var fadeTarget = fadeProxy != null
                ? fadeProxy.GetComponentInParent<CameraOcclusionFadeTarget>()
                : null;
            var outputDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", CaptureDirectory));
            Directory.CreateDirectory(outputDirectory);
            _captureIndex++;
            var screenshotPath = Path.Combine(outputDirectory,
                $"RattleManual-F{Time.frameCount:D7}-{_captureIndex:D2}.png");
            ScreenCapture.CaptureScreenshot(screenshotPath);

            var report = new StringBuilder(1024);
            report.Append("[RattleManualCameraCapture] ");
            report.Append($"frame={Time.frameCount} time={Time.time:F2}s ");
            report.Append($"Splat pos={_motor.transform.position:F3} yaw={_motor.transform.eulerAngles.y:F1}deg ");
            report.Append($"SplatViewport={splatViewport} ");
            report.Append($"camera pos={_camera.transform.position:F3} rot={_camera.transform.eulerAngles:F1} ");
            report.Append($"rigYaw={_rig.YawForDiagnostics:F1} rigPitch={_rig.PitchForDiagnostics:F1} ");
            report.Append($"arm={_collision.LastFinalResolvedDistanceForDiagnostics:F2}/"
                + $"{_collision.LastFinalDesiredDistanceForDiagnostics:F2}m ");
            report.Append("finalBlocker=")
                .Append(DescribeCollider(finalBlocker, _collision.LastFinalBlockingPointForDiagnostics,
                    _collision.LastFinalBlockingDistanceForDiagnostics))
                .Append(' ');
            report.Append("resolveBlocker=")
                .Append(DescribeCollider(resolveBlocker, _collision.LastResolveBlockingPointForDiagnostics,
                    _collision.LastResolveBlockingDistanceForDiagnostics))
                .Append(' ');
            report.Append($"fadeProxy={DescribeCollider(fadeProxy, Vector3.zero, -1f)} ");
            report.Append($"fadeTargetPath='{(fadeTarget != null ? GetHierarchyPath(fadeTarget.transform) : "none")}' ");
            report.Append($"SplatLineBlocker={DescribeLineBlocker(splatBounds.center, _motor.transform)} ");
            report.Append($"RattleBounds={rattleBounds} RattleViewport={rattleViewport} ");
            report.Append($"RattleLineBlocker={DescribeLineBlocker(rattleBounds.center, _boss.transform)} ");
            report.Append($"alternateOrbitAttempted={_collision.LastAlternateOrbitAttemptedForDiagnostics} ");
            report.Append($"alternateOrbitUsed={_collision.LastAlternateOrbitUsedForDiagnostics} ");
            report.Append($"alternateOrbitBlocker='{_collision.LastAlternateOrbitBlockerNameForDiagnostics}' ");
            report.Append($"alternateOrbitReason='{_collision.LastAlternateOrbitRecoveryReasonForDiagnostics}' ");
            report.Append($"screenshot='{screenshotPath}'");
            Debug.Log(report.ToString());
        }

        private string DescribeCollider(Collider collider, Vector3 point, float distance)
        {
            if (collider == null)
            {
                return "none";
            }

            return $"'{collider.name}' path='{GetHierarchyPath(collider.transform)}' "
                + $"point={point:F3} distance={distance:F3}m";
        }

        private Bounds GetRendererBounds(Transform preferredRoot, Transform fallbackRoot)
        {
            var root = preferredRoot != null ? preferredRoot : fallbackRoot;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            var found = false;
            var bounds = new Bounds(root.position, Vector3.zero);
            foreach (var renderer in renderers)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (!found)
                {
                    bounds = renderer.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            return bounds;
        }

        private string DescribeLineBlocker(Vector3 target, Transform subjectRoot)
        {
            var origin = _camera.transform.position;
            var cameraOverlaps = Physics.OverlapSphere(origin, 0.04f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            foreach (var overlap in cameraOverlaps)
            {
                if (overlap == null
                    || overlap.transform == subjectRoot
                    || overlap.transform.IsChildOf(subjectRoot)
                    || overlap.transform == _motor.transform
                    || overlap.transform.IsChildOf(_motor.transform))
                {
                    continue;
                }

                return $"camera-overlap='{overlap.name}' path='{GetHierarchyPath(overlap.transform)}'";
            }

            var ray = target - origin;
            var distance = ray.magnitude;
            if (distance <= 0.01f)
            {
                return "target-at-camera";
            }

            var hits = Physics.RaycastAll(origin, ray / distance, distance, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (left, right) => left.distance.CompareTo(right.distance));
            foreach (var hit in hits)
            {
                var collider = hit.collider;
                if (collider == null
                    || collider.transform == subjectRoot
                    || collider.transform.IsChildOf(subjectRoot)
                    || collider.transform == _motor.transform
                    || collider.transform.IsChildOf(_motor.transform))
                {
                    continue;
                }

                return $"'{collider.name}' path='{GetHierarchyPath(collider.transform)}' "
                    + $"point={hit.point:F3} distance={hit.distance:F3}m";
            }

            return "none";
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
            if (transform == null)
            {
                return string.Empty;
            }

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
            private readonly bool _inFrame;

            public ViewportBounds(Vector3 min, Vector3 max, bool inFrame)
            {
                _min = min;
                _max = max;
                _inFrame = inFrame;
            }

            public override string ToString() => $"min={_min:F2} max={_max:F2} overlapsViewport={_inFrame}";
        }
    }
}
#endif
