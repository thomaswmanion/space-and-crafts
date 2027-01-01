using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SpaceAndCrafts.UI
{
    /// <summary>
    /// Nintendo-style gameplay Pause & Settings overlay (Esc / Gamepad Start or
    /// top-right Pause pill). Pauses time, ducks music, restores cursor cleanly,
    /// and exposes Audio, Camera, and Accessibility settings in-world.
    /// </summary>
    public sealed class GameplayPauseMenu : MonoBehaviour
    {
        public static bool IsPaused { get; private set; }

        private Canvas _canvas;
        private GameObject _pauseChip;
        private GameObject _overlay;
        private GameObject _mainCard;
        private GameObject _settingsCard;
        private ArrivalFieldJournal _journal;
        private PortableCraftSelection _portable;
        private InputRebindPanel _controlsPanel;
        private Button _resumeBtn;
        private Button _settingsBtn;
        private Button _settingsDoneBtn;
        private Text _playtimeLabel;
        private Text _masterVal;
        private Text _musicVal;
        private Text _sfxVal;
        private Text _voiceVal;
        private Text _mouseVal;
        private Text _padVal;
        private Text _cameraShakeVal;
        private Text _captionsVal;
        private Text _textScaleVal;
        private InputActionAsset _pauseActionAsset;
        private InputAction _pauseAction;
        private CursorLockMode _prevCursorLock;
        private bool _prevCursorVisible;
        private float _prevTimeScale = 1f;
        private bool _cinematicHudSuppressed;
        private int _lastMainLayoutWidth = -1;
        private int _lastMainLayoutHeight = -1;
        private int _lastSettingsLayoutWidth = -1;
        private int _lastSettingsLayoutHeight = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void HookSceneLoaded()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureForScene(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode _)
        {
            IsPaused = false;
            Time.timeScale = 1f;
            AudioPreferences.SetPauseDucked(false);
            EnsureForScene(scene);
        }

        private static void EnsureForScene(Scene scene)
        {
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.name))
            {
                return;
            }

            if (scene.name.Contains("HomeMenu") || scene.name.Contains("WorkshopHub"))
            {
                return;
            }

            var existing = FindAnyObjectByType<GameplayPauseMenu>();
            if (existing != null)
            {
                if (existing.GetComponent<GameplayCaptionHud>() == null)
                {
                    existing.gameObject.AddComponent<GameplayCaptionHud>();
                }
                if (existing.GetComponent<CombatThreatHud>() == null)
                {
                    existing.gameObject.AddComponent<CombatThreatHud>();
                }
                if (existing.GetComponent<RattleEncounterHud>() == null)
                {
                    existing.gameObject.AddComponent<RattleEncounterHud>();
                }
                if (existing.GetComponent<CheckpointRecoveryHud>() == null)
                    existing.gameObject.AddComponent<CheckpointRecoveryHud>();
                return;
            }

            var go = new GameObject("SYS_GameplayPauseMenu");
            go.AddComponent<GameplayPauseMenu>();
            go.AddComponent<GameplayCaptionHud>();
            go.AddComponent<CombatThreatHud>();
            go.AddComponent<RattleEncounterHud>();
            go.AddComponent<CheckpointRecoveryHud>();
        }

        private void Awake()
        {
            BuildUi();
        }

        private void OnEnable()
        {
            GameplayCinematicHudVisibility.RegisterPauseMenu(this);
        }

        private void OnDisable()
        {
            GameplayCinematicHudVisibility.UnregisterPauseMenu(this);
            if (IsPaused)
            {
                ForceUnpause();
            }
        }

        private void OnDestroy()
        {
            if (IsPaused)
            {
                ForceUnpause();
            }

            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
            }
        }

        private void Update()
        {
            ApplyMainPauseLayout(false);
            ApplySettingsLayout(false);
            if (_journal != null && _journal.IsOpen) _journal.Resize();
            if (InputRebindPanel.SuppressPauseToggle) return;
            if (IsPaused && WasBackButtonPressed())
            {
                if (_portable != null && _portable.IsOpen)
                {
                    ClosePortable();
                }
                else if (_journal != null && _journal.IsOpen)
                {
                    CloseJournal();
                }
                else if (_controlsPanel != null && _controlsPanel.IsOpen)
                {
                    CloseControls();
                }
                else if (_settingsCard != null && _settingsCard.activeSelf)
                {
                    CloseSettings();
                }
                else
                {
                    Resume();
                }

                return;
            }

            if (WasPauseTogglePressed())
            {
                if (!IsPaused)
                {
                    OpenPause();
                }
                else if (_portable != null && _portable.IsOpen)
                {
                    ClosePortable();
                }
                else if (_journal != null && _journal.IsOpen)
                {
                    CloseJournal();
                }
                else if (_controlsPanel != null && _controlsPanel.IsOpen)
                {
                    CloseControls();
                }
                else if (_settingsCard != null && _settingsCard.activeSelf)
                {
                    CloseSettings();
                }
                else
                {
                    Resume();
                }
            }
        }

        public void OpenPause()
        {
            if (IsPaused || _overlay == null)
            {
                return;
            }

            IsPaused = true;
            _prevTimeScale = Time.timeScale > 0.01f ? Time.timeScale : 1f;
            _prevCursorLock = Cursor.lockState;
            _prevCursorVisible = Cursor.visible;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            AudioPreferences.SetPauseDucked(true);
            TempSfxPlayer.PlayUiClick();

            if (_playtimeLabel != null) _playtimeLabel.text = LocalPlayClock.PauseSummary;
            _overlay.SetActive(true);
            if (_mainCard != null) _mainCard.SetActive(true);
            if (_settingsCard != null) _settingsCard.SetActive(false);
            _journal?.Hide();
            _portable?.Hide();
            if (_pauseChip != null) _pauseChip.SetActive(false);
            EventSystem.current?.SetSelectedGameObject(_resumeBtn != null ? _resumeBtn.gameObject : null);
        }

        public void SetCinematicHudSuppressed(bool suppressed)
        {
            _cinematicHudSuppressed = suppressed;
            if (_pauseChip != null && !IsPaused)
            {
                _pauseChip.SetActive(!suppressed);
            }
        }

        public void Resume()
        {
            if (!IsPaused)
            {
                return;
            }

            TempSfxPlayer.PlayUiBack();
            ForceUnpause();
        }

        private void ForceUnpause()
        {
            IsPaused = false;
            Time.timeScale = _prevTimeScale > 0.01f ? _prevTimeScale : 1f;
            Cursor.lockState = _prevCursorLock;
            Cursor.visible = _prevCursorVisible;
            AudioPreferences.SetPauseDucked(false);

            if (_overlay != null) _overlay.SetActive(false);
            _journal?.Hide();
            if (_pauseChip != null) _pauseChip.SetActive(!_cinematicHudSuppressed);
        }

        private void OpenSettings()
        {
            RefreshSettingsUi();
            if (_mainCard != null) _mainCard.SetActive(false);
            if (_settingsCard != null) _settingsCard.SetActive(true);
            var initialTarget = FindSettingsButton("ControlsButton") ?? _settingsDoneBtn;
            EventSystem.current?.SetSelectedGameObject(initialTarget != null ? initialTarget.gameObject : null);
        }

        private void OpenPortable()
        {
            if (_portable == null) return;
            _mainCard.SetActive(false);
            _portable.Open();
        }

        private void ClosePortable()
        {
            _portable?.Hide();
            _mainCard.SetActive(true);
            var button = FindMainButton("PortableBtn");
            EventSystem.current?.SetSelectedGameObject(button != null ? button.gameObject : null);
        }

        private void PlacePortable(string id)
        {
            ForceUnpause();
            StartCoroutine(StartPortableNextFrame(id));
        }

        private System.Collections.IEnumerator StartPortableNextFrame(string id)
        {
            yield return null;
            var kit = FindAnyObjectByType<RainbowPortableCraftKit>();
            if (kit != null) kit.BeginPlacement(id);
        }

        private void OpenJournal()
        {
            if (_journal == null) return;
            _mainCard.SetActive(false);
            _journal.Open();
        }

        private void CloseJournal()
        {
            TempSfxPlayer.PlayUiBack();
            _journal?.Hide();
            _mainCard.SetActive(true);
            var button = FindMainButton("JournalBtn");
            EventSystem.current?.SetSelectedGameObject(button != null ? button.gameObject : null);
        }

        private void CloseSettings()
        {
            TempSfxPlayer.PlayUiBack();
            if (_settingsCard != null) _settingsCard.SetActive(false);
            if (_mainCard != null) _mainCard.SetActive(true);
            var returnTarget = _settingsBtn != null ? _settingsBtn : _resumeBtn;
            EventSystem.current?.SetSelectedGameObject(returnTarget != null ? returnTarget.gameObject : null);
        }

        private void OpenControls()
        {
            if (_settingsCard != null) _settingsCard.SetActive(false);
            _controlsPanel?.Open();
        }

        private void CloseControls()
        {
            _controlsPanel?.Close();
        }

        private void OnControlsClosed()
        {
            if (_settingsCard != null) _settingsCard.SetActive(true);
            var returnTarget = FindSettingsButton("ControlsButton") ?? _settingsDoneBtn;
            EventSystem.current?.SetSelectedGameObject(returnTarget != null ? returnTarget.gameObject : null);
        }

        private void RestartWorld()
        {
            ForceUnpause();
            GameEvents.RaiseLevelRestartRequested();
        }

        private void GoToScene(string sceneName)
        {
            ForceUnpause();
            if (Application.CanStreamedLevelBeLoaded(sceneName))
            {
                SceneManager.LoadScene(sceneName);
            }
        }

        private void BuildUi()
        {
            _canvas = RuntimeUiFactory.EnsureGameplayHudCanvas("UI_GameplayPauseMenu", 150);
            var root = _canvas.transform;

            // Subtle top-right Pause affordance pill — clean, non-intrusive Mario Odyssey style.
            var chipBtn = RuntimeUiFactory.MakeButton(
                root,
                "PauseChipButton",
                "START / ESC  ·  PAUSE",
                new Vector2(0.79f, 0.915f),
                new Vector2(0.98f, 0.968f),
                Vector2.zero,
                Vector2.zero,
                new Color(0.08f, 0.11f, 0.24f, 0.86f),
                RuntimeUiFactory.WarmGold,
                14);
            var pauseChipText = chipBtn.GetComponentInChildren<Text>();
            if (pauseChipText != null)
            {
                // Leave enough horizontal room for both controller and keyboard hints.
                pauseChipText.rectTransform.offsetMin = new Vector2(10f, 6f);
                pauseChipText.rectTransform.offsetMax = new Vector2(-10f, -6f);
            }
            var chipOutline = chipBtn.gameObject.AddComponent<Outline>();
            chipOutline.effectColor = new Color(1f, 0.84f, 0.36f, 0.50f);
            chipOutline.effectDistance = new Vector2(1.5f, -1.5f);
            chipBtn.onClick.AddListener(OpenPause);
            _pauseChip = chipBtn.gameObject;

            _overlay = RuntimeUiFactory.Panel(
                root,
                "PauseOverlay",
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero,
                new Color(0.02f, 0.03f, 0.10f, 0.72f)).gameObject;

            // Main Pause Card
            var card = RuntimeUiFactory.RoundedCard(
                _overlay.transform,
                "PauseMainCard",
                new Vector2(Screen.height > Screen.width ? 0.06f : 0.29f, 0.12f),
                new Vector2(Screen.height > Screen.width ? 0.94f : 0.71f, 0.88f),
                RuntimeUiFactory.NavyDeep,
                new Color(1f, 0.84f, 0.36f, 0.75f),
                addShadow: true);
            _mainCard = card.gameObject;

            var title = RuntimeUiFactory.Label(
                card,
                "PauseTitle",
                "PAUSED",
                36,
                FontStyle.Bold,
                RuntimeUiFactory.WarmGold,
                TextAnchor.MiddleCenter);
            title.rectTransform.anchorMin = new Vector2(0.08f, 0.82f);
            title.rectTransform.anchorMax = new Vector2(0.92f, 0.96f);
            RuntimeUiFactory.AddTextShadow(title, -2f, 0.7f);

            var subtitle = _playtimeLabel = RuntimeUiFactory.Label(
                card,
                "PauseSubtitle",
                LocalPlayClock.PauseSummary,
                15,
                FontStyle.Bold,
                RuntimeUiFactory.SkyCyan,
                TextAnchor.MiddleCenter);
            subtitle.rectTransform.anchorMin = new Vector2(0.08f, 0.74f);
            subtitle.rectTransform.anchorMax = new Vector2(0.92f, 0.82f);

            _resumeBtn = RuntimeUiFactory.MakeButton(card, "ResumeBtn", "▶  RESUME ADVENTURE",
                new Vector2(0.12f, 0.63f), new Vector2(0.88f, 0.73f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.CoralCta, Color.white, 20);
            _resumeBtn.onClick.AddListener(Resume);

            if (SceneManager.GetActiveScene().name == "RainbowWorld_Arrival")
            {
                var journalBtn = RuntimeUiFactory.MakeButton(card, "JournalBtn", "FIELD JOURNAL",
                    new Vector2(0.12f, 0.52f), new Vector2(0.88f, 0.62f), Vector2.zero, Vector2.zero,
                    RuntimeUiFactory.NavyElevated, RuntimeUiFactory.SkyCyan, 18);
                journalBtn.onClick.AddListener(OpenJournal);
                _journal = new ArrivalFieldJournal(_overlay.transform, CloseJournal, Resume);
            }

            if (SceneManager.GetActiveScene().name.Contains("Arrival"))
            {
                var portable = RuntimeUiFactory.MakeButton(card, "PortableBtn", "PLACE A CRAFT",
                    new Vector2(.12f,.41f), new Vector2(.88f,.51f), Vector2.zero, Vector2.zero,
                    RuntimeUiFactory.NavyElevated, RuntimeUiFactory.SkyCyan, 18);
                portable.onClick.AddListener(OpenPortable);
                _portable = gameObject.AddComponent<PortableCraftSelection>();
                _portable.Initialize(_overlay.transform, ClosePortable, PlacePortable);
            }

            _settingsBtn = RuntimeUiFactory.MakeButton(card, "SettingsBtn", "⚙  AUDIO & CAMERA SETTINGS",
                new Vector2(0.12f, 0.30f), new Vector2(0.88f, 0.40f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, RuntimeUiFactory.WarmGold, 18);
            _settingsBtn.onClick.AddListener(OpenSettings);

            var restartBtn = RuntimeUiFactory.MakeButton(card, "RestartBtn", "↺  RESTART KINGDOM",
                new Vector2(0.12f, 0.19f), new Vector2(0.88f, 0.29f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, RuntimeUiFactory.InkLight, 18);
            restartBtn.onClick.AddListener(RestartWorld);

            var activeScene = SceneManager.GetActiveScene().name;
            var returnToRainbow = activeScene.StartsWith("World", System.StringComparison.Ordinal)
                && PlayerProgressSave.HasCompletedWorld("RainbowWorld_Arrival");
            var hubBtn = RuntimeUiFactory.MakeButton(card, "HubBtn", returnToRainbow ? "RETURN TO RAINBOW KINGDOM" : "CRAFTING WORKSHOP",
                new Vector2(0.12f, 0.09f), new Vector2(0.88f, 0.18f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, RuntimeUiFactory.InkLight, 18);
            hubBtn.onClick.AddListener(() =>
            {
                if (!returnToRainbow) { GoToScene("WorkshopHub"); return; }
                if (LevelFlowController.TryReturnFromPause()) ForceUnpause();
                else TempSfxPlayer.PlayUiBack();
            });

            var homeBtn = RuntimeUiFactory.MakeButton(card, "HomeBtn", "TITLE SCREEN",
                new Vector2(0.12f, 0.00f), new Vector2(0.88f, 0.08f), Vector2.zero, Vector2.zero,
                new Color(0.11f, 0.13f, 0.26f, 0.95f), RuntimeUiFactory.InkMuted, 16);
            homeBtn.onClick.AddListener(() => GoToScene("HomeMenu"));

            // Settings sub-card
            var portraitSettingsLayout = Screen.height > Screen.width;
            var settings = RuntimeUiFactory.RoundedCard(
                _overlay.transform,
                "PauseSettingsCard",
                portraitSettingsLayout ? new Vector2(0.035f, 0.02f) : new Vector2(0.22f, 0.12f),
                portraitSettingsLayout ? new Vector2(0.965f, 0.98f) : new Vector2(0.78f, 0.88f),
                RuntimeUiFactory.NavyDeep,
                new Color(0.44f, 0.90f, 1f, 0.72f),
                addShadow: true);
            _settingsCard = settings.gameObject;

            _controlsPanel = gameObject.AddComponent<InputRebindPanel>();
            _controlsPanel.Initialize(_overlay.transform,
                FindAnyObjectByType<SpaceAndCrafts.Player.SplatInputReader>(), OnControlsClosed);

            var sTitle = RuntimeUiFactory.Label(
                settings,
                "SettingsTitle",
                portraitSettingsLayout ? "GAME SETTINGS" : "AUDIO, CAMERA & ACCESSIBILITY",
                portraitSettingsLayout ? 26 : 32,
                FontStyle.Bold,
                RuntimeUiFactory.WarmGold,
                TextAnchor.MiddleCenter);
            RuntimeUiFactory.SetBestFit(sTitle,
                Mathf.RoundToInt(sTitle.fontSize * 0.65f), sTitle.fontSize);
            sTitle.rectTransform.anchorMin = portraitSettingsLayout ? new Vector2(0.05f, 0.89f) : new Vector2(0.06f, 0.85f);
            sTitle.rectTransform.anchorMax = portraitSettingsLayout ? new Vector2(0.95f, 0.97f) : new Vector2(0.94f, 0.96f);

            var controlsButton = RuntimeUiFactory.MakeButton(settings, "ControlsButton",
                portraitSettingsLayout ? "CONTROLS & REBIND" : "KEYBOARD & CONTROLLER CONTROLS",
                portraitSettingsLayout ? new Vector2(0.25f, 0.815f) : new Vector2(0.25f, 0.785f),
                portraitSettingsLayout ? new Vector2(0.75f, 0.875f) : new Vector2(0.75f, 0.84f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, RuntimeUiFactory.SkyCyan, 15);
            controlsButton.onClick.AddListener(OpenControls);

            AddStepper(settings, "Master", "MASTER VOLUME", portraitSettingsLayout ? 0.71f : 0.70f, portraitSettingsLayout, out _masterVal,
                d => { AudioPreferences.MasterVolume = Mathf.Round((AudioPreferences.MasterVolume + d * 0.1f) * 10f) / 10f; RefreshSettingsUi(); });
            AddStepper(settings, "Music", "MUSIC VOLUME", portraitSettingsLayout ? 0.638f : 0.617f, portraitSettingsLayout, out _musicVal,
                d => { AudioPreferences.MusicVolume = Mathf.Round((AudioPreferences.MusicVolume + d * 0.1f) * 10f) / 10f; RefreshSettingsUi(); });
            AddStepper(settings, "Sfx", "SFX", portraitSettingsLayout ? 0.566f : 0.534f, portraitSettingsLayout, out _sfxVal,
                d => { AudioPreferences.SfxVolume = Mathf.Round((AudioPreferences.SfxVolume + d * 0.1f) * 10f) / 10f; RefreshSettingsUi(); });
            AddStepper(settings, "Voice", "VOICE", portraitSettingsLayout ? 0.494f : 0.451f, portraitSettingsLayout, out _voiceVal,
                d => { AudioPreferences.VoiceVolume = Mathf.Round((AudioPreferences.VoiceVolume + d * 0.1f) * 10f) / 10f; RefreshSettingsUi(); });
            AddStepper(settings, "Mouse", "MOUSE LOOK", portraitSettingsLayout ? 0.422f : 0.368f, portraitSettingsLayout, out _mouseVal,
                d =>
                {
                    var next = Mathf.Clamp(PlayerCameraPreferences.GetMouseLookSensitivity(0.11f) + d * 0.01f, 0.02f, 0.4f);
                    PlayerCameraPreferences.SetMouseLookSensitivity(next);
                    RefreshSettingsUi();
                });
            AddStepper(settings, "Pad", "CONTROLLER LOOK", portraitSettingsLayout ? 0.350f : 0.285f, portraitSettingsLayout, out _padVal,
                d =>
                {
                    var next = Mathf.Clamp(PlayerCameraPreferences.GetGamepadLookMultiplier(1.25f) + d * 0.1f, 0.5f, 2.5f);
                    PlayerCameraPreferences.SetGamepadLookMultiplier(next);
                    RefreshSettingsUi();
                });

            var shakeLabel = RuntimeUiFactory.Label(settings, "ReduceCameraShakeLabel", "REDUCE CAMERA SHAKE",
                18, FontStyle.Bold, RuntimeUiFactory.InkLight, TextAnchor.MiddleLeft);
            RuntimeUiFactory.SetBestFit(shakeLabel, 12, 18);
            shakeLabel.text = portraitSettingsLayout ? "REDUCE SHAKE" : "REDUCE CAMERA SHAKE";
            shakeLabel.rectTransform.anchorMin = portraitSettingsLayout ? new Vector2(0.07f, 0.255f) : new Vector2(0.07f, 0.17f);
            shakeLabel.rectTransform.anchorMax = portraitSettingsLayout ? new Vector2(0.52f, 0.32f) : new Vector2(0.46f, 0.245f);
            var shakeButton = RuntimeUiFactory.MakeButton(settings, "ReduceCameraShakeButton", "",
                portraitSettingsLayout ? new Vector2(0.55f, 0.255f) : new Vector2(0.50f, 0.17f),
                portraitSettingsLayout ? new Vector2(0.93f, 0.32f) : new Vector2(0.92f, 0.235f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, RuntimeUiFactory.WarmGold, 18);
            _cameraShakeVal = shakeButton.GetComponentInChildren<Text>();
            shakeButton.onClick.AddListener(ToggleReducedCameraShake);
            RefreshCameraShakeSetting();

            var captionsButton = RuntimeUiFactory.MakeButton(settings, "CaptionsButton", "CAPTIONS: ON",
                portraitSettingsLayout ? new Vector2(0.07f, 0.17f) : new Vector2(0.07f, 0.085f),
                portraitSettingsLayout ? new Vector2(0.48f, 0.24f) : new Vector2(0.48f, 0.155f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, RuntimeUiFactory.WarmGold, 16);
            _captionsVal = captionsButton.GetComponentInChildren<Text>();
            captionsButton.onClick.AddListener(ToggleCaptions);

            var textScaleButton = RuntimeUiFactory.MakeButton(settings, "TextScaleButton", "TEXT SIZE: 100%",
                portraitSettingsLayout ? new Vector2(0.52f, 0.17f) : new Vector2(0.52f, 0.085f),
                portraitSettingsLayout ? new Vector2(0.93f, 0.24f) : new Vector2(0.93f, 0.155f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, RuntimeUiFactory.WarmGold, 16);
            _textScaleVal = textScaleButton.GetComponentInChildren<Text>();
            textScaleButton.onClick.AddListener(CycleTextScale);
            RefreshCaptionsSetting();
            RefreshTextScaleSetting();

            _settingsDoneBtn = RuntimeUiFactory.MakeButton(settings, "SettingsBackBtn", "BACK",
                portraitSettingsLayout ? new Vector2(0.32f, 0.08f) : new Vector2(0.32f, 0.015f),
                portraitSettingsLayout ? new Vector2(0.68f, 0.15f) : new Vector2(0.68f, 0.075f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.CoralCta, Color.white, 20);
            _settingsDoneBtn.onClick.AddListener(CloseSettings);

            RuntimeUiFactory.ConfigureDirectionalNavigation(settings);
            _settingsCard.SetActive(false);
            _overlay.SetActive(false);
            ApplyMainPauseLayout(true);
            ApplySettingsLayout(true);
        }

        private void ApplyMainPauseLayout(bool force)
        {
            if (_mainCard == null)
            {
                return;
            }

            if (!force && Screen.width == _lastMainLayoutWidth
                && Screen.height == _lastMainLayoutHeight)
            {
                return;
            }

            _lastMainLayoutWidth = Screen.width;
            _lastMainLayoutHeight = Screen.height;
            var portrait = Screen.height > Screen.width;
            var cardRect = _mainCard.GetComponent<RectTransform>();
            SetAnchors(cardRect,
                portrait ? new Vector2(0.035f, 0.18f) : new Vector2(0.32f, 0.18f),
                portrait ? new Vector2(0.965f, 0.84f) : new Vector2(0.68f, 0.84f));

            var buttonMinX = portrait ? 0.07f : 0.12f;
            var buttonMaxX = portrait ? 0.93f : 0.88f;
            if (FindMainButton("PortableBtn") != null)
            {
                SetMainButtonAnchors(_resumeBtn, buttonMinX, buttonMaxX, .65f, .73f);
                SetMainButtonAnchors(FindMainButton("JournalBtn"), buttonMinX, buttonMaxX, .55f, .63f);
                SetMainButtonAnchors(FindMainButton("PortableBtn"), buttonMinX, buttonMaxX, .45f, .53f);
                SetMainButtonAnchors(FindMainButton("SettingsBtn"), buttonMinX, buttonMaxX, .35f, .43f);
                SetMainButtonAnchors(FindMainButton("RestartBtn"), buttonMinX, buttonMaxX, .25f, .33f);
                SetMainButtonAnchors(FindMainButton("HubBtn"), buttonMinX, buttonMaxX, .15f, .23f);
                SetMainButtonAnchors(FindMainButton("HomeBtn"), buttonMinX, buttonMaxX, .05f, .13f);
                return;
            }
            if (FindMainButton("JournalBtn") != null)
            {
                SetMainButtonAnchors(_resumeBtn, buttonMinX, buttonMaxX, 0.63f, 0.72f);
                SetMainButtonAnchors(FindMainButton("JournalBtn"), buttonMinX, buttonMaxX, 0.51f, 0.60f);
                SetMainButtonAnchors(FindMainButton("SettingsBtn"), buttonMinX, buttonMaxX, 0.39f, 0.48f);
                SetMainButtonAnchors(FindMainButton("RestartBtn"), buttonMinX, buttonMaxX, 0.27f, 0.36f);
                SetMainButtonAnchors(FindMainButton("HubBtn"), buttonMinX, buttonMaxX, 0.15f, 0.24f);
                SetMainButtonAnchors(FindMainButton("HomeBtn"), buttonMinX, buttonMaxX, 0.03f, 0.12f);
                return;
            }
            SetMainButtonAnchors(_resumeBtn, buttonMinX, buttonMaxX, 0.59f, 0.71f);
            SetMainButtonAnchors(FindMainButton("SettingsBtn"), buttonMinX, buttonMaxX, 0.45f, 0.56f);
            SetMainButtonAnchors(FindMainButton("RestartBtn"), buttonMinX, buttonMaxX, 0.31f, 0.42f);
            SetMainButtonAnchors(FindMainButton("HubBtn"), buttonMinX, buttonMaxX, 0.17f, 0.28f);
            SetMainButtonAnchors(FindMainButton("HomeBtn"), buttonMinX, buttonMaxX, 0.04f, 0.14f);
        }

        private Button FindMainButton(string childName)
        {
            var child = _mainCard != null ? _mainCard.transform.Find(childName) : null;
            return child != null ? child.GetComponent<Button>() : null;
        }

        private void SetMainButtonAnchors(Button button, float minX, float maxX, float minY, float maxY)
        {
            if (button == null)
            {
                return;
            }

            SetAnchors(button.GetComponent<RectTransform>(), new Vector2(minX, minY), new Vector2(maxX, maxY));
        }

        private void ApplySettingsLayout(bool force)
        {
            if (_settingsCard == null)
            {
                return;
            }

            if (!force && Screen.width == _lastSettingsLayoutWidth
                && Screen.height == _lastSettingsLayoutHeight)
            {
                return;
            }

            _lastSettingsLayoutWidth = Screen.width;
            _lastSettingsLayoutHeight = Screen.height;
            var portrait = Screen.height > Screen.width;
            var cardRect = _settingsCard.GetComponent<RectTransform>();
            if (cardRect != null)
            {
                cardRect.anchorMin = portrait ? new Vector2(0.035f, 0.02f) : new Vector2(0.22f, 0.12f);
                cardRect.anchorMax = portrait ? new Vector2(0.965f, 0.98f) : new Vector2(0.78f, 0.88f);
            }

            var title = FindSettingsText("SettingsTitle");
            if (title != null)
            {
                title.text = portrait ? "GAME SETTINGS" : "AUDIO, CAMERA & ACCESSIBILITY";
                RuntimeUiFactory.SetBaseFontSize(title, portrait ? 26 : 32);
                SetAnchors(title.rectTransform,
                    portrait ? new Vector2(0.05f, 0.89f) : new Vector2(0.06f, 0.85f),
                    portrait ? new Vector2(0.95f, 0.97f) : new Vector2(0.94f, 0.96f));
            }

            var controls = FindSettingsButton("ControlsButton");
            if (controls != null)
            {
                var rect = controls.GetComponent<RectTransform>();
                SetAnchors(rect,
                    portrait ? new Vector2(0.25f, 0.815f) : new Vector2(0.25f, 0.785f),
                    portrait ? new Vector2(0.75f, 0.875f) : new Vector2(0.75f, 0.84f));
                var label = controls.GetComponentInChildren<Text>();
                if (label != null)
                {
                    label.text = portrait ? "CONTROLS & REBIND" : "KEYBOARD & CONTROLLER CONTROLS";
                }
            }

            SetStepperLayout("Master", portrait ? 0.71f : 0.70f, portrait);
            SetStepperLayout("Music", portrait ? 0.638f : 0.617f, portrait);
            SetStepperLayout("Sfx", portrait ? 0.566f : 0.534f, portrait);
            SetStepperLayout("Voice", portrait ? 0.494f : 0.451f, portrait);
            SetStepperLayout("Mouse", portrait ? 0.422f : 0.368f, portrait);
            SetStepperLayout("Pad", portrait ? 0.350f : 0.285f, portrait);

            var shakeLabel = FindSettingsText("ReduceCameraShakeLabel");
            if (shakeLabel != null)
            {
                shakeLabel.text = portrait ? "REDUCE SHAKE" : "REDUCE CAMERA SHAKE";
                SetAnchors(shakeLabel.rectTransform,
                    portrait ? new Vector2(0.07f, 0.255f) : new Vector2(0.07f, 0.17f),
                    portrait ? new Vector2(0.52f, 0.32f) : new Vector2(0.46f, 0.245f));
            }

            SetButtonAnchors("ReduceCameraShakeButton",
                portrait ? new Vector2(0.55f, 0.255f) : new Vector2(0.50f, 0.17f),
                portrait ? new Vector2(0.93f, 0.32f) : new Vector2(0.92f, 0.235f));
            SetButtonAnchors("CaptionsButton",
                portrait ? new Vector2(0.07f, 0.17f) : new Vector2(0.07f, 0.085f),
                portrait ? new Vector2(0.48f, 0.24f) : new Vector2(0.48f, 0.155f));
            SetButtonAnchors("TextScaleButton",
                portrait ? new Vector2(0.52f, 0.17f) : new Vector2(0.52f, 0.085f),
                portrait ? new Vector2(0.93f, 0.24f) : new Vector2(0.93f, 0.155f));
            SetButtonAnchors("SettingsBackBtn",
                portrait ? new Vector2(0.32f, 0.08f) : new Vector2(0.32f, 0.015f),
                portrait ? new Vector2(0.68f, 0.15f) : new Vector2(0.68f, 0.075f));

            // Rebuild explicit controller/D-pad links after responsive controls
            // move so directional focus follows their current screen positions.
            RuntimeUiFactory.ConfigureDirectionalNavigation(_settingsCard.transform);
        }

        private void SetStepperLayout(string id, float bottom, bool portrait)
        {
            var rowHeight = portrait ? 0.06f : 0.07f;
            var top = bottom + rowHeight;
            var label = FindSettingsText(id + "Lbl");
            if (label != null)
            {
                RuntimeUiFactory.SetBaseFontSize(label, portrait ? 16 : 18);
                SetAnchors(label.rectTransform, new Vector2(0.07f, bottom),
                    new Vector2(portrait ? 0.49f : 0.46f, top));
            }

            SetButtonAnchors(id + "Minus",
                portrait ? new Vector2(0.51f, bottom + 0.005f) : new Vector2(0.48f, bottom + 0.01f),
                portrait ? new Vector2(0.62f, top - 0.005f) : new Vector2(0.58f, top - 0.01f));
            var value = FindSettingsText(id + "Val");
            if (value != null)
            {
                SetAnchors(value.rectTransform, new Vector2(portrait ? 0.63f : 0.59f, bottom),
                    new Vector2(portrait ? 0.80f : 0.81f, top));
            }

            SetButtonAnchors(id + "Plus",
                new Vector2(0.82f, bottom + (portrait ? 0.005f : 0.01f)),
                new Vector2(0.93f, top - (portrait ? 0.005f : 0.01f)));
        }

        private void SetButtonAnchors(string childName, Vector2 min, Vector2 max)
        {
            var button = FindSettingsButton(childName);
            if (button != null)
            {
                SetAnchors(button.GetComponent<RectTransform>(), min, max);
            }
        }

        private Text FindSettingsText(string childName)
        {
            var child = _settingsCard != null ? _settingsCard.transform.Find(childName) : null;
            return child != null ? child.GetComponent<Text>() : null;
        }

        private Button FindSettingsButton(string childName)
        {
            var child = _settingsCard != null ? _settingsCard.transform.Find(childName) : null;
            return child != null ? child.GetComponent<Button>() : null;
        }

        private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
        {
            if (rect == null)
            {
                return;
            }

            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void AddStepper(Transform parent, string id, string caption, float bottom, bool portraitLayout, out Text valLabel, System.Action<float> adjust)
        {
            var rowHeight = portraitLayout ? 0.06f : 0.07f;
            var top = bottom + rowHeight;
            var label = RuntimeUiFactory.Label(parent, id + "Lbl", caption, portraitLayout ? 16 : 18, FontStyle.Bold,
                RuntimeUiFactory.InkLight, TextAnchor.MiddleLeft);
            RuntimeUiFactory.SetBestFit(label, 12, portraitLayout ? 16 : 18);
            label.rectTransform.anchorMin = new Vector2(0.07f, bottom);
            label.rectTransform.anchorMax = new Vector2(portraitLayout ? 0.49f : 0.46f, top);

            var minus = RuntimeUiFactory.MakeButton(parent, id + "Minus", "−",
                portraitLayout ? new Vector2(0.51f, bottom + 0.005f) : new Vector2(0.48f, bottom + 0.01f),
                portraitLayout ? new Vector2(0.62f, top - 0.005f) : new Vector2(0.58f, top - 0.01f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, Color.white, 24);
            var minusText = minus.GetComponentInChildren<Text>();
            if (minusText != null)
            {
                // These compact hit targets are only about one text line tall on
                // laptop-sized viewports. Remove the generic vertical text inset
                // so the glyph can fit instead of disappearing under best-fit.
                minusText.rectTransform.offsetMin = new Vector2(18f, 0f);
                minusText.rectTransform.offsetMax = new Vector2(-18f, 0f);
            }
            minus.onClick.AddListener(() => adjust(-1f));

            valLabel = RuntimeUiFactory.Label(parent, id + "Val", "", 20, FontStyle.Bold,
                RuntimeUiFactory.SkyCyan, TextAnchor.MiddleCenter);
            RuntimeUiFactory.SetBestFit(valLabel, 12, 20);
            valLabel.rectTransform.anchorMin = new Vector2(portraitLayout ? 0.63f : 0.59f, bottom);
            valLabel.rectTransform.anchorMax = new Vector2(portraitLayout ? 0.80f : 0.81f, top);

            var plus = RuntimeUiFactory.MakeButton(parent, id + "Plus", "+",
                portraitLayout ? new Vector2(0.82f, bottom + 0.005f) : new Vector2(0.82f, bottom + 0.01f),
                new Vector2(0.93f, top - (portraitLayout ? 0.005f : 0.01f)), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, Color.white, 24);
            var plusText = plus.GetComponentInChildren<Text>();
            if (plusText != null)
            {
                plusText.rectTransform.offsetMin = new Vector2(18f, 0f);
                plusText.rectTransform.offsetMax = new Vector2(-18f, 0f);
            }
            plus.onClick.AddListener(() => adjust(1f));
        }

        private void RefreshSettingsUi()
        {
            if (_masterVal != null) _masterVal.text = $"{Mathf.RoundToInt(AudioPreferences.MasterVolume * 100f)}%";
            if (_musicVal != null) _musicVal.text = $"{Mathf.RoundToInt(AudioPreferences.MusicVolume * 100f)}%";
            if (_sfxVal != null) _sfxVal.text = $"{Mathf.RoundToInt(AudioPreferences.SfxVolume * 100f)}%";
            if (_voiceVal != null) _voiceVal.text = $"{Mathf.RoundToInt(AudioPreferences.VoiceVolume * 100f)}%";
            if (_mouseVal != null) _mouseVal.text = $"{PlayerCameraPreferences.GetMouseLookSensitivity(0.11f):0.00}° / px";
            if (_padVal != null) _padVal.text = $"{PlayerCameraPreferences.GetGamepadLookMultiplier(1.25f):0.0}×";
            RefreshCameraShakeSetting();
            RefreshCaptionsSetting();
            RefreshTextScaleSetting();
        }

        private void ToggleReducedCameraShake()
        {
            PlayerCameraPreferences.SetReduceCameraShake(!PlayerCameraPreferences.ReduceCameraShake);
            RefreshCameraShakeSetting();
        }

        private void RefreshCameraShakeSetting()
        {
            if (_cameraShakeVal != null)
            {
                _cameraShakeVal.text = PlayerCameraPreferences.ReduceCameraShake ? "ON" : "OFF";
            }
        }

        private void ToggleCaptions()
        {
            AccessibilityPreferences.SetCaptionsEnabled(!AccessibilityPreferences.CaptionsEnabled);
            RefreshCaptionsSetting();
        }

        private void RefreshCaptionsSetting()
        {
            if (_captionsVal != null)
            {
                _captionsVal.text = AccessibilityPreferences.CaptionsEnabled ? "CAPTIONS: ON" : "CAPTIONS: OFF";
            }
        }

        private void CycleTextScale()
        {
            AccessibilityPreferences.SetTextScale(AccessibilityPreferences.NextTextScale);
            RefreshTextScaleSetting();
        }

        private void RefreshTextScaleSetting()
        {
            if (_textScaleVal != null)
            {
                _textScaleVal.text = $"TEXT SIZE: {Mathf.RoundToInt(AccessibilityPreferences.TextScale * 100f)}%";
            }
        }

        private bool WasPauseTogglePressed()
        {
            var reader = FindAnyObjectByType<SplatInputReader>();
            var actionAsset = reader != null ? reader.ActionAsset : null;
            if (actionAsset != _pauseActionAsset)
            {
                _pauseActionAsset = actionAsset;
                var playerMap = actionAsset != null ? actionAsset.FindActionMap("Player", false) : null;
                _pauseAction = playerMap != null ? playerMap.FindAction("Pause", false) : null;
            }

            if (_pauseAction != null && _pauseAction.enabled)
            {
                return _pauseAction.WasPressedThisFrame();
            }

            // Keep the pre-action fallback for scenes that do not have a configured input asset.
            return Input.GetKeyDown(KeyCode.Escape)
                   || (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                   || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
        }

        private static bool WasBackButtonPressed()
        {
            return Input.GetKeyDown(KeyCode.JoystickButton1)
                   || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
        }
    }
}
