using UnityEngine;

namespace SpaceAndCrafts.Art
{
    /// <summary>
    /// Gives grouped meadow flowers a light, shared breeze without moving their
    /// ground placement or adding material work to every flower renderer.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MeadowFlowerSway : MonoBehaviour
    {
        // A grouped patch needs a readable lean at the normal gameplay camera distance.
        // The flowers remain planted; only their existing authored patch pivots sway.
        [SerializeField, Range(0f, 10f)] private float maxTiltDegrees = 9f;
        [SerializeField, Range(0.2f, 2f)] private float breezeSpeed = 1.15f;

        private Quaternion _restRotation;
        private float _phase;

        private void Awake()
        {
            _restRotation = transform.localRotation;
            var p = transform.position;
            _phase = Mathf.Repeat((p.x * 12.9898f + p.z * 78.233f) * 0.41f, Mathf.PI * 2f);
        }

        private void LateUpdate()
        {
            var t = Time.time * breezeSpeed + _phase;
            // A slow, low-amplitude gust changes the lean strength so each patch
            // reads as a living flower cluster rather than a rigid metronome.
            var gust = 0.84f + Mathf.Sin(t * 0.36f + _phase * 0.47f) * 0.16f;
            var leanX = Mathf.Sin(t) * maxTiltDegrees * gust;
            var crossSway = Mathf.Sin(t * 0.82f + 1.1f + _phase * 0.31f) * 0.58f;
            var fineFlutter = Mathf.Sin(t * 1.23f + _phase * 1.7f) * 0.12f;
            var leanZ = (crossSway + fineFlutter) * maxTiltDegrees * gust;
            transform.localRotation = _restRotation * Quaternion.Euler(leanX, 0f, leanZ);
        }
    }
}
