using System.Collections.Generic;
using SpaceAndCrafts.Core;
using UnityEngine;

namespace SpaceAndCrafts.Audio
{
    /// <summary>Sound identity for the handmade craft foes in Rainbow Kingdom.</summary>
    public enum CraftEnemyAudioFamily
    {
        Mite,
        Spitter,
        Floater,
        Roller,
        DoomOrb,
        ButtonBoltGuard
    }

    /// <summary>
    /// Gameplay & UI SFX player. Loads layered WAV clips from Resources/Audio/Sfx
    /// with procedural fallback, subtle pitch variance, pickup streak chimes,
    /// surface-aware footstep nuance, and persistent volume scaling.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class TempSfxPlayer : MonoBehaviour
    {
        private const int MaximumPitchedVoiceSources = 8;

        public static TempSfxPlayer Instance { get; private set; }

        public int JumpCuePlayCountForDiagnostics { get; private set; }
        public int LandCuePlayCountForDiagnostics { get; private set; }
        public int GroundPoundCuePlayCountForDiagnostics { get; private set; }
        public int FootstepCuePlayCountForDiagnostics { get; private set; }
        public int RelayHitCuePlayCountForDiagnostics { get; private set; }
        public int WaterHitCuePlayCountForDiagnostics { get; private set; }
        public int OuchCuePlayCountForDiagnostics { get; private set; }
        public bool HasMovementCueClipsForDiagnostics => _jump != null && _land != null && _foot != null;
        public bool AudioSourceReadyForDiagnostics => _source != null;
        public bool HasRattleCuesForDiagnostics => _rattleWarning != null
            && _rattleRelayOpen != null && _rattleRelayHit != null;

        private AudioSource _source;
        private readonly List<AudioSource> _pitchedVoiceSources = new();
        private AudioClip _collect;
        private AudioClip _collectSpring;
        private AudioClip _collectDish;
        private AudioClip _collectCrystal;
        private AudioClip _craft;
        private AudioClip _boing;
        private AudioClip _toast;
        private AudioClip _complete;
        private AudioClip _spaceshipUnlock;
        private AudioClip _jump;
        private AudioClip _land;
        private AudioClip _splash;
        private AudioClip _pingline;
        private AudioClip _magnet;
        private AudioClip _bubble;
        private AudioClip _clockwork;
        private AudioClip _heatTape;
        private AudioClip _boomDish;
        private AudioClip _vacuum;
        private AudioClip _starSeed;
        private AudioClip _glassSail;
        private AudioClip _foot;
        private AudioClip _warn;
        private AudioClip _slam;
        private AudioClip _ouch;
        private AudioClip _expose;
        private AudioClip _relayHit;
        private AudioClip _rattleWarning;
        private AudioClip _rattleRelayOpen;
        private AudioClip _rattleRelayHit;
        private AudioClip _uiHover;
        private AudioClip _uiClick;
        private AudioClip _uiBack;
        private AudioClip _enemyBonk;
        private int _collectStreak;
        private float _lastCollectTime = -99f;
        private readonly List<AudioClip> _generatedClips = new();
        private readonly AudioClip[] _familyTells = new AudioClip[6];
        // Craft pieces use a fixed eight-note palette. Cache these generated
        // clips so repeated builds reuse the same audio assets instead of
        // allocating an AudioClip on every weld event.
        private readonly AudioClip[] _weldSnaps = new AudioClip[8];
        private readonly AudioClip[] _spectrumChannels = new AudioClip[3];
        private AudioClip _spectrumComplete;

        public static TempSfxPlayer Ensure()
        {
            if (Instance != null)
            {
                return Instance;
            }

            var existing = FindAnyObjectByType<TempSfxPlayer>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            var go = new GameObject("SYS_SfxPlayer");
            return go.AddComponent<TempSfxPlayer>();
        }

        private void Awake()
        {
            Instance = this;
            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;

            var firstPitchedVoice = gameObject.AddComponent<AudioSource>();
            ConfigurePitchedVoiceSource(firstPitchedVoice);
            _pitchedVoiceSources.Add(firstPitchedVoice);

            _collect = LoadOrTone("Audio/Sfx/SFX_Collect", "SFX_Collect", 880f, 0.08f, 0.25f);
            // The three Arrival components form a small rising C-major motif.
            // Separate harmonic profiles make the spring feel bouncy, the dish
            // metallic, and the crystal clear without adding more HUD noise.
            _collectSpring = TrackGenerated(MakeCollectChime("SFX_Collect_Spring", 523.25f, 0.16f, 2.02f, 3.01f, 0.22f, 0.08f, 18f));
            _collectDish = TrackGenerated(MakeCollectChime("SFX_Collect_Dish", 659.25f, 0.20f, 2.76f, 5.42f, 0.26f, 0.12f, 20f));
            _collectCrystal = TrackGenerated(MakeCollectChime("SFX_Collect_Crystal", 783.99f, 0.28f, 2f, 3.01f, 0.30f, 0.15f, 11f));
            _craft = LoadOrTone("Audio/Sfx/SFX_Craft", "SFX_Craft", 523.25f, 0.18f, 0.3f);
            _boing = LoadOrTone("Audio/Sfx/SFX_Boing", "SFX_Boing", 220f, 0.16f, 0.45f, 440f);
            _toast = LoadOrTone("Audio/Sfx/SFX_Toast", "SFX_Toast", 660f, 0.05f, 0.15f);
            _complete = LoadOrTone("Audio/Sfx/SFX_Complete", "SFX_Complete", 392f, 0.28f, 0.35f, 784f);
            _spaceshipUnlock = TrackGenerated(MakeCollectChime("SFX_SpaceshipUnlock", 659.25f,
                0.42f, 2f, 3.01f, 0.34f, 0.14f, 12f));
            _jump = LoadOrTone("Audio/Sfx/SFX_Jump", "SFX_Jump", 320f, 0.07f, 0.22f, 520f);
            _land = LoadOrTone("Audio/Sfx/SFX_Land", "SFX_Land", 180f, 0.06f, 0.28f, 90f);
            _splash = Resources.Load<AudioClip>("Audio/Sfx/SFX_Splash");
            if (_splash == null) _splash = TrackGenerated(MakeSplash("SFX_Splash_Fallback"));
            _pingline = Resources.Load<AudioClip>("Audio/Sfx/SFX_Pingline");
            if (_pingline == null) _pingline = TrackGenerated(MakePingline("SFX_Pingline_TwoNote"));
            _magnet = Resources.Load<AudioClip>("Audio/Sfx/SFX_Magnet");
            _bubble = Resources.Load<AudioClip>("Audio/Sfx/SFX_Bubble");
            _clockwork = Resources.Load<AudioClip>("Audio/Sfx/SFX_Clockwork");
            _heatTape = Resources.Load<AudioClip>("Audio/Sfx/SFX_HeatTape");
            _boomDish = Resources.Load<AudioClip>("Audio/Sfx/SFX_BoomDish");
            _vacuum = Resources.Load<AudioClip>("Audio/Sfx/SFX_Vacuum");
            _starSeed = Resources.Load<AudioClip>("Audio/Sfx/SFX_StarSeed");
            _glassSail = Resources.Load<AudioClip>("Audio/Sfx/SFX_GlassSail");
            _foot = LoadOrTone("Audio/Sfx/SFX_Foot", "SFX_Foot", 140f, 0.035f, 0.18f);
            _warn = LoadOrTone("Audio/Sfx/SFX_Warn", "SFX_Warn", 240f, 0.12f, 0.28f, 180f);
            for (var i = 0; i < _familyTells.Length; i++)
                _familyTells[i] = TrackGenerated(MakeCombatTell(i));
            _slam = LoadOrTone("Audio/Sfx/SFX_Slam", "SFX_Slam", 90f, 0.14f, 0.4f, 60f);
            _ouch = LoadOrTone("Audio/Sfx/SFX_Ouch", "SFX_Ouch", 420f, 0.09f, 0.28f, 180f);
            _expose = LoadOrTone("Audio/Sfx/SFX_Expose", "SFX_Expose", 480f, 0.14f, 0.28f, 720f);
            _relayHit = TrackGenerated(MakeCollectChime("SFX_RelayHit", 587.33f, 0.22f,
                2f, 3.01f, 0.34f, 0.16f, 13f));
            _uiHover = LoadOrTone("Audio/Sfx/SFX_UiHover", "SFX_UiHover", 880f, 0.035f, 0.16f);
            _uiClick = LoadOrTone("Audio/Sfx/SFX_UiClick", "SFX_UiClick", 740f, 0.06f, 0.22f, 980f);
            _uiBack = LoadOrTone("Audio/Sfx/SFX_UiBack", "SFX_UiBack", 680f, 0.06f, 0.20f, 460f);
            _enemyBonk = LoadOrTone("Audio/Sfx/SFX_EnemyBonk", "SFX_EnemyBonk", 260f, 0.14f, 0.38f, 520f);
        }

        private void OnEnable()
        {
            GameEvents.CollectibleAcquired += HandleCollect;
            GameEvents.BuildCompleted += HandleBuild;
            GameEvents.SpaceshipUnlocked += HandleSpaceshipUnlocked;
            GameEvents.LevelCompleted += HandleComplete;
        }

        private void OnDisable()
        {
            GameEvents.CollectibleAcquired -= HandleCollect;
            GameEvents.BuildCompleted -= HandleBuild;
            GameEvents.SpaceshipUnlocked -= HandleSpaceshipUnlocked;
            GameEvents.LevelCompleted -= HandleComplete;
        }

        private void OnDestroy()
        {
            for (var i = 0; i < _generatedClips.Count; i++)
            {
                if (_generatedClips[i] != null) Destroy(_generatedClips[i]);
            }
            _generatedClips.Clear();
            for (var i = 0; i < _weldSnaps.Length; i++) _weldSnaps[i] = null;
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public static void PlayUiHover()
        {
            var player = Ensure();
            if (player != null)
            {
                player.PlayPitched(player._uiHover, 0.28f, Random.Range(0.97f, 1.05f));
            }
        }

        public static void PlayUiClick()
        {
            var player = Ensure();
            if (player != null)
            {
                player.PlayPitched(player._uiClick, 0.42f, Random.Range(0.98f, 1.04f));
            }
        }

        public static void PlayUiBack()
        {
            var player = Ensure();
            if (player != null)
            {
                player.PlayPitched(player._uiBack, 0.38f, Random.Range(0.96f, 1.02f));
            }
        }

        public static void PlayEnemyBonk()
        {
            if (Instance != null)
            {
                GameEvents.RaisePlayerCaptionRequested("Craft enemy defeated", 1.1f);
                Instance.PlayPitched(Instance._enemyBonk, 0.56f, Random.Range(0.94f, 1.10f));
            }
        }

        /// <summary>Distinctive, quiet wind-up cue for an authored craft enemy family.</summary>
        public static void PlayEnemyTell(CraftEnemyAudioFamily family)
        {
            if (Instance == null) return;
            Instance.PlayEnemyFamilyCue(family, tell: true);
        }

        /// <summary>Family-specific defeat sound while retaining the shared player caption.</summary>
        public static void PlayEnemyBonk(CraftEnemyAudioFamily family)
        {
            if (Instance == null) return;
            GameEvents.RaisePlayerCaptionRequested("Craft enemy defeated", 1.1f);
            Instance.PlayEnemyFamilyCue(family, tell: false);
        }

        public static void PlayToastBlip()
        {
            if (Instance != null)
            {
                Instance.Play(Instance._toast, 0.36f);
            }
        }

        public static void PlayBoing()
        {
            if (Instance != null)
            {
                Instance.PlayPitched(Instance._boing, 0.62f, Random.Range(0.96f, 1.06f));
            }
        }

        public static void PlayJump()
        {
            if (Instance != null)
            {
                Instance.JumpCuePlayCountForDiagnostics++;
                Instance.PlayPitched(Instance._jump, 0.36f, Random.Range(0.94f, 1.08f));
            }
        }

        public static void PlayLand()
        {
            if (Instance != null)
            {
                Instance.LandCuePlayCountForDiagnostics++;
                Instance.PlayPitched(Instance._land, 0.40f, Random.Range(0.92f, 1.06f));
            }
        }

        public static void PlaySplash()
        {
            if (Instance != null)
            {
                Instance.PlayPitched(Instance._splash, 0.42f, Random.Range(0.94f, 1.06f));
            }
        }

        /// <summary>Soft splash with a light confirmation tick when water staggers a craft enemy.</summary>
        public static void PlayWaterHit()
        {
            var player = Instance;
            if (player == null) return;

            player.WaterHitCuePlayCountForDiagnostics++;
            // Keep the impact clearly distinct from the brighter, repeating spray loop.
            // Accepted hits are naturally rate-limited by enemy stagger immunity.
            player.PlayPitched(player._splash, 0.24f, 0.82f);
            player.PlayPitched(player._enemyBonk, 0.13f, 1.18f);
        }

        /// <summary>Short two-note cave signal used when the Pingline Spooler finds an anchor.</summary>
        public static void PlayPingline()
        {
            if (Instance != null) Instance.Play(Instance._pingline, 0.44f);
        }

        /// <summary>Magnetic hum-snap cue used by World 3's Junk Magnet Gauntlet.</summary>
        public static void PlayMagnet()
        {
            if (Instance != null && Instance._magnet != null) Instance.PlayPitched(Instance._magnet, 0.48f, Random.Range(0.96f, 1.04f));
        }

        /// <summary>Soap-bubble bloop + pop cue used by World 4's Paint Bubble Raft.</summary>
        public static void PlayBubble()
        {
            if (Instance != null && Instance._bubble != null) Instance.PlayPitched(Instance._bubble, 0.46f, Random.Range(0.95f, 1.06f));
        }

        /// <summary>Brass ratchet tick + spring chime cue used by World 5's Wind-Up Bridge Bug.</summary>
        public static void PlayClockwork()
        {
            if (Instance != null && Instance._clockwork != null) Instance.PlayPitched(Instance._clockwork, 0.46f, Random.Range(0.96f, 1.04f));
        }

        /// <summary>Warm whoosh-ignite cue used by World 6's Heat-Tape Torch.</summary>
        public static void PlayHeatTape()
        {
            if (Instance != null && Instance._heatTape != null) Instance.PlayPitched(Instance._heatTape, 0.46f, Random.Range(0.95f, 1.05f));
        }

        /// <summary>Parabolic sonic-dish pulse cue used by World 7's Boom-Dish Redirector.</summary>
        public static void PlayBoomDish()
        {
            if (Instance != null && Instance._boomDish != null) Instance.PlayPitched(Instance._boomDish, 0.48f, Random.Range(0.96f, 1.04f));
        }

        /// <summary>Breezy suction-swirl cue used by World 8's Vacuum Skimmer.</summary>
        public static void PlayVacuum()
        {
            if (Instance != null && Instance._vacuum != null) Instance.PlayPitched(Instance._vacuum, 0.46f, Random.Range(0.96f, 1.04f));
        }

        /// <summary>Cosmic star-seed bloom arpeggio used by World 9's Star-Seed Planter.</summary>
        public static void PlayStarSeed()
        {
            if (Instance != null && Instance._starSeed != null) Instance.PlayPitched(Instance._starSeed, 0.46f, Random.Range(0.96f, 1.04f));
        }

        /// <summary>Crystalline stained-glass shield parry ring used by World 10's Glass-Sail Shield.</summary>
        public static void PlayGlassSail()
        {
            if (Instance != null && Instance._glassSail != null) Instance.PlayPitched(Instance._glassSail, 0.48f, Random.Range(0.96f, 1.04f));
        }

        /// <summary>Scale the landing cue to the measured impact without generating a new sound.</summary>
        public static void PlayLandImpact(float impactSpeed, bool groundPound = false)
        {
            if (Instance == null) return;
            Instance.LandCuePlayCountForDiagnostics++;
            var weight = Mathf.InverseLerp(2f, 14f, Mathf.Clamp(impactSpeed, 0f, 28f));
            var volume = Mathf.Lerp(0.20f, 0.52f, weight) + (groundPound ? 0.08f : 0f);
            var pitch = Mathf.Lerp(1.08f, 0.86f, weight) * Random.Range(0.96f, 1.04f);
            Instance.PlayPitched(Instance._land, Mathf.Clamp(volume, 0.20f, 0.60f), pitch);
            if (groundPound)
            {
                Instance.GroundPoundCuePlayCountForDiagnostics++;
                // Layer the low slam beneath the ordinary contact transient so
                // a ground-pound still reads as a landing, with extra weight.
                Instance.Play(Instance._slam, Mathf.Lerp(0.28f, 0.54f, weight));
            }
        }

        public static void PlayFootstep()
        {
            if (Instance != null)
            {
                Instance.FootstepCuePlayCountForDiagnostics++;
                Instance.PlayPitched(Instance._foot, 0.24f, EstimateSurfaceFootstepPitch() * Random.Range(0.92f, 1.10f));
            }
        }

        public static void PlayWarn()
        {
            PlayWarn("Craft enemy attack incoming");
        }

        public static void PlayWarn(string caption)
        {
            PlayWarn(caption, 1.1f);
        }

        public static void PlayWarn(string caption, float captionDuration)
        {
            if (Instance != null)
            {
                if (!string.IsNullOrWhiteSpace(caption))
                {
                    GameEvents.RaiseUrgentPlayerCaptionRequested(caption, captionDuration);
                }

                Instance.Play(Instance._warn, 0.48f);
            }
        }

        public static void PlayWarn(string caption, float captionDuration, CraftEnemyAudioFamily family)
        {
            if (Instance == null) return;
            if (!string.IsNullOrWhiteSpace(caption))
            {
                GameEvents.RaiseUrgentPlayerCaptionRequested(caption, captionDuration);
            }
            Instance.PlayEnemyFamilyCue(family, tell: true);
        }

        public static void PlaySlam()
        {
            PlaySlam("Craft enemy slams the ground");
        }

        public static void PlaySlam(string caption)
        {
            if (Instance != null)
            {
                if (!string.IsNullOrWhiteSpace(caption))
                {
                    GameEvents.RaiseUrgentPlayerCaptionRequested(caption, 1.1f);
                }

                Instance.PlayPitched(Instance._slam, 0.60f, Random.Range(0.93f, 1.05f));
            }
        }

        public static void PlayOuch()
        {
            if (Instance != null)
            {
                GameEvents.RaisePlayerCaptionRequested("Craft enemy hits Splat", 1.1f);
                Instance.OuchCuePlayCountForDiagnostics++;
                Instance.PlayPitched(Instance._ouch, 0.46f, Random.Range(0.95f, 1.07f));
            }
        }

        /// <summary>Three distinct channel notes and a resolving completion cue.</summary>
        public static void PlaySpectrumChannel(int channel, bool complete)
        {
            if (channel < 0 || channel >= 3) return;
            var player = Ensure();
            if (player == null) return;
            string[] names = { "Circle", "Triangle", "Diamond" };
            float[] notes = { 523.25f, 659.25f, 783.99f };
            if (player._spectrumChannels[channel] == null)
                player._spectrumChannels[channel] = player.TrackGenerated(MakeCollectChime(
                    "SFX_Spectrum_" + names[channel], notes[channel], .20f, 2f, 3.01f, .24f, .08f, 15f));
            player.Play(player._spectrumChannels[channel], .42f);
            GameEvents.RaisePlayerCaptionRequested(names[channel] + " channel rings", 1.5f);
            if (!complete) return;
            if (player._spectrumComplete == null)
                player._spectrumComplete = player.TrackGenerated(MakeCollectChime(
                    "SFX_SpectrumComplete", 392f, .48f, 1.25f, 1.5f, .30f, .14f, 10f));
            player.Play(player._spectrumComplete, .50f);
            GameEvents.RaisePlayerCaptionRequested("Spectrum Terrace restored", 2f);
        }

        public static void PlayRattleWarning()
        {
            if (Instance == null) return;
            GameEvents.RaiseUrgentPlayerCaptionRequested("Rattle winds up to slam", 1.1f);
            if (Instance._rattleWarning == null)
                Instance._rattleWarning = Instance.TrackGenerated(MakeRattleCue(0));
            Instance.Play(Instance._rattleWarning, .58f);
        }

        public static void PlayRattleRelayOpen()
        {
            if (Instance == null) return;
            GameEvents.RaiseUrgentPlayerCaptionRequested("Rattle relay opens", 1.1f);
            if (Instance._rattleRelayOpen == null)
                Instance._rattleRelayOpen = Instance.TrackGenerated(MakeRattleCue(1));
            Instance.Play(Instance._rattleRelayOpen, .52f);
        }

        public static void PlayRattleRelayHit()
        {
            if (Instance == null) return;
            GameEvents.RaisePlayerCaptionRequested("Rattle relay struck", 1.2f);
            Instance.RelayHitCuePlayCountForDiagnostics++;
            if (Instance._rattleRelayHit == null)
                Instance._rattleRelayHit = Instance.TrackGenerated(MakeRattleCue(2));
            Instance.Play(Instance._rattleRelayHit, .66f);
        }

        // Inharmonic metal modes and a swept mechanical body distinguish the
        // warning, relay opening and confirmed strike without layering sources.
        private static AudioClip MakeRattleCue(int kind)
        {
            const int rate = 22050;
            float duration = kind == 0 ? .55f : kind == 1 ? .42f : .48f;
            var samples = new float[(int)(rate * duration)];
            double phase = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                float u = t / duration;
                float frequency = kind == 0 ? Mathf.Lerp(165f, 92f, u)
                    : kind == 1 ? Mathf.Lerp(330f, 660f, u) : Mathf.Lerp(210f, 115f, u);
                phase += 2.0 * System.Math.PI * frequency / rate;
                double body = System.Math.Sin(phase) * .48
                    + System.Math.Sin(phase * 2.71) * .22
                    + System.Math.Sin(phase * 4.13) * .12;
                float envelope = Mathf.Min(1f, t * 90f) * Mathf.Exp(-u * (kind == 0 ? 1.5f : 3f))
                    * Mathf.Clamp01((1f - u) * 12f);
                float ratchet = kind == 0 ? .65f + .35f * Mathf.Cos(u * Mathf.PI * 18f) : 1f;
                samples[i] = (float)body * envelope * ratchet;
            }
            var clip = AudioClip.Create("SFX_Rattle_" + kind, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public static void PlayExpose()
        {
            if (Instance != null)
            {
                GameEvents.RaiseUrgentPlayerCaptionRequested("Weak point exposed", 1.1f);
                Instance.Play(Instance._expose, 0.52f);
            }
        }

        public static void PlayRelayHit()
        {
            if (Instance != null)
            {
                GameEvents.RaisePlayerCaptionRequested("Boss relay hit", 1.2f);
                Instance.RelayHitCuePlayCountForDiagnostics++;
                Instance.Play(Instance._relayHit, 0.66f);
                Instance.PlayPitched(Instance._enemyBonk, 0.42f, 1.15f);
            }
        }

        /// <summary>
        /// Ascending weld chirp for craft piece snaps. Big craft stinger stays on BuildCompleted.
        /// </summary>
        public static void PlayWeldSnap(int pieceIndex)
        {
            if (Instance == null)
            {
                return;
            }

            var step = Mathf.Clamp(pieceIndex, 0, 7);
            var clip = Instance._weldSnaps[step];
            if (clip == null)
            {
                var freq = 392f * Mathf.Pow(2f, step / 12f);
                clip = Instance.TrackGenerated(MakeCollectChime($"SFX_Weld_{step}", freq, 0.14f, 2f, 3.01f, 0.28f, 0.10f, 16f));
                Instance._weldSnaps[step] = clip;
            }
            Instance.Play(clip, 0.44f);
        }

        private void HandleCollect(Gameplay.CollectibleDefinition definition)
        {
            var now = Time.unscaledTime;
            if (now - _lastCollectTime < 6f)
            {
                _collectStreak = Mathf.Min(_collectStreak + 1, 6);
            }
            else
            {
                _collectStreak = 0;
            }

            _lastCollectTime = now;
            var streakPitch = Mathf.Pow(2f, _collectStreak / 12f);

            var clip = definition != null
                ? (definition.Id switch
                {
                    "component_spring" => _collectSpring,
                    "component_metal_dish" => _collectDish,
                    "component_power_crystal" => _collectCrystal,
                    _ => null
                })
                : null;
            if (clip != null)
            {
                Play(clip, 0.48f);
                PlayPitched(_collect, 0.28f, Mathf.Clamp(streakPitch, 1f, 1.35f));
            }
            else
            {
                PlayPitched(_collect, 0.48f, Mathf.Clamp(streakPitch, 1f, 1.5f));
            }
        }

        private void HandleBuild(string _)
        {
            Play(_craft, 0.58f);
            var music = FindAnyObjectByType<WorldMusicDirector>();
            if (music != null)
            {
                music.PlayCraftStinger();
            }
        }

        private void HandleComplete()
        {
            Play(_complete, 0.65f);
            var music = FindAnyObjectByType<WorldMusicDirector>();
            if (music != null)
            {
                music.PlayCompleteStinger();
            }
        }

        private void HandleSpaceshipUnlocked(string _)
        {
            // Separate the King's ship reveal from the level-complete stinger
            // that follows the short reveal hold in the ending sequence.
            Play(_spaceshipUnlock, 0.58f);
        }

        private void Play(AudioClip clip, float volume)
        {
            if (clip == null || _source == null)
            {
                return;
            }

            var scaled = volume * AudioPreferences.EffectiveSfxGain;
            if (scaled <= 0.0001f)
            {
                return;
            }

            _source.PlayOneShot(clip, scaled);
        }

        private void PlayPitched(AudioClip clip, float volume, float pitch)
        {
            if (clip == null)
            {
                return;
            }

            var target = AcquirePitchedVoiceSource();
            if (target == null)
            {
                // Preserve the cue at neutral pitch if an unusual burst exhausts
                // the small dedicated pool. The unpitched source is never retuned.
                Play(clip, volume);
                return;
            }

            var scaled = volume * AudioPreferences.EffectiveSfxGain;
            if (scaled <= 0.0001f)
            {
                return;
            }

            target.pitch = Mathf.Clamp(pitch, 0.7f, 1.6f);
            target.PlayOneShot(clip, scaled);
        }

        private void PlayEnemyFamilyCue(CraftEnemyAudioFamily family, bool tell)
        {
            var familyIndex = (int)family;
            if (tell && familyIndex >= 0 && familyIndex < _familyTells.Length
                && _familyTells[familyIndex] != null)
            {
                Play(_familyTells[familyIndex], 0.30f);
                return;
            }
            AudioClip clip;
            float volume;
            float pitch;

            // Reuse the game's own small SFX palette. Each family keeps a clear
            // timbre even when several craft enemies share a combat encounter.
            switch (family)
            {
                case CraftEnemyAudioFamily.Mite:
                    clip = _boing;
                    volume = tell ? 0.26f : 0.46f;
                    pitch = tell ? 1.22f : 0.96f;
                    break;
                case CraftEnemyAudioFamily.Spitter:
                    clip = tell ? _warn : _splash;
                    volume = tell ? 0.30f : 0.46f;
                    pitch = tell ? 1.12f : 1.02f;
                    break;
                case CraftEnemyAudioFamily.Floater:
                    clip = _expose;
                    volume = tell ? 0.28f : 0.44f;
                    pitch = tell ? 1.18f : 0.94f;
                    break;
                case CraftEnemyAudioFamily.Roller:
                    clip = _slam;
                    volume = tell ? 0.24f : 0.50f;
                    pitch = tell ? 1.20f : 0.90f;
                    break;
                case CraftEnemyAudioFamily.DoomOrb:
                    clip = tell ? _warn : _slam;
                    volume = tell ? 0.28f : 0.52f;
                    pitch = tell ? 0.82f : 0.78f;
                    break;
                case CraftEnemyAudioFamily.ButtonBoltGuard:
                    clip = _craft;
                    volume = tell ? 0.26f : 0.48f;
                    pitch = tell ? 0.92f : 0.84f;
                    break;
                default:
                    clip = _enemyBonk;
                    volume = tell ? 0.30f : 0.56f;
                    pitch = 1f;
                    break;
            }

            PlayPitched(clip, volume, pitch * Random.Range(0.98f, 1.02f));
        }

        // Short, distinct attack signals made from the project's own synthesis
        // palette. A soft envelope avoids clicks when cues overlap.
        private static AudioClip MakeCombatTell(int family)
        {
            const int rate = 22050;
            var duration = 0.20f + (family % 3) * 0.025f;
            var samples = new float[(int)(rate * duration)];
            var starts = new[] { 520f, 720f, 390f, 180f, 240f, 330f, 610f };
            var ends = new[] { 760f, 440f, 620f, 125f, 175f, 495f, 350f };
            double phase = 0;
            for (var i = 0; i < samples.Length; i++)
            {
                var t = (float)i / samples.Length;
                var frequency = Mathf.Lerp(starts[family], ends[family], t);
                phase += 2.0 * System.Math.PI * frequency / rate;
                var envelope = Mathf.Min(1f, t * 28f) * (1f - t) * (1f - t);
                var pulse = 0.72f + 0.28f * Mathf.Cos(t * Mathf.PI * (4 + family * 2));
                samples[i] = (float)(System.Math.Sin(phase) + 0.24 * System.Math.Sin(phase * 2.01))
                    * envelope * pulse * 0.65f;
            }
            var clip = AudioClip.Create("SFX_CombatTell_" + family, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private AudioSource AcquirePitchedVoiceSource()
        {
            for (var i = 0; i < _pitchedVoiceSources.Count; i++)
            {
                var source = _pitchedVoiceSources[i];
                if (source != null && !source.isPlaying)
                {
                    return source;
                }
            }

            if (_pitchedVoiceSources.Count >= MaximumPitchedVoiceSources)
            {
                return null;
            }

            var created = gameObject.AddComponent<AudioSource>();
            ConfigurePitchedVoiceSource(created);
            _pitchedVoiceSources.Add(created);
            return created;
        }

        private static void ConfigurePitchedVoiceSource(AudioSource source)
        {
            if (source == null) return;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.loop = false;
            source.pitch = 1f;
        }

        private static float EstimateSurfaceFootstepPitch()
        {
            var motor = FindAnyObjectByType<Player.SplatMotor>();
            if (motor == null)
            {
                return 1f;
            }

            if (Physics.Raycast(motor.transform.position + Vector3.up * 0.25f, Vector3.down, out var hit, 1.2f, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider != null)
            {
                var n = hit.collider.name.ToLowerInvariant();
                if (n.Contains("wood") || n.Contains("bridge") || n.Contains("plank")) return 0.92f;
                if (n.Contains("stone") || n.Contains("slate") || n.Contains("cliff") || n.Contains("courtyard") || n.Contains("gateway")) return 1.14f;
                if (n.Contains("metal") || n.Contains("boing") || n.Contains("site")) return 1.26f;
                if (n.Contains("grass") || n.Contains("meadow") || n.Contains("terrain") || n.Contains("glade")) return 0.98f;
            }

            return 1f;
        }

        private AudioClip LoadOrTone(
            string resourcePath, string name, float freq, float duration, float volume, float slideTo = -1f)
        {
            var clip = Resources.Load<AudioClip>(resourcePath);
            return clip != null ? clip : TrackGenerated(MakeTone(name, freq, duration, volume, slideTo));
        }

        private AudioClip TrackGenerated(AudioClip clip)
        {
            if (clip != null) _generatedClips.Add(clip);
            return clip;
        }

        private static AudioClip MakeTone(string name, float freq, float duration, float volume, float slideTo = -1f)
        {
            const int sampleRate = 22050;
            var samples = Mathf.CeilToInt(sampleRate * duration);
            var data = new float[samples];
            for (var i = 0; i < samples; i++)
            {
                var t = i / (float)sampleRate;
                var f = slideTo > 0f ? Mathf.Lerp(freq, slideTo, t / duration) : freq;
                var envelope = Mathf.Clamp01(1f - t / duration);
                envelope *= envelope;
                data[i] = Mathf.Sin(2f * Mathf.PI * f * t) * volume * envelope;
            }

            var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeSplash(string name)
        {
            const int sampleRate = 22050;
            const float duration = 0.32f;
            var samples = Mathf.CeilToInt(sampleRate * duration);
            var data = new float[samples];
            uint randomState = 0x4f1bbcdcu;
            var filteredNoise = 0f;
            for (var i = 0; i < samples; i++)
            {
                var t = i / (float)sampleRate;
                randomState = randomState * 1664525u + 1013904223u;
                var whiteNoise = ((randomState >> 8) / 8388607.5f) - 1f;
                filteredNoise += (whiteNoise - filteredNoise) * 0.22f;
                var fade = Mathf.Clamp01(1f - t / duration);
                var envelope = fade * fade;
                var bubblePhase = 2f * Mathf.PI * (255f * t - 210f * t * t);
                var bubble = Mathf.Sin(bubblePhase) * Mathf.Exp(-18f * t) * 0.12f;
                data[i] = (filteredNoise * 0.26f + bubble) * envelope;
            }

            var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakePingline(string name)
        {
            const int sampleRate = 22050;
            const float duration = 0.34f;
            const float noteLength = 0.105f;
            const float gap = 0.035f;
            const float first = 587.33f;
            const float second = 880f;
            var samples = Mathf.CeilToInt(sampleRate * duration);
            var data = new float[samples];
            for (var i = 0; i < samples; i++)
            {
                var t = i / (float)sampleRate;
                var local = t < noteLength ? t : t >= noteLength + gap ? t - noteLength - gap : -1f;
                if (local < 0f || local >= noteLength) continue;
                var freq = t < noteLength ? first : second;
                var attack = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(local / 0.009f));
                var release = Mathf.Clamp01((noteLength - local) / 0.038f);
                var envelope = attack * release * Mathf.Exp(-5f * local);
                var phase = 2f * Mathf.PI * freq * local;
                data[i] = (Mathf.Sin(phase) + Mathf.Sin(phase * 2f) * 0.13f) * envelope * 0.34f;
            }

            var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeCollectChime(string name, float fundamental, float duration,
            float secondPartial, float thirdPartial, float secondWeight, float thirdWeight, float decay)
        {
            const int sampleRate = 22050;
            var samples = Mathf.CeilToInt(sampleRate * duration);
            var data = new float[samples];
            for (var i = 0; i < samples; i++)
            {
                var t = i / (float)sampleRate;
                var attack = Mathf.Clamp01(t / 0.006f);
                var fade = Mathf.Clamp01(1f - t / duration);
                var envelope = attack * fade * fade * Mathf.Exp(-decay * t);
                var phase = 2f * Mathf.PI * fundamental * t;
                var tone = Mathf.Sin(phase)
                    + Mathf.Sin(phase * secondPartial) * secondWeight
                    + Mathf.Sin(phase * thirdPartial) * thirdWeight;
                data[i] = tone * envelope * 0.42f;
            }

            var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
