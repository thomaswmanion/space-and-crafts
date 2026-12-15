using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace SpaceAndCrafts.Player
{
    /// <summary>
    /// Reads Unity Input System actions into movement and device-aware look intents.
    /// Wire an InputActionAsset in the inspector once the project is created.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class SplatInputReader : MonoBehaviour
    {
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private string actionMapName = "Player";
        [SerializeField] private string moveActionName = "Move";
        [SerializeField] private string lookActionName = "Look";
        [SerializeField] private string jumpActionName = "Jump";
        [SerializeField] private string interactActionName = "Interact";
        [SerializeField] private string cycleRecipeActionName = "CycleRecipe";
        [SerializeField] private string recenterCameraActionName = "RecenterCamera";
        [SerializeField] private string waterGunActionName = "WaterGun";
        [SerializeField] private string invisibilityActionName = "Invisibility";
        [SerializeField] private string phaseActionName = "Phase";
        [SerializeField] [Range(0f, 0.4f)] private float moveDeadzone = 0.12f;
        [SerializeField] [Range(0.5f, 2.5f)] private float moveResponse = 1.35f;
        [SerializeField] [Range(0f, 0.4f)] private float lookDeadzone = 0.08f;
        [SerializeField] [Range(0.5f, 2.5f)] private float lookResponse = 1.15f;

        private InputActionMap _map;
        private InputAction _move;
        private InputAction _look;
        private InputAction _jump;
        private InputAction _interact;
        private InputAction _cycleRecipe;
        private InputAction _recenterCamera;
        private InputAction _waterGun;
        private InputAction _invisibility;
        private InputAction _phase;
        private InputActionAsset _boundInputActions;
        private string _boundActionMapName;
        private bool _warnedMissingAsset;
        private bool _warnedMissingMap;
        private bool _wasPausedLastUpdate;
#if UNITY_EDITOR
        private int _interactInputActionPressCountForDiagnostics;
        private string _lastInteractInputControlForDiagnostics = "none";
        private int _lastInteractInputPressFrameForDiagnostics = -1;
#endif

        public Vector2 Move { get; private set; }
        /// <summary>The shared action asset used by gameplay and runtime control settings.</summary>
        public InputActionAsset ActionAsset => inputActions;
        public Vector2 Look { get; private set; }
        public bool LookIsMouseDelta { get; private set; }
        public bool LookIsGamepadStick { get; private set; }
        public bool JumpPressedThisFrame { get; private set; }
        public bool JumpHeld { get; private set; }
        public bool InteractPressedThisFrame { get; private set; }
        public bool CycleRecipePressedThisFrame { get; private set; }
        public bool RecenterCameraPressedThisFrame { get; private set; }
        public bool WaterGunPressedThisFrame { get; private set; }
        public bool WaterGunHeld { get; private set; }
        public bool InvisibilityPressedThisFrame { get; private set; }
        public bool PhasePressedThisFrame { get; private set; }
        public bool PhaseActionEnabledForDiagnostics => _phase != null && _phase.enabled;
        public string PhaseActiveControlPathForDiagnostics => _phase?.activeControl?.path ?? "none";
        public string ActiveBindingGroup { get; private set; } = "Keyboard&Mouse";
#if UNITY_EDITOR
        public int InteractInputActionPressCountForDiagnostics => _interactInputActionPressCountForDiagnostics;
        public string LastInteractInputControlForDiagnostics => _lastInteractInputControlForDiagnostics;
        public int LastInteractInputPressFrameForDiagnostics => _lastInteractInputPressFrameForDiagnostics;
#endif

        public string GetBindingHint(string actionName, string bindingGroup)
        {
            var map = inputActions != null
                ? inputActions.FindActionMap(actionMapName, throwIfNotFound: false)
                : null;
            var action = map != null ? map.FindAction(actionName, throwIfNotFound: false) : null;
            if (action == null)
            {
                return string.Empty;
            }

            return action.GetBindingDisplayString(group: bindingGroup);
        }

        public string GetCompositePartBindingHint(string actionName, string bindingGroup, string partName)
        {
            var map = inputActions != null
                ? inputActions.FindActionMap(actionMapName, throwIfNotFound: false)
                : null;
            var action = map != null ? map.FindAction(actionName, throwIfNotFound: false) : null;
            if (action == null || string.IsNullOrWhiteSpace(partName)) return string.Empty;

            for (var i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                if (!binding.isPartOfComposite
                    || !string.Equals(binding.name, partName, System.StringComparison.OrdinalIgnoreCase)
                    || string.IsNullOrEmpty(binding.groups)) continue;

                var groups = binding.groups.Split(';');
                for (var groupIndex = 0; groupIndex < groups.Length; groupIndex++)
                {
                    if (string.Equals(groups[groupIndex].Trim(), bindingGroup,
                        System.StringComparison.OrdinalIgnoreCase))
                        return action.GetBindingDisplayString(i);
                }
            }

            return string.Empty;
        }

        public bool HasBinding(string actionName, string bindingGroup)
        {
            var map = inputActions != null
                ? inputActions.FindActionMap(actionMapName, throwIfNotFound: false)
                : null;
            var action = map != null ? map.FindAction(actionName, throwIfNotFound: false) : null;
            if (action == null) return false;

            for (var i = 0; i < action.bindings.Count; i++)
            {
                var groups = action.bindings[i].groups;
                if (string.IsNullOrEmpty(groups)) continue;
                var groupList = groups.Split(';');
                for (var groupIndex = 0; groupIndex < groupList.Length; groupIndex++)
                {
                    if (string.Equals(groupList[groupIndex].Trim(), bindingGroup,
                        System.StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            return false;
        }

        private bool _debugOverride;
        private Vector2 _debugMove;
        private Vector2 _debugLook;
        private bool _debugJumpPulse;
        private bool _debugJumpHeld;
        private bool _debugInteractPulse;
        private bool _debugWaterGunPulse;
        private bool _debugWaterGunHeld;
        private bool _debugInvisibilityPulse;
        private bool _debugPhasePulse;

        /// <summary>Smoke/characterization only — overrides device input while active.</summary>
        public void DebugSetMove(Vector2 move)
        {
            _debugOverride = true;
            _debugMove = Vector2.ClampMagnitude(move, 1f);
        }

        public void DebugSetLook(Vector2 look)
        {
            _debugOverride = true;
            _debugLook = look;
        }

        public void DebugPulseJump(bool held = true)
        {
            _debugOverride = true;
            _debugJumpPulse = true;
            _debugJumpHeld = held;
        }

        /// <summary>Sets only the held state for smoke tests without creating a new jump press edge.</summary>
        public void DebugSetJumpHeld(bool held)
        {
            _debugOverride = true;
            _debugJumpHeld = held;
        }

        public void DebugPulseInteract()
        {
            _debugOverride = true;
            _debugInteractPulse = true;
        }

        public void DebugPulseWaterGun(bool held = false)
        {
            _debugOverride = true;
            _debugWaterGunPulse = true;
            _debugWaterGunHeld = held;
        }

        public void DebugPulseInvisibility()
        {
            _debugOverride = true;
            _debugInvisibilityPulse = true;
        }

        public void DebugPulsePhase()
        {
            _debugOverride = true;
            _debugPhasePulse = true;
        }

        public void DebugClear()
        {
            _debugOverride = false;
            _debugMove = Vector2.zero;
            _debugLook = Vector2.zero;
            _debugJumpPulse = false;
            _debugJumpHeld = false;
            _debugInteractPulse = false;
        }

        private void OnEnable()
        {
            EnsureInputMap();
        }

        private void OnDisable()
        {
            ReleaseInputMap();
        }

        private void OnActionTriggered(InputAction.CallbackContext context)
        {
            var device = context.control != null ? context.control.device : null;
            NotifyInputDeviceUsed(device);
        }

        /// <summary>
        /// Updates device-aware prompts for controls polled directly by a gameplay
        /// feature instead of being routed through this reader's action map.
        /// </summary>
        public void NotifyInputDeviceUsed(InputDevice device)
        {
            if (device is Gamepad)
            {
                ActiveBindingGroup = "Gamepad";
            }
            else if (device is Keyboard || device is Mouse)
            {
                ActiveBindingGroup = "Keyboard&Mouse";
            }
        }

        private void Update()
        {
            var gameplayPaused = Time.timeScale <= 0.01f;
            var resumedThisUpdate = _wasPausedLastUpdate && !gameplayPaused;
            _wasPausedLastUpdate = gameplayPaused;

            // Runtime-built player objects can receive their action asset after
            // AddComponent has already fired OnEnable. Retry only while the
            // configured asset/map is not the one currently bound.
            EnsureInputMap();
            if (_debugOverride)
            {
                Move = _debugMove;
                Look = _debugLook;
                LookIsMouseDelta = false;
                LookIsGamepadStick = false;
                JumpPressedThisFrame = _debugJumpPulse;
                JumpHeld = _debugJumpHeld;
                InteractPressedThisFrame = _debugInteractPulse;
                CycleRecipePressedThisFrame = false;
                RecenterCameraPressedThisFrame = false;
                WaterGunPressedThisFrame = _debugWaterGunPulse;
                WaterGunHeld = _debugWaterGunPulse || _debugWaterGunHeld;
                InvisibilityPressedThisFrame = _debugInvisibilityPulse;
                PhasePressedThisFrame = _debugPhasePulse;
                _debugJumpPulse = false;
                _debugInteractPulse = false;
                _debugWaterGunPulse = false;
                _debugWaterGunHeld = false;
                _debugInvisibilityPulse = false;
                _debugPhasePulse = false;
                return;
            }

            var rawMove = _move != null ? _move.ReadValue<Vector2>() : Vector2.zero;
            var moveIsGamepadStick = _move?.activeControl is StickControl;
            // StickControl already applies Unity's device deadzone. Keep Splat's
            // response curve, but don't apply a second magnitude threshold here.
            Move = ShapeStick(rawMove, moveIsGamepadStick ? 0f : moveDeadzone, moveResponse);
            var rawLook = _look != null ? _look.ReadValue<Vector2>() : Vector2.zero;
            LookIsMouseDelta = _look?.activeControl?.device is Mouse;
            LookIsGamepadStick = _look?.activeControl is StickControl;
            // Mouse delta is already displacement, so keep it linear and preserve its pixel
            // magnitude. Gamepad StickControl already applies its hardware deadzone, so
            // apply only Splat's response curve to that normalized stick value.
            Look = LookIsMouseDelta
                ? rawLook
                : ShapeStick(rawLook, LookIsGamepadStick ? 0f : lookDeadzone, lookResponse);
            // A pause-menu click can restore timeScale on the same frame that its
            // pointer travel is read as gameplay mouse delta. Consume that one mouse
            // sample at the pause/resume boundary so the UI cursor cannot orbit the
            // camera on the first resumed frame. The following deliberate mouse move
            // and all gamepad stick input remain immediate.
            if (LookIsMouseDelta && (gameplayPaused || resumedThisUpdate))
            {
                Look = Vector2.zero;
            }

            JumpHeld = _jump != null && _jump.IsPressed();
            JumpPressedThisFrame = _jump != null && _jump.WasPressedThisFrame();
            var interactPressedThisFrame = _interact != null && _interact.WasPressedThisFrame();
#if UNITY_EDITOR
            if (interactPressedThisFrame)
            {
                _interactInputActionPressCountForDiagnostics++;
                _lastInteractInputControlForDiagnostics = _interact.activeControl?.path ?? "none";
                _lastInteractInputPressFrameForDiagnostics = Time.frameCount;
            }
#endif
            InteractPressedThisFrame = interactPressedThisFrame;
            CycleRecipePressedThisFrame = _cycleRecipe != null && _cycleRecipe.WasPressedThisFrame();
            RecenterCameraPressedThisFrame = _recenterCamera != null && _recenterCamera.WasPressedThisFrame();
            WaterGunPressedThisFrame = _waterGun != null && _waterGun.WasPressedThisFrame();
            WaterGunHeld = _waterGun != null && _waterGun.IsPressed();
            InvisibilityPressedThisFrame = _invisibility != null && _invisibility.WasPressedThisFrame();
            PhasePressedThisFrame = _phase != null && _phase.WasPressedThisFrame();
        }

        private void EnsureInputMap()
        {
            if (_map != null && _boundInputActions == inputActions
                && _boundActionMapName == actionMapName)
            {
                return;
            }

            ReleaseInputMap();
            if (inputActions == null)
            {
                if (!_warnedMissingAsset)
                {
                    Debug.LogWarning("[SplatInputReader] Assign an InputActionAsset when the Unity Input System is configured.", this);
                    _warnedMissingAsset = true;
                }
                return;
            }

            _warnedMissingAsset = false;
            _map = inputActions.FindActionMap(actionMapName, throwIfNotFound: false);
            if (_map == null)
            {
                if (!_warnedMissingMap)
                {
                    Debug.LogWarning($"[SplatInputReader] Action map '{actionMapName}' not found.", this);
                    _warnedMissingMap = true;
                }
                return;
            }

            _warnedMissingMap = false;
            _boundInputActions = inputActions;
            _boundActionMapName = actionMapName;
            _map.actionTriggered += OnActionTriggered;
            _move = _map.FindAction(moveActionName, throwIfNotFound: false);
            _look = _map.FindAction(lookActionName, throwIfNotFound: false);
            _jump = _map.FindAction(jumpActionName, throwIfNotFound: false);
            _interact = _map.FindAction(interactActionName, throwIfNotFound: false);
            _cycleRecipe = _map.FindAction(cycleRecipeActionName, throwIfNotFound: false);
            _recenterCamera = _map.FindAction(recenterCameraActionName, throwIfNotFound: false);
            _waterGun = _map.FindAction(waterGunActionName, throwIfNotFound: false);
            _invisibility = _map.FindAction(invisibilityActionName, throwIfNotFound: false);
            _phase = _map.FindAction(phaseActionName, throwIfNotFound: false);
            _map.Enable();
        }

        private void ReleaseInputMap()
        {
            if (_map != null)
            {
                _map.actionTriggered -= OnActionTriggered;
                _map.Disable();
            }

            _map = null;
            _move = null;
            _look = null;
            _jump = null;
            _interact = null;
            _cycleRecipe = null;
            _recenterCamera = null;
            _waterGun = null;
            _invisibility = null;
            _phase = null;
            _boundInputActions = null;
            _boundActionMapName = null;
        }

        private static Vector2 ShapeStick(Vector2 raw, float deadzone, float response)
        {
            var mag = raw.magnitude;
            if (mag <= deadzone)
            {
                return Vector2.zero;
            }

            var shaped = Mathf.Pow(Mathf.InverseLerp(deadzone, 1f, Mathf.Min(1f, mag)), response);
            return raw.normalized * shaped;
        }

        /// <summary>Call after gameplay systems consume edge-triggered inputs.</summary>
        public void ConsumeFrameEdges()
        {
            JumpPressedThisFrame = false;
            InteractPressedThisFrame = false;
            CycleRecipePressedThisFrame = false;
            RecenterCameraPressedThisFrame = false;
            WaterGunPressedThisFrame = false;
            InvisibilityPressedThisFrame = false;
            PhasePressedThisFrame = false;
        }
    }
}
