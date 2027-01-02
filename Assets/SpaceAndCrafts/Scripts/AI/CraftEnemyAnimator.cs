using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.AI
{
    public enum CraftEnemyVisualKind
    {
        ScissorsMite = 0,
        PinwheelOrb = 1,
        TapeRoller = 2,
        PencilPopper = 3,
        RattleBoss = 4,
        DoomOrb = 5,
        PerforationWarden = 6,
        MagnetMarshBoss = 7,
        BubbleBazaarBoss = 8,
        ClockworkCraterBoss = 9,
        FrostedFilamentBoss = 10,
        EchoAtelierBoss = 11,
        TideTinkerBoss = 12,
        NebulaNurseryBoss = 13,
        ScrapCathedralBoss = 14,
        PaperObservatoryBoss = 15,
        RibbonCanyonBoss = 16,
    }

    /// <summary>
    /// Expressive, zero-allocation procedural animator for handmade craft enemy & boss meshes.
    /// Drives articulated blades, pinwheels, origami wings, tape wheels, pencil cannons, googly eyes,
    /// diegetic boss relay pips, binder-clip gate clamps, and MaterialPropertyBlock telegraph/hit flashes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CraftEnemyAnimator : MonoBehaviour
    {
        [SerializeField] private CraftEnemyVisualKind kind = CraftEnemyVisualKind.ScissorsMite;

        // Every craft visual needs the same Splat transform for pupil/head
        // tracking. Stagger the scene lookup globally so a loading frame with
        // several enemies does not issue one FindAnyObjectByType per enemy.
        private static int _nextSplatLookupFrame;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private ScrapMite _mite;
        private ScrapFloater _floater;
        private ScrapRoller _roller;
        private ScrapSpitter _spitter;
        private ScrapStormSentinel _boss;
        private ScrapDoomOrb _doomOrb;
        private WorldBossExam _worldBoss;
        private Transform _splat;

        // Shared craft parts
        private Transform _body;
        private Vector3 _bodyRestPos;
        private Quaternion _bodyRestRot;
        private Vector3 _bodyRestScale = Vector3.one;

        private Transform _eyeL, _eyeR, _pupilL, _pupilR;
        private Vector3 _eyeLRestScale = Vector3.one, _eyeRRestScale = Vector3.one;
        private Vector3 _pupilLRestPos, _pupilRRestPos;
        private Transform _antL, _antR;
        private Quaternion _antLRest, _antRRest;

        // Scissors Mite parts
        private Transform _bladeTop, _bladeBottom;
        private Quaternion _bladeTopRest, _bladeBottomRest;
        private readonly Transform[] _legs = new Transform[6];
        private readonly Quaternion[] _legRests = new Quaternion[6];

        // Pinwheel Orb parts
        private Transform _pinwheelRotor, _wingL, _wingR, _buttonEye;
        private Quaternion _wingLRest, _wingRRest;
        private Renderer[] _buttonEyeRenderers = System.Array.Empty<Renderer>();

        // Tape Roller parts
        private Transform _tapeWheel, _faceCap, _flag;
        private Quaternion _tapeWheelRest, _faceCapRest, _flagRest;
        private Vector3 _faceCapRestPos;
        private float _windupSpinDegrees;

        // Pencil Popper parts
        private Transform _pencilCannon, _muzzle;
        private Vector3 _pencilRestPos, _pencilRestScale = Vector3.one;
        private Quaternion _pencilRestRot;
        private Vector3 _muzzleRestScale = Vector3.one;

        // Doom Orb paper shell and fuse
        private Transform _doomOrbFuse;
        private Quaternion _doomOrbFuseRest;
        private Vector3 _doomOrbFuseRestPos;
        private Transform _doomOrbFlame;
        private Vector3 _doomOrbFlameRestScale = Vector3.one;
        private Renderer[] _doomOrbFlameRenderers = System.Array.Empty<Renderer>();

        // Rattle Boss parts
        private Transform _chassis, _torso, _head, _armL, _armR, _clawL, _clawR;
        private Transform _gateClampL, _gateClampR, _relayCore, _backPinwheel;
        private Transform _browL, _browR;
        private readonly Transform[] _relayPips = new Transform[3];
        private readonly Renderer[][] _relayPipRenderers = new Renderer[3][];
        private Renderer[] _bossEyeRenderers = System.Array.Empty<Renderer>();
        private Renderer[] _relayCrystalRenderers = System.Array.Empty<Renderer>();
        private Vector3 _torsoRestPos;
        private Quaternion _torsoRestRot, _headRestRot, _armLRest, _armRRest, _clawLRest, _clawRRest;
        private Quaternion _gateClampLRest, _gateClampRRest, _browLRest, _browRRest;

        // Perforation Warden / Campaign WorldBossExam craft boss parts (supports 3–6 diegetic pips)
        private Transform _wardenTorso, _wardenHead, _wardenArmL, _wardenArmR, _wardenFistL, _wardenFistR;
        private Transform _wardenStampRing, _wardenCore;
        private readonly Transform[] _wardenPips = new Transform[6];
        private readonly Renderer[][] _wardenPipRenderers = new Renderer[6][];
        private Renderer[] _wardenCoreRenderers = System.Array.Empty<Renderer>();
        private Renderer[] _wardenEyeRenderers = System.Array.Empty<Renderer>();
        private Vector3 _wardenTorsoRestPos;
        private Quaternion _wardenTorsoRestRot, _wardenHeadRestRot;
        private Quaternion _wardenArmLRest, _wardenArmRRest, _wardenFistLRest, _wardenFistRRest;

        // Flash & eye blink state
        private Renderer[] _allRenderers = System.Array.Empty<Renderer>();
        private MaterialPropertyBlock[] _hitFlashRestBlocks = System.Array.Empty<MaterialPropertyBlock>();
        private bool[] _hitFlashWasModified = System.Array.Empty<bool>();
        private MaterialPropertyBlock _mpb;
        private float _phaseOffset;
        private float _nextBlinkAt;
        private float _blinkStartedAt = -1f;
        private float _flashUntil = -1f;
        private Color _flashColor = Color.white;
        private bool _flashDirty;
        private bool _hitFlashApplied;

        public CraftEnemyVisualKind Kind
        {
            get => kind;
            set => kind = value;
        }

        public void TriggerHitFlash(Color color, float duration = 0.16f)
        {
            _flashColor = color;
            _flashUntil = Time.time + duration;
            _flashDirty = true;
        }

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _phaseOffset = Random.Range(0f, Mathf.PI * 2f);
            _nextBlinkAt = Time.time + Random.Range(1.4f, 3.2f);
            CacheParentAI();
            CraftEnemySurfaceDetails.Attach(transform, kind);
            CacheParts();
        }

        private void OnEnable()
        {
            CacheParentAI();
        }

        private static bool IsCampaignWorldBossKind(CraftEnemyVisualKind k)
        {
            return k == CraftEnemyVisualKind.PerforationWarden
                || k == CraftEnemyVisualKind.MagnetMarshBoss
                || k == CraftEnemyVisualKind.BubbleBazaarBoss
                || k == CraftEnemyVisualKind.ClockworkCraterBoss
                || k == CraftEnemyVisualKind.FrostedFilamentBoss
                || k == CraftEnemyVisualKind.EchoAtelierBoss
                || k == CraftEnemyVisualKind.TideTinkerBoss
                || k == CraftEnemyVisualKind.NebulaNurseryBoss
                || k == CraftEnemyVisualKind.ScrapCathedralBoss
                || k == CraftEnemyVisualKind.PaperObservatoryBoss
                || k == CraftEnemyVisualKind.RibbonCanyonBoss;
        }

        private void CacheParentAI()
        {
            _mite = GetComponentInParent<ScrapMite>();
            _floater = GetComponentInParent<ScrapFloater>();
            _roller = GetComponentInParent<ScrapRoller>();
            _spitter = GetComponentInParent<ScrapSpitter>();
            _boss = GetComponentInParent<ScrapStormSentinel>();
            _doomOrb = GetComponentInParent<ScrapDoomOrb>();
            _worldBoss = GetComponentInParent<WorldBossExam>();

            if (_worldBoss != null)
            {
                if (!IsCampaignWorldBossKind(kind))
                {
                    kind = FindPart("Craft_MagnetTorso") != null
                        ? CraftEnemyVisualKind.MagnetMarshBoss
                        : CraftEnemyVisualKind.PerforationWarden;
                }
            }
            else if (_doomOrb != null) kind = CraftEnemyVisualKind.DoomOrb;
            else if (_boss != null) kind = CraftEnemyVisualKind.RattleBoss;
            else if (_floater != null) kind = CraftEnemyVisualKind.PinwheelOrb;
            else if (_roller != null) kind = CraftEnemyVisualKind.TapeRoller;
            else if (_spitter != null) kind = CraftEnemyVisualKind.PencilPopper;
            else if (_mite != null) kind = CraftEnemyVisualKind.ScissorsMite;
        }

        private void CacheParts()
        {
            CacheParentAI();
            _allRenderers = GetComponentsInChildren<Renderer>(true);
            _hitFlashRestBlocks = new MaterialPropertyBlock[_allRenderers.Length];
            _hitFlashWasModified = new bool[_allRenderers.Length];
            for (var i = 0; i < _hitFlashRestBlocks.Length; i++)
            {
                _hitFlashRestBlocks[i] = new MaterialPropertyBlock();
            }

            _body = FindPart("Craft_Body") ?? FindPart("Craft_Chassis")
                ?? FindPart("Craft_DoomOrbBody") ?? transform;
            _bodyRestPos = _body.localPosition;
            _bodyRestRot = _body.localRotation;
            _bodyRestScale = _body.localScale;

            _eyeL = FindPart("Craft_EyeL") ?? FindPart("Craft_Eye_L");
            _eyeR = FindPart("Craft_EyeR") ?? FindPart("Craft_Eye_R");
            if (_eyeL != null) _eyeLRestScale = _eyeL.localScale;
            if (_eyeR != null) _eyeRRestScale = _eyeR.localScale;

            _pupilL = FindPart("Craft_EyeL_Pupil") ?? FindPart("Craft_Pupil_L");
            _pupilR = FindPart("Craft_EyeR_Pupil") ?? FindPart("Craft_Pupil_R");
            if (_pupilL != null) _pupilLRestPos = _pupilL.localPosition;
            if (_pupilR != null) _pupilRRestPos = _pupilR.localPosition;

            _antL = FindPart("Craft_Antenna_L");
            _antR = FindPart("Craft_Antenna_R");
            if (_antL != null) _antLRest = _antL.localRotation;
            if (_antR != null) _antRRest = _antR.localRotation;

            // Scissors Mite
            _bladeTop = FindPart("Craft_BladeTop");
            _bladeBottom = FindPart("Craft_BladeBottom");
            if (_bladeTop != null) _bladeTopRest = _bladeTop.localRotation;
            if (_bladeBottom != null) _bladeBottomRest = _bladeBottom.localRotation;
            for (var i = 0; i < 6; i++)
            {
                _legs[i] = FindPart($"Craft_Leg_{i}");
                if (_legs[i] != null) _legRests[i] = _legs[i].localRotation;
            }

            // Pinwheel Orb
            _pinwheelRotor = FindPart("Craft_PinwheelRotor");
            _wingL = FindPart("Craft_Wing_L");
            _wingR = FindPart("Craft_Wing_R");
            if (_wingL != null) _wingLRest = _wingL.localRotation;
            if (_wingR != null) _wingRRest = _wingR.localRotation;
            _buttonEye = FindPart("Craft_ButtonEye");
            if (_buttonEye != null) _buttonEyeRenderers = _buttonEye.GetComponentsInChildren<Renderer>(true);

            // Tape Roller
            _tapeWheel = FindPart("Craft_TapeWheel");
            _faceCap = FindPart("Craft_FaceCap");
            _flag = FindPart("Craft_Flag");
            if (_tapeWheel != null) _tapeWheelRest = _tapeWheel.localRotation;
            if (_faceCap != null)
            {
                _faceCapRestPos = _faceCap.localPosition;
                _faceCapRest = _faceCap.localRotation;
            }
            if (_flag != null) _flagRest = _flag.localRotation;

            // Pencil Popper
            _pencilCannon = FindPart("Craft_PencilCannon");
            _muzzle = FindPart("Craft_Muzzle");
            if (_pencilCannon != null)
            {
                _pencilRestPos = _pencilCannon.localPosition;
                _pencilRestRot = _pencilCannon.localRotation;
                _pencilRestScale = _pencilCannon.localScale;
            }
            if (_muzzle != null) _muzzleRestScale = _muzzle.localScale;

            // Doom Orb fuse
            _doomOrbFuse = FindPart("Craft_DoomOrbFuse");
            if (_doomOrbFuse != null)
            {
                _doomOrbFuseRest = _doomOrbFuse.localRotation;
                _doomOrbFuseRestPos = _doomOrbFuse.localPosition;
            }
            _doomOrbFlame = FindPart("Craft_DoomOrbFuseFlame");
            if (_doomOrbFlame != null)
            {
                _doomOrbFlameRestScale = _doomOrbFlame.localScale;
                _doomOrbFlameRenderers = _doomOrbFlame.GetComponentsInChildren<Renderer>(true);
            }

            // Rattle Boss
            _chassis = FindPart("Craft_Chassis");
            _torso = FindPart("Craft_Torso");
            _head = FindPart("Craft_Head");
            _armL = FindPart("Craft_Arm_L");
            _armR = FindPart("Craft_Arm_R");
            _clawL = FindPart("Craft_Claw_L");
            _clawR = FindPart("Craft_Claw_R");
            _gateClampL = FindPart("Craft_GateClamp_L");
            _gateClampR = FindPart("Craft_GateClamp_R");
            _relayCore = FindPart("Craft_RelayCore");
            _backPinwheel = FindPart("Craft_BackPinwheel");
            _browL = FindPart("Craft_Brow_L");
            _browR = FindPart("Craft_Brow_R");

            if (_torso != null)
            {
                _torsoRestPos = _torso.localPosition;
                _torsoRestRot = _torso.localRotation;
            }
            if (_head != null) _headRestRot = _head.localRotation;
            if (_armL != null) _armLRest = _armL.localRotation;
            if (_armR != null) _armRRest = _armR.localRotation;
            if (_clawL != null) _clawLRest = _clawL.localRotation;
            if (_clawR != null) _clawRRest = _clawR.localRotation;
            if (_gateClampL != null) _gateClampLRest = _gateClampL.localRotation;
            if (_gateClampR != null) _gateClampRRest = _gateClampR.localRotation;
            if (_browL != null) _browLRest = _browL.localRotation;
            if (_browR != null) _browRRest = _browR.localRotation;

            for (var i = 0; i < 3; i++)
            {
                _relayPips[i] = FindPart($"Craft_RelayPip_{i}");
                _relayPipRenderers[i] = _relayPips[i] != null
                    ? _relayPips[i].GetComponentsInChildren<Renderer>(true)
                    : System.Array.Empty<Renderer>();
            }

            if (_eyeL != null && _eyeR != null && kind == CraftEnemyVisualKind.RattleBoss)
            {
                var list = new System.Collections.Generic.List<Renderer>(4);
                foreach (var r in _eyeL.GetComponentsInChildren<Renderer>(true))
                    if (r.name.Contains("EyeGlow")) list.Add(r);
                foreach (var r in _eyeR.GetComponentsInChildren<Renderer>(true))
                    if (r.name.Contains("EyeGlow")) list.Add(r);
                _bossEyeRenderers = list.ToArray();
            }

            if (_relayCore != null)
            {
                var list = new System.Collections.Generic.List<Renderer>(2);
                foreach (var r in _relayCore.GetComponentsInChildren<Renderer>(true))
                    if (r.name.Contains("RelayCrystal")) list.Add(r);
                _relayCrystalRenderers = list.ToArray();
            }

            // World 2 Perforation Warden & World 3 Magnet Marsh Boss (shared articulated WorldBossExam rig)
            _wardenTorso = FindPart("Craft_WardenTorso") ?? FindPart("Craft_MagnetTorso");
            _wardenHead = FindPart("Craft_WardenHead") ?? FindPart("Craft_MagnetHead");
            _wardenArmL = FindPart("Craft_WardenArm_L") ?? FindPart("Craft_MagnetArm_L");
            _wardenArmR = FindPart("Craft_WardenArm_R") ?? FindPart("Craft_MagnetArm_R");
            _wardenFistL = FindPart("Craft_WardenFist_L") ?? FindPart("Craft_MagnetClaw_L");
            _wardenFistR = FindPart("Craft_WardenFist_R") ?? FindPart("Craft_MagnetClaw_R");
            _wardenStampRing = FindPart("Craft_WardenStampRing") ?? FindPart("Craft_MagnetHalo");
            _wardenCore = FindPart("Craft_WardenCore") ?? FindPart("Craft_MagnetCore");
            if (_wardenTorso != null)
            {
                _wardenTorsoRestPos = _wardenTorso.localPosition;
                _wardenTorsoRestRot = _wardenTorso.localRotation;
            }
            if (_wardenHead != null) _wardenHeadRestRot = _wardenHead.localRotation;
            if (_wardenArmL != null) _wardenArmLRest = _wardenArmL.localRotation;
            if (_wardenArmR != null) _wardenArmRRest = _wardenArmR.localRotation;
            if (_wardenFistL != null) _wardenFistLRest = _wardenFistL.localRotation;
            if (_wardenFistR != null) _wardenFistRRest = _wardenFistR.localRotation;

            for (var i = 0; i < _wardenPips.Length; i++)
            {
                _wardenPips[i] = FindPart($"Craft_WardenPip_{i}") ?? FindPart($"Craft_MagnetPip_{i}");
                _wardenPipRenderers[i] = _wardenPips[i] != null
                    ? _wardenPips[i].GetComponentsInChildren<Renderer>(true)
                    : System.Array.Empty<Renderer>();
            }
            if (_wardenCore != null)
            {
                var list = new System.Collections.Generic.List<Renderer>(2);
                foreach (var r in _wardenCore.GetComponentsInChildren<Renderer>(true))
                    if (r.name.Contains("ChimeCrystal") || r.name.Contains("MagnetCoreGem")) list.Add(r);
                _wardenCoreRenderers = list.ToArray();
            }
            if (IsCampaignWorldBossKind(kind))
            {
                var list = new System.Collections.Generic.List<Renderer>(4);
                foreach (var r in _allRenderers)
                    if (r != null && (r.name.Contains("WardenEyeGlow") || r.name.Contains("MagnetEyeGlow"))) list.Add(r);
                _wardenEyeRenderers = list.ToArray();
            }
        }

        private void LateUpdate()
        {
            if (_splat == null && Time.frameCount >= _nextSplatLookupFrame)
            {
                _nextSplatLookupFrame = Time.frameCount + 4;
                var motor = FindAnyObjectByType<SplatMotor>();
                if (motor != null) _splat = motor.transform;
            }

            switch (kind)
            {
                case CraftEnemyVisualKind.ScissorsMite:
                    AnimateScissorsMite();
                    break;
                case CraftEnemyVisualKind.PinwheelOrb:
                    AnimatePinwheelOrb();
                    break;
                case CraftEnemyVisualKind.TapeRoller:
                    AnimateTapeRoller();
                    break;
                case CraftEnemyVisualKind.PencilPopper:
                    AnimatePencilPopper();
                    break;
                case CraftEnemyVisualKind.RattleBoss:
                    AnimateRattleBoss();
                    break;
                case CraftEnemyVisualKind.DoomOrb:
                    AnimateDoomOrb();
                    break;
                case CraftEnemyVisualKind.PerforationWarden:
                case CraftEnemyVisualKind.MagnetMarshBoss:
                case CraftEnemyVisualKind.BubbleBazaarBoss:
                case CraftEnemyVisualKind.ClockworkCraterBoss:
                case CraftEnemyVisualKind.FrostedFilamentBoss:
                case CraftEnemyVisualKind.EchoAtelierBoss:
                case CraftEnemyVisualKind.TideTinkerBoss:
                case CraftEnemyVisualKind.NebulaNurseryBoss:
                case CraftEnemyVisualKind.ScrapCathedralBoss:
                case CraftEnemyVisualKind.PaperObservatoryBoss:
                case CraftEnemyVisualKind.RibbonCanyonBoss:
                    AnimatePerforationWarden();
                    break;
            }

            UpdateHitFlash();
        }

        private void AnimateScissorsMite()
        {
            var t = Time.time + _phaseOffset;
            var gait = _mite != null ? _mite.CommissionedGaitWeight : 0f;
            var phase = _mite != null ? _mite.CommissionedGaitPhase : t * 4f;
            var alert = _mite != null ? _mite.AlertWeightForDiagnostics : 0f;
            var telegraph = _mite != null ? _mite.AttackTelegraphWeightForDiagnostics : 0f;
            var settle = _mite != null ? _mite.AttackSettleWeightForDiagnostics : 0f;
            var brace = telegraph * (1f - settle * 0.65f);
            var stroke = _mite != null ? _mite.AttackStrokeWeightForDiagnostics : 0f;
            var flinch = _mite != null ? _mite.ContactFlinchWeightForDiagnostics : 0f;
            var water = _mite != null ? _mite.WaterVulnerabilityWeight : 0f;
            var defeat = _mite != null ? _mite.DefeatPoseWeight : 0f;

            // Snip-snap scissor blades!
            // Idle/walk: cheerful rhythmic snipping; Telegraph: jaws open WIDE; Stroke: SNAP shut;
            // Between repeated cycles: blades visibly relax via settle so each repeat tell pops cleanly!
            var snipWalk = Mathf.Sin(phase * 1.0f) * 6f * gait + Mathf.Sin(t * 2.2f) * 3f * (1f - gait);
            // Open the blades farther during the loaded pose so the closing
            // stroke reads from the gameplay camera. Keep idle motion small.
            var openJaw = brace * 38f - stroke * 50f + water * 22f;
            // The upper blade leads the closing stroke; the lower blade follows
            // through. Keep both at the authored hinge when the strike settles.
            var hingeLead = Mathf.Sin(stroke * Mathf.PI) * 9f;
            if (_bladeTop != null)
            {
                _bladeTop.localRotation = _bladeTopRest * Quaternion.Euler(openJaw + snipWalk - hingeLead, 0f, 0f);
            }
            if (_bladeBottom != null)
            {
                _bladeBottom.localRotation = _bladeBottomRest * Quaternion.Euler(-(openJaw + snipWalk) * 0.85f, 0f, 0f);
            }

            // Alternating tripod paperclip legs!
            for (var i = 0; i < 6; i++)
            {
                if (_legs[i] == null) continue;
                var tripodA = (i == 0 || i == 2 || i == 4);
                var legPhase = phase + (tripodA ? 0f : Mathf.PI);
                var swing = Mathf.Sin(legPhase) * (24f * gait + 4f * (1f - gait));
                var lift = Mathf.Max(0f, Mathf.Sin(legPhase)) * (14f * gait);
                var side = i < 3 ? -1f : 1f;
                var defeatCurl = defeat * -32f;
                _legs[i].localRotation = _legRests[i] * Quaternion.Euler(swing + defeatCurl, 0f, side * lift);
            }

            // Body waddle, windup crouch, strike lunge, and playful stomp flatten-flip!
            if (_body != null)
            {
                var up = LocalAxis(_body, transform.up);
                var fwd = LocalAxis(_body, transform.forward);
                var bob = Mathf.Abs(Mathf.Sin(phase)) * 0.032f * gait + Mathf.Sin(t * 2.4f) * 0.012f * (1f - gait);
                var pitch = -brace * 15f + stroke * 23f - flinch * 16f - water * 8f + defeat * 68f;
                var roll = Mathf.Sin(phase) * 6f * gait + defeat * 28f;
                _body.localPosition = _bodyRestPos
                    + up * (bob - brace * 0.032f - defeat * 0.08f)
                    + fwd * (-brace * 0.085f + stroke * 0.22f);
                _body.localRotation = _bodyRestRot * Quaternion.Euler(pitch, 0f, roll);
                _body.localScale = defeat > 0.01f
                    ? ScaleAlongAxis(_body, _bodyRestScale, transform.up, 1f - defeat * 0.52f, 1f + defeat * 0.35f)
                    : _bodyRestScale;
            }

            AnimateAntennae(t, gait + alert + brace);
            AnimateGooglyEyes(brace, defeat > 0.05f);
        }

        private void AnimatePinwheelOrb()
        {
            var t = Time.time + _phaseOffset;
            var windup = _floater != null && _floater.IsWindingUpForDiagnostics;
            var diving = _floater != null && _floater.IsDivingForDiagnostics;

            // Spinning rainbow paper pinwheel rotor around the enemy's upright axis!
            if (_pinwheelRotor != null)
            {
                var spinSpeed = diving ? 1080f : windup ? 820f : 310f;
                _pinwheelRotor.Rotate(transform.up, spinSpeed * Time.deltaTime, Space.World);
            }

            // Flapping folded origami wings!
            var flapHz = windup ? 14f : diving ? 4f : 6.5f;
            var flapAmp = windup ? 22f : diving ? 8f : 18f;
            var tuckAngle = diving ? -34f : windup ? -22f : 0f;
            var flap = Mathf.Sin(t * flapHz) * flapAmp;
            if (_wingL != null)
                _wingL.localRotation = _wingLRest * Quaternion.Euler(0f, flap, tuckAngle);
            if (_wingR != null)
                _wingR.localRotation = _wingRRest * Quaternion.Euler(0f, -flap, -tuckAngle);

            // Glowing button-eye telegraph!
            if (_buttonEyeRenderers.Length > 0)
            {
                var pulse = windup || diving ? 1.4f + Mathf.Sin(Time.time * 24f) * 0.5f : 0.18f;
                var emitCol = (windup || diving ? new Color(1f, 0.36f, 0.05f) : new Color(1f, 0.42f, 0.16f)) * pulse;
                ApplyEmission(_buttonEyeRenderers, emitCol);
            }
        }

        private void AnimateTapeRoller()
        {
            var t = Time.time + _phaseOffset;
            var defeat = _roller != null ? _roller.DefeatProgressForDiagnostics : 0f;
            var aliveWeight = 1f - defeat;
            var windup = _roller != null ? _roller.WindupProgressForDiagnostics : 0f;
            var charging = _roller != null && _roller.IsChargingForDiagnostics;
            var recoil = _roller != null ? _roller.ChargeRecoilForDiagnostics : 0f;
            var rollAngle = _roller != null ? _roller.ChargeRollAngleForVisuals : 0f;

            // Spin the masking-tape wheel cleanly around its X axle (revving in place during windup!)
            if (windup > 0.01f && !charging)
            {
                _windupSpinDegrees = Mathf.Repeat(_windupSpinDegrees + (240f + windup * 640f) * Time.deltaTime, 360f);
            }
            if (_tapeWheel != null)
            {
                var totalSpin = charging ? rollAngle : _windupSpinDegrees + rollAngle;
                // Defeat tumbles the AI root; bleed the wheel's attack spin off
                // during that tumble instead of letting a popped Roller keep revving.
                var settledSpin = Mathf.LerpAngle(totalSpin, 0f, defeat);
                _tapeWheel.localRotation = _tapeWheelRest * Quaternion.AngleAxis(settledSpin, Vector3.right);
            }

            // Stationary saddle cap with expressive googly eyes stays upright & bounces with charge!
            if (_faceCap != null)
            {
                var up = LocalAxis(_faceCap, transform.up);
                var capPitch = (-windup * 18f + (charging ? 12f : 0f) + recoil * 14f) * aliveWeight + defeat * 20f;
                var capRoll = (Mathf.Sin(t * (charging ? 16f : 2.6f)) * (charging ? 5f : 3f)
                    + recoil * Mathf.Sin(t * 26f) * 14f) * aliveWeight;
                var capBob = Mathf.Abs(Mathf.Sin(t * (charging ? 14f : 2.4f)))
                    * (charging ? 0.035f : 0.014f) * aliveWeight;
                _faceCap.localPosition = _faceCapRestPos + up * capBob;
                _faceCap.localRotation = _faceCapRest * Quaternion.Euler(capPitch, capRoll, 0f);
            }

            // Fluttering craft pennant flag!
            if (_flag != null)
            {
                var flutter = Mathf.Sin(t * (charging ? 22f : 5f)) * (charging ? 16f : 7f) * aliveWeight;
                var sweepBack = (charging ? -28f : -windup * 12f) * aliveWeight;
                _flag.localRotation = _flagRest * Quaternion.Euler(sweepBack, 0f, flutter);
            }

            AnimateGooglyEyes(Mathf.Max(windup, charging ? 0.85f : 0f), defeat > 0.05f);
        }

        private void AnimatePencilPopper()
        {
            var t = Time.time + _phaseOffset;
            var windup = _spitter != null ? _spitter.WindupWeight : 0f;
            var recoil = _spitter != null ? _spitter.RecoilWeight : 0f;
            var waterHit = _spitter != null ? _spitter.WaterHitReactionWeight : 0f;
            var waterHitWobble = Mathf.Sin(t * 28f) * waterHit;
            var fireTime = _spitter != null ? _spitter.LastFireTimeForDiagnostics : -1f;
            var recoveryAge = fireTime >= 0f ? Time.time - fireTime : 1f;
            // A small spring return follows the pencil's sharp recoil.
            var rebound = recoveryAge > 0.12f && recoveryAge < 0.65f
                ? Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.12f, 0.65f, recoveryAge)) : 0f;

            // Squashing #2 yellow wooden pencil & pink eraser along its upright axis!
            if (_pencilCannon != null)
            {
                var up = LocalAxis(_pencilCannon, transform.up);
                var idleNod = Mathf.Sin(t * 2.2f) * 4f;
                // A water hit cancels the charge, then pitches and rocks the
                // visible pencil body for the duration of its stagger. Keep the
                // AI root upright so the reaction never tips its trigger/collider.
                var pitch = idleNod - windup * 24f + recoil * 30f - rebound * 7f + waterHit * 18f;
                var scaleUp = 1f - windup * 0.22f + recoil * 0.24f - rebound * 0.05f;
                var scaleRadial = 1f + windup * 0.14f - recoil * 0.10f;
                _pencilCannon.localPosition = _pencilRestPos
                    + up * (-windup * 0.07f + recoil * 0.06f - waterHit * 0.025f);
                _pencilCannon.localRotation = _pencilRestRot * Quaternion.Euler(
                    pitch,
                    Mathf.Sin(t * 1.7f) * 3f,
                    waterHit * (16f + waterHitWobble * 7f));
                _pencilCannon.localScale = ScaleAlongAxis(_pencilCannon, _pencilRestScale, transform.up, scaleUp, scaleRadial);
            }

            if (_muzzle != null)
            {
                var swell = 1f + windup * 0.55f - recoil * 0.18f;
                _muzzle.localScale = _muzzleRestScale * swell;
            }

            AnimateGooglyEyes(Mathf.Max(windup, waterHit * 0.45f), recoil > 0.35f);
        }

        private void AnimateDoomOrb()
        {
            var t = Time.time + _phaseOffset;
            var fuse = _doomOrb != null ? _doomOrb.TellWeightForDiagnostics : 0f;
            var recovering = _doomOrb != null && _doomOrb.IsRecoveringForDiagnostics;
            var staggered = _doomOrb != null && _doomOrb.IsWaterStaggeredForDiagnostics;

            if (_body != null)
            {
                var bob = Mathf.Sin(t * 2.2f) * 0.018f;
                _body.localPosition = _bodyRestPos + Vector3.up * (bob - fuse * 0.045f);
                _body.localRotation = _bodyRestRot * Quaternion.Euler(
                    Mathf.Sin(t * 1.45f) * 3f - fuse * 5f,
                    Mathf.Sin(t * 0.8f) * 4f,
                    Mathf.Sin(t * 1.9f) * (recovering ? 9f : 2f));
                var compress = 1f - fuse * 0.10f + (recovering ? Mathf.Sin(t * 14f) * 0.025f : 0f);
                _body.localScale = Vector3.Scale(_bodyRestScale, new Vector3(1f + fuse * 0.04f, compress, 1f + fuse * 0.04f));
            }

            if (_doomOrbFuse != null)
            {
                var jitter = fuse > 0.55f ? Mathf.Sin(t * 28f) * 4f : Mathf.Sin(t * 1.7f) * 2.5f;
                _doomOrbFuse.localPosition = _doomOrbFuseRestPos + Vector3.up * (fuse * 0.035f);
                _doomOrbFuse.localRotation = _doomOrbFuseRest * Quaternion.Euler(jitter, 0f, Mathf.Sin(t * 2.7f) * 3f);
            }

            if (_doomOrbFlame != null)
            {
                var pulse = 0.82f + Mathf.Sin(t * (fuse > 0f ? 22f : 4f)) * (fuse > 0f ? 0.24f : 0.08f);
                if (staggered) pulse *= 0.48f;
                _doomOrbFlame.localScale = _doomOrbFlameRestScale * pulse;
                var flameColor = staggered ? new Color(0.42f, 0.86f, 1f)
                    : fuse > 0f ? new Color(1f, 0.28f, 0.08f)
                    : new Color(1f, 0.72f, 0.22f);
                ApplyColorAndEmission(_doomOrbFlameRenderers, flameColor, flameColor * (0.55f + fuse * 1.65f));
            }

            AnimateGooglyEyes(fuse, fuse > 0.86f || staggered);
        }

        private void AnimateRattleBoss()
        {
            var t = Time.time + _phaseOffset;
            var phase = _boss != null ? _boss.CurrentPhaseForVisuals : 1;
            var hits = _boss != null ? _boss.CurrentHitsForVisuals : 0;
            var maxHits = _boss != null ? _boss.HitsToDefeatForVisuals : 3;
            var slamTel = _boss != null ? _boss.SlamTelegraphWeightForVisuals : 0f;
            var slamImpact = _boss != null ? _boss.SlamImpactWeightForVisuals : 0f;
            var weakOpen = _boss != null && _boss.IsWeakPointOpenForVisuals;
            var hitRecoil = _boss != null ? _boss.HitRecoilWeightForVisuals : 0f;
            var phaseSurge = _boss != null ? _boss.PhaseSurgeWeightForVisuals : 0f;
            var calmed = _boss != null && _boss.IsCalmedDownForVisuals;

            // Spinning back craft pinwheel escalates unmistakably across Phases 1 → 2 → 3!
            if (_backPinwheel != null)
            {
                var speed = calmed ? 70f : (160f + phase * 160f + slamTel * 420f + phaseSurge * 540f);
                _backPinwheel.Rotate(transform.forward, speed * Time.deltaTime, Space.World);
            }

            // Expressive torso breathing, slam crouch, phase-surge roar tremble, hit stagger, and calm bow!
            if (_torso != null)
            {
                var up = LocalAxis(_torso, transform.up);
                var breath = Mathf.Sin(t * (1.8f + phase * 0.45f)) * (0.035f + (phase - 1) * 0.008f);
                var crouch = -slamTel * 0.13f - slamImpact * 0.17f + phaseSurge * 0.10f - (calmed ? 0.10f : 0f);
                var pitch = -slamTel * 15f + slamImpact * 21f - hitRecoil * 24f - phaseSurge * 14f + (calmed ? 12f : 0f);
                var roll = Mathf.Sin(t * (1.2f + phase * 0.25f)) * 2.5f
                    + hitRecoil * Mathf.Sin(Time.time * 32f) * 10f
                    + phaseSurge * Mathf.Sin(Time.time * 42f) * 7f;
                _torso.localPosition = _torsoRestPos + up * (breath + crouch);
                _torso.localRotation = _torsoRestRot * Quaternion.Euler(pitch, roll, 0f);
            }

            // Head tracks Splat softly around the vertical up axis + playful nod!
            if (_head != null)
            {
                var yaw = 0f;
                if (_splat != null && !calmed)
                {
                    var localDir = transform.InverseTransformPoint(_splat.position);
                    yaw = Mathf.Clamp(Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg, -32f, 32f);
                }
                var headPitch = -slamTel * 10f + slamImpact * 12f - hitRecoil * 18f - phaseSurge * 16f + (calmed ? 14f : Mathf.Sin(t * 1.9f) * 3f);
                var headUp = LocalAxis(_head, transform.up);
                var headRight = LocalAxis(_head, transform.right);
                var targetRot = _headRestRot * Quaternion.AngleAxis(yaw, headUp) * Quaternion.AngleAxis(headPitch, headRight);
                _head.localRotation = Quaternion.Slerp(_head.localRotation, targetRot, 1f - Mathf.Exp(-8f * Time.deltaTime));
            }

            // Articulated wooden-ruler & clothespin clamp arms!
            var armLift = calmed ? -26f
                : weakOpen ? -16f
                : phaseSurge > 0.05f ? -72f * phaseSurge
                : hitRecoil > 0.05f ? -45f * hitRecoil
                : -slamTel * (114f + (phase - 1) * 8f) + slamImpact * 44f;
            var armSplay = calmed ? 44f
                : weakOpen ? 48f
                : phaseSurge > 0.05f ? 56f * phaseSurge
                : hitRecoil > 0.05f ? 40f * hitRecoil
                : 12f + (phase - 1) * 5f + slamTel * 24f;
            var armIdle = Mathf.Sin(t * (1.9f + phase * 0.35f)) * 5f;
            if (_armL != null)
            {
                var targetL = _armLRest * Quaternion.Euler(armLift + armIdle, -armSplay, 0f);
                _armL.localRotation = Quaternion.Slerp(_armL.localRotation, targetL, 1f - Mathf.Exp(-14f * Time.deltaTime));
            }
            if (_armR != null)
            {
                var targetR = _armRRest * Quaternion.Euler(armLift - armIdle, armSplay, 0f);
                _armR.localRotation = Quaternion.Slerp(_armR.localRotation, targetR, 1f - Mathf.Exp(-14f * Time.deltaTime));
            }

            // Clothespin claws spread on windup and snap inward at impact!
            var clawOpen = slamTel * 32f - slamImpact * 24f - hitRecoil * 12f + phaseSurge * 26f;
            if (weakOpen || calmed) clawOpen = -14f;
            var clawIdle = Mathf.Sin(t * 5.4f) * 2.5f * (calmed ? 0.25f : 1f);
            var clawBlend = 1f - Mathf.Exp(-16f * Time.deltaTime);
            if (_clawL != null)
            {
                _clawL.localRotation = Quaternion.Slerp(_clawL.localRotation,
                    _clawLRest * Quaternion.Euler(0f, clawOpen + clawIdle, 0f), clawBlend);
            }
            if (_clawR != null)
            {
                _clawR.localRotation = Quaternion.Slerp(_clawR.localRotation,
                    _clawRRest * Quaternion.Euler(0f, -clawOpen - clawIdle, 0f), clawBlend);
            }

            // Hinged binder-clip gate-clamp doors swing wide open around the vertical hinge axis!
            var doorOpenDeg = (weakOpen || calmed) ? 78f : (hitRecoil > 0.1f ? 52f : 8f + slamTel * 12f + phaseSurge * 18f);
            if (_gateClampL != null)
            {
                var hinge = LocalAxis(_gateClampL, transform.up);
                _gateClampL.localRotation = Quaternion.Slerp(_gateClampL.localRotation,
                    _gateClampLRest * Quaternion.AngleAxis(doorOpenDeg, hinge),
                    1f - Mathf.Exp(-12f * Time.deltaTime));
            }
            if (_gateClampR != null)
            {
                var hinge = LocalAxis(_gateClampR, transform.up);
                _gateClampR.localRotation = Quaternion.Slerp(_gateClampR.localRotation,
                    _gateClampRRest * Quaternion.AngleAxis(-doorOpenDeg, hinge),
                    1f - Mathf.Exp(-12f * Time.deltaTime));
            }

            // Expressive cardboard eyebrows (escalate fierce angle across Phases 1 → 2 → 3 -> happy arches on calm-down!)
            var browTilt = calmed ? -26f : weakOpen ? -18f : (slamTel * 18f + (phase - 1) * 8f + phaseSurge * 14f);
            if (_browL != null)
            {
                var fwd = LocalAxis(_browL, transform.forward);
                _browL.localRotation = Quaternion.Slerp(_browL.localRotation, _browLRest * Quaternion.AngleAxis(-browTilt, fwd), 10f * Time.deltaTime);
            }
            if (_browR != null)
            {
                var fwd = LocalAxis(_browR, transform.forward);
                _browR.localRotation = Quaternion.Slerp(_browR.localRotation, _browRRest * Quaternion.AngleAxis(browTilt, fwd), 10f * Time.deltaTime);
            }

            // Diegetic 3-Bulb Relay Health Pips (light up remaining clamps, pop dark as hits land!)
            var remaining = Mathf.Max(0, maxHits - hits);
            for (var i = 0; i < 3; i++)
            {
                if (_relayPipRenderers[i] == null || _relayPipRenderers[i].Length == 0) continue;
                var lit = !calmed && i < remaining;
                var pipColor = lit
                    ? (weakOpen ? new Color(0.25f, 1f, 0.95f)
                        : phase >= 3 ? new Color(1f, 0.30f, 0.22f)
                        : phase == 2 ? new Color(1f, 0.56f, 0.14f)
                        : new Color(1f, 0.78f, 0.16f))
                    : new Color(0.18f, 0.20f, 0.24f);
                var pipEmit = lit ? pipColor * (weakOpen ? 2.2f : 1.45f + phaseSurge * 0.8f) : Color.black;
                ApplyColorAndEmission(_relayPipRenderers[i], pipColor, pipEmit);
            }

            // Boss eye & relay crystal mood glow escalating across Phases 1 → 2 → 3!
            if (_bossEyeRenderers.Length > 0)
            {
                var basePhaseEye = phase >= 3 ? new Color(1f, 0.22f, 0.14f)
                    : phase == 2 ? new Color(1f, 0.50f, 0.10f)
                    : new Color(1f, 0.74f, 0.18f);
                var eyeCol = calmed ? new Color(0.32f, 0.92f, 1f)
                    : hitRecoil > 0.1f ? Color.white
                    : slamTel > 0.1f || phaseSurge > 0.1f ? new Color(1f, 0.26f, 0.08f)
                    : weakOpen ? new Color(0.35f, 0.95f, 1f)
                    : basePhaseEye;
                var eyeBoost = slamTel > 0.1f || phaseSurge > 0.1f ? 2.35f : (1.3f + (phase - 1) * 0.25f);
                ApplyColorAndEmission(_bossEyeRenderers, eyeCol, eyeCol * eyeBoost);
            }

            if (_relayCrystalRenderers.Length > 0)
            {
                // Keep the cyan relay conspicuous without driving the crystal
                // into a white bloom that washes out Rattle's cardboard silhouette.
                var pulse = weakOpen ? (1.2f + Mathf.Sin(Time.time * 14f) * 0.25f) : calmed ? 1.5f : 0.45f;
                var c = weakOpen ? new Color(0.22f, 1f, 0.96f) : calmed ? new Color(0.45f, 1f, 0.72f) : new Color(0.18f, 0.62f, 0.85f);
                ApplyColorAndEmission(_relayCrystalRenderers, c, c * pulse);
            }

            AnimateAntennae(t, 0.5f + slamTel * 2f + hitRecoil * 2.5f + phaseSurge * 2.5f);
            AnimateGooglyEyes(Mathf.Max(slamTel, phaseSurge), hitRecoil > 0.25f);
        }

        private void AnimatePerforationWarden()
        {
            var t = Time.time + _phaseOffset;
            var phase = _worldBoss != null ? _worldBoss.CurrentPhase : 1;
            var hits = _worldBoss != null ? _worldBoss.CurrentHitsForVisuals : 0;
            var maxHits = _worldBoss != null ? _worldBoss.HitsToClearForVisuals : 3;
            var slamTel = _worldBoss != null ? _worldBoss.SlamTelegraphWeightForVisuals : 0f;
            var slamImpact = _worldBoss != null ? _worldBoss.SlamImpactWeightForVisuals : 0f;
            var vulnerable = _worldBoss != null && _worldBoss.IsVulnerableForVisuals;
            var hitRecoil = _worldBoss != null ? _worldBoss.HitRecoilWeightForVisuals : 0f;
            var phaseSurge = _worldBoss != null ? _worldBoss.PhaseSurgeWeightForVisuals : 0f;
            var cleared = _worldBoss != null && _worldBoss.IsClearedForVisuals;

            // Floating perforated postage-stamp halo rotates faster across Phases 1 → 2 → 3!
            if (_wardenStampRing != null)
            {
                var ringSpeed = cleared ? 26f : (52f + phase * 44f + slamTel * 150f + phaseSurge * 220f);
                _wardenStampRing.Rotate(transform.forward, ringSpeed * Time.deltaTime, Space.World);
            }

            // Pleated origami torso breathing, slam windup rise, impact compress, and calm bow!
            if (_wardenTorso != null)
            {
                var up = LocalAxis(_wardenTorso, transform.up);
                var hover = Mathf.Sin(t * (2.0f + phase * 0.4f)) * 0.042f;
                var lift = slamTel * 0.14f - slamImpact * 0.14f + phaseSurge * 0.12f - (cleared ? 0.10f : 0f);
                var pitch = -slamTel * 12f + slamImpact * 18f - hitRecoil * 22f + (cleared ? 14f : 0f);
                var roll = Mathf.Sin(t * 1.4f) * 3f + hitRecoil * Mathf.Sin(Time.time * 32f) * 9f;
                _wardenTorso.localPosition = _wardenTorsoRestPos + up * (hover + lift);
                _wardenTorso.localRotation = _wardenTorsoRestRot * Quaternion.Euler(pitch, roll, 0f);
            }

            // Origami crown head tracks Splat softly
            if (_wardenHead != null)
            {
                var yaw = 0f;
                if (_splat != null && !cleared)
                {
                    var localDir = transform.InverseTransformPoint(_splat.position);
                    yaw = Mathf.Clamp(Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg, -34f, 34f);
                }
                var headPitch = -slamTel * 10f + slamImpact * 12f - hitRecoil * 18f + (cleared ? 18f : Mathf.Sin(t * 2.1f) * 3.5f);
                var headUp = LocalAxis(_wardenHead, transform.up);
                var headRight = LocalAxis(_wardenHead, transform.right);
                var targetRot = _wardenHeadRestRot * Quaternion.AngleAxis(yaw, headUp) * Quaternion.AngleAxis(headPitch, headRight);
                _wardenHead.localRotation = Quaternion.Slerp(_wardenHead.localRotation, targetRot, 1f - Mathf.Exp(-8f * Time.deltaTime));
            }

            // Accordion paper slam arms + brass paper-punch fists!
            var armLift = cleared ? -22f
                : vulnerable ? -12f
                : phaseSurge > 0.05f ? -76f * phaseSurge
                : hitRecoil > 0.05f ? -48f * hitRecoil
                : -slamTel * 110f + slamImpact * 46f;
            var armSplay = cleared ? 42f
                : vulnerable ? 38f
                : phaseSurge > 0.05f ? 52f * phaseSurge
                : 12f + (phase - 1) * 5f + slamTel * 22f;
            var armWave = Mathf.Sin(t * 2.2f) * 6f;
            var armBlend = 1f - Mathf.Exp(-14f * Time.deltaTime);
            if (_wardenArmL != null)
                _wardenArmL.localRotation = Quaternion.Slerp(_wardenArmL.localRotation, _wardenArmLRest * Quaternion.Euler(armLift + armWave, -armSplay, 0f), armBlend);
            if (_wardenArmR != null)
                _wardenArmR.localRotation = Quaternion.Slerp(_wardenArmR.localRotation, _wardenArmRRest * Quaternion.Euler(armLift - armWave, armSplay, 0f), armBlend);

            var fistCurl = slamTel * -20f + slamImpact * 26f;
            if (_wardenFistL != null)
                _wardenFistL.localRotation = Quaternion.Slerp(_wardenFistL.localRotation, _wardenFistLRest * Quaternion.Euler(fistCurl, 0f, 0f), armBlend);
            if (_wardenFistR != null)
                _wardenFistR.localRotation = Quaternion.Slerp(_wardenFistR.localRotation, _wardenFistRRest * Quaternion.Euler(fistCurl, 0f, 0f), armBlend);

            // Diegetic 3–4 collar pips across the campaign WorldBossExam boss
            var remaining = Mathf.Max(0, maxHits - hits);
            for (var i = 0; i < _wardenPips.Length; i++)
            {
                if (_wardenPipRenderers[i] == null || _wardenPipRenderers[i].Length == 0) continue;
                var lit = !cleared && i < remaining;
                var pipColor = lit
                    ? (vulnerable ? new Color(0.24f, 1f, 0.96f)
                        : phase >= 3 ? new Color(1f, 0.34f, 0.28f)
                        : kind == CraftEnemyVisualKind.BubbleBazaarBoss ? new Color(1f, 0.48f, 0.84f)
                        : kind == CraftEnemyVisualKind.ClockworkCraterBoss ? new Color(1f, 0.64f, 0.18f)
                        : kind == CraftEnemyVisualKind.MagnetMarshBoss ? new Color(0.32f, 1f, 0.66f)
                        : kind == CraftEnemyVisualKind.FrostedFilamentBoss ? new Color(0.42f, 0.94f, 1f)
                        : kind == CraftEnemyVisualKind.EchoAtelierBoss ? new Color(0.86f, 0.44f, 1f)
                        : kind == CraftEnemyVisualKind.TideTinkerBoss ? new Color(1f, 0.42f, 0.32f)
                        : kind == CraftEnemyVisualKind.NebulaNurseryBoss ? new Color(1f, 0.88f, 0.32f)
                        : kind == CraftEnemyVisualKind.ScrapCathedralBoss ? new Color(1f, 0.78f, 0.24f)
                        : kind == CraftEnemyVisualKind.PaperObservatoryBoss ? new Color(1f, 0.82f, 0.28f)
                        : kind == CraftEnemyVisualKind.RibbonCanyonBoss ? new Color(1f, 0.66f, 0.24f)
                        : new Color(1f, 0.82f, 0.22f))
                    : new Color(0.16f, 0.18f, 0.26f);
                ApplyColorAndEmission(_wardenPipRenderers[i], pipColor, lit ? pipColor * 1.65f : Color.black);
            }

            // World-themed resonant chest core + expressive visor eyes
            var baseCoreCol = kind == CraftEnemyVisualKind.BubbleBazaarBoss ? new Color(0.58f, 0.94f, 1f)
                : kind == CraftEnemyVisualKind.ClockworkCraterBoss ? new Color(1f, 0.62f, 0.16f)
                : kind == CraftEnemyVisualKind.MagnetMarshBoss ? new Color(0.32f, 1f, 0.66f)
                : kind == CraftEnemyVisualKind.FrostedFilamentBoss ? new Color(1f, 0.70f, 0.24f)
                : kind == CraftEnemyVisualKind.EchoAtelierBoss ? new Color(0.76f, 0.38f, 1f)
                : kind == CraftEnemyVisualKind.TideTinkerBoss ? new Color(0.28f, 0.98f, 0.88f)
                : kind == CraftEnemyVisualKind.NebulaNurseryBoss ? new Color(1f, 0.90f, 0.34f)
                : kind == CraftEnemyVisualKind.ScrapCathedralBoss ? new Color(0.42f, 0.98f, 1f)
                : kind == CraftEnemyVisualKind.PaperObservatoryBoss ? new Color(1f, 0.86f, 0.34f)
                : kind == CraftEnemyVisualKind.RibbonCanyonBoss ? new Color(1f, 0.68f, 0.22f)
                : new Color(0.24f, 0.96f, 1f);
            var baseEyeCol = kind == CraftEnemyVisualKind.BubbleBazaarBoss ? new Color(1f, 0.88f, 0.32f)
                : kind == CraftEnemyVisualKind.ClockworkCraterBoss ? new Color(1f, 0.76f, 0.18f)
                : kind == CraftEnemyVisualKind.MagnetMarshBoss ? new Color(1f, 0.86f, 0.22f)
                : kind == CraftEnemyVisualKind.FrostedFilamentBoss ? new Color(0.36f, 0.96f, 1f)
                : kind == CraftEnemyVisualKind.EchoAtelierBoss ? new Color(1f, 0.86f, 0.24f)
                : kind == CraftEnemyVisualKind.TideTinkerBoss ? new Color(1f, 0.84f, 0.24f)
                : kind == CraftEnemyVisualKind.NebulaNurseryBoss ? new Color(0.42f, 0.96f, 1f)
                : kind == CraftEnemyVisualKind.ScrapCathedralBoss ? new Color(1f, 0.88f, 0.28f)
                : kind == CraftEnemyVisualKind.PaperObservatoryBoss ? new Color(0.36f, 0.92f, 1f)
                : kind == CraftEnemyVisualKind.RibbonCanyonBoss ? new Color(0.34f, 0.96f, 0.92f)
                : new Color(0.30f, 0.96f, 1f);

            if (_wardenCoreRenderers.Length > 0)
            {
                var pulse = cleared ? 1.8f : vulnerable ? (1.5f + Mathf.Sin(Time.time * 14f) * 0.4f) : (0.75f + slamTel * 0.9f);
                var coreCol = cleared ? new Color(0.38f, 1f, 0.84f)
                    : slamTel > 0.15f ? new Color(1f, 0.56f, 0.18f)
                    : baseCoreCol;
                ApplyColorAndEmission(_wardenCoreRenderers, coreCol, coreCol * pulse);
            }
            if (_wardenEyeRenderers.Length > 0)
            {
                var eyeCol = cleared ? new Color(0.38f, 1f, 0.86f)
                    : hitRecoil > 0.1f ? Color.white
                    : slamTel > 0.1f || phaseSurge > 0.1f ? new Color(1f, 0.38f, 0.14f)
                    : phase >= 3 ? new Color(1f, 0.34f, 0.30f)
                    : baseEyeCol;
                ApplyColorAndEmission(_wardenEyeRenderers, eyeCol, eyeCol * (slamTel > 0.1f ? 2.2f : 1.5f));
            }
        }

        private void AnimateAntennae(float t, float energy)
        {
            var sway = 8f + energy * 14f;
            if (_antL != null)
                _antL.localRotation = _antLRest * Quaternion.Euler(Mathf.Sin(t * 3.4f) * sway, Mathf.Cos(t * 2.8f) * sway * 0.7f, 0f);
            if (_antR != null)
                _antR.localRotation = _antRRest * Quaternion.Euler(Mathf.Cos(t * 3.1f) * sway, -Mathf.Sin(t * 2.6f) * sway * 0.7f, 0f);
        }

        private void AnimateGooglyEyes(float focusWeight, bool forceSquint)
        {
            if (_eyeL == null && _eyeR == null) return;

            if (_blinkStartedAt < 0f && !forceSquint && focusWeight < 0.2f && Time.time >= _nextBlinkAt)
            {
                _blinkStartedAt = Time.time;
            }
            var blink = 0f;
            if (_blinkStartedAt >= 0f)
            {
                var age = Time.time - _blinkStartedAt;
                if (age >= 0.16f)
                {
                    _blinkStartedAt = -1f;
                    _nextBlinkAt = Time.time + Random.Range(2.2f, 4.6f);
                }
                else
                {
                    blink = age < 0.08f ? age / 0.08f : 1f - (age - 0.08f) / 0.08f;
                }
            }

            var squashY = (1f - blink * 0.88f) * Mathf.Lerp(1f, 0.72f, focusWeight) * (forceSquint ? 0.45f : 1f);
            if (_eyeL != null) _eyeL.localScale = ScaleAlongAxis(_eyeL, _eyeLRestScale, transform.up, squashY, 1f);
            if (_eyeR != null) _eyeR.localScale = ScaleAlongAxis(_eyeR, _eyeRRestScale, transform.up, squashY, 1f);

            // Live pupil gaze toward Splat projected cleanly onto the eye's front plane!
            if (_splat != null && (_pupilL != null || _pupilR != null))
            {
                var targetWorld = _splat.position + Vector3.up * 0.85f;
                TrackPupil(_eyeL, _pupilL, _pupilLRestPos, targetWorld, transform.right, transform.up);
                TrackPupil(_eyeR, _pupilR, _pupilRRestPos, targetWorld, transform.right, transform.up);
            }
        }

        private static void TrackPupil(Transform eye, Transform pupil, Vector3 restPos, Vector3 worldTarget, Vector3 rootRight, Vector3 rootUp)
        {
            if (eye == null || pupil == null) return;
            var toTarget = worldTarget - eye.position;
            var gx = Mathf.Clamp(Vector3.Dot(toTarget, rootRight) * 0.014f, -0.020f, 0.020f);
            var gy = Mathf.Clamp(Vector3.Dot(toTarget, rootUp) * 0.012f, -0.016f, 0.016f);
            var localRight = eye.InverseTransformDirection(rootRight).normalized;
            var localUp = eye.InverseTransformDirection(rootUp).normalized;
            var targetLocal = restPos + localRight * gx + localUp * gy;
            pupil.localPosition = Vector3.Lerp(pupil.localPosition, targetLocal, 1f - Mathf.Exp(-10f * Time.deltaTime));
        }

        private static Vector3 LocalAxis(Transform part, Vector3 worldDir)
        {
            if (part == null || part.parent == null) return Vector3.up;
            var v = part.parent.InverseTransformDirection(worldDir);
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.up;
        }

        private static Vector3 ScaleAlongAxis(Transform part, Vector3 restScale, Vector3 worldUp, float alongMul, float perpMul)
        {
            if (part == null) return restScale;
            var localUp = part.InverseTransformDirection(worldUp);
            var ax = Mathf.Abs(localUp.x);
            var ay = Mathf.Abs(localUp.y);
            var az = Mathf.Abs(localUp.z);
            if (az >= ax && az >= ay)
                return new Vector3(restScale.x * perpMul, restScale.y * perpMul, restScale.z * alongMul);
            if (ax >= ay && ax >= az)
                return new Vector3(restScale.x * alongMul, restScale.y * perpMul, restScale.z * perpMul);
            return new Vector3(restScale.x * perpMul, restScale.y * alongMul, restScale.z * perpMul);
        }

        private void UpdateHitFlash()
        {
            if (!_flashDirty) return;
            EnsurePropertyBlock();
            var active = Time.time < _flashUntil;
            if (active && !_hitFlashApplied)
            {
                // Snapshot the current renderer-level block immediately before
                // the first flash. Clearing the overlay later restores the
                // authored material emissions (which can differ per material
                // slot) and any unrelated properties already in the block.
                for (var i = 0; i < _allRenderers.Length; i++)
                {
                    var renderer = _allRenderers[i];
                    if (renderer == null) continue;
                    var restBlock = _hitFlashRestBlocks[i];
                    restBlock.Clear();
                    renderer.GetPropertyBlock(restBlock);
                }

                _hitFlashApplied = true;
            }

            if (!active)
            {
                if (_hitFlashApplied)
                {
                    for (var i = 0; i < _allRenderers.Length; i++)
                    {
                        var renderer = _allRenderers[i];
                        if (renderer != null && _hitFlashWasModified[i])
                        {
                            renderer.SetPropertyBlock(_hitFlashRestBlocks[i]);
                        }

                        _hitFlashWasModified[i] = false;
                    }

                    _hitFlashApplied = false;
                }

                _flashDirty = false;
                return;
            }

            var emit = _flashColor * 1.4f;
            for (var i = 0; i < _allRenderers.Length; i++)
            {
                var r = _allRenderers[i];
                if (r == null) continue;
                // Don't overwrite boss diegetic bulbs / eyes / relay crystal / chime gems
                if (kind == CraftEnemyVisualKind.RattleBoss
                    && (r.name.Contains("PipBulb") || r.name.Contains("EyeGlow") || r.name.Contains("RelayCrystal")))
                    continue;
                if (IsCampaignWorldBossKind(kind)
                    && (r.name.Contains("WardenPipGem") || r.name.Contains("WardenEyeGlow") || r.name.Contains("ChimeCrystal")
                        || r.name.Contains("MagnetPipGem") || r.name.Contains("MagnetEyeGlow") || r.name.Contains("MagnetCoreGem")))
                    continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionColorId, emit);
                r.SetPropertyBlock(_mpb);
                _hitFlashWasModified[i] = true;
            }
        }

        private void ApplyEmission(Renderer[] renderers, Color emission)
        {
            EnsurePropertyBlock();
            if (renderers == null) return;
            for (var i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionColorId, emission);
                r.SetPropertyBlock(_mpb);
            }
        }

        private void ApplyColorAndEmission(Renderer[] renderers, Color baseColor, Color emission)
        {
            EnsurePropertyBlock();
            if (renderers == null) return;
            for (var i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, baseColor);
                _mpb.SetColor(EmissionColorId, emission);
                r.SetPropertyBlock(_mpb);
            }
        }

        private void EnsurePropertyBlock()
        {
            // Some runtime-attached enemy animators can reach their visual update
            // path before their cached property block is ready. Keep every MPB
            // writer safe for those late-bound instances.
            _mpb ??= new MaterialPropertyBlock();
        }

        private Transform FindPart(string partName)
        {
            var all = GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < all.Length; i++)
            {
                if (all[i].name == partName) return all[i];
            }
            return null;
        }
    }
}
