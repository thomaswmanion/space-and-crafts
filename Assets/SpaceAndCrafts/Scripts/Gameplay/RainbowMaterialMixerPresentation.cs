using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    public sealed class RainbowMaterialMixerVisual : MonoBehaviour
    {
        private RainbowMaterialMixer mixer;
        private readonly Transform[] samples = new Transform[2];
        private readonly TextMesh[] labels = new TextMesh[2];
        private Transform response;
        private readonly GameObject[] prototypes = new GameObject[4];
        private TextMesh guide;
        private TextMesh assemblyLabel;
        private int recipeIndex;
        private float nextRecipeRefresh;
        private string recipeId = string.Empty;
        private bool wasAssembled;
        private string lastAssemblyId = string.Empty;
        private float assemblyNoticeUntil;
        private LineRenderer beam;
        private Material beamMaterial;
        private MaterialPropertyBlock block;
        private readonly Color[] materialColors = {
            new Color(.28f,.82f,.54f), new Color(.98f,.47f,.29f),
            new Color(.98f,.74f,.26f), new Color(.42f,.53f,.63f), new Color(.58f,.48f,.98f)
        };

        public static void Create(RainbowMaterialMixer mixer)
        {
            var root = new GameObject("Material mixer presentation");
            root.transform.SetParent(mixer.transform, false);
            var art = root.AddComponent<RainbowMaterialMixerVisual>();
            art.mixer = mixer;
            art.Build();
        }

        private Renderer Piece(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = pos;
            obj.transform.localScale = scale;
            obj.GetComponent<Collider>().enabled = false;
            var renderer = obj.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null)
                renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
            return renderer;
        }

        private TextMesh Label(Transform parent, Vector3 position, float size)
        {
            var obj = new GameObject("Mixer label");
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            var text = obj.AddComponent<TextMesh>();
            text.fontSize = 48;
            text.characterSize = size;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = new Color(1f, .87f, .48f);
            // Back the text so the bench stays readable against bright skies.
            var backing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backing.name = "Mixer label backing";
            backing.transform.SetParent(obj.transform, false);
            backing.transform.localPosition = new Vector3(0f, 0f, .06f);
            backing.transform.localScale = position.y > 3f
                ? new Vector3(5.6f, 1.05f, .025f) : new Vector3(1.3f, .42f, .025f);
            backing.GetComponent<Collider>().enabled = false;
            var renderer = backing.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null)
                renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var backingBlock = new MaterialPropertyBlock();
            backingBlock.SetColor("_BaseColor", new Color(.07f, .10f, .17f));
            backingBlock.SetColor("_Color", new Color(.07f, .10f, .17f));
            renderer.SetPropertyBlock(backingBlock);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            obj.AddComponent<ScreenSafeWorldLabel>();
            return text;
        }

        private void Build()
        {
            block = new MaterialPropertyBlock();
            var wood = new Color(.48f,.27f,.14f);
            var brass = new Color(.9f,.65f,.25f);
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .12f, new Vector3(3.8f,.12f,2.1f), wood);
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .65f, new Vector3(.3f,.5f,.3f), brass);
            response = new GameObject("Response piston").transform;
            response.SetParent(transform, false);
            response.localPosition = new Vector3(0f,1.25f,-.65f);
            Piece(response, PrimitiveType.Cube, Vector3.zero, new Vector3(.7f,.22f,.42f), new Color(.25f,.83f,.88f));
            Piece(transform, PrimitiveType.Cylinder, new Vector3(1.2f,.65f,.6f), new Vector3(.22f,.5f,.22f), brass);
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -1.25f : 1.25f;
                var socket = new GameObject("Material socket " + (i + 1));
                socket.transform.SetParent(transform, false);
                socket.transform.localPosition = new Vector3(x, .8f, .25f);
                var trigger = socket.AddComponent<SphereCollider>();
                trigger.isTrigger = true;
                trigger.radius = .46f;
                socket.AddComponent<RainbowMaterialMixerSocket>().Setup(mixer, i);
                Piece(socket.transform, PrimitiveType.Cylinder, Vector3.down * .15f, new Vector3(.72f,.1f,.72f), brass);
                samples[i] = new GameObject("Sample").transform;
                samples[i].SetParent(socket.transform, false);
                Piece(samples[i], PrimitiveType.Cube, Vector3.zero, new Vector3(.35f,.4f,.35f),
                    i == 0 ? new Color(.32f,.83f,.77f) : new Color(.95f,.57f,.32f));
                labels[i] = Label(transform, new Vector3(x, 2f, .25f), .045f);
            }
            for (int i = 0; i < prototypes.Length; i++)
            {
                prototypes[i] = new GameObject("Measured prototype " + i);
                prototypes[i].transform.SetParent(transform, false);
                prototypes[i].transform.localPosition = new Vector3(0f,.45f,.8f);
                var root = prototypes[i].transform;
                if (i == 0)
                {
                    for (int j = 0; j < 5; j++)
                        Piece(root, PrimitiveType.Cylinder, Vector3.up * (j * .12f),
                            new Vector3(.36f,.035f,.36f), brass);
                }
                else if (i == 1)
                {
                    Piece(root, PrimitiveType.Cube, Vector3.zero, new Vector3(.8f,.12f,.22f), brass);
                    Piece(root, PrimitiveType.Cube, Vector3.right * .22f + Vector3.up * .16f,
                        new Vector3(.22f,.22f,.28f), new Color(.9f,.35f,.55f));
                }
                else if (i == 2)
                {
                    Piece(root, PrimitiveType.Cube, Vector3.zero, new Vector3(.6f,.18f,.18f),
                        new Color(.98f,.82f,.32f)).transform.localRotation = Quaternion.Euler(0f,0f,30f);
                }
                else Piece(root, PrimitiveType.Sphere, Vector3.zero, Vector3.one * .38f,
                    new Color(.35f,.85f,.8f));
                prototypes[i].SetActive(false);
            }
            for (int i = 0; i < 2; i++)
            {
                var control = new GameObject(i == 0 ? "Choose design" : "Assemble design");
                control.transform.SetParent(transform, false);
                control.transform.localPosition = new Vector3(i == 0 ? -.65f : .65f, .8f, 1.35f);
                var trigger = control.AddComponent<SphereCollider>();
                trigger.isTrigger = true; trigger.radius = .38f;
                control.AddComponent<RainbowMaterialMixerAssemblyControl>().Setup(this, i == 0);
                Piece(control.transform, PrimitiveType.Cylinder, Vector3.down * .12f,
                    new Vector3(.48f,.1f,.48f), i == 0 ? new Color(.3f,.75f,.88f) : brass);
            }
            assemblyLabel = Label(transform, new Vector3(0f, 1.8f, 1.35f), .045f);
            guide = Label(transform, new Vector3(0f,3.25f,0f), .06f);
            var shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                beamMaterial = new Material(shader);
                var obj = new GameObject("Light guide response");
                obj.transform.SetParent(transform, false);
                beam = obj.AddComponent<LineRenderer>();
                beam.useWorldSpace = false;
                beam.positionCount = 2;
                beam.startWidth = .065f;
                beam.endWidth = .035f;
                beam.sharedMaterial = beamMaterial;
                beam.startColor = beam.endColor = new Color(1f,.8f,.25f);
                beam.enabled = false;
            }
        }

        public string SelectedRecipe => recipeId;

        public static string RecipeName(string id)
        {
            if (id == RainbowFieldPairInventions.SlingId) return "Elastic Sling";
            if (id == RainbowFieldPairInventions.JetId) return "Pressure Jet";
            if (id == RainbowFieldPairInventions.PrismId) return "Prism Beacon";
            if (id == RainbowMagnetReel.Id) return "Magnet Reel";
            if (id == "rainbow_windcloth_lift") return "Windcloth Lift";
            if (id == "rainbow_spring_span") return "Spring Span";
            return "Field craft";
        }

        public void NextRecipe()
        {
            string next = mixer.MeasuredPortableRecipeId(recipeIndex + 1);
            recipeIndex = string.IsNullOrEmpty(next) ? 0 : recipeIndex + 1;
            recipeId = mixer.MeasuredPortableRecipeId(recipeIndex);
            nextRecipeRefresh = 0f;
        }

        private void RefreshRecipe()
        {
            if (Time.unscaledTime < nextRecipeRefresh) return;
            nextRecipeRefresh = Time.unscaledTime + .3f;
            recipeId = mixer.MeasuredPortableRecipeId(recipeIndex);
            if (string.IsNullOrEmpty(recipeId))
            {
                recipeIndex = 0;
                recipeId = mixer.MeasuredPortableRecipeId(0);
            }
            var session = FindAnyObjectByType<LevelSession>();
            bool built = session != null && session.HasInvention(recipeId);
            if (recipeId != lastAssemblyId)
            {
                lastAssemblyId = recipeId;
                wasAssembled = built;
                assemblyNoticeUntil = 0f;
            }
            if (built && !wasAssembled) assemblyNoticeUntil = Time.unscaledTime + 4f;
            wasAssembled = built;
            if (assemblyLabel != null)
                assemblyLabel.text = string.IsNullOrEmpty(recipeId) ? "Measure a pair to unlock a design"
                    : RecipeName(recipeId) + (Time.unscaledTime < assemblyNoticeUntil ? " · Added to field kit"
                        : built ? " · In field kit" : " · Choose / Assemble");
        }

        private void Update()
        {
            if (mixer == null || response == null) return;
            RefreshRecipe();
            for (int i = 0; i < 2; i++)
            {
                string id = mixer.SelectedId(i);
                string name = string.IsNullOrEmpty(id) ? "Empty" : RainbowMaterialMixer.MaterialName(mixer.SelectedIndex(i));
                labels[i].text = (i == 0 ? "A · " : "B · ") + name;
                int index = mixer.SelectedIndex(i);
                samples[i].gameObject.SetActive(index >= 0);
                if (index >= 0 && index < materialColors.Length)
                {
                    var renderer = samples[i].GetComponentInChildren<Renderer>();
                    block.SetColor("_BaseColor", materialColors[index]);
                    block.SetColor("_Color", materialColors[index]);
                    if (renderer != null) renderer.SetPropertyBlock(block);
                }
            }
            var traits = mixer.Traits;
            string outcome = CraftMaterialProperties.Has(traits, CraftMaterialTrait.SpringLatch) ? "Spring latch"
                : CraftMaterialProperties.Has(traits, CraftMaterialTrait.MagneticLatch) ? "Magnetic latch"
                : CraftMaterialProperties.Has(traits, CraftMaterialTrait.LightGuide) ? "Light guide" : "Material traits";
            guide.text = "MATERIAL MIXER · " + outcome + "\n"
                + (mixer.IsDiscovered
                    ? (string.IsNullOrEmpty(recipeId) ? "Measured · change sockets to explore" : "Measured · choose or assemble below")
                    : "Interact sockets · spray center");
            int prototype = CraftMaterialProperties.Has(traits, CraftMaterialTrait.SpringLatch) ? 0
                : CraftMaterialProperties.Has(traits, CraftMaterialTrait.MagneticLatch) ? 1
                : CraftMaterialProperties.Has(traits, CraftMaterialTrait.LightGuide) ? 2 : 3;
            for (int i = 0; i < prototypes.Length; i++)
                prototypes[i].SetActive(mixer.IsDiscovered && !mixer.IsRunning && i == prototype);
            float arc = mixer.IsRunning ? Mathf.Sin(mixer.Progress * Mathf.PI) : 0f;
            var origin = new Vector3(0f,1.25f,-.65f);
            var target = origin;
            if (CraftMaterialProperties.Has(traits, CraftMaterialTrait.SpringLatch)) target.y += arc * .85f;
            else if (CraftMaterialProperties.Has(traits, CraftMaterialTrait.MagneticLatch)) target.x += arc * 1.1f;
            else if (traits != CraftMaterialTrait.None) target.z += arc * .45f;
            response.localPosition = target;
            response.localRotation = Quaternion.Euler(0f,
                CraftMaterialProperties.Has(traits, CraftMaterialTrait.LightGuide) ? arc * 90f : arc * 25f, 0f);
            if (beam != null)
            {
                beam.enabled = mixer.IsRunning && CraftMaterialProperties.Has(traits, CraftMaterialTrait.LightGuide);
                beam.SetPosition(0, origin);
                beam.SetPosition(1, Vector3.Lerp(origin, new Vector3(1.2f,1.25f,-.65f), arc));
            }
        }

        private void OnDestroy()
        {
            if (beamMaterial != null) Destroy(beamMaterial);
        }
    }

    public sealed class RainbowMaterialMixerAssemblyControl : Interactable
    {
        private RainbowMaterialMixerVisual visual;
        private bool choose;
        public void Setup(RainbowMaterialMixerVisual owner, bool cycle) { visual = owner; choose = cycle; }
        public override string DisplayPrompt => choose ? "Choose field design"
            : "Assemble " + RainbowMaterialMixerVisual.RecipeName(visual != null ? visual.SelectedRecipe : "");
        public override bool CanInteract => base.CanInteract && visual != null
            && !string.IsNullOrEmpty(visual.SelectedRecipe);
        protected override void HandleInteract(GameObject interactor)
        {
            if (visual == null) return;
            if (choose) visual.NextRecipe();
            else
            {
                var mixer = visual.GetComponentInParent<RainbowMaterialMixer>();
                if (mixer != null) mixer.TryAssembleMeasuredPortable(interactor, visual.SelectedRecipe);
            }
        }
    }

    public sealed class RainbowMaterialMixerSocket : Interactable
    {
        private RainbowMaterialMixer mixer;
        private int socket;
        public void Setup(RainbowMaterialMixer owner, int index) { mixer = owner; socket = index; }
        public override string DisplayPrompt => "Change material · socket " + (socket == 0 ? "A" : "B");
        public override bool CanInteract => base.CanInteract && mixer != null && !mixer.IsRunning;
        protected override void HandleInteract(GameObject interactor) => mixer.SelectNextMaterial(socket);
    }
}
