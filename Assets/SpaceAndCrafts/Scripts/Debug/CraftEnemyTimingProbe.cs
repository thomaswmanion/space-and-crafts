#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class CraftEnemyTimingProbe
    {
        public static IEnumerator Run(Action<bool, string> done)
        {
            if (!Application.isPlaying || !PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated Play Mode required."); yield break; }
            while (Time.time < 1.1f) yield return null;
            var ink = Resources.Load<Shader>("Rendering/CraftWarningInk");
            bool warningShader = ink != null && ink.isSupported;
            int fittings = 0;
            foreach (var animator in UnityEngine.Object.FindObjectsByType<CraftEnemyAnimator>(FindObjectsInactive.Include))
                if (animator.isActiveAndEnabled)
                    foreach (var part in animator.GetComponentsInChildren<Transform>(true))
                        if (part.name == "Craft fittings" && part.GetComponentInChildren<MeshRenderer>(true) != null)
                            fittings++;
            var root = new GameObject("~Craft timing probe");
            root.SetActive(false);
            try
            {
                var mite = root.AddComponent<ScrapMite>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(ScrapMite);
                void Set(string field, object value) => type.GetField(field, flags).SetValue(mite, value);
                Set("_isAttackTelegraphing", true);
                Set("_attackTelegraphBlend", 1f);
                Set("_attackStrokeWeight", 0f);
                bool safeWindup = !mite.IsAttackStrikeActive;
                Set("_attackStrokeWeight", .8f);
                bool active = mite.IsAttackStrikeActive;
                Set("_isAttackTelegraphing", false);
                Set("_attackStrokeWeight", 0f);
                Set("_attackStrokeStartedAt", Time.time - .65f);
                bool recovery = !mite.IsAttackStrikeActive && mite.AttackSettleWeightForDiagnostics > 0f;
                Set("_attackStrokeStartedAt", Time.time - 1f);
                bool settled = mite.AttackSettleWeightForDiagnostics == 0f;
                done(warningShader && fittings > 0 && safeWindup && active && recovery && settled,
                    $"Warning shader={warningShader}, active fitted crafts={fittings}, Mite safe windup={safeWindup}, strike={active}, recovery={recovery}, settled={settled}. State gates staged; contact traversal untested.");
            }
            finally { UnityEngine.Object.Destroy(root); }
        }
    }
}
#endif
