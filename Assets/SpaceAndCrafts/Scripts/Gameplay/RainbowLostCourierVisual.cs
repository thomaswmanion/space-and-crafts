using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Articulated paper-and-tin courier. All pieces are visual only.</summary>
    public sealed class RainbowLostCourierVisual : MonoBehaviour
    {
        private Transform body, wheelL, wheelR, vane, flag, beacon, pointer, eyeL, eyeR;
        private Renderer beaconRenderer;
        private int state = -1;
        private Vector3 destination;
        private MaterialPropertyBlock block;
        private Vector3 lastPosition, eyeLScale, eyeRScale;
        private float modeBlend, wheelAngle, vaneAngle, stateChanged, previousYaw;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public static RainbowLostCourierVisual Attach(Transform parent)
        {
            var go = new GameObject("Courier artwork");
            go.transform.SetParent(parent, false);
            var visual = go.AddComponent<RainbowLostCourierVisual>();
            visual.Build();
            return visual;
        }

        private Transform Piece(Transform parent, PrimitiveType shape, string label,
            Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = label;
            var collider = go.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            if (SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate != null)
                renderer.sharedMaterial = SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate;
            var props = new MaterialPropertyBlock();
            props.SetColor("_BaseColor", color);
            props.SetColor("_Color", color);
            renderer.SetPropertyBlock(props);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        private Transform Joint(Transform parent, string name, Vector3 position)
        {
            var joint = new GameObject(name).transform;
            joint.SetParent(parent, false);
            joint.localPosition = position;
            return joint;
        }

        private void Build()
        {
            Color cork = new(.57f,.32f,.16f), paper = new(.98f,.72f,.26f);
            Color blue = new(.19f,.73f,.85f), dark = new(.15f,.19f,.29f);
            body = Joint(transform, "Suspended parcel body", Vector3.zero);
            Piece(body, PrimitiveType.Cube, "Cork parcel", new(0,.62f,0), new(.95f,.62f,1.18f), cork);
            Piece(body, PrimitiveType.Cube, "Folded lid", new(0,.96f,0), new(1.02f,.15f,1.24f), paper);
            Piece(body, PrimitiveType.Cube, "Parcel ribbon", new(0,.69f,0), new(.13f,.68f,1.25f), blue);
            Piece(body, PrimitiveType.Sphere, "Face panel", new(0,.72f,.59f), new(.74f,.38f,.17f), paper);
            eyeL = Piece(body, PrimitiveType.Sphere, "Left ink eye", new(-.19f,.75f,.68f), new(.12f,.16f,.08f), dark);
            eyeR = Piece(body, PrimitiveType.Sphere, "Right ink eye", new(.19f,.75f,.68f), new(.12f,.16f,.08f), dark);
            eyeLScale = eyeL.localScale;
            eyeRScale = eyeR.localScale;
            Piece(body, PrimitiveType.Sphere, "Nose button", new(0,.65f,.70f), new(.12f,.09f,.08f), blue);
            wheelL = Joint(transform, "Left axle", new(-.57f,.38f,0));
            wheelR = Joint(transform, "Right axle", new(.57f,.38f,0));
            foreach (var wheel in new[] {wheelL, wheelR})
            {
                var disk = Piece(wheel, PrimitiveType.Cylinder, "Spool", Vector3.zero, new(.59f,.09f,.59f), dark);
                disk.localRotation = Quaternion.Euler(0,0,90);
                var hub = Piece(wheel, PrimitiveType.Cylinder, "Button hub", Vector3.zero, new(.28f,.105f,.28f), paper);
                hub.localRotation = Quaternion.Euler(0,0,90);
            }
            var stem = Piece(body, PrimitiveType.Cylinder, "Vane stem", new(0,1.15f,0), new(.07f,.18f,.07f), dark);
            vane = Joint(body, "Vane hinge", new(0,1.34f,0));
            Piece(vane, PrimitiveType.Cube, "Vane blade", Vector3.zero, new(.95f,.06f,.15f), blue);
            Piece(vane, PrimitiveType.Cube, "Vane blade", Vector3.zero, new(.15f,.06f,.95f), paper);
            flag = Joint(body, "Signal mast", new(.4f,.93f,-.44f));
            Piece(flag, PrimitiveType.Cylinder, "Mast", Vector3.up*.25f, new(.04f,.25f,.04f), dark);
            Piece(flag, PrimitiveType.Cube, "Mail flag", new(.20f,.45f,0), new(.4f,.22f,.045f), blue);
            beacon = Piece(body, PrimitiveType.Sphere, "Repair socket", new(0,.65f,-.62f), new(.28f,.28f,.15f), blue);
            beaconRenderer = beacon.GetComponent<Renderer>();
            block = new MaterialPropertyBlock();
            pointer = Joint(transform, "Depot direction", new Vector3(0, 1.9f, 0));
            Piece(pointer, PrimitiveType.Cube, "Arrow shaft", new Vector3(0,0,-.10f),
                new Vector3(.10f,.10f,.48f), blue);
            var a = Piece(pointer, PrimitiveType.Cube, "Arrow wing", new Vector3(-.12f,0,.12f),
                new Vector3(.08f,.10f,.35f), paper);
            var b = Piece(pointer, PrimitiveType.Cube, "Arrow wing", new Vector3(.12f,0,.12f),
                new Vector3(.08f,.10f,.35f), paper);
            a.localRotation = Quaternion.Euler(0, 40, 0);
            b.localRotation = Quaternion.Euler(0, -40, 0);
            pointer.gameObject.SetActive(false);
            lastPosition = transform.position;
            previousYaw = transform.eulerAngles.y;
        }

        public void SetState(int stage, Vector3 destination)
        {
            this.destination = destination;
            if (state == stage) return;
            state = stage;
            stateChanged = Time.time;
            if (pointer != null) pointer.gameObject.SetActive(state == 2);
            if (beaconRenderer != null && block != null)
            {
                beaconRenderer.GetPropertyBlock(block);
                Color c = state == 0 ? new Color(.9f,.25f,.12f) : new Color(.24f,.9f,.83f);
                block.SetColor(BaseColor, c);
                block.SetColor(ColorId, c);
                beaconRenderer.SetPropertyBlock(block);
            }
        }

        private void Update()
        {
            if (body == null) return;
            float t = Time.time, dt = Time.deltaTime;
            Vector3 displacement = transform.position - lastPosition;
            float distance = Vector3.ProjectOnPlane(displacement, Vector3.up).magnitude;
            lastPosition = transform.position;
            // Ignore teleports when loading a saved encounter.
            float speed = dt > 0f && distance < 2f ? Mathf.Clamp01(distance / (dt * 3.2f)) : 0f;
            modeBlend = Mathf.MoveTowards(modeBlend, speed, dt * 5f);
            float yaw = transform.eulerAngles.y;
            float turn = Mathf.Clamp(Mathf.DeltaAngle(previousYaw, yaw), -15f, 15f);
            previousYaw = yaw;
            float settle = Mathf.Exp(-Mathf.Max(0f, t - stateChanged) * 4f);
            float bob = Mathf.Sin(t * 8f) * .035f * modeBlend;
            body.localPosition = Vector3.up * (state == 0 ? -.035f : bob);
            body.localRotation = Quaternion.Euler(modeBlend * Mathf.Sin(t * 8f) * 2f,
                0f, state == 0 ? -9f + Mathf.Sin(t * 2f) * 1.5f :
                Mathf.Sin(t * 3f) * 1.5f - turn * 1.4f + settle * 7f);
            if (state != 0)
            {
                vaneAngle = Mathf.Repeat(vaneAngle + (state == 1 ? 120f : state == 3 ? 260f : 180f + 240f * modeBlend) * dt, 360f);
                vane.localRotation = Quaternion.Euler(0f, vaneAngle, 0f);
            }
            if (state == 2 && distance < 2f)
                wheelAngle = Mathf.Repeat(wheelAngle + distance / .295f * Mathf.Rad2Deg, 360f);
            wheelL.localRotation = wheelR.localRotation = Quaternion.Euler(wheelAngle, 0f, 0f);
            float blink = Mathf.Clamp01(Mathf.Abs(Mathf.Repeat(t + 1.3f, 4.7f) - .12f) / .10f);
            float eyeHeight = Mathf.Lerp(.12f, 1f, blink);
            eyeL.localScale = new Vector3(eyeLScale.x, eyeLScale.y * eyeHeight, eyeLScale.z);
            eyeR.localScale = new Vector3(eyeRScale.x, eyeRScale.y * eyeHeight, eyeRScale.z);
            flag.localRotation = Quaternion.Euler(0,0,Mathf.Sin(t*4f)*(state == 0 ? 2f : state == 3 ? 28f : 9f));
            if (pointer != null && state == 2)
            {
                Vector3 direction = Vector3.ProjectOnPlane(destination - pointer.position, Vector3.up);
                if (direction.sqrMagnitude > .01f) pointer.rotation = Quaternion.LookRotation(direction);
            }
        }
    }
}
