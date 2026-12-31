#if UNITY_EDITOR
using System;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class SplatBossVisualOcclusionProbe
    {
        public static void Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); return; }
            var root = new GameObject("Visual occlusion probe");
            root.transform.position = Vector3.up * 2000f;
            try
            {
                var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visual.transform.SetParent(root.transform, false);
                visual.GetComponent<Collider>().enabled = false;
                var target = root.AddComponent<CameraOcclusionFadeTarget>();
                target.Configure(visual.transform);
                Vector3 eye = root.transform.position + Vector3.back * 3f;
                bool blocked = target.IntersectsSight(eye, root.transform.position + Vector3.forward * 3f);
                bool clear = !target.IntersectsSight(eye, eye + Vector3.right * 3f);
                bool beyond = !target.IntersectsSight(eye, eye + Vector3.forward);
                done(blocked && clear && beyond,
                    $"Visual overhang={blocked}, clear={clear}, beyond segment={beyond}. Bounds-level test.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
#endif
