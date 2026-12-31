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
        private Camera _camera;
        private float _radius;
        private bool _built;
        private Transform[] _landmarks;
        private Vector3[] _landmarkOrigins;
        private readonly System.Collections.Generic.List<Mesh> _landmarkMeshes = new();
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

            gameObject.AddComponent<ArrivalStarMesh>().Build(_camera, _radius);
            BuildCelestialLandmarks();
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
                new Vector2(0.41f, 0.93f),
                new Vector2(0.72f, 0.91f),
                new Vector2(0.58f, 0.995f)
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
                    var ring = new GameObject("PaintedOrbitRing");
                    ring.transform.SetParent(pivot, false);
                    ring.transform.rotation = _camera.transform.rotation * Quaternion.Euler(22f, 0f, -18f);
                    var mesh = MakeOrbitRing(sizes[i]);
                    _landmarkMeshes.Add(mesh);
                    ring.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var ringRenderer = ring.AddComponent<MeshRenderer>();
                    var ringMaterial = MakeLandmarkMaterial(new Color(0.97f, 0.82f, 0.58f), 7);
                    if (ringMaterial.HasProperty("_Cull")) ringMaterial.SetFloat("_Cull", 0f);
                    ringRenderer.sharedMaterial = ringMaterial;
                    ringRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    ringRenderer.receiveShadows = false;
                }
            }
        }

        private static Mesh MakeOrbitRing(float planetDiameter)
        {
            const int segments = 64;
            var vertices = new Vector3[(segments + 1) * 4];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[segments * 12];
            // Two separate bands leave a visible gap in the orbit.
            var radii = new[] { .63f, .79f, .83f, 1.02f };
            for (var i = 0; i <= segments; i++)
            {
                var angle = i * Mathf.PI * 2f / segments;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                for (var j = 0; j < 4; j++)
                {
                    var n = i * 4 + j;
                    vertices[n] = direction * (planetDiameter * radii[j]);
                    uv[n] = new Vector2(i / (float)segments, j / 3f);
                }
                if (i == segments) continue;
                for (var band = 0; band < 2; band++)
                {
                    var n = i * 4 + band * 2;
                    var t = i * 12 + band * 6;
                    triangles[t] = n; triangles[t+1] = n+4; triangles[t+2] = n+1;
                    triangles[t+3] = n+1; triangles[t+4] = n+4; triangles[t+5] = n+5;
                }
            }
            var mesh = new Mesh { name = "Double Painted Orbit" };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private Material MakeLandmarkMaterial(Color color, int seed)
        {
            var shader = Resources.Load<Shader>("Rendering/ArrivalCelestialBody")
                ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var texture = MakePlanetTexture(color, seed);
            _landmarkTextures.Add(texture);
            var material = new Material(shader);
            material.name = $"Mat_ArrivalCelestial_{seed}";
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            else material.mainTexture = texture;
            // The generated texture already contains the pigment.
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            else material.color = Color.white;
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
                    // Bake a broad day/night gradient into the painted surface.
                    // The planet rotates through the light as its bands drift.
                    float longitudeAngle = longitude * Mathf.PI * 2f;
                    float latitudeAngle = (latitude - .5f) * Mathf.PI;
                    var normal = new Vector3(Mathf.Cos(latitudeAngle) * Mathf.Cos(longitudeAngle),
                        Mathf.Sin(latitudeAngle), Mathf.Cos(latitudeAngle) * Mathf.Sin(longitudeAngle));
                    float light = .44f + .56f * Mathf.Clamp01(Vector3.Dot(normal, new Vector3(.36f,.48f,.8f)));
                    var band = (0.70f + bandWave * 0.24f + cloudWave * 0.11f) * light;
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

        private void LateUpdate()
        {
            if (_camera == null)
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

        }

        private void OnDestroy()
        {
            foreach (var mesh in _landmarkMeshes)
            {
                if (mesh != null) Destroy(mesh);
            }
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
