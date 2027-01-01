using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Optional field observations across the six Rainbow regions.</summary>
    public sealed class RainbowCraftWildlife : MonoBehaviour
    {
        public const int Count = 6;
        private static readonly string[] Names = {
            "Ribbon Glider", "Spool Beetle", "Lantern Moth",
            "Ribbon Glider", "Lantern Moth", "Spool Beetle"
        };
        private static readonly Vector2[] Offsets = {
            new(21, -14), new(-28, 15), new(26, 18),
            new(-24, -19), new(27, 17), new(-24, 18)
        };
        private readonly CraftWildlifeSubject[] subjects = new CraftWildlifeSubject[Count];
        private readonly bool[] recorded = new bool[Count];
        public static string Name(int index) => index >= 0 && index < Count ? Names[index] : "";
        public static string ClaimId(int index) => "rainbow_craft_wildlife_" + index;
        public CraftWildlifeSubject Subject(int index) => index >= 0 && index < Count ? subjects[index] : null;
        public Vector3 Target(int index) => Subject(index) != null ? Subject(index).transform.position + Vector3.up : Vector3.zero;
        public bool IsRecorded(int index) => index >= 0 && index < Count && recorded[index];
        public bool IsRevealed(int index) => Subject(index) != null && Subject(index).Revealed;
        public int Progress
        {
            get { int n = 0; for (int i = 0; i < Count; i++) if (recorded[i]) n++; return n; }
        }
        public string Status(int index) => IsRecorded(index) ? "Recorded · " + (index % 3 == 0
            ? "Wide folds support gliding" : index % 3 == 1
            ? "A spool turns around its axle" : "Hinged wings pivot at the body")
            : IsRevealed(index) ? "Interact nearby to record" : "Spray with water to reveal";
        internal bool Record(int index)
        {
            if (index < 0 || index >= Count || recorded[index]) return false;
            var registry = SecretWonderRegistry.Ensure();
            ProgressSaveBridge.Ensure();
            if (!registry.TryClaim(ClaimId(index))) return false;
            recorded[index] = true;
            return true;
        }
        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find(nameof(RainbowCraftWildlife)) != null) return;
            var root = new GameObject(nameof(RainbowCraftWildlife));
            root.transform.SetParent(parent, true);
            root.AddComponent<RainbowCraftWildlife>().Build();
        }
        private void Build()
        {
            var registry = SecretWonderRegistry.Ensure();
            for (int i = 0; i < Count; i++)
            {
                recorded[i] = registry.RestoreSavedClaim(ClaimId(i)) || registry.HasClaimed(ClaimId(i));
                var center = RainbowExpanseLandmarks.RegionCenter(i);
                bool found = false;
                Vector3 ground = default;
                for (int attempt = 0; attempt < 16; attempt++)
                {
                    var offset = Offsets[i];
                    float a = attempt * Mathf.PI / 8f;
                    var sample = center + new Vector3(offset.x + Mathf.Cos(a) * attempt * 1.4f,
                        0, offset.y + Mathf.Sin(a) * attempt * 1.4f);
                    sample.y = RainbowExpanseTerrain.HeightAt(sample.x, sample.z);
                    if (!Physics.Raycast(sample + Vector3.up * 35f, Vector3.down, out var hit, 80f,
                        SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore) || hit.normal.y < .8f) continue;
                    if (Physics.CheckSphere(hit.point + Vector3.up * 1.2f, 1.1f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    ground = hit.point; found = true; break;
                }
                if (!found) continue;
                var go = new GameObject(Name(i) + " habitat");
                go.transform.SetParent(transform, true);
                go.transform.position = ground;
                subjects[i] = go.AddComponent<CraftWildlifeSubject>();
                subjects[i].Setup(this, i, recorded[i]);
            }
        }
    }

    public sealed class CraftWildlifeSubject : Interactable, IWaterReactiveCraft
    {
        private RainbowCraftWildlife owner;
        private CraftWildlifeVisual visual;
        private Vector3 home;
        private float phase;
        private float nextGround;
        public int Index { get; private set; }
        public bool Revealed { get; private set; }
        public override bool CanInteract => base.CanInteract && Revealed && !owner.IsRecorded(Index);
        public override string DisplayPrompt => owner.IsRecorded(Index) ? "Field observation recorded"
            : Revealed ? "Record " + RainbowCraftWildlife.Name(Index) : "Spray to reveal";
        public void Setup(RainbowCraftWildlife host, int index, bool recorded)
        {
            owner = host; Index = index; home = transform.position; phase = index * 1.7f;
            Revealed = recorded;
            var hit = gameObject.AddComponent<SphereCollider>();
            hit.isTrigger = true; hit.center = Vector3.up * 1.1f; hit.radius = 1.05f;
            visual = CraftWildlifeVisual.Create(transform, index % 3);
            visual.transform.localPosition = Vector3.up * 1.1f;
        }
        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
        {
            if (owner == null) return false;
            bool newlyRevealed = !Revealed;
            Revealed = true;
            if (visual != null) visual.Respond();
            if (newlyRevealed) GameplayFeedback.Toast(RainbowCraftWildlife.Name(Index) + " revealed · approach to record.");
            return true;
        }
        protected override void HandleInteract(GameObject interactor)
        {
            if (owner == null || !Revealed || interactor == null
                || Vector3.Distance(interactor.transform.position, transform.position) > 5f) return;
            if (owner.Record(Index)) GameplayFeedback.Toast(RainbowCraftWildlife.Name(Index) + " recorded.");
        }
        private void Update()
        {
            if (owner == null) return;
            float t = Time.time * .17f + phase;
            Vector3 p = home + new Vector3(Mathf.Sin(t) * 1.2f, 0, Mathf.Cos(t) * .8f);
            if (Time.time >= nextGround)
            {
                nextGround = Time.time + .5f;
                if (Physics.Raycast(p + Vector3.up * 8f, Vector3.down, out var hit, 16f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore) && hit.normal.y > .75f)
                    home.y = hit.point.y;
            }
            p.y = home.y;
            transform.position = p;
            if (visual != null)
            {
                var heading = new Vector3(Mathf.Cos(t) * 1.2f, 0f, -Mathf.Sin(t) * .8f);
                if (heading.sqrMagnitude > .001f)
                    visual.transform.rotation = Quaternion.Slerp(visual.transform.rotation,
                        Quaternion.LookRotation(heading), 1f - Mathf.Exp(-4f * Time.deltaTime));
            }
        }
    }
}
