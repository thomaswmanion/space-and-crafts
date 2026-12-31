using System.Collections;
using System.Collections.Generic;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.Events;

namespace SpaceAndCrafts.Crafting
{
    /// <summary>
    /// Adventure crafting: choose recipe variants and assemble each invention once its parts are ready.
    /// </summary>
    public sealed class BuildSite : Interactable
    {
        [SerializeField] private string inventionId = "boing_o_matic";
        [SerializeField] private List<string> requiredCollectibleIds = new()
        {
            "component_spring",
            "component_metal_dish",
            "component_power_crystal"
        };
        [SerializeField] private List<BuildRecipe> recipes = new();
        [SerializeField] private int selectedRecipeIndex;
        [SerializeField] private InventoryComponent inventory;
        [SerializeField] private GameObject assembledInventionRoot;
        [SerializeField] private BuildAssemblyPresenter assemblyPresenter;
        [SerializeField] private float assemblyDuration = 2.1f;
        [SerializeField] private float refuseShakeDuration = 0.35f;
        [SerializeField] private float refuseShakeStrength = 0.12f;
        [SerializeField] private UnityEvent assemblyStarted;
        [SerializeField] private UnityEvent assemblyFinished;
        [SerializeField] private UnityEvent assemblyRefused;

        private readonly HashSet<string> _builtInventionIds = new();
        private bool _building;
        private bool _shaking;
        private Vector3 _restLocalPos;
        private Transform _readinessRing;
        private Material _readinessRingMaterial;
        private Mesh _readinessRingMesh;
        private float _nextReadySparkTime;

        public override bool CanInteract => base.CanInteract && !_building &&
            (HasUnbuiltRecipe() || CanUseSelectedBuiltInvention());
        public override string DisplayPrompt
        {
            get
            {
                EnsureLegacyRecipe();
                var recipe = GetSelectedRecipe();
                var boing = assembledInventionRoot != null
                    ? assembledInventionRoot.GetComponentInChildren<BoingOMatic>(true)
                    : null;
                if (recipe != null && IsBuilt(recipe) && boing != null && boing.CanInteract)
                {
                    return boing.DisplayPrompt;
                }

                return PromptLabel;
            }
        }

        private bool CanUseSelectedBuiltInvention()
        {
            var recipe = GetSelectedRecipe();
            if (recipe == null || !IsBuilt(recipe) || assembledInventionRoot == null)
            {
                return false;
            }

            var boing = assembledInventionRoot.GetComponentInChildren<BoingOMatic>(true);
            return boing != null && boing.CanInteract;
        }

        public string PromptLabel
        {
            get
            {
                var recipe = GetSelectedRecipe();
                if (recipe == null)
                {
                    return "Build Boing-O-Matic";
                }

                if (IsBuilt(recipe))
                {
                    return $"{recipe.displayName} already built";
                }

                if (inventory == null)
                {
                    return $"Build {recipe.displayName} — collect its parts first";
                }

                if (inventory.HasAll(recipe.requiredCollectibleIds))
                {
                    return $"Build {recipe.displayName} · Ready";
                }

                var missing = CollectibleNaming.BuildMissingMessage(recipe.requiredCollectibleIds, inventory.Has);
                return $"Build {recipe.displayName} — {missing}";
            }
        }

        public bool CanCycleRecipes => CanInteract && recipes != null && recipes.Count > 1;

        public bool ContainsRecipeForDiagnostics(string id)
        {
            if (recipes == null || recipes.Count == 0) return inventionId == id;
            foreach (var recipe in recipes)
                if (recipe != null && recipe.inventionId == id) return true;
            return false;
        }

        public BuildRecipe GetSelectedRecipe()
        {
            EnsureLegacyRecipe();
            if (recipes.Count == 0)
            {
                return null;
            }

            selectedRecipeIndex = Mathf.Clamp(selectedRecipeIndex, 0, recipes.Count - 1);
            return recipes[selectedRecipeIndex];
        }

        public void ConfigureRecipes(List<BuildRecipe> nextRecipes, int selectIndex = 0)
        {
            recipes = nextRecipes ?? new List<BuildRecipe>();
            EnsureLegacyRecipe();
            selectedRecipeIndex = Mathf.Clamp(selectIndex, 0, Mathf.Max(0, recipes.Count - 1));
        }

        public void CycleRecipe(GameObject interactor)
        {
            if (!CanCycleRecipes)
            {
                return;
            }

            if (inventory == null && interactor != null)
            {
                inventory = interactor.GetComponentInParent<InventoryComponent>();
            }

            selectedRecipeIndex = (selectedRecipeIndex + 1) % recipes.Count;
            var recipe = GetSelectedRecipe();
            if (recipe == null)
            {
                return;
            }

            var readiness = IsBuilt(recipe)
                ? " — already built"
                : inventory == null
                ? string.Empty
                : inventory.HasAll(recipe.requiredCollectibleIds)
                    ? " — Ready to build!"
                    : $" — {CollectibleNaming.BuildMissingMessage(recipe.requiredCollectibleIds, inventory.Has)}";
            GameplayFeedback.Toast($"Selected {recipe.displayName}{readiness}");
        }

        private void Awake()
        {
            _restLocalPos = transform.localPosition;
            if (inventory == null)
            {
                inventory = UnityEngine.Object.FindAnyObjectByType<InventoryComponent>();
            }

            if (assemblyPresenter == null)
            {
                assemblyPresenter = GetComponentInChildren<BuildAssemblyPresenter>(true);
            }

            if (assemblyPresenter == null)
            {
                // Ensure every BuildSite has tactile flying-part craft assembly even if
                // a scene omitted the serialized BuildAssemblyPresenter component.
                assemblyPresenter = gameObject.AddComponent<BuildAssemblyPresenter>();
            }

            assemblyPresenter.BindInventionRoot(assembledInventionRoot);
            EnsureLegacyRecipe();
            RestoreBuiltRecipes();
            CreateReadinessRing();
            ArrivalTrailCraftsDirector.EnsureForArrival();
        }

        private void OnDestroy()
        {
            if (_readinessRingMesh != null) Destroy(_readinessRingMesh);
            if (_readinessRingMaterial != null) Destroy(_readinessRingMaterial);
        }

        private void Update()
        {
            if (_readinessRing == null || _readinessRingMaterial == null)
            {
                return;
            }

            if (!HasUnbuiltRecipe())
            {
                if (_readinessRing.gameObject.activeSelf)
                {
                    _readinessRing.gameObject.SetActive(false);
                }
                return;
            }

            if (!_readinessRing.gameObject.activeSelf)
            {
                _readinessRing.gameObject.SetActive(true);
            }

            var recipe = GetSelectedRecipe();
            var isReady = recipe != null && inventory != null && inventory.HasAll(recipe.requiredCollectibleIds);
            var targetColor = isReady
                ? new Color(0.28f, 0.96f, 1f, 0.92f)
                : new Color(1f, 0.72f, 0.28f, 0.72f);
            var spinSpeed = isReady ? 65f : 18f;
            var pulseSpeed = isReady ? 4.8f : 2.1f;
            var pulse = 1f + Mathf.Sin(Time.time * pulseSpeed) * (isReady ? 0.08f : 0.03f);
            _readinessRing.localScale = Vector3.one * pulse;
            _readinessRing.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);

            if (_readinessRingMaterial.HasProperty("_BaseColor"))
            {
                _readinessRingMaterial.SetColor("_BaseColor", targetColor);
            }
            else
            {
                _readinessRingMaterial.color = targetColor;
            }

            if (_readinessRingMaterial.HasProperty("_EmissionColor"))
            {
                _readinessRingMaterial.SetColor("_EmissionColor", targetColor * (isReady ? 1.5f : 0.45f));
            }

            if (isReady && !_building && Time.time >= _nextReadySparkTime)
            {
                TempCraftSparkBurst.Spawn(transform.position + Vector3.up * 0.85f, 3, 0.25f);
                _nextReadySparkTime = Time.time + 1.4f;
            }
        }

        private void CreateReadinessRing()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return;

            var ringObj = new GameObject("~BuildSiteReadinessRing");
            ringObj.transform.SetParent(transform, false);
            ringObj.transform.localPosition = Vector3.up * 0.12f;
            var lossy = transform.lossyScale;
            var invScale = 1f / Mathf.Max(0.15f, (Mathf.Abs(lossy.x) + Mathf.Abs(lossy.z)) * 0.5f);
            _readinessRingMesh = OrganicMeshFactory.Torus(1.15f * invScale, 0.05f * invScale, 32, 10);
            ringObj.AddComponent<MeshFilter>().sharedMesh = _readinessRingMesh;
            var renderer = ringObj.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _readinessRingMaterial = new Material(shader) { name = "~BuildSiteReadinessMat" };
            if (_readinessRingMaterial.HasProperty("_EmissionColor"))
            {
                _readinessRingMaterial.EnableKeyword("_EMISSION");
            }
            renderer.sharedMaterial = _readinessRingMaterial;
            _readinessRing = ringObj.transform;
        }

        private void RestoreBuiltRecipes()
        {
            if (!PlayerProgressSave.ShouldRestoreSessionProgress)
            {
                return;
            }

            var savedInventions = PlayerProgressSave.Current?.unlockedInventionIds;
            if (savedInventions == null || savedInventions.Count == 0)
            {
                return;
            }

            BuildRecipe restoredFlavor = null;
            for (var savedIndex = 0; savedIndex < savedInventions.Count; savedIndex++)
            {
                var savedId = savedInventions[savedIndex];
                if (string.IsNullOrWhiteSpace(savedId))
                {
                    continue;
                }

                for (var recipeIndex = 0; recipeIndex < recipes.Count; recipeIndex++)
                {
                    var recipe = recipes[recipeIndex];
                    if (recipe == null || string.IsNullOrWhiteSpace(recipe.inventionId))
                    {
                        continue;
                    }

                    if (string.Equals(recipe.inventionId, savedId, System.StringComparison.Ordinal))
                    {
                        _builtInventionIds.Add(savedId);
                        restoredFlavor = recipe;
                    }
                }
            }

            if (restoredFlavor == null)
            {
                return;
            }

            ApplyRecipeToInvention(restoredFlavor);
            if (assembledInventionRoot != null && !assembledInventionRoot.activeSelf)
            {
                assembledInventionRoot.SetActive(true);
            }

            for (var i = 0; i < recipes.Count; i++)
            {
                if (recipes[i] != null && !IsBuilt(recipes[i]))
                {
                    selectedRecipeIndex = i;
                    break;
                }
            }

            SetCanInteract(HasUnbuiltRecipe());
        }

        private void EnsureLegacyRecipe()
        {
            if (recipes.Count > 0)
            {
                return;
            }

            recipes.Add(new BuildRecipe
            {
                displayName = "Standard Boing",
                inventionId = inventionId,
                requiredCollectibleIds = new List<string>(requiredCollectibleIds),
                launchToast = "BOING!"
            });
        }

        protected override void HandleInteract(GameObject interactor)
        {
            EnsureLegacyRecipe();
            var recipe = GetSelectedRecipe();
            if (recipe != null && IsBuilt(recipe))
            {
                var boing = assembledInventionRoot != null
                    ? assembledInventionRoot.GetComponentInChildren<BoingOMatic>(true)
                    : null;
                if (boing != null && boing.CanInteract)
                {
                    boing.Interact(interactor);
                    return;
                }

                GameplayFeedback.Toast($"{recipe.displayName} is already built. Choose another recipe.");
                return;
            }

            if (inventory == null)
            {
                inventory = interactor.GetComponentInParent<InventoryComponent>();
            }

            if (inventory == null)
            {
                GameplayFeedback.Toast("Hmm… no craft pouch?");
                RefuseFeedback();
                return;
            }

            if (recipe == null)
            {
                RefuseFeedback();
                return;
            }

            if (!inventory.HasAll(recipe.requiredCollectibleIds))
            {
                GameplayFeedback.Toast(
                    $"{recipe.displayName}: {CollectibleNaming.BuildMissingMessage(recipe.requiredCollectibleIds, inventory.Has)}");
                RefuseFeedback();
                return;
            }

            if (IsBuilt(recipe))
            {
                GameplayFeedback.Toast($"{recipe.displayName} is already built. Choose another recipe.");
                return;
            }

            StartCoroutine(AssembleRoutine(recipe, interactor != null ? interactor.transform : null));
        }

        private void RefuseFeedback()
        {
            GameEvents.RaiseBuildRefused();
            assemblyRefused?.Invoke();
            TempCraftSparkBurst.Spawn(transform.position + Vector3.up * 0.8f, 5, 0.28f);
            if (!_shaking)
            {
                StartCoroutine(ShakeRoutine());
            }
        }

        private IEnumerator ShakeRoutine()
        {
            _shaking = true;
            var elapsed = 0f;
            while (elapsed < refuseShakeDuration)
            {
                elapsed += Time.deltaTime;
                var offset = Random.insideUnitSphere * refuseShakeStrength;
                offset.y = 0f;
                transform.localPosition = _restLocalPos + offset;
                yield return null;
            }

            transform.localPosition = _restLocalPos;
            _shaking = false;
        }

        private IEnumerator AssembleRoutine(BuildRecipe recipe, Transform builderTransform)
        {
            _building = true;
            // Set recipe flavor before the presenter reveals its trigger, so Turbo is
            // already configured on the first frame the invention becomes visible.
            ApplyRecipeToInvention(recipe);
            assemblyStarted?.Invoke();

            var cam = FindAnyObjectByType<SpaceAndCrafts.Cameras.PlatformingCameraRig>();
            cam?.SetSoftFramingHint(transform.position + Vector3.up * 1.1f, 1.8f, 0.55f, 0.4f, 2f);

            if (assemblyPresenter != null && assemblyPresenter.isActiveAndEnabled)
            {
                // UnityEvent wiring remains authorable, while this fallback makes the
                // build site robust if the presenter listener was omitted from a scene.
                if (!assemblyPresenter.IsAssembling)
                {
                    assemblyPresenter.PlayAssembly(recipe, builderTransform);
                }

                while (assemblyPresenter.IsAssembling)
                {
                    yield return null;
                }
            }
            else if (assemblyDuration > 0f)
            {
                yield return new WaitForSeconds(assemblyDuration);
            }

            if (assembledInventionRoot != null && !assembledInventionRoot.activeSelf)
            {
                assembledInventionRoot.SetActive(true);
            }

            ActivateBuiltContraptions(recipe);

            _builtInventionIds.Add(recipe.inventionId);
            _building = false;
            SetCanInteract(HasUnbuiltRecipe());
            assemblyFinished?.Invoke();
            GameEvents.RaiseBuildCompleted(recipe.inventionId);
            var boing = assembledInventionRoot != null
                ? assembledInventionRoot.GetComponentInChildren<BoingOMatic>(true)
                : null;
            if (boing != null)
                SpaceAndCrafts.VFX.BoingAssemblyFlourish.Play(boing.transform.position);
            GameplayFeedback.Toast(
                boing != null
                    ? $"{recipe.displayName} assembled! Use the glowing pad to launch."
                    : $"{recipe.displayName} assembled!",
                playBlip: TempSfxPlayer.Instance == null);
        }

        private void ActivateBuiltContraptions(BuildRecipe recipe)
        {
            if (assembledInventionRoot == null)
            {
                return;
            }

            var bridge = assembledInventionRoot.GetComponentInChildren<CraftBridgeContraption>(true);
            if (bridge != null && !bridge.IsDeployed)
            {
                bridge.Deploy(immediate: false);
            }

            var pinwheel = assembledInventionRoot.GetComponentInChildren<CraftPinwheelBoost>(true);
            if (pinwheel != null && !pinwheel.IsUnlocked)
            {
                pinwheel.Unlock();
            }
        }

        private void ApplyRecipeToInvention(BuildRecipe recipe)
        {
            if (assembledInventionRoot == null || recipe == null)
            {
                return;
            }

            var boing = assembledInventionRoot.GetComponentInChildren<BoingOMatic>(true);
            if (boing != null)
            {
                // This is the optional route shortcut. Requiring an intentional
                // interaction keeps the newly activated trigger from launching Splat
                // out of the craft site before the player can choose the safe trail.
                boing.RequireInteractionToLaunch();
                boing.ApplyRecipeFlavor(recipe);
            }
        }

        private bool HasUnbuiltRecipe()
        {
            if (recipes == null || recipes.Count == 0)
            {
                return true;
            }

            for (var i = 0; i < recipes.Count; i++)
            {
                var recipe = recipes[i];
                if (recipe != null && !IsBuilt(recipe))
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsBuilt(BuildRecipe recipe)
        {
            if (recipe == null || string.IsNullOrWhiteSpace(recipe.inventionId))
            {
                return false;
            }

            foreach (var builtId in _builtInventionIds)
            {
                if (InventionCompatibility.Satisfies(recipe.inventionId, builtId))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
