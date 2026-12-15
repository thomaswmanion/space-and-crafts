using System.Collections.Generic;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Core;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>
    /// World pickup with reliable CharacterController near-miss assist and playful Mario-style
    /// magnetism for materials while preserving deliberate focus/interact distance for components.
    /// </summary>
    public sealed class CollectiblePickup : Interactable
    {
        [SerializeField] private CollectibleDefinition definition;
        [SerializeField] private bool collectOnTriggerEnter = true;
        [SerializeField] private bool disableAfterCollect = true;
        [SerializeField] private bool requireTriggerContact;
        [SerializeField] [Range(0f, 2f)] private float proximityAssistRadius = 1.15f;
        [SerializeField] [Range(0f, 4f)] private float materialMagnetRadius = 2.1f;
        [SerializeField] [Range(4f, 20f)] private float magnetPullSpeed = 11f;

        private static Player.SplatMotor _cachedMotor;
        private static CharacterController _cachedController;

        private SphereCollider _proximityAssistSensor;
        private PickupMotion _pickupMotion;
        private bool _magnetPulling;
        private float _magnetSpeed;
        private readonly HashSet<Collider> _playerContactColliders = new();
        private readonly Collider[] _assistOverlaps = new Collider[16];
        public int LastAssistOverlapCountForDiagnostics { get; private set; }
        public float AssistRadiusWorldForDiagnostics => _proximityAssistSensor == null
            ? 0f
            : _proximityAssistSensor.radius * Mathf.Max(
                Mathf.Abs(_proximityAssistSensor.transform.lossyScale.x),
                Mathf.Abs(_proximityAssistSensor.transform.lossyScale.y),
                Mathf.Abs(_proximityAssistSensor.transform.lossyScale.z));

        public CollectibleDefinition Definition => definition;
        public SphereCollider ProximityAssistSensor => _proximityAssistSensor;
        public override bool CanInteract => base.CanInteract
            && (!requireTriggerContact || _playerContactColliders.Count > 0);

        private void Awake()
        {
            _pickupMotion = GetComponent<PickupMotion>();
            if (!collectOnTriggerEnter || proximityAssistRadius <= 0f)
            {
                return;
            }

            // A slightly wider hidden trigger eases near-misses without changing the
            // authored item's visible or physical collider. Pickup stars complete the
            // small gap to Splat's visible maker pack.
            _proximityAssistSensor = gameObject.AddComponent<SphereCollider>();
            _proximityAssistSensor.isTrigger = true;
            _proximityAssistSensor.radius = proximityAssistRadius / MaximumAbsoluteScale(_proximityAssistSensor.transform.lossyScale);
        }

        protected override void HandleInteract(GameObject interactor)
        {
            TryCollect(interactor);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponentInParent<Player.SplatMotor>() == null)
            {
                return;
            }

            _playerContactColliders.Add(other);
            if (collectOnTriggerEnter)
            {
                TryCollect(other.gameObject);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.GetComponentInParent<Player.SplatMotor>() == null)
            {
                return;
            }

            _playerContactColliders.Remove(other);
        }

        private void OnDisable()
        {
            _playerContactColliders.Clear();
        }

        private void Update()
        {
            if (!CanInteract)
            {
                return;
            }

            var motor = ResolvePlayerMotor(out var controller);
            if (motor == null)
            {
                return;
            }

            var pickupCenter = _proximityAssistSensor != null
                ? _proximityAssistSensor.transform.TransformPoint(_proximityAssistSensor.center)
                : transform.position;
            var playerTarget = motor.transform.position + Vector3.up * 0.65f;
            var closestOnPlayer = controller != null && controller.enabled
                ? controller.ClosestPoint(pickupCenter)
                : playerTarget;
            var surfaceDist = Vector3.Distance(pickupCenter, closestOnPlayer);
            var planarDelta = new Vector2(pickupCenter.x - motor.transform.position.x,
                pickupCenter.z - motor.transform.position.z);
            var planarDist = planarDelta.magnitude;
            var verticalGap = Mathf.Abs(pickupCenter.y - playerTarget.y);

            // Perk up and spin faster as Splat approaches so collectibles feel alive.
            if (_pickupMotion != null)
            {
                var excitement = 1f - Mathf.InverseLerp(0.8f, 3.2f, planarDist);
                if (excitement > 0.01f)
                {
                    _pickupMotion.SetExcitement(excitement);
                }
            }

            // Materials (e.g. Rainbow Goo) glide joyfully into Splat's maker pack from
            // a slightly wider radius; key craft Components preserve their 1.6m E-interact
            // focus window and only auto-collect inside proximityAssistRadius.
            var isMaterial = definition != null && definition.Category == CollectibleCategory.Material;
            if (collectOnTriggerEnter && isMaterial && materialMagnetRadius > proximityAssistRadius)
            {
                if (_magnetPulling || (planarDist <= materialMagnetRadius && verticalGap <= 1.6f))
                {
                    _magnetPulling = true;
                    _pickupMotion?.SetMagnetControlled(true);
                    _magnetSpeed = Mathf.MoveTowards(_magnetSpeed, magnetPullSpeed, Time.deltaTime * 28f);
                    transform.position = Vector3.MoveTowards(
                        transform.position, playerTarget, Mathf.Max(4.5f, _magnetSpeed) * Time.deltaTime);
                    if (Vector3.Distance(transform.position, playerTarget) <= 0.65f)
                    {
                        LastAssistOverlapCountForDiagnostics = 1;
                        TryCollect(motor.gameObject);
                        return;
                    }
                }
            }

            // Keep the near-miss assist reliable for CharacterController players without
            // relying on a fixed-size OverlapSphere buffer that dense props can saturate.
            if (!collectOnTriggerEnter || _proximityAssistSensor == null)
            {
                return;
            }

            var scale = _proximityAssistSensor.transform.lossyScale;
            var maxScale = MaximumAbsoluteScale(scale);
            _proximityAssistSensor.radius = proximityAssistRadius / maxScale;
            var assistRadius = _proximityAssistSensor.radius * maxScale;

            var withinAssist = surfaceDist <= assistRadius
                || (planarDist <= assistRadius && verticalGap <= 1.35f);
            if (withinAssist)
            {
                LastAssistOverlapCountForDiagnostics = 1;
                TryCollect(motor.gameObject);
                return;
            }

            var count = Physics.OverlapSphereNonAlloc(pickupCenter, assistRadius, _assistOverlaps,
                1 << motor.gameObject.layer, QueryTriggerInteraction.Ignore);
            LastAssistOverlapCountForDiagnostics = count;
            for (var i = 0; i < count; i++)
            {
                var hit = _assistOverlaps[i];
                if (hit == null) continue;
                var hitMotor = hit.GetComponentInParent<Player.SplatMotor>();
                if (hitMotor == null) continue;
                TryCollect(hitMotor.gameObject);
                return;
            }
        }

        private static Player.SplatMotor ResolvePlayerMotor(out CharacterController controller)
        {
            if (_cachedMotor == null || !_cachedMotor.isActiveAndEnabled)
            {
                _cachedMotor = FindAnyObjectByType<Player.SplatMotor>();
                _cachedController = _cachedMotor != null
                    ? _cachedMotor.GetComponent<CharacterController>()
                    : null;
            }

            controller = _cachedController;
            return _cachedMotor;
        }

        private static float MaximumAbsoluteScale(Vector3 scale) => Mathf.Max(
            0.0001f, Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));

        private void TryCollect(GameObject interactor)
        {
            if (!CanInteract || definition == null)
            {
                return;
            }

            TempCraftSparkBurst.Spawn(transform.position, 10, 0.45f);
            var motor = interactor != null
                ? interactor.GetComponentInParent<Player.SplatMotor>()
                : ResolvePlayerMotor(out _);
            var meshyAnimator = motor != null
                ? Player.SplatMeshyAnimatorDriver.FindForPlayer(motor.transform)
                : null;
            if (meshyAnimator != null)
            {
                if (definition.Category == CollectibleCategory.Component)
                {
                    meshyAnimator.TriggerDiscovery();
                }
                else
                {
                    meshyAnimator.TriggerPickup();
                }
            }

            // Keep the pickup fly-in on the visible character even when the
            // promoted Meshy rig is active and the organic animator is disabled.
            if (meshyAnimator != null)
            {
                TempCraftSparkBurst.SpawnPickupArc(transform.position, meshyAnimator.transform);
            }
            else
            {
                motor?.GetComponent<Player.SplatSkeletonAnimator>()?.PlayPickupFlyIn(transform.position);
            }
            GameEvents.RaiseCollectibleAcquired(definition);

            if (disableAfterCollect)
            {
                SetCanInteract(false);
                gameObject.SetActive(false);
            }
        }
    }
}
