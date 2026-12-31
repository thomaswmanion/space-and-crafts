using SpaceAndCrafts.Rendering;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Cardboard balance beam and hinged crossing. Coordinates are local to the site.</summary>
    public sealed class RainbowCounterweightVisual : MonoBehaviour
    {
        private static readonly Color Wood = new(.43f,.24f,.12f);
        private static readonly Color Card = new(.73f,.48f,.24f);
        private static readonly Color Teal = new(.12f,.67f,.61f);
        private static readonly Color Gold = new(.98f,.67f,.19f);
        private static readonly Color Ink = new(.18f,.18f,.31f);
        private Material surface;
        private Transform beam, bridge, fiber, iron;
        private BoxCollider bridgeCollider;
        private float deckPitch;
        private Renderer lamp;
        private MaterialPropertyBlock properties;
        private readonly Dictionary<Color, List<CombineInstance>> staticParts = new();
        private readonly List<GameObject> staticObjects = new();
        private readonly List<Mesh> combinedMeshes = new();
        private bool collectingStatic;
        public bool HasWalkableDeck => bridgeCollider != null && bridgeCollider.enabled;

        public static RainbowCounterweightVisual Build(Transform parent)
        {
            var host = new GameObject("Counterweight crossing model");
            host.transform.SetParent(parent, false);
            var visual = host.AddComponent<RainbowCounterweightVisual>();
            visual.Construct();
            return visual;
        }

        private void Construct()
        {
            var template = RuntimeSurfaceMaterials.OpaqueTemplate;
            if (template != null) surface = new Material(template);
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader != null) surface = new Material(shader);
            }
            properties = new MaterialPropertyBlock();
            collectingStatic = true;
            // Wide footings, paired uprights and a visible axle.
            Piece(transform, PrimitiveType.Cube, new(0,.08f,0), new(3.8f,.16f,1.8f), Wood);
            for (int side = -1; side <= 1; side += 2)
            {
                Piece(transform, PrimitiveType.Cube, new(0,.78f,side*.48f), new(.24f,1.4f,.22f), Card);
                var brace = Piece(transform, PrimitiveType.Cube, new(side*.42f,.48f,0), new(.16f,1.05f,.20f), Wood);
                brace.localRotation = Quaternion.Euler(0,0,side*42);
            }
            var axle = Piece(transform, PrimitiveType.Cylinder, new(0,1.38f,0), new(.28f,.68f,.28f), Gold);
            axle.localRotation = Quaternion.Euler(90,0,0);
            beam = new GameObject("Balance beam").transform;
            beam.SetParent(transform,false);
            beam.localPosition = new(0,1.38f,0);
            Piece(beam, PrimitiveType.Cube, Vector3.zero, new(4.8f,.18f,.25f), Card);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side*2.05f;
                Piece(beam, PrimitiveType.Cube, new(x,-.29f,0), new(.11f,.55f,.11f), Wood);
                Piece(beam, PrimitiveType.Cylinder, new(x,-.53f,0), new(.92f,.10f,.92f), Ink);
                Piece(beam, PrimitiveType.Cylinder, new(x,-.42f,0), new(.78f,.035f,.78f), side < 0 ? Teal : Gold);
            }
            foreach (float x in new[] { -2.05f, -1.1f, 1.1f })
            {
                Piece(beam, PrimitiveType.Cylinder, new(x,.12f,0), new(.68f,.055f,.68f), Ink);
                Piece(beam, PrimitiveType.Cylinder, new(x,.18f,0), new(.57f,.025f,.57f), x < 0 ? Teal : Gold);
            }
            fiber = new GameObject("Fiber spool").transform;
            fiber.SetParent(beam,false);
            fiber.localPosition = new(-1.1f,.24f,0);
            Piece(fiber, PrimitiveType.Cylinder, Vector3.zero, new(.46f,.20f,.46f), Teal);
            Piece(fiber, PrimitiveType.Cylinder, new(0,.20f,0), new(.62f,.045f,.62f), Card);
            Piece(fiber, PrimitiveType.Cylinder, new(0,-.20f,0), new(.62f,.045f,.62f), Card);
            iron = new GameObject("Iron weight").transform;
            iron.SetParent(beam,false);
            iron.localPosition = new(1.1f,.20f,0);
            Piece(iron, PrimitiveType.Cube, Vector3.zero, new(.48f,.35f,.48f), Ink);
            Piece(iron, PrimitiveType.Cube, new(0,.20f,0), new(.22f,.08f,.22f), Gold);
            for(int side=-1;side<=1;side+=2)
            {
                Piece(transform, PrimitiveType.Cylinder, new(side*2.4f,.08f,0), new(.68f,.08f,.68f), Wood);
                Piece(transform, PrimitiveType.Cylinder, new(side*2.4f,.18f,0), new(.48f,.06f,.48f), side<0 ? Teal : Gold);
                Label(side < 0 ? "FIBER" : "IRON", new(side*2.4f,.75f,0), side < 0 ? Teal : Gold);
            }
            collectingStatic = false;
            CombineStatic();
            lamp = Piece(transform, PrimitiveType.Sphere, new(0,1.82f,-.48f), Vector3.one*.24f, Gold).GetComponent<Renderer>();
            bridge = new GameObject("Hinged deck").transform;
            bridge.SetParent(transform,false);
            bridge.localPosition = new(0,.18f,1f);
            // Raise the far end enough to clear the actual rolling terrain.
            // The same rotation carries the deck mesh and its walkable collider.
            float slope = 0f;
            for (int i = 1; i <= 16; i++)
            {
                float along = i * .4f;
                var point = transform.TransformPoint(new Vector3(0f, 0f, 1f + along));
                float ground = RainbowExpanseTerrain.HeightAt(point.x, point.z);
                float deckBottom = transform.TransformPoint(new Vector3(0f, .105f, 1f)).y;
                slope = Mathf.Max(slope, (ground + .03f - deckBottom) / along);
            }
            deckPitch = -Mathf.Atan(slope) * Mathf.Rad2Deg;
            for (int i=0;i<8;i++)
                Piece(bridge, PrimitiveType.Cube, new(0,0,(i+.5f)*.8f), new(2.4f,.15f,.77f), i%2==0 ? Card : Wood);
            for(int side=-1;side<=1;side+=2)
                Piece(bridge, PrimitiveType.Cube, new(side*1.08f,-.09f,3.2f), new(.13f,.16f,6.4f), Ink);
            bridgeCollider = bridge.gameObject.AddComponent<BoxCollider>();
            bridgeCollider.center = new(0,0,3.2f);
            bridgeCollider.size = new(2.4f,.15f,6.4f);
            UpdateState(0,false,false);
        }

        public void UpdateState(int leftPosition, bool rightLoaded, bool complete)
        {
            float torque = Mathf.Clamp((leftPosition == 0 ? 0f : leftPosition*.5f) - (rightLoaded ? 1f : 0f), -1f, 1f);
            if (beam != null) beam.localRotation = Quaternion.Euler(0,0,torque*22f);
            if (fiber != null)
            {
                fiber.gameObject.SetActive(leftPosition > 0);
                fiber.localPosition = new(leftPosition > 1 ? -2.05f : -1.1f,.24f,0);
            }
            if (iron != null) iron.gameObject.SetActive(rightLoaded);
            if (bridge != null) bridge.localRotation = Quaternion.Euler(complete ? deckPitch : -32f,0,0);
            if (bridgeCollider != null) bridgeCollider.enabled = complete;
            if (lamp != null)
            {
                properties.SetColor("_BaseColor",complete ? Teal : Gold);
                properties.SetColor("_Color",complete ? Teal : Gold);
                lamp.SetPropertyBlock(properties);
            }
        }

        private Transform Piece(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Color color)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.transform.SetParent(parent,false);
            obj.transform.localPosition=position;
            obj.transform.localScale=scale;
            var collider=obj.GetComponent<Collider>();
            if(collider!=null) { collider.enabled=false; Destroy(collider); }
            var renderer=obj.GetComponent<Renderer>();
            if(surface!=null) renderer.sharedMaterial=surface;
            properties.SetColor("_BaseColor",color);
            properties.SetColor("_Color",color);
            renderer.SetPropertyBlock(properties);
            if (collectingStatic && parent == transform)
            {
                if (!staticParts.TryGetValue(color, out var parts))
                    staticParts[color] = parts = new List<CombineInstance>();
                parts.Add(new CombineInstance { mesh = obj.GetComponent<MeshFilter>().sharedMesh,
                    transform = transform.worldToLocalMatrix * obj.transform.localToWorldMatrix });
                staticObjects.Add(obj);
            }
            return obj.transform;
        }

        private void CombineStatic()
        {
            foreach (var pair in staticParts)
            {
                var mesh = new Mesh { name = "Fixed counterweight fittings" };
                mesh.CombineMeshes(pair.Value.ToArray(), true, true);
                combinedMeshes.Add(mesh);
                var obj = new GameObject(mesh.name);
                obj.transform.SetParent(transform, false);
                obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = obj.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = surface;
                properties.SetColor("_BaseColor", pair.Key);
                properties.SetColor("_Color", pair.Key);
                renderer.SetPropertyBlock(properties);
            }
            foreach (var obj in staticObjects) { obj.SetActive(false); Destroy(obj); }
            staticObjects.Clear();
            staticParts.Clear();
        }

        private void Label(string title, Vector3 position, Color color)
        {
            var obj = new GameObject(title);
            obj.transform.SetParent(transform,false);
            obj.transform.localPosition = position;
            var text = obj.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.font = font;
            if (font != null) obj.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            text.text = title;
            text.fontSize = 42;
            text.characterSize = .045f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = color;
            obj.AddComponent<SailLabLabelFacing>();
        }

        private void OnDestroy()
        {
            foreach (var mesh in combinedMeshes) if (mesh != null) Destroy(mesh);
            if(surface!=null) Destroy(surface);
        }
    }
}
