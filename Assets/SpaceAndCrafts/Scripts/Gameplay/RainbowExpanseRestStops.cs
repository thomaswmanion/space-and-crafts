using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Optional safe footing and orientation at the outer-land junctions.</summary>
    public sealed class RainbowExpanseRestStops : MonoBehaviour
    {
        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowExpanseRestStops") != null) return;
            var root = new GameObject("RainbowExpanseRestStops");
            root.transform.SetParent(parent, true);
            root.AddComponent<RainbowExpanseRestStops>().Build();
        }

        private void Build()
        {
            for (int i = 0; i < RainbowExpanseLandmarks.RegionCount; i++)
            {
                var center = RainbowExpanseLandmarks.RegionCenter(i);
                center.z -= 12f;
                if (i == 0) center.x -= 48f; // Keep the first stop outside the busy arrival lane.
                // Landmarks can occupy the nominal point. Search nearby for a
                // walkable patch and a clear respawn position beside the marker.
                if (!TryFindSite(center, out var point)) continue;
                var go = new GameObject(RainbowExpanseLandmarks.RegionName(i) + " rest stop");
                go.transform.SetParent(transform, true);
                go.transform.position = point;
                go.AddComponent<RainbowExpanseRestStop>().Build(i);
            }
        }

        private static bool TryFindSite(Vector3 center, out Vector3 point)
        {
            for (int ring = 0; ring <= 6; ring++)
            {
                int samples = ring == 0 ? 1 : 8;
                for (int i = 0; i < samples; i++)
                {
                    float angle = i * Mathf.PI * 2f / samples;
                    var candidate = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (ring * 8f);
                    if (!TryGround(candidate, out point) || !TryGround(point + Vector3.right * 2f, out _)) continue;
                    bool busy = false;
                    foreach (var nearby in Physics.OverlapSphere(point + Vector3.up * .8f, 5f, ~0,
                        QueryTriggerInteraction.Collide))
                        if (nearby.GetComponentInParent<Interactable>() != null) { busy = true; break; }
                    if (busy) continue;
                    return true;
                }
            }
            point = default;
            return false;
        }

        internal static bool TryGround(Vector3 candidate, out Vector3 point, Transform ignore = null)
        {
            point = default;
            var hit = default(RaycastHit);
            float nearest = float.PositiveInfinity;
            foreach (var sample in Physics.RaycastAll(candidate + Vector3.up * 15f, Vector3.down, 35f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
            {
                if (ignore != null && sample.collider.transform.IsChildOf(ignore)) continue;
                if (sample.distance >= nearest) continue;
                hit = sample; nearest = sample.distance;
            }
            if (hit.collider == null || hit.normal.y < .9f) return false;
            var bottom = hit.point + Vector3.up * .4f;
            foreach (var obstacle in Physics.OverlapCapsule(bottom, bottom + Vector3.up * 1.1f,
                .35f, ~0, QueryTriggerInteraction.Ignore))
                if (obstacle != hit.collider && (ignore == null || !obstacle.transform.IsChildOf(ignore))) return false;
            point = hit.point;
            return true;
        }
    }

    public sealed class RainbowExpanseRestStop : Interactable
    {
        private int region;
        private TextMesh label;
        private Camera view;
        public override string DisplayPrompt => "Rest at " + RainbowExpanseLandmarks.RegionName(region);

        public void Build(int index)
        {
            region = index;
            var trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true; trigger.center = Vector3.up * .8f; trigger.radius = 1.6f;
            Piece(PrimitiveType.Cylinder, Vector3.up*.06f, new Vector3(2.6f,.06f,2.6f), new Color(.56f,.37f,.20f));
            Piece(PrimitiveType.Cylinder, Vector3.up*.68f, new Vector3(.18f,.64f,.18f), new Color(.57f,.34f,.17f));
            Piece(PrimitiveType.Sphere, Vector3.up*1.42f, new Vector3(.48f,.55f,.48f), new Color(.32f,.80f,.72f));
            var text = new GameObject("Rest stop direction").transform;
            text.SetParent(transform, false); text.localPosition = Vector3.up * 2.05f;
            label = text.gameObject.AddComponent<TextMesh>();
            label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center;
            label.fontSize = 48; label.characterSize = .035f;
            label.color = new Color(1f,.85f,.44f);
            label.text = RainbowExpanseLandmarks.RegionName(region) + "\nRest point";
            text.gameObject.AddComponent<ScreenSafeWorldLabel>();
        }

        private void Piece(PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            go.GetComponent<Collider>().enabled = false;
            var r = go.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null) r.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color); block.SetColor("_Color", color);
            r.SetPropertyBlock(block);
        }

        protected override void HandleInteract(GameObject interactor)
        {
            var respawn = interactor != null ? interactor.GetComponentInParent<PlayerRespawn>() : null;
            if (respawn == null) respawn = FindAnyObjectByType<PlayerRespawn>();
            if (respawn == null) return;
            // Spawn beside the marker on verified ground, clear of its trigger.
            var p = transform.position + Vector3.right * 2f;
            if (!RainbowExpanseRestStops.TryGround(p, out var ground, interactor != null ? interactor.transform : null))
            {
                GameplayFeedback.Toast("Rest point unavailable. Try again when the ground is clear.");
                return;
            }
            respawn.SetCheckpoint(ground + Vector3.up * .12f, Quaternion.identity);
            GameplayFeedback.Toast("Rest point set for this visit. " + RainbowExpanseLandmarks.RegionName(region));
        }

        private void LateUpdate()
        {
            if (view == null) view = Camera.main;
            if (view == null || label == null) return;
            label.gameObject.SetActive((view.transform.position - transform.position).sqrMagnitude < 28f*28f);
        }
    }
}
