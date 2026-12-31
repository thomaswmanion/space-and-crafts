#if UNITY_EDITOR
using System;
using System.Reflection;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class ScrapSpitterCancelProbe
    {
        public static void Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); return; }
            var root = new GameObject("Spitter cancellation probe");
            root.transform.position = Vector3.up * 2000f;
            var other = new GameObject("Adjacent attack");
            other.transform.SetParent(root.transform, false);
            try
            {
                var spitter = root.AddComponent<ScrapSpitter>();
                var contender = other.AddComponent<ScrapSpitter>();
                const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
                var type = typeof(ScrapSpitter);
                var start = type.GetField("_windupStartedAt", flags);
                var locked = type.GetField("_aimLocked", flags);
                var weight = type.GetField("<WindupWeight>k__BackingField", flags);
                var interrupted = type.GetField("_interruptedWindupWeight", flags);
                var recovery = type.GetField("_interruptedWindupStartedAt", flags);
                var retry = type.GetField("_nextFire", flags);
                var cancel = type.GetMethod("CancelBlockedWindup", flags);
                if (start == null || locked == null || weight == null || interrupted == null
                    || recovery == null || retry == null || cancel == null)
                { done(false, "Spitter cancellation state missing."); return; }

                bool committed = LandAttackSpacing.TryCommit(spitter, 2f);
                bool blocked = !LandAttackSpacing.TryCommit(contender, 2f);
                start.SetValue(spitter, Mathf.Max(0f, Time.time));
                locked.SetValue(spitter, true);
                weight.SetValue(spitter, .8f);
                cancel.Invoke(spitter, null);
                bool reset = (float)start.GetValue(spitter) < 0f && !(bool)locked.GetValue(spitter);
                bool smooth = Mathf.Approximately((float)interrupted.GetValue(spitter), .8f)
                    && (float)recovery.GetValue(spitter) >= 0f && (float)retry.GetValue(spitter) > Time.time;
                bool released = LandAttackSpacing.TryCommit(contender, 2f);
                done(committed && blocked && reset && smooth && released,
                    $"Commit={committed}, spacing blocked={blocked}, reset={reset}, recovery={smooth}, released={released}. Production cancellation helper with staged state.");
            }
            finally
            {
                var spitter = root.GetComponent<ScrapSpitter>();
                var contender = other.GetComponent<ScrapSpitter>();
                if (spitter != null) LandAttackSpacing.Release(spitter);
                if (contender != null) LandAttackSpacing.Release(contender);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
#endif
