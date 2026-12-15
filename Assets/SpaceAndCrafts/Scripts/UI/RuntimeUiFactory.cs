using System.Collections.Generic;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.InputSystem.UI;

namespace SpaceAndCrafts.UI
{
    /// <summary>
    /// Builds cohesive, playful Nintendo/Odyssey-inspired Screen Space UI at runtime.
    /// Provides procedural rounded 9-slice craft cards, drop shadows, pill buttons
    /// with proper highlight/focus/click sound feedback, and shared palette tokens.
    /// </summary>
    public static class RuntimeUiFactory
    {
        private struct TextSizing
        {
            public int fontSize;
            public int minSize;
            public int maxSize;
            public bool bestFit;
        }

        private static readonly Dictionary<Text, TextSizing> ScalableTexts = new();
        private static bool _textScaleHooksInitialized;
        private static float _textScale = 1f;

        // Shared Space & Crafts Storybook UI Palette
        public static readonly Color NavySurface = new(0.075f, 0.095f, 0.21f, 0.94f);
        public static readonly Color NavyDeep = new(0.045f, 0.06f, 0.145f, 0.96f);
        public static readonly Color NavyElevated = new(0.135f, 0.165f, 0.34f, 0.96f);
        public static readonly Color WarmGold = new(1f, 0.84f, 0.34f, 1f);
        public static readonly Color CoralCta = new(0.97f, 0.47f, 0.22f, 1f);
        public static readonly Color SkyCyan = new(0.44f, 0.90f, 1f, 1f);
        public static readonly Color SplatViolet = new(0.60f, 0.38f, 0.96f, 1f);
        public static readonly Color MintReady = new(0.36f, 0.90f, 0.66f, 1f);
        public static readonly Color InkLight = new(0.98f, 0.97f, 1f, 1f);
        public static readonly Color InkMuted = new(0.80f, 0.85f, 0.96f, 0.92f);
        public static readonly Color InkDark = new(0.09f, 0.08f, 0.18f, 1f);

        private static Sprite _circleSprite;
        private static Sprite _roundedCardSprite;
        private static Sprite _roundedPillSprite;
        private static Sprite _compactHudPanelSprite;
        private static Sprite[] _nordicHudCorners;
        private static Font _arrivalHudRegularFont;
        private static Font _arrivalHudBoldFont;

        public static Canvas EnsureOverlayCanvas(string name, int sortOrder = 100)
        {
            var existing = GameObject.Find(name);
            if (existing != null)
            {
                var c = existing.GetComponent<Canvas>();
                if (c != null)
                {
                    return c;
                }
            }

            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            // Screen Space - Camera so GameView / camera captures include the HUD (Overlay is invisible to Camera.Render).
            var cam = Camera.main;
            if (cam != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1.2f;
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }

            canvas.sortingOrder = sortOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            EnsureEventSystem();
            return canvas;
        }

        /// <summary>
        /// Creates a gameplay HUD canvas whose text keeps a readable pixel size on
        /// small viewports. Menus retain the shared reference-resolution scaler.
        /// </summary>
        public static Canvas EnsureGameplayHudCanvas(string name, int sortOrder = 100)
        {
            var canvas = EnsureOverlayCanvas(name, sortOrder);
            var scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.scaleFactor = ResponsiveGameplayHudScale.ScaleForHeight(Screen.height);
            }

            var driver = canvas.GetComponent<ResponsiveGameplayHudScale>();
            if (driver == null)
            {
                driver = canvas.gameObject.AddComponent<ResponsiveGameplayHudScale>();
            }

            driver.Bind(scaler);
            GameplayCinematicHudVisibility.RegisterGameplayCanvas(canvas);
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            var eventSystem = Object.FindAnyObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                var eventSystemObject = new GameObject("EventSystem");
                eventSystem = eventSystemObject.AddComponent<EventSystem>();
            }

            // Gameplay and UI navigation use the Input System package. A legacy
            // StandaloneInputModule can see mouse clicks but cannot reliably
            // drive the same Input System gamepad that opened the pause menu.
            // InputSystemUIInputModule assigns its keyboard, mouse, and gamepad
            // defaults automatically when added without serialized actions.
            if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
            {
                var legacyModule = eventSystem.GetComponent<StandaloneInputModule>();
                if (legacyModule != null)
                {
                    Object.Destroy(legacyModule);
                }

                eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        /// <summary>
        /// Gives a compact, runtime-built settings card a predictable four-way
        /// controller/keyboard focus graph. Directional neighbors are selected
        /// from the visible button positions, preferring the closest control
        /// along the requested axis while retaining left/right access to pairs.
        /// </summary>
        public static void ConfigureDirectionalNavigation(Transform root)
        {
            if (root == null) return;

            var buttons = root.GetComponentsInChildren<Button>(false);
            if (buttons == null || buttons.Length == 0) return;

            var positions = new Vector2[buttons.Length];
            for (var i = 0; i < buttons.Length; i++)
            {
                var rect = buttons[i] != null ? buttons[i].transform as RectTransform : null;
                positions[i] = rect != null
                    ? (Vector2)root.InverseTransformPoint(rect.TransformPoint(rect.rect.center))
                    : Vector2.zero;
            }

            for (var i = 0; i < buttons.Length; i++)
            {
                var button = buttons[i];
                if (button == null || !button.isActiveAndEnabled || !button.IsInteractable()) continue;

                var navigation = new Navigation { mode = Navigation.Mode.Explicit };
                navigation.selectOnUp = FindDirectionalNeighbor(i, Vector2.up, buttons, positions);
                navigation.selectOnDown = FindDirectionalNeighbor(i, Vector2.down, buttons, positions);
                navigation.selectOnLeft = FindDirectionalNeighbor(i, Vector2.left, buttons, positions);
                navigation.selectOnRight = FindDirectionalNeighbor(i, Vector2.right, buttons, positions);
                button.navigation = navigation;
            }
        }

        private static Button FindDirectionalNeighbor(int sourceIndex, Vector2 direction,
            Button[] buttons, Vector2[] positions)
        {
            var source = positions[sourceIndex];
            var perpendicular = new Vector2(-direction.y, direction.x);
            var bestScore = float.PositiveInfinity;
            Button best = null;

            for (var i = 0; i < buttons.Length; i++)
            {
                var candidate = buttons[i];
                if (i == sourceIndex || candidate == null || !candidate.isActiveAndEnabled
                    || !candidate.IsInteractable()) continue;

                var delta = positions[i] - source;
                var primaryDistance = Vector2.Dot(delta, direction);
                if (primaryDistance <= 0.001f) continue;

                var crossAxisDistance = Mathf.Abs(Vector2.Dot(delta, perpendicular));
                var score = primaryDistance + crossAxisDistance * 1.5f;
                if (score >= bestScore) continue;

                bestScore = score;
                best = candidate;
            }

            return best;
        }

        public static RectTransform Panel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = true;
            return rt;
        }

        public static RectTransform RoundedCard(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Color fillColor, Color borderColor, bool addShadow = true, bool pill = false)
        {
            var rt = Panel(parent, name, anchorMin, anchorMax, Vector2.zero, Vector2.zero, fillColor);
            var img = rt.GetComponent<Image>();
            ApplyRoundedSprite(img, pill);

            if (addShadow)
            {
                var shadow = rt.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0.02f, 0.03f, 0.09f, 0.55f);
                shadow.effectDistance = new Vector2(0f, -5f);
            }

            if (borderColor.a > 0.01f)
            {
                var outline = rt.gameObject.AddComponent<Outline>();
                outline.effectColor = borderColor;
                outline.effectDistance = new Vector2(2f, -2f);
            }

            return rt;
        }

        public static void ApplyRoundedSprite(Image image, bool pill = false)
        {
            if (image == null)
            {
                return;
            }

            var sprite = pill ? GetRoundedPillSprite() : GetRoundedCardSprite();
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = Image.Type.Sliced;
            }
        }

        public static Text Label(Transform parent, string name, string content, int fontSize, FontStyle style,
            Color color, TextAnchor align, bool wrap = true)
        {
            EnsureTextScaleHooks();
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var text = go.GetComponent<Text>();
            var usesBoldFace = style == FontStyle.Bold || style == FontStyle.BoldAndItalic;
            var regularFont = ArrivalHudRegularFont();
            var boldFont = usesBoldFace ? ArrivalHudBoldFont() : null;
            var customFont = usesBoldFace ? boldFont ?? regularFont : regularFont;
            text.font = customFont != null ? customFont : BuiltinFont();
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = boldFont != null
                ? style == FontStyle.BoldAndItalic ? FontStyle.Italic : FontStyle.Normal
                : style;
            text.color = color;
            text.alignment = align;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = wrap ? VerticalWrapMode.Overflow : VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            ScalableTexts[text] = new TextSizing
            {
                fontSize = fontSize,
                minSize = fontSize,
                maxSize = fontSize,
                bestFit = false
            };
            ApplyTextSizing(text, ScalableTexts[text]);
            return text;
        }

        public static void SetBestFit(Text text, int minSize, int maxSize)
        {
            if (text == null)
            {
                return;
            }

            EnsureTextScaleHooks();
            if (!ScalableTexts.TryGetValue(text, out var sizing))
            {
                sizing = new TextSizing
                {
                    fontSize = text.fontSize,
                    minSize = minSize,
                    maxSize = maxSize,
                    bestFit = true
                };
            }
            else
            {
                sizing.minSize = minSize;
                sizing.maxSize = maxSize;
                sizing.bestFit = true;
            }

            ScalableTexts[text] = sizing;
            ApplyTextSizing(text, sizing);
        }

        public static void SetBaseFontSize(Text text, int baseFontSize)
        {
            if (text == null)
            {
                return;
            }

            EnsureTextScaleHooks();
            baseFontSize = Mathf.Max(1, baseFontSize);
            if (!ScalableTexts.TryGetValue(text, out var sizing))
            {
                sizing = new TextSizing
                {
                    fontSize = baseFontSize,
                    minSize = baseFontSize,
                    maxSize = baseFontSize,
                    bestFit = false
                };
            }
            else
            {
                var oldBaseSize = Mathf.Max(1, sizing.fontSize);
                var minRatio = sizing.minSize / (float)oldBaseSize;
                var maxRatio = sizing.maxSize / (float)oldBaseSize;
                sizing.fontSize = baseFontSize;
                sizing.minSize = Mathf.Max(1, Mathf.RoundToInt(baseFontSize * minRatio));
                sizing.maxSize = Mathf.Max(sizing.minSize,
                    Mathf.RoundToInt(baseFontSize * maxRatio));
            }

            ScalableTexts[text] = sizing;
            ApplyTextSizing(text, sizing);
        }

        private static void EnsureTextScaleHooks()
        {
            if (_textScaleHooksInitialized)
            {
                return;
            }

            _textScaleHooksInitialized = true;
            _textScale = AccessibilityPreferences.TextScale;
            AccessibilityPreferences.TextScaleChanged -= ApplyTextScale;
            AccessibilityPreferences.TextScaleChanged += ApplyTextScale;
            SceneManager.sceneUnloaded -= ForgetSceneTexts;
            SceneManager.sceneUnloaded += ForgetSceneTexts;
        }

        private static void ApplyTextScale(float scale)
        {
            _textScale = Mathf.Clamp(scale, 1f, 2f);
            var dead = new List<Text>();
            foreach (var pair in ScalableTexts)
            {
                if (pair.Key == null)
                {
                    dead.Add(pair.Key);
                    continue;
                }

                ApplyTextSizing(pair.Key, pair.Value);
            }

            foreach (var text in dead)
            {
                ScalableTexts.Remove(text);
            }
        }

        private static void ApplyTextSizing(Text text, TextSizing sizing)
        {
            if (text == null)
            {
                return;
            }

            text.fontSize = Mathf.Max(1, Mathf.RoundToInt(sizing.fontSize * _textScale));
            if (sizing.bestFit)
            {
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = Mathf.Max(1, Mathf.RoundToInt(sizing.minSize * _textScale));
                text.resizeTextMaxSize = Mathf.Max(text.resizeTextMinSize,
                    Mathf.RoundToInt(sizing.maxSize * _textScale));
            }
        }

        private static void ForgetSceneTexts(Scene scene)
        {
            var dead = new List<Text>();
            foreach (var pair in ScalableTexts)
            {
                if (pair.Key == null || pair.Key.gameObject.scene == scene)
                {
                    dead.Add(pair.Key);
                }
            }

            foreach (var text in dead)
            {
                ScalableTexts.Remove(text);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTextScaleState()
        {
            AccessibilityPreferences.TextScaleChanged -= ApplyTextScale;
            SceneManager.sceneUnloaded -= ForgetSceneTexts;
            ScalableTexts.Clear();
            _textScaleHooksInitialized = false;
            _textScale = 1f;
        }

        public static void AddTextShadow(Text text, float offsetY = -2f, float alpha = 0.65f)
        {
            if (text == null)
            {
                return;
            }

            var shadow = text.GetComponent<Shadow>() ?? text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.03f, 0.04f, 0.12f, alpha);
            shadow.effectDistance = new Vector2(0f, offsetY);
        }

        public static Button MakeButton(Transform parent, string name, string label, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax, Color bg, Color fg, int fontSize = 22)
        {
            // Keep Image.color = Color.white so Button.colors controls the exact tint
            // (multiplying bg * bg caused unreadable dark-brown buttons!).
            var rt = Panel(parent, name, anchorMin, anchorMax, offsetMin, offsetMax, Color.white);
            var img = rt.GetComponent<Image>();
            ApplyRoundedSprite(img, pill: false);

            var shadow = rt.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.02f, 0.03f, 0.10f, 0.48f);
            shadow.effectDistance = new Vector2(0f, -4f);

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            SetButtonColors(btn, bg);
            btn.onClick.AddListener(TempSfxPlayer.PlayUiClick);

            var text = Label(rt, "Label", label, fontSize, FontStyle.Bold, fg, TextAnchor.MiddleCenter, false);
            SetBestFit(text, Mathf.Max(10, Mathf.RoundToInt(fontSize * 0.7f)), fontSize);
            var trt = text.rectTransform;
            trt.offsetMin = new Vector2(18f, 6f);
            trt.offsetMax = new Vector2(-18f, -6f);
            text.raycastTarget = false;
            return btn;
        }

        public static void SetButtonColors(Button btn, Color baseColor)
        {
            if (btn == null)
            {
                return;
            }

            if (btn.targetGraphic != null)
            {
                btn.targetGraphic.color = Color.white;
            }

            var colors = btn.colors;
            colors.normalColor = baseColor;
            colors.highlightedColor = Color.Lerp(baseColor, Color.white, 0.20f);
            colors.pressedColor = Color.Lerp(baseColor, Color.black, 0.14f);
            colors.selectedColor = Color.Lerp(baseColor, Color.white, 0.16f);
            colors.disabledColor = new Color(baseColor.r * 0.6f, baseColor.g * 0.6f, baseColor.b * 0.6f, 0.55f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
        }

        public static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static void SetCircleImage(Image image)
        {
            if (image == null)
            {
                return;
            }

            if (_circleSprite == null)
            {
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "RuntimeUi_Circle",
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                var pixels = new Color[size * size];
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        var dx = (x + 0.5f - size * 0.5f) / (size * 0.5f);
                        var dy = (y + 0.5f - size * 0.5f) / (size * 0.5f);
                        var distance = Mathf.Sqrt(dx * dx + dy * dy);
                        var alpha = Mathf.Clamp01((1f - distance) * size * 0.5f);
                        pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                    }
                }

                texture.SetPixels(pixels);
                texture.Apply(false, true);
                _circleSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
                _circleSprite.name = "RuntimeUi_Circle";
                _circleSprite.hideFlags = HideFlags.HideAndDontSave;
            }

            image.sprite = _circleSprite;
        }

        /// <summary>
        /// Applies a warm, rounded storybook craft frame with illustrated corner accents
        /// over a rich deep-indigo backdrop so in-game HUD cards feel playful and crisp.
        /// </summary>
        public static void ApplyNordicHudFrame(Image image, float opacity = 0.90f, float cornerScale = 1f)
        {
            if (image == null)
            {
                return;
            }

            if (_nordicHudCorners == null)
            {
                var texture = Resources.Load<Texture2D>("UI/arrival-hud-frame");
                if (texture == null)
                {
                    ApplyCompactHudFrame(image, opacity);
                    return;
                }

                const int cornerWidth = 250;
                const int cornerHeight = 230;
                const float pixelsPerUiUnit = 6f;
                _nordicHudCorners = new[]
                {
                    Sprite.Create(texture, new Rect(0, texture.height - cornerHeight, cornerWidth, cornerHeight),
                        new Vector2(0f, 1f), pixelsPerUiUnit, 0, SpriteMeshType.FullRect),
                    Sprite.Create(texture, new Rect(texture.width - cornerWidth, texture.height - cornerHeight, cornerWidth, cornerHeight),
                        new Vector2(1f, 1f), pixelsPerUiUnit, 0, SpriteMeshType.FullRect),
                    Sprite.Create(texture, new Rect(0, 0, cornerWidth, cornerHeight),
                        new Vector2(0f, 0f), pixelsPerUiUnit, 0, SpriteMeshType.FullRect),
                    Sprite.Create(texture, new Rect(texture.width - cornerWidth, 0, cornerWidth, cornerHeight),
                        new Vector2(1f, 0f), pixelsPerUiUnit, 0, SpriteMeshType.FullRect)
                };

                var names = new[] { "NordicCorner_TopLeft", "NordicCorner_TopRight", "NordicCorner_BottomLeft", "NordicCorner_BottomRight" };
                for (var i = 0; i < _nordicHudCorners.Length; i++)
                {
                    _nordicHudCorners[i].name = names[i] + "Sprite";
                    _nordicHudCorners[i].hideFlags = HideFlags.HideAndDontSave;
                }
            }

            ApplyCompactHudFrame(image, opacity);

            var anchors = new[] { new Vector2(0f, 1f), Vector2.one, Vector2.zero, new Vector2(1f, 0f) };
            var insets = new[] { new Vector2(4f, -4f), new Vector2(-4f, -4f), new Vector2(4f, 4f), new Vector2(-4f, 4f) };
            for (var i = 0; i < _nordicHudCorners.Length; i++)
            {
                var cornerName = $"NordicCorner_{i}";
                var corner = image.transform.Find(cornerName);
                if (corner == null)
                {
                    var go = new GameObject(cornerName, typeof(RectTransform), typeof(Image));
                    corner = go.transform;
                    corner.SetParent(image.transform, false);
                }

                var rect = (RectTransform)corner;
                rect.anchorMin = anchors[i];
                rect.anchorMax = anchors[i];
                rect.pivot = anchors[i];
                rect.anchoredPosition = insets[i];
                rect.sizeDelta = new Vector2(36f, 33f) * Mathf.Clamp01(cornerScale);
                var cornerImage = corner.GetComponent<Image>();
                cornerImage.sprite = _nordicHudCorners[i];
                cornerImage.type = Image.Type.Simple;
                cornerImage.preserveAspect = true;
                cornerImage.color = new Color(1f, 0.96f, 0.85f, 0.88f);
                cornerImage.raycastTarget = false;
                corner.SetAsLastSibling();
            }
        }

        /// <summary>
        /// Draws a clean rounded craft card frame for compact in-game HUD pills.
        /// Keeps the root transparent so HUD scripts can animate tint safely.
        /// </summary>
        public static void ApplyCompactHudFrame(Image image, float opacity = 0.94f)
        {
            if (image == null)
            {
                return;
            }

            image.sprite = null;
            image.type = Image.Type.Simple;
            image.color = Color.clear;
            image.raycastTarget = false;

            var root = image.transform;
            var background = root.Find("CompactFrame_Background");
            if (background == null)
            {
                var backplate = new GameObject("CompactFrame_Background", typeof(RectTransform), typeof(Image));
                background = backplate.transform;
                background.SetParent(root, false);
                var rect = (RectTransform)background;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }

            var backgroundImage = background.GetComponent<Image>();
            ApplyRoundedSprite(backgroundImage, pill: false);
            backgroundImage.color = new Color(0.08f, 0.11f, 0.24f, Mathf.Clamp01(opacity));
            backgroundImage.raycastTarget = false;
            background.SetAsFirstSibling();

            var shadow = background.GetComponent<Shadow>() ?? background.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.015f, 0.02f, 0.08f, 0.55f);
            shadow.effectDistance = new Vector2(0f, -4f);

            var outline = background.GetComponent<Outline>() ?? background.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.98f, 0.86f, 0.52f, 0.55f);
            outline.effectDistance = new Vector2(2f, -2f);
        }

        private static Sprite GetRoundedCardSprite()
        {
            if (_roundedCardSprite == null)
            {
                _roundedCardSprite = CreateRoundedRectSprite("RuntimeUi_RoundedCard", 64, 16);
            }

            return _roundedCardSprite;
        }

        private static Sprite GetRoundedPillSprite()
        {
            if (_roundedPillSprite == null)
            {
                _roundedPillSprite = CreateRoundedRectSprite("RuntimeUi_RoundedPill", 64, 28);
            }

            return _roundedPillSprite;
        }

        private static Sprite CreateRoundedRectSprite(string name, int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color[size * size];
            var r = Mathf.Clamp(radius, 4, size / 2 - 2);
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var cx = Mathf.Clamp(x + 0.5f, r, size - r);
                    var cy = Mathf.Clamp(y + 0.5f, r, size - r);
                    var dx = (x + 0.5f) - cx;
                    var dy = (y + 0.5f) - cy;
                    var dist = Mathf.Sqrt(dx * dx + dy * dy);
                    var alpha = Mathf.Clamp01(r - dist + 0.5f);
                    // Subtle vertical soft-craft sheen (brighter top, slightly deeper bottom)
                    var v = y / (float)(size - 1);
                    var shade = Mathf.Lerp(0.92f, 1.04f, v);
                    px[y * size + x] = new Color(shade, shade, shade, alpha);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            var border = new Vector4(r, r, r, r);
            var sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            sprite.name = name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static Font BuiltinFont()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            return font;
        }

        private static Font ArrivalHudRegularFont()
        {
            if (_arrivalHudRegularFont == null)
            {
                _arrivalHudRegularFont = Resources.Load<Font>("UI/Fonts/AtkinsonHyperlegible-Regular");
            }

            return _arrivalHudRegularFont;
        }

        private static Font ArrivalHudBoldFont()
        {
            if (_arrivalHudBoldFont == null)
            {
                _arrivalHudBoldFont = Resources.Load<Font>("UI/Fonts/AtkinsonHyperlegible-Bold");
            }

            return _arrivalHudBoldFont;
        }

        private static Sprite CompactHudPanelSprite()
        {
            if (_compactHudPanelSprite != null)
            {
                return _compactHudPanelSprite;
            }

            var texture = Resources.Load<Texture2D>("UI/arrival-hud-frame");
            if (texture == null || texture.width < 800 || texture.height < 500)
            {
                return null;
            }

            const int horizontalInset = 250;
            const int verticalInset = 210;
            var rect = new Rect(
                horizontalInset,
                verticalInset,
                texture.width - horizontalInset * 2,
                texture.height - verticalInset * 2);
            _compactHudPanelSprite = Sprite.Create(
                texture,
                rect,
                new Vector2(0.5f, 0.5f),
                6f,
                0,
                SpriteMeshType.FullRect);
            _compactHudPanelSprite.name = "ArrivalHud_PaintedFabricCenter";
            _compactHudPanelSprite.hideFlags = HideFlags.HideAndDontSave;
            return _compactHudPanelSprite;
        }
    }
}
