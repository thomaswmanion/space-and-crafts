#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class ScrapSpitterCoverProbe
    {
        // Tests the production ballistic clearance query against real colliders
        // in an isolated space. This does not exercise the full attack state machine.
        public static IEnumerator Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); yield break; }

            var query = typeof(ScrapSpitter).GetMethod("HasClearShotTo",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (query == null) { done(false, "Ballistic clearance query missing."); yield break; }

            var actor = new GameObject("Spitter clearance probe");
            actor.SetActive(false);
            var spitter = actor.AddComponent<ScrapSpitter>();
            actor.transform.position = Vector3.up * 2000f;
            GameObject cover = null;
            bool clear = false, blocked = false, reopened = false;
            try
            {
                var target = actor.transform.position + Vector3.forward * 5f + Vector3.up;
                Physics.SyncTransforms();
                clear = (bool)query.Invoke(spitter, new object[] { target });
                cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cover.name = "Temporary ballistic cover";
                cover.transform.position = actor.transform.position + Vector3.forward * 2.5f + Vector3.up;
                cover.transform.localScale = new Vector3(2f, 3f, .4f);
                Physics.SyncTransforms();
                blocked = !(bool)query.Invoke(spitter, new object[] { target });
                cover.transform.position += Vector3.right * 10f;
                Physics.SyncTransforms();
                reopened = (bool)query.Invoke(spitter, new object[] { target });
            }
            finally
            {
                if (cover != null) UnityEngine.Object.Destroy(cover);
                UnityEngine.Object.Destroy(actor);
            }
            done(clear && blocked && reopened,
                $"Ballistic clearance: open={clear}, covered={blocked}, reopened={reopened}. Query-level collider test.");
            yield break;
        }
    }
}
#endif
