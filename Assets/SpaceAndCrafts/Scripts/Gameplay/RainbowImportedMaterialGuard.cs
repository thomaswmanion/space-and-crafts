using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.Rendering
{
    /// <summary>Repairs legacy imported mesh materials under the Rainbow open-land root.</summary>
    public sealed class RainbowImportedMaterialGuard : MonoBehaviour
    {
        private readonly Dictionary<Material, Material> _replacements = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Repair(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode _) => Repair(scene);

        private static void Repair(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || !scene.name.Contains("Arrival")) return;
            var root = GameObject.Find("World1_OpenLandRoot");
            if (root == null || root.GetComponent<RainbowImportedMaterialGuard>() != null) return;
            root.AddComponent<RainbowImportedMaterialGuard>().Apply();
        }

        private void Apply()
        {
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true))
            {
                var slots = renderer.sharedMaterials;
                var changed = false;
                for (var i = 0; i < slots.Length; i++)
                {
                    var source = slots[i];
                    if (source == null)
                    {
                        var fallback = RuntimeSurfaceMaterials.OpaqueTemplate;
                        if (fallback != null) { slots[i] = fallback; changed = true; }
                        continue;
                    }
                    var shader = source.shader;
                    var name = shader != null ? shader.name : string.Empty;
                    if (shader != null && shader.isSupported
                        && !name.StartsWith("Standard") && !name.StartsWith("Legacy Shaders/")
                        && !name.StartsWith("Autodesk Interactive") && !name.Contains("InternalErrorShader"))
                        continue;
                    if (!_replacements.TryGetValue(source, out var replacement))
                    {
                        var color = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor")
                            : source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white;
                        replacement = RuntimeSurfaceMaterials.CreateOpaque(source.name + " URP", color);
                        if (replacement == null) continue;
                        var texture = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap")
                            : source.HasProperty("_MainTex") ? source.GetTexture("_MainTex") : null;
                        if (texture != null) replacement.SetTexture("_BaseMap", texture);
                        _replacements.Add(source, replacement);
                    }
                    slots[i] = replacement;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = slots;
            }
        }

        private void OnDestroy()
        {
            foreach (var material in _replacements.Values)
                if (material != null) Destroy(material);
            _replacements.Clear();
        }
    }
}
