#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Debugging
{
    /// <summary>Captures staged views for visual review during the isolated land batch.</summary>
    public static class RainbowExpanseVisualReview
    {
        public static void Capture(bool regional = false)
        {
            var source = Camera.main;
            if (source == null) return;
            var host = new GameObject("~Rainbow review camera");
            var camera = host.AddComponent<Camera>();
            camera.enabled = false;
            camera.CopyFrom(source);
            camera.enabled = false;
            var sourceData = source.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (sourceData != null)
            {
                var reviewData = camera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                reviewData.renderPostProcessing = sourceData.renderPostProcessing;
                reviewData.volumeLayerMask = sourceData.volumeLayerMask;
                reviewData.volumeTrigger = sourceData.volumeTrigger;
                reviewData.antialiasing = sourceData.antialiasing;
            }
            camera.cullingMask &= ~(1 << 5);
            var texture = new RenderTexture(1280, 720, 24);
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                Directory.CreateDirectory("Temp/ExpanseReview");
                texture.Create();
                camera.targetTexture = texture;
                camera.aspect = 16f / 9f;
                if (regional)
                {
                    RegionShot(3, "Prism");
                    RegionShot(4, "Lantern");
                    RegionShot(5, "Loom");
                }
                else
                {
                    Shot(GroundOffset(-54f, 23f, 8f), GroundOffset(-110f, 48f, 2f), "Landing");
                    Shot(GroundOffset(-396f, -202f, 8f), GroundOffset(-450f, -170f, 2f), "Paperwind");
                }
            }
            catch (Exception ex) { Debug.LogWarning("[RainbowReview] " + ex.Message); }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                texture.Release();
                UnityEngine.Object.Destroy(texture);
                UnityEngine.Object.Destroy(image);
                UnityEngine.Object.Destroy(host);
            }
            Vector3 GroundOffset(float x, float z, float height)
                => new Vector3(x, SpaceAndCrafts.Gameplay.RainbowExpanseTerrain.HeightAt(x,z) + height, z);
            void RegionShot(int region, string name)
            {
                var center = SpaceAndCrafts.Gameplay.RainbowExpanseLandmarks.RegionCenter(region);
                Shot(GroundOffset(center.x + 36f, center.z - 22f, 12f), center + Vector3.up * 4f, name);
            }
            void Shot(Vector3 position, Vector3 target, string name)
            {
                camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target-position));
                camera.ResetWorldToCameraMatrix();
                camera.ResetProjectionMatrix();
                if (GraphicsSettings.currentRenderPipeline != null)
                {
                    var request = new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest
                        { destination = texture };
                    RenderPipeline.SubmitRenderRequest(camera, request);
                }
                else camera.Render();
                RenderTexture.active = texture;
                image.ReadPixels(new Rect(0,0,1280,720),0,0,false);
                image.Apply(false,false);
                File.WriteAllBytes("Temp/ExpanseReview/" + name + ".png", image.EncodeToPNG());
            }
        }
    }
}
#endif
