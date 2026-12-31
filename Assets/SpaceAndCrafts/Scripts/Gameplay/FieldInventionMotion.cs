using SpaceAndCrafts.Crafting;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Distinct fabric and spring motion on deployed field inventions.</summary>
    public sealed class FieldInventionMotion : MonoBehaviour
    {
        private Transform moving;
        private Vector3 rest;
        private float pulse;
        private bool lift;
        private CraftPinwheelBoost booster;
        private SpaceAndCrafts.Player.SplatMotor player;
        private float nextLookup;

        public static void Attach(GameObject result, bool isLift)
        {
            var motion = result.AddComponent<FieldInventionMotion>();
            motion.lift = isLift;
            motion.booster = result.GetComponent<CraftPinwheelBoost>();
            motion.Build();
        }

        private void OnEnable()
        {
            if (booster != null) booster.Boosted += OnBoost;
        }
        private void OnDisable()
        {
            if (booster != null) booster.Boosted -= OnBoost;
        }
        private void OnBoost(SpaceAndCrafts.Player.SplatMotor motor)
        {
            pulse = 1f;
            // The broad cloth trades forward thrust for a higher, controlled lift.
            if (lift && motor != null)
                motor.ApplyCraftedLaunch(Vector3.up * 19.5f + transform.forward * 4.5f, .95f);
        }

        private void Build()
        {
            if (booster != null) booster.Boosted += OnBoost;
            moving = new GameObject(lift ? "Woven sail" : "Spring collar").transform;
            moving.SetParent(transform, false);
            moving.localPosition = lift ? Vector3.up * 1.35f : Vector3.up * .18f;
            rest = moving.localPosition;
            Color cloth = lift ? new Color(.27f,.79f,.76f) : new Color(.95f,.57f,.20f);
            if (lift)
            {
                for (int i = 0; i < 5; i++)
                {
                    var strip = Piece(PrimitiveType.Cube, new Vector3((i-2)*.22f, 0, 0),
                        new Vector3(.20f,.06f,1.05f), cloth);
                    strip.localRotation = Quaternion.Euler(0,0,(i-2)*3f);
                }
            }
            else
            {
                for (int i=0;i<8;i++)
                {
                    float angle = i*Mathf.PI/4;
                    Piece(PrimitiveType.Sphere, new Vector3(Mathf.Cos(angle)*.52f,0,Mathf.Sin(angle)*.52f),
                        Vector3.one*.14f, cloth);
                }
            }
        }

        private Transform Piece(PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(moving, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Collider>().enabled = false;
            var renderer = go.GetComponent<Renderer>();
            var template = SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate;
            if (template != null) renderer.sharedMaterial = template;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
            return go.transform;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!lift && other.GetComponentInParent<SpaceAndCrafts.Player.SplatMotor>() != null)
                pulse = 1f;
        }

        private void Update()
        {
            if (moving == null) return;
            pulse = Mathf.MoveTowards(pulse, 0, Time.deltaTime * 1.5f);
            if (lift)
            {
                moving.localPosition = rest + Vector3.up * (.06f * Mathf.Sin(Time.time*3f) + pulse*.22f);
                moving.localRotation = Quaternion.Euler(0,0,Mathf.Sin(Time.time*2f)*5f);
            }
            else
            {
                if (player == null && Time.time >= nextLookup)
                {
                    player = FindAnyObjectByType<SpaceAndCrafts.Player.SplatMotor>();
                    nextLookup = Time.time + 2f;
                }
                if (player != null)
                {
                    var delta = player.transform.position - transform.position;
                    if (Mathf.Abs(delta.y) < 1.2f && Vector3.ProjectOnPlane(delta, Vector3.up).sqrMagnitude < 3f)
                        pulse = 1f;
                }
                moving.localPosition = rest + Vector3.up * (Mathf.Sin(pulse*12f)*pulse*.10f);
            }
        }
    }
}
