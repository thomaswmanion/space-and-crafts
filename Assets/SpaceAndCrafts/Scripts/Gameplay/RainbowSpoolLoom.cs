using SpaceAndCrafts.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>A wooden hand loom with three independently restored thread bands.</summary>
    public sealed class RainbowSpoolLoom : MonoBehaviour
    {
        private Transform spool;
        private readonly Renderer[] bands = new Renderer[3];
        private MaterialPropertyBlock tint;
        private int restored;
        private float speed;
        public int RestoredMask => restored;

        public static RainbowSpoolLoom Create(Transform parent, Vector3 groundPoint)
        {
            var root = new GameObject("Spool Meadow hand loom");
            root.transform.SetParent(parent, true);
            root.transform.position = groundPoint;
            var loom = root.AddComponent<RainbowSpoolLoom>();
            loom.Build();
            loom.SetMask(0);
            return loom;
        }

        private static readonly Color Wood = new Color(.48f, .24f, .10f);
        private static readonly Color Edge = new Color(.83f, .54f, .25f);
        private static readonly Color[] Thread = {
            new Color(.93f,.38f,.45f), new Color(.97f,.74f,.24f), new Color(.30f,.78f,.72f)
        };

        private Renderer Piece(PrimitiveType type, Transform parent, Vector3 position,
            Vector3 scale, Quaternion rotation, Color color)
        {
            var part = GameObject.CreatePrimitive(type);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.transform.localRotation = rotation;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            var renderer = part.GetComponent<Renderer>();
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
            for (int side = -1; side <= 1; side += 2)
            {
                Piece(PrimitiveType.Cube, transform, new Vector3(side*1.25f,.14f,0),
                    new Vector3(.40f,.25f,1.7f), Quaternion.identity, Wood);
                Piece(PrimitiveType.Cube, transform, new Vector3(side*1.25f,1.12f,0),
                    new Vector3(.25f,2.05f,.34f), Quaternion.identity, Wood);
                Piece(PrimitiveType.Cylinder, transform, new Vector3(side*1.25f,2.19f,0),
                    new Vector3(.38f,.12f,.38f), Quaternion.identity, Edge);
            }
            Piece(PrimitiveType.Cube, transform, new Vector3(0,.53f,0),
                new Vector3(2.7f,.22f,.28f), Quaternion.identity, Wood);
            spool = new GameObject("Spinning wooden bobbin").transform;
            spool.SetParent(transform, false);
            spool.localPosition = new Vector3(0,1.65f,0);
            var axle = Quaternion.Euler(0,0,90);
            Piece(PrimitiveType.Cylinder, spool, Vector3.zero, new Vector3(.30f,1.53f,.30f), axle, Edge);
            for (int i = 0; i < 3; i++)
            {
                bands[i] = Piece(PrimitiveType.Cylinder, spool, new Vector3((i-1)*.62f,0,0),
                    new Vector3(.78f,.27f,.78f), axle, Thread[i]);
            }
            for (int i = -2; i <= 2; i++)
                Piece(PrimitiveType.Cube, spool, new Vector3(i*.52f,0,0),
                    new Vector3(.055f,.88f,.88f), Quaternion.identity, Wood);
            for (int i = -1; i <= 1; i++)
                Piece(PrimitiveType.Cube, transform, new Vector3(i*.62f,1.02f,.24f),
                    new Vector3(.10f,.93f,.04f), Quaternion.Euler(-12,0,0), Thread[i+1]);
        }

        public void SetMask(int mask)
        {
            restored = mask & 7;
            for (int i = 0; i < bands.Length; i++)
            {
                if (bands[i] == null) continue;
                var color = (restored & (1 << i)) != 0 ? Thread[i] : Wood;
                tint.Clear();
                tint.SetColor("_BaseColor", color);
                tint.SetColor("_Color", color);
                bands[i].SetPropertyBlock(tint);
            }
        }

        private void Update()
        {
            if (spool == null) return;
            float target = restored == 7 ? 42f : restored != 0 ? 15f : 0f;
            speed = Mathf.MoveTowards(speed, target, 20f * Time.deltaTime);
            spool.Rotate(Vector3.right, speed * Time.deltaTime, Space.Self);
        }
    }
}
