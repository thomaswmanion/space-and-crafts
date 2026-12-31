#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Core;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class SplatVisualBoundsProbe
    {
        public static IEnumerator Run(Transform player, Action<bool, string> finish)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || player == null)
            { finish(false, "An isolated player is required."); yield break; }

            var mode = player.GetComponent<SplatMeshyVisualMode>();
            var field = typeof(SplatMeshyVisualMode).GetField("_originalBounds",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Dictionary<SkinnedMeshRenderer, Bounds> originals = null;
            float deadline = Time.unscaledTime + 3f;
            while (mode != null && Time.unscaledTime < deadline)
            {
                originals = field?.GetValue(mode) as Dictionary<SkinnedMeshRenderer, Bounds>;
                if (originals != null && originals.Count > 0) break;
                yield return null;
            }
            if (mode == null || originals == null || originals.Count == 0)
            { finish(false, "No styled imported skinned bounds found."); yield break; }

            int checkedCount = 0;
            foreach (var entry in originals)
            {
                if (entry.Key == null) { finish(false, "Styled renderer was destroyed."); yield break; }
                var actual = entry.Key.localBounds;
                var expected = entry.Value;
                expected.Expand(expected.size * 0.25f);
                if (Vector3.Distance(actual.center, expected.center) > 0.001f
                    || Vector3.Distance(actual.size, expected.size) > Mathf.Max(0.001f, expected.size.magnitude * 0.001f))
                { finish(false, "Imported bounds differ from the expected single expansion."); yield break; }
                checkedCount++;
            }
            yield return null;
            finish(checkedCount > 0,
                $"Checked {checkedCount} expanded local bounds against saved originals. Screen-edge visual quality and culling performance remain untested.");
        }
    }
}
#endif
