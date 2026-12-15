using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Cameras
{
    /// <summary>
    /// Soft Mario Odyssey-style landmark framing volume. While Splat explores inside,
    /// gently nudges camera framing/distance/FOV toward the landmark without ever locking
    /// or fighting player look control.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class CameraFramingZone : MonoBehaviour
    {
        [SerializeField] private Transform landmarkTarget;
        [SerializeField] private Vector3 landmarkOffset = new(0f, 1.5f, 0f);
        [SerializeField, Range(0f, 1f)] private float framingWeight = 0.55f;
        [SerializeField, Range(-1f, 3f)] private float extraDistance = 0.9f;
        [SerializeField, Range(-4f, 8f)] private float extraFov = 3.5f;

        private PlatformingCameraRig _cameraRig;

        public void Configure(Transform target, float weight = 0.55f, float addDistance = 0.9f, float addFov = 3.5f)
        {
            landmarkTarget = target;
            framingWeight = Mathf.Clamp01(weight);
            extraDistance = addDistance;
            extraFov = addFov;

            // A landmark framing zone authored beneath the landmark's gameplay
            // root can also identify that visual as a camera-only occluder. This
            // is used by the Rattle arena: its solid body remains collidable, but
            // the body can no longer hide Splat when the camera is squeezed in.
            var gameplayRoot = transform.parent;
            if (gameplayRoot != null && landmarkTarget != null
                && landmarkTarget != gameplayRoot && landmarkTarget.IsChildOf(gameplayRoot))
            {
                var fadeTarget = gameplayRoot.GetComponent<CameraOcclusionFadeTarget>();
                if (fadeTarget == null)
                {
                    fadeTarget = gameplayRoot.gameObject.AddComponent<CameraOcclusionFadeTarget>();
                }

                fadeTarget.Configure(landmarkTarget);
            }
        }

        private void Reset()
        {
            var col = GetComponent<Collider>();
            col.isTrigger = true;
        }

        private void Awake()
        {
            foreach (var trigger in GetComponents<Collider>())
            {
                SpaceAndCrafts.AI.KinematicTriggerBody.EnsureFor(trigger);
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (landmarkTarget == null)
            {
                return;
            }

            if (other.GetComponentInParent<SplatMotor>() == null)
            {
                return;
            }

            if (_cameraRig == null)
            {
                _cameraRig = FindAnyObjectByType<PlatformingCameraRig>();
            }

            _cameraRig?.SetSoftFramingHint(
                landmarkTarget.position + landmarkOffset,
                duration: 0.35f,
                weight: framingWeight,
                extraDistance: extraDistance,
                extraFov: extraFov);
        }
    }
}
