using SpaceAndCrafts.Rendering;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Small iron field load with a visible direction mark.</summary>
    public static class RainbowPortablePuckVisual
    {
        public static void Create(Transform root)
        {
            if (root == null) return;
            var target = root.gameObject.AddComponent<SphereCollider>();
            target.isTrigger = true;
            target.radius = .4f;
            target.center = Vector3.down * .16f;
            var art = new GameObject("Iron puck fittings").transform;
            art.SetParent(root, false);
            art.localPosition = Vector3.down * .16f;
            var iron = new Color(.24f, .32f, .41f);
            var edge = new Color(.46f, .57f, .65f);
            var brass = new Color(.98f, .66f, .25f);
            var enamel = new Color(.22f, .79f, .83f);
            Piece(art, PrimitiveType.Cylinder, Vector3.zero, new Vector3(.72f, .15f, .72f), iron);
            Piece(art, PrimitiveType.Cylinder, Vector3.up * .12f, new Vector3(.65f, .035f, .65f), edge);
            Piece(art, PrimitiveType.Cylinder, Vector3.up * .155f, new Vector3(.37f, .025f, .37f), enamel);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                Vector3 rim = new Vector3(Mathf.Cos(a) * .29f, .16f, Mathf.Sin(a) * .29f);
                Piece(art, PrimitiveType.Cylinder, rim, new Vector3(.065f, .025f, .065f), brass);
            }
            var mark = Piece(art, PrimitiveType.Cube, Vector3.up * .19f,
                new Vector3(.045f, .018f, .23f), brass);
            for (int side = -1; side <= 1; side += 2)
            {
                var wing = Piece(art, PrimitiveType.Cube, new Vector3(side * .042f, .19f, .07f),
                    new Vector3(.04f, .018f, .12f), brass);
                wing.localRotation = Quaternion.Euler(0, -side * 42f, 0);
            }
        }

        private static Transform Piece(Transform root, PrimitiveType shape, Vector3 position, Vector3 scale, Color color)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.transform.SetParent(root, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Collider>().enabled = false;
            var renderer = part.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null)
                renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
            return part.transform;
        }
    }
}
