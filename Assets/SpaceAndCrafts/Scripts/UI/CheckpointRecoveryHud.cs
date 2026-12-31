using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.UI
{
    /// <summary>Names the saved landing and confirms a fall recovery without taking control.</summary>
    public sealed class CheckpointRecoveryHud : MonoBehaviour
    {
        private Canvas _canvas;
        private RectTransform _card;
        private CanvasGroup _group;
        private UnityEngine.UI.Text _title;
        private UnityEngine.UI.Text _location;
        private PlayerRespawn _respawn;
        private float _started = -100f;
        private float _until;
        private int _width, _height;

        private void OnEnable()
        {
            GameEvents.CheckpointReached += OnCheckpoint;
            GameEvents.PlayerRespawned += OnRespawn;
        }

        private void OnDisable()
        {
            GameEvents.CheckpointReached -= OnCheckpoint;
            GameEvents.PlayerRespawned -= OnRespawn;
            if (_card != null) _card.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_canvas != null) Destroy(_canvas.gameObject);
        }

        private void OnCheckpoint(string id) => Show("CHECKPOINT SAVED", LocationName(id), 2.2f);

        private void OnRespawn()
        {
            if (_respawn == null) _respawn = FindAnyObjectByType<PlayerRespawn>();
            Show("BACK ON THE TRAIL", LocationName(_respawn != null ? _respawn.CheckpointId : null), 2.8f);
        }

        private void Show(string title, string location, float seconds)
        {
            if (GameplayCinematicHudVisibility.IsHidden) return;
            EnsureUi();
            _title.text = title;
            _location.text = location;
            _started = Time.unscaledTime;
            _until = _started + seconds;
            _card.gameObject.SetActive(true);
        }

        private void EnsureUi()
        {
            if (_card != null) return;
            _canvas = RuntimeUiFactory.EnsureGameplayHudCanvas("UI_CheckpointRecovery", 118);
            _card = RuntimeUiFactory.RoundedCard(_canvas.transform, "CheckpointRecoveryCard", Vector2.zero,
                Vector2.one, RuntimeUiFactory.NavyDeep, RuntimeUiFactory.MintReady, addShadow: true);
            _card.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            _group = _card.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _title = RuntimeUiFactory.Label(_card, "RecoveryTitle", "", 18, FontStyle.Bold,
                RuntimeUiFactory.MintReady, TextAnchor.MiddleCenter);
            _title.rectTransform.anchorMin = new Vector2(0.04f, 0.51f);
            _title.rectTransform.anchorMax = new Vector2(0.96f, 0.96f);
            _location = RuntimeUiFactory.Label(_card, "RecoveryLocation", "", 16, FontStyle.Normal,
                RuntimeUiFactory.InkLight, TextAnchor.MiddleCenter);
            _location.rectTransform.anchorMin = new Vector2(0.04f, 0.04f);
            _location.rectTransform.anchorMax = new Vector2(0.96f, 0.52f);
            RuntimeUiFactory.SetBestFit(_location, 11, 16);
            Resize();
        }

        private void Update()
        {
            if (_card == null || !_card.gameObject.activeSelf) return;
            if (_width != Screen.width || _height != Screen.height) Resize();
            var remaining = _until - Time.unscaledTime;
            if (remaining <= 0f || GameplayCinematicHudVisibility.IsHidden)
            {
                _card.gameObject.SetActive(false);
                return;
            }
            _group.alpha = Mathf.Min(Mathf.Clamp01((Time.unscaledTime - _started) / 0.16f),
                Mathf.Clamp01(remaining / 0.35f));
        }

        private void Resize()
        {
            _width = Screen.width;
            _height = Screen.height;
            var portrait = _height > _width;
            _card.anchorMin = portrait ? new Vector2(0.08f, 0.72f) : new Vector2(0.35f, 0.79f);
            _card.anchorMax = portrait ? new Vector2(0.92f, 0.80f) : new Vector2(0.65f, 0.88f);
            _card.offsetMin = _card.offsetMax = Vector2.zero;
        }

        private static string LocationName(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return "Kingdom entrance";
            if (id.StartsWith("pad:")) return "Trail landing";
            var slash = id.LastIndexOf('/');
            if (slash >= 0) id = id.Substring(slash + 1);
            var hash = id.IndexOf('#');
            if (hash >= 0) id = id.Substring(0, hash);
            id = id.Replace("volume:", "").Replace("ART_", "").Replace("Checkpoint_", "");
            if (id.Length == 0) return "Kingdom entrance";
            var result = new System.Text.StringBuilder(id.Length + 4);
            for (var i = 0; i < id.Length; i++)
            {
                if (id[i] == '_') { result.Append(' '); continue; }
                if (i > 0 && char.IsUpper(id[i]) && char.IsLower(id[i - 1])) result.Append(' ');
                result.Append(id[i]);
            }
            return result.ToString();
        }
    }
}
