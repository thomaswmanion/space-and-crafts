using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Guides a tracked courier through material discovery and field placement.</summary>
    public static class RainbowCourierGuide
    {
        private static readonly string[] Materials = {
            RainbowMaterialWorkshop.Fiber, RainbowMaterialWorkshop.Petal,
            RainbowMaterialWorkshop.Resin, RainbowMaterialWorkshop.Coil
        };
        private static readonly string[] Names = { "Ribbon Fiber", "Wind Petal", "Prism Resin", "Spring Coil" };
        private static InventoryComponent inventory;
        private static LevelSession session;
        private static RainbowMaterialWorkshop workshop;
        private static RainbowFieldDeposits deposits;

        public static Vector3 Resolve(RainbowLostCourier courier, Vector3 origin, out string instruction)
        {
            instruction = courier != null ? courier.Instruction : "";
            if (courier == null) return origin;
            if (courier.Stage == 2)
            {
                if (Vector3.Distance(origin, courier.CourierPosition) > 7f
                    && Vector3.Distance(courier.CourierPosition, courier.DepotPosition) > 3f)
                {
                    instruction = "Return to the courier and lead it toward the depot";
                    return courier.CourierPosition;
                }
                return courier.DepotPosition;
            }
            if (courier.Stage != 1) return courier.TargetPosition;
            if (inventory == null) inventory = Object.FindAnyObjectByType<InventoryComponent>();
            if (session == null) session = Object.FindAnyObjectByType<LevelSession>();
            if (workshop == null) workshop = Object.FindAnyObjectByType<RainbowMaterialWorkshop>();
            if (deposits == null) deposits = Object.FindAnyObjectByType<RainbowFieldDeposits>();
            if (session != null && (session.HasInvention("rainbow_windcloth_lift")
                || session.HasInvention("rainbow_spring_span")))
            {
                instruction = "Place your Windcloth Lift or Spring Span beside the courier, then fit it";
                return courier.CourierPosition;
            }
            if (inventory == null) return courier.CourierPosition;
            // Prefer the pair with fewer missing samples, then the nearer available sample.
            int bestMissing = int.MaxValue;
            float bestDistance = float.PositiveInfinity;
            Vector3 bestTarget = courier.CourierPosition;
            string bestInstruction = instruction;
            for (int pair = 0; pair < 2; pair++)
            {
                int missing = 0;
                float distance = float.PositiveInfinity;
                int nearest = -1;
                Vector3 target = courier.CourierPosition;
                for (int j = 0; j < 2; j++)
                {
                    int index = pair * 2 + j;
                    if (inventory.Has(Materials[index])) continue;
                    missing++;
                    if (!TryMaterial(Materials[index], origin, out var point)) continue;
                    float d = (point - origin).sqrMagnitude;
                    if (d < distance) { distance = d; nearest = index; target = point; }
                }
                if (missing > bestMissing || missing == bestMissing && distance >= bestDistance) continue;
                bestMissing = missing; bestDistance = distance; bestTarget = target;
                bestInstruction = missing == 0
                    ? "Open Field Crafting, assemble " + (pair == 0 ? "Windcloth Lift" : "Spring Span") + ", then place it beside the courier"
                    : nearest >= 0 ? "Gather " + Names[nearest] + " for a courier repair"
                    : "Find " + Names[pair * 2] + " and " + Names[pair * 2 + 1] + " to craft a repair";
            }
            instruction = bestInstruction;
            return bestTarget;
        }

        private static bool TryMaterial(string id, Vector3 origin, out Vector3 target)
        {
            target = default;
            float distance = float.PositiveInfinity;
            if (workshop != null)
                for (int i = 0; i < workshop.MaterialNodeCount; i++)
                {
                    var node = workshop.MaterialNode(i);
                    if (node == null || node.Collected || node.MaterialId != id) continue;
                    float d = (node.transform.position - origin).sqrMagnitude;
                    if (d < distance) { distance = d; target = node.transform.position; }
                }
            if (deposits != null && deposits.TryNearest(id, origin, out var field))
            {
                float d = (field - origin).sqrMagnitude;
                if (d < distance) { distance = d; target = field; }
            }
            return !float.IsPositiveInfinity(distance);
        }
    }
}
