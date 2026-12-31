#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class SplatRendererContinuityProbe
    {
        public static IEnumerator Run(Transform player, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || player == null)
            { done(false, "Isolated player required."); yield break; }
            var visual = SplatMeshyVisualMode.ResolveVisual(player);
            if (visual == null) { done(false, "Playable visual missing."); yield break; }
            var input = player.GetComponent<SplatInputReader>();
            var animator = visual.GetComponentInChildren<Animator>();
            if (input == null || animator == null) { done(false, "Player input or animator missing."); yield break; }
            var skins = visual.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var materials = new Dictionary<Renderer, Material[]>();
            foreach (var skin in skins)
                if (skin != null && skin.enabled && skin.gameObject.activeInHierarchy && skin.sharedMesh != null)
                    materials[skin] = skin.sharedMaterials;
            if (materials.Count == 0) { done(false, "No active skinned renderers."); yield break; }
            float maxStep = 0f, firstMovingBlend = -1f, peakBlend = 0f;
            int personality = Animator.StringToHash("Base Layer.Personality");
            int moveSpeed = Animator.StringToHash("MoveSpeed");
            bool hasPersonality = animator.HasState(0, personality);
            if (hasPersonality) animator.Play(personality, 0, .8f);
            var start = player.position;
            var previous = new Dictionary<Renderer, Vector3>();
            try
            {
                for (int frame = 0; frame < 90; frame++)
                {
                    input.DebugSetMove(frame >= 15 && frame < 65 ? Vector2.up : Vector2.zero);
                    yield return null;
                    float blend = animator.GetFloat(moveSpeed);
                    if (frame >= 15 && blend > .01f && firstMovingBlend < 0f) firstMovingBlend = blend;
                    peakBlend = Mathf.Max(peakBlend, blend);
                    foreach (var entry in materials)
                    {
                        var renderer = entry.Key;
                        if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                        { done(false, "A playable skin became inactive."); yield break; }
                        var current = renderer.sharedMaterials;
                        if (current.Length != entry.Value.Length)
                        { done(false, "Material count changed."); yield break; }
                        for (int i = 0; i < current.Length; i++)
                            if (current[i] != entry.Value[i]) { done(false, "Material identity changed."); yield break; }
                        var center = renderer.bounds.center - player.position;
                        if (float.IsNaN(center.sqrMagnitude) || float.IsInfinity(center.sqrMagnitude)
                            || renderer.bounds.size.sqrMagnitude <= 0f)
                        { done(false, "Invalid renderer bounds."); yield break; }
                        if (previous.TryGetValue(renderer, out var last))
                            maxStep = Mathf.Max(maxStep, Vector3.Distance(last, center));
                        previous[renderer] = center;
                    }
                }
            }
            finally { input.DebugClear(); }
            float travel = Vector3.ProjectOnPlane(player.position - start, Vector3.up).magnitude;
            done(maxStep < .5f && travel > .3f && peakBlend > .1f,
                $"Active skins={materials.Count}, max bounds step={maxStep:F3}m, travel={travel:F2}m, personality={hasPersonality}, first/peak move blend={firstMovingBlend:F2}/{peakBlend:F2}. Automated renderer and movement checks only; visual flicker requires capture.");
        }
    }
}
#endif
