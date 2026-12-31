using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Reusable field sockets for the carried Spring Span blueprint.</summary>
    public sealed class RainbowPortableSpanSites : MonoBehaviour
    {
        public const string Blueprint = "rainbow_spring_span";
        private readonly System.Collections.Generic.List<SpanSocket> sites = new();
        private Material surface;
        private void OnDestroy() { if (surface != null) Destroy(surface); }
        public int SiteCount => sites.Count;
        public Vector3 Target(int index) => sites[index].transform.position;
        public bool IsActivated(int index) => sites[index].Activated;
        public string SiteClaimId(int index) => sites[index].ClaimId;
        public string SiteName(int index) => RainbowExpanseLandmarks.RegionName(sites[index].Region);

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowPortableSpanSites") != null) return;
            var root = new GameObject("RainbowPortableSpanSites");
            root.transform.SetParent(parent, true);
            root.AddComponent<RainbowPortableSpanSites>().Build();
        }

        private static bool Ground(Vector3 at, out Vector3 point)
        {
            if (Physics.Raycast(at + Vector3.up * 35f, Vector3.down, out var hit, 80f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                && hit.normal.y > .78f)
            {
                point = hit.point;
                return true;
            }
            point = default;
            return false;
        }

        private void Build()
        {
            surface = RuntimeSurfaceMaterials.CreateOpaque("Field span pigments", Color.white);
            for (int region = 1; region < RainbowExpanseLandmarks.RegionCount; region++)
            {
                var center = RainbowExpanseLandmarks.RegionCenter(region);
                Vector3 bestA = default, bestB = default;
                float bestScore = float.MinValue;
                for (int n = 0; n < 24; n++)
                {
                    float angle = n * Mathf.PI / 12f;
                    var mid = center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * 32f;
                    var dir = new Vector3(-Mathf.Sin(angle), 0, Mathf.Cos(angle));
                    if (!Ground(mid, out var m) || !Ground(mid - dir * 3.5f, out var a)
                        || !Ground(mid + dir * 3.5f, out var b)) continue;
                    if (Mathf.Abs(a.y - b.y) > 1.4f) continue;
                    if (Physics.CheckSphere(m + Vector3.up * 1.5f, .7f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    float score = (a.y + b.y) * .5f - m.y - Mathf.Abs(a.y - b.y) * .25f;
                    if (score <= bestScore) continue;
                    bestScore = score; bestA = a; bestB = b;
                }
                if (bestScore == float.MinValue) continue;
                var go = new GameObject(RainbowExpanseLandmarks.RegionName(region) + " Span Socket");
                go.transform.SetParent(transform, true);
                go.transform.position = (bestA + bestB) * .5f;
                go.AddComponent<SpanSocket>().Setup(region, bestA + Vector3.up * .07f,
                    bestB + Vector3.up * .07f, surface);
                sites.Add(go.GetComponent<SpanSocket>());
            }
        }

        private sealed class SpanSocket : Interactable
        {
            private int region;
            private Vector3 a, b;
            private Material surface;
            private CraftBridgeContraption bridge;
            private LevelSession session;
            private string Id => "rainbow_field_span_socket_" + region;
            public string ClaimId => Id;
            private bool Unlocked
            {
                get
                {
                    if (session == null) session = FindAnyObjectByType<LevelSession>();
                    return session != null && session.HasInvention(Blueprint);
                }
            }
            public bool Activated => bridge != null;
            public int Region => region;
            public override bool CanInteract => base.CanInteract && !Activated;
            public override string DisplayPrompt => Activated ? "Spring Span deployed"
                : Unlocked ? "Deploy Spring Span" : "Spring Span socket · craft the blueprint at the field workshop";
            public void Setup(int index, Vector3 start, Vector3 end, Material material)
            {
                region = index; a = start; b = end; surface = material;
                var trigger = gameObject.AddComponent<SphereCollider>();
                trigger.isTrigger = true; trigger.radius = 1.5f; trigger.center = Vector3.up * .7f;
                Piece(a); Piece(b);
                if (SecretWonderRegistry.Ensure().RestoreSavedClaim(Id)) Deploy(true);
            }
            private void Piece(Vector3 at)
            {
                var peg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                peg.name = "Span socket";
                peg.transform.SetParent(transform, true);
                peg.transform.position = at + Vector3.up * .09f;
                peg.transform.localScale = new Vector3(.55f,.09f,.55f);
                peg.GetComponent<Collider>().enabled = false;
                var renderer = peg.GetComponent<Renderer>();
                if (surface != null) renderer.sharedMaterial = surface;
                var tint = new MaterialPropertyBlock();
                tint.SetColor("_BaseColor", new Color(.95f,.61f,.20f));
                tint.SetColor("_Color", new Color(.95f,.61f,.20f));
                renderer.SetPropertyBlock(tint);
            }
            protected override void HandleInteract(GameObject interactor)
            {
                if (Activated) return;
                if (!Unlocked) { GameplayFeedback.Toast("Craft Spring Span at the field workshop first."); return; }
                if (Deploy(false))
                {
                    ProgressSaveBridge.Ensure();
                    SecretWonderRegistry.Ensure().TryClaim(Id);
                }
            }
            private bool Deploy(bool immediate)
            {
                if (bridge != null) return false;
                var root = new GameObject("Field Spring Span");
                root.SetActive(false);
                root.transform.SetParent(transform, true);
                bridge = root.AddComponent<CraftBridgeContraption>();
                bridge.SetInventionId(Id);
                if (!bridge.ConfigureSpan(a, b))
                {
                    Destroy(root); bridge = null; return false;
                }
                root.SetActive(true);
                bridge.SetInventionId(Blueprint);
                bridge.Deploy(immediate);
                if (!immediate) GameplayFeedback.Toast("Spring Span deployed · cross the deck.");
                return true;
            }
        }
    }
}
