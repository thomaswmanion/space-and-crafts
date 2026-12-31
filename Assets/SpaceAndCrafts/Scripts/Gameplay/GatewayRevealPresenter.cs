using SpaceAndCrafts.Art;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>
    /// TEMP presentation: brightens dormant rainbow gateways when the level completes.
    /// </summary>
    public sealed class GatewayRevealPresenter : MonoBehaviour
    {
        [SerializeField] private Renderer[] dormantGatewayRenderers;
        [SerializeField] private WorldCatalog worldCatalog;
        [SerializeField] private Color awakeMultiply = new Color(1.8f, 1.8f, 1.8f, 1f);
        [SerializeField] private float revealDuration = 1.25f;

        private Bounds _cachedGatewayBounds;
        private bool _hasCachedGatewayBounds;

        public Renderer[] GatewayRenderers => dormantGatewayRenderers ?? System.Array.Empty<Renderer>();
        public WorldCatalog WorldCatalogForDiagnostics => worldCatalog;

        private Mesh _signalMesh;
        private GameObject _activeSignalPulse;
        private Material _activeSignalMaterial;
        private GameObject _activeVesperPortrait;
        private SpriteRenderer _activeVesperPortraitRenderer;
        private Vector3 _vesperPortraitRestScale;
        private Renderer _signalBeaconRenderer;
        private Transform _signalBeacon;
        private Material _originalBeaconMaterial;
        private Material _signalBeaconMaterial;
        private Vector3 _beaconRestScale;

        public void SetDormantGatewayRenderers(Renderer[] renderers)
        {
            dormantGatewayRenderers = renderers ?? System.Array.Empty<Renderer>();
            _hasCachedGatewayBounds = false;
            foreach (var renderer in dormantGatewayRenderers)
            {
                if (renderer == null)
                {
                    continue;
                }

                if (!_hasCachedGatewayBounds)
                {
                    _cachedGatewayBounds = renderer.bounds;
                    _hasCachedGatewayBounds = true;
                }
                else
                {
                    _cachedGatewayBounds.Encapsulate(renderer.bounds);
                }
            }

            Debug.Log($"[Space & Crafts] Cached victory gateway bounds: found={_hasCachedGatewayBounds}, center={_cachedGatewayBounds.center:F2}, size={_cachedGatewayBounds.size:F2}, renderers={dormantGatewayRenderers.Length}.");
        }

        public bool TryGetGatewayBounds(out Bounds bounds)
        {
            if (_hasCachedGatewayBounds)
            {
                bounds = _cachedGatewayBounds;
                return true;
            }

            bounds = default;
            var found = false;
            if (dormantGatewayRenderers == null)
            {
                return false;
            }

            foreach (var renderer in dormantGatewayRenderers)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (!found)
                {
                    bounds = renderer.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            return found;
        }

        private void OnEnable()
        {
            GameEvents.LevelCompleted += HandleLevelCompleted;
        }

        private void Start()
        {
            // Completion is persistent. Re-entering or continuing Rainbow
            // Kingdom must keep the inter-world rainbows visibly open.
            ProgressSaveBridge.Ensure();
            if (PlayerProgressSave.HasCompletedWorld(SceneManager.GetActiveScene().name))
            {
                ApplyAwakeAppearance();
                EnsureAwakenedRainbowRoutes(instant: true);
            }
        }

        private void OnDisable()
        {
            GameEvents.LevelCompleted -= HandleLevelCompleted;
            CleanupSignal();
        }

        private void OnDestroy()
        {
            if (_rainbowRouteRailMaterials != null)
            {
                foreach (var material in _rainbowRouteRailMaterials)
                {
                    if (material != null) Destroy(material);
                }
            }
            if (_rainbowRouteStarMaterials != null)
            {
                foreach (var material in _rainbowRouteStarMaterials)
                {
                    if (material != null) Destroy(material);
                }
            }
            if (_rainbowRouteStarMesh != null) Destroy(_rainbowRouteStarMesh);
        }

        private void HandleLevelCompleted()
        {
            CleanupSignal();
            StopAllCoroutines();
            StartCoroutine(RevealRoutine());
        }

        private void ApplyAwakeAppearance()
        {
            if (dormantGatewayRenderers == null)
            {
                return;
            }

            foreach (var gatewayRenderer in dormantGatewayRenderers)
            {
                if (gatewayRenderer == null)
                {
                    continue;
                }

                var mat = gatewayRenderer.material;
                var color = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : mat.color;
                color *= awakeMultiply;
                color.a = 1f;
                if (mat.HasProperty("_BaseColor"))
                {
                    mat.SetColor("_BaseColor", color);
                }
                mat.color = color;
            }
        }

        private static readonly Color[] RainbowRouteColors =
        {
            new Color(1f, 0.28f, 0.34f, 0.9f),
            new Color(1f, 0.58f, 0.22f, 0.9f),
            new Color(1f, 0.9f, 0.3f, 0.9f),
            new Color(0.35f, 0.9f, 0.48f, 0.9f),
            new Color(0.24f, 0.78f, 1f, 0.9f),
            new Color(0.43f, 0.5f, 1f, 0.9f),
            new Color(0.78f, 0.42f, 1f, 0.9f),
        };
        private readonly System.Collections.Generic.List<LineRenderer> _rainbowRouteRails =
            new System.Collections.Generic.List<LineRenderer>(63);
        private readonly System.Collections.Generic.List<string> _awakenedRouteWorldIds =
            new System.Collections.Generic.List<string>(9);
        private readonly System.Collections.Generic.List<int> _routeWorldIndices =
            new System.Collections.Generic.List<int>(9);
        private readonly System.Collections.Generic.List<Vector3> _routeRights =
            new System.Collections.Generic.List<Vector3>(9);
        private int _previewWorldIndex = -1;

        /// <summary>Highlights the road selected at the hub board. A negative index clears the preview.</summary>
        public void SetPreviewWorld(int worldIndex)
        {
            if (_previewWorldIndex == worldIndex) return;
            _previewWorldIndex = worldIndex;
            ApplyRoutePreview();
        }

        private void ApplyRoutePreview()
        {
            for (var route = 0; route < _routeWorldIndices.Count; route++)
            {
                var scale = _previewWorldIndex < 0 ? 1f
                    : _routeWorldIndices[route] == _previewWorldIndex ? 1.65f : 0.72f;
                var centerIndex = route * RainbowRouteColors.Length + RainbowRouteColors.Length / 2;
                if (centerIndex >= _rainbowRouteRails.Count || route >= _routeRights.Count) continue;
                var center = _rainbowRouteRails[centerIndex];
                if (center == null) continue;
                for (var band = 0; band < RainbowRouteColors.Length; band++)
                {
                    var index = route * RainbowRouteColors.Length + band;
                    if (index >= _rainbowRouteRails.Count || _rainbowRouteRails[index] == null) continue;
                    var rail = _rainbowRouteRails[index];
                    rail.startWidth = 0.65f * scale;
                    rail.endWidth = 0.58f * scale;
                    var offset = _routeRights[route] * ((band - RainbowRouteColors.Length / 2) * 0.65f * scale);
                    for (var sample = 0; sample < center.positionCount; sample++)
                        rail.SetPosition(sample, center.GetPosition(sample) + offset);
                }
            }
        }

        private Material[] _rainbowRouteRailMaterials;
        private Transform _rainbowRouteRoot;
        private Mesh _rainbowRouteStarMesh;
        private Material[] _rainbowRouteStarMaterials;

        public System.Collections.Generic.IReadOnlyList<string> AwakenedRouteWorldIdsForDiagnostics
            => _awakenedRouteWorldIds;

        public int AwakenedRouteRailCountForDiagnostics => _rainbowRouteRails.Count;

        public bool AwakenedRouteVisualsActiveForDiagnostics
        {
            get
            {
                if (_rainbowRouteRoot == null || !_rainbowRouteRoot.gameObject.activeInHierarchy
                    || _rainbowRouteRails.Count != _awakenedRouteWorldIds.Count * RainbowRouteColors.Length)
                {
                    return false;
                }

                for (var i = 0; i < _rainbowRouteRails.Count; i++)
                {
                    if (_rainbowRouteRails[i] == null || !_rainbowRouteRails[i].enabled)
                    {
                        return false;
                    }
                }

                return _awakenedRouteWorldIds.Count > 0;
            }
        }

        /// <summary>
        /// Draws one non-colliding rainbow lane for each catalog destination from the
        /// three existing distant gates. An opened road is a hub/world connection;
        /// the world selector still gates entry until that destination is playable.
        /// </summary>
        private void EnsureAwakenedRainbowRoutes(bool instant)
        {
            if (_rainbowRouteRoot != null)
            {
                SetRainbowRouteAlpha(instant ? 0.9f : 0f);
                return;
            }

            if (worldCatalog == null || worldCatalog.worlds == null)
            {
                Debug.LogWarning("[Space & Crafts] Awakened rainbow routes skipped: the WorldCatalog is not assigned or has no world list.");
                return;
            }

            var destinations = new System.Collections.Generic.List<WorldDefinition>();
            _awakenedRouteWorldIds.Clear();
            _routeWorldIndices.Clear();
            _routeRights.Clear();
            for (var worldIndex = 2; worldIndex <= worldCatalog.worlds.Count + 1; worldIndex++)
            {
                var destination = worldCatalog.GetByIndex(worldIndex);
                if (destination != null) destinations.Add(destination);
            }
            if (destinations.Count == 0)
            {
                Debug.LogWarning("[Space & Crafts] Awakened rainbow routes skipped: the WorldCatalog has no destination worlds beyond Rainbow Kingdom.");
                return;
            }

            // Validate all three source gates before allocating route objects or
            // materials. A partial reveal could mislabel lanes and leak resources.
            var gatewayBounds = new Bounds[3];
            for (var gatewayIndex = 0; gatewayIndex < gatewayBounds.Length; gatewayIndex++)
            {
                if (TryGetDistantGatewayBounds(gatewayIndex, out gatewayBounds[gatewayIndex])) continue;
                Debug.LogWarning($"[Space & Crafts] Awakened rainbow routes skipped: distant gateway {gatewayIndex} has no active or serialized renderer bounds.");
                return;
            }

            // Sprite/Default multiplies line vertex colors, including their alpha.
            // The URP Unlit fallback needs a separate material tint on pipelines
            // where the sprite shader is unavailable.
            var spriteShader = Shader.Find("Sprites/Default");
            var shader = spriteShader ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Color");
            if (shader == null)
            {
                Debug.LogWarning("[Space & Crafts] Awakened rainbow routes skipped: no unlit shader is available.");
                return;
            }

            var routeObject = new GameObject("ART_AwakenedRainbowRoutes");
            routeObject.transform.SetParent(transform, false);
            _rainbowRouteRoot = routeObject.transform;

            // Vertex color supplies the road bands and the traveling reveal.
            // Share white materials to keep the seven bands inexpensive.
            _rainbowRouteRailMaterials = new Material[RainbowRouteColors.Length];
            for (var band = 0; band < RainbowRouteColors.Length; band++)
            {
                var color = spriteShader != null ? Color.white : RainbowRouteColors[band];
                var material = new Material(shader) { name = $"Mat_AwakenedRainbowRoute_{band}" };
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
                if (material.HasProperty("_Color")) material.SetColor("_Color", color);
                else material.color = color;
                if (material.HasProperty("_Surface"))
                {
                    material.SetFloat("_Surface", 1f);
                    material.SetFloat("_Blend", 0f);
                    material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    material.SetInt("_ZWrite", 0);
                    material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }
                _rainbowRouteRailMaterials[band] = material;
            }

            // Roads belong to the hub. Their direction must remain identical
            // after a save reload or when Splat approaches the King from a
            // different side of the castle.
            var routeOrigin = Vector3.zero;
            foreach (var gate in gatewayBounds) routeOrigin += gate.center;
            routeOrigin /= gatewayBounds.Length;
            var madeRoutes = 0;
            const int samples = 32;
            for (var routeIndex = 0; routeIndex < destinations.Count; routeIndex++)
            {
                var destination = destinations[routeIndex];
                var routeGroup = routeIndex / 3;
                var branchIndex = routeIndex % 3;
                // The authored gate order is West, East, North. Send each gate's
                // three roads into its own left/center/right sector so the lanes
                // spread across the sky instead of crossing over one another.
                var gatewayIndex = routeGroup == 1 ? 2 : routeGroup == 2 ? 1 : 0;
                var sectorAngle = routeGroup == 0 ? -25f : routeGroup == 1 ? 0f : 25f;
                var bounds = gatewayBounds[gatewayIndex];

                var forward = bounds.center - routeOrigin;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
                forward.Normalize();
                forward = Quaternion.AngleAxis(sectorAngle + (branchIndex - 1) * 8f, Vector3.up) * forward;
                var right = Vector3.Cross(Vector3.up, forward).normalized;
                var start = bounds.center + Vector3.up * (bounds.extents.y * 0.52f);
                var end = start + forward * (190f + branchIndex * 32f + gatewayIndex * 12f)
                    + Vector3.up * (70f + branchIndex * 26f + gatewayIndex * 10f);

                for (var band = 0; band < RainbowRouteColors.Length; band++)
                {
                    var lineObject = new GameObject($"ART_RainbowRoute_World{destination.worldIndex:00}_{destination.worldId}_{band}");
                    lineObject.transform.SetParent(_rainbowRouteRoot, true);
                    var line = lineObject.AddComponent<LineRenderer>();
                    line.useWorldSpace = true;
                    line.positionCount = samples;
                    // The route starts close together at the gateway arches and
                    // separates into a broad, readable band as it climbs away.
                    line.startWidth = 0.65f;
                    line.endWidth = 0.58f;
                    line.numCornerVertices = 4;
                    line.numCapVertices = 3;
                    line.alignment = LineAlignment.View;
                    line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    line.receiveShadows = false;
                    line.motionVectorGenerationMode = UnityEngine.MotionVectorGenerationMode.ForceNoMotion;

                    var color = RainbowRouteColors[band];
                    line.sharedMaterial = _rainbowRouteRailMaterials[band];
                    line.startColor = color;
                    line.endColor = color;
                    _rainbowRouteRails.Add(line);

                    var lateral = (band - (RainbowRouteColors.Length - 1) * 0.5f) * 0.65f;
                    for (var sample = 0; sample < samples; sample++)
                    {
                        var t = sample / (float)(samples - 1);
                        var eased = Mathf.SmoothStep(0f, 1f, t);
                        var point = Vector3.Lerp(start, end, eased);
                        point += right * lateral;
                        point += Vector3.up * (Mathf.Sin(t * Mathf.PI) * 11f);
                        line.SetPosition(sample, point);
                    }
                }

                madeRoutes++;
                _routeWorldIndices.Add(destination.worldIndex);
                _routeRights.Add(right);
                if (!string.IsNullOrWhiteSpace(destination.worldId))
                {
                    _awakenedRouteWorldIds.Add(destination.worldId);
                }
            }

            ApplyRoutePreview();
            BuildRouteStars();
            SetRainbowRouteAlpha(instant ? 0.9f : 0f);
            var playableDestinations = 0;
            foreach (var destination in destinations)
            {
                if (destination != null && destination.systemsPlayable) playableDestinations++;
            }
            Debug.Log($"[Space & Crafts] Opened {madeRoutes} non-colliding rainbow routes from the three hub gates, mapped to {playableDestinations}/{destinations.Count} playable destination kingdoms; rails={_rainbowRouteRails.Count}, sharedRailMaterials={_rainbowRouteRailMaterials.Length}, starMaterials={(_rainbowRouteStarMaterials != null ? _rainbowRouteStarMaterials.Length : 0)}.");
        }

        private bool TryGetDistantGatewayBounds(int gatewayIndex, out Bounds bounds)
        {
            var gateway = GameObject.Find($"ART_DistantMeshyGateway_{gatewayIndex}");
            var found = false;
            bounds = default;
            if (gateway != null)
            {
                foreach (var renderer in gateway.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                    if (!found)
                    {
                        bounds = renderer.bounds;
                        found = true;
                    }
                    else bounds.Encapsulate(renderer.bounds);
                }
            }

            if (!found && dormantGatewayRenderers != null && gatewayIndex < dormantGatewayRenderers.Length
                && dormantGatewayRenderers[gatewayIndex] != null)
            {
                // The graybox generator serializes one renderer per dormant gate;
                // use those anchors when commissioned runtime copies are absent.
                bounds = dormantGatewayRenderers[gatewayIndex].bounds;
                found = true;
            }

            return found;
        }

        private void SetRainbowRouteAlpha(float alpha)
        {
            foreach (var rail in _rainbowRouteRails)
            {
                if (rail == null) continue;
                var color = rail.startColor;
                color.a = alpha;
                rail.startColor = color;
                rail.endColor = color;
            }
            SetRainbowRouteStarAlpha(alpha);
        }

        private void SetRainbowRouteStarAlpha(float alpha)
        {
            if (_rainbowRouteStarMaterials == null) return;
            foreach (var material in _rainbowRouteStarMaterials)
            {
                if (material == null) continue;
                var color = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
                color.a = alpha;
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
                material.color = color;
            }
        }

        // During the reveal, light travels out from each gate along its road.
        // A small route delay lets the nine branches read as separate paths.
        private void SetRainbowRouteWave(float progress)
        {
            var routeCount = _rainbowRouteRails.Count / RainbowRouteColors.Length;
            for (var route = 0; route < routeCount; route++)
            {
                var delay = routeCount > 1 ? 0.18f * route / (routeCount - 1) : 0f;
                var near = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(delay, delay + 0.32f, progress));
                var far = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(delay + 0.42f, delay + 0.82f, progress));
                for (var band = 0; band < RainbowRouteColors.Length; band++)
                {
                    var rail = _rainbowRouteRails[route * RainbowRouteColors.Length + band];
                    if (rail == null) continue;
                    var start = RainbowRouteColors[band];
                    var end = start;
                    start.a = near * 0.9f;
                    end.a = far * 0.9f;
                    rail.startColor = start;
                    rail.endColor = end;
                }
            }

            SetRainbowRouteStarAlpha(Mathf.SmoothStep(0f, 0.9f, progress));
        }

        private void BuildRouteStars()
        {
            var routeCount = _rainbowRouteRails.Count / RainbowRouteColors.Length;
            if (_rainbowRouteRoot == null || routeCount == 0) return;
            const int starsPerRoute = 6;
            var vertices = new System.Collections.Generic.List<Vector3>(routeCount * starsPerRoute * 9);
            var submeshTriangles = new[]
            {
                new System.Collections.Generic.List<int>(routeCount * starsPerRoute * 24),
                new System.Collections.Generic.List<int>(routeCount * starsPerRoute * 24),
                new System.Collections.Generic.List<int>(routeCount * starsPerRoute * 24),
            };
            for (var route = 0; route < routeCount; route++)
            {
                var centerRail = _rainbowRouteRails[route * RainbowRouteColors.Length + 3];
                for (var star = 0; star < starsPerRoute; star++)
                {
                    var t = star / (float)(starsPerRoute - 1);
                    var sample = Mathf.RoundToInt(t * (centerRail.positionCount - 1));
                    var world = centerRail.GetPosition(sample);
                    world += Vector3.right * (((route * 7 + star * 3) % 5 - 2) * 0.48f);
                    world += Vector3.up * (((star + route) % 3 - 1) * 0.38f);
                    var center = _rainbowRouteRoot.InverseTransformPoint(world);
                    var radius = star == starsPerRoute - 1
                        ? 2.15f
                        : Mathf.Lerp(0.42f, 0.76f, star / (float)(starsPerRoute - 1));
                    var firstVertex = vertices.Count;
                    vertices.Add(center);
                    for (var point = 0; point < 8; point++)
                    {
                        var angle = point * (Mathf.PI / 4f) - Mathf.PI * 0.5f;
                        var pointRadius = (point % 2 == 0 ? 1f : 0.18f) * radius;
                        vertices.Add(center + new Vector3(Mathf.Cos(angle) * pointRadius,
                            Mathf.Sin(angle) * pointRadius, 0f));
                    }
                    var materialIndex = (route + star) % submeshTriangles.Length;
                    for (var point = 0; point < 8; point++)
                    {
                        submeshTriangles[materialIndex].Add(firstVertex);
                        submeshTriangles[materialIndex].Add(firstVertex + 1 + point);
                        submeshTriangles[materialIndex].Add(firstVertex + 1 + ((point + 1) % 8));
                    }
                }
            }

            _rainbowRouteStarMesh = new Mesh { name = "Mesh_AwakenedRainbowRouteStars" };
            _rainbowRouteStarMesh.SetVertices(vertices);
            _rainbowRouteStarMesh.subMeshCount = submeshTriangles.Length;
            for (var i = 0; i < submeshTriangles.Length; i++)
                _rainbowRouteStarMesh.SetTriangles(submeshTriangles[i], i, false);
            _rainbowRouteStarMesh.RecalculateBounds();

            var starObject = new GameObject("ART_RainbowRouteStarfield");
            starObject.transform.SetParent(_rainbowRouteRoot, false);
            starObject.AddComponent<MeshFilter>().sharedMesh = _rainbowRouteStarMesh;
            var renderer = starObject.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            var shader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            if (shader == null) return;
            var starColors = new[]
            {
                new Color(0.96f, 0.99f, 1f, 0.9f),
                new Color(0.55f, 0.9f, 1f, 0.9f),
                new Color(1f, 0.82f, 0.68f, 0.9f),
            };
            _rainbowRouteStarMaterials = new Material[starColors.Length];
            for (var i = 0; i < starColors.Length; i++)
            {
                var color = starColors[i];
                var material = new Material(shader) { name = $"Mat_RainbowRouteStar_{i}" };
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
                else material.color = color;
                if (material.HasProperty("_Color")) material.SetColor("_Color", color);
                if (material.HasProperty("_Surface"))
                {
                    material.SetFloat("_Surface", 1f);
                    material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    material.SetInt("_ZWrite", 0);
                    material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }
                if (material.HasProperty("_EmissionColor"))
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", new Color(color.r, color.g, color.b, 1f) * 0.85f);
                }
                _rainbowRouteStarMaterials[i] = material;
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
            }
            renderer.sharedMaterials = _rainbowRouteStarMaterials;
            Debug.Log($"[Space & Crafts] Added {routeCount * starsPerRoute} distant star glints across {routeCount} awakened rainbow routes.");
        }

        private System.Collections.IEnumerator RevealRoutine()
        {
            if (dormantGatewayRenderers == null || dormantGatewayRenderers.Length == 0)
            {
                yield break;
            }

            GameplayFeedback.Toast(
                "Rattle: “I was afraid the road would break. You found another way.”",
                2.8f);

            EnsureAwakenedRainbowRoutes(instant: false);
            var start = new Color[dormantGatewayRenderers.Length];
            var end = new Color[dormantGatewayRenderers.Length];
            for (var i = 0; i < dormantGatewayRenderers.Length; i++)
            {
                if (dormantGatewayRenderers[i] == null)
                {
                    continue;
                }

                var mat = dormantGatewayRenderers[i].material;
                start[i] = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : mat.color;
                end[i] = start[i] * awakeMultiply;
                end[i].a = 1f;
                if (i % 4 == 0)
                {
                    TempCraftSparkBurst.Spawn(dormantGatewayRenderers[i].bounds.center, 8, 0.5f);
                }
            }

            var elapsed = 0f;
            while (elapsed < revealDuration)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.SmoothStep(0f, 1f, elapsed / revealDuration);
                for (var i = 0; i < dormantGatewayRenderers.Length; i++)
                {
                    if (dormantGatewayRenderers[i] == null)
                    {
                        continue;
                    }

                    var mat = dormantGatewayRenderers[i].material;
                    var c = Color.Lerp(start[i], end[i], t);
                    if (mat.HasProperty("_BaseColor"))
                    {
                        mat.SetColor("_BaseColor", c);
                    }

                    mat.color = c;
                }

                SetRainbowRouteWave(t);

                yield return null;
            }

            SetRainbowRouteAlpha(0.9f);

            // Let Rattle's concession finish before Vesper's promised reply replaces
            // the single shared toast, making the repair resolution legible as a beat.
            yield return new WaitForSeconds(1.55f);
            yield return SendThreeTapSignal();
        }

        private System.Collections.IEnumerator SendThreeTapSignal()
        {
            Renderer farGatewayKeystone = null;
            foreach (var renderer in dormantGatewayRenderers)
            {
                if (renderer != null && renderer.name.Contains("GatewayKeystone")
                    && (farGatewayKeystone == null || renderer.bounds.center.z > farGatewayKeystone.bounds.center.z))
                {
                    farGatewayKeystone = renderer;
                }
            }

            if (farGatewayKeystone == null)
            {
                // Imported gateway models do not expose the graybox keystone name.
                // Fall back to the furthest visible piece so the three-tap signal
                // still travels to the newly commissioned Meshy gateway silhouettes.
                foreach (var renderer in dormantGatewayRenderers)
                {
                    if (renderer != null && (farGatewayKeystone == null
                        || renderer.bounds.center.z > farGatewayKeystone.bounds.center.z))
                    {
                        farGatewayKeystone = renderer;
                    }
                }

                if (farGatewayKeystone == null) yield break;
            }

            var beaconObject = GameObject.Find("ART_GatewayBeacon");
            var beacon = beaconObject != null ? beaconObject.transform : null;
            var beaconRenderer = beaconObject != null ? beaconObject.GetComponent<Renderer>() : null;
            var center = beaconRenderer != null
                ? beaconRenderer.bounds.center
                : farGatewayKeystone.bounds.center - Vector3.up * 3f;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null)
            {
                yield break;
            }

            // Arrival already has a handmade beacon above the terrace. Let Vesper's reply
            // travel through that landmark so the signal has a visible source in the world.
            var originalBeaconMaterial = beaconRenderer != null ? beaconRenderer.sharedMaterial : null;
            var beaconMaterial = originalBeaconMaterial != null ? new Material(originalBeaconMaterial) : null;
            var beaconRestScale = beacon != null ? beacon.localScale : Vector3.one;
            _signalBeaconRenderer = beaconRenderer;
            _signalBeacon = beacon;
            _originalBeaconMaterial = originalBeaconMaterial;
            _signalBeaconMaterial = beaconMaterial;
            _beaconRestScale = beaconRestScale;
            var beaconBaseColor = Color.white;
            var beaconBaseEmission = Color.black;
            if (beaconMaterial != null)
            {
                beaconRenderer.sharedMaterial = beaconMaterial;
                beaconBaseColor = beaconMaterial.HasProperty("_BaseColor")
                    ? beaconMaterial.GetColor("_BaseColor") : beaconMaterial.color;
                if (beaconMaterial.HasProperty("_EmissionColor"))
                {
                    beaconBaseEmission = beaconMaterial.GetColor("_EmissionColor");
                    beaconMaterial.EnableKeyword("_EMISSION");
                }
            }

            GameplayFeedback.Toast("Vesper: “I’m here, Splat. Keep looking.”", 2.8f, playBlip: false);
            GameEvents.RaiseGatewaySignalReceived();
            PlayThreeTapChime(center);
            var portraitSprite = Resources.Load<Sprite>("Characters/VesperSignalPortrait");
            var portraitCamera = Camera.main;
            if (portraitSprite != null)
            {
                _activeVesperPortrait = new GameObject("ART_VesperSignalHologram");
                _activeVesperPortrait.transform.position = center + Vector3.up * 4.2f;
                _activeVesperPortrait.transform.localScale = Vector3.one * 0.32f;
                _vesperPortraitRestScale = _activeVesperPortrait.transform.localScale;
                _activeVesperPortraitRenderer = _activeVesperPortrait.AddComponent<SpriteRenderer>();
                _activeVesperPortraitRenderer.sprite = portraitSprite;
                _activeVesperPortraitRenderer.color = new Color(0.78f, 0.94f, 1f, 0.82f);
                _activeVesperPortraitRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _activeVesperPortraitRenderer.receiveShadows = false;
                if (portraitCamera != null)
                {
                    var facing = portraitCamera.transform.position - _activeVesperPortrait.transform.position;
                    if (facing.sqrMagnitude > 0.001f)
                    {
                        _activeVesperPortrait.transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
                    }
                }
            }

            var mesh = OrganicMeshFactory.Torus(0.38f, 0.045f, 40, 12);
            _signalMesh = mesh;
            for (var tap = 0; tap < 3; tap++)
            {
                var pulse = new GameObject($"ART_VesperSignalTap_{tap + 1}");
                _activeSignalPulse = pulse;
                pulse.transform.SetPositionAndRotation(center, Quaternion.Euler(-90f, 0f, 0f));
                pulse.AddComponent<MeshFilter>().sharedMesh = mesh;
                var material = MakeSignalMaterial(shader);
                _activeSignalMaterial = material;
                pulse.AddComponent<MeshRenderer>().sharedMaterial = material;

                var elapsed = 0f;
                const float duration = 0.42f;
                while (elapsed < duration)
                {
                    elapsed += Time.deltaTime;
                    var t = Mathf.Clamp01(elapsed / duration);
                    pulse.transform.localScale = Vector3.one * Mathf.Lerp(0.15f, 2.4f, t);
                    var color = new Color(0.35f, 0.88f, 1f, 0.82f * (1f - t));
                    if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
                    else material.color = color;
                    if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", new Color(0.2f, 0.72f, 1f, 1f) * (1.4f * (1f - t)));
                    if (_activeVesperPortrait != null)
                    {
                        var glow = Mathf.Sin(t * Mathf.PI);
                        _activeVesperPortrait.transform.localScale = _vesperPortraitRestScale * (1f + glow * 0.035f);
                        if (portraitCamera != null)
                        {
                            var facing = portraitCamera.transform.position - _activeVesperPortrait.transform.position;
                            if (facing.sqrMagnitude > 0.001f)
                            {
                                _activeVesperPortrait.transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
                            }
                        }

                        if (_activeVesperPortraitRenderer != null)
                        {
                            _activeVesperPortraitRenderer.color = new Color(0.78f + glow * 0.12f,
                                0.94f + glow * 0.06f, 1f, 0.72f + glow * 0.18f);
                        }
                    }

                    if (beacon != null && beaconMaterial != null)
                    {
                        var glow = Mathf.Exp(-7f * t);
                        var beaconColor = Color.Lerp(beaconBaseColor, new Color(0.32f, 0.9f, 1f, 1f), glow * 0.78f);
                        if (beaconMaterial.HasProperty("_BaseColor")) beaconMaterial.SetColor("_BaseColor", beaconColor);
                        else beaconMaterial.color = beaconColor;
                        if (beaconMaterial.HasProperty("_EmissionColor"))
                        {
                            var signalEmission = new Color(0.24f, 0.82f, 1f, 1f) * 2.2f;
                            beaconMaterial.SetColor("_EmissionColor", Color.Lerp(beaconBaseEmission, signalEmission, glow));
                        }
                        beacon.localScale = beaconRestScale * (1f + glow * 0.045f);
                    }
                    yield return null;
                }

                Destroy(pulse);
                Destroy(material);
                _activeSignalPulse = null;
                _activeSignalMaterial = null;
                yield return new WaitForSeconds(0.18f);
            }

            CleanupSignal();
            GameplayFeedback.Toast("Splat: “Signal received, map thief. I’m coming.”", 2.1f, playBlip: false);
        }

        private void CleanupSignal()
        {
            DestroyTemporary(_activeSignalPulse);
            DestroyTemporary(_activeSignalMaterial);
            DestroyTemporary(_signalMesh);
            DestroyTemporary(_activeVesperPortrait);
            _activeSignalPulse = null;
            _activeSignalMaterial = null;
            _signalMesh = null;
            _activeVesperPortrait = null;
            _activeVesperPortraitRenderer = null;
            _vesperPortraitRestScale = Vector3.one;

            if (_signalBeacon != null)
            {
                _signalBeacon.localScale = _beaconRestScale;
            }

            if (_signalBeaconRenderer != null && _originalBeaconMaterial != null)
            {
                _signalBeaconRenderer.sharedMaterial = _originalBeaconMaterial;
            }

            DestroyTemporary(_signalBeaconMaterial);
            _signalBeacon = null;
            _signalBeaconRenderer = null;
            _originalBeaconMaterial = null;
            _signalBeaconMaterial = null;
        }

        private static void DestroyTemporary(Object target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        private static void PlayThreeTapChime(Vector3 position)
        {
            const int sampleRate = 22050;
            const float tapSpacing = 0.6f;
            const float tapDuration = 0.34f;
            const int tapCount = 3;
            var tapFrequencies = new[] { 523.25f, 659.25f, 783.99f };
            var clipDuration = (tapCount - 1) * tapSpacing + tapDuration;
            var sampleCount = Mathf.CeilToInt(sampleRate * clipDuration);
            var samples = new float[sampleCount];

            for (var i = 0; i < sampleCount; i++)
            {
                var time = i / (float)sampleRate;
                var value = 0f;
                for (var tap = 0; tap < tapCount; tap++)
                {
                    var localTime = time - tap * tapSpacing;
                    if (localTime < 0f || localTime > tapDuration)
                    {
                        continue;
                    }

                    var attack = 1f - Mathf.Exp(-localTime * 90f);
                    var decay = Mathf.Exp(-8.5f * localTime);
                    var frequency = tapFrequencies[tap];
                    var fundamental = Mathf.Sin(2f * Mathf.PI * frequency * localTime);
                    var second = Mathf.Sin(2f * Mathf.PI * frequency * 2.76f * localTime) * 0.22f;
                    var third = Mathf.Sin(2f * Mathf.PI * frequency * 4.08f * localTime) * 0.09f;
                    var shimmer = Mathf.Sin(2f * Mathf.PI * frequency * 6.7f * localTime) * 0.035f;
                    value += (fundamental + second + third + shimmer) * attack * decay * 0.18f;
                }

                samples[i] = value;
            }

            var clip = AudioClip.Create("Vesper_ThreeTap_Response", sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);

            var chime = new GameObject("ART_VesperThreeTapChime");
            chime.transform.position = position;
            var source = chime.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0.35f;
            source.volume = 0.48f * AudioPreferences.EffectiveSfxGain;
            source.minDistance = 8f;
            source.maxDistance = 110f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.PlayOneShot(clip);

            Object.Destroy(chime, clipDuration + 0.1f);
            Object.Destroy(clip, clipDuration + 0.1f);
        }

        private static Material MakeSignalMaterial(Shader shader)
        {
            var material = new Material(shader) { name = "Mat_VesperThreeTapSignal" };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", new Color(0.35f, 0.88f, 1f, 0.82f));
            else material.color = new Color(0.35f, 0.88f, 1f, 0.82f);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(0.2f, 0.72f, 1f, 1f) * 1.4f);
            }
            if (material.HasProperty("_Surface"))
            {
                material.SetFloat("_Surface", 1f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetInt("_ZWrite", 0);
                material.renderQueue = 3000;
            }
            return material;
        }
    }
}
