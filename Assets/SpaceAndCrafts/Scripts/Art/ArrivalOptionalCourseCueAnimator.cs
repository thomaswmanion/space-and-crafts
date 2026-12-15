using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.Art
{
    /// <summary>
    /// Gives the existing handmade meadow course pennant a small breeze-driven motion cue.
    /// The cue remains decorative and has no collider or gameplay effect.
    /// </summary>
    public sealed class ArrivalOptionalCourseCueAnimator : MonoBehaviour
    {
        private const string ArrivalSceneFragment = "Arrival";
        private const string CueName = "ART_OptionalCraftCourse_Pennant";
        private const float FlutterSpeed = 1.25f;
        private static readonly string[] TabNames = { "BuntingTab_01", "BuntingTab_02", "BuntingTab_03" };

        private readonly Transform[] _tabs = new Transform[TabNames.Length];
        private readonly Quaternion[] _restRotations = new Quaternion[TabNames.Length];
        private float _windPhase;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneListener()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!scene.IsValid() || !scene.name.Contains(ArrivalSceneFragment))
            {
                return;
            }

            var cue = GameObject.Find(CueName);
            if (cue != null && cue.GetComponent<ArrivalOptionalCourseCueAnimator>() == null)
            {
                cue.AddComponent<ArrivalOptionalCourseCueAnimator>();
            }
        }

        private void Awake()
        {
            var worldPosition = transform.position;
            _windPhase = Mathf.Repeat(
                (worldPosition.x * 12.9898f + worldPosition.z * 78.233f) * 0.41f,
                Mathf.PI * 2f);

            for (var i = 0; i < TabNames.Length; i++)
            {
                var tab = transform.Find(TabNames[i]);
                if (tab == null)
                {
                    continue;
                }

                _tabs[i] = tab;
                _restRotations[i] = tab.localRotation;
            }
        }

        private void Update()
        {
            var time = Time.time;
            // Long, low-amplitude gusts make the pennant breathe between livelier
            // ripples instead of repeating as one perfectly regular sine wave.
            var breeze = 0.72f
                + Mathf.Sin(time * 0.43f + _windPhase) * 0.14f
                + Mathf.Sin(time * 0.19f + _windPhase * 1.7f) * 0.08f;

            for (var i = 0; i < _tabs.Length; i++)
            {
                var tab = _tabs[i];
                if (tab == null)
                {
                    continue;
                }

                // Each paper tab catches the breeze in sequence; the secondary
                // ripple softens the timing without moving the pole or anchor.
                var phase = time * FlutterSpeed - i * 0.52f + _windPhase;
                var flutter = Mathf.Sin(phase) * (7f * breeze)
                    + Mathf.Sin(phase * 1.85f + 0.7f + i * 0.23f) * 1.8f;
                var twist = Mathf.Sin(phase * 0.72f + 0.6f) * (3.8f * breeze)
                    + Mathf.Sin(phase * 1.27f + 1.1f - i * 0.18f) * 1.1f;
                tab.localRotation = _restRotations[i] * Quaternion.Euler(0f, twist, flutter);
            }
        }
    }
}
