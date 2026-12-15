using System.Collections;
using UnityEngine;

namespace SpaceAndCrafts.VFX
{
    /// <summary>
    /// Pooled, zero-allocation ParticleSystem VFX service for Space & Crafts.
    /// Uses Sprites/Default with procedural soft radial, star, and paper-confetti
    /// textures so URP renders crisp transparent particles without opaque squares.
    /// </summary>
    public sealed class CraftVfxPool : MonoBehaviour
    {
        public static CraftVfxPool Instance { get; private set; }

        private ParticleSystem _dustSystem;
        private ParticleSystem _sparkleSystem;
        private ParticleSystem _confettiSystem;
        private ParticleSystem _ringSystem;
        private ParticleSystem _ambientMotes;
        private Material _softGlowMat;
        private Material _starMat;
        private Material _confettiMat;
        private Material _ringMat;
        private Texture2D _softTex;
        private Texture2D _starTex;
        private Texture2D _confettiTex;
        private Texture2D _ringTex;

        /// <summary>Shared soft star material for distant Arrival sky accents.</summary>
        public Material StarMaterial => _starMat;

        private static readonly Color[] CraftPalette =
        {
            new(1f, 0.84f, 0.30f, 1f),   // Sunlit Gold
            new(0.42f, 0.90f, 1f, 1f),   // Rainbow Cyan
            new(1f, 0.48f, 0.72f, 1f),   // Craft Coral Pink
            new(0.76f, 0.56f, 1f, 1f),   // Splat Lavender
            new(0.52f, 0.96f, 0.68f, 1f) // Meadow Mint
        };

        public static CraftVfxPool Ensure()
        {
            if (Instance != null)
            {
                return Instance;
            }

            var existing = FindAnyObjectByType<CraftVfxPool>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            var go = new GameObject("SYS_CraftVfxPool");
            return go.AddComponent<CraftVfxPool>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            BuildMaterials();
            _dustSystem = CreateDustSystem();
            _sparkleSystem = CreateSparkleSystem();
            _confettiSystem = CreateConfettiSystem();
            _ringSystem = CreateRingSystem();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            SafeDestroy(_softGlowMat);
            SafeDestroy(_starMat);
            SafeDestroy(_confettiMat);
            SafeDestroy(_ringMat);
            SafeDestroy(_softTex);
            SafeDestroy(_starTex);
            SafeDestroy(_confettiTex);
            SafeDestroy(_ringTex);
        }

        public void EmitDustPuff(Vector3 worldPos, int count = 6, float radius = 0.28f)
        {
            if (_dustSystem == null)
            {
                return;
            }

            var emit = new ParticleSystem.EmitParams();
            for (var i = 0; i < count; i++)
            {
                var angle = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                emit.position = worldPos + dir * Random.Range(0.05f, radius) + Vector3.up * 0.08f;
                emit.velocity = dir * Random.Range(0.9f, 1.85f) + Vector3.up * Random.Range(0.35f, 0.9f);
                emit.startSize = Random.Range(0.24f, 0.44f);
                emit.startLifetime = Random.Range(0.28f, 0.45f);
                emit.startColor = Color.Lerp(new Color(0.98f, 0.95f, 0.86f, 0.72f), new Color(0.86f, 0.92f, 0.84f, 0.65f), Random.value);
                _dustSystem.Emit(emit, 1);
            }
        }

        public void EmitCraftSparks(Vector3 worldPos, int count = 12, Color? tint = null, float speed = 3.6f)
        {
            if (_sparkleSystem == null)
            {
                return;
            }

            var emit = new ParticleSystem.EmitParams();
            for (var i = 0; i < count; i++)
            {
                var vel = Random.onUnitSphere * Random.Range(speed * 0.45f, speed);
                vel.y = Mathf.Abs(vel.y) + 1.2f;
                emit.position = worldPos + Random.insideUnitSphere * 0.16f;
                emit.velocity = vel;
                emit.startSize = Random.Range(0.18f, 0.36f);
                emit.startLifetime = Random.Range(0.32f, 0.62f);
                emit.startColor = tint ?? CraftPalette[Random.Range(0, CraftPalette.Length)];
                _sparkleSystem.Emit(emit, 1);
            }
        }

        public void EmitConfettiBurst(Vector3 worldPos, int count = 34, float upwardSpeed = 5.4f)
        {
            if (_confettiSystem == null)
            {
                return;
            }

            var emit = new ParticleSystem.EmitParams();
            for (var i = 0; i < count; i++)
            {
                var horiz = Random.insideUnitCircle;
                var vel = new Vector3(horiz.x * 3.4f, Random.Range(upwardSpeed * 0.55f, upwardSpeed), horiz.y * 3.4f);
                emit.position = worldPos + Random.insideUnitSphere * 0.25f;
                emit.velocity = vel;
                emit.startSize = Random.Range(0.16f, 0.28f);
                emit.startLifetime = Random.Range(0.85f, 1.35f);
                emit.startColor = CraftPalette[i % CraftPalette.Length];
                emit.rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
                _confettiSystem.Emit(emit, 1);
            }

            EmitCraftSparks(worldPos, Mathf.Min(16, count / 2), null, 4.4f);
        }

        public void EmitShockwaveRing(Vector3 worldPos, Color color, float size = 2.4f, float lifetime = 0.48f)
        {
            if (_ringSystem == null)
            {
                return;
            }

            var emit = new ParticleSystem.EmitParams
            {
                position = worldPos + Vector3.up * 0.12f,
                velocity = Vector3.up * 0.15f,
                startSize = size,
                startLifetime = lifetime,
                startColor = color,
                rotation3D = new Vector3(90f, 0f, 0f)
            };
            _ringSystem.Emit(emit, 1);
        }

        public void PlayBoingLaunchJuice(Vector3 padPos, Transform rider)
        {
            EmitShockwaveRing(padPos + Vector3.up * 0.15f, new Color(1f, 0.84f, 0.28f, 0.92f), 2.5f, 0.46f);
            EmitShockwaveRing(padPos + Vector3.up * 0.45f, new Color(0.42f, 0.92f, 1f, 0.85f), 1.85f, 0.38f);
            EmitCraftSparks(padPos + Vector3.up * 0.3f, 16, null, 4.5f);
            if (rider != null)
            {
                StartCoroutine(EmitLaunchTrail(rider, 0.95f));
            }
        }

        public void PlayVictoryFireworks(Vector3 anchorPos)
        {
            StartCoroutine(VictoryFireworksRoutine(anchorPos));
        }

        public void EnsureAmbientMotes(Vector3 center, Vector3 boxSize)
        {
            if (_ambientMotes != null)
            {
                _ambientMotes.transform.position = center;
                var shape = _ambientMotes.shape;
                shape.scale = boxSize;
                return;
            }

            var go = new GameObject("FX_SunlitCraftMotes");
            go.transform.SetParent(transform, false);
            go.transform.position = center;
            _ambientMotes = go.AddComponent<ParticleSystem>();
            var main = _ambientMotes.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.42f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.96f, 0.76f, 0.48f),
                new Color(0.75f, 0.95f, 1f, 0.42f));
            main.maxParticles = 36;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = _ambientMotes.emission;
            emission.rateOverTime = 4.5f;

            var shapeMod = _ambientMotes.shape;
            shapeMod.shapeType = ParticleSystemShapeType.Box;
            shapeMod.scale = boxSize;

            var col = _ambientMotes.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.65f, 0.25f), new GradientAlphaKey(0.65f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = _starMat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            _ambientMotes.Play();
        }

        private IEnumerator EmitLaunchTrail(Transform rider, float duration)
        {
            var elapsed = 0f;
            var nextEmit = 0f;
            var step = 0;
            while (elapsed < duration && rider != null)
            {
                elapsed += Time.deltaTime;
                if (elapsed >= nextEmit)
                {
                    nextEmit = elapsed + 0.045f;
                    EmitCraftSparks(rider.position + Vector3.up * 0.25f, 2, CraftPalette[step % CraftPalette.Length], 1.3f);
                    step++;
                }

                yield return null;
            }
        }

        private IEnumerator VictoryFireworksRoutine(Vector3 anchorPos)
        {
            Vector3[] offsets =
            {
                new(-3.2f, 5.2f, 1.2f),
                new(3.4f, 6.0f, 0.8f),
                new(0.0f, 7.2f, 1.8f),
                new(-2.0f, 6.4f, -0.8f),
                new(2.2f, 5.5f, -0.5f)
            };

            for (var i = 0; i < offsets.Length; i++)
            {
                var pos = anchorPos + offsets[i];
                EmitConfettiBurst(pos, 26, 4.2f);
                EmitShockwaveRing(pos, CraftPalette[i % CraftPalette.Length], 3.2f, 0.55f);
                yield return new WaitForSeconds(0.55f);
            }
        }

        private ParticleSystem CreateDustSystem()
        {
            var ps = CreateBaseSystem("FX_Pool_Dust", _softGlowMat, 96, 0f);
            var main = ps.main;
            main.gravityModifier = -0.08f;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            var curve = new AnimationCurve(
                new Keyframe(0f, 0.45f),
                new Keyframe(0.35f, 1f),
                new Keyframe(1f, 0f));
            size.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.45f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            return ps;
        }

        private ParticleSystem CreateSparkleSystem()
        {
            var ps = CreateBaseSystem("FX_Pool_Sparkles", _starMat, 160, 0.35f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            var curve = new AnimationCurve(
                new Keyframe(0f, 0.25f),
                new Keyframe(0.2f, 1f),
                new Keyframe(1f, 0f));
            size.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-180f * Mathf.Deg2Rad, 180f * Mathf.Deg2Rad);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.95f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            return ps;
        }

        private ParticleSystem CreateConfettiSystem()
        {
            var ps = CreateBaseSystem("FX_Pool_Confetti", _confettiMat, 180, 0.65f);
            var main = ps.main;
            main.startRotation3D = true;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            var curve = new AnimationCurve(
                new Keyframe(0f, 0.9f),
                new Keyframe(0.78f, 0.85f),
                new Keyframe(1f, 0f));
            size.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-260f * Mathf.Deg2Rad, 260f * Mathf.Deg2Rad);
            rot.y = new ParticleSystem.MinMaxCurve(-260f * Mathf.Deg2Rad, 260f * Mathf.Deg2Rad);
            rot.z = new ParticleSystem.MinMaxCurve(-260f * Mathf.Deg2Rad, 260f * Mathf.Deg2Rad);

            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.dampen = 0.08f;
            drag.limit = 4.2f;
            return ps;
        }

        private ParticleSystem CreateRingSystem()
        {
            var ps = CreateBaseSystem("FX_Pool_Rings", _ringMat, 24, 0f);
            var main = ps.main;
            main.startRotation3D = true;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            var curve = new AnimationCurve(
                new Keyframe(0f, 0.25f),
                new Keyframe(0.45f, 0.85f),
                new Keyframe(1f, 1.35f));
            size.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.65f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        private ParticleSystem CreateBaseSystem(string name, Material mat, int maxParticles, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = maxParticles;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.enabled = false;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return ps;
        }

        private void BuildMaterials()
        {
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
            _softTex = MakeSoftCircleTexture(64);
            _starTex = MakeStarTexture(64);
            _confettiTex = MakeConfettiTexture(32);
            _ringTex = MakeRingTexture(96);

            _softGlowMat = CreateParticleMat("Mat_Vfx_SoftGlow", shader, _softTex);
            _starMat = CreateParticleMat("Mat_Vfx_Star", shader, _starTex);
            _confettiMat = CreateParticleMat("Mat_Vfx_Confetti", shader, _confettiTex);
            _ringMat = CreateParticleMat("Mat_Vfx_Ring", shader, _ringTex);
        }

        private static Material CreateParticleMat(string name, Shader shader, Texture2D tex)
        {
            var mat = new Material(shader) { name = name, mainTexture = tex };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }

            return mat;
        }

        private static Texture2D MakeSoftCircleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Vfx_SoftCircle",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            var half = size * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = (x + 0.5f - half) / half;
                    var dy = (y + 0.5f - half) / half;
                    var r = Mathf.Sqrt(dx * dx + dy * dy);
                    var a = Mathf.Clamp01(1f - r);
                    a = a * a * (3f - 2f * a);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D MakeStarTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Vfx_StarSparkle",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            var half = size * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = Mathf.Abs(x + 0.5f - half) / half;
                    var dy = Mathf.Abs(y + 0.5f - half) / half;
                    var r = Mathf.Sqrt(dx * dx + dy * dy);
                    var core = Mathf.Clamp01(1f - r * 2.1f);
                    var rays = Mathf.Clamp01(1f - (Mathf.Min(dx, dy) * 5.2f + r * 0.72f));
                    var a = Mathf.Clamp01(Mathf.Max(core * core, rays * rays));
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D MakeConfettiTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Vfx_Confetti",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var u = (x + 0.5f) / size;
                    var v = (y + 0.5f) / size;
                    var inside = u >= 0.14f && u <= 0.86f && v >= 0.24f && v <= 0.76f;
                    px[y * size + x] = inside ? Color.white : Color.clear;
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D MakeRingTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Vfx_Ring",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            var half = size * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = (x + 0.5f - half) / half;
                    var dy = (y + 0.5f - half) / half;
                    var r = Mathf.Sqrt(dx * dx + dy * dy);
                    var distFromBand = Mathf.Abs(r - 0.78f);
                    var a = Mathf.Clamp01(1f - distFromBand / 0.14f);
                    a *= a;
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj != null)
            {
                Destroy(obj);
            }
        }
    }
}
