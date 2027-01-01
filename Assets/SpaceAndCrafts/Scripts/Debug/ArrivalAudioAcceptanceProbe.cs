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
            done(routed && rattle && stereo && validLoops >= 2,
                $"Movement cue routed={routed}, Rattle cues={rattle}, stereo ambient loop={stereo}, craft loops={validLoops}. "
                + "Checks generated clips and routing; audible mix and location transitions require listening.");
        }
    }
}
#endif
