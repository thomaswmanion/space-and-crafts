using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using SpaceAndCrafts.VFX;
using UnityEngine;
using UnityEngine.Events;

namespace SpaceAndCrafts.AI
{
    /// <summary>
    /// Exposed relay hitbox. Ordinary airborne contact is accepted; crafted launches
    /// provide extra height and timing margin. Raises the hit event for the boss.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class BossWeakPoint : MonoBehaviour
    {
        [SerializeField] private UnityEvent hit;
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private float pulseSpeed = 8f;
        [SerializeField] private float pulseScale = 0.18f;
        [SerializeField, Min(1f)] private float exposedVisualScale = 2f;
        [SerializeField, Min(1f)] private float exposedColliderScale = 1.9f;
        [SerializeField, Min(1f)] private float maxExposedVisualScale = 1.3f;
        [SerializeField, Range(0f, 1f)] private float exposedEmissionMultiplier = 0.35f;

        public bool IsExposed { get; private set; }

        private float _exposureStarted = -1f;
        private float _exposureDuration;

        private Vector3 _restScale = Vector3.one;
        private SphereCollider _sphereCollider;
        private float _restColliderRadius;
        private float _restColliderWorldScale = 1f;
        private bool _visualScaleAffectsCollider;
        private Vector3 _restLocalPosition;
        private bool _hasRestPosition;
        private Transform _exposureFacing;
        private readonly RaycastHit[] _relayGroundHits = new RaycastHit[16];
        private Collider _bodyBlocker;
        private LineRenderer _relayLink;
        private Material _relayLinkMaterial;
        private Renderer[] _visualRenderers;
        private MaterialPropertyBlock[] _restPropertyBlocks;
        private MaterialPropertyBlock _propertyBlock;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            EnsureRestPosition();
            // Unity objects such as MaterialPropertyBlock must be constructed
            // after MonoBehaviour deserialization, not in an instance initializer.
            _propertyBlock = new MaterialPropertyBlock();

            var contact = GetComponent<Collider>();
            if (contact != null)
            {
                contact.isTrigger = true;
                KinematicTriggerBody.EnsureFor(contact);
            }

            if (visualRoot != null)
            {
                _restScale = visualRoot.transform.localScale;
                _visualRenderers = visualRoot.GetComponentsInChildren<Renderer>(true);
                _restPropertyBlocks = new MaterialPropertyBlock[_visualRenderers.Length];
                for (var i = 0; i < _visualRenderers.Length; i++)
                {
                    _restPropertyBlocks[i] = new MaterialPropertyBlock();
                    _visualRenderers[i].GetPropertyBlock(_restPropertyBlocks[i]);
                }
            }

            _sphereCollider = GetComponent<SphereCollider>();
            if (_sphereCollider != null)
            {
                _restColliderRadius = _sphereCollider.radius;
                _restColliderWorldScale = MaxAbsComponent(transform.lossyScale);
                _visualScaleAffectsCollider = visualRoot != null
                    && (visualRoot.transform == transform || transform.IsChildOf(visualRoot.transform));
            }

            SetExposed(false);
        }

        private void Update()
        {
            if (!IsExposed)
            {
                return;
            }
            UpdateExposedPosition();
            if (visualRoot == null) return;

            // A steady opening pulse accelerates near closure. The link also
            // shifts toward amber, giving the player a second timing cue.
            var elapsed = _exposureStarted >= 0f ? Time.time - _exposureStarted : Time.time;
            var remaining = _exposureDuration > 0f ? Mathf.Clamp01(1f - elapsed / _exposureDuration) : 1f;
            var urgency = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(remaining / .3f));
            var pulse = 1f + Mathf.Sin(elapsed * pulseSpeed * (1f + 1.4f * urgency))
                * pulseScale * (1f + .35f * urgency);
            if (_relayLink != null)
            {
                _relayLink.startColor = Color.Lerp(new Color(.12f, .65f, .85f, 1f), new Color(1f, .48f, .12f, 1f), urgency);
                _relayLink.endColor = Color.Lerp(new Color(.55f, 1f, 1f, 1f), new Color(1f, .85f, .35f, 1f), urgency);
            }
            visualRoot.transform.localScale = _restScale * EffectiveVisualScale * pulse;
            if (_visualScaleAffectsCollider)
            {
                // Some scenes place the renderer and trigger on the same object.
                // Keep the decorative pulse from making the strike target grow
                // and shrink with the mesh.
                RefreshColliderRadius(Mathf.Max(1f, exposedColliderScale));
            }
        }

        /// <summary>Open the relay for a known window so its pulse can signal closure.</summary>
        public void OpenTimedExposure(float duration)
        {
            _exposureStarted = Time.time;
            _exposureDuration = Mathf.Max(.01f, duration);
            SetExposed(true);
        }

        public void SetExposed(bool exposed)
        {
            EnsureRestPosition();
            IsExposed = exposed;
            if (!exposed) { _exposureStarted = -1f; _exposureDuration = 0f; }
            if (exposed) UpdateExposedPosition();
            else
            {
                transform.localPosition = _restLocalPosition;
                if (_relayLink != null) _relayLink.enabled = false;
            }
            var colliderScale = exposed ? Mathf.Max(1f, exposedColliderScale) : 1f;
            if (visualRoot != null)
            {
                visualRoot.SetActive(exposed);
                for (var i = 0; i < _visualRenderers.Length; i++)
                {
                    // The Arrival scene keeps the relay renderer disabled while
                    // dormant. Activating its GameObject alone leaves the hit
                    // target invisible during the promised punish window.
                    var renderer = _visualRenderers[i];
                    if (renderer != null)
                    {
                        renderer.enabled = exposed;
                        ApplyExposureEmission(renderer, i, exposed);
                    }
                }

                visualRoot.transform.localScale = _restScale * (exposed ? EffectiveVisualScale : 1f);
            }

            RefreshColliderRadius(colliderScale);

            var col = GetComponent<Collider>();
            if (col != null)
            {
                col.enabled = exposed;
            }
        }

        /// <summary>Extend the Arrival relay past the solid chassis during its opening.</summary>
        public void ConfigureReachableExposure(Transform facing, Collider blocker)
        {
            if (facing == null || blocker == null || blocker.isTrigger) return;
            EnsureRestPosition();
            _exposureFacing = facing;
            _bodyBlocker = blocker;
            if (_relayLink != null) return;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            var link = new GameObject("ART_RattleRelayExtension");
            link.transform.SetParent(facing, false);
            _relayLink = link.AddComponent<LineRenderer>();
            _relayLinkMaterial = new Material(shader) { name = "Rattle relay extension" };
            _relayLink.sharedMaterial = _relayLinkMaterial;
            _relayLink.useWorldSpace = true;
            _relayLink.positionCount = 3;
            _relayLink.startWidth = .075f;
            _relayLink.endWidth = .12f;
            _relayLink.startColor = new Color(.12f, .65f, .85f, 1f);
            _relayLink.endColor = new Color(.55f, 1f, 1f, 1f);
            _relayLink.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _relayLink.receiveShadows = false;
            _relayLink.enabled = false;
        }

        private void EnsureRestPosition()
        {
            if (_hasRestPosition) return;
            _restLocalPosition = transform.localPosition;
            _hasRestPosition = true;
        }

        private void UpdateExposedPosition()
        {
            if (_exposureFacing == null || _bodyBlocker == null) return;
            // Recompute from the authored chest anchor, never from the previously
            // extended position. This also follows the animated parent transform.
            Vector3 anchor = transform.parent != null
                ? transform.parent.TransformPoint(_restLocalPosition) : _restLocalPosition;
            Vector3 forward = Vector3.ProjectOnPlane(_exposureFacing.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .01f) return;
            Vector3 surface = _bodyBlocker.ClosestPoint(_bodyBlocker.bounds.center + forward * 100f);
            float extension = Mathf.Max(0f, Vector3.Dot(surface - anchor, forward) + .8f);
            Vector3 target = anchor + forward * extension;
            // Keep the strike at jump height above the actual approach surface.
            // The chest anchor can sit high on the commissioned chassis, and
            // terrain height varies around the courtyard.
            var groundOrigin = target + Vector3.up * 5f;
            var count = Physics.RaycastNonAlloc(groundOrigin, Vector3.down, _relayGroundHits,
                12f, 1 << 0, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = _relayGroundHits[i];
                if (hit.collider == null || hit.collider == _bodyBlocker
                    || hit.collider.transform.IsChildOf(_exposureFacing)
                    || hit.collider.GetComponentInParent<SplatMotor>() != null
                    || hit.normal.y < .65f || hit.distance >= nearest) continue;
                nearest = hit.distance;
                target.y = hit.point.y + 1.25f;
            }

            transform.position = target;
            if (_relayLink == null) return;
            _relayLink.SetPosition(0, anchor);
            _relayLink.SetPosition(1, Vector3.Lerp(anchor, target, .55f) + Vector3.up * .06f);
            _relayLink.SetPosition(2, target);
            _relayLink.enabled = extension > .05f;
        }

        private void OnDestroy()
        {
            if (_relayLinkMaterial != null) Destroy(_relayLinkMaterial);
            if (_relayLink != null) Destroy(_relayLink.gameObject);
        }

        private float EffectiveVisualScale => Mathf.Min(
            Mathf.Max(1f, exposedVisualScale),
            Mathf.Max(1f, maxExposedVisualScale));

        private void RefreshColliderRadius(float worldScaleMultiplier)
        {
            if (_sphereCollider == null || _restColliderRadius <= 0f)
                return;

            var currentWorldScale = MaxAbsComponent(transform.lossyScale);
            if (currentWorldScale <= 0.0001f)
                return;

            // SphereCollider.radius is local-space. Preserve the authored
            // world-space strike radius, then apply only the configured hitbox
            // multiplier. Do not multiply by exposedVisualScale as well: visual
            // sizing and strike sizing are independent knobs.
            var desiredWorldRadius = _restColliderRadius * _restColliderWorldScale
                * Mathf.Max(1f, worldScaleMultiplier);
            _sphereCollider.radius = desiredWorldRadius / currentWorldScale;
        }

        private static float MaxAbsComponent(Vector3 value)
        {
            return Mathf.Max(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
        }

        private void ApplyExposureEmission(Renderer renderer, int rendererIndex, bool exposed)
        {
            // Sentinel/scene shutdown can disable this component while a visual
            // child is being torn down. A missing renderer cache must not prevent
            // the boss from resetting its collider and phase state.
            if (renderer == null || _propertyBlock == null || _restPropertyBlocks == null
                || rendererIndex < 0 || rendererIndex >= _restPropertyBlocks.Length)
            {
                return;
            }

            var restPropertyBlock = _restPropertyBlocks[rendererIndex];
            if (restPropertyBlock == null)
            {
                return;
            }

            // Start from the authored block each time so repeated exposure windows
            // never compound the dimming. Only this relay renderer is affected;
            // shared boss/guard materials remain untouched.
            renderer.SetPropertyBlock(restPropertyBlock);
            if (!exposed)
                return;

            renderer.GetPropertyBlock(_propertyBlock);
            var materials = renderer.sharedMaterials;
            for (var i = 0; i < materials.Length; i++)
            {
                var material = materials[i];
                if (material == null || !material.HasProperty(EmissionColorId))
                    continue;

                var authoredEmission = _propertyBlock.HasColor(EmissionColorId)
                    ? _propertyBlock.GetColor(EmissionColorId)
                    : material.GetColor(EmissionColorId);
                // Keep the relay's cyan surface doing most of the visual work.
                // The scene override is intentionally capped here because the
                // authored HDR emission still blooms white at 0.35 in the exposed
                // window, washing out the relay's color identity.
                var readableEmissionMultiplier = Mathf.Min(exposedEmissionMultiplier, 0.2f);
                _propertyBlock.SetColor(EmissionColorId, authoredEmission * readableEmissionMultiplier);
                break;
            }

            renderer.SetPropertyBlock(_propertyBlock);
        }

        private void OnTriggerEnter(Collider other)
        {
            TryAcceptStomp(other);
        }

        private void OnTriggerStay(Collider other)
        {
            // If Splat enters the relay volume while rising, stay callbacks let
            // the same jump connect once he turns into a real descending stomp.
            TryAcceptStomp(other);
        }

        private void TryAcceptStomp(Collider other)
        {
            if (!IsExposed)
            {
                return;
            }

            var motor = other.GetComponentInParent<SplatMotor>();
            if (motor == null)
            {
                return;
            }

            // Keep the encounter playable from the land route: a descending
            // jump-stomp can hit the exposed relay. The crafted Boing shortcut
            // remains useful for reaching the weak point with extra height and
            // timing margin. Rising contacts do not consume the opening.
            var descending = !motor.IsGrounded && motor.VerticalVelocity < -0.1f;
            if (!descending && !motor.IsGroundPounding)
            {
                return;
            }

            // Close before invoking listeners so a reentrant contact cannot
            // register the same opening twice.
            SetExposed(false);
            motor.ApplyStompBounce(2.6f, false);
            hit?.Invoke();
        }
    }
}
