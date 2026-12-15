using SpaceAndCrafts.Art;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SpaceAndCrafts.UI
{
    /// <summary>
    /// Arrival's Nordic twilight sky.
    /// Runtime-only — does not replace authored geometry; frames the fjord when HUD is ignored.
    /// </summary>
    public sealed class ArrivalStyleAtmosphere : MonoBehaviour
    {
        // Keep the hand-painted starfield alive with a barely perceptible drift. The
        // panorama already contains the stars, aurora, clouds, and galaxy; moving the
        // sky together avoids adding noisy duplicate stars over the authored art.
        // Roughly 11–18 degrees over a 3–5 minute play session: perceptible as
        // slow celestial motion, without making the whole sky feel like it spins.
        private const float OpenLandSkyDriftDegreesPerSecond = 0.06f;
        private Camera _mainCamera;
        private CameraClearFlags _previousClearFlags;
        private Color _previousBackgroundColor;
        private Material _previousSkybox;
        private Material _arrivalSkybox;
        private bool _driftOpenLandSky;
        private float _skyRotationAtStart;
        private float _skyDriftElapsed;
        private float _previousAmbientIntensity;
        private bool _hasPreviousAmbientIntensity;
        private bool _previousAllowHdr;
        private bool _hasPreviousAllowHdr;
        private UniversalAdditionalCameraData _cameraData;
        private bool _previousPostProcessing;
        private bool _hasPreviousPostProcessing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            Try(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode _)
        {
            Try(scene);
        }

        private static void Try(UnityEngine.SceneManagement.Scene scene)
        {
            if (!scene.IsValid() || scene.name == null || !scene.name.Contains("Arrival"))
            {
                return;
            }

            if (Object.FindAnyObjectByType<ArrivalStyleAtmosphere>() != null)
            {
                return;
            }

            var go = new GameObject("SYS_ArrivalStyleAtmosphere");
            go.AddComponent<ArrivalStyleAtmosphere>().Build();
        }

        private void Build()
        {
            _previousAmbientIntensity = RenderSettings.ambientIntensity;
            _hasPreviousAmbientIntensity = true;
            _driftOpenLandSky = GameObject.Find("World1_OpenLandRoot") != null;
            ConfigureNordicSky();

            var hasOpenLand = _driftOpenLandSky;
            if (hasOpenLand)
            {
                RenderSettings.ambientIntensity = 1.0f;
            }
            else
            {
                RenderSettings.ambientIntensity = Mathf.Min(RenderSettings.ambientIntensity, 0.55f);
            }
        }

        private void ConfigureNordicSky()
        {
            _mainCamera = Camera.main;
            if (_mainCamera == null)
            {
                return;
            }

            _previousClearFlags = _mainCamera.clearFlags;
            _previousBackgroundColor = _mainCamera.backgroundColor;
            _previousAllowHdr = _mainCamera.allowHDR;
            _hasPreviousAllowHdr = true;
            _mainCamera.TryGetComponent<UniversalAdditionalCameraData>(out _cameraData);
            if (_cameraData != null)
            {
                _previousPostProcessing = _cameraData.renderPostProcessing;
                _hasPreviousPostProcessing = true;
            }
            _previousSkybox = RenderSettings.skybox;

            var hasOpenLand = GameObject.Find("World1_OpenLandRoot") != null;
            // Rainbow's open-land sky keeps the painted fjord landmarks while adding the
            // existing star-rich treatment requested for the first kingdom. Its lower
            // exposure prevents the bright cloud stars from blooming into large blotches.
            var panorama = (hasOpenLand
                    ? Resources.Load<Texture2D>("Environment/ArrivalNordicFjordPanoramaStarsV3")
                    : null)
                ?? Resources.Load<Texture2D>("Environment/ArrivalNordicFjordPanoramaPaintedV1")
                ?? Resources.Load<Texture2D>("Environment/ArrivalNordicFjordPanorama");
            var panoramaShader = panorama != null ? Shader.Find("Skybox/Panoramic") : null;
            var usePanorama = panoramaShader != null;
            var shader = usePanorama ? panoramaShader : Shader.Find("Skybox/Procedural");
            if (shader == null)
            {
                _mainCamera.backgroundColor = new Color(0.27f, 0.39f, 0.52f);
                return;
            }

            _arrivalSkybox = new Material(shader) { name = "Mat_ArrivalNordicFjordSky" };
            if (usePanorama)
            {
                _arrivalSkybox.SetTexture("_MainTex", panorama);
                if (_arrivalSkybox.HasProperty("_ImageType")) _arrivalSkybox.SetFloat("_ImageType", 0f);
                // Skybox/Panoramic enum: 0 = six-frame cubemap, 1 = equirectangular latitude/longitude.
                if (_arrivalSkybox.HasProperty("_Mapping")) _arrivalSkybox.SetFloat("_Mapping", 1f);
                if (_arrivalSkybox.HasProperty("_Rotation"))
                {
                    _skyRotationAtStart = hasOpenLand ? 16f : 0f;
                    _arrivalSkybox.SetFloat("_Rotation", _skyRotationAtStart);
                }
                if (_arrivalSkybox.HasProperty("_Tint"))
                {
                    _arrivalSkybox.SetColor("_Tint", hasOpenLand
                        ? new Color(0.98f, 0.99f, 1.02f, 1f)
                        : new Color(0.82f, 0.9f, 1f, 1f));
                }

                if (_arrivalSkybox.HasProperty("_Exposure"))
                {
                    _arrivalSkybox.SetFloat("_Exposure", hasOpenLand ? 0.92f : 0.78f);
                }
            }
            else
            {
                if (_arrivalSkybox.HasProperty("_SkyTint"))
                {
                    _arrivalSkybox.SetColor("_SkyTint", new Color(0.58f, 0.68f, 0.8f));
                }

                if (_arrivalSkybox.HasProperty("_GroundColor"))
                {
                    _arrivalSkybox.SetColor("_GroundColor", new Color(0.22f, 0.31f, 0.33f));
                }

                if (_arrivalSkybox.HasProperty("_AtmosphereThickness"))
                {
                    _arrivalSkybox.SetFloat("_AtmosphereThickness", 1.15f);
                }

                if (_arrivalSkybox.HasProperty("_Exposure"))
                {
                    _arrivalSkybox.SetFloat("_Exposure", hasOpenLand ? 0.68f : 0.78f);
                }

                // The aurora curtains and beacon carry the bright focal light; avoid a default sun disk.
                if (_arrivalSkybox.HasProperty("_SunDisk"))
                {
                    _arrivalSkybox.SetFloat("_SunDisk", 0f);
                }
            }

            RenderSettings.skybox = _arrivalSkybox;
            _mainCamera.clearFlags = CameraClearFlags.Skybox;
            if (hasOpenLand)
            {
                _mainCamera.allowHDR = true;
                if (_cameraData != null)
                {
                    _cameraData.renderPostProcessing = true;
                }
            }
        }

        private void Update()
        {
            if (!_driftOpenLandSky || _arrivalSkybox == null
                || !_arrivalSkybox.HasProperty("_Rotation"))
            {
                return;
            }

            _skyDriftElapsed += Time.deltaTime;
            _arrivalSkybox.SetFloat("_Rotation",
                _skyRotationAtStart + _skyDriftElapsed * OpenLandSkyDriftDegreesPerSecond);
        }

        private void OnDestroy()
        {
            if (_mainCamera != null)
            {
                _mainCamera.clearFlags = _previousClearFlags;
                _mainCamera.backgroundColor = _previousBackgroundColor;
                if (_hasPreviousAllowHdr)
                {
                    _mainCamera.allowHDR = _previousAllowHdr;
                }
                if (_cameraData != null && _hasPreviousPostProcessing)
                {
                    _cameraData.renderPostProcessing = _previousPostProcessing;
                }
            }

            if (_hasPreviousAmbientIntensity)
            {
                RenderSettings.ambientIntensity = _previousAmbientIntensity;
            }

            if (_arrivalSkybox != null && RenderSettings.skybox == _arrivalSkybox)
            {
                RenderSettings.skybox = _previousSkybox;
            }

            if (_arrivalSkybox != null)
            {
                if (Application.isPlaying) Destroy(_arrivalSkybox);
                else DestroyImmediate(_arrivalSkybox);
            }
        }

    }
}
