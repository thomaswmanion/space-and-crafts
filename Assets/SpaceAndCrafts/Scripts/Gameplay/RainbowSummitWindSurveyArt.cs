using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Builds the three handmade instruments for the summit wind survey.</summary>
    public static class RainbowSummitWindSurveyVisual
    {
        private static readonly Color[] Pigments = {
            new Color(.29f,.17f,.12f), new Color(.82f,.48f,.19f),
            new Color(.20f,.71f,.66f), new Color(.91f,.35f,.28f),
            new Color(.96f,.79f,.43f), new Color(.90f,.82f,.65f)
        };

        public static void BuildStation(Transform parent, int index, Material material)
        {
            if (parent == null || material == null || parent.Find("Wind instrument") != null) return;
            index = Mathf.Clamp(index, 0, 2);
            var root = new GameObject("Wind instrument").transform;
            root.SetParent(parent, false);
            var motion = root.gameObject.AddComponent<RainbowSummitWindSurveyArt>();
            var fixedParts = new Batches();
            fixedParts.Drum(0, Vector3.up*.10f, 1.05f, .20f);
            fixedParts.Drum(1, Vector3.up*.23f, .91f, .10f);
            fixedParts.Ring(4, Vector3.up*.29f, .77f, .82f, .025f);
            for (int i=0; i<12; i++)
            {
                float a=i*Mathf.PI/6f;
                var d=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                fixedParts.Beam(i%3==0?3:5, d*.60f+Vector3.up*.30f,
                    d*.72f+Vector3.up*.30f, .025f);
            }
            fixedParts.Drum(0, Vector3.up*.40f, .31f, .22f);
            fixedParts.Drum(1, Vector3.up*.58f, .20f, .18f);
            fixedParts.Beam(0, Vector3.up*.62f, Vector3.up*2.22f, .095f);
            for (int i=0;i<3;i++)
            {
                float a=i*Mathf.PI*2f/3f;
                fixedParts.Beam(1, new Vector3(Mathf.Sin(a)*.44f,.3f,Mathf.Cos(a)*.44f),
                    Vector3.up*1.02f, .047f);
            }
            fixedParts.Drum(4, Vector3.up*1.10f, .14f, .12f);
            fixedParts.Drum(2, Vector3.up*1.90f, .15f, .13f);
            fixedParts.Emit(root, material, motion);
            // The survey dial and the two test indicators are separate from the
            // moving assembly so their feedback remains easy to read in motion.
            var dial = new GameObject("Measured dial").transform;
            dial.SetParent(root, false);
            var dialParts = new Batches();
            dialParts.Ring(2, Vector3.up*.32f, .84f, .91f, .045f);
            dialParts.Emit(dial, material, motion);
            var lift = new GameObject("Lift airflow").transform;
            lift.SetParent(root, false);
            var liftParts = new Batches();
            for (int i=0; i<3; i++)
            {
                float a=i*Mathf.PI*2f/3f;
                var d=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                var t=new Vector3(d.z,0,-d.x);
                liftParts.Quad(2, d*.38f+Vector3.up*.70f, d*.38f+t*.10f+Vector3.up*.70f,
                    d*.55f+t*.10f+Vector3.up*1.48f, d*.55f+Vector3.up*1.48f);
                liftParts.Tri(4,d*.48f-t*.12f+Vector3.up*1.40f,
                    d*.62f+Vector3.up*1.72f,d*.48f+t*.12f+Vector3.up*1.40f);
            }
            liftParts.Emit(lift, material, motion);
            var span = new GameObject("Span supports").transform;
            span.SetParent(root, false);
            var spanParts = new Batches();
            for(int side=-1; side<=1; side+=2)
            {
                var foot=new Vector3(side*.69f,.31f,0);
                spanParts.Beam(4,foot,Vector3.up*.87f,.05f);
                spanParts.Beam(2,foot,new Vector3(side*.69f,.65f,0),.07f);
            }
            spanParts.Emit(span, material, motion);
            motion.InitializeIndicators(dial, lift, span);
            var rotor = new GameObject("Moving assembly").transform;
            rotor.SetParent(root, false);
            rotor.localPosition=Vector3.up*2.12f;
            motion.Initialize(rotor, index);
            var moving = new Batches();
            moving.Drum(4, Vector3.zero, .20f, .20f);
            if (index==0)
            {
                // Three folded cups read the speed of the wind.
                for (int i=0;i<3;i++)
                {
                    float a=i*Mathf.PI*2f/3f;
                    var d=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                    var t=new Vector3(d.z,0,-d.x);
                    var end=d*.79f;
                    moving.Beam(1, Vector3.zero,end,.055f);
                    for(int j=0;j<8;j++)
                    {
                        float u=j*Mathf.PI/4f, v=(j+1)*Mathf.PI/4f;
                        Vector3 p=end + d*(Mathf.Cos(u)*.25f)+Vector3.up*(Mathf.Sin(u)*.25f);
                        Vector3 q=end + d*(Mathf.Cos(v)*.25f)+Vector3.up*(Mathf.Sin(v)*.25f);
                        moving.Tri(j%2==0?2:5,p,q,end-t*.20f);
                    }
                }
            }
            else if(index==1)
            {
                // A long pointer and a broad folded tail show wind direction.
                moving.Beam(1, Vector3.back*1.02f,Vector3.forward*1.00f,.07f);
                moving.Tri(4, new Vector3(-.22f,0,.65f),new Vector3(.22f,0,.65f),Vector3.forward*1.26f);
                moving.Tri(3, Vector3.back*.46f,Vector3.back*1.05f+Vector3.up*.48f,Vector3.back*1.05f);
                moving.Tri(2, Vector3.back*.46f,Vector3.back*1.05f,Vector3.back*1.05f-Vector3.up*.38f);
                moving.Beam(5, Vector3.back*1.05f-Vector3.up*.38f,Vector3.back*1.05f+Vector3.up*.48f,.035f);
            }
            else
            {
                // A twisted, striped sail turns around the spindle.
                moving.Beam(1,Vector3.down*.2f,Vector3.up*1.00f,.055f);
                for(int side=0;side<3;side++)
                for(int j=0;j<12;j++)
                {
                    float u=j/12f, v=(j+1)/12f;
                    Vector3 A(float t,float r) {
                        float a=side*Mathf.PI*2f/3f+t*1.6f;
                        return new Vector3(Mathf.Sin(a)*r,t*.93f,Mathf.Cos(a)*r);
                    }
                    var a=A(u,.18f); var b=A(u,.72f); var c=A(v,.72f); var d=A(v,.18f);
                    moving.Quad(j%4==0?5:side==0?3:2,a,b,c,d);
                }
            }
            moving.Emit(rotor, material, motion);
        }

        // Small terrain-following markers lead toward the next vane. The open
        // ring identifies a suggested placement within the six-metre test area.
        public static void BuildGroundCues(Transform station, Vector3 next, Material material)
        {
            if (station == null || material == null) return;
            var owner = station.GetComponentInChildren<RainbowSummitWindSurveyArt>();
            if (owner == null) return;
            var root = new GameObject("Survey trail markers").transform;
            root.SetParent(station, false);
            Vector3 direction = Vector3.ProjectOnPlane(next - station.position, Vector3.up).normalized;
            if (direction.sqrMagnitude < .5f) return;
            Vector3 side = Vector3.Cross(Vector3.up, direction);
            var parts = new Batches();
            Vector3 Ground(Vector3 offset)
            {
                Vector3 world = station.position + offset;
                world.y = RainbowExpanseTerrain.HeightAt(world.x, world.z) + .075f;
                return station.InverseTransformPoint(world);
            }
            for (int i = 0; i < 3; i++)
            {
                Vector3 center = direction * (7f + i * 5f);
                parts.Quad(4, Ground(center - direction * .38f - side * .58f),
                    Ground(center + direction * .32f),
                    Ground(center + direction * .10f),
                    Ground(center - direction * .58f - side * .58f));
                parts.Quad(4, Ground(center + direction * .32f),
                    Ground(center - direction * .38f + side * .58f),
                    Ground(center - direction * .58f + side * .58f),
                    Ground(center + direction * .10f));
            }
            Vector3 pad = side * 3.4f;
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI / 12f, b = (i + 1) * Mathf.PI / 12f;
                Vector3 A(float angle, float radius) => pad + new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * radius;
                if (i % 6 == 0) continue;
                parts.Quad(2, Ground(A(a, 1.15f)), Ground(A(b, 1.15f)),
                    Ground(A(b, 1.29f)), Ground(A(a, 1.29f)));
            }
            parts.Emit(root, material, owner);
        }

        public static void SetMeasured(Transform parent, bool measured)
        {
            if (parent == null) return;
            var motion=parent.GetComponentInChildren<RainbowSummitWindSurveyArt>(true);
            if(motion!=null) motion.SetMeasured(measured);
        }

        public static void SetResult(Transform parent, bool isLift)
        {
            if (parent == null) return;
            var motion=parent.GetComponentInChildren<RainbowSummitWindSurveyArt>(true);
            if (motion!=null) motion.SetResult(isLift);
        }

        private sealed class Batches
        {
            private readonly List<Vector3>[] verts = new List<Vector3>[6];
            private readonly List<int>[] tris = new List<int>[6];
            public Batches() { for(int i=0;i<6;i++){verts[i]=new List<Vector3>();tris[i]=new List<int>();} }
            public void Tri(int color,Vector3 a,Vector3 b,Vector3 c)
            {
                // Separate back faces retain correct lighting on folded paper.
                var v=verts[color]; var t=tris[color]; int n=v.Count;
                v.Add(a);v.Add(b);v.Add(c);v.Add(c);v.Add(b);v.Add(a);
                for(int k=0;k<6;k++) t.Add(n+k);
            }
            public void Quad(int color,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            { Tri(color,a,b,c);Tri(color,a,c,d); }
            public void Drum(int color,Vector3 center,float r,float h)
            {
                Ring(color,center,r*.001f,r,h);
            }
            public void Ring(int color,Vector3 center,float inner,float outer,float h)
            {
                const int segments=24;
                Vector3 P(float a,float r,float y) => center+new Vector3(Mathf.Sin(a)*r,y,Mathf.Cos(a)*r);
                for(int i=0;i<segments;i++)
                {
                    float a=i*Mathf.PI*2f/segments,b=(i+1)*Mathf.PI*2f/segments;
                    float lo=-h*.5f,hi=h*.5f;
                    Quad(color,P(a,outer,lo),P(b,outer,lo),P(b,outer,hi),P(a,outer,hi));
                    Quad(color,P(a,inner,hi),P(a,outer,hi),P(b,outer,hi),P(b,inner,hi));
                    if(inner>.01f) Quad(color,P(b,inner,lo),P(a,inner,lo),P(a,inner,hi),P(b,inner,hi));
                }
            }
            public void Beam(int color,Vector3 a,Vector3 b,float radius)
            {
                Vector3 axis=b-a;
                if(axis.sqrMagnitude<.00001f)return;
                var rot=Quaternion.FromToRotation(Vector3.up,axis.normalized);
                for(int i=0;i<8;i++)
                {
                    float u=i*Mathf.PI/4f,v=(i+1)*Mathf.PI/4f;
                    var p=rot*new Vector3(Mathf.Sin(u)*radius,0,Mathf.Cos(u)*radius);
                    var q=rot*new Vector3(Mathf.Sin(v)*radius,0,Mathf.Cos(v)*radius);
                    Quad(color,a+p,a+q,b+q,b+p);
                }
            }
            public void Emit(Transform parent,Material mat,RainbowSummitWindSurveyArt owner)
            {
                var block=new MaterialPropertyBlock();
                for(int i=0;i<6;i++)
                {
                    if(verts[i].Count==0) continue;
                    var mesh=new Mesh { name="Folded instrument pigment "+i };
                    mesh.SetVertices(verts[i]);mesh.SetTriangles(tris[i],0);
                    mesh.RecalculateNormals();mesh.RecalculateBounds();
                    owner.Own(mesh);
                    var go=new GameObject(mesh.name);
                    go.transform.SetParent(parent,false);
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var r=go.AddComponent<MeshRenderer>();
                    r.sharedMaterial=mat;
                    r.shadowCastingMode=ShadowCastingMode.Off;
                    block.SetColor("_BaseColor",Pigments[i]);
                    block.SetColor("_Color",Pigments[i]);
                    r.SetPropertyBlock(block);
                }
            }
        }
    }

    public sealed class RainbowSummitWindSurveyArt : MonoBehaviour
    {
        private readonly List<Mesh> meshes = new List<Mesh>();
        private Transform rotor;
        private int instrument;
        private float speed;
        private bool measured;
        private Transform dial, lift, span;
        internal void Own(Mesh mesh) => meshes.Add(mesh);
        internal void Initialize(Transform moving,int index) { rotor=moving; instrument=index; }
        internal void InitializeIndicators(Transform dialRoot, Transform liftRoot, Transform spanRoot)
        {
            dial=dialRoot; lift=liftRoot; span=spanRoot;
            SetMeasured(false);
        }
        internal void SetMeasured(bool value)
        {
            measured=value;
            if(dial!=null) dial.gameObject.SetActive(value);
            if(!value)
            {
                if(lift!=null) lift.gameObject.SetActive(false);
                if(span!=null) span.gameObject.SetActive(false);
            }
        }
        internal void SetResult(bool isLift)
        {
            SetMeasured(true);
            if(lift!=null) lift.gameObject.SetActive(isLift);
            if(span!=null) span.gameObject.SetActive(!isLift);
        }
        private void Update()
        {
            if(instrument==1 && rotor!=null)
            {
                float bearing=42f+Mathf.Sin(Time.time*1.15f)*13f+Mathf.Sin(Time.time*.47f)*8f;
                var desired=Quaternion.Euler(0,bearing,0);
                rotor.localRotation=Quaternion.Slerp(rotor.localRotation,desired,1f-Mathf.Exp(-2.5f*Time.deltaTime));
                return;
            }
            float breeze=(instrument==0?110f:instrument==1?45f:72f)
                * (measured ? .65f : 1f) * (1f+.18f*Mathf.Sin(Time.time*1.7f+instrument));
            speed=Mathf.Lerp(speed,breeze,1f-Mathf.Exp(-3f*Time.deltaTime));
            if(rotor!=null) rotor.Rotate(0,speed*Time.deltaTime,0,Space.Self);
        }
        private void OnDestroy()
        {
            foreach(var mesh in meshes) if(mesh!=null) Destroy(mesh);
        }
    }
}
