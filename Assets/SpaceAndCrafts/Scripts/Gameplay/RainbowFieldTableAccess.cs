using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Opens the Rainbow material table in the field.</summary>
    public sealed class RainbowFieldTableAccess : MonoBehaviour
    {
        private RainbowCombinationTable _table;
        private RainbowPortableCraftKit _kit;
        private InventoryComponent _inventory;
        private SplatMotor _motor;
        private GUIStyle _style;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowFieldTableAccess") != null) return;
            var go = new GameObject("RainbowFieldTableAccess");
            go.transform.SetParent(parent, false);
            go.AddComponent<RainbowFieldTableAccess>();
        }

        private void Resolve()
        {
            if (_table == null) _table = FindAnyObjectByType<RainbowCombinationTable>();
            if (_kit == null) _kit = FindAnyObjectByType<RainbowPortableCraftKit>();
            if (_inventory == null) _inventory = FindAnyObjectByType<InventoryComponent>();
            if (_motor == null) _motor = FindAnyObjectByType<SplatMotor>();
        }

        private bool HasSamples => _inventory != null && (_inventory.Has(RainbowMaterialWorkshop.Fiber)
            || _inventory.Has(RainbowMaterialWorkshop.Resin) || _inventory.Has(RainbowMaterialWorkshop.Coil)
            || _inventory.Has(RainbowMaterialWorkshop.Petal) || _inventory.Has(RainbowMaterialWorkshop.Iron));

        private void Update()
        {
            if (_table == null || _inventory == null || _motor == null) Resolve();
            if (GameplayPauseMenu.IsPaused || Time.timeScale <= 0f || _table == null || _table.IsOpen
                || _kit != null && _kit.IsPlacing || _motor == null || !_motor.enabled) return;
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            bool pressed = keyboard != null && keyboard.bKey.wasPressedThisFrame
                || pad != null && pad.buttonNorth.wasPressedThisFrame;
            if (pressed) _table.OpenField(_motor.gameObject);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !HasSamples || GameplayPauseMenu.IsPaused
                || Time.timeScale <= 0f || _table == null || _table.IsOpen || _kit != null && _kit.IsPlacing) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            }
            _style.fontSize = Mathf.RoundToInt(14 * Mathf.Clamp(AccessibilityPreferences.TextScale, 1f, 2f)
                * Mathf.Clamp(Screen.height / 900f, .7f, 1.5f));
            bool gamepad = Gamepad.current != null && (Keyboard.current == null
                || _motor != null && _motor.GetComponent<SplatInputReader>()?.ActiveBindingGroup == "Gamepad");
            float width = _style.fontSize * 15f, height = _style.fontSize * 2f;
            var rect = new Rect(12f, Screen.height * .72f, width, height);
            var old = GUI.color;
            GUI.color = new Color(.06f, .12f, .22f, .88f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(rect, gamepad ? "Y · Field crafting" : "B · Field crafting", _style);
            GUI.color = old;
        }
    }
}
