#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using SpaceAndCrafts.AI;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    public static class World09CraftEnemiesInstaller
    {
        [MenuItem("Space & Crafts/Install World 9 Craft Enemies & Star-Sprout Terrarium")]
        public static void InstallAllMenu() => InstallAll();

        public static void InstallAllBatch()
        {
            try { InstallAll(); if (Application.isBatchMode) EditorApplication.Exit(0); }
            catch (Exception ex) { Debug.LogError($"[World09CraftEnemiesInstaller] FAILED: {ex}"); if (Application.isBatchMode) EditorApplication.Exit(1); throw; }
        }

        public static void InstallAll()
        {
            CampaignWorldCraftBossInstaller.InstallWorld(new CampaignWorldCraftBossInstaller.WorldBossInstallConfig
            {
                ScenePath = "Assets/SpaceAndCrafts/Scenes/Worlds/World09_NebulaNursery.unity",
                BossFbxFile = "CraftNebulaNurseryBoss.fbx",
                BossPrefabName = "CraftNebulaNurseryBoss_Visual",
                VisualObjectName = "ART_NebulaNurseryBossVisual",
                VisualKind = CraftEnemyVisualKind.NebulaNurseryBoss,
                TopPart = "StarMobileCrown",
                BottomPart = "NebulaBoot_L",
                FrontPart = "WardenChimeCrystal",
                CenterPart = "NebulaPotBody",
                DangerRingMaterialName = "Mat_Nebula_DangerRing",
                TextureFiles = new[] { "Craft_NebulaPaper_Albedo.png" },
                SharedMaterialNames = new[] { "Mat_Craft_BrassMetal", "Mat_Craft_CardboardKraft", "Mat_Marsh_LimeLeaf", "Mat_Craft_Charcoal" },
                MaterialSpecs = new Dictionary<string, CampaignWorldCraftBossInstaller.MatSpec>
                {
                    { "Mat_Nebula_CosmosPaper", new CampaignWorldCraftBossInstaller.MatSpec(Color.white, 0.04f, 0.36f, "Craft_NebulaPaper_Albedo.png") },
                    { "Mat_Nebula_RosePetal", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.94f, 0.42f, 0.78f), 0f, 0.38f) },
                    { "Mat_Nebula_StarSeedGlow", new CampaignWorldCraftBossInstaller.MatSpec(new Color(1.0f, 0.90f, 0.34f), 0.10f, 0.88f, null, new Color(1.0f, 0.88f, 0.30f) * 1.65f) },
                    { "Mat_Nebula_EyeGlow", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.42f, 0.96f, 1.0f), 0.05f, 0.82f, null, new Color(0.42f, 0.96f, 1.0f) * 1.75f) },
                    { "Mat_Nebula_PipBulb", new CampaignWorldCraftBossInstaller.MatSpec(new Color(1.0f, 0.88f, 0.32f), 0.05f, 0.80f, null, new Color(1.0f, 0.88f, 0.32f) * 1.65f) },
                    { "Mat_Nebula_DangerRing", new CampaignWorldCraftBossInstaller.MatSpec(new Color(1.0f, 0.82f, 0.32f), 0f, 0.55f, null, new Color(1.0f, 0.82f, 0.32f) * 1.55f) },
                },
                IntroToast = "Star-Sprout Terrarium guards the cosmos — bloom your Star-Seed Planter!",
                PhaseTwoToast = "Star-Sprout spins its constellation — watch the comet slam!",
                PhaseThreeToast = "Final starlight bloom — awaken the last nebula seed!",
                ClearToast = "Nursery blooms — the star rainbow unfolds to Scrap Cathedral!",
            });
        }
    }
}
#endif
