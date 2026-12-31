using SpaceAndCrafts.Art;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>
    /// Hidden wonder beacon — short sparkle + toast payoff for curiosity routes.
    /// </summary>
    public sealed class SecretWonderBeacon : MonoBehaviour
    {
        [SerializeField] private string wonderId = "wonder";
        [SerializeField] private string wonderToast = "Hidden rainbow wonder found — nice find!";
        [SerializeField] private float pulseSpeed = 2.4f;
        [SerializeField] private float pulseAmp = 0.08f;

        [SerializeField] private bool manualActivation;
        private bool _claimed;
        private Vector3 _restScale;
        private Renderer[] _renderers;
        private Player.SplatMotor _cachedMotor;

        public string WonderId => string.IsNullOrWhiteSpace(wonderId) ? gameObject.name : wonderId;

        public void Configure(string id, string toast)
        {
            wonderId = id;
            wonderToast = toast;
            // Runtime-created beacons receive their ID after Awake. Restore the
            // configured ID as well as the serialized scene-authored case.
            if (Application.isPlaying && PlayerProgressSave.ShouldRestoreSessionProgress
                && SecretWonderRegistry.Ensure().HasClaimed(wonderId))
            {
                _claimed = true;
                gameObject.SetActive(false);
            }
        }

        public void ConfigureManual(string id, string toast)
        {
            manualActivation = true;
            Configure(id, toast);
        }

        public bool ClaimManually() => manualActivation && Claim();

        private void Awake()
        {
            _restScale = transform.localScale;
            _renderers = GetComponentsInChildren<Renderer>();
            wonderId = WonderId;

            var col = GetComponent<SphereCollider>();
            if (col == null)
            {
                col = gameObject.AddComponent<SphereCollider>();
                col.isTrigger = true;
                col.radius = 1.1f;
            }
            else
            {
                col.isTrigger = true;
            }

            foreach (var trigger in GetComponents<Collider>())
            {
                SpaceAndCrafts.AI.KinematicTriggerBody.EnsureFor(trigger);
            }

            // Continue restores saved wonders for this scene. Hide already claimed
            // beacons immediately so they cannot reappear as duplicate pickups.
            if (PlayerProgressSave.ShouldRestoreSessionProgress
                && SecretWonderRegistry.Ensure().HasClaimed(wonderId))
            {
                _claimed = true;
                gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (_claimed || manualActivation)
            {
                return;
            }

            var t = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmp;
            transform.localScale = _restScale * t;
            transform.Rotate(0f, 35f * Time.deltaTime, 0f, Space.World);

            if (_cachedMotor == null || !_cachedMotor.isActiveAndEnabled)
            {
                _cachedMotor = FindAnyObjectByType<Player.SplatMotor>();
            }

            if (_cachedMotor != null)
            {
                var delta = _cachedMotor.transform.position - transform.position;
                var planarSq = delta.x * delta.x + delta.z * delta.z;
                if (planarSq <= 1.25f * 1.25f && Mathf.Abs(delta.y) <= 1.5f)
                {
                    Claim();
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_claimed || manualActivation || other.GetComponentInParent<Player.SplatMotor>() == null)
            {
                return;
            }

            Claim();
        }

        private bool Claim()
        {
            if (_claimed) return false;
            var registry = SecretWonderRegistry.Ensure();
            if (!registry.TryClaim(wonderId))
            {
                _claimed = true;
                gameObject.SetActive(false);
                return false;
            }
            _claimed = true;
            TempCraftSparkBurst.Spawn(transform.position + Vector3.up * 0.5f, 14, 0.55f);
            TempSfxPlayer.PlayExpose();
            GameplayFeedback.Toast(wonderToast);
            foreach (var r in _renderers)
            {
                if (r != null)
                {
                    r.enabled = false;
                }
            }

            Destroy(gameObject, 0.6f);
            return true;
        }
    }
}
