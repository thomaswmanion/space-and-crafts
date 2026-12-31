using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Either field-craft signal powers the Castle's central gate.</summary>
    public sealed class CastlePowerGate : MonoBehaviour
    {
        public const string PinwheelSignal = "arrival_signal_pinwheel";
        public const string BridgeSignal = "arrival_signal_bridge";
        private SecretWonderRegistry _registry;
        private CastlePowerGateVisual _visual;
        private BoxCollider _blocker;
        private float _open;
        private SplatMotor _player;
        private Vector3 _previous;
        private bool _sampled;
        private bool _passed;
        private bool _nearGate;
        private bool _wasPowered;
        public bool IsPowered => HasPower(_registry);
        public bool IsOpen => _open >= .98f;
        public bool HasPassed => _passed || PlayerProgressSave.HasCompletedWorld("RainbowWorld_Arrival");

        public static bool PassageComplete()
        {
            if (PlayerProgressSave.HasCompletedWorld("RainbowWorld_Arrival")) return true;
            var gate = FindAnyObjectByType<CastlePowerGate>();
            return gate != null && gate.HasPassed;
        }

#if UNITY_EDITOR
        // Staged boss probes explicitly bypass traversal; ordinary route probes must cross.
        public void AuthorizeStagedPassageForDiagnostics() => _passed = true;
#endif

        public static bool HasPower(SecretWonderRegistry registry = null)
        {
            if (PlayerProgressSave.HasCompletedWorld("RainbowWorld_Arrival")) return true;
            if (registry == null) registry = FindAnyObjectByType<SecretWonderRegistry>();
            return registry != null && (registry.HasClaimed(PinwheelSignal) || registry.HasClaimed(BridgeSignal)
                || registry.RestoreSavedClaim(PinwheelSignal) || registry.RestoreSavedClaim(BridgeSignal));
        }

        public static CastlePowerGate Create(Transform parent)
        {
            var existing = parent.Find("CastlePowerGate");
            if (existing != null) return existing.GetComponent<CastlePowerGate>();
            var position = new Vector3(0f, 0f, 47f);
            if (!Physics.Raycast(position + Vector3.up * 12f, Vector3.down, out var hit, 28f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore) || hit.normal.y < .7f)
            {
                Debug.LogWarning("[CastlePowerGate] No walkable center at the Castle entrance.");
                return null;
            }
            var root = new GameObject("CastlePowerGate");
            root.transform.SetParent(parent, true);
            root.transform.position = hit.point;
            var gate = root.AddComponent<CastlePowerGate>();
            gate._registry = SecretWonderRegistry.Ensure();
            gate._visual = CastlePowerGateVisual.Build(root.transform);
            gate._blocker = root.AddComponent<BoxCollider>();
            gate._blocker.center = new Vector3(0f, 1.55f, 0f);
            gate._blocker.size = new Vector3(5.2f, 3.1f, .38f);
            gate._open = gate.IsPowered ? 1f : 0f;
            gate._wasPowered = gate.IsPowered;
            gate._blocker.enabled = !gate.IsOpen;
            gate._visual.SetOpen(gate._open);
            return gate;
        }

        private void Update()
        {
            var powered = IsPowered;
            _open = Mathf.MoveTowards(_open, powered ? 1f : 0f, Time.deltaTime * .65f);
            if (_blocker != null) _blocker.enabled = !IsOpen;
            if (_visual != null) _visual.SetOpen(_open);
            if (_player == null) _player = FindAnyObjectByType<SplatMotor>();
            if (_player == null) { _sampled = false; return; }
            var current = _player.transform.position;
            // Offer a reminder when approaching from any direction. Re-entering
            // the area makes the hint available again after free exploration.
            var local = transform.InverseTransformPoint(current);
            bool near = Mathf.Abs(local.z) < 9f && Mathf.Abs(local.x) < 8f
                && Mathf.Abs(local.y) < 4f;
            if (near && !_passed)
            {
                if (powered && !_wasPowered)
                    GameplayFeedback.Toast("Castle power restored. Walk through the open gate.");
                else if (!powered && !_nearGate)
                    GameplayFeedback.Toast("Castle gate: restore either the Pinwheel Signal or the Bridge Signal.");
            }
            _nearGate = near;
            _wasPowered = powered;
            if (_sampled && powered && IsOpen && !_passed)
            {
                var a = transform.InverseTransformPoint(_previous);
                var b = transform.InverseTransformPoint(current);
                // Require crossing the open doorway in the forward direction.
                // Reject discontinuities so respawns cannot authorize the arena.
                if (a.z < 0f && b.z >= 0f && Vector3.Distance(_previous, current) < 2f)
                {
                    var t = -a.z / (b.z - a.z);
                    var crossing = Vector3.Lerp(a, b, t);
                    if (Mathf.Abs(crossing.x) <= 2.6f && crossing.y >= -.5f && crossing.y <= 3.5f)
                        _passed = true;
                }
            }
            _previous = current;
            _sampled = true;
        }
    }
}
