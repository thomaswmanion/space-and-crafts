using UnityEngine;

namespace SpaceAndCrafts.Rendering
{
    /// <summary>Creates runtime opaque materials from a serialized URP material.
    /// The Resources reference keeps the shader in player builds.</summary>
    public static class RuntimeSurfaceMaterials
    {
        private static Material _template;

        public static Material OpaqueTemplate
        {
            get
            {
                if (_template == null)
                    _template = Resources.Load<Material>("Rendering/RuntimeOpaqueLit");
                return _template;
            }
        }

        public static Material CreateOpaque(string name, Color color)
        {
            if (OpaqueTemplate == null)
            {
                Debug.LogError("Missing runtime opaque material template.");
                return null;
            }

            var material = new Material(_template) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", .25f);
            return material;
        }
    }
}
