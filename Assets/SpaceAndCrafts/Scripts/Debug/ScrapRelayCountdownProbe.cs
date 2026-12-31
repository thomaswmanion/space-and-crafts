#if UNITY_EDITOR
using System;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;

namespace SpaceAndCrafts.Debugging
{
    public static class ScrapRelayCountdownProbe
    {
        public static void Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); return; }
            string early = ScrapStormSentinel.RelayCountdownCaption(4, 0, 3);
            string late = ScrapStormSentinel.RelayCountdownCaption(1, 2, 3);
            bool pass = early.Contains("4s") && early.Contains("STOMP (0/3)")
                && late.Contains("1s") && late.Contains("STOMP (2/3)");
            done(pass, $"Countdown captions: {early} / {late}. Formatting helper only.");
        }
    }
}
#endif
