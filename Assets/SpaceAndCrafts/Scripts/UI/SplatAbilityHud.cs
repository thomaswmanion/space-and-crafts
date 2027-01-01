using SpaceAndCrafts.Player;
using SpaceAndCrafts.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceAndCrafts.UI
{
    /// <summary>
    /// Sleek, low-clutter Mario Odyssey-style bottom-left field ability pill bar
    /// for Splat's Water Gun, Shimmer Cloak, and Paper Phase.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SplatAbilityHud : MonoBehaviour
    {
        [SerializeField] private SplatAbilityController abilities;
        [SerializeField] private SplatInputReader input;

        private GameObject _root;
        private GameObject _reticleRoot;
        private Image _reticleImage;
        private Image[] _reticleImages;
        private RectTransform _targetAcquiredBadge;
        private Text _targetAcquiredLabel;
        private RectTransform _panelRect;
        private Text _waterText;
        private Text _titleText;
        private Text _shimmerText;
        private Text _phaseText;
        private string _lastBindingGroup;
        private string _lastShimmerStatus;
        private string _lastPhaseStatus;
        private bool _lastWaterWarning;
        private bool _wasPaused;
        private int _lastLayoutWidth = -1;
        private int _lastLayoutHeight = -1;
        private float _lastTextScale;

        public bool HasValidBindingsForDiagnostics => abilities != null && input != null;

        public void Bind(SplatAbilityController abilityController, SplatInputReader inputReader)
        {
            abilities = abilityController;
            input = inputReader;
            Refresh();
        }

        private void Awake()
        {
            if (abilities == null) abilities = GetComponent<SplatAbilityController>();
            if (input == null) input = GetComponent<SplatInputReader>();
            BuildUi();
            Refresh();
        }

        private void OnEnable()
        {
            InputRebindPanel.BindingsChanged -= HandleBindingsChanged;
            InputRebindPanel.BindingsChanged += HandleBindingsChanged;
        }

        private void Update()
        {
            if (_root == null) BuildUi();
            if (_root == null) return;

            if (Screen.width != _lastLayoutWidth || Screen.height != _lastLayoutHeight
                || !Mathf.Approximately(_lastTextScale, AccessibilityPreferences.TextScale))
            {
                ApplyResponsiveLayout();
                Refresh();
            }

            var bindingGroup = input != null ? input.ActiveBindingGroup : "Keyboard&Mouse";
            if (!string.Equals(bindingGroup, _lastBindingGroup, System.StringComparison.Ordinal))
            {
                _lastBindingGroup = bindingGroup;
                Refresh();
            }

            var paused = GameplayPauseMenu.IsPaused;
            if (_wasPaused && !paused) Refresh();
            _wasPaused = paused;
            _root.SetActive(!paused);
            if (_root.activeSelf) RefreshStatus();
            var aiming = !paused && input != null && input.WaterGunHeld;
            if (_reticleRoot != null) _reticleRoot.SetActive(aiming);
            var targetAcquired = aiming && abilities != null && abilities.WaterReactiveCraftUnderAim;
            var bossBlocked = aiming && abilities != null && abilities.WaterBlockedByBossUnderAim;
            var reticleColor = targetAcquired
                ? new Color(0.24f, 1f, 0.82f, 1f)
                : bossBlocked ? new Color(1f, 0.73f, 0.32f, 1f)
                : new Color(0.96f, 0.99f, 1f, 0.86f);
            if (_reticleImages != null)
            {
                for (var i = 0; i < _reticleImages.Length; i++)
                {
                    if (_reticleImages[i] != null) _reticleImages[i].color = reticleColor;
                }
            }
            if (_reticleImage != null)
                _reticleImage.rectTransform.localScale = Vector3.one * (targetAcquired ? 1.4f : 1f);
            if (_targetAcquiredBadge != null)
            {
                _targetAcquiredBadge.gameObject.SetActive(targetAcquired || bossBlocked);
                if (_targetAcquiredLabel != null)
                {
                    var label = bossBlocked ? "CRAFT TO HIT RELAY" : "WATER STAGGERS CRAFT";
                    if (_targetAcquiredLabel.text != label) _targetAcquiredLabel.text = label;
                    _targetAcquiredLabel.color = bossBlocked
                        ? new Color(1f, 0.85f, 0.55f, 1f) : new Color(0.82f, 1f, 0.96f, 1f);
                }
            }
        }

        private void OnDisable()
        {
            InputRebindPanel.BindingsChanged -= HandleBindingsChanged;
            if (_root != null) _root.SetActive(false);
            if (_reticleRoot != null) _reticleRoot.SetActive(false);
        }

        private void HandleBindingsChanged()
        {
            Refresh();
        }

        private void OnDestroy()
        {
            if (_root != null) Destroy(_root);
            if (_reticleRoot != null) Destroy(_reticleRoot);
        }

        private void BuildUi()
        {
            if (_root != null) return;

            var canvas = RuntimeUiFactory.EnsureGameplayHudCanvas("UI_SplatAbilityHud", 86);
            var panel = RuntimeUiFactory.RoundedCard(
                canvas.transform,
                "SplatAbilityCard",
                new Vector2(0.018f, 0.018f),
                new Vector2(0.255f, 0.162f),
                new Color(0.07f, 0.095f, 0.21f, 0.86f),
                new Color(0.44f, 0.88f, 1f, 0.58f),
                addShadow: true);
            panel.GetComponent<Image>().raycastTarget = false;
            _root = panel.gameObject;
            _panelRect = panel;

            var title = RuntimeUiFactory.Label(
                panel,
                "KitTitle",
                "FIELD KIT",
                13,
                FontStyle.Bold,
                RuntimeUiFactory.WarmGold,
                TextAnchor.MiddleLeft,
                wrap: false);
            title.rectTransform.anchorMin = new Vector2(0.06f, 0.78f);
            title.rectTransform.anchorMax = new Vector2(0.95f, 0.97f);
            title.rectTransform.offsetMin = Vector2.zero;
            title.rectTransform.offsetMax = Vector2.zero;
            RuntimeUiFactory.SetBestFit(title, 13, 16);
            _titleText = title;

            _waterText = CreateRow(panel, "WaterGun", 0.53f, 0.76f, RuntimeUiFactory.SkyCyan);
            _shimmerText = CreateRow(panel, "Shimmer", 0.28f, 0.51f, new Color(0.79f, 0.64f, 1f, 1f));
            _phaseText = CreateRow(panel, "Phase", 0.04f, 0.26f, RuntimeUiFactory.WarmGold);

            _root.SetActive(false);
            ApplyResponsiveLayout();

            _reticleRoot = new GameObject("WaterAimReticle", typeof(RectTransform));
            var reticleRect = _reticleRoot.GetComponent<RectTransform>();
            reticleRect.SetParent(canvas.transform, false);
            reticleRect.anchorMin = new Vector2(0.5f, 0.5f);
            reticleRect.anchorMax = new Vector2(0.5f, 0.5f);
            reticleRect.pivot = new Vector2(0.5f, 0.5f);
            reticleRect.sizeDelta = new Vector2(22f, 22f);
            reticleRect.anchoredPosition = Vector2.zero;
            CreateReticleTick(reticleRect, "Top", new Vector2(0.43f, 0.72f), new Vector2(0.57f, 0.94f));
            CreateReticleTick(reticleRect, "Bottom", new Vector2(0.43f, 0.06f), new Vector2(0.57f, 0.28f));
            CreateReticleTick(reticleRect, "Left", new Vector2(0.06f, 0.43f), new Vector2(0.28f, 0.57f));
            CreateReticleTick(reticleRect, "Right", new Vector2(0.72f, 0.43f), new Vector2(0.94f, 0.57f));
            var center = CreateReticleTick(reticleRect, "Center", new Vector2(0.43f, 0.43f), new Vector2(0.57f, 0.57f));
            _reticleImage = center.GetComponent<Image>();
            RuntimeUiFactory.SetCircleImage(_reticleImage);
            _reticleImages = _reticleRoot.GetComponentsInChildren<Image>(true);
            _targetAcquiredBadge = RuntimeUiFactory.RoundedCard(
                reticleRect,
                "TargetAcquiredBadge",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Color(0.035f, 0.13f, 0.19f, 0.96f),
                new Color(0.24f, 1f, 0.82f, 0.95f),
                addShadow: true,
                pill: true);
            _targetAcquiredBadge.pivot = new Vector2(0.5f, 1f);
            _targetAcquiredBadge.sizeDelta = new Vector2(148f, 28f);
            _targetAcquiredBadge.anchoredPosition = new Vector2(0f, -9f);
            _targetAcquiredBadge.GetComponent<Image>().raycastTarget = false;
            _targetAcquiredLabel = RuntimeUiFactory.Label(
                _targetAcquiredBadge,
                "TargetAcquiredLabel",
                "WATER STAGGERS CRAFT",
                14,
                FontStyle.Bold,
                new Color(0.82f, 1f, 0.96f, 1f),
                TextAnchor.MiddleCenter,
                wrap: false);
            _targetAcquiredLabel.rectTransform.anchorMin = Vector2.zero;
            _targetAcquiredLabel.rectTransform.anchorMax = Vector2.one;
            _targetAcquiredLabel.rectTransform.offsetMin = new Vector2(8f, 2f);
            _targetAcquiredLabel.rectTransform.offsetMax = new Vector2(-8f, -2f);
            RuntimeUiFactory.SetBestFit(_targetAcquiredLabel, 12, 14);
            _targetAcquiredLabel.raycastTarget = false;
            _targetAcquiredBadge.gameObject.SetActive(false);
            _reticleRoot.SetActive(false);
        }

        private static RectTransform CreateReticleTick(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var tick = RuntimeUiFactory.Panel(parent, name, min, max, Vector2.zero, Vector2.zero,
                new Color(0.46f, 0.93f, 1f, 0.72f));
            tick.GetComponent<Image>().raycastTarget = false;
            return tick;
        }

        private static Text CreateRow(Transform parent, string objectName, float minY, float maxY, Color accent)
        {
            var row = RuntimeUiFactory.RoundedCard(
                parent,
                objectName + "Row",
                new Vector2(0.045f, minY),
                new Vector2(0.955f, maxY),
                new Color(1f, 1f, 1f, 0.07f),
                Color.clear,
                addShadow: false,
                pill: true);
            row.GetComponent<Image>().raycastTarget = false;

            var marker = RuntimeUiFactory.Panel(
                row,
                "Accent",
                new Vector2(0.025f, 0.20f),
                new Vector2(0.045f, 0.80f),
                Vector2.zero,
                Vector2.zero,
                accent);
            marker.GetComponent<Image>().raycastTarget = false;

            var label = RuntimeUiFactory.Label(
                row,
                "Label",
                string.Empty,
                14,
                FontStyle.Bold,
                RuntimeUiFactory.InkLight,
                TextAnchor.MiddleLeft,
                wrap: false);
            label.rectTransform.anchorMin = new Vector2(0.075f, 0.05f);
            label.rectTransform.anchorMax = new Vector2(0.97f, 0.95f);
            label.rectTransform.offsetMin = Vector2.zero;
            label.rectTransform.offsetMax = Vector2.zero;
            RuntimeUiFactory.SetBestFit(label, 13, 16);
            return label;
        }

        private void Refresh()
        {
            if (_waterText == null || _shimmerText == null || _phaseText == null) return;
            var group = input != null ? input.ActiveBindingGroup : "Keyboard&Mouse";
            _lastWaterWarning = abilities != null && abilities.IsInvisible;
            _waterText.text = GetWaterText(group, _lastWaterWarning);
            _lastShimmerStatus = GetShimmerStatus();
            _shimmerText.text = $"[{GetHint("Invisibility", group, "SHIFT", "LB")}]  SHIMMER  ·  {_lastShimmerStatus}";
            _lastPhaseStatus = GetPhaseStatus();
            _phaseText.text = $"[{GetHint("Phase", group, "F", "LT")}]  PHASE  ·  {_lastPhaseStatus}";
            _lastBindingGroup = group;
        }

        private void ApplyResponsiveLayout()
        {
            _lastLayoutWidth = Screen.width;
            _lastLayoutHeight = Screen.height;
            _lastTextScale = AccessibilityPreferences.TextScale;
            if (_targetAcquiredBadge != null)
                _targetAcquiredBadge.sizeDelta = new Vector2(190f * _lastTextScale, 28f * _lastTextScale);
            var portrait = Screen.height > Screen.width * 1.15f;
            if (_panelRect == null)
            {
                return;
            }

            if (portrait)
            {
                _panelRect.anchorMin = new Vector2(0.02f, 0.02f);
                _panelRect.anchorMax = new Vector2(0.98f, Mathf.Min(0.42f, 0.02f + 0.22f * _lastTextScale));
            }
            else
            {
                // Always stay sleek & compact in landscape so the world breathes
                // and bottom-center/bottom-right HUD elements never collide.
                _panelRect.anchorMin = new Vector2(0.018f, 0.018f);
                _panelRect.anchorMax = new Vector2(Mathf.Min(0.46f, 0.018f + 0.268f * _lastTextScale),
                    Mathf.Min(0.32f, 0.018f + 0.17f * _lastTextScale));
            }
        }

        private void RefreshStatus()
        {
            if (_titleText != null)
            {
                var feedback = abilities != null ? abilities.AbilityFeedbackForHud : string.Empty;
                var title = string.IsNullOrWhiteSpace(feedback) ? "FIELD KIT" : feedback;
                if (_titleText.text != title)
                {
                    _titleText.text = title;
                    RuntimeUiFactory.SetBestFit(_titleText, string.IsNullOrWhiteSpace(feedback) ? 13 : 10,
                        string.IsNullOrWhiteSpace(feedback) ? 16 : 14);
                }
                _titleText.color = string.IsNullOrWhiteSpace(feedback)
                    ? RuntimeUiFactory.WarmGold : new Color(1f, .85f, .55f);
            }
            if (_waterText != null && abilities != null)
            {
                var waterWarning = abilities.IsInvisible;
                if (waterWarning != _lastWaterWarning)
                {
                    _lastWaterWarning = waterWarning;
                    _waterText.text = GetWaterText(_lastBindingGroup, waterWarning);
                }
            }

            if (_shimmerText != null && abilities != null)
            {
                var shimmerStatus = GetShimmerStatus();
                if (!string.Equals(shimmerStatus, _lastShimmerStatus, System.StringComparison.Ordinal))
                {
                    _lastShimmerStatus = shimmerStatus;
                    _shimmerText.text = $"[{GetHint("Invisibility", _lastBindingGroup, "SHIFT", "LB")}]  SHIMMER  ·  {_lastShimmerStatus}";
                    _shimmerText.color = abilities.IsInvisible ? new Color(.85f, .72f, 1f)
                        : abilities.InvisibilityCooldownRemaining > .05f ? new Color(1f, .78f, .48f)
                        : new Color(.79f, .64f, 1f);
                }
            }

            if (_phaseText == null) return;
            var phaseStatus = GetPhaseStatus();
            if (string.Equals(phaseStatus, _lastPhaseStatus, System.StringComparison.Ordinal)) return;
            _lastPhaseStatus = phaseStatus;
            _phaseText.text = $"[{GetHint("Phase", _lastBindingGroup, "F", "LT")}]  PHASE  ·  {_lastPhaseStatus}";
            _phaseText.color = abilities != null && (abilities.IsPhased || abilities.HasPhaseTargetInReachForHud)
                ? new Color(.66f, 1f, .84f) : RuntimeUiFactory.WarmGold;
        }

        private string GetShimmerStatus()
        {
            if (abilities == null) return "READY";
            if (abilities.IsInvisible) return $"CLOAK {abilities.InvisibilitySecondsRemaining:0.0}s";
            var cooldown = abilities.InvisibilityCooldownRemaining;
            return cooldown > 0.05f ? $"RECHARGE {Mathf.CeilToInt(cooldown)}s" : "READY";
        }

        private string GetWaterText(string bindingGroup, bool endsCloak)
        {
            var warning = endsCloak ? "  ·  ENDS CLOAK" : string.Empty;
            return $"[{GetHint("WaterGun", bindingGroup, "LMB", "RT")}]  WATER SPRAY{warning}";
        }

        private string GetPhaseStatus()
        {
            if (abilities == null) return "PAPER GATE";
            if (abilities.IsPhased) return $"SLIP {abilities.PhaseSecondsRemaining:0.0}s";
            return abilities.PhaseHintForHud;
        }

        private string GetHint(string actionName, string bindingGroup, string keyboardFallback, string gamepadFallback)
        {
            var hint = input != null ? input.GetBindingHint(actionName, bindingGroup) : string.Empty;
            if (!string.IsNullOrWhiteSpace(hint)) return hint.ToUpperInvariant();
            return bindingGroup == "Gamepad" ? gamepadFallback : keyboardFallback;
        }
    }
}
