using System.Collections.Generic;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Rendering;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>A reusable field dock for portable iron loads.</summary>
    public sealed class RainbowPortableIronSocket : MonoBehaviour, IWaterReactiveCraft
    {
        public const string Id = "rainbow_iron_socket";
        public bool IsPowered => docked != null && docked.Docked;
        public Vector3 DockPosition => transform.position + Vector3.up * .32f;
        private static readonly List<RainbowPortableIronSocket> Active = new();
        private readonly HashSet<RainbowMagneticPuck> assigned = new();
        private RainbowMagneticPuck docked;
        private readonly Collider[] hits = new Collider[24];
        private Renderer indicator;
        private Transform rotor;
        private float nextScan, releaseUntil;

        private void Awake()
        {
            var target = gameObject.AddComponent<SphereCollider>();
            target.isTrigger = true;
            target.center = Vector3.up * .16f;
            target.radius = .55f;
            var iron = new Color(.25f,.33f,.42f);
            var brass = new Color(.95f,.65f,.22f);
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .035f, new Vector3(1.4f,.035f,1.4f), iron);
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .08f, new Vector3(1.08f,.025f,1.08f), brass);
            indicator = Piece(transform, PrimitiveType.Cylinder, Vector3.up * .11f,
                new Vector3(.82f,.025f,.82f), iron).GetComponent<Renderer>();
            rotor = new GameObject("Socket contacts").transform;
            rotor.SetParent(transform, false);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                Piece(rotor, PrimitiveType.Cube, new Vector3(Mathf.Cos(a)*.58f,.14f,Mathf.Sin(a)*.58f),
                    new Vector3(.13f,.12f,.13f), brass);
            }
            Paint(false);
        }

        private void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        private void OnDisable()
        {
            Active.Remove(this);
            if (docked != null) docked.UndockFromRemovedSocket();
            docked = null;
            foreach (var puck in assigned)
                if (puck != null && !puck.Docked && puck.HasSocket && puck.Socket == DockPosition)
                    puck.ClearSocket();
            assigned.Clear();
        }

        private static RainbowPortableIronSocket Closest(Vector3 position)
        {
            RainbowPortableIronSocket best = null;
            float distance = 36f;
            foreach (var socket in Active)
            {
                if (socket == null || socket.IsPowered || Time.time < socket.releaseUntil) continue;
                float d = (socket.DockPosition - position).sqrMagnitude;
                if (d < distance) { distance = d; best = socket; }
            }
            return best;
        }

        private void Update()
        {
            if (IsPowered)
            {
                rotor.Rotate(0, 45f * Time.deltaTime, 0);
                return;
            }
            if (Time.time < nextScan || Time.time < releaseUntil) return;
            nextScan = Time.time + .15f;
            foreach (var puck in assigned)
                if (puck != null && !puck.Docked && puck.HasSocket && puck.Socket == DockPosition)
                    puck.ClearSocket();
            assigned.Clear();
            int count = Physics.OverlapSphereNonAlloc(DockPosition, 6f, hits, ~0, QueryTriggerInteraction.Collide);
            RainbowMagneticPuck nearest = null;
            float best = .55f * .55f;
            for (int i = 0; i < count; i++)
            {
                var puck = hits[i] != null ? hits[i].GetComponentInParent<RainbowMagneticPuck>() : null;
                if (puck == null || !puck.IsPortable || puck.Docked || Closest(puck.transform.position) != this) continue;
                puck.SetSocket(DockPosition);
                assigned.Add(puck);
                float d = (puck.transform.position - DockPosition).sqrMagnitude;
                if (d <= best) { nearest = puck; best = d; }
            }
            if (nearest == null) return;
            nearest.Dock(DockPosition);
            nearest.SetDockOwner(this);
            docked = nearest;
            foreach (var puck in assigned)
                if (puck != null && !puck.Docked && puck.HasSocket && puck.Socket == DockPosition)
                    puck.ClearSocket();
            assigned.Clear();
            Paint(true);
        }

        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
        {
            if (!IsPowered || Time.time < releaseUntil) return false;
            Vector3 direction = Vector3.ProjectOnPlane(shotDirection, Vector3.up).normalized;
            if (direction.sqrMagnitude < .1f) direction = transform.forward;
            if (!docked.Release(direction)) return false;
            docked = null;
            releaseUntil = Time.time + 1.5f;
            Paint(false);
            return true;
        }

        private void Paint(bool powered)
        {
            if (indicator == null) return;
            var block = new MaterialPropertyBlock();
            var color = powered ? new Color(.22f,.95f,.64f) : new Color(.24f,.34f,.43f);
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            indicator.SetPropertyBlock(block);
        }

        private static GameObject Piece(Transform root, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Collider>().enabled = false;
            var r = go.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null) r.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color); block.SetColor("_Color", color);
            r.SetPropertyBlock(block);
            return go;
        }
    }
}
