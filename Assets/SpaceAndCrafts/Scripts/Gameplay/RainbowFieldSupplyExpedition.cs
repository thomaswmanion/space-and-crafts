using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Assemble a field supply kit and deliver it to three independent regional depots.</summary>
    public sealed class RainbowFieldSupplyExpedition : MonoBehaviour
    {
        public const string RewardId = "rainbow_field_supply";
        public const string Title = "Field Supply Expedition";
        private readonly Vector3[] positions = new Vector3[4];
        private readonly RainbowFieldSupplySite[] sites = new RainbowFieldSupplySite[4];
        private readonly RainbowFieldSupplyVisual[] visuals = new RainbowFieldSupplyVisual[4];
        public int DeliveredMask { get; private set; }
        public bool HasKit { get; private set; }
        public bool IsComplete { get; private set; }
        public int Stage => IsComplete ? 9 : HasKit ? DeliveredMask + 1 : 0;
        public Vector3 SitePosition(int index) => positions[Mathf.Clamp(index + 1, 0, 3)];
        public Interactable Site(int index) => index >= -1 && index < 3 ? sites[index + 1] : null;
        private InventoryComponent inventory;
        private RainbowMaterialWorkshop workshop;
        private RainbowFieldDeposits deposits;
        private SplatMotor player;
        private RainbowFieldSupplyParcel parcel;
        private float nextParcelLookup;
        public string Instruction => IsComplete ? "Supply expedition complete" : !HasKit
            ? "Gather Ribbon Fiber and Prism Resin, then assemble a supply kit at the hub"
            : DeliveredMask == 7 ? "Return to the hub to report the deliveries"
            : "Deliver the kit to the remaining regional depots";
        public Vector3 TargetPosition
        {
            get
            {
                if (IsComplete || DeliveredMask == 7) return positions[0];
                if (player == null) player = FindAnyObjectByType<SplatMotor>();
                if (!HasKit)
                {
                    if (inventory == null) inventory = FindAnyObjectByType<InventoryComponent>();
                    if (workshop == null) workshop = FindAnyObjectByType<RainbowMaterialWorkshop>();
                    if (deposits == null) deposits = FindAnyObjectByType<RainbowFieldDeposits>();
                    if (inventory != null && workshop != null)
                    {
                        string missing = !inventory.Has(RainbowMaterialWorkshop.Fiber) ? RainbowMaterialWorkshop.Fiber
                            : !inventory.Has(RainbowMaterialWorkshop.Resin) ? RainbowMaterialWorkshop.Resin : null;
                        if (missing != null)
                        {
                            Vector3 origin = player != null ? player.transform.position : positions[0];
                            Vector3 nearest = default;
                            float materialDistance = float.PositiveInfinity;
                            for (int i = 0; i < workshop.MaterialNodeCount; i++)
                            {
                                var node = workshop.MaterialNode(i);
                                if (node.MaterialId != missing || node.Collected) continue;
                                float d = (node.transform.position - origin).sqrMagnitude;
                                if (d < materialDistance) { materialDistance = d; nearest = node.transform.position; }
                            }
                            if (deposits != null && deposits.TryNearest(missing, origin, out var field)
                                && (field - origin).sqrMagnitude < materialDistance)
                            { nearest = field; materialDistance = (field - origin).sqrMagnitude; }
                            if (!float.IsPositiveInfinity(materialDistance)) return nearest;
                        }
                    }
                    return positions[0];
                }
                int best = -1; float distance = float.PositiveInfinity;
                for (int i = 0; i < 3; i++)
                {
                    if ((DeliveredMask & (1 << i)) != 0) continue;
                    float d = player == null ? i : (player.transform.position - positions[i + 1]).sqrMagnitude;
                    if (d < distance) { distance = d; best = i; }
                }
                return positions[best + 1];
            }
        }

        public static RainbowFieldSupplyExpedition Create(Transform parent)
        {
            if (parent == null) return null;
            var existing = parent.Find("RainbowFieldSupplyExpedition");
            if (existing != null) return existing.GetComponent<RainbowFieldSupplyExpedition>();
            var points = new Vector3[4];
            points[0] = new Vector3(-5f, 0f, 9f);
            for (int i = 0; i < 3; i++)
                points[i + 1] = RainbowExpanseLandmarks.RegionCenter(i + 1) + new Vector3(17f, 0f, -11f);
            for (int i = 0; i < points.Length; i++)
            {
                bool found = false;
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    var sample = points[i] + new Vector3(Mathf.Cos(attempt * 0.523599f), 0f,
                        Mathf.Sin(attempt * 0.523599f)) * (attempt * 1.5f);
                    if (!Physics.Raycast(sample + Vector3.up * 35f, Vector3.down, out var hit, 80f,
                            SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                        || hit.normal.y < .78f) continue;
                    if (Physics.CheckSphere(hit.point + Vector3.up * 1.2f, .75f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    points[i] = hit.point; found = true; break;
                }
                if (!found) return null;
            }
            var root = new GameObject("RainbowFieldSupplyExpedition");
            root.transform.SetParent(parent, true);
            var owner = root.AddComponent<RainbowFieldSupplyExpedition>();
            owner.Build(points);
            return owner;
        }

        private void Build(Vector3[] points)
        {
            DeliveredMask = PlayerProgressSave.ShouldRestoreSessionProgress
                ? Mathf.Clamp(PlayerProgressSave.GetFieldQuestStage(RewardId), 0, 7) : 0;
            HasKit = PlayerProgressSave.ShouldRestoreSessionProgress
                && PlayerProgressSave.GetFieldDialAngle(RewardId) != 0;
            IsComplete = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            if (IsComplete) { HasKit = true; DeliveredMask = 7; }
            for (int i = 0; i < 4; i++)
            {
                positions[i] = points[i];
                var site = new GameObject(i == 0 ? "Supply assembly hub" : "Regional supply depot " + i);
                site.transform.SetParent(transform, true);
                site.transform.position = points[i];
                sites[i] = site.AddComponent<RainbowFieldSupplySite>();
                sites[i].Configure(this, i - 1);
                var collider = site.AddComponent<SphereCollider>();
                collider.center = Vector3.up * .9f; collider.radius = .85f; collider.isTrigger = true;
                visuals[i] = RainbowFieldSupplyVisual.Create(site.transform, i - 1);
            }
            Refresh();
        }

        private void Update()
        {
            if (!HasKit || IsComplete || DeliveredMask == 7)
            {
                if (parcel != null) Destroy(parcel.gameObject);
                return;
            }
            if (parcel != null || Time.time < nextParcelLookup) return;
            nextParcelLookup = Time.time + 1f;
            if (player == null) player = FindAnyObjectByType<SplatMotor>();
            if (player == null) return;
            parcel = RainbowFieldSupplyParcel.Create(player.transform);
            if (parcel != null) parcel.SetDelivered(DeliveredMask);
        }

        private void OnDestroy()
        {
            if (parcel != null) Destroy(parcel.gameObject);
        }

        private void Refresh()
        {
            if (parcel != null) parcel.SetDelivered(DeliveredMask);
            for (int i = 0; i < 4; i++)
                if (visuals[i] != null) visuals[i].SetState(HasKit, i == 0 ? IsComplete : (DeliveredMask & (1 << (i - 1))) != 0);
        }
        public bool Assemble()
        {
            if (HasKit || IsComplete) return false;
            var inventory = FindAnyObjectByType<InventoryComponent>();
            if (inventory == null || !inventory.Has(RainbowMaterialWorkshop.Fiber) || !inventory.Has(RainbowMaterialWorkshop.Resin))
            {
                GameplayFeedback.Toast("Gather Ribbon Fiber and Prism Resin to assemble the supply kit.");
                return false;
            }
            HasKit = true;
            PlayerProgressSave.RecordFieldDial(RewardId, 0, 1);
            Refresh();
            GameplayFeedback.Toast("Supply kit assembled! Visit the three regional depots in any order.");
            return true;
        }
        public bool Deliver(int index)
        {
            if (!HasKit || IsComplete || index < 0 || index >= 3 || (DeliveredMask & (1 << index)) != 0) return false;
            DeliveredMask |= 1 << index;
            PlayerProgressSave.RecordFieldDial(RewardId, DeliveredMask, 1);
            Refresh();
            GameplayFeedback.Toast(DeliveredMask == 7 ? "All depots supplied. Report back at the hub." : "Supply delivered to the depot.");
            return true;
        }
        public bool ReturnKit()
        {
            if (!HasKit || IsComplete || DeliveredMask != 7) return false;
            IsComplete = true;
            ProgressSaveBridge.Ensure();
            SecretWonderRegistry.Ensure().TryClaim(RewardId);
            Refresh();
            GameplayFeedback.Toast("Field supply expedition complete!");
            return true;
        }
        public string Prompt(int index)
        {
            if (index == -1) return IsComplete ? Title : !HasKit ? "Assemble supply kit" :
                DeliveredMask == 7 ? "Report supply deliveries" : "Supply expedition hub";
            return (DeliveredMask & (1 << index)) != 0 ? "Depot supplied" : "Deliver supply kit";
        }
        public void Use(int index)
        {
            if (index == -1) { if (!HasKit) Assemble(); else if (!ReturnKit()) GameplayFeedback.Toast(Instruction); }
            else if (!Deliver(index)) GameplayFeedback.Toast(Instruction);
        }
    }

    public sealed class RainbowFieldSupplySite : Interactable
    {
        private RainbowFieldSupplyExpedition owner;
        private int index;
        public void Configure(RainbowFieldSupplyExpedition expedition, int siteIndex) { owner = expedition; index = siteIndex; }
        public override string DisplayPrompt => owner != null ? owner.Prompt(index) : "Supply depot";
        protected override void HandleInteract(GameObject interactor) { if (owner != null) owner.Use(index); }
    }
}
