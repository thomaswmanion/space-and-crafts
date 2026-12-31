using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>A washed-up courier follows the player across safe land to its depot.</summary>
    public sealed class RainbowLostCourier : MonoBehaviour
    {
        public const string RewardId = "rainbow_lost_courier";
        public const string Title = "Lost Courier";
        public int Stage { get; private set; }
        public bool IsComplete => Stage == 3;
        public Vector3 CourierPosition => courier != null ? courier.position : transform.position;
        public Vector3 DepotPosition => depot;
        public Transform TargetTransform => Stage >= 2 ? depotTransform : courier;
        public Vector3 TargetPosition => Stage >= 2 ? depot : CourierPosition;
        public string Instruction => Stage == 0 ? "Inspect the courier, then spray its jammed socket"
            : Stage == 1 ? "Place a Windcloth Lift or Spring Span beside the courier, then interact"
            : Stage == 2 ? "Lead the courier to its depot, then report in"
            : "Courier delivered";
        private Transform courier;
        private SphereCollider escortSweepShape;
        private Transform depotTransform;
        private Vector3 depot;
        private RainbowLostCourierVisual visual;
        private SplatMotor player;
        private float nextRefresh, nextCheckpointAt;
        private Vector3 lastCheckpoint;
        private readonly RaycastHit[] escortHits = new RaycastHit[16];
        private readonly RaycastHit[] groundHits = new RaycastHit[24];
        public bool HasEscortLeader => player != null;
        public float EscortBlockedSeconds => blockedSeconds;
        public string LastEscortRejection { get; private set; } = string.Empty;
        private float blockedSeconds, nextBlockedHint;
        private int preferredTurn = 1;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowLostCourier") != null) return;
            Vector3 center = RainbowExpanseLandmarks.RegionCenter(2) + new Vector3(31f,0f,24f);
            Vector3 start = default, end = default;
            bool found = false;
            for (int i = 0; i < 16 && !found; i++)
            {
                float a = i * .392699f;
                Vector3 candidate = center + new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)) * (i * 2f);
                if (!Ground(candidate, out start) || !Ground(candidate + Vector3.right * 18f, out end)) continue;
                found = true;
                for (int n = 1; n < 9; n++)
                {
                    if (!Ground(Vector3.Lerp(start,end,n/9f), out var p)
                        || Mathf.Abs(p.y - Mathf.Lerp(start.y,end.y,n/9f)) > .8f)
                    { found = false; break; }
                }
            }
            if (!found) return;
            var root = new GameObject("RainbowLostCourier");
            root.transform.SetParent(parent,true);
            root.transform.position = start;
            var quest = root.AddComponent<RainbowLostCourier>();
            quest.Initialize(end);
        }

        private static bool Ground(Vector3 p, out Vector3 result)
        {
            result = default;
            if (!Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out var hit, 65f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore) || hit.normal.y < .78f) return false;
            result = hit.point;
            return true;
        }

        private void Initialize(Vector3 destination)
        {
            depot = destination;
            Stage = PlayerProgressSave.ShouldRestoreSessionProgress
                ? Mathf.Clamp(PlayerProgressSave.GetFieldQuestStage(RewardId),0,3) : 0;
            if (SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId)) Stage = 3;
            courier = new GameObject("Courier").transform;
            courier.SetParent(transform, true);
            courier.position = Stage == 3 ? depot : transform.position;
            if (Stage == 2 && PlayerProgressSave.ShouldRestoreSessionProgress
                && PlayerProgressSave.TryGetFieldCheckpoint(RewardId, out var saved)
                && Ground(saved, out var safe) && Mathf.Abs(safe.y - saved.y) < 1f
                && !Physics.CheckSphere(safe + Vector3.up * .65f, .3f, ~0, QueryTriggerInteraction.Ignore))
                courier.position = safe;
            lastCheckpoint = courier.position;
            nextCheckpointAt = Time.time + 3f;
            // A generous interaction area lets Splat inspect the courier from
            // beside it. Water still targets the smaller socket on its own child.
            var interactionRange = courier.gameObject.AddComponent<SphereCollider>();
            interactionRange.center = Vector3.up * .7f;
            interactionRange.radius = 1.8f;
            interactionRange.isTrigger = true;
            // Disabled shape used only for penetration queries at sweep poses.
            escortSweepShape = courier.gameObject.AddComponent<SphereCollider>();
            escortSweepShape.radius = .30f;
            escortSweepShape.enabled = false;
            var socket = new GameObject("Water socket");
            socket.transform.SetParent(courier, false);
            var collider = socket.AddComponent<SphereCollider>();
            collider.center = Vector3.up * .7f;
            collider.radius = .65f;
            collider.isTrigger = true;
            var water = socket.AddComponent<LostCourierWater>();
            water.Owner = this;
            var interact = courier.gameObject.AddComponent<LostCourierInteract>();
            interact.Owner = this;
            visual = RainbowLostCourierVisual.Attach(courier);
            var station = new GameObject("Courier depot");
            depotTransform = station.transform;
            station.transform.SetParent(transform,true);
            station.transform.position = depot;
            var trigger = station.AddComponent<SphereCollider>();
            trigger.isTrigger = true; trigger.radius = 1.5f; trigger.center = Vector3.up;
            station.AddComponent<LostCourierDepot>().Owner = this;
            var sign = new GameObject("Depot sign");
            sign.transform.SetParent(station.transform,false);
            sign.transform.localPosition = Vector3.up * 2f;
            var label = sign.AddComponent<TextMesh>();
            label.text = "COURIER DEPOT";
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 48; label.characterSize = .025f;
            label.color = new Color(1f,.83f,.35f);
            sign.AddComponent<TrialLabelFacing>();
            Refresh();
        }

        private void Refresh() => visual?.SetState(Stage, depot);
        private void Save()
        {
            PlayerProgressSave.RecordFieldQuestStage(RewardId, Stage);
            Refresh();
        }

        private void FrameCourier()
        {
            var rig = FindAnyObjectByType<PlatformingCameraRig>();
            if (rig != null) rig.GuideLookAtTarget(CourierPosition + Vector3.up * .7f, 5f);
        }

        public void Inspect()
        {
            FrameCourier();
            GameplayFeedback.Toast("Spray the courier's jammed socket with water.");
        }

        public bool RepairWater()
        {
            if (Stage != 0) return false;
            Stage = 1; Save();
            GameplayFeedback.Toast("Courier cleaned! Place a Windcloth Lift or Spring Span nearby, then fit it.");
            return true;
        }

        // A field invention must be physically placed beside the courier. The
        // placement stays usable for further experiments and can be relocated.
        public static bool IsSuitableRepairPlacement(string id, Vector3 position, Vector3 courierPosition)
        {
            if (id != "rainbow_windcloth_lift" && id != "rainbow_spring_span") return false;
            Vector3 delta = position - courierPosition;
            return Mathf.Abs(delta.y) <= 2f && Vector3.ProjectOnPlane(delta, Vector3.up).sqrMagnitude <= 25f;
        }

        public bool HasNearbyRepairPlacement()
        {
            var kit = FindAnyObjectByType<RainbowPortableCraftKit>();
            if (kit == null) return false;
            for (int i = 0; i < kit.ManagedCount; i++)
                if (IsSuitableRepairPlacement(kit.PlacementIdAt(i), kit.PlacementPositionAt(i), CourierPosition))
                    return true;
            return false;
        }

        public bool StartEscort(GameObject leader = null)
        {
            if (Stage != 1) return false;
            if (!HasNearbyRepairPlacement())
            {
                FrameCourier();
                GameplayFeedback.Toast("Place a Windcloth Lift or Spring Span within 5 m, then fit it here.");
                return false;
            }
            if (leader != null) player = leader.GetComponentInParent<SplatMotor>();
            if (player == null) player = FindAnyObjectByType<SplatMotor>();
            Stage = 2; Save();
            GameplayFeedback.Toast("Courier repaired! Walk toward the depot.");
            return true;
        }

        private bool TryEscortGround(Vector3 point, float height, out Vector3 floor)
        {
            floor = default;
            int count = Physics.RaycastNonAlloc(point + Vector3.up * 30f, Vector3.down, groundHits, 65f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore);
            const float maxStep = .3f;
            float highest = float.NegativeInfinity;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var hit = groundHits[i];
                if (hit.collider == null || hit.normal.y < .78f) continue;
                var t = hit.collider.transform;
                if (t == transform || t.IsChildOf(transform)
                    || player != null && (t == player.transform || t.IsChildOf(player.transform))) continue;
                // Prefer the highest supported surface within a walkable step.
                // Choosing the closest height traps the courier beneath a
                // slightly raised plank when terrain overlaps its deck.
                if (hit.point.y < height - maxStep || hit.point.y > height + maxStep
                    || hit.point.y <= highest) continue;
                highest = hit.point.y;
                floor = hit.point;
                found = true;
            }
            return found;
        }

        private bool CanLeaveInitialOverlap(RaycastHit contact, Vector3 center, Vector3 nextCenter)
        {
            // SphereCast reports an arbitrary normal for an initial overlap.
            // Compare actual penetration at both poses so the courier can slide
            // out of a deck edge without walking deeper into an obstacle.
            if (contact.distance > .03f || escortSweepShape == null || contact.collider == null)
                return false;
            var obstacle = contact.collider;
            var pose = obstacle.transform;
            if (!Physics.ComputePenetration(escortSweepShape, center, Quaternion.identity,
                obstacle, pose.position, pose.rotation, out _, out float currentDepth))
                return false;
            if (!Physics.ComputePenetration(escortSweepShape, nextCenter, Quaternion.identity,
                obstacle, pose.position, pose.rotation, out _, out float nextDepth))
                return true;
            return nextDepth <= currentDepth + .0001f;
        }

        public void TickEscort(Vector3 playerPosition, float dt)
        {
            if (Stage != 2 || courier == null || dt <= 0f) return;
            Vector3 p = courier.position;
            float playerDistance = Vector3.Distance(p, playerPosition);
            if (playerDistance > 25f || (playerDistance < 2f && Vector3.Distance(playerPosition,depot) > 3f)) return;
            // Follow the player around obstacles; once they reach the depot,
            // finish the last few metres toward the station itself.
            Vector3 guide = Vector3.Distance(playerPosition, depot) < 3f ? depot : playerPosition;
            Vector3 direction = Vector3.ProjectOnPlane(guide - p,Vector3.up);
            if (direction.sqrMagnitude < .25f) return;
            float step = 3.2f * Mathf.Min(dt,.1f);
            Vector3 forward = direction.normalized;
            // Try the direct route first, then steer around small obstacles on
            // supported ground. Keep the same side until the obstacle is clear.
            for (int attempt = 0; attempt < 9; attempt++)
            {
                float turn = attempt == 0 ? 0f : (attempt == 1 ? 42f : attempt == 2 ? -42f
                    : attempt == 3 ? 75f : attempt == 4 ? -75f : attempt == 5 ? 105f
                    : attempt == 6 ? -105f : attempt == 7 ? 140f : -140f) * preferredTurn;
                Vector3 heading = Quaternion.AngleAxis(turn, Vector3.up) * forward;
                Vector3 next = p + heading * Mathf.Min(step, direction.magnitude);
                if (!TryEscortGround(next, p.y, out var floor))
                {
                    LastEscortRejection = "No supported ground near current height";
                    continue;
                }
                // Sweep only the displacement we will actually make. A longer
                // lookahead can reject every heading beside a wide, low deck
                // even though the next step is clear.
                float travel = Mathf.Min(step, direction.magnitude);
                int count = Physics.SphereCastNonAlloc(p + Vector3.up * .6f, .30f, heading,
                    escortHits, travel + .005f, ~0, QueryTriggerInteraction.Ignore);
                bool blocked = count == escortHits.Length;
                for (int i = 0; i < count && !blocked; i++)
                {
                    var contact = escortHits[i];
                    var hit = contact.collider != null ? contact.collider.transform : null;
                    if (hit == null || hit == transform || hit.IsChildOf(transform)
                        || (player != null && (hit == player.transform || hit.IsChildOf(player.transform)))) continue;
                    // A sweep can graze the supporting terrain on a shallow slope.
                    // It is safe to traverse its upward-facing surface when the
                    // independently sampled destination also has support.
                    if (contact.normal.y >= .78f && contact.point.y <= p.y + .3f) continue;
                    // The sweep radius meets a plank edge before the feet
                    // reach its top. Permit a low step only when a downward
                    // ray confirms a walkable top at this contact. The next
                    // ground sample still has to provide independent support.
                    Vector3 topOrigin = contact.point + heading * .04f + Vector3.up * .5f;
                    if (contact.collider.Raycast(new Ray(topOrigin, Vector3.down), out var topHit, 1f)
                        && topHit.normal.y >= .78f && topHit.point.y <= p.y + .3f
                        && topHit.point.y >= p.y - .3f) continue;
                    if (CanLeaveInitialOverlap(contact, p + Vector3.up * .6f,
                        next + Vector3.up * .6f)) continue;
                    if (Vector3.Dot(contact.normal, heading) >= -.001f) continue;
                    LastEscortRejection = hit.name;
                    blocked = true;
                }
                if (count == escortHits.Length) LastEscortRejection = "Escort sweep buffer full";
                if (blocked) continue;
                if (turn != 0f) preferredTurn = turn > 0f ? 1 : -1;
                courier.position = floor;
                courier.rotation = Quaternion.LookRotation(heading,Vector3.up);
                blockedSeconds = 0f;
                LastEscortRejection = string.Empty;
                return;
            }
            blockedSeconds += Mathf.Min(dt,.1f);
            if (blockedSeconds > 2f && Time.time >= nextBlockedHint)
            {
                GameplayFeedback.Toast("Courier is blocked. Lead it around the obstacle.");
                nextBlockedHint = Time.time + 10f;
            }
        }

        // Return to the original supported ground when an escort cannot continue.
        // The player must approach the courier and explicitly request the restart.
        public bool CanRestartEscort => Stage == 2 && blockedSeconds > 3f;

        public bool RestartEscort()
        {
            if (!CanRestartEscort || courier == null || !Ground(transform.position, out var start))
                return false;
            courier.position = start;
            courier.rotation = Quaternion.identity;
            blockedSeconds = 0f;
            preferredTurn = 1;
            PlayerProgressSave.RecordFieldCheckpoint(RewardId, start);
            lastCheckpoint = start;
            nextCheckpointAt = Time.time + 3f;
            GameplayFeedback.Toast("Courier returned to its starting point. Lead it along clear land.");
            return true;
        }

        private void Update()
        {
            if (Stage != 2) return;
            if (player == null && Time.time >= nextRefresh)
            {
                player = FindAnyObjectByType<SplatMotor>();
                nextRefresh = Time.time + 1f;
            }
            if (player != null) TickEscort(player.transform.position, Time.deltaTime);
            // Save only after meaningful travel and at most once per three seconds.
            if (courier != null && Time.time >= nextCheckpointAt
                && (courier.position - lastCheckpoint).sqrMagnitude >= 9f)
            {
                if (PlayerProgressSave.RecordFieldCheckpoint(RewardId, courier.position))
                    lastCheckpoint = courier.position;
                nextCheckpointAt = Time.time + 3f;
            }
        }

        public bool Deliver()
        {
            if (Stage != 2 || Vector3.Distance(CourierPosition, depot) > 3f)
            {
                GameplayFeedback.Toast("Lead the courier closer to the depot first.");
                return false;
            }
            Stage = 3;
            SecretWonderRegistry.Ensure().TryClaim(RewardId);
            Save();
            GameplayFeedback.Toast("Courier delivered! The depot is running again.");
            return true;
        }
    }

    public sealed class LostCourierWater : MonoBehaviour, IWaterReactiveCraft
    {
        public RainbowLostCourier Owner;
        public bool ReceiveWaterShot(Vector3 point, Vector3 direction, float staggerSeconds)
            => Owner != null && Owner.RepairWater();
    }

    public sealed class LostCourierInteract : Interactable
    {
        public RainbowLostCourier Owner;
        public override bool CanInteract => base.CanInteract && Owner != null && (Owner.Stage == 0 || Owner.Stage == 1 || Owner.CanRestartEscort);
        public override string DisplayPrompt => Owner != null && Owner.Stage == 2
            ? "Restart courier escort" : Owner != null && Owner.Stage == 0 ? "Inspect jammed courier" : "Fit courier repair";
        protected override void HandleInteract(GameObject interactor)
        {
            if (Owner == null) return;
            if (Owner.Stage == 0) Owner.Inspect();
            else if (Owner.Stage == 2) Owner.RestartEscort();
            else Owner.StartEscort(interactor);
        }
    }

    public sealed class LostCourierDepot : Interactable
    {
        public RainbowLostCourier Owner;
        public override bool CanInteract => base.CanInteract && Owner != null && Owner.Stage == 2;
        public override string DisplayPrompt => "Report courier delivery";
        protected override void HandleInteract(GameObject interactor) => Owner?.Deliver();
    }
}
