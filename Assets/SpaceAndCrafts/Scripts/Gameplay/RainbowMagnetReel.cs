using UnityEngine;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;

namespace SpaceAndCrafts.Gameplay
{
    public sealed class RainbowMagneticPuck : MonoBehaviour, IWaterReactiveCraft
    {
        public const string PortableId = "rainbow_iron_puck";
        private PortableCraftRecord portableRecord;
        private float saveAt;
        private bool dirty;

        public void BindPortableRecord(PortableCraftRecord record) => portableRecord = record;

        private void Update()
        {
            if (dirty && Time.unscaledTime >= saveAt) FlushPosition();
        }

        private void OnDisable() => FlushPosition();

        private void FlushPosition()
        {
            if (!dirty || portableRecord == null) return;
            if (PlayerProgressSave.UpdatePortablePuckPosition(portableRecord, transform.position))
                dirty = false;
            else saveAt = Time.unscaledTime + 2f;
        }

        private RainbowPortableIronSocket socketOwner;
        public void SetDockOwner(RainbowPortableIronSocket owner) { if (IsPortable) socketOwner = owner; }
        public void UndockFromRemovedSocket()
        {
            if (!IsPortable) return;
            socketOwner = null;
            Docked = false;
            ClearSocket();
        }
        public bool IsPortable => portableRecord != null;
        public bool Docked { get; private set; }
        public Vector3 Socket { get; private set; }
        public bool HasSocket { get; private set; }
        private readonly RaycastHit[] movementHits = new RaycastHit[16];
        private readonly RaycastHit[] groundHits = new RaycastHit[16];
        public string MovementStopForDiagnostics { get; private set; } = "none";
        public void SetSocket(Vector3 socket) { Socket = socket; HasSocket = true; }
        public void ClearSocket() { if (IsPortable && !Docked) { HasSocket = false; Socket = default; } }

        public void Attract(Vector3 target, float dt)
        {
            if (Docked) return;
            Vector3 delta = target - transform.position;
            delta.y = 0f;
            MoveAlongGround(Vector3.ClampMagnitude(delta, 3f * dt));
        }

        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
        {
            if (Docked)
                return IsPortable && socketOwner != null
                    && socketOwner.ReceiveWaterShot(impactPoint, shotDirection, staggerSeconds);
            Vector3 direction = Vector3.ProjectOnPlane(shotDirection, Vector3.up).normalized;
            MoveAlongGround(direction * .8f);
            return true;
        }

        // Magnetic and water forces obey the same local terrain. Small steps
        // prevent a puck from crossing a ledge or passing through a wall.
        private void MoveAlongGround(Vector3 displacement)
        {
            MovementStopForDiagnostics = "none";
            float length = displacement.magnitude;
            if (length < .0001f) return;
            int steps = Mathf.CeilToInt(length / .16f);
            Vector3 step = displacement / steps;
            for (int i = 0; i < steps; i++)
            {
                Vector3 candidate = transform.position + step;
                int groundCount = Physics.RaycastNonAlloc(candidate + Vector3.up * .45f,
                    Vector3.down, groundHits, 1.1f, SplatMotor.DefaultWalkableGroundMask,
                    QueryTriggerInteraction.Ignore);
                RaycastHit ground = default;
                float nearest = float.PositiveInfinity;
                bool foundTerrain = false;
                for (int h = 0; h < groundCount; h++)
                {
                    var hit = groundHits[h];
                    if (hit.collider == null || hit.collider.transform == transform
                        || hit.collider.transform.IsChildOf(transform) || hit.normal.y < .65f
                        || hit.collider.GetComponentInParent<SplatMotor>() != null) continue;
                    bool terrain = hit.collider.GetComponentInParent<RainbowExpanseTerrain>() != null;
                    if ((foundTerrain && !terrain) || (foundTerrain == terrain && hit.distance >= nearest)) continue;
                    ground = hit;
                    nearest = hit.distance;
                    foundTerrain = terrain;
                }
                if (ground.collider == null) { MovementStopForDiagnostics = "no ground"; break; }
                if (Mathf.Abs(ground.point.y + .32f - transform.position.y) > .4f)
                { MovementStopForDiagnostics = "height: " + ground.collider.name; break; }
                Vector3 raised = transform.position + Vector3.up * .24f;
                int count = Physics.RaycastNonAlloc(raised, step.normalized, movementHits,
                    step.magnitude + .12f, ~0, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                for (int h = 0; h < count; h++)
                {
                    var hit = movementHits[h];
                    if (hit.collider == null || hit.collider.transform.IsChildOf(transform)
                        || hit.collider.transform == transform || hit.normal.y >= .65f
                        || hit.collider.GetComponentInParent<SplatMotor>() != null
                        || hit.collider.GetComponentInParent<RainbowMagnetReel>() != null) continue;
                    blocked = true;
                    MovementStopForDiagnostics = "blocked: " + hit.collider.name;
                    break;
                }
                if (blocked) break;
                transform.position = ground.point + Vector3.up * .32f;
                if (portableRecord != null)
                {
                    dirty = true;
                    saveAt = Time.unscaledTime + .6f;
                }
            }
        }

        public void Dock(Vector3 target)
        {
            if (Docked) return;
            Docked = true;
            transform.position = target;
            if (IsPortable)
            {
                dirty = true;
                FlushPosition();
            }
        }

        // Release only when the complete path clears the socket. Partial moves
        // are rolled back so a blocked puck cannot immediately latch again.
        public bool Release(Vector3 direction)
        {
            if (!IsPortable || !Docked) return false;
            direction = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
            if (direction.sqrMagnitude < .5f) return false;
            Vector3 start = transform.position;
            bool wasDirty = dirty;
            float previousSaveAt = saveAt;
            MoveAlongGround(direction * 1.25f);
            if (Vector3.ProjectOnPlane(transform.position - start, Vector3.up).magnitude < .9f)
            {
                transform.position = start;
                dirty = wasDirty;
                saveAt = previousSaveAt;
                return false;
            }
            Docked = false;
            HasSocket = false;
            socketOwner = null;
            dirty = true;
            FlushPosition();
            return true;
        }
    }

    public sealed class RainbowMagnetReel : MonoBehaviour
    {
        public const string Id = "rainbow_magnet_reel";
        private static readonly System.Collections.Generic.List<RainbowMagnetReel> ActiveReels = new();
        private void OnEnable() { if (!ActiveReels.Contains(this)) ActiveReels.Add(this); }
        private void OnDisable() => ActiveReels.Remove(this);

        // A load follows its nearest eligible reel. Two overlapping fields
        // should never move the same load in opposite directions.
        private bool IsNearestReel(RainbowMagneticPuck puck)
        {
            float ownDistance = (puck.transform.position - transform.position).sqrMagnitude;
            foreach (var reel in ActiveReels)
            {
                if (reel == null || reel == this) continue;
                if (puck.HasSocket)
                {
                    Vector3 socketOffset = puck.Socket - reel.transform.position;
                    socketOffset.y = 0f;
                    if (socketOffset.sqrMagnitude > 4f) continue;
                }
                float distance = (puck.transform.position - reel.transform.position).sqrMagnitude;
                if (distance > 49f) continue;
                if (distance < ownDistance - .0001f
                    || (Mathf.Abs(distance - ownDistance) <= .0001f && ActiveReels.IndexOf(reel) < ActiveReels.IndexOf(this)))
                    return false;
            }
            return true;
        }
        private readonly System.Collections.Generic.HashSet<RainbowMagneticPuck> seen = new();
        private readonly Collider[] hits = new Collider[32];
        private Transform coil;
        private Transform field;
        private Transform stream;
        private readonly Transform[] sparks = new Transform[5];
        private float nextScan;
        private bool pulling;

        private void Awake()
        {
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .12f,
                new Vector3(1.25f,.12f,1.25f), new Color(.42f,.24f,.13f));
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .65f,
                new Vector3(.22f,.55f,.22f), new Color(.95f,.65f,.22f));
            coil = new GameObject("Magnet winding").transform;
            coil.SetParent(transform, false);
            coil.localPosition = Vector3.up * 1.25f;
            for (int i=0;i<6;i++)
            {
                float a=i*Mathf.PI/3f;
                Piece(coil, PrimitiveType.Cube, new Vector3(Mathf.Cos(a)*.38f,0,Mathf.Sin(a)*.38f),
                    new Vector3(.18f,.5f,.18f), new Color(.84f,.43f,.19f));
            }
            field = new GameObject("Magnetic field").transform;
            field.SetParent(transform, false);
            field.localPosition = Vector3.up * .15f;
            stream = new GameObject("Magnetic attraction stream").transform;
            stream.SetParent(transform, false);
            for (int i = 0; i < sparks.Length; i++)
            {
                var spark = new GameObject("Field pulse").transform;
                spark.SetParent(stream, false);
                Piece(spark, PrimitiveType.Sphere, Vector3.zero, Vector3.one * .13f,
                    new Color(.35f,.92f,1f));
                sparks[i] = spark;
            }
            stream.gameObject.SetActive(false);
            for (int i=0;i<12;i++)
            {
                float a=i*Mathf.PI/6f;
                Piece(field, PrimitiveType.Sphere, new Vector3(Mathf.Cos(a)*1.1f,0,Mathf.Sin(a)*1.1f),
                    Vector3.one*.09f, new Color(.25f,.81f,.95f));
            }
        }

        private void Update()
        {
            if (Time.time >= nextScan)
            {
                nextScan = Time.time + .15f;
                seen.Clear();
                int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up*.4f,
                    7f, hits, ~0, QueryTriggerInteraction.Collide);
                for (int i=0;i<count;i++)
                {
                    var puck = hits[i] != null ? hits[i].GetComponentInParent<RainbowMagneticPuck>() : null;
                    if (puck != null && !puck.Docked) seen.Add(puck);
                }
            }
            pulling = false;
            RainbowMagneticPuck nearest = null;
            float nearestDistance = float.PositiveInfinity;
            foreach (var puck in seen)
            {
                if (puck == null || puck.Docked || !IsNearestReel(puck)) continue;
                // Socketed pucks respond only to a reel placed beside their own socket.
                Vector3 offset = puck.Socket - transform.position;
                offset.y = 0f;
                if (puck.HasSocket && offset.sqrMagnitude > 4f) continue;
                Vector3 target = puck.HasSocket ? puck.Socket : transform.position;
                Vector3 travel = target - puck.transform.position;
                travel.y = 0f;
                if (travel.sqrMagnitude < .04f) continue;
                pulling = true;
                puck.Attract(target, Time.deltaTime);
                float distance = (puck.transform.position - transform.position).sqrMagnitude;
                if (distance < nearestDistance) { nearestDistance = distance; nearest = puck; }
            }
            if (stream != null)
            {
                stream.gameObject.SetActive(nearest != null);
                if (nearest != null)
                {
                    Vector3 from = transform.InverseTransformPoint(nearest.transform.position) + Vector3.up * .3f;
                    Vector3 to = Vector3.up * 1.25f;
                    for (int i=0;i<sparks.Length;i++)
                    {
                        float t = Mathf.Repeat(Time.time * 1.8f + i / (float)sparks.Length, 1f);
                        sparks[i].localPosition = Vector3.Lerp(from, to, t)
                            + Vector3.up * (Mathf.Sin(t * Mathf.PI) * .4f);
                    }
                }
            }
            if (coil != null) coil.Rotate(0, (pulling ? 150f : 35f)*Time.deltaTime, 0);
            if (field != null) field.localScale = Vector3.one * (1f + (pulling ? .15f : .04f)*Mathf.Sin(Time.time*5f));
        }

        private static void Piece(Transform root, PrimitiveType shape, Vector3 position, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.transform.SetParent(root, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<Collider>().enabled = false;
            var renderer = go.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null) renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor",color); block.SetColor("_Color",color);
            renderer.SetPropertyBlock(block);
        }
    }
}
