using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Rendering;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Additional field inventions using the existing reusable material inventory.</summary>
    public sealed class RainbowAdvancedFieldCrafts : MonoBehaviour
    {
        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowAdvancedFieldCrafts") != null) return;
            var workshop = FindAnyObjectByType<RainbowMaterialWorkshop>();
            if (workshop == null) return;
            var root = new GameObject("RainbowAdvancedFieldCrafts");
            root.transform.SetParent(parent, true);
            root.AddComponent<RainbowAdvancedFieldCrafts>();
            var surface = RuntimeSurfaceMaterials.OpaqueTemplate;
            Add(root.transform, workshop, surface, -508f, 8f, "Windcloth Lift",
                "rainbow_windcloth_lift", new[] { RainbowMaterialWorkshop.Fiber, RainbowMaterialWorkshop.Petal },
                new Color(.33f,.76f,.81f), true,
                "Woven fiber spreads the wind force across the broad petal.");
            Add(root.transform, workshop, surface, -533f, 8f, "Spring Span",
                "rainbow_spring_span", new[] { RainbowMaterialWorkshop.Resin, RainbowMaterialWorkshop.Coil },
                new Color(.91f,.54f,.24f), false,
                "Hard resin binds the span while the coil flexes under load.");
        }

        private static void Add(Transform parent, RainbowMaterialWorkshop workshop, Material surface,
            float x, float z, string title, string id, string[] parts, Color color, bool lift, string lesson)
        {
            var go = new GameObject(title + " Bench");
            go.transform.SetParent(parent, true);
            go.transform.position = RainbowMaterialWorkshop.Ground(x,z);
            var pad = go.AddComponent<RainbowMaterialRecipePad>();
            pad.Setup(workshop, title, id, parts, color, lift, surface);
            workshop.RegisterRecipe(pad);
            var label = new GameObject("Material lesson");
            label.transform.SetParent(go.transform, false);
            label.transform.localPosition = Vector3.up * 2.1f;
            var text = label.AddComponent<TextMesh>();
            text.text = title + "\n" + lesson;
            text.fontSize = 42;
            text.characterSize = .021f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = color;
            go.AddComponent<FieldCraftLessonBillboard>().Target = label.transform;
        }
    }

    public sealed class FieldCraftLessonBillboard : MonoBehaviour
    {
        public Transform Target;
        private Camera view;
        private void LateUpdate()
        {
            if (Target == null) return;
            if (view == null) view = Camera.main;
            if (view == null) return;
            var delta = view.transform.position - transform.position;
            Target.gameObject.SetActive(delta.sqrMagnitude < 16f * 16f);
            if (delta.sqrMagnitude > .01f) Target.rotation = Quaternion.LookRotation(-delta);
        }
    }
}
