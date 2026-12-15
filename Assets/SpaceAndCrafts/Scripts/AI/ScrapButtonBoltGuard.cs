using System.Collections;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using SpaceAndCrafts.VFX;
using UnityEngine;

namespace SpaceAndCrafts.AI
{
    /// <summary>
    /// Small handmade tin automaton. It patrols a short stretch, plants its feet
    /// and raises its arms before a readable straight-line shove.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ScrapButtonBoltGuard : MonoBehaviour, IWaterReactiveCraft
    {
        public const float SupportMarginMeters = 0.35f;
        private const float MinimumLandingStompImpactSpeed = 2.5f;
        private const float LandingStompGraceSeconds = 0.15f;
        private const float StompTopCrossingToleranceMeters = 0.20f;
        private const float StompTopContactMarginMeters = 0.06f;
        [SerializeField, Min(0.5f)] private float patrolRadius = 1.8f;
        [SerializeField, Min(0.1f)] private float patrolSpeed = 0.8f;
        [SerializeField, Min(1f)] private float noticeRadius = 4.5f;
        [SerializeField, Min(0.2f)] private float telegraphSeconds = 0.68f;
        [SerializeField, Min(1f)] private float chargeSpeed = 3.2f;
        [SerializeField, Min(0.2f)] private float chargeSeconds = 0.62f;
        [SerializeField, Min(0.5f)] private float recoverySeconds = 1.25f;
        [SerializeField, Min(0f)] private float contactKnockback = 5.5f;

        private enum State { Patrol, Telegraph, Charge, Recover, Defeated }
        private State _state;
        private Vector3 _origin;
        private Vector3 _chargeDirection;
        private Transform _player;
        private float _stateUntil;
        private float _nextContact;
        private float _phase;
        private float _staggerUntil;
        private float _waterImmuneUntil;
        private bool _aggro;
        [SerializeField] private Transform _body, _armL, _armR, _legL, _legR, _eyeGlow;
        private MaterialPropertyBlock _propertyBlock;

        public bool IsWindingUpForDiagnostics => _state == State.Telegraph;
        public bool IsChargingForDiagnostics => _state == State.Charge;
        public bool IsWaterStaggeredForDiagnostics => Time.time < _staggerUntil;
        public bool IsDefeated => _state == State.Defeated;

        public void BindArt(Transform body, Transform armL, Transform armR,
            Transform legL, Transform legR, Transform eyeGlow)
        {
            _body = body; _armL = armL; _armR = armR;
            _legL = legL; _legR = legR; _eyeGlow = eyeGlow;
        }

        private void Awake()
        {
            _propertyBlock = new MaterialPropertyBlock();
            _origin = transform.position;
            _phase = Random.Range(0f, Mathf.PI * 2f);
            if (_body == null) _body = FindChild("Robot_BodyPivot");
            if (_armL == null) _armL = FindChild("Robot_Arm_L");
            if (_armR == null) _armR = FindChild("Robot_Arm_R");
            if (_legL == null) _legL = FindChild("Robot_Leg_L");
            if (_legR == null) _legR = FindChild("Robot_Leg_R");
            if (_eyeGlow == null) _eyeGlow = FindChild("Robot_EyeGlow");
            KinematicTriggerBody.EnsureFor(GetComponent<Collider>());
        }

        private Transform FindChild(string childName)
        {
            var all = GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < all.Length; i++) if (all[i].name == childName) return all[i];
            return null;
        }

        private void Update()
        {
            if (_state == State.Defeated) return;
            if (_player == null)
            {
                var motor = FindAnyObjectByType<SplatMotor>();
                if (motor != null) _player = motor.transform;
            }

            var staggered = Time.time < _staggerUntil;
            var playerInvisible = _player != null && SplatAbilityController.IsPlayerInvisible(_player);
            var seesPlayer = !staggered && !playerInvisible && _player != null
                && Flat(_player.position - transform.position).sqrMagnitude <= noticeRadius * noticeRadius;
            ReportAggro(seesPlayer || (!playerInvisible && (_state == State.Telegraph || _state == State.Charge)));
            if (staggered)
            {
                SetPose(0f, 0f, 0.18f);
                return;
            }

            switch (_state)
            {
                case State.Patrol:
                    Patrol();
                    if (seesPlayer)
                    {
                        _chargeDirection = Flat(_player.position - transform.position).normalized;
                        if (_chargeDirection.sqrMagnitude < 0.01f) _chargeDirection = transform.forward;
                        Face(_chargeDirection);
                        _state = State.Telegraph;
                        _stateUntil = Time.time + telegraphSeconds;
                        TempSfxPlayer.PlayWarn("Button-Bolt Guard shoves!", 1.1f, CraftEnemyAudioFamily.ButtonBoltGuard);
                    }
                    break;
                case State.Telegraph:
                    if (!seesPlayer)
                    {
                        _state = State.Recover;
                        _stateUntil = Time.time + recoverySeconds;
                        break;
                    }
                    Face(_chargeDirection);
                    SetPose(0f, 1f, 0.25f + 0.10f * Mathf.Sin(Time.time * 10f));
                    if (Time.time >= _stateUntil)
                    {
                        _state = State.Charge;
                        _stateUntil = Time.time + chargeSeconds;
                    }
                    break;
                case State.Charge:
                    if (playerInvisible)
                    {
                        _state = State.Recover;
                        _stateUntil = Time.time + recoverySeconds;
                        break;
                    }
                    var nextPosition = transform.position + _chargeDirection * (chargeSpeed * Time.deltaTime);
                    var fromOrigin = Flat(nextPosition - _origin);
                    var safeRadius = patrolRadius + SupportMarginMeters;
                    var reachedSafeEdge = fromOrigin.magnitude > safeRadius;
                    if (reachedSafeEdge)
                    {
                        nextPosition.x = _origin.x + fromOrigin.normalized.x * safeRadius;
                        nextPosition.z = _origin.z + fromOrigin.normalized.z * safeRadius;
                    }
                    transform.position = nextPosition;
                    SetPose(0f, 0.75f, 0.08f);
                    if (reachedSafeEdge || Time.time >= _stateUntil)
                    {
                        _state = State.Recover;
                        _stateUntil = Time.time + recoverySeconds;
                    }
                    break;
                case State.Recover:
                    SetPose(0f, 0f, 0.10f);
                    if (Time.time >= _stateUntil) _state = State.Patrol;
                    break;
            }
        }

        private void Patrol()
        {
            var offset = Flat(transform.position - _origin);
            if (offset.magnitude >= patrolRadius)
            {
                var inward = (_origin - transform.position);
                inward.y = 0f;
                Face(inward.normalized);
            }
            transform.position += transform.forward * (patrolSpeed * Time.deltaTime);
            var gait = Mathf.Sin(Time.time * 8f + _phase) * 18f;
            SetPose(gait, 0f, 0.04f + Mathf.Sin(Time.time * 3f + _phase) * 0.025f);
        }

        private void SetPose(float gait, float windup, float bob)
        {
            if (_body != null) _body.localPosition = new Vector3(0f, 0.88f + bob, 0f);
            if (_armL != null) _armL.localRotation = Quaternion.Euler(-12f - windup * 54f - gait, 0f, 18f + windup * 24f);
            if (_armR != null) _armR.localRotation = Quaternion.Euler(-12f - windup * 54f + gait, 0f, -18f - windup * 24f);
            if (_legL != null) _legL.localRotation = Quaternion.Euler(gait, 0f, 0f);
            if (_legR != null) _legR.localRotation = Quaternion.Euler(-gait, 0f, 0f);
            if (_eyeGlow != null)
            {
                var r = _eyeGlow.GetComponent<Renderer>();
                if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_EmissionColor"))
                {
                    // Keep pose updates safe when art binding/activation runs before
                    // Awake on pooled or editor-generated guards.
                    if (_propertyBlock == null) _propertyBlock = new MaterialPropertyBlock();
                    var staggered = Time.time < _staggerUntil;
                    var pulse = staggered ? 0.9f
                        : _state == State.Telegraph ? 0.25f + Mathf.PingPong(Time.time * 2.8f, 1f) : 0.05f;
                    var glowColor = staggered ? new Color(0.28f, 0.82f, 1f)
                        : _state == State.Telegraph ? new Color(1f, 0.37f, 0.08f)
                        : new Color(0.2f, 0.75f, 0.9f);
                    r.GetPropertyBlock(_propertyBlock);
                    _propertyBlock.SetColor(EmissionId, glowColor * pulse);
                    r.SetPropertyBlock(_propertyBlock);
                }
            }
        }

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private void Face(Vector3 direction)
        {
            if (direction.sqrMagnitude < 0.001f) return;
            var target = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-9f * Time.deltaTime));
        }

        private void OnTriggerEnter(Collider other) => HandleContact(other);
        private void OnTriggerStay(Collider other) => HandleContact(other);

        private void HandleContact(Collider other)
        {
            if (_state == State.Defeated) return;
            var motor = other.GetComponentInParent<SplatMotor>();
            if (motor == null || motor.IsStompBounceProtected) return;
            var descending = !motor.IsGrounded && motor.VerticalVelocity < -0.1f
                && IsDescendingAcrossStompTop(other);
            var landedOnTop = IsRecentLandingAcrossStompTop(motor);
            var groundPounding = motor.IsGroundPounding;
            if (descending || landedOnTop || groundPounding)
            {
                var landingStomp = landedOnTop && !descending && !groundPounding;
                var consumed = landingStomp
                    ? motor.TryConsumeLandingStompContact()
                    : motor.TryConsumeAirborneStompContact();
                if (!consumed) return;
                Defeat();
                motor.ApplyStompBounce(2.4f, true);
                return;
            }
            // Contact can be delivered by PhysX before Update observes a newly activated
            // cloak. Cancel the attack here as well so same-frame trigger ordering cannot
            // turn a successful stealth activation into a charge hit. Stomp counters above
            // remain valid while invisible.
            if (SplatAbilityController.IsPlayerInvisible(motor.transform))
            {
                if (_state == State.Charge || _state == State.Telegraph)
                {
                    _state = State.Recover;
                    _stateUntil = Time.time + recoverySeconds;
                }
                ReportAggro(false);
                return;
            }
            if (Time.time < _nextContact || _state != State.Charge) return;
            var respawn = other.GetComponentInParent<PlayerRespawn>();
            if (respawn == null || respawn.IsInvulnerable) return;
            var push = other.transform.position - transform.position;
            push.y = 0.35f;
            respawn.ApplyKnockback(push, contactKnockback);
            TempSfxPlayer.PlayOuch();
            _nextContact = Time.time + 0.85f;
        }

        private bool IsDescendingAcrossStompTop(Collider playerCollider)
        {
            var capsule = GetComponent<CapsuleCollider>();
            if (capsule == null || !capsule.enabled || playerCollider == null) return false;

            var guardBounds = capsule.bounds;
            var playerBounds = playerCollider.bounds;
            var offset = playerBounds.center - transform.position;
            if (Mathf.Abs(offset.x) > guardBounds.extents.x + StompTopContactMarginMeters
                || Mathf.Abs(offset.z) > guardBounds.extents.z + StompTopContactMarginMeters)
            {
                return false;
            }

            var stompSurfaceY = guardBounds.max.y;
            return playerBounds.min.y <= stompSurfaceY + StompTopCrossingToleranceMeters
                && playerBounds.max.y >= stompSurfaceY - StompTopCrossingToleranceMeters;
        }

        private bool IsRecentLandingAcrossStompTop(SplatMotor motor)
        {
            if (motor == null || motor.LastLandingSequenceId <= 0
                || motor.LastLandingTime < 0f
                || Time.time - motor.LastLandingTime > LandingStompGraceSeconds
                || motor.LastLandingImpactSpeed < MinimumLandingStompImpactSpeed)
            {
                return false;
            }

            var capsule = GetComponent<CapsuleCollider>();
            if (capsule == null || !capsule.enabled) return false;
            var offset = motor.LastLandingPosition - transform.position;
            var bounds = capsule.bounds;
            if (Mathf.Abs(offset.x) > bounds.extents.x + StompTopContactMarginMeters
                || Mathf.Abs(offset.z) > bounds.extents.z + StompTopContactMarginMeters)
            {
                return false;
            }

            var previousFeetY = !float.IsNaN(motor.LastLandingPreviousAirborneFeetY)
                ? motor.LastLandingPreviousAirborneFeetY
                : motor.LastLandingApproachFeetY;
            var stompSurfaceY = bounds.max.y;
            return !float.IsNaN(previousFeetY) && !float.IsNaN(motor.LastLandingFeetY)
                && previousFeetY >= stompSurfaceY - StompTopCrossingToleranceMeters
                && motor.LastLandingFeetY <= stompSurfaceY + StompTopCrossingToleranceMeters;
        }

        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
        {
            if (_state == State.Defeated || staggerSeconds <= 0f || Time.time < _waterImmuneUntil) return false;
            var duration = Mathf.Clamp(staggerSeconds, 0.25f, 1.1f);
            _staggerUntil = Time.time + duration;
            _waterImmuneUntil = Time.time + 1.1f;
            if (_state == State.Charge || _state == State.Telegraph) _state = State.Recover;
            _stateUntil = _staggerUntil + 0.4f;
            return true;
        }

        private void Defeat()
        {
            if (_state == State.Defeated) return;
            _state = State.Defeated;
            ReportAggro(false);
            foreach (var col in GetComponentsInChildren<Collider>(true)) col.enabled = false;
            TempSfxPlayer.PlayEnemyBonk(CraftEnemyAudioFamily.ButtonBoltGuard);
            GameplayFeedback.Toast("Button-Bolt Guard toppled!");
            CraftVfxDirector.PlayEnemyPop(transform.position + Vector3.up * 0.6f, new Color(0.88f, 0.67f, 0.35f));
            StartCoroutine(DefeatRoutine());
        }

        private IEnumerator DefeatRoutine()
        {
            var start = transform.rotation;
            var t = 0f;
            while (t < 0.5f)
            {
                t += Time.deltaTime;
                transform.rotation = Quaternion.Slerp(start, start * Quaternion.Euler(0f, 0f, 78f), Mathf.SmoothStep(0f, 1f, t / 0.5f));
                yield return null;
            }
            Destroy(gameObject);
        }

        private void ReportAggro(bool active)
        {
            if (active == _aggro) return;
            _aggro = active;
            var director = EnemyCombatDirector.Ensure();
            if (active) director.NotifyAggroEnter(this); else director.NotifyEnemyDefeated(this);
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
