using System.IO;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>
    /// Lets a player browse the Rainbow Kingdom's opened star roads and travel only
    /// to destinations that are both authored as playable and present in this build.
    /// </summary>
    public sealed class RainbowHubRouteBoard : Interactable
    {
        private const int FirstRouteWorldIndex = 2;
        private const int CampaignWorldCount = 10;

        [SerializeField] private WorldCatalog worldCatalog;
        [SerializeField] private TextMesh destinationLabel;
        [SerializeField, Min(2)] private int selectedWorldIndex = 2;

        private SplatInteractor _splatInteractor;
        private SplatInputReader _splatInputReader;
        private ScrapStormSentinel _boss;
        private GatewayRevealPresenter _gatewayPresenter;
        private string _lastBindingGroup;
        private bool _wasFocused;
        private bool _wasBossCombatLocked;
        private bool _bossCombatEngaged;

        public override bool CanInteract => base.CanInteract && !IsBossCombatLocked();
        public override string DisplayPrompt => PlayerProgressSave.HasCompletedWorld("RainbowWorld_Arrival")
            ? "Browse the star roads"
            : "Free the King to open the star roads";
        public int SelectedWorldIndex => Mathf.Clamp(
            selectedWorldIndex,
            FirstRouteWorldIndex,
            Mathf.Max(FirstRouteWorldIndex, CampaignWorldCount));
        public WorldDefinition SelectedDestination => worldCatalog != null
            ? worldCatalog.GetByIndex(SelectedWorldIndex)
            : null;

        private void Awake()
        {
            if (destinationLabel != null)
            {
                // Keep focused text inside the compact timber plaque rather
                // than letting it float across the gateway view.
                destinationLabel.characterSize = 0.034f;
                destinationLabel.anchor = TextAnchor.MiddleCenter;
                destinationLabel.alignment = TextAlignment.Center;
            }

            RefreshLabel();
        }

        private void OnEnable()
        {
            GameEvents.LevelCompleted += RefreshLabel;
        }

        private void OnDisable()
        {
            GameEvents.LevelCompleted -= RefreshLabel;
            if (_gatewayPresenter != null) _gatewayPresenter.SetPreviewWorld(-1);
        }

        private void Update()
        {
            if (_splatInteractor == null)
            {
                _splatInteractor = FindAnyObjectByType<SplatInteractor>();
            }

            if (_splatInputReader == null)
            {
                _splatInputReader = FindAnyObjectByType<SplatInputReader>();
            }

            var bindingGroup = _splatInputReader != null
                ? _splatInputReader.ActiveBindingGroup
                : "Keyboard&Mouse";
            if (!string.Equals(bindingGroup, _lastBindingGroup, System.StringComparison.Ordinal))
            {
                _lastBindingGroup = bindingGroup;
                RefreshLabel();
            }

            var bossCombatLocked = IsBossCombatLocked();
            var isFocused = !bossCombatLocked
                && _splatInteractor != null && _splatInteractor.CurrentFocus == this;
            if (isFocused != _wasFocused || bossCombatLocked != _wasBossCombatLocked)
            {
                _wasFocused = isFocused;
                _wasBossCombatLocked = bossCombatLocked;
                RefreshLabel();
            }

            if (!isFocused || !PlayerProgressSave.HasCompletedWorld("RainbowWorld_Arrival"))
            {
                return;
            }

            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            // WASD, arrows, and the left stick already move Splat. Keep route
            // browsing on dedicated keys and the D-pad so picking a world never
            // walks the player away from the gateway.
            var keyboardLeft = keyboard != null && keyboard.zKey.wasPressedThisFrame;
            var keyboardRight = keyboard != null && keyboard.xKey.wasPressedThisFrame;
            var gamepadLeft = gamepad != null && gamepad.dpad.left.wasPressedThisFrame;
            var gamepadRight = gamepad != null && gamepad.dpad.right.wasPressedThisFrame;
            var left = keyboardLeft || gamepadLeft;
            var right = keyboardRight || gamepadRight;

            if (left != right)
            {
                var keyboardBrowse = keyboardLeft || keyboardRight;
                var gamepadBrowse = gamepadLeft || gamepadRight;
                var preferGamepad = gamepadBrowse && (!keyboardBrowse
                    || _splatInputReader == null
                    || string.Equals(_splatInputReader.ActiveBindingGroup, "Gamepad", System.StringComparison.Ordinal));
                _splatInputReader?.NotifyInputDeviceUsed(preferGamepad ? gamepad : keyboard);

                var selectionBindingGroup = _splatInputReader != null
                    ? _splatInputReader.ActiveBindingGroup
                    : "Keyboard&Mouse";
                if (!string.Equals(selectionBindingGroup, _lastBindingGroup, System.StringComparison.Ordinal))
                {
                    _lastBindingGroup = selectionBindingGroup;
                    RefreshLabel();
                }

                NudgeSelection(left ? -1 : 1);
            }
        }

        public void NudgeSelection(int direction)
        {
            if (direction == 0)
            {
                return;
            }

            var step = direction < 0 ? -1 : 1;
            var offset = SelectedWorldIndex - FirstRouteWorldIndex;
            var routeCount = CampaignWorldCount - FirstRouteWorldIndex + 1;
            if (routeCount <= 0)
            {
                RefreshLabel();
                return;
            }

            selectedWorldIndex = FirstRouteWorldIndex + ((offset + step + routeCount) % routeCount);
            RefreshLabel();
        }

        protected override void HandleInteract(GameObject interactor)
        {
            if (!TryGetTravelSceneName(out var sceneName, out var reason))
            {
                GameplayFeedback.Toast(reason, 3.4f);
                return;
            }

            // Keep the campaign save intact while travelling out from and back to
            // the permanent Rainbow Kingdom hub.
            PlayerProgressSave.RecordWorldStart(sceneName);
            SceneManager.LoadSceneAsync(sceneName);
        }

        /// <summary>
        /// Read-only travel gate shared by the interaction and acceptance probes.
        /// It never changes save state or initiates a scene load.
        /// </summary>
        public bool TryGetTravelSceneName(out string sceneName, out string reason)
        {
            sceneName = string.Empty;
            var destination = SelectedDestination;
            if (destination == null)
            {
                reason = "The star map is still being charted. Try again soon.";
                return false;
            }

            if (!PlayerProgressSave.HasCompletedWorld("RainbowWorld_Arrival"))
            {
                reason = "Defeat Rattle to open the rainbow roads through space.";
                return false;
            }

            var destinationName = GetShortName(destination);
            if (!destination.systemsPlayable)
            {
                reason = $"{destinationName}: its rainbow road is open, but this kingdom is still being crafted.";
                return false;
            }

            sceneName = string.IsNullOrWhiteSpace(destination.scenePath)
                ? string.Empty
                : Path.GetFileNameWithoutExtension(destination.scenePath);
            if (string.IsNullOrWhiteSpace(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
            {
                reason = $"{destinationName} is not included in this build yet.";
                sceneName = string.Empty;
                return false;
            }

            reason = string.Empty;
            return true;
        }

        private void RefreshLabel()
        {
            if (destinationLabel == null)
            {
                return;
            }

            var destination = SelectedDestination;
            var gamepad = string.Equals(_splatInputReader != null ? _splatInputReader.ActiveBindingGroup : "Keyboard&Mouse", "Gamepad", System.StringComparison.Ordinal);
            var chooseHint = gamepad ? "D-PAD SELECT" : "Z/X SELECT";
            var unlocked = PlayerProgressSave.HasCompletedWorld("RainbowWorld_Arrival");
            var bossCombatLocked = IsBossCombatLocked();
            var isFocused = !bossCombatLocked
                && _splatInteractor != null && _splatInteractor.CurrentFocus == this;
            _wasBossCombatLocked = bossCombatLocked;
            if (isFocused && unlocked && _gatewayPresenter == null)
                _gatewayPresenter = FindAnyObjectByType<GatewayRevealPresenter>();
            if (_gatewayPresenter != null)
                _gatewayPresenter.SetPreviewWorld(isFocused && unlocked ? SelectedWorldIndex : -1);
            // The selection plaque is useful when Splat reaches the board; at a
            // distance its world-space text reads as an overlay across the hub.
            // The normal Interactable prompt already advertises the board.
            var plaqueRoot = destinationLabel.transform.parent;
            if (plaqueRoot != null && plaqueRoot != transform)
            {
                plaqueRoot.gameObject.SetActive(isFocused);
            }
            else
            {
                destinationLabel.gameObject.SetActive(isFocused);
            }

            if (!unlocked)
            {
                destinationLabel.text = "FREE THE KING\nTO OPEN STAR ROADS";
                destinationLabel.color = new Color(1f, 0.86f, 0.48f);
                return;
            }

            if (destination == null)
            {
                destinationLabel.text = $"ROAD {SelectedWorldIndex - FirstRouteWorldIndex + 1:00}/{CampaignWorldCount - FirstRouteWorldIndex + 1:00} | LEVEL {SelectedWorldIndex:00}\nUNCHARTED KINGDOM\nSTILL BEING CHARTED\n{chooseHint}";
                destinationLabel.color = new Color(1f, 0.86f, 0.48f);
                return;
            }

            var sceneName = string.IsNullOrWhiteSpace(destination.scenePath)
                ? string.Empty
                : Path.GetFileNameWithoutExtension(destination.scenePath);
            var includedInBuild = !string.IsNullOrWhiteSpace(sceneName)
                && Application.CanStreamedLevelBeLoaded(sceneName);
            var readyToTravel = unlocked && destination.systemsPlayable && includedInBuild;
            var state = !unlocked
                ? "FREE THE KING"
                : !destination.systemsPlayable
                    ? "STILL BEING CRAFTED"
                    : !includedInBuild
                    ? "COMING SOON"
                    : "READY TO TRAVEL";
            var travelHint = _splatInputReader != null
                ? _splatInputReader.GetBindingHint("Interact", gamepad ? "Gamepad" : "Keyboard&Mouse")
                : string.Empty;
            if (string.IsNullOrWhiteSpace(travelHint))
            {
                travelHint = gamepad ? "X" : "E";
            }

            var actionHint = readyToTravel ? "GO" : "DETAILS";
            destinationLabel.text = $"ROAD {SelectedWorldIndex - FirstRouteWorldIndex + 1:00}/{CampaignWorldCount - FirstRouteWorldIndex + 1:00} | LEVEL {SelectedWorldIndex:00}\n{GetShortName(destination)}\n{state}\n{chooseHint} | {travelHint} {actionHint}";
            destinationLabel.color = readyToTravel
                ? new Color(0.45f, 1f, 0.72f)
                : new Color(1f, 0.86f, 0.48f);
        }

        private bool IsBossCombatLocked()
        {
            if (_boss == null)
            {
                _boss = FindAnyObjectByType<ScrapStormSentinel>();
            }

            if (_boss == null || !_boss.gameObject.activeInHierarchy)
            {
                return false;
            }

            if (_boss.IsCalmedDownForVisuals)
            {
                _bossCombatEngaged = false;
                return false;
            }

            // The boss exists and waits dormant before the fight starts. Latch
            // only after its first tell/impact/open relay so the board can still
            // teach the rescue goal on approach, then stay out of the way until
            // Rattle is defeated.
            _bossCombatEngaged |= _boss.SlamTelegraphWeightForVisuals > 0.001f
                || _boss.SlamImpactWeightForVisuals > 0.001f
                || _boss.IsWeakPointOpenForVisuals;
            return _bossCombatEngaged;
        }

        private static string GetShortName(WorldDefinition destination)
        {
            if (destination == null || string.IsNullOrWhiteSpace(destination.displayName))
            {
                return "Unknown Kingdom";
            }

            var name = destination.displayName.Trim();
            var dash = name.IndexOf('\u2014');
            if (dash > 0)
            {
                name = name.Substring(0, dash).Trim();
            }

            if (name.Length > 3 && char.IsDigit(name[0]) && char.IsDigit(name[1]))
            {
                name = name.Substring(2).TrimStart(' ', '-', '\u2013', '\u2014');
            }

            const string kingdomSuffix = " Kingdom";
            if (name.EndsWith(kingdomSuffix, System.StringComparison.OrdinalIgnoreCase))
            {
                name = name.Substring(0, name.Length - kingdomSuffix.Length).TrimEnd();
            }

            return name;
        }
    }
}
