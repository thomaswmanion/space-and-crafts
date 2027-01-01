using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>A reusable two-socket experiment bench. Each distinct pair can be measured.</summary>
    public sealed class RainbowMaterialMixer : MonoBehaviour, IWaterReactiveCraft
    {
        private static readonly string[] Ids = {
            RainbowMaterialWorkshop.Fiber, RainbowMaterialWorkshop.Resin,
            RainbowMaterialWorkshop.Coil, RainbowMaterialWorkshop.Iron, RainbowMaterialWorkshop.Petal
        };
        private static readonly string[] Names = { "Fiber", "Resin", "Coil", "Iron", "Petal" };
        private readonly int[] selected = { 0, 2 };
        private InventoryComponent inventory;
        private float started;
        private bool running;
        private bool discovered;
        private const float TestSeconds = 2.4f;

        public int ActiveSocket { get; private set; }
        public bool IsRunning => running;
        public float Progress => running ? Mathf.Clamp01((Time.time - started) / TestSeconds) : 0f;
        public CraftMaterialTrait Traits => CraftMaterialProperties.Combine(SelectedId(0), SelectedId(1));
        public bool IsDiscovered => discovered;
        public static string MaterialId(int index) => index >= 0 && index < Ids.Length ? Ids[index] : string.Empty;
        public static string MaterialName(int index) => index >= 0 && index < Names.Length ? Names[index] : string.Empty;
        // The same pair can produce several designs. Use the workshop's recipes
        // as the source of truth so the mixer and field table agree.
        private bool MatchesPortable(RainbowMaterialRecipePad pad)
        {
            if (!discovered || running || pad == null || !RainbowPortableCraftKit.Supports(pad.RecipeId)
                || !IsOwned(selected[0]) || !IsOwned(selected[1])) return false;
            var parts = pad.RequiredMaterials;
            return parts != null && parts.Count == 2
                && ((parts[0] == SelectedId(0) && parts[1] == SelectedId(1))
                    || (parts[1] == SelectedId(0) && parts[0] == SelectedId(1)));
        }

        public string MeasuredPortableRecipeId(int index)
        {
            if (index < 0) return string.Empty;
            var workshop = FindAnyObjectByType<RainbowMaterialWorkshop>();
            if (workshop == null) return string.Empty;
            for (int i = 0; i < workshop.RecipeCount; i++)
            {
                var pad = workshop.Recipe(i);
                if (!MatchesPortable(pad)) continue;
                if (index-- == 0) return pad.RecipeId;
            }
            return string.Empty;
        }

        public bool CanAssembleMeasuredPortable(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            var workshop = FindAnyObjectByType<RainbowMaterialWorkshop>();
            if (workshop == null) return false;
            for (int i = 0; i < workshop.RecipeCount; i++)
            {
                var pad = workshop.Recipe(i);
                if (MatchesPortable(pad) && pad.RecipeId == id) return true;
            }
            return false;
        }

        public bool TryAssembleMeasuredPortable(GameObject builder, string id)
        {
            if (builder == null || string.IsNullOrEmpty(id)) return false;
            var workshop = FindAnyObjectByType<RainbowMaterialWorkshop>();
            if (workshop == null) return false;
            for (int i = 0; i < workshop.RecipeCount; i++)
            {
                var pad = workshop.Recipe(i);
                if (MatchesPortable(pad) && pad.RecipeId == id)
                    return pad.TryAssemblePortable(builder);
            }
            return false;
        }

        public int SelectedIndex(int socket) => socket >= 0 && socket < 2 ? selected[socket] : -1;
        public string SelectedId(int socket) => MaterialId(SelectedIndex(socket));
        public bool IsOwned(int index)
        {
            if (inventory == null) inventory = FindAnyObjectByType<InventoryComponent>();
            return inventory != null && inventory.Has(MaterialId(index));
        }

        // Sorted indices give the same saved discovery for either socket order.
        public static string DiscoveryKey(int first, int second)
        {
            if (first < 0 || second < 0 || first >= Ids.Length || second >= Ids.Length || first == second)
                return string.Empty;
            return "rainbow_material_mix_" + Mathf.Min(first, second) + "_" + Mathf.Max(first, second);
        }

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find(nameof(RainbowMaterialMixer)) != null) return;
            // Look for a clear patch beside the existing material lab.
            for (int i = 0; i < 9; i++)
            {
                float angle = (i - 1) * Mathf.PI * .25f;
                var offset = i == 0 ? Vector3.zero : new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 2f;
                var p = new Vector3(-470f, 0f, 30f) + offset;
                if (!Physics.Raycast(p + Vector3.up * 35f, Vector3.down, out var hit, 80f,
                        SpaceAndCrafts.Player.SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                    || hit.normal.y < .78f) continue;
                p.y = hit.point.y + .04f;
                if (Physics.CheckSphere(p + Vector3.up * 1.25f, .8f, ~0, QueryTriggerInteraction.Ignore)) continue;
                var root = new GameObject(nameof(RainbowMaterialMixer));
                root.transform.SetParent(parent, true);
                root.transform.position = p;
                var mixer = root.AddComponent<RainbowMaterialMixer>();
                var inlet = new GameObject("Mixer water inlet");
                inlet.transform.SetParent(root.transform, false);
                inlet.transform.localPosition = new Vector3(0f, 1.25f, -.65f);
                inlet.AddComponent<SphereCollider>().radius = .42f;
                RainbowMaterialMixerVisual.Create(mixer);
                return;
            }
            Debug.LogWarning("Material mixer needs a clear walkable patch near the Rainbow material lab.");
        }

        private void Start() => RefreshDiscovery();

        private void RefreshDiscovery()
        {
            discovered = PlayerProgressSave.GetFieldQuestStage(DiscoveryKey(selected[0], selected[1])) > 0;
        }

        public void SelectSocket(int socket)
        {
            if (!running && socket >= 0 && socket < 2) ActiveSocket = socket;
        }

        public void SelectNextMaterial(int socket)
        {
            if (running || socket < 0 || socket >= 2) return;
            ActiveSocket = socket;
            for (int step = 1; step < Ids.Length; step++)
            {
                int next = (selected[socket] + step) % Ids.Length;
                if (next == selected[1 - socket] || !IsOwned(next)) continue;
                selected[socket] = next;
                RefreshDiscovery();
                GameplayFeedback.Toast(Names[next] + " loaded into socket " + (socket + 1) + ".");
                return;
            }
            GameplayFeedback.Toast("Gather another material to change this socket.");
        }

        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
        {
            if (running) return false;
            if (!IsOwned(selected[0]) || !IsOwned(selected[1]))
            {
                GameplayFeedback.Toast("Gather both selected materials before testing.");
                return false;
            }
            if (DiscoveryKey(selected[0], selected[1]).Length == 0) return false;
            running = true;
            started = Time.time;
            return true;
        }

        private void Update()
        {
            if (!running || Time.time - started < TestSeconds) return;
            running = false;
            string key = DiscoveryKey(selected[0], selected[1]);
            bool newDiscovery = PlayerProgressSave.GetFieldQuestStage(key) == 0;
            PlayerProgressSave.RecordFieldQuestStage(key, 1);
            discovered = true;
            GameplayFeedback.Toast(newDiscovery ? "New material response measured!" : "Material response measured again.");
        }
    }
}
