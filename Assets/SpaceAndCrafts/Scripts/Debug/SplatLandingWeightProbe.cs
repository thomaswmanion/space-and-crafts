#if UNITY_EDITOR
using System;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class SplatLandingWeightProbe
    {
        public static void Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); return; }
            float light = SplatFeelPresenter.LandingImpactWeight(2f);
            float medium = SplatFeelPresenter.LandingImpactWeight(8f);
            float hard = SplatFeelPresenter.LandingImpactWeight(14f);
            bool pass = Mathf.Approximately(light, 0f) && Mathf.Approximately(medium, .5f)
                && Mathf.Approximately(hard, 1f)
                && Mathf.Approximately(SplatFeelPresenter.LandingImpactWeight(30f), 1f);
            done(pass, $"Landing weights light={light:F2}, medium={medium:F2}, hard={hard:F2}. Helper test; rendered squash unreviewed.");
        }
    }
}
#endif
