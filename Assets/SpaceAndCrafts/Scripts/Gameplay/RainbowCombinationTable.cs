using System.Collections;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>A two-sample field table. Materials are reusable discoveries.</summary>
    public sealed class RainbowCombinationTable : Interactable
    {
        private static readonly string[] Ids =
            { RainbowMaterialWorkshop.Fiber, RainbowMaterialWorkshop.Resin,
              RainbowMaterialWorkshop.Coil, RainbowMaterialWorkshop.Petal, RainbowMaterialWorkshop.Iron };
        private static readonly string[] Names = { "Ribbon Fiber", "Prism Resin", "Spring Coil", "Wind Petal", "Iron Pebble" };
        private static readonly string[] Properties =
            { "flexible fibers spread tension", "hard resin binds surfaces",
              "a coil stores elastic energy", "a broad petal catches moving air", "iron is pulled by a magnetic field" };
        private static readonly Color[] Colors =
            { new Color(.24f,.63f,.43f), new Color(.82f,.36f,.20f),
              new Color(.72f,.49f,.13f), new Color(.43f,.32f,.78f), new Color(.28f,.39f,.49f) };

        private RainbowMaterialWorkshop _workshop;
        private InventoryComponent _inventory;
        private SplatMotor _motor;
        private SplatInteractor _interactor;
        private SplatAbilityController _abilities;
        private GameplayPauseMenu _pause;
        private bool _motorWasEnabled, _interactorWasEnabled, _abilitiesWasEnabled, _pauseWasEnabled;
        private float _oldTime;
        private CursorLockMode _oldLock;
        private bool _oldVisible, _open, _closing;
        private Canvas _canvas;
        private Text _selection, _feedback;
        private Button _trackButton, _placeButton, _compareButton;
        private string _pendingPlacement;
        private int _inspected = -1, _pendingTrack = -1;
        private readonly Button[] _buttons = new Button[Ids.Length];
        private int _first = -1, _second = -1;
        private int _recipeChoice;
        private GameObject _builder;
        private RainbowMaterialRecipePad _pending;
        private bool _fieldAccess;

        public bool IsOpen => _open;
        public int FirstSelection => _first;
        public int SecondSelection => _second;
        public override string DisplayPrompt => "Open material combination table";

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowCombinationTable") != null) return;
            var go = new GameObject("RainbowCombinationTable");
            go.transform.SetParent(parent, true);
            const float x = -520f, z = 14f;
            go.transform.position = new Vector3(x, RainbowExpanseTerrain.HeightAt(x,z) + .08f, z);
            var table = go.AddComponent<RainbowCombinationTable>();
            var surface = RuntimeSurfaceMaterials.OpaqueTemplate;
            RainbowMaterialWorkshop.Piece(go.transform, PrimitiveType.Cylinder, new Vector3(0,.12f,0),
                new Vector3(1.6f,.12f,1.6f), new Color(.48f,.28f,.15f), surface);
            RainbowMaterialWorkshop.Piece(go.transform, PrimitiveType.Cube, new Vector3(0,.65f,0),
                new Vector3(.32f,.9f,.32f), new Color(.58f,.36f,.19f), surface);
            RainbowMaterialWorkshop.Piece(go.transform, PrimitiveType.Cube, new Vector3(0,1.05f,0),
                new Vector3(1.65f,.18f,1.25f), new Color(.25f,.61f,.82f), surface);
            var sensor = go.AddComponent<SphereCollider>();
            sensor.isTrigger = true; sensor.radius = 1.25f; sensor.center = Vector3.up * .7f;
        }

        protected override void HandleInteract(GameObject interactor)
        {
            if (_open || GameplayPauseMenu.IsPaused) return;
            _workshop = FindAnyObjectByType<RainbowMaterialWorkshop>();
            _inventory = FindAnyObjectByType<InventoryComponent>();
            if (_workshop == null || _inventory == null)
            { GameplayFeedback.Toast("The field workshop is not ready."); return; }
            _builder = interactor;
            _fieldAccess = false;
            Open();
        }

        public bool OpenField(GameObject builder)
        {
            if (_open || GameplayPauseMenu.IsPaused || builder == null) return false;
            _workshop = FindAnyObjectByType<RainbowMaterialWorkshop>();
            _inventory = FindAnyObjectByType<InventoryComponent>();
            if (_workshop == null || _inventory == null) return false;
            _builder = builder;
            _fieldAccess = true;
            Open();
            return true;
        }

        private void Open()
        {
            _pendingPlacement = null;
            _recipeChoice = 0;
            _open = true; _closing = false; _first = _second = _inspected = _pendingTrack = -1; _pending = null;
            _oldTime = Time.timeScale; _oldLock = Cursor.lockState; _oldVisible = Cursor.visible;
            _motor = FindAnyObjectByType<SplatMotor>();
            _interactor = FindAnyObjectByType<SplatInteractor>();
            _abilities = FindAnyObjectByType<SplatAbilityController>();
            _pause = FindAnyObjectByType<GameplayPauseMenu>();
            _motorWasEnabled = _motor != null && _motor.enabled;
            _interactorWasEnabled = _interactor != null && _interactor.enabled;
            _abilitiesWasEnabled = _abilities != null && _abilities.enabled;
            _pauseWasEnabled = _pause != null && _pause.enabled;
            if (_interactorWasEnabled) _interactor.enabled = false;
            if (_motorWasEnabled) _motor.enabled = false;
            if (_abilitiesWasEnabled) _abilities.enabled = false;
            if (_pauseWasEnabled) _pause.enabled = false;
            Time.timeScale = 0f; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            BuildUi();
            Refresh("Prism Resin + Spring Coil makes a portable Pressure Jet. Select missing samples to track them.");
        }

        private static void Place(RectTransform rect, Vector2 min, Vector2 max, Vector2 insetMin, Vector2 insetMax)
        {
            rect.anchorMin = min; rect.anchorMax = max;
            rect.offsetMin = insetMin; rect.offsetMax = insetMax;
        }

        private void BuildUi()
        {
            _canvas = RuntimeUiFactory.EnsureOverlayCanvas("UI_RainbowCombinationTable", 300);
            var shade = RuntimeUiFactory.Panel(_canvas.transform, "Shade", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, new Color(.02f,.03f,.10f,.84f));
            var card = RuntimeUiFactory.RoundedCard(shade, "Field Table", new Vector2(.13f,.10f),
                new Vector2(.87f,.90f), RuntimeUiFactory.NavySurface, RuntimeUiFactory.SkyCyan);
            var title = RuntimeUiFactory.Label(card, "Title", "Field Combination Table", 38, FontStyle.Bold,
                RuntimeUiFactory.WarmGold, TextAnchor.MiddleCenter);
            Place(title.rectTransform, new Vector2(.04f,.86f), new Vector2(.96f,.98f), Vector2.zero, Vector2.zero);
            _selection = RuntimeUiFactory.Label(card, "Samples", "", 25, FontStyle.Bold,
                RuntimeUiFactory.InkLight, TextAnchor.MiddleCenter);
            Place(_selection.rectTransform, new Vector2(.04f,.75f), new Vector2(.96f,.86f), Vector2.zero, Vector2.zero);
            for (var i = 0; i < Ids.Length; i++)
            {
                var col = i % 3; var row = i / 3;
                var x = .05f + col * .305f; var y = .57f - row * .17f;
                var n = i;
                var button = RuntimeUiFactory.MakeButton(card, Names[i], Names[i],
                    new Vector2(x,y), new Vector2(x + .285f,y + .14f), Vector2.zero, Vector2.zero,
                    Colors[i], RuntimeUiFactory.InkLight, 21);
                button.GetComponentInChildren<Text>().text = Names[i] + (_inventory.Has(Ids[i]) ? "" : " · Find");
                button.onClick.AddListener(() => Select(n));
                _buttons[i] = button;
            }
            _feedback = RuntimeUiFactory.Label(card, "Result", "", 23, FontStyle.Normal,
                RuntimeUiFactory.InkMuted, TextAnchor.MiddleCenter);
            Place(_feedback.rectTransform, new Vector2(.06f,.22f), new Vector2(.94f,.39f), Vector2.zero, Vector2.zero);
            var test = RuntimeUiFactory.MakeButton(card, "Test", "Test pair", new Vector2(.04f,.06f),
                new Vector2(.21f,.19f), Vector2.zero, Vector2.zero, RuntimeUiFactory.SplatViolet,
                RuntimeUiFactory.InkLight, 21);
            test.onClick.AddListener(Test);
            _compareButton = RuntimeUiFactory.MakeButton(card, "Compare", "Next result", new Vector2(.23f,.06f),
                new Vector2(.41f,.19f), Vector2.zero, Vector2.zero, RuntimeUiFactory.NavyElevated,
                RuntimeUiFactory.InkLight, 21);
            _compareButton.onClick.AddListener(CycleRecipe);
            _compareButton.interactable = false;
            _trackButton = RuntimeUiFactory.MakeButton(card, "Track", "Track sample", new Vector2(.43f,.06f),
                new Vector2(.61f,.19f), Vector2.zero, Vector2.zero, RuntimeUiFactory.NavyElevated,
                RuntimeUiFactory.InkLight, 19);
            _trackButton.onClick.AddListener(TrackSample);
            _trackButton.interactable = false;
            _placeButton = RuntimeUiFactory.MakeButton(card, "Place", "Place craft", new Vector2(.63f,.06f),
                new Vector2(.81f,.19f), Vector2.zero, Vector2.zero, RuntimeUiFactory.SplatViolet,
                RuntimeUiFactory.InkLight, 19);
            _placeButton.interactable = false;
            _placeButton.onClick.AddListener(PlaceCraft);
            var close = RuntimeUiFactory.MakeButton(card, "Close", "Close", new Vector2(.83f,.06f),
                new Vector2(.94f,.19f), Vector2.zero, Vector2.zero, RuntimeUiFactory.NavyElevated,
                RuntimeUiFactory.InkLight, 23);
            close.onClick.AddListener(() => Close(null));
            RuntimeUiFactory.ConfigureDirectionalNavigation(card);
            GameObject focus = test.gameObject;
            for (int i = 0; i < _buttons.Length; i++) if (_inventory.Has(Ids[i])) { focus = _buttons[i].gameObject; break; }
            EventSystem.current?.SetSelectedGameObject(focus);
        }

        public void Select(int index)
        {
            if (!_open || _closing || index < 0 || index >= Ids.Length) return;
            _inspected = index;
            _recipeChoice = 0;
            if (_trackButton != null)
            {
                bool canTrack = !_inventory.Has(Ids[index]);
                if (_trackButton.interactable != canTrack)
                {
                    _trackButton.interactable = canTrack;
                    RuntimeUiFactory.ConfigureDirectionalNavigation(_trackButton.transform.parent);
                }
            }
            if (!_inventory.Has(Ids[index]))
            {
                Refresh(Names[index] + " · " + Properties[index] + ". Find this sample, or choose Track sample to mark its location.");
                return;
            }
            if (_first == index) { _first = _second; _second = -1; }
            else if (_second == index) _second = -1;
            else if (_first < 0) _first = index;
            else _second = index;
            string detail = Names[index] + " · " + Properties[index] + ".";
            if (_first >= 0 && _second < 0 && (_first == 1 || _first == 2))
            {
                int partner = _first == 1 ? 2 : 1;
                detail += _inventory.Has(Ids[partner])
                    ? " Select " + Names[partner] + " for a Pressure Jet."
                    : " Find " + Names[partner] + " for a Pressure Jet.";
            }
            if (_first >= 0 && _second >= 0)
            {
                var match = FindPair(_first, _second, _recipeChoice, out int count);
                detail = RecipePreview(match, count);
            }
            Refresh(detail);
        }

        private static bool SupportsPlacement(string id) => RainbowPortableCraftKit.Supports(id);

        private void PlaceCraft()
        {
            if (!_open || _closing) return;
            var pair = FindPair(_first, _second);
            if (pair == null || !pair.Built || !SupportsPlacement(pair.RecipeId))
            {
                Refresh("Select an assembled portable craft first.");
                return;
            }
            _pendingPlacement = pair.RecipeId;
            Close(null);
        }

        private void TrackSample()
        {
            if (!_open || _closing || _inspected < 0 || _inventory.Has(Ids[_inspected])) return;
            _pendingTrack = _inspected;
            Close(null);
        }

        private RainbowMaterialRecipePad FindPair(int first, int second)
        {
            return FindPair(first, second, _recipeChoice, out _);
        }

        private RainbowMaterialRecipePad FindPair(int first, int second, int choice, out int count)
        {
            count = 0;
            RainbowMaterialRecipePad selected = null;
            if (_workshop == null || first < 0 || second < 0) return null;
            for (int i = 0; i < _workshop.RecipeCount; i++)
            {
                var pad = _workshop.Recipe(i);
                if (pad == null) continue;
                var parts = pad.RequiredMaterials;
                if (parts == null || parts.Count != 2) continue;
                if (!((parts[0] == Ids[first] && parts[1] == Ids[second])
                    || (parts[1] == Ids[first] && parts[0] == Ids[second]))) continue;
                if (count == choice) selected = pad;
                count++;
            }
            return selected;
        }

        private string RecipePreview(RainbowMaterialRecipePad pad, int count)
        {
            if (pad == null) return "Try another pairing.";
            string use = pad.RecipeId switch
            {
                "rainbow_field_ribbon_span" => "Flexible fibers and hard resin form a bridge across gaps.",
                "rainbow_field_wind_lift" => "Wind lifts the petal on a spring to launch Splat upward.",
                "rainbow_spring_span" => "Elastic tension makes a spring-supported crossing.",
                "rainbow_windcloth_lift" => "Wind catches the cloth to lift Splat.",
                RainbowFieldPairInventions.SlingId => "Stored spring tension launches Splat forward.",
                RainbowFieldPairInventions.JetId => "Place on clear ground and spray the wheel. In the hub, aim for the gold landing circle.",
                RainbowFieldPairInventions.PrismId => "Water the petal to light the prism beacon.",
                RainbowMagnetReel.Id => "The reel pulls iron. Its kit includes movable Iron Pucks and powered Iron Sockets.",
                _ => "Assemble this invention to try its field effect."
            };
            string status = pad.Built
                ? (SupportsPlacement(pad.RecipeId) ? "Built · place in field." : "Built · fixed at bench.")
                : (SupportsPlacement(pad.RecipeId) ? "Test to build · portable." : "Test to build · fixed at bench.");
            return (count > 1 ? $"{_recipeChoice + 1}/{count} · " : "") + pad.Title + " · " + use + " " + status;
        }

        private void CycleRecipe()
        {
            if (!_open || _closing) return;
            FindPair(_first, _second, _recipeChoice, out int count);
            if (count < 2) return;
            _recipeChoice = (_recipeChoice + 1) % count;
            var pad = FindPair(_first, _second);
            Refresh(RecipePreview(pad, count));
        }

        public void Test()
        {
            if (!_open || _closing) return;
            if (_first < 0 || _second < 0) { Refresh("Choose two different samples first."); return; }
            var pad = FindPair(_first, _second);
            if (pad != null)
            {
                if (pad.Built) { FindPair(_first, _second, _recipeChoice, out int count); Refresh(RecipePreview(pad, count)); return; }
                if (_fieldAccess)
                {
                    if (!SupportsPlacement(pad.RecipeId))
                    { Refresh("This invention needs its fixed bench."); return; }
                    if (!pad.TryAssemblePortable(_builder))
                    { Refresh("The invention could not be assembled."); return; }
                    _pendingPlacement = pad.RecipeId;
                    Close(null);
                    return;
                }
                Close(pad);
                return;
            }
            Refresh("These samples need a matching partner. " + Names[_first] + ": " + Properties[_first]
                + ". " + Names[_second] + ": " + Properties[_second] + ". Try another pairing.");
        }

        private void Refresh(string message)
        {
            if (_trackButton != null)
            {
                FindPair(_first, _second, _recipeChoice, out int count);
                bool track = _inspected >= 0 && !_inventory.Has(Ids[_inspected]);
                if (_compareButton != null && _compareButton.interactable != (count > 1))
                {
                    _compareButton.interactable = count > 1;
                    RuntimeUiFactory.ConfigureDirectionalNavigation(_compareButton.transform.parent);
                }
                if (_trackButton.interactable != track)
                {
                    _trackButton.interactable = track;
                    RuntimeUiFactory.ConfigureDirectionalNavigation(_trackButton.transform.parent);
                }
            }
            if (_placeButton != null)
            {
                var pair = FindPair(_first, _second);
                bool available = pair != null && pair.Built && SupportsPlacement(pair.RecipeId);
                if (_placeButton.interactable != available)
                {
                    _placeButton.interactable = available;
                    RuntimeUiFactory.ConfigureDirectionalNavigation(_placeButton.transform.parent);
                }
            }
            if (_selection != null) _selection.text = "Sample 1: " + (_first < 0 ? "empty" : Names[_first])
                + "     Sample 2: " + (_second < 0 ? "empty" : Names[_second]);
            if (_feedback != null) _feedback.text = message;
            for (var i = 0; i < _buttons.Length; i++)
            {
                var b = _buttons[i];
                if (b == null) continue;
                b.GetComponentInChildren<Text>().text = Names[i] + (!_inventory.Has(Ids[i]) ? " · Find"
                    : i == _first || i == _second ? " ✓" : "");
            }
        }

        private void Update()
        {
            if (!_open || _closing) return;
            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            if ((keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                || (gamepad != null && gamepad.buttonEast.wasPressedThisFrame)) Close(null);
        }

        private void Close(RainbowMaterialRecipePad pending)
        {
            if (!_open || _closing) return;
            _closing = true; _pending = pending;
            if (_canvas != null) { Destroy(_canvas.gameObject); _canvas = null; }
            StartCoroutine(ResumeNextFrame());
        }

        private IEnumerator ResumeNextFrame()
        {
            // Let the UI press finish before gameplay and pause input resume.
            yield return null;
            Restore();
            if (_pendingPlacement != null)
            {
                var id = _pendingPlacement;
                _pendingPlacement = null;
                var kit = FindAnyObjectByType<RainbowPortableCraftKit>();
                if (kit == null || !kit.BeginPlacement(id))
                    GameplayFeedback.Toast("This craft cannot be placed here.");
            }
            if (_pendingTrack >= 0)
            {
                var atlas = FindAnyObjectByType<RainbowExpanseAtlas>();
                if (atlas != null) atlas.TrackMaterial(Ids[_pendingTrack]);
                _pendingTrack = -1;
            }
            var pad = _pending; _pending = null;
            if (pad != null && pad.CanInteract) pad.Interact(_builder);
        }

        private void Restore()
        {
            if (!_open) return;
            Time.timeScale = _oldTime; Cursor.lockState = _oldLock; Cursor.visible = _oldVisible;
            if (_motorWasEnabled && _motor != null) _motor.enabled = true;
            if (_interactorWasEnabled && _interactor != null) _interactor.enabled = true;
            if (_abilitiesWasEnabled && _abilities != null) _abilities.enabled = true;
            if (_pauseWasEnabled && _pause != null) _pause.enabled = true;
            _open = _closing = false;
        }

        private void OnDestroy()
        {
            if (_canvas != null) Destroy(_canvas.gameObject);
            Restore();
        }
    }
}
