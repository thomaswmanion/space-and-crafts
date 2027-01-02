#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class SplatMotionSurfaceAcceptanceProbe
    {
        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null)
            { done(false, "Isolated player required."); yield break; }
            var visual = SplatMeshyVisualMode.ResolveVisual(motor.transform);
            if (visual == null) { done(false, "Imported visual missing."); yield break; }
            var renderers = visual.GetComponentsInChildren<Renderer>(true);
            var materials = new Material[renderers.Length][];
            var rotations = new Quaternion[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                materials[i] = renderers[i].sharedMaterials;
                rotations[i] = Quaternion.Inverse(motor.transform.rotation) * renderers[i].transform.rotation;
            }
            var bones = new System.Collections.Generic.List<Transform>();
            var boneRotations = new System.Collections.Generic.List<Quaternion>();
            int stableCloth = 0;
            foreach (var renderer in renderers)
            {
                foreach (var material in renderer.sharedMaterials)
                    if (material != null && material.name.EndsWith("_StableShell", StringComparison.Ordinal)
                        && material.HasProperty("_ReceiveShadows") && material.GetFloat("_ReceiveShadows") == 0f
                        && (!material.HasProperty("_BumpScale") || material.GetFloat("_BumpScale") == 0f)) stableCloth++;
                if (!(renderer is SkinnedMeshRenderer skin)) continue;
                foreach (var bone in skin.bones)
                {
                    if (bone == null || bones.Contains(bone) ||
                        !(bone.name == "Body" || bone.name == "Head")) continue;
                    bones.Add(bone);
                    boneRotations.Add(bone.localRotation);
                }
            }
            float maxStep = 0f, boneStep = 0f, travel = 0f;
            bool stable = renderers.Length > 0 && stableCloth > 0 && bones.Count > 0;
            var start = motor.transform.position;
            try
            {
                for (int phase = 0; phase < 3; phase++)
                {
                    float until = Time.time + 1.2f;
                    input.DebugSetMove(phase == 0 ? Vector2.zero :
                        phase == 1 ? new Vector2(.8f, .3f) : Vector2.up);
                    while (Time.time < until)
                    {
                        yield return null;
                        for (int i = 0; i < bones.Count; i++)
                        {
                            if (bones[i] == null) { stable = false; continue; }
                            var rotation = bones[i].localRotation;
                            boneStep = Mathf.Max(boneStep, Quaternion.Angle(boneRotations[i], rotation));
                            boneRotations[i] = rotation;
                        }
                        for (int i = 0; i < renderers.Length; i++)
                        {
                            if (renderers[i] == null) { stable = false; continue; }
                            var current = renderers[i].sharedMaterials;
                            if (current.Length != materials[i].Length) { stable = false; continue; }
                            for (int j = 0; j < current.Length; j++)
                                if (current[j] != materials[i][j]) stable = false;
                            var rotation = Quaternion.Inverse(motor.transform.rotation) * renderers[i].transform.rotation;
                            maxStep = Mathf.Max(maxStep, Quaternion.Angle(rotations[i], rotation));
                            rotations[i] = rotation;
                        }
                    }
                }
                travel = Vector3.ProjectOnPlane(motor.transform.position - start, Vector3.up).magnitude;
                done(stable && travel > 1f && maxStep < 60f && boneStep > 0.01f && boneStep < 75f,
                    $"Renderers={renderers.Length}, stable cloth slots={stableCloth}, bones={bones.Count}, materials stable={stable}, max renderer/bone step={maxStep:F2}/{boneStep:F2} degrees, displacement={travel:F2}m. Pixel shimmer and physical feel require visual review.");
            }
            finally { input.DebugClear(); }
        }
    }
}
#endif
