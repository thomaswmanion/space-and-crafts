using SpaceAndCrafts.Rendering;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Visible restorations powered by completed field routes.</summary>
    public sealed class RainbowExpanseQuestPayoffs : MonoBehaviour
    {
        private RainbowExpanseQuests quests;
        private readonly Transform[] roots = new Transform[4];
        private readonly Transform[] moving = new Transform[4];
        private Material surface;
        private MaterialPropertyBlock block;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowExpanseQuestPayoffs") != null) return;
            var go = new GameObject("RainbowExpanseQuestPayoffs");
            go.transform.SetParent(parent, true);
            go.AddComponent<RainbowExpanseQuestPayoffs>();
        }

        private void Update()
        {
            if (quests == null) quests = FindAnyObjectByType<RainbowExpanseQuests>();
            if (quests == null) return;
            for (int i = 0; i < roots.Length; i++)
            {
                if (quests.RouteStage(i) < 3) continue;
                if (roots[i] == null) Build(i);
                if (moving[i] != null)
                {
                    if (i == 0 || i == 1) moving[i].Rotate(0f, 0f, 18f * Time.deltaTime, Space.Self);
                    else moving[i].localScale = Vector3.one * (1f + .08f * Mathf.Sin(Time.time * 1.8f + i));
                }
            }
        }

        private void Build(int index)
        {
            if (surface == null)
            {
                var template = RuntimeSurfaceMaterials.OpaqueTemplate;
                if (template == null) return;
                surface = new Material(template);
                block = new MaterialPropertyBlock();
            }
            var point = quests.RouteTarget(index);
            var root = new GameObject("Restored " + quests.RouteName(index)).transform;
            root.SetParent(transform, true);
            root.position = point;
            roots[index] = root;
            var wood = new Color(.48f,.26f,.12f);
            var gold = new Color(.95f,.66f,.22f);
            var mint = new Color(.20f,.76f,.58f);
            var violet = new Color(.61f,.36f,.87f);
            Piece(root, PrimitiveType.Cylinder, Vector3.up*.12f, new Vector3(3,.12f,3), wood);
            if (index == 1)
            {
                Piece(root, PrimitiveType.Cylinder, Vector3.up*2f, new Vector3(.3f,2f,.3f), wood);
                var sail = new GameObject("Restored wind sail").transform;
                sail.SetParent(root, false);
                sail.localPosition = Vector3.up*3.8f;
                moving[index] = sail;
                Piece(sail, PrimitiveType.Sphere, Vector3.zero, Vector3.one*.5f, gold);
                Piece(sail, PrimitiveType.Cube, Vector3.right*1.1f, new Vector3(2.2f,.12f,.12f), wood);
                Piece(sail, PrimitiveType.Cube, Vector3.right*1.35f+Vector3.down*.65f,
                    new Vector3(1.5f,1.2f,.08f), mint);
            }
            else if (index == 3)
            {
                var lanterns = new GameObject("Restored lanterns").transform;
                lanterns.SetParent(root, false);
                lanterns.localPosition = Vector3.up*2.8f;
                moving[index] = lanterns;
                Piece(root, PrimitiveType.Cylinder, Vector3.up*1.4f, new Vector3(.25f,1.4f,.25f), wood);
                for (int n=0;n<3;n++)
                {
                    float a=n*Mathf.PI*2f/3f;
                    var p=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    Piece(lanterns, PrimitiveType.Sphere, p, new Vector3(.55f,.9f,.55f), gold);
                    Piece(lanterns, PrimitiveType.Cylinder, p+Vector3.up*.46f, new Vector3(.5f,.08f,.5f), wood);
                }
            }
            else if (index == 0)
            {
                Piece(root, PrimitiveType.Cylinder, Vector3.up*1.5f, new Vector3(.38f,1.4f,.38f), wood);
                var hub = new GameObject("Restored wheel").transform;
                hub.SetParent(root, false);
                hub.localPosition = new Vector3(0,2.7f,-.35f);
                moving[index] = hub;
                Piece(hub, PrimitiveType.Sphere, Vector3.zero, Vector3.one*.5f, gold);
                for (int n = 0; n < 4; n++)
                {
                    var arm = new GameObject("Woven vane").transform;
                    arm.SetParent(hub, false);
                    arm.localRotation = Quaternion.Euler(0,0,n*90f);
                    Piece(arm, PrimitiveType.Cube, Vector3.up*.85f, new Vector3(.13f,1.7f,.13f), wood);
                    Piece(arm, PrimitiveType.Cube, new Vector3(.26f,1.2f,0),
                        new Vector3(.52f,.87f,.09f), index == 0 ? mint : gold);
                }
            }
            else
            {
                var bloom = new GameObject("Restored bloom").transform;
                bloom.SetParent(root, false);
                bloom.localPosition = Vector3.up*2.5f;
                moving[index] = bloom;
                Piece(root, PrimitiveType.Cylinder, Vector3.up*1.3f, new Vector3(.22f,1.2f,.22f), wood);
                Piece(bloom, PrimitiveType.Sphere, Vector3.zero, Vector3.one*.7f, gold);
                for (int n = 0; n < 6; n++)
                {
                    var d = new Vector3(Mathf.Cos(n*Mathf.PI/3),0,Mathf.Sin(n*Mathf.PI/3));
                    Piece(bloom, PrimitiveType.Sphere, d*.65f, new Vector3(.54f,.72f,.54f),
                        index == 2 ? violet : gold);
                }
            }
        }

        private void Piece(Transform parent, PrimitiveType shape, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(shape);
            var collider = go.GetComponent<Collider>();
            if (collider != null) { collider.enabled = false; Destroy(collider); }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = surface;
            block.Clear();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }

        private void OnDestroy() { if (surface != null) Destroy(surface); }
    }
}
