#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using SpaceAndCrafts.AI;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    public static class World07CraftEnemiesInstaller
    {
        [MenuItem("Space & Crafts/Install World 7 Craft Enemies & Maestro Megaphone")]
        public static void InstallAllMenu() => InstallAll();

        public static void InstallAllBatch()
        {
            try { InstallAll(); if (Application.isBatchMode) EditorApplication.Exit(0); }
            catch (Exception ex) { Debug.LogError($"[World07CraftEnemiesInstaller] FAILED: {ex}"); if (Application.isBatchMode) EditorApplication.Exit(1); throw; }
        }

        public static void InstallAll()
        {
            CampaignWorldCraftBossInstaller.InstallWorld(new CampaignWorldCraftBossInstaller.WorldBossInstallConfig
            {
                ScenePath = "Assets/SpaceAndCrafts/Scenes/Worlds/World07_EchoAtelier.unity",
                BossFbxFile = "CraftEchoAtelierBoss.fbx",
                BossPrefabName = "CraftEchoAtelierBoss_Visual",
                VisualObjectName = "ART_EchoAtelierBossVisual",
                VisualKind = CraftEnemyVisualKind.EchoAtelierBoss,
                TopPart = "GramophoneHornCrown",
                BottomPart = "AtelierBoot_L",
                FrontPart = "WardenChimeCrystal",
                CenterPart = "AtelierDrumBody",
                DangerRingMaterialName = "Mat_Atelier_DangerRing",
                TextureFiles = new[] { "Craft_AtelierVelvet_Albedo.png" },
                SharedMaterialNames = new[] { "Mat_Craft_BrassMetal", "Mat_Craft_WoodDowel", "Mat_Craft_Charcoal" },
                MaterialSpecs = new Dictionary<string, CampaignWorldCraftBossInstaller.MatSpec>
                {
                    { "Mat_Atelier_VelvetBody", new CampaignWorldCraftBossInstaller.MatSpec(Color.white, 0.04f, 0.34f, "Craft_AtelierVelvet_Albedo.png") },
                    { "Mat_Atelier_SonicGlow", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.76f, 0.38f, 1.0f), 0.10f, 0.86f, null, new Color(0.76f, 0.38f, 1.0f) * 1.65f) },
                    { "Mat_Atelier_EyeGlow", new CampaignWorldCraftBossInstaller.MatSpec(new Color(1.0f, 0.86f, 0.24f), 0.05f, 0.82f, null, new Color(1.0f, 0.86f, 0.24f) * 1.75f) },
                    { "Mat_Atelier_PipBulb", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.86f, 0.44f, 1.0f), 0.05f, 0.80f, null, new Color(0.86f, 0.44f, 1.0f) * 1.65f) },
                    { "Mat_Atelier_DangerRing", new CampaignWorldCraftBossInstaller.MatSpec(new Color(0.80f, 0.36f, 1.0f), 0f, 0.55f, null, new Color(0.80f, 0.36f, 1.0f) * 1.55f) },
                },
                IntroToast = "Maestro Megaphone fills the hall — aim your Boom Dish Redirector!",
                PhaseTwoToast = "Maestro cranks the vinyl — watch the bass slam!",
                PhaseThreeToast = "Final encore — tune the last studio note!",
                ClearToast = "Studio stills — the sonic rainbow sings open!",
            });
        }
    }
}
#endif
