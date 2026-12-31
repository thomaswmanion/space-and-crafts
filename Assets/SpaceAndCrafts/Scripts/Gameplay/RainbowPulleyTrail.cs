using System.Collections.Generic;
using UnityEngine;
using SpaceAndCrafts.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Ground-inlaid pulley symbols lead from Paperwind to the optional yard.</summary>
    public sealed class RainbowPulleyTrail : MonoBehaviour
    {
        private readonly List<Vector3> vertices = new();
        private readonly List<Color> colors = new();
        private readonly List<int> triangles = new();
        private Mesh mesh;
        private Material material;
        private static readonly Color Gold = new(.96f,.69f,.25f);
        private static readonly Color Teal = new(.20f,.70f,.65f);
        private static readonly Color Linen = new(.92f,.81f,.53f);
        public static Vector2 TrailPoint(float t) =>
            Vector2.Lerp(new Vector2(-465,-187),new Vector2(-683,-155),t)
            + Vector2.up * (Mathf.Sin(t*Mathf.PI) * 12f);

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find(nameof(RainbowPulleyTrail)) != null) return;
            var shader = Resources.Load<Shader>("Rendering/KingdomCloth");
            if (shader == null) return;
            var go = new GameObject(nameof(RainbowPulleyTrail));
            go.transform.SetParent(parent, false);
            go.AddComponent<RainbowPulleyTrail>().Build(shader);
        }

        private static Vector3 Ground(Vector2 p, float lift = .12f) =>
            new(p.x, RainbowExpanseTerrain.HeightAt(p.x,p.y) + lift, p.y);

        private void Tri(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            int i=vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            colors.Add(color); colors.Add(color); colors.Add(color);
            triangles.Add(i); triangles.Add(i+1); triangles.Add(i+2);
        }

        private void Build(Shader shader)
        {
            material = new Material(shader) { name="Pulley trail inlays" };
            for (int i=0;i<=20;i++)
            {
                float t=i/20f;
                Vector2 p=TrailPoint(t);
                Vector2 f=(TrailPoint(Mathf.Min(1,t+.01f))-TrailPoint(Mathf.Max(0,t-.01f))).normalized;
                Vector2 r=new(-f.y,f.x);
                // Paired folded chevrons mark the route. Each corner samples the ground.
                for (int j=0;j<2;j++)
                {
                    Vector2 q=p-f*(j*.8f);
                    Vector3 tip=Ground(q+f*.65f);
                    Tri(tip,Ground(q-f*.45f+r*.65f),Ground(q-f*.05f+r*.65f),j==0?Gold:Teal);
                    Tri(tip,Ground(q-f*.05f-r*.65f),Ground(q-f*.45f-r*.65f),j==0?Gold:Teal);
                }
                if (i==0 || i==7 || i==14 || i==20) Sign(p+r*2.8f, f);
            }
            mesh=new Mesh { name="Folded pulley waymarks" };
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles,0);
            mesh.SetUVs(0,new List<Vector2>(new Vector2[vertices.Count]));
            mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
        }

        private void Sign(Vector2 p, Vector2 direction)
        {
            var sign=new GameObject("Pulley Yard waypost").transform;
            sign.SetParent(transform, true);
            sign.position=Ground(p,0);
            sign.rotation=Quaternion.LookRotation(new Vector3(direction.x,0,direction.y));
            var label=new GameObject("Painted direction").transform;
            label.SetParent(sign,false);
            label.localPosition=new Vector3(0,2.25f,-.18f);
            var text=label.gameObject.AddComponent<TextMesh>();
            text.text="PULLEY YARD  >";
            text.fontSize=48; text.characterSize=.055f;
            text.anchor=TextAnchor.MiddleCenter; text.alignment=TextAlignment.Center;
            text.color=Linen;
            // Timber post and painted board are visual only, outside the walking line.
            PostPiece(sign,new Vector3(0,1.1f,0),new Vector3(.18f,2.5f,.18f),new Color(.48f,.27f,.12f));
            PostPiece(sign,new Vector3(0,2.25f,0),new Vector3(3.6f,.8f,.24f),Teal);
        }

        private static void PostPiece(Transform parent, Vector3 position, Vector3 scale, Color color)
        {
            var piece=GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.transform.SetParent(parent,false);
            piece.transform.localPosition=position; piece.transform.localScale=scale;
            var col=piece.GetComponent<Collider>();
            if (col != null) col.enabled=false;
            var block=new MaterialPropertyBlock();
            block.SetColor("_BaseColor",color); block.SetColor("_Color",color);
            var renderer=piece.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null)
                renderer.sharedMaterial=RuntimeSurfaceMaterials.OpaqueTemplate;
            renderer.SetPropertyBlock(block);
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }
    }
}
