using System.Collections.Generic;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SpaceAndCrafts.UI
{
    /// <summary>
    /// Persistent Mario-Odyssey-style Rainbow Kingdom field note: shows next goal,
    /// high-contrast craft part medallions with collect pop animations, side trails,
    /// and an auto-fading bottom-left control pill.
    /// </summary>
    public sealed class ArrivalObjectiveCoach : MonoBehaviour
    {
        public const string ArrivalCompleteGoalCopy = "King free! Nine rainbow roads open.";
        private const string BoingUnlockedRattleGoalLine = "Cross Gulch by the lantern trail; Boing-O-Matic is an optional shortcut.";
        private const string RattleRelayObjectiveLine = "Jump and land on Rattle's glowing relay from above! Ground pound works too.";
        private static readonly ProfilerMarker UpdateMarker = new("ArrivalObjectiveCoach.Update");
        private Text _goal;
        private Text _tip;
        private Text _sideQuestLine;
        private RainbowHubRouteBoard _hubBoard;
        private float _nextHubBoardSearch;
        public string HubGuideTextForDiagnostics => _sideQuestLine != null ? _sideQuestLine.text : string.Empty;
        private static bool IsRainbowHubOpen() =>
            SceneManager.GetActiveScene().name == "RainbowWorld_Arrival"
            && PlayerProgressSave.HasCompletedWorld("RainbowWorld_Arrival");
        private Text _partCounter;
        private Text _header;
        private CanvasGroup _tipCanvasGroup;
        private SplatMotor _splatMotor;
        private RainbowSummitWindSurvey _summitSurvey;
        private float _nextSummitRefresh;
        private SplatInputReader _inputReader;
        private string _lastControlHintGroup;
        private RectTransform _uiRoot;
        private RectTransform _objectiveCard;
        private RectTransform _tipPanel;
        private int _lastLayoutWidth = -1;
        private int _lastLayoutHeight = -1;
        private readonly Image[] _partPips = new Image[3];
        private readonly Image[] _partRings = new Image[3];
        private readonly float[] _partPopTimers = new float[3];
        private static readonly string[] RequiredPartIds =
        {
            "component_spring",
            "component_metal_dish",
            "component_power_crystal"
        };
        private static readonly string[] RequiredPartIconResources =
        {
            "UI/arrival-part-spring",
            "UI/arrival-part-dish",
            "UI/arrival-part-crystal"
        };
        private static Sprite[] _requiredPartSprites;
        private readonly HashSet<string> _collectedPartIds = new();
        private int _parts;
        private bool _hasSecretBadge;
        private bool _ribbonBridgeBuilt;
        private float _ribbonBridgeCompletionCueUntil;
        private bool _crafted;
        private WorldQuestDirector _questDirector;
        private bool _tipDismissalStarted;
        private float _tipMovementDuration;
        private float _tipDismissDelay;
        private float _routeHintRefreshAt;
        private Transform _gulchCheckpoint;
        private BossWeakPoint _arrivalRelay;
        private ScrapStormSentinel _arrivalBoss;
        private CastlePowerGate _castleGate;
        private bool _bossApproachActive;
        private bool _powerHintActive;
        private bool _relayHintVisible;
        private bool _trackingCraftedFlight;
        private int _craftedFlightLandingSequence;
        private float _relayHintRefreshAt;
        private Transform _arrivalBuildSite;
        private string _lastPartWaypointTargetId;
        private int _partWaypointSector = int.MinValue;
        private const float PartWaypointSectorHysteresisDegrees = 8f;

        public string GoalCopyForDiagnostics => _goal != null ? _goal.text : string.Empty;

        private void OnEnable()
        {
            InputRebindPanel.BindingsChanged -= RefreshControlHint;
            InputRebindPanel.BindingsChanged += RefreshControlHint;
            GameEvents.CollectibleAcquired += OnPickup;
            GameEvents.BuildCompleted += OnCrafted;
            GameEvents.QuestBoardChanged += RefreshCopy;
            SyncInventory();
            BuildUi();
            RefreshCopy();
        }

        private void OnDisable()
        {
            InputRebindPanel.BindingsChanged -= RefreshControlHint;
            GameEvents.CollectibleAcquired -= OnPickup;
            GameEvents.BuildCompleted -= OnCrafted;
            GameEvents.QuestBoardChanged -= RefreshCopy;
            if (_uiRoot != null)
            {
                Object.Destroy(_uiRoot.gameObject);
                _uiRoot = null;
            }
        }

        private void OnPickup(CollectibleDefinition def)
        {
            if (def == null)
            {
                return;
            }

            if (def.Id == "discovery_badge_secret_nook")
            {
                if (_hasSecretBadge)
                {
                    return;
                }

                _hasSecretBadge = true;
                GameplayFeedback.Toast(_ribbonBridgeBuilt
                    ? "Ribbon Bridge complete — Secret Nook reached!"
                    : "Secret badge found — it unlocks Turbo Boing at the Workshop!", 2.8f);
                if (_ribbonBridgeBuilt)
                {
                    _ribbonBridgeCompletionCueUntil = Time.unscaledTime + 4f;
                }

                RefreshCopy();
                return;
            }

            if (def.Category != CollectibleCategory.Component)
            {
                return;
            }

            if (!IsRequiredArrivalPart(def.Id) || !_collectedPartIds.Add(def.Id))
            {
                return;
            }

            _parts = _collectedPartIds.Count;
            for (var i = 0; i < RequiredPartIds.Length; i++)
            {
                if (RequiredPartIds[i] == def.Id)
                {
                    _partPopTimers[i] = 0.65f;
                }
            }

            if (_parts == RequiredPartIds.Length)
            {
                var group = _inputReader != null ? _inputReader.ActiveBindingGroup : "Keyboard&Mouse";
                var interact = _inputReader != null ? _inputReader.GetBindingHint("Interact", group) : string.Empty;
                if (string.IsNullOrWhiteSpace(interact))
                {
                    interact = group.IndexOf("Gamepad", System.StringComparison.OrdinalIgnoreCase) >= 0
                        ? "A"
                        : "E";
                }

                GameplayFeedback.Toast(
                    $"All three parts found! Follow the Workshop marker and press {interact} to build Boing-O-Matic.",
                    3.2f);
            }

            RefreshCopy();
        }

        private void SyncInventory()
        {
            var session = Object.FindAnyObjectByType<LevelSession>();
            if (session != null)
            {
                _crafted = session.HasInvention("boing_o_matic");
                _ribbonBridgeBuilt = session.HasInvention("craft_ribbon_bridge");
            }

            var inventory = Object.FindAnyObjectByType<InventoryComponent>();
            if (inventory == null)
            {
                return;
            }

            foreach (var id in inventory.OwnedIds)
            {
                if (id == "discovery_badge_secret_nook")
                {
                    _hasSecretBadge = true;
                }
                else if (IsRequiredArrivalPart(id))
                {
                    _collectedPartIds.Add(id);
                }
            }

            _parts = _collectedPartIds.Count;
        }

        private static bool IsRequiredArrivalPart(string id)
        {
            return id == "component_spring"
                || id == "component_metal_dish"
                || id == "component_power_crystal";
        }

        private void OnCrafted(string inventionId)
        {
            if (inventionId == "craft_ribbon_bridge")
            {
                _ribbonBridgeBuilt = true;
                if (_hasSecretBadge)
                {
                    _ribbonBridgeCompletionCueUntil = Time.unscaledTime + 4f;
                }

                RefreshSideQuestCopy();
                return;
            }

            if (!InventionCompatibility.Satisfies("boing_o_matic", inventionId))
            {
                return;
            }

            _crafted = true;

            for (var i = 0; i < _partPopTimers.Length; i++)
            {
                _partPopTimers[i] = 0.65f;
            }

            RefreshCopy();
        }

        private void BuildUi()
        {
            var canvas = RuntimeUiFactory.EnsureGameplayHudCanvas("UI_ArrivalObjectiveCoach", 80);
            var rootObject = new GameObject("ArrivalObjectiveCoachRoot", typeof(RectTransform));
            _uiRoot = rootObject.GetComponent<RectTransform>();
            _uiRoot.SetParent(canvas.transform, false);
            _uiRoot.anchorMin = Vector2.zero;
            _uiRoot.anchorMax = Vector2.one;
            _uiRoot.offsetMin = Vector2.zero;
            _uiRoot.offsetMax = Vector2.zero;
            var root = _uiRoot.transform;

            var card = RuntimeUiFactory.Panel(
                root,
                "ObjectiveCard",
                new Vector2(0.018f, 0.855f),
                new Vector2(0.325f, 0.975f),
                Vector2.zero,
                Vector2.zero,
                Color.white);
            _objectiveCard = card;
            RuntimeUiFactory.ApplyNordicHudFrame(card.GetComponent<Image>(), 0.88f, 0.44f);
            AddSideAccent(card, RuntimeUiFactory.WarmGold);

            var header = _header = RuntimeUiFactory.Label(
                card,
                "Header",
                "RAINBOW KINGDOM",
                15,
                FontStyle.Bold,
                RuntimeUiFactory.WarmGold,
                TextAnchor.MiddleLeft);
            RuntimeUiFactory.Stretch(header.rectTransform, 22f, 0f, 12f, 0f);
            header.rectTransform.anchorMin = new Vector2(0f, 0.64f);
            header.rectTransform.anchorMax = new Vector2(0.50f, 0.96f);
            RuntimeUiFactory.SetBestFit(header, 13, 15);
            RuntimeUiFactory.AddTextShadow(header, -1.5f, 0.6f);

            _partCounter = RuntimeUiFactory.Label(
                card,
                "PartCounter",
                "0/3",
                14,
                FontStyle.Bold,
                RuntimeUiFactory.SkyCyan,
                TextAnchor.MiddleRight);
            RuntimeUiFactory.Stretch(_partCounter.rectTransform, 0f, 0f, 126f, 0f);
            _partCounter.rectTransform.anchorMin = new Vector2(0.46f, 0.64f);
            _partCounter.rectTransform.anchorMax = new Vector2(1f, 0.96f);
            RuntimeUiFactory.SetBestFit(_partCounter, 12, 14);

            _goal = RuntimeUiFactory.Label(
                card,
                "Goal",
                "",
                16,
                FontStyle.Bold,
                RuntimeUiFactory.InkLight,
                TextAnchor.MiddleLeft);
            RuntimeUiFactory.Stretch(_goal.rectTransform, 22f, 2f, 14f, 2f);
            _goal.rectTransform.anchorMin = new Vector2(0f, 0.25f);
            _goal.rectTransform.anchorMax = new Vector2(1f, 0.63f);
            RuntimeUiFactory.SetBestFit(_goal, 13, 16);
            RuntimeUiFactory.AddTextShadow(_goal, -1.5f, 0.55f);

            // Bright, tactile 32x32 craft part medallions tucked neatly in the header bar.
            for (var i = 0; i < 3; i++)
            {
                var ring = RuntimeUiFactory.Panel(
                    card,
                    $"PartRing_{i}",
                    new Vector2(1f, 0.80f),
                    new Vector2(1f, 0.80f),
                    Vector2.zero,
                    Vector2.zero,
                    new Color(0.32f, 0.44f, 0.66f, 0.85f));
                ring.sizeDelta = new Vector2(32f, 32f);
                ring.anchoredPosition = new Vector2(-102f + i * 36f, -1f);
                var ringImg = ring.GetComponent<Image>();
                RuntimeUiFactory.SetCircleImage(ringImg);
                ringImg.raycastTarget = false;
                _partRings[i] = ringImg;

                var pip = RuntimeUiFactory.Panel(
                    ring,
                    $"PartIcon_{i}",
                    new Vector2(0.08f, 0.08f),
                    new Vector2(0.92f, 0.92f),
                    Vector2.zero,
                    Vector2.zero,
                    Color.white);
                _partPips[i] = pip.GetComponent<Image>();
                _partPips[i].sprite = LoadRequiredPartSprite(i);
                _partPips[i].preserveAspect = true;
                _partPips[i].raycastTarget = false;
            }

            _sideQuestLine = RuntimeUiFactory.Label(
                card,
                "SideTrails",
                string.Empty,
                13,
                FontStyle.Bold,
                new Color(0.84f, 0.94f, 1f, 0.96f),
                TextAnchor.MiddleLeft);
            RuntimeUiFactory.Stretch(_sideQuestLine.rectTransform, 22f, 2f, 14f, 2f);
            _sideQuestLine.rectTransform.anchorMin = new Vector2(0f, 0.04f);
            _sideQuestLine.rectTransform.anchorMax = new Vector2(1f, 0.25f);
            RuntimeUiFactory.SetBestFit(_sideQuestLine, 11, 13);
            _sideQuestLine.verticalOverflow = VerticalWrapMode.Truncate;
            RefreshSideQuestCopy();

            // Clean rounded bottom-center controls pill (zero overlap with Field Kit or Toast!).
            var tipPanel = RuntimeUiFactory.Panel(
                root,
                "TipStrip",
                new Vector2(0.315f, 0.018f),
                new Vector2(0.675f, 0.062f),
                Vector2.zero,
                Vector2.zero,
                Color.white);
            _tipPanel = tipPanel;
            _tipCanvasGroup = tipPanel.gameObject.AddComponent<CanvasGroup>();
            _tipCanvasGroup.interactable = false;
            _tipCanvasGroup.blocksRaycasts = false;
            _splatMotor = Object.FindAnyObjectByType<SplatMotor>();
            RuntimeUiFactory.ApplyCompactHudFrame(tipPanel.GetComponent<Image>(), 0.86f);
            _tip = RuntimeUiFactory.Label(
                tipPanel,
                "Tip",
                ControlHintCopy(),
                15,
                FontStyle.Bold,
                RuntimeUiFactory.InkLight,
                TextAnchor.MiddleCenter);
            RuntimeUiFactory.Stretch(_tip.rectTransform, 14f, 2f, 14f, 2f);
            RuntimeUiFactory.SetBestFit(_tip, 12, 15);
            ApplyResponsiveLayout();
        }

        private static void AddSideAccent(RectTransform parent, Color color)
        {
            var accent = RuntimeUiFactory.Panel(
                parent,
                "HudAccentRail",
                new Vector2(0f, 0.16f),
                new Vector2(0f, 0.84f),
                new Vector2(10f, 0f),
                new Vector2(15f, 0f),
                color);
            var img = accent.GetComponent<Image>();
            RuntimeUiFactory.ApplyRoundedSprite(img, pill: true);
            img.raycastTarget = false;
        }

        private string ControlHintCopy()
        {
            _inputReader = Object.FindAnyObjectByType<SplatInputReader>();
            var group = _inputReader != null ? _inputReader.ActiveBindingGroup : "Keyboard&Mouse";
            var gamepad = group == "Gamepad";
            var move = _inputReader != null
                ? _inputReader.GetBindingHint("Move", group)
                : string.Empty;
            var jump = _inputReader != null
                ? _inputReader.GetBindingHint("Jump", group)
                : string.Empty;
            if (string.IsNullOrWhiteSpace(move))
            {
                move = gamepad ? "Left Stick" : "WASD";
            }
            else if (!gamepad && move.Length > 14)
            {
                move = "WASD / Arrows";
            }

            if (string.IsNullOrWhiteSpace(jump)) jump = gamepad ? "South" : "Space";
            _lastControlHintGroup = group;
            var recenter = _inputReader != null
                ? _inputReader.GetBindingHint("RecenterCamera", group)
                : string.Empty;
            if (string.IsNullOrWhiteSpace(recenter)) recenter = gamepad ? "R3" : "C / MMB";
            var cameraLook = gamepad ? "Right Stick" : "Mouse";
            return $"MOVE {move}  ·  JUMP {jump}  ·  LOOK {cameraLook}  ·  RECENTER {recenter}";
        }

        private void RefreshControlHint()
        {
            if (_tip != null)
            {
                _tip.text = ControlHintCopy();
            }
        }

        private void RefreshCopy()
        {
            RefreshGoalCopy();

            if (_tip != null)
            {
                _tip.text = ControlHintCopy();
            }

            RefreshSideQuestCopy();

            if (_partCounter != null)
            {
                _partCounter.text = _crafted ? "BUILT!" : $"{_parts}/3";
                _partCounter.color = _crafted || _parts >= 3 ? RuntimeUiFactory.WarmGold : RuntimeUiFactory.SkyCyan;
            }

            for (var i = 0; i < _partPips.Length; i++)
            {
                if (_partPips[i] == null)
                {
                    continue;
                }

                var collected = _collectedPartIds.Contains(RequiredPartIds[i]);
                _partPips[i].color = collected
                    ? Color.white
                    : new Color(0.84f, 0.90f, 1f, 0.72f);
                if (_partRings[i] != null)
                {
                    _partRings[i].color = collected
                        ? RuntimeUiFactory.WarmGold
                        : new Color(0.28f, 0.38f, 0.60f, 0.78f);
                }
            }

            ApplySummitCard(_goal != null && _goal.text.StartsWith("Summit Wind Survey"));
            ApplyResponsiveLayout();
        }

        private void RefreshGoalCopy()
        {
            if (_goal == null)
            {
                return;
            }

            var nextGoal = NextGoal();
            ApplySummitCard(nextGoal != null && nextGoal.StartsWith("Summit Wind Survey"));
            if (_goal.text == nextGoal)
            {
                return;
            }

            _goal.text = nextGoal;
            ApplyResponsiveLayout();
        }

        private void ApplySummitCard(bool active)
        {
            if (_header != null) _header.text = active ? "SUMMIT SURVEY" : "RAINBOW KINGDOM";
            if (_partCounter != null && active)
            {
                _partCounter.text = $"{_summitSurvey.Progress}/3";
                _partCounter.color = RuntimeUiFactory.SkyCyan;
            }
            else if (_partCounter != null)
            {
                _partCounter.text = _crafted ? "BUILT!" : $"{_parts}/3";
                _partCounter.color = _crafted || _parts >= 3 ? RuntimeUiFactory.WarmGold : RuntimeUiFactory.SkyCyan;
            }
            foreach (var ring in _partRings)
                if (ring != null && ring.gameObject.activeSelf == active) ring.gameObject.SetActive(!active);
        }

        private void RefreshSideQuestCopy()
        {
            if (_questDirector == null)
            {
                _questDirector = Object.FindAnyObjectByType<WorldQuestDirector>();
            }

            if (_sideQuestLine == null)
            {
                return;
            }

            if (IsRainbowHubOpen())
            {
                RefreshHubWayfinder();
                return;
            }

            // Either signal can open the castle without building Boing-O-Matic.
            // Keep the main route available after a player chooses that path.
            if (CastleSignalPowered())
            {
                if (_questDirector != null && !_questDirector.HasReachedCheckpoint("Checkpoint_GulchFar"))
                    RefreshGulchWayfinder(force: true);
                else RefreshRelayWayfinder();
                return;
            }
            if (RefreshCastlePowerHint()) return;

            // The three parts do not auto-build the invention. Point back to the
            // actual Workshop bench so the player can finish the crafting loop
            // before entering Rattle's arena.
            if (_parts >= 3 && !_crafted)
            {
                RefreshWorkshopWayfinder(force: true);
                return;
            }

            if (_parts < 3)
            {
                RefreshPartWayfinder(force: true);
                return;
            }

            // Keep the required route recoverable after the player leaves the main
            // path. The optional-trail row is temporarily reused so this adds no
            // competing HUD panel or sky marker; optional content returns at the
            // checkpoint and after the main crossing objective is complete.
            if (_crafted && !CastleSignalPowered() && RefreshCastlePowerHint()) return;

            if (_crafted && _questDirector != null
                && !_questDirector.HasReachedCheckpoint("Checkpoint_GulchFar"))
            {
                RefreshGulchWayfinder(force: true);
                return;
            }

            if (_ribbonBridgeBuilt && _hasSecretBadge
                && Time.unscaledTime < _ribbonBridgeCompletionCueUntil)
            {
                _sideQuestLine.text = "Bridge complete · Nook reached";
                _sideQuestLine.gameObject.SetActive(true);
                return;
            }

            if (!_ribbonBridgeBuilt || !_hasSecretBadge)
            {
                _sideQuestLine.text = !_ribbonBridgeBuilt
                    ? (_hasSecretBadge
                        ? "Nook found · Ribbon Bridge optional"
                        : "Optional: Ribbon Bridge → Nook")
                    : "Built · Cross to Secret Nook";
                _sideQuestLine.gameObject.SetActive(true);
                return;
            }

            var lines = _questDirector != null ? _questDirector.GetActiveSideQuestLines() : string.Empty;
            _sideQuestLine.text = lines
                .Replace("Find two hidden rainbow wonders", "Wonders")
                .Replace("Collect the Secret Nook badge too", "Nook badge")
                .Replace("Secret Nook badge", "Nook badge")
                .Replace("\n", "   •   ");
            var hasSideTrails = !string.IsNullOrWhiteSpace(_sideQuestLine.text);
            _sideQuestLine.gameObject.SetActive(hasSideTrails);
        }

        private static Sprite LoadRequiredPartSprite(int index)
        {
            if (_requiredPartSprites == null)
            {
                _requiredPartSprites = new Sprite[RequiredPartIconResources.Length];
                for (var i = 0; i < RequiredPartIconResources.Length; i++)
                {
                    var texture = Resources.Load<Texture2D>(RequiredPartIconResources[i]);
                    if (texture != null)
                    {
                        _requiredPartSprites[i] = Sprite.Create(
                            texture,
                            new Rect(0f, 0f, texture.width, texture.height),
                            new Vector2(0.5f, 0.5f),
                            100f);
                    }
                }
            }

            return index >= 0 && index < _requiredPartSprites.Length ? _requiredPartSprites[index] : null;
        }

        private void Update()
        {
            if (Screen.width != _lastLayoutWidth || Screen.height != _lastLayoutHeight)
            {
                ApplyResponsiveLayout();
            }

            using (UpdateMarker.Auto()) UpdateCore();
        }

        private void ApplyResponsiveLayout()
        {
            _lastLayoutWidth = Screen.width;
            _lastLayoutHeight = Screen.height;
            if (_objectiveCard == null || _tipPanel == null)
            {
                return;
            }

            var portrait = Screen.height > Screen.width * 1.15f;
            if (portrait)
            {
                _objectiveCard.anchorMin = new Vector2(0.02f, 0.78f);
                _objectiveCard.anchorMax = new Vector2(0.98f, 0.98f);
                _tipPanel.anchorMin = new Vector2(0.02f, 0.255f);
                _tipPanel.anchorMax = new Vector2(0.98f, 0.315f);
            }
            else
            {
                // Keep the combat reminder's three wrapped lines inside the card.
                // Its lower edge still clears the lower-left Field Kit by ~30 px.
                var expandedGoal = _goal != null
                    && (_goal.text.StartsWith(RattleRelayObjectiveLine)
                        || _goal.text.StartsWith(BoingUnlockedRattleGoalLine));
                // Reserve enough vertical room for the recipe-ordered part waypoint.
                // The compact card clipped that third line in the normal landscape HUD.
                _objectiveCard.anchorMin = new Vector2(0.018f, expandedGoal ? 0.80f : 0.82f);
                _objectiveCard.anchorMax = new Vector2(0.325f, 0.975f);
                _tipPanel.anchorMin = new Vector2(0.315f, 0.018f);
                _tipPanel.anchorMax = new Vector2(0.675f, 0.062f);
            }
        }

        private void UpdateCore()
        {
            if (Time.unscaledTime >= _nextSummitRefresh)
            {
                _nextSummitRefresh = Time.unscaledTime + .5f;
                if (_summitSurvey == null) _summitSurvey = Object.FindAnyObjectByType<RainbowSummitWindSurvey>();
                RefreshGoalCopy();
            }
            RefreshGulchWayfinder();
            RefreshRelayWayfinder();
            RefreshCraftedLandingCue();

            if (_ribbonBridgeCompletionCueUntil > 0f
                && Time.unscaledTime >= _ribbonBridgeCompletionCueUntil)
            {
                _ribbonBridgeCompletionCueUntil = 0f;
                RefreshSideQuestCopy();
            }

            for (var i = 0; i < _partPopTimers.Length; i++)
            {
                if (_partPopTimers[i] > 0f && _partRings[i] != null)
                {
                    _partPopTimers[i] = Mathf.Max(0f, _partPopTimers[i] - Time.unscaledDeltaTime);
                    var u = _partPopTimers[i] / 0.65f;
                    var scale = 1f + Mathf.Sin(u * Mathf.PI) * 0.34f;
                    _partRings[i].rectTransform.localScale = new Vector3(scale, scale, 1f);
                }
            }

            var foundInputReader = false;
            if (_inputReader == null)
            {
                _inputReader = Object.FindAnyObjectByType<SplatInputReader>();
                foundInputReader = _inputReader != null;
            }

            var activeGroup = _inputReader != null ? _inputReader.ActiveBindingGroup : "Keyboard&Mouse";
            var bindingGroupChanged = !foundInputReader
                && _inputReader != null
                && activeGroup != _lastControlHintGroup;
            if (_tip != null && (foundInputReader || bindingGroupChanged))
            {
                _tip.text = ControlHintCopy();
            }

            if (_goal != null && (foundInputReader || bindingGroupChanged))
            {
                RefreshGoalCopy();
            }

            if (bindingGroupChanged && _tipCanvasGroup != null)
            {
                _tipCanvasGroup.gameObject.SetActive(true);
                _tipCanvasGroup.alpha = 1f;
                _tipDismissalStarted = false;
                _tipMovementDuration = 0f;
                _tipDismissDelay = 0f;
            }

            if (_tipCanvasGroup == null || _tipCanvasGroup.alpha <= 0f)
            {
                return;
            }

            if (!_tipDismissalStarted)
            {
                if (_splatMotor == null || !_splatMotor.IsGrounded || _splatMotor.PlanarVelocity.magnitude < 1.4f)
                {
                    _tipMovementDuration = 0f;
                    return;
                }

                _tipMovementDuration += Time.unscaledDeltaTime;
                if (_tipMovementDuration < 4f)
                {
                    return;
                }

                _tipDismissalStarted = true;
                _tipDismissDelay = 4f;
            }

            if (_tipDismissDelay > 0f)
            {
                _tipDismissDelay -= Time.unscaledDeltaTime;
                return;
            }

            _tipCanvasGroup.alpha = Mathf.MoveTowards(_tipCanvasGroup.alpha, 0f, Time.unscaledDeltaTime * 1.8f);
            if (_tipCanvasGroup.alpha <= 0f)
            {
                _tipCanvasGroup.gameObject.SetActive(false);
            }
        }

        private void RefreshPartWayfinder(bool force = false)
        {
            if (_parts >= 3 || _crafted || _sideQuestLine == null)
            {
                return;
            }

            if (!force && Time.unscaledTime < _routeHintRefreshAt)
            {
                return;
            }

            _routeHintRefreshAt = Time.unscaledTime + 0.25f;
            if (_splatMotor == null)
            {
                _splatMotor = Object.FindAnyObjectByType<SplatMotor>();
            }

            var nextPartId = NextMissingPartId();
            if (_splatMotor == null)
            {
                SetSideQuestHint($"Find {ArrivalPartName(nextPartId)}");
                return;
            }

            CollectiblePickup targetPickup = null;
            var pickups = Object.FindObjectsByType<CollectiblePickup>();
            // Keep the waypoint aligned with the authored craft recipe. Selecting
            // the nearest missing part can skip the supported land trail and send
            // Splat across the creek bank to a later pickup.
            foreach (var pickup in pickups)
            {
                if (pickup == null || !pickup.isActiveAndEnabled
                    || pickup.Definition == null || pickup.Definition.Id != nextPartId)
                {
                    continue;
                }

                targetPickup = pickup;
                break;
            }

            var partName = ArrivalPartName(nextPartId);
            if (_splatMotor == null || targetPickup == null)
            {
                SetSideQuestHint($"Find {partName}");
                return;
            }

            var targetId = targetPickup.Definition.Id;
            if (_lastPartWaypointTargetId != targetId)
            {
                _lastPartWaypointTargetId = targetId;
                _partWaypointSector = int.MinValue;
            }

            var delta = targetPickup.transform.position - _splatMotor.transform.position;
            var height = delta.y;
            delta.y = 0f;
            var distance = delta.magnitude;
            var camera = Camera.main;
            var forward = camera != null ? camera.transform.forward : _splatMotor.transform.forward;
            forward.y = 0f;
            forward.Normalize();
            if (forward.sqrMagnitude < 0.01f)
            {
                forward = _splatMotor.transform.forward;
                forward.y = 0f;
                forward.Normalize();
            }

            var right = Vector3.Cross(Vector3.up, forward).normalized;
            var direction = delta.sqrMagnitude > 0.01f ? delta.normalized : forward;
            var angle = Mathf.Atan2(Vector3.Dot(direction, right), Vector3.Dot(direction, forward))
                * Mathf.Rad2Deg;
            var candidateSector = Mathf.RoundToInt(angle / 45f);
            if (_partWaypointSector == int.MinValue
                || Mathf.Abs(Mathf.DeltaAngle(_partWaypointSector * 45f, angle))
                    > 22.5f + PartWaypointSectorHysteresisDegrees)
            {
                _partWaypointSector = candidateSector;
            }

            var sector = _partWaypointSector;
            var bearing = BearingForSector(sector);
            var group = _inputReader != null ? _inputReader.ActiveBindingGroup : "Keyboard&Mouse";
            var controls = group.IndexOf("Gamepad", System.StringComparison.OrdinalIgnoreCase) >= 0
                ? "Left Stick"
                : KeysForSector(sector);
            // Close to a pickup, show the action instead of steering keys.
            if (distance < 2.5f && Mathf.Abs(height) < 1.8f)
            {
                SetSideQuestHint($"{partName} nearby · Walk through to collect");
                return;
            }

            var elevation = height > 1.8f ? " · Higher ground"
                : height < -1.8f ? " · Lower ground" : string.Empty;
            SetSideQuestHint($"{partName} {bearing} {controls} {distance:0.0}m{elevation}");
        }

        private string NextMissingPartId()
        {
            for (var i = 0; i < RequiredPartIds.Length; i++)
            {
                if (!_collectedPartIds.Contains(RequiredPartIds[i]))
                {
                    return RequiredPartIds[i];
                }
            }

            return RequiredPartIds[0];
        }

        private static string ArrivalPartName(string id)
        {
            return id switch
            {
                "component_spring" => "Spring",
                "component_metal_dish" => "Metal dish",
                "component_power_crystal" => "Power crystal",
                _ => "Craft part"
            };
        }

        private static string BearingForSector(int sector)
        {
            return sector switch
            {
                -4 or 4 => "back",
                -3 => "back-left",
                -2 => "left",
                -1 => "ahead-left",
                0 => "ahead",
                1 => "ahead-right",
                2 => "right",
                3 => "back-right",
                _ => "back"
            };
        }

        private string KeysForSector(int sector)
        {
            string Key(string part, string fallback)
            {
                var hint = _inputReader != null
                    ? _inputReader.GetCompositePartBindingHint("Move", "Keyboard&Mouse", part)
                    : string.Empty;
                return string.IsNullOrWhiteSpace(hint) ? fallback : hint;
            }

            var up = Key("up", "W");
            var down = Key("down", "S");
            var left = Key("left", "A");
            var right = Key("right", "D");
            return sector switch
            {
                -4 or 4 => down,
                -3 => $"{down}+{left}",
                -2 => left,
                -1 => $"{up}+{left}",
                0 => up,
                1 => $"{up}+{right}",
                2 => right,
                3 => $"{down}+{right}",
                _ => down
            };
        }

        private void SetSideQuestHint(string hint)
        {
            if (_sideQuestLine.text != hint || !_sideQuestLine.gameObject.activeSelf)
            {
                _sideQuestLine.text = hint;
                _sideQuestLine.gameObject.SetActive(true);
            }
        }

        private void RefreshWorkshopWayfinder(bool force = false)
        {
            if (_parts < 3 || _crafted || _sideQuestLine == null)
            {
                return;
            }

            if (!force && Time.unscaledTime < _routeHintRefreshAt)
            {
                return;
            }

            _routeHintRefreshAt = Time.unscaledTime + 0.25f;
            if (_splatMotor == null)
            {
                _splatMotor = Object.FindAnyObjectByType<SplatMotor>();
            }

            if (_arrivalBuildSite == null)
            {
                var buildSite = Object.FindAnyObjectByType<BuildSite>();
                _arrivalBuildSite = buildSite != null ? buildSite.transform : null;
            }

            if (_splatMotor == null || _arrivalBuildSite == null)
            {
                return;
            }

            var delta = _arrivalBuildSite.position - _splatMotor.transform.position;
            delta.y = 0f;
            var distance = delta.magnitude;
            var camera = Camera.main;
            var forward = camera != null ? camera.transform.forward : _splatMotor.transform.forward;
            forward.y = 0f;
            forward.Normalize();
            if (forward.sqrMagnitude < 0.01f)
            {
                forward = _splatMotor.transform.forward;
                forward.y = 0f;
                forward.Normalize();
            }

            var right = Vector3.Cross(Vector3.up, forward).normalized;
            var direction = delta.sqrMagnitude > 0.01f ? delta.normalized : forward;
            var angle = Mathf.Atan2(Vector3.Dot(direction, right), Vector3.Dot(direction, forward))
                * Mathf.Rad2Deg;
            var sector = Mathf.RoundToInt(angle / 45f);
            var bearing = sector switch
            {
                -4 or 4 => "back",
                -3 => "back-left",
                -2 => "left",
                -1 => "ahead-left",
                0 => "ahead",
                1 => "ahead-right",
                2 => "right",
                3 => "back-right",
                _ => "back"
            };

            var group = _inputReader != null ? _inputReader.ActiveBindingGroup : "Keyboard&Mouse";
            var interact = _inputReader != null ? _inputReader.GetBindingHint("Interact", group) : string.Empty;
            if (string.IsNullOrWhiteSpace(interact))
            {
                interact = group.IndexOf("Gamepad", System.StringComparison.OrdinalIgnoreCase) >= 0
                    ? "A"
                    : "E";
            }

            var hint = $"Workshop {bearing} {Mathf.CeilToInt(distance)}m  ·  {interact} to build";
            if (_sideQuestLine.text != hint || !_sideQuestLine.gameObject.activeSelf)
            {
                _sideQuestLine.text = hint;
                _sideQuestLine.gameObject.SetActive(true);
            }
        }

        private void RefreshGulchWayfinder(bool force = false)
        {
            if (IsRainbowHubOpen() || (!_crafted && !CastleSignalPowered()) || _sideQuestLine == null || _questDirector == null)
            {
                return;
            }

            if (!force && Time.unscaledTime < _routeHintRefreshAt)
            {
                return;
            }

            _routeHintRefreshAt = Time.unscaledTime + 0.25f;
            if (_questDirector.HasReachedCheckpoint("Checkpoint_GulchFar"))
            {
                RefreshSideQuestCopy();
                return;
            }

            if (_gulchCheckpoint == null)
            {
                var checkpoint = GameObject.Find("ART_Checkpoint_GulchFar");
                _gulchCheckpoint = checkpoint != null ? checkpoint.transform : null;
            }

            if (_splatMotor == null)
            {
                _splatMotor = Object.FindAnyObjectByType<SplatMotor>();
            }

            if (_gulchCheckpoint == null || _splatMotor == null)
            {
                return;
            }

            // The courtyard ring is in the boss arena, beyond the far-bank
            // checkpoint. Keep the field arrow on the safe crossing objective;
            // targeting the ring first sends players past the checkpoint and
            // then reverses the waypoint back toward it.
            const string destinationLabel = "Gulch trail";
            var delta = _gulchCheckpoint.position - _splatMotor.transform.position;
            delta.y = 0f;
            var distance = delta.magnitude;
            var camera = Camera.main;
            var forward = camera != null ? camera.transform.forward : _splatMotor.transform.forward;
            forward.y = 0f;
            forward.Normalize();
            if (forward.sqrMagnitude < 0.01f)
            {
                forward = _splatMotor.transform.forward;
                forward.y = 0f;
                forward.Normalize();
            }

            var right = Vector3.Cross(Vector3.up, forward).normalized;
            var direction = delta.sqrMagnitude > 0.01f ? delta.normalized : forward;
            var angle = Mathf.Atan2(Vector3.Dot(direction, right), Vector3.Dot(direction, forward))
                * Mathf.Rad2Deg;
            var sector = Mathf.RoundToInt(angle / 45f);
            // Use plain direction words instead of Unicode arrow glyphs. The
            // browser's legacy UI font omits the arrow code points in WebGL.
            var bearing = sector switch
            {
                -4 or 4 => "back",
                -3 => "back-left",
                -2 => "left",
                -1 => "ahead-left",
                0 => "ahead",
                1 => "ahead-right",
                2 => "right",
                3 => "back-right",
                _ => "back"
            };

            var hint = $"{destinationLabel} {bearing} {Mathf.CeilToInt(distance)}m  ·  Follow the warm lanterns";
            if (_sideQuestLine.text != hint || !_sideQuestLine.gameObject.activeSelf)
            {
                _sideQuestLine.text = hint;
                _sideQuestLine.gameObject.SetActive(true);
            }
        }

        private void RefreshCraftedLandingCue()
        {
            if (!_crafted || _splatMotor == null || _questDirector == null) return;
            if (!_splatMotor.IsGrounded && _splatMotor.WasRecentlyLaunchedByCraftedInvention)
            {
                if (!_trackingCraftedFlight)
                    _craftedFlightLandingSequence = _splatMotor.LastLandingSequenceId;
                _trackingCraftedFlight = true;
            }
            if (!_trackingCraftedFlight || !_splatMotor.IsGrounded) return;
            _trackingCraftedFlight = false;
            if (_splatMotor.LastLandingSequenceId == _craftedFlightLandingSequence
                || !_splatMotor.WalkableSupportUnderCapsuleForDiagnostics) return;
            GameplayFeedback.Toast(_questDirector.HasReachedCheckpoint("Checkpoint_GulchFar")
                ? "On solid ground! Watch Rattle's glowing relay."
                : "On solid ground! Follow the warm lanterns to Gulch.", 2.4f);
        }

        private LevelSession _signalSession;
        private SecretWonderRegistry _signalRegistry;

        private bool CastleSignalPowered()
        {
            if (_signalRegistry == null) _signalRegistry = Object.FindAnyObjectByType<SecretWonderRegistry>();
            var registry = _signalRegistry;
            return registry != null && (registry.HasClaimed("arrival_signal_pinwheel")
                || registry.HasClaimed("arrival_signal_bridge"));
        }

        private bool RefreshCastlePowerHint()
        {
            if (_splatMotor == null) _splatMotor = Object.FindAnyObjectByType<SplatMotor>();
            if (_splatMotor == null || _sideQuestLine == null) return false;
            if (_signalSession == null) _signalSession = Object.FindAnyObjectByType<LevelSession>();
            var session = _signalSession;
            Transform target = null;
            string instruction = null;
            float best = float.PositiveInfinity;
            bool hasSignalCraft = session != null && (session.HasInvention("craft_pinwheel_boost")
                || session.HasInvention("craft_ribbon_bridge"));
            foreach (var station in Object.FindObjectsByType<FieldCraftStation>())
            {
                if (hasSignalCraft) break;
                var id = station.InventionIdForDiagnostics;
                bool pin = id == "craft_pinwheel_boost";
                if (!pin && id != "craft_ribbon_bridge") continue;
                if (session != null && session.HasInvention(id)) continue;
                float distance = (station.transform.position - _splatMotor.transform.position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                target = station.transform;
                instruction = pin ? "Pinwheel bench · needs Rainbow Goo" : "Ribbon Bridge bench · needs Spring";
            }
            if (target == null)
            {
                foreach (var post in Object.FindObjectsByType<RainbowSignalPost>())
                {
                    if (post.PostId != CastlePowerGate.PinwheelSignal && post.PostId != CastlePowerGate.BridgeSignal) continue;
                    bool pin = post.PostId == CastlePowerGate.PinwheelSignal;
                    if (session != null && !session.HasInvention(pin ? "craft_pinwheel_boost" : "craft_ribbon_bridge")) continue;
                    float distance = (post.transform.position - _splatMotor.transform.position).sqrMagnitude;
                    if (distance >= best) continue;
                    best = distance;
                    target = post.transform;
                    instruction = pin ? "Repair Pinwheel signal" : "Repair Bridge signal";
                }
            }
            if (target == null) return false;
            Vector3 delta = target.position - _splatMotor.transform.position;
            delta.y = 0f;
            var cam = Camera.main;
            Vector3 forward = cam != null ? cam.transform.forward : _splatMotor.transform.forward;
            forward.y = 0f;
            float angle = Vector3.SignedAngle(forward, delta, Vector3.up);
            string bearing = Mathf.Abs(angle) > 135f ? "back" : angle > 45f ? "right" : angle < -45f ? "left" : "ahead";
            _sideQuestLine.text = $"{instruction} · {bearing} {Mathf.CeilToInt(delta.magnitude)}m";
            _sideQuestLine.gameObject.SetActive(true);
            return true;
        }

        private void RefreshHubWayfinder()
        {
            if (_sideQuestLine == null) return;
            if (_hubBoard == null && Time.unscaledTime >= _nextHubBoardSearch)
            {
                _nextHubBoardSearch = Time.unscaledTime + 3f;
                _hubBoard = Object.FindAnyObjectByType<RainbowHubRouteBoard>();
            }
            if (_splatMotor == null) _splatMotor = Object.FindAnyObjectByType<SplatMotor>();
            if (_hubBoard == null || _splatMotor == null) return;
            Vector3 origin = _splatMotor.transform.position;
            Vector3 target = _hubBoard.transform.position;
            float distance = Vector3.ProjectOnPlane(target - origin, Vector3.up).magnitude;
            bool gamepad = _inputReader != null && _inputReader.ActiveBindingGroup.IndexOf(
                "Gamepad", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (distance < 7f)
            {
                SetSideQuestHint(gamepad ? "Star-road board · D-pad choose · Interact travel"
                    : "Star-road board · Z/X choose · E travel");
                return;
            }
            Vector3 steering = target;
            if (RainbowTrailNavigator.TryGetSteeringPoint(origin, target, out var point)) steering = point;
            Vector3 direction = Vector3.ProjectOnPlane(steering - origin, Vector3.up).normalized;
            var camera = Camera.main;
            Vector3 forward = Vector3.ProjectOnPlane(
                camera != null ? camera.transform.forward : _splatMotor.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            float angle = Vector3.SignedAngle(forward, direction, Vector3.up);
            string bearing = BearingForSector(Mathf.RoundToInt(angle / 45f));
            SetSideQuestHint($"Hub board {bearing} · {distance:0}m · Follow trail");
        }

        private void RefreshRelayWayfinder()
        {
            if (_sideQuestLine == null || _questDirector == null
                || Time.unscaledTime < _relayHintRefreshAt )
            {
                return;
            }

            _relayHintRefreshAt = Time.unscaledTime + 0.25f;
            if (_arrivalRelay == null)
            {
                _arrivalRelay = Object.FindAnyObjectByType<BossWeakPoint>(FindObjectsInactive.Include);
            }

            if (_splatMotor == null) _splatMotor = Object.FindAnyObjectByType<SplatMotor>();
            if (_arrivalBoss == null)
                _arrivalBoss = Object.FindAnyObjectByType<ScrapStormSentinel>(FindObjectsInactive.Include);
            if (IsRainbowHubOpen())
            {
                RefreshHubWayfinder();
                return;
            }
            var needsPower = !CastleSignalPowered();
            if (needsPower != _powerHintActive)
            {
                var justPowered = _powerHintActive && !needsPower;
                _powerHintActive = needsPower;
                if (justPowered)
                    GameplayFeedback.Toast("Castle power restored! The center gate is opening.", 3f);
                _bossApproachActive = false;
                RefreshGoalCopy();
            }
            if (needsPower && RefreshCastlePowerHint()) return;
            if (!_questDirector.HasReachedCheckpoint("Checkpoint_GulchFar"))
            {
                if (!needsPower) RefreshGulchWayfinder();
                return;
            }
            var approachingBoss = _arrivalBoss != null && !_arrivalBoss.IsEncounterActive
                && _questDirector != null && !_questDirector.IsQuestComplete("arrival_main")
                && _splatMotor != null;
            if (approachingBoss != _bossApproachActive)
            {
                _bossApproachActive = approachingBoss;
                RefreshGoalCopy();
                if (!approachingBoss) RefreshSideQuestCopy();
            }
            if (approachingBoss)
            {
                if (_castleGate == null) _castleGate = Object.FindAnyObjectByType<CastlePowerGate>();
                bool needsPassage = _castleGate != null && !_castleGate.HasPassed;
                var target = needsPassage ? _castleGate.transform.position : _arrivalBoss.transform.position;
                var toBoss = target - _splatMotor.transform.position;
                toBoss.y = 0f;
                var view = Camera.main;
                var viewForward = view != null ? view.transform.forward : _splatMotor.transform.forward;
                viewForward.y = 0f;
                if (viewForward.sqrMagnitude < 0.01f) viewForward = Vector3.forward;
                var turn = Vector3.SignedAngle(viewForward, toBoss, Vector3.up);
                var castleBearing = Mathf.Abs(turn) > 135f ? "back"
                    : turn > 45f ? "right" : turn < -45f ? "left" : "ahead";
                _sideQuestLine.text = needsPassage
                    ? $"Center gate {castleBearing} {Mathf.CeilToInt(toBoss.magnitude)}m · Walk through"
                    : $"Rattle {castleBearing} {Mathf.CeilToInt(toBoss.magnitude)}m · Watch the relay";
                _sideQuestLine.gameObject.SetActive(true);
                return;
            }
            if (_arrivalRelay == null || !_arrivalRelay.gameObject.activeInHierarchy || !_arrivalRelay.IsExposed || _splatMotor == null)
            {
                if (_relayHintVisible)
                {
                    _relayHintVisible = false;
                    RefreshSideQuestCopy();
                }
                return;
            }

            var delta = _arrivalRelay.transform.position - _splatMotor.transform.position;
            delta.y = 0f;
            var camera = Camera.main;
            var forward = camera != null ? camera.transform.forward : _splatMotor.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            var angle = Vector3.SignedAngle(forward, delta, Vector3.up);
            var bearing = Mathf.Abs(angle) > 135f ? "back"
                : angle > 45f ? "right" : angle < -45f ? "left" : "ahead";
            _sideQuestLine.text = $"Relay exposed {bearing} {Mathf.CeilToInt(delta.magnitude)}m · Land on it";
            _sideQuestLine.gameObject.SetActive(true);
            _relayHintVisible = true;
        }

        public static string SummitGoalCopy(Vector3 player, Vector3 target, int progress)
        {
            var delta = player - target;
            delta.y = 0f;
            if (progress >= RainbowSummitWindSurvey.StationCount || delta.sqrMagnitude > 65f * 65f)
                return null;
            return $"Summit Wind Survey {Mathf.Max(0, progress)}/3\nVane {Mathf.CeilToInt(delta.magnitude)}m · Lift or Span, then interact.";
        }

        private string NextGoal()
        {
            if (_summitSurvey != null && _splatMotor != null)
            {
                var summitGoal = SummitGoalCopy(_splatMotor.transform.position, _summitSurvey.Target, _summitSurvey.Progress);
                if (summitGoal != null) return summitGoal;
            }
            if (_questDirector == null)
            {
                _questDirector = Object.FindAnyObjectByType<WorldQuestDirector>();
            }

            if (IsRainbowHubOpen())
            {
                return ArrivalCompleteGoalCopy;
            }

            if (_questDirector != null && _questDirector.IsQuestComplete("arrival_main"))
            {
                return ArrivalCompleteGoalCopy;
            }

            if (CastleSignalPowered())
            {
                if (_questDirector != null && _questDirector.HasReachedCheckpoint("Checkpoint_GulchFar"))
                    return _bossApproachActive
                        ? "Walk through the open center gate into the courtyard to face Rattle."
                        : $"{RattleRelayObjectiveLine}\n{GroundPoundHint()}";
                return "Castle powered! Follow the lantern trail across Gulch, then walk through the open gate.";
            }

            return "Explore for a Paper Pinwheel or Ribbon Bridge. Repair either Castle signal.";
        }

        private string MissingArrivalParts()
        {
            var missing = new List<string>(3);
            if (!_collectedPartIds.Contains("component_spring")) missing.Add("spring");
            if (!_collectedPartIds.Contains("component_metal_dish")) missing.Add("metal dish");
            if (!_collectedPartIds.Contains("component_power_crystal")) missing.Add("power crystal");

            if (missing.Count == 1) return missing[0];
            if (missing.Count == 2) return $"{missing[0]} and {missing[1]}";
            return $"{missing[0]}, {missing[1]}, and {missing[2]}";
        }

        private string GroundPoundHint()
        {
            var group = _inputReader != null ? _inputReader.ActiveBindingGroup : "Keyboard&Mouse";
            var jump = _inputReader != null ? _inputReader.GetBindingHint("Jump", group) : string.Empty;
            var down = _inputReader != null
                ? _inputReader.GetCompositePartBindingHint("Move", group, "down")
                : string.Empty;

            if (group == "Gamepad")
            {
                var move = _inputReader != null ? _inputReader.GetBindingHint("Move", group) : string.Empty;
                down = string.IsNullOrWhiteSpace(move) ? "Left Stick ↓" : $"{move} ↓";
            }
            else if (string.IsNullOrWhiteSpace(down))
            {
                down = "S/↓";
            }

            if (string.IsNullOrWhiteSpace(jump)) jump = group == "Gamepad" ? "South" : "Space";
            return $"Optional ground pound: airborne, hold {down}, tap {jump}";
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void HookSceneLoaded()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInArrival(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode _)
        {
            EnsureInArrival(scene);
        }

        private static void EnsureInArrival(UnityEngine.SceneManagement.Scene scene)
        {
            if (!scene.IsValid() || scene.name == null || !scene.name.Contains("Arrival"))
            {
                return;
            }

            if (Object.FindAnyObjectByType<ArrivalObjectiveCoach>() != null)
            {
                return;
            }

            var go = new GameObject("SYS_ArrivalObjectiveCoach");
            go.AddComponent<ArrivalObjectiveCoach>();
        }
    }
}
