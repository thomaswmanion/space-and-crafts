using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Optional, physically discovered return points for the Rainbow outer lands.</summary>
    public sealed class RainbowWaystones : MonoBehaviour
    {
        public const int CreekIndex = RainbowExpanseLandmarks.RegionCount;
        public const int Count = CreekIndex + 1;
        private static string Name(int i) => i == CreekIndex ? "Creekside" : RainbowExpanseLandmarks.RegionName(i);
        private readonly Stone[] stones = new Stone[Count];
        private SplatMotor motor;
        private SplatInteractor interactor;
        private SplatAbilityController abilities;
        private GameplayPauseMenu pause;
        private bool pauseWasEnabled;
        private bool open, motorWasEnabled, interactorWasEnabled, abilitiesWasEnabled;
        private float oldTime;
        private CursorLockMode oldLock;
        private bool oldVisible;
        private int selected;
        private int departure = -1;
        private Material surface;

        public bool IsOpen => open;
        public Transform StonePosition(int i) => i >= 0 && i < Count && stones[i] != null ? stones[i].transform : null;
        public bool IsActivated(int i) => Available(i);
        public bool IsAwakened(int index) => Available(index);
        public bool TryGetStonePosition(int index, out Vector3 position)
        {
            var stone = StonePosition(index);
            position = stone != null ? stone.position : Vector3.zero;
            return stone != null;
        }

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowWaystones") != null) return;
            var host = new GameObject("RainbowWaystones");
            host.transform.SetParent(parent, true);
            host.AddComponent<RainbowWaystones>().Build();
        }

        private static string Id(int i) => "rainbow_waystone_" + i;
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
            surface = RuntimeSurfaceMaterials.CreateOpaque("Waystone pigments", Color.white);
            for (int i = 0; i < Count; i++)
            {
                var center = i == CreekIndex ? new Vector3(-488f, 0f, 80f) : RainbowExpanseLandmarks.RegionCenter(i);
                // Offset from landmark centers to keep the standing space clear.
                Vector3 point = default;
                bool found = false;
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    float angle = attempt * Mathf.PI / 6f;
                    var sample = center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (i == CreekIndex ? 3f + attempt * .35f : 12f + attempt * 1.5f);
                    if (!Ground(sample, out point)) continue;
                    if (Physics.CheckSphere(point + Vector3.up * 1.2f, .8f,
                            ~0, QueryTriggerInteraction.Ignore)) continue;
                    found = true;
                    break;
                }
                if (!found) continue;
                var go = new GameObject(Name(i) + " Waystone");
                go.transform.SetParent(transform, true);
                go.transform.position = point;
                var stone = go.AddComponent<Stone>();
                stone.Setup(this, i);
                stones[i] = stone;
            }
        }

        private void Piece(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale,
            Color color, Vector3 rotation)
        {
            var part = GameObject.CreatePrimitive(type);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.transform.localRotation = Quaternion.Euler(rotation);
            part.GetComponent<Collider>().enabled = false;
            var renderer = part.GetComponent<Renderer>();
            if (surface != null) renderer.sharedMaterial = surface;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }

        private sealed class Stone : Interactable
        {
            private RainbowWaystones owner;
            private int index;
            private Transform gem;
            private TextMesh label;
            private bool lastActive;
            public override string DisplayPrompt => PlayerProgressSave.HasRainbowWaystone(Id(index))
                ? "Travel from waystone" : "Awaken waystone";
            public void Setup(RainbowWaystones host, int i)
            {
                owner = host; index = i;
                var trigger = gameObject.AddComponent<SphereCollider>();
                trigger.isTrigger = true; trigger.center = Vector3.up * 1.1f; trigger.radius = 1.7f;
                var wood = new Color(.38f,.20f,.09f);
                var gold = new Color(.96f,.66f,.22f);
                var teal = new Color(.17f,.80f,.76f);
                owner.Piece(transform, PrimitiveType.Cylinder, Vector3.up*.12f, new Vector3(2.2f,.12f,2.2f), wood, Vector3.zero);
                owner.Piece(transform, PrimitiveType.Cylinder, Vector3.up*.29f, new Vector3(1.9f,.07f,1.9f), gold, Vector3.zero);
                for (int side = -1; side <= 1; side += 2)
                    owner.Piece(transform, PrimitiveType.Cube, new Vector3(side*.58f,1.05f,0),
                        new Vector3(.22f,1.55f,.3f), wood, new Vector3(0,0,-side*16f));
                gem = new GameObject("Woven prism").transform;
                gem.SetParent(transform, false);
                gem.localPosition = Vector3.up * 1.65f;
                owner.Piece(gem, PrimitiveType.Cube, Vector3.zero, new Vector3(.6f,.85f,.6f), teal, new Vector3(0,45,25));
                var sign = new GameObject("Waystone guide");
                sign.transform.SetParent(transform, false);
                sign.transform.localPosition = Vector3.up * 2.65f;
                label = sign.AddComponent<TextMesh>();
                label.fontSize = 48;
                label.characterSize = .035f;
                label.anchor = TextAnchor.MiddleCenter;
                label.alignment = TextAlignment.Center;
                label.color = new Color(1f,.84f,.4f);
                sign.AddComponent<ScreenSafeWorldLabel>();
                owner.Piece(sign.transform, PrimitiveType.Cube, new Vector3(0,0,.06f),
                    new Vector3(3.1f,.65f,.025f), new Color(.07f,.10f,.17f), Vector3.zero);
                RefreshLabel();
            }
            private void RefreshLabel()
            {
                lastActive = PlayerProgressSave.HasRainbowWaystone(Id(index));
                if (label != null) label.text = Name(index) + "\n" +
                    (lastActive ? "Awakened · Interact to travel" : "Interact to awaken");
            }
            private void Update()
            {
                bool active = PlayerProgressSave.HasRainbowWaystone(Id(index));
                if (active != lastActive) RefreshLabel();
                if (gem != null && active)
                    gem.Rotate(Vector3.up, 35f * Time.deltaTime, Space.Self);
            }
            protected override void HandleInteract(GameObject interactor)
            {
                if (owner == null) return;
                if (!PlayerProgressSave.HasRainbowWaystone(Id(index)))
                {
                    PlayerProgressSave.ActivateRainbowWaystone(Id(index));
                    SpaceAndCrafts.UI.GameplayFeedback.Toast("Waystone awakened · " + Name(index));
                    return;
                }
                owner.Open(index);
            }
        }

        private void Open(int from)
        {
            if (open || Time.timeScale <= 0f) return;
            var atlas = FindAnyObjectByType<RainbowExpanseAtlas>();
            var table = FindAnyObjectByType<RainbowCombinationTable>();
            if (GameplayPauseMenu.IsPaused || (atlas != null && atlas.IsOpen) || (table != null && table.IsOpen)) return;
            motor = FindAnyObjectByType<SplatMotor>();
            if (motor == null) return;
            interactor = motor.GetComponent<SplatInteractor>();
            abilities = motor.GetComponent<SplatAbilityController>();
            pause = FindAnyObjectByType<GameplayPauseMenu>();
            pauseWasEnabled = pause != null && pause.enabled;
            motorWasEnabled = motor.enabled;
            interactorWasEnabled = interactor != null && interactor.enabled;
            abilitiesWasEnabled = abilities != null && abilities.enabled;
            oldTime = Time.timeScale; oldLock = Cursor.lockState; oldVisible = Cursor.visible;
            motor.enabled = false;
            if (interactor != null) interactor.enabled = false;
            if (abilities != null) abilities.enabled = false;
            if (pauseWasEnabled) pause.enabled = false;
            Time.timeScale = 0; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            open = true; departure = from; selected = from;
            // Start on a different awakened destination when one exists.
            for (int n = 1; n < Count; n++)
            {
                int candidate = (from + n) % Count;
                if (Available(candidate)) { selected = candidate; break; }
            }
        }

        private void Close()
        {
            if (!open) return;
            open = false;
            Time.timeScale = oldTime; Cursor.lockState = oldLock; Cursor.visible = oldVisible;
            if (motor != null) motor.enabled = motorWasEnabled;
            if (interactor != null) interactor.enabled = interactorWasEnabled;
            if (abilities != null) abilities.enabled = abilitiesWasEnabled;
            if (pauseWasEnabled && pause != null) pause.enabled = true;
        }

        private void OnDestroy()
        {
            Close();
            if (surface != null) Destroy(surface);
        }

        private bool Travel(int i)
        {
            if (motor == null || i < 0 || i >= Count || stones[i] == null || !PlayerProgressSave.HasRainbowWaystone(Id(i))) return false;
            var controller = motor.GetComponent<CharacterController>();
            if (controller == null) return false;
            var origin = stones[i].transform.position;
            for (int n = 0; n < 8; n++)
            {
                float angle = n * Mathf.PI / 4f;
                var sample = origin + new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * 3.6f;
                if (!Ground(sample, out var floor)) continue;
                float bottom = (controller.center.y - controller.height * .5f) * motor.transform.lossyScale.y;
                var dest = floor + Vector3.up * (-bottom + controller.skinWidth + .08f);
                float radius = controller.radius * motor.transform.lossyScale.x;
                var center = dest + motor.transform.rotation * controller.center;
                float half = Mathf.Max(0, controller.height * motor.transform.lossyScale.y * .5f - radius);
                var hits = Physics.OverlapCapsule(center - Vector3.up*half, center + Vector3.up*half,
                    radius*.9f, ~0, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                foreach (var hit in hits) if (hit.transform != motor.transform && !hit.transform.IsChildOf(motor.transform)) { blocked = true; break; }
                if (blocked) continue;
                bool enabled = controller.enabled;
                controller.enabled = false;
                motor.transform.position = dest;
                controller.enabled = enabled;
                motor.HardResetState();
                var rig = FindAnyObjectByType<SpaceAndCrafts.Cameras.PlatformingCameraRig>();
                if (rig != null) rig.SnapAfterTravel();
                Close();
                GameplayFeedback.Toast("Arrived at " + Name(i));

                return true;
            }
            GameplayFeedback.Toast("Landing area is blocked. Try another waystone.");
            return false;
        }

        private bool Available(int i) => i >= 0 && i < Count && stones[i] != null
            && PlayerProgressSave.HasRainbowWaystone(Id(i));

        private void SelectNext(int direction)
        {
            for (int n = 0; n < Count; n++)
            {
                selected = (selected + direction + Count) % Count;
                if (Available(selected)) return;
            }
        }

#if UNITY_EDITOR
        public Transform StoneForDiagnostics(int i) => i >= 0 && i < Count && stones[i] != null ? stones[i].transform : null;
        public bool IsOpenForDiagnostics => open;
        public void CloseForDiagnostics() => Close();
        public bool TravelForDiagnostics(int i) => open && Travel(i);
#endif

        private void Update()
        {
            if (!open) return;
            var k = Keyboard.current; var g = Gamepad.current;
            var reader = motor != null ? motor.GetComponent<SplatInputReader>() : null;
            if (k != null && k.anyKey.wasPressedThisFrame) reader?.NotifyInputDeviceUsed(k);
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) reader?.NotifyInputDeviceUsed(Mouse.current);
            if (g != null && (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame
                || g.dpad.up.wasPressedThisFrame || g.dpad.down.wasPressedThisFrame)) reader?.NotifyInputDeviceUsed(g);
            if ((k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.buttonEast.wasPressedThisFrame)) Close();
            if (k != null && k.downArrowKey.wasPressedThisFrame || g != null && g.dpad.down.wasPressedThisFrame) SelectNext(1);
            if (k != null && k.upArrowKey.wasPressedThisFrame || g != null && g.dpad.up.wasPressedThisFrame) SelectNext(-1);
            if (k != null && k.enterKey.wasPressedThisFrame || g != null && g.buttonSouth.wasPressedThisFrame) Travel(selected);
        }

        private void OnGUI()
        {
            if (!open) return;
            float scale = Mathf.Min(Screen.width / 900f, Screen.height / 560f);
            if (scale <= 0) return;
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float height = 133f + Count * 39f;
            scale = Mathf.Min(scale, Screen.height / (height + 24f));
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float x = (Screen.width / scale - 400) * .5f, y = (Screen.height / scale - height) * .5f;
            var oldColor = GUI.color;
            GUI.color = new Color(.055f,.09f,.17f,1f);
            GUI.DrawTexture(new Rect(x, y, 400, height), Texture2D.whiteTexture);
            GUI.color = oldColor;
            GUI.Label(new Rect(x+20,y+12,360,28), "RAINBOW WAYSTONES");
            GUI.Label(new Rect(x+20,y+38,360,24), "From " + (departure >= 0 ? Name(departure) : "Waystone"));
            for (int i = 0; i < Count; i++)
            {
                bool active = stones[i] != null && PlayerProgressSave.HasRainbowWaystone(Id(i));
                string detail = !active ? " · Undiscovered" : i == departure ? " · Here" :
                    departure >= 0 && stones[departure] != null
                        ? " · " + Mathf.RoundToInt(Vector3.Distance(
                            new Vector3(stones[departure].transform.position.x, 0, stones[departure].transform.position.z),
                            new Vector3(stones[i].transform.position.x, 0, stones[i].transform.position.z))) + " m"
                        : "";
                GUI.enabled = active;
                GUI.color = active && selected == i ? new Color(1f,.79f,.35f) : oldColor;
                if (GUI.Button(new Rect(x+20,y+66+i*39,360,34),
                    (selected == i ? "› " : "") + Name(i) + detail))
                    Travel(i);
            }
            GUI.enabled = true;
            GUI.color = oldColor;
            if (GUI.Button(new Rect(x+20,y+70+Count*39,360,32), "Close")) Close();
            GUI.Label(new Rect(x+20,y+103+Count*39,360,24), "D-pad ↑/↓ · Choose    A/Enter · Travel    B/Esc · Close");
            GUI.matrix = old;
        }
    }
}
