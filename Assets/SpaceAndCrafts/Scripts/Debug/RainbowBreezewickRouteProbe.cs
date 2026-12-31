#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowBreezewickRouteProbe
    {
        public static IEnumerator Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated save required."); yield break; }
            var quest = UnityEngine.Object.FindAnyObjectByType<RainbowBreezewickQuest>();
            var atlas = UnityEngine.Object.FindAnyObjectByType<RainbowExpanseAtlas>();
            var trail = UnityEngine.Object.FindAnyObjectByType<RainbowBreezewickTrail>();
            if (quest == null || atlas == null || trail == null)
            { done(false, "Missing quest, atlas or trail."); yield break; }

            float worst = 0f;
            for (int i = 0; i <= 40; i++)
            {
                Vector2 xz = RainbowBreezewickTrail.TrailPoint(i / 40f);
                Vector3 origin = new Vector3(xz.x, RainbowExpanseTerrain.HeightAt(xz.x, xz.y) + 12f, xz.y);
                if (!Physics.Raycast(origin, Vector3.down, out var hit, 30f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                { done(false, $"No ground at trail sample {i}."); yield break; }
                worst = Mathf.Max(worst, Mathf.Abs(hit.point.y - RainbowExpanseTerrain.HeightAt(xz.x, xz.y)));
            }
            var flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var count = typeof(RainbowExpanseAtlas).GetMethod("Count", flags);
            var title = typeof(RainbowExpanseAtlas).GetMethod("Title", flags);
            var position = typeof(RainbowExpanseAtlas).GetMethod("Position", flags);
            if (count == null || title == null || position == null)
            { done(false, "Atlas inspection API unavailable."); yield break; }
            var sectionType = count.GetParameters()[0].ParameterType;
            var section = Enum.Parse(sectionType, "Quests");
            int total = (int)count.Invoke(atlas, new[] { section });
            for (int i = 0; i < total; i++)
            {
                if ((string)title.Invoke(atlas, new object[] { section, i }) != RainbowBreezewickQuest.Title) continue;
                var target = (Vector3)position.Invoke(atlas, new object[] { section, i });
                bool correct = Vector3.Distance(target, quest.Target) < .1f;
                done(correct, $"41 trail samples grounded, max terrain offset {worst:F2}m; atlas target correct={correct}. Walking and visual readability untested.");
                yield break;
            }
            done(false, "Breezewick missing from atlas.");
        }
    }
}
#endif
