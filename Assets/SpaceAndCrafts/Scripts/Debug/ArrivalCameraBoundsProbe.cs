#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using UnityEngine;

namespace SpaceAndCrafts.DebugTools
{
    public static class ArrivalCameraBoundsProbe
    {
        public static IEnumerator Run(Action<bool, string> done)
        {
            if (!Application.isPlaying || !PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                done(false, "Isolated Play Mode required.");
                yield break;
            }
            var root = new GameObject("~CameraBoundsProbe");
            root.transform.position = new Vector3(20000f, 10000f, 20000f);
            bool hit = false, miss = false, disabled = false, collected = false;
            try
            {
                var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visual.transform.SetParent(root.transform, false);
                var renderer = visual.GetComponent<Renderer>();
                var target = root.AddComponent<CameraOcclusionFadeTarget>();
                target.Configure(visual.transform);
                Vector3 center = visual.transform.position;
                hit = target.IntersectsSight(center - Vector3.forward * 3f, center + Vector3.forward * 3f);
                miss = !target.IntersectsSight(center + Vector3.right * 2f - Vector3.forward * 3f,
                    center + Vector3.right * 2f + Vector3.forward * 3f);
                renderer.enabled = false;
                disabled = !target.IntersectsSight(center - Vector3.forward * 3f, center + Vector3.forward * 3f);
                var renderers = new System.Collections.Generic.List<Renderer>();
                target.AddRenderersTo(renderers);
                collected = renderers.Count == 1 && renderers[0] == renderer;
            }
            finally
            {
                UnityEngine.Object.Destroy(root);
            }
            yield return null;
            done(hit && miss && disabled && collected,
                $"Bounds sight hit={hit}, clear sight={miss}, disabled ignored={disabled}, renderer registered={collected}. "
                + "Synthetic geometry only; natural camera framing remains untested.");
        }
    }
}
#endif
