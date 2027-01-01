using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Handmade pressure apparatus. The gameplay owner supplies pressure from 0 to 1.</summary>
    public sealed class RainbowPressureLabVisual : MonoBehaviour
    {
        private Transform wheel, needle;
        private float pressure, spin;
        private bool complete, venting;
        private int activeRoute, calibratedMask;
        private Transform outputWheel, piston, tankFill;
        private float outputSpin;
        private float ventUntil;
        private Transform[] droplets;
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

        public void SetRouting(int route, float normalizedPressure, bool complete, bool venting = false, int calibratedMask = 0)
        {
            SetPressure(normalizedPressure, complete);
            activeRoute = route;
            this.calibratedMask = calibratedMask;
            this.venting = venting;
            if (venting) ventUntil = Time.time + 1.2f;
            for (int i = 0; i < 3; i++)
            {
                bool selected = i == route || complete;
                var color = i == route && venting ? new Color(1f,.40f,.16f)
                    : (calibratedMask & (1 << i)) != 0 ? new Color(.38f,.90f,.55f)
                    : selected ? new Color(.18f,.84f,1f) : new Color(.48f,.34f,.19f);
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
            droplets = new Transform[12];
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
                for (int j = 0; j < 4; j++)
                {
                    var drop = Piece(transform, PrimitiveType.Sphere, Vector3.zero,
                        Vector3.one * .13f, new Color(.3f,.9f,1f));
                    droplets[i * 4 + j] = drop.transform;
                    drop.gameObject.SetActive(false);
                }
                handles[i] = Pivot("Channel handle " + (i+1), transform, new Vector3(x,.55f,.2f));
                Piece(handles[i], PrimitiveType.Cube, new Vector3(0,.2f,0), new Vector3(.09f,.4f,.09f), brass);
                Piece(handles[i], PrimitiveType.Sphere, new Vector3(0,.4f,0), Vector3.one*.2f, blue);
            }
            // Each channel operates a different visible mechanism.
            outputWheel = Pivot("Channel 1 output wheel", transform, new Vector3(-1.5f,.95f,1.05f));
            for (int i = 0; i < 6; i++)
            {
                var spoke = Pivot("Wheel vane", outputWheel, Vector3.zero);
                spoke.localRotation = Quaternion.Euler(0,0,i*60f);
                Piece(spoke, PrimitiveType.Cube, new Vector3(0,.22f,0), new Vector3(.07f,.44f,.07f), brass);
                Piece(spoke, PrimitiveType.Cube, new Vector3(0,.42f,0), new Vector3(.19f,.10f,.13f), blue);
            }
            Piece(outputWheel, PrimitiveType.Sphere, Vector3.zero, Vector3.one*.16f, wood);
            Piece(transform, PrimitiveType.Cylinder, new Vector3(0,.25f,1.05f), new Vector3(.45f,.20f,.45f), brass);
            piston = Pivot("Channel 2 lifting piston", transform, new Vector3(0,.45f,1.05f));
            Piece(piston, PrimitiveType.Cylinder, new Vector3(0,.30f,0), new Vector3(.13f,.30f,.13f), brass);
            Piece(piston, PrimitiveType.Cylinder, new Vector3(0,.60f,0), new Vector3(.42f,.08f,.42f), blue);
            Piece(transform, PrimitiveType.Cube, new Vector3(1.5f,.24f,1.05f), new Vector3(.65f,.18f,.55f), brass);
            Piece(transform, PrimitiveType.Cube, new Vector3(1.5f,.68f,1.24f), new Vector3(.58f,.78f,.10f), wood);
            tankFill = Pivot("Channel 3 reservoir water", transform, new Vector3(1.5f,.33f,1.02f));
            Piece(tankFill, PrimitiveType.Cube, new Vector3(0,.34f,0), new Vector3(.44f,.68f,.28f), blue);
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
            float Output(int channel) => (calibratedMask & (1 << channel)) != 0 ? 1f
                : activeRoute == channel && !venting ? pressure : 0f;
            outputSpin += Time.deltaTime * Output(0) * 180f;
            if (outputWheel != null) outputWheel.localRotation = Quaternion.Euler(0,0,-outputSpin);
            if (piston != null) piston.localPosition = new Vector3(0,.45f + .48f*Output(1),1.05f);
            if (tankFill != null)
            {
                float fill = Output(2);
                tankFill.localScale = new Vector3(1f, Mathf.Max(.001f, fill), 1f);
                if (tankFill.gameObject.activeSelf != (fill > 0f)) tankFill.gameObject.SetActive(fill > 0f);
            }
            if (droplets == null) return;
            for (int i = 0; i < droplets.Length; i++)
            {
                var drop = droplets[i];
                if (drop == null) continue;
                int route = i / 4;
                bool visible = route == activeRoute && (pressure > 0f || (venting && Time.time < ventUntil) || complete);
                if (drop.gameObject.activeSelf != visible) drop.gameObject.SetActive(visible);
                if (!visible) continue;
                float t = Mathf.Repeat(Time.time * (venting ? 1.8f : .85f) + (i % 4) * .25f, 1f);
                if (venting) t = 1f - t;
                float x = (route - 1) * 1.5f;
                var start = new Vector3(0f,.40f,-1.3f);
                var bend = new Vector3(x,.40f,-.65f);
                var end = new Vector3(x,.40f,.2f);
                drop.localPosition = t < .5f ? Vector3.Lerp(start, bend, t * 2f)
                    : Vector3.Lerp(bend, end, (t - .5f) * 2f);
            }
        }

        private void OnDestroy()
        {
            if (surface != null) Destroy(surface);
        }
    }
}
