using System.Collections;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Crafting
{
    /// <summary>
    /// Launch invention for Arrival. Used for traversal first, mini-boss second.
    /// Includes a readable launch-ring pulse and gentle cone-assist toward an exposed boss relay.
    /// </summary>
    public sealed class BoingOMatic : Interactable
    {
        [SerializeField] private float launchSpeed = 22f;
        [SerializeField, Min(0f)] private float unsteeredPlanarCarrySeconds = 0.65f;
        [SerializeField] private Vector3 launchDirection = Vector3.up;
        [SerializeField] private float cooldown = 0.35f;
        [SerializeField] private bool requiresInteraction = true;
        [SerializeField] private string inventionId = "boing_o_matic";
        [SerializeField] private Transform visualRoot;
        [SerializeField] private bool toastOnLaunch = true;
        [SerializeField] private string launchToast = "BOING!";
        [SerializeField] private UnityEvent launched;

        private float _nextReadyTime;
        private Vector3 _visualRestScale = Vector3.one;
        private bool _taughtOnce;
        private bool _hasInsaneRadius;
        private Transform _beaconRing;
        private Mesh _beaconRingMesh;
        private Material _beaconRingMaterial;
        private GameObject _directionPreview;
        private Mesh _directionChevronMesh;
        private LineRenderer _landingPreview;
        private float _nextLandingPreview;
        private readonly Transform[] _directionChevrons = new Transform[3];
        private readonly RaycastHit[] _previewGroundHits = new RaycastHit[16];
        private SplatMotor _previewMotor;
        private float _nextPreviewPlayerSearch;
        private BossWeakPoint _launchRelay;
        private float _nextRelaySearch;

        public override bool CanInteract => requiresInteraction && base.CanInteract
            && Time.time >= _nextReadyTime;
        public override string DisplayPrompt => "Use Boing pad";

        /// <summary>
        /// Built inventions stay optional route tools; crafting or walking away from
        /// the assembly station must not launch the player without a deliberate input.
        /// </summary>
        public void RequireInteractionToLaunch()
        {
            requiresInteraction = true;
        }

        private void Awake()
        {
            if (visualRoot == null)
            {
                visualRoot = transform;
            }

            _visualRestScale = visualRoot.localScale;

            // Meshy FBX×100 + local SphereCollider.radius ≈ 180m world trigger — OnTriggerStay
            // launch-storms Splat and inflates jump characterization (~18m gain). Playable pads are ~1–2m.
            if (TryGetInsaneWorldTriggerRadius(out var worldRadius))
            {
                _hasInsaneRadius = true;
                Debug.LogWarning(
                    $"[BoingOMatic] Disabling '{name}' — world trigger radius {worldRadius:0.0}m is not playable.");
                enabled = false;
                foreach (var col in GetComponents<Collider>())
                {
                    col.enabled = false;
                }
                return;
            }

            foreach (var trigger in GetComponents<Collider>())
            {
                KinematicTriggerBody.EnsureFor(trigger);
            }

            CreateLaunchBeaconRing();
        }

        private void OnDisable()
        {
            if (_directionPreview != null) _directionPreview.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_directionPreview != null) Destroy(_directionPreview);
            if (_directionChevronMesh != null) Destroy(_directionChevronMesh);
            if (_beaconRingMesh != null) Destroy(_beaconRingMesh);
            if (_beaconRingMaterial != null) Destroy(_beaconRingMaterial);
        }

        private void Update()
        {
            if (_beaconRing == null)
            {
                return;
            }

            var pulse = 1f + Mathf.Sin(Time.time * 4.2f) * 0.08f;
            _beaconRing.localScale = Vector3.one * pulse;
            _beaconRing.Rotate(0f, 55f * Time.deltaTime, 0f, Space.Self);
            UpdateDirectionPreview();
        }

        // Show the authored launch direction on nearby walkable ground before
        // committing to a launch. The player can still steer in the air.
        private void UpdateDirectionPreview()
        {
            if (_previewMotor == null && Time.unscaledTime >= _nextPreviewPlayerSearch)
            {
                _nextPreviewPlayerSearch = Time.unscaledTime + 1f;
                _previewMotor = FindAnyObjectByType<SplatMotor>();
            }

            if (_previewMotor == null
                || (_previewMotor.transform.position - transform.position).sqrMagnitude > 36f)
            {
                if (_directionPreview != null) _directionPreview.SetActive(false);
                return;
            }

            var direction = transform.TransformDirection(launchDirection.normalized);
            direction = ApplyBossRelayLaunchAssist(_previewMotor.transform.position, direction);
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0225f)
            {
                if (_directionPreview != null) _directionPreview.SetActive(false);
                return;
            }

            direction.Normalize();
            if (_directionPreview == null) CreateDirectionPreview();
            if (_directionPreview == null) return;
            _directionPreview.SetActive(true);
            UpdateLandingPreview(direction);

            for (var i = 0; i < _directionChevrons.Length; i++)
            {
                var chevron = _directionChevrons[i];
                var sample = transform.position + direction * (1.3f + i * 0.72f);
                var count = Physics.RaycastNonAlloc(sample + Vector3.up * 2f, Vector3.down,
                    _previewGroundHits, 5f, _previewMotor.GroundSupportMask, QueryTriggerInteraction.Ignore);
                var nearest = float.PositiveInfinity;
                var ground = default(RaycastHit);
                for (var hitIndex = 0; hitIndex < count; hitIndex++)
                {
                    var hit = _previewGroundHits[hitIndex];
                    if (hit.collider == null || hit.collider.transform.IsChildOf(transform)
                        || hit.collider.transform.IsChildOf(_previewMotor.transform)
                        || hit.normal.y < 0.65f || hit.distance >= nearest) continue;
                    nearest = hit.distance;
                    ground = hit;
                }

                var supported = !float.IsPositiveInfinity(nearest);
                chevron.gameObject.SetActive(supported);
                if (!supported) continue;
                var tangent = Vector3.ProjectOnPlane(direction, ground.normal).normalized;
                chevron.SetPositionAndRotation(ground.point + ground.normal * 0.035f,
                    Quaternion.LookRotation(tangent, ground.normal));
                var pulse = 0.9f + 0.1f * Mathf.Sin(Time.time * 5f - i * 0.9f);
                chevron.localScale = Vector3.one * pulse;
            }
        }

        // Approximate a level-ground landing from the same launch velocity used
        // by TryLaunch. Only show a marker where a nearby walkable surface exists.
        // Air steering and variable gravity can change the actual landing.
        private void UpdateLandingPreview(Vector3 planarDirection)
        {
            if (_landingPreview == null && _directionPreview != null && _beaconRingMaterial != null)
            {
                var marker = new GameObject("~BoingEstimatedLanding");
                marker.transform.SetParent(_directionPreview.transform, false);
                _landingPreview = marker.AddComponent<LineRenderer>();
                _landingPreview.useWorldSpace = true;
                _landingPreview.loop = true;
                _landingPreview.positionCount = 32;
                _landingPreview.widthMultiplier = 0.055f;
                _landingPreview.sharedMaterial = _beaconRingMaterial;
                _landingPreview.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _landingPreview.receiveShadows = false;
            }
            if (_landingPreview == null) return;
            if (Time.unscaledTime < _nextLandingPreview) return;
            _nextLandingPreview = Time.unscaledTime + 0.1f;

            var velocity = ApplyBossRelayLaunchAssist(_previewMotor.transform.position,
                transform.TransformDirection(launchDirection.normalized)) * launchSpeed;
            // Estimate only the descending intersection near pad height.
            const float approximateGravity = 46f;
            var flight = 2f * velocity.y / approximateGravity;
            var landing = transform.position + new Vector3(velocity.x, 0f, velocity.z) * flight;
            var planarDistance = Vector3.ProjectOnPlane(landing - transform.position, Vector3.up).magnitude;
            if (flight <= 0.1f || planarDistance < 3.2f || planarDistance > 16f)
            {
                _landingPreview.enabled = false;
                return;
            }

            var count = Physics.RaycastNonAlloc(landing + Vector3.up * 1.5f, Vector3.down,
                _previewGroundHits, 3f, _previewMotor.GroundSupportMask, QueryTriggerInteraction.Ignore);
            var nearest = float.PositiveInfinity;
            var ground = default(RaycastHit);
            for (var i = 0; i < count; i++)
            {
                var hit = _previewGroundHits[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform)
                    || hit.collider.transform.IsChildOf(_previewMotor.transform)
                    || hit.normal.y < 0.75f || hit.distance >= nearest) continue;
                nearest = hit.distance;
                ground = hit;
            }
            _landingPreview.enabled = !float.IsPositiveInfinity(nearest);
            if (!_landingPreview.enabled) return;

            var forward = Vector3.ProjectOnPlane(planarDirection, ground.normal).normalized;
            var side = Vector3.Cross(ground.normal, forward).normalized;
            for (var i = 0; i < 32; i++)
            {
                var angle = i * Mathf.PI * 2f / 32f;
                _landingPreview.SetPosition(i, ground.point + ground.normal * 0.05f
                    + side * (Mathf.Cos(angle) * 0.55f) + forward * (Mathf.Sin(angle) * 0.75f));
            }
        }

        private void CreateDirectionPreview()
        {
            if (_beaconRingMaterial == null) return;
            _directionPreview = new GameObject("~BoingLaunchDirection");
            // World-space placement keeps the markers at a consistent size
            // under differently scaled authored pads.
            _directionPreview.transform.SetParent(null, true);
            _directionChevronMesh = new Mesh { name = "~BoingDirectionChevron" };
            _directionChevronMesh.vertices = new[]
            {
                new Vector3(-0.32f, 0f, -0.18f), new Vector3(0f, 0f, 0.17f),
                new Vector3(0f, 0f, 0.04f), new Vector3(-0.32f, 0f, -0.31f),
                new Vector3(0f, 0f, 0.17f), new Vector3(0.32f, 0f, -0.18f),
                new Vector3(0.32f, 0f, -0.31f), new Vector3(0f, 0f, 0.04f)
            };
            _directionChevronMesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
            _directionChevronMesh.RecalculateNormals();
            _directionChevronMesh.RecalculateBounds();
            for (var i = 0; i < _directionChevrons.Length; i++)
            {
                var marker = new GameObject("Chevron_" + i);
                marker.transform.SetParent(_directionPreview.transform, false);
                marker.AddComponent<MeshFilter>().sharedMesh = _directionChevronMesh;
                var renderer = marker.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _beaconRingMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                _directionChevrons[i] = marker.transform;
            }
        }

        private void CreateLaunchBeaconRing()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return;

            var ringObj = new GameObject("~BoingLaunchRing");
            ringObj.transform.SetParent(transform, false);
            ringObj.transform.localPosition = Vector3.up * 0.14f;
            var lossy = transform.lossyScale;
            var invScale = 1f / Mathf.Max(0.15f, (Mathf.Abs(lossy.x) + Mathf.Abs(lossy.z)) * 0.5f);
            _beaconRingMesh = OrganicMeshFactory.Torus(0.92f * invScale, 0.045f * invScale, 28, 10);
            ringObj.AddComponent<MeshFilter>().sharedMesh = _beaconRingMesh;
            var renderer = ringObj.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _beaconRingMaterial = new Material(shader) { name = "~BoingLaunchRingMat" };
            var col = new Color(0.25f, 0.92f, 1f, 0.85f);
            if (_beaconRingMaterial.HasProperty("_BaseColor")) _beaconRingMaterial.SetColor("_BaseColor", col);
            else _beaconRingMaterial.color = col;
            if (_beaconRingMaterial.HasProperty("_EmissionColor"))
            {
                _beaconRingMaterial.EnableKeyword("_EMISSION");
                _beaconRingMaterial.SetColor("_EmissionColor", new Color(0.2f, 0.85f, 1f) * 1.4f);
            }
            renderer.sharedMaterial = _beaconRingMaterial;
            _beaconRing = ringObj.transform;
        }

        private bool TryGetInsaneWorldTriggerRadius(out float worldRadius)
        {
            worldRadius = 0f;
            var sphere = GetComponent<SphereCollider>();
            if (sphere == null || !sphere.enabled)
            {
                return false;
            }

            var lossy = transform.lossyScale;
            var avg = (Mathf.Abs(lossy.x) + Mathf.Abs(lossy.y) + Mathf.Abs(lossy.z)) / 3f;
            worldRadius = sphere.radius * avg;
            return worldRadius > 8f;
        }

        /// <summary>Flavor from BuildSite recipe variants (turbo / standard / etc).</summary>
        public void ApplyRecipeFlavor(BuildRecipe recipe)
        {
            if (recipe == null)
            {
                return;
            }

            if (visualRoot == null)
            {
                visualRoot = transform;
            }

            if (recipe.launchSpeedOverride > 0f)
            {
                launchSpeed = recipe.launchSpeedOverride;
            }

            if (recipe.launchDirectionOverride.sqrMagnitude > 0.0001f)
            {
                launchDirection = recipe.launchDirectionOverride.normalized;
            }

            if (!string.IsNullOrWhiteSpace(recipe.inventionId))
            {
                inventionId = recipe.inventionId;
            }

            if (!string.IsNullOrWhiteSpace(recipe.launchToast))
            {
                launchToast = recipe.launchToast;
            }

            if (visualRoot != null && recipe.accentTint != Color.white)
            {
                foreach (var r in visualRoot.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || r.sharedMaterial == null)
                    {
                        continue;
                    }

                    // Instance material so we don't tint every Boing in the project.
                    var mat = r.material;
                    if (mat.HasProperty("_BaseColor"))
                    {
                        mat.SetColor("_BaseColor", recipe.accentTint);
                    }
                    else if (mat.HasProperty("_Color"))
                    {
                        mat.color = recipe.accentTint;
                    }
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!requiresInteraction)
            {
                TryLaunch(other, requireGrounded: false);
            }
        }

        private void OnTriggerStay(Collider other)
        {
            // Safe grounded-only stay fallback so standing on a newly unlocked pad
            // or landing back on a pad after cooldown launches reliably without
            // ever re-firing mid-air or on oversized legacy triggers.
            if (!requiresInteraction && !_hasInsaneRadius && Time.time >= _nextReadyTime)
            {
                TryLaunch(other, requireGrounded: true);
            }
        }

        protected override void HandleInteract(GameObject interactor)
        {
            if (!requiresInteraction || interactor == null)
            {
                return;
            }

            TryLaunch(interactor.GetComponentInParent<SplatMotor>(), requireGrounded: true);
        }

        private void TryLaunch(Collider other, bool requireGrounded)
        {
            if (other == null)
            {
                return;
            }

            TryLaunch(other.GetComponentInParent<SplatMotor>(), requireGrounded);
        }

        private void TryLaunch(SplatMotor motor, bool requireGrounded)
        {
            if (Time.time < _nextReadyTime)
            {
                return;
            }

            if (motor == null)
            {
                return;
            }

            if (requireGrounded && !motor.IsGrounded)
            {
                return;
            }

            var direction = transform.TransformDirection(launchDirection.normalized);
            direction = ApplyBossRelayLaunchAssist(motor.transform.position, direction);
            var meshAnimator = SplatMeshyAnimatorDriver.FindForPlayer(motor.transform);
            if (meshAnimator != null)
            {
                // Select the invention action before ApplyCraftedLaunch raises
                // SplatMotor.Jumped synchronously; the driver can then suppress
                // the competing generic Jump trigger for this exact launch.
                meshAnimator.TriggerUseInvention();
            }
            motor.ApplyCraftedLaunch(direction * launchSpeed, unsteeredPlanarCarrySeconds);
            GameEvents.RaiseInventionUsed(inventionId);
            _nextReadyTime = Time.time + cooldown;
            launched?.Invoke();
            TempSfxPlayer.PlayBoing();
            TempCraftSparkBurst.Spawn(transform.position + Vector3.up * 0.45f, 10, 0.45f);
            var cam = FindAnyObjectByType<PlatformingCameraRig>();
            if (cam != null)
            {
                cam.Punch(0.18f);
            }

            // First launch teaches; later launches stay visual so the streak owns the wow.
            if (toastOnLaunch && !_taughtOnce && !string.IsNullOrEmpty(launchToast))
            {
                GameplayFeedback.Toast(launchToast);
                _taughtOnce = true;
            }

            StopAllCoroutines();
            StartCoroutine(PunchRoutine());
        }

        private Vector3 ApplyBossRelayLaunchAssist(Vector3 playerPos, Vector3 baseDirection)
        {
            if (_launchRelay == null && Time.unscaledTime >= _nextRelaySearch)
            {
                _nextRelaySearch = Time.unscaledTime + 1f;
                _launchRelay = FindAnyObjectByType<BossWeakPoint>(FindObjectsInactive.Include);
            }

            var weakPoint = _launchRelay;
            if (weakPoint == null || !weakPoint.gameObject.activeInHierarchy || !weakPoint.IsExposed)
            {
                return baseDirection;
            }

            var toRelay = weakPoint.transform.position - playerPos;
            var dist = toRelay.magnitude;
            if (dist < 1.5f || dist > 16f)
            {
                return baseDirection;
            }

            var basePlanar = new Vector3(baseDirection.x, 0f, baseDirection.z);
            var relayPlanar = new Vector3(toRelay.x, 0f, toRelay.z);
            if (basePlanar.sqrMagnitude < 0.04f || relayPlanar.sqrMagnitude < 0.04f)
            {
                return baseDirection;
            }

            // Only gently assist when the pad is already aimed generally toward the relay.
            var alignment = Vector3.Dot(basePlanar.normalized, relayPlanar.normalized);
            if (alignment < 0.55f)
            {
                return baseDirection;
            }

            var blendedPlanar = Vector3.Slerp(basePlanar.normalized, relayPlanar.normalized, 0.35f) * basePlanar.magnitude;
            return new Vector3(blendedPlanar.x, baseDirection.y, blendedPlanar.z).normalized;
        }

        private IEnumerator PunchRoutine()
        {
            var elapsed = 0f;
            const float down = 0.08f;
            const float up = 0.18f;
            while (elapsed < down)
            {
                elapsed += Time.deltaTime;
                var t = elapsed / down;
                visualRoot.localScale = Vector3.Lerp(_visualRestScale, Vector3.Scale(_visualRestScale, new Vector3(1.25f, 0.55f, 1.25f)), t);
                yield return null;
            }

            elapsed = 0f;
            while (elapsed < up)
            {
                elapsed += Time.deltaTime;
                var t = elapsed / up;
                visualRoot.localScale = Vector3.Lerp(
                    Vector3.Scale(_visualRestScale, new Vector3(1.25f, 0.55f, 1.25f)),
                    Vector3.Scale(_visualRestScale, new Vector3(0.9f, 1.35f, 0.9f)),
                    t);
                yield return null;
            }

            elapsed = 0f;
            while (elapsed < 0.2f)
            {
                elapsed += Time.deltaTime;
                visualRoot.localScale = Vector3.Lerp(visualRoot.localScale, _visualRestScale, elapsed / 0.2f);
                yield return null;
            }

            visualRoot.localScale = _visualRestScale;
        }
    }
}
