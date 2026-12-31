using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Non-colliding, layered mineral shelves across the outer lands.</summary>
    public sealed class RainbowRegionalOutcrops : MonoBehaviour
    {
        private static readonly Color[] Stone = {
            new(.55f,.38f,.22f), new(.37f,.48f,.28f), new(.32f,.48f,.58f),
            new(.48f,.34f,.57f), new(.52f,.34f,.29f), new(.47f,.43f,.57f)
        };
        private readonly List<Mesh> meshes = new();
        private Material material;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowRegionalOutcrops") != null) return;
            var root = new GameObject("RainbowRegionalOutcrops");
            root.transform.SetParent(parent, true);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            root.AddComponent<RainbowRegionalOutcrops>().Build();
        }

        private bool Clear(Vector2 p, float radius, Vector2[] centers)
        {
            if (RainbowExpanseWayfinding.NearSailTrail(p, radius + 3f)) return false;
            if ((p-RainbowCounterweightCrossing.Site).sqrMagnitude < (radius+24f)*(radius+24f)) return false;
            if (p.x < RainbowExpanseTerrain.MinX + radius || p.x > RainbowExpanseTerrain.MaxX - radius
                || p.y < RainbowExpanseTerrain.MinZ + radius || p.y > RainbowExpanseTerrain.MaxZ - radius) return false;
            // Keep the sail track and its ground approach clear of mineral shelves.
            if ((p - new Vector2(-685f, 235f)).sqrMagnitude < (radius + 30f) * (radius + 30f)) return false;
            foreach (var center in centers)
                if ((p-center).sqrMagnitude < (radius+32f)*(radius+32f)) return false;
            if ((p-new Vector2(-520,20)).sqrMagnitude < 70f*70f) return false;
            for (int i=0; i<RainbowExpanseWayfinding.TrailCount; i++)
                for (int j=0; j<=40; j++)
                    if ((p-RainbowExpanseWayfinding.TrailPoint(i,j/40f)).sqrMagnitude
                        < (radius+9f)*(radius+9f)) return false;
            return true;
        }

        private void Build()
        {
            var shader = Resources.Load<Shader>("Rendering/RainbowExpanseGround");
            if (shader == null) return;
            material = new Material(shader) { name = "Layered paper mineral pigments" };
            var centers = new Vector2[RainbowExpanseLandmarks.RegionCount];
            for (int i=0; i<centers.Length; i++)
            {
                var c = RainbowExpanseLandmarks.RegionCenter(i);
                centers[i] = new Vector2(c.x,c.z);
            }
            for (int cx=0; cx<11; cx++)
            for (int cz=0; cz<9; cz++)
            {
                var rng = new System.Random(47011 + cx*7919 + cz*1013);
                var batch = new Batch();
                for (int attempt=0; attempt<5; attempt++)
                {
                    var p = new Vector2(RainbowExpanseTerrain.MinX+cx*100+12+(float)rng.NextDouble()*76,
                        RainbowExpanseTerrain.MinZ+cz*100+12+(float)rng.NextDouble()*76);
                    float size = 2.2f+(float)rng.NextDouble()*3.8f;
                    if (!Clear(p,size*2.2f,centers) || !RainbowExpanseTerrain.Contains(p.x,p.y)) continue;
                    int region=0;
                    for (int k=1;k<centers.Length;k++)
                        if ((p-centers[k]).sqrMagnitude < (p-centers[region]).sqrMagnitude) region=k;
                    float angle=(float)rng.NextDouble()*Mathf.PI*2f;
                    for (int k=0;k<3;k++)
                    {
                        float a=angle+k*2.1f;
                        var q=p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*size*(k==0?0f:1.15f);
                        float scale=size*(k==0?1f:.38f+(float)rng.NextDouble()*.25f);
                        var origin=new Vector3(q.x,RainbowExpanseTerrain.HeightAt(q.x,q.y)-.35f,q.y);
                        batch.Shelf(origin,scale,angle,Stone[region],rng);
                    }
                }
                if (batch.Count==0) continue;
                var mesh=batch.Finish("Mineral shelves "+cx+" "+cz);
                meshes.Add(mesh);
                var go=new GameObject(mesh.name);
                go.transform.SetParent(transform,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=material;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
        }

        private sealed class Batch
        {
            private readonly List<Vector3> vertices=new();
            private readonly List<Color> colors=new();
            public int Count => vertices.Count;
            private void Face(Vector3 a,Vector3 b,Vector3 c,Color col)
            {
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                colors.Add(col); colors.Add(col); colors.Add(col);
            }
            public void Shelf(Vector3 p,float size,float angle,Color color,System.Random rng)
            {
                const int sides=7;
                var shape=new float[sides];
                for (int i=0;i<sides;i++) shape[i]=.8f+(float)rng.NextDouble()*.32f;
                var lower=new Vector3[sides];
                var upper=new Vector3[sides];
                for (int i=0;i<sides;i++)
                {
                    float a=angle+i*Mathf.PI*2f/sides;
                    lower[i]=p+new Vector3(Mathf.Cos(a)*size*shape[i],0,Mathf.Sin(a)*size*.74f*shape[i]);
                }
                float[] levels={.24f,.30f,.62f,.69f,.91f};
                float[] radii={.94f,.87f,.66f,.62f,.33f};
                for (int level=0;level<levels.Length;level++)
                {
                    for (int i=0;i<sides;i++)
                    {
                        float a=angle+i*Mathf.PI*2f/sides;
                        upper[i]=p+new Vector3(Mathf.Cos(a)*size*shape[i]*radii[level]+size*levels[level]*.15f,
                            size*levels[level],Mathf.Sin(a)*size*.74f*shape[i]*radii[level]);
                    }
                    Color col=level==1 || level==3 ? Color.Lerp(color, new Color(.91f,.78f,.52f),.52f)
                        : color*(.85f+level*.045f);
                    for (int i=0;i<sides;i++)
                    {
                        int j=(i+1)%sides;
                        Face(lower[i],upper[i],upper[j],col);
                        Face(lower[i],upper[j],lower[j],col);
                    }
                    var swap=lower; lower=upper; upper=swap;
                }
                var cap=p+new Vector3(size*.15f,size*.97f,0);
                for (int i=0;i<sides;i++) Face(lower[i],cap,lower[(i+1)%sides],Color.Lerp(color,Color.white,.14f));
            }
            public Mesh Finish(string name)
            {
                var mesh=new Mesh { name=name };
                if (vertices.Count>65535) mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(vertices); mesh.SetColors(colors);
                var indices=new int[vertices.Count];
                for (int i=0;i<indices.Length;i++) indices[i]=i;
                mesh.SetTriangles(indices,0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                return mesh;
            }
        }

        private void OnDestroy()
        {
            foreach (var mesh in meshes) if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }
    }
}
