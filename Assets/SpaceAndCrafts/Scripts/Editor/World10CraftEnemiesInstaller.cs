#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using SpaceAndCrafts.AI;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    public static class World10CraftEnemiesInstaller
    {
        [MenuItem("Space & Crafts/Install World 10 Craft Enemies & Arch-Regent Prism-Scrap")]
        public static void InstallAllMenu() => InstallAll();

        public static void InstallAllBatch()
        {
            try { InstallAll(); if (Application.isBatchMode) EditorApplication.Exit(0); }
            catch (Exception ex) { Debug.LogError($"[World10CraftEnemiesInstaller] FAILED: {ex}"); if (Application.isBatchMode) EditorApplication.Exit(1); throw; }
        }

        public static void InstallAll()
        {
            CampaignWorldCraftBossInstaller.InstallWorld(new CampaignWorldCraftBossInstaller.WorldBossInstallConfig
            {
                ScenePath = "Assets/SpaceAndCrafts/Scenes/Worlds/World10_ScrapCathedral.unity",
                BossFbxFile = "CraftScrapCathedralBoss.fbx",
                BossPrefabName = "CraftScrapCathedralBoss_Visual",
                VisualObjectName = "ART_ScrapCathedralBossVisual",
                VisualKind = CraftEnemyVisualKind.ScrapCathedralBoss,
                TopPart = "CathedralSpireCrown",
                BottomPart = "CathedralBoot_L",
                FrontPart = "WardenChimeCrystal",
                CenterPart = "CathedralNaveBody",
                DangerRingMaterialName = "Mat_Cathedral_DangerRing",
                TargetBossHeight = 3.55f,
                TextureFiles = new[] { "Craft_StainedGlass_Albedo.png" },
                SharedMaterialNames = new[] { "Mat_Warden_StampPaper", "Mat_Warden_IndigoPaper", "Mat_Craft_Charcoal" },
                MaterialSpecs = new Dictionary<string, CampaignWorldCraftBossInstaller.MatSpec>
                {
                    { "Mat_Cathedral_StainedGlass", new CampaignWorldCraftBossInstaller.MatSpec(Color.white, 0.10f, 0.78f, "Craft_StainedGlass_Albedo.png", new Color(0.24f, 0.22f, 0.30f)) },
                    { "Mat_Cathedral_RoyalGold", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.98f, 0.80f, 0.26f), 0.78f, 0.76f) },
                    { "Mat_Cathedral_PrismGlow", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.42f, 0.98f, 1.0f), 0.12f, 0.90f, null, new Color(0.42f, 0.98f, 1.0f) * 1.75f) },
                    { "Mat_Cathedral_EyeGlow", new CampaignWorldCraftBossInstaller.MatSpec(new Color(1.0f, 0.88f, 0.28f), 0.05f, 0.84f, null, new Color(1.0f, 0.88f, 0.28f) * 1.85f) },
                    { "Mat_Cathedral_PipBulb", new CampaignWorldCraftBossInstaller.MatSpec(new Color(1.0f, 0.78f, 0.24f), 0.05f, 0.82f, null, new Color(1.0f, 0.78f, 0.24f) * 1.70f) },
                    { "Mat_Cathedral_RosePetal", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.98f, 0.34f, 0.66f), 0.10f, 0.82f, null, new Color(0.92f, 0.28f, 0.62f) * 1.45f) },
                    { "Mat_Cathedral_DangerRing", new CampaignWorldCraftBossInstaller.MatSpec(new Color(1.0f, 0.78f, 0.28f), 0f, 0.55f, null, new Color(1.0f, 0.78f, 0.28f) * 1.65f) },
                },
                IntroToast = "Arch-Regent Prism-Scrap awaits — raise your Glass-Sail Shield!",
                PhaseTwoToast = "The Rose Window blazes — brace for the cathedral chime slam!",
                PhaseThreeToast = "Final grand crescendo — unlock the Rainbow Crown!",
                ClearToast = "Cathedral bright — the Final Rainbow unites all ten kingdoms!",
            });
        }
    }
}
#endif
