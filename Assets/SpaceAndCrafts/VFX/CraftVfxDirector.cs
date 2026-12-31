using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.VFX
{
    /// <summary>
    /// Subscribes to Splat movement and core gameplay events to fire pooled,
    /// handmade craft VFX (jump/land dust, pickup glitter, Boing-O-Matic launch
    /// rings + trail, assembly confetti, ambient sunlit motes, and victory fireworks).
    /// </summary>
    public sealed class CraftVfxDirector : MonoBehaviour
    {
        private SplatMotor _motor;
        private CraftVfxPool _pool;

        /// <summary>Public helper for AI/combat: bouncy craft-confetti + sparkle pop on enemy defeat.</summary>
        public static void PlayEnemyPop(Vector3 worldPos, Color? tint = null)
        {
            var pool = CraftVfxPool.Ensure();
            if (pool == null) return;
            pool.EmitConfettiBurst(worldPos + Vector3.up * 0.45f, 18, 4.2f);
            pool.EmitShockwaveRing(worldPos + Vector3.up * 0.2f, tint ?? new Color(1f, 0.82f, 0.30f, 0.90f), 1.85f, 0.36f);
        }

        /// <summary>Public helper for bosses: weighty shockwave ring + dust + sparks on slam.</summary>
        public static void PlayBossSlam(Vector3 worldPos, float radius = 3.2f)
        {
            var pool = CraftVfxPool.Ensure();
            if (pool == null) return;
            pool.EmitShockwaveRing(worldPos + Vector3.up * 0.1f, new Color(1f, 0.46f, 0.24f, 0.92f), Mathf.Max(2.2f, radius), 0.54f);
            pool.EmitDustPuff(worldPos, 12, Mathf.Clamp(radius * 0.35f, 0.4f, 1.4f));
            pool.EmitCraftSparks(worldPos + Vector3.up * 0.35f, 14, new Color(1f, 0.72f, 0.28f, 1f), 4.8f);
        }

        /// <summary>Public helper for bosses: bright impact burst on weak-point / relay hit.</summary>
        public static void PlayBossHit(Vector3 worldPos)
        {
            var pool = CraftVfxPool.Ensure();
            if (pool == null) return;
            pool.EmitCraftSparks(worldPos, 22, new Color(0.45f, 0.94f, 1f, 1f), 5.2f);
            pool.EmitShockwaveRing(worldPos, new Color(1f, 0.88f, 0.35f, 0.95f), 2.6f, 0.44f);
        }

        /// <summary>Public helper for joyful craft-confetti celebration bursts.</summary>
        public static void PlayConfetti(Vector3 worldPos, int count = 30)
        {
            var pool = CraftVfxPool.Ensure();
            if (pool == null) return;
            pool.EmitConfettiBurst(worldPos, count, 5.4f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void HookSceneLoaded()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureForScene(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode _)
        {
            EnsureForScene(scene);
        }

        private static void EnsureForScene(Scene scene)
        {
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.name))
            {
                return;
            }

            if (scene.name.Contains("HomeMenu") || scene.name.Contains("WorkshopHub"))
            {
                return;
            }

            if (FindAnyObjectByType<CraftVfxDirector>() != null)
            {
                return;
            }

            var go = new GameObject("SYS_CraftVfxDirector");
            go.AddComponent<CraftVfxDirector>();
        }

        private void OnEnable()
        {
            _pool = CraftVfxPool.Ensure();
            BindMotor();

            GameEvents.CollectibleAcquired += HandleCollectible;
            GameEvents.BuildCompleted += HandleBuildCompleted;
            GameEvents.InventionUsed += HandleInventionUsed;
            GameEvents.LevelCompleted += HandleLevelCompleted;
            GameEvents.GatewaySignalReceived += HandleGatewaySignal;
            GameEvents.CheckpointReached += HandleCheckpoint;
            GameEvents.SecretWonderClaimed += HandleSecretWonder;

            if (SceneManager.GetActiveScene().name.Contains("Arrival"))
            {
                _pool.EnsureAmbientMotes(new Vector3(0f, 5.5f, 22f), new Vector3(44f, 10f, 68f));
            }
        }

        private void OnDisable()
        {
            UnbindMotor();
            GameEvents.CollectibleAcquired -= HandleCollectible;
            GameEvents.BuildCompleted -= HandleBuildCompleted;
            GameEvents.InventionUsed -= HandleInventionUsed;
            GameEvents.LevelCompleted -= HandleLevelCompleted;
            GameEvents.GatewaySignalReceived -= HandleGatewaySignal;
            GameEvents.CheckpointReached -= HandleCheckpoint;
            GameEvents.SecretWonderClaimed -= HandleSecretWonder;
        }

        private void BindMotor()
        {
            _motor = FindAnyObjectByType<SplatMotor>();
            if (_motor != null)
            {
                _motor.Jumped += HandleJump;
                _motor.Landed += HandleLand;
            }
        }

        private void UnbindMotor()
        {
            if (_motor != null)
            {
                _motor.Jumped -= HandleJump;
                _motor.Landed -= HandleLand;
                _motor = null;
            }
        }

        private void HandleJump()
        {
            if (_motor == null || _pool == null)
            {
                return;
            }

            _pool.EmitDustPuff(_motor.transform.position, 5, 0.24f);
            _pool.EmitCraftSparks(_motor.transform.position + Vector3.up * 0.15f, 4, new Color(1f, 0.94f, 0.65f, 0.95f), 2.1f);
        }

        private void HandleLand()
        {
            if (_motor == null || _pool == null)
            {
                return;
            }

            _pool.EmitDustPuff(_motor.transform.position, 8, 0.34f);
        }

        private void HandleCollectible(CollectibleDefinition def)
        {
            if (_pool == null)
            {
                return;
            }

            var pos = _motor != null ? _motor.transform.position + Vector3.up * 0.7f : Vector3.zero;
            Color? tint = def != null ? def.Id switch
            {
                "component_spring" => new Color(1f, 0.78f, 0.26f, 1f),
                "component_metal_dish" => new Color(0.45f, 0.92f, 1f, 1f),
                "component_power_crystal" => new Color(0.82f, 0.56f, 1f, 1f),
                _ => null
            } : null;
            _pool.EmitCraftSparks(pos, 16, tint, 4.1f);
            _pool.EmitShockwaveRing(pos, tint ?? new Color(1f, 0.88f, 0.38f, 0.85f), 1.6f, 0.36f);
        }

        private void HandleBuildCompleted(string _)
        {
            if (_pool == null)
            {
                return;
            }

            var site = FindAnyObjectByType<BuildSite>();
            var pos = site != null
                ? site.transform.position + Vector3.up * 0.8f
                : _motor != null ? _motor.transform.position + Vector3.up * 1f : Vector3.zero;
            _pool.EmitConfettiBurst(pos, 40, 6.0f);
            _pool.EmitShockwaveRing(pos, new Color(1f, 0.76f, 0.26f, 0.92f), 3.0f, 0.52f);
        }

        private void HandleInventionUsed(string inventionId)
        {
            if (_pool == null || string.IsNullOrEmpty(inventionId))
            {
                return;
            }

            if (_motor == null)
            {
                BindMotor();
            }

            var pos = _motor != null ? _motor.transform.position : Vector3.zero;
            _pool.PlayBoingLaunchJuice(pos, _motor != null ? _motor.transform : null);
        }

        public static void PlayPinglinePulse(Vector3 position, bool latched = false)
        {
            var pool = CraftVfxPool.Ensure();
            if (pool == null) return;
            var ringColor = latched
                ? new Color(1.00f, 0.84f, 0.32f, 0.92f)
                : new Color(0.28f, 0.92f, 1.00f, 0.88f);
            pool.EmitShockwaveRing(position, ringColor, latched ? 2.4f : 3.2f, latched ? 0.36f : 0.48f);
            pool.EmitCraftSparks(position, latched ? 12 : 8, ringColor, latched ? 3.4f : 2.6f);
        }

        public static void PlayMagnetPulse(Vector3 position, bool active = true)
        {
            var pool = CraftVfxPool.Ensure();
            if (pool == null) return;
            var ringColor = active
                ? new Color(0.95f, 0.36f, 0.42f, 0.90f)
                : new Color(0.45f, 0.72f, 1.00f, 0.85f);
            pool.EmitShockwaveRing(position, ringColor, active ? 2.8f : 2.1f, active ? 0.40f : 0.32f);
            pool.EmitCraftSparks(position, active ? 14 : 8, ringColor, active ? 3.6f : 2.4f);
        }

        public static void PlayBubblePop(Vector3 position)
        {
            var pool = CraftVfxPool.Ensure();
            if (pool == null) return;
            var bubbleColor = new Color(0.52f, 0.92f, 1.00f, 0.90f);
            pool.EmitShockwaveRing(position, bubbleColor, 2.5f, 0.36f);
            pool.EmitCraftSparks(position, 14, new Color(0.92f, 0.68f, 1.00f, 1f), 3.2f);
        }

        public static void PlayClockworkGear(Vector3 position)
        {
            var pool = CraftVfxPool.Ensure();
            if (pool == null) return;
            var brassColor = new Color(1.00f, 0.76f, 0.28f, 0.92f);
            pool.EmitShockwaveRing(position, brassColor, 2.4f, 0.34f);
            pool.EmitCraftSparks(position, 12, brassColor, 3.5f);
        }

        public static void PlayHeatTapeTorch(Vector3 position)
        {
            var pool = CraftVfxPool.Ensure();
            if (pool == null) return;
            var emberColor = new Color(1.00f, 0.48f, 0.18f, 0.92f);
            pool.EmitShockwaveRing(position, emberColor, 2.6f, 0.38f);
            pool.EmitCraftSparks(position, 14, new Color(1.00f, 0.82f, 0.32f, 1f), 3.8f);
        }

        public static void PlayBoomDishWave(Vector3 position)
        {
            var pool = CraftVfxPool.Ensure();
            if (pool == null) return;
            var sonicColor = new Color(0.72f, 0.46f, 1.00f, 0.92f);
            pool.EmitShockwaveRing(position, sonicColor, 3.1f, 0.42f);
            pool.EmitCraftSparks(position, 12, new Color(0.45f, 0.90f, 1.00f, 1f), 3.4f);
        }

        public static void PlayVacuumSwirl(Vector3 position)
        {
            var pool = CraftVfxPool.Ensure();
            if (pool == null) return;
            var tideColor = new Color(0.28f, 0.88f, 0.84f, 0.90f);
            pool.EmitShockwaveRing(position, tideColor, 2.7f, 0.36f);
            pool.EmitCraftSparks(position, 14, new Color(0.84f, 0.98f, 1.00f, 1f), 3.6f);
        }

        public static void PlayStarSeedBloom(Vector3 position)
        {
            var pool = CraftVfxPool.Ensure();
            if (pool == null) return;
            var nebulaColor = new Color(0.84f, 0.56f, 1.00f, 0.92f);
            pool.EmitShockwaveRing(position, nebulaColor, 2.9f, 0.42f);
            pool.EmitCraftSparks(position, 16, new Color(1.00f, 0.88f, 0.42f, 1f), 3.8f);
        }

        public static void PlayGlassSailParry(Vector3 position)
        {
            var pool = CraftVfxPool.Ensure();
            if (pool == null) return;
            var glassColor = new Color(0.62f, 0.94f, 1.00f, 0.94f);
            pool.EmitShockwaveRing(position, glassColor, 3.0f, 0.38f);
            pool.EmitCraftSparks(position, 18, new Color(1.00f, 0.72f, 0.92f, 1f), 4.0f);
        }

        private void HandleCheckpoint(string checkpointId)
        {
            if (_pool == null || _motor == null)
            {
                return;
            }

            // Do not blast a teal shockwave ring right over Splat's head on initial spawn frame.
            if (string.Equals(checkpointId, "Checkpoint_Shelf", System.StringComparison.OrdinalIgnoreCase)
                && Time.timeSinceLevelLoad < 2.5f)
            {
                return;
            }

            var pos = _motor.transform.position + Vector3.up * 0.4f;
            _pool.EmitCraftSparks(pos, 14, new Color(0.48f, 0.96f, 0.78f, 1f), 3.6f);
            _pool.EmitShockwaveRing(pos, new Color(0.48f, 0.96f, 0.78f, 0.85f), 2.1f, 0.44f);
        }

        private void HandleSecretWonder(string _)
        {
            if (_pool == null || _motor == null)
            {
                return;
            }

            _pool.EmitConfettiBurst(_motor.transform.position + Vector3.up * 0.8f, 32, 5.2f);
        }

        private void HandleLevelCompleted()
        {
            if (_pool == null)
            {
                return;
            }

            var beacon = GameObject.Find("ART_GatewayBeacon");
            var anchor = beacon != null
                ? beacon.transform.position
                : _motor != null ? _motor.transform.position + Vector3.forward * 4f : new Vector3(0f, 2f, 48f);
            _pool.PlayVictoryFireworks(anchor);
        }

        private void HandleGatewaySignal()
        {
            if (_pool == null)
            {
                return;
            }

            var beacon = GameObject.Find("ART_GatewayBeacon");
            if (beacon != null)
            {
                _pool.EmitCraftSparks(beacon.transform.position + Vector3.up * 1.5f, 22, new Color(0.42f, 0.94f, 1f, 1f), 4.6f);
            }
        }
    }
    // A world-space ground ring makes the impact radius readable from the
    // gameplay camera. It is visual only and owns its temporary material.
    internal sealed class BossSlamGroundRipple : MonoBehaviour
    {
        private LineRenderer _line;
        private Material _material;
        private float _radius;
        private float _age;
        private Vector3 _origin;
        private const float Duration = 0.42f;
        private const int Segments = 64;
        private const int GroundSamples = 16;
        private readonly RaycastHit[] _groundHits = new RaycastHit[12];
        private readonly float[] _heights = new float[GroundSamples];

        public static void Spawn(Vector3 origin, float radius)
        {
            if (radius <= 0f) return;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            var go = new GameObject("FX_BossSlamGroundRipple");
            var ripple = go.AddComponent<BossSlamGroundRipple>();
            ripple._origin = origin + Vector3.up * 0.045f;
            ripple._radius = radius;
            ripple._material = new Material(shader) { name = "BossSlamGroundRipple" };
            ripple._line = go.AddComponent<LineRenderer>();
            ripple._line.useWorldSpace = true;
            ripple._line.loop = true;
            ripple._line.positionCount = Segments;
            ripple._line.numCornerVertices = 2;
            ripple._line.sharedMaterial = ripple._material;
            ripple._line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ripple._line.receiveShadows = false;
            ripple.Draw(0f);
        }

        private void Update()
        {
            _age += Time.deltaTime;
            var t = Mathf.Clamp01(_age / Duration);
            Draw(t);
            if (t >= 1f) Destroy(gameObject);
        }

        private void Draw(float t)
        {
            // Reach the supplied danger radius quickly, then fade in place.
            var expansion = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.65f));
            var r = Mathf.Lerp(_radius * 0.12f, _radius, expansion);
            for (var i = 0; i < GroundSamples; i++)
            {
                var a = i * Mathf.PI * 2f / GroundSamples;
                var point = _origin + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                var count = Physics.RaycastNonAlloc(point + Vector3.up * 1.1f,
                    Vector3.down, _groundHits, 2.3f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);
                var nearest = float.PositiveInfinity;
                _heights[i] = _origin.y;
                for (var j = 0; j < count; j++)
                {
                    var hit = _groundHits[j];
                    if (hit.collider == null || hit.normal.y < 0.65f || hit.distance >= nearest
                        || hit.collider.GetComponentInParent<SpaceAndCrafts.AI.ScrapStormSentinel>() != null
                        || hit.collider.GetComponentInParent<SpaceAndCrafts.Player.SplatMotor>() != null)
                        continue;
                    nearest = hit.distance;
                    _heights[i] = hit.point.y + 0.045f;
                }
            }
            for (var i = 0; i < Segments; i++)
            {
                var a = i * Mathf.PI * 2f / Segments;
                var sample = i * GroundSamples / (float)Segments;
                var index = (int)sample;
                var y = Mathf.Lerp(_heights[index], _heights[(index + 1) % GroundSamples], sample - index);
                _line.SetPosition(i, new Vector3(_origin.x + Mathf.Cos(a) * r, y, _origin.z + Mathf.Sin(a) * r));
            }
            _line.startWidth = _line.endWidth = Mathf.Lerp(0.16f, 0.035f, t);
            var color = new Color(1f, 0.56f, 0.25f, 0.9f * (1f - t));
            _line.startColor = _line.endColor = color;
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
