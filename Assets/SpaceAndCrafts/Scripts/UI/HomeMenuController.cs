using SpaceAndCrafts.Art;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SpaceAndCrafts.UI
{
    /// <summary>
    /// Title screen: joyful storybook header, crisp Splat framing, 3 readable save slots,
    /// and Audio, Camera, and Accessibility settings modal.
    /// </summary>
    public sealed class HomeMenuController : MonoBehaviour
    {
        [SerializeField] private Transform titleRoot;
        [SerializeField] private Transform heroRoot;
        [SerializeField] private Transform ctaRoot;
        [SerializeField] private string playSceneName = "RainbowWorld_Arrival";
        [SerializeField] private WorldSelectBoard worldSelect;
        [SerializeField] private SaveSlotBoard saveSlots;
        [SerializeField] private bool openWithStoryOnNewGame = true;

        private Vector3 _heroRest;
        private Canvas _canvas;
        private readonly Button[] _slotButtons = new Button[GameSlotStore.SlotCount];
        private readonly Text[] _slotLabels = new Text[GameSlotStore.SlotCount];
        private readonly Outline[] _slotOutlines = new Outline[GameSlotStore.SlotCount];
        private Text _ctaLabel;
        private Button _ctaButton;
        private GameObject _optionsPanel;
        private Button _settingsButton;
        private Button _optionsBackButton;
        private Text _masterVolValue;
        private Text _musicVolValue;
        private Text _sfxVolValue;
        private Text _voiceVolValue;
        private Text _mouseSensitivityValue;
        private Text _gamepadSensitivityValue;
        private Text _captionsValue;
        private Text _textScaleValue;
        private Text _cameraShakeValue;
        private RectTransform _titleCrest;
        private RectTransform _adventurePanel;
        private RectTransform _footerBar;
        private Text _brandTitle;
        private Text _galaxySubtitle;
        private Text _storyBlurb;
        private Text _controlsHint;
        private Text _settingsLabel;
        private Text _optionsTitle;
        private Text _optionsSaveHint;
        private float _mouseSensitivity;
        private float _gamepadSensitivity;
        private RectTransform _optionsCard;
        private int _lastOptionsWidth = -1;
        private int _lastOptionsHeight = -1;
        private int _lastHomeWidth = -1;
        private int _lastHomeHeight = -1;
        private float _lastHomeTextScale = -1f;

        private static readonly Color SlotIdleBg = new(0.15f, 0.19f, 0.38f, 0.96f);
        private static readonly Color SlotSelectedBg = new(1f, 0.84f, 0.34f, 1f);
        private static readonly Color SlotBorderIdle = new(0.42f, 0.64f, 0.92f, 0.45f);
        private static readonly Color SlotBorderHot = new(1f, 0.98f, 0.85f, 0.95f);

        private void Awake()
        {
            if (heroRoot != null) _heroRest = heroRoot.localPosition;
            if (worldSelect == null)
            {
                worldSelect = GetComponentInChildren<WorldSelectBoard>();
            }

            if (saveSlots == null)
            {
                saveSlots = GetComponentInChildren<SaveSlotBoard>();
            }

            if (worldSelect != null)
            {
                Destroy(worldSelect);
                worldSelect = null;
            }

            var worldGo = transform.Find("WorldSelect");
            if (worldGo != null)
            {
                Destroy(worldGo.gameObject);
            }

            HideWorldText("Title");
            HideWorldText("Tagline");
            HideWorldText("CTA");
            HideWorldText("Watermark");
            HideWorldText("SaveSlot");
            HideWorldText("WorldSelect");

            if (heroRoot != null)
            {
                heroRoot.localScale = Vector3.one * 1.85f;
                SplatVisualRepair.Repair(heroRoot);
            }

            TempSfxPlayer.Ensure();
            GameSlotStore.LoadIndex();
            saveSlots?.Refresh();
            _mouseSensitivity = PlayerCameraPreferences.GetMouseLookSensitivity(0.11f);
            _gamepadSensitivity = PlayerCameraPreferences.GetGamepadLookMultiplier(1.25f);
            BuildCanvas();
            RefreshSlotUi();
            ConfigureTitleNavigation();
            FocusSelectedSlot();
            RefreshOptionsUi();
        }

        private void HideWorldText(string childName)
        {
            var t = transform.Find(childName);
            if (t != null)
            {
                t.gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (_optionsPanel != null && _optionsPanel.activeSelf)
            {
                ApplyOptionsPanelLayout();
                ApplyHomeTitleLayout();
                if (WasCancelPressed())
                {
                    CloseOptions();
                }

                return;
            }

            if (heroRoot != null)
            {
                heroRoot.localPosition = _heroRest + Vector3.up * (0.28f + Mathf.Sin(Time.time * 2.1f) * 0.12f);
                heroRoot.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.55f) * 7f, 0f);
            }

            ApplyHomeTitleLayout();

            // InputSystemUIInputModule can move selection through the explicit
            // Button navigation graph without raising onClick. Keep the save
            // board, slot label and CTA in sync with that keyboard/controller focus.
            SyncFocusedSaveSlot();

            if (WasOptionsPressed())
            {
                OpenOptions();
                return;
            }

            if (WasStartPressed())
            {
                var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                if (selected != (_ctaButton != null ? _ctaButton.gameObject : null)
                    && selected != (_settingsButton != null ? _settingsButton.gameObject : null))
                {
                    TempSfxPlayer.PlayUiClick();
                    ConfirmSlotAndPlay();
                }
            }

            // Save-slot buttons have an explicit left/right navigation graph.
            // Only use this manual fallback when EventSystem has no selection;
            // otherwise one D-pad/arrow edge can advance twice (once through
            // UI navigation and once through SaveSlotBoard.Nudge).
            if (!HasFocusedMenuControl() && WasLeft())
            {
                NudgeSlot(-1);
            }
            else if (!HasFocusedMenuControl() && WasRight())
            {
                NudgeSlot(1);
            }
        }

        private void BuildCanvas()
        {
            _canvas = RuntimeUiFactory.EnsureOverlayCanvas("UI_HomeMenu", 50);
            var root = _canvas.transform;
            BuildApprovedSplatPortrait(root);

            // Compact top header crest so more aurora mountain sky shines around & beneath it.
            var titleCrest = RuntimeUiFactory.RoundedCard(
                root,
                "TitleCrest",
                new Vector2(0.21f, 0.775f),
                new Vector2(0.79f, 0.962f),
                new Color(0.065f, 0.095f, 0.22f, 0.72f),
                new Color(1f, 0.88f, 0.45f, 0.56f),
                addShadow: true);
            _titleCrest = titleCrest.GetComponent<RectTransform>();

            // Subtle warm storybook rainbow thread along top edge of title crest.
            var ribbonColors = new[]
            {
                new Color(1f, 0.42f, 0.44f, 0.95f),
                new Color(1f, 0.74f, 0.28f, 0.95f),
                new Color(0.45f, 0.90f, 0.52f, 0.95f),
                new Color(0.38f, 0.86f, 1f, 0.95f),
                new Color(0.68f, 0.50f, 1f, 0.95f)
            };
            for (var i = 0; i < ribbonColors.Length; i++)
            {
                var x0 = 0.04f + i * 0.184f;
                var seg = RuntimeUiFactory.Panel(
                    titleCrest,
                    $"RainbowRibbon_{i}",
                    new Vector2(x0, 0.925f),
                    new Vector2(x0 + 0.178f, 0.972f),
                    Vector2.zero,
                    Vector2.zero,
                    ribbonColors[i]);
                RuntimeUiFactory.ApplyRoundedSprite(seg.GetComponent<Image>(), pill: true);
                seg.GetComponent<Image>().raycastTarget = false;
            }

            var brand = RuntimeUiFactory.Label(
                titleCrest,
                "Brand",
                "SPACE & CRAFTS",
                66,
                FontStyle.Bold,
                RuntimeUiFactory.WarmGold,
                TextAnchor.MiddleCenter);
            _brandTitle = brand;
            RuntimeUiFactory.Stretch(brand.rectTransform, 12f, 0f, 12f, 0f);
            brand.rectTransform.anchorMin = new Vector2(0f, 0.44f);
            brand.rectTransform.anchorMax = new Vector2(1f, 0.90f);
            // The crest is intentionally compact; let the title scale down to its
            // bounds at the larger accessibility sizes instead of overflowing it.
            RuntimeUiFactory.SetBestFit(brand, 26, 66);
            RuntimeUiFactory.AddTextShadow(brand, -3.5f, 0.8f);

            var galaxy = RuntimeUiFactory.Label(
                titleCrest,
                "Galaxy",
                "LEVEL 1 OF 10  ·  RAINBOW KINGDOM HUB",
                22,
                FontStyle.Bold,
                RuntimeUiFactory.SkyCyan,
                TextAnchor.MiddleCenter);
            _galaxySubtitle = galaxy;
            RuntimeUiFactory.Stretch(galaxy.rectTransform, 16f, 0f, 16f, 0f);
            galaxy.rectTransform.anchorMin = new Vector2(0f, 0.22f);
            galaxy.rectTransform.anchorMax = new Vector2(1f, 0.45f);
            RuntimeUiFactory.AddTextShadow(galaxy, -2f, 0.7f);

            var blurb = RuntimeUiFactory.Label(
                titleCrest,
                "Blurb",
                "Follow Vesper’s taps to rescue the King; then open nine routes through space.",
                17,
                FontStyle.Normal,
                RuntimeUiFactory.InkLight,
                TextAnchor.MiddleCenter);
            _storyBlurb = blurb;
            RuntimeUiFactory.Stretch(blurb.rectTransform, 24f, 0f, 24f, 0f);
            blurb.rectTransform.anchorMin = new Vector2(0f, 0.04f);
            blurb.rectTransform.anchorMax = new Vector2(1f, 0.23f);

            // Clean rounded bottom Save Dock — compact so Splat & Rainbow Gateway shine above it.
            var panel = RuntimeUiFactory.RoundedCard(
                root,
                "BrandPanel",
                new Vector2(0.11f, 0.062f),
                new Vector2(0.89f, 0.315f),
                RuntimeUiFactory.NavySurface,
                new Color(1f, 0.85f, 0.42f, 0.58f),
                addShadow: true);
            _adventurePanel = panel.GetComponent<RectTransform>();

            var choose = RuntimeUiFactory.Label(
                panel,
                "Choose",
                "CHOOSE AN ADVENTURE SLOT",
                18,
                FontStyle.Bold,
                RuntimeUiFactory.SkyCyan,
                TextAnchor.MiddleCenter);
            RuntimeUiFactory.Stretch(choose.rectTransform, 0f, 0f, 0f, 0f);
            choose.rectTransform.anchorMin = new Vector2(0f, 0.80f);
            choose.rectTransform.anchorMax = new Vector2(1f, 0.96f);

            for (var i = 0; i < GameSlotStore.SlotCount; i++)
            {
                var idx = i;
                var x0 = 0.035f + i * 0.318f;
                var btn = RuntimeUiFactory.MakeButton(
                    panel,
                    $"Slot{i}",
                    $"Slot {i + 1}",
                    new Vector2(x0, 0.40f),
                    new Vector2(x0 + 0.294f, 0.78f),
                    Vector2.zero,
                    Vector2.zero,
                    SlotIdleBg,
                    RuntimeUiFactory.InkLight,
                    18);
                _slotButtons[i] = btn;
                _slotLabels[i] = btn.GetComponentInChildren<Text>();
                if (_slotLabels[i] != null)
                {
                    RuntimeUiFactory.SetBestFit(_slotLabels[i], 14, 18);
                }

                var outline = btn.gameObject.AddComponent<Outline>();
                outline.effectColor = SlotBorderIdle;
                outline.effectDistance = new Vector2(2f, -2f);
                _slotOutlines[i] = outline;

                btn.onClick.AddListener(() => SelectSlot(idx));
            }

            _ctaButton = RuntimeUiFactory.MakeButton(
                panel,
                "CTA",
                "▶  NEW GAME  ·  Rainbow Kingdom",
                new Vector2(0.24f, 0.08f),
                new Vector2(0.76f, 0.34f),
                Vector2.zero,
                Vector2.zero,
                RuntimeUiFactory.CoralCta,
                Color.white,
                24);
            _ctaLabel = _ctaButton.GetComponentInChildren<Text>();
            RuntimeUiFactory.AddTextShadow(_ctaLabel, -2f, 0.5f);
            _ctaButton.onClick.AddListener(ConfirmSlotAndPlay);

            // Clean bottom footer strip (controls hint + prominent Settings pill)
            var footerBar = RuntimeUiFactory.RoundedCard(
                root,
                "FooterBar",
                new Vector2(0.11f, 0.012f),
                new Vector2(0.75f, 0.054f),
                new Color(0.06f, 0.08f, 0.18f, 0.80f),
                new Color(1f, 1f, 1f, 0.14f),
                addShadow: false,
                pill: true);
            _footerBar = footerBar.GetComponent<RectTransform>();
            var hint = RuntimeUiFactory.Label(
                footerBar,
                "Hint",
                "CLICK SLOT → CLICK NEW GAME/CONTINUE • ARROWS/D-PAD MOVE • ENTER/A • O/Y SETTINGS",
                16,
                FontStyle.Bold,
                RuntimeUiFactory.InkMuted,
                TextAnchor.MiddleCenter);
            _controlsHint = hint;
            RuntimeUiFactory.Stretch(hint.rectTransform, 14f, 0f, 14f, 0f);
            RuntimeUiFactory.SetBestFit(hint, 9, 16);

            _settingsButton = RuntimeUiFactory.MakeButton(
                root,
                "Settings",
                "⚙  SETTINGS",
                new Vector2(0.77f, 0.012f),
                new Vector2(0.89f, 0.056f),
                Vector2.zero,
                Vector2.zero,
                RuntimeUiFactory.NavyElevated,
                RuntimeUiFactory.WarmGold,
                16);
            _settingsLabel = _settingsButton.GetComponentInChildren<Text>();
            var settingsOutline = _settingsButton.gameObject.AddComponent<Outline>();
            settingsOutline.effectColor = new Color(1f, 0.84f, 0.34f, 0.55f);
            settingsOutline.effectDistance = new Vector2(1.5f, -1.5f);
            _settingsButton.onClick.AddListener(OpenOptions);

            ConfigureTitleNavigation();
            BuildOptionsPanel(root);
            ApplyHomeTitleLayout();
        }

        private void ApplyHomeTitleLayout()
        {
            if (_titleCrest == null || _footerBar == null)
            {
                return;
            }

            var scale = AccessibilityPreferences.TextScale;
            if (Screen.width == _lastHomeWidth && Screen.height == _lastHomeHeight
                && Mathf.Approximately(scale, _lastHomeTextScale))
            {
                return;
            }

            _lastHomeWidth = Screen.width;
            _lastHomeHeight = Screen.height;
            _lastHomeTextScale = scale;
            var portrait = Screen.height > Screen.width * 1.15f;

            if (portrait)
            {
                // A portrait screen needs a wider, taller crest so the 200% title,
                // level identity, and story prompt have distinct readable bands.
                _titleCrest.anchorMin = new Vector2(0.04f, 0.71f);
                _titleCrest.anchorMax = new Vector2(0.96f, 0.99f);
                if (_adventurePanel != null)
                {
                    // Reserve the bottom strip for controls and settings at phone height.
                    _adventurePanel.anchorMin = new Vector2(0.11f, 0.15f);
                    _adventurePanel.anchorMax = new Vector2(0.89f, 0.39f);
                }
                if (_brandTitle != null)
                {
                    _brandTitle.rectTransform.anchorMin = new Vector2(0f, 0.54f);
                    _brandTitle.rectTransform.anchorMax = new Vector2(1f, 0.92f);
                    RuntimeUiFactory.SetBestFit(_brandTitle, 12, 66);
                }

                if (_galaxySubtitle != null)
                {
                    _galaxySubtitle.rectTransform.anchorMin = new Vector2(0f, 0.32f);
                    _galaxySubtitle.rectTransform.anchorMax = new Vector2(1f, 0.53f);
                    RuntimeUiFactory.SetBestFit(_galaxySubtitle, 7, 22);
                }

                if (_storyBlurb != null)
                {
                    _storyBlurb.rectTransform.anchorMin = new Vector2(0f, 0.04f);
                    _storyBlurb.rectTransform.anchorMax = new Vector2(1f, 0.31f);
                    RuntimeUiFactory.SetBestFit(_storyBlurb, 7, 17);
                }

                _footerBar.anchorMin = new Vector2(0.04f, 0.01f);
                _footerBar.anchorMax = new Vector2(0.73f, 0.095f);
                if (_controlsHint != null)
                {
                    RuntimeUiFactory.Stretch(_controlsHint.rectTransform, 6f, 0f, 6f, 0f);
                    RuntimeUiFactory.SetBestFit(_controlsHint, 7, 16);
                }

                if (_settingsButton != null)
                {
                    var settingsRect = _settingsButton.GetComponent<RectTransform>();
                    settingsRect.anchorMin = new Vector2(0.75f, 0.01f);
                    settingsRect.anchorMax = new Vector2(0.96f, 0.095f);
                    if (_settingsLabel != null)
                    {
                        _settingsLabel.text = "SETTINGS";
                        RuntimeUiFactory.SetBestFit(_settingsLabel, 7, 16);
                    }
                }
            }
            else
            {
                _titleCrest.anchorMin = new Vector2(0.21f, 0.775f);
                _titleCrest.anchorMax = new Vector2(0.79f, 0.962f);
                if (_adventurePanel != null)
                {
                    _adventurePanel.anchorMin = new Vector2(0.11f, 0.062f);
                    _adventurePanel.anchorMax = new Vector2(0.89f, 0.315f);
                }
                if (_brandTitle != null)
                {
                    _brandTitle.rectTransform.anchorMin = new Vector2(0f, 0.44f);
                    _brandTitle.rectTransform.anchorMax = new Vector2(1f, 0.90f);
                    RuntimeUiFactory.SetBestFit(_brandTitle, 26, 66);
                }

                if (_galaxySubtitle != null)
                {
                    _galaxySubtitle.rectTransform.anchorMin = new Vector2(0f, 0.22f);
                    _galaxySubtitle.rectTransform.anchorMax = new Vector2(1f, 0.45f);
                    RuntimeUiFactory.SetBestFit(_galaxySubtitle, 7, 22);
                }

                if (_storyBlurb != null)
                {
                    _storyBlurb.rectTransform.anchorMin = new Vector2(0f, 0.04f);
                    _storyBlurb.rectTransform.anchorMax = new Vector2(1f, 0.23f);
                    RuntimeUiFactory.SetBestFit(_storyBlurb, 7, 17);
                }

                _footerBar.anchorMin = new Vector2(0.11f, 0.012f);
                _footerBar.anchorMax = new Vector2(0.75f, 0.054f);
                if (_controlsHint != null)
                {
                    RuntimeUiFactory.Stretch(_controlsHint.rectTransform, 14f, 0f, 14f, 0f);
                    RuntimeUiFactory.SetBestFit(_controlsHint, 9, 16);
                }

                if (_settingsButton != null)
                {
                    var settingsRect = _settingsButton.GetComponent<RectTransform>();
                    settingsRect.anchorMin = new Vector2(0.77f, 0.012f);
                    settingsRect.anchorMax = new Vector2(0.89f, 0.056f);
                    if (_settingsLabel != null)
                    {
                        _settingsLabel.text = "SETTINGS";
                        RuntimeUiFactory.SetBestFit(_settingsLabel, 8, 16);
                    }
                }
            }
        }

        private void BuildApprovedSplatPortrait(Transform canvasRoot)
        {
            var portrait = Resources.Load<Sprite>("Characters/SplatApprovedCapEyePortrait")
                ?? Resources.Load<Sprite>("Characters/SplatApprovedConceptCapEye");
            if (portrait == null)
            {
                return;
            }

            if (heroRoot != null)
            {
                var legacyRenderers = heroRoot.GetComponentsInChildren<Renderer>(true);
                for (var i = 0; i < legacyRenderers.Length; i++)
                {
                    if (legacyRenderers[i] != null)
                    {
                        legacyRenderers[i].enabled = false;
                    }
                }
            }

            var artwork = RuntimeUiFactory.Panel(
                canvasRoot,
                "HomeSplatApprovedPortrait",
                new Vector2(0.36f, 0.355f),
                new Vector2(0.64f, 0.705f),
                Vector2.zero,
                Vector2.zero,
                Color.white);
            var image = artwork.GetComponent<Image>();
            image.sprite = portrait;
            image.type = Image.Type.Simple;
            image.color = Color.white;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        private void BuildOptionsPanel(Transform root)
        {
            _optionsPanel = RuntimeUiFactory.Panel(
                root,
                "CameraOptionsOverlay",
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero,
                new Color(0.02f, 0.03f, 0.09f, 0.78f)).gameObject;

            var card = RuntimeUiFactory.RoundedCard(
                _optionsPanel.transform,
                "CameraOptionsPanel",
                new Vector2(0.20f, 0.11f),
                new Vector2(0.80f, 0.89f),
                RuntimeUiFactory.NavyDeep,
                new Color(1f, 0.85f, 0.42f, 0.72f),
                addShadow: true);
            _optionsCard = card.GetComponent<RectTransform>();
            ApplyOptionsPanelLayout();

            var title = RuntimeUiFactory.Label(
                card,
                "OptionsTitle",
                "SETTINGS  ·  AUDIO, CAMERA & ACCESSIBILITY",
                30,
                FontStyle.Bold,
                RuntimeUiFactory.WarmGold,
                TextAnchor.MiddleCenter);
            _optionsTitle = title;
            RuntimeUiFactory.SetBestFit(title, 20, 30);
            title.rectTransform.anchorMin = new Vector2(0.06f, 0.85f);
            title.rectTransform.anchorMax = new Vector2(0.94f, 0.96f);

            CreateOptionRow(card, "MasterVol", "MASTER VOLUME", 0.72f, out _masterVolValue,
                d => AdjustMasterVolume(d));
            CreateOptionRow(card, "MusicVol", "MUSIC VOLUME", 0.63f, out _musicVolValue,
                d => AdjustMusicVolume(d));
            CreateOptionRow(card, "SfxVol", "SFX VOLUME", 0.54f, out _sfxVolValue,
                d => AdjustSfxVolume(d));
            CreateOptionRow(card, "VoiceVol", "VOICE VOLUME", 0.45f, out _voiceVolValue,
                d => AdjustVoiceVolume(d));
            CreateOptionRow(card, "MouseSensitivity", "MOUSE LOOK", 0.36f, out _mouseSensitivityValue,
                d => AdjustMouseSensitivity(d));
            CreateOptionRow(card, "GamepadSensitivity", "CONTROLLER LOOK", 0.27f, out _gamepadSensitivityValue,
                d => AdjustGamepadSensitivity(d));

            var captionsButton = RuntimeUiFactory.MakeButton(card, "CaptionsButton", "CAPTIONS: ON",
                new Vector2(0.04f, 0.085f), new Vector2(0.34f, 0.155f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, RuntimeUiFactory.WarmGold, 15);
            _captionsValue = captionsButton.GetComponentInChildren<Text>();
            captionsButton.onClick.AddListener(ToggleCaptions);

            var textScaleButton = RuntimeUiFactory.MakeButton(card, "TextScaleButton", "TEXT SIZE: 100%",
                new Vector2(0.35f, 0.085f), new Vector2(0.65f, 0.155f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, RuntimeUiFactory.WarmGold, 15);
            _textScaleValue = textScaleButton.GetComponentInChildren<Text>();
            textScaleButton.onClick.AddListener(CycleTextScale);

            var cameraShakeButton = RuntimeUiFactory.MakeButton(card, "ReduceCameraShakeButton", "REDUCE SHAKE: OFF",
                new Vector2(0.66f, 0.085f), new Vector2(0.96f, 0.155f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, RuntimeUiFactory.WarmGold, 15);
            _cameraShakeValue = cameraShakeButton.GetComponentInChildren<Text>();
            cameraShakeButton.onClick.AddListener(ToggleReducedCameraShake);
            RefreshCameraShakeSetting();

            var saveHint = RuntimeUiFactory.Label(
                card,
                "OptionsSaveHint",
                "Audio, camera, and accessibility settings save automatically.",
                15,
                FontStyle.Normal,
                RuntimeUiFactory.InkMuted,
                TextAnchor.MiddleCenter);
            _optionsSaveHint = saveHint;
            RuntimeUiFactory.SetBestFit(saveHint, 10, 15);
            saveHint.rectTransform.anchorMin = new Vector2(0.08f, 0.16f);
            saveHint.rectTransform.anchorMax = new Vector2(0.92f, 0.20f);
            ApplyOptionsTextLayout(Screen.height > Screen.width * 1.15f);

            _optionsBackButton = RuntimeUiFactory.MakeButton(
                card,
                "OptionsBack",
                "DONE",
                new Vector2(0.34f, 0.02f),
                new Vector2(0.66f, 0.075f),
                Vector2.zero,
                Vector2.zero,
                RuntimeUiFactory.CoralCta,
                Color.white,
                20);
            _optionsBackButton.onClick.AddListener(CloseOptions);
            RuntimeUiFactory.ConfigureDirectionalNavigation(card);
            _optionsPanel.SetActive(false);
        }

        private static void CreateOptionRow(Transform parent, string name, string caption, float bottom,
            out Text valueLabel, System.Action<float> adjust)
        {
            const float rowHeight = 0.075f;
            var top = bottom + rowHeight;
            var label = RuntimeUiFactory.Label(parent, name + "Label", caption, 18, FontStyle.Bold,
                RuntimeUiFactory.InkLight, TextAnchor.MiddleLeft);
            RuntimeUiFactory.SetBestFit(label, 12, 18);
            label.rectTransform.anchorMin = new Vector2(0.07f, bottom);
            label.rectTransform.anchorMax = new Vector2(0.46f, top);

            var minus = RuntimeUiFactory.MakeButton(
                parent,
                name + "Minus",
                "−",
                new Vector2(0.48f, bottom + 0.008f),
                new Vector2(0.58f, top - 0.008f),
                Vector2.zero,
                Vector2.zero,
                RuntimeUiFactory.NavyElevated,
                Color.white,
                24);
            minus.onClick.AddListener(() => adjust(-1f));

            var value = RuntimeUiFactory.Label(parent, name + "Value", "", 20, FontStyle.Bold,
                RuntimeUiFactory.SkyCyan, TextAnchor.MiddleCenter);
            RuntimeUiFactory.SetBestFit(value, 12, 20);
            value.rectTransform.anchorMin = new Vector2(0.59f, bottom);
            value.rectTransform.anchorMax = new Vector2(0.81f, top);
            valueLabel = value;

            var plus = RuntimeUiFactory.MakeButton(
                parent,
                name + "Plus",
                "+",
                new Vector2(0.82f, bottom + 0.008f),
                new Vector2(0.92f, top - 0.008f),
                Vector2.zero,
                Vector2.zero,
                RuntimeUiFactory.NavyElevated,
                Color.white,
                24);
            plus.onClick.AddListener(() => adjust(1f));
        }

        private void RefreshOptionsUi()
        {
            if (_masterVolValue != null)
            {
                _masterVolValue.text = $"{Mathf.RoundToInt(AudioPreferences.MasterVolume * 100f)}%";
            }

            if (_musicVolValue != null)
            {
                _musicVolValue.text = $"{Mathf.RoundToInt(AudioPreferences.MusicVolume * 100f)}%";
            }

            if (_sfxVolValue != null)
            {
                _sfxVolValue.text = $"{Mathf.RoundToInt(AudioPreferences.SfxVolume * 100f)}%";
            }

            if (_voiceVolValue != null)
            {
                _voiceVolValue.text = $"{Mathf.RoundToInt(AudioPreferences.VoiceVolume * 100f)}%";
            }

            if (_mouseSensitivityValue != null)
            {
                _mouseSensitivityValue.text = $"{_mouseSensitivity:0.00}° / px";
            }

            if (_gamepadSensitivityValue != null)
            {
                _gamepadSensitivityValue.text = $"{_gamepadSensitivity:0.0}×";
            }

            if (_captionsValue != null)
            {
                _captionsValue.text = AccessibilityPreferences.CaptionsEnabled ? "CAPTIONS: ON" : "CAPTIONS: OFF";
            }

            if (_textScaleValue != null)
            {
                _textScaleValue.text = $"TEXT SIZE: {Mathf.RoundToInt(AccessibilityPreferences.TextScale * 100f)}%";
            }

            RefreshCameraShakeSetting();
        }

        private void ToggleReducedCameraShake()
        {
            PlayerCameraPreferences.SetReduceCameraShake(!PlayerCameraPreferences.ReduceCameraShake);
            RefreshCameraShakeSetting();
        }

        private void RefreshCameraShakeSetting()
        {
            if (_cameraShakeValue != null)
            {
                _cameraShakeValue.text = PlayerCameraPreferences.ReduceCameraShake
                    ? "REDUCE SHAKE: ON"
                    : "REDUCE SHAKE: OFF";
            }
        }

        private void AdjustMasterVolume(float direction)
        {
            AudioPreferences.MasterVolume = Mathf.Round((AudioPreferences.MasterVolume + direction * 0.1f) * 10f) / 10f;
            RefreshOptionsUi();
        }

        private void AdjustMusicVolume(float direction)
        {
            AudioPreferences.MusicVolume = Mathf.Round((AudioPreferences.MusicVolume + direction * 0.1f) * 10f) / 10f;
            RefreshOptionsUi();
        }

        private void AdjustSfxVolume(float direction)
        {
            AudioPreferences.SfxVolume = Mathf.Round((AudioPreferences.SfxVolume + direction * 0.1f) * 10f) / 10f;
            RefreshOptionsUi();
        }

        private void AdjustVoiceVolume(float direction)
        {
            AudioPreferences.VoiceVolume = Mathf.Round((AudioPreferences.VoiceVolume + direction * 0.1f) * 10f) / 10f;
            RefreshOptionsUi();
        }

        private void AdjustMouseSensitivity(float direction)
        {
            _mouseSensitivity = Mathf.Clamp(_mouseSensitivity + direction * 0.01f, 0.02f, 0.4f);
            PlayerCameraPreferences.SetMouseLookSensitivity(_mouseSensitivity);
            RefreshOptionsUi();
        }

        private void AdjustGamepadSensitivity(float direction)
        {
            _gamepadSensitivity = Mathf.Clamp(_gamepadSensitivity + direction * 0.1f, 0.5f, 2.5f);
            PlayerCameraPreferences.SetGamepadLookMultiplier(_gamepadSensitivity);
            RefreshOptionsUi();
        }

        private void ToggleCaptions()
        {
            AccessibilityPreferences.SetCaptionsEnabled(!AccessibilityPreferences.CaptionsEnabled);
            RefreshOptionsUi();
        }

        private void CycleTextScale()
        {
            AccessibilityPreferences.SetTextScale(AccessibilityPreferences.NextTextScale);
            RefreshOptionsUi();
        }

        private void OpenOptions()
        {
            if (_optionsPanel == null)
            {
                return;
            }

            ApplyOptionsPanelLayout();
            RefreshOptionsUi();
            _optionsPanel.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(_optionsBackButton != null ? _optionsBackButton.gameObject : null);
        }

        private void ApplyOptionsPanelLayout()
        {
            if (_optionsCard == null || (Screen.width == _lastOptionsWidth && Screen.height == _lastOptionsHeight))
            {
                return;
            }

            _lastOptionsWidth = Screen.width;
            _lastOptionsHeight = Screen.height;
            var portraitLayout = Screen.height > Screen.width * 1.15f;
            _optionsCard.anchorMin = new Vector2(portraitLayout ? 0.04f : 0.20f, 0.11f);
            _optionsCard.anchorMax = new Vector2(portraitLayout ? 0.96f : 0.80f, 0.89f);
            ApplyOptionsTextLayout(portraitLayout);
            // The explicit directional graph is based on button positions. Rebuild it
            // after the responsive reflow so keyboard/controller focus follows the
            // controls in the new portrait or landscape layout.
            if (_optionsPanel != null)
            {
                RuntimeUiFactory.ConfigureDirectionalNavigation(_optionsPanel.transform);
            }
        }

        private void ApplyOptionsTextLayout(bool portraitLayout)
        {
            if (_optionsTitle != null)
            {
                _optionsTitle.text = portraitLayout
                    ? "GAME SETTINGS"
                    : "SETTINGS  ·  AUDIO, CAMERA & ACCESSIBILITY";
            }

            if (_optionsSaveHint != null)
            {
                _optionsSaveHint.text = portraitLayout
                    ? "SETTINGS SAVE AUTOMATICALLY"
                    : "Audio, camera, and accessibility settings save automatically.";
            }
        }

        private void CloseOptions()
        {
            if (_optionsPanel != null)
            {
                _optionsPanel.SetActive(false);
            }

            TempSfxPlayer.PlayUiBack();
            FocusSelectedSlot();
        }

        private void ConfigureTitleNavigation()
        {
            if (_ctaButton == null || _settingsButton == null)
            {
                return;
            }

            for (var i = 0; i < _slotButtons.Length; i++)
            {
                if (_slotButtons[i] == null) continue;
                var navigation = new Navigation { mode = Navigation.Mode.Explicit };
                navigation.selectOnLeft = _slotButtons[(i + _slotButtons.Length - 1) % _slotButtons.Length];
                navigation.selectOnRight = _slotButtons[(i + 1) % _slotButtons.Length];
                navigation.selectOnUp = _ctaButton;
                navigation.selectOnDown = _ctaButton;
                _slotButtons[i].navigation = navigation;
            }

            var ctaNavigation = new Navigation { mode = Navigation.Mode.Explicit };
            ctaNavigation.selectOnUp = GetSelectedSlotButton();
            ctaNavigation.selectOnDown = _settingsButton;
            ctaNavigation.selectOnLeft = _ctaButton;
            ctaNavigation.selectOnRight = _ctaButton;
            _ctaButton.navigation = ctaNavigation;

            var settingsNavigation = new Navigation { mode = Navigation.Mode.Explicit };
            settingsNavigation.selectOnUp = _ctaButton;
            settingsNavigation.selectOnDown = GetSelectedSlotButton();
            settingsNavigation.selectOnLeft = _settingsButton;
            settingsNavigation.selectOnRight = _settingsButton;
            _settingsButton.navigation = settingsNavigation;
        }

        private Button GetSelectedSlotButton()
        {
            var selected = saveSlots != null ? saveSlots.Selected : 0;
            return _slotButtons[Mathf.Clamp(selected, 0, _slotButtons.Length - 1)];
        }

        private void FocusSelectedSlot()
        {
            var button = GetSelectedSlotButton();
            if (button != null)
            {
                EventSystem.current?.SetSelectedGameObject(button.gameObject);
            }
        }

        private void SyncFocusedSaveSlot()
        {
            var selectedObject = EventSystem.current != null
                ? EventSystem.current.currentSelectedGameObject
                : null;
            if (selectedObject == null || saveSlots == null)
            {
                return;
            }

            for (var i = 0; i < _slotButtons.Length; i++)
            {
                if (_slotButtons[i] != null && _slotButtons[i].gameObject == selectedObject
                    && saveSlots.Selected != i)
                {
                    SelectSlot(i);
                    return;
                }
            }
        }

        private static bool HasFocusedMenuControl()
        {
            return EventSystem.current != null
                && EventSystem.current.currentSelectedGameObject != null;
        }

        private void SelectSlot(int idx)
        {
            while (saveSlots != null && saveSlots.Selected != idx)
            {
                saveSlots.Nudge(idx > saveSlots.Selected ? 1 : -1);
            }

            RefreshSlotUi();
            ConfigureTitleNavigation();
        }

        private void RefreshSlotUi()
        {
            var selected = saveSlots != null ? saveSlots.Selected : 0;
            for (var i = 0; i < GameSlotStore.SlotCount; i++)
            {
                if (_slotLabels[i] == null)
                {
                    continue;
                }

                var isSelected = i == selected;
                var occupied = GameSlotStore.Index.slots[i].occupied;
                var summary = occupied
                    ? GameSlotStore.DescribeSlot(i)
                    : $"Slot {i + 1}  ·  Empty — New Game";
                _slotLabels[i].text = isSelected ? $"★  {summary}" : summary;
                _slotLabels[i].color = isSelected ? RuntimeUiFactory.InkDark : RuntimeUiFactory.InkLight;

                if (_slotButtons[i] != null)
                {
                    RuntimeUiFactory.SetButtonColors(_slotButtons[i], isSelected ? SlotSelectedBg : SlotIdleBg);
                }

                if (_slotOutlines[i] != null)
                {
                    _slotOutlines[i].effectColor = isSelected ? SlotBorderHot : SlotBorderIdle;
                }
            }

            var empty = saveSlots == null || saveSlots.SelectedIsEmpty;
            if (_ctaLabel != null)
            {
                _ctaLabel.text = empty ? "▶  NEW GAME  ·  Rainbow Kingdom" : "▶  CONTINUE ADVENTURE";
            }
        }

        private void NudgeSlot(int delta)
        {
            TempSfxPlayer.PlayUiHover();
            saveSlots?.Nudge(delta);
            RefreshSlotUi();
            ConfigureTitleNavigation();
            FocusSelectedSlot();
        }

        public void ConfirmSlotAndPlay()
        {
            SyncFocusedSaveSlot();
            var slot = saveSlots != null ? saveSlots.Selected : 0;
            if (saveSlots == null || saveSlots.SelectedIsEmpty)
            {
                GameSlotStore.StartNewGame(slot, $"Splat {slot + 1}");
                if (openWithStoryOnNewGame)
                {
                    BeginOpeningStory();
                    return;
                }

                LoadArrival();
                return;
            }

            if (!GameSlotStore.ContinueSlot(slot))
            {
                // An occupied slot that cannot be continued must never be
                // converted into a new game from the Continue action.
                Debug.LogError($"[Space & Crafts] Could not continue occupied save slot {slot + 1}; the save was kept.");
                if (_ctaLabel != null)
                {
                    _ctaLabel.text = "LOAD FAILED — SAVE KEPT";
                }

                return;
            }

            var progress = PlayerProgressSave.Current;
            var resumeScene = progress.continueSceneId;
            if (!string.IsNullOrWhiteSpace(resumeScene)
                && Application.CanStreamedLevelBeLoaded(resumeScene))
            {
                SceneManager.LoadScene(resumeScene);
                return;
            }

            var world = progress.lastPlayedWorldId;
            if (!string.IsNullOrWhiteSpace(world)
                && progress.completedWorldIds != null
                && progress.completedWorldIds.Contains(world)
                && Application.CanStreamedLevelBeLoaded("WorkshopHub"))
            {
                SceneManager.LoadScene("WorkshopHub");
                return;
            }

            if (!string.IsNullOrEmpty(world) && Application.CanStreamedLevelBeLoaded(world))
            {
                SceneManager.LoadScene(world);
                return;
            }

            LoadArrival();
        }

        public void PlayArrival() => ConfirmSlotAndPlay();

        private void BeginOpeningStory()
        {
            HideHomeMenuForStory();
            OpeningStoryPresenter.BeginFromMenu();
        }

        /// <summary>Open the story presentation without selecting or creating a save slot.</summary>
        public void PreviewOpeningStoryWithoutSave()
        {
            HideHomeMenuForStory();
            OpeningStoryPresenter.BeginFromMenu();
        }

        private void HideHomeMenuForStory()
        {
            if (titleRoot != null) titleRoot.gameObject.SetActive(false);
            if (heroRoot != null) heroRoot.gameObject.SetActive(false);
            if (ctaRoot != null) ctaRoot.gameObject.SetActive(false);
            var watermark = transform.Find("Watermark");
            if (watermark != null) watermark.gameObject.SetActive(false);
            var saveLabel = transform.Find("SaveSlot");
            if (saveLabel != null) saveLabel.gameObject.SetActive(false);
            if (_canvas != null)
            {
                _canvas.gameObject.SetActive(false);
            }

            enabled = false;
        }

        private void LoadArrival()
        {
            if (!string.IsNullOrEmpty(playSceneName) && Application.CanStreamedLevelBeLoaded(playSceneName))
            {
                SceneManager.LoadScene(playSceneName);
                return;
            }

            if (worldSelect != null)
            {
                worldSelect.ConfirmSelection();
                return;
            }

            SceneManager.LoadScene("RainbowWorld_Arrival");
        }

        private static bool WasStartPressed()
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.JoystickButton0))
            {
                return true;
            }

            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            {
                return true;
            }

            var pad = Gamepad.current;
            return pad != null && pad.buttonSouth.wasPressedThisFrame;
        }

        private static bool WasCancelPressed()
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1))
            {
                return true;
            }

            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                return true;
            }

            var pad = Gamepad.current;
            return pad != null && pad.buttonEast.wasPressedThisFrame;
        }

        private static bool WasOptionsPressed()
        {
            if (Input.GetKeyDown(KeyCode.O))
            {
                return true;
            }

            var kb = Keyboard.current;
            if (kb != null && kb.oKey.wasPressedThisFrame)
            {
                return true;
            }

            var pad = Gamepad.current;
            return pad != null && pad.buttonNorth.wasPressedThisFrame;
        }

        private static bool WasLeft()
        {
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
            {
                return true;
            }

            var kb = Keyboard.current;
            if (kb != null && (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame))
            {
                return true;
            }

            var pad = Gamepad.current;
            return pad != null && (pad.dpad.left.wasPressedThisFrame || pad.leftStick.left.wasPressedThisFrame);
        }

        private static bool WasRight()
        {
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
            {
                return true;
            }

            var kb = Keyboard.current;
            if (kb != null && (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame))
            {
                return true;
            }

            var pad = Gamepad.current;
            return pad != null && (pad.dpad.right.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame);
        }
    }
}
