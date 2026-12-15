using System;
using UnityEngine;

namespace SpaceAndCrafts.Core
{
    /// <summary>
    /// Persistent player-facing accessibility options.
    /// </summary>
    public static class AccessibilityPreferences
    {
        private const string CaptionsKey = "SpaceAndCrafts.Accessibility.Captions";
        private const string TextScaleKey = "SpaceAndCrafts.Accessibility.TextScale";
        private const float MinimumTextScale = 1f;
        private const float MaximumTextScale = 2f;
        private static readonly float[] TextScaleSteps = { 1f, 1.15f, 1.3f, 1.5f, 1.75f, 2f };

        public static event Action<float> TextScaleChanged;

        // Keep important audio cues captioned unless the player turns captions off.
        public static bool CaptionsEnabled => PlayerPrefs.GetInt(CaptionsKey, 1) != 0;

        public static float TextScale => Mathf.Clamp(
            PlayerPrefs.GetFloat(TextScaleKey, MinimumTextScale), MinimumTextScale, MaximumTextScale);

        public static float NextTextScale
        {
            get
            {
                var current = TextScale;
                for (var i = 0; i < TextScaleSteps.Length; i++)
                {
                    if (current < TextScaleSteps[i] - 0.01f)
                    {
                        return TextScaleSteps[i];
                    }
                }

                return TextScaleSteps[0];
            }
        }

        public static void SetCaptionsEnabled(bool enabled)
        {
            var value = enabled ? 1 : 0;
            if (PlayerPrefs.GetInt(CaptionsKey, 1) == value)
            {
                return;
            }

            PlayerPrefs.SetInt(CaptionsKey, value);
            PlayerPrefs.Save();
        }

        public static void SetTextScale(float scale)
        {
            var value = Mathf.Clamp(
                Mathf.Round(scale * 20f) / 20f, MinimumTextScale, MaximumTextScale);
            if (Mathf.Approximately(TextScale, value))
            {
                return;
            }

            PlayerPrefs.SetFloat(TextScaleKey, value);
            PlayerPrefs.Save();
            TextScaleChanged?.Invoke(value);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            TextScaleChanged = null;
        }
    }
}
