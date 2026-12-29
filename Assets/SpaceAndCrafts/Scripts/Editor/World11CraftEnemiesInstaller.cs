#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using SpaceAndCrafts.AI;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    public static class World11CraftEnemiesInstaller
    {
        [MenuItem("Space & Crafts/Install World 11 Craft Enemies & Origami Astrolabe Owl")]
        public static void InstallAllMenu() => InstallAll();

        public static void InstallAllBatch()
        {
            try { InstallAll(); if (Application.isBatchMode) EditorApplication.Exit(0); }
            catch (Exception ex) { Debug.LogError($"[World11CraftEnemiesInstaller] FAILED: {ex}"); if (Application.isBatchMode) EditorApplication.Exit(1); throw; }
        }

        public static void InstallAll()
        {
            CampaignWorldCraftBossInstaller.InstallWorld(new CampaignWorldCraftBossInstaller.WorldBossInstallConfig
            {
                ScenePath = "Assets/SpaceAndCrafts/Scenes/Worlds/World11_PaperSkiesObservatory.unity",
                BossFbxFile = "CraftPaperObservatoryBoss.fbx",
                BossPrefabName = "CraftPaperObservatoryBoss_Visual",
                VisualObjectName = "ART_PaperObservatoryBossVisual",
                VisualKind = CraftEnemyVisualKind.PaperObservatoryBoss,
                TopPart = "OwlTuftCrown_L",
                BottomPart = "OwlBoot_L",
                FrontPart = "WardenChimeCrystal",
                CenterPart = "OwlOrigamiBody",
                DangerRingMaterialName = "Mat_Obs_DangerRing",
                TargetBossHeight = 3.30f,
                TextureFiles = new[] { "Craft_StarChartPaper_Albedo.png" },
                SharedMaterialNames = new[] { "Mat_Warden_IndigoPaper", "Mat_Craft_BrassMetal", "Mat_Craft_Charcoal" },
                MaterialSpecs = new Dictionary<string, CampaignWorldCraftBossInstaller.MatSpec>
                {
                    { "Mat_Obs_StarChartPaper", new CampaignWorldCraftBossInstaller.MatSpec(Color.white, 0.04f, 0.34f, "Craft_StarChartPaper_Albedo.png") },
                    { "Mat_Obs_AstrolabeGlow", new CampaignWorldCraftBossInstaller.MatSpec(new Color(1.0f, 0.86f, 0.34f), 0.12f, 0.88f, null, new Color(1.0f, 0.84f, 0.30f) * 1.65f) },
                    { "Mat_Obs_EyeGlow", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.36f, 0.92f, 1.0f), 0.05f, 0.84f, null, new Color(0.36f, 0.92f, 1.0f) * 1.75f) },
                    { "Mat_Obs_PipBulb", new CampaignWorldCraftBossInstaller.MatSpec(new Color(1.0f, 0.82f, 0.28f), 0.05f, 0.80f, null, new Color(1.0f, 0.82f, 0.28f) * 1.65f) },
                    { "Mat_Obs_DangerRing", new CampaignWorldCraftBossInstaller.MatSpec(new Color(1.0f, 0.82f, 0.34f), 0f, 0.55f, null, new Color(1.0f, 0.82f, 0.34f) * 1.55f) },
                },
                IntroToast = "Origami Astrolabe Owl charts the sky — align the brass rings!",
                PhaseTwoToast = "Astrolabe Owl folds its star-chart wings — watch the talon slam!",
                PhaseThreeToast = "Final constellation spin — unlock the golden zenith star!",
                ClearToast = "Paper skies clear — the astrolabe aligns toward Ribbon-Ridge Canyon!",
            });
        }
    }
}
#endif
