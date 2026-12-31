using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>A movable light load balances a heavier load at a shorter lever arm.</summary>
    public sealed class RainbowCounterweightCrossing : MonoBehaviour
    {
        public const string RewardId = "rainbow_counterweight_crossing";
        public static Vector2 Site => new(-900f, -50f);
        public int LeftPosition { get; private set; }
        public bool RightLoaded { get; private set; }
        public bool IsComplete { get; private set; }
        public bool IsBalanced => LeftPosition == 2 && RightLoaded;
        public Vector3 LeftControlPosition => left != null ? left.position : transform.position;
        public Vector3 RightControlPosition => right != null ? right.position : transform.position;
        public Vector3 FinishPosition => finish != null ? finish.position : transform.position;
        public Transform TargetTransform => IsBalanced && finish != null ? finish
            : LeftPosition == 2 && right != null ? right : left;
        public string Instruction => IsComplete ? "Cross the balanced bridge"
            : IsBalanced ? "Walk across the balanced bridge"
            : LeftPosition == 0 ? "Load Fiber on the left cradle"
            : LeftPosition == 1 ? "Slide Fiber outward for more leverage"
            : "Load Iron on the right cradle";
        public float Balance => TorqueBalance(LeftPosition, RightLoaded);
        private Transform left, right, finish;
        private RainbowCounterweightVisual visual;

        public static float TorqueBalance(int leftPosition, bool rightLoaded)
            => Mathf.Clamp((Mathf.Clamp(leftPosition, 0, 2) - (rightLoaded ? 2f : 0f)) / 2f, -1f, 1f);

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowCounterweightCrossing") != null) return;
            var site = Site;
            var p = new Vector3(site.x, RainbowExpanseTerrain.HeightAt(site.x, site.y), site.y);
            var hits = Physics.RaycastAll(p + Vector3.up * 20f, Vector3.down, 45f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore);
            float distance = float.PositiveInfinity;
            foreach (var hit in hits)
                if (hit.collider.GetComponentInParent<RainbowExpanseTerrain>() != null && hit.distance < distance)
                { distance = hit.distance; p = hit.point; }
            if (float.IsInfinity(distance)) return;
            var go = new GameObject("RainbowCounterweightCrossing");
            go.transform.SetParent(parent, true);
            go.transform.position = p;
            go.AddComponent<RainbowCounterweightCrossing>().Build();
        }

        private void Build()
        {
            IsComplete = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            int stage = PlayerProgressSave.ShouldRestoreSessionProgress
                ? Mathf.Clamp(PlayerProgressSave.GetFieldQuestStage(RewardId), 0, 6) : 0;
            LeftPosition = IsComplete ? 2 : Mathf.Min(stage & 3, 2);
            RightLoaded = IsComplete || (stage & 4) != 0;
            IsComplete |= stage == 7;
            if (IsComplete) { LeftPosition = 2; RightLoaded = true; }
            visual = RainbowCounterweightVisual.Build(transform);
            left = AddControl(false);
            right = AddControl(true);
            var end = new GameObject("Crossing finish");
            end.transform.SetParent(transform, false);
            end.transform.localPosition = new Vector3(0f, .3f, 7.3f);
            finish = end.transform;
            var trigger = end.AddComponent<SphereCollider>();
            trigger.isTrigger = true; trigger.center = Vector3.up * .7f; trigger.radius = 1.1f;
            end.AddComponent<CounterweightFinish>().Owner = this;
            Refresh();
        }

        private Transform AddControl(bool isRight)
        {
            var go = new GameObject(isRight ? "Iron cradle" : "Fiber cradle");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(isRight ? 2.4f : -2.4f, 0f, 0f);
            var collider = go.AddComponent<SphereCollider>();
            collider.isTrigger = true;
            collider.center = Vector3.up * .7f;
            collider.radius = .8f;
            var control = go.AddComponent<CounterweightCradle>();
            control.Owner = this; control.Right = isRight;
            return go.transform;
        }

        public bool LoadFiber()
        {
            if (IsComplete || !HasMaterial(RainbowMaterialWorkshop.Fiber, "Ribbon Fiber")) return false;
            LeftPosition = (LeftPosition + 1) % 3;
            Changed();
            return true;
        }

        public bool LoadIron()
        {
            if (IsComplete || !HasMaterial(RainbowMaterialWorkshop.Iron, "Iron")) return false;
            RightLoaded = !RightLoaded;
            Changed();
            return true;
        }

        private static bool HasMaterial(string id, string title)
        {
            var session = FindAnyObjectByType<LevelSession>();
            if (session != null && session.HasCollectible(id)) return true;
            GameplayFeedback.Toast("Gather " + title + " before loading this cradle.");
            return false;
        }

        private void Changed()
        {
            PlayerProgressSave.SetFieldQuestStage(RewardId, LeftPosition | (RightLoaded ? 4 : 0));
            GameplayFeedback.Toast(IsBalanced ? "Balanced! Walk across the bridge." : Instruction);
            Refresh();
        }

        public bool TryFinish(Vector3 position)
        {
            if (IsComplete || !IsBalanced || finish == null) return false;
            var delta = position - finish.position;
            if (new Vector2(delta.x, delta.z).sqrMagnitude > 1.6f * 1.6f || Mathf.Abs(delta.y) > 2.5f) return false;
            IsComplete = true;
            PlayerProgressSave.SetFieldQuestStage(RewardId, 7);
            ProgressSaveBridge.Ensure();
            SecretWonderRegistry.Ensure().TryClaim(RewardId);
            GameplayFeedback.Toast("Crossing complete! The longer arm balances the heavier load.");
            Refresh();
            return true;
        }

        private void Refresh() => visual?.UpdateState(LeftPosition, RightLoaded, IsBalanced);
    }

    public sealed class CounterweightCradle : Interactable
    {
        public RainbowCounterweightCrossing Owner;
        public bool Right;
        public override string DisplayPrompt => Right
            ? (Owner != null && Owner.RightLoaded ? "Unload Iron" : "Load Iron")
            : (Owner != null && Owner.LeftPosition > 0 ? "Slide Fiber cradle" : "Load Fiber");
        protected override void HandleInteract(GameObject interactor)
        {
            if (Owner == null) return;
            if (Right) Owner.LoadIron(); else Owner.LoadFiber();
        }
    }

    public sealed class CounterweightFinish : MonoBehaviour
    {
        public RainbowCounterweightCrossing Owner;
        private void OnTriggerEnter(Collider other)
        {
            var motor = other.GetComponentInParent<SplatMotor>();
            if (motor != null && Owner != null) Owner.TryFinish(motor.transform.position);
        }
    }
}
