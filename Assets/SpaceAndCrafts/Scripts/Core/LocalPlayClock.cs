using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.Core
{
    /// <summary>Local, per-save active play estimates. No data leaves the save file.</summary>
    [DefaultExecutionOrder(10000)]
    public sealed class LocalPlayClock : MonoBehaviour
    {
        private const float IdleGrace = 15f;
        private const float SaveInterval = 30f;
        private static LocalPlayClock _instance;
        private SplatInputReader _input;
        private PlayerProgressData _data;
        private WorldPlaytimeRecord _record;
        private string _sceneId;
        private float _lastInput = -100f;
        private float _nextLookup;
        private float _unsaved;
        private bool _dirty;
        private bool _justCompletedFirstClear;
        private string _optionalId;
        private Vector3 _optionalAnchor;
        private float _outsideOptionalSince = -1f;

        // Optional time begins at an intentional activity action. Each subsequent
        // step refreshes the anchor; leaving the activity ends the session.
        public static void BeginOptionalActivity(string id, Vector3 anchor)
        {
            var c = _instance;
            if (c == null || c._record == null || c._record.firstClearComplete
                || c._data != PlayerProgressSave.Current || string.IsNullOrWhiteSpace(id)) return;
            var entries = c._record.optionalActivities;
            if (entries != null && entries.Exists(x => x != null && x.activityId == id && x.completed)) return;
            c._optionalId = id;
            c._optionalAnchor = anchor;
            c._outsideOptionalSince = -1f;
        }

        public static void CompleteOptionalActivity(string id)
        {
            var c = _instance;
            if (c == null || c._record == null || c._data != PlayerProgressSave.Current) return;
            OptionalPlaytimeLedger.Complete(c._record, id);
            CancelOptionalActivity(id);
            c._dirty = true;
            c.Flush();
        }

        public static void CancelOptionalActivity(string id)
        {
            var c = _instance;
            if (c == null || c._optionalId != id) return;
            c._optionalId = null;
            c._outsideOptionalSince = -1f;
        }

        public static string RainbowFirstClearTime
        {
            get
            {
                var clock = _instance;
                return clock != null && clock._sceneId == "RainbowWorld_Arrival"
                    && clock._justCompletedFirstClear && clock._record != null
                    && clock._record.firstClearRecorded
                    ? Format(clock._record.firstClearSeconds) : null;
            }
        }

        public static string PauseSummary
        {
            get
            {
                if (_instance == null || _instance._record == null) return "ACTIVE PLAYTIME  ·  --:--";
                var r = _instance._record;
                return r.firstClearComplete
                    ? "FIRST CLEAR  " + (r.firstClearRecorded ? Format(r.firstClearSeconds) : "UNKNOWN")
                        + "  ·  REVISIT  " + Format(r.revisitSeconds)
                    : "ACTIVE PLAYTIME  ·  " + Format(r.firstClearSeconds);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (_instance != null) return;
            var host = new GameObject("SYS_LocalPlayClock");
            _instance = host.AddComponent<LocalPlayClock>();
            DontDestroyOnLoad(host);
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            GameEvents.LevelCompleted += OnLevelCompleted;
            GameEvents.BuildCompleted += OnBuildCompleted;
            GameEvents.CheckpointReached += OnCheckpointReached;
            GameEvents.SecretWonderClaimed += OnWonderClaimed;
        }

        private void Start() => SelectScene(SceneManager.GetActiveScene());

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) SelectScene(scene);
        }

        private void SelectScene(Scene scene)
        {
            Flush();
            _input = null;
            _data = null;
            _record = null;
            _justCompletedFirstClear = false;
            _optionalId = null;
            _outsideOptionalSince = -1f;
            _lastInput = -100f;
            _nextLookup = 0f;
            _sceneId = IsCampaignScene(scene.name) ? scene.name : null;
        }

        private static bool IsCampaignScene(string name)
        {
            return name == "RainbowWorld_Arrival" || (name != null && name.Length > 8
                && name.StartsWith("World", System.StringComparison.Ordinal)
                && char.IsDigit(name[5]) && char.IsDigit(name[6]) && name[7] == '_');
        }

        private void Update()
        {
            if (_sceneId == null) return;
            var now = Time.unscaledTime;
            if (_input == null || _data != PlayerProgressSave.Current)
            {
                if (now < _nextLookup) return;
                _nextLookup = now + 1f;
                _input = FindAnyObjectByType<SplatInputReader>();
                if (_input == null || _input.gameObject.scene.name != _sceneId) return;
                _data = PlayerProgressSave.Current;
                _record = _data.playtime.Find(r => r != null && r.sceneId == _sceneId);
                if (_record == null)
                {
                    _record = new WorldPlaytimeRecord
                    {
                        sceneId = _sceneId,
                        optionalTimingVersion = 1,
                        firstClearComplete = _data.completedWorldIds.Contains(_sceneId)
                    };
                    _data.playtime.Add(_record);
                }
                else if (_record.optionalTimingVersion == 0 && _record.firstClearSeconds <= 0f
                         && !_record.firstClearComplete) _record.optionalTimingVersion = 1;
            }
            if (_record == null || !Application.isFocused || Time.timeScale <= 0f
                || GameplayPauseMenu.IsPaused || GameplayCinematicHudVisibility.IsHidden)
            {
                _lastInput = -100f;
                return;
            }

            var active = _input.Move.sqrMagnitude > 0.02f || _input.Look.sqrMagnitude > 0.02f
                || _input.JumpPressedThisFrame || _input.InteractPressedThisFrame
                || _input.CycleRecipePressedThisFrame || _input.RecenterCameraPressedThisFrame
                || _input.WaterGunHeld || _input.InvisibilityPressedThisFrame || _input.PhasePressedThisFrame;
            if (active) _lastInput = now;
            if (now - _lastInput > IdleGrace) return;
            var delta = Mathf.Min(Time.unscaledDeltaTime, 0.25f);
            if (_record.firstClearComplete) _record.revisitSeconds += delta;
            else
            {
                _record.firstClearSeconds += delta;
                if (_optionalId != null)
                {
                    var distance = _input != null
                        ? Vector3.ProjectOnPlane(_input.transform.position - _optionalAnchor, Vector3.up).sqrMagnitude
                        : float.PositiveInfinity;
                    if (distance <= 14f * 14f)
                    {
                        _outsideOptionalSince = -1f;
                        OptionalPlaytimeLedger.AddSeconds(_record, _optionalId, delta);
                    }
                    else if (_outsideOptionalSince < 0f) _outsideOptionalSince = now;
                    else if (now - _outsideOptionalSince > 8f) CancelOptionalActivity(_optionalId);
                }
            }
            _dirty = true;
            _unsaved += delta;
            if (_unsaved >= SaveInterval) Flush();
        }

        public static string RainbowRouteSummary
        {
            get
            {
                var record = _instance != null ? _instance._record : null;
                string Split(string id)
                {
                    var split = record?.routeSplits?.Find(x => x != null && x.milestoneId == id);
                    return split != null ? Format(split.seconds) : "--:--";
                }
                string timing = record == null ? "" : "\nTRACKED OPTIONAL  " + Format(record.firstClearOptionalSeconds)
                    + "\nOTHER ACTIVE  " + (record.optionalTimingVersion > 0
                        ? Format(OptionalPlaytimeLedger.MainSeconds(record)) : "UNKNOWN");
                return "WORKSHOP  " + Split("workshop") + "\nGULCH  " + Split("gulch")
                    + "\nCASTLE BANNERS  " + Split("castle") + "\nKING RESCUED  " + Split("rescue") + timing;
            }
        }

        private void OnBuildCompleted(string id)
        {
            if (id == "boing_o_matic") RecordRainbowSplit("workshop");
        }

        private void OnCheckpointReached(string id)
        {
            if (id == "Checkpoint_GulchFar") RecordRainbowSplit("gulch");

        }

        private void OnWonderClaimed(string id)
        {
            if (id == "arrival_castle_banners") RecordRainbowSplit("castle");
        }

        private void RecordRainbowSplit(string id)
        {
            if (_sceneId != "RainbowWorld_Arrival" || _record == null || _record.firstClearComplete
                || _data != PlayerProgressSave.Current) return;
            _record.routeSplits ??= new System.Collections.Generic.List<RoutePlaytimeSplit>();
            if (_record.routeSplits.Exists(x => x != null && x.milestoneId == id)) return;
            _record.routeSplits.Add(new RoutePlaytimeSplit { milestoneId = id, seconds = _record.firstClearSeconds });
            _dirty = true;
            Flush();
        }

        private void OnLevelCompleted()
        {
            if (_record == null || _data != PlayerProgressSave.Current || _record.firstClearComplete) return;
            RecordRainbowSplit("rescue");
            _optionalId = null;
            _record.firstClearComplete = true;
            _record.firstClearRecorded = _record.firstClearSeconds > 0f;
            _justCompletedFirstClear = true;
            _dirty = true;
            Flush();
        }

        private void Flush()
        {
            if (!_dirty) return;
            // Slot changes can replace the cache before a scene unload.
            if (_data == PlayerProgressSave.Current && PlayerProgressSave.Save()) _dirty = false;
            else if (_data != PlayerProgressSave.Current) _dirty = false;
            _unsaved = 0f;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) { Flush(); _lastInput = -100f; }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) { Flush(); _lastInput = -100f; }
        }

        private void OnApplicationQuit() => Flush();

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            GameEvents.LevelCompleted -= OnLevelCompleted;
            GameEvents.BuildCompleted -= OnBuildCompleted;
            GameEvents.CheckpointReached -= OnCheckpointReached;
            GameEvents.SecretWonderClaimed -= OnWonderClaimed;
            Flush();
            if (_instance == this) _instance = null;
        }

        private static string Format(float seconds)
        {
            var total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return total >= 3600
                ? (total / 3600) + ":" + ((total / 60) % 60).ToString("00") + ":" + (total % 60).ToString("00")
                : (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }
    }
}
