using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Decorative, non-colliding paper flora across the outer lands.</summary>
    public sealed class RainbowExpanseEcology : MonoBehaviour
    {
        private static readonly int[,] Links = { {0,1},{0,2},{1,2},{1,3},{2,4},{3,4},{3,5},{4,5} };
        private static readonly Color Stem = new Color(.26f,.40f,.21f);
        private static readonly Color Leaf = new Color(.36f,.56f,.28f);
        private static readonly Color Gold = new Color(.88f,.66f,.29f);
        private static readonly Color Paper = new Color(.81f,.74f,.55f);
        private static readonly Color Teal = new Color(.24f,.58f,.49f);
        private static readonly Color Violet = new Color(.53f,.39f,.72f);
        private static readonly Color Coral = new Color(.81f,.39f,.36f);
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly Vector2[] centers = new Vector2[6];
        private Material material;

        public static void Create(Transform parent)
        {
            if (parent.Find("RainbowExpanseEcology") != null) return;
            var root = new GameObject("RainbowExpanseEcology");
            root.transform.SetParent(parent, true);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            root.AddComponent<RainbowExpanseEcology>().Build();
        }

        private void Build()
        {
            var shader = Resources.Load<Shader>("Rendering/RainbowExpanseGround");
            if (shader == null) return;
            material = new Material(shader) { name = "Rainbow paper flora" };
            for (int i=0; i<centers.Length; i++)
            {
                var p = RainbowExpanseLandmarks.RegionCenter(i);
                centers[i] = new Vector2(p.x,p.z);
            }
            for (int cx=0; cx<11; cx++)
            for (int cz=0; cz<9; cz++)
            {
                var rng = new System.Random(7159 + cx*7919 + cz*1013);
                var batch = new Batch();
                float x0 = RainbowExpanseTerrain.MinX + cx*100f;
                float z0 = RainbowExpanseTerrain.MinZ + cz*100f;
                // Jittered cells keep the distribution organic without large accidental voids.
                for (int ix=0; ix<8; ix++)
                for (int iz=0; iz<8; iz++)
                {
                    float x = x0 + (ix + .12f + Next(rng)*.76f)*12.5f;
                    float z = z0 + (iz + .12f + Next(rng)*.76f)*12.5f;
                    var p = new Vector2(x,z);
                    float patch = Mathf.PerlinNoise(x*.023f+41f,z*.023f+78f);
                    if (Next(rng) > Mathf.Lerp(.12f,.76f,patch)) continue;
                    if (NearRouteOrSite(p)) continue;
                    int region = Region(p);
                    int plants = 2 + rng.Next(4);
                    for (int k=0; k<plants; k++)
                    {
                        float px = x + (Next(rng)-.5f)*3.8f;
                        float pz = z + (Next(rng)-.5f)*3.8f;
                        if (!RainbowExpanseTerrain.Contains(px,pz)) continue;
                        var baseP = new Vector3(px, RainbowExpanseTerrain.HeightAt(px,pz)-.09f, pz);
                        float angle = Next(rng)*Mathf.PI*2f;
                        float size = .65f + Next(rng)*.65f;
                        batch.Plant(baseP, region, angle, size, Next(rng));
                    }
                }
                if (batch.Count == 0) continue;
                var mesh = batch.MakeMesh("Paper flora " + cx + " " + cz);
                meshes.Add(mesh);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static float Next(System.Random rng) => (float)rng.NextDouble();

        private int Region(Vector2 p)
        {
            // Slightly irregular borders follow patches rather than a hard straight line.
            var warped = p + new Vector2(
                (Mathf.PerlinNoise(p.x*.009f+10f,p.y*.009f)-.5f)*46f,
                (Mathf.PerlinNoise(p.x*.009f,p.y*.009f+20f)-.5f)*46f);
            int best=0;
            float distance=float.MaxValue;
            for(int i=0;i<centers.Length;i++)
            {
                float d=(warped-centers[i]).sqrMagnitude;
                if(d<distance) { distance=d; best=i; }
            }
            return best;
        }

        private bool NearRouteOrSite(Vector2 p)
        {
            if ((p-RainbowCounterweightCrossing.Site).sqrMagnitude < 24f*24f) return true;
            if ((p-new Vector2(-520f,20f)).sqrMagnitude < 48f*48f
                || (p-new Vector2(-325f,105f)).sqrMagnitude < 24f*24f
                || (p-new Vector2(-735f,280f)).sqrMagnitude < 24f*24f) return true;
            // Quest nodes span +/-14 m around the centers. Preserve an open clearing.
            for(int i=0;i<centers.Length;i++)
                if((p-centers[i]).sqrMagnitude < 24f*24f) return true;
            for(int i=0;i<Links.GetLength(0);i++)
            {
                var a=centers[Links[i,0]];
                var b=centers[Links[i,1]];
                var dir=(b-a).normalized;
                var control=(a+b)*.5f+new Vector2(-dir.y,dir.x)*(i%2==0?22f:-22f);
                var last=a;
                for(int j=1;j<=8;j++)
                {
                    float t=j/8f;
                    var next=Vector2.Lerp(Vector2.Lerp(a,control,t),Vector2.Lerp(control,b,t),t);
                    var segment=next-last;
                    float u=Mathf.Clamp01(Vector2.Dot(p-last,segment)/segment.sqrMagnitude);
                    if((p-(last+u*segment)).sqrMagnitude < 8f*8f) return true;
                    last=next;
                }
            }
            return false;
        }

        private sealed class Batch
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Color> colors = new List<Color>();
            private readonly List<int> triangles = new List<int>();
            public int Count => vertices.Count;

            // Separate triangle vertices preserve the folded-paper facets.
            private void Face(Vector3 a, Vector3 b, Vector3 c, Color color)
            {
                int n=vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                colors.Add(color); colors.Add(color); colors.Add(color);
                triangles.Add(n); triangles.Add(n+1); triangles.Add(n+2);
            }
            private void Sheet(Vector3 a, Vector3 b, Vector3 c, Color color)
            {
                Face(a,b,c,color);
                Face(c,b,a,color);
            }
            private void Petal(Vector3 root, Vector3 tip, Vector3 side, Color color)
            {
                var mid=Vector3.Lerp(root,tip,.52f);
                var ridge=mid+Vector3.up*side.magnitude*.42f;
                Sheet(root,mid-side,ridge,color);
                Sheet(root,ridge,mid+side,color);
                Sheet(mid-side,tip,ridge,color);
                Sheet(ridge,tip,mid+side,color);
            }
            private void Pod(Vector3 p, float radius, float height, Color color)
            {
                var top=p+Vector3.up*height*.5f;
                var bottom=p-Vector3.up*height*.5f;
                for(int j=0;j<4;j++)
                {
                    float a=j*Mathf.PI*.5f, b=(j+1)*Mathf.PI*.5f;
                    var u=p+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);
                    var v=p+new Vector3(Mathf.Cos(b)*radius,0,Mathf.Sin(b)*radius);
                    Face(top,v,u,color); Face(bottom,u,v,color);
                }
            }
            private void Stalk(Vector3 p, Vector3 top, float width)
            {
                var x=Vector3.right*width;
                var z=Vector3.forward*width;
                Sheet(p-x,p+x,top+x*.35f,Stem);
                Sheet(p-x,top+x*.35f,top-x*.35f,Stem);
                Sheet(p-z,p+z,top+z*.35f,Stem);
                Sheet(p-z,top+z*.35f,top-z*.35f,Stem);
            }
            public void Plant(Vector3 p, int region, float angle, float size, float variation)
            {
                if(region==0 || region==1)
                {
                    if (variation < .32f)
                    {
                        // Lower, unflowered folded fans break up repeated blossoms.
                        // Use the same mesh budget as the three-petal flower below.
                        for (int j=0;j<3;j++)
                        {
                            float a=angle+j*2.0944f;
                            var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                            var s=new Vector3(-d.z,0,d.x);
                            var tint=Color.Lerp(Stem,Leaf,.55f+j*.18f);
                            Petal(p,p+d*(.34f+variation*.35f)*size
                                +Vector3.up*(.25f+j*.10f)*size,s*.085f*size,tint);
                        }
                        return;
                    }
                    // Low folded meadow leaves with a bright paper blossom.
                    float h=(.42f+variation*.34f)*size;
                    var top=p+Vector3.up*h;
                    Stalk(p,top,.025f*size);
                    for(int j=0;j<3;j++)
                    {
                        float a=angle+j*2.0944f;
                        var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                        var s=new Vector3(-d.z,0,d.x);
                        Petal(p+Vector3.up*.08f, p+d*.27f*size+Vector3.up*h*.58f,s*.065f*size,Leaf);
                    }
                    Pod(top,.13f*size,.21f*size,variation>.5f?Gold:Coral);
                }
                else if(region==2)
                {
                    // Tall folded sails, with alternating parchment faces.
                    var d=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    var s=new Vector3(-d.z,0,d.x);
                    float h=(.75f+variation*.65f)*size;
                    Petal(p,p+d*.28f*size+Vector3.up*h,s*.18f*size,Paper);
                    Petal(p,p-d*.28f*size+Vector3.up*h*.68f,s*.12f*size,Teal);
                }
                else if(region==3)
                {
                    // Angular orchard shoots and jewel-colored fruit.
                    var top=p+Vector3.up*(.85f+variation*.35f)*size;
                    Stalk(p,top,.035f*size);
                    for(int j=0;j<3;j++)
                    {
                        float a=angle+j*2.0944f;
                        var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                        var s=new Vector3(-d.z,0,d.x);
                        Petal(p+Vector3.up*.18f*size,p+d*.34f*size+Vector3.up*.72f*size,s*.12f*size,Teal);
                    }
                    Pod(top,.19f*size,.38f*size,variation>.5f?Violet:Coral);
                }
                else if(region==4)
                {
                    // Drooping lantern seeds on bent stems.
                    var d=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    var top=p+Vector3.up*(.95f+variation*.3f)*size;
                    Stalk(p,top,.035f*size);
                    var end=top+d*.28f*size-Vector3.up*.14f*size;
                    Stalk(top,end,.025f*size);
                    Pod(end-Vector3.up*.14f*size,.16f*size,.32f*size,Gold);
                    Petal(p,p-d*.29f*size+Vector3.up*.45f*size,Vector3.Cross(Vector3.up,d)*.08f*size,Leaf);
                }
                else
                {
                    // Starloom buds have a pointed crown and a cool folded leaf.
                    var d=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    var top=p+Vector3.up*(.8f+variation*.42f)*size;
                    Stalk(p,top,.03f*size);
                    Pod(top,.17f*size,.42f*size,Violet);
                    for(int j=0;j<3;j++)
                    {
                        float a=angle+j*2.0944f;
                        var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                        Sheet(top,top+dir*.26f*size+Vector3.up*.09f*size,
                            top+dir*.08f*size+Vector3.up*.23f*size,Gold);
                    }
                    Petal(p,p+d*.3f*size+Vector3.up*.46f*size,Vector3.Cross(Vector3.up,d)*.09f*size,Teal);
                }
            }
            public Mesh MakeMesh(string name)
            {
                var mesh=new Mesh { name=name };
                if(vertices.Count>65535) mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles,0);
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                return mesh;
            }
        }

        private void OnDestroy()
        {
            foreach(var mesh in meshes) if(mesh!=null) Destroy(mesh);
            if(material!=null) Destroy(material);
        }
    }
}
