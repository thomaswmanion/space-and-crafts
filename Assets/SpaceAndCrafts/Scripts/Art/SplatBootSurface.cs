using System;
using UnityEngine;

namespace SpaceAndCrafts.Art
{
    /// <summary>Splits the authored limb material at foot-weighted triangles on a private skin copy.</summary>
    public sealed class SplatBootSurface : IDisposable
    {
        private SkinnedMeshRenderer skin;
        private Mesh originalMesh, mesh;
        private Material[] originalMaterials;
        private Material bootMaterial;

        private SplatBootSurface() { }

        public bool IsFor(SkinnedMeshRenderer renderer) => skin != null && skin == renderer;

        public static SplatBootSurface TryCreate(SkinnedMeshRenderer renderer)
        {
            if (renderer == null || renderer.sharedMesh == null || !renderer.sharedMesh.isReadable)
                return null;
            var source = renderer.sharedMesh;
            var materials = renderer.sharedMaterials;
            var bones = renderer.bones;
            if (materials.Length != source.subMeshCount || bones == null || bones.Length == 0)
                return null;
            int limb = -1, left = -1, right = -1, leftToe = -1, rightToe = -1;
            for (int i = 0; i < materials.Length; i++)
                if (materials[i] != null && (materials[i].name == "Mat_Splat_Limbs"
                    || materials[i].name == "Mat_Splat_Limbs (Instance)")) limb = i;
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                var name = bones[i].name;
                if (name == "LeftFoot") left = i;
                if (name == "RightFoot") right = i;
                if (name == "LeftToeBase") leftToe = i;
                if (name == "RightToeBase") rightToe = i;
            }
            if (limb < 0 || left < 0 || right < 0 || source.GetTopology(limb) != MeshTopology.Triangles)
                return null;
            var weights = source.boneWeights;
            var triangles = source.GetTriangles(limb);
            if (weights.Length != source.vertexCount || triangles.Length % 3 != 0) return null;
            float Foot(BoneWeight w)
            {
                // Toe bones bend independently during push-off. Their influence belongs
                // to the boot too, otherwise the toe can switch back to limb purple.
                float Weight(int index, float value) => index == left || index == right
                    || index == leftToe || index == rightToe ? value : 0f;
                return Weight(w.boneIndex0, w.weight0) + Weight(w.boneIndex1, w.weight1)
                    + Weight(w.boneIndex2, w.weight2) + Weight(w.boneIndex3, w.weight3);
            }
            var arms = new System.Collections.Generic.List<int>();
            var feet = new System.Collections.Generic.List<int>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                // Keep ankle transition triangles purple to avoid pink bleeding onto the legs.
                var target = Foot(weights[a]) >= .75f && Foot(weights[b]) >= .75f
                    && Foot(weights[c]) >= .75f ? feet : arms;
                target.Add(a); target.Add(b); target.Add(c);
            }
            if (feet.Count == 0 || arms.Count == 0) return null;
            var result = new SplatBootSurface { skin = renderer, originalMesh = source, originalMaterials = materials };
            try
            {
                result.mesh = UnityEngine.Object.Instantiate(source);
                result.mesh.name = source.name + " Boots";
                int boot = result.mesh.subMeshCount;
                result.mesh.subMeshCount = boot + 1;
                result.mesh.SetTriangles(arms, limb, false);
                result.mesh.SetTriangles(feet, boot, false);
                result.bootMaterial = new Material(materials[limb]) { name = "Mat_Splat_Boots" };
                var pink = new Color(.78f, .075f, .22f, 1f);
                if (result.bootMaterial.HasProperty("_BaseColor")) result.bootMaterial.SetColor("_BaseColor", pink);
                if (result.bootMaterial.HasProperty("_Color")) result.bootMaterial.SetColor("_Color", pink);
                if (result.bootMaterial.HasProperty("_EmissionColor"))
                    result.bootMaterial.SetColor("_EmissionColor", new Color(.025f, .002f, .006f, 1f));
                var expanded = new Material[materials.Length + 1];
                Array.Copy(materials, expanded, materials.Length);
                expanded[boot] = result.bootMaterial;
                renderer.sharedMesh = result.mesh;
                renderer.sharedMaterials = expanded;
                return result;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Splat boot surface unavailable: " + e.Message);
                result.Dispose();
                return null;
            }
        }

        public void Dispose()
        {
            if (skin != null && skin.sharedMesh == mesh)
            {
                skin.sharedMesh = originalMesh;
                skin.sharedMaterials = originalMaterials;
            }
            if (mesh != null) UnityEngine.Object.Destroy(mesh);
            if (bootMaterial != null) UnityEngine.Object.Destroy(bootMaterial);
            mesh = null;
            bootMaterial = null;
            skin = null;
        }
    }
}
