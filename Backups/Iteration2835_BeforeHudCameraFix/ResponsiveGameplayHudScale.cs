using UnityEngine;
using UnityEngine.UI;

namespace SpaceAndCrafts.UI
{
    /// <summary>
    /// Keeps gameplay HUD typography legible on compact screens while leaving
    /// authored menu canvases on their original scale-with-screen-size behavior.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasScaler))]
    public sealed class ResponsiveGameplayHudScale : MonoBehaviour
    {
        private const float ReferenceHeight = 1080f;
        private const float MinimumScale = 0.75f;
        private const float MaximumScale = 1.5f;

        private CanvasScaler _scaler;
        private int _lastScreenHeight = -1;

        public static float ScaleForHeight(int height)
        {
            return Mathf.Clamp(height / ReferenceHeight, MinimumScale, MaximumScale);
        }

        public void Bind(CanvasScaler scaler)
        {
            _scaler = scaler;
            ApplyScale(true);
        }

        private void Awake()
        {
            if (_scaler == null)
            {
                _scaler = GetComponent<CanvasScaler>();
            }

            ApplyScale(true);
        }

        private void Update()
        {
            if (Screen.height != _lastScreenHeight)
            {
                ApplyScale(false);
            }
        }

        private void ApplyScale(bool force)
        {
            if (_scaler == null)
            {
                return;
            }

            var height = Mathf.Max(1, Screen.height);
            if (!force && height == _lastScreenHeight)
            {
                return;
            }

            _lastScreenHeight = height;
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            _scaler.scaleFactor = ScaleForHeight(height);
        }
    }
}
