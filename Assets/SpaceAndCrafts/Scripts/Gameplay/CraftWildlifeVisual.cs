using System.Collections.Generic;
using SpaceAndCrafts.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Hand-folded wildlife, with independent hinged appendages and a wetting response.</summary>
    public sealed class CraftWildlifeVisual : MonoBehaviour
    {
        private static readonly Dictionary<PrimitiveType, Mesh> Meshes = new();
        private static readonly Color Ink = new(.18f,.12f,.23f);
        private static readonly Color Gold = new(.94f,.65f,.24f);
        private readonly List<Transform> hinges = new();
        private readonly List<Quaternion> rest = new();
        private readonly List<float> signs = new();
        private float responseTime;
        private int kind;
        private float phase;

        public static CraftWildlifeVisual Create(Transform parent, int species)
        {
            var go = new GameObject("Handmade wildlife");
            go.transform.SetParent(parent, false);
            var visual = go.AddComponent<CraftWildlifeVisual>();
            visual.kind = Mathf.Abs(species % 3);
            visual.phase = parent != null ? parent.position.x * .31f : 0f;
            if (visual.kind == 0) visual.Glider();
            else if (visual.kind == 1) visual.Beetle();
            else visual.Moth();
            return visual;
        }

        public void Respond() => responseTime = 1f;

        private static Mesh MeshFor(PrimitiveType type)
        {
            if (Meshes.TryGetValue(type, out var mesh)) return mesh;
            var temporary = GameObject.CreatePrimitive(type);
            mesh = temporary.GetComponent<MeshFilter>().sharedMesh;
            temporary.SetActive(false);
            Destroy(temporary);
            Meshes[type] = mesh;
            return mesh;
        }

        private void Part(Transform parent, PrimitiveType shape, Vector3 pos, Vector3 size,
            Vector3 angles, Color color)
        {
            var part = new GameObject("Fold");
            part.transform.SetParent(parent, false);
            part.transform.localPosition = pos;
            part.transform.localRotation = Quaternion.Euler(angles);
            part.transform.localScale = size;
            part.AddComponent<MeshFilter>().sharedMesh = MeshFor(shape);
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var props = new MaterialPropertyBlock();
            props.SetColor("_BaseColor", color);
            props.SetColor("_Color", color);
            renderer.SetPropertyBlock(props);
        }

        private Transform Hinge(Vector3 position, float sign)
        {
            var joint = new GameObject("Hinge").transform;
            joint.SetParent(transform, false);
            joint.localPosition = position;
            hinges.Add(joint);
            rest.Add(joint.localRotation);
            signs.Add(sign);
            return joint;
        }

        private void Eyes(float y, float z, float spread)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Part(transform, PrimitiveType.Sphere, new(s*spread,y,z), Vector3.one*.15f,
                    Vector3.zero, Ink);
                Part(transform, PrimitiveType.Sphere, new(s*spread,y+.035f,z+.055f), Vector3.one*.045f,
                    Vector3.zero, Color.white);
            }
        }

        private void Glider()
        {
            var blue = new Color(.24f,.74f,.83f);
            Part(transform, PrimitiveType.Cube, new(0,0,0), new(.3f,.22f,1.25f), Vector3.zero, Gold);
            Eyes(.06f,.61f,.13f);
            for (int s = -1; s <= 1; s += 2)
            {
                var wing = Hinge(new(s*.1f,0,.05f), s);
                Part(wing, PrimitiveType.Cube, new(s*.48f,0,-.06f), new(1.1f,.055f,.8f),
                    new(0,s*23,s*13), blue);
                Part(wing, PrimitiveType.Cube, new(s*.4f,.04f,-.08f), new(.78f,.035f,.10f),
                    new(0,s*23,s*13), Color.white);
                Part(transform, PrimitiveType.Cube, new(s*.14f,.1f,-.58f), new(.32f,.05f,.4f),
                    new(0,s*20,s*35), blue);
            }
        }

        private void Beetle()
        {
            var red = new Color(.84f,.31f,.27f);
            Part(transform, PrimitiveType.Sphere, new(0,0,0), new(.73f,.53f,1.04f), Vector3.zero, Ink);
            Part(transform, PrimitiveType.Cylinder, new(0,.14f,-.12f), new(.52f,.29f,.52f),
                new(90,0,0), Gold);
            for (int s = -1; s <= 1; s += 2)
            {
                Part(transform, PrimitiveType.Cylinder, new(0,.14f,-.12f+s*.26f),
                    new(.74f,.055f,.74f), new(90,0,0), red);
                for (int n = 0; n < 3; n++)
                {
                    var leg = Hinge(new(s*.25f,-.1f,(n-1)*.32f), s*(n%2 == 0 ? 1 : -1));
                    Part(leg, PrimitiveType.Cube, new(s*.18f,-.12f,0), new(.42f,.10f,.11f),
                        new(0,0,-s*25), Gold);
                }
            }
            Eyes(.06f,.52f,.22f);
        }

        private void Moth()
        {
            var violet = new Color(.58f,.39f,.81f);
            Part(transform, PrimitiveType.Sphere, new(0,0,0), new(.4f,.4f,1.05f), Vector3.zero, Gold);
            Eyes(.04f,.51f,.13f);
            for (int s = -1; s <= 1; s += 2)
            {
                var wing = Hinge(new(s*.15f,.05f,0), s);
                Part(wing, PrimitiveType.Cube, new(s*.42f,0,.12f), new(.86f,.065f,.68f),
                    new(0,s*28,s*12), violet);
                Part(wing, PrimitiveType.Cube, new(s*.38f,0,-.4f), new(.65f,.06f,.45f),
                    new(0,-s*25,s*12), new(.91f,.60f,.3f));
                Part(wing, PrimitiveType.Sphere, new(s*.55f,.06f,.12f), new(.18f,.07f,.18f),
                    Vector3.zero, Color.white);
                Part(transform, PrimitiveType.Cube, new(s*.2f,.13f,.52f), new(.05f,.05f,.4f),
                    new(-25,s*25,0), Ink);
            }
        }

        private void LateUpdate()
        {
            responseTime = Mathf.MoveTowards(responseTime, 0f, Time.deltaTime * .38f);
            float wave = Time.time * (kind == 1 ? 7f : 4.5f) + phase;
            float amplitude = (kind == 1 ? 13f : 23f) + responseTime * 33f;
            for (int i = 0; i < hinges.Count; i++)
                hinges[i].localRotation = rest[i] * Quaternion.Euler(0,0,
                    Mathf.Sin(wave + (kind == 1 ? i*.7f : 0f)) * amplitude * signs[i]);
        }
    }
}
