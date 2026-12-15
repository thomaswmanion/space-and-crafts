#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using SpaceAndCrafts.AI;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    public static class World06CraftEnemiesInstaller
    {
        [MenuItem("Space & Crafts/Install World 6 Craft Enemies & Frost-Spool Yeti")]
        public static void InstallAllMenu() => InstallAll();

        public static void InstallAllBatch()
        {
            try { InstallAll(); if (Application.isBatchMode) EditorApplication.Exit(0); }
            catch (Exception ex) { Debug.LogError($"[World06CraftEnemiesInstaller] FAILED: {ex}"); if (Application.isBatchMode) EditorApplication.Exit(1); throw; }
        }

        public static void InstallAll()
        {
            CampaignWorldCraftBossInstaller.InstallWorld(new CampaignWorldCraftBossInstaller.WorldBossInstallConfig
            {
                ScenePath = "Assets/SpaceAndCrafts/Scenes/Worlds/World06_FrostedFilament.unity",
                BossFbxFile = "CraftFrostedFilamentBoss.fbx",
                BossPrefabName = "CraftFrostedFilamentBoss_Visual",
                VisualObjectName = "ART_FrostedFilamentBossVisual",
                VisualKind = CraftEnemyVisualKind.FrostedFilamentBoss,
                TopPart = "FrostCrownCrystal",
                BottomPart = "FrostBoot_L",
                FrontPart = "WardenChimeCrystal",
                CenterPart = "FrostSpoolBody",
                DangerRingMaterialName = "Mat_Frost_DangerRing",
                TextureFiles = new[] { "Craft_FrostYarn_Albedo.png" },
                SharedMaterialNames = new[] { "Mat_Craft_WoodDowel", "Mat_Craft_BrassMetal", "Mat_Craft_Charcoal" },
                MaterialSpecs = new Dictionary<string, CampaignWorldCraftBossInstaller.MatSpec>
                {
                    { "Mat_Frost_YarnBody", new CampaignWorldCraftBossInstaller.MatSpec(Color.white, 0f, 0.28f, "Craft_FrostYarn_Albedo.png") },
                    { "Mat_Frost_SnowFelt", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.94f, 0.97f, 1.0f), 0f, 0.30f) },
                    { "Mat_Frost_IceCrystal", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.48f, 0.90f, 1.0f), 0.12f, 0.86f) },
                    { "Mat_Frost_FilamentGlow", new CampaignWorldCraftBossInstaller.MatSpec(new Color(1.0f, 0.70f, 0.24f), 0.10f, 0.88f, null, new Color(1.0f, 0.68f, 0.22f) * 1.65f) },
                    { "Mat_Frost_EyeGlow", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.36f, 0.96f, 1.0f), 0.05f, 0.82f, null, new Color(0.36f, 0.96f, 1.0f) * 1.75f) },
                    { "Mat_Frost_PipBulb", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.42f, 0.94f, 1.0f), 0.05f, 0.80f, null, new Color(0.42f, 0.94f, 1.0f) * 1.65f) },
                    { "Mat_Frost_DangerRing", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.42f, 0.92f, 1.0f), 0f, 0.55f, null, new Color(0.42f, 0.92f, 1.0f) * 1.55f) },
                },
                IntroToast = "Frost-Spool Yeti chills the path — ignite your Heat Tape Torch!",
                PhaseTwoToast = "Frost-Spool Yeti spins a blizzard — dodge the ice stamp!",
                PhaseThreeToast = "Final freeze — thaw the glowing filament core!",
                ClearToast = "Filament thawed — the icy rainbow gleams open!",
            });
        }
    }
}
#endif
