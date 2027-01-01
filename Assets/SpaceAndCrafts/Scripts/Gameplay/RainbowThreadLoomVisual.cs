using SpaceAndCrafts.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    public sealed class RainbowThreadLoomVisual : MonoBehaviour
    {
        private static readonly Color Wood = new(.36f,.19f,.09f);
        private static readonly Color Brass = new(.92f,.65f,.24f);
        private static readonly Color Thread = new(.25f,.87f,.82f);
        private static readonly Color[] Guides = { new(.95f,.38f,.32f), new(.98f,.76f,.27f), new(.56f,.48f,.91f) };
        private Material material;
        private Transform reel, bead;
        private readonly Transform[] guides = new Transform[3];
        private readonly Transform[] segments = new Transform[4];
        private readonly Transform[] arms = new Transform[3];
        private readonly Vector3[] points = new Vector3[5];
        private bool running;
        private float progress, phase;
        private int[] directions = new int[3];
        private static readonly int[] Expected = { 1, 0, 2 };

        public static RainbowThreadLoomVisual Build(Transform parent)
        {
            var root = new GameObject("Thread loom assembly");
            root.transform.SetParent(parent, false);
            var visual = root.AddComponent<RainbowThreadLoomVisual>();
            visual.Initialize();
            return visual;
        }

        private Transform Piece(PrimitiveType shape, Vector3 position, Vector3 scale, Color color, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var collider = go.GetComponent<Collider>();
            if (collider != null) { collider.enabled = false; Destroy(collider); }
            var renderer = go.GetComponent<Renderer>();
            if (material != null) renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color); block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
            return go.transform;
        }

        private void Initialize()
        {
            material = RuntimeSurfaceMaterials.CreateOpaque("Loom pigments", Color.white);
            Piece(PrimitiveType.Cube, new Vector3(0,.12f,0), new Vector3(6.2f,.24f,2.6f), Wood);
            for (int side = -1; side <= 1; side += 2)
            {
                Piece(PrimitiveType.Cube, new Vector3(side*2.75f,.75f,.55f), new Vector3(.24f,1.3f,.28f), Wood);
                Piece(PrimitiveType.Cylinder, new Vector3(side*2.75f,1.4f,.55f), new Vector3(.38f,.10f,.38f), Brass);
            }
            reel = new GameObject("Wound supply reel").transform;
            reel.SetParent(transform, false);
            reel.localPosition = new Vector3(-2.75f,1.05f,.55f);
            for (int n = 0; n < 5; n++)
                Piece(PrimitiveType.Cylinder, Vector3.up*(n*.10f-.20f), new Vector3(.64f,.045f,.64f), n == 0 || n == 4 ? Brass : Thread, reel);
            for (int i = 0; i < 3; i++)
            {
                float x = (i-1)*2f;
                Piece(PrimitiveType.Cylinder, new Vector3(x,.28f,0), new Vector3(.68f,.09f,.68f), Brass);
                Piece(PrimitiveType.Cylinder, new Vector3(x,.70f,0), new Vector3(.19f,.43f,.19f), Wood);
                guides[i] = new GameObject("Thread guide").transform;
                guides[i].SetParent(transform, false);
                guides[i].localPosition = new Vector3(x,1.1f,0);
                arms[i] = Piece(PrimitiveType.Cube, Vector3.zero, Vector3.one, Brass);
                Piece(PrimitiveType.Cube, Vector3.zero, new Vector3(.60f,.16f,.25f), Guides[i], guides[i]);
                Piece(PrimitiveType.Sphere, new Vector3(.24f,.06f,0), Vector3.one*.21f, Brass, guides[i]);
            }
            for (int i = 0; i < 4; i++)
                segments[i] = Piece(PrimitiveType.Cylinder, Vector3.zero, Vector3.one, Thread);
            bead = Piece(PrimitiveType.Sphere, Vector3.zero, Vector3.one*.22f, Brass);
            SetState(directions, false, 0);
        }

        public void SetState(int[] guideDirections, bool isRunning, float completion)
        {
            if (guideDirections != null)
                for (int i = 0; i < 3 && i < guideDirections.Length; i++) directions[i] = guideDirections[i];
            running = isRunning;
            progress = Mathf.Clamp01(completion);
            UpdateThread();
        }

        private void UpdateThread()
        {
            if (segments[0] == null) return;
            points[0] = new Vector3(-2.75f,1.22f,.55f);
            for (int i = 0; i < 3; i++)
            {
                float offset = directions[i] == 1 ? -.8f : directions[i] == 2 ? .8f : 0f;
                points[i+1] = new Vector3((i-1)*2f,1.21f,offset);
                if (guides[i] != null)
                {
                    guides[i].localPosition = new Vector3((i-1)*2f,1.1f,offset);
                    guides[i].localRotation = Quaternion.Euler(0, offset*65f, 0);
                }
                if (arms[i] != null)
                {
                    arms[i].localPosition = new Vector3((i-1)*2f,.98f,offset*.5f);
                    arms[i].localScale = new Vector3(.20f,.13f,Mathf.Abs(offset)+.22f);
                }
            }
            points[4] = new Vector3(2.75f,1.22f,.55f);
            for (int i = 0; i < 4; i++)
            {
                var a = points[i]; var b = points[i+1]; var d = b-a;
                segments[i].localPosition = (a+b)*.5f;
                segments[i].localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
                segments[i].localScale = new Vector3(.055f, d.magnitude*.5f, .055f);
            }
            if (bead != null) bead.gameObject.SetActive(running || progress > 0);
        }

        private void Update()
        {
            if (!running || bead == null) return;
            // A misrouted shuttle stops at the first guide that cannot pass it.
            float limit = 3.9999f;
            for (int i = 0; i < 3; i++)
                if (directions[i] != Expected[i]) { limit = i + 1f; break; }
            float t = Mathf.Min(progress * 4f, limit);
            int segment = Mathf.Min(3, (int)t);
            bead.localPosition = Vector3.Lerp(points[segment], points[segment+1], t-segment);
            if (reel != null) reel.Rotate(Vector3.up, 90f * Time.deltaTime, Space.Self);
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
