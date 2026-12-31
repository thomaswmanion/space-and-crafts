#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowSailLabProbe
    {
        public static IEnumerator Run(Action<bool, string> done)
        {
            if (!Application.isPlaying || !PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated Play Mode required."); yield break; }
            var lab = UnityEngine.Object.FindAnyObjectByType<RainbowSailLab>();
            if (lab == null || lab.IsComplete)
            { done(false, "Fresh sail lab required."); yield break; }
            bool restoring = PlayerProgressSave.ShouldRestoreSessionProgress;
            GameObject parent = null;
            try
            {
                RainbowExpanseVisualReview.Capture(true);
                var trailEnd = RainbowExpanseWayfinding.SailTrailPoint(1f);
                var target = lab.TargetTransform.position;
                bool trail = RainbowExpanseWayfinding.HasSailTrail
                    && Vector2.Distance(trailEnd, new Vector2(target.x, target.z)) < .1f
                    && RainbowExpanseWayfinding.NearSailTrail(RainbowExpanseWayfinding.SailTrailPoint(.5f), 1f);
                lab.SetAngle(45);
                bool cancelled = lab.Launch();
                yield return new WaitForSeconds(.35f);
                var carriage = lab.transform.Find("Sail test track/Wind carriage");
                bool liveMotion = carriage != null && carriage.localPosition.z > .02f
                    && Mathf.Abs(carriage.localPosition.z - lab.CartDistance) < .1f;
                lab.Tick(.5f);
                lab.ResetCart();
                cancelled &= lab.TrialCount == 0 && Mathf.Abs(lab.CartDistance) < .01f;
                bool clearTrack = true;
                for (int z = 0; z <= 14; z++)
                {
                    var point = lab.transform.position + Vector3.forward * z;
                    foreach (var hit in Physics.RaycastAll(point + Vector3.up * 30f, Vector3.down, 70f))
                        if (hit.collider.GetComponentInParent<RainbowExpanseTerrain>() != null
                            && hit.point.y > lab.transform.position.y - .02f) clearTrack = false;
                }
                Capture(lab, "Start");
                float[] distances = new float[3];
                bool launches = true, reset = false;
                int[] angles = { 0, 45, 90 };
                for (int i = 0; i < angles.Length; i++)
                {
                    lab.SetAngle(angles[i]);
                    launches &= lab.SailAngle == angles[i] && lab.Launch();
                    for (int step = 0; step < 1200; step++) lab.Tick(1f / 60f);
                    distances[i] = lab.CartDistance;
                    if (i == 1) Capture(lab, "Target");
                    if (i == 0)
                    {
                        lab.ResetCart();
                        reset = Mathf.Abs(lab.CartDistance) < .01f;
                    }
                }
                bool distinct = Mathf.Abs(distances[0] - distances[1]) > .25f
                    && Mathf.Abs(distances[1] - distances[2]) > .25f
                    && distances[1] >= 6f && distances[1] <= 8f && distances[2] > 8f;
                var disk = PlayerProgressSave.Load();
                bool claimed = disk.claimedWonderIds != null
                    && disk.claimedWonderIds.Contains(RainbowSailLab.RewardId);
                PlayerProgressSave.BeginContinueSession();
                parent = new GameObject("Isolated sail lab reconstruction");
                RainbowSailLab.Create(parent.transform);
                var restored = parent.GetComponentInChildren<RainbowSailLab>();
                bool reconstructed = restored != null && restored.IsComplete;
                done(liveMotion && trail && clearTrack && cancelled && launches && reset && distinct && lab.IsComplete && claimed && reconstructed,
                    $"Sail angles 0/45/90 distances={distances[0]:F2}/{distances[1]:F2}/{distances[2]:F2}; liveMotion={liveMotion}, trail={trail}, clear={clearTrack}, cancelled={cancelled}, launches={launches}, reset={reset}, complete={lab.IsComplete}, saved={claimed}, restored={reconstructed}. Simulation ticks staged.");
            }
            finally
            {
                if (parent != null) UnityEngine.Object.Destroy(parent);
                if (!restoring) PlayerProgressSave.BeginFreshSession();
            }
            yield return null;
        }

        private static void Capture(RainbowSailLab lab, string name)
        {
            var source = Camera.main;
            if (source == null) return;
            var host = new GameObject("~Sail lab review camera");
            var camera = host.AddComponent<Camera>();
            camera.CopyFrom(source);
            camera.enabled = false;
            camera.cullingMask &= ~(1 << 5);
            var sourceData = source.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (sourceData != null)
            {
                var data = host.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                data.renderPostProcessing = sourceData.renderPostProcessing;
                data.volumeLayerMask = sourceData.volumeLayerMask;
                data.volumeTrigger = sourceData.volumeTrigger;
                data.antialiasing = sourceData.antialiasing;
            }
            var texture = new RenderTexture(1280, 720, 24);
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            var labels = lab.GetComponentsInChildren<TextMesh>();
            var rotations = new Quaternion[labels.Length];
            try
            {
                Directory.CreateDirectory("Temp/SailLabReview");
                texture.Create();
                camera.targetTexture = texture;
                camera.aspect = 16f / 9f;
                var target = lab.transform.position + new Vector3(0, .7f, 4.5f);
                camera.transform.position = lab.transform.position + new Vector3(9f, 6f, -7f);
                camera.transform.rotation = Quaternion.LookRotation(target - camera.transform.position);
                camera.ResetWorldToCameraMatrix();
                camera.ResetProjectionMatrix();
                for (int i = 0; i < labels.Length; i++)
                {
                    rotations[i] = labels[i].transform.rotation;
                    var direction = labels[i].transform.position - camera.transform.position;
                    if (direction.sqrMagnitude > .01f) labels[i].transform.rotation = Quaternion.LookRotation(direction);
                }
                if (GraphicsSettings.currentRenderPipeline != null)
                {
                    var request = new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest
                        { destination = texture };
                    RenderPipeline.SubmitRenderRequest(camera, request);
                }
                else camera.Render();
                RenderTexture.active = texture;
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0, false);
                image.Apply(false, false);
                File.WriteAllBytes("Temp/SailLabReview/" + name + ".png", image.EncodeToPNG());
            }
            finally
            {
                for (int i = 0; i < labels.Length; i++)
                    if (labels[i] != null) labels[i].transform.rotation = rotations[i];
                RenderTexture.active = previous;
                camera.targetTexture = null;
                texture.Release();
                UnityEngine.Object.Destroy(texture);
                UnityEngine.Object.Destroy(image);
                UnityEngine.Object.Destroy(host);
            }
        }
    }
}
#endif
