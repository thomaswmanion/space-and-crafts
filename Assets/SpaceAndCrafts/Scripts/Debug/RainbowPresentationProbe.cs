#if UNITY_EDITOR
using System;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowPresentationProbe
    {
        public static void Run(Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive)
            { done(false, "Isolated session required."); return; }
            TextMesh front = null, back = null;
            foreach (var text in UnityEngine.Object.FindObjectsByType<TextMesh>())
            {
                if (text.transform.parent == null || text.transform.parent.name != "Castle sign") continue;
                if (text.name == "Front label") front = text;
                if (text.name == "Back label") back = text;
            }
            bool faces = front != null && back != null && front.text == back.text
                && Vector3.Dot(front.transform.forward, back.transform.forward) < -.99f
                && Vector3.Dot(front.transform.forward, back.transform.position - front.transform.position) > .1f;
            bool near = RainbowKingdomEndingDirector.TryGetVisitorFacing(Vector3.zero, Vector3.right * 3f,
                out var facing) && Vector3.Dot(facing * Vector3.forward, Vector3.right) > .99f;
            bool far = !RainbowKingdomEndingDirector.TryGetVisitorFacing(Vector3.zero, Vector3.right * 8f, out _);
            done(faces && near && far, $"Castle sign opposing faces={faces}, visitor near/far={near}/{far}. Geometry and direction only.");
        }
    }
}
#endif
