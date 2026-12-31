using SpaceAndCrafts.Rendering;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Painted field equipment for the supply expedition.</summary>
    public sealed class RainbowFieldSupplyVisual : MonoBehaviour
    {
        private static readonly Color Wood = new(.42f,.23f,.11f);
        private static readonly Color Brass = new(.91f,.65f,.25f);
        private static readonly Color Linen = new(.93f,.83f,.60f);
        private static readonly Color[] Paint = {
            new(.15f,.74f,.69f), new(.85f,.35f,.43f), new(.48f,.42f,.88f)
        };
        private Material surface;
        private Transform wheel;
        private Renderer indicator;
        private MaterialPropertyBlock block;
        private Color tint;
        private bool active, complete;
        private float angle;
        private TextMesh caption;
        private int site;

        public static RainbowFieldSupplyVisual Create(Transform parent, int siteIndex)
        {
            var root = new GameObject("Painted supply equipment");
            root.transform.SetParent(parent, false);
            var visual = root.AddComponent<RainbowFieldSupplyVisual>();
            visual.Build(siteIndex);
            return visual;
        }

        private Transform Pivot(string name, Transform parent, Vector3 position)
        {
            var p = new GameObject(name).transform;
            p.SetParent(parent, false);
            p.localPosition = position;
            return p;
        }

        private Renderer Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color, Vector3 rotation)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = Quaternion.Euler(rotation);
            go.GetComponent<Collider>().enabled = false;
            var r = go.GetComponent<Renderer>();
            if (surface != null) r.sharedMaterial = surface;
            block.Clear();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            r.SetPropertyBlock(block);
            return r;
        }

        private void Build(int index)
        {
            site = index;
            block = new MaterialPropertyBlock();
            surface = RuntimeSurfaceMaterials.CreateOpaque("Field supply pigments", Color.white);
            tint = index < 0 ? Brass : Paint[index % Paint.Length];
            var t = transform;
            if (index < 0)
            {
                for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    Part(t, PrimitiveType.Cube, new Vector3(x*1.05f,.48f,z*.48f), new(.18f,.96f,.18f), Wood, Vector3.zero);
                Part(t, PrimitiveType.Cube, new(0,.95f,0), new(2.65f,.18f,1.5f), Wood, Vector3.zero);
                for (int i=0;i<5;i++)
                    Part(t, PrimitiveType.Cube, new(-1.04f+i*.52f,1.06f,0), new(.49f,.07f,1.42f), Linen, Vector3.zero);
                Part(t, PrimitiveType.Cube, new(0,1.24f,.3f), new(.74f,.31f,.56f), Paint[0], Vector3.zero);
                Part(t, PrimitiveType.Cube, new(0,1.43f,.3f), new(.13f,.07f,.6f), Brass, Vector3.zero);
            }
            else
            {
                Part(t, PrimitiveType.Cylinder, new(0,.1f,0), new(2.1f,.1f,2.1f), Wood, Vector3.zero);
                Part(t, PrimitiveType.Cube, new(0,.62f,0), new(1.25f,.95f,1.05f), Wood, Vector3.zero);
                for (int i=-1;i<=1;i++)
                    Part(t, PrimitiveType.Cube, new(i*.39f,.65f,-.54f), new(.12f,.91f,.07f), tint, Vector3.zero);
                Part(t, PrimitiveType.Cube, new(0,1.12f,0), new(1.4f,.14f,1.16f), Brass, Vector3.zero);
                // Different colored regional flags identify each receiving depot.
                Part(t, PrimitiveType.Cylinder, new(.73f,1.35f,.3f), new(.08f,1.12f,.08f), Wood, Vector3.zero);
                Part(t, PrimitiveType.Cube, new(1.02f,2.15f,.3f), new(.62f,.34f,.06f), tint, new(0,0,-8));
                // Each region uses a different silhouette above its parcel rack.
                if (index == 0)
                {
                    Part(t, PrimitiveType.Cylinder, new(-.55f,1.45f,.15f), new(.38f,.28f,.38f), tint, new(0,0,90));
                    Part(t, PrimitiveType.Cylinder, new(-.82f,1.45f,.15f), new(.51f,.05f,.51f), Brass, new(0,0,90));
                }
                else if (index == 1)
                {
                    Part(t, PrimitiveType.Cube, new(-.65f,1.72f,.15f), new(.62f,.8f,.09f), tint, new(0,0,-22));
                    Part(t, PrimitiveType.Cube, new(-.65f,1.72f,.09f), new(.055f,.8f,.06f), Linen, new(0,0,-22));
                }
                else
                {
                    Part(t, PrimitiveType.Sphere, new(-.62f,1.67f,.15f), new(.38f,.69f,.38f), tint, new(0,0,20));
                    Part(t, PrimitiveType.Cylinder, new(-.62f,1.39f,.15f), new(.44f,.08f,.44f), Brass, Vector3.zero);
                }
            }
            wheel = Pivot("Gauge dial", t, index < 0 ? new(-.85f,1.37f,-.35f) : new(0,1.45f,-.38f));
            Part(wheel, PrimitiveType.Cylinder, Vector3.zero, new(.48f,.06f,.48f), Brass, new(90,0,0));
            indicator = Part(wheel, PrimitiveType.Sphere, new(0,0,-.08f), new(.26f,.26f,.10f), tint, Vector3.zero);
            Part(wheel, PrimitiveType.Cube, new(0,.12f,-.14f), new(.045f,.22f,.04f), Linen, Vector3.zero);
            var sign = Pivot("Nearby supply instructions", t, new(0,2.5f,0));
            caption = sign.gameObject.AddComponent<TextMesh>();
            caption.fontSize = 48;
            caption.characterSize = .035f;
            caption.anchor = TextAnchor.MiddleCenter;
            caption.alignment = TextAlignment.Center;
            caption.color = Linen;
            sign.gameObject.AddComponent<FieldSupplyLabelFacing>();
            SetState(false, false);
        }

        public void SetState(bool active, bool complete)
        {
            this.active = active;
            this.complete = complete;
            if (caption != null)
                caption.text = site < 0
                    ? (complete ? "Supply expedition complete" : active ? "Supply kit ready\nDeliver to regional depots" : "Field Supply Bench\nAssemble a supply kit")
                    : ("Supply depot " + (site + 1) + "\n" + (complete ? "Delivered" : active ? "Deliver supply kit" : "Assemble kit at hub"));
            if (indicator == null || block == null) return;
            block.Clear();
            var c = complete ? new Color(.35f,.95f,.47f) : active ? tint : Wood;
            block.SetColor("_BaseColor",c); block.SetColor("_Color",c);
            indicator.SetPropertyBlock(block);
        }

        private void Update()
        {
            if (wheel == null || !active || complete) return;
            angle = Mathf.Repeat(angle + Time.deltaTime * 20f, 360f);
            wheel.localRotation = Quaternion.Euler(0,0,Mathf.Sin(angle * Mathf.Deg2Rad) * 32f);
        }

        private void OnDestroy()
        {
            if (surface != null) Destroy(surface);
        }
    }

    public sealed class FieldSupplyLabelFacing : MonoBehaviour
    {
        private Camera view;
        private Renderer labelRenderer;
        private float nextCheck;
        private void Awake() { labelRenderer = GetComponent<Renderer>(); }
        private void LateUpdate()
        {
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + .08f;
            if (view == null) view = Camera.main;
            if (view == null || labelRenderer == null) return;
            var delta = transform.position - view.transform.position;
            labelRenderer.enabled = delta.sqrMagnitude < 100f;
            if (labelRenderer.enabled && delta.sqrMagnitude > .01f)
                transform.rotation = Quaternion.LookRotation(delta);
        }
    }
}
