#if UNITY_EDITOR
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowHubJetAtlasProbe
    {
        // Run in a fresh isolated Arrival session before completing the experiment.
        public static bool Run(out string report)
        {
            var atlas = Object.FindAnyObjectByType<RainbowExpanseAtlas>();
            var experiment = Object.FindAnyObjectByType<RainbowHubJetExperiment>();
            var player = Object.FindAnyObjectByType<SplatMotor>();
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || atlas == null || experiment == null
                || player == null || experiment.IsComplete)
            {
                report = "Fresh isolated Arrival session required.";
                return false;
            }
            bool tracked = atlas.TryTrackHubJetExperiment();
            bool visible = atlas.TryGetTrackedHubJetExperiment(out var target);
            bool finite = !float.IsNaN(target.x) && !float.IsInfinity(target.x)
                && !float.IsNaN(target.y) && !float.IsInfinity(target.y)
                && !float.IsNaN(target.z) && !float.IsInfinity(target.z);
            bool landingMatches = !experiment.HasLanding || Vector3.Distance(target, experiment.LandingPosition) < .1f;
            report = $"Hub Jet atlas tracked={tracked}, readable={visible}, finite={finite}, landing match={landingMatches}. Staged atlas API only.";
            return tracked && visible && finite && landingMatches;
        }
    }
}
#endif
