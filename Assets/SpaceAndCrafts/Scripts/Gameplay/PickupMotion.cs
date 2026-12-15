using Unity.Profiling;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>
    /// Playful handmade bob/spin with spatial phase offset and proximity excitement
    /// so trails of collectibles ripple organically across the open land.
    /// </summary>
    public sealed class PickupMotion : MonoBehaviour
    {
        private static readonly ProfilerMarker UpdateMarker = new("PickupMotion.Update");
        [SerializeField] private float bobAmplitude = 0.055f;
        [SerializeField] private float bobSpeed = 2.2f;
        [SerializeField] private float spinDegreesPerSecond = 45f;

        private Vector3 _origin;
        private float _phaseOffset;
        private float _excitement;
        private float _targetExcitement;
        private bool _magnetControlled;

        private void Awake()
        {
            _origin = transform.localPosition;
            var worldPos = transform.position;
            _phaseOffset = (worldPos.x * 0.65f + worldPos.z * 0.45f) % (Mathf.PI * 2f);
        }

        public void SetExcitement(float amount01)
        {
            _targetExcitement = Mathf.Clamp01(amount01);
        }

        public void SetMagnetControlled(bool controlled)
        {
            _magnetControlled = controlled;
        }

        private void Update()
        {
            using (UpdateMarker.Auto()) UpdateCore();
        }

        private void UpdateCore()
        {
            _excitement = Mathf.MoveTowards(_excitement, _targetExcitement, Time.deltaTime * 4f);
            _targetExcitement = 0f;

            var speedMult = 1f + _excitement * 1.4f;
            var spinMult = 1f + _excitement * 2.2f;
            if (!_magnetControlled)
            {
                var amp = bobAmplitude * (1f + _excitement * 0.65f);
                var bob = Mathf.Sin(Time.time * bobSpeed * speedMult + _phaseOffset) * amp;
                transform.localPosition = _origin + Vector3.up * bob;
            }

            transform.Rotate(0f, spinDegreesPerSecond * spinMult * Time.deltaTime, 0f, Space.World);
        }
    }
}
