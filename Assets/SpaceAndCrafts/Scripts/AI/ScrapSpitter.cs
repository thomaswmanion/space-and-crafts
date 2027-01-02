using System.Collections;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using SpaceAndCrafts.VFX;
using UnityEngine;

namespace SpaceAndCrafts.AI
{
    /// <summary>
    /// Fourth combat archetype: hovers, telegraphs, spits a scrap blob projectile.
    /// </summary>
    public sealed class ScrapSpitter : MonoBehaviour, IWaterReactiveCraft
    {
        [SerializeField] private float noticeRadius = 7f;
        [SerializeField] private float fireCooldown = 1.8f;
        [SerializeField] private float projectileSpeed = 9f;
        [SerializeField] private float hoverAmp = 0.08f;

        private const float WindupRiseDuration = 0.52f;
        // Hold the fully readable charge before firing so a close-range player
        // still gets an actionable dodge window even when projectile travel is
        // too short to contribute meaningful reaction time.
        private const float MinimumFullPoseHoldDuration = 0.60f;
        private const float WindupDuration = WindupRiseDuration + MinimumFullPoseHoldDuration;
        private const float AttackThreatCueDurationSeconds = WindupDuration + 0.18f;
        private const float InterruptedWindupRetryDelay = 0.25f;
        private const float WaterInterruptedRecoverySeconds = 1.10f;
        private const float InterruptedWindupRecoveryDuration = 0.22f;
        private const float VisibilityCheckInterval = 0.1f;
        private const float MinTelegraphViewportX = 0.06f;
        private const float MaxTelegraphViewportX = 0.94f;
        private const float MinTelegraphViewportY = 0.14f;
        private const float MaxTelegraphViewportY = 0.92f;
        private readonly RaycastHit[] _visibilityHitBuffer = new RaycastHit[24];
        private readonly RaycastHit[] _trajectoryHits = new RaycastHit[24];

        private Transform _splat;
        private float _nextFire;
        private float _windupStartedAt = -1f;
        private Vector3 _lockedAimPosition;
        private bool _aimLocked;
        private PencilAimCue _aimCue;
        private bool _aggroReported;
        private bool _defeated;
        private Vector3 _origin;
        private Vector3 _restScale;
        private Transform _mouthGlow;
        private Renderer _mouthRenderer;
        private MaterialPropertyBlock _mouthProperties;
        private Color _mouthRestColor = Color.white;
        private Vector3 _mouthRestPosition;
        private Vector3 _mouthRestScale;
        private Quaternion _restRotation;
        // Negative sentinel: starting at zero gave every fresh Spitter a brief
        // false recoil pulse before it had fired its first shot.
        private float _lastFireTime = -1f;
        private float _interruptedWindupStartedAt = -1f;
        private float _interruptedWindupWeight;
        private float _nextVisibilityCheckTime;
        private float _nextCoverCheckTime;
        private float _idlePhaseOffset;
        private float _waterStaggerUntil = -1f;
        private float _waterStaggerStartedAt = -1f;
        private float _waterStaggerDuration;
        private float _waterShotImmuneUntil = -1f;
        private float _committedOpeningUntil = -1f;
        private float _committedOpeningStartedAt = -1f;
        private int _waterShotsReceived;
        private static readonly int MouthBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int MouthColor = Shader.PropertyToID("_Color");
        private static readonly int MouthEmissionColor = Shader.PropertyToID("_EmissionColor");
        private static Material _spitMaterial;
        private static Material _spitTrailMaterial;

        public float WindupWeight { get; private set; }
        public float RecoilWeight { get; private set; }
        public int FireCountForDiagnostics { get; private set; }
        public bool IsDefeatedForDiagnostics => _defeated;
        public bool IsWaterStaggeredForDiagnostics => Time.time < _waterStaggerUntil;
        public float WaterHitReactionWeight
        {
            get
            {
                if (_waterStaggerStartedAt < 0f || _waterStaggerDuration <= 0f) return 0f;
                var elapsed = Mathf.Clamp01((Time.time - _waterStaggerStartedAt) / _waterStaggerDuration);
                return 1f - Mathf.SmoothStep(0f, 1f, elapsed);
            }
        }
        public float WaterShotImmunityRemainingForDiagnostics => Mathf.Max(0f, _waterShotImmuneUntil - Time.time);
        public float NextFireDelayForDiagnostics => Mathf.Max(0f, _nextFire - Time.time);
        public int WaterShotsReceivedForDiagnostics => _waterShotsReceived;
        public float LastFireTimeForDiagnostics => _lastFireTime;
        public float IdlePhaseOffsetForDiagnostics => _idlePhaseOffset;
        public bool IsAimLockedForDiagnostics => _aimLocked && _windupStartedAt >= 0f;
        public Vector3 LockedAimPositionForDiagnostics => _lockedAimPosition;

        public void Configure(Vector3 origin)
        {
            _origin = origin;
            transform.position = origin;
        }

        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
        {
            if (_defeated || staggerSeconds <= 0f || Time.time < _waterShotImmuneUntil) return false;

            LandAttackSpacing.Release(this);
            var staggerDuration = Mathf.Clamp(staggerSeconds, 0.1f, 1.1f);
            _waterStaggerStartedAt = Time.time;
            _waterStaggerDuration = staggerDuration;
            _waterStaggerUntil = Time.time + staggerDuration;
            _waterShotImmuneUntil = Time.time + Mathf.Clamp(Mathf.Max(1f, staggerDuration + 0.1f), 1f, 1.2f);
            var interruptedCharge = _windupStartedAt >= 0f && _aimLocked;
            if (interruptedCharge)
            {
                _committedOpeningStartedAt = Time.time;
                _committedOpeningUntil = _waterStaggerUntil + WaterInterruptedRecoverySeconds;
            }
            if (_windupStartedAt >= 0f)
            {
                _interruptedWindupWeight = WindupWeight;
                _interruptedWindupStartedAt = Time.time;
                _windupStartedAt = -1f;
            }
            // Water on a committed pencil charge earns a longer opening to
            // approach and stomp. Ordinary hits retain the shorter recovery.
            _nextFire = Mathf.Max(_nextFire, _waterStaggerUntil +
                (interruptedCharge ? WaterInterruptedRecoverySeconds : InterruptedWindupRetryDelay));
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
            _restScale = transform.localScale;
            _restRotation = transform.rotation;
            _nextFire = Time.time + 0.6f;
            _windupStartedAt = -1f;
            _idlePhaseOffset = Random.Range(0f, Mathf.PI * 2f);
            _mouthGlow = FindVisualChild("ART_SpitterMouth");
            if (_mouthGlow != null)
            {
                // Keep the warm firing mark close to the body surface and below
                // the eyes. Its former large, forward-projecting bead overlapped
                // the primitive eye pair in gameplay captures, making the face
                // read as a cluster of knobs rather than one Spitter character.
                var authoredMouthPosition = _mouthGlow.localPosition;
                _mouthGlow.localPosition = new Vector3(authoredMouthPosition.x, 0.02f, 0.47f);
                _mouthGlow.localScale *= 0.65f;
                _mouthRestPosition = _mouthGlow.localPosition;
                _mouthRestScale = _mouthGlow.localScale;
                _mouthRenderer = _mouthGlow.GetComponent<Renderer>();
                if (_mouthRenderer != null && _mouthRenderer.sharedMaterial != null)
                {
                    _mouthRestColor = _mouthRenderer.sharedMaterial.HasProperty(MouthBaseColor)
                        ? _mouthRenderer.sharedMaterial.GetColor(MouthBaseColor)
                        : _mouthRenderer.sharedMaterial.HasProperty(MouthColor)
                            ? _mouthRenderer.sharedMaterial.GetColor(MouthColor)
                            : Color.white;
                    _mouthProperties = new MaterialPropertyBlock();
                }
            }
        }

        private void Update()
        {
            if (_defeated)
            {
                return;
            }

            EnsureSplat();
            var bob = Mathf.Sin(Time.time * 1.8f + _idlePhaseOffset) * hoverAmp;
            transform.position = _origin + Vector3.up * bob;

            // Commit the final portion of the charge so a sidestep can evade
            // the shot during the readable hold.
            if (_windupStartedAt >= 0f && _splat != null)
            {
                if (!_aimLocked && Time.time - _windupStartedAt >= WindupRiseDuration)
                {
                    var controller = _splat.GetComponent<CharacterController>();
                    _lockedAimPosition = controller != null
                        ? controller.transform.TransformPoint(controller.center)
                        : _splat.position + Vector3.up;
                    _aimLocked = true;
                }
            }
            else _aimLocked = false;

            var playerInvisible = _splat != null && SplatAbilityController.IsPlayerInvisible(_splat);
            var waterStaggered = IsWaterStaggeredForDiagnostics;
            var inNotice = !playerInvisible && _splat != null
                && (_splat.position - transform.position).sqrMagnitude < noticeRadius * noticeRadius;
            ReportAggro(inNotice);
            if (!inNotice)
            {
                // Leaving the notice radius interrupts the charge. A short retry
                // delay prevents an immediate restart if Splat brushes the edge.
                if (_windupStartedAt >= 0f)
                {
                    _interruptedWindupWeight = WindupWeight;
                    _interruptedWindupStartedAt = Time.time;
                    _windupStartedAt = -1f;
                    _nextFire = Mathf.Max(_nextFire, Time.time + InterruptedWindupRetryDelay);
                }
            }
            else if (!waterStaggered && _windupStartedAt < 0f && Time.time >= _nextFire
                && Time.time >= _nextVisibilityCheckTime)
            {
                _nextVisibilityCheckTime = Time.time + VisibilityCheckInterval;
                if (IsSpitterVisibleToGameplayCamera() && HasClearShotTo(PlayerAimPoint())
                    && LandAttackSpacing.TryCommit(this, WindupDuration))
                {
                    _windupStartedAt = Time.time;
                    _interruptedWindupStartedAt = -1f;
                    _interruptedWindupWeight = 0f;
                    GameEvents.RaiseCombatThreatCue(new CombatThreatCue(
                        CombatThreatSource.ScrapSpitter,
                        "SCRAP SPITTER  \u00B7  SHOT CHARGING",
                        AttackThreatCueDurationSeconds,
                        85));
                    TempSfxPlayer.PlayWarn("Scrap Spitter winds up!", 1.1f, CraftEnemyAudioFamily.Spitter);
                }
            }

            // Reach the fully charged pose before the shot instead of
            // accelerating straight from the first tell into projectile
            // release. When the player escapes the notice radius, ease the
            // interrupted charge back to rest so the enemy does not snap out
            // of its anticipation pose in one frame.
            if (_windupStartedAt >= 0f)
            {
                WindupWeight = Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01((Time.time - _windupStartedAt) / WindupRiseDuration));
            }
            else if (_interruptedWindupStartedAt >= 0f)
            {
                var recovery = Mathf.Clamp01(
                    (Time.time - _interruptedWindupStartedAt) / InterruptedWindupRecoveryDuration);
                WindupWeight = _interruptedWindupWeight * (1f - Mathf.SmoothStep(0f, 1f, recovery));
                if (recovery >= 1f)
                {
                    _interruptedWindupStartedAt = -1f;
                    _interruptedWindupWeight = 0f;
                    WindupWeight = 0f;
                }
            }
            else
            {
                WindupWeight = 0f;
            }
            // Hold the spent pencil pose briefly so the shot's recovery reads
            // clearly, then ease the shell and mouth back together.
            var recoilProgress = Mathf.Clamp01((Time.time - _lastFireTime - 0.12f) / 0.48f);
            RecoilWeight = 1f - Mathf.SmoothStep(0f, 1f, recoilProgress);

            // Let the whole form anticipate and recoil with the shot; keep its
            // silhouette and scale stable instead of stretching the blob.
            var facing = inNotice
                ? (_aimLocked ? _lockedAimPosition : _splat.position) - transform.position
                : _restRotation * Vector3.forward;
            facing.y = 0f;
            if (facing.sqrMagnitude > 0.001f)
            {
                var targetRotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
                // Keep facing/collision upright. EnemyVisualTell applies the
                // idle lean and attack recoil to ART_EnemyMotionRoot; applying
                // the same body pitch and roll here doubled the pose and also
                // tilted the AI root during a shot.
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, 1f - Mathf.Exp(-5f * Time.deltaTime));
            }

            // Bob the AI root only. The visible child carries the anticipation
            // and recoil offsets so the collision volume does not lurch with it.
            transform.position = _origin + Vector3.up * bob;

            if (_mouthGlow != null)
            {
                // Keep the fused mouth bead on the same recovery envelope as
                // the body; a shorter local timer made the face snap back while
                // the Spitter was still recoiling from its shot.
                var recoil = RecoilWeight;
                var anticipation = WindupWeight;
                // Keep the charged source legible without letting the fused bead
                // cover the Spitter's eyes. Retain most of its idle size while it
                // brightens so the warning survives the gameplay camera distance.
                var cueScale = Mathf.Lerp(1f, 0.84f, anticipation);
                cueScale = Mathf.Lerp(cueScale, 0.82f, recoil);
                _mouthGlow.localScale = Vector3.Lerp(_mouthGlow.localScale, _mouthRestScale * cueScale,
                    1f - Mathf.Exp(-14f * Time.deltaTime));
                // The shell leans back as it charges. Push the fused mouth bead
                // forward enough to stay visible through that pose, then let it
                // settle back as the shell recoils after the shot.
                _mouthGlow.localPosition = Vector3.Lerp(_mouthGlow.localPosition,
                    _mouthRestPosition + Vector3.forward * (anticipation * 0.045f - recoil * 0.035f),
                    1f - Mathf.Exp(-16f * Time.deltaTime));
                if (_mouthRenderer != null && _mouthProperties != null)
                {
                    var chargedColor = Color.Lerp(_mouthRestColor, new Color(1f, 0.40f, 0.06f), anticipation);
                    // Keep the release flash in the projectile's warm craft-scrap
                    // palette. Pure white made the fused mouth bead read as a
                    // separate gray sphere instead of the hot source of the shot.
                    var firedColor = Color.Lerp(chargedColor, new Color(1f, 0.78f, 0.42f),
                        recoil * 0.85f);
                    float opening = _committedOpeningUntil > Time.time
                        ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(
                            _committedOpeningStartedAt, _committedOpeningUntil, Time.time)) : 0f;
                    firedColor = Color.Lerp(firedColor, new Color(0.48f, 0.88f, 1f),
                        Mathf.Max(WaterHitReactionWeight, opening));
                    _mouthRenderer.GetPropertyBlock(_mouthProperties);
                    _mouthProperties.SetColor(MouthBaseColor, firedColor);
                    _mouthProperties.SetColor(MouthColor, firedColor);
                    if (_mouthRenderer.sharedMaterial.HasProperty(MouthEmissionColor))
                    {
                        // A soft pulse makes the firing source readable in a busy
                        // scene without adding a permanent point light or changing
                        // the Spitter's craft silhouette.
                        var pulse = 0.8f + 0.2f * Mathf.Sin(Time.time * 10f);
                        var warningEmission = new Color(1f, 0.28f, 0.025f) * (anticipation * pulse * 1.35f);
                        _mouthProperties.SetColor(MouthEmissionColor,
                            Color.Lerp(Color.black, warningEmission, anticipation));
                    }
                    _mouthRenderer.SetPropertyBlock(_mouthProperties);
                }
            }

            // Moving behind cover cancels the charge early, so the visible
            // recovery confirms that the player's positioning worked.
            if (_windupStartedAt >= 0f && _aimLocked && inNotice && !waterStaggered
                && Time.time >= _nextCoverCheckTime)
            {
                _nextCoverCheckTime = Time.time + VisibilityCheckInterval;
                if (!HasClearShotTo(_lockedAimPosition))
                    CancelBlockedWindup();
            }

            if (_aimLocked && inNotice && !waterStaggered)
            {
                if (_aimCue == null) _aimCue = PencilAimCue.Create(transform);
                var muzzle = _mouthGlow != null ? _mouthGlow.position : transform.TransformPoint(Vector3.forward * 0.4f);
                if (_aimCue != null)
                    _aimCue.Show(muzzle, _lockedAimPosition,
                        CalculateLaunchVelocity(muzzle, _lockedAimPosition, projectileSpeed));
            }
            else if (_aimCue != null) _aimCue.Hide();

            if (!waterStaggered && inNotice && _splat != null && _windupStartedAt >= 0f
                && Time.time - _windupStartedAt >= WindupDuration)
            {
                // The player or a moving obstacle may have crossed the arc after
                // the tell began. Recover visibly instead of firing into cover.
                if (HasClearShotTo(_lockedAimPosition)) Fire();
                else CancelBlockedWindup();
            }
        }

        private void CancelBlockedWindup()
        {
            _interruptedWindupWeight = WindupWeight;
            _interruptedWindupStartedAt = Time.time;
            _windupStartedAt = -1f;
            _aimLocked = false;
            _nextFire = Time.time + InterruptedWindupRetryDelay;
            LandAttackSpacing.Release(this);
            if (_aimCue != null) _aimCue.Hide();
        }

        private Vector3 PlayerAimPoint()
        {
            if (_splat == null) return transform.position;
            var controller = _splat.GetComponent<CharacterController>();
            return controller != null ? controller.transform.TransformPoint(controller.center)
                : _splat.position + Vector3.up;
        }

        // Sweep the same ballistic arc used by the projectile. Reject saturated
        // buffers conservatively so crowded scenery cannot hide a blocking wall.
        private bool HasClearShotTo(Vector3 target)
        {
            var start = _mouthGlow != null ? _mouthGlow.position
                : transform.TransformPoint(Vector3.forward * 0.4f);
            var velocity = CalculateLaunchVelocity(start, target, projectileSpeed);
            float horizontalSpeed = Vector3.ProjectOnPlane(velocity, Vector3.up).magnitude;
            float range = Vector3.ProjectOnPlane(target - start, Vector3.up).magnitude;
            if (horizontalSpeed < .01f || range < .05f) return true;
            float duration = range / horizontalSpeed;
            if (duration > 3.5f) return false;
            var previous = start;
            for (int segment = 1; segment <= 8; segment++)
            {
                float t = duration * segment / 8f;
                var next = start + velocity * t + Vector3.down * (.5f * ScrapSpitProjectile.Gravity * t * t);
                var delta = next - previous;
                float length = delta.magnitude;
                if (length > .001f)
                {
                    int count = Physics.SphereCastNonAlloc(previous, .09f, delta / length,
                        _trajectoryHits, length, ~0, QueryTriggerInteraction.Ignore);
                    if (count == _trajectoryHits.Length) return false;
                    for (int i = 0; i < count; i++)
                    {
                        var hit = _trajectoryHits[i].collider;
                        if (hit == null || hit.transform == transform || hit.transform.IsChildOf(transform)
                            || hit.GetComponentInParent<SplatMotor>() != null) continue;
                        return false;
                    }
                }
                previous = next;
            }
            return true;
        }

        /// <summary>
        /// Start a visible, fair telegraph. Once a windup begins it is allowed to
        /// finish even if Splat turns away, so the attack cannot be cancelled by
        /// simply looking elsewhere after the warning has played.
        /// </summary>
        private bool IsSpitterVisibleToGameplayCamera()
        {
            var gameplayCamera = Camera.main;
            if (gameplayCamera == null)
            {
                return true;
            }

            var bodyCollider = GetComponent<Collider>();
            var focusPoint = bodyCollider != null
                ? bodyCollider.bounds.center
                : transform.position + Vector3.up * 0.75f;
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

            if (bodyCollider == null)
            {
                return false;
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
            for (var i = 0; i < hitCount; i++)
            {
                var collider = _visibilityHitBuffer[i].collider;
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

        private void Fire()
        {
            _windupStartedAt = -1f;
            _nextFire = Time.time + fireCooldown;
            _lastFireTime = Time.time;
            FireCountForDiagnostics++;
            var spawnPosition = _mouthGlow != null
                ? _mouthGlow.position
                : transform.TransformPoint(Vector3.forward * 0.4f);
            var blob = OrganicMeshFactory.CreateMeshObject(
                "TEMP_ART_ScrapSpit",
                OrganicMeshFactory.SoftBlob(2, 0.25f, 1f, 0.02f),
                null,
                spawnPosition,
                Vector3.one * 0.18f,
                null);
            var renderer = blob.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = GetSpitMaterial();
            }
            var col = blob.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.5f;
            var projectileBody = blob.AddComponent<Rigidbody>();
            projectileBody.isKinematic = true;
            projectileBody.useGravity = false;
            projectileBody.interpolation = RigidbodyInterpolation.Interpolate;
            projectileBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var trail = blob.AddComponent<TrailRenderer>();
            trail.sharedMaterial = GetSpitTrailMaterial();
            // Keep a slim streak behind the handmade scrap blob: the previous
            // 12 cm head-width read as a solid beam, while the 2.5 cm / 0.095 s
            // streak was nearly invisible at gameplay distance. At 9 m/s this
            // leaves a tapered ~2 m flight cue without hiding the projectile.
            trail.time = 0.22f;
            trail.startWidth = 0.055f;
            trail.endWidth = 0.004f;
            trail.minVertexDistance = 0.035f;
            trail.alignment = LineAlignment.View;
            trail.textureMode = LineTextureMode.Stretch;
            trail.colorGradient = CreateSpitTrailGradient();
            trail.emitting = false;
            var spit = blob.AddComponent<ScrapSpitProjectile>();
            var targetController = _splat.GetComponent<CharacterController>();
            var targetPosition = targetController != null
                ? targetController.transform.TransformPoint(targetController.center)
                : _splat.position + Vector3.up;
            if (_aimLocked) targetPosition = _lockedAimPosition;
            var launchVelocity = CalculateLaunchVelocity(spawnPosition, targetPosition, projectileSpeed);
            spit.LaunchVelocity(launchVelocity, _splat.GetComponent<SplatMotor>(), transform);
            Object.Destroy(blob, 3.5f);
        }

        private static Vector3 CalculateLaunchVelocity(Vector3 spawnPosition, Vector3 targetPosition, float projectileSpeed)
        {
            var targetOffset = targetPosition - spawnPosition;
            var horizontalOffset = Vector3.ProjectOnPlane(targetOffset, Vector3.up);
            var horizontalRange = horizontalOffset.magnitude;
            var launchVelocity = targetOffset.normalized * projectileSpeed;
            if (horizontalRange > 0.05f && projectileSpeed > 0.05f)
            {
                // Solve the lower ballistic arc so gravity carries the spit
                // toward the position it was aimed at. A straight-at-target
                // vector followed by gravity consistently dropped shots short,
                // which made combat look arbitrary instead of deliberately led.
                var gravity = ScrapSpitProjectile.Gravity;
                var speedSquared = projectileSpeed * projectileSpeed;
                var discriminant = speedSquared * speedSquared - gravity
                    * (gravity * horizontalRange * horizontalRange
                        + 2f * targetOffset.y * speedSquared);
                if (discriminant >= 0f)
                {
                    var tangent = (speedSquared - Mathf.Sqrt(discriminant))
                        / (gravity * horizontalRange);
                    var cosine = 1f / Mathf.Sqrt(1f + tangent * tangent);
                    var sine = tangent * cosine;
                    launchVelocity = horizontalOffset.normalized * (projectileSpeed * cosine)
                        + Vector3.up * (projectileSpeed * sine);
                }
            }
            return launchVelocity;
        }

        private static Material GetSpitTrailMaterial()
        {
            if (_spitTrailMaterial != null) return _spitTrailMaterial;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");
            if (shader == null) return null;
            _spitTrailMaterial = new Material(shader) { name = "Mat_ScrapSpitTrail" };
            if (_spitTrailMaterial.HasProperty(MouthBaseColor))
                _spitTrailMaterial.SetColor(MouthBaseColor, Color.white);
            if (_spitTrailMaterial.HasProperty(MouthColor))
                _spitTrailMaterial.SetColor(MouthColor, Color.white);
            return _spitTrailMaterial;
        }

        private static Gradient CreateSpitTrailGradient()
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.78f, 0.28f), 0f),
                    new GradientColorKey(new Color(1f, 0.24f, 0.035f), 0.48f),
                    new GradientColorKey(new Color(0.45f, 0.055f, 0.02f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0f),
                    new GradientAlphaKey(0.62f, 0.45f),
                    new GradientAlphaKey(0f, 1f)
                });
            return gradient;
        }

        private static Material GetSpitMaterial()
        {
            if (_spitMaterial != null)
            {
                return _spitMaterial;
            }

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null)
            {
                return null;
            }

            // Bright playful craft paint-glob color (vivid coral-magenta) so shots read clearly in sunlight.
            var color = new Color(0.96f, 0.24f, 0.56f);
            _spitMaterial = new Material(shader) { name = "Mat_ScrapSpitProjectile" };
            if (_spitMaterial.HasProperty("_Metallic"))
            {
                _spitMaterial.SetFloat("_Metallic", 0f);
            }

            if (_spitMaterial.HasProperty("_Smoothness"))
            {
                _spitMaterial.SetFloat("_Smoothness", 0.65f);
            }

            if (_spitMaterial.HasProperty(MouthBaseColor))
            {
                _spitMaterial.SetColor(MouthBaseColor, color);
            }

            if (_spitMaterial.HasProperty(MouthColor))
            {
                _spitMaterial.SetColor(MouthColor, color);
            }

            if (_spitMaterial.HasProperty("_EmissionColor"))
            {
                _spitMaterial.EnableKeyword("_EMISSION");
                _spitMaterial.SetColor("_EmissionColor", color * 0.45f);
            }

            return _spitMaterial;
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
                && other.bounds.center.y > transform.position.y + 0.15f;
            if (descending || motor.IsGroundPounding || motor.PlanarVelocity.sqrMagnitude > 80f)
            {
                var craftAnim = GetComponentInChildren<CraftEnemyAnimator>(true);
                if (craftAnim != null) craftAnim.TriggerHitFlash(Color.white, 0.18f);
                TempSfxPlayer.PlayEnemyBonk(CraftEnemyAudioFamily.Spitter);
                CraftVfxDirector.PlayEnemyPop(transform.position + Vector3.up * 0.5f, new Color(1f, 0.82f, 0.16f));
                Defeat();
                motor.ApplyStompBounce(2.6f, true);
            }
        }

        private void Defeat()
        {
            if (_defeated)
            {
                return;
            }

            _defeated = true;
            if (_aggroReported)
            {
                EnemyCombatDirector.Ensure().NotifyEnemyDefeated(this);
                _aggroReported = false;
            }

            TempSfxPlayer.PlayExpose();
            TempCraftSparkBurst.Spawn(transform.position, 12, 0.45f);
            var collider = GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
            }

            var visualTell = GetComponent<EnemyVisualTell>();
            if (visualTell != null)
            {
                visualTell.enabled = false;
            }

            StartCoroutine(DefeatRoutine());
        }

        private IEnumerator DefeatRoutine()
        {
            const float duration = 0.58f;
            var startPosition = transform.position;
            var startRotation = transform.rotation;
            var away = _splat != null ? transform.position - _splat.position : -transform.forward;
            away.y = 0f;
            if (away.sqrMagnitude < 0.001f)
            {
                away = -transform.forward;
                away.y = 0f;
            }
            away.Normalize();
            // Roll around the face normal, not a horizontal world axis. The
            // Spitter's face is surface-mounted, so pitching it away made its
            // eyes slide over the top edge of the sphere during defeat.
            var rollAxis = startRotation * Vector3.forward;
            if (rollAxis.sqrMagnitude < 0.001f)
            {
                rollAxis = Vector3.right;
            }

            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                var hopThenFall = 0.10f * Mathf.Sin(Mathf.PI * t) - 0.22f * t * t;
                transform.position = startPosition + away * (0.12f * t) + Vector3.up * hopThenFall;
                // A short side-roll keeps both eye and mouth shapes on the visible
                // face while the whole body recoils and drops at stable scale.
                transform.rotation = Quaternion.AngleAxis(34f * t, rollAxis) * startRotation;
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

    public sealed class ScrapSpitProjectile : MonoBehaviour
    {
        public const float Gravity = 6f;

        private Vector3 _velocity;
        private Rigidbody _body;
        private SplatMotor _targetMotor;
        private CharacterController _targetController;
        private float _contactRadius;
        private bool _impactHandled;
        private bool _armed;
        private Transform _owner;
        private readonly RaycastHit[] _sweepHits = new RaycastHit[16];

        public void LaunchVelocity(Vector3 velocity, SplatMotor targetMotor, Transform owner = null)
        {
            if (_body == null) _body = GetComponent<Rigidbody>();
            _targetMotor = targetMotor;
            _owner = owner;
            _targetController = _targetMotor != null
                ? _targetMotor.GetComponent<CharacterController>() : null;
            var sphere = GetComponent<SphereCollider>();
            var scale = transform.lossyScale;
            _contactRadius = sphere != null
                ? sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))
                : 0.09f;
            _velocity = velocity;
            _armed = true;
            var trail = GetComponent<TrailRenderer>();
            if (trail != null)
            {
                trail.Clear();
                trail.emitting = true;
            }
        }

        private void FixedUpdate()
        {
            if (!_armed)
            {
                return;
            }

            var step = Time.fixedDeltaTime;
            var position = _body != null ? _body.position : transform.position;
            var nextPosition = position + _velocity * step;
            // Sweep the flight segment before testing the target capsule. A shot
            // must stop at cover even when the target is immediately behind it.
            var travel = nextPosition - position;
            var distance = travel.magnitude;
            if (distance > 0.0001f)
            {
                var count = Physics.SphereCastNonAlloc(position, Mathf.Max(0.02f, _contactRadius),
                    travel / distance, _sweepHits, distance, ~0, QueryTriggerInteraction.Ignore);
                var nearest = float.PositiveInfinity;
                Collider blocker = null;
                Vector3 impact = position;
                for (var i = 0; i < count; i++)
                {
                    var hit = _sweepHits[i];
                    var col = hit.collider;
                    if (col == null || col.transform == transform || col.transform.IsChildOf(transform)
                        || (_owner != null && (col.transform == _owner || col.transform.IsChildOf(_owner)))
                        || hit.distance >= nearest) continue;
                    nearest = hit.distance;
                    blocker = col;
                    impact = hit.point;
                }
                if (blocker != null)
                {
                    var motor = blocker.GetComponentInParent<SplatMotor>();
                    if (motor != null) HandlePlayerImpact(motor);
                    else
                    {
                        _impactHandled = true;
                        TempCraftSparkBurst.Spawn(impact, 4, 0.2f);
                        Destroy(gameObject);
                    }
                    return;
                }
                // A saturated buffer cannot establish a clear line of flight.
                if (count == _sweepHits.Length)
                {
                    _impactHandled = true;
                    Destroy(gameObject);
                    return;
                }
            }
            // CharacterController contacts can be missed by a small, fast trigger
            // projectile. Its capsule is the authoritative player hit shape, so
            // explicitly check the projectile's next physics position against it
            // before moving the kinematic body. This keeps hits reliable without
            // adding a Rigidbody to Splat's controller-driven character.
            if (!_impactHandled && _targetMotor != null && OverlapsTargetCapsule(nextPosition))
            {
                HandlePlayerImpact(_targetMotor);
                return;
            }

            if (_body != null)
            {
                _body.MovePosition(nextPosition);
                _body.MoveRotation(_body.rotation * Quaternion.Euler(0f,
                    420f * step, 260f * step));
            }
            else
            {
                transform.position = nextPosition;
                transform.Rotate(0f, 420f * step, 260f * step, Space.Self);
            }
            _velocity.y -= Gravity * step;
        }

        private bool OverlapsTargetCapsule(Vector3 point)
        {
            if (_targetMotor == null) return false;
            var targetTransform = _targetController != null
                ? _targetController.transform : _targetMotor.transform;
            var targetScale = targetTransform.lossyScale;
            var radius = _targetController != null
                ? _targetController.radius * Mathf.Max(Mathf.Abs(targetScale.x), Mathf.Abs(targetScale.z))
                : 0.48f * Mathf.Max(Mathf.Abs(targetScale.x), Mathf.Abs(targetScale.z));
            var height = _targetController != null
                ? _targetController.height * Mathf.Abs(targetScale.y)
                : 1.15f * Mathf.Abs(targetScale.y);
            radius = Mathf.Max(0.01f, radius);
            height = Mathf.Max(height, radius * 2f);
            var center = _targetController != null
                ? targetTransform.TransformPoint(_targetController.center)
                : targetTransform.position + Vector3.up * (height * 0.5f);
            var axisHalfLength = Mathf.Max(0f, height * 0.5f - radius);
            var lower = center - Vector3.up * axisHalfLength;
            var upper = center + Vector3.up * axisHalfLength;
            var closestOnAxis = lower + Vector3.up * Mathf.Clamp(point.y - lower.y,
                0f, upper.y - lower.y);
            var combinedRadius = radius + _contactRadius;
            return (point - closestOnAxis).sqrMagnitude <= combinedRadius * combinedRadius;
        }

        private void OnTriggerEnter(Collider other)
        {
            var motor = other.GetComponentInParent<SplatMotor>();
            if (motor == null)
            {
                return;
            }

            HandlePlayerImpact(motor);
        }

        private void HandlePlayerImpact(SplatMotor motor)
        {
            if (_impactHandled || motor == null) return;
            _impactHandled = true;
            var respawn = motor.GetComponent<PlayerRespawn>();
            if (respawn == null) respawn = motor.GetComponentInParent<PlayerRespawn>();
            respawn?.ApplyKnockback(_velocity.normalized + Vector3.up * 0.4f, 8f);
            TempSfxPlayer.PlayOuch();
            Destroy(gameObject);
        }
    }
}
