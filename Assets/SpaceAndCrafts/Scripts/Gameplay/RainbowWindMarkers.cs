using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Slow wind-driven survey sails mark the outer districts from a distance.</summary>
    public sealed class RainbowWindMarkers : MonoBehaviour
    {
        // Offsets keep the landmark clear of the district centers and their activities.
        private static readonly Vector2[] Sites = {
            new(-245, 187), new(-450, -209), new(-651, 260),
            new(-848, -191), new(-1050, 193)
        };
        private static readonly Color[] Cloth = {
            new(.98f,.57f,.23f), new(.28f,.79f,.71f), new(.67f,.48f,.96f),
            new(.95f,.39f,.50f), new(.96f,.76f,.31f)
        };
        private readonly List<Mesh> _meshes = new();
        private Material _material;
        private Transform[] _rotors;
        private readonly float[] _angles = new float[Sites.Length];

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowWindMarkers") != null) return;
            var shader = Resources.Load<Shader>("Rendering/KingdomCloth");
            if (shader == null) return;
            var root = new GameObject("RainbowWindMarkers");
            root.transform.SetParent(parent, false);
            root.AddComponent<RainbowWindMarkers>().Build(shader);
        }

        private sealed class Geometry
        {
            internal readonly List<Vector3> vertices = new();
            internal readonly List<Color> colors = new();
            internal readonly List<int> indices = new();
            internal void Face(Vector3 a, Vector3 b, Vector3 c, Color color)
            {
                int n = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                colors.Add(color); colors.Add(color); colors.Add(color);
                indices.Add(n); indices.Add(n+1); indices.Add(n+2);
            }
            internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
            { Face(a,b,c,color); Face(a,c,d,color); }
            internal void Pole(Vector3 a, Vector3 b, float r1, float r2, Color color)
            {
                Vector3 axis = (b-a).normalized;
                Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.forward : Vector3.up).normalized;
                Vector3 v = Vector3.Cross(axis,u);
                for (int i=0;i<8;i++)
                {
                    float t=i*Mathf.PI/4f, t2=(i+1)*Mathf.PI/4f;
                    Vector3 p=u*Mathf.Cos(t)+v*Mathf.Sin(t), q=u*Mathf.Cos(t2)+v*Mathf.Sin(t2);
                    var shade=color * (.76f + .24f * Mathf.Max(0f, Vector3.Dot(p, new Vector3(.5f,0,.8f))));
                    shade.a=1;
                    Quad(a+p*r1,a+q*r1,b+q*r2,b+p*r2,shade);
                    Face(b,b+p*r2,b+q*r2,color);
                }
            }
        }

        private Mesh MakeMesh(Geometry g)
        {
            var mesh = new Mesh { name = "Handmade wind survey landmark" };
            mesh.SetVertices(g.vertices); mesh.SetColors(g.colors);
            mesh.SetTriangles(g.indices, 0);
            // Zero flex keeps timber and rotor rigid in the shared cloth shader.
            mesh.SetUVs(0, new List<Vector2>(new Vector2[g.vertices.Count]));
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            return mesh;
        }

        private void Attach(Transform parent, Mesh mesh)
        {
            parent.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            parent.gameObject.AddComponent<MeshRenderer>().sharedMaterial = _material;
        }

        private void Build(Shader shader)
        {
            _material = new Material(shader) { name = "Wind survey pigments" };
            var wood = new Color(.55f,.32f,.16f);
            var binding = new Color(.91f,.68f,.31f);
            var frame = new Geometry();
            frame.Pole(new Vector3(0,-1.8f,0),new Vector3(0,10.4f,0),.42f,.19f,wood);
            for (int i=0;i<4;i++)
            {
                float a=i*Mathf.PI/2f;
                var foot=new Vector3(Mathf.Cos(a)*2.1f,-1.3f,Mathf.Sin(a)*2.1f);
                frame.Pole(foot,new Vector3(0,3.4f,0),.14f,.11f,wood);
            }
            for (int i=0;i<3;i++)
                frame.Pole(new Vector3(0,3.1f+i*.25f,0),new Vector3(0,3.25f+i*.25f,0),.34f,.34f,binding);
            frame.Pole(new Vector3(0,9.7f,0),new Vector3(0,9.7f,-1.4f),.22f,.22f,binding);
            Mesh mast = MakeMesh(frame);
            _rotors = new Transform[Sites.Length];
            for (int i=0;i<Sites.Length;i++)
            {
                var site = new GameObject("District wind marker " + (i+1)).transform;
                site.SetParent(transform, false);
                var p=Sites[i];
                site.position=new Vector3(p.x,RainbowExpanseTerrain.HeightAt(p.x,p.y),p.y);
                site.rotation=Quaternion.Euler(0, 18f+i*11f, 0);
                var support=new GameObject("Braced mast").transform;
                support.SetParent(site,false);
                Attach(support,mast);
                var rotor=new GameObject("Wind sail").transform;
                rotor.SetParent(site,false);
                rotor.localPosition=new Vector3(0,9.7f,-1.45f);
                _rotors[i]=rotor;
                var sail = new Geometry();
                sail.Pole(new Vector3(0,0,.18f),new Vector3(0,0,-.3f),.36f,.28f,binding);
                for (int j=0;j<4;j++)
                {
                    var rot=Quaternion.Euler(0,0,j*90f);
                    Vector3 a=rot*new Vector3(.25f,.2f,0);
                    Vector3 b=rot*new Vector3(.12f,3.2f,0);
                    Vector3 c=rot*new Vector3(1.05f,2.7f,-.12f);
                    Vector3 d=rot*new Vector3(.62f,.7f,-.06f);
                    sail.Pole(Vector3.zero,b,.07f,.045f,binding);
                    sail.Quad(a,b,c,d,Cloth[i]);
                    sail.Face(b,rot*new Vector3(.18f,3.5f,0),c,binding);
                }
                Attach(rotor,MakeMesh(sail));
            }
        }

        private void Update()
        {
            if (_rotors == null) return;
            for (int i=0;i<_rotors.Length;i++)
                if (_rotors[i] != null)
                {
                    _angles[i] = (_angles[i] + Time.deltaTime * 12f * (1f+i*.07f)) % 360f;
                    _rotors[i].localRotation=Quaternion.Euler(0,0,_angles[i]+i*29f);
                }
        }

        private void OnDestroy()
        {
            foreach (var mesh in _meshes) if (mesh != null) Destroy(mesh);
            if (_material != null) Destroy(_material);
        }
    }
}
