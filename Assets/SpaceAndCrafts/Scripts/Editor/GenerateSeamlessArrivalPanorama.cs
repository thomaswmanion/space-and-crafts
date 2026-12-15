using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>
    /// Creates a versioned, edge-matched copy of the authored Rainbow panorama.
    /// Only a narrow strip at each horizontal edge is touched; the source stays intact.
    /// </summary>
    public static class GenerateSeamlessArrivalPanorama
    {
        private const string SourceAssetPath =
            "Assets/SpaceAndCrafts/Resources/Environment/ArrivalNordicFjordPanoramaStarsV2.png";
        private const string OutputAssetPath =
            "Assets/SpaceAndCrafts/Resources/Environment/ArrivalNordicFjordPanoramaStarsV3.png";
        private const float EdgeBlendFraction = 0.03f;

        [MenuItem("Space & Crafts/Assets/Generate Seamless Arrival Panorama V3")]
        public static void Generate()
        {
            var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var sourcePath = Path.Combine(projectRoot, SourceAssetPath);
            var outputPath = Path.Combine(projectRoot, OutputAssetPath);
            if (!File.Exists(sourcePath))
            {
                throw new FileNotFoundException("The authored Star-rich Arrival panorama was not found.", sourcePath);
            }

            if (File.Exists(outputPath))
            {
                throw new IOException("The versioned seamless panorama already exists; it was left untouched.");
            }

            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            var output = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            try
            {
                if (!ImageConversion.LoadImage(source, File.ReadAllBytes(sourcePath), false))
                {
                    throw new InvalidDataException("Unity could not decode the authored Arrival panorama.");
                }

                var width = source.width;
                var height = source.height;
                var edgeBlend = Mathf.Clamp(Mathf.RoundToInt(width * EdgeBlendFraction), 2, width / 4);
                var pixels = source.GetPixels32();
                var originals = (Color32[])pixels.Clone();
                for (var y = 0; y < height; y++)
                {
                    var row = y * width;
                    for (var x = 0; x <= edgeBlend; x++)
                    {
                        var rightX = width - 1 - x;
                        var weight = x / (float)edgeBlend;
                        weight = weight * weight * (3f - 2f * weight);
                        var left = originals[row + x];
                        var right = originals[row + rightX];
                        var shared = AverageLinear(left, right);
                        pixels[row + x] = Color32.Lerp(shared, left, weight);
                        pixels[row + rightX] = Color32.Lerp(shared, right, weight);
                    }
                }

                output.Reinitialize(width, height, TextureFormat.RGBA32, false);
                output.SetPixels32(pixels);
                output.Apply(false, false);
                Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
                File.WriteAllBytes(outputPath, output.EncodeToPNG());
                AssetDatabase.ImportAsset(OutputAssetPath, ImportAssetOptions.ForceUpdate);

                if (AssetImporter.GetAtPath(OutputAssetPath) is TextureImporter importer)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.textureShape = TextureImporterShape.Texture2D;
                    importer.sRGBTexture = true;
                    importer.wrapMode = TextureWrapMode.Repeat;
                    importer.mipmapEnabled = true;
                    importer.SaveAndReimport();
                }

                AssetDatabase.SaveAssets();
                Debug.Log($"[ArrivalPanorama] Generated {OutputAssetPath} from the unchanged V2 source. " +
                          $"Matched {edgeBlend}px at each wrapped edge; dimensions {width}x{height}.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(source);
                UnityEngine.Object.DestroyImmediate(output);
            }
        }

        private static Color32 AverageLinear(Color32 a, Color32 b)
        {
            return new Color32(
                AverageLinear(a.r, b.r),
                AverageLinear(a.g, b.g),
                AverageLinear(a.b, b.b),
                (byte)((a.a + b.a + 1) / 2));
        }

        private static byte AverageLinear(byte a, byte b)
        {
            var linearA = Mathf.GammaToLinearSpace(a / 255f);
            var linearB = Mathf.GammaToLinearSpace(b / 255f);
            return (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.LinearToGammaSpace((linearA + linearB) * 0.5f) * 255f), 0, 255);
        }
    }
}
