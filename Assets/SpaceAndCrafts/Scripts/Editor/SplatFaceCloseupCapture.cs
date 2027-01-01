#if UNITY_EDITOR
using System.IO;
using SpaceAndCrafts.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SpaceAndCrafts.EditorTools
{
    [InitializeOnLoad]
    public static class SplatFaceCloseupCapture
    {
        private const string OwnedKey = "SpaceAndCrafts.SplatFaceCapture.Owned";
        private static double _readyAt;
        private static double _deadline;

        static SplatFaceCloseupCapture()
        {
            EditorApplication.update += Update;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Space & Crafts/Diagnostics/Run Isolated Splat Face Capture")]
        public static void RunIsolated()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode
                || SpaceAndCrafts.Core.PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Debug.LogError("[SplatFaceCloseup] Refused: another Play Mode or isolated session is active.");
                return;
            }
            ArrivalPlayModeSmokeMenu.PreviewArrival();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.SetBool(OwnedKey, true);
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(OwnedKey, false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                _readyAt = EditorApplication.timeSinceStartup + 2;
                _deadline = _readyAt + 30;
            }
            if (state == PlayModeStateChange.EnteredEditMode)
                SessionState.EraseBool(OwnedKey);
        }

        private static void Update()
        {
            if (!SessionState.GetBool(OwnedKey, false) || !EditorApplication.isPlaying) return;
            if (_deadline == 0) // Domain reload can occur after the entered event.
            {
                _readyAt = EditorApplication.timeSinceStartup + 2;
                _deadline = _readyAt + 30;
            }
            if (EditorApplication.timeSinceStartup < _readyAt) return;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "RainbowWorld_Arrival"
                && Object.FindAnyObjectByType<SplatMotor>() != null && Camera.main != null)
            {
                try { Capture(); }
                finally { EditorApplication.isPlaying = false; }
            }
            else if (EditorApplication.timeSinceStartup >= _deadline)
            {
                Debug.LogError("[SplatFaceCloseup] Timed out waiting for Arrival player and camera.");
                EditorApplication.isPlaying = false;
            }
        }

        [MenuItem("Space & Crafts/Diagnostics/Capture Splat Face Closeups")]
        public static void Capture()
        {
            if (!EditorApplication.isPlaying || !SpaceAndCrafts.Core.PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Debug.LogError("[SplatFaceCloseup] Requires isolated Play Mode.");
                return;
            }
            var motor = Object.FindAnyObjectByType<SplatMotor>();
            var main = Camera.main;
            if (motor == null || main == null) return;
            var controller = motor.GetComponent<CharacterController>();
            if (controller == null) return;
            var dir = Path.GetFullPath("Temp/SplatFaceCloseups");
            Directory.CreateDirectory(dir);
            var go = new GameObject("~SplatFaceCapture");
            var camera = go.AddComponent<Camera>();
            camera.CopyFrom(main);
            camera.enabled = false;
            var rt = new RenderTexture(900, 700, 24);
            var image = new Texture2D(900, 700, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            var shells = new System.Collections.Generic.List<Material>();
            foreach (var renderer in motor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var material in renderer.sharedMaterials)
                    if (material != null && material.name.EndsWith("_StableShell", System.StringComparison.Ordinal))
                        shells.Add(material);
            Debug.Log($"[SplatFaceCloseup] Stabilized shell materials={shells.Count}");
            try
            {
                rt.Create();
                camera.targetTexture = rt;
                camera.aspect = 900f / 700f;
                camera.fieldOfView = 35f;
                var center = controller.bounds.center + Vector3.up * .25f;
                foreach (var angle in new[] { 0f, 35f, -35f })
                {
                    var direction = Quaternion.AngleAxis(angle, Vector3.up) * motor.transform.forward;
                    direction.y = 0f;
                    direction.Normalize();
                    camera.transform.position = center + direction * 2.5f + Vector3.up * .25f;
                    camera.transform.LookAt(center);
                    camera.ResetWorldToCameraMatrix();
                    camera.ResetProjectionMatrix();
                    for (int pass = shells.Count > 0 ? 0 : 1; pass <= 1; pass++)
                    {
                        foreach (var shell in shells)
                        {
                            shell.SetFloat("_ReceiveShadows", pass == 0 ? 1f : 0f);
                            if (pass == 0) shell.DisableKeyword("_RECEIVE_SHADOWS_OFF");
                            else shell.EnableKeyword("_RECEIVE_SHADOWS_OFF");
                        }
                        if (GraphicsSettings.currentRenderPipeline != null)
                            RenderPipeline.SubmitRenderRequest(camera,
                                new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                        else camera.Render();
                        RenderTexture.active = rt;
                        image.ReadPixels(new Rect(0, 0, 900, 700), 0, 0);
                        image.Apply();
                        File.WriteAllBytes(Path.Combine(dir, $"face-{angle:0}-{(pass == 0 ? "shadows" : "stable")}.png"),
                            image.EncodeToPNG());
                    }
                }
                Debug.Log($"[SplatFaceCloseup] Captured front and three-quarter views in {dir}");
            }
            finally
            {
                foreach (var shell in shells)
                {
                    shell.SetFloat("_ReceiveShadows", 0f);
                    shell.EnableKeyword("_RECEIVE_SHADOWS_OFF");
                }
                RenderTexture.active = previous;
                Object.DestroyImmediate(image);
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(go);
            }
        }
    }
}
#endif
