using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceAndCrafts.UI
{
    /// <summary>
    /// Nintendo-style contextual interaction prompt with sunlit-gold keycap/gamepad badge
    /// and crisp pop-in motion driven by SplatInteractor proximity focus.
    /// </summary>
    public sealed class InteractPromptHud : MonoBehaviour
    {
        private static readonly ProfilerMarker UpdateMarker = new("InteractPromptHud.Update");
        [SerializeField] private SplatInteractor interactor;

        private GameObject _promptRoot;
        private RectTransform _promptRect;
        private Text _keycapText;
        private Text _promptText;
        private Text _recipeHintText;
        private SplatInputReader _input;
        private bool _showingRecipeHint;
        private bool _wasActive;
        private float _shownAt;
        private int _lastLayoutWidth = -1;
        private int _lastLayoutHeight = -1;

        public void Bind(SplatInteractor target)
        {
            interactor = target;
            _input = interactor != null ? interactor.GetComponent<SplatInputReader>() : null;
        }

        private void Awake()
        {
            if (interactor == null)
            {
                interactor = GetComponent<SplatInteractor>()
                    ?? Object.FindAnyObjectByType<SplatInteractor>();
            }

            if (_input == null && interactor != null)
            {
                _input = interactor.GetComponent<SplatInputReader>();
            }

            BuildUi();
        }

        private void Update()
        {
            using (UpdateMarker.Auto()) UpdateCore();
        }

        private void UpdateCore()
        {
            if (Screen.width != _lastLayoutWidth || Screen.height != _lastLayoutHeight)
            {
                ApplyResponsiveLayout();
            }

            if (_promptRoot == null)
            {
                return;
            }

            var focus = interactor != null ? interactor.CurrentFocus : null;
            if (focus == null || !focus.CanInteract || focus is CollectiblePickup || GameplayPauseMenu.IsPaused)
            {
                _promptRoot.SetActive(false);
                _wasActive = false;
                return;
            }

            var action = !string.IsNullOrWhiteSpace(focus.DisplayPrompt)
                ? focus.DisplayPrompt
                : (focus is BuildSite buildSite ? buildSite.PromptLabel : "Interact");
            var showRecipeHint = focus is BuildSite recipeSite && recipeSite.CanCycleRecipes;
            if (_keycapText != null)
            {
                _keycapText.text = GetInteractBindings();
            }

            _promptText.text = action;
            if (showRecipeHint && _recipeHintText != null)
            {
                _recipeHintText.text = $"<color=#FFD659>[{GetCycleRecipeBindings()}]</color>  Change recipe";
            }

            if (_showingRecipeHint != showRecipeHint)
            {
                _showingRecipeHint = showRecipeHint;
                if (_recipeHintText != null) _recipeHintText.gameObject.SetActive(showRecipeHint);
                var primaryRect = _promptText.rectTransform;
                primaryRect.anchorMin = showRecipeHint ? new Vector2(0.22f, 0.44f) : new Vector2(0.22f, 0.08f);
                primaryRect.anchorMax = showRecipeHint ? new Vector2(0.96f, 0.95f) : new Vector2(0.96f, 0.92f);
            }

            if (!_wasActive)
            {
                _wasActive = true;
                _shownAt = Time.unscaledTime;
            }

            if (_promptRect != null)
            {
                var pop = Mathf.Clamp01((Time.unscaledTime - _shownAt) / 0.16f);
                var s = Mathf.Lerp(0.84f, 1f, pop) + Mathf.Sin(pop * Mathf.PI) * 0.05f;
                _promptRect.localScale = new Vector3(s, s, 1f);
            }

            _promptRoot.SetActive(true);
        }

        private void BuildUi()
        {
            var canvas = RuntimeUiFactory.EnsureGameplayHudCanvas("UI_InteractPromptHud", 90);
            var panel = RuntimeUiFactory.RoundedCard(
                canvas.transform,
                "InteractPrompt",
                new Vector2(0.32f, 0.105f),
                new Vector2(0.68f, 0.178f),
                RuntimeUiFactory.NavySurface,
                new Color(1f, 0.84f, 0.36f, 0.78f),
                addShadow: true,
                pill: true);
            panel.GetComponent<Image>().raycastTarget = false;
            _promptRoot = panel.gameObject;
            _promptRect = panel;
            ApplyResponsiveLayout();

            var keycap = RuntimeUiFactory.RoundedCard(
                panel,
                "KeycapBadge",
                new Vector2(0.03f, 0.16f),
                new Vector2(0.19f, 0.84f),
                RuntimeUiFactory.WarmGold,
                Color.clear,
                addShadow: false,
                pill: true);
            keycap.GetComponent<Image>().raycastTarget = false;

            _keycapText = RuntimeUiFactory.Label(
                keycap,
                "KeycapText",
                "E",
                19,
                FontStyle.Bold,
                RuntimeUiFactory.InkDark,
                TextAnchor.MiddleCenter,
                wrap: false);
            RuntimeUiFactory.SetBestFit(_keycapText, 13, 19);

            _promptText = RuntimeUiFactory.Label(
                panel,
                "PromptText",
                "",
                20,
                FontStyle.Bold,
                RuntimeUiFactory.InkLight,
                TextAnchor.MiddleLeft,
                wrap: false);
            _promptText.rectTransform.anchorMin = new Vector2(0.22f, 0.08f);
            _promptText.rectTransform.anchorMax = new Vector2(0.96f, 0.92f);
            _promptText.rectTransform.offsetMin = Vector2.zero;
            _promptText.rectTransform.offsetMax = Vector2.zero;
            RuntimeUiFactory.SetBestFit(_promptText, 15, 20);

            _recipeHintText = RuntimeUiFactory.Label(
                panel,
                "RecipeHintText",
                "",
                14,
                FontStyle.Bold,
                RuntimeUiFactory.InkMuted,
                TextAnchor.MiddleLeft,
                wrap: false);
            _recipeHintText.rectTransform.anchorMin = new Vector2(0.22f, 0.04f);
            _recipeHintText.rectTransform.anchorMax = new Vector2(0.96f, 0.45f);
            _recipeHintText.rectTransform.offsetMin = Vector2.zero;
            _recipeHintText.rectTransform.offsetMax = Vector2.zero;
            RuntimeUiFactory.SetBestFit(_recipeHintText, 12, 14);
            _recipeHintText.gameObject.SetActive(false);

            _promptRoot.SetActive(false);
        }

        private void ApplyResponsiveLayout()
        {
            _lastLayoutWidth = Screen.width;
            _lastLayoutHeight = Screen.height;
            if (_promptRect == null)
            {
                return;
            }

            if (Screen.height > Screen.width * 1.15f)
            {
                _promptRect.anchorMin = new Vector2(0.08f, 0.45f);
                _promptRect.anchorMax = new Vector2(0.92f, 0.51f);
            }
            else
            {
                _promptRect.anchorMin = new Vector2(0.32f, 0.105f);
                _promptRect.anchorMax = new Vector2(0.68f, 0.178f);
            }
        }

        private string GetInteractBindings()
        {
            return GetActiveBindingHint("Interact", "E", "X");
        }

        private string GetCycleRecipeBindings()
        {
            return GetActiveBindingHint("CycleRecipe", "Q", "RB");
        }

        private string GetActiveBindingHint(string actionName, string keyboardFallback, string gamepadFallback)
        {
            var bindingGroup = _input != null ? _input.ActiveBindingGroup : "Keyboard&Mouse";
            var hint = _input != null ? _input.GetBindingHint(actionName, bindingGroup) : string.Empty;
            if (!string.IsNullOrWhiteSpace(hint))
            {
                return hint;
            }

            return bindingGroup == "Gamepad" ? gamepadFallback : keyboardFallback;
        }
    }
}
