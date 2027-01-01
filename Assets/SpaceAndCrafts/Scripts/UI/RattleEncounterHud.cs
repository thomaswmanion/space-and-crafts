using SpaceAndCrafts.AI;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceAndCrafts.UI
{
    /// <summary>Compact, text-labeled relay progress and opening window.</summary>
    public sealed class RattleEncounterHud : MonoBehaviour
    {
        private ScrapStormSentinel _boss;
        private Transform _player;
        private RectTransform _card;
        private RectTransform _bar;
        private Text _title;
        private Text _action;
        private readonly Image[] _pips = new Image[5];
        private int _lastHits = -1;
        private int _lastTotal = -1;
        private string _lastAction;
        private float _nextLookup;
        private int _layoutWidth = -1;
        private int _layoutHeight = -1;

        public bool VisibleForDiagnostics => _card != null && _card.gameObject.activeSelf;
        public float WindowForDiagnostics => _bar != null ? _bar.anchorMax.x : 0f;
        public string ActionForDiagnostics => _action != null ? _action.text : string.Empty;

        private void Awake()
        {
            var canvas = RuntimeUiFactory.EnsureGameplayHudCanvas("UI_RattleEncounter", 145);
            _card = RuntimeUiFactory.RoundedCard(canvas.transform, "RattleEncounter",
                new Vector2(0.30f, 0.18f), new Vector2(0.70f, 0.30f),
                RuntimeUiFactory.NavySurface, new Color(1f, 1f, 1f, 0.45f), true, false);
            _card.GetComponent<Image>().raycastTarget = false;
            _title = RuntimeUiFactory.Label(_card, "Progress", "", 16, FontStyle.Bold,
                RuntimeUiFactory.InkLight, TextAnchor.MiddleLeft);
            _title.rectTransform.anchorMin = new Vector2(0.05f, 0.51f);
            _title.rectTransform.anchorMax = new Vector2(0.62f, 0.97f);
            _title.raycastTarget = false;
            RuntimeUiFactory.SetBestFit(_title, 12, 16);
            _action = RuntimeUiFactory.Label(_card, "Action", "", 15, FontStyle.Bold,
                RuntimeUiFactory.InkLight, TextAnchor.MiddleCenter);
            _action.rectTransform.anchorMin = new Vector2(0.04f, 0.14f);
            _action.rectTransform.anchorMax = new Vector2(0.96f, 0.53f);
            _action.raycastTarget = false;
            RuntimeUiFactory.SetBestFit(_action, 12, 18);

            for (var i = 0; i < _pips.Length; i++)
            {
                var pip = RuntimeUiFactory.Panel(_card, "Relay" + i, Vector2.zero, Vector2.one,
                    Vector2.zero, Vector2.zero, RuntimeUiFactory.InkMuted);
                _pips[i] = pip.GetComponent<Image>();
                _pips[i].raycastTarget = false;
            }

            var track = RuntimeUiFactory.Panel(_card, "WindowTrack",
                new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.11f),
                Vector2.zero, Vector2.zero, RuntimeUiFactory.NavyDeep);
            track.GetComponent<Image>().raycastTarget = false;
            _bar = RuntimeUiFactory.Panel(track, "WindowRemaining", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, RuntimeUiFactory.MintReady);
            _bar.GetComponent<Image>().raycastTarget = false;
            _card.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (Screen.width != _layoutWidth || Screen.height != _layoutHeight)
            {
                _layoutWidth = Screen.width;
                _layoutHeight = Screen.height;
                var portrait = Screen.height > Screen.width * 1.15f;
                // Keep the action separate from the combat alert stack at the top.
                _card.anchorMin = new Vector2(portrait ? 0.12f : 0.30f, 0.18f);
                _card.anchorMax = new Vector2(portrait ? 0.88f : 0.70f, 0.30f);
            }
            if (Time.unscaledTime >= _nextLookup && (_boss == null || _player == null))
            {
                _nextLookup = Time.unscaledTime + 0.5f;
                if (_boss == null) _boss = FindAnyObjectByType<ScrapStormSentinel>();
                if (_player == null)
                {
                    var motor = FindAnyObjectByType<SpaceAndCrafts.Player.SplatMotor>();
                    if (motor != null) _player = motor.transform;
                }
            }
            var needsCraft = _boss != null && !_boss.HasRequiredInventionForVisuals;
            var distanceSquared = _boss != null && _player != null
                ? (_player.position - _boss.transform.position).sqrMagnitude : float.PositiveInfinity;
            // Show the craft requirement on approach, before combat can start.
            var visible = !GameplayPauseMenu.IsPaused && _boss != null && _player != null
                && !_boss.IsCalmedDownForVisuals
                && ((_boss.IsEncounterActive && distanceSquared < 900f)
                    || (needsCraft && distanceSquared < 324f));
            if (_card.gameObject.activeSelf != visible) _card.gameObject.SetActive(visible);
            if (!visible) return;

            var hits = _boss.CurrentHitsForVisuals;
            var total = _boss.HitsToDefeatForVisuals;
            if (hits != _lastHits || total != _lastTotal)
            {
                _lastHits = hits;
                _lastTotal = total;
                _title.text = $"RATTLE  {hits}/{total}";
                var shown = Mathf.Min(total, _pips.Length);
                for (var i = 0; i < _pips.Length; i++)
                {
                    var pip = _pips[i];
                    pip.gameObject.SetActive(i < shown);
                    if (i >= shown) continue;
                    var rect = pip.rectTransform;
                    var width = 0.32f / shown;
                    rect.anchorMin = new Vector2(0.63f + i * width, 0.62f);
                    rect.anchorMax = new Vector2(0.63f + (i + 0.78f) * width, 0.88f);
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                    pip.color = i < hits ? RuntimeUiFactory.MintReady : RuntimeUiFactory.InkMuted;
                }
            }

            var open = _boss.IsWeakPointOpenForVisuals;
            var action = needsCraft ? "BUILD · Boing-O-Matic"
                : open ? "JUMP & STOMP · Glowing relay"
                : _boss.SlamTelegraphWeightForVisuals > 0.02f ? "DODGE · Slam incoming"
                : _boss.SlamImpactWeightForVisuals > 0.02f ? "WAIT · Shockwave"
                : "WATCH · Wait for relay";
            if (action != _lastAction)
            {
                _lastAction = action;
                _action.text = action;
                _action.color = open ? RuntimeUiFactory.MintReady : RuntimeUiFactory.InkLight;
            }
            _bar.anchorMax = new Vector2(open ? _boss.RelayWindowRemaining01 : 0f, 1f);
        }

        private void OnDestroy()
        {
            if (_card != null) Destroy(_card.gameObject);
        }
    }
}
