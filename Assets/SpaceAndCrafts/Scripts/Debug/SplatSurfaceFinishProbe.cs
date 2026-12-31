#if UNITY_EDITOR
using System;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Core;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class SplatSurfaceFinishProbe
    {
        public static void Run(Transform player, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); return; }
            var visual = SplatMeshyVisualMode.ResolveVisual(player);
            if (visual == null) { done(false, "Imported visual missing."); return; }
            int cap = 0, body = 0;
            var block = new MaterialPropertyBlock();
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (material == null || !material.HasProperty("_BumpScale")) continue;
                    string name = material.name.ToLowerInvariant();
                    block.Clear();
                    renderer.GetPropertyBlock(block, i);
                    float strength = block.GetFloat("_BumpScale");
                    if (name.Contains("mat_splat_cap") && Mathf.Abs(strength - .20f) < .001f) cap++;
                    if (name.Contains("mat_splat_body") && Mathf.Abs(strength - .075f) < .001f) body++;
                }
            }
            done(cap > 0 && body > 0, $"Styled cap/body material slots={cap}/{body}. Rendered appearance remains unreviewed.");
        }
    }
}
#endif
