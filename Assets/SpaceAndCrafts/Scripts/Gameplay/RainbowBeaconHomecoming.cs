using SpaceAndCrafts.Core;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>A voluntary homecoming for discoveries made across the kingdom.</summary>
    public sealed class RainbowBeaconHomecoming : Interactable
    {
        public const string RewardId = "rainbow_homecoming_beacon";
        private static readonly string[] Required = {
            RainbowPulleyYard.RewardId, RainbowMagnetGarden.RewardId,
            RainbowExpanseDiscoveryQuest.RewardId
        };
        private static readonly string[] Names = { "Pulley Yard", "Magnet Garden", "Starloom Springs" };
        private SecretWonderRegistry registry;
        private readonly Renderer[] lamps = new Renderer[3];
        private Transform crown;
        private TextMesh label;
        private MaterialPropertyBlock block;
        private bool lit;
        private int lastMask = -1;
        private float nextRefresh;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find(nameof(RainbowBeaconHomecoming)) != null) return;
            Vector3 p = new Vector3(-55f, RainbowExpanseTerrain.HeightAt(-55f, 31f), 31f);
            if (!Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out var hit, 35f,
                SplatMotorGroundMask, QueryTriggerInteraction.Ignore)) return;
            var root = new GameObject(nameof(RainbowBeaconHomecoming));
            root.transform.SetParent(parent, true);
            root.transform.position = hit.point;
            root.AddComponent<RainbowBeaconHomecoming>().Build();
        }

        private const int SplatMotorGroundMask = 1 << 0;
        private void Build()
        {
            registry = SecretWonderRegistry.Ensure();
            foreach (string id in Required) registry.RestoreSavedClaim(id);
            lit = registry.RestoreSavedClaim(RewardId);
            block = new MaterialPropertyBlock();
            var collider = gameObject.AddComponent<SphereCollider>();
            collider.isTrigger = true; collider.center = Vector3.up; collider.radius = 1.4f;
            var wood = new Color(.48f,.28f,.15f);
            var gold = new Color(.96f,.68f,.24f);
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .15f, new Vector3(1.7f,.15f,1.7f), wood);
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * 1.55f, new Vector3(.22f,1.4f,.22f), wood);
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f;
                lamps[i] = Piece(transform, PrimitiveType.Sphere,
                    new Vector3(Mathf.Cos(a)*.85f, 1.25f, Mathf.Sin(a)*.85f),
                    Vector3.one * .55f, gold);
            }
            crown = new GameObject("Homecoming crown").transform;
            crown.SetParent(transform, false);
            crown.localPosition = Vector3.up * 3.25f;
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                Piece(crown, PrimitiveType.Sphere, new Vector3(Mathf.Cos(a)*.75f,0,Mathf.Sin(a)*.75f),
                    new Vector3(.32f,.65f,.32f), Color.HSVToRGB(i/6f,.65f,.95f));
            }
            var sign = new GameObject("Homecoming field note");
            sign.transform.SetParent(transform, false);
            sign.transform.localPosition = Vector3.up * 4.1f;
            label = sign.AddComponent<TextMesh>();
            label.fontSize = 44; label.characterSize = .025f;
            label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center;
            label.color = gold;
            sign.AddComponent<TrialLabelFacing>();
            Refresh();
        }

        private static Renderer Piece(Transform parent, PrimitiveType shape, Vector3 p, Vector3 scale, Color color)
        {
            var obj = GameObject.CreatePrimitive(shape);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = p; obj.transform.localScale = scale;
            obj.GetComponent<Collider>().enabled = false;
            var renderer = obj.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null) renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var props = new MaterialPropertyBlock();
            props.SetColor("_BaseColor", color); props.SetColor("_Color", color);
            renderer.SetPropertyBlock(props);
            return renderer;
        }

        public int DiscoveryMask
        {
            get
            {
                int mask = 0;
                if (registry != null)
                    for (int i = 0; i < Required.Length; i++)
                        if (registry.HasClaimed(Required[i])) mask |= 1 << i;
                return mask;
            }
        }
        public override string DisplayPrompt => lit ? "Homecoming beacon lit" :
            DiscoveryMask == 7 ? "Light the homecoming beacon" : "Read the homecoming field note";

        protected override void HandleInteract(GameObject interactor)
        {
            if (lit) { GameplayFeedback.Toast("Homecoming beacon is shining."); return; }
            if (DiscoveryMask != 7) { GameplayFeedback.Toast(NextDiscovery()); return; }
            lit = true;
            ProgressSaveBridge.Ensure();
            registry.TryClaim(RewardId);
            lastMask = -1;
            Refresh();
            GameplayFeedback.Toast("Homecoming beacon lit! Rainbow's discoveries shine together.");
        }

        private string NextDiscovery()
        {
            for (int i = 0; i < Names.Length; i++)
                if ((DiscoveryMask & (1 << i)) == 0) return "Restore " + Names[i] + " to light a lamp.";
            return "All three discoveries are ready. Light the beacon.";
        }

        private void Refresh()
        {
            int mask = DiscoveryMask;
            if (mask == lastMask) return;
            lastMask = mask;
            for (int i = 0; i < lamps.Length; i++)
            {
                bool on = lit || (mask & (1 << i)) != 0;
                var color = on ? new Color(.28f,.91f,.62f) : new Color(.36f,.29f,.32f);
                block.Clear(); block.SetColor("_BaseColor", color); block.SetColor("_Color", color);
                lamps[i].SetPropertyBlock(block);
            }
            crown.gameObject.SetActive(lit);
            label.text = lit ? "HOMECOMING\nBeacon lit" :
                "HOMECOMING · " + ((mask & 1) + ((mask >> 1) & 1) + ((mask >> 2) & 1)) + "/3\n" + NextDiscovery();
        }

        private void Update()
        {
            if (label == null || Time.time < nextRefresh) return;
            nextRefresh = Time.time + .3f;
            Refresh();
            if (lit && crown != null) crown.Rotate(0, 6f, 0, Space.Self);
        }
    }
}
