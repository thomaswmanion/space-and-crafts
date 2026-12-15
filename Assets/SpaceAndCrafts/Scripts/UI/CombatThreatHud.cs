using System.Collections.Generic;
using SpaceAndCrafts.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceAndCrafts.UI
{
    /// <summary>Independent, short-lived display for concurrent actionable combat tells.</summary>
    public sealed class CombatThreatHud : MonoBehaviour
    {
        private sealed class LiveThreat
        {
            public CombatThreatSource source;
            public string message;
            public float expiresAt;
            public int priority;
        }

        private sealed class ThreatRow
        {
            public RectTransform root;
            public Image accent;
            public Text label;
        }

        private readonly List<LiveThreat> _threats = new(2);
        private readonly ThreatRow[] _rows = new ThreatRow[2];
        private RectTransform _container;
        private int _lastLayoutWidth = -1;
        private int _lastLayoutHeight = -1;

        private void Awake()
        {
            BuildUi();
        }

        private void OnEnable()
        {
            GameEvents.CombatThreatCueRequested += ReceiveCue;
        }

        private void OnDisable()
        {
            GameEvents.CombatThreatCueRequested -= ReceiveCue;
        }

        private void BuildUi()
        {
            if (_container == null)
            {
                var canvas = RuntimeUiFactory.EnsureGameplayHudCanvas("UI_CombatThreatHud", 151);
                _container = new GameObject("CombatThreatRows", typeof(RectTransform)).GetComponent<RectTransform>();
                _container.SetParent(canvas.transform, false);
                _container.anchorMin = Vector2.zero;
                _container.anchorMax = Vector2.one;
                _container.offsetMin = Vector2.zero;
                _container.offsetMax = Vector2.zero;
            }

            for (var i = 0; i < _rows.Length; i++)
            {
                var existing = _rows[i];
                if (existing != null && existing.root != null && existing.accent != null
                    && existing.label != null && existing.root.parent == _container)
                {
                    continue;
                }

                if (existing?.root != null) Destroy(existing.root.gameObject);
                var root = RuntimeUiFactory.RoundedCard(
                    _container,
                    $"ThreatRow_{i}",
                    Vector2.zero,
                    Vector2.one,
                    RuntimeUiFactory.NavySurface,
                    new Color(1f, 1f, 1f, 0.52f),
                    addShadow: true,
                    pill: true);
                root.GetComponent<Image>().raycastTarget = false;
                var accent = RuntimeUiFactory.Panel(
                    root,
                    "ThreatAccent",
                    new Vector2(0.025f, 0.2f),
                    new Vector2(0.045f, 0.8f),
                    Vector2.zero,
                    Vector2.zero,
                    RuntimeUiFactory.WarmGold);
                accent.GetComponent<Image>().raycastTarget = false;
                var label = RuntimeUiFactory.Label(
                    root,
                    "ThreatText",
                    string.Empty,
                    16,
                    FontStyle.Bold,
                    RuntimeUiFactory.InkLight,
                    TextAnchor.MiddleCenter);
                RuntimeUiFactory.Stretch(label.rectTransform, 12f, 2f, 12f, 2f);
                RuntimeUiFactory.SetBestFit(label, 13, 16);
                label.raycastTarget = false;
                _rows[i] = new ThreatRow
                {
                    root = root,
                    accent = accent.GetComponent<Image>(),
                    label = label
                };
                root.gameObject.SetActive(false);
            }

            ApplyResponsiveLayout();
        }

        private void ReceiveCue(CombatThreatCue cue)
        {
            BuildUi();
            PruneExpired();

            var existingIndex = _threats.FindIndex(item => item.source == cue.Source);
            if (existingIndex >= 0)
            {
                var existing = _threats[existingIndex];
                existing.message = cue.Message;
                existing.priority = cue.Priority;
                existing.expiresAt = Time.unscaledTime + cue.Duration;
            }
            else if (_threats.Count < _rows.Length)
            {
                _threats.Add(new LiveThreat
                {
                    source = cue.Source,
                    message = cue.Message,
                    priority = cue.Priority,
                    expiresAt = Time.unscaledTime + cue.Duration
                });
            }
            else
            {
                var lowestIndex = _threats[0].priority <= _threats[1].priority ? 0 : 1;
                if (cue.Priority > _threats[lowestIndex].priority)
                {
                    _threats[lowestIndex] = new LiveThreat
                    {
                        source = cue.Source,
                        message = cue.Message,
                        priority = cue.Priority,
                        expiresAt = Time.unscaledTime + cue.Duration
                    };
                }
            }

            RefreshRows();
        }

        private void Update()
        {
            if (_container == null || HasIncompleteRows()) BuildUi();
            if (_container == null) return;

            if (Screen.width != _lastLayoutWidth || Screen.height != _lastLayoutHeight)
            {
                ApplyResponsiveLayout();
            }

            var oldCount = _threats.Count;
            PruneExpired();
            if (oldCount != _threats.Count) RefreshRows();

            var visible = !GameplayPauseMenu.IsPaused;
            for (var i = 0; i < _rows.Length; i++)
            {
                var row = _rows[i];
                if (row == null || row.root == null) continue;
                if (row.root.gameObject.activeSelf && !visible)
                {
                    row.root.gameObject.SetActive(false);
                }
                else if (visible && i < _threats.Count && !row.root.gameObject.activeSelf)
                {
                    row.root.gameObject.SetActive(true);
                }
            }
        }

        private bool HasIncompleteRows()
        {
            for (var i = 0; i < _rows.Length; i++)
            {
                var row = _rows[i];
                if (row == null || row.root == null || row.accent == null || row.label == null
                    || row.root.parent != _container)
                {
                    return true;
                }
            }

            return false;
        }

        private void PruneExpired()
        {
            for (var i = _threats.Count - 1; i >= 0; i--)
            {
                if (_threats[i].expiresAt <= Time.unscaledTime)
                {
                    _threats.RemoveAt(i);
                }
            }
        }

        private void RefreshRows()
        {
            _threats.Sort((a, b) => b.priority.CompareTo(a.priority));
            for (var i = 0; i < _rows.Length; i++)
            {
                var row = _rows[i];
                if (row == null || row.root == null || row.label == null || row.accent == null)
                    continue;
                var hasThreat = i < _threats.Count;
                row.root.gameObject.SetActive(hasThreat && !GameplayPauseMenu.IsPaused);
                if (!hasThreat) continue;

                var threat = _threats[i];
                row.label.text = threat.message;
                row.accent.color = threat.source == CombatThreatSource.Rattle
                    ? RuntimeUiFactory.CoralCta
                    : RuntimeUiFactory.SplatViolet;
            }
        }

        private void ApplyResponsiveLayout()
        {
            _lastLayoutWidth = Screen.width;
            _lastLayoutHeight = Screen.height;
            if (_container == null) return;

            var portrait = Screen.height > Screen.width * 1.15f;
            for (var i = 0; i < _rows.Length; i++)
            {
                var row = _rows[i].root;
                if (portrait)
                {
                    // Objective ends near 22% from the bottom in portrait;
                    // stack threats beneath it and above the lowered caption.
                    var top = 0.765f - i * 0.05f;
                    row.anchorMin = new Vector2(0.12f, top - 0.045f);
                    row.anchorMax = new Vector2(0.88f, top);
                }
                else
                {
                    // A centered top band clears the objective at left and pause control at right.
                    var top = 0.94f - i * 0.052f;
                    row.anchorMin = new Vector2(0.34f, top - 0.045f);
                    row.anchorMax = new Vector2(0.66f, top);
                }
            }
        }
    }
}
