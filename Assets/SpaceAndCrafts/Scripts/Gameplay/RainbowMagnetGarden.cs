using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Optional field sorting exercise. Pull or spray three iron pucks into their sockets.</summary>
    public sealed class RainbowMagnetGarden : MonoBehaviour
    {
        public const string RewardId = "rainbow_magnet_garden";
        public const int PuckCount = 3;
        public bool IsComplete { get; private set; }
        public const string Title = "Magnet Garden";
        public Vector3 TargetPosition => transform.position + Vector3.back * 3f;
        public string Instruction => IsComplete ? "Iron sorted" : "Place a Magnet Reel beside each socket, or push iron with water";
        private readonly RainbowMagneticPuck[] pucks = new RainbowMagneticPuck[PuckCount];
        private readonly Vector3[] sockets = new Vector3[PuckCount];
        private readonly bool[] seated = new bool[PuckCount];
        private readonly Renderer[] rings = new Renderer[PuckCount];
        private readonly RaycastHit[] groundHits = new RaycastHit[16];
        private readonly Vector2[] lastGroundXZ = new Vector2[PuckCount];
        public RainbowMagneticPuck Puck(int index) => pucks[index];
        public Vector3 SocketPosition(int index) => sockets[index];

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowMagnetGarden") != null) return;
            float x = -690f, z = 100f;
            var p = new Vector3(x, RainbowExpanseTerrain.HeightAt(x,z), z);
            if (!Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out var hit, 35f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) return;
            var root = new GameObject("RainbowMagnetGarden");
            root.transform.SetParent(parent, true);
            root.transform.position = hit.point;
            root.AddComponent<RainbowMagnetGarden>().Build();
        }

        private GameObject Piece(PrimitiveType type, Vector3 position, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(transform, true);
            go.transform.position = position;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate != null)
                r.sharedMaterial = SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate;
            Paint(r, color);
            return go;
        }

        private static void Paint(Renderer r, Color c)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", c);
            block.SetColor("_Color", c);
            r.SetPropertyBlock(block);
        }

        private Vector3 Ground(Vector3 offset)
        {
            var p = transform.position + offset;
            int count = Physics.RaycastNonAlloc(p + Vector3.up * 8f, Vector3.down, groundHits, 18f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = groundHits[i];
                if (hit.collider == null || hit.collider.GetComponentInParent<RainbowExpanseTerrain>() == null
                    || hit.distance >= nearest) continue;
                nearest = hit.distance;
                p.y = hit.point.y;
            }
            return p;
        }

        private void Build()
        {
            var gold = new Color(.95f,.68f,.24f);
            var iron = new Color(.31f,.40f,.49f);
            IsComplete = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            for (int i = 0; i < PuckCount; i++)
            {
                var socket = Ground(new Vector3((i-1)*3.2f,0,2f));
                sockets[i] = socket + Vector3.up * .25f;
                var basePart = Piece(PrimitiveType.Cylinder, socket + Vector3.up*.05f,
                    new Vector3(1.35f,.05f,1.35f), gold);
                basePart.GetComponent<Collider>().enabled = false;
                var ring = Piece(PrimitiveType.Cylinder, socket + Vector3.up*.115f,
                    new Vector3(.94f,.04f,.94f), iron);
                ring.GetComponent<Collider>().enabled = false;
                rings[i] = ring.GetComponent<Renderer>();
                var start = IsComplete ? sockets[i] : Ground(new Vector3((i-1)*3.2f,0, -1.1f));
                if (!IsComplete) start.y += .32f;
                var puck = Piece(PrimitiveType.Sphere, start, new Vector3(.68f,.38f,.68f), iron);
                pucks[i] = puck.AddComponent<RainbowMagneticPuck>();
                pucks[i].SetSocket(sockets[i]);
                lastGroundXZ[i] = new Vector2(start.x, start.z);
                if (IsComplete) { seated[i] = true; pucks[i].Dock(sockets[i]); Paint(rings[i], gold); }
            }
            var sign = new GameObject("Magnet garden instructions");
            sign.transform.SetParent(transform, false);
            sign.transform.localPosition = new Vector3(0,1.6f,4.3f);
            var text = sign.AddComponent<TextMesh>();
            text.text = "MAGNET GARDEN\nPull iron into the sockets\nOr push with water";
            text.fontSize = 44; text.characterSize = .021f;
            text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center; text.color = gold;
            sign.AddComponent<TrialLabelFacing>();
        }

        private void Update()
        {
            if (IsComplete) return;
            int count = 0;
            for (int i=0; i<PuckCount; i++)
            {
                if (!seated[i] && pucks[i] != null)
                {
                    var puck = pucks[i];
                    var position = puck.transform.position;
                    var delta = position - sockets[i];
                    delta.y = 0f;
                    if (delta.sqrMagnitude < .64f * .64f)
                    {
                        puck.Dock(sockets[i]);
                        seated[i] = true;
                        Paint(rings[i], new Color(.3f,.92f,.56f));
                    }
                    else
                    {
                        // Keep the puck on the land as it moves across slopes.
                        var local = position - transform.position;
                        if (local.sqrMagnitude > 225f)
                            position = transform.position + new Vector3((i-1)*3.2f, 0f, -1.1f);
                        var xz = new Vector2(position.x, position.z);
                        if ((xz - lastGroundXZ[i]).sqrMagnitude > .000001f)
                        {
                            var ground = Ground(new Vector3(position.x-transform.position.x, 0f,
                                position.z-transform.position.z));
                            position.y = ground.y + .32f;
                            puck.transform.position = position;
                            lastGroundXZ[i] = xz;
                        }
                    }
                }
                if (seated[i]) count++;
            }
            if (count != PuckCount) return;
            IsComplete = true;
            SecretWonderRegistry.Ensure().TryClaim(RewardId);
            GameplayFeedback.Toast("Magnet garden restored! The coil pulls iron toward it.");
        }
    }

}
