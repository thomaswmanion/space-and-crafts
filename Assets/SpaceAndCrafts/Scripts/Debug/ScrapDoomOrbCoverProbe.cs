#if UNITY_EDITOR
using System;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class ScrapDoomOrbCoverProbe
    {
        public static void Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); return; }
            var root = new GameObject("Doom Orb pulse cover test");
            root.transform.position = Vector3.up * 2000f;
            try
            {
                var actor = new GameObject("Orb");
                actor.SetActive(false);
                actor.transform.SetParent(root.transform, false);
                var orb = actor.AddComponent<ScrapDoomOrb>();
                var player = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                player.transform.SetParent(root.transform, false);
                player.transform.localPosition = Vector3.right * 4f + Vector3.up * .4f;
                var source = root.transform.position;
                var target = source + Vector3.right * 4f;
                Physics.SyncTransforms();
                bool open = orb.HasClearGroundPulsePath(source, target, player.transform);
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.SetParent(root.transform, false);
                wall.transform.localPosition = Vector3.right * 2f + Vector3.up * .5f;
                wall.transform.localScale = new Vector3(.25f, 2f, 2f);
                Physics.SyncTransforms();
                bool blocked = !orb.HasClearGroundPulsePath(source, target, player.transform);
                UnityEngine.Object.DestroyImmediate(wall);
                Physics.SyncTransforms();
                bool reopened = orb.HasClearGroundPulsePath(source, target, player.transform);
                done(open && blocked && reopened,
                    $"Open={open}, covered={blocked}, reopened={reopened}. Staged collider path test.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
#endif
