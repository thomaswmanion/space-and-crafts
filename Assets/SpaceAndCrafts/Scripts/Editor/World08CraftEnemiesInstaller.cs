#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using SpaceAndCrafts.AI;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    public static class World08CraftEnemiesInstaller
    {
        [MenuItem("Space & Crafts/Install World 8 Craft Enemies & Barnacle Bottle-Bot")]
        public static void InstallAllMenu() => InstallAll();

        public static void InstallAllBatch()
        {
            try { InstallAll(); if (Application.isBatchMode) EditorApplication.Exit(0); }
            catch (Exception ex) { Debug.LogError($"[World08CraftEnemiesInstaller] FAILED: {ex}"); if (Application.isBatchMode) EditorApplication.Exit(1); throw; }
        }

        public static void InstallAll()
        {
            CampaignWorldCraftBossInstaller.InstallWorld(new CampaignWorldCraftBossInstaller.WorldBossInstallConfig
            {
                ScenePath = "Assets/SpaceAndCrafts/Scenes/Worlds/World08_TideTinkerYard.unity",
                BossFbxFile = "CraftTideTinkerBoss.fbx",
                BossPrefabName = "CraftTideTinkerBoss_Visual",
                VisualObjectName = "ART_TideTinkerBossVisual",
                VisualKind = CraftEnemyVisualKind.TideTinkerBoss,
                TopPart = "LighthouseCrown",
                BottomPart = "DiverBoot_L",
                FrontPart = "WardenChimeCrystal",
                CenterPart = "TideDiverBody",
                DangerRingMaterialName = "Mat_Tide_DangerRing",
                TextureFiles = new[] { "Craft_TideTin_Albedo.png" },
                SharedMaterialNames = new[] { "Mat_Craft_BrassMetal", "Mat_Craft_WoodDowel", "Mat_Craft_CardboardKraft", "Mat_Craft_Charcoal" },
                MaterialSpecs = new Dictionary<string, CampaignWorldCraftBossInstaller.MatSpec>
                {
                    { "Mat_Tide_SeafoamTin", new CampaignWorldCraftBossInstaller.MatSpec(Color.white, 0.45f, 0.60f, "Craft_TideTin_Albedo.png") },
                    { "Mat_Tide_CoralRed", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.94f, 0.30f, 0.26f), 0.06f, 0.50f) },
                    { "Mat_Tide_SeaGlassGlow", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.28f, 0.98f, 0.88f), 0.12f, 0.88f, null, new Color(0.28f, 0.98f, 0.88f) * 1.65f) },
                    { "Mat_Tide_EyeGlow", new CampaignWorldCraftBossInstaller.MatSpec(new Color(1.0f, 0.84f, 0.24f), 0.05f, 0.82f, null, new Color(1.0f, 0.84f, 0.24f) * 1.75f) },
                    { "Mat_Tide_PipBulb", new CampaignWorldCraftBossInstaller.MatSpec(new Color(1.0f, 0.42f, 0.32f), 0.05f, 0.80f, null, new Color(1.0f, 0.42f, 0.32f) * 1.65f) },
                    { "Mat_Tide_DangerRing", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.24f, 0.92f, 0.86f), 0f, 0.55f, null, new Color(0.24f, 0.92f, 0.86f) * 1.55f) },
                },
                IntroToast = "Barnacle Bottle-Bot guards the dock — fire up your Vacuum Skimmer!",
                PhaseTwoToast = "Barnacle spins the ship wheel — brace for the anchor slam!",
                PhaseThreeToast = "High tide surge — clear the last sea-glass seal!",
                ClearToast = "Tide yard clear — the salt rainbow rises open!",
            });
        }
    }
}
#endif
