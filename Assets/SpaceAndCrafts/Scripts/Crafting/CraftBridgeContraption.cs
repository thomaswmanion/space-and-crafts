using SpaceAndCrafts.Rendering;
using System.Collections;
using System.Collections.Generic;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Crafting
{
    /// <summary>
    /// Reusable on-land craft challenge contraption: a handmade ribbon-and-plank craft bridge
    /// that unfolds piece-by-piece with springy bounce once Splat crafts it at a BuildSite.
    /// Keeps open-world traversal playful and tactile without jump-to-your-death gaps.
    /// </summary>
    public sealed class CraftBridgeContraption : MonoBehaviour
    {
        // Overlap deck colliders cleanly so CharacterController foot probes never
        // dip into seams between individually unfolding planks.
        private const float PlankDeckLengthPerStep = 1.22f;

        [SerializeField] private string inventionId = "craft_ribbon_bridge";
        [SerializeField] private int plankCount = 7;
        [SerializeField] private float bridgeLength = 7.5f;
        [SerializeField] private float bridgeWidth = ArrivalTrailCraftLayout.RibbonBridgeWidth;
        [SerializeField] private float plankThickness = 0.24f;
        [SerializeField] private float archHeight = 0.08f;
        [SerializeField] private bool startDeployed;

        private bool _deployed;
        private float _effectiveArchHeight = 0.08f;
        private GameObject _ghostRoot;
        private GameObject _landReturn;
        private Vector3 _spanStart, _spanEnd;
        private bool _spanConfigured;
        private Material _ghostMaterial;
        private readonly List<Material> _plankMaterials = new List<Material>();
        private readonly CraftBridgeDress _dress = new CraftBridgeDress();
        private Transform[] _planks;
        private Vector3[] _plankTargets;
        private Quaternion[] _plankTargetRotations;

        public bool IsDeployed => _deployed;
        public Vector3 SpanStartForDiagnostics => _spanStart;
        public Vector3 SpanEndForDiagnostics => _spanEnd;
        public GameObject LandReturn => _landReturn;
        public string InventionId => inventionId;
        public void SetInventionId(string id)
        {
            if (!string.IsNullOrWhiteSpace(id)) inventionId = id;
        }

        public bool ConfigureSpan(Vector3 start, Vector3 end)
        {
            if (_deployed)
            {
                return false;
            }

            var span = end - start;
            if (span.sqrMagnitude < 1f)
            {
                return false;
            }

            _spanStart = start;
            _spanEnd = end;
            _spanConfigured = true;
            bridgeLength = span.magnitude;
            // Flatten the decorative crown on sloped spans so running downhill across
            // the bridge never hits convex stair drop-offs between plank colliders.
            var slopeRatio = Mathf.Abs(span.y) / Mathf.Max(1f, bridgeLength);
            _effectiveArchHeight = archHeight * Mathf.Clamp01(1f - slopeRatio * 3.5f);
            transform.SetPositionAndRotation((start + end) * 0.5f,
                Quaternion.LookRotation(span.normalized, Vector3.up));

            if (_ghostRoot != null) Destroy(_ghostRoot);
            if (_ghostMaterial != null) Destroy(_ghostMaterial);
            _ghostRoot = null;
            _ghostMaterial = null;
            BuildGhostPreview();
            return true;
        }

        private void Awake()
        {
            if (_effectiveArchHeight <= 0f && archHeight > 0f && _ghostRoot == null)
            {
                _effectiveArchHeight = archHeight;
            }

            BuildGhostPreview();
            if (startDeployed)
            {
                Deploy(immediate: true);
            }
        }

        private void OnEnable()
        {
            GameEvents.BuildCompleted += HandleBuildCompleted;
            var session = FindAnyObjectByType<LevelSession>();
            if (!_deployed && session != null && !string.IsNullOrWhiteSpace(inventionId)
                && session.HasInvention(inventionId))
            {
                Deploy(immediate: true);
            }
        }

        private void OnDisable()
        {
            GameEvents.BuildCompleted -= HandleBuildCompleted;
        }

        private void OnDestroy()
        {
            _dress.Dispose();
            // These materials are created at runtime and assigned as shared materials,
            // so destroying the generated plank GameObjects does not release them.
            for (var i = 0; i < _plankMaterials.Count; i++)
            {
                if (_plankMaterials[i] != null)
                {
                    Destroy(_plankMaterials[i]);
                }
            }
            _plankMaterials.Clear();

            if (_ghostMaterial != null)
            {
                Destroy(_ghostMaterial);
                _ghostMaterial = null;
            }
        }

        private void HandleBuildCompleted(string builtId)
        {
            if (!_deployed && InventionCompatibility.Satisfies(inventionId, builtId))
            {
                Deploy(immediate: false);
            }
        }

        public void Deploy(bool immediate = false)
        {
            if (_deployed)
            {
                return;
            }

            _deployed = true;
            if (_ghostRoot != null)
            {
                _ghostRoot.SetActive(false);
            }

            if (_spanConfigured)
                _landReturn = CraftBridgeLandReturn.Build(transform, _spanStart, _spanEnd, bridgeWidth);
            CreatePlanks();
            if (immediate)
            {
                if (_landReturn != null) _landReturn.SetActive(true);
                for (var i = 0; i < _planks.Length; i++)
                {
                    if (_planks[i] != null)
                    {
                        _planks[i].localPosition = _plankTargets[i];
                        _planks[i].localScale = Vector3.one;
                        _planks[i].localRotation = _plankTargetRotations[i];
                        _planks[i].gameObject.SetActive(true);
                    }
                }
            }
            else
            {
                StartCoroutine(UnfoldRoutine());
            }
        }

        private void BuildGhostPreview()
        {
            // ConfigureSpan can run on an inactive bridge before activation. Awake
            // then runs when the bridge is enabled, so guard against creating a
            // second set of preview meshes and a second runtime material.
            if (_ghostRoot != null)
            {
                return;
            }

            var template = RuntimeSurfaceMaterials.OpaqueTemplate;
            if (template == null) return;

            _ghostRoot = new GameObject("~CraftBridgeBlueprint");
            _ghostRoot.transform.SetParent(transform, false);
            var mat = new Material(template) { name = "~CraftBridgeGhostMat" };
            _ghostMaterial = mat;
            var tint = new Color(0.45f, 0.85f, 1f, 0.32f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            else mat.color = tint;
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = 3000;
            }

            // Trace the full walkable span before crafting. These lines have no
            // colliders and follow the same crown as the finished deck.
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.42f, 0.9f, 1f, 0.68f));
            else mat.color = new Color(0.42f, 0.9f, 1f, 0.68f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);

            for (var side = -1; side <= 1; side += 2)
            {
                var rail = CreateBlueprintLine("Edge_" + side, 17, 0.065f);
                for (var sample = 0; sample < rail.positionCount; sample++)
                {
                    var t = sample / (float)(rail.positionCount - 1);
                    rail.SetPosition(sample, BlueprintPoint(t, side * bridgeWidth * 0.42f));
                }
            }

            for (var i = 0; i <= 6; i++)
            {
                var t = i / 6f;
                var tie = CreateBlueprintLine("Tie_" + i, 2, 0.035f);
                tie.SetPosition(0, BlueprintPoint(t, -bridgeWidth * 0.42f));
                tie.SetPosition(1, BlueprintPoint(t, bridgeWidth * 0.42f));
            }
        }

        private Vector3 BlueprintPoint(float t, float x)
        {
            return new Vector3(x, 0.06f + plankThickness * 0.5f
                + Mathf.Sin(t * Mathf.PI) * _effectiveArchHeight, (t - 0.5f) * bridgeLength);
        }

        private LineRenderer CreateBlueprintLine(string name, int points, float width)
        {
            var lineObject = new GameObject(name);
            lineObject.transform.SetParent(_ghostRoot.transform, false);
            var line = lineObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = points;
            line.startWidth = width;
            line.endWidth = width;
            line.numCapVertices = 3;
            line.numCornerVertices = 3;
            line.sharedMaterial = _ghostMaterial;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return line;
        }

        private void CreatePlanks()
        {
            var count = Mathf.Max(3, plankCount);
            _planks = new Transform[count];
            _plankTargets = new Vector3[count];
            _plankTargetRotations = new Quaternion[count];
            var template = RuntimeSurfaceMaterials.OpaqueTemplate;
            var palette = new[]
            {
                new Color(0.95f, 0.45f, 0.48f),
                new Color(0.98f, 0.72f, 0.30f),
                new Color(0.95f, 0.88f, 0.36f),
                new Color(0.42f, 0.85f, 0.58f),
                new Color(0.36f, 0.76f, 0.96f),
                new Color(0.68f, 0.52f, 0.95f),
            };

            var stepZ = bridgeLength / count;
            // Seat the continuous plank deck slightly proud of the terrain chord so the
            // walkable top surface stays cleanly above sloped cliff lips at both ends
            // without introducing any stair-steps between adjacent planks.
            const float deckCenterOffsetY = 0.06f;
            for (var i = 0; i < count; i++)
            {
                var t = (i + 0.5f) / count;
                var plankRoot = new GameObject($"CraftBridgePlank_{i}");
                plankRoot.transform.SetParent(transform, false);
                plankRoot.layer = 0; // Walkable ground layer

                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = "PlankDeck";
                box.layer = 0;
                box.transform.SetParent(plankRoot.transform, false);
                // Flare the landing planks into the banks so a slightly wide
                // approach still lands on solid wood and can steer back inward.
                var endDistance = Mathf.Min(i, count - 1 - i);
                var landingFlare = 1f + 0.22f * Mathf.Clamp01(1f - endDistance / 2f);
                box.transform.localScale = new Vector3(bridgeWidth * landingFlare, plankThickness,
                    stepZ * PlankDeckLengthPerStep);

                if (template != null)
                {
                    var mat = new Material(template) { name = $"Mat_CraftPlank_{i}" };
                    _plankMaterials.Add(mat);
                    var col = palette[i % palette.Length];
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                    else mat.color = col;
                    box.GetComponent<Renderer>().sharedMaterial = mat;
                }

                _dress.Attach(box.transform, i);

                // Keep walkable top deck flush with span endpoints and tangent-aligned
                // along any gentle arch so consecutive BoxColliders form a seamless ramp.
                var y = Mathf.Sin(t * Mathf.PI) * _effectiveArchHeight + deckCenterOffsetY;
                var z = (t - 0.5f) * bridgeLength;
                var slopeDyDz = _effectiveArchHeight > 0.001f && bridgeLength > 0.01f
                    ? (Mathf.PI * _effectiveArchHeight / bridgeLength) * Mathf.Cos(t * Mathf.PI)
                    : 0f;
                var pitchDegrees = -Mathf.Atan(slopeDyDz) * Mathf.Rad2Deg;

                _plankTargets[i] = new Vector3(0f, y, z);
                _plankTargetRotations[i] = Quaternion.Euler(pitchDegrees, 0f, 0f);
                _planks[i] = plankRoot.transform;
                plankRoot.SetActive(false);
            }
        }

        private IEnumerator UnfoldRoutine()
        {
            var cam = FindAnyObjectByType<PlatformingCameraRig>();
            for (var i = 0; i < _planks.Length; i++)
            {
                var plank = _planks[i];
                if (plank == null) continue;
                var target = _plankTargets[i];
                var targetRot = _plankTargetRotations[i];
                var startRot = targetRot * Quaternion.Euler(-45f, 0f, 0f);
                plank.gameObject.SetActive(true);
                plank.localPosition = target + Vector3.up * 0.75f;
                plank.localScale = new Vector3(0.2f, 0.2f, 0.2f);
                plank.localRotation = startRot;

                var elapsed = 0f;
                const float duration = 0.16f;
                while (elapsed < duration)
                {
                    elapsed += Time.deltaTime;
                    var u = Mathf.Clamp01(elapsed / duration);
                    var bounce = u < 0.72f
                        ? Mathf.Lerp(0.2f, 1.14f, u / 0.72f)
                        : Mathf.Lerp(1.14f, 1f, (u - 0.72f) / 0.28f);
                    plank.localPosition = Vector3.Lerp(target + Vector3.up * 0.75f, target, Mathf.SmoothStep(0f, 1f, u));
                    plank.localScale = Vector3.one * bounce;
                    plank.localRotation = Quaternion.Slerp(startRot, targetRot, u);
                    yield return null;
                }

                plank.localPosition = target;
                plank.localScale = Vector3.one;
                plank.localRotation = targetRot;
                TempCraftSparkBurst.Spawn(plank.position + Vector3.up * 0.2f, 5, 0.28f);
                TempSfxPlayer.PlayWeldSnap(i % 4);
                cam?.Punch(0.018f);
            }

            if (_landReturn != null) _landReturn.SetActive(true);
            // Only announce the crossing after the final plank has settled.
            // Save restoration uses Deploy(true) and does not replay this cue.
            TempCraftSparkBurst.Spawn(transform.TransformPoint(
                new Vector3(0f, 0.25f, bridgeLength * 0.5f)), 12, 0.5f);
            GameplayFeedback.Toast("Bridge ready! Follow the rainbow planks to cross.");
        }
    }
}
