using System.Collections;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.UI;
using SpaceAndCrafts.VFX;
using UnityEngine;

namespace SpaceAndCrafts.AI
{
    /// <summary>
    /// Per-world final exam: invention-gated hits with telegraph + multi-phase enrage.
    /// TryRegisterHit stays available for smoke/systems; phases never gate hits.
    /// </summary>
    public sealed class WorldBossExam : MonoBehaviour
    {
        [SerializeField] private string requiredInventionId = "vine_spooler";
        [SerializeField] private int hitsToClear = 3;
        [SerializeField] private string clearToast = "Gateway stirs…";
        [SerializeField] private string introToast = "The exam stirs — craft ready?";
        [SerializeField] private string phaseTwoToast = "It adapts — stay sharp!";
        [SerializeField] private string phaseThreeToast = "Final fury!";
        [SerializeField] private Transform bodyRoot;
        [SerializeField] private Transform dangerRing;
        [SerializeField] private float telegraphDuration = 0.85f;
        [SerializeField] private float vulnerableDuration = 1.8f;
        [SerializeField] private float recoverDuration = 0.9f;
        [SerializeField] private float slamRadius = 2.8f;
        [SerializeField] private float introDuration = 1.35f;
        [SerializeField] private float introTriggerRadius = 11f;

        private int _hits;
        private int _phase = 1;
        private bool _cleared;
        private bool _introPlayed;
        private Vector3 _bodyBaseScale = Vector3.one;
        private Vector3 _bodyBaseLocalPosition;
        private CraftEnemyAnimator _craftBossAnimator;
        private float _slamTelegraphWeight;
        private float _slamImpactWeight;
        private bool _isVulnerable;
        private float _hitRecoilUntil = -1f;
        private float _phaseSurgeUntil = -1f;
        private float _nextContactHitTime = -1f;
        private const float ContactHitCooldownSeconds = 0.55f;

        public int CurrentPhase => _phase;
        public int CurrentHitsForVisuals => _hits;
        public int HitsToClearForVisuals => Mathf.Max(1, hitsToClear);
        public float SlamTelegraphWeightForVisuals => _slamTelegraphWeight;
        public float SlamImpactWeightForVisuals => _slamImpactWeight;
        public bool IsVulnerableForVisuals => _isVulnerable;
        public float HitRecoilWeightForVisuals => _hitRecoilUntil > Time.time
            ? Mathf.Clamp01((_hitRecoilUntil - Time.time) / 0.45f) : 0f;
        public float PhaseSurgeWeightForVisuals => _phaseSurgeUntil > Time.time
            ? Mathf.Clamp01((_phaseSurgeUntil - Time.time) / 0.85f) : 0f;
        public bool IsClearedForVisuals => _cleared;

        private void Awake()
        {
            KinematicTriggerBody.EnsureFor(GetComponent<Collider>());
            if (bodyRoot == null)
            {
                bodyRoot = transform;
            }

            _bodyBaseScale = bodyRoot.localScale;
            _bodyBaseLocalPosition = bodyRoot.localPosition;
            _craftBossAnimator = GetComponentInChildren<CraftEnemyAnimator>(true);
            SetDangerRing(0f, false);
        }

        private void OnEnable()
        {
            StartCoroutine(IntroWatch());
            StartCoroutine(TelegraphLoop());
        }

        private void OnTriggerEnter(Collider other)
        {
            if (Time.time < _nextContactHitTime)
            {
                return;
            }

            var motor = other.GetComponentInParent<Player.SplatMotor>();
            if (motor == null)
            {
                return;
            }

            if (TryRegisterHit())
            {
                _nextContactHitTime = Time.time + ContactHitCooldownSeconds;
                if (!motor.IsGrounded)
                {
                    motor.ApplyStompBounce(2.6f, true);
                }
            }
        }

        /// <summary>
        /// Systems/smoke entry: one exam hit when the required invention is unlocked.
        /// Intro/phases never gate hits.
        /// </summary>
        public bool TryRegisterHit()
        {
            if (_cleared)
            {
                return false;
            }

            var session = FindAnyObjectByType<LevelSession>();
            if (session == null || !session.HasInvention(requiredInventionId))
            {
                GameplayFeedback.Toast("Need the world invention for this fight!");
                return false;
            }

            _hits++;
            _hitRecoilUntil = Time.time + 0.45f;
            if (_craftBossAnimator != null)
            {
                _craftBossAnimator.TriggerHitFlash(Color.white, 0.22f);
            }
            TempSfxPlayer.PlayRelayHit();
            var isMagnetBoss = requiredInventionId == "junk_magnet_gauntlet";
            var isPinglineBoss = requiredInventionId == "vine_spooler";
            var isBubbleBoss = requiredInventionId == "paint_bubble_raft";
            var isClockworkBoss = requiredInventionId == "windup_bridge_bug";
            var isFrostBoss = requiredInventionId == "heat_tape_torch";
            var isEchoBoss = requiredInventionId == "boom_dish_redirector";
            var isTideBoss = requiredInventionId == "vacuum_skimmer";
            var isNebulaBoss = requiredInventionId == "star_seed_planter";
            var isCathedralBoss = requiredInventionId == "glass_sail_shield";
            GameplayFeedback.Toast(isMagnetBoss
                ? $"Magnetic polarity flipped ({_hits}/{hitsToClear})!"
                : isPinglineBoss
                    ? $"Chime resonance restored ({_hits}/{hitsToClear})!"
                    : isBubbleBoss
                        ? $"Bubble shield popped ({_hits}/{hitsToClear})!"
                        : isClockworkBoss
                            ? $"Clockwork mainspring unwound ({_hits}/{hitsToClear})!"
                            : isFrostBoss
                                ? $"Frost spool thawed ({_hits}/{hitsToClear})!"
                                : isEchoBoss
                                    ? $"Echo harmony tuned ({_hits}/{hitsToClear})!"
                                    : isTideBoss
                                        ? $"Tide pressure cleared ({_hits}/{hitsToClear})!"
                                        : isNebulaBoss
                                            ? $"Star seed bloomed ({_hits}/{hitsToClear})!"
                                            : isCathedralBoss
                                                ? $"Prism seal unlocked ({_hits}/{hitsToClear})!"
                                                : $"Boss pressure {_hits}/{hitsToClear}");
            CraftVfxDirector.PlayBossHit(transform.position + Vector3.up * 0.8f);
            if (isMagnetBoss) CraftVfxDirector.PlayMagnetPulse(transform.position + Vector3.up * 0.4f, true);
            else if (isPinglineBoss) CraftVfxDirector.PlayPinglinePulse(transform.position + Vector3.up * 0.4f, true);
            else if (isBubbleBoss) { TempSfxPlayer.PlayBubble(); CraftVfxDirector.PlayBubblePop(transform.position + Vector3.up * 0.6f); }
            else if (isClockworkBoss) { TempSfxPlayer.PlayClockwork(); CraftVfxDirector.PlayClockworkGear(transform.position + Vector3.up * 0.6f); }
            else if (isFrostBoss) { TempSfxPlayer.PlayHeatTape(); CraftVfxDirector.PlayHeatTapeTorch(transform.position + Vector3.up * 0.6f); }
            else if (isEchoBoss) { TempSfxPlayer.PlayBoomDish(); CraftVfxDirector.PlayBoomDishWave(transform.position + Vector3.up * 0.6f); }
            else if (isTideBoss) { TempSfxPlayer.PlayVacuum(); CraftVfxDirector.PlayVacuumSwirl(transform.position + Vector3.up * 0.6f); }
            else if (isNebulaBoss) { TempSfxPlayer.PlayStarSeed(); CraftVfxDirector.PlayStarSeedBloom(transform.position + Vector3.up * 0.6f); }
            else if (isCathedralBoss) { TempSfxPlayer.PlayGlassSail(); CraftVfxDirector.PlayGlassSailParry(transform.position + Vector3.up * 0.6f); }
            TempCraftSparkBurst.Spawn(transform.position + Vector3.up * 1.2f, 10, 0.4f);
            var cam = FindAnyObjectByType<PlatformingCameraRig>();
            if (cam != null)
            {
                cam.Punch(0.16f + (_phase - 1) * 0.04f);
            }

            UpdatePhaseFromHits();
            var music = FindAnyObjectByType<WorldMusicDirector>();
            if (music != null)
            {
                music.SetCombatIntensity(Mathf.Clamp01(_hits / (float)Mathf.Max(1, hitsToClear)));
            }

            if (_hits >= hitsToClear)
            {
                _cleared = true;
                _isVulnerable = false;
                _slamTelegraphWeight = 0f;
                _slamImpactWeight = 0f;
                SetDangerRing(0f, false);
                GameplayFeedback.Toast(clearToast);
                BossSpectacleDirector.PlayClearFanfare(transform);
                GameEvents.RaiseLevelCompleted();
            }

            return true;
        }

        private void UpdatePhaseFromHits()
        {
            // Phase thresholds scale with hitsToClear (3→6 across worlds).
            var p2 = Mathf.Max(1, hitsToClear / 3);
            var p3 = Mathf.Max(p2 + 1, (hitsToClear * 2) / 3);
            var next = 1;
            if (_hits >= p3)
            {
                next = 3;
            }
            else if (_hits >= p2)
            {
                next = 2;
            }

            if (next <= _phase)
            {
                return;
            }

            _phase = next;
            _phaseSurgeUntil = Time.time + 0.85f;
            if (_phase == 2 && !string.IsNullOrEmpty(phaseTwoToast))
            {
                GameplayFeedback.Toast(phaseTwoToast);
                TempSfxPlayer.PlayExpose();
            }
            else if (_phase == 3 && !string.IsNullOrEmpty(phaseThreeToast))
            {
                GameplayFeedback.Toast(phaseThreeToast);
                TempSfxPlayer.PlayWarn();
            }

            // Preserve handmade craft silhouette proportions when CraftEnemyAnimator owns phase escalation.
            if (HasDedicatedBodyVisual && _craftBossAnimator == null)
            {
                var tint = _phase == 3 ? 1.25f : 1.12f;
                bodyRoot.localScale = _bodyBaseScale * tint;
                _bodyBaseScale = bodyRoot.localScale;
            }

            BossSpectacleDirector.PlayPhaseSurge(transform, _phase);
        }

        private float PhaseTelegraph() => telegraphDuration * (_phase == 1 ? 1f : _phase == 2 ? 0.75f : 0.55f);

        private float PhaseVulnerable() => vulnerableDuration * (_phase == 1 ? 1f : _phase == 2 ? 0.85f : 0.7f);

        private float PhaseRecover() => recoverDuration * (_phase == 1 ? 1f : _phase == 2 ? 0.7f : 0.45f);

        private float PhaseSlamRadius() => slamRadius * (_phase == 1 ? 1f : _phase == 2 ? 1.2f : 1.4f);

        private bool HasDedicatedBodyVisual => bodyRoot != null && bodyRoot != transform;

        private IEnumerator IntroWatch()
        {
            while (!_introPlayed && !_cleared)
            {
                var motor = FindAnyObjectByType<Player.SplatMotor>();
                if (motor != null)
                {
                    var dist = Vector3.Distance(motor.transform.position, transform.position);
                    if (dist <= introTriggerRadius)
                    {
                        yield return PlayIntro();
                        yield break;
                    }
                }

                yield return null;
            }
        }

        private IEnumerator PlayIntro()
        {
            if (_introPlayed)
            {
                yield break;
            }

            _introPlayed = true;
            if (!string.IsNullOrEmpty(introToast))
            {
                GameplayFeedback.Toast(introToast);
            }

            TempSfxPlayer.PlayWarn();
            if (requiredInventionId == "junk_magnet_gauntlet")
            {
                CraftVfxDirector.PlayMagnetPulse(transform.position + Vector3.up * 0.4f, false);
            }
            else if (requiredInventionId == "vine_spooler")
            {
                CraftVfxDirector.PlayPinglinePulse(transform.position + Vector3.up * 0.4f, false);
            }
            else if (requiredInventionId == "paint_bubble_raft")
            {
                TempSfxPlayer.PlayBubble();
                CraftVfxDirector.PlayBubblePop(transform.position + Vector3.up * 0.6f);
            }
            else if (requiredInventionId == "windup_bridge_bug")
            {
                TempSfxPlayer.PlayClockwork();
                CraftVfxDirector.PlayClockworkGear(transform.position + Vector3.up * 0.6f);
            }
            else if (requiredInventionId == "heat_tape_torch")
            {
                TempSfxPlayer.PlayHeatTape();
                CraftVfxDirector.PlayHeatTapeTorch(transform.position + Vector3.up * 0.6f);
            }
            else if (requiredInventionId == "boom_dish_redirector")
            {
                TempSfxPlayer.PlayBoomDish();
                CraftVfxDirector.PlayBoomDishWave(transform.position + Vector3.up * 0.6f);
            }
            else if (requiredInventionId == "vacuum_skimmer")
            {
                TempSfxPlayer.PlayVacuum();
                CraftVfxDirector.PlayVacuumSwirl(transform.position + Vector3.up * 0.6f);
            }
            else if (requiredInventionId == "star_seed_planter")
            {
                TempSfxPlayer.PlayStarSeed();
                CraftVfxDirector.PlayStarSeedBloom(transform.position + Vector3.up * 0.6f);
            }
            else if (requiredInventionId == "glass_sail_shield")
            {
                TempSfxPlayer.PlayGlassSail();
                CraftVfxDirector.PlayGlassSailParry(transform.position + Vector3.up * 0.6f);
            }
            var cam = FindAnyObjectByType<PlatformingCameraRig>();
            if (cam != null)
            {
                cam.GuideLookAt(transform.position + Vector3.up * 1.5f, introDuration, 14f);
                cam.Punch(0.12f);
            }

            TempCraftSparkBurst.Spawn(transform.position + Vector3.up * 1.5f, 10, 0.4f);
            yield return new WaitForSeconds(introDuration);
        }

        private IEnumerator TelegraphLoop()
        {
            while (!_cleared)
            {
                TempSfxPlayer.PlayWarn();
                var elapsed = 0f;
                var tel = PhaseTelegraph();
                var radius = PhaseSlamRadius();
                _isVulnerable = false;
                SetDangerRing(0.25f, true);
                while (elapsed < tel && !_cleared)
                {
                    elapsed += Time.deltaTime;
                    var t = Mathf.Clamp01(elapsed / tel);
                    _slamTelegraphWeight = Mathf.SmoothStep(0f, 1f, t);
                    _slamImpactWeight = 0f;
                    SetDangerRing(Mathf.Lerp(0.4f, radius, t), true);
                    if (HasDedicatedBodyVisual)
                    {
                        // Load the attack with a small brace and rise; keep the model's
                        // silhouette and proportions intact instead of stretching it.
                        var brace = Mathf.Clamp01(t / 0.22f);
                        var lift = Mathf.Clamp01((t - 0.22f) / 0.78f);
                        var localY = Mathf.Lerp(0f, -0.10f, Mathf.SmoothStep(0f, 1f, brace));
                        localY = Mathf.Lerp(localY, 0.20f, Mathf.SmoothStep(0f, 1f, lift));
                        bodyRoot.localPosition = _bodyBaseLocalPosition + Vector3.up * localY;
                    }

                    yield return null;
                }

                if (_cleared)
                {
                    _slamTelegraphWeight = 0f;
                    _slamImpactWeight = 0f;
                    if (HasDedicatedBodyVisual)
                    {
                        bodyRoot.localPosition = _bodyBaseLocalPosition;
                    }

                    yield break;
                }

                _slamTelegraphWeight = 0f;
                _slamImpactWeight = 1f;
                TempSfxPlayer.PlaySlam();
                CraftVfxDirector.PlayBossSlam(transform.position + Vector3.down * 1.35f, radius);
                TempLandDustBurst.Spawn(transform.position + Vector3.down * 1.35f);
                if (_phase >= 2)
                {
                    ApplyPhaseKnockback(radius);
                }

                if (HasDedicatedBodyVisual)
                {
                    var impactPosition = _bodyBaseLocalPosition + Vector3.down * 0.22f;
                    bodyRoot.localPosition = impactPosition;
                    var settleElapsed = 0f;
                    const float settleDuration = 0.22f;
                    while (settleElapsed < settleDuration && !_cleared)
                    {
                        settleElapsed += Time.deltaTime;
                        var settle = Mathf.SmoothStep(0f, 1f, settleElapsed / settleDuration);
                        _slamImpactWeight = 1f - settle;
                        bodyRoot.localPosition = Vector3.Lerp(impactPosition, _bodyBaseLocalPosition, settle);
                        yield return null;
                    }

                    bodyRoot.localPosition = _bodyBaseLocalPosition;
                }

                _slamImpactWeight = 0f;
                _isVulnerable = true;
                yield return new WaitForSeconds(PhaseVulnerable());
                _isVulnerable = false;
                SetDangerRing(0f, false);
                yield return new WaitForSeconds(PhaseRecover());
            }
        }

        private void ApplyPhaseKnockback(float radius)
        {
            var hits = Physics.OverlapSphere(transform.position, radius, ~0, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < hits.Length; i++)
            {
                var respawn = hits[i].GetComponentInParent<Player.PlayerRespawn>();
                if (respawn == null || respawn.IsInvulnerable)
                {
                    continue;
                }

                var push = hits[i].transform.position - transform.position;
                push.y = 0.45f;
                if (push.sqrMagnitude < 0.01f)
                {
                    push = Vector3.forward + Vector3.up;
                }

                respawn.ApplyKnockback(push, 10f + _phase * 2f);
            }
        }

        private void SetDangerRing(float radius, bool active)
        {
            if (dangerRing == null)
            {
                return;
            }

            dangerRing.gameObject.SetActive(active);
            if (!active)
            {
                return;
            }

            dangerRing.localPosition = new Vector3(0f, -1.35f, 0f);
            var thickness = Mathf.Lerp(0.08f, 0.16f, Mathf.Clamp01(radius / Mathf.Max(0.01f, PhaseSlamRadius())));
            dangerRing.localScale = new Vector3(radius * 2f, thickness, radius * 2f);
        }
    }
}
