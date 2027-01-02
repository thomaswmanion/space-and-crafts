using System.Collections;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using SpaceAndCrafts.VFX;
using UnityEngine;

namespace SpaceAndCrafts.AI
{
    /// <summary>
    /// Grounded paper-and-tape bomb craft. It marks a fixed area, waits long
    /// enough for Splat to leave or jump it, then releases a recoverable pulse.
    /// Unlike the Pinwheel Orb, it never dives or chases the player.
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public sealed class ScrapDoomOrb : MonoBehaviour, IWaterReactiveCraft
    {
        private enum State
        {
            Rest,
            FuseLit,
            Recovery,
            WaterStagger,
            Defeated,
        }

        [SerializeField, Min(2.5f)] private float noticeRadius = 6f;
        [SerializeField, Min(0.5f)] private float blastRadius = 2.15f;
        [SerializeField, Min(0.8f)] private float fuseSeconds = 1.35f;
        [SerializeField, Min(0.25f)] private float recoverySeconds = 0.82f;
        [SerializeField, Min(0.6f)] private float attackCooldown = 2.8f;
        [SerializeField, Min(1f)] private float bumpCooldown = 1.1f;
        [SerializeField, Min(1f)] private float knockbackSpeed = 5.3f;

        private const float WaterShotImmunitySeconds = 1.1f;
        private const float MinimumWaterStaggerSeconds = 0.1f;
        private const float InitialBlastTellRadius = 0.7f;
        private const float VisibilityCheckInterval = 0.1f;
        private const float MinTelegraphViewportX = 0.06f;
        private const float MaxTelegraphViewportX = 0.94f;
        private const float MinTelegraphViewportY = 0.14f;
        private const float MaxTelegraphViewportY = 0.92f;
        private static readonly Color WaterFlash = new(0.48f, 0.88f, 1f, 1f);
        private readonly RaycastHit[] _visibilityHitBuffer = new RaycastHit[24];
        private readonly RaycastHit[] _pulseHitBuffer = new RaycastHit[24];

        private State _state;
        private float _stateStartedAt;
        private float _nextAttackAt;
        private float _nextBumpAt;
        private float _waterImmuneUntil;
        private float _waterStaggerUntil;
        private float _cooledFuseUntil;
        private Transform _cooledVisual;
        private float _nextVisibilityCheckAt;
        private Transform _splat;
        private PlayerRespawn _respawn;
        private SplatMotor _motor;
        private SphereCollider _contact;
        private Transform _tell;
        private Renderer _tellRenderer;
        private BossSlamGroundTelegraph _groundTell;
        private Transform _visual;
        private bool _aggroReported;
        private int _waterShotsReceived;
        private int _fuseCooledToastCount;
        private Vector3 _tellRestScale = Vector3.one;

        public bool IsDefeatedForDiagnostics => _state == State.Defeated;
        public bool IsFusingForDiagnostics => _state == State.FuseLit;
        public bool IsRecoveringForDiagnostics => _state == State.Recovery;
        public bool IsCooledFuseForDiagnostics => _state == State.WaterStagger && Time.time < _cooledFuseUntil;
        public bool IsWaterStaggeredForDiagnostics => _state == State.WaterStagger;
        public float FuseProgressForDiagnostics => _state == State.FuseLit
            ? Mathf.Clamp01((Time.time - _stateStartedAt) / Mathf.Max(0.01f, fuseSeconds)) : 0f;
        public float TellWeightForDiagnostics => _state == State.FuseLit ? FuseProgressForDiagnostics : 0f;
        public int WaterShotsReceivedForDiagnostics => _waterShotsReceived;
        public int FuseCooledToastCountForDiagnostics => _fuseCooledToastCount;
        public float WaterShotImmunityRemainingForDiagnostics => Mathf.Max(0f, _waterImmuneUntil - Time.time);
        public float BlastRadiusForDiagnostics => blastRadius;
        public bool CanTelegraphForDiagnostics => IsDoomOrbVisibleToGameplayCamera();

        private void Awake()
        {
            CacheActorParts();
            KinematicTriggerBody.EnsureFor(_contact);
            _nextAttackAt = Time.time + 0.8f;
        }

        private void OnEnable()
        {
            CacheActorParts();
            KinematicTriggerBody.EnsureFor(_contact);
        }

        private void OnDisable()
        {
            if (_groundTell != null) _groundTell.Hide();
            SetCooledVisual(false);
            ReportAggro(false);
        }

        private void OnTransformChildrenChanged()
        {
            CacheActorParts();
        }

        private void CacheActorParts()
        {
            if (_contact == null) _contact = GetComponent<SphereCollider>();
            if (_contact != null)
            {
                _contact.isTrigger = true;
                _contact.center = new Vector3(0f, 0.58f, 0f);
                _contact.radius = 0.64f;
            }

            if (_visual == null)
            {
                var animators = GetComponentsInChildren<CraftEnemyAnimator>(true);
                for (var i = 0; i < animators.Length; i++)
                {
                    if (animators[i] != null && animators[i].Kind == CraftEnemyVisualKind.DoomOrb)
                    {
                        _visual = animators[i].transform;
                        break;
                    }
                }
            }

            if (_visual == null) return;
            if (_tell == null)
            {
                var all = _visual.GetComponentsInChildren<Transform>(true);
                for (var i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && all[i].name == "ART_DoomOrbBlastTell")
                    {
                        _tell = all[i];
                        _tellRestScale = _tell.localScale;
                        _tellRenderer = _tell.GetComponent<Renderer>();
                        break;
                    }
                }
            }
        }

        private void Update()
        {
            if (_state == State.Defeated) return;

            EnsurePlayer();
            CacheActorParts();
            var invisible = _splat != null && SplatAbilityController.IsPlayerInvisible(_splat);
            var distance = _splat != null ? Flat(_splat.position - transform.position).magnitude : float.PositiveInfinity;

            if (_state == State.WaterStagger)
            {
                SetCooledVisual(IsCooledFuseForDiagnostics);
                if (Time.time < _waterStaggerUntil)
                {
                    SetTell(false, 0f);
                    ReportAggro(false);
                    return;
                }

                _state = State.Rest;
                _nextAttackAt = Time.time + 1.15f;
            }

            if (invisible || _splat == null)
            {
                if (_state == State.FuseLit)
                {
                    _state = State.Rest;
                    _nextAttackAt = Time.time + 0.5f;
                }

                SetTell(false, 0f);
                ReportAggro(false);
                return;
            }

            // Ground pulses belong to the Orb's terrace. Do not arm from
            // a horizontally nearby player on an elevated bridge or ledge.
            var sameTerrace = _splat != null
                && Mathf.Abs(_splat.position.y - transform.position.y) <= 1.2f;
            var inNotice = distance <= noticeRadius && sameTerrace;
            ReportAggro(inNotice || _state == State.FuseLit || _state == State.Recovery);

            if (_state == State.FuseLit)
            {
                var progress = FuseProgressForDiagnostics;
                // Start just outside the Orb's body so the safe-zone warning is
                // readable from the first fuse frame instead of emerging beneath it.
                var initialTellRadius = Mathf.Min(InitialBlastTellRadius, blastRadius);
                SetTell(true, Mathf.Lerp(initialTellRadius, blastRadius, progress));
                if (progress >= 1f) Detonate();
                return;
            }

            if (_state == State.Recovery)
            {
                SetTell(false, 0f);
                if (Time.time >= _stateStartedAt + recoverySeconds)
                {
                    _state = State.Rest;
                }
                return;
            }

            SetTell(false, 0f);
            if (inNotice && Time.time >= _nextAttackAt && Time.time >= _nextVisibilityCheckAt)
            {
                _nextVisibilityCheckAt = Time.time + VisibilityCheckInterval;
                if (IsDoomOrbVisibleToGameplayCamera())
                {
                    _state = State.FuseLit;
                    _stateStartedAt = Time.time;
                    TempSfxPlayer.PlayWarn("Doom Orb fuse lit!", fuseSeconds, CraftEnemyAudioFamily.DoomOrb);
                }
            }
        }

        /// <summary>
        /// Do not start an attack the player cannot see. Once the fuse is lit,
        /// its full tell and blast continue even if Splat turns away.
        /// </summary>
        private bool IsDoomOrbVisibleToGameplayCamera()
        {
            var gameplayCamera = Camera.main;
            if (gameplayCamera == null)
            {
                return true;
            }

            var bodyCollider = _contact != null ? _contact : GetComponent<Collider>();
            if (bodyCollider == null)
            {
                return false;
            }

            var focusPoint = bodyCollider.bounds.center;
            var viewportPoint = gameplayCamera.WorldToViewportPoint(focusPoint);
            if (viewportPoint.z <= 0f
                || viewportPoint.x < MinTelegraphViewportX
                || viewportPoint.x > MaxTelegraphViewportX
                || viewportPoint.y < MinTelegraphViewportY
                || viewportPoint.y > MaxTelegraphViewportY)
            {
                return false;
            }

            var sight = focusPoint - gameplayCamera.transform.position;
            var distance = sight.magnitude;
            if (distance <= 0.01f)
            {
                return true;
            }

            var sightRay = new Ray(gameplayCamera.transform.position, sight / distance);
            if (!bodyCollider.Raycast(sightRay, out var enemyHit, distance + 0.05f))
            {
                return false;
            }

            var hitCount = Physics.RaycastNonAlloc(
                sightRay.origin,
                sightRay.direction,
                _visibilityHitBuffer,
                Mathf.Max(0f, enemyHit.distance - 0.04f),
                ~0,
                QueryTriggerInteraction.Ignore);
            // A full buffer may omit an occluder in a busy craft scene.
            // Query completely in that rare case before committing a fuse.
            var hits = _visibilityHitBuffer;
            if (hitCount == hits.Length)
            {
                hits = Physics.RaycastAll(sightRay.origin, sightRay.direction,
                    Mathf.Max(0f, enemyHit.distance - 0.04f), ~0, QueryTriggerInteraction.Ignore);
                hitCount = hits.Length;
            }
            for (var i = 0; i < hitCount; i++)
            {
                var collider = hits[i].collider;
                if (collider == null
                    || collider.GetComponentInParent<SplatMotor>() != null
                    || collider.transform == transform
                    || collider.transform.IsChildOf(transform))
                {
                    continue;
                }

                return false;
            }

            return true;
        }

        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
        {
            if (_state == State.Defeated || staggerSeconds <= 0f || Time.time < _waterImmuneUntil)
            {
                return false;
            }

            if (IsCooledFuseForDiagnostics)
            {
                _waterShotsReceived++;
                Defeat(null, true);
                return true;
            }
            var cooledLiveFuse = _state == State.FuseLit;
            _cooledFuseUntil = cooledLiveFuse ? Time.time + 2.2f : 0f;
            _waterImmuneUntil = Time.time + (cooledLiveFuse ? 0.4f : WaterShotImmunitySeconds);
            _state = State.WaterStagger;
            _stateStartedAt = Time.time;
            _waterStaggerUntil = Time.time + Mathf.Max(cooledLiveFuse ? 2.2f : MinimumWaterStaggerSeconds, staggerSeconds);
            _nextAttackAt = _waterStaggerUntil + 1.15f;
            SetTell(false, 0f);
            ReportAggro(false);

            if (cooledLiveFuse)
            {
                SetCooledVisual(true);
                _fuseCooledToastCount++;
                GameplayFeedback.Toast("Fuse cooled! Spray again to disarm.");
            }

            var animator = GetComponentInChildren<CraftEnemyAnimator>(true);
            if (animator != null) animator.TriggerHitFlash(WaterFlash, 0.24f);
            CraftVfxPool.Ensure()?.EmitCraftSparks(impactPoint, 7, WaterFlash, 2.8f);
            _waterShotsReceived++;
            return true;
        }

        private void Detonate()
        {
            _state = State.Recovery;
            _stateStartedAt = Time.time;
            _nextAttackAt = Time.time + attackCooldown;
            SetTell(false, 0f);

            var impact = transform.position + Vector3.up * 0.08f;
            CraftVfxDirector.PlayBossSlam(impact, blastRadius * 2f);
            TempSfxPlayer.PlaySlam("Doom Orb bursts!");

            if (_splat == null || _motor == null || !_motor.IsGrounded)
            {
                return;
            }

            var offset = Flat(_splat.position - transform.position);
            if (offset.sqrMagnitude > blastRadius * blastRadius) return;

            // A ground pulse cannot hit a player on a bridge or lower terrace
            // merely because their horizontal coordinates overlap the ring.
            if (!Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down,
                    out var support, 3f, _motor.GroundSupportMask, QueryTriggerInteraction.Ignore)
                || Mathf.Abs(_motor.GroundSupportPoint.y - support.point.y) > 0.85f)
                return;

            if (!HasClearGroundPulsePath(support.point, _motor.GroundSupportPoint, _splat))
                return;

            if (_respawn != null && !_respawn.IsInvulnerable)
            {
                var push = offset.sqrMagnitude > 0.01f ? offset.normalized : transform.forward;
                _respawn.ApplyKnockback(push + Vector3.up * 0.3f, knockbackSpeed);
                TempSfxPlayer.PlayOuch();
            }
        }

        // Solid cover interrupts the ground pulse. The player and the Orb
        // themselves are excluded, as are walkable surfaces on gentle slopes.
        public bool HasClearGroundPulsePath(Vector3 source, Vector3 target, Transform player)
        {
            Vector3 start = source + Vector3.up * .4f;
            Vector3 delta = target + Vector3.up * .4f - start;
            float distance = delta.magnitude;
            if (distance < .1f) return true;
            int count = Physics.RaycastNonAlloc(start, delta / distance, _pulseHitBuffer,
                distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = _pulseHitBuffer[i];
                if (hit.collider == null || hit.normal.y >= .65f) continue;
                var t = hit.collider.transform;
                if (t == transform || t.IsChildOf(transform)
                    || (player != null && (t == player || t.IsChildOf(player)))) continue;
                return false;
            }
            return true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_state == State.Defeated) return;

            var motor = other.GetComponentInParent<SplatMotor>();
            if (motor == null) return;

            var playerInvisible = SplatAbilityController.IsPlayerInvisible(motor.transform);

            // Entering the trigger while jumping upward is a side bump, not a stomp.
            // Require downward velocity before granting the stomp defeat/bounce.
            var descending = !motor.IsGrounded && motor.VerticalVelocity < -0.1f
                && other.bounds.center.y > transform.position.y + 0.12f;
            var deliberateStomp = descending || motor.IsGroundPounding;
            var fastImpact = !playerInvisible && motor.PlanarVelocity.sqrMagnitude > 80f;
            if (deliberateStomp || fastImpact)
            {
                Defeat(motor);
                return;
            }

            // Cloak prevents an ordinary proximity bump. Deliberate stomps above
            // remain valid while hidden, matching the Guard and Mite combat rules.
            if (playerInvisible) return;

            if (Time.time < _nextBumpAt || _respawn == null || _respawn.IsInvulnerable) return;

            _nextBumpAt = Time.time + bumpCooldown;
            var push = Flat(other.transform.position - transform.position);
            if (push.sqrMagnitude < 0.01f) push = transform.forward;
            _respawn.ApplyKnockback(push.normalized + Vector3.up * 0.35f, knockbackSpeed);
            TempSfxPlayer.PlayOuch();
            var voice = motor.GetComponent<CharacterVoicePlayer>();
            if (voice != null) voice.PlayHurt();
        }

        private void Defeat(SplatMotor motor, bool disarmed = false)
        {
            if (_state == State.Defeated) return;
            _state = State.Defeated;
            SetCooledVisual(false);
            ReportAggro(false);
            SetTell(false, 0f);

            var collider = GetComponent<Collider>();
            if (collider != null) collider.enabled = false;
            var animator = GetComponentInChildren<CraftEnemyAnimator>(true);
            if (animator != null) animator.TriggerHitFlash(Color.white, 0.18f);
            TempSfxPlayer.PlayEnemyBonk(CraftEnemyAudioFamily.DoomOrb);
            CraftVfxDirector.PlayEnemyPop(transform.position + Vector3.up * 0.45f, new Color(1f, 0.52f, 0.26f));
            GameplayFeedback.Toast(disarmed ? "Doom Orb disarmed!" : "Doom Orb popped!");
            if (motor != null) motor.ApplyStompBounce(2.8f, true);
            StartCoroutine(DefeatRoutine());
        }

        private IEnumerator DefeatRoutine()
        {
            const float duration = 0.42f;
            var visual = _visual;
            var startScale = visual != null ? visual.localScale : Vector3.one;
            var startRotation = transform.rotation;
            var rollAxis = Vector3.Cross(Vector3.up, transform.forward).normalized;
            if (rollAxis.sqrMagnitude < 0.001f) rollAxis = Vector3.right;

            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.Clamp01(elapsed / duration);
                if (visual != null)
                {
                    visual.localScale = startScale * (1f - Mathf.SmoothStep(0f, 1f, t));
                }
                transform.rotation = Quaternion.AngleAxis(140f * t, rollAxis) * startRotation;
                yield return null;
            }

            Destroy(gameObject);
        }

        private void SetCooledVisual(bool visible)
        {
            if (_cooledVisual == null && visible)
            {
                _cooledVisual = new GameObject("Cooled fuse droplets").transform;
                _cooledVisual.SetParent(transform, false);
                _cooledVisual.localPosition = Vector3.up * 1.05f;
                for (int i = 0; i < 3; i++)
                {
                    float a = i * Mathf.PI * 2f / 3f;
                    var drop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    drop.name = "Cooling droplet";
                    drop.transform.SetParent(_cooledVisual, false);
                    drop.transform.localPosition = new Vector3(Mathf.Cos(a) * .48f, .06f * (i % 2), Mathf.Sin(a) * .48f);
                    drop.transform.localScale = new Vector3(.13f, .23f, .13f);
                    drop.GetComponent<Collider>().enabled = false;
                    var renderer = drop.GetComponent<Renderer>();
                    if (RuntimeSurfaceMaterials.OpaqueTemplate != null)
                        renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
                    var tint = new MaterialPropertyBlock();
                    tint.SetColor("_BaseColor", new Color(.24f, .87f, 1f));
                    tint.SetColor("_Color", new Color(.24f, .87f, 1f));
                    renderer.SetPropertyBlock(tint);
                }
            }
            if (_cooledVisual == null) return;
            if (_cooledVisual.gameObject.activeSelf != visible) _cooledVisual.gameObject.SetActive(visible);
            if (visible)
            {
                // A steady crown of droplets marks the second-shot window.
                // Slow the orbit as the fuse warms back up.
                float remaining = Mathf.Clamp01((_cooledFuseUntil - Time.time) / 2.2f);
                float elapsed = Time.time - _stateStartedAt;
                _cooledVisual.localRotation = Quaternion.Euler(0, elapsed * (100f - 12.5f * elapsed), 0);
                _cooledVisual.localPosition = Vector3.up * (1.05f + Mathf.Sin(elapsed * 7f) * .05f);
                _cooledVisual.localScale = Vector3.one * Mathf.Lerp(.78f, 1f, remaining);
            }
        }

        private void SetTell(bool visible, float radius)
        {
            CacheActorParts();
            if (visible)
            {
                if (_groundTell == null) _groundTell = BossSlamGroundTelegraph.Create(transform);
                if (_groundTell != null)
                {
                    // Keep the full blast boundary visible as the inner edge advances.
                    _groundTell.SetRadius(radius, blastRadius);
                    if (_tellRenderer != null) _tellRenderer.enabled = false;
                    return;
                }
            }
            else if (_groundTell != null) _groundTell.Hide();
            if (_tell == null) return;
            if (_tellRenderer != null) _tellRenderer.enabled = visible;

            // The authored ring lives under a scaled world root in Arrival. Keep
            // its visible radius in world metres so the warning edge matches the
            // unchanged damage radius instead of shrinking with its parent.
            var safeRadius = Mathf.Max(0.01f, radius);
            var parentScale = _tell.parent != null ? _tell.parent.lossyScale : Vector3.one;
            var restX = Mathf.Max(0.0001f, Mathf.Abs(_tellRestScale.x));
            var restZ = Mathf.Max(0.0001f, Mathf.Abs(_tellRestScale.z));
            var localX = safeRadius / Mathf.Max(0.0001f, Mathf.Abs(parentScale.x) * restX);
            var localZ = safeRadius / Mathf.Max(0.0001f, Mathf.Abs(parentScale.z) * restZ);
            _tell.localScale = new Vector3(
                Mathf.Sign(_tellRestScale.x) * localX,
                _tellRestScale.y * localX,
                Mathf.Sign(_tellRestScale.z) * localZ);
        }

        private void EnsurePlayer()
        {
            if (_splat != null && _motor != null && _respawn != null) return;
            var motor = FindAnyObjectByType<SplatMotor>();
            if (motor == null) return;
            _motor = motor;
            _splat = motor.transform;
            _respawn = motor.GetComponent<PlayerRespawn>();
        }

        private void ReportAggro(bool active)
        {
            if (active == _aggroReported) return;
            _aggroReported = active;
            if (active)
            {
                EnemyCombatDirector.Ensure().NotifyAggroEnter(this);
                return;
            }

            // Teardown callbacks can run after the scene's systems root has
            // started unloading. Clearing aggro must never create a new combat
            // director while Unity is closing the scene.
            var existingDirector = FindAnyObjectByType<EnemyCombatDirector>();
            existingDirector?.NotifyAggroExit(this);
        }

        private void OnDestroy()
        {
            ReportAggro(false);
        }

        private static Vector3 Flat(Vector3 value)
        {
            value.y = 0f;
            return value;
        }
    }
}
