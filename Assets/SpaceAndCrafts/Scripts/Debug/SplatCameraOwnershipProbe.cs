#if UNITY_EDITOR
using System;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.Core;

namespace SpaceAndCrafts.Debugging
{
    public static class SplatCameraOwnershipProbe
    {
        public static void Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); return; }
            bool held = PlatformingCameraRig.IsManualLookOwned(10.5f, 10f);
            bool released = !PlatformingCameraRig.IsManualLookOwned(10.7f, 10f);
            bool fresh = PlatformingCameraRig.IsManualLookOwned(10f, 10f);
            done(held && released && fresh,
                $"Manual look ownership held={held}, released={released}, fresh={fresh}. Helper-level timing test; camera feel unreviewed.");
        }
    }
}
#endif
