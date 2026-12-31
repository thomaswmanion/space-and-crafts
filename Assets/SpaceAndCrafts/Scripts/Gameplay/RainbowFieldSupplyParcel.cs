using SpaceAndCrafts.Rendering;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    public sealed class RainbowFieldSupplyParcel : MonoBehaviour
    {
        private readonly Renderer[] seals = new Renderer[3];
        private Material surface;
        private MaterialPropertyBlock block;
        private static readonly Color[] Colors = {
            new(.15f,.74f,.69f), new(.85f,.35f,.43f), new(.48f,.42f,.88f)
        };

        public static RainbowFieldSupplyParcel Create(Transform player)
        {
            if (player == null) return null;
            var root = new GameObject("Carried field supply parcel");
            root.transform.SetParent(player, false);
            root.transform.localPosition = new Vector3(.35f,.88f,-.32f);
            root.transform.localRotation = Quaternion.Euler(0,0,-8);
            var parcel = root.AddComponent<RainbowFieldSupplyParcel>();
            parcel.Build();
            return parcel;
        }

        private Renderer Part(PrimitiveType type, Vector3 p, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = p;
            go.transform.localScale = scale;
            go.GetComponent<Collider>().enabled = false;
            var r = go.GetComponent<Renderer>();
            if (surface != null) r.sharedMaterial = surface;
            block.Clear();
            block.SetColor("_BaseColor", color); block.SetColor("_Color", color);
            r.SetPropertyBlock(block);
            return r;
        }

        private void Build()
        {
            block = new MaterialPropertyBlock();
            surface = RuntimeSurfaceMaterials.CreateOpaque("Parcel pigments", Color.white);
            Part(PrimitiveType.Cube, Vector3.zero, new Vector3(.43f,.46f,.24f), new Color(.68f,.39f,.19f));
            var strap = new Color(.91f,.71f,.37f);
            Part(PrimitiveType.Cube, new Vector3(-.14f,0,-.01f), new Vector3(.055f,.48f,.26f), strap);
            Part(PrimitiveType.Cube, new Vector3(.14f,0,-.01f), new Vector3(.055f,.48f,.26f), strap);
            for (int i=0;i<3;i++)
                seals[i] = Part(PrimitiveType.Sphere, new Vector3((i-1)*.12f,.02f,-.145f),
                    new Vector3(.09f,.09f,.045f), Colors[i]);
        }

        public void SetDelivered(int mask)
        {
            if (block == null) return;
            for (int i=0;i<3;i++)
            {
                if (seals[i] == null) continue;
                var color = (mask & (1 << i)) != 0 ? new Color(.91f,.77f,.42f) : Colors[i];
                block.Clear();
                block.SetColor("_BaseColor", color); block.SetColor("_Color", color);
                seals[i].SetPropertyBlock(block);
            }
        }

        private void OnDestroy() { if (surface != null) Destroy(surface); }
    }
}
