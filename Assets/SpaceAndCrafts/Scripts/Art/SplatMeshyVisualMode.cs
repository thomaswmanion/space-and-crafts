using UnityEngine;

namespace SpaceAndCrafts.Art
{
    /// <summary>
    /// Explicit opt-in for the Meshy Splat child visual. With this component enabled on
    /// the player root, visual repair preserves ART_MeshySplatVisual and leaves the
    /// Organic child available but inactive as a rollback option. Absence keeps the
    /// existing Organic Splat behavior unchanged.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SplatMeshyVisualMode : MonoBehaviour
    {
        public const string MeshyVisualRootName = "ART_MeshySplatVisual";

        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");

        [Header("Soft toy finish")]
        [SerializeField, Range(0f, 1f)] private float surfaceSmoothness = 0.08f;
        [SerializeField, Range(0f, 1f)] private float surfaceNormalStrength = 0.10f;
        [SerializeField] private string preferredAnimatorControllerName = "Splat_Odyssey_Playable";

        private MaterialPropertyBlock _surfaceBlock;
        private readonly System.Collections.Generic.List<Material> _fallbackMaterials = new();
        private readonly System.Collections.Generic.Dictionary<Material, Material> _fallbackBySource = new();
        private Transform _styledVisual;
        private bool _surfaceStyleApplied;
        private readonly System.Collections.Generic.Dictionary<SkinnedMeshRenderer, Bounds> _originalBounds = new();

        public static bool IsEnabledOn(Transform playerRoot)
        {
            if (playerRoot == null)
            {
                return false;
            }

            var mode = playerRoot.GetComponent<SplatMeshyVisualMode>();
            return mode != null && mode.enabled;
        }

        /// <summary>
        /// Resolve the promoted rig even when a serialized prefab instance kept
        /// its source asset name. The explicit mode marker is the opt-in; a
        /// skinned, animated non-organic child is the safe fallback.
        /// </summary>
        public static Transform ResolveVisual(Transform playerRoot)
        {
            if (playerRoot == null) return null;
            var mode = playerRoot.GetComponent<SplatMeshyVisualMode>();
            var preferredName = mode != null ? mode.preferredAnimatorControllerName : string.Empty;
            Transform fallback = null;
            for (var i = 0; i < playerRoot.childCount; i++)
            {
                var child = playerRoot.GetChild(i);
                if (child.name == OrganicSplatBuilder.VisualRootName) continue;
                var animator = child.GetComponent<Animator>() ?? child.GetComponentInChildren<Animator>(true);
                if (animator == null || animator.runtimeAnimatorController == null) continue;
                var hasSkinnedMesh = false;
                foreach (var skin in child.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (skin != null && skin.sharedMesh != null && skin.bones != null && skin.bones.Length > 0)
                    {
                        hasSkinnedMesh = true;
                        break;
                    }
                if (!hasSkinnedMesh) continue;
                if (!string.IsNullOrWhiteSpace(preferredName)
                    && animator.runtimeAnimatorController.name == preferredName)
                {
                    if (child.name != MeshyVisualRootName) child.name = MeshyVisualRootName;
                    return child;
                }

                var rollback = child.name.IndexOf("Rollback", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || child.name.IndexOf("ReviewOnly", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (!rollback && fallback == null)
                    fallback = child;
            }
            if (fallback != null && fallback.name != MeshyVisualRootName)
                fallback.name = MeshyVisualRootName;
            return fallback;
        }

        private void LateUpdate()
        {
            // The selected visual is stable for normal gameplay. Resolve only when
            // it has been destroyed, removed, or reparented so child searches don't
            // run every frame.
            if (_styledVisual == null || _styledVisual.parent != transform)
            {
                _styledVisual = ResolveVisual(transform);
                _surfaceStyleApplied = false;
            }

            if (!_surfaceStyleApplied)
            {
                ApplySoftToyFinish(_styledVisual);
            }
        }

        private void ApplySoftToyFinish(Transform visual)
        {
            if (visual == null)
            {
                return;
            }

            var renderers = visual.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return;
            }

            _surfaceBlock ??= new MaterialPropertyBlock();
            for (var rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
            {
                var renderer = renderers[rendererIndex];
                if (renderer == null)
                {
                    continue;
                }

                // Imported clips can move limbs beyond the bind-pose bounds.
                // A modest local-space margin keeps the silhouette visible at
                // screen edges without forcing offscreen skinning every frame.
                if (renderer is SkinnedMeshRenderer skin && !_originalBounds.ContainsKey(skin))
                {
                    var bounds = skin.localBounds;
                    var size = bounds.size;
                    if (size.x > 0f && size.y > 0f && size.z > 0f
                        && !float.IsInfinity(size.sqrMagnitude) && !float.IsNaN(size.sqrMagnitude))
                    {
                        _originalBounds.Add(skin, bounds);
                        bounds.Expand(size * 0.25f);
                        skin.localBounds = bounds;
                    }
                }

                var materials = renderer.sharedMaterials;
                for (var materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                {
                    var material = materials[materialIndex];
                    if (material == null)
                    {
                        continue;
                    }

                    // Keep the authored eye and catchlight finish. Reduce the
                    // high-frequency normal response on broad moving surfaces
                    // so the plush shell and cap remain stable at game distance.
                    // Imported hero materials use both Mat_SplatBody and
                    // Mat_Splat_Body naming conventions. Treat both as authored
                    // so the moving shell gets the same stable finish.
                    var authored = material.name.StartsWith("Mat_Splat", System.StringComparison.OrdinalIgnoreCase);
                    if (material.shader == null || !material.shader.isSupported)
                    {
                        var template = SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate;
                        if (template == null || template.shader == null || !template.shader.isSupported) continue;
                        if (!_fallbackBySource.TryGetValue(material, out var fallback) || fallback == null)
                        {
                            fallback = new Material(template) { name = material.name + "_Runtime" };
                            if (material.HasProperty("_BaseColor"))
                                fallback.SetColor("_BaseColor", material.GetColor("_BaseColor"));
                            else if (material.HasProperty("_Color") && fallback.HasProperty("_BaseColor"))
                                fallback.SetColor("_BaseColor", material.GetColor("_Color"));
                            if (fallback.HasProperty("_BaseMap"))
                            {
                                string mapProperty = "_BaseMap";
                                var map = material.HasProperty(mapProperty) ? material.GetTexture(mapProperty) : null;
                                if (map == null && material.HasProperty("_MainTex"))
                                {
                                    mapProperty = "_MainTex";
                                    map = material.GetTexture(mapProperty);
                                }
                                if (map != null)
                                {
                                    fallback.SetTexture("_BaseMap", map);
                                    fallback.SetTextureScale("_BaseMap", material.GetTextureScale(mapProperty));
                                    fallback.SetTextureOffset("_BaseMap", material.GetTextureOffset(mapProperty));
                                }
                            }
                            _fallbackBySource[material] = fallback;
                            _fallbackMaterials.Add(fallback);
                        }
                        materials[materialIndex] = fallback;
                        renderer.sharedMaterials = materials;
                        material = fallback;
                    }

                    var materialName = material.name.ToLowerInvariant();
                    if (authored && (materialName.Contains("eye") || materialName.Contains("pupil")
                        || materialName.Contains("catchlight") || materialName.Contains("smile")
                        || materialName.Contains("brow")))
                    {
                        // Keep facial pigments intact while preventing a bright specular
                        // flash from obscuring the expression as the camera moves.
                        _surfaceBlock.Clear();
                        renderer.GetPropertyBlock(_surfaceBlock, materialIndex);
                        if (_surfaceBlock.isEmpty) renderer.GetPropertyBlock(_surfaceBlock);
                        if (material.HasProperty(SmoothnessId))
                            _surfaceBlock.SetFloat(SmoothnessId, materialName.Contains("catchlight") ? .15f : .32f);
                        if (material.HasProperty(GlossinessId))
                            _surfaceBlock.SetFloat(GlossinessId, .25f);
                        if (material.HasProperty(BumpScaleId))
                            _surfaceBlock.SetFloat(BumpScaleId, 0f);
                        renderer.SetPropertyBlock(_surfaceBlock, materialIndex);
                        continue;
                    }

                    _surfaceBlock.Clear();
                    renderer.GetPropertyBlock(_surfaceBlock, materialIndex);
                    // Indexed blocks override renderer-wide blocks in Unity.
                    if (_surfaceBlock.isEmpty) renderer.GetPropertyBlock(_surfaceBlock);
                    if (material.HasProperty(SmoothnessId))
                    {
                        _surfaceBlock.SetFloat(SmoothnessId, authored
                            ? (materialName.Contains("cap") ? .18f : .12f) : surfaceSmoothness);
                    }

                    // Unity's legacy Standard shader uses Glossiness for the
                    // same finish control; set it only when the imported shader
                    // exposes that property.
                    if (material.HasProperty(GlossinessId))
                    {
                        _surfaceBlock.SetFloat(GlossinessId, surfaceSmoothness);
                    }

                    if (material.HasProperty(BumpScaleId))
                    {
                        _surfaceBlock.SetFloat(BumpScaleId, authored
                            ? (materialName.Contains("cap") ? .20f : .075f) : surfaceNormalStrength);
                    }

                    renderer.SetPropertyBlock(_surfaceBlock, materialIndex);
                }
            }

            _surfaceStyleApplied = true;
        }

        private void OnDestroy()
        {
            foreach (var entry in _originalBounds)
                if (entry.Key != null) entry.Key.localBounds = entry.Value;
            _originalBounds.Clear();
            foreach (var material in _fallbackMaterials)
                if (material != null) Destroy(material);
            _fallbackMaterials.Clear();
            _fallbackBySource.Clear();
        }
    }
}
