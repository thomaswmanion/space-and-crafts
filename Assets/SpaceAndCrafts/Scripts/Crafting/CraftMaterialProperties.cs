using System;

namespace SpaceAndCrafts.Crafting
{
    [Flags]
    public enum CraftMaterialTrait
    {
        None = 0,
        Flexible = 1 << 0,
        Elastic = 1 << 1,
        Adhesive = 1 << 2,
        Reflective = 1 << 3,
        Magnetic = 1 << 4,
        Lightweight = 1 << 5,
        SpringLatch = 1 << 6,
        MagneticLatch = 1 << 7,
        LightGuide = 1 << 8
    }

    /// <summary>Material traits and order-independent physical interactions for field recipes.</summary>
    public static class CraftMaterialProperties
    {
        public static CraftMaterialTrait Get(string id)
        {
            switch (id)
            {
                case "material_rainbow_field_fiber":
                    return CraftMaterialTrait.Flexible | CraftMaterialTrait.Lightweight;
                case "material_rainbow_field_resin":
                    return CraftMaterialTrait.Adhesive | CraftMaterialTrait.Reflective;
                case "material_rainbow_field_coil":
                    return CraftMaterialTrait.Elastic | CraftMaterialTrait.Magnetic;
                case "material_rainbow_field_iron":
                    return CraftMaterialTrait.Magnetic | CraftMaterialTrait.Reflective;
                case "material_rainbow_field_petal":
                    return CraftMaterialTrait.Lightweight | CraftMaterialTrait.Reflective | CraftMaterialTrait.Flexible;
                default:
                    return CraftMaterialTrait.None;
            }
        }

        public static CraftMaterialTrait Combine(string a, string b)
        {
            var first = Get(a);
            var second = Get(b);
            // Unknown or repeated materials cannot create a new physical interaction.
            if (first == CraftMaterialTrait.None || second == CraftMaterialTrait.None || a == b)
                return CraftMaterialTrait.None;
            var traits = first | second;
            if (Across(first, second, CraftMaterialTrait.Elastic, CraftMaterialTrait.Flexible))
                traits |= CraftMaterialTrait.SpringLatch;
            if (Across(first, second, CraftMaterialTrait.Magnetic, CraftMaterialTrait.Adhesive))
                traits |= CraftMaterialTrait.MagneticLatch;
            if (Across(first, second, CraftMaterialTrait.Reflective, CraftMaterialTrait.Lightweight))
                traits |= CraftMaterialTrait.LightGuide;
            return traits;
        }

        public static bool Has(CraftMaterialTrait traits, CraftMaterialTrait required)
            => required != CraftMaterialTrait.None && (traits & required) == required;

        private static bool Across(CraftMaterialTrait a, CraftMaterialTrait b,
            CraftMaterialTrait x, CraftMaterialTrait y)
            => (Has(a, x) && Has(b, y)) || (Has(a, y) && Has(b, x));
    }
}
