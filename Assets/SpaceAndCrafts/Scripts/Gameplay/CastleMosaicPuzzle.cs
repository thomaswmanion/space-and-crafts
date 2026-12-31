using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Optional courtyard restoration using water, field power and a pound.</summary>
    public sealed class CastleMosaicPuzzle : MonoBehaviour
    {
        public const string RewardId = "arrival_castle_mosaic";
        private readonly Vector3[] _positions = new Vector3[3];
        private CastleMosaicVisual _visual;
        private SecretWonderRegistry _registry;
        private SplatMotor _motor;
        public int Stage { get; private set; }
        public Vector3 Position(int index) => _positions[index];
        public bool HasFieldPower => _registry != null && (_registry.HasClaimed(CastlePowerGate.PinwheelSignal)
            || _registry.HasClaimed(CastlePowerGate.BridgeSignal)
            || _registry.RestoreSavedClaim(CastlePowerGate.PinwheelSignal)
            || _registry.RestoreSavedClaim(CastlePowerGate.BridgeSignal));

        public static CastleMosaicPuzzle Create(Transform parent)
        {
            var existing = parent.Find("CastleMosaicPuzzle");
            if (existing != null) return existing.GetComponent<CastleMosaicPuzzle>();
            var points = new[] { new Vector3(3.4f, 0f, 40f), new Vector3(4.2f, 0f, 43f), new Vector3(3.2f, 0f, 45.5f) };
            for (var i = 0; i < points.Length; i++)
            {
                if (!Physics.Raycast(points[i] + Vector3.up * 12f, Vector3.down, out var hit, 28f,
                        SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore) || hit.normal.y < .75f)
                {
                    Debug.LogWarning("[CastleMosaic] Missing supported courtyard station " + i);
                    return null;
                }
                points[i] = hit.point;
            }
            var root = new GameObject("CastleMosaicPuzzle");
            root.transform.SetParent(parent, true);
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            var puzzle = root.AddComponent<CastleMosaicPuzzle>();
            puzzle._registry = SecretWonderRegistry.Ensure();
            for (var i = 0; i < points.Length; i++)
            {
                puzzle._positions[i] = points[i];
                var station = new GameObject("MosaicStation" + (i + 1));
                station.transform.SetParent(root.transform, true);
                station.transform.position = points[i];
                station.AddComponent<CastleMosaicStation>().Configure(puzzle, i);
            }
            puzzle.Stage = puzzle._registry.RestoreSavedClaim(RewardId) ? 3 : 0;
            var local = new Vector3[3];
            for (var i = 0; i < 3; i++) local[i] = root.transform.InverseTransformPoint(points[i]);
            puzzle._visual = CastleMosaicVisual.Build(root.transform, local);
            if (puzzle._visual != null) puzzle._visual.SetProgress(puzzle.Stage);
            return puzzle;
        }

        private void Update()
        {
            if (_motor == null)
            {
                _motor = FindAnyObjectByType<SplatMotor>();
                if (_motor != null) _motor.Landed += OnLanded;
            }
        }

        private void OnDisable()
        {
            if (_motor != null) _motor.Landed -= OnLanded;
            _motor = null;
        }

        private void OnLanded()
        {
            if (Stage != 2 || _motor == null || !_motor.IsGroundPounding) return;
            var delta = _motor.transform.position - _positions[2];
            if (Mathf.Abs(delta.y) <= 1.4f && Vector3.ProjectOnPlane(delta, Vector3.up).sqrMagnitude <= 1.3f * 1.3f)
                Advance();
        }

        public bool Clean(int index)
        {
            if (index != 0 || Stage != 0) return false;
            Advance();
            return true;
        }

        public void Turn(int index)
        {
            if (index != 1 || Stage != 1) return;
            if (!HasFieldPower)
            {
                GameplayFeedback.Toast("Repair either field signal to power the mosaic dial.");
                return;
            }
            Advance();
        }

        private void Advance()
        {
            if (Stage == 2)
            {
                ProgressSaveBridge.Ensure();
                if (!_registry.TryClaim(RewardId) && !_registry.HasClaimed(RewardId)) return;
            }
            Stage++;
            if (Stage < 3) LocalPlayClock.BeginOptionalActivity(RewardId, _positions[Stage]);
            else LocalPlayClock.CompleteOptionalActivity(RewardId);
            if (_visual != null) _visual.SetProgress(Stage);
            GameplayFeedback.Toast(Stage == 1 ? "Mosaic cleaned! Turn the courtyard dial with field power."
                : Stage == 2 ? "Dial aligned! Ground-pound the final tile."
                : "Castle mosaic restored!");
        }
    }

    public sealed class CastleMosaicStation : Interactable, IWaterReactiveCraft
    {
        private CastleMosaicPuzzle _puzzle;
        private int _index;
        public void Configure(CastleMosaicPuzzle puzzle, int index)
        {
            _puzzle = puzzle;
            _index = index;
            if (index == 2) return;
            var collider = gameObject.AddComponent<SphereCollider>();
            collider.center = Vector3.up * .7f;
            collider.radius = .8f;
            collider.isTrigger = index != 0;
        }
        public override bool CanInteract => base.CanInteract && _puzzle != null && _index == 1 && _puzzle.Stage == 1;
        public override string DisplayPrompt => "Turn mosaic dial · field signal power";
        protected override void HandleInteract(GameObject interactor) => _puzzle?.Turn(_index);
        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds) =>
            _puzzle != null && _puzzle.Clean(_index);
    }
}
