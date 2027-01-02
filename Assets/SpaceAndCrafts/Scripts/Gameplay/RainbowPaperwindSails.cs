using UnityEngine;
using UnityEngine.Rendering;
using SpaceAndCrafts.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    public sealed class RainbowPaperwindSails : MonoBehaviour
    {
        private Transform rotor;
        private Renderer[] panels;
        private MaterialPropertyBlock tint;
        private int mask;
        private static readonly Color[] Colors = {
            new Color(.95f,.46f,.29f), new Color(.95f,.75f,.33f), new Color(.31f,.78f,.85f)
        };

        public static RainbowPaperwindSails Create(Transform parent, Vector3 groundPoint)
        {
            var root = new GameObject("Paperwind sail mill");
            root.transform.SetParent(parent, true);
            root.transform.position = groundPoint;
            var mill = root.AddComponent<RainbowPaperwindSails>();
            mill.Build();
            mill.SetMask(0);
            return mill;
        }

        private Renderer Piece(Transform parent, PrimitiveType type, Vector3 pos, Vector3 size, Quaternion rotation, Color color)
        {
            var piece = GameObject.CreatePrimitive(type);
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = pos;
            piece.transform.localScale = size;
            piece.transform.localRotation = rotation;
            var collider = piece.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            var renderer = piece.GetComponent<Renderer>();
            renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color);
            properties.SetColor("_Color", color);
            renderer.SetPropertyBlock(properties);
            return renderer;
        }

        private void Build()
        {
            tint = new MaterialPropertyBlock();
            panels = new Renderer[3];
            var wood = new Color(.48f,.26f,.13f);
            var trim = new Color(.83f,.56f,.28f);
            Piece(transform, PrimitiveType.Cylinder, Vector3.up*.12f, new Vector3(1.1f,.12f,1.1f), Quaternion.identity, wood);
            Piece(transform, PrimitiveType.Cylinder, Vector3.up*1.2f, new Vector3(.25f,1.1f,.25f), Quaternion.identity, wood);
            rotor = new GameObject("Paper sail rotor").transform;
            rotor.SetParent(transform, false);
            rotor.localPosition = new Vector3(0,2.25f,-.2f);
            Piece(rotor, PrimitiveType.Cylinder, Vector3.zero, new Vector3(.35f,.22f,.35f), Quaternion.Euler(90,0,0), trim);
            for (int i=0;i<3;i++)
            {
                var arm = new GameObject("Folded sail arm").transform;
                arm.SetParent(rotor, false);
                arm.localRotation = Quaternion.Euler(0,0,i*120f);
                Piece(arm, PrimitiveType.Cube, Vector3.up*.92f, new Vector3(.09f,1.8f,.09f), Quaternion.identity, wood);
                panels[i] = Piece(arm, PrimitiveType.Cube, new Vector3(.34f,1.24f,0),
                    new Vector3(.65f,1.1f,.065f), Quaternion.Euler(0,12,-12), Colors[i]);
                Piece(arm, PrimitiveType.Cube, new Vector3(.36f,1.22f,-.05f),
                    new Vector3(.035f,1.02f,.045f), Quaternion.Euler(0,0,-12), trim);
            }
        }

        public void SetMask(int value)
        {
            mask = value & 7;
            if (panels == null || tint == null) return;
            for (int i=0;i<3;i++)
            {
                var color = (mask & (1<<i)) != 0 ? Colors[i] : Color.Lerp(Colors[i], new Color(.48f,.40f,.29f), .65f);
                tint.Clear();
                tint.SetColor("_BaseColor", color);
                tint.SetColor("_Color", color);
                panels[i].SetPropertyBlock(tint);
            }
        }

        private void Update()
        {
            if (rotor != null) rotor.Rotate(Vector3.forward, (12f + 12f * CountBands()) * Time.deltaTime, Space.Self);
        }

        private int CountBands() => (mask & 1) + ((mask >> 1) & 1) + ((mask >> 2) & 1);
    }
}
