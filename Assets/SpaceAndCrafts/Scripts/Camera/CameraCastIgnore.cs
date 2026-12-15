using UnityEngine;

namespace SpaceAndCrafts.Cameras
{
    /// <summary>
    /// Keeps selected gameplay colliders solid for the player while allowing the
    /// follow camera to pass through them. Attach only where the camera's path is
    /// known to cross a valid support surface.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class CameraCastIgnore : MonoBehaviour
    {
        public static bool IsIgnored(Collider collider)
        {
            if (collider == null)
            {
                return false;
            }

            // GetComponent<T>() builds a missing-component diagnostic string for
            // every ordinary collider without this optional marker. Camera
            // sightline checks run every frame, so use TryGetComponent and walk
            // the parents explicitly to keep the hot path allocation-free.
            if (collider.TryGetComponent<CameraCastIgnore>(out _))
            {
                return true;
            }

            var parent = collider.transform.parent;
            while (parent != null)
            {
                if (parent.TryGetComponent<CameraCastIgnore>(out _))
                {
                    return true;
                }

                parent = parent.parent;
            }

            return false;
        }
    }
}
