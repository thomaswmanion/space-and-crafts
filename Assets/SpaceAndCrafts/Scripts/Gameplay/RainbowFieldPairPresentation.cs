using SpaceAndCrafts.Rendering;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    public sealed class RainbowFieldPairPresentation : MonoBehaviour
    {
        private Transform moving, glow;
        private bool activeResult;
        private static readonly Color Wood = new(.47f,.27f,.15f);
        private static readonly Color Gold = new(1f,.74f,.22f);
        private static readonly Color Mint = new(.23f,.82f,.68f);
        private static readonly Color Violet = new(.65f,.44f,.92f);

        // Call after the default mechanism has initialized and before Create.
        // Keep its colliders and behaviour enabled for the launch interaction.
        public static void HideDefaultVisuals(Transform parent)
        {
            if (parent == null) return;
            foreach (var renderer in parent.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = false;
        }

        public static RainbowFieldPairPresentation Create(Transform parent, bool prism)
        {
            var go = new GameObject(prism ? "Prism beacon fittings" : "Spring launcher fittings");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<RainbowFieldPairPresentation>();
            view.Build(prism);
            return view;
        }

        private static Transform Group(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        private static void Piece(Transform parent, PrimitiveType shape, Vector3 pos, Vector3 scale, Color color, Quaternion rotation = default)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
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

        private void Build(bool prism)
        {
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .08f, new Vector3(1.8f,.08f,1.8f), Wood);
            moving = Group(transform, "Moving mechanism", Vector3.up * .15f);
            if (prism)
            {
                Piece(moving, PrimitiveType.Cylinder, Vector3.up * .22f, new Vector3(.75f,.22f,.75f), Gold);
                Piece(moving, PrimitiveType.Capsule, Vector3.up * 1.02f, new Vector3(.60f,.74f,.60f), Violet, Quaternion.Euler(0,0,12));
                for (int i=0; i<3; i++)
                {
                    float a = i * Mathf.PI * 2f / 3f;
                    Piece(moving, PrimitiveType.Cube, new Vector3(Mathf.Cos(a)*.48f,.60f,Mathf.Sin(a)*.48f),
                        new Vector3(.14f,.75f,.14f), Gold);
                }
            }
            else
            {
                for (int i=0; i<5; i++)
                    Piece(moving, PrimitiveType.Cylinder, Vector3.up * (.10f+i*.12f), new Vector3(.74f-i*.04f,.045f,.74f-i*.04f), Gold);
                Piece(moving, PrimitiveType.Cylinder, Vector3.up * .72f, new Vector3(1.2f,.09f,1.2f), Mint);
                for (int i=0; i<4; i++)
                    Piece(moving, PrimitiveType.Cube, Quaternion.Euler(0,i*90,0)*new Vector3(.65f,.76f,0),
                        new Vector3(.20f,.10f,.20f), Violet);
            }
            glow = Group(transform, "Active marker", Vector3.up * 2.0f);
            Piece(glow, PrimitiveType.Sphere, Vector3.zero, Vector3.one * .20f, Mint);
            SetActiveResult(false);
        }

        public void SetActiveResult(bool value)
        {
            activeResult = value;
            if (glow != null) glow.gameObject.SetActive(value);
        }

        private void Update()
        {
            if (!activeResult || moving == null) return;
            moving.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * 1.8f) * 12f, 0);
            if (glow != null) glow.localScale = Vector3.one * (1f + .15f * Mathf.Sin(Time.time * 4f));
        }
    }
}
