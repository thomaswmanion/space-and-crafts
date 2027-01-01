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
        private bool _urgent;
        private string _current, _pending;
        private float _pendingDuration, _pendingAt;
        private float _lastTextScale;
        private int _lastLayoutWidth = -1;
        private int _lastLayoutHeight = -1;

        private void Awake()
        {
            BuildUi();
        }

        private void OnEnable()
        {
            GameEvents.PlayerCaptionRequested += Show;
            GameEvents.UrgentPlayerCaptionRequested += ShowUrgent;
        }

        private void OnDisable()
        {
            GameEvents.PlayerCaptionRequested -= Show;
            GameEvents.UrgentPlayerCaptionRequested -= ShowUrgent;
            Clear();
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
                20,
                FontStyle.Bold,
                RuntimeUiFactory.InkLight,
                TextAnchor.MiddleCenter);
            RuntimeUiFactory.Stretch(_label.rectTransform, 14f, 3f, 14f, 3f);
            RuntimeUiFactory.SetBestFit(_label, 17, 20);
            _label.raycastTarget = false;
            _root.gameObject.SetActive(false);
        }

        private void Show(string text, float duration)
            => Receive(text, duration, false);

        private void ShowUrgent(string text, float duration)
            => Receive(text, duration, true);

        private void Receive(string text, float duration, bool urgent)
        {
            if (!AccessibilityPreferences.CaptionsEnabled || GameplayPauseMenu.IsPaused || string.IsNullOrWhiteSpace(text))
            {
                return;
            }
            BuildUi();
            text = text.Trim();
            if (_root.gameObject.activeSelf && text == _current)
            {
                _until = Mathf.Max(_until, Time.unscaledTime + ReadingTime(text, duration));
                _urgent |= urgent;
                ApplyResponsiveLayout();
                return;
            }
            // Routine movement sounds must not replace a combat warning while
            // the player is reading it. Keep only the newest short-lived cue.
            if (_root.gameObject.activeSelf && _urgent && !urgent)
            {
                _pending = text;
                _pendingDuration = duration;
                _pendingAt = Time.unscaledTime;
                return;
            }
            Display(text, duration, urgent);
        }

        private static float ReadingTime(string text, float duration)
        {
            int words = text.Split(' ').Length;
            return Mathf.Clamp(Mathf.Max(duration, .65f + words * .30f), 1.5f, 5f);
        }

        private void Display(string text, float duration, bool urgent)
        {
            _current = text;
            _urgent = urgent;
            ApplyResponsiveLayout();
            if (urgent) _pending = null;
            _label.text = text;
            _shownAt = Time.unscaledTime;
            _until = _shownAt + ReadingTime(text, duration);
            _group.alpha = 1f;
            _root.gameObject.SetActive(true);
        }

        private void Clear()
        {
            _current = _pending = null;
            _urgent = false;
            if (_root != null) _root.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_root == null)
            {
                return;
            }

            if (Screen.width != _lastLayoutWidth || Screen.height != _lastLayoutHeight
                || !Mathf.Approximately(_lastTextScale, AccessibilityPreferences.TextScale))
            {
                ApplyResponsiveLayout();
            }

            if (!_root.gameObject.activeSelf) return;

            if (!AccessibilityPreferences.CaptionsEnabled || GameplayPauseMenu.IsPaused)
            {
                Clear();
                return;
            }

            var remaining = _until - Time.unscaledTime;
            if (remaining <= 0f)
            {
                if (_pending != null && Time.unscaledTime - _pendingAt < 2f)
                {
                    var text = _pending;
                    var duration = _pendingDuration;
                    _pending = null;
                    Display(text, duration, false);
                }
                else Clear();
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
            _lastTextScale = AccessibilityPreferences.TextScale;
            if (_root == null) return;

            // Routine cues sit above the field kit. Urgent descriptions use a
            // wider upper band so neither covers Splat or the action prompt.
            float scale = Mathf.Clamp(_lastTextScale, 1f, 2f);
            if (Screen.height > Screen.width * 1.15f)
            {
                _root.anchorMin = new Vector2(0.04f, 0.54f);
                _root.anchorMax = new Vector2(0.96f, 0.54f + .085f * scale);
            }
            else
            {
                if (_urgent)
                {
                    float halfWidth = .24f + .10f * (scale - 1f);
                    _root.anchorMin = new Vector2(.5f - halfWidth, .73f);
                    _root.anchorMax = new Vector2(.5f + halfWidth, .73f + .085f * scale);
                }
                else
                {
                    _root.anchorMin = new Vector2(.02f, .19f);
                    _root.anchorMax = new Vector2(.31f + .10f * (scale - 1f), .19f + .06f * scale);
                }
            }
        }
    }
}
