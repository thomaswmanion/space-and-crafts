using SpaceAndCrafts.Rendering;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Handcrafted windkeeper and the changing Breezewick installation.</summary>
    public sealed class RainbowBreezewickPresentation : MonoBehaviour
    {
        private Transform keeper, rotor;
        private GameObject broken, restored, sail, span;
        private bool complete, useWind;
        private static readonly Color Wood = new(.49f,.27f,.14f);
        private static readonly Color Gold = new(1f,.72f,.23f);
        private static readonly Color Mint = new(.22f,.79f,.65f);
        private static readonly Color Lilac = new(.59f,.43f,.89f);
        private static readonly Color Cream = new(.96f,.85f,.63f);
        private static readonly Color Ink = new(.12f,.13f,.25f);

        public static RainbowBreezewickPresentation Create(Transform parent, Vector3 position)
        {
            var existing = parent.Find("BreezewickPresentation");
            if (existing != null) return existing.GetComponent<RainbowBreezewickPresentation>();
            var root = new GameObject("BreezewickPresentation");
            root.transform.SetParent(parent, true);
            root.transform.position = position;
            var view = root.AddComponent<RainbowBreezewickPresentation>();
            view.Build();
            return view;
        }

        private static Transform Group(Transform parent, string name, Vector3 p)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = p;
            return t;
        }

        private static void Piece(Transform parent, PrimitiveType shape, Vector3 p, Vector3 scale,
            Color color, Quaternion rotation = default)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = p;
            go.transform.localScale = scale;
            go.transform.localRotation = rotation == default ? Quaternion.identity : rotation;
            go.GetComponent<Collider>().enabled = false;
            var r = go.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null) r.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            r.SetPropertyBlock(block);
        }

        private void Build()
        {
            // The keeper stands beside the work, leaving the interaction point clear.
            keeper = Group(transform, "Windkeeper", new Vector3(2.7f, 0, .3f));
            Piece(keeper, PrimitiveType.Sphere, new Vector3(0,.75f,0), new Vector3(.8f,1.04f,.64f), Mint);
            Piece(keeper, PrimitiveType.Sphere, new Vector3(0,1.32f,0), new Vector3(.79f,.67f,.66f), Cream);
            Piece(keeper, PrimitiveType.Cylinder, new Vector3(0,1.62f,0), new Vector3(.91f,.08f,.78f), Gold);
            Piece(keeper, PrimitiveType.Sphere, new Vector3(0,1.72f,0), new Vector3(.61f,.36f,.59f), Lilac);
            for (int i = -1; i <= 1; i += 2)
            {
                Piece(keeper, PrimitiveType.Sphere, new Vector3(i*.15f,1.36f,-.304f),
                    new Vector3(.105f,.17f,.075f), Ink);
                Piece(keeper, PrimitiveType.Sphere, new Vector3(i*.25f,.22f,-.09f),
                    new Vector3(.28f,.26f,.43f), Wood);
                Piece(keeper, PrimitiveType.Sphere, new Vector3(i*.48f,.87f,0),
                    new Vector3(.25f,.53f,.26f), Cream, Quaternion.Euler(0,0,i*22));
            }
            var work = Group(transform, "Breezewick mill", new Vector3(0,0,2.8f));
            Piece(work, PrimitiveType.Cylinder, new Vector3(0,.12f,0), new Vector3(2.2f,.13f,2.2f), Wood);
            Piece(work, PrimitiveType.Cylinder, new Vector3(0,1.05f,0), new Vector3(.35f,1.0f,.35f), Wood);
            rotor = Group(work, "Mill rotor", new Vector3(0,2.0f,-.18f));
            Piece(rotor, PrimitiveType.Sphere, Vector3.zero, Vector3.one*.42f, Gold);
            for (int i=0; i<4; i++)
            {
                var arm = Group(rotor, "Paddle", Vector3.zero);
                arm.localRotation = Quaternion.Euler(0,0,i*90f);
                Piece(arm, PrimitiveType.Cube, Vector3.up*.52f, new Vector3(.10f,1.0f,.10f), Wood);
                Piece(arm, PrimitiveType.Cube, new Vector3(.17f,.86f,0), new Vector3(.43f,.53f,.10f),
                    i%2 == 0 ? Mint : Lilac, Quaternion.Euler(0,0,-12));
            }
            broken = Group(work, "Unfinished fittings", Vector3.zero).gameObject;
            Piece(broken.transform, PrimitiveType.Cube, new Vector3(-1.1f,.18f,0), new Vector3(.65f,.15f,.28f),
                Gold, Quaternion.Euler(0,24,0));
            restored = Group(work, "Restored fittings", Vector3.zero).gameObject;
            sail = Group(restored.transform, "Windcloth repair", Vector3.zero).gameObject;
            for (int i=0; i<3; i++)
                Piece(sail.transform, PrimitiveType.Cube, new Vector3((i-1)*.35f,1.15f,.13f),
                    new Vector3(.33f,1.25f,.12f), i == 1 ? Gold : Mint, Quaternion.Euler(0,0,-8));
            span = Group(restored.transform, "Spring span repair", Vector3.zero).gameObject;
            for (int i=0; i<5; i++)
                Piece(span.transform, PrimitiveType.Cube, new Vector3((i-2)*.38f,.42f,-.55f),
                    new Vector3(.34f,.16f,1.08f), i%2 == 0 ? Gold : Wood);
            SetRestored(false);
        }

        public void SetRestored(bool value)
        {
            complete = value;
            if (broken != null) broken.SetActive(!value);
            if (restored != null) restored.SetActive(value);
            ApplyChoice();
        }
        public void SetChoice(bool windcloth)
        {
            useWind = windcloth;
            ApplyChoice();
        }
        private void ApplyChoice()
        {
            if (sail != null) sail.SetActive(useWind);
            if (span != null) span.SetActive(!useWind);
        }
        private void Update()
        {
            if (keeper != null)
            {
                var p = keeper.localPosition;
                p.y = .04f * Mathf.Sin(Time.time * 2f);
                keeper.localPosition = p;
            }
            if (rotor != null && complete)
                rotor.Rotate(0, 0, Time.deltaTime * (useWind ? 70f : 42f), Space.Self);
        }
    }
}
