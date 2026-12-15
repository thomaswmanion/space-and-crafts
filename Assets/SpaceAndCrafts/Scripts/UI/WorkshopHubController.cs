using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.VFX;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SpaceAndCrafts.UI
{
    /// <summary>
    /// Workshop hub UI & cozy stage polish: hides overlapping legacy 3D TextMesh
    /// labels, frames the workbench & Rocket-Patch Quilt cleanly, and presents a
    /// Nintendo-style Workshop HUD + World Select carousel.
    /// </summary>
    public sealed class WorkshopHubController : MonoBehaviour
    {
        [SerializeField] private WorldSelectBoard worldSelect;
        [SerializeField] private WorkshopHubDirector director;
        [SerializeField] private string homeSceneName = "HomeMenu";

        private Canvas _canvas;
        private Text _tierBadge;
        private Text _statsLine;
        private Text _inventionsList;
        private Text _worldTitle;
        private Text _routeStatusCaption;
        private Text _worldStatusBadge;
        private Text _footerHint;
        private Image _worldStatusBg;
        private Button _launchButton;
        private Text _launchLabel;

        private void Awake()
        {
            ProgressSaveBridge.Ensure();
            TempSfxPlayer.Ensure();
            if (worldSelect == null)
            {
                worldSelect = FindAnyObjectByType<WorldSelectBoard>();
            }

            if (director == null)
            {
                director = FindAnyObjectByType<WorkshopHubDirector>();
            }

            HideLegacyWorldText();
            PolishWorkshopStage();
            BuildCanvasUi();
        }

        private void OnEnable()
        {
            if (worldSelect != null)
            {
                worldSelect.SelectionChanged += RefreshWorldCarousel;
            }

            RefreshAllUi();
        }

        private void OnDisable()
        {
            if (worldSelect != null)
            {
                worldSelect.SelectionChanged -= RefreshWorldCarousel;
            }
        }

        private void Update()
        {
            if (WasConfirmPressed())
            {
                LaunchSelectedWorld();
            }

            if (WasHomePressed())
            {
                GoHome();
            }

            if (Input.GetKeyDown(KeyCode.F5))
            {
                director?.ApplyFromSave();
                RefreshAllUi();
            }

        }

        private void HideLegacyWorldText()
        {
            foreach (var tm in FindObjectsByType<TextMesh>(FindObjectsInactive.Include))
            {
                if (tm == null)
                {
                    continue;
                }

                var n = tm.gameObject.name;
                if (n == "Status" || n == "Inventory" || n == "WorldSelect" || n == "CTA")
                {
                    tm.gameObject.SetActive(false);
                }
            }
        }

        private void PolishWorkshopStage()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.14f, 0.19f, 0.34f);
                cam.transform.position = new Vector3(0f, 2.25f, -6.9f);
                cam.transform.rotation = Quaternion.Euler(7f, 0f, 0f);
                cam.fieldOfView = 45f;
            }

            // Warm cozy craft-loft ambient lighting so the quilt, wooden bench, and props pop!
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.68f, 0.90f);
            RenderSettings.ambientEquatorColor = new Color(0.74f, 0.66f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.28f, 0.36f);
            RenderSettings.ambientIntensity = 0.88f;

            var warmFill = new GameObject("LIT_WorkshopWarmSun");
            warmFill.transform.SetParent(transform, false);
            warmFill.transform.rotation = Quaternion.Euler(34f, -24f, 0f);
            var dirLight = warmFill.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(1f, 0.91f, 0.76f);
            dirLight.intensity = 1.05f;

            // Hide legacy lumpy procedural cream Splat blob (replace with clean Splat studio stage!)
            var oldSplat = GameObject.Find("ART_HubSplat");
            if (oldSplat != null)
            {
                oldSplat.SetActive(false);
            }

            // Hide featureless blue pancake workbench & lumpy potato shelves; build crisp wooden craft furniture.
            var oldBench = GameObject.Find("ART_Workbench");
            if (oldBench != null)
            {
                foreach (var r in oldBench.GetComponentsInChildren<Renderer>(true))
                {
                    if (r != null) r.enabled = false;
                }
            }

            BuildCraftWorkbench();
            StyleWorkshopProps();
            BuildWorkshopSplatStand();
            BuildCozyBackdrop();

            CraftVfxPool.Ensure()?.EnsureAmbientMotes(
                new Vector3(0f, 2.2f, 0.5f), new Vector3(9f, 4f, 5f));
        }

        private void BuildCraftWorkbench()
        {
            var root = new GameObject("ART_CraftWorkbench");
            root.transform.SetParent(transform, false);
            root.transform.position = Vector3.zero;

            var woodTop = MakeBox(root.transform, "BenchTop", new Vector3(0f, 0.88f, 0f), new Vector3(2.85f, 0.12f, 1.48f),
                new Color(0.66f, 0.44f, 0.24f), 0.24f);
            MakeBox(root.transform, "BenchTrim", new Vector3(0f, 0.77f, 0f), new Vector3(2.65f, 0.14f, 1.32f),
                new Color(0.48f, 0.30f, 0.16f), 0.18f);
            // Teal-blue craft cutting mat inlaid on the honey-wood tabletop
            MakeBox(root.transform, "CraftCuttingMat", new Vector3(0f, 0.946f, 0.04f), new Vector3(1.92f, 0.015f, 1.02f),
                new Color(0.18f, 0.52f, 0.58f), 0.14f);
            MakeBox(root.transform, "LowerShelf", new Vector3(0f, 0.24f, 0f), new Vector3(2.55f, 0.08f, 1.18f),
                new Color(0.54f, 0.35f, 0.19f), 0.20f);

            Vector3[] legPositions =
            {
                new(-1.24f, 0.42f, -0.58f),
                new(1.24f, 0.42f, -0.58f),
                new(-1.24f, 0.42f, 0.58f),
                new(1.24f, 0.42f, 0.58f)
            };
            for (var i = 0; i < legPositions.Length; i++)
            {
                MakeBox(root.transform, $"BenchLeg_{i}", legPositions[i], new Vector3(0.14f, 0.84f, 0.14f),
                    new Color(0.45f, 0.28f, 0.15f), 0.18f);
            }

            // Cozy craft floor rug under the workbench
            var rug = MakeBox(root.transform, "ART_WorkshopRug", new Vector3(0f, 0.02f, 0.1f), new Vector3(5.6f, 0.03f, 3.8f),
                new Color(0.24f, 0.28f, 0.46f), 0.08f);
            _ = woodTop;
            _ = rug;
        }

        private void StyleWorkshopProps()
        {
            // Fix blown-out pure-white rack/chair (ART_StarlightDryingRail) with warm matte cream-wood finish.
            var rail = GameObject.Find("ART_StarlightDryingRail");
            if (rail != null)
            {
                foreach (var rend in rail.GetComponentsInChildren<Renderer>(true))
                {
                    if (rend == null) continue;
                    ApplyUrpLitToRenderer(rend, new Color(0.76f, 0.64f, 0.46f), 0.22f);
                }
            }

            // Replace ALL lumpy potato shelves (including inactive tier shelves that WorkshopHubDirector
            // activates in Start!) with crisp wooden trophy pedestals, and seat trophies neatly on top.
            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include);
            for (var tIdx = 0; tIdx < allTransforms.Length; tIdx++)
            {
                var tr = allTransforms[tIdx];
                if (tr == null) continue;
                if (tr.name.StartsWith("ART_Shelf_"))
                {
                    var mr = tr.GetComponent<Renderer>();
                    if (mr != null) mr.enabled = false;

                    var pedName = "ART_WoodPedestal_" + tr.name.Substring("ART_Shelf_".Length);
                    if (tr.parent != null && tr.parent.Find(pedName) == null)
                    {
                        var ped = MakeBox(tr.parent, pedName,
                            tr.localPosition + new Vector3(0f, -0.05f, 0f),
                            new Vector3(0.95f, 1.15f, 0.72f),
                            new Color(0.56f, 0.37f, 0.20f), 0.22f);
                        MakeBox(ped.transform, "Cap", new Vector3(0f, 0.54f, 0f), new Vector3(1.12f, 0.10f, 1.12f),
                            new Color(0.72f, 0.50f, 0.28f), 0.28f);
                    }
                }
                else if (tr.name.StartsWith("ART_Trophy_"))
                {
                    // Seat trophy flush on top of its wooden pedestal cap (cap top = 0.6285 in tier local space).
                    tr.localPosition = new Vector3(tr.localPosition.x, 0.6285f, tr.localPosition.z);
                    tr.localRotation = Quaternion.Euler(0f, 22f, 0f);
                    var trophyRenderer = tr.GetComponentInChildren<Renderer>();
                    if (trophyRenderer != null && tr.parent != null)
                    {
                        var capTopWorldY = tr.parent.TransformPoint(new Vector3(0f, 0.6285f, 0f)).y;
                        tr.position += Vector3.up * (capTopWorldY - trophyRenderer.bounds.min.y);
                    }
                }
            }

            // Warm honey-oak wood-plank floor.
            var floor = GameObject.Find("ART_WorkshopFloor");
            if (floor != null)
            {
                ApplyUrpLit(floor, Color.white, 0.24f);
                var floorRenderer = floor.GetComponent<Renderer>();
                if (floorRenderer != null && floorRenderer.material != null)
                {
                    var plankTex = CreateHoneyOakPlankTexture();
                    floorRenderer.material.mainTexture = plankTex;
                    floorRenderer.material.mainTextureScale = new Vector2(8f, 8f);
                    if (floorRenderer.material.HasProperty("_BaseMap"))
                    {
                        floorRenderer.material.SetTexture("_BaseMap", plankTex);
                        floorRenderer.material.SetTextureScale("_BaseMap", new Vector2(8f, 8f));
                    }
                }
            }
        }

        private static Texture2D CreateHoneyOakPlankTexture()
        {
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "WorkshopHoneyOakPlanks",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[size * size];
            const int plankRows = 4;
            int rowH = size / plankRows;

            for (int y = 0; y < size; y++)
            {
                int row = y / rowH;
                int localY = y % rowH;
                bool isHSeam = localY <= 1 || localY >= rowH - 1;
                int stagger = (row % 2 == 0) ? 0 : size / 2;

                for (int x = 0; x < size; x++)
                {
                    int sx = (x + stagger) % size;
                    int plankCol = sx / (size / 2);
                    int localX = sx % (size / 2);
                    bool isVSeam = localX <= 1 || localX >= (size / 2) - 1;

                    if (isHSeam || isVSeam)
                    {
                        pixels[y * size + x] = new Color(0.26f, 0.16f, 0.08f, 1f);
                        continue;
                    }

                    // Subtle per-plank honey-oak variation + horizontal wood grain.
                    float plankTone = ((row * 7 + plankCol * 13) % 5) * 0.018f - 0.036f;
                    float grain = Mathf.Sin((y + row * 17) * 0.45f + Mathf.Sin(x * 0.07f) * 2.2f) * 0.025f;
                    float r = Mathf.Clamp01(0.68f + plankTone + grain);
                    float g = Mathf.Clamp01(0.46f + plankTone * 0.8f + grain * 0.75f);
                    float b = Mathf.Clamp01(0.24f + plankTone * 0.5f + grain * 0.45f);
                    pixels[y * size + x] = new Color(r, g, b, 1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private void BuildWorkshopSplatStand()
        {
            var portrait = Resources.Load<Sprite>("Characters/SplatApprovedCapEyePortrait")
                ?? Resources.Load<Sprite>("Characters/SplatApprovedConceptCapEye");
            if (portrait == null)
            {
                return;
            }

            var host = new GameObject("ART_HubSplatHeroPortrait");
            host.transform.SetParent(transform, false);
            host.transform.position = new Vector3(2.25f, 1.05f, -0.55f);
            host.transform.localScale = Vector3.one * 0.165f;
            var sr = host.AddComponent<SpriteRenderer>();
            sr.sprite = portrait;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;
        }

        private void BuildCozyBackdrop()
        {
            var panorama = Resources.Load<Texture2D>("Environment/ArrivalNordicFjordPanoramaPaintedV1");
            if (panorama == null) return;
            var wall = new GameObject("ART_WorkshopWindowSky", typeof(MeshFilter), typeof(MeshRenderer));
            wall.transform.SetParent(transform, false);
            wall.transform.position = new Vector3(0f, 3.6f, 7.2f);
            // Wide enough to fill 100% edge-to-edge at 16:9 / ultrawide without side bars.
            wall.transform.localScale = new Vector3(28f, 14.5f, 1f);
            wall.GetComponent<MeshFilter>().sharedMesh = SharedQuadMesh();
            var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            if (unlit != null)
            {
                var mat = new Material(unlit) { name = "Mat_WorkshopSky" };
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", panorama);
                mat.mainTexture = panorama;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.58f, 0.65f, 0.84f, 1f));
                wall.GetComponent<Renderer>().sharedMaterial = mat;
            }
        }

        private static Mesh _sharedBoxMesh;
        private static Mesh _sharedQuadMesh;

        private static Mesh SharedBoxMesh()
        {
            if (_sharedBoxMesh != null) return _sharedBoxMesh;
            var mesh = new Mesh { name = "Workshop_UnitBox" };
            var v = new Vector3[]
            {
                // Front (-Z)
                new(-0.5f,-0.5f,-0.5f), new(-0.5f, 0.5f,-0.5f), new( 0.5f, 0.5f,-0.5f), new( 0.5f,-0.5f,-0.5f),
                // Back (+Z)
                new( 0.5f,-0.5f, 0.5f), new( 0.5f, 0.5f, 0.5f), new(-0.5f, 0.5f, 0.5f), new(-0.5f,-0.5f, 0.5f),
                // Top (+Y)
                new(-0.5f, 0.5f,-0.5f), new(-0.5f, 0.5f, 0.5f), new( 0.5f, 0.5f, 0.5f), new( 0.5f, 0.5f,-0.5f),
                // Bottom (-Y)
                new(-0.5f,-0.5f, 0.5f), new(-0.5f,-0.5f,-0.5f), new( 0.5f,-0.5f,-0.5f), new( 0.5f,-0.5f, 0.5f),
                // Left (-X)
                new(-0.5f,-0.5f, 0.5f), new(-0.5f, 0.5f, 0.5f), new(-0.5f, 0.5f,-0.5f), new(-0.5f,-0.5f,-0.5f),
                // Right (+X)
                new( 0.5f,-0.5f,-0.5f), new( 0.5f, 0.5f,-0.5f), new( 0.5f, 0.5f, 0.5f), new( 0.5f,-0.5f, 0.5f)
            };
            var t = new int[36];
            for (var f = 0; f < 6; f++)
            {
                var vi = f * 4;
                var ti = f * 6;
                t[ti] = vi; t[ti + 1] = vi + 1; t[ti + 2] = vi + 2;
                t[ti + 3] = vi; t[ti + 4] = vi + 2; t[ti + 5] = vi + 3;
            }

            mesh.vertices = v;
            mesh.triangles = t;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _sharedBoxMesh = mesh;
            return _sharedBoxMesh;
        }

        private static Mesh SharedQuadMesh()
        {
            if (_sharedQuadMesh != null) return _sharedQuadMesh;
            var mesh = new Mesh { name = "Workshop_SkyQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateNormals();
            _sharedQuadMesh = mesh;
            return _sharedQuadMesh;
        }

        private static GameObject MakeBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Color color, float smoothness)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = SharedBoxMesh();
            ApplyUrpLit(go, color, smoothness);
            return go;
        }

        private static void ApplyUrpLit(GameObject go, Color color, float smoothness)
        {
            var rend = go != null ? go.GetComponent<Renderer>() : null;
            ApplyUrpLitToRenderer(rend, color, smoothness);
        }

        private static void ApplyUrpLitToRenderer(Renderer rend, Color color, float smoothness)
        {
            if (rend == null) return;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return;
            var mat = new Material(shader) { name = rend.name + "_CozyMat" };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            mat.color = color;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.04f);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            rend.sharedMaterial = mat;
        }

        private void BuildCanvasUi()
        {
            _canvas = RuntimeUiFactory.EnsureOverlayCanvas("UI_WorkshopHub", 60);
            var root = _canvas.transform;

            // Top-left Workshop Header & Stats card (zero overlap with center quilt!).
            var headerCard = RuntimeUiFactory.RoundedCard(
                root,
                "WorkshopHeaderCard",
                new Vector2(0.025f, 0.80f),
                new Vector2(0.45f, 0.96f),
                RuntimeUiFactory.NavySurface,
                new Color(1f, 0.84f, 0.36f, 0.62f),
                addShadow: true);

            var title = RuntimeUiFactory.Label(
                headerCard,
                "WorkshopTitle",
                "SPLAT'S WORKSHOP",
                28,
                FontStyle.Bold,
                RuntimeUiFactory.WarmGold,
                TextAnchor.MiddleLeft);
            title.rectTransform.anchorMin = new Vector2(0.045f, 0.48f);
            title.rectTransform.anchorMax = new Vector2(0.70f, 0.94f);
            RuntimeUiFactory.AddTextShadow(title, -2f, 0.65f);

            var tierPill = RuntimeUiFactory.RoundedCard(
                headerCard,
                "TierPill",
                new Vector2(0.71f, 0.56f),
                new Vector2(0.96f, 0.88f),
                RuntimeUiFactory.SplatViolet,
                new Color(1f, 1f, 1f, 0.25f),
                addShadow: false,
                pill: true);
            _tierBadge = RuntimeUiFactory.Label(
                tierPill,
                "TierLabel",
                "TIER 0",
                16,
                FontStyle.Bold,
                Color.white,
                TextAnchor.MiddleCenter);

            _statsLine = RuntimeUiFactory.Label(
                headerCard,
                "StatsLine",
                "Worlds 0  ·  Inventions 0  ·  Wonders 0  ·  Sparks 0",
                18,
                FontStyle.Bold,
                RuntimeUiFactory.InkLight,
                TextAnchor.MiddleLeft);
            _statsLine.rectTransform.anchorMin = new Vector2(0.045f, 0.08f);
            _statsLine.rectTransform.anchorMax = new Vector2(0.96f, 0.46f);
            RuntimeUiFactory.SetBestFit(_statsLine, 14, 18);

            // Left-side compact Inventions card tucked cleanly on the left margin.
            var invCard = RuntimeUiFactory.RoundedCard(
                root,
                "InventionsCard",
                new Vector2(0.025f, 0.54f),
                new Vector2(0.25f, 0.77f),
                new Color(0.075f, 0.10f, 0.22f, 0.86f),
                new Color(0.44f, 0.90f, 1f, 0.42f),
                addShadow: true);
            var invHeader = RuntimeUiFactory.Label(
                invCard,
                "InvHeader",
                "CRAFTED INVENTIONS",
                15,
                FontStyle.Bold,
                RuntimeUiFactory.SkyCyan,
                TextAnchor.MiddleLeft);
            invHeader.rectTransform.anchorMin = new Vector2(0.07f, 0.74f);
            invHeader.rectTransform.anchorMax = new Vector2(0.93f, 0.95f);

            _inventionsList = RuntimeUiFactory.Label(
                invCard,
                "InvList",
                "Craft inventions in kingdoms to display them here!",
                16,
                FontStyle.Normal,
                RuntimeUiFactory.InkLight,
                TextAnchor.UpperLeft);
            _inventionsList.rectTransform.anchorMin = new Vector2(0.07f, 0.08f);
            _inventionsList.rectTransform.anchorMax = new Vector2(0.93f, 0.72f);

            // Top-right Home Menu button
            var homeBtn = RuntimeUiFactory.MakeButton(
                root,
                "HomeButton",
                "⌂  HOME MENU (H)",
                new Vector2(0.80f, 0.875f),
                new Vector2(0.975f, 0.955f),
                Vector2.zero,
                Vector2.zero,
                RuntimeUiFactory.NavyElevated,
                RuntimeUiFactory.InkLight,
                16);
            var homeOutline = homeBtn.gameObject.AddComponent<Outline>();
            homeOutline.effectColor = new Color(1f, 0.84f, 0.34f, 0.45f);
            homeOutline.effectDistance = new Vector2(1.5f, -1.5f);
            homeBtn.onClick.AddListener(GoHome);

            // Bottom World Select Carousel Dock — cleanly framed above bottom safe margin!
            var dock = RuntimeUiFactory.RoundedCard(
                root,
                "WorldSelectDock",
                new Vector2(0.14f, 0.055f),
                new Vector2(0.86f, 0.255f),
                RuntimeUiFactory.NavySurface,
                new Color(1f, 0.84f, 0.36f, 0.62f),
                addShadow: true);

            _routeStatusCaption = RuntimeUiFactory.Label(
                dock,
                "CampaignRouteStatus",
                "CLEAR LEVEL 1 TO REVEAL NINE SPACE ROUTES",
                14,
                FontStyle.Bold,
                RuntimeUiFactory.SkyCyan,
                TextAnchor.MiddleCenter);
            _routeStatusCaption.rectTransform.anchorMin = new Vector2(0.16f, 0.77f);
            _routeStatusCaption.rectTransform.anchorMax = new Vector2(0.84f, 0.96f);
            RuntimeUiFactory.SetBestFit(_routeStatusCaption, 11, 14);

            var prevBtn = RuntimeUiFactory.MakeButton(
                dock,
                "PrevWorld",
                "◀",
                new Vector2(0.03f, 0.38f),
                new Vector2(0.11f, 0.76f),
                Vector2.zero,
                Vector2.zero,
                RuntimeUiFactory.NavyElevated,
                RuntimeUiFactory.WarmGold,
                24);
            prevBtn.onClick.AddListener(() => NudgeWorld(-1));

            var nextBtn = RuntimeUiFactory.MakeButton(
                dock,
                "NextWorld",
                "▶",
                new Vector2(0.89f, 0.38f),
                new Vector2(0.97f, 0.76f),
                Vector2.zero,
                Vector2.zero,
                RuntimeUiFactory.NavyElevated,
                RuntimeUiFactory.WarmGold,
                24);
            nextBtn.onClick.AddListener(() => NudgeWorld(1));

            _worldTitle = RuntimeUiFactory.Label(
                dock,
                "WorldTitle",
                "01 Rainbow Kingdom",
                30,
                FontStyle.Bold,
                RuntimeUiFactory.InkLight,
                TextAnchor.MiddleCenter);
            _worldTitle.rectTransform.anchorMin = new Vector2(0.13f, 0.44f);
            _worldTitle.rectTransform.anchorMax = new Vector2(0.68f, 0.78f);
            RuntimeUiFactory.SetBestFit(_worldTitle, 20, 30);
            RuntimeUiFactory.AddTextShadow(_worldTitle, -2f, 0.65f);

            var statusPill = RuntimeUiFactory.RoundedCard(
                dock,
                "WorldStatusPill",
                new Vector2(0.69f, 0.49f),
                new Vector2(0.87f, 0.73f),
                RuntimeUiFactory.MintReady,
                Color.clear,
                addShadow: false,
                pill: true);
            _worldStatusBg = statusPill.GetComponent<Image>();
            _worldStatusBadge = RuntimeUiFactory.Label(
                statusPill,
                "WorldStatusLabel",
                "READY",
                15,
                FontStyle.Bold,
                RuntimeUiFactory.InkDark,
                TextAnchor.MiddleCenter);

            _launchButton = RuntimeUiFactory.MakeButton(
                dock,
                "LaunchWorldButton",
                "▶  LAUNCH TO KINGDOM",
                new Vector2(0.28f, 0.08f),
                new Vector2(0.72f, 0.37f),
                Vector2.zero,
                Vector2.zero,
                RuntimeUiFactory.CoralCta,
                Color.white,
                20);
            _launchLabel = _launchButton.GetComponentInChildren<Text>();
            _launchButton.onClick.AddListener(LaunchSelectedWorld);

            _footerHint = RuntimeUiFactory.Label(
                root,
                "WorkshopFooterHint",
                "A/D · ←/→ · D-pad / Stick Browse Kingdoms   ·   Enter / Space / A Launch   ·   H Home",
                15,
                FontStyle.Bold,
                RuntimeUiFactory.InkMuted,
                TextAnchor.MiddleCenter);
            _footerHint.rectTransform.anchorMin = new Vector2(0.18f, 0.01f);
            _footerHint.rectTransform.anchorMax = new Vector2(0.82f, 0.048f);
        }

        private void RefreshAllUi()
        {
            var data = PlayerProgressSave.Current;
            if (_tierBadge != null)
            {
                _tierBadge.text = $"TIER {data.workshopTier}";
            }

            if (_statsLine != null)
            {
                _statsLine.text =
                    $"Worlds {data.completedWorldIds.Count}   ·   Inventions {data.unlockedInventionIds.Count}   ·   Wonders {data.claimedWonderIds.Count}   ·   Sparks {data.sparkCount}";
            }

            if (_inventionsList != null)
            {
                if (data.unlockedInventionIds.Count == 0)
                {
                    _inventionsList.text = "Workbench ready!\nExplore Rainbow Kingdom to build your first invention.";
                }
                else
                {
                    var pretty = new string[data.unlockedInventionIds.Count];
                    for (var i = 0; i < data.unlockedInventionIds.Count; i++)
                    {
                        pretty[i] = "• " + FormatInventionName(data.unlockedInventionIds[i]);
                    }

                    _inventionsList.text = string.Join("\n", pretty);
                }
            }

            RefreshWorldCarousel();
        }

        private static string FormatInventionName(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return "Craft Invention";
            return id switch
            {
                "boing_o_matic_turbo" => "Turbo Boing-O-Matic",
                "boing_o_matic" => "Boing-O-Matic",
                "craft_ribbon_bridge" => "Rainbow Ribbon Bridge",
                "pingline_spooler" => "Pingline Spooler",
                _ => System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(
                    id.Replace('_', ' ').ToLowerInvariant())
            };
        }

        private void RefreshWorldCarousel()
        {
            var worldName = worldSelect != null ? worldSelect.CurrentWorldName : "01 Rainbow Kingdom";
            var campaignTitle = worldSelect != null ? worldSelect.CurrentCampaignTitle : "01 / 10 \u00b7 Rainbow Kingdom";
            var playable = worldSelect == null || worldSelect.CurrentWorldIsPlayable;
            var level1Complete = PlayerProgressSave.HasCompletedWorld("RainbowWorld_Arrival");
            var routeUnlocked = worldSelect == null || worldSelect.CurrentWorldRouteUnlocked;

            if (_footerHint != null)
            {
                var browseLabel = level1Complete ? "Browse Routes" : "Browse Kingdoms";
                var confirmLabel = playable ? "Launch" : "Check Status";
                _footerHint.text = $"A/D · \u2190/\u2192 · D-pad / Stick {browseLabel}   ·   Enter / Space / A {confirmLabel}   ·   H Home";
                RuntimeUiFactory.SetBestFit(_footerHint, 10, 15);
            }

            if (_worldTitle != null)
            {
                _worldTitle.text = campaignTitle;
                _worldTitle.color = playable ? RuntimeUiFactory.InkLight : RuntimeUiFactory.InkMuted;
            }

            if (_routeStatusCaption != null)
            {
                var selectedLevel = worldSelect != null ? worldSelect.SelectedIndex + 1 : 1;
                if (!level1Complete)
                {
                    _routeStatusCaption.text = selectedLevel == 1
                        ? "LEVEL 1 HUB  ·  CLEAR THE FINALE TO REVEAL NINE SPACE ROUTES"
                        : "CLEAR LEVEL 1 TO REVEAL NINE SPACE ROUTES";
                }
                else if (selectedLevel == 1)
                {
                    _routeStatusCaption.text = "LEVEL 1 HUB  ·  NINE RAINBOW ROUTES OPEN THROUGH SPACE";
                }
                else
                {
                    _routeStatusCaption.text = playable
                        ? "RAINBOW ROUTE OPEN  ·  READY TO EXPLORE"
                        : "SPACE ROAD REVEALED  ·  DESTINATION NOT PLAYABLE YET";
                }
            }

            if (_worldStatusBadge != null && _worldStatusBg != null)
            {
                _worldStatusBadge.text = playable ? "READY" : routeUnlocked ? "ROAD REVEALED" : "LOCKED";
                _worldStatusBadge.color = playable ? RuntimeUiFactory.InkDark : RuntimeUiFactory.InkLight;
                _worldStatusBg.color = playable
                    ? RuntimeUiFactory.MintReady
                    : routeUnlocked
                        ? new Color(0.35f, 0.62f, 0.82f, 0.94f)
                        : new Color(0.32f, 0.36f, 0.52f, 0.9f);
            }

            if (_launchButton != null && _launchLabel != null)
            {
                RuntimeUiFactory.SetButtonColors(
                    _launchButton,
                    playable ? RuntimeUiFactory.CoralCta : new Color(0.28f, 0.31f, 0.45f, 0.9f));
                _launchLabel.text = playable
                    ? $"▶  LAUNCH  ·  {worldName}"
                    : routeUnlocked ? "DESTINATION NOT PLAYABLE YET" : "LOCKED UNTIL LEVEL 1 CLEAR";
            }
        }

        private void NudgeWorld(int direction)
        {
            worldSelect?.Nudge(direction);
            RefreshWorldCarousel();
        }

        private void LaunchSelectedWorld()
        {
            if (worldSelect != null)
            {
                worldSelect.ConfirmSelection();
            }
            else
            {
                SceneManager.LoadScene("RainbowWorld_Arrival");
            }
        }

        private void GoHome()
        {
            if (Application.CanStreamedLevelBeLoaded(homeSceneName))
            {
                SceneManager.LoadScene(homeSceneName);
            }
        }

        private static bool WasConfirmPressed()
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.JoystickButton0))
            {
                return true;
            }

            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
            {
                return true;
            }

            var pad = Gamepad.current;
            return pad != null && pad.buttonSouth.wasPressedThisFrame;
        }

        private static bool WasHomePressed()
        {
            if (Input.GetKeyDown(KeyCode.H))
            {
                return true;
            }

            var kb = Keyboard.current;
            return kb != null && kb.hKey.wasPressedThisFrame;
        }
    }
}
