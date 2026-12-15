#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.DebugTools
{
    /// <summary>
    /// Isolated runtime probe for Arrival atmosphere setting restoration on unload.
    /// The editor menu adds this after Arrival has loaded, so the authored scene is
    /// never modified or marked dirty by the test.
    /// </summary>
    public sealed class ArrivalAtmosphereTeardownProbe : MonoBehaviour
    {
        private const float ProbeAmbientIntensity = 0.37f;
        private const float AlternateAmbientIntensity = 0.83f;
        private const float SettingTolerance = 0.001f;
        private const string HomeMenuScenePath = "Assets/SpaceAndCrafts/Scenes/Menus/HomeMenu.unity";

        private Camera _camera;
        private UniversalAdditionalCameraData _cameraData;
        private float _baselineAmbient;
        private bool _baselineHdr;
        private bool _baselinePostProcessing;
        private bool _ambientPerturbed;
        private bool _hdrPerturbed;
        private bool _postProcessingPerturbed;
        private bool _arrivalUnloaded;
        private bool _ambientRestored;
        private bool _hdrRestored;
        private bool _postProcessingRestored;
        private bool _finished;
        private string _report;

        private void Awake()
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            {
                Finish(false, "Refused: no isolated editor save session is active.");
                return;
            }

            var atmosphere = FindAnyObjectByType<ArrivalStyleAtmosphere>();
            _camera = Camera.main;
            if (atmosphere == null || _camera == null
                || !_camera.TryGetComponent(out _cameraData) || _cameraData == null)
            {
                Finish(false, $"Required runtime objects missing: atmosphere={atmosphere != null}, "
                    + $"camera={_camera != null}, URP camera data={_cameraData != null}.");
                return;
            }

            if (!TryRead(atmosphere, "_previousAmbientIntensity", out _baselineAmbient)
                || !TryRead(atmosphere, "_previousAllowHdr", out _baselineHdr)
                || !TryRead(atmosphere, "_previousPostProcessing", out _baselinePostProcessing)
                || !TryRead(atmosphere, "_hasPreviousAmbientIntensity", out bool hasAmbient)
                || !TryRead(atmosphere, "_hasPreviousAllowHdr", out bool hasHdr)
                || !TryRead(atmosphere, "_hasPreviousPostProcessing", out bool hasPostProcessing)
                || !hasAmbient || !hasHdr || !hasPostProcessing)
            {
                Finish(false, "Arrival atmosphere did not capture all three baseline settings.");
                return;
            }

            // The current Arrival asset serializes the same HDR/postprocess and
            // ambient values the open-land atmosphere selects. Perturb the active
            // runtime values in this isolated probe, then confirm OnDestroy restores
            // the actual snapshot the component captured during scene startup.
            var testAmbient = Mathf.Abs(_baselineAmbient - ProbeAmbientIntensity) < SettingTolerance
                ? AlternateAmbientIntensity
                : ProbeAmbientIntensity;
            _camera.allowHDR = !_baselineHdr;
            _cameraData.renderPostProcessing = !_baselinePostProcessing;
            RenderSettings.ambientIntensity = testAmbient;

            _ambientPerturbed = Mathf.Abs(RenderSettings.ambientIntensity - _baselineAmbient) > SettingTolerance;
            _hdrPerturbed = _camera.allowHDR != _baselineHdr;
            _postProcessingPerturbed = _cameraData.renderPostProcessing != _baselinePostProcessing;
            if (!_ambientPerturbed || !_hdrPerturbed || !_postProcessingPerturbed)
            {
                Finish(false, "Could not perturb all captured settings before scene unload.");
                return;
            }

            _report = $"Captured baseline ambient={_baselineAmbient:0.000}, HDR={_baselineHdr}, "
                + $"postprocessing={_baselinePostProcessing}; controlled Arrival values are "
                + $"ambient={RenderSettings.ambientIntensity:0.000}, HDR={_camera.allowHDR}, "
                + $"postprocessing={_cameraData.renderPostProcessing}.";

            DontDestroyOnLoad(gameObject);
        }

        private IEnumerator Start()
        {
            if (_finished)
            {
                yield break;
            }

            var destinationIndex = SceneUtility.GetBuildIndexByScenePath(HomeMenuScenePath);
            if (destinationIndex < 0)
            {
                Finish(false, "HomeMenu is not in Build Settings. " + _report);
                yield break;
            }

            // Keep the tested camera alive until sceneUnloaded fires, otherwise Unity
            // destroys it before its restored HDR/postprocessing values can be read.
            _camera.transform.SetParent(null, true);
            DontDestroyOnLoad(_camera.gameObject);
            _camera.enabled = false;
            var listener = _camera.GetComponent<AudioListener>();
            if (listener != null)
            {
                listener.enabled = false;
            }

            SceneManager.sceneUnloaded += OnSceneUnloaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            var operation = SceneManager.LoadSceneAsync(destinationIndex, LoadSceneMode.Single);
            if (operation == null)
            {
                Finish(false, "Could not queue the HomeMenu scene transition. " + _report);
                yield break;
            }

            yield return new WaitForSecondsRealtime(15f);
            if (!_finished)
            {
                Finish(false, "Timed out waiting for Arrival unload and HomeMenu load. " + _report);
            }
        }

        private void OnSceneUnloaded(Scene scene)
        {
            if (scene.name != "RainbowWorld_Arrival")
            {
                return;
            }

            _arrivalUnloaded = true;
            _ambientRestored = Mathf.Abs(RenderSettings.ambientIntensity - _baselineAmbient) <= SettingTolerance;
            _hdrRestored = _camera != null && _camera.allowHDR == _baselineHdr;
            _postProcessingRestored = _cameraData != null
                && _cameraData.renderPostProcessing == _baselinePostProcessing;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.path != HomeMenuScenePath)
            {
                return;
            }

            var pass = _arrivalUnloaded && _ambientRestored && _hdrRestored && _postProcessingRestored;
            Finish(pass, $"Arrival unloaded={_arrivalUnloaded}; ambient restored={_ambientRestored}; "
                + $"HDR restored={_hdrRestored}; postprocessing restored={_postProcessingRestored}. " + _report);
        }

        private void OnDestroy()
        {
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private static bool TryRead<T>(ArrivalStyleAtmosphere atmosphere, string fieldName, out T value)
        {
            var field = typeof(ArrivalStyleAtmosphere).GetField(fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (field != null && field.FieldType == typeof(T))
            {
                value = (T)field.GetValue(atmosphere);
                return true;
            }

            value = default;
            return false;
        }

        private void Finish(bool pass, string report)
        {
            if (_finished)
            {
                return;
            }

            _finished = true;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            var message = (pass ? "PASS: " : "FAIL: ") + report;
            if (pass) Debug.Log("[ArrivalAtmosphereTeardown] " + message);
            else Debug.LogError("[ArrivalAtmosphereTeardown] " + message);

            if (_camera != null)
            {
                Destroy(_camera.gameObject);
            }

            ArrivalPlayModeSmokeBridge.NotifyFinished(pass, message);
            Destroy(gameObject);
        }
    }
}
#endif
