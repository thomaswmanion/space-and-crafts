using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Optional field-craft circuit with a supported route across the meadow and bridge.</summary>
    public sealed class RainbowTrailCircuit : MonoBehaviour
    {
        public const string RewardId = "arrival_trail_circuit";
        private const float TimeLimit = 40f;
        private readonly LineRenderer[] _rings = new LineRenderer[3];
        private readonly Vector3[] _points = new Vector3[3];
        private Material _material;
        private SplatMotor _player;
        private LevelSession _session;
        private int _next;
        private float _deadline;
        private bool _complete;
        private bool _ready;
        private bool _launched;
        private float _launchAt;
        private bool _hintShown;
        private bool _crossedBridge;
        private bool _bridgeCenterVisited;
        private CraftBridgeContraption _bridge;
        private CraftPinwheelBoost _pinwheel;

        public int Stage => _next;
        public bool IsComplete => _complete;
        public Vector3 Waypoint(int index) => _points[index];

        public static RainbowTrailCircuit Create(Transform parent, Vector3 start, Vector3 middle, Vector3 finish,
            CraftPinwheelBoost pinwheel, CraftBridgeContraption bridge)
        {
            if (pinwheel == null || bridge == null) return null;
            var existing = parent.Find("RainbowTrailCircuit");
            if (existing != null) return existing.GetComponent<RainbowTrailCircuit>();
            var root = new GameObject("RainbowTrailCircuit");
            root.transform.SetParent(parent, true);
            var circuit = root.AddComponent<RainbowTrailCircuit>();
            circuit._pinwheel = pinwheel;
            circuit._bridge = bridge;
            pinwheel.Boosted += circuit.HandleBoosted;
            circuit.Initialize(start, middle, finish);
            return circuit;
        }

        private void Initialize(Vector3 start, Vector3 middle, Vector3 finish)
        {
            _points[0] = start;
            _points[1] = middle;
            _points[2] = finish;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            _material = new Material(shader) { name = "RainbowTrailCircuitPaint" };
            for (var i = 0; i < 3; i++)
            {
                var go = new GameObject("TrailRing" + (i + 1));
                go.transform.SetParent(transform, false);
                var ring = go.AddComponent<LineRenderer>();
                ring.sharedMaterial = _material;
                ring.useWorldSpace = true;
                ring.loop = true;
                ring.positionCount = 40;
                ring.startWidth = ring.endWidth = 0.07f;
                ring.shadowCastingMode = ShadowCastingMode.Off;
                ring.receiveShadows = false;
                for (var n = 0; n < 40; n++)
                {
                    var a = n * Mathf.PI * 2f / 40f;
                    ring.SetPosition(n, _points[i] + Vector3.up * 0.08f
                        + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.1f);
                }
                _rings[i] = ring;
            }
            _complete = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            Refresh();
            _ready = true;
        }

        private void Update()
        {
            if (!_ready || _complete || Time.timeScale <= 0f) return;
            if (_player == null) _player = FindAnyObjectByType<SplatMotor>();
            if (_session == null) _session = FindAnyObjectByType<LevelSession>();
            if (_player == null || _session == null || !_session.HasInvention("craft_pinwheel_boost")
                || !_session.HasInvention("craft_ribbon_bridge")) return;
            if (_bridge == null || !_bridge.IsDeployed || _pinwheel == null || !_pinwheel.IsUnlocked) return;
            if (!_hintShown && Vector3.Distance(_player.transform.position, _pinwheel.transform.position) < 9f)
            {
                _hintShown = true;
                GameplayFeedback.Toast("Trail circuit · Launch to the overlook, then cross the bridge.");
            }
            if (_launched && _next == 0 && Time.time - _launchAt > 8f) _launched = false;
            if (_next > 0 && Time.time > _deadline)
            {
                LocalPlayClock.CancelOptionalActivity(RewardId);
                _next = 0;
                _launched = _crossedBridge = _bridgeCenterVisited = false;
                Refresh();
                GameplayFeedback.Toast("Circuit reset. Return to the first ring.");
            }
            if (_next == 0 && !_launched) return;
            if (_next >= 1 && _player.IsGrounded)
            {
                var offset = _player.transform.position - _bridge.transform.position;
                if (offset.magnitude < 1.8f) _bridgeCenterVisited = true;
                var along = Vector3.Dot(offset, _bridge.transform.forward);
                var across = Vector3.ProjectOnPlane(offset, Vector3.up);
                if (_bridgeCenterVisited && along > 1.5f && across.magnitude < 4.5f)
                    _crossedBridge = true;
            }
            if (_next >= 1 && !_crossedBridge && _next == 2) return;
            if (!_player.IsGrounded) return;
            var delta = _player.transform.position - _points[_next];
            if (Mathf.Abs(delta.y) > 1.1f || delta.x * delta.x + delta.z * delta.z > 1.1f * 1.1f) return;
            _next++;
            if (_next < 3) LocalPlayClock.BeginOptionalActivity(RewardId, _points[_next]);
            if (_next == 1) _deadline = Time.time + TimeLimit;
            if (_next == 3)
            {
                _complete = true;
                ProgressSaveBridge.Ensure();
                SecretWonderRegistry.Ensure().TryClaim(RewardId);
                LocalPlayClock.CompleteOptionalActivity(RewardId);
                GameplayFeedback.Toast("Trail circuit complete!");
            }
            else GameplayFeedback.Toast("Next trail ring · " + Mathf.CeilToInt(_deadline - Time.time) + "s");
            Refresh();
        }

        private void HandleBoosted(SplatMotor motor)
        {
            // The physics trigger is authoritative even when a slow Editor frame
            // skips the short airborne observation window.
            if (_complete || _next != 0 || motor != _player || _bridge == null || !_bridge.IsDeployed) return;
            _launched = true;
            _launchAt = Time.time;
            LocalPlayClock.BeginOptionalActivity(RewardId, _pinwheel.transform.position);
            GameplayFeedback.Toast("Pinwheel launch! Land in the first ring.");
        }

        private void Refresh()
        {
            for (var i = 0; i < 3; i++)
            {
                if (_rings[i] == null) continue;
                var color = _complete || i < _next ? new Color(0.3f, 1f, 0.68f, 0.85f)
                    : i == _next ? new Color(1f, 0.76f, 0.24f, 0.95f)
                    : new Color(0.45f, 0.75f, 1f, 0.55f);
                _rings[i].startColor = _rings[i].endColor = color;
            }
        }

        private void OnDestroy()
        {
            if (_pinwheel != null) _pinwheel.Boosted -= HandleBoosted;
            if (_material != null) Destroy(_material);
        }
    }
}
