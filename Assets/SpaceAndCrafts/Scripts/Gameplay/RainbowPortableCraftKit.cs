using System.Collections.Generic;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceAndCrafts.Gameplay
{
    public sealed class RainbowPortableCraftKit : MonoBehaviour
    {
        private const int Limit = 12;
        private readonly List<GameObject> placed = new();
        private readonly List<PortableCraftRecord> placedRecords = new();
        private SplatMotor motor;
        private SplatInputReader input;
        private SplatInteractor interactor;
        private Camera view;
        private GameObject preview;
        private Renderer previewRenderer;
        private GameObject directionGuide;
        private LineRenderer launchArc;
        private Material launchArcMaterial;
        private bool interactorEnabled;
        private float yaw;
        private float placementTurn;
        private float placementDistance = 3.5f;
        private float placementBaseYaw;
        private int beganFrame;
        private GameplayPauseMenu pauseMenu;
        private bool pauseWasEnabled;
        private MaterialPropertyBlock previewColors;
        private GUIStyle hudTitle, hudBody;
        private Texture2D hudBackground;
        public bool IsPlacing { get; private set; }
        public bool PreviewValid { get; private set; }
        public string PlacementHint { get; private set; }
        public string SelectedId { get; private set; }
        public Vector3 PreviewPosition { get; private set; }
        public float PreviewYaw => yaw;
        public int PlacementCount => placed.Count;
        public bool OwnsPlacement(Transform candidate)
        {
            if (candidate == null) return false;
            foreach (var item in placed)
                if (item != null && (candidate == item.transform || candidate.IsChildOf(item.transform))) return true;
            return false;
        }
        public const string RelocateLastCommand = "__relocate_last";
        public const string RelocateCommandPrefix = "__relocate:";
        public int ManagedCount => placedRecords.Count;
        public GameObject PlacementObjectAt(int index) => index >= 0 && index < placed.Count ? placed[index] : null;
        public string PlacementIdAt(int index) => index >= 0 && index < placedRecords.Count ? placedRecords[index].id : null;
        public Vector3 PlacementPositionAt(int index) => index >= 0 && index < placedRecords.Count ? placedRecords[index].position : Vector3.zero;
        private PortableCraftRecord relocating;
        private bool startingRelocation;
        public bool CanRemovePlacement => !IsPlacing && placed.Count > 0 && placedRecords.Count == placed.Count;

        public static RainbowPortableCraftKit Create(Transform parent)
        {
            if (parent == null) return null;
            var existing = parent.Find("RainbowPortableCraftKit");
            if (existing != null) return existing.GetComponent<RainbowPortableCraftKit>();
            var go = new GameObject("RainbowPortableCraftKit");
            go.transform.SetParent(parent, true);
            return go.AddComponent<RainbowPortableCraftKit>();
        }

        public static bool Supports(string id) => id == "rainbow_windcloth_lift"
            || id == "rainbow_spring_span" || id == RainbowFieldPairInventions.SlingId
            || id == RainbowFieldPairInventions.JetId || id == RainbowFieldPairInventions.PrismId
            || id == RainbowMagnetReel.Id || id == RainbowMagneticPuck.PortableId || id == RainbowPortableIronSocket.Id;

        // The same saved invention unlock drives both the field table and placement.
        public static bool IsUnlocked(string id, LevelSession session)
            => Supports(id) && session != null && session.HasInvention(
                id == RainbowMagneticPuck.PortableId || id == RainbowPortableIronSocket.Id ? RainbowMagnetReel.Id : id);

        private string SceneId => gameObject.scene.name;

        private void Start()
        {
            if (!PlayerProgressSave.ShouldRestoreSessionProgress) return;
            foreach (var record in PlayerProgressSave.Current.portableCrafts)
            {
                if (record == null || PlayerProgressSave.PortableSceneId(record) != SceneId
                    || !Supports(record.id) || placed.Count >= Limit
                    || !Finite(record.position.x) || !Finite(record.position.y) || !Finite(record.position.z)
                    || !Finite(record.yaw)) continue;
                Spawn(record);
            }
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        public bool BeginPlacement(string id)
        {
            if (id == RelocateLastCommand || (id != null && id.StartsWith(RelocateCommandPrefix, System.StringComparison.Ordinal)))
            {
                if (!CanRemovePlacement) return false;
                int index = placedRecords.Count - 1;
                if (id != RelocateLastCommand && !int.TryParse(id.Substring(RelocateCommandPrefix.Length), out index)) return false;
                if (index < 0 || index >= placedRecords.Count) return false;
                var last = placedRecords[index];
                startingRelocation = true;
                bool began = BeginPlacement(last.id);
                startingRelocation = false;
                if (!began) return false;
                relocating = last;
                return true;
            }
            if (IsPlacing || !Supports(id)) return false;
            var session = FindAnyObjectByType<LevelSession>();
            if (!IsUnlocked(id, session) || (placed.Count >= Limit && !startingRelocation)) return false;
            motor = FindAnyObjectByType<SplatMotor>();
            if (motor == null) return false;
            input = motor.GetComponent<SplatInputReader>();
            interactor = motor.GetComponent<SplatInteractor>();
            view = Camera.main;
            if (input == null || view == null) return false;
            SelectedId = id;
            placementTurn = 0f;
            placementDistance = 3.5f;
            var initialForward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
            if (initialForward.sqrMagnitude < .1f) initialForward = motor.transform.forward;
            placementBaseYaw = Quaternion.LookRotation(initialForward).eulerAngles.y;
            IsPlacing = true;
            beganFrame = Time.frameCount;
            interactorEnabled = interactor != null && interactor.enabled;
            if (interactorEnabled) interactor.enabled = false;
            pauseMenu = FindAnyObjectByType<GameplayPauseMenu>();
            pauseWasEnabled = pauseMenu != null && pauseMenu.enabled;
            if (pauseWasEnabled) pauseMenu.enabled = false;
            preview = GameObject.CreatePrimitive(SelectedId == "rainbow_spring_span"
                ? PrimitiveType.Cube : PrimitiveType.Cylinder);
            preview.name = "Portable craft placement preview";
            preview.GetComponent<Collider>().enabled = false;
            previewRenderer = preview.GetComponent<Renderer>();
            // Primitive default materials can be unsupported in URP/WebGL.
            // Share the game's compatible surface before applying the validity tint.
            var previewSurface = SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate;
            if (previewSurface != null) previewRenderer.sharedMaterial = previewSurface;
            if (SelectedId == RainbowFieldPairInventions.JetId || SelectedId == RainbowFieldPairInventions.SlingId
                || SelectedId == "rainbow_windcloth_lift") CreateDirectionGuide();
            UpdatePreview();
            return true;
        }

        // A ground arrow shows the launch direction before the craft is committed.
        private void CreateDirectionGuide()
        {
            directionGuide = new GameObject("Craft launch direction");
            if (SelectedId == RainbowFieldPairInventions.JetId)
            {
                var arc = new GameObject("Predicted launch trajectory");
                arc.transform.SetParent(directionGuide.transform, false);
                launchArc = arc.AddComponent<LineRenderer>();
                launchArc.useWorldSpace = false;
                launchArc.positionCount = 17;
                launchArc.startWidth = .055f;
                launchArc.endWidth = .025f;
                launchArc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                launchArc.receiveShadows = false;
                var shader = Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    launchArcMaterial = new Material(shader);
                    launchArc.sharedMaterial = launchArcMaterial;
                    launchArc.startColor = new Color(.35f, .95f, .85f, .85f);
                    launchArc.endColor = new Color(.35f, .95f, .85f, .2f);
                }
                var velocity = new Vector3(0, 6f, 12f);
                // Approximate the first half-second of flight in local space.
                for (int i = 0; i < 17; i++)
                {
                    float t = i / 16f * .5f;
                    launchArc.SetPosition(i, velocity * t + Vector3.down * (4.9f * t * t)
                        + Vector3.up * .12f);
                }
            }
            var surface = SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate;
            var color = new Color(.35f, .95f, .85f);
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            for (int i = 0; i < 3; i++)
            {
                var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
                piece.transform.SetParent(directionGuide.transform, false);
                var collider = piece.GetComponent<Collider>();
                if (collider != null) collider.enabled = false;
                if (i == 0)
                {
                    piece.transform.localPosition = new Vector3(0, 0, .35f);
                    piece.transform.localScale = new Vector3(.12f, .035f, 1.15f);
                }
                else
                {
                    float side = i == 1 ? -1f : 1f;
                    piece.transform.localPosition = new Vector3(side * .22f, 0, .78f);
                    piece.transform.localRotation = Quaternion.Euler(0, side * -42f, 0);
                    piece.transform.localScale = new Vector3(.12f, .035f, .65f);
                }
                var renderer = piece.GetComponent<Renderer>();
                if (surface != null) renderer.sharedMaterial = surface;
                renderer.SetPropertyBlock(block);
            }
        }

        private void Update()
        {
            if (!IsPlacing) return;
            if (motor == null || input == null || view == null) { CancelPlacement(); return; }
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if ((keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                || (pad != null && pad.buttonEast.wasPressedThisFrame))
            { CancelPlacement(); return; }
            // Rotate the device independently of the camera so its launch direction
            // and the span endpoints can be adjusted without moving Splat.
            int turn = 0;
            if (keyboard != null)
            {
                if (keyboard.zKey.wasPressedThisFrame) turn--;
                if (keyboard.xKey.wasPressedThisFrame) turn++;
            }
            if (pad != null)
            {
                if (pad.dpad.left.wasPressedThisFrame) turn--;
                if (pad.dpad.right.wasPressedThisFrame) turn++;
            }
            if (turn != 0) placementTurn = Mathf.Repeat(placementTurn + turn * 15f, 360f);
            int distanceStep = 0;
            if (pad != null)
            {
                if (pad.dpad.up.wasPressedThisFrame) distanceStep++;
                if (pad.dpad.down.wasPressedThisFrame) distanceStep--;
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 1f) distanceStep += scroll > 0f ? 1 : -1;
            }
            if (distanceStep != 0)
                placementDistance = Mathf.Clamp(placementDistance + distanceStep * .75f, 2f, 7f);
            UpdatePreview();
            if (Time.frameCount > beganFrame + 1 && input.InteractPressedThisFrame) ConfirmPlacement();
        }

        private void UpdatePreview()
        {
            PlacementHint = "Move to clear, level ground.";
            var forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .1f) forward = motor.transform.forward;
            yaw = placementBaseYaw + placementTurn;
            var p = motor.transform.position + forward * placementDistance;
            bool span = SelectedId == "rainbow_spring_span";
            Quaternion rotation = Quaternion.Euler(0, yaw, 0);
            if (span)
            {
                PreviewValid = SpanEnds(p, yaw, out var a, out var b);
                PlacementHint = PreviewValid ? "Both banks support the span." : "Aim across two level banks with room for the deck.";
                PreviewPosition = PreviewValid ? (a + b) * .5f : p;
                if (PreviewValid) rotation = Quaternion.LookRotation(b - a, Vector3.up);
                preview.transform.position = PreviewPosition + Vector3.up * .04f;
                preview.transform.rotation = rotation;
                preview.transform.localScale = new Vector3(1.3f, .08f, 5.6f);
            }
            else
            {
                PreviewValid = Physics.Raycast(p + Vector3.up * 8f, Vector3.down, out var hit, 16f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore);
                PreviewPosition = PreviewValid ? hit.point : p;
                if (PreviewValid)
                {
                    PreviewValid = hit.normal.y >= .88f && ClearAt(PreviewPosition);
                    PlacementHint = hit.normal.y < .88f ? "Find flatter ground."
                        : !PreviewValid ? "Move away from obstacles."
                        : SelectedId == RainbowFieldPairInventions.JetId ? "Spray to launch along the arrow."
                        : SelectedId == RainbowFieldPairInventions.SlingId ? "Step on the sling to launch along the arrow."
                        : SelectedId == "rainbow_windcloth_lift" ? "Step onto the lift to rise along the arrow."
                        : SelectedId == RainbowFieldPairInventions.PrismId ? "Spray the beacon to light its spectrum."
                        : SelectedId == RainbowPortableIronSocket.Id ? "Place a puck on the ring to power it."
                        : SelectedId == RainbowMagneticPuck.PortableId ? "Spray to push; place a reel nearby to pull."
                        : SelectedId == RainbowMagnetReel.Id ? "Place near an iron puck to pull it."
                        : "Level ground supports the invention.";
                }
                preview.transform.position = PreviewPosition + Vector3.up * .07f;
                preview.transform.rotation = rotation;
                float diameter = SelectedId == RainbowMagneticPuck.PortableId ? .8f : 1.5f;
                preview.transform.localScale = new Vector3(diameter, .045f, diameter);
            }
            if (directionGuide != null)
            {
                directionGuide.SetActive(PreviewValid);
                directionGuide.transform.SetPositionAndRotation(PreviewPosition + Vector3.up * .12f, rotation);
            }
            var block = previewColors ??= new MaterialPropertyBlock();
            var color = PreviewValid ? new Color(.18f,.95f,.55f) : new Color(1f,.23f,.18f);
            block.SetColor("_BaseColor", color); block.SetColor("_Color", color);
            previewRenderer.SetPropertyBlock(block);
        }

        private bool ClearAt(Vector3 p)
        {
            // Reels have no solid collider, so reserve their footprint explicitly.
            foreach (var item in placed)
            {
                if (item == null || (item.GetComponent<RainbowMagnetReel>() == null
                    && item.GetComponent<RainbowPortableIronSocket>() == null)) continue;
                Vector3 offset = item.transform.position - p;
                if (Mathf.Abs(offset.y) < 1.5f && Vector3.ProjectOnPlane(offset, Vector3.up).sqrMagnitude < 1.44f)
                    return false;
            }
            foreach (var c in Physics.OverlapSphere(p + Vector3.up * .85f, .65f, ~0, QueryTriggerInteraction.Collide))
            {
                if (motor != null && c.transform.IsChildOf(motor.transform)) continue;
                // Ordinary triggers do not obstruct placement. Field loads and
                // reels do, so players cannot stack overlapping targets.
                if (c.isTrigger && c.GetComponentInParent<RainbowMagneticPuck>() == null
                    && c.GetComponentInParent<RainbowMagnetReel>() == null
                    && c.GetComponentInParent<RainbowPortableIronSocket>() == null) continue;
                return false;
            }
            return true;
        }

        private bool SpanEnds(Vector3 p, float angle, out Vector3 a, out Vector3 b)
        {
            var dir = Quaternion.Euler(0, angle, 0) * Vector3.forward;
            a = p - dir * 2.8f; b = p + dir * 2.8f;
            if (!Physics.Raycast(a + Vector3.up * 4f, Vector3.down, out var ha, 8f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                || !Physics.Raycast(b + Vector3.up * 4f, Vector3.down, out var hb, 8f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                || ha.normal.y < .88f || hb.normal.y < .88f || Mathf.Abs(ha.point.y - hb.point.y) > .8f)
                return false;
            a = ha.point + Vector3.up * .12f; b = hb.point + Vector3.up * .12f;
            // The middle may be a depression. Only terrain rising into the deck is unsafe.
            for (int i = 1; i < 8; i++)
            {
                var deck = Vector3.Lerp(a, b, i / 8f);
                if (Physics.Raycast(deck + Vector3.up * 5f, Vector3.down, out var ground, 10f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                    && ground.point.y > deck.y - .04f) return false;
            }
            var center = (a + b) * .5f + Vector3.up * .55f;
            var rotation = Quaternion.LookRotation(b - a, Vector3.up);
            foreach (var collider in Physics.OverlapBox(center, new Vector3(.62f, .32f, 1.75f),
                rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                if (motor != null && collider.transform.IsChildOf(motor.transform)) continue;
                return false;
            }
            return true;
        }

        public bool ConfirmPlacement()
        {
            if (!IsPlacing || view == null || motor == null) return false;
            UpdatePreview();
            if (!PreviewValid || (relocating == null && placed.Count >= Limit)) return false;
            var record = new PortableCraftRecord { id = SelectedId, sceneId = SceneId, position = PreviewPosition, yaw = yaw,
                prismLit = relocating != null && relocating.prismLit };
            if (SelectedId == "rainbow_spring_span")
            {
                if (!SpanEnds(PreviewPosition, yaw, out var a, out var b)) return false;
                record.hasSpanEnds = true; record.spanStart = a; record.spanEnd = b;
            }
            if (SelectedId == RainbowMagneticPuck.PortableId) record.position += Vector3.up * .32f;
            int replacementIndex = -1;
            if (relocating != null)
            {
                // Keep the old placement intact until the replacement is saved.
                int index = placedRecords.IndexOf(relocating);
                replacementIndex = index;
                if (index < 0 || !PlayerProgressSave.ReplacePortableCraft(relocating, record)) return false;
                if (placed[index] != null) Destroy(placed[index]);
                placed.RemoveAt(index);
                placedRecords.RemoveAt(index);
            }
            else if (!PlayerProgressSave.RecordPortableCraft(record)) return false;
            Spawn(record);
            if (replacementIndex >= 0 && placedRecords.Count > replacementIndex)
            {
                int end = placedRecords.Count - 1;
                var obj = placed[end];
                placed.RemoveAt(end);
                placedRecords.RemoveAt(end);
                placed.Insert(replacementIndex, obj);
                placedRecords.Insert(replacementIndex, record);
            }
            CancelPlacement();
            return true;
        }

#if UNITY_EDITOR
        // Isolated acceptance only. Uses the same managed objects as restored placements.
        public PortableCraftRecord StagePlacementForAcceptance(string id, Vector3 position, float yaw = 0f)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || !Supports(id) || placed.Count >= Limit)
                return null;
            var record = new PortableCraftRecord { id = id, sceneId = SceneId, position = position, yaw = yaw };
            if (id == "rainbow_spring_span")
            {
                record.hasSpanEnds = true;
                Vector3 axis = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                record.spanStart = position - axis * 2f;
                record.spanEnd = position + axis * 2f;
            }
            int before = placed.Count;
            Spawn(record);
            return placed.Count == before + 1 ? record : null;
        }

        public void ClearStagedPlacementForAcceptance(PortableCraftRecord record)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || record == null) return;
            int index = placedRecords.IndexOf(record);
            if (index < 0) return;
            if (placed[index] != null) Destroy(placed[index]);
            placed.RemoveAt(index);
            placedRecords.RemoveAt(index);
        }
#endif

        private void Spawn(PortableCraftRecord record)
        {
            string id = record.id;
            Vector3 p = record.position;
            float angle = record.yaw;
            var go = new GameObject("Placed " + id);
            go.SetActive(false);
            go.transform.SetParent(transform, true);
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(0, angle, 0));
            if (id == "rainbow_spring_span")
            {
                Vector3 a = record.spanStart, b = record.spanEnd;
                if (!record.hasSpanEnds && !SpanEnds(p, angle, out a, out b)) { Destroy(go); return; }
                if (!Finite(a.x) || !Finite(a.y) || !Finite(a.z) || !Finite(b.x)
                    || !Finite(b.y) || !Finite(b.z) || (b-a).sqrMagnitude < 1f) { Destroy(go); return; }
                var bridge = go.AddComponent<CraftBridgeContraption>();
                bridge.SetInventionId(id); bridge.ConfigureSpan(a,b);
                go.SetActive(true); bridge.Deploy(true);
            }
            else if (id == RainbowFieldPairInventions.JetId)
            {
                go.AddComponent<RainbowPressureJet>().BindPortableRecord(record);
                go.SetActive(true);
            }
            else if (id == RainbowPortableIronSocket.Id)
            {
                go.AddComponent<RainbowPortableIronSocket>();
                go.SetActive(true);
            }
            else if (id == RainbowMagneticPuck.PortableId)
            {
                var puck = go.AddComponent<RainbowMagneticPuck>();
                puck.BindPortableRecord(record);
                RainbowPortablePuckVisual.Create(go.transform);
                go.SetActive(true);
            }
            else if (id == RainbowMagnetReel.Id)
            {
                go.AddComponent<RainbowMagnetReel>();
                go.SetActive(true);
            }
            else if (id == RainbowFieldPairInventions.PrismId)
            {
                var beacon = go.AddComponent<RainbowPrismBeacon>();
                beacon.IsPortable = true;
                beacon.BindPortableRecord(record);
                go.SetActive(true);
            }
            else
            {
                var trigger = go.AddComponent<SphereCollider>();
                trigger.isTrigger = true; trigger.radius = 1.35f; trigger.center = Vector3.up * .9f;
                var lift = go.AddComponent<CraftPinwheelBoost>();
                lift.SetInventionId(id);
                go.SetActive(true);
                if (id == RainbowFieldPairInventions.SlingId)
                {
                    RainbowFieldPairPresentation.HideDefaultVisuals(go.transform);
                    RainbowFieldPairPresentation.Create(go.transform, false).SetActiveResult(true);
                }
            }
            placed.Add(go);
            placedRecords.Add(record);
        }

        public bool RemoveLastPlacement()
        {
            return RemovePlacementAt(placed.Count - 1);
        }

        public bool RemovePlacementAt(int index)
        {
            if (!CanRemovePlacement || index < 0 || index >= placed.Count) return false;
            if (!PlayerProgressSave.RemovePortableCraft(placedRecords[index])) return false;
            if (placed[index] != null) Destroy(placed[index]);
            placed.RemoveAt(index);
            placedRecords.RemoveAt(index);
            return true;
        }

        public void CancelPlacement()
        {
            relocating = null;
            IsPlacing = false; PreviewValid = false; SelectedId = null;
            if (preview != null) Destroy(preview);
            preview = null; previewRenderer = null;
            if (directionGuide != null) Destroy(directionGuide);
            directionGuide = null;
            launchArc = null;
            if (launchArcMaterial != null) Destroy(launchArcMaterial);
            launchArcMaterial = null;
            if (interactorEnabled && interactor != null) interactor.enabled = true;
            interactorEnabled = false;
            if (pauseWasEnabled && pauseMenu != null) StartCoroutine(RestorePauseNextFrame());
        }

        private IEnumerator RestorePauseNextFrame()
        {
            // Let the cancel press pass before allowing the pause toggle again.
            yield return null;
            if (!IsPlacing && pauseMenu != null && pauseWasEnabled) pauseMenu.enabled = true;
            pauseWasEnabled = false;
        }

        private void OnGUI()
        {
            if (!IsPlacing || input == null) return;
            if (hudBackground == null)
            {
                hudBackground = new Texture2D(1, 1);
                hudBackground.SetPixel(0, 0, new Color(.035f, .06f, .15f, .94f));
                hudBackground.Apply();
            }
            float scale = AccessibilityPreferences.TextScale;
            if (hudTitle == null)
            {
                hudTitle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                hudBody = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            }
            hudTitle.fontSize = Mathf.RoundToInt(20 * scale);
            hudTitle.normal.textColor = PreviewValid ? new Color(.4f, 1f, .72f) : new Color(1f, .57f, .42f);
            hudBody.fontSize = Mathf.RoundToInt(16 * scale);
            hudBody.normal.textColor = Color.white;
            float width = Mathf.Min(Screen.width - 16f, 520f * scale);
            var box = new Rect((Screen.width - width) * .5f, 12f, width, 136f * scale);
            GUI.DrawTexture(box, hudBackground);
            string title = SelectedId == "rainbow_spring_span" ? "Spring Span"
                : SelectedId == RainbowFieldPairInventions.JetId ? "Pressure Jet"
                : SelectedId == RainbowFieldPairInventions.PrismId ? "Prism Beacon"
                : SelectedId == RainbowFieldPairInventions.SlingId ? "Elastic Sling"
                : SelectedId == RainbowPortableIronSocket.Id ? "Iron Socket"
                : SelectedId == RainbowMagneticPuck.PortableId ? "Iron Puck"
                : SelectedId == RainbowMagnetReel.Id ? "Magnet Reel" : "Windcloth Lift";
            string interact = input.GetBindingHint("Interact", input.ActiveBindingGroup);
            if (string.IsNullOrWhiteSpace(interact)) interact = "Interact";
            string cancel = input.ActiveBindingGroup == "Gamepad" ? "B / Circle" : "Esc";
            GUI.Label(new Rect(box.x + 8, box.y + 3, width - 16, 34 * scale),
                (relocating != null ? "Move " : "") + title + (PreviewValid ? " - Clear ground" : " - Cannot place here"), hudTitle);
            GUI.Label(new Rect(box.x + 8, box.y + 34 * scale, width - 16, 38 * scale),
                PlacementHint, hudBody);
            string rotate = input.ActiveBindingGroup == "Gamepad" ? "D-pad L/R" : "Z / X";
            GUI.Label(new Rect(box.x + 8, box.y + 70 * scale, width - 16, 38 * scale),
                rotate + " rotate · " + interact + " place · " + cancel + " cancel", hudBody);
            string distance = input.ActiveBindingGroup == "Gamepad" ? "D-pad U/D" : "Scroll";
            GUI.Label(new Rect(box.x + 8, box.y + 103 * scale, width - 16, 28 * scale),
                distance + " distance · " + placementDistance.ToString("F1") + " m", hudBody);
        }

        private void OnDestroy()
        {
            if (launchArcMaterial != null) Destroy(launchArcMaterial);
            if (IsPlacing) CancelPlacement();
            if (pauseWasEnabled && pauseMenu != null) pauseMenu.enabled = true;
            if (hudBackground != null) Destroy(hudBackground);
        }
    }
}
