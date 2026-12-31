using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Crafting
{
    /// <summary>
    /// Reusable on-land craft contraption: a handmade paper pinwheel windmill that lifts Splat
    /// gently on a bubbly rainbow updraft to reach scenic overlooks or hidden craft caches.
    /// </summary>
    [RequireComponent(typeof(Collider), typeof(Rigidbody))]
    public sealed class CraftPinwheelBoost : MonoBehaviour
    {
        [SerializeField] private string inventionId = "craft_pinwheel_boost";
        [SerializeField] private float liftSpeed = 14.5f;
        [SerializeField] private float forwardBoost = 6.5f;
        [SerializeField] private float floatDuration = 0.85f;
        [SerializeField] private float cooldown = 0.65f;
        [SerializeField] private Transform bladePivot;
        [SerializeField] private bool startUnlocked = true;

        private bool _unlocked;
        private float _nextReadyTime;
        private float _spinSpeed = 180f;
        private SplatMotor _lastBoostedMotor;
        private float _lastBoostTime = -100f;

        public bool IsUnlocked => _unlocked;
        public event System.Action<SplatMotor> Boosted;
        public bool WasBoostedRecentlyBy(SplatMotor motor) => motor != null && _lastBoostedMotor == motor
            && Time.time - _lastBoostTime < 1f;
        public string InventionId => inventionId;
        public void SetInventionId(string id)
        {
            if (!string.IsNullOrWhiteSpace(id)) inventionId = id;
        }

        private void Reset()
        {
            var col = GetComponent<Collider>();
            col.isTrigger = true;
        }

        private void Awake()
        {
            // Use the same kinematic-body setup as the craft enemies and boss
            // triggers so Splat's CharacterController can activate the updraft.
            KinematicTriggerBody.EnsureFor(GetComponent<Collider>());

            _unlocked = startUnlocked;
            if (bladePivot == null)
            {
                BuildPinwheelVisual();
            }
        }

        private void OnEnable()
        {
            GameEvents.BuildCompleted += HandleBuildCompleted;
        }

        private void OnDisable()
        {
            GameEvents.BuildCompleted -= HandleBuildCompleted;
        }

        private void HandleBuildCompleted(string builtId)
        {
            if (!_unlocked && InventionCompatibility.Satisfies(inventionId, builtId))
            {
                Unlock();
            }
        }

        public void SetLocked()
        {
            _unlocked = false;
            startUnlocked = false;
            _spinSpeed = 18f;
        }

        public void Unlock()
        {
            _unlocked = true;
            _spinSpeed = 540f;
            TempCraftSparkBurst.Spawn(transform.position + Vector3.up * 1.1f, 12, 0.45f);
            TempSfxPlayer.PlayBoing();
        }

        private void Update()
        {
            if (bladePivot == null) return;
            var targetSpeed = _unlocked ? 220f : 18f;
            _spinSpeed = Mathf.Lerp(_spinSpeed, targetSpeed, 1f - Mathf.Exp(-3f * Time.deltaTime));
            bladePivot.Rotate(0f, 0f, _spinSpeed * Time.deltaTime, Space.Self);
        }

        private void OnTriggerEnter(Collider other) => TryBoost(other);

        private void TryBoost(Collider other)
        {
            if (!_unlocked || Time.time < _nextReadyTime)
            {
                return;
            }

            var motor = other.GetComponentInParent<SplatMotor>();
            if (motor == null)
            {
                return;
            }

            // The sling trades height for distance. Windcloth and fixed pinwheels
            // retain their vertical lift, so the two field recipes serve different routes.
            bool sling = inventionId == SpaceAndCrafts.Gameplay.RainbowFieldPairInventions.SlingId;
            float launchLift = sling ? 8.5f : liftSpeed;
            float launchForward = sling ? 12f : forwardBoost;
            float carryDuration = sling ? 0.42f : floatDuration;
            var launchVel = Vector3.up * launchLift + transform.forward * launchForward;
            motor.ApplyCraftedLaunch(launchVel, carryDuration);
            _lastBoostedMotor = motor;
            _lastBoostTime = Time.time;
            Boosted?.Invoke(motor);
            if (carryDuration > 0.1f)
            {
                motor.ApplyTemporaryMoveBoost(1.25f, carryDuration);
            }

            _spinSpeed = 760f;
            _nextReadyTime = Time.time + cooldown;
            TempCraftSparkBurst.Spawn(transform.position + Vector3.up * 0.9f, 12, 0.5f);
            TempSfxPlayer.PlayBoing();
            var cam = FindAnyObjectByType<PlatformingCameraRig>();
            cam?.Punch(0.12f);
            GameplayFeedback.Toast(sling ? "Elastic sling! Launch across the gap." : "Wind lift! Rise along the arrow.");
        }

        private void BuildPinwheelVisual()
        {
            var template = RuntimeSurfaceMaterials.OpaqueTemplate;
            if (template == null) return;

            var post = RuntimeCylinderVisual.Create("PinwheelStick");
            post.transform.SetParent(transform, false);
            post.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            post.transform.localScale = new Vector3(0.12f, 0.7f, 0.12f);
            var woodMat = new Material(template) { name = "Mat_PinwheelStick" };
            var woodCol = new Color(0.76f, 0.55f, 0.34f);
            if (woodMat.HasProperty("_BaseColor")) woodMat.SetColor("_BaseColor", woodCol);
            else woodMat.color = woodCol;
            post.GetComponent<Renderer>().sharedMaterial = woodMat;

            var pivotObj = new GameObject("PinwheelBlades");
            pivotObj.transform.SetParent(transform, false);
            pivotObj.transform.localPosition = new Vector3(0f, 1.38f, 0.12f);
            bladePivot = pivotObj.transform;

            var bladeColors = new[]
            {
                new Color(1f, 0.38f, 0.45f),
                new Color(1f, 0.80f, 0.24f),
                new Color(0.32f, 0.88f, 0.62f),
                new Color(0.36f, 0.74f, 1f)
            };

            for (var i = 0; i < 4; i++)
            {
                var blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blade.name = $"Blade_{i}";
                Destroy(blade.GetComponent<Collider>());
                blade.transform.SetParent(bladePivot, false);
                var angle = i * 90f;
                blade.transform.localRotation = Quaternion.Euler(0f, 0f, angle) * Quaternion.Euler(14f, 0f, 0f);
                blade.transform.localPosition = Quaternion.Euler(0f, 0f, angle) * new Vector3(0.34f, 0.1f, 0f);
                blade.transform.localScale = new Vector3(0.62f, 0.24f, 0.04f);

                var bMat = new Material(template) { name = $"Mat_PinwheelBlade_{i}" };
                if (bMat.HasProperty("_BaseColor")) bMat.SetColor("_BaseColor", bladeColors[i]);
                else bMat.color = bladeColors[i];
                blade.GetComponent<Renderer>().sharedMaterial = bMat;
            }
        }
    }
}
