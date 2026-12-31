using System.Collections.Generic;
using SpaceAndCrafts.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Hand-built craft landmarks. Static pieces are batched by pigment and region.</summary>
    public sealed class RainbowExpanseLandmarks : MonoBehaviour
    {
        public const int RegionCount = 6;
        private static readonly string[] Names = { "Ribbon Landing", "Spool Meadow", "Paperwind Mesa",
            "Prism Orchard", "Lantern Basin", "Starloom Summit" };
        private static readonly Vector2[] Centers = { new(-55,31), new(-210,160), new(-420,-180),
            new(-620,230), new(-820,-160), new(-1020,160) };
        public static string RegionName(int index) => Names[Mathf.Clamp(index,0,RegionCount-1)];
        public static Vector3 RegionCenter(int index)
        {
            var p = Centers[Mathf.Clamp(index,0,RegionCount-1)];
            return new Vector3(p.x,RainbowExpanseTerrain.HeightAt(p.x,p.y),p.y);
        }

        private const int Walnut=0, Honey=1, Thread=2, Coral=3, Violet=4, Linen=5, Leaf=6;
        private static readonly Color[] Pigments = {
            new(.30f,.14f,.075f), new(.74f,.43f,.16f), new(.12f,.57f,.52f),
            new(.85f,.27f,.24f), new(.43f,.29f,.68f), new(.88f,.73f,.48f), new(.27f,.49f,.18f)
        };
        private static Mesh cube, sphere, cylinder, taper, roof, ring, sail;
        private readonly List<CombineInstance>[] parts = new List<CombineInstance>[7];
        private readonly List<Transform> wheels = new();
        private readonly List<float> speeds = new();
        private readonly List<Mesh> generated = new();
        private Matrix4x4 frame = Matrix4x4.identity;
        private Material surface;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowExpanseLandmarks") != null) return;
            var go = new GameObject("RainbowExpanseLandmarks");
            go.transform.SetParent(parent,true);
            go.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            go.transform.localScale = Vector3.one;
            go.AddComponent<RainbowExpanseLandmarks>().Build();
        }
        private static Mesh Primitive(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Destroy(go);
            return mesh;
        }
        private void Build()
        {
            if (cube == null) cube=Primitive(PrimitiveType.Cube);
            if (sphere == null) sphere=SmallSphere();
            if (cylinder == null) cylinder=Primitive(PrimitiveType.Cylinder);
            if (taper == null) taper=Frustum(.62f);
            if (roof == null) roof=Frustum(.05f);
            if (ring == null) ring=Ring();
            if (sail == null) sail=Sail();
            surface=RuntimeSurfaceMaterials.CreateOpaque("Rainbow craft pigments",Color.white);
            if (surface == null) return;
            for(int i=0;i<parts.Length;i++) parts[i]=new List<CombineInstance>();
            for(int region=0;region<RegionCount;region++)
            {
                var center=RegionCenter(region);
                for(int side=-1;side<=1;side+=2)
                {
                    float offset=region==0 ? 9f : 23f;
                    var p=Ground(center+new Vector3(side*offset,0,10f));
                    // Fronts face the approach from the central hub.
                    float size=region==0 ? .42f : side<0 ? 1f : .72f;
                    frame=Matrix4x4.TRS(p,Quaternion.Euler(0,90,0),Vector3.one*size);
                    if(region==0 || region==1) Spool();
                    else if(region==2) Windmill(size);
                    else if(region==3) Prism();
                    else if(region==4) Lantern();
                    else Loom(size);
                }
                frame=Matrix4x4.identity;
                if(region==5) SummitApproach(center);
                Flowers(center,region);
                Flush(transform,Names[region],transform.worldToLocalMatrix);
            }
        }
        private static Vector3 Ground(Vector3 p)
        {
            p.y=RainbowExpanseTerrain.HeightAt(p.x,p.z);
            return p;
        }
        private void Add(Mesh mesh,Vector3 p,Vector3 size,int color,Quaternion? rotation=null)
        {
            parts[color].Add(new CombineInstance { mesh=mesh,
                transform=frame*Matrix4x4.TRS(p,rotation ?? Quaternion.identity,size) });
        }
        private void Beam(Vector3 a,Vector3 b,float width,int color)
        {
            var d=b-a;
            Add(cube,(a+b)*.5f,new Vector3(width,d.magnitude,width),color,
                Quaternion.FromToRotation(Vector3.up,d.normalized));
        }
        private void Disk(Vector3 p,float r,float thickness,int color,Quaternion? q=null)
            => Add(cylinder,p,new Vector3(r*2,thickness*.5f,r*2),color,q);
        private void Band(float y,float radius,float thickness,int color)
            => Add(ring,new Vector3(0,y,0),new Vector3(radius*2,thickness,radius*2),color);
        private static Vector3 Radial(float angle,float r,float y)
            => new Vector3(Mathf.Sin(angle)*r,y,Mathf.Cos(angle)*r);
        private void SummitApproach(Vector3 center)
        {
            // Small woven waystones mark a broad, optional approach from Lantern
            // Basin. Each stone samples the terrain independently on the hillside.
            for(int i=0;i<5;i++)
            {
                float t=i/4f;
                var p=Ground(center+new Vector3(Mathf.Lerp(112f,15f,t),0,
                    Mathf.Sin(t*Mathf.PI)*8f-8f));
                frame=Matrix4x4.TRS(p,Quaternion.Euler(0,-90,0),Vector3.one);
                Disk(new Vector3(0,.12f,0),.92f,.34f,Walnut);
                Add(taper,new Vector3(0,.73f,0),new Vector3(1.18f,1.14f,1.18f),Linen);
                Band(.53f,.59f,.12f,Thread);
                Band(.85f,.53f,.12f,Violet);
                Add(roof,new Vector3(0,1.4f,0),new Vector3(1.1f,.38f,1.1f),Coral);
                // A raised chevron points toward the summit along the approach.
                Beam(new Vector3(-.34f,1.18f,.53f),new Vector3(0,1.18f,.72f),.12f,Honey);
                Beam(new Vector3(.34f,1.18f,.53f),new Vector3(0,1.18f,.72f),.12f,Honey);
            }
            frame=Matrix4x4.identity;
        }
        private void Spool()
        {
            Disk(new Vector3(0,.16f,0),3.35f,.32f,Walnut);
            Disk(new Vector3(0,.43f,0),3.1f,.22f,Honey);
            Disk(new Vector3(0,2.8f,0),1.78f,4.6f,Thread);
            // Individual turns of wound ribbon, secured between wooden flanges.
            for(int i=0;i<15;i++) Band(.65f+i*.29f,1.95f,.22f,i%5==0 ? Linen : Thread);
            Disk(new Vector3(0,5.12f,0),3.1f,.38f,Walnut);
            Disk(new Vector3(0,5.39f,0),2.95f,.18f,Honey);
            Disk(new Vector3(0,5.65f,0),.65f,.46f,Walnut);
            Disk(new Vector3(0,5.91f,0),.34f,.12f,Linen);
            for(int i=0;i<8;i++)
            {
                var p=Radial(i*Mathf.PI/4,2.57f,5.52f);
                Disk(p,.16f,.12f,Walnut);
            }
        }
        private void Windmill(float worldScale)
        {
            Disk(new Vector3(0,.2f,0),3.75f,.4f,Walnut);
            Disk(new Vector3(0,.51f,0),3.48f,.24f,Honey);
            Add(taper,new Vector3(0,5.15f,0),new Vector3(6.1f,9.1f,6.1f),Linen);
            for(int i=0;i<8;i++)
            {
                float a=i*Mathf.PI/4, b=(i+1)*Mathf.PI/4;
                var bottom=Radial(a,3.07f,.65f);
                var top=Radial(a,1.94f,9.7f);
                Beam(bottom,top,.23f,Walnut);
                // Alternate diagonal bracing around the tower.
                Beam(Radial(a,2.85f,2.2f),Radial(b,2.21f,7.5f),.13f,Honey);
            }
            Band(.8f,3.2f,.27f,Walnut);
            Band(4.3f,2.65f,.24f,Honey);
            Band(9.5f,2.08f,.28f,Walnut);
            Add(cube,new Vector3(0,1.75f,2.93f),new Vector3(1.1f,2.25f,.22f),Walnut);
            Add(cube,new Vector3(0,1.75f,3.06f),new Vector3(.76f,1.95f,.14f),Honey);
            Add(sphere,new Vector3(.28f,1.73f,3.17f),Vector3.one*.19f,Linen);
            Add(cube,new Vector3(0,6.8f,2.22f),new Vector3(1.15f,1.4f,.24f),Walnut);
            Add(cube,new Vector3(0,6.8f,2.36f),new Vector3(.83f,1.07f,.16f),Thread);
            Beam(new Vector3(-.42f,6.8f,2.47f),new Vector3(.42f,6.8f,2.47f),.09f,Linen);
            Beam(new Vector3(0,6.26f,2.47f),new Vector3(0,7.34f,2.47f),.09f,Linen);
            Disk(new Vector3(0,9.85f,0),2.26f,.28f,Walnut);
            Add(roof,new Vector3(0,11.05f,0),new Vector3(4.85f,2.3f,4.85f),Coral);
            Band(10.03f,2.39f,.23f,Honey);
            // Axle extends from the roof to the rotating hub.
            Add(cylinder,new Vector3(0,9.5f,2.55f),new Vector3(.75f,1.9f,.75f),
                Walnut,Quaternion.Euler(90,0,0));
            Wheel(new Vector3(0,9.5f,4.25f),worldScale,7.8f);
        }
        private void Prism()
        {
            Disk(new Vector3(0,.18f,0),4.3f,.36f,Walnut);
            Disk(new Vector3(0,.52f,0),3.9f,.32f,Honey);
            Band(.75f,3.65f,.24f,Linen);
            for(int i=0;i<7;i++)
            {
                float a=i*Mathf.PI*2/7;
                var p=Radial(a,2.1f,.75f);
                float h=4.8f+(i%3)*2.1f;
                Add(roof,p+Vector3.up*h*.5f,new Vector3(1.7f,h,1.7f),
                    i%2==0 ? Thread : Violet,Quaternion.Euler(0,a*Mathf.Rad2Deg,0));
                Beam(p,p+Vector3.up*h*.46f,.10f,Honey);
            }
            Add(roof,new Vector3(0,5.5f,0),new Vector3(2.7f,10.5f,2.7f),Coral);
            // Folded prism ribs catch the light at the silhouette.
            for(int i=0;i<7;i++)
            {
                float a=i*Mathf.PI*2/7;
                float h=4.8f+(i%3)*2.1f;
                Beam(Radial(a,2.8f,.8f),Radial(a,2.8f,h*.72f),.14f,Linen);
                Disk(Radial(a,2.8f,.88f),.27f,.20f,Honey);
            }
            Band(1.12f,3.35f,.20f,Honey);
        }
        private void Lantern()
        {
            Disk(new Vector3(0,.22f,0),3.4f,.44f,Walnut);
            Disk(new Vector3(0,.54f,0),3.08f,.22f,Honey);
            for(int s=-1;s<=1;s+=2)
            {
                Beam(new Vector3(s*2.1f,.6f,0),new Vector3(s*2.1f,8.3f,0),.37f,Walnut);
                Beam(new Vector3(s*2.1f,6.7f,0),new Vector3(s*.8f,8.3f,0),.22f,Honey);
            }
            Beam(new Vector3(-2.5f,8.3f,0),new Vector3(2.5f,8.3f,0),.43f,Honey);
            for(int i=-1;i<=1;i++)
            {
                float x=i*1.4f, y=5.7f+(i==0 ? -.8f : .3f);
                Beam(new Vector3(x,8.2f,0),new Vector3(x,y+.74f,0),.1f,Walnut);
                Add(sphere,new Vector3(x,y,0),new Vector3(1.05f,1.65f,1.05f),Linen);
                Disk(new Vector3(x,y+.75f,0),.36f,.17f,Coral);
                Disk(new Vector3(x,y-.75f,0),.32f,.15f,Honey);
                // Brass lantern cages and colored finials frame the paper lamps.
                for(int k=0;k<4;k++)
                {
                    float a=k*Mathf.PI*.5f;
                    float dx=Mathf.Cos(a)*.50f, dz=Mathf.Sin(a)*.50f;
                    Beam(new Vector3(x+dx*.55f,y-.72f,dz*.55f),
                         new Vector3(x+dx,y+.65f,dz),.065f,Honey);
                }
                Add(roof,new Vector3(x,y+.92f,0),new Vector3(.72f,.36f,.72f),Coral);
                Add(sphere,new Vector3(x,y-.99f,0),Vector3.one*.23f,Honey);
            }
        }
        private void Loom(float worldScale)
        {
            Disk(new Vector3(0,.22f,0),4.2f,.44f,Walnut);
            Disk(new Vector3(0,.55f,0),3.9f,.22f,Honey);
            for(int s=-1;s<=1;s+=2)
            {
                Beam(new Vector3(s*3,.6f,0),new Vector3(s*3,10.4f,0),.52f,Walnut);
                Beam(new Vector3(s*3,8.3f,0),new Vector3(s*1.6f,10.4f,0),.28f,Honey);
                Beam(new Vector3(s*3,.7f,-1.7f),new Vector3(s*3,4.3f,0),.3f,Honey);
            }
            Beam(new Vector3(-3.5f,10.4f,0),new Vector3(3.5f,10.4f,0),.6f,Honey);
            Beam(new Vector3(-3,2f,0),new Vector3(3,2f,0),.35f,Honey);
            for(int i=0;i<15;i++)
            {
                float x=-2.7f+i*5.4f/14f;
                Beam(new Vector3(x,2.2f,0),new Vector3(x,10.1f,0),.075f,i%3+2);
            }
            Beam(new Vector3(-2.8f,5.7f,.18f),new Vector3(2.8f,5.7f,.18f),.26f,Walnut);
            Add(cylinder,new Vector3(0,10.4f,.25f),new Vector3(.38f,.4f,.38f),
                Walnut,Quaternion.Euler(90,0,0));
            // A woven lower border and shuttle distinguish the loom from a gate.
            for(int i=0;i<12;i++)
            {
                float x=-2.6f+i*5.2f/12f;
                Beam(new Vector3(x,2.15f,.22f),new Vector3(x+.42f,3.05f,.22f),.10f,i%2==0 ? Coral : Thread);
                Beam(new Vector3(x+.42f,2.15f,.24f),new Vector3(x,3.05f,.24f),.10f,Linen);
            }
            Add(sphere,new Vector3(0,5.7f,.45f),new Vector3(2.3f,.40f,.5f),Honey);
            Add(cube,new Vector3(0,5.7f,.68f),new Vector3(1.1f,.18f,.20f),Thread);
            Wheel(new Vector3(0,10.4f,.6f),worldScale,2.15f);
        }
        private void Wheel(Vector3 p,float worldScale,float radius)
        {
            // The wheel has its own local-space batch so every spar and cloth panel rotates together.
            var wheel=new GameObject("Connected craft wheel").transform;
            wheel.SetParent(transform,true);
            wheel.position=frame.MultiplyPoint3x4(p);
            wheel.rotation=frame.rotation;
            wheel.localScale=Vector3.one*worldScale;
            var saved=frame;
            // Preserve the tower or loom batch while emitting the wheel in its own space.
            var staticParts=(List<CombineInstance>[])parts.Clone();
            for(int i=0;i<parts.Length;i++) parts[i]=new List<CombineInstance>();
            frame=Matrix4x4.identity;
            Add(cylinder,Vector3.zero,new Vector3(radius*.24f,.18f,radius*.24f),Walnut,
                Quaternion.Euler(90,0,0));
            Add(sphere,new Vector3(0,0,.17f),Vector3.one*radius*.16f,Honey);
            for(int i=0;i<4;i++)
            {
                frame=Matrix4x4.Rotate(Quaternion.Euler(0,0,i*90f));
                Beam(Vector3.zero,new Vector3(0,radius,0),radius*.035f,Walnut);
                if(radius>3)
                {
                    // Fabric is scaled to the spar. Crossbars and outer edge bind the cloth.
                    float f=radius/7.8f;
                    Add(sail,new Vector3(0,0,.025f),Vector3.one*f,Linen);
                    Beam(new Vector3(0,1.4f*f,.06f),new Vector3(2.1f*f,7.6f*f,.06f),.07f*f,Honey);
                    for(int j=1;j<=4;j++)
                    {
                        float y=(1.2f+j*1.55f)*f;
                        float x=(.45f+j*.43f)*f;
                        Beam(new Vector3(0,y,.08f),new Vector3(x,y,.08f),.08f*f,Honey);
                    }
                }
                else
                    Add(cube,new Vector3(0,radius*.75f,0),new Vector3(radius*.22f,radius*.45f,.12f),Thread);
            }
            Flush(wheel,"Wheel",Matrix4x4.identity);
            for(int i=0;i<parts.Length;i++) parts[i]=staticParts[i];
            frame=saved;
            wheels.Add(wheel);
            speeds.Add(radius>3 ? 7f : 13f);
        }
        private void Flowers(Vector3 center,int region)
        {
            var rng=new System.Random(1709+region*137);
            for(int c=0;c<12;c++)
            {
                float a=c*Mathf.PI*2/12;
                float r=region==0 ? 12f : 35f+(float)rng.NextDouble()*35f;
                var origin=center+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r);
                for(int j=0;j<3;j++)
                {
                    var p=Ground(origin+new Vector3((float)rng.NextDouble()*2.5f,0,(float)rng.NextDouble()*2.5f));
                    float h=.55f+(float)rng.NextDouble()*.34f;
                    Beam(p,p+Vector3.up*h,.055f,Leaf);
                    Add(sphere,p+new Vector3(.13f,h*.48f,0),new Vector3(.31f,.09f,.15f),Leaf,
                        Quaternion.Euler(0,0,25));
                    var top=p+Vector3.up*h;
                    int col=region%2==0 ? Coral : Violet;
                    for(int k=0;k<5;k++)
                    {
                        float b=k*72f;
                        var q=Quaternion.Euler(0,b,0);
                        Add(sphere,top+q*new Vector3(0,.045f,.17f),new Vector3(.14f,.10f,.28f),col,q);
                    }
                    Add(sphere,top+Vector3.up*.07f,Vector3.one*.15f,Honey);
                }
            }
        }
        private void Flush(Transform parent,string name,Matrix4x4 toParent)
        {
            for(int i=0;i<parts.Length;i++)
            {
                if(parts[i].Count==0) continue;
                var entries=parts[i].ToArray();
                for(int j=0;j<entries.Length;j++) entries[j].transform=toParent*entries[j].transform;
                var mesh=new Mesh { name=name+" craft "+i,indexFormat=IndexFormat.UInt32 };
                mesh.CombineMeshes(entries,true,true);
                mesh.RecalculateBounds();
                generated.Add(mesh);
                var go=new GameObject(mesh.name);
                go.transform.SetParent(parent,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=surface;
                var block=new MaterialPropertyBlock();
                block.SetColor("_BaseColor",Pigments[i]);
                block.SetColor("_Color",Pigments[i]);
                renderer.SetPropertyBlock(block);
                renderer.shadowCastingMode=ShadowCastingMode.On;
                parts[i].Clear();
            }
        }
        private static Mesh Frustum(float top)
        {
            var v=new List<Vector3>(); var t=new List<int>();
            const int n=12;
            for(int i=0;i<n;i++)
            {
                float a=i*Mathf.PI*2/n,b=(i+1)*Mathf.PI*2/n;
                int k=v.Count;
                v.Add(new Vector3(Mathf.Sin(a)*.5f,-.5f,Mathf.Cos(a)*.5f));
                v.Add(new Vector3(Mathf.Sin(b)*.5f,-.5f,Mathf.Cos(b)*.5f));
                v.Add(new Vector3(Mathf.Sin(b)*.5f*top,.5f,Mathf.Cos(b)*.5f*top));
                v.Add(new Vector3(Mathf.Sin(a)*.5f*top,.5f,Mathf.Cos(a)*.5f*top));
                t.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
            }
            var mesh=new Mesh { name="Faceted craft taper" };
            mesh.SetVertices(v); mesh.SetTriangles(t,0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
        private static Mesh SmallSphere()
        {
            var v=new List<Vector3>(); var t=new List<int>();
            const int columns=8, rows=4;
            for(int y=0;y<=rows;y++)
            for(int x=0;x<=columns;x++)
            {
                float a=x*Mathf.PI*2/columns, b=y*Mathf.PI/rows;
                v.Add(new Vector3(Mathf.Sin(b)*Mathf.Sin(a),Mathf.Cos(b),Mathf.Sin(b)*Mathf.Cos(a))*.5f);
            }
            for(int y=0;y<rows;y++)
            for(int x=0;x<columns;x++)
            {
                int a=y*(columns+1)+x,b=a+columns+1;
                t.AddRange(new[]{a,b,a+1,a+1,b,b+1});
            }
            var mesh=new Mesh { name="Small craft petals" };
            mesh.SetVertices(v); mesh.SetTriangles(t,0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
        private static Mesh Ring()
        {
            var v=new List<Vector3>(); var t=new List<int>();
            const int n=24,m=6;
            for(int i=0;i<n;i++)
            for(int j=0;j<m;j++)
            {
                float a=i*Mathf.PI*2/n,b=j*Mathf.PI*2/m;
                float r=.46f+Mathf.Cos(b)*.04f;
                v.Add(new Vector3(Mathf.Sin(a)*r,Mathf.Sin(b)*.5f,Mathf.Cos(a)*r));
                int p=i*m+j,q=((i+1)%n)*m+j,s=((i+1)%n)*m+(j+1)%m,u=i*m+(j+1)%m;
                t.AddRange(new[]{p,q,s,p,s,u});
            }
            var mesh=new Mesh { name="Bound ribbon ring" };
            mesh.SetVertices(v); mesh.SetTriangles(t,0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
        private static Mesh Sail()
        {
            var v=new List<Vector3>(); var t=new List<int>();
            const int rows=6,cols=3;
            for(int side=0;side<2;side++)
            for(int y=0;y<=rows;y++)
            for(int x=0;x<=cols;x++)
            {
                float f=y/(float)rows,g=x/(float)cols;
                v.Add(new Vector3(g*(.48f+f*1.62f),1.2f+f*6.4f,
                    Mathf.Sin(g*Mathf.PI)*Mathf.Sin(f*Mathf.PI)*.32f+side*.025f));
            }
            int stride=(rows+1)*(cols+1);
            for(int side=0;side<2;side++)
            for(int y=0;y<rows;y++)
            for(int x=0;x<cols;x++)
            {
                int a=side*stride+y*(cols+1)+x,b=a+cols+1;
                if(side==0) t.AddRange(new[]{a,a+1,b,b,a+1,b+1});
                else t.AddRange(new[]{a,b,a+1,b,b+1,a+1});
            }
            var mesh=new Mesh { name="Curved woven sail" };
            mesh.SetVertices(v); mesh.SetTriangles(t,0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
        private void Update()
        {
            for(int i=0;i<wheels.Count;i++)
                if(wheels[i]!=null) wheels[i].Rotate(0,0,speeds[i]*Time.deltaTime,Space.Self);
        }
        private void OnDestroy()
        {
            foreach(var mesh in generated) if(mesh!=null) Destroy(mesh);
            if(surface!=null) Destroy(surface);
        }
    }
}
