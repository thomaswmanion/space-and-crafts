using SpaceAndCrafts.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceAndCrafts.UI
{
    /// <summary>
    /// Displays concise text equivalents for non-verbal Splat voice cues.
    /// Quest, story, pickup and craft messages already have their own visible text.
    /// </summary>
    public sealed class GameplayCaptionHud : MonoBehaviour
    {
        private RectTransform _root;
        private CanvasGroup _group;
        private Text _label;
        private float _shownAt;
        private float _until;
        private int _lastLayoutWidth = -1;
        private int _lastLayoutHeight = -1;

        private void Awake()
        {
            BuildUi();
        }

        private void OnEnable()
        {
            GameEvents.PlayerCaptionRequested += Show;
        }

        private void OnDisable()
        {
            GameEvents.PlayerCaptionRequested -= Show;
        }

        private void BuildUi()
        {
            if (_root != null)
            {
                return;
            }

            var canvas = RuntimeUiFactory.EnsureGameplayHudCanvas("UI_GameplayPauseMenu", 150);
            _root = RuntimeUiFactory.RoundedCard(
                canvas.transform,
                "GameplayCaption",
                new Vector2(0.39f, 0.075f),
                new Vector2(0.61f, 0.116f),
                new Color(0.055f, 0.08f, 0.19f, 0.84f),
                new Color(1f, 0.84f, 0.34f, 0.55f),
                addShadow: true,
                pill: true);
            ApplyResponsiveLayout();
            var image = _root.GetComponent<Image>();
            image.raycastTarget = false;

            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;

            _label = RuntimeUiFactory.Label(
                _root,
                "CaptionText",
                string.Empty,
                16,
                FontStyle.Bold,
                RuntimeUiFactory.InkLight,
                TextAnchor.MiddleCenter);
            RuntimeUiFactory.Stretch(_label.rectTransform, 14f, 3f, 14f, 3f);
            RuntimeUiFactory.SetBestFit(_label, 13, 16);
            _label.raycastTarget = false;
            _root.gameObject.SetActive(false);
        }

        private void Show(string text, float duration)
        {
            if (!AccessibilityPreferences.CaptionsEnabled || string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            BuildUi();
            _label.text = text;
            _shownAt = Time.unscaledTime;
            _until = _shownAt + Mathf.Clamp(duration, 0.5f, 3f);
            _root.gameObject.SetActive(true);
        }

        private void Update()
        {
            if (_root == null)
            {
                return;
            }

            if (Screen.width != _lastLayoutWidth || Screen.height != _lastLayoutHeight)
            {
                ApplyResponsiveLayout();
            }

            if (!_root.gameObject.activeSelf) return;

            if (!AccessibilityPreferences.CaptionsEnabled || GameplayPauseMenu.IsPaused)
            {
                _root.gameObject.SetActive(false);
                return;
            }

            var remaining = _until - Time.unscaledTime;
            if (remaining <= 0f)
            {
                _root.gameObject.SetActive(false);
                return;
            }

            var elapsed = Time.unscaledTime - _shownAt;
            var fadeIn = Mathf.Clamp01(elapsed / 0.12f);
            var fadeOut = Mathf.Clamp01(remaining / 0.2f);
            _group.alpha = Mathf.Min(fadeIn, fadeOut);
        }

        private void ApplyResponsiveLayout()
        {
            _lastLayoutWidth = Screen.width;
            _lastLayoutHeight = Screen.height;
            if (_root == null) return;

            // Captions can be full attack descriptions rather than one-word cues.
            // Reserve bands that stay clear of the action prompt, movement hint,
            // and objective/toast panels instead of stacking them at the bottom.
            if (Screen.height > Screen.width * 1.15f)
            {
                _root.anchorMin = new Vector2(0.08f, 0.61f);
                _root.anchorMax = new Vector2(0.92f, 0.655f);
            }
            else
            {
                // Use the open band above the lower HUD, below the main character.
                _root.anchorMin = new Vector2(0.39f, 0.20f);
                _root.anchorMax = new Vector2(0.61f, 0.245f);
            }
        }
    }
}
