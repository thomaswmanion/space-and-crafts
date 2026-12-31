using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Handmade pressure apparatus. The gameplay owner supplies pressure from 0 to 1.</summary>
    public sealed class RainbowPressureLabVisual : MonoBehaviour
    {
        private Transform wheel, needle;
        private float pressure, spin;
        private bool complete;
        private MaterialPropertyBlock properties;
        private Material surface;
        private Renderer[,] channels;
        private Transform[] handles;

        public static RainbowPressureLabVisual Create(Transform parent)
        {
            var root = new GameObject("Pressure apparatus");
            root.transform.SetParent(parent, false);
            var visual = root.AddComponent<RainbowPressureLabVisual>();
            visual.Build();
            return visual;
        }

        public void SetPressure(float normalizedPressure, bool complete)
        {
            pressure = Mathf.Clamp01(normalizedPressure);
            this.complete = complete;
        }

        public void SetRouting(int route, float normalizedPressure, bool complete)
        {
            SetPressure(normalizedPressure, complete);
            for (int i = 0; i < 3; i++)
            {
                bool selected = i == route || complete;
                var color = selected ? new Color(.18f,.84f,1f) : new Color(.48f,.34f,.19f);
                for (int j = 0; j < 2; j++)
                {
                    var renderer = channels[i,j];
                    if (renderer == null) continue;
                    renderer.GetPropertyBlock(properties);
                    properties.SetColor("_BaseColor", color);
                    properties.SetColor("_Color", color);
                    renderer.SetPropertyBlock(properties);
                }
                if (handles[i] != null)
                    handles[i].localRotation = Quaternion.Euler(0f, 0f, selected ? 45f : 0f);
            }
        }

        private Transform Pivot(string name, Transform parent, Vector3 position)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = position;
            return pivot;
        }

        private Renderer Piece(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var piece = GameObject.CreatePrimitive(type);
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = pos;
            piece.transform.localScale = scale;
            var collider = piece.GetComponent<Collider>();
            if (collider != null) { collider.enabled = false; Destroy(collider); }
            var renderer = piece.GetComponent<Renderer>();
            if (surface != null) renderer.sharedMaterial = surface;
            properties.Clear();
            properties.SetColor("_BaseColor", color);
            properties.SetColor("_Color", color);
            renderer.SetPropertyBlock(properties);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        private void Build()
        {
            properties = new MaterialPropertyBlock();
            channels = new Renderer[3, 2];
            handles = new Transform[3];
            surface = SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.CreateOpaque("Pressure lab pigments", Color.white);
            var wood = new Color(.43f,.23f,.12f);
            var brass = new Color(.93f,.66f,.25f);
            var blue = new Color(.19f,.69f,.77f);
            var cream = new Color(.94f,.82f,.58f);
            Piece(transform, PrimitiveType.Cylinder, new Vector3(0,.08f,0), new Vector3(2.5f,.08f,2f), wood);
            // The front nozzle marks the water target used by the inlet collider.
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                Piece(transform, PrimitiveType.Sphere,
                    new Vector3(Mathf.Cos(a)*.44f, 1.1f + Mathf.Sin(a)*.44f, -1.3f),
                    Vector3.one*.12f, brass);
            }
            Piece(transform, PrimitiveType.Cube, new Vector3(0,.53f,0), new Vector3(1.8f,.18f,.82f), brass);
            Piece(transform, PrimitiveType.Cube, new Vector3(-.65f,.85f,.1f), new Vector3(.18f,.6f,.18f), wood);
            wheel = Pivot("Water wheel", transform, new Vector3(-.65f,1.2f,-.12f));
            for (int i = 0; i < 8; i++)
            {
                var spoke = Pivot("Paddle", wheel, Vector3.zero);
                spoke.localRotation = Quaternion.Euler(0,0,i*45f);
                Piece(spoke, PrimitiveType.Cube, new Vector3(0,.24f,0), new Vector3(.055f,.48f,.055f), brass);
                Piece(spoke, PrimitiveType.Cube, new Vector3(0,.46f,0), new Vector3(.27f,.12f,.19f), blue);
            }
            Piece(wheel, PrimitiveType.Sphere, Vector3.zero, Vector3.one*.17f, brass);
            Piece(transform, PrimitiveType.Cube, new Vector3(.38f,.88f,.12f), new Vector3(.65f,.55f,.44f), blue);
            var dial = Pivot("Pressure dial", transform, new Vector3(.38f,1.22f,-.15f));
            Piece(dial, PrimitiveType.Sphere, Vector3.zero, new Vector3(.55f,.55f,.12f), brass);
            Piece(dial, PrimitiveType.Sphere, new Vector3(0,0,-.065f), new Vector3(.45f,.45f,.06f), cream);
            needle = Pivot("Gauge needle", dial, new Vector3(0,0,-.105f));
            Piece(needle, PrimitiveType.Cube, new Vector3(0,.085f,0), new Vector3(.032f,.19f,.025f), wood);
            for (int i = 0; i < 5; i++)
            {
                float angle = (-120f+i*60f)*Mathf.Deg2Rad;
                Piece(dial, PrimitiveType.Sphere, new Vector3(Mathf.Sin(angle)*.17f, Mathf.Cos(angle)*.17f,-.10f),
                    Vector3.one*.035f, i == 4 ? blue : wood);
            }
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 1.5f;
                var start = new Vector3(0f,.32f,-1.3f);
                var bend = new Vector3(x,.32f,-.65f);
                var end = new Vector3(x,.32f,.2f);
                channels[i,0] = Pipe(start, bend, brass);
                channels[i,1] = Pipe(bend, end, brass);
                Piece(transform, PrimitiveType.Cylinder, new Vector3(x,.18f,.2f),
                    new Vector3(.42f,.15f,.42f), wood);
                handles[i] = Pivot("Channel handle " + (i+1), transform, new Vector3(x,.55f,.2f));
                Piece(handles[i], PrimitiveType.Cube, new Vector3(0,.2f,0), new Vector3(.09f,.4f,.09f), brass);
                Piece(handles[i], PrimitiveType.Sphere, new Vector3(0,.4f,0), Vector3.one*.2f, blue);
            }
        }

        private Renderer Pipe(Vector3 a, Vector3 b, Color color)
        {
            var delta = b - a;
            var renderer = Piece(transform, PrimitiveType.Cube, (a+b)*.5f,
                new Vector3(.14f,delta.magnitude+.04f,.14f), color);
            renderer.transform.localRotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
            return renderer;
        }

        private void Update()
        {
            spin += Time.deltaTime * (complete ? 18f : 12f + pressure * 250f);
            if (wheel != null) wheel.localRotation = Quaternion.Euler(0,0,-spin);
            if (needle != null) needle.localRotation = Quaternion.Euler(0,0,120f - pressure*240f);
        }

        private void OnDestroy()
        {
            if (surface != null) Destroy(surface);
        }
    }
}
