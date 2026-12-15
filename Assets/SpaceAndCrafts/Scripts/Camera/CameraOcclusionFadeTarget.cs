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
    }
}
