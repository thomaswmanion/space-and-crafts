using System;
using System.Collections.Generic;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace SpaceAndCrafts.UI
{
    /// <summary>Runtime control rebinding for the gameplay actions used by Splat.</summary>
    public sealed class InputRebindPanel : MonoBehaviour
    {
        private const string OverridesKey = "SpaceAndCrafts.InputOverrides.v1";
        private static readonly string[] ActionNames =
        {
            "Jump", "Interact", "CycleRecipe", "RecenterCamera", "WaterGun", "Invisibility", "Phase", "Pause"
        };
        private static readonly string[] ActionLabels =
        {
            "JUMP", "INTERACT", "CRAFT RECIPE", "RECENTER CAMERA", "WATER GUN", "INVISIBILITY", "PHASE", "PAUSE"
        };
        private static readonly string[] MoveParts = { "up", "down", "left", "right" };
        private static readonly string[] MoveLabels = { "MOVE UP", "MOVE DOWN", "MOVE LEFT", "MOVE RIGHT" };

        private InputActionAsset _asset;
        private InputActionMap _map;
        private GameObject _card;
        private Text _message;
        private Text _controlsHint;
        private Button _backButton;
        private Button _keyboardTab;
        private Button _gamepadTab;
        private Button _movementSetButton;
        private Button _resetButton;
        private readonly List<GameObject> _rows = new List<GameObject>();
        private InputActionRebindingExtensions.RebindingOperation _operation;
        private InputAction _rebindAction;
        private bool _rebindActionWasEnabled;
        private bool _keyboardMode = true;
        private bool _arrowMovementMode;
        private bool _closing;
        private bool _overridesLoaded;
        private Action _onClose;
        private static int _finishedRebindFrame = int.MinValue;

        public static bool IsRebinding { get; private set; }
        public static bool SuppressPauseToggle => IsRebinding || Time.frameCount == _finishedRebindFrame;
        public static event Action BindingsChanged;
        public bool IsOpen => _card != null && _card.activeSelf;

        public void Initialize(Transform parent, SplatInputReader reader, Action onClose)
        {
            TryBindAsset(reader);
            _onClose = onClose;
            BuildUi(parent);
        }

        public void Open()
        {
            if (_card == null) return;
            if (_asset == null) TryBindAsset(FindAnyObjectByType<SplatInputReader>());
            _card.SetActive(true);
            _keyboardMode = true;
            if (_movementSetButton != null)
            {
                _movementSetButton.gameObject.SetActive(true);
                _movementSetButton.GetComponentInChildren<Text>().text =
                    _arrowMovementMode ? "MOVE KEYS: ARROWS" : "MOVE KEYS: WASD";
            }
            _message.text = $"Choose a control to change. {GetCancelHint()} exits a rebind.";
            BuildRows();
            RefreshControlsHint();
            SetSelected(_keyboardTab);
        }

        public void Close()
        {
            if (_operation != null)
            {
                _closing = true;
                _operation.Cancel();
                return;
            }

            _card?.SetActive(false);
            _onClose?.Invoke();
        }

        private void OnDestroy()
        {
            _operation?.Dispose();
            IsRebinding = false;
            _finishedRebindFrame = Time.frameCount;
        }

        private void BuildUi(Transform parent)
        {
            var card = RuntimeUiFactory.RoundedCard(parent, "ControlsRebindCard",
                new Vector2(0.12f, 0.07f), new Vector2(0.88f, 0.93f), RuntimeUiFactory.NavyDeep,
                new Color(0.58f, 0.84f, 1f, 0.82f), addShadow: true);
            _card = card.gameObject;

            var title = RuntimeUiFactory.Label(card, "ControlsTitle", "CONTROLS", 32, FontStyle.Bold,
                RuntimeUiFactory.WarmGold, TextAnchor.MiddleCenter);
            title.rectTransform.anchorMin = new Vector2(0.05f, 0.89f);
            title.rectTransform.anchorMax = new Vector2(0.95f, 0.98f);

            _keyboardTab = RuntimeUiFactory.MakeButton(card, "KeyboardTab", "KEYBOARD & MOUSE",
                new Vector2(0.08f, 0.82f), new Vector2(0.49f, 0.885f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, RuntimeUiFactory.WarmGold, 16);
            _keyboardTab.onClick.AddListener(() => SelectDevice(true));
            _gamepadTab = RuntimeUiFactory.MakeButton(card, "GamepadTab", "CONTROLLER",
                new Vector2(0.51f, 0.82f), new Vector2(0.92f, 0.885f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, RuntimeUiFactory.WarmGold, 16);
            _gamepadTab.onClick.AddListener(() => SelectDevice(false));

            _controlsHint = RuntimeUiFactory.Label(card, "ControlsHint",
                "", 12, FontStyle.Bold,
                RuntimeUiFactory.InkLight, TextAnchor.MiddleLeft);
            _controlsHint.rectTransform.anchorMin = new Vector2(0.06f, 0.765f);
            _controlsHint.rectTransform.anchorMax = new Vector2(0.54f, 0.82f);

            _movementSetButton = RuntimeUiFactory.MakeButton(card, "MovementSet",
                "MOVE KEYS: WASD", new Vector2(0.58f, 0.765f), new Vector2(0.94f, 0.82f),
                Vector2.zero, Vector2.zero, RuntimeUiFactory.NavyElevated, RuntimeUiFactory.SkyCyan, 14);
            _movementSetButton.onClick.AddListener(ToggleMovementSet);

            _message = RuntimeUiFactory.Label(card, "ControlsStatus", "", 15, FontStyle.Bold,
                RuntimeUiFactory.SkyCyan, TextAnchor.MiddleCenter);
            _message.rectTransform.anchorMin = new Vector2(0.05f, 0.10f);
            _message.rectTransform.anchorMax = new Vector2(0.95f, 0.155f);

            _resetButton = RuntimeUiFactory.MakeButton(card, "ResetControls", "RESET DEFAULTS",
                new Vector2(0.08f, 0.025f), new Vector2(0.40f, 0.095f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, RuntimeUiFactory.WarmGold, 16);
            _resetButton.onClick.AddListener(ResetDefaults);
            _backButton = RuntimeUiFactory.MakeButton(card, "ControlsBack", "BACK",
                new Vector2(0.60f, 0.025f), new Vector2(0.92f, 0.095f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.CoralCta, Color.white, 18);
            _backButton.onClick.AddListener(Close);

            _card.SetActive(false);
        }

        private void SelectDevice(bool keyboard)
        {
            if (_operation != null) return;
            _keyboardMode = keyboard;
            if (_movementSetButton != null) _movementSetButton.gameObject.SetActive(keyboard);
            _message.text = $"Select a binding to change. {GetCancelHint()} exits a rebind.";
            BuildRows();
            SetSelected(keyboard ? _keyboardTab : _gamepadTab);
        }

        private void ToggleMovementSet()
        {
            if (_operation != null) return;
            _arrowMovementMode = !_arrowMovementMode;
            _movementSetButton.GetComponentInChildren<Text>().text =
                _arrowMovementMode ? "MOVE KEYS: ARROWS" : "MOVE KEYS: WASD";
            _message.text = _arrowMovementMode
                ? "Arrow key bindings shown. Select a binding to rebind."
                : "WASD bindings shown. Select a binding to rebind.";
            BuildRows();
            SetSelected(_movementSetButton);
        }

        private void BuildRows()
        {
            foreach (var row in _rows)
            {
                if (row == null) continue;
                row.SetActive(false);
                Destroy(row);
            }
            _rows.Clear();

            if (_map == null)
            {
                _message.text = "Controls are unavailable in this scene.";
                RefreshControlsHint();
                return;
            }

            if (_keyboardMode)
            {
                for (var i = 0; i < MoveParts.Length; i++)
                    AddBindingRow(MoveLabels[i], "Move", "Keyboard&Mouse", MoveParts[i],
                        _arrowMovementMode ? "Arrows" : "WASD");
                for (var i = 0; i < ActionNames.Length; i++)
                    AddBindingRow(ActionLabels[i], ActionNames[i], "Keyboard&Mouse", null);
            }
            else
            {
                AddBindingRow("MOVE", "Move", "Gamepad", null);
                AddBindingRow("CAMERA LOOK", "Look", "Gamepad", null);
                for (var i = 0; i < ActionNames.Length; i++)
                    AddBindingRow(ActionLabels[i], ActionNames[i], "Gamepad", null);
            }

            RefreshControlsHint();
            RuntimeUiFactory.ConfigureDirectionalNavigation(_card.transform);
        }

        private void RefreshControlsHint()
        {
            if (_controlsHint == null) return;
            var move = _map?.FindAction("Move", false);
            var jump = _map?.FindAction("Jump", false);
            if (move == null || jump == null)
            {
                _controlsHint.text = "AIRBORNE POUND: HOLD DOWN, TAP JUMP";
                return;
            }

            var downIndex = _keyboardMode
                ? FindBinding(move, "Keyboard&Mouse", "down", _arrowMovementMode ? "Arrows" : "WASD")
                : FindBinding(move, "Gamepad", null);
            var jumpIndex = FindBinding(jump, _keyboardMode ? "Keyboard&Mouse" : "Gamepad", null);
            var down = downIndex >= 0 ? move.GetBindingDisplayString(downIndex) : "DOWN";
            if (!_keyboardMode) down += " DOWN";
            var jumpDisplay = jumpIndex >= 0 ? jump.GetBindingDisplayString(jumpIndex) : "JUMP";
            _controlsHint.text = $"AIRBORNE POUND: HOLD {down}, TAP {jumpDisplay}";
        }

        private void AddBindingRow(string label, string actionName, string group, string compositePart,
            string compositeName = null)
        {
            var action = _map.FindAction(actionName, false);
            if (action == null) return;
            var bindingIndex = FindBinding(action, group, compositePart, compositeName);
            if (bindingIndex < 0) return;

            var index = _rows.Count;
            var bottom = 0.755f - index * 0.048f;
            var row = new GameObject("BindingRow_" + actionName + "_" + (compositePart ?? group),
                typeof(RectTransform));
            row.transform.SetParent(_card.transform, false);
            var rect = (RectTransform)row.transform;
            rect.anchorMin = new Vector2(0.07f, bottom - 0.045f);
            rect.anchorMax = new Vector2(0.93f, bottom);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            _rows.Add(row);

            var labelText = RuntimeUiFactory.Label(row.transform, "ActionLabel", label, 16, FontStyle.Bold,
                RuntimeUiFactory.InkLight, TextAnchor.MiddleLeft);
            labelText.rectTransform.anchorMin = new Vector2(0f, 0f);
            labelText.rectTransform.anchorMax = new Vector2(0.46f, 1f);

            var button = RuntimeUiFactory.MakeButton(row.transform, "RebindButton",
                action.GetBindingDisplayString(bindingIndex), new Vector2(0.48f, 0.02f), new Vector2(1f, 0.98f),
                Vector2.zero, Vector2.zero, RuntimeUiFactory.NavyElevated, RuntimeUiFactory.SkyCyan, 15);
            var capturedIndex = bindingIndex;
            button.onClick.AddListener(() => BeginRebind(action, capturedIndex, group, button));
        }

        private int FindBinding(InputAction action, string group, string compositePart, string compositeName = null)
        {
            if (compositePart != null && !string.IsNullOrEmpty(compositeName))
            {
                var rootIndex = -1;
                for (var i = 0; i < action.bindings.Count; i++)
                {
                    var binding = action.bindings[i];
                    if (binding.isComposite && HasGroup(binding, group) &&
                        string.Equals(binding.name, compositeName, StringComparison.OrdinalIgnoreCase))
                    {
                        rootIndex = i;
                        break;
                    }
                }

                if (rootIndex < 0) return -1;
                for (var i = rootIndex + 1; i < action.bindings.Count && !action.bindings[i].isComposite; i++)
                {
                    var binding = action.bindings[i];
                    if (binding.isPartOfComposite && HasGroup(binding, group) &&
                        string.Equals(binding.name, compositePart, StringComparison.OrdinalIgnoreCase)) return i;
                }
                return -1;
            }

            for (var i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                if (binding.isComposite) continue;
                if (!HasGroup(binding, group)) continue;
                if (compositePart != null)
                {
                    if (binding.isPartOfComposite && string.Equals(binding.name, compositePart,
                        StringComparison.OrdinalIgnoreCase)) return i;
                }
                else if (!binding.isPartOfComposite) return i;
            }
            return -1;
        }

        private static bool HasGroup(InputBinding binding, string group)
        {
            if (string.IsNullOrEmpty(binding.groups)) return false;
            foreach (var item in binding.groups.Split(';'))
                if (string.Equals(item.Trim(), group, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private void BeginRebind(InputAction action, int bindingIndex, string group, Button button)
        {
            if (_operation != null || action == null) return;
            _message.text = $"Listening… press {GetCancelHint()} to stop.";
            button.interactable = false;
            IsRebinding = true;
            _rebindAction = action;
            _rebindActionWasEnabled = action.enabled;
            if (_rebindActionWasEnabled) action.Disable();

            InputActionRebindingExtensions.RebindingOperation operation = null;
            try
            {
                operation = action.PerformInteractiveRebinding(bindingIndex);
                if (_keyboardMode) operation.WithControlsExcluding("<Gamepad>");
                else operation.WithControlsHavingToMatchPath("<Gamepad>");
                var cancelPath = _keyboardMode ? "<Keyboard>/escape" : "<Gamepad>/buttonEast";
                var rejectedConflict = string.Empty;
                _operation = operation
                    .WithCancelingThrough(cancelPath)
                    .OnMatchWaitForAnother(0.1f)
                    .OnCancel(_ => FinishRebind(button, "Rebind canceled."))
                    .OnApplyBinding((op, path) =>
                    {
                        var selected = op.selectedControl;
                        if (selected == null) return;

                        var conflict = FindConflict(action, bindingIndex, group, selected);
                        if (conflict != null)
                        {
                            // The Input System applies a rebind before invoking
                            // OnComplete. Validate here so a rejected key never
                            // reaches the action's binding overrides.
                            rejectedConflict =
                                $"{selected.displayName} is already assigned to {conflict}. Choose another control.";
                            return;
                        }

                        action.ApplyBindingOverride(bindingIndex, path);
                    })
                    .OnComplete(op =>
                    {
                        var selected = op.selectedControl;
                        if (selected == null)
                        {
                            FinishRebind(button, "No control selected.");
                            return;
                        }

                        if (!string.IsNullOrEmpty(rejectedConflict))
                        {
                            FinishRebind(button, rejectedConflict);
                            return;
                        }

                        SaveOverrides();
                        BindingsChanged?.Invoke();
                        FinishRebind(button, "Binding saved.");
                    });
                _operation.Start();
            }
            catch (Exception exception)
            {
                operation?.Dispose();
                _operation = null;
                IsRebinding = false;
                if (button != null) button.interactable = true;
                RestoreRebindAction();
                _message.text = $"Could not start rebind: {exception.Message}";
            }
        }

        private string GetCancelHint()
        {
            return _keyboardMode ? "Escape" : "Controller B / Circle";
        }

        private string FindConflict(InputAction targetAction, int targetIndex, string group, InputControl selected)
        {
            foreach (var action in _map.actions)
            {
                for (var i = 0; i < action.bindings.Count; i++)
                {
                    if (action == targetAction && i == targetIndex) continue;
                    var binding = action.bindings[i];
                    if (binding.isComposite || !HasGroup(binding, group)) continue;
                    var effectivePath = binding.effectivePath;
                    if (!string.IsNullOrEmpty(effectivePath)
                        && InputControlPath.Matches(effectivePath, selected))
                        return action.name;
                }
            }
            return null;
        }

        private void FinishRebind(Button button, string message)
        {
            var selectedRowIndex = button != null && button.transform.parent != null
                ? _rows.IndexOf(button.transform.parent.gameObject)
                : -1;
            if (button != null) button.interactable = true;
            _message.text = message;
            IsRebinding = false;
            // The same Escape/Start input that completed or canceled this
            // operation is still visible to GameplayPauseMenu.Update this
            // frame. Suppress that edge so the rebind panel stays open.
            _finishedRebindFrame = Time.frameCount;
            var completed = _operation;
            _operation = null;
            completed?.Dispose();
            RestoreRebindAction();
            if (_closing)
            {
                _closing = false;
                _card.SetActive(false);
                _onClose?.Invoke();
                return;
            }
            BuildRows();
            var focusRowIndex = selectedRowIndex >= 0 && selectedRowIndex < _rows.Count
                ? selectedRowIndex
                : 0;
            var focusButton = _rows.Count > 0
                ? _rows[focusRowIndex].GetComponentInChildren<Button>()
                : null;
            EventSystem.current?.SetSelectedGameObject(focusButton != null ? focusButton.gameObject : null);
        }

        private void RestoreRebindAction()
        {
            var action = _rebindAction;
            var shouldEnable = _rebindActionWasEnabled;
            _rebindAction = null;
            _rebindActionWasEnabled = false;
            if (shouldEnable && action != null && !action.enabled) action.Enable();
        }

        private void ResetDefaults()
        {
            if (_operation != null || _asset == null) return;
            _asset.RemoveAllBindingOverrides();
            PlayerPrefs.DeleteKey(OverridesKey);
            PlayerPrefs.Save();
            _message.text = "Default controls restored.";
            BuildRows();
            BindingsChanged?.Invoke();
        }

        private void SaveOverrides()
        {
            PlayerPrefs.SetString(OverridesKey, _asset.SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
        }

        private void LoadSavedOverrides()
        {
            if (_asset == null || _overridesLoaded) return;
            _overridesLoaded = true;
            if (!PlayerPrefs.HasKey(OverridesKey)) return;
            var json = PlayerPrefs.GetString(OverridesKey, string.Empty);
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                _asset.LoadBindingOverridesFromJson(json);
                // Startup overrides change the same action asset that gameplay and
                // HUD binding hints read. Notify any already-enabled UI so cached
                // labels match the persisted controls immediately.
                BindingsChanged?.Invoke();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[InputRebindPanel] Saved controls could not be loaded and were cleared: {exception.Message}", this);
                PlayerPrefs.DeleteKey(OverridesKey);
                PlayerPrefs.Save();
                _message.text = "Saved controls were invalid; defaults are active.";
            }
        }

        private void TryBindAsset(SplatInputReader reader)
        {
            if (reader == null || reader.ActionAsset == null) return;
            _asset = reader.ActionAsset;
            _map = _asset.FindActionMap("Player", false);
            LoadSavedOverrides();
        }

        private static void SetSelected(Selectable target)
        {
            EventSystem.current?.SetSelectedGameObject(target != null ? target.gameObject : null);
        }
    }
}
