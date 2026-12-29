#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using SpaceAndCrafts.AI;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    public static class World12CraftEnemiesInstaller
    {
        [MenuItem("Space & Crafts/Install World 12 Craft Enemies & Spool-Weaver Titan")]
        public static void InstallAllMenu() => InstallAll();

        public static void InstallAllBatch()
        {
            try { InstallAll(); if (Application.isBatchMode) EditorApplication.Exit(0); }
            catch (Exception ex) { Debug.LogError($"[World12CraftEnemiesInstaller] FAILED: {ex}"); if (Application.isBatchMode) EditorApplication.Exit(1); throw; }
        }

        public static void InstallAll()
        {
            CampaignWorldCraftBossInstaller.InstallWorld(new CampaignWorldCraftBossInstaller.WorldBossInstallConfig
            {
                ScenePath = "Assets/SpaceAndCrafts/Scenes/Worlds/World12_RibbonRidgeCanyon.unity",
                BossFbxFile = "CraftRibbonCanyonBoss.fbx",
                BossPrefabName = "CraftRibbonCanyonBoss_Visual",
                VisualObjectName = "ART_RibbonCanyonBossVisual",
                VisualKind = CraftEnemyVisualKind.RibbonCanyonBoss,
                TopPart = "NeedleCrownL",
                BottomPart = "CanyonBoot_L",
                FrontPart = "WardenChimeCrystal",
                CenterPart = "RibbonSpoolBody",
                DangerRingMaterialName = "Mat_Canyon_DangerRing",
                TargetBossHeight = 3.35f,
                TextureFiles = new[] { "Craft_WovenRibbon_Albedo.png" },
                SharedMaterialNames = new[] { "Mat_Tide_CoralRed", "Mat_Craft_WoodDowel", "Mat_Craft_BrassMetal", "Mat_Craft_Charcoal" },
                MaterialSpecs = new Dictionary<string, CampaignWorldCraftBossInstaller.MatSpec>
                {
                    { "Mat_Canyon_WovenRibbon", new CampaignWorldCraftBossInstaller.MatSpec(Color.white, 0.04f, 0.40f, "Craft_WovenRibbon_Albedo.png") },
                    { "Mat_Canyon_AmberGlow", new CampaignWorldCraftBossInstaller.MatSpec(new Color(1.0f, 0.68f, 0.22f), 0.12f, 0.88f, null, new Color(1.0f, 0.66f, 0.20f) * 1.65f) },
                    { "Mat_Canyon_EyeGlow", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.34f, 0.96f, 0.92f), 0.05f, 0.84f, null, new Color(0.34f, 0.96f, 0.92f) * 1.75f) },
                    { "Mat_Canyon_PipBulb", new CampaignWorldCraftBossInstaller.MatSpec(new Color(1.0f, 0.66f, 0.24f), 0.05f, 0.80f, null, new Color(1.0f, 0.66f, 0.24f) * 1.65f) },
                    { "Mat_Canyon_DangerRing", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.96f, 0.56f, 0.24f), 0f, 0.55f, null, new Color(0.96f, 0.56f, 0.24f) * 1.55f) },
                },
                IntroToast = "Spool-Weaver Titan guards the ridge — unravel the woven seal!",
                PhaseTwoToast = "The loom wheel speeds up — dodge the wooden spool slam!",
                PhaseThreeToast = "Final golden stitch — break the last canyon thread!",
                ClearToast = "Ribbons unfurl — golden light floods Ribbon-Ridge Canyon!",
            });
        }
    }
}
#endif
