using UnityEngine;
using SpaceAndCrafts.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    public sealed class CastlePowerGateVisual : MonoBehaviour
    {
        private readonly Transform[] panels = new Transform[2];
        private readonly Renderer[] lamps = new Renderer[4];
        private Material material;
        private MaterialPropertyBlock lampBlock;
        private readonly Transform[] hubs = new Transform[2];
        private readonly Renderer[] guideLights = new Renderer[12];
        private float lastOpen = -1f;
        private static Mesh cube;
        private static Mesh round;

        public static CastlePowerGateVisual Build(Transform parent)
        {
            var root = new GameObject("Castle craft gate artwork");
            root.transform.SetParent(parent, false);
            var gate = root.AddComponent<CastlePowerGateVisual>();
            var template = RuntimeSurfaceMaterials.OpaqueTemplate;
            if (template == null) return gate;
            gate.material = new Material(template) { name = "Castle gate surfaces" };
            gate.lampBlock = new MaterialPropertyBlock();
            // Built-in primitive meshes are obtained without creating physics objects.
            if (cube == null || round == null)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                cube = c.GetComponent<MeshFilter>().sharedMesh;
                round = s.GetComponent<MeshFilter>().sharedMesh;
                c.GetComponent<Collider>().enabled = false;
                s.GetComponent<Collider>().enabled = false;
                Destroy(c); Destroy(s);
            }
            var wood = new Color(.43f,.20f,.09f);
            var gold = new Color(1f,.70f,.23f);
            var mint = new Color(.15f,.76f,.72f);
            var violet = new Color(.55f,.29f,.92f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var post = gate.Node(root.transform, "Hinge post", new Vector3(side * 2.6f,0,0));
                gate.Box(post, new Vector3(0,1.65f,0), new Vector3(.35f,3.3f,.42f), wood);
                gate.Box(post, new Vector3(0,.18f,0), new Vector3(.65f,.36f,.68f), gold);
                gate.Box(post, new Vector3(0,3.18f,0), new Vector3(.52f,.22f,.56f), gold);
                gate.Piece(post, round, new Vector3(0,3.48f,0), Vector3.one * .34f, mint);
                for (int face = 0; face < 2; face++)
                    gate.lamps[i*2+face] = gate.Piece(post, round,
                        new Vector3(0,2.65f,face == 0 ? -.25f : .25f), new Vector3(.23f,.32f,.12f), gold);
                // Matching instructions face both approaches.
                for (int face = -1; face <= 1; face += 2)
                {
                    var plaque = gate.Node(post, "Power instruction", new Vector3(0, 2.05f, face * .34f));
                    plaque.localRotation = Quaternion.Euler(0, face < 0 ? 180f : 0f, 0);
                    gate.Box(plaque, Vector3.zero, new Vector3(1.05f,.55f,.10f), wood);
                    var label = new GameObject("Signal key").transform;
                    label.SetParent(plaque, false);
                    label.localPosition = new Vector3(0, 0, .061f);
                    label.localRotation = Quaternion.Euler(0, 180f, 0);
                    var text = label.gameObject.AddComponent<TextMesh>();
                    text.text = "PINWHEEL\nOR BRIDGE";
                    text.anchor = TextAnchor.MiddleCenter;
                    text.alignment = TextAlignment.Center;
                    text.fontSize = 48;
                    text.characterSize = .022f;
                    text.color = new Color(1f,.87f,.53f);
                }
                var panel = gate.Node(root.transform, "Hinged paper panel", new Vector3(side * 2.4f,0,0));
                gate.panels[i] = panel;
                // Brass hinge wheel turns as the paper leaves unfold.
                var hub = gate.Node(post, "Hinge wheel", new Vector3(0, 1.05f, -.30f));
                gate.hubs[i] = hub;
                gate.Piece(hub, round, Vector3.zero, new Vector3(.34f,.34f,.12f), gold);
                for (int spoke = 0; spoke < 4; spoke++)
                {
                    var bar = gate.Box(hub, Vector3.zero, new Vector3(.43f,.045f,.13f), wood);
                    bar.localRotation = Quaternion.Euler(0, 0, spoke * 45f);
                }
                // Low, separated approach studs point toward the opening from both sides.
                for (int face = -1; face <= 1; face += 2)
                for (int step = 0; step < 3; step++)
                {
                    var stud = gate.Piece(root.transform, round,
                        new Vector3(side * (1.65f + step * .16f), .035f, face * (1f + step * 1.1f)),
                        new Vector3(.23f,.06f,.23f), gold);
                    gate.guideLights[i * 6 + (face > 0 ? 3 : 0) + step] = stud;
                }
                float inward = -side;
                gate.Box(panel, new Vector3(inward*1.17f,1.5f,0), new Vector3(2.34f,2.65f,.16f), i == 0 ? mint : violet);
                foreach (float y in new[] { .22f, 2.78f })
                    gate.Box(panel, new Vector3(inward*1.17f,y,0), new Vector3(2.4f,.16f,.24f), wood);
                foreach (float x in new[] { .08f, 2.26f })
                    gate.Box(panel, new Vector3(inward*x,1.5f,0), new Vector3(.14f,2.55f,.24f), gold);
                for (int face = -1; face <= 1; face += 2)
                {
                    for (int n = 0; n < 3; n++)
                    {
                        float x = inward * (.48f + n*.66f);
                        var diamond = gate.Box(panel, new Vector3(x,1.5f,face*.105f),
                            new Vector3(.38f,.38f,.045f), gold);
                        diamond.localRotation = Quaternion.Euler(0,0,45);
                        gate.Box(panel, new Vector3(x, .61f, face*.10f), new Vector3(.10f,.10f,.04f), gold);
                        gate.Box(panel, new Vector3(x, 2.39f, face*.10f), new Vector3(.10f,.10f,.04f), gold);
                    }
                }
            }
            gate.SetOpen(0);
            return gate;
        }

        private Transform Node(Transform parent, string name, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false); t.localPosition = position;
            return t;
        }
        private Transform Box(Transform parent, Vector3 position, Vector3 scale, Color color)
            => Piece(parent, cube, position, scale, color).transform;
        private Renderer Piece(Transform parent, Mesh mesh, Vector3 position, Vector3 scale, Color color)
        {
            var t = Node(parent, "Craft detail", position);
            t.localScale = scale;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            r.SetPropertyBlock(block);
            return r;
        }
        public void SetOpen(float t)
        {
            t = Mathf.Clamp01(t);
            if (Mathf.Abs(t - lastOpen) < 0.0001f) return;
            lastOpen = t;
            float eased = Mathf.SmoothStep(0,1,t);
            if (panels[0] != null) panels[0].localRotation = Quaternion.Euler(0, 92f*eased, 0);
            if (panels[1] != null) panels[1].localRotation = Quaternion.Euler(0, -92f*eased, 0);
            if (hubs[0] != null) hubs[0].localRotation = Quaternion.Euler(0, 0, 135f * eased);
            if (hubs[1] != null) hubs[1].localRotation = Quaternion.Euler(0, 0, -135f * eased);
            if (lampBlock == null) return;
            var block = lampBlock;
            foreach (var lamp in lamps)
            {
                if (lamp == null) continue;
                lamp.GetPropertyBlock(block);
                block.SetColor("_BaseColor", Color.Lerp(new Color(.52f,.30f,.12f), new Color(.40f,1f,.73f), eased));
                lamp.SetPropertyBlock(block);
            }
            for (int i = 0; i < guideLights.Length; i++)
            {
                var stud = guideLights[i];
                if (stud == null) continue;
                // Light travels out from the gate as the hinges turn.
                float delay = (i % 3) * .17f;
                float lit = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(delay, delay + .55f, t));
                stud.GetPropertyBlock(block);
                block.SetColor("_BaseColor", Color.Lerp(new Color(.58f,.34f,.13f), new Color(.45f,1f,.76f), lit));
                stud.SetPropertyBlock(block);
            }
        }
        private void OnDestroy() { if (material != null) Destroy(material); }
    }
}
