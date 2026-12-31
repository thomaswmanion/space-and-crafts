using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Optional land encounter entered after restoring a field signal.</summary>
    public sealed class GulchSalvageEncounter : MonoBehaviour
    {
        public const string RewardId = "arrival_gulch_salvage";
        private readonly GameObject[] _enemies = new GameObject[3];
        private readonly Vector3[] _spawns = new Vector3[3];
        private GameObject _patrolPoints;
        private GameObject _templateRoot;
        private readonly GameObject[] _templates = new GameObject[3];
        private bool _templatesReady;
        private float _nextTemplateAttempt;
        private GulchSalvageYardVisual _visual;
        private SecretWonderRegistry _registry;
        private SplatMotor _player;
        private float _nextCheck;
        public int Stage { get; private set; }
        public Vector3 Center => transform.position;
#if UNITY_EDITOR
        public GameObject EnemyForDiagnostics(int index) => index >= 0 && index < _enemies.Length ? _enemies[index] : null;
#endif
        public bool HasFieldPower => _registry != null && (_registry.HasClaimed(CastlePowerGate.PinwheelSignal)
            || _registry.HasClaimed(CastlePowerGate.BridgeSignal)
            || _registry.RestoreSavedClaim(CastlePowerGate.PinwheelSignal)
            || _registry.RestoreSavedClaim(CastlePowerGate.BridgeSignal));

        public static GulchSalvageEncounter Create(Transform parent)
        {
            var existing = parent.Find("GulchSalvageEncounter");
            if (existing != null) return existing.GetComponent<GulchSalvageEncounter>();
            var center = new Vector3(-12f, 0f, 31f);
            if (!Ground(ref center)) return null;
            var spawns = new[] { center + new Vector3(-1.7f,0,1.3f), center + new Vector3(1.6f,0,1.5f),
                center + new Vector3(-.3f,0,-1.9f) };
            for (int i = 0; i < spawns.Length; i++)
                if (!Ground(ref spawns[i]) || Mathf.Abs(spawns[i].y - center.y) > 1.2f) return null;
            var root = new GameObject("GulchSalvageEncounter");
            root.transform.SetParent(parent, true);
            root.transform.position = center;
            var encounter = root.AddComponent<GulchSalvageEncounter>();
            encounter._spawns[0] = spawns[0]; encounter._spawns[1] = spawns[1]; encounter._spawns[2] = spawns[2];
            encounter._registry = SecretWonderRegistry.Ensure();
            encounter.Stage = encounter._registry.RestoreSavedClaim(RewardId) ? 2 : 0;
            encounter._visual = GulchSalvageYardVisual.Build(root.transform, center, Vector3.forward);
            if (encounter._visual != null) encounter._visual.SetStage(encounter.Stage);
            return encounter;
        }

        private static bool Ground(ref Vector3 point)
        {
            if (!Physics.Raycast(point + Vector3.up * 12f, Vector3.down, out var hit, 28f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore) || hit.normal.y < .75f) return false;
            point = hit.point;
            return true;
        }

        private void Update()
        {
            if (Stage != 2 && !_templatesReady && Time.time >= _nextTemplateAttempt) CacheTemplates();
            if (Stage == 2 || Time.time < _nextCheck) return;
            _nextCheck = Time.time + .25f;
            if (_player == null) _player = FindAnyObjectByType<SplatMotor>();
            if (_player == null) return;
            var delta = Vector3.ProjectOnPlane(_player.transform.position - Center, Vector3.up).magnitude;
            if (Stage == 0 && HasFieldPower && delta < 2.8f && Mathf.Abs(_player.transform.position.y - Center.y) < 2f)
            {
                if (SpawnSquad())
                {
                    Stage = 1;
                    LocalPlayClock.BeginOptionalActivity(RewardId, transform.position);
                    if (_visual != null) _visual.SetStage(Stage);
                    GameplayFeedback.Toast("Salvage yard active! Clear the craft enemies.");
                }
            }
            else if (Stage == 1)
            {
                if (delta > 18f) { ResetSquad(); return; }
                bool mite = _enemies[0] == null || _enemies[0].GetComponent<ScrapMite>().IsDefeated;
                bool guard = _enemies[1] == null || _enemies[1].GetComponent<ScrapButtonBoltGuard>().IsDefeated;
                bool pencil = _enemies[2] == null || _enemies[2].GetComponent<ScrapSpitter>().IsDefeatedForDiagnostics;
                if (mite && guard && pencil)
                {
                    ProgressSaveBridge.Ensure();
                    _registry.TryClaim(RewardId);
                    LocalPlayClock.CompleteOptionalActivity(RewardId);
                    Stage = 2;
                    if (_visual != null) _visual.SetStage(Stage);
                    GameplayFeedback.Toast("Salvage yard cleared! Discovery recorded.");
                }
            }
        }

        private void CacheTemplates()
        {
            _nextTemplateAttempt = Time.time + 2f;
            var mite = FindAnyObjectByType<ScrapMite>();
            var guard = FindAnyObjectByType<ScrapButtonBoltGuard>();
            var pencil = FindAnyObjectByType<ScrapSpitter>();
            if (mite == null || guard == null || pencil == null)
            {
                if (_templateRoot == null)
                {
                    Debug.LogWarning("[GulchSalvage] Waiting for scene enemy templates.");
                    _templateRoot = new GameObject("Inactive salvage templates");
                    _templateRoot.transform.SetParent(transform, false);
                    _templateRoot.SetActive(false);
                }
                return;
            }
            if (_templateRoot == null)
            {
                _templateRoot = new GameObject("Inactive salvage templates");
                _templateRoot.transform.SetParent(transform, false);
                _templateRoot.SetActive(false);
            }
            var sources = new[] { mite.gameObject, guard.gameObject, pencil.gameObject };
            for (int i = 0; i < sources.Length; i++)
            {
                _templates[i] = Instantiate(sources[i], _templateRoot.transform);
                _templates[i].SetActive(false);
            }
            _templatesReady = true;
        }

        private bool SpawnSquad()
        {
            if (!_templatesReady) return false;
            var staging = new GameObject("Inactive squad staging");
            staging.SetActive(false);
            for (int i = 0; i < _templates.Length; i++)
            {
                var clone = Instantiate(_templates[i], staging.transform);
                clone.transform.position = _spawns[i] + Vector3.up * .08f;
                clone.transform.rotation = Quaternion.LookRotation(Center - _spawns[i]);
                clone.transform.SetParent(transform, true);
                _enemies[i] = clone;
                if (i == 0)
                {
                    _patrolPoints = new GameObject("Salvage patrol points");
                    _patrolPoints.transform.SetParent(transform, true);
                    var a = new GameObject("Patrol A").transform; a.SetParent(_patrolPoints.transform, true); a.position = _spawns[i];
                    var b = new GameObject("Patrol B").transform; b.SetParent(_patrolPoints.transform, true); b.position = _spawns[i] + Vector3.forward * .6f;
                    clone.GetComponent<ScrapMite>().ConfigurePatrol(a, b, 1.5f);
                }
                if (i == 2) clone.GetComponent<ScrapSpitter>().Configure(clone.transform.position);
                clone.SetActive(true);
            }
            Destroy(staging);
            return true;
        }

        private void ResetSquad()
        {
            LocalPlayClock.CancelOptionalActivity(RewardId);
            foreach (var enemy in _enemies) if (enemy != null) Destroy(enemy);
            if (_patrolPoints != null) Destroy(_patrolPoints);
            System.Array.Clear(_enemies, 0, _enemies.Length);
            Stage = 0;
            if (_visual != null) _visual.SetStage(Stage);
        }
    }
}
