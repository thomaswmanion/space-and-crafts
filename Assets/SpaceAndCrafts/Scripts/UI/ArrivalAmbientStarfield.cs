using System;
using SpaceAndCrafts.VFX;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.UI
{
    /// <summary>
    /// Adds a restrained, depth-tested layer of distant stars to the open Rainbow
    /// Kingdom sky. The painted panorama remains the main background art.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class ArrivalAmbientStarfield : MonoBehaviour
    {
        // The authored panorama carries the major starfield; this camera-following
        // layer adds a fine-grain sprinkle. Keep stars concentrated above the land
        // route and large enough to survive the bright cloud backdrop in WebGL.
        private const int StarCount = 1850;
        // Spend more of the particles in the upper sky where they remain visible
        // above the bright land horizon, instead of wasting density behind ground.
        private const float UpperSkyDensityExponent = 0.7f;
        // Include the near-horizon band: the Arrival camera looks down over the
        // land, so a positive-only hemisphere put every star above the frame.
        // Opaque terrain still depth-occludes the shell where it crosses the land.
        private const float MinSkyDirectionY = -0.25f;
        private Camera _camera;
        private ParticleSystem _particles;
        private ParticleSystem.Particle[] _particleBuffer;
        private float _radius;
        private bool _built;
        private Transform[] _landmarks;
        private Vector3[] _landmarkOrigins;
        private readonly System.Collections.Generic.List<Material> _landmarkMaterials = new();
        private readonly System.Collections.Generic.List<Texture2D> _landmarkTextures = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryCreate(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode _)
        {
            TryCreate(scene);
        }

        private static void TryCreate(Scene scene)
        {
            if (!scene.IsValid() || scene.name == null || !scene.name.Contains("Arrival")
                || GameObject.Find("World1_OpenLandRoot") == null
                || FindAnyObjectByType<ArrivalAmbientStarfield>() != null)
            {
                return;
            }

            var go = new GameObject("FX_ArrivalDistantStars");
            go.AddComponent<ArrivalAmbientStarfield>();
        }

        private void Start()
        {
            StartCoroutine(BuildAfterCameraSettles());
        }

        private System.Collections.IEnumerator BuildAfterCameraSettles()
        {
            // SceneLoaded runs before the player camera rig has finished choosing
            // its gameplay pose. Let its Start/first LateUpdate establish framing
            // before anchoring the distant worlds to the opening view.
            yield return null;
            yield return new WaitForEndOfFrame();
            if (!_built && this != null) Build();
        }

        private void Build()
        {
            _built = true;
            _camera = Camera.main;
            if (_camera == null)
            {
                Destroy(gameObject);
                return;
            }

            // Keep the sky shell beyond the broad playable peninsula but inside the
            // Arrival scene's 210 m linear fog fade. At the former 300–400 m shell,
            // URP fog reduced planet hues to the same gray as the pastel sky.
            _radius = Mathf.Clamp(_camera.farClipPlane * 0.22f, 90f, 125f);
            transform.position = _camera.transform.position;
            transform.rotation = Quaternion.identity;

            var sharedStarMaterial = CraftVfxPool.Ensure().StarMaterial;
            if (sharedStarMaterial == null)
            {
                Destroy(gameObject);
                return;
            }

            _particles = gameObject.AddComponent<ParticleSystem>();
            var main = _particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startLifetime = 10000f;
            main.startSpeed = 0f;
            main.startSize = 0.5f;
            main.startColor = Color.white;
            main.maxParticles = StarCount;

            var emission = _particles.emission;
            emission.enabled = false;
            var shape = _particles.shape;
            shape.enabled = false;

            var renderer = GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.sharedMaterial = sharedStarMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * (_radius * 2.1f));

            EmitStars();
            BuildCelestialLandmarks();
            _particleBuffer = new ParticleSystem.Particle[StarCount];
            _particles.Play(false);
        }

        // A few large, quiet silhouettes give the bright painterly cloud sky a
        // readable sense of scale from the normal play camera. They drift gently
        // beyond level geometry without competing with the land route.
        private void BuildCelestialLandmarks()
        {
            _landmarks = new Transform[3];
            _landmarkOrigins = new Vector3[3];
            // Place the worlds in known clear screen-space pockets of the opening
            // gameplay frame. Building from the camera's current pose is important:
            // a generic world-space hemisphere can put every planet below the hill
            // line or behind the horizon in Arrival's deliberately downward-looking
            // follow camera. Rays are captured once, so the landmarks stay world-fixed
            // while the player explores and orbits around the hub.
            var viewportAnchors = new[]
            {
                new Vector2(0.40f, 0.78f),
                new Vector2(0.72f, 0.78f),
                new Vector2(0.62f, 0.91f)
            };
            var directions = new[]
            {
                _camera.ViewportPointToRay(new Vector3(viewportAnchors[0].x, viewportAnchors[0].y, 1f)).direction.normalized,
                _camera.ViewportPointToRay(new Vector3(viewportAnchors[1].x, viewportAnchors[1].y, 1f)).direction.normalized,
                _camera.ViewportPointToRay(new Vector3(viewportAnchors[2].x, viewportAnchors[2].y, 1f)).direction.normalized
            };
            // Keep two planets in the upper side pockets, clear of the objective
            // panel, pause control, and central rainbow arch. The third sits high
            // above the route; all retain enough apparent size to read as worlds.
            var sizes = new[] { 5.4f, 4.8f, 5.8f };
            var colors = new[]
            {
                new Color(0.84f, 0.46f, 0.17f),
                new Color(0.16f, 0.58f, 0.74f),
                new Color(0.58f, 0.34f, 0.82f)
            };
            for (var i = 0; i < _landmarks.Length; i++)
            {
                var pivot = new GameObject($"CelestialLandmark_{i + 1}").transform;
                pivot.SetParent(transform, false);
                _landmarks[i] = pivot;
                _landmarkOrigins[i] = directions[i] * (_radius * 0.91f);
                pivot.localPosition = _landmarkOrigins[i];

                var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                body.name = "DistantPlanet";
                body.transform.SetParent(pivot, false);
                body.transform.localScale = Vector3.one * sizes[i];
                var bodyCollider = body.GetComponent<Collider>();
                if (bodyCollider != null) Destroy(bodyCollider);
                var renderer = body.GetComponent<Renderer>();
                renderer.sharedMaterial = MakeLandmarkMaterial(colors[i], i);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                if (i == 0)
                {
                    var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    ring.name = "PaintedOrbitRing";
                    ring.transform.SetParent(pivot, false);
                    ring.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                    ring.transform.localRotation = Quaternion.Euler(18f, 0f, 12f);
                    ring.transform.localScale = new Vector3(sizes[i] * 1.8f, 0.16f, sizes[i] * 1.8f);
                    var ringCollider = ring.GetComponent<Collider>();
                    if (ringCollider != null) Destroy(ringCollider);
                    var ringRenderer = ring.GetComponent<Renderer>();
                    ringRenderer.sharedMaterial = MakeLandmarkMaterial(new Color(0.97f, 0.82f, 0.58f), 7);
                    ringRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    ringRenderer.receiveShadows = false;
                }
            }
        }

        private Material MakeLandmarkMaterial(Color color, int seed)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var texture = MakePlanetTexture(color, seed);
            _landmarkTextures.Add(texture);
            var material = new Material(shader) { color = Color.white, mainTexture = texture };
            material.name = $"Mat_ArrivalCelestial_{seed}";
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            else material.color = color;
            _landmarkMaterials.Add(material);
            return material;
        }

        private static Texture2D MakePlanetTexture(Color baseColor, int seed)
        {
            const int width = 128;
            const int height = 64;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = $"Tex_ArrivalCelestial_{seed}",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[width * height];
            var phase = seed * 1.73f;
            for (var y = 0; y < height; y++)
            {
                var latitude = y / (float)(height - 1);
                for (var x = 0; x < width; x++)
                {
                    var longitude = x / (float)(width - 1);
                    var bandWave = Mathf.Sin(latitude * 16f + Mathf.Sin(longitude * 9f + phase) * 0.9f + phase);
                    var cloudWave = Mathf.Sin(longitude * 19f + latitude * 31f + phase)
                        * Mathf.Sin(longitude * 7f - latitude * 17f + phase * 0.7f);
                    var band = 0.70f + bandWave * 0.24f + cloudWave * 0.11f;
                    var polar = Mathf.SmoothStep(0.88f, 1f, Mathf.Abs(latitude * 2f - 1f)) * 0.16f;
                    pixels[y * width + x] = new Color(
                        Mathf.Clamp01(baseColor.r * (band + polar)),
                        Mathf.Clamp01(baseColor.g * (band + polar)),
                        Mathf.Clamp01(baseColor.b * (band + polar)),
                        1f);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void EmitStars()
        {
            // A local seeded generator keeps placement stable without perturbing gameplay Random.
            var random = new System.Random(193721);
            for (var i = 0; i < StarCount; i++)
            {
                var skySample = Mathf.Pow((float)random.NextDouble(), UpperSkyDensityExponent);
                var y = MinSkyDirectionY + skySample * (1f - MinSkyDirectionY);
                var angle = (float)random.NextDouble() * Mathf.PI * 2f;
                var ring = Mathf.Sqrt(1f - y * y);
                var direction = new Vector3(Mathf.Cos(angle) * ring, y, Mathf.Sin(angle) * ring);
                var distance = _radius * Mathf.Lerp(0.965f, 1f, (float)random.NextDouble());
                var seed = (uint)random.Next(1, int.MaxValue);
                // Make a sparse set of brighter hero stars large enough to read
                // against the pastel cloud field without turning the sky noisy.
                var glint = (seed % 100u) < 8u;
                var size = glint
                    ? Mathf.Lerp(7.4f, 9.0f, (float)random.NextDouble())
                    : Mathf.Lerp(3.0f, 3.9f, (float)random.NextDouble());
                var tint = i % 3 == 0
                    ? new Color(1f, 0.74f, 0.24f, 1f)       // Warm gold against the pale cloud field.
                    : i % 3 == 1
                        ? new Color(0.18f, 0.72f, 0.90f, 1f) // Saturated aqua remains visible on blue sky.
                        : new Color(0.48f, 0.30f, 0.82f, 1f); // Deeper violet gives the stars contrast.
                if (glint)
                {
                    tint = Color.Lerp(tint, new Color(1f, 0.98f, 0.90f, 1f), 0.38f);
                }
                var emit = new ParticleSystem.EmitParams
                {
                    position = direction * distance,
                    startSize = size,
                    startLifetime = 10000f,
                    startColor = tint,
                    randomSeed = seed
                };
                _particles.Emit(emit, 1);
            }
        }

        private void LateUpdate()
        {
            if (_camera == null || _particles == null)
            {
                return;
            }

            // The shell follows translation only, so it behaves like distant sky while
            // camera rotation still reveals stars naturally. Opaque land depth hides them.
            transform.position = _camera.transform.position;

            if (_landmarks != null)
            {
                var t = Time.unscaledTime;
                for (var i = 0; i < _landmarks.Length; i++)
                {
                    if (_landmarks[i] == null) continue;
                    var drift = new Vector3(Mathf.Sin(t * 0.035f + i * 2.1f),
                        Mathf.Sin(t * 0.023f + i * 1.7f), 0f) * 1.4f;
                    _landmarks[i].localPosition = _landmarkOrigins[i] + drift;
                    _landmarks[i].localRotation = Quaternion.Euler(0f, t * (i % 2 == 0 ? 1.2f : -0.8f), 0f);
                }
            }

            // Build normally allocates this after emitting stars. Recover if a partial
            // initialization or editor lifecycle transition leaves the live system without it.
            if (_particleBuffer == null || _particleBuffer.Length < StarCount)
            {
                _particleBuffer = new ParticleSystem.Particle[StarCount];
            }

            var count = _particles.GetParticles(_particleBuffer);
            var time = Time.unscaledTime;
            for (var i = 0; i < count; i++)
            {
                var seed = _particleBuffer[i].randomSeed;
                var phase = (seed % 10007u) * 0.00131f;
                var glint = (seed % 100u) < 8u;
                var baseAlpha = glint ? 1f : 0.98f;
                var pulse = glint
                    ? 0.72f + 0.28f * (0.5f + 0.5f * Mathf.Sin(time * 1.35f + phase))
                    : 0.86f + 0.14f * (0.5f + 0.5f * Mathf.Sin(time * 0.47f + phase));
                var color = _particleBuffer[i].startColor;
                color.a = (byte)Mathf.RoundToInt(baseAlpha * pulse * 255f);
                _particleBuffer[i].startColor = color;
            }

            _particles.SetParticles(_particleBuffer, count);
        }

        private void OnDestroy()
        {
            foreach (var material in _landmarkMaterials)
            {
                if (material != null) Destroy(material);
            }
            foreach (var texture in _landmarkTextures)
            {
                if (texture != null) Destroy(texture);
            }
        }
    }
}
