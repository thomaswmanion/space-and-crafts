using System.Collections;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using SpaceAndCrafts.VFX;
using UnityEngine;

namespace SpaceAndCrafts.AI
{
    /// <summary>
    /// Hovering scrap foe — figure-8 drift + dive bump. Second archetype beside ScrapMite.
    /// </summary>
    public sealed class ScrapFloater : MonoBehaviour, IWaterReactiveCraft
    {
        [SerializeField] private float orbitRadius = 1.8f;
        [SerializeField] private float orbitSpeed = 1.1f;
        [SerializeField] private float hoverAmp = 0.14f;
        [SerializeField] private float diveSpeed = 6.5f;
        [SerializeField] private float noticeRadius = 5.5f;
        [SerializeField] private float bumpCooldown = 1.1f;
        [SerializeField] private float diveWindupDuration = 0.42f;

        private const float MinimumDiveWindupDuration = 0.60f;
        private const float DiveRecoveryDuration = 0.60f;

        private float EffectiveDiveWindupDuration => Mathf.Max(MinimumDiveWindupDuration, diveWindupDuration);

        private Vector3 _origin;
        private float _phase;
        private float _nextBump;
        private float _nextDiveAt;
        private float _nextVisibilityCheckAt;
        private bool _canStartVisibleDive;
        private readonly RaycastHit[] _visibilityHits = new RaycastHit[24];
        private bool _diving;
        private bool _recoveringFromDive;
        private float _diveRecoveryStartedAt;
        private Vector3 _diveRecoveryStartPosition;
        private bool _windingUp;
        private float _windupStartedAt;
        private float _windupUntil;
        private Vector3 _windupPosition;
        private Vector3 _diveTarget;
        private Transform _splat;
        private bool _defeated;
        private Transform _ring;
        private CraftDiveCue _diveCue;
        private Vector3 _ringRest;
        private Transform _animatedVisual;
        private Vector3 _animatedVisualRestScale;
        private Quaternion _animatedVisualRestRotation;
        private bool _aggroReported;
        private float _waterStaggerUntil = -1f;
        private float _waterShotImmuneUntil = -1f;
        private bool _waterStaggerNeedsOrbitRecover;
        private int _waterShotsReceived;

        public bool IsWindingUpForDiagnostics => _windingUp;
        public bool IsDivingForDiagnostics => _diving;
        public bool IsRecoveringForDiagnostics => _recoveringFromDive;
        public bool IsWaterStaggeredForDiagnostics => Time.time < _waterStaggerUntil;
        public float WaterShotImmunityRemainingForDiagnostics => Mathf.Max(0f, _waterShotImmuneUntil - Time.time);
        public int WaterShotsReceivedForDiagnostics => _waterShotsReceived;
        public Vector3 RootEulerForDiagnostics => transform.eulerAngles;
        public Vector3 VisualEulerForDiagnostics => _animatedVisual != null
            ? _animatedVisual.localRotation.eulerAngles : Vector3.zero;

        public void Configure(Vector3 origin, float radius, float speed)
        {
            _origin = origin;
            orbitRadius = radius;
            orbitSpeed = speed;
            transform.position = origin;
        }

        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
        {
            if (_defeated || staggerSeconds <= 0f || Time.time < _waterShotImmuneUntil) return false;

            var staggerDuration = Mathf.Clamp(staggerSeconds, 0.1f, 1.1f);
            _waterStaggerUntil = Time.time + staggerDuration;
            _waterShotImmuneUntil = Time.time + Mathf.Clamp(Mathf.Max(1f, staggerDuration + 0.1f), 1f, 1.2f);
            _waterStaggerNeedsOrbitRecover |= _windingUp || _diving || _recoveringFromDive;
            _windingUp = false;
            _diving = false;
            _recoveringFromDive = false;
            var animator = GetComponentInChildren<CraftEnemyAnimator>(true);
            if (animator != null)
                animator.TriggerHitFlash(new Color(0.48f, 0.88f, 1f), 0.24f);
            _waterShotsReceived++;
            return true;
        }

        private void Awake()
        {
            KinematicTriggerBody.EnsureFor(GetComponent<Collider>());
            _origin = transform.position;
            _phase = Random.Range(0f, Mathf.PI * 2f);
        }

        private void Update()
        {
            if (_defeated)
            {
                return;
            }

            EnsureSplat();
            _phase += Time.deltaTime * orbitSpeed;

            var waterStaggered = IsWaterStaggeredForDiagnostics;
            var playerInvisible = _splat != null && SplatAbilityController.IsPlayerInvisible(_splat);
            if (playerInvisible && (_windingUp || _diving))
            {
                _waterStaggerNeedsOrbitRecover = true;
                _windingUp = false;
                _diving = false;
                _recoveringFromDive = false;
            }

            if (waterStaggered)
            {
                // Hold the orbit phase while visibly interrupted, then resume from
                // the current position instead of snapping after a mid-dive hit.
                _phase -= Time.deltaTime * orbitSpeed;
                _windingUp = false;
                _diving = false;
                _recoveringFromDive = false;
            }
            else if (_waterStaggerNeedsOrbitRecover)
            {
                _waterStaggerNeedsOrbitRecover = false;
                _recoveringFromDive = true;
                _diveRecoveryStartedAt = Time.time;
                _diveRecoveryStartPosition = transform.position;
            }

            var inNotice = !playerInvisible && _splat != null
                && (_splat.position - transform.position).sqrMagnitude < noticeRadius * noticeRadius;

            // The player can be destroyed during a scene transition. Do not leave
            // the tell frozen forever with its ring enlarged in that case.
            if (_splat == null)
            {
                _windingUp = false;
                _diving = false;
                _recoveringFromDive = false;
            }

            ReportAggro(!playerInvisible && (inNotice || _windingUp || _diving || _recoveringFromDive));

            var windupProgress = _windingUp
                ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.time - _windupStartedAt) / EffectiveDiveWindupDuration))
                : 0f;
            if (!waterStaggered && _windingUp && _splat != null)
            {
                transform.position = _windupPosition;
                if (Time.time >= _windupUntil)
                {
                    _windingUp = false;
                    _diving = true;
                }
            }

            if (!waterStaggered && _diving && _splat != null)
            {
                transform.position = Vector3.MoveTowards(transform.position, _diveTarget, diveSpeed * Time.deltaTime);
                if ((transform.position - _diveTarget).sqrMagnitude < 0.2f)
                {
                    _diving = false;
                    _recoveringFromDive = true;
                    _diveRecoveryStartedAt = Time.time;
                    _diveRecoveryStartPosition = transform.position;
                }
            }
            else if (!waterStaggered && _recoveringFromDive)
            {
                // Return smoothly to the orbit instead of snapping to a distant
                // point on the figure-eight as soon as the dive connects.
                var recovery = Mathf.Clamp01((Time.time - _diveRecoveryStartedAt) / DiveRecoveryDuration);
                var x = Mathf.Sin(_phase) * orbitRadius;
                var z = Mathf.Sin(_phase * 2f) * (orbitRadius * 0.55f);
                var y = Mathf.Sin(_phase * 1.7f) * hoverAmp;
                var orbitPosition = _origin + new Vector3(x, 1.2f + y, z);
                // Give the dive a buoyant rebound before the return settles into
                // the figure-eight. A straight glide back made the hit recovery
                // resemble idle movement; the small arc adds a distinct recovery
                // beat while keeping the body scale and final orbit unchanged.
                var recoveryLift = Mathf.Sin(recovery * Mathf.PI) * 0.14f;
                transform.position = Vector3.Lerp(_diveRecoveryStartPosition, orbitPosition,
                    Mathf.SmoothStep(0f, 1f, recovery)) + Vector3.up * recoveryLift;
                if (recovery >= 1f)
                {
                    _recoveringFromDive = false;
                }
            }
            else if (!waterStaggered && !_windingUp)
            {
                var x = Mathf.Sin(_phase) * orbitRadius;
                var z = Mathf.Sin(_phase * 2f) * (orbitRadius * 0.55f);
                var y = Mathf.Sin(_phase * 1.7f) * hoverAmp;
                transform.position = _origin + new Vector3(x, 1.2f + y, z);

                if (inNotice && Time.time >= _nextDiveAt && CanStartVisibleDive())
                {
                    _windingUp = true;
                    _windupStartedAt = Time.time;
                    _windupUntil = Time.time + EffectiveDiveWindupDuration;
                    _windupPosition = transform.position;
                    // Lock the strike to walkable ground even if Splat is jumping.
                    // The cue and the dive share this fixed point throughout the attack.
                    _diveTarget = FindDiveLanding(_splat.position);
                    _nextDiveAt = _windupUntil + bumpCooldown;
                    TempSfxPlayer.PlayWarn("Scrap Floater dives!", EffectiveDiveWindupDuration, CraftEnemyAudioFamily.Floater);
                }
            }

            if ((_windingUp || _diving || inNotice) && _splat != null)
            {
                // Face the committed landing point throughout the attack. Turning
                // toward the live player would suggest that the dive tracks them.
                var facingTarget = _windingUp || _diving ? _diveTarget : _splat.position;
                var toPlayer = facingTarget - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.001f)
                {
                    // Keep the navigation/collision root upright. Pitching it
                    // and the visual child applied the anticipation/dive lean
                    // twice, over-rotating the hover enemy and its hitbox.
                    var facing = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, facing,
                        1f - Mathf.Exp(-8f * Time.deltaTime));
                }
            }
            else
            {
                transform.Rotate(0f, 20f * Time.deltaTime, 0f, Space.World);
            }

            // Show the committed target throughout anticipation and the dive.
            // The player can move out of the marked landing area after lock-on.
            if (_windingUp || _diving)
            {
                if (_diveCue == null) _diveCue = CraftDiveCue.Create(transform);
                if (_diveCue != null)
                    _diveCue.Show(_windupPosition, _diveTarget, windupProgress, _diving);
            }
            else if (_diveCue != null) _diveCue.Hide();

            // Readable telegraph: the existing ring swells through anticipation and attack.
            if (_ring == null)
            {
                var found = FindVisualChild("ART_FloaterRing");
                if (found != null)
                {
                    _ring = found;
                    _ringRest = _ring.localScale;
                }
            }

            if (_ring != null)
            {
                var recoveryProgress = _recoveringFromDive
                    ? Mathf.Clamp01((Time.time - _diveRecoveryStartedAt) / DiveRecoveryDuration) : 0f;
                var attackTell = _windingUp ? Mathf.Lerp(1.12f, 1.55f, windupProgress)
                    : _diving ? 1.65f : _recoveringFromDive ? Mathf.Lerp(1.28f, 1f, recoveryProgress) : 1f;
                var target = _ringRest * attackTell;
                _ring.localScale = Vector3.Lerp(_ring.localScale, target, 14f * Time.deltaTime);
            }

            if (_animatedVisual == null)
            {
                _animatedVisual = FindVisualChild("ART_MeshyEnemyVisual") ?? FindVisualChild("ART_FloaterBody");
                if (_animatedVisual != null)
                {
                    _animatedVisualRestScale = _animatedVisual.localScale;
                    _animatedVisualRestRotation = _animatedVisual.localRotation;
                }
            }

            if (_animatedVisual != null)
            {
                // Keep the floaty's body proportions fixed. The earlier 8% squash
                // and stretch made the same sphere look like jelly; use a clear
                // backward coil and forward dive lean to carry the action instead.
                // The orbit moves the enemy root; this rotates only the render child.
                var recoveryProgress = _recoveringFromDive
                    ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.time - _diveRecoveryStartedAt) / DiveRecoveryDuration)) : 0f;
                var idlePose = Quaternion.Euler(Mathf.Sin(_phase * 1.3f) * 8f,
                    Mathf.Sin(_phase * 0.55f) * 6f, Mathf.Sin(_phase * 1.7f) * 10f);
                var visualPose = _windingUp
                    ? Quaternion.Euler(-18f * windupProgress, 0f, 6f * windupProgress)
                    : _diving
                        ? Quaternion.Euler(24f, 0f, -7f)
                        : _recoveringFromDive
                            ? Quaternion.Slerp(Quaternion.Euler(-10f, 0f, 9f), idlePose, recoveryProgress)
                            : idlePose;
                // The attack is shorter than the idle sway cycle. Let the visual
                // body catch its tell/dive pose quickly enough to read before the
                // root reaches the target, while keeping orbit motion gently eased.
                var poseResponse = _windingUp || _diving ? 18f : 9f;
                _animatedVisual.localRotation = Quaternion.Slerp(_animatedVisual.localRotation,
                    _animatedVisualRestRotation * visualPose, 1f - Mathf.Exp(-poseResponse * Time.deltaTime));
            }
        }

        private readonly RaycastHit[] _landingHits = new RaycastHit[16];

        private Vector3 FindDiveLanding(Vector3 playerPosition)
        {
            var count = Physics.RaycastNonAlloc(playerPosition + Vector3.up * 0.5f,
                Vector3.down, _landingHits, 5f, 1 << 0, QueryTriggerInteraction.Ignore);
            var nearest = float.PositiveInfinity;
            var landing = playerPosition + Vector3.up * 0.6f;
            if (count == _landingHits.Length) return landing;
            for (var i = 0; i < count; i++)
            {
                var hit = _landingHits[i];
                if (hit.collider == null || hit.normal.y < 0.65f
                    || hit.collider.GetComponentInParent<SplatMotor>() != null
                    || hit.collider.transform == transform || hit.collider.transform.IsChildOf(transform)
                    || hit.distance >= nearest) continue;
                nearest = hit.distance;
                landing = hit.point + Vector3.up * 0.6f;
            }
            return landing;
        }

        private bool CanStartVisibleDive()
        {
            if (Time.time < _nextVisibilityCheckAt) return _canStartVisibleDive;
            _nextVisibilityCheckAt = Time.time + 0.12f;
            var camera = Camera.main;
            if (camera == null) return _canStartVisibleDive = true;
            var viewport = camera.WorldToViewportPoint(transform.position);
            if (viewport.z <= 0f || viewport.x < 0.06f || viewport.x > 0.94f
                || viewport.y < 0.14f || viewport.y > 0.92f)
                return _canStartVisibleDive = false;
            var sight = transform.position - camera.transform.position;
            var distance = sight.magnitude;
            if (distance < 0.05f) return _canStartVisibleDive = true;
            var count = Physics.RaycastNonAlloc(camera.transform.position, sight / distance,
                _visibilityHits, distance - 0.05f, ~0, QueryTriggerInteraction.Ignore);
            if (count == _visibilityHits.Length) return _canStartVisibleDive = false;
            for (var i = 0; i < count; i++)
            {
                var col = _visibilityHits[i].collider;
                if (col == null || col.GetComponentInParent<SplatMotor>() != null
                    || col.transform == transform || col.transform.IsChildOf(transform)) continue;
                return _canStartVisibleDive = false;
            }
            return _canStartVisibleDive = true;
        }

        private Transform FindVisualChild(string childName)
        {
            foreach (var child in transform.GetComponentsInChildren<Transform>(true))
            {
                if (child != transform && child.name == childName)
                {
                    return child;
                }
            }

            return null;
        }
        private void OnTriggerEnter(Collider other)
        {
            if (_defeated)
            {
                return;
            }

            var motor = other.GetComponentInParent<SplatMotor>();
            if (motor == null)
            {
                return;
            }

            // A height-only check also classified upward jump contacts as a
            // stomp. Require actual downward motion before rewarding a top hit.
            var descending = !motor.IsGrounded && motor.VerticalVelocity < -0.1f
                && other.bounds.center.y > transform.position.y + 0.12f;
            if (descending || motor.IsGroundPounding || motor.PlanarVelocity.sqrMagnitude > 80f)
            {
                Defeat();
                motor.ApplyStompBounce(2.8f, true);
                return;
            }

            if (Time.time < _nextBump)
            {
                return;
            }

            var respawn = other.GetComponentInParent<PlayerRespawn>();
            if (respawn == null || respawn.IsInvulnerable)
            {
                return;
            }

            _nextBump = Time.time + bumpCooldown;
            var push = other.transform.position - transform.position;
            push.y = 0.35f;
            respawn.ApplyKnockback(push, 8.5f);
            var craftAnim = GetComponentInChildren<CraftEnemyAnimator>(true);
            if (craftAnim != null) craftAnim.TriggerHitFlash(new Color(1f, 0.55f, 0.15f), 0.14f);
            TempSfxPlayer.PlayOuch();
            GameplayFeedback.Toast("Ow — pop the Pinwheel Orb from above!");
            var voice = motor.GetComponent<CharacterVoicePlayer>();
            if (voice != null)
            {
                voice.PlayHurt();
            }
        }

        private void Defeat()
        {
            if (_defeated)
            {
                return;
            }

            _defeated = true;
            if (_diveCue != null) _diveCue.Hide();
            if (_aggroReported)
            {
                EnemyCombatDirector.Ensure().NotifyEnemyDefeated(this);
                _aggroReported = false;
            }

            var craftAnim = GetComponentInChildren<CraftEnemyAnimator>(true);
            if (craftAnim != null) craftAnim.TriggerHitFlash(Color.white, 0.18f);
            TempSfxPlayer.PlayEnemyBonk(CraftEnemyAudioFamily.Floater);
            GameplayFeedback.Toast("Pinwheel Orb popped!");
            CraftVfxDirector.PlayEnemyPop(transform.position + Vector3.up * 0.4f, new Color(0.55f, 0.38f, 0.96f));
            TempCraftSparkBurst.Spawn(transform.position + Vector3.up * 0.4f, 10, 0.45f);
            var collider = GetComponent<Collider>();
            if (collider != null) collider.enabled = false;

            // Freeze the idle/telegraph overlay while the existing enemy body
            // tumbles out. Scaling the whole floater into a pancake read as jelly
            // and distorted its collision root; keep its silhouette intact.
            var visualTell = GetComponent<EnemyVisualTell>();
            if (visualTell != null) visualTell.enabled = false;
            if (_animatedVisual == null)
            {
                _animatedVisual = FindVisualChild("ART_MeshyEnemyVisual") ?? FindVisualChild("ART_FloaterBody");
                if (_animatedVisual != null)
                {
                    _animatedVisualRestScale = _animatedVisual.localScale;
                    _animatedVisualRestRotation = _animatedVisual.localRotation;
                }
            }

            StartCoroutine(DefeatRoutine());
        }

        private IEnumerator DefeatRoutine()
        {
            const float duration = 0.65f;
            var startPosition = transform.position;
            var startRotation = transform.rotation;
            var away = _splat != null ? transform.position - _splat.position : transform.right;
            away.y = 0f;
            if (away.sqrMagnitude < 0.001f) away = transform.right;
            away.Normalize();
            var rollAxis = Vector3.Cross(Vector3.up, away).normalized;
            if (rollAxis.sqrMagnitude < 0.001f) rollAxis = Vector3.right;

            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                // Let the whole enemy lose lift and tumble away, so defeat reads
                // as a hit reaction instead of a brief hover followed by vanish.
                var hopAndDrop = 0.12f * Mathf.Sin(Mathf.PI * t) - 0.28f * t * t;
                transform.position = startPosition + away * (0.12f * t) + Vector3.up * hopAndDrop;
                transform.rotation = Quaternion.AngleAxis(96f * t, rollAxis) * startRotation;

                if (_animatedVisual != null)
                {
                    _animatedVisual.localScale = Vector3.Lerp(_animatedVisual.localScale,
                        _animatedVisualRestScale, 1f - Mathf.Exp(-12f * Time.deltaTime));
                }
                if (_ring != null)
                {
                    _ring.localScale = _ringRest * (1f - t);
                }
                yield return null;
            }

            Destroy(gameObject);
        }

        private void ReportAggro(bool active)
        {
            if (active == _aggroReported)
            {
                return;
            }

            _aggroReported = active;
            var director = EnemyCombatDirector.Ensure();
            if (active)
            {
                director.NotifyAggroEnter(this);
            }
            else
            {
                director.NotifyAggroExit(this);
            }
        }

        private void EnsureSplat()
        {
            if (_splat != null)
            {
                return;
            }

            var motor = FindAnyObjectByType<SplatMotor>();
            if (motor != null)
            {
                _splat = motor.transform;
            }
        }
    }
}
