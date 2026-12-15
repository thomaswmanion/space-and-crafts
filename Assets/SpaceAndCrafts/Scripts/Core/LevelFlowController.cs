using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.Core
{
    /// <summary>
    /// Scene-level restart / complete glue. Not a god GameManager.
    /// </summary>
    public sealed class LevelFlowController : MonoBehaviour
    {
        [SerializeField] private string workshopSceneName = "WorkshopHub";
        [SerializeField] private string rainbowKingdomSceneName = "RainbowWorld_Arrival";
        [SerializeField] private float returnToHubDelay = 7.1f;

        private bool _returning;

        private void OnEnable()
        {
            GameEvents.LevelRestartRequested += ReloadActiveScene;
            GameEvents.LevelCompleted += HandleLevelCompleted;
            ProgressSaveBridge.Ensure();
        }

        private void OnDisable()
        {
            GameEvents.LevelRestartRequested -= ReloadActiveScene;
            GameEvents.LevelCompleted -= HandleLevelCompleted;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
            {
                GameEvents.RaiseLevelRestartRequested();
            }
        }

        private void ReloadActiveScene()
        {
            var scene = SceneManager.GetActiveScene();
            PlayerProgressSave.BeginFreshSession();
            SceneManager.LoadScene(scene.name);
        }

        private void HandleLevelCompleted()
        {
            if (string.Equals(SceneManager.GetActiveScene().name, rainbowKingdomSceneName,
                    System.StringComparison.Ordinal))
            {
                // The first kingdom is also the game's space crossroads. Its
                // finale opens the destinations here, so keep the player in
                // the world instead of sending them back to the Workshop menu.
                _returning = true;
                Debug.Log("[Space & Crafts] Rainbow Kingdom complete — the opened crossroads remain available.");
                return;
            }

            Debug.Log("[Space & Crafts] Kingdom complete — returning to the Rainbow Kingdom crossroads.");
            if (_returning)
            {
                return;
            }

            _returning = true;
            Invoke(nameof(ReturnToRainbowHub), Mathf.Max(0.5f, returnToHubDelay));
        }

        private void ReturnToRainbowHub()
        {
            if (Application.CanStreamedLevelBeLoaded(rainbowKingdomSceneName))
            {
                SceneManager.LoadScene(rainbowKingdomSceneName);
                return;
            }

            // Keep a menu fallback for a build that accidentally omits the hub.
            if (Application.CanStreamedLevelBeLoaded(workshopSceneName))
            {
                SceneManager.LoadScene(workshopSceneName);
                return;
            }

            if (Application.CanStreamedLevelBeLoaded("HomeMenu"))
            {
                SceneManager.LoadScene("HomeMenu");
            }
        }
    }
}
