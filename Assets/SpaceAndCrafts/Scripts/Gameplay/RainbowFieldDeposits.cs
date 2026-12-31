using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Alternative gathering locations for the four reusable field materials.</summary>
    public sealed class RainbowFieldDeposits : MonoBehaviour
    {
        private static readonly Vector2[] Sites = {
            new(-230, 126), new(-452, -150), new(-650, 195),
            new(-787, -130), new(-986, 132)
        };
        private static readonly string[] Ids = {
            RainbowMaterialWorkshop.Fiber, RainbowMaterialWorkshop.Coil,
            RainbowMaterialWorkshop.Resin, RainbowMaterialWorkshop.Petal, RainbowMaterialWorkshop.Fiber
        };
        private static readonly string[] Names = { "Ribbon Fiber", "Spring Coil", "Prism Resin", "Wind Petal" };
        private static readonly Color[] Colors = {
            new(.28f,.82f,.54f), new(.98f,.74f,.26f), new(.98f,.47f,.29f), new(.58f,.48f,.98f)
        };
        private readonly System.Collections.Generic.List<Deposit> deposits = new();
        private readonly System.Collections.Generic.List<CollectibleDefinition> definitions = new();
        public int SiteCount => deposits.Count;
        public Vector3 Target(int i) => deposits[i].transform.position;
        public string SiteName(int i) => deposits[i].Title;
        public bool Collected(int i) => deposits[i].Collected;

        public bool TryNearest(string materialId, Vector3 position, out Vector3 target)
        {
            target = default;
            float best = float.PositiveInfinity;
            foreach (var deposit in deposits)
            {
                if (deposit.Collected || deposit.MaterialId != materialId) continue;
                float distance = (deposit.transform.position - position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                target = deposit.transform.position;
            }
            return !float.IsPositiveInfinity(best);
        }


        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowFieldDeposits") != null) return;
            var root = new GameObject("RainbowFieldDeposits");
            root.transform.SetParent(parent, true);
            root.AddComponent<RainbowFieldDeposits>().Build();
        }

        [System.Serializable]
        private sealed class DefinitionData
        {
            public string id, displayName, description;
            public CollectibleCategory category;
        }

        private void Build()
        {
            string[] ids = { RainbowMaterialWorkshop.Fiber, RainbowMaterialWorkshop.Coil,
                RainbowMaterialWorkshop.Resin, RainbowMaterialWorkshop.Petal };
            for (int i = 0; i < ids.Length; i++)
            {
                var def = ScriptableObject.CreateInstance<CollectibleDefinition>();
                var data = new DefinitionData { id = ids[i], displayName = Names[i],
                    description = Names[i] + " for field inventions.", category = CollectibleCategory.Material };
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(data), def);
                definitions.Add(def);
            }
            for (int i = 0; i < Sites.Length; i++)
            {
                var site = Sites[i];
                var at = new Vector3(site.x, RainbowExpanseTerrain.HeightAt(site.x,site.y), site.y);
                if (!Physics.Raycast(at + Vector3.up * 35, Vector3.down, out var hit, 80,
                    SpaceAndCrafts.Player.SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                    || hit.normal.y < .78f) continue;
                at.y = hit.point.y;
                if (Physics.CheckSphere(at + Vector3.up * 1.1f, .8f, ~0, QueryTriggerInteraction.Ignore)) continue;
                int kind = System.Array.IndexOf(ids, Ids[i]);
                var go = new GameObject(Names[kind] + " Outcrop");
                go.transform.SetParent(transform, true);
                go.transform.position = at;
                var deposit = go.AddComponent<Deposit>();
                deposit.Setup(definitions[kind], Colors[kind]);
                deposits.Add(deposit);
            }
        }

        private void OnDestroy()
        {
            foreach (var definition in definitions) if (definition != null) Destroy(definition);
        }

        private sealed class Deposit : Interactable
        {
            private CollectibleDefinition definition;
            private InventoryComponent inventory;
            private GameObject art;
            private Collider sensor;
            private bool collected;
            public string Title => definition.DisplayName;
            public string MaterialId => definition.Id;
            public bool Collected => collected;
            public override bool CanInteract => base.CanInteract && !collected;
            public override string DisplayPrompt => "Gather " + Title;

            public void Setup(CollectibleDefinition data, Color color)
            {
                definition = data;
                inventory = FindAnyObjectByType<InventoryComponent>();
                art = new GameObject("Folded material outcrop");
                art.transform.SetParent(transform, false);
                var surface = RuntimeSurfaceMaterials.OpaqueTemplate;
                RainbowMaterialWorkshop.Piece(art.transform, PrimitiveType.Cylinder, Vector3.up * .1f,
                    new Vector3(2f,.15f,2f), new Color(.43f,.27f,.16f), surface);
                if (data.Id == RainbowMaterialWorkshop.Fiber)
                {
                    // Upright folded ribbons with alternating bends.
                    for (int n = 0; n < 4; n++)
                    {
                        var fold = new GameObject("Ribbon fold").transform;
                        fold.SetParent(art.transform, false);
                        fold.localPosition = new Vector3((n - 1.5f) * .31f, .34f, 0);
                        fold.localRotation = Quaternion.Euler(0, n * 22f - 33f, (n % 2 == 0 ? 1 : -1) * 16f);
                        RainbowMaterialWorkshop.Piece(fold, PrimitiveType.Cube, new Vector3(0,.30f,0),
                            new Vector3(.22f,.62f,.10f), color, surface);
                        RainbowMaterialWorkshop.Piece(fold, PrimitiveType.Cube, new Vector3(.08f,.83f,0),
                            new Vector3(.22f,.48f,.10f), color * .84f, surface);
                    }
                }
                else if (data.Id == RainbowMaterialWorkshop.Coil)
                {
                    for (int n = 0; n < 18; n++)
                    {
                        float a = n * Mathf.PI / 3f;
                        RainbowMaterialWorkshop.Piece(art.transform, PrimitiveType.Sphere,
                            new Vector3(Mathf.Cos(a)*.48f,.30f+n*.052f,Mathf.Sin(a)*.48f),
                            Vector3.one * .25f, color, surface);
                    }
                }
                else if (data.Id == RainbowMaterialWorkshop.Petal)
                {
                    for (int n = 0; n < 5; n++)
                    {
                        var petal = new GameObject("Petal").transform;
                        petal.SetParent(art.transform, false);
                        petal.localPosition = Vector3.up * .44f;
                        petal.localRotation = Quaternion.Euler(0, n * 72f, 0) * Quaternion.Euler(40f,0,0);
                        RainbowMaterialWorkshop.Piece(petal, PrimitiveType.Sphere, Vector3.up * .46f,
                            new Vector3(.36f,.78f,.20f), color, surface);
                    }
                }
                else
                {
                    for (int n = 0; n < 4; n++)
                    {
                        float a = n * Mathf.PI * .5f;
                        var crystal = new GameObject("Resin crystal").transform;
                        crystal.SetParent(art.transform, false);
                        crystal.localPosition = new Vector3(Mathf.Cos(a)*.43f,.34f,Mathf.Sin(a)*.43f);
                        crystal.localRotation = Quaternion.Euler(20f, n*90f, 30f);
                        RainbowMaterialWorkshop.Piece(crystal, PrimitiveType.Cube, Vector3.up * .35f,
                            new Vector3(.34f,.66f,.34f), color, surface);
                    }
                }
                var trigger = gameObject.AddComponent<SphereCollider>();
                trigger.isTrigger = true; trigger.center = Vector3.up * .7f; trigger.radius = 1.15f;
                sensor = trigger;
                KinematicTriggerBody.EnsureFor(trigger);
                SetCollected(Owned());
            }

            private bool Owned() => (inventory != null && inventory.Has(definition.Id))
                || (PlayerProgressSave.ShouldRestoreSessionProgress
                    && PlayerProgressSave.Current.acquiredMaterialIds.Contains(definition.Id));

            private void SetCollected(bool value)
            {
                collected = value;
                if (art != null) art.SetActive(!value);
                if (sensor != null) sensor.enabled = !value;
            }

            private void OnEnable() => GameEvents.CollectibleAcquired += OnAcquired;
            private void OnDisable() => GameEvents.CollectibleAcquired -= OnAcquired;
            private void OnAcquired(CollectibleDefinition acquired)
            {
                if (definition != null && acquired != null && acquired.Id == definition.Id) SetCollected(true);
            }

            protected override void HandleInteract(GameObject interactor)
            {
                if (collected || definition == null) return;
                if (inventory == null && interactor != null) inventory = interactor.GetComponentInParent<InventoryComponent>();
                if (inventory == null) inventory = FindAnyObjectByType<InventoryComponent>();
                if (inventory == null) { GameplayFeedback.Toast("Inventory is not ready."); return; }
                if (!Owned())
                {
                    ProgressSaveBridge.Ensure();
                    GameEvents.RaiseCollectibleAcquired(definition);
                    GameplayFeedback.Toast(Title + " gathered. Use it at a field bench.");
                }
                SetCollected(true);
            }
        }
    }
}
