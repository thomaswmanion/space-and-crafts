#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using SpaceAndCrafts.Core;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>
    /// Verifies the ten-world campaign catalog without opening or modifying scenes.
    /// Rainbow Kingdom is the sole playable world until the Level 1 slice gate passes.
    /// </summary>
    public static class WorldCatalogCampaignValidator
    {
        private const string CatalogPath = "Assets/SpaceAndCrafts/ScriptableObjects/Worlds/WorldCatalog.asset";
        private const int CampaignWorldCount = 10;
        private const string RainbowKingdomId = "rainbow_arrival";

        [MenuItem("Space & Crafts/Validate Ten-World Campaign Catalog")]
        public static void ValidateMenu()
        {
            var valid = Validate(out var report);
            if (valid)
            {
                Debug.Log("[Space & Crafts] Ten-world campaign catalog VALID.\n" + report);
            }
            else
            {
                Debug.LogError("[Space & Crafts] Ten-world campaign catalog FAILED.\n" + report);
            }

            if (Application.isBatchMode)
            {
                EditorApplication.Exit(valid ? 0 : 1);
            }
        }

        /// <summary>Checks catalog structure and scene asset references without loading any scene.</summary>
        public static bool Validate(out string report)
        {
            var details = new StringBuilder();
            var valid = true;
            var catalog = AssetDatabase.LoadAssetAtPath<WorldCatalog>(CatalogPath);
            if (catalog == null)
            {
                report = $"FAIL: WorldCatalog asset is missing at {CatalogPath}.";
                return false;
            }

            var worlds = catalog.worlds;
            if (worlds == null)
            {
                report = "FAIL: WorldCatalog.worlds is null.";
                return false;
            }

            if (worlds.Count != CampaignWorldCount)
            {
                valid = false;
                details.AppendLine($"FAIL: expected exactly {CampaignWorldCount} entries; found {worlds.Count}.");
            }
            else
            {
                details.AppendLine($"OK: exactly {CampaignWorldCount} campaign entries.");
            }

            var definitionsByIndex = new Dictionary<int, WorldDefinition>();
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var playableWorlds = new List<WorldDefinition>();
            for (var entry = 0; entry < worlds.Count; entry++)
            {
                var definition = worlds[entry];
                if (definition == null)
                {
                    valid = false;
                    details.AppendLine($"FAIL: catalog entry {entry + 1} is null.");
                    continue;
                }

                if (definition.worldIndex < 1 || definition.worldIndex > CampaignWorldCount)
                {
                    valid = false;
                    details.AppendLine($"FAIL: '{definition.name}' has out-of-range index {definition.worldIndex}.");
                }
                else if (definitionsByIndex.ContainsKey(definition.worldIndex))
                {
                    valid = false;
                    details.AppendLine($"FAIL: duplicate world index {definition.worldIndex} ('{definition.name}').");
                }
                else
                {
                    definitionsByIndex.Add(definition.worldIndex, definition);
                }

                var id = definition.worldId?.Trim();
                if (string.IsNullOrEmpty(id))
                {
                    valid = false;
                    details.AppendLine($"FAIL: '{definition.name}' has an empty world ID.");
                }
                else if (!ids.Add(id))
                {
                    valid = false;
                    details.AppendLine($"FAIL: duplicate world ID '{id}'.");
                }

                if (definition.systemsPlayable)
                {
                    playableWorlds.Add(definition);
                }

                ValidateSceneAsset(definition, entry, details, ref valid);
            }

            for (var index = 1; index <= CampaignWorldCount; index++)
            {
                if (!definitionsByIndex.ContainsKey(index))
                {
                    valid = false;
                    details.AppendLine($"FAIL: missing world index {index}; expected a contiguous 1–{CampaignWorldCount} sequence.");
                }
            }

            if (!definitionsByIndex.TryGetValue(1, out var rainbowKingdom))
            {
                valid = false;
                details.AppendLine("FAIL: Rainbow Kingdom must occupy campaign index 1.");
            }
            else
            {
                if (!string.Equals(rainbowKingdom.worldId?.Trim(), RainbowKingdomId, StringComparison.Ordinal))
                {
                    valid = false;
                    details.AppendLine($"FAIL: index 1 must be Rainbow Kingdom ('{RainbowKingdomId}'); found ID '{rainbowKingdom.worldId}'.");
                }

                if (string.IsNullOrWhiteSpace(rainbowKingdom.displayName)
                    || rainbowKingdom.displayName.IndexOf("Rainbow Kingdom", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    valid = false;
                    details.AppendLine("FAIL: index 1 display name must identify Rainbow Kingdom.");
                }

                if (!rainbowKingdom.systemsPlayable)
                {
                    valid = false;
                    details.AppendLine("FAIL: Rainbow Kingdom (Level 1) must remain playable at the current gate.");
                }
            }

            if (playableWorlds.Count != 1 || (playableWorlds.Count == 1 && playableWorlds[0].worldIndex != 1))
            {
                valid = false;
                details.AppendLine($"FAIL: only Rainbow Kingdom may be playable before the Level 1 gate passes; found {playableWorlds.Count} playable worlds.");
            }
            else
            {
                details.AppendLine("OK: Rainbow Kingdom is the only playable world; Levels 2–10 are gated.");
            }

            for (var index = 2; index <= CampaignWorldCount; index++)
            {
                if (definitionsByIndex.TryGetValue(index, out var laterWorld) && laterWorld.systemsPlayable)
                {
                    valid = false;
                    details.AppendLine($"FAIL: Level {index} ('{laterWorld.displayName}') must remain unplayable until Level 1 acceptance.");
                }
            }

            if (valid)
            {
                details.AppendLine("PASS: catalog indices, IDs, scene assets, and current playability gate are consistent.");
            }

            report = details.ToString();
            return valid;
        }

        private static void ValidateSceneAsset(
            WorldDefinition definition,
            int entryIndex,
            StringBuilder details,
            ref bool valid)
        {
            var scenePath = definition.scenePath?.Trim();
            if (string.IsNullOrEmpty(scenePath))
            {
                valid = false;
                details.AppendLine($"FAIL: catalog entry {entryIndex + 1} ('{definition.name}') has no scene path.");
                return;
            }

            var sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
            if (sceneAsset == null)
            {
                valid = false;
                details.AppendLine($"FAIL: world {definition.worldIndex} ('{definition.displayName}') references a missing scene asset: {scenePath}.");
                return;
            }

            details.AppendLine($"OK: Level {definition.worldIndex:00} scene asset exists ({scenePath}).");
        }
    }
}
#endif
