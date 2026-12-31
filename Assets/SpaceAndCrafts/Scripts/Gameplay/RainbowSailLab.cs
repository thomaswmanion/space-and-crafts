using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Compare how sail angle changes a wind cart's stopping distance.</summary>
    public sealed class RainbowSailLab : MonoBehaviour
    {
        public const string RewardId = "rainbow_sail_lab";
        public int SailAngle { get; private set; } = 45;
        public float CartDistance { get; private set; }
        public float BestDistance { get; private set; }
        public bool IsComplete { get; private set; }
        public bool IsRunning => running;
        public int TrialCount => ((trials & 1) != 0 ? 1 : 0) + ((trials & 2) != 0 ? 1 : 0)
            + ((trials & 4) != 0 ? 1 : 0);
        public string Instruction => IsComplete ? "Compare sail angles again at the cart"
            : $"Test 0°, 45° and 90° · {TrialCount}/3 · aim for 6–8m";
        public Transform TargetTransform => approach != null ? approach : transform;
        private Transform approach;
        private RainbowSailLabVisual visual;
        private int trials, launchAngle;
        private float elapsed, speed;
        private bool running;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowSailLab") != null) return;
            var p = RainbowMaterialWorkshop.Ground(-685f, 235f);
            // The track spans a sloping hillside. Sample the whole footprint so
            // the target and rolling cart remain visible above the terrain.
            float highest = float.NegativeInfinity;
            for (int x = -1; x <= 1; x++)
                for (int z = 0; z <= 8; z++)
                {
                    var sample = p + new Vector3(x * 2.8f, 0f, -1.5f + z * 15f / 8f);
                    if (!TryTerrainHeight(sample, out float y)) return;
                    highest = Mathf.Max(highest, y);
                }
            float rampLength = 7f, entry = highest;
            for (int i = 0; i < 3; i++)
            {
                var sample = p + Vector3.back * (1.5f + rampLength);
                if (!TryTerrainHeight(sample, out entry)) return;
                rampLength = Mathf.Max(7f, (highest + .12f - entry) / .27f);
            }
            var go = new GameObject("RainbowSailLab");
            go.transform.SetParent(parent, true);
            go.transform.position = new Vector3(p.x, highest + .12f, p.z);
            go.AddComponent<RainbowSailLab>().Build(rampLength, Mathf.Max(0f, highest + .12f - entry));
        }

        private static bool TryTerrainHeight(Vector3 point, out float height)
        {
            height = 0f;
            var hits = Physics.RaycastAll(point + Vector3.up * 30f, Vector3.down, 70f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            foreach (var hit in hits)
            {
                if (hit.collider.GetComponentInParent<RainbowExpanseTerrain>() == null || hit.distance >= nearest) continue;
                nearest = hit.distance;
                height = hit.point.y;
            }
            return !float.IsInfinity(nearest);
        }

        private void Build(float rampLength, float entryDrop)
        {
            IsComplete = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            trials = IsComplete ? 7 : PlayerProgressSave.ShouldRestoreSessionProgress
                ? Mathf.Clamp(PlayerProgressSave.GetFieldQuestStage(RewardId), 0, 7) : 0;
            IsComplete |= trials == 7;
            for (int i = 0; i < 3; i++)
                if ((trials & (1 << i)) != 0) BestDistance = Mathf.Max(BestDistance, FinalDistance(i * 45));
            approach = new GameObject("Sail Cart Lab approach").transform;
            approach.SetParent(transform, false);
            approach.localPosition = new Vector3(0f, -entryDrop, -1.5f - rampLength);
            visual = RainbowSailLabVisual.Build(transform, rampLength, entryDrop);
            AddControl("Sail angle", new Vector3(-2f, 0f, 0f), false);
            AddControl("Launch cart", new Vector3(2f, 0f, 0f), true);
            Refresh();
        }

        private Transform AddControl(string label, Vector3 position, bool launch)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = position;
            var collider = go.AddComponent<SphereCollider>();
            collider.isTrigger = true;
            collider.center = Vector3.up * .8f;
            collider.radius = .85f;
            var control = go.AddComponent<RainbowSailLabControl>();
            control.Owner = this;
            control.LaunchControl = launch;
            return go.transform;
        }

        public void SetAngle(int angle)
        {
            if (running || (angle != 0 && angle != 45 && angle != 90)) return;
            SailAngle = angle;
            Refresh();
        }

        public bool Launch()
        {
            if (running) { GameplayFeedback.Toast("The cart is still rolling."); return false; }
            ResetCart();
            launchAngle = SailAngle;
            running = true;
            Refresh();
            return true;
        }

        public void ResetCart()
        {
            running = false;
            elapsed = speed = CartDistance = 0f;
            Refresh();
        }

        // Constant wind for two seconds, then coast under linear drag. Integrate
        // analytically per step so results are independent of frame rate.
        private const float Drag = 1.1f, Wind = 5.5f, Gust = 2f, Duration = 6f;
        private static float Force(int angle) => Wind * Mathf.Sin(angle * Mathf.Deg2Rad);
        public static float FinalDistance(int angle)
        {
            float force = Force(angle);
            float v = force / Drag * (1f - Mathf.Exp(-Drag * Gust));
            float during = force / Drag * (Gust - (1f - Mathf.Exp(-Drag * Gust)) / Drag);
            return during + v / Drag * (1f - Mathf.Exp(-Drag * (Duration - Gust)));
        }

        public void Tick(float dt)
        {
            if (!running || dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt)) return;
            float end = Mathf.Min(Duration, elapsed + dt);
            while (elapsed < end)
            {
                float step = Mathf.Min(end - elapsed, elapsed < Gust ? Gust - elapsed : Duration - elapsed);
                if (step <= 0f) break;
                float force = elapsed < Gust ? Force(launchAngle) : 0f;
                float decay = Mathf.Exp(-Drag * step);
                float terminal = force / Drag;
                CartDistance += terminal * step + (speed - terminal) * (1f - decay) / Drag;
                speed = terminal + (speed - terminal) * decay;
                elapsed += step;
            }
            if (elapsed >= Duration)
            {
                running = false;
                int bit = 1 << (launchAngle / 45);
                trials |= bit;
                BestDistance = Mathf.Max(BestDistance, CartDistance);
                PlayerProgressSave.RecordFieldQuestStage(RewardId, trials);
                if (!IsComplete && trials == 7)
                {
                    IsComplete = true;
                    SecretWonderRegistry.Ensure().TryClaim(RewardId);
                    GameplayFeedback.Toast("Sail Lab complete! Half-open sails stop in the target zone.");
                }
                else GameplayFeedback.Toast($"Sail {launchAngle}° travelled {CartDistance:F1}m. Target 6–8m.");
                Refresh();
            }
        }

        public string Readout => running ? $"{launchAngle}° · {CartDistance:F1}m · rolling"
            : $"{SailAngle}° · {TrialCount}/3 tested" + (TrialCount > 0 ? $" · best {BestDistance:F1}m" : "");

        private void Refresh() => visual?.UpdateState(SailAngle, CartDistance, IsComplete, Readout);
        private float nextReadout;
        private void Update()
        {
            if (!running) return;
            Tick(Time.deltaTime);
            if (running)
            {
                visual?.MoveCart(CartDistance);
                if (Time.time >= nextReadout)
                {
                    nextReadout = Time.time + .15f;
                    Refresh();
                }
            }
        }
    }

    public sealed class RainbowSailLabControl : Interactable
    {
        public RainbowSailLab Owner;
        public bool LaunchControl;
        public override string DisplayPrompt => Owner == null ? "Sail Lab"
            : LaunchControl ? (Owner.IsRunning ? "Reset rolling cart" : "Launch sail cart")
            : $"Sail angle {Owner.SailAngle}° · turn";
        protected override void HandleInteract(GameObject interactor)
        {
            if (Owner == null) return;
            if (LaunchControl)
            {
                if (Owner.IsRunning) { Owner.ResetCart(); GameplayFeedback.Toast("Cart reset without recording."); }
                else Owner.Launch();
            }
            else
            {
                if (Owner.IsRunning) { GameplayFeedback.Toast("Reset the rolling cart before turning the sail."); return; }
                Owner.SetAngle((Owner.SailAngle + 45) % 135);
                GameplayFeedback.Toast($"Sail {Owner.SailAngle}° · launch to compare distance.");
            }
        }
    }
}
