if (!SpaceAndCrafts.Core.PersistentStoragePaths.IsEditorIsolatedSessionActive)
    throw new System.InvalidOperationException("Isolated save session is not active; refusing to run route probe.");
var host = new UnityEngine.GameObject("TEMP_Iter2537_GulchLandRouteProbe");
UnityEngine.Object.DontDestroyOnLoad(host);
host.AddComponent<SpaceAndCrafts.Debugging.ArrivalGulchLandRouteProbe>();
UnityEngine.Debug.Log("[GulchLandProbe] probe started in isolated save session");
