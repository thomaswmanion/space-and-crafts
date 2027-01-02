using System.Collections.Generic;
using UnityEngine;

namespace SpaceAndCrafts.Cameras
{
    /// <summary>
    /// Marks one visual subtree that may be hidden when its solid gameplay collider
    /// is the only thing blocking the camera's direct view of the player.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class CameraOcclusionFadeTarget : MonoBehaviour
    {
        private Transform _visualRoot;
        private Renderer[] _renderers;

        public bool IsVisuallyOccluded { get; internal set; }

        internal void Configure(Transform visualRoot)
        {
            if (visualRoot == null || visualRoot == _visualRoot && _renderers != null)
            {
                return;
            }

            _visualRoot = visualRoot;
            _renderers = _visualRoot.GetComponentsInChildren<Renderer>(true);
        }

        internal void AddRenderersTo(List<Renderer> destination)
        {
            if (destination == null || _renderers == null)
            {
                return;
            }

            for (var i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null)
                {
                    destination.Add(_renderers[i]);
                }
            }
        }

        // A visual can extend beyond its gameplay collider. Check its bounds
        // when the collider misses the player's silhouette.
        internal bool IntersectsSight(Vector3 eye, Vector3 point)
        {
            if (_renderers == null) return false;
            Vector3 delta = point - eye;
            float distance = delta.magnitude;
            if (distance < .01f) return false;
            var ray = new Ray(eye, delta / distance);
            foreach (var renderer in _renderers)
            {
                if (renderer == null || !renderer.enabled || renderer.forceRenderingOff) continue;
                if (renderer.bounds.IntersectRay(ray, out float hit) && hit < distance - .05f)
                    return true;
            }
            return false;
        }
    }
}
