using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceAndCrafts.UI
{
    /// <summary>Tracks one optional journal discovery in the current scene.</summary>
    public sealed class ArrivalJournalTracker : MonoBehaviour
    {
        private static ArrivalJournalTracker _instance;
        public static bool Complete(string id)
        {
            if (id == RainbowPulleyYard.RewardId) return FindAnyObjectByType<RainbowPulleyYard>()?.IsComplete ?? false;
            if (id == RainbowTurbineSurvey.RewardId)
                return FindAnyObjectByType<RainbowTurbineSurvey>()?.IsComplete ?? false;
            if (id == RainbowFieldSupplyExpedition.RewardId)
                return FindAnyObjectByType<RainbowFieldSupplyExpedition>()?.IsComplete ?? false;
            if (id == RainbowPressureLab.RewardId) return FindAnyObjectByType<RainbowPressureLab>()?.IsComplete ?? false;
            if (id == RainbowMagnetGarden.RewardId) return FindAnyObjectByType<RainbowMagnetGarden>()?.IsComplete ?? false;
            if (id == RainbowSignalRelay.RewardId) return FindAnyObjectByType<RainbowSignalRelay>()?.IsComplete ?? false;
            if (id == RainbowBalanceGarden.RewardId) return FindAnyObjectByType<RainbowBalanceGarden>()?.IsComplete ?? false;
            if (id == RainbowPrismSurveyDial.RewardId) return FindAnyObjectByType<RainbowPrismSurveyDial>()?.IsComplete ?? false;
            if (id == RainbowSpectrumTerrace.RewardId) return FindAnyObjectByType<RainbowSpectrumTerrace>()?.IsComplete ?? false;
            if (id == RainbowLostCourier.RewardId) return FindAnyObjectByType<RainbowLostCourier>()?.IsComplete ?? false;
            if (id == RainbowCounterweightCrossing.RewardId) return FindAnyObjectByType<RainbowCounterweightCrossing>()?.IsComplete ?? false;
            if (id == RainbowSailLab.RewardId) return FindAnyObjectByType<RainbowSailLab>()?.IsComplete ?? false;
            if (id == RainbowSummitWindSurvey.RewardId) return FindAnyObjectByType<RainbowSummitWindSurvey>()?.IsComplete ?? false;
            return SecretWonderRegistry.Ensure().HasClaimed(id);
        }
        private Transform _target;
        private SplatMotor _player;
        private Canvas _canvas;
        private Text _label;
        private float _refreshAt;

        public static bool CanTrack(string id)
        {
            return !string.IsNullOrEmpty(id) && !Complete(id) && FindTarget(id) != null;
        }

        public static bool Track(string id, string name)
        {
            if (!CanTrack(id)) return false;
            if (_instance == null)
            {
                var go = new GameObject("SYS_ArrivalJournalTracker");
                _instance = go.AddComponent<ArrivalJournalTracker>();
            }
            _instance._trackedId = id;
            _instance._trackedName = name;
            _instance._target = FindTarget(id);
            _instance._player = FindAnyObjectByType<SplatMotor>();
            _instance.EnsureHud();
            _instance._canvas.gameObject.SetActive(true);
            _instance._refreshAt = 0f;
            return true;
        }

        private string _trackedId;
        private string _trackedName;
        public string TrackedIdForDiagnostics => _trackedId;

        private static Transform FindTarget(string id)
        {
            if (id == RainbowSpectrumTerrace.RewardId) return FindAnyObjectByType<RainbowSpectrumTerrace>()?.transform;
            if (id == RainbowLostCourier.RewardId) return FindAnyObjectByType<RainbowLostCourier>()?.TargetTransform;
            if (id == RainbowCounterweightCrossing.RewardId) return FindAnyObjectByType<RainbowCounterweightCrossing>()?.TargetTransform;
            if (id == RainbowSailLab.RewardId) return FindAnyObjectByType<RainbowSailLab>()?.TargetTransform;
            if (id == RainbowSummitWindSurvey.RewardId) return FindAnyObjectByType<RainbowSummitWindSurvey>()?.TargetTransform;
            if (id == MeadowFoldTrail.RewardId)
            {
                var trail = FindAnyObjectByType<MeadowFoldTrail>();
                return trail != null ? trail.transform.Find("FoldSign" + (Mathf.Min(trail.FoldedCount, 2) + 1)) : null;
            }
            if (id == "arrival_signal_vesper")
            {
                foreach (var post in FindObjectsByType<RainbowSignalPost>())
                    if (post.PostId == id) return post.transform;
                return null;
            }
            if (id == "arrival_castle_press_3")
            {
                var press = FindAnyObjectByType<CastleBannerPress>();
                return press != null ? press.transform.Find("BannerPress" + (Mathf.Min(press.CompletedStages, 2) + 1)) : null;
            }
            if (id == RainbowPulleyYard.RewardId) return FindAnyObjectByType<RainbowPulleyYard>()?.transform;
            if (id == RainbowTurbineSurvey.RewardId) return FindAnyObjectByType<RainbowTurbineSurvey>()?.transform;
            if (id == RainbowFieldSupplyExpedition.RewardId) return FindAnyObjectByType<RainbowFieldSupplyExpedition>()?.transform;
            if (id == RainbowPressureLab.RewardId) return FindAnyObjectByType<RainbowPressureLab>()?.transform;
            if (id == RainbowMagnetGarden.RewardId) return FindAnyObjectByType<RainbowMagnetGarden>()?.transform;
            if (id == RainbowSignalRelay.RewardId) return FindAnyObjectByType<RainbowSignalRelay>()?.transform;
            if (id == RainbowBalanceGarden.RewardId) return FindAnyObjectByType<RainbowBalanceGarden>()?.transform;
            if (id == RainbowPrismSurveyDial.RewardId) return FindAnyObjectByType<RainbowPrismSurveyDial>()?.transform;
            if (id == GulchSalvageEncounter.RewardId)
            {
                var yard = FindAnyObjectByType<GulchSalvageEncounter>();
                return yard != null ? yard.transform : null;
            }
            if (id == CastleMosaicPuzzle.RewardId)
            {
                var mosaic = FindAnyObjectByType<CastleMosaicPuzzle>();
                return mosaic != null ? mosaic.transform.Find("MosaicStation" + (Mathf.Min(mosaic.Stage, 2) + 1)) : null;
            }
            if (id == MeadowKiteExcursion.RewardId)
            {
                var station = GameObject.Find("KiteWork1");
                return station != null ? station.transform : null;
            }
            if (id == CreekSurveyStation.RewardId)
            {
                var station = FindAnyObjectByType<CreekSurveyStation>();
                return station != null ? station.transform : null;
            }
            if (id == CreekWindChart.RewardId)
            {
                var chart = FindAnyObjectByType<CreekWindChart>();
                return chart != null ? chart.transform : null;
            }
            if (id == RainbowWaterGarden.WonderId)
            {
                var bloom = FindAnyObjectByType<RainbowGardenBloom>();
                return bloom != null ? bloom.transform : null;
            }
            foreach (var beacon in FindObjectsByType<SecretWonderBeacon>())
                if (beacon.WonderId == id) return beacon.transform;
            return null;
        }

        private void EnsureHud()
        {
            if (_canvas != null) return;
            _canvas = RuntimeUiFactory.EnsureGameplayHudCanvas("UI_ArrivalJournalTracker", 70);
            var panel = RuntimeUiFactory.Panel(_canvas.transform, "TrackedDiscovery",
                new Vector2(.31f, .07f), new Vector2(.69f, .125f), Vector2.zero, Vector2.zero,
                Color.white);
            RuntimeUiFactory.ApplyNordicHudFrame(panel.GetComponent<Image>(), .86f, .35f);
            panel.GetComponent<Image>().raycastTarget = false;
            _label = RuntimeUiFactory.Label(panel, "Bearing", "", 16, FontStyle.Bold,
                RuntimeUiFactory.SkyCyan, TextAnchor.MiddleCenter);
            _label.rectTransform.anchorMin = Vector2.zero;
            _label.rectTransform.anchorMax = Vector2.one;
            _label.rectTransform.offsetMin = _label.rectTransform.offsetMax = Vector2.zero;
            _label.raycastTarget = false;
            RuntimeUiFactory.SetBestFit(_label, 12, 16);
        }

        private void Update()
        {
            if (_canvas != null) _canvas.enabled = !GameplayPauseMenu.IsPaused;
            if (string.IsNullOrEmpty(_trackedId) || Time.unscaledTime < _refreshAt) return;
            _refreshAt = Time.unscaledTime + .15f;
            if (Complete(_trackedId))
            {
                _trackedId = null;
                _target = null;
                if (_canvas != null) _canvas.gameObject.SetActive(false);
                return;
            }
            _target = FindTarget(_trackedId);
            if (_target == null) return;
            if (_player == null) _player = FindAnyObjectByType<SplatMotor>();
            var camera = UnityEngine.Camera.main;
            if (_player == null || camera == null || _label == null) return;
            Vector3 targetPosition = _target.position;
            if (_trackedId == RainbowLostCourier.RewardId)
            {
                var courier = FindAnyObjectByType<RainbowLostCourier>();
                if (courier != null)
                    targetPosition = RainbowCourierGuide.Resolve(courier, _player.transform.position, out _);
            }
            var direction = Vector3.ProjectOnPlane(targetPosition - _player.transform.position, Vector3.up);
            var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
            var angle = Vector3.SignedAngle(forward, direction, Vector3.up);
            var bearing = direction.magnitude < 2f ? "HERE" : Mathf.Abs(angle) > 135f ? "BEHIND"
                : angle > 35f ? "RIGHT" : angle < -35f ? "LEFT" : "AHEAD";
            _label.text = $"{_trackedName}  ·  {bearing}  ·  {direction.magnitude:F0} m";
        }

        private void OnDestroy()
        {
            if (_canvas != null) Destroy(_canvas.gameObject);
            if (_instance == this) _instance = null;
        }
    }
}

