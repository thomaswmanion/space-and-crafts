#if UNITY_EDITOR
using System;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowMagneticPuckTerrainProbe
    {
        public static void Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); return; }
            var root = new GameObject("Magnetic terrain probe");
            root.transform.position = Vector3.up * 2000f;
            try
            {
                GameObject Box(Vector3 position, Vector3 scale)
                {
                    var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    obj.transform.SetParent(root.transform, false);
                    obj.transform.localPosition = position;
                    obj.transform.localScale = scale;
                    return obj;
                }
                Box(new Vector3(0, -.5f, 0), new Vector3(4, 1, 4));
                var puckObject = new GameObject("Probe puck");
                puckObject.transform.SetParent(root.transform, false);
                puckObject.transform.localPosition = new Vector3(-1, .32f, 0);
                var puckCollider = puckObject.AddComponent<SphereCollider>();
                puckCollider.radius = .32f;
                var puck = puckObject.AddComponent<RainbowMagneticPuck>();
                Physics.SyncTransforms();
                puck.Attract(root.transform.position + Vector3.right, 1f);
                float open = puck.transform.localPosition.x;
                var wall = Box(new Vector3(1.35f, .5f, 0), new Vector3(.2f, 1, 2));
                Physics.SyncTransforms();
                puck.Attract(root.transform.position + Vector3.right * 2f, 1f);
                float blocked = puck.transform.localPosition.x;
                UnityEngine.Object.DestroyImmediate(wall);
                Physics.SyncTransforms();
                puck.Attract(root.transform.position + Vector3.right * 4f, 2f);
                float edge = puck.transform.localPosition.x;
                bool pass = open > .9f && blocked < 1.3f && edge < 2.1f && edge > blocked
                    && Mathf.Abs(puck.transform.localPosition.y - .32f) < .03f;
                done(pass, $"Open={open:F2}, blocked={blocked:F2}, edge={edge:F2}; staged terrain and wall.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
#endif
