using UnityEngine;
using SpaceAndCrafts.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Handmade miniature wind carriage and its ground-level test track.</summary>
    public sealed class RainbowSailLabVisual : MonoBehaviour
    {
        private Transform cart, sail, needle, indicator;
        private bool lastComplete;
        private TextMesh readout;
        private Mesh cloth;
        private Material surface;
        private static readonly Color Wood = new Color(.51f,.29f,.15f);
        private static readonly Color Gold = new Color(1f,.68f,.22f);
        private static readonly Color Teal = new Color(.16f,.72f,.70f);
        private static readonly Color Ink = new Color(.16f,.19f,.36f);

        public static RainbowSailLabVisual Build(Transform parent, float rampLength, float entryDrop)
        {
            var host = new GameObject("Sail test track");
            host.transform.SetParent(parent, false);
            var v = host.AddComponent<RainbowSailLabVisual>();
            v.Construct(rampLength, entryDrop);
            return v;
        }

        private void Construct(float rampLength, float entryDrop)
        {
            var template = RuntimeSurfaceMaterials.OpaqueTemplate;
            if (template != null) surface = new Material(template) { name = "Sail lab painted wood" };
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader != null) surface = new Material(shader);
            }

            // Continuous, walkable deck, flush with the local origin.
            Part(transform, PrimitiveType.Cube, new Vector3(0,-.14f,6),
                new Vector3(5.8f,.28f,15), Wood, true);
            // The approach meets the sampled ground and rises to the level track.
            var start = new Vector3(0, -entryDrop, -1.5f - rampLength);
            var end = new Vector3(0, 0, -1.48f);
            var direction = end - start;
            var rotation = Quaternion.LookRotation(direction);
            var ramp = Part(transform, PrimitiveType.Cube,
                (start + end) * .5f - rotation * Vector3.up * .09f,
                new Vector3(5.5f, .18f, direction.magnitude), Wood, true);
            ramp.localRotation = rotation;
            int boards = Mathf.CeilToInt(direction.magnitude / 1.25f);
            for (int i = 0; i < boards; i++)
            {
                var board = Part(transform, PrimitiveType.Cube,
                    Vector3.Lerp(start, end, (i + .5f) / boards) + rotation * Vector3.up * .008f,
                    new Vector3(5.43f, .016f, direction.magnitude / boards - .025f),
                    i % 2 == 0 ? new Color(.69f,.45f,.26f) : new Color(.63f,.39f,.22f));
                board.localRotation = rotation;
            }
            for (int side = -1; side <= 1; side += 2)
                for (int z = 0; z <= 3; z++)
                    Part(transform, PrimitiveType.Cylinder, new Vector3(side*2.45f,-2.8f,z*4f),
                        new Vector3(.28f,2.7f,.28f), Wood);
            for (int i = 0; i < 20; i++)
            {
                float z = -1.25f + i * .75f;
                Part(transform, PrimitiveType.Cube, new Vector3(0,.006f,z),
                    new Vector3(5.72f,.012f,.72f), i % 2 == 0 ? new Color(.69f,.45f,.26f) : new Color(.63f,.39f,.22f));
                for (int side = -1; side <= 1; side += 2)
                    Part(transform, PrimitiveType.Cylinder, new Vector3(side*2.72f,.018f,z),
                        new Vector3(.055f,.012f,.055f), Gold);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Part(transform, PrimitiveType.Cube, new Vector3(side*1.22f,.025f,6),
                    new Vector3(.055f,.025f,13.8f), Ink);
                var control = new GameObject(side < 0 ? "Angle dial" : "Launch dial").transform;
                control.SetParent(transform, false);
                control.localPosition = new Vector3(side*2,0,0);
                Part(control, PrimitiveType.Cylinder, new Vector3(0,.10f,0), new Vector3(.55f,.10f,.55f), Ink);
                Part(control, PrimitiveType.Cylinder, new Vector3(0,.23f,0), new Vector3(.42f,.05f,.42f), side < 0 ? Teal : Gold);
                Label(control, side < 0 ? "ANGLE" : "LAUNCH", new Vector3(0,.70f,0), Gold);
            }
            // Painted goal band and ruler marks make distance readable at ground level.
            Part(transform, PrimitiveType.Cube, new Vector3(0,.028f,7f),
                new Vector3(2.35f,.028f,2.0f), new Color(.26f,.66f,.45f));
            Label(transform, "TARGET", new Vector3(0,1.1f,7f), Gold);
            Label(transform, "SAIL CART LAB", new Vector3(-3.4f,1.9f,1.5f), Gold);
            Label(transform, "WIND TEST", new Vector3(3.4f,1.9f,1.5f), Teal);
            readout = Label(transform, "45° · 0/3 tested", new Vector3(0,2.3f,-1.7f), Teal);
            for (int i = 0; i <= 12; i++)
            {
                Part(transform, PrimitiveType.Cube, new Vector3(-1.42f,.03f,i),
                    new Vector3(i % 2 == 0 ? .42f : .24f,.028f,.045f), Gold);
                if (i % 3 == 0) Label(transform, i.ToString(), new Vector3(-1.7f,.35f,i), Gold);
            }
            cart = new GameObject("Wind carriage").transform;
            cart.SetParent(transform, false);
            Part(cart, PrimitiveType.Cube, new Vector3(0,.38f,0), new Vector3(1.05f,.18f,1.3f), Teal);
            Part(cart, PrimitiveType.Cube, new Vector3(0,.51f,0), new Vector3(.72f,.10f,.9f), Gold);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    var wheel = Part(cart, PrimitiveType.Cylinder, new Vector3(x*.53f,.26f,z*.42f),
                        new Vector3(.46f,.09f,.46f), Ink);
                    wheel.localRotation = Quaternion.Euler(0,0,90);
                    var hub = Part(cart, PrimitiveType.Cylinder, new Vector3(x*.63f,.26f,z*.42f),
                        new Vector3(.18f,.025f,.18f), Gold);
                    hub.localRotation = Quaternion.Euler(0,0,90);
                }
            sail = new GameObject("Adjustable sail mast").transform;
            sail.SetParent(cart, false);
            sail.localPosition = new Vector3(0,.53f,0);
            Part(sail, PrimitiveType.Cylinder, new Vector3(0,.90f,0), new Vector3(.08f,.90f,.08f), Wood);
            // Slightly bowed fabric with sewn contrasting panels.
            var verts = new Vector3[24];
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 4; col++)
                {
                    float u = col / 3f, v = row / 2f;
                    verts[row*4+col] = new Vector3(u * 1.12f, .35f + v*1.30f - u*.20f,
                        Mathf.Sin(u*Mathf.PI)*.12f);
                    verts[12+row*4+col] = verts[row*4+col];
                }
            var tris = new System.Collections.Generic.List<int>();
            for (int row = 0; row < 2; row++)
                for (int col = 0; col < 3; col++)
                {
                    int a = row*4+col, b = a+1, c = a+4, d = c+1;
                    tris.AddRange(new[] {a,c,b,b,c,d,a+12,b+12,c+12,b+12,d+12,c+12});
                }
            cloth = new Mesh { name = "Bowed paper sail" };
            cloth.vertices = verts; cloth.SetTriangles(tris,0); cloth.RecalculateNormals(); cloth.RecalculateBounds();
            var fabric = new GameObject("Folded sail");
            fabric.transform.SetParent(sail, false);
            fabric.AddComponent<MeshFilter>().sharedMesh = cloth;
            var renderer = fabric.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = surface;
            Tint(renderer, new Color(.98f,.62f,.24f));
            Part(sail, PrimitiveType.Sphere, new Vector3(0,1.83f,0), Vector3.one*.15f, Gold);
            var vane = new GameObject("Wind direction").transform;
            vane.SetParent(transform,false); vane.localPosition = new Vector3(2.1f,0,3.1f);
            Part(vane, PrimitiveType.Cylinder, new Vector3(0,.75f,0), new Vector3(.075f,.75f,.075f), Wood);
            needle = new GameObject("Wind pennant").transform;
            needle.SetParent(vane,false); needle.localPosition = Vector3.up*1.5f;
            Part(needle, PrimitiveType.Cube, new Vector3(0,0,.28f), new Vector3(.045f,.24f,.56f), Teal);
            indicator = Part(transform, PrimitiveType.Sphere, new Vector3(2,.2f,1.2f), Vector3.one*.20f, Gold);
            UpdateState(45,0,false);
        }

        private Transform Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color, bool solid = false)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.transform.SetParent(parent,false);
            obj.transform.localPosition = pos; obj.transform.localScale = scale;
            var collider = obj.GetComponent<Collider>();
            if (!solid && collider != null) { collider.enabled = false; Destroy(collider); }
            var r = obj.GetComponent<Renderer>();
            if (surface != null) r.sharedMaterial = surface;
            Tint(r,color);
            return obj.transform;
        }

        private static void Tint(Renderer r, Color color)
        {
            var p = new MaterialPropertyBlock();
            p.SetColor("_BaseColor",color); p.SetColor("_Color",color); r.SetPropertyBlock(p);
        }

        private static TextMesh Label(Transform parent, string title, Vector3 position, Color color)
        {
            var go = new GameObject(title);
            go.transform.SetParent(parent,false); go.transform.localPosition = position;
            var text = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.font = font;
            if (font != null) go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            text.text = title; text.fontSize = 42; text.characterSize = .075f;
            text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center; text.color = color;
            go.AddComponent<SailLabLabelFacing>();
            return text;
        }

        public void MoveCart(float distance)
        {
            if (cart != null) cart.localPosition = Vector3.forward * Mathf.Clamp(distance,0,12);
        }

        private void Update()
        {
            if (needle != null) needle.localRotation = Quaternion.Euler(0,0,Mathf.Sin(Time.time*2f)*3f);
        }

        public void UpdateState(int angle, float distance, bool complete, string status = null)
        {
            MoveCart(distance);
            if (readout != null && status != null && readout.text != status) readout.text = status;
            if (sail != null) sail.localRotation = Quaternion.Euler(0,90-angle,0);
            if (indicator != null && complete != lastComplete)
            {
                lastComplete = complete;
                Tint(indicator.GetComponent<Renderer>(), complete ? Teal : Gold);
            }
        }

        private void OnDestroy()
        {
            if (cloth != null) Destroy(cloth);
            if (surface != null) Destroy(surface);
        }
    }

    /// <summary>Keeps world labels legible without filling the camera at close range.</summary>
    public sealed class SailLabLabelFacing : MonoBehaviour
    {
        private Camera view;
        private Renderer labelRenderer;
        private void Awake() => labelRenderer = GetComponent<Renderer>();
        private void LateUpdate()
        {
            if (view == null) view = Camera.main;
            if (view == null) return;
            var delta = transform.position - view.transform.position;
            float distance = delta.magnitude;
            if (labelRenderer != null) labelRenderer.enabled = distance > 1.8f;
            if (distance < .01f) return;
            transform.rotation = Quaternion.LookRotation(delta);
            transform.localScale = Vector3.one * Mathf.Clamp(distance / 8f, .25f, 1f);
        }
    }
}
