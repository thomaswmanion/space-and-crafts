using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Compare three material interactions at a reusable water-powered field bench.</summary>
    public sealed class RainbowMaterialBendLab : Interactable, IWaterReactiveCraft
    {
        public const string RewardId = "rainbow_material_bend_lab";
        private static readonly string[,] Pairs = {
            { RainbowMaterialWorkshop.Fiber, RainbowMaterialWorkshop.Coil },
            { RainbowMaterialWorkshop.Resin, RainbowMaterialWorkshop.Coil },
            { RainbowMaterialWorkshop.Fiber, RainbowMaterialWorkshop.Iron }
        };
        private static readonly string[] Titles = { "Spring latch", "Magnetic latch", "Light guide" };
        private static readonly string[] MaterialNames = { "Fiber + Coil", "Resin + Coil", "Fiber + Iron" };
        private readonly bool[] measured = new bool[3];
        private Transform moving, label;
        private TextMesh caption;
        private LineRenderer lightGuide;
        private Material lightMaterial;
        private readonly Renderer[] samples = new Renderer[3];
        private static readonly Color[] SampleColors = {
            new Color(.3f,.85f,.95f), new Color(.95f,.52f,.35f), new Color(.98f,.82f,.32f)
        };
        private MaterialPropertyBlock sampleBlock;
        private InventoryComponent inventory;
        private int selected, running = -1;
        private float started;
        public bool Completed => measured[0] && measured[1] && measured[2];
        public int SelectedMode => selected;
        public int MeasuredCount => (measured[0] ? 1 : 0) + (measured[1] ? 1 : 0) + (measured[2] ? 1 : 0);
        public bool IsRunning => running >= 0;
        public Vector3 ResponsePositionForDiagnostics => moving != null ? moving.localPosition : Vector3.zero;
        public Quaternion ResponseRotationForDiagnostics => moving != null ? moving.localRotation : Quaternion.identity;
        public bool LightBeamActiveForDiagnostics => lightGuide != null && lightGuide.enabled;
        public Vector3 Target => transform.position + Vector3.up * 1.2f;
        public string Instruction => Completed ? "All three responses measured"
            : "Gather sample pairs, interact to select, spray to test · "
                + ((measured[0] ? 1 : 0) + (measured[1] ? 1 : 0) + (measured[2] ? 1 : 0)) + "/3";
        public static CraftMaterialTrait Evaluate(int mode) => mode >= 0 && mode < 3
            ? CraftMaterialProperties.Combine(Pairs[mode, 0], Pairs[mode, 1]) : CraftMaterialTrait.None;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find(nameof(RainbowMaterialBendLab)) != null) return;
            var root = new GameObject(nameof(RainbowMaterialBendLab));
            root.transform.SetParent(parent, true);
            root.transform.position = RainbowMaterialWorkshop.Ground(-480f, 30f);
            root.AddComponent<RainbowMaterialBendLab>();
        }

        private void Start()
        {
            sampleBlock = new MaterialPropertyBlock();
            inventory = FindAnyObjectByType<InventoryComponent>();
            var registry = SecretWonderRegistry.Ensure();
            for (int i = 0; i < 3; i++) measured[i] = registry.RestoreSavedClaim(RewardId + "_" + i);
            var hit = gameObject.AddComponent<SphereCollider>();
            hit.isTrigger = true; hit.center = Vector3.up * 1.2f; hit.radius = 1f;
            var basePiece = Piece(transform, PrimitiveType.Cylinder, Vector3.up * .12f, new Vector3(2f,.12f,2f), new Color(.48f,.28f,.15f));
            // Match the visible cylinder while keeping the central trigger available for interaction.
            var baseCollider = basePiece.gameObject.AddComponent<MeshCollider>();
            baseCollider.sharedMesh = basePiece.GetComponent<MeshFilter>().sharedMesh;
            baseCollider.convex = true;
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .65f, new Vector3(.3f,.55f,.3f), new Color(.85f,.59f,.24f));
            moving = new GameObject("Material response").transform;
            moving.SetParent(transform, false);
            Piece(moving, PrimitiveType.Cube, Vector3.zero, new Vector3(.85f,.18f,.38f), new Color(.28f,.86f,.83f));
            // The receiver makes the direction of the magnetic and optical
            // responses visible before a sample is activated.
            Piece(transform, PrimitiveType.Cylinder, new Vector3(1.3f,.65f,0f),
                new Vector3(.22f,.55f,.22f), new Color(.85f,.59f,.24f));
            // Three colored samples show the available tests from the approach.
            for (int i = 0; i < samples.Length; i++)
                samples[i] = Piece(transform, PrimitiveType.Cube,
                    new Vector3((i - 1) * .58f, .45f, -.95f),
                    new Vector3(.4f,.22f,.4f), SampleColors[i]);
            Piece(transform, PrimitiveType.Cylinder, new Vector3(0f,1.45f,1.1f),
                new Vector3(.09f,1.4f,.09f), new Color(.65f,.4f,.21f));
            Piece(transform, PrimitiveType.Sphere, new Vector3(0f,2.9f,1.1f),
                Vector3.one * .38f, new Color(.98f,.82f,.32f));
            var beamShader = Resources.Load<Shader>("Rendering/TrailPaint");
            if (beamShader != null)
            {
                lightMaterial = new Material(beamShader);
                var beam = new GameObject("Light guide beam");
                beam.transform.SetParent(transform, false);
                lightGuide = beam.AddComponent<LineRenderer>();
                lightGuide.useWorldSpace = false;
                lightGuide.positionCount = 2;
                lightGuide.sharedMaterial = lightMaterial;
                lightGuide.startWidth = .07f; lightGuide.endWidth = .035f;
                lightGuide.startColor = new Color(.45f,.94f,1f,.85f);
                lightGuide.endColor = new Color(1f,.78f,.27f,.7f);
                lightGuide.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lightGuide.enabled = false;
            }
            label = new GameObject("Lab guide").transform;
            label.SetParent(transform, false); label.localPosition = Vector3.up * 3.4f;
            caption = label.gameObject.AddComponent<TextMesh>();
            caption.fontSize = 42; caption.characterSize = .045f;
            caption.anchor = TextAnchor.MiddleCenter; caption.alignment = TextAlignment.Center;
            caption.color = new Color(1f,.85f,.42f);
            label.gameObject.AddComponent<ScreenSafeWorldLabel>();

            var backing = Piece(label, PrimitiveType.Cube, new Vector3(0f,0f,.06f),
                new Vector3(3.8f,.92f,.025f), new Color(.07f,.10f,.17f));
            backing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Refresh();
        }

        private static Renderer Piece(Transform root, PrimitiveType shape, Vector3 position, Vector3 scale, Color tint)
        {
            var piece = GameObject.CreatePrimitive(shape);
            piece.transform.SetParent(root, false);
            piece.transform.localPosition = position; piece.transform.localScale = scale;
            piece.GetComponent<Collider>().enabled = false;
            var renderer = piece.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null) renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", tint); block.SetColor("_Color", tint);
            renderer.SetPropertyBlock(block);
            return renderer;
        }

        private bool Ready => inventory != null && inventory.Has(Pairs[selected, 0]) && inventory.Has(Pairs[selected, 1]);
        public override string DisplayPrompt => "Change sample · " + Titles[selected];
        protected override void HandleInteract(GameObject interactor)
        {
            if (running >= 0) return;
            selected = (selected + 1) % 3;
            Refresh();
            GameplayFeedback.Toast(Titles[selected] + (Ready ? " ready · spray to test." : " · gather both materials first."));
        }

        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
        {
            if (running >= 0) return false;
            if (!Ready) { GameplayFeedback.Toast("Gather both sample materials first."); return false; }
            running = selected; started = Time.time;
            GameplayFeedback.Toast(Titles[selected] + " · testing response.");
            return true;
        }

        private void Update()
        {
            if (moving == null) return;
            if (running < 0)
            {
                if (lightGuide != null) lightGuide.enabled = false;
                moving.localPosition = Vector3.up * 1.25f;
                moving.localRotation = Quaternion.identity;
                return;
            }
            float t = Mathf.Clamp01((Time.time - started) / 2f);
            float arc = Mathf.Sin(t * Mathf.PI);
            var traits = Evaluate(running);
            if (lightGuide != null) lightGuide.enabled = CraftMaterialProperties.Has(traits, CraftMaterialTrait.LightGuide);
            if (CraftMaterialProperties.Has(traits, CraftMaterialTrait.SpringLatch))
                moving.localPosition = Vector3.up * (1.25f + arc * 1.15f);
            else if (CraftMaterialProperties.Has(traits, CraftMaterialTrait.MagneticLatch))
                moving.localPosition = new Vector3(arc * 1.3f, 1.25f, 0f);
            else if (CraftMaterialProperties.Has(traits, CraftMaterialTrait.LightGuide))
            {
                moving.localPosition = Vector3.up * 1.25f;
                moving.localRotation = Quaternion.Euler(0f, arc * 90f, 0f);
                if (lightGuide != null)
                {
                    lightGuide.SetPosition(0, moving.localPosition);
                    lightGuide.SetPosition(1, Vector3.Lerp(Vector3.up * 1.35f,
                        new Vector3(1.3f,1.25f,0f), arc));
                }
            }
            if (t < 1f) return;
            if (!measured[running])
            {
                measured[running] = true;
                SecretWonderRegistry.Ensure().TryClaim(RewardId + "_" + running);
                if (Completed) SecretWonderRegistry.Ensure().TryClaim(RewardId);
            }
            running = -1;
            Refresh();
        }

        private void Refresh()
        {
            for (int i = 0; i < samples.Length; i++)
            {
                if (samples[i] == null) continue;
                samples[i].transform.localScale = i == selected
                    ? new Vector3(.48f,.34f,.48f) : new Vector3(.4f,.22f,.4f);
                var color = measured[i] ? Color.Lerp(SampleColors[i], Color.white, .35f) : SampleColors[i];
                sampleBlock.SetColor("_BaseColor", color);
                sampleBlock.SetColor("_Color", color);
                samples[i].SetPropertyBlock(sampleBlock);
            }
            if (caption != null) caption.text = "MATERIAL LAB · " + Titles[selected] + "\n"
                + MaterialNames[selected] + " · " + (measured[selected] ? "Measured" : "Untested")
                + "\nInteract to change · spray to test";
        }

        private void OnDestroy()
        {
            if (lightMaterial != null) Destroy(lightMaterial);
        }
    }
}
