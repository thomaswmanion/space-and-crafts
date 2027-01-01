#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.DebugTools
{
    public static class ArrivalAudioAcceptanceProbe
    {
        // Run only in the isolated Arrival Play Mode session.
        public static IEnumerator Run(Action<bool, string> done)
        {
            if (!Application.isPlaying || !PersistentStoragePaths.IsEditorIsolatedSessionActive
                || SceneManager.GetActiveScene().name != "RainbowWorld_Arrival")
            {
                done(false, "Isolated Arrival Play Mode required.");
                yield break;
            }
            yield return null;
            var sfx = TempSfxPlayer.Ensure();
            var ambience = UnityEngine.Object.FindAnyObjectByType<ArrivalFjordAmbience>();
            var craft = UnityEngine.Object.FindAnyObjectByType<RainbowCraftSoundscape>();
            var ambientSource = ambience != null ? ambience.GetComponent<AudioSource>() : null;
            var sources = craft != null ? craft.GetComponentsInChildren<AudioSource>(true) : Array.Empty<AudioSource>();
            int validLoops = 0;
            foreach (var source in sources)
                if (source != null && source.loop && source.clip != null && source.clip.samples > 0
                    && source.panStereo >= -1f && source.panStereo <= 1f) validLoops++;
            int jumps = sfx.JumpCuePlayCountForDiagnostics;
            int hits = sfx.RelayHitCuePlayCountForDiagnostics;
            TempSfxPlayer.PlayJump();
            TempSfxPlayer.PlayRattleWarning();
            TempSfxPlayer.PlayRattleRelayOpen();
            TempSfxPlayer.PlayRattleRelayHit();
            yield return null;
            bool routed = sfx.AudioSourceReadyForDiagnostics && sfx.HasMovementCueClipsForDiagnostics
                && sfx.JumpCuePlayCountForDiagnostics > jumps;
            bool rattle = sfx.HasRattleCuesForDiagnostics && sfx.RelayHitCuePlayCountForDiagnostics > hits;
            bool stereo = ambientSource != null && ambientSource.loop && ambientSource.clip != null
                && ambientSource.clip.channels == 2 && ambientSource.clip.samples > 0;
            var motor = UnityEngine.Object.FindAnyObjectByType<SpaceAndCrafts.Player.SplatMotor>();
            bool crossfade = false, muted = false;
            if (motor != null && ambience != null)
            {
                var originalPosition = motor.transform.position;
                var motorEnabled = motor.enabled;
                try
                {
                    motor.enabled = false;
                    AudioPreferences.SetTestVolumes(1f, 1f);
                    motor.transform.position = new Vector3(0f, originalPosition.y, -60f);
                    yield return new WaitForSecondsRealtime(2f);
                    float meadowWind = ambience.WindGainForDiagnostics;
                    float meadowCreek = ambience.CreekGainForDiagnostics;
                    motor.transform.position = new Vector3(0f, originalPosition.y, 33f);
                    yield return new WaitForSecondsRealtime(2f);
                    crossfade = meadowWind > .01f && meadowCreek < .001f
                        && ambience.CreekGainForDiagnostics > .01f
                        && ambience.WindGainForDiagnostics < meadowWind
                        && ambience.CreekBlendForDiagnostics > .95f;
                    AudioPreferences.SetTestVolumes(0f, 1f);
                    yield return null;
                    muted = ambience.WindGainForDiagnostics < .001f
                        && ambience.CreekGainForDiagnostics < .001f;
                }
                finally
                {
                    motor.transform.position = originalPosition;
                    motor.enabled = motorEnabled;
                    AudioPreferences.SetTestVolumes(null, null);
                }
            }
            done(routed && rattle && stereo && validLoops >= 2 && crossfade && muted,
                $"Movement cue routed={routed}, Rattle cues={rattle}, stereo ambient loop={stereo}, craft loops={validLoops}. "
                + $"Creek crossfade={crossfade}, mute={muted}. Checks gain routing; audible mix requires listening.");
        }
    }
}
#endif
