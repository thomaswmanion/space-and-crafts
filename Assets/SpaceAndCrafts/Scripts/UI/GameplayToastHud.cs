using SpaceAndCrafts.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceAndCrafts.UI
{
    /// <summary>
    /// Short-lived storybook toast for pickup, craft, boss, and Vesper/Splat/Rattle story beats.
    /// Features slide-pop motion and speaker-colored craft accent stripe.
    /// </summary>
    public sealed class GameplayToastHud : MonoBehaviour
    {
        public static GameplayToastHud Instance { get; private set; }
        public string CurrentMessage => _message;

        [SerializeField] private float defaultDuration = 2.4f;

        private string _message = string.Empty;
        private float _shownAt;
        private float _until;
        private RectTransform _root;
        private CanvasGroup _canvasGroup;
        private Image _accentBar;
        private Text _label;
        private int _lastLayoutWidth = -1;
        private int _lastLayoutHeight = -1;

        private void Awake()
        {
            BuildUi();
        }

        private void OnEnable()
        {
            Instance = this;
        }

        private void OnDisable()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_root != null)
            {
                _root.gameObject.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_root != null)
            {
                Destroy(_root.gameObject);
            }
        }

        public void Show(string message, float duration = -1f)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            BuildUi();
            _message = message;
            _shownAt = Time.unscaledTime;
            _until = _shownAt + (duration > 0f ? duration : defaultDuration);
            if (_label != null)
            {
                _label.text = _message;
            }

            if (_accentBar != null)
            {
                _accentBar.color = AccentColorFor(message);
            }

            if (_root != null)
            {
                _root.gameObject.SetActive(true);
            }
        }

        private static Color AccentColorFor(string message)
        {
            if (message.StartsWith("Vesper:")) return RuntimeUiFactory.SkyCyan;
            if (message.StartsWith("Splat:")) return RuntimeUiFactory.SplatViolet;
            if (message.StartsWith("Rattle:")) return RuntimeUiFactory.CoralCta;
            return RuntimeUiFactory.WarmGold;
        }

        private void BuildUi()
        {
            if (_root != null)
            {
                return;
            }

            var canvas = RuntimeUiFactory.EnsureGameplayHudCanvas("UI_GameplayToastHud", 120);
            _root = RuntimeUiFactory.RoundedCard(
                canvas.transform,
                "GameplayToast",
                new Vector2(0.705f, 0.018f),
                new Vector2(0.982f, 0.092f),
                RuntimeUiFactory.NavySurface,
                new Color(1f, 0.85f, 0.42f, 0.68f),
                addShadow: true);
            ApplyResponsiveLayout();
            _root.GetComponent<Image>().raycastTarget = false;

            var accent = RuntimeUiFactory.Panel(
                _root,
                "SpeakerAccent",
                new Vector2(0.024f, 0.18f),
                new Vector2(0.042f, 0.82f),
                Vector2.zero,
                Vector2.zero,
                RuntimeUiFactory.WarmGold);
            RuntimeUiFactory.ApplyRoundedSprite(accent.GetComponent<Image>(), pill: true);
            _accentBar = accent.GetComponent<Image>();
            _accentBar.raycastTarget = false;

            _canvasGroup = _root.gameObject.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            _label = RuntimeUiFactory.Label(
                _root,
                "ToastMessage",
                _message,
                17,
                FontStyle.Bold,
                RuntimeUiFactory.InkLight,
                TextAnchor.MiddleLeft);
            RuntimeUiFactory.Stretch(_label.rectTransform, 36f, 6f, 16f, 6f);
            RuntimeUiFactory.SetBestFit(_label, 13, 17);
            _label.raycastTarget = false;
            _root.gameObject.SetActive(false);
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

            var remaining = _until - Time.unscaledTime;
            if (remaining <= 0f)
            {
                _root.gameObject.SetActive(false);
                return;
            }

            const float fadeInSeconds = 0.16f;
            const float fadeOutSeconds = 0.34f;
            var elapsed = Time.unscaledTime - _shownAt;
            var fadeIn = Mathf.Clamp01(elapsed / fadeInSeconds);
            var fadeOut = Mathf.Clamp01(remaining / fadeOutSeconds);
            _canvasGroup.alpha = Mathf.Min(fadeIn, fadeOut);

            var scale = Mathf.Lerp(0.92f, 1f, fadeIn);
            _root.localScale = new Vector3(scale, scale, 1f);
        }

        private void ApplyResponsiveLayout()
        {
            _lastLayoutWidth = Screen.width;
            _lastLayoutHeight = Screen.height;
            if (_root == null)
            {
                return;
            }

            var portrait = Screen.height > Screen.width * 1.15f;
            _root.anchorMin = portrait ? new Vector2(0.08f, 0.605f) : new Vector2(0.705f, 0.018f);
            _root.anchorMax = portrait ? new Vector2(0.92f, 0.70f) : new Vector2(0.982f, 0.092f);
        }
    }

    public static class GameplayFeedback
    {
        public static void Toast(string message, float duration = -1f, bool playBlip = true)
        {
            if (playBlip)
            {
                TempSfxPlayer.PlayToastBlip();
            }

            if (GameplayToastHud.Instance != null)
            {
                GameplayToastHud.Instance.Show(message, duration);
                return;
            }

            Debug.Log($"[Space & Crafts] {message}");
        }
    }
}
