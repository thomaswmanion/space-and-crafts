#if UNITY_EDITOR
using System;
using System.Reflection;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowCombinationChoiceProbe
    {
        public static void Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); return; }
            var workshop = UnityEngine.Object.FindAnyObjectByType<RainbowMaterialWorkshop>();
            var table = UnityEngine.Object.FindAnyObjectByType<RainbowCombinationTable>();
            if (workshop == null || table == null || table.IsOpen)
            { done(false, "Fresh field table required."); return; }
            // Stage material discoveries in the isolated save through real nodes.
            workshop.MaterialNode(1).Interact(null);
            workshop.MaterialNode(2).Interact(null);
            table.Interact(null);
            if (!table.IsOpen) { done(false, "Table did not open."); return; }
            try
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                Button compare = typeof(RainbowCombinationTable).GetField("_compareButton", flags)?.GetValue(table) as Button;
                Button track = typeof(RainbowCombinationTable).GetField("_trackButton", flags)?.GetValue(table) as Button;
                var choice = typeof(RainbowCombinationTable).GetField("_recipeChoice", flags);
                if (compare == null || track == null || choice == null)
                { done(false, "Comparison controls missing."); return; }
                table.Select(1); table.Select(2); // Resin + Coil makes a span or pressure jet.
                bool separate = compare.interactable && !track.interactable;
                compare.onClick.Invoke();
                bool advanced = (int)choice.GetValue(table) == 1;
                table.Select(4); // Missing iron remains trackable while the pair is selected.
                bool trackAvailable = track.interactable && compare.interactable;
                if (trackAvailable) track.onClick.Invoke();
                done(separate && advanced && trackAvailable,
                    $"Compare independent={separate}, result advanced={advanced}, missing sample trackable={trackAvailable}. Staged materials and UI clicks; physical input untested.");
            }
            finally
            {
                var close = typeof(RainbowCombinationTable).GetMethod("Close", BindingFlags.Instance | BindingFlags.NonPublic);
                close?.Invoke(table, new object[] { null });
            }
        }
    }
}
#endif
