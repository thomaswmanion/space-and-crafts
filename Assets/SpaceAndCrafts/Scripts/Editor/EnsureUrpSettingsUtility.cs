#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>
    /// Ensures Assets/Settings/RainbowURP.asset exists and is assigned to Graphics and Quality settings
    /// when a clean source snapshot omits the serialized URP asset.
    /// </summary>
    public static class EnsureUrpSettingsUtility
    {
        private const string SettingsDir = "Assets/Settings";
        private const string RendererPath = SettingsDir + "/RainbowURP_Renderer.asset";
        private const string PipelinePath = SettingsDir + "/RainbowURP.asset";

        [MenuItem("Space & Crafts/Setup/Ensure URP Pipeline Asset")]
        public static void EnsureUrpAsset()
        {
            if (!AssetDatabase.IsValidFolder(SettingsDir))
            {
                Directory.CreateDirectory(SettingsDir);
                AssetDatabase.Refresh();
            }

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
                if (renderer == null)
                {
                    renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(renderer, RendererPath);
                }

                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                pipeline.supportsHDR = true;
                pipeline.msaaSampleCount = 4;
                pipeline.shadowDistance = 120f;
                pipeline.shadowCascadeCount = 2;
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
                Debug.Log($"[Space & Crafts] Created URP pipeline asset at {PipelinePath}");
            }
            else
            {
                Debug.Log($"[Space & Crafts] Found existing URP pipeline asset at {PipelinePath}");
            }

            GraphicsSettings.defaultRenderPipeline = pipeline;

            int originalQuality = QualitySettings.GetQualityLevel();
            int qualityCount = QualitySettings.names.Length;
            for (int i = 0; i < qualityCount; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(originalQuality, false);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Space & Crafts] URP pipeline asset verified and assigned to GraphicsSettings and all Quality levels.");
        }

        public static void RunFromCli()
        {
            EnsureUrpAsset();
        }
    }
}
#endif
