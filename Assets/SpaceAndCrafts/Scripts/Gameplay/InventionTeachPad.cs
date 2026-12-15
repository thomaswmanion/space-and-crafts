using SpaceAndCrafts.Art;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>
    /// Worlds 02–10 teach volume: after the world invention is crafted, stepping on the pad
    /// applies a real traversal beat (yank / launch / float / speed boost) — not decoration only.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class InventionTeachPad : MonoBehaviour
    {
        public enum TraversalBeat
        {
            VineYank,
            MagnetPull,
            BubbleFloat,
            BridgeBoost,
            TorchDash,
            BoomLaunch,
            VacuumSpit,
            StarFloat,
            GlassBoost,
        }

        [SerializeField] private string inventionId = "vine_spooler";
        [SerializeField] private TraversalBeat beat = TraversalBeat.VineYank;
        [SerializeField] private string successToast = "Pingline Spooler — ping, latch, and zip!";
        [SerializeField] private string lockedToast = "Craft the world invention first!";
        [SerializeField] private Transform targetAnchor;
        [SerializeField] private float cooldown = 1.25f;
        [SerializeField] private float launchSpeed = 18f;
        [SerializeField] private float boostMultiplier = 1.55f;
        [SerializeField] private float boostDuration = 1.6f;
        [SerializeField] private float floatDuration = 1.4f;

        private float _nextReadyTime;

        public string InventionId => inventionId;
        public TraversalBeat Beat => beat;
        public int ActivationCountForDiagnostics { get; private set; }

        private void Reset()
        {
            var col = GetComponent<Collider>();
            col.isTrigger = true;
        }

        private void Awake()
        {
            foreach (var trigger in GetComponents<Collider>())
            {
                SpaceAndCrafts.AI.KinematicTriggerBody.EnsureFor(trigger);
            }
        }

        private void OnTriggerEnter(Collider other) => TryTeach(other);

        private void OnTriggerStay(Collider other) => TryTeach(other);

        private void TryTeach(Collider other)
        {
            if (Time.time < _nextReadyTime)
            {
                return;
            }

            var motor = other.GetComponentInParent<SplatMotor>();
            if (motor == null)
            {
                return;
            }

            if (!PlayerHasInvention())
            {
                GameplayFeedback.Toast(lockedToast);
                TempCraftSparkBurst.Spawn(transform.position + Vector3.up * 0.5f, 4, 0.25f);
                _nextReadyTime = Time.time + cooldown * 0.6f;
                return;
            }

            ActivationCountForDiagnostics++;
            ApplyBeat(motor);
            InventionRemixDirector.Ensure().NotifyPadActivated(inventionId + ":" + beat);
            if (!string.IsNullOrEmpty(successToast))
            {
                GameplayFeedback.Toast(successToast);
            }

            TempCraftSparkBurst.Spawn(transform.position + Vector3.up * 0.55f, 8, 0.35f);
            PulseInventionVisual();
            _nextReadyTime = Time.time + cooldown;
        }

        private void PulseInventionVisual()
        {
            var presenters = Object.FindObjectsByType<InventionIdlePresenter>();
            for (var i = 0; i < presenters.Length; i++)
            {
                var p = presenters[i];
                if (p != null && (string.IsNullOrEmpty(p.InventionId) || p.InventionId == inventionId))
                {
                    p.PulseActivate();
                    return;
                }
            }
        }

        private bool PlayerHasInvention()
        {
            if (string.IsNullOrWhiteSpace(inventionId))
            {
                return false;
            }

            var session = FindAnyObjectByType<LevelSession>();
            return session != null && session.HasInvention(inventionId);
        }

        private void ApplyBeat(SplatMotor motor)
        {
            switch (beat)
            {
                case TraversalBeat.VineYank:
                    ApplyVineYank(motor);
                    break;
                case TraversalBeat.MagnetPull:
                    ApplyPullTowardAnchor(motor, launchSpeed);
                    break;
                case TraversalBeat.BubbleFloat:
                    ApplyBubbleFloat(motor);
                    break;
                case TraversalBeat.BridgeBoost:
                    ApplyBridgeBoost(motor);
                    break;
                case TraversalBeat.TorchDash:
                    ApplyTorchDash(motor);
                    break;
                case TraversalBeat.BoomLaunch:
                    ApplyBoomLaunch(motor);
                    break;
                case TraversalBeat.VacuumSpit:
                    ApplyVacuumSkim(motor);
                    break;
                case TraversalBeat.StarFloat:
                    ApplyStarFloat(motor);
                    break;
                case TraversalBeat.GlassBoost:
                    ApplyGlassBoost(motor);
                    break;
            }
        }

        private void ApplyVineYank(SplatMotor motor)
        {
            var anchor = ResolveAnchor();
            if (anchor == null)
            {
                motor.ApplyCraftedLaunch(Vector3.up * launchSpeed + ResolveForward(motor) * 6f, 0.35f);
                return;
            }

            var spooler = FindAnyObjectByType<VineSpooler>();
            if (spooler == null)
            {
                var inactiveSpooler = FindAnyObjectByType<VineSpooler>(FindObjectsInactive.Include);
                if (inactiveSpooler != null)
                {
                    inactiveSpooler.gameObject.SetActive(true);
                    spooler = inactiveSpooler;
                }
                else
                {
                    spooler = motor.GetComponent<VineSpooler>() ?? motor.gameObject.AddComponent<VineSpooler>();
                }
            }

            spooler.AttachOwner(motor.transform);
            var pingAnchor = anchor.GetComponent<PinglineAnchor>();
            if (pingAnchor != null)
            {
                spooler.LatchToAnchor(pingAnchor);
            }
            else
            {
                spooler.LatchTo(anchor.position);
            }
        }

        private void ApplyPullTowardAnchor(SplatMotor motor, float speed)
        {
            var anchor = ResolveAnchor();
            if (beat == TraversalBeat.MagnetPull)
            {
                var gauntlet = FindAnyObjectByType<JunkMagnetGauntlet>();
                if (gauntlet == null)
                {
                    var inactiveGauntlet = FindAnyObjectByType<JunkMagnetGauntlet>(FindObjectsInactive.Include);
                    if (inactiveGauntlet != null)
                    {
                        inactiveGauntlet.gameObject.SetActive(true);
                        gauntlet = inactiveGauntlet;
                    }
                    else
                    {
                        gauntlet = motor.GetComponent<JunkMagnetGauntlet>() ?? motor.gameObject.AddComponent<JunkMagnetGauntlet>();
                    }
                }

                gauntlet.AttachOwner(motor.transform);
                if (anchor != null)
                {
                    var magnetAnchor = anchor.GetComponent<MagnetAnchor>();
                    if (magnetAnchor != null)
                    {
                        gauntlet.PullToAnchor(magnetAnchor);
                    }
                    else
                    {
                        gauntlet.PullTo(anchor.position);
                    }
                }
                else
                {
                    gauntlet.PullTo(motor.transform.position + ResolveForward(motor) * 8f + Vector3.up * 2.2f);
                }

                return;
            }

            if (anchor == null)
            {
                motor.ApplyCraftedLaunch(ResolveForward(motor) * speed + Vector3.up * 4f, 0.35f);
                return;
            }

            var to = anchor.position - motor.transform.position;
            motor.ApplyCraftedLaunch(to.normalized * speed + Vector3.up * 1.5f, 0.35f);
        }

        private Transform ResolveAnchor()
        {
            if (targetAnchor != null)
            {
                return targetAnchor;
            }

            var named = GameObject.Find(DefaultAnchorName(beat));
            return named != null ? named.transform : null;
        }

        private static string DefaultAnchorName(TraversalBeat beatType)
        {
            switch (beatType)
            {
                case TraversalBeat.VineYank: return "ART_VineAnchor";
                case TraversalBeat.MagnetPull: return "ART_MagnetTarget";
                case TraversalBeat.BubbleFloat: return "ART_BubbleLane";
                case TraversalBeat.BridgeBoost: return "ART_BridgeGap";
                case TraversalBeat.TorchDash: return "ART_MeltLane";
                case TraversalBeat.BoomLaunch: return "ART_BoomCatch";
                case TraversalBeat.VacuumSpit: return "ART_VacuumSpit";
                case TraversalBeat.StarFloat: return "ART_StarSeedSpot";
                case TraversalBeat.GlassBoost: return "ART_GlassBeam";
                default: return "ART_TeachAnchor";
            }
        }

        private Vector3 ResolveForward(SplatMotor motor)
        {
            var anchor = ResolveAnchor();
            if (anchor != null)
            {
                var to = anchor.position - motor.transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f)
                {
                    return to.normalized;
                }
            }

            var planar = motor.PlanarVelocity;
            if (planar.sqrMagnitude > 0.25f)
            {
                return planar.normalized;
            }

            var fwd = motor.transform.forward;
            fwd.y = 0f;
            return fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
        }

        private void ApplyBubbleFloat(SplatMotor motor)
        {
            var raft = FindAnyObjectByType<PaintBubbleRaft>();
            if (raft == null)
            {
                var inactiveRaft = FindAnyObjectByType<PaintBubbleRaft>(FindObjectsInactive.Include);
                if (inactiveRaft != null)
                {
                    inactiveRaft.gameObject.SetActive(true);
                    raft = inactiveRaft;
                }
                else
                {
                    raft = motor.GetComponent<PaintBubbleRaft>() ?? motor.gameObject.AddComponent<PaintBubbleRaft>();
                }
            }

            raft.LaunchBubbleFloat(motor, ResolveForward(motor), floatDuration);
        }

        private void ApplyBridgeBoost(SplatMotor motor)
        {
            var bug = FindAnyObjectByType<WindUpBridgeBug>();
            if (bug == null)
            {
                var inactiveBug = FindAnyObjectByType<WindUpBridgeBug>(FindObjectsInactive.Include);
                if (inactiveBug != null)
                {
                    inactiveBug.gameObject.SetActive(true);
                    bug = inactiveBug;
                }
                else
                {
                    bug = motor.GetComponent<WindUpBridgeBug>() ?? motor.gameObject.AddComponent<WindUpBridgeBug>();
                }
            }

            bug.LaunchBridgeDash(motor, transform.position, ResolveForward(motor), boostMultiplier, boostDuration);
        }

        private void ApplyTorchDash(SplatMotor motor)
        {
            var torch = FindAnyObjectByType<HeatTapeTorch>();
            if (torch == null)
            {
                var inactive = FindAnyObjectByType<HeatTapeTorch>(FindObjectsInactive.Include);
                if (inactive != null)
                {
                    inactive.gameObject.SetActive(true);
                    torch = inactive;
                }
                else
                {
                    torch = motor.GetComponent<HeatTapeTorch>() ?? motor.gameObject.AddComponent<HeatTapeTorch>();
                }
            }

            torch.LaunchTorchDash(motor, ResolveForward(motor), boostMultiplier, boostDuration * 0.85f);
        }

        private void ApplyBoomLaunch(SplatMotor motor)
        {
            var dish = FindAnyObjectByType<BoomDishRedirector>();
            if (dish == null)
            {
                var inactive = FindAnyObjectByType<BoomDishRedirector>(FindObjectsInactive.Include);
                if (inactive != null)
                {
                    inactive.gameObject.SetActive(true);
                    dish = inactive;
                }
                else
                {
                    dish = motor.GetComponent<BoomDishRedirector>() ?? motor.gameObject.AddComponent<BoomDishRedirector>();
                }
            }

            dish.LaunchSonicBoost(motor, ResolveForward(motor), launchSpeed);
        }

        private void ApplyVacuumSkim(SplatMotor motor)
        {
            var vac = FindAnyObjectByType<VacuumSkimmer>();
            if (vac == null)
            {
                var inactive = FindAnyObjectByType<VacuumSkimmer>(FindObjectsInactive.Include);
                if (inactive != null)
                {
                    inactive.gameObject.SetActive(true);
                    vac = inactive;
                }
                else
                {
                    vac = motor.GetComponent<VacuumSkimmer>() ?? motor.gameObject.AddComponent<VacuumSkimmer>();
                }
            }

            vac.LaunchVacuumSkim(motor, ResolveForward(motor), launchSpeed);
        }

        private void ApplyStarFloat(SplatMotor motor)
        {
            var planter = FindAnyObjectByType<StarSeedPlanter>();
            if (planter == null)
            {
                var inactive = FindAnyObjectByType<StarSeedPlanter>(FindObjectsInactive.Include);
                if (inactive != null)
                {
                    inactive.gameObject.SetActive(true);
                    planter = inactive;
                }
                else
                {
                    planter = motor.GetComponent<StarSeedPlanter>() ?? motor.gameObject.AddComponent<StarSeedPlanter>();
                }
            }

            var spot = ResolveAnchor();
            var forward = ResolveForward(motor);
            var point = spot != null
                ? spot.position
                : motor.transform.position + forward * 3f + Vector3.up * 0.2f;
            planter.LaunchStarBloomFloat(motor, point, forward, floatDuration);
        }

        private void ApplyGlassBoost(SplatMotor motor)
        {
            var shield = FindAnyObjectByType<GlassSailShield>();
            if (shield == null)
            {
                var inactive = FindAnyObjectByType<GlassSailShield>(FindObjectsInactive.Include);
                if (inactive != null)
                {
                    inactive.gameObject.SetActive(true);
                    shield = inactive;
                }
                else
                {
                    shield = motor.GetComponent<GlassSailShield>() ?? motor.gameObject.AddComponent<GlassSailShield>();
                }
            }

            shield.LaunchGlassSailBoost(motor, ResolveForward(motor), boostMultiplier, boostDuration, launchSpeed);
        }

        private void TryDeployBridge()
        {
            var bug = FindAnyObjectByType<WindUpBridgeBug>();
            if (bug != null)
            {
                bug.Deploy();
            }
        }

        private void TryFireTorch()
        {
            var torch = FindAnyObjectByType<HeatTapeTorch>();
            if (torch != null)
            {
                torch.Fire();
            }
        }

        private void TryPlantStarSeed(SplatMotor motor)
        {
            var planter = FindAnyObjectByType<StarSeedPlanter>();
            if (planter == null)
            {
                return;
            }

            var spot = ResolveAnchor();
            var point = spot != null
                ? spot.position
                : motor.transform.position + ResolveForward(motor) * 3f + Vector3.up * 0.2f;
            planter.Plant(point);
        }

        private void TryRaiseShield()
        {
            var shield = FindAnyObjectByType<GlassSailShield>();
            if (shield != null)
            {
                shield.Raise();
            }
        }
    }
}
