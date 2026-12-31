using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Optional routes through the outer lands. Decorative geometry has no collision.</summary>
    public sealed class RainbowExpanseWayfinding : MonoBehaviour
    {
        private static readonly Vector2[] Hubs = {
            new Vector2(-65,31), new Vector2(-210,160), new Vector2(-420,-180),
            new Vector2(-620,230), new Vector2(-820,-160), new Vector2(-1020,160)
        };
        private static readonly int[,] Links = { {0,1}, {0,2}, {1,2}, {1,3}, {2,4}, {3,4}, {3,5}, {4,5} };
        public static int TrailCount => Links.GetLength(0);
        public static Vector2 TrailPoint(int index, float t)
        {
            var a = Hubs[Links[index,0]];
            var b = Hubs[Links[index,1]];
            var dir = (b-a).normalized;
            var side = new Vector2(-dir.y, dir.x);
            var control = (a+b)*.5f + side * (index%2 == 0 ? 22f : -22f);
            return Vector2.Lerp(Vector2.Lerp(a,control,t), Vector2.Lerp(control,b,t), t);
        }
        private static readonly Color[] Tints = {
            new Color(.98f,.70f,.25f), new Color(.28f,.85f,.71f), new Color(.69f,.52f,.96f)
        };
        private Material material;
        private readonly List<Mesh> meshes = new();
        private readonly List<Transform> labels = new();
        private readonly List<Vector3> signCenters = new();
        private Camera viewCamera;
        private static Vector2 sailStart, sailEnd;
        private static bool hasSailTrail;

        public static Vector2 SailTrailPoint(float t)
        {
            var d = (sailEnd - sailStart).normalized;
            var bend = (sailStart + sailEnd) * .5f + new Vector2(-d.y, d.x) * 4f;
            return Vector2.Lerp(Vector2.Lerp(sailStart, bend, t), Vector2.Lerp(bend, sailEnd, t), t);
        }

        public static bool NearSailTrail(Vector2 point, float radius)
        {
            if (!hasSailTrail) return false;
            var a = sailStart;
            for (int i = 1; i <= 12; i++)
            {
                var b = SailTrailPoint(i / 12f);
                var d = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(point - a, d) / Mathf.Max(.001f, d.sqrMagnitude));
                if ((point - a - d * t).sqrMagnitude < radius * radius) return true;
                a = b;
            }
            return false;
        }

        public static bool HasSailTrail => hasSailTrail;

        public static RainbowExpanseWayfinding Create(Transform parent)
        {
            var old = parent.Find("RainbowExpanseWayfinding");
            if (old != null) return old.GetComponent<RainbowExpanseWayfinding>();
            var go = new GameObject("RainbowExpanseWayfinding");
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var component = go.AddComponent<RainbowExpanseWayfinding>();
            component.Build();
            return component;
        }

        private void Build()
        {
            hasSailTrail = false;
            var shader = Resources.Load<Shader>("Rendering/RainbowExpanseGround");
            if (shader == null) return;
            material = new Material(shader) { name = "Outer land trail paint" };
            for (int i = 0; i < Links.GetLength(0); i++)
            {
                var a = Hubs[Links[i,0]];
                var b = Hubs[Links[i,1]];
                var dir = (b-a).normalized;
                var side = new Vector2(-dir.y, dir.x);
                // A gentle bend leaves room to wander on either side of the markers.
                var control = (a+b)*.5f + side * (i%2 == 0 ? 22f : -22f);
                int steps = Mathf.CeilToInt((b-a).magnitude / 12f);
                var batch = new Geometry();
                for (int j = 1; j < steps; j++)
                {
                    float t = j/(float)steps;
                    var p = TrailPoint(i, t);
                    var tangent = (Vector2.Lerp(control-a,b-control,t)).normalized;
                    var lateral = new Vector2(-tangent.y,tangent.x);
                    if (!Ground(p, out var hit)) continue;
                    var forward = new Vector3(tangent.x,0,tangent.y);
                    var right = new Vector3(lateral.x,0,lateral.y);
                    var center = hit + Vector3.up * .09f;
                    var col = Tints[i%Tints.Length];
                    // Paired short strokes point along the trail in both directions.
                    batch.Ribbon(center-forward*.34f-right*.27f, center+forward*.12f, .08f, col);
                    batch.Ribbon(center+forward*.12f, center-forward*.34f+right*.27f, .08f, col);
                    if (j%4 == 0)
                    {
                        var plant = p + lateral * (j%8 == 0 ? 4.5f : -4.5f);
                        if (Ground(plant, out var g))
                        {
                            for (int k=0;k<3;k++)
                            {
                                float angle = (k*2.094f + j*.37f);
                                var off = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)) * .48f;
                                var baseP = g+off;
                                if (!Ground(new Vector2(baseP.x,baseP.z),out baseP)) continue;
                                float h = .28f + .10f*((j+k)%3);
                                batch.Stem(baseP, h, Tints[(i+k)%Tints.Length]);
                            }
                        }
                    }
                }
                batch.Emit(transform, material, meshes, "Trail " + i);
            }
            BuildSailTrail();
            BuildCounterweightTrail();
            // Paired arrows at each junction point along every connected trail.
            // Keep the markings on the ground so intersections stay walkable.
            for (int hub = 0; hub < Hubs.Length; hub++)
            {
                var batch = new Geometry();
                for (int link = 0; link < TrailCount; link++)
                {
                    bool start = Links[link, 0] == hub;
                    if (!start && Links[link, 1] != hub) continue;
                    float t = start ? .045f : .955f;
                    var site = TrailPoint(link, t);
                    var ahead = TrailPoint(link, start ? t + .01f : t - .01f);
                    var dir = (ahead - site).normalized;
                    var side = new Vector2(-dir.y, dir.x);
                    var tip = site + dir * .9f;
                    var left = site - dir * .5f + side * .8f;
                    var right = site - dir * .5f - side * .8f;
                    if (!Ground(tip, out var tipHit) || !Ground(left, out var leftHit)
                        || !Ground(right, out var rightHit)) continue;
                    var lift = Vector3.up * .12f;
                    var color = Tints[link % Tints.Length];
                    batch.Ribbon(leftHit + lift, tipHit + lift, .22f, color);
                    batch.Ribbon(tipHit + lift, rightHit + lift, .22f, color);
                }
                batch.Emit(transform, material, meshes, "Junction arrows " + hub);
            }
            // Small signposts mark intersections. Every direction remains accessible.
            for (int i=0;i<Hubs.Length;i++)
            {
                var signSite = Hubs[i] + new Vector2(3f, 3f);
                if (!Ground(signSite, out var p)) continue;
                var batch = new Geometry();
                var wood = new Color(.43f,.25f,.13f);
                batch.Box(p + Vector3.up*.85f, new Vector3(.15f,1.7f,.15f), wood);
                batch.Box(p + Vector3.up*1.57f, new Vector3(2.3f,.48f,.16f), Tints[i%3]);
                batch.Emit(transform, material, meshes, "Junction " + i);
                var label = new GameObject("Region name");
                label.transform.SetParent(transform, false);
                var text = label.AddComponent<TextMesh>();
                text.text = RainbowExpanseLandmarks.RegionName(i);
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.characterSize = .045f;
                text.fontSize = 32;
                text.color = new Color(.12f,.075f,.04f);
                labels.Add(label.transform);
                signCenters.Add(p + Vector3.up*1.57f);
            }
        }

        private void BuildSailTrail()
        {
            var lab = FindAnyObjectByType<RainbowSailLab>();
            if (lab == null || lab.TargetTransform == null) return;
            var end = lab.TargetTransform.position;
            sailEnd = new Vector2(end.x, end.z);
            float best = float.PositiveInfinity;
            for (int link = 0; link < TrailCount; link++)
            for (int i = 0; i <= 128; i++)
            {
                var p = TrailPoint(link, i / 128f);
                float distance = (p - sailEnd).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                sailStart = p;
            }
            if (float.IsInfinity(best) || best < 1f) return;
            hasSailTrail = true;
            int steps = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(sailStart, sailEnd) / 5f));
            var batch = new Geometry();
            var teal = new Color(.22f,.75f,.65f);
            var gold = new Color(.96f,.65f,.22f);
            var wood = new Color(.43f,.25f,.13f);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                var p = SailTrailPoint(t);
                var d = (SailTrailPoint(Mathf.Min(1f, t + .01f))
                    - SailTrailPoint(Mathf.Max(0f, t - .01f))).normalized;
                var forward = new Vector3(d.x, 0f, d.y);
                var side = Vector3.Cross(Vector3.up, forward);
                if (!Ground(p, out var hit)) continue;
                hit += Vector3.up * .10f;
                batch.Ribbon(hit - forward * .42f - side * .32f, hit + forward * .20f, .13f, teal);
                batch.Ribbon(hit + forward * .20f, hit - forward * .42f + side * .32f, .13f, gold);
                if (i % 3 != 0) continue;
                var post = hit + side * 1.8f;
                if (!Ground(new Vector2(post.x, post.z), out post)) continue;
                batch.Box(post + Vector3.up * .55f, new Vector3(.13f,1.1f,.13f), wood);
                batch.Box(post + Vector3.up * 1.08f, new Vector3(.56f,.22f,.22f), teal);
                batch.Box(post + Vector3.up * 1.23f, new Vector3(.25f,.12f,.25f), gold);
            }
            batch.Emit(transform, material, meshes, "Sail Cart Lab trail");
        }

        private void BuildCounterweightTrail()
        {
            var end = RainbowCounterweightCrossing.Site + Vector2.down * 3f;
            var start = end;
            float best = float.PositiveInfinity;
            for (int link = 0; link < TrailCount; link++)
            for (int i = 0; i <= 128; i++)
            {
                var p = TrailPoint(link, i / 128f);
                float distance = (p - end).sqrMagnitude;
                if (distance >= best) continue;
                best = distance; start = p;
            }
            var direction = (end - start).normalized;
            var forward = new Vector3(direction.x, 0f, direction.y);
            var side = Vector3.Cross(Vector3.up, forward);
            var teal = new Color(.22f,.75f,.65f);
            var gold = new Color(.96f,.65f,.22f);
            var batch = new Geometry();
            int steps = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(start, end) / 3f));
            for (int i = 0; i <= steps; i++)
            {
                if (!Ground(Vector2.Lerp(start, end, i / (float)steps), out var p)) continue;
                p += Vector3.up * .1f;
                batch.Ribbon(p - forward*.45f - side*.35f, p + forward*.2f, .14f, teal);
                batch.Ribbon(p + forward*.2f, p - forward*.45f + side*.35f, .14f, gold);
            }
            batch.Emit(transform, material, meshes, "Counterweight Crossing trail");
        }

        private void LateUpdate()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            if (viewCamera == null) return;
            for (int i=0; i<labels.Count; i++)
            {
                var delta = viewCamera.transform.position - signCenters[i];
                var label = labels[i];
                // One label per sign, moved to the visible face. TextMesh's default
                // material is double-sided, so two labels would show through each other.
                bool readable = delta.sqrMagnitude < 25f*25f &&
                    Mathf.Abs(delta.z) > delta.magnitude*.28f;
                if (label.gameObject.activeSelf != readable) label.gameObject.SetActive(readable);
                float side = delta.z < 0f ? -1f : 1f;
                label.position = signCenters[i] + Vector3.forward*(side*.095f);
                label.rotation = Quaternion.Euler(0f, side < 0f ? 0f : 180f, 0f);
            }
        }

        private static bool Ground(Vector2 p, out Vector3 point)
        {
            point = default;
            if (!RainbowExpanseTerrain.Contains(p.x,p.y)) return false;
            if (!Physics.Raycast(new Vector3(p.x,80,p.y), Vector3.down, out var hit, 100f,
                    1 << 0, QueryTriggerInteraction.Ignore)) return false;
            if (hit.normal.y < .72f) return false;
            point = hit.point;
            return true;
        }

        private sealed class Geometry
        {
            private readonly List<Vector3> v = new();
            private readonly List<Color> c = new();
            private readonly List<int> tri = new();
            private void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color color)
            {
                int n=v.Count;
                v.Add(a); v.Add(b); v.Add(d); v.Add(e);
                for(int i=0;i<4;i++) c.Add(color);
                tri.Add(n); tri.Add(n+2); tri.Add(n+1);
                tri.Add(n); tri.Add(n+3); tri.Add(n+2);
            }
            public void Ribbon(Vector3 a, Vector3 b, float width, Color color)
            {
                var side = Vector3.Cross(Vector3.up, (b-a).normalized)*width*.5f;
                Quad(a-side,a+side,b+side,b-side,color);
            }
            public void Box(Vector3 p, Vector3 size, Color color)
            {
                var h=size*.5f;
                var a=p+new Vector3(-h.x,-h.y,-h.z); var b=p+new Vector3(h.x,-h.y,-h.z);
                var d=p+new Vector3(h.x,-h.y,h.z); var e=p+new Vector3(-h.x,-h.y,h.z);
                var u=Vector3.up*size.y;
                Quad(a,e,d,b,color); Quad(a+u,b+u,d+u,e+u,color);
                Quad(a,b,b+u,a+u,color); Quad(b,d,d+u,b+u,color);
                Quad(d,e,e+u,d+u,color); Quad(e,a,a+u,e+u,color);
            }
            public void Stem(Vector3 p,float h,Color color)
            {
                var top=p+Vector3.up*h;
                var stem=new Color(.26f,.53f,.23f);
                Box(p+Vector3.up*h*.5f,new Vector3(.045f,h,.045f),stem);
                Box(top,new Vector3(.21f,.16f,.21f),color);
            }
            public void Emit(Transform parent, Material mat,List<Mesh> meshes,string name)
            {
                if(v.Count==0) return;
                var mesh=new Mesh { name=name };
                if(v.Count>65535) mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(v); mesh.SetColors(c); mesh.SetTriangles(tri,0);
                mesh.RecalculateNormals(); mesh.RecalculateBounds(); meshes.Add(mesh);
                var go=new GameObject(name); go.transform.SetParent(parent,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>(); renderer.sharedMaterial=mat;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
        }
        private void OnDestroy()
        {
            hasSailTrail = false;
            foreach(var mesh in meshes) if(mesh!=null) Destroy(mesh);
            if(material!=null) Destroy(material);
        }
    }
}
