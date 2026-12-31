using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Folded-paper groves and eroded stone outcrops for the open land.</summary>
    public sealed class RainbowExpanseGroves : MonoBehaviour
    {
        private static readonly int[,] Links = { {0,1},{0,2},{1,2},{1,3},{2,4},{3,4},{3,5},{4,5} };
        private static readonly Color Bark = new Color(.33f,.20f,.15f);
        private static readonly Color BarkLight = new Color(.48f,.29f,.18f);
        private static readonly Color Stone = new Color(.32f,.31f,.29f);
        private static readonly Color Strata = new Color(.45f,.36f,.29f);
        private static readonly Color[] Canopy = {
            new Color(.30f,.47f,.24f), new Color(.27f,.47f,.27f),
            new Color(.54f,.43f,.25f), new Color(.23f,.47f,.40f),
            new Color(.35f,.40f,.57f), new Color(.44f,.35f,.59f)
        };
        private readonly Vector2[] centers = new Vector2[6];
        private readonly List<Mesh> owned = new List<Mesh>();
        private Material surface;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowExpanseGroves") != null) return;
            var root = new GameObject("RainbowExpanseGroves");
            root.transform.SetParent(parent, true);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            root.AddComponent<RainbowExpanseGroves>().Build();
        }

        private void Build()
        {
            var shader = Resources.Load<Shader>("Rendering/RainbowExpanseGround");
            if (shader == null) return;
            surface = new Material(shader) { name = "Folded grove pigments" };
            for(int i=0;i<centers.Length;i++)
            {
                var p = RainbowExpanseLandmarks.RegionCenter(i);
                centers[i] = new Vector2(p.x,p.z);
            }
            for(int cx=0;cx<11;cx++)
            for(int cz=0;cz<9;cz++)
            {
                var rng = new System.Random(9841 + cx*1297 + cz*8191);
                var batch = new ShapeBatch();
                var solid = new ShapeBatch();
                for(int ix=0;ix<3;ix++)
                for(int iz=0;iz<3;iz++)
                {
                    float x=RainbowExpanseTerrain.MinX+cx*100f+(ix+.15f+Rand(rng)*.7f)*100f/3f;
                    float z=RainbowExpanseTerrain.MinZ+cz*100f+(iz+.15f+Rand(rng)*.7f)*100f/3f;
                    var center = new Vector2(x,z);
                    float patch = Mathf.PerlinNoise(x*.009f+31f,z*.009f+12f);
                    if(Rand(rng) > Mathf.Lerp(.12f,.68f,patch) || Reserved(center,15f)) continue;
                    int region = Region(center);
                    bool rocks = Rand(rng) < .28f;
                    int count = rocks ? 2+rng.Next(3) : 2+rng.Next(3);
                    for(int n=0;n<count;n++)
                    {
                        float a=Rand(rng)*Mathf.PI*2f;
                        float r=n==0 ? 0f : 3f+Rand(rng)*5f;
                        var at=center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;
                        if(Reserved(at,7f) || !Gentle(at)) continue;
                        var p=new Vector3(at.x,RainbowExpanseTerrain.HeightAt(at.x,at.y)-.24f,at.y);
                        if(rocks)
                        {
                            float size = n==0 ? 2f+Rand(rng)*2f : .7f+Rand(rng)*1.7f;
                            Rock(batch,p,size,rng);
                            solid.RingSolid(p, size*.67f, size*.83f, 6, rng.Next(10000));
                        }
                        else
                        {
                            float h=4.1f+Rand(rng)*4.5f;
                            Tree(batch,solid,p,h,Canopy[region],rng);
                        }
                    }
                }
                // Independent seed keeps established trees and rocks in place.
                var understory = new ShapeBatch();
                var plantRng = new System.Random(21791 + cx*3253 + cz*7919);
                for(int patch=0;patch<9;patch++)
                {
                    float x=RainbowExpanseTerrain.MinX+cx*100f+Rand(plantRng)*100f;
                    float z=RainbowExpanseTerrain.MinZ+cz*100f+Rand(plantRng)*100f;
                    float density=Mathf.PerlinNoise(x*.018f+7f,z*.018f+23f);
                    if(Rand(plantRng)>Mathf.Lerp(.22f,.88f,density)) continue;
                    int region=Region(new Vector2(x,z));
                    float spin=Rand(plantRng)*Mathf.PI*2f;
                    var along=new Vector2(Mathf.Cos(spin),Mathf.Sin(spin));
                    int count=4+plantRng.Next(4);
                    for(int j=0;j<count;j++)
                    {
                        var at=new Vector2(x,z)+along*(j-(count-1)*.5f)*1.05f
                            +new Vector2(Rand(plantRng)-.5f,Rand(plantRng)-.5f)*1.5f;
                        if(Reserved(at,5f) || !Gentle(at)) continue;
                        var p=new Vector3(at.x,RainbowExpanseTerrain.HeightAt(at.x,at.y)-.10f,at.y);
                        PaperTuft(understory,p,.42f+Rand(plantRng)*.50f,Canopy[region],plantRng,
                            j==0 || Rand(plantRng)<.26f,region);
                    }
                }
                if(understory.Count>0)
                {
                    var plants=new GameObject("Paper meadow " + cx + "," + cz);
                    plants.transform.SetParent(transform,false);
                    var foliage=understory.Make("Folded meadow leaves");
                    owned.Add(foliage);
                    plants.AddComponent<MeshFilter>().sharedMesh=foliage;
                    var plantRenderer=plants.AddComponent<MeshRenderer>();
                    plantRenderer.sharedMaterial=surface;
                    plantRenderer.shadowCastingMode=ShadowCastingMode.Off;
                }
                if(batch.Count==0) continue;
                var go=new GameObject("Grove " + cx + "," + cz);
                go.transform.SetParent(transform,false);
                var mesh=batch.Make("Grove surfaces");
                owned.Add(mesh);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=surface;
                renderer.shadowCastingMode=ShadowCastingMode.On;
                if(solid.Count>0)
                {
                    var collision=solid.Make("Grove collision");
                    owned.Add(collision);
                    go.AddComponent<MeshCollider>().sharedMesh=collision;
                }
            }
        }

        private static float Rand(System.Random rng) => (float)rng.NextDouble();
        private static void PaperTuft(ShapeBatch b,Vector3 p,float h,Color leaf,System.Random rng,bool flower,int region)
        {
            float spin=Rand(rng)*Mathf.PI*2f;
            for(int k=0;k<5;k++)
            {
                float a=spin+k*Mathf.PI*2f/5f;
                var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var side=new Vector3(-dir.z,0,dir.x)*h*.13f;
                var mid=p+dir*h*.30f+Vector3.up*h*.48f;
                var tip=p+dir*h*(.45f+Rand(rng)*.30f)+Vector3.up*h*(.75f+Rand(rng)*.25f);
                var ridge=mid+Vector3.up*h*.09f;
                b.Sheet(p,mid-side,ridge,leaf);
                b.Sheet(p,ridge,mid+side,leaf);
                b.Sheet(mid-side,tip,ridge,leaf);
                b.Sheet(ridge,tip,mid+side,leaf);
            }
            if(!flower) return;
            var top=p+Vector3.up*h*1.28f;
            b.Tube(p,top,h*.025f,h*.018f,3,leaf,Strata);
            Color petal=region%3==0 ? new Color(.90f,.45f,.29f)
                : region%3==1 ? new Color(.72f,.47f,.80f) : new Color(.89f,.68f,.31f);
            for(int k=0;k<4;k++)
            {
                float a=spin+k*Mathf.PI*.5f;
                var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*h*.24f;
                var side=new Vector3(-d.z,0,d.x)*.45f;
                var mid=top+d*.55f+Vector3.up*h*.05f;
                var tip=top+d+Vector3.up*h*.13f;
                b.Sheet(top,mid-side,tip,petal);
                b.Sheet(top,tip,mid+side,petal);
            }
            b.Seed(top,h*.07f,new Color(.96f,.73f,.30f));
        }
        private int Region(Vector2 p)
        {
            int best=0;
            float distance=float.MaxValue;
            for(int i=0;i<centers.Length;i++)
            {
                float d=(p-centers[i]).sqrMagnitude;
                if(d<distance) { distance=d; best=i; }
            }
            return best;
        }
        private static bool Gentle(Vector2 p)
        {
            if(!RainbowExpanseTerrain.Contains(p.x,p.y)) return false;
            float y=RainbowExpanseTerrain.HeightAt(p.x,p.y);
            return Mathf.Abs(RainbowExpanseTerrain.HeightAt(p.x+3f,p.y)-y)<1.8f &&
                   Mathf.Abs(RainbowExpanseTerrain.HeightAt(p.x,p.y+3f)-y)<1.8f;
        }
        private bool Reserved(Vector2 p,float margin)
        {
            if (RainbowExpanseWayfinding.NearSailTrail(p, margin + 2f)) return true;
            if((p-new Vector2(-520,20)).sqrMagnitude < 55f*55f) return true;
            if((p-new Vector2(-685,235)).sqrMagnitude < (24f+margin)*(24f+margin)) return true;
            if((p-new Vector2(-930,50)).sqrMagnitude < 36f*36f) return true;
            if((p-RainbowCounterweightCrossing.Site).sqrMagnitude < (24f+margin)*(24f+margin)) return true;
            if((p-new Vector2(-325,105)).sqrMagnitude < 22f*22f
                || (p-new Vector2(-735,280)).sqrMagnitude < 22f*22f
                || (p-new Vector2(-275,205)).sqrMagnitude < 18f*18f
                || (p-new Vector2(-555,290)).sqrMagnitude < 18f*18f
                || (p-new Vector2(-905,-220)).sqrMagnitude < 18f*18f) return true;
            foreach(var c in centers)
                if((p-c).sqrMagnitude < (34f+margin)*(34f+margin)) return true;
            for(int i=0;i<Links.GetLength(0);i++)
            {
                var a=centers[Links[i,0]];
                var b=centers[Links[i,1]];
                var d=(b-a).normalized;
                var control=(a+b)*.5f+new Vector2(-d.y,d.x)*(i%2==0?22f:-22f);
                var last=a;
                for(int j=1;j<=8;j++)
                {
                    float t=j/8f;
                    var next=Vector2.Lerp(Vector2.Lerp(a,control,t),Vector2.Lerp(control,b,t),t);
                    var seg=next-last;
                    float u=Mathf.Clamp01(Vector2.Dot(p-last,seg)/seg.sqrMagnitude);
                    if((p-last-u*seg).sqrMagnitude < margin*margin) return true;
                    last=next;
                }
            }
            return false;
        }

        private static void Tree(ShapeBatch b,ShapeBatch solid,Vector3 p,float h,Color leaf,System.Random rng)
        {
            var lean=new Vector3(Rand(rng)-.5f,0,Rand(rng)-.5f)*h*.12f;
            var joint=p+Vector3.up*h*.62f+lean;
            b.Tube(p,joint,h*.049f,h*.028f,6,Bark,BarkLight);
            solid.Tube(p,joint,h*.049f,h*.028f,6,Bark,Bark);
            // Narrow woven bindings around the trunks catch the light.
            for(int band=0;band<3;band++)
            {
                float t=.26f+band*.12f;
                var at=Vector3.Lerp(p,joint,t);
                float r=Mathf.Lerp(h*.049f,h*.028f,t)*1.08f;
                b.Tube(at,at+Vector3.up*h*.015f,r,r,6,Strata,BarkLight);
            }
            float spin=Rand(rng)*Mathf.PI*2f;
            for(int j=0;j<4;j++)
            {
                float a=spin+j*Mathf.PI*.5f;
                var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var tip=joint+d*h*.23f+Vector3.up*h*(.11f+Rand(rng)*.09f);
                b.Tube(Vector3.Lerp(p,joint,.78f),tip,h*.022f,h*.01f,4,Bark,BarkLight);
                Crown(b,tip,h*.29f,leaf,a);
                var fruit=tip-Vector3.up*h*.09f;
                b.Seed(fruit,h*.045f,new Color(.76f,.39f,.22f));
            }
            Crown(b,joint+Vector3.up*h*.25f,h*.25f,leaf,spin+.7f);
        }
        private static void Crown(ShapeBatch b,Vector3 p,float r,Color leaf,float spin)
        {
            // Radial, creased leaves give the crown a cut-paper silhouette.
            for(int j=0;j<5;j++)
            {
                float a=spin+j*Mathf.PI*2f/5f;
                var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var s=new Vector3(-d.z,0,d.x)*r*.38f;
                var tip=p+d*r+Vector3.up*r*.12f;
                var mid=p+d*r*.53f+Vector3.up*r*.10f;
                var ridge=mid+Vector3.up*r*.18f;
                b.Sheet(p,mid-s,ridge,leaf);
                b.Sheet(p,ridge,mid+s,leaf);
                b.Sheet(mid-s,tip,ridge,leaf);
                b.Sheet(ridge,tip,mid+s,leaf);
            }
        }
        private static void Rock(ShapeBatch b,Vector3 p,float r,System.Random rng)
        {
            var lower=new Vector3[6];
            var belt=new Vector3[6];
            var upper=new Vector3[6];
            float angle=Rand(rng)*6.283f;
            for(int j=0;j<6;j++)
            {
                float a=angle+j*6.283f/6f;
                var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                lower[j]=p+d*r*(.72f+Rand(rng)*.25f);
                belt[j]=p+d*r*(.72f+Rand(rng)*.22f)+Vector3.up*r*(.40f+Rand(rng)*.12f);
                upper[j]=p+d*r*(.35f+Rand(rng)*.23f)+Vector3.up*r*(.74f+Rand(rng)*.17f);
            }
            var top=p+Vector3.up*r*(.9f+Rand(rng)*.16f);
            for(int j=0;j<6;j++)
            {
                int k=(j+1)%6;
                b.Face(lower[j],belt[j],belt[k],Stone);
                b.Face(lower[j],belt[k],lower[k],Stone);
                b.Face(belt[j],upper[j],upper[k],Strata);
                b.Face(belt[j],upper[k],belt[k],Strata);
                b.Face(upper[j],top,upper[k],Stone);
            }
        }

        private sealed class ShapeBatch
        {
            private readonly List<Vector3> v=new List<Vector3>();
            private readonly List<Color> c=new List<Color>();
            private readonly List<int> t=new List<int>();
            public int Count => v.Count;
            public void Face(Vector3 a,Vector3 b,Vector3 d,Color col)
            {
                int n=v.Count;
                v.Add(a); v.Add(b); v.Add(d);
                c.Add(col); c.Add(col); c.Add(col);
                t.Add(n); t.Add(n+1); t.Add(n+2);
            }
            public void Sheet(Vector3 a,Vector3 b,Vector3 d,Color col)
            {
                Face(a,b,d,col); Face(d,b,a,col);
            }
            public void Seed(Vector3 p,float r,Color col)
            {
                var top=p+Vector3.up*r*1.35f;
                var bottom=p-Vector3.up*r*1.35f;
                for(int i=0;i<4;i++)
                {
                    float a=i*Mathf.PI*.5f, b=(i+1)*Mathf.PI*.5f;
                    var u=p+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r);
                    var v=p+new Vector3(Mathf.Cos(b)*r,0,Mathf.Sin(b)*r);
                    Face(top,v,u,col); Face(bottom,u,v,col);
                }
            }
            public void Tube(Vector3 a,Vector3 b,float ra,float rb,int sides,Color col,Color alternate)
            {
                var axis=(b-a).normalized;
                var right=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.right:Vector3.up).normalized;
                var forward=Vector3.Cross(axis,right).normalized;
                for(int j=0;j<sides;j++)
                {
                    float u=j*Mathf.PI*2f/sides, w=(j+1)*Mathf.PI*2f/sides;
                    var d=right*Mathf.Cos(u)+forward*Mathf.Sin(u);
                    var e=right*Mathf.Cos(w)+forward*Mathf.Sin(w);
                    var a1=a+d*ra; var a2=a+e*ra;
                    var b1=b+d*rb; var b2=b+e*rb;
                    var tint=j%3==0?alternate:col;
                    Face(a1,a2,b1,tint); Face(a2,b2,b1,tint);
                    Face(b,b1,b2,tint);
                }
            }
            public void RingSolid(Vector3 p,float r,float h,int sides,int seed)
            {
                Tube(p,p+Vector3.up*h,r,r*.40f,sides,Stone,Stone);
            }
            public Mesh Make(string name)
            {
                var m=new Mesh { name=name };
                if(v.Count>65535) m.indexFormat=IndexFormat.UInt32;
                m.SetVertices(v); m.SetColors(c); m.SetTriangles(t,0);
                m.RecalculateNormals(); m.RecalculateBounds();
                return m;
            }
        }
        private void OnDestroy()
        {
            foreach(var mesh in owned) if(mesh!=null) Destroy(mesh);
            if(surface!=null) Destroy(surface);
        }
    }
}
