using SpaceAndCrafts.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceAndCrafts.UI
{
    /// <summary>
    /// Clean Canvas combat alert pill (replaces legacy OnGUI orange bars).
    /// Brief, playful heads-up when a craft enemy spots Splat.
    /// </summary>
    public sealed class CombatStartFlash : MonoBehaviour
    {
        [SerializeField] private float flashSeconds = 0.95f;

        private float _startedAt;
        private float _until;
        private RectTransform _badgeRoot;
        private CanvasGroup _group;
        private int _lastLayoutWidth = -1;
        private int _lastLayoutHeight = -1;

        private void OnEnable()
        {
            GameEvents.CombatStarted += HandleStart;
        }

        private void OnDisable()
        {
            GameEvents.CombatStarted -= HandleStart;
            if (_badgeRoot != null)
            {
                _badgeRoot.gameObject.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (_badgeRoot != null)
            {
                Destroy(_badgeRoot.gameObject);
            }
        }

        private void HandleStart()
        {
            EnsureUi();
            _startedAt = Time.unscaledTime;
            _until = _startedAt + flashSeconds;
            if (_badgeRoot != null)
            {
                _badgeRoot.gameObject.SetActive(true);
            }
        }

        private void EnsureUi()
        {
            if (_badgeRoot != null)
            {
                return;
            }

            var canvas = RuntimeUiFactory.EnsureGameplayHudCanvas("UI_CombatAlert", 115);
            _badgeRoot = RuntimeUiFactory.RoundedCard(
                canvas.transform,
                "CombatAlertPill",
                new Vector2(0.39f, 0.905f),
                new Vector2(0.61f, 0.962f),
                new Color(0.86f, 0.28f, 0.18f, 0.92f),
                RuntimeUiFactory.WarmGold,
                addShadow: true,
                pill: true);
            ApplyResponsiveLayout();
            _badgeRoot.GetComponent<Image>().raycastTarget = false;
            _group = _badgeRoot.gameObject.AddComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;

            var label = RuntimeUiFactory.Label(
                _badgeRoot,
                "CombatAlertLabel",
                "!  CRAFT FOE AHEAD",
                17,
                FontStyle.Bold,
                Color.white,
                TextAnchor.MiddleCenter,
                wrap: false);
            RuntimeUiFactory.AddTextShadow(label, -1.5f, 0.6f);
            _badgeRoot.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_badgeRoot == null)
            {
                return;
            }

            if (Screen.width != _lastLayoutWidth || Screen.height != _lastLayoutHeight)
            {
                ApplyResponsiveLayout();
            }

            if (!_badgeRoot.gameObject.activeSelf) return;

            var remaining = _until - Time.unscaledTime;
            if (remaining <= 0f)
            {
                _badgeRoot.gameObject.SetActive(false);
                return;
            }

            var fadeIn = Mathf.Clamp01((Time.unscaledTime - _startedAt) / 0.12f);
            var fadeOut = Mathf.Clamp01(remaining / 0.28f);
            _group.alpha = Mathf.Min(fadeIn, fadeOut);
            var scale = 0.9f + fadeIn * 0.1f;
            _badgeRoot.localScale = new Vector3(scale, scale, 1f);
        }

        private void ApplyResponsiveLayout()
        {
            _lastLayoutWidth = Screen.width;
            _lastLayoutHeight = Screen.height;
            if (_badgeRoot == null)
            {
                return;
            }

            var portrait = Screen.height > Screen.width * 1.15f;
            _badgeRoot.anchorMin = portrait ? new Vector2(0.20f, 0.39f) : new Vector2(0.39f, 0.905f);
            _badgeRoot.anchorMax = portrait ? new Vector2(0.80f, 0.44f) : new Vector2(0.61f, 0.962f);
        }
    }
}
