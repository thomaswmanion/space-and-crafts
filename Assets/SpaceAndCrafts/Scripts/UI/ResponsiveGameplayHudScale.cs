using System.Collections.Generic;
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
        private const float MinimumHeightScale = 0.75f;
        private const float MaximumHeightScale = 1.5f;
        private const float CompactAspectThreshold = 0.82f;
        private const float NarrowAspectThreshold = 0.55f;
        private const float NarrowAspectScaleMultiplier = 0.80f;
        private const float NarrowAspectPanelHeightMultiplier = 0.68f;
        private const float MinimumPanelAnchorHeight = 0.025f;
        private const float FullScreenPanelAnchorHeight = 0.92f;

        private sealed class CompactPanelLayout
        {
            public RectTransform Rect;
            public Vector2 BaseAnchorMin;
            public Vector2 BaseAnchorMax;
            public Vector2 AppliedAnchorMin;
            public Vector2 AppliedAnchorMax;
        }

        private CanvasScaler _scaler;
        private int _lastScreenWidth = -1;
        private int _lastScreenHeight = -1;
        private int _lastChildCount = -1;
        private readonly List<CompactPanelLayout> _compactPanels = new List<CompactPanelLayout>(8);

        public static float ScaleForHeight(int height)
        {
            return Mathf.Clamp(height / ReferenceHeight, MinimumHeightScale, MaximumHeightScale);
        }

        public static float ScaleForViewport(int width, int height)
        {
            var heightScale = ScaleForHeight(Mathf.Max(1, height));
            var aspect = Mathf.Max(1, width) / (float)Mathf.Max(1, height);
            if (aspect >= CompactAspectThreshold)
            {
                return heightScale;
            }

            var narrowness = Mathf.InverseLerp(CompactAspectThreshold, NarrowAspectThreshold, aspect);
            var compactMultiplier = Mathf.Lerp(1f, NarrowAspectScaleMultiplier, narrowness);
            return heightScale * compactMultiplier;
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
            if (Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight
                || transform.childCount != _lastChildCount)
            {
                ApplyScale(false);
            }
        }

        private void LateUpdate()
        {
            // HUD panels use normalized anchors, so CanvasScaler's pixel scale does
            // not change their screen-height footprint. Compact only the top-level
            // panels after their owners have updated responsive anchors this frame.
            ApplyCompactPanelAnchors(PanelHeightMultiplier(Screen.width, Screen.height));
        }

        private void ApplyScale(bool force)
        {
            if (_scaler == null)
            {
                return;
            }

            var width = Mathf.Max(1, Screen.width);
            var height = Mathf.Max(1, Screen.height);
            if (!force && width == _lastScreenWidth && height == _lastScreenHeight)
            {
                return;
            }

            _lastScreenWidth = width;
            _lastScreenHeight = height;
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            _scaler.scaleFactor = ScaleForViewport(width, height);
            _lastChildCount = transform.childCount;
            ApplyCompactPanelAnchors(PanelHeightMultiplier(width, height));
        }

        private static float PanelHeightMultiplier(int width, int height)
        {
            var aspect = Mathf.Max(1, width) / (float)Mathf.Max(1, height);
            if (aspect >= CompactAspectThreshold)
            {
                return 1f;
            }

            var narrowness = Mathf.InverseLerp(CompactAspectThreshold, NarrowAspectThreshold, aspect);
            return Mathf.Lerp(1f, NarrowAspectPanelHeightMultiplier, narrowness);
        }

        private void ApplyCompactPanelAnchors(float heightMultiplier)
        {
            ApplyCompactPanelsInContainer(transform, heightMultiplier);
        }

        private void ApplyCompactPanelsInContainer(Transform container, float heightMultiplier)
        {
            for (var i = 0; i < container.childCount; i++)
            {
                var rect = container.GetChild(i) as RectTransform;
                if (rect == null) continue;

                var layout = FindOrCreatePanelLayout(rect);
                var baseHeight = layout.BaseAnchorMax.y - layout.BaseAnchorMin.y;
                var baseWidth = layout.BaseAnchorMax.x - layout.BaseAnchorMin.x;
                var graphic = rect.GetComponent<Graphic>();
                var fullScreen = baseHeight > FullScreenPanelAnchorHeight;

                if (graphic != null && !fullScreen && baseHeight >= MinimumPanelAnchorHeight)
                {
                    // Compact the first visible panel in each branch. Its internal
                    // labels keep their authored font sizes and relative layout.
                    var center = (layout.BaseAnchorMin.y + layout.BaseAnchorMax.y) * 0.5f;
                    var halfHeight = baseHeight * heightMultiplier * 0.5f;
                    rect.anchorMin = new Vector2(layout.BaseAnchorMin.x, center - halfHeight);
                    rect.anchorMax = new Vector2(layout.BaseAnchorMax.x, center + halfHeight);
                    layout.AppliedAnchorMin = rect.anchorMin;
                    layout.AppliedAnchorMax = rect.anchorMax;
                    continue;
                }

                // The objective canvas contains a full-screen, non-graphic root
                // around its actual panels. Descend through containers, but skip
                // collapsed point anchors such as the water aim reticle.
                if ((graphic == null || fullScreen) && baseWidth > 0.01f && baseHeight > 0.01f)
                {
                    ApplyCompactPanelsInContainer(rect, heightMultiplier);
                }
            }
        }

        private CompactPanelLayout FindOrCreatePanelLayout(RectTransform rect)
        {
            for (var i = 0; i < _compactPanels.Count; i++)
            {
                var layout = _compactPanels[i];
                if (layout.Rect != rect)
                {
                    continue;
                }

                // A panel owner may adjust its layout on a resolution change. Adopt
                // that new layout as the base before applying the compact transform.
                if (rect.anchorMin != layout.AppliedAnchorMin || rect.anchorMax != layout.AppliedAnchorMax)
                {
                    layout.BaseAnchorMin = rect.anchorMin;
                    layout.BaseAnchorMax = rect.anchorMax;
                }

                return layout;
            }

            var created = new CompactPanelLayout
            {
                Rect = rect,
                BaseAnchorMin = rect.anchorMin,
                BaseAnchorMax = rect.anchorMax,
                AppliedAnchorMin = rect.anchorMin,
                AppliedAnchorMax = rect.anchorMax
            };
            _compactPanels.Add(created);
            return created;
        }
    }
}
