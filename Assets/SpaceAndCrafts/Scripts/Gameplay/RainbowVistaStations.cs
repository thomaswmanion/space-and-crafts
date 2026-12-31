using SpaceAndCrafts.UI;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Open-land telescopes identify nearby districts from a scenic stopping point.</summary>
    public sealed class RainbowVistaStations : MonoBehaviour
    {
        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find(nameof(RainbowVistaStations)) != null) return;
            var root = new GameObject(nameof(RainbowVistaStations));
            root.transform.SetParent(parent, true);
            // Off the walking lines between the regional centers.
            Add(root.transform, new Vector2(-300, 105), 1, 2);
            Add(root.transform, new Vector2(-740, 25), 3, 4);
            Add(root.transform, new Vector2(-920, 25), 4, 5);
        }

        private static void Add(Transform parent, Vector2 point, int first, int second)
        {
            var origin = new Vector3(point.x, RainbowExpanseTerrain.HeightAt(point.x, point.y) + 20f, point.y);
            if (!Physics.Raycast(origin, Vector3.down, out var hit, 45f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore) || hit.normal.y < .72f) return;
            var go = new GameObject("District telescope");
            go.transform.SetParent(parent, true);
            go.transform.position = hit.point;
            var station = go.AddComponent<RainbowVistaTelescope>();
            station.Initialize(first, second);
        }
    }

    public sealed class RainbowVistaTelescope : Interactable
    {
        private int first, second, selection;
        private Transform barrel;
        private TextMesh viewLabel;
        public int FirstRegion => first;
        public int SecondRegion => second;
        public int SelectedRegion { get; private set; }
        public string DiscoveryId(int region) => "rainbow_vista_" + first + "_" + second + "_" + region;
        public override string DisplayPrompt => "Survey " + RainbowExpanseLandmarks.RegionName(
            selection % 2 == 0 ? first : second) + " · Mark on atlas";

        public void Initialize(int a, int b)
        {
            first = a; second = b;
            var collider = gameObject.AddComponent<SphereCollider>();
            collider.center = Vector3.up * 1.1f;
            collider.radius = .65f;
            var wood = new Color(.48f,.27f,.13f);
            var brass = new Color(.97f,.70f,.25f);
            var glass = new Color(.23f,.78f,.89f);
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .10f, new Vector3(.8f,.10f,.8f), wood);
            for (int i = 0; i < 3; i++)
            {
                float angle = i * Mathf.PI * 2f / 3f;
                Vector3 foot = new Vector3(Mathf.Cos(angle)*.62f,.18f,Mathf.Sin(angle)*.62f);
                Vector3 top = Vector3.up * 1.35f;
                var leg = Piece(transform, PrimitiveType.Cylinder, (foot+top)*.5f,
                    new Vector3(.09f, (top-foot).magnitude*.5f, .09f), wood);
                leg.localRotation = Quaternion.FromToRotation(Vector3.up, top-foot);
            }
            barrel = new GameObject("Aiming telescope").transform;
            barrel.SetParent(transform, false);
            barrel.localPosition = Vector3.up * 1.48f;
            Piece(barrel, PrimitiveType.Cylinder, Vector3.zero, new Vector3(.27f,.64f,.27f), brass)
                .localRotation = Quaternion.Euler(90,0,0);
            Piece(barrel, PrimitiveType.Cylinder, Vector3.forward * .64f, new Vector3(.23f,.025f,.23f), glass)
                .localRotation = Quaternion.Euler(90,0,0);
            var sign = new GameObject("Vista label").transform;
            sign.SetParent(transform, false);
            sign.localPosition = Vector3.up * 2.25f;
            var label = sign.gameObject.AddComponent<TextMesh>();
            viewLabel = label;
            label.text = "DISTRICT TELESCOPE\nInteract to change view";
            label.fontSize = 40; label.characterSize = .025f;
            label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center;
            label.color = brass;
            sign.gameObject.AddComponent<TrialLabelFacing>();
            var registry = SecretWonderRegistry.Ensure();
            registry.RestoreSavedClaim("rainbow_vista_" + first + "_" + second + "_" + first);
            registry.RestoreSavedClaim("rainbow_vista_" + first + "_" + second + "_" + second);
            SelectedRegion = first;
            Aim(first);
        }

        private static Transform Piece(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Collider>().enabled = false;
            var renderer = go.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null) renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color); block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
            return go.transform;
        }

        private void Aim(int index)
        {
            if (barrel == null) return;
            Vector3 direction = RainbowExpanseLandmarks.RegionCenter(index) - barrel.position;
            if (direction.sqrMagnitude > .01f) barrel.rotation = Quaternion.LookRotation(direction);
            if (viewLabel != null)
            {
                float distance = Vector3.ProjectOnPlane(direction, Vector3.up).magnitude;
                viewLabel.text = RainbowExpanseLandmarks.RegionName(index).ToUpperInvariant()
                    + "\n" + Mathf.RoundToInt(distance) + " m · District telescope";
            }
        }

        protected override void HandleInteract(GameObject interactor)
        {
            int index = selection++ % 2 == 0 ? first : second;
            SelectedRegion = index;
            Aim(index);
            string id = DiscoveryId(index);
            var registry = SecretWonderRegistry.Ensure();
            registry.TryClaim(id);
            float distance = Vector3.ProjectOnPlane(RainbowExpanseLandmarks.RegionCenter(index) - transform.position, Vector3.up).magnitude;
            var atlas = FindAnyObjectByType<RainbowExpanseAtlas>();
            bool marked = atlas != null && atlas.TryTrackRegion(index);
            GameplayFeedback.Toast(RainbowExpanseLandmarks.RegionName(index) + " · " + Mathf.RoundToInt(distance)
                + " m" + (marked ? " · Waypoint set" : ""));
        }
    }
}
