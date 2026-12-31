#if UNITY_EDITOR
using System;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowPortableAssemblyProbe
    {
        public static void Run(GameObject builder, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || builder == null)
            { done(false, "Isolated session and builder required."); return; }
            var workshop = UnityEngine.Object.FindAnyObjectByType<RainbowMaterialWorkshop>();
            var inventory = UnityEngine.Object.FindAnyObjectByType<InventoryComponent>();
            var session = UnityEngine.Object.FindAnyObjectByType<LevelSession>();
            if (workshop == null || inventory == null || session == null)
            { done(false, "Rainbow workshop, inventory and session required."); return; }
            RainbowMaterialRecipePad pad = null;
            for (int i = 0; i < workshop.RecipeCount; i++)
            {
                var candidate = workshop.Recipe(i);
                if (candidate != null && RainbowPortableCraftKit.Supports(candidate.RecipeId)
                    && !candidate.Built && !session.HasInvention(candidate.RecipeId)
                    && candidate.RequiredMaterials != null && !inventory.HasAll(candidate.RequiredMaterials))
                { pad = candidate; break; }
            }
            if (pad == null) { done(false, "Fresh portable recipe with missing material required."); return; }
            string comparisonId = null;
            for (int i = 0; i < workshop.RecipeCount; i++)
            {
                var other = workshop.Recipe(i);
                if (other != null && other.RecipeId != pad.RecipeId && !other.Built
                    && !session.HasInvention(other.RecipeId) && !PlayerProgressSave.WasFieldAssembled(other.RecipeId))
                { comparisonId = other.RecipeId; break; }
            }
            if (PlayerProgressSave.WasFieldAssembled(pad.RecipeId))
            { done(false, "Fresh field origin required."); return; }
            bool missingRejected = !pad.TryAssemblePortable(builder);
            foreach (var id in pad.RequiredMaterials)
            {
                if (inventory.Has(id)) continue;
                var definition = ScriptableObject.CreateInstance<CollectibleDefinition>();
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new IdData { id = id }), definition);
                GameEvents.RaiseCollectibleAcquired(definition);
                UnityEngine.Object.Destroy(definition);
            }
            int events = 0;
            Action<string> handler = id => { if (id == pad.RecipeId) events++; };
            GameEvents.BuildCompleted += handler;
            bool built, duplicateRejected;
            try
            {
                built = pad.TryAssemblePortable(builder);
                duplicateRejected = !pad.TryAssemblePortable(builder);
            }
            finally { GameEvents.BuildCompleted -= handler; }
            bool progressed = pad.Built && session.HasInvention(pad.RecipeId);
            if (comparisonId != null) GameEvents.RaiseBuildCompleted(comparisonId);
            var saved = PlayerProgressSave.Load();
            bool origin = PlayerProgressSave.WasFieldAssembled(pad.RecipeId)
                && saved.fieldAssembledInventionIds != null && saved.fieldAssembledInventionIds.Contains(pad.RecipeId)
                && saved.unlockedInventionIds.Contains(pad.RecipeId);
            bool distinct = comparisonId != null && session.HasInvention(comparisonId)
                && saved.unlockedInventionIds.Contains(comparisonId) && !PlayerProgressSave.WasFieldAssembled(comparisonId)
                && !saved.fieldAssembledInventionIds.Contains(comparisonId);
            done(missingRejected && built && duplicateRejected && progressed && events == 1 && origin && distinct,
                $"Missing rejected={missingRejected}, built={built}, duplicate rejected={duplicateRejected}, progression={progressed}, events={events}, saved origin={origin}, other recipe unmarked={distinct}. Staged inventory only.");
        }

        [Serializable] private sealed class IdData { public string id; }
    }
}
#endif
