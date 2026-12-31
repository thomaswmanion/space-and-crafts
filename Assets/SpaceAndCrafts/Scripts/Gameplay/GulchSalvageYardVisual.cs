using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Low scrap stacks and a raised signal identify the salvage yard.</summary>
    public sealed class GulchSalvageYardVisual : MonoBehaviour
    {
        private static Mesh box, cylinder;
        private MaterialPropertyBlock block;
        private Renderer[] lamps;
        private Transform pennant;
        private int stage = -1;
        private static readonly Color Wood = new Color(.48f,.25f,.12f);
        private static readonly Color Metal = new Color(.29f,.46f,.51f);
        private static readonly Color Gold = new Color(1f,.69f,.22f);
        private static readonly Color Mint = new Color(.22f,.82f,.69f);

        public static GulchSalvageYardVisual Build(Transform parent, Vector3 center, Vector3 forward)
        {
            var root = new GameObject("Salvage yard artwork");
            root.transform.SetParent(parent, true);
            root.transform.position = center;
            forward.y = 0;
            root.transform.rotation = forward.sqrMagnitude > .01f
                ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity;
            var visual = root.AddComponent<GulchSalvageYardVisual>();
            visual.BuildPieces();
            return visual;
        }

        private void BuildPieces()
        {
            if (RuntimeSurfaceMaterials.OpaqueTemplate == null) return;
            if (box == null || cylinder == null)
            {
                box = PrimitiveMesh(PrimitiveType.Cube);
                cylinder = PrimitiveMesh(PrimitiveType.Cylinder);
            }
            block = new MaterialPropertyBlock();
            // Leave the middle and both approaches open for combat.
            for (int side = -1; side <= 1; side += 2)
            {
                for (int n = 0; n < 2; n++)
                {
                    var p = transform.TransformPoint(new Vector3(side * 3.65f, 0, -1.6f + n * 2.8f));
                    if (!Physics.Raycast(p + Vector3.up * 4, Vector3.down, out var hit, 9,
                            SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                        || hit.normal.y < .75f || Mathf.Abs(hit.point.y - p.y) > 1f) continue;
                    var stack = Node("Bound scrap stack", hit.point);
                    stack.rotation = transform.rotation * Quaternion.Euler(0, side * (12 + n * 13), 0);
                    Piece(stack, box, new Vector3(0,.12f,0), new Vector3(1.18f,.24f,1.05f), Wood);
                    for (int k = 0; k < 3; k++)
                        Piece(stack, box, new Vector3(0,.32f + k*.16f,0),
                            new Vector3(1.05f-k*.06f,.12f,.92f), k == 1 ? Gold : Metal);
                    foreach (float x in new[] { -.39f, .39f })
                        Piece(stack, box, new Vector3(x,.48f,0), new Vector3(.10f,.67f,1.02f), Wood);
                }
            }
            var sign = Node("Yard signal", transform.position);
            sign.localPosition = new Vector3(0,0,3.45f);
            Piece(sign, cylinder, new Vector3(0,.12f,0), new Vector3(.4f,.12f,.4f), Metal);
            Piece(sign, box, new Vector3(0,1.08f,0), new Vector3(.15f,2.05f,.15f), Wood);
            Piece(sign, box, new Vector3(0,1.85f,0), new Vector3(1.3f,.12f,.17f), Gold);
            pennant = new GameObject("Folded signal flag").transform;
            pennant.SetParent(sign, false);
            pennant.localPosition = new Vector3(.07f,1.92f,0);
            Piece(pennant, box, new Vector3(.42f,-.26f,0), new Vector3(.84f,.52f,.065f), Mint);
            Piece(pennant, box, new Vector3(.42f,-.26f,-.04f), new Vector3(.24f,.24f,.035f), Gold)
                .transform.localRotation = Quaternion.Euler(0,0,45);
            lamps = new Renderer[3];
            for (int i = 0; i < 3; i++)
                lamps[i] = Piece(sign, cylinder, new Vector3((i-1)*.29f,1.53f,0),
                    new Vector3(.18f,.06f,.18f), Metal);
            SetStage(0);
        }

        public void SetStage(int value)
        {
            if (stage == value || block == null || lamps == null) return;
            stage = value;
            for (int i = 0; i < lamps.Length; i++)
            {
                lamps[i].GetPropertyBlock(block);
                block.SetColor("_BaseColor", i < value ? Mint : Metal);
                block.SetColor("_Color", i < value ? Mint : Metal);
                lamps[i].SetPropertyBlock(block);
            }
        }

        private Transform Node(string label, Vector3 position)
        {
            var node = new GameObject(label).transform;
            node.SetParent(transform, true);
            node.position = position;
            return node;
        }

        private static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var obj = GameObject.CreatePrimitive(type);
            var mesh = obj.GetComponent<MeshFilter>().sharedMesh;
            obj.GetComponent<Collider>().enabled = false;
            Destroy(obj);
            return mesh;
        }

        private Renderer Piece(Transform parent, Mesh mesh, Vector3 pos, Vector3 scale, Color color)
        {
            var obj = new GameObject("Yard detail");
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = pos;
            obj.transform.localScale = scale;
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var props = new MaterialPropertyBlock();
            props.SetColor("_BaseColor", color);
            props.SetColor("_Color", color);
            renderer.SetPropertyBlock(props);
            return renderer;
        }
    }
}
