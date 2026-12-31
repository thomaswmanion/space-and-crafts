using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>A low timber lookout beside the creek craft approach.</summary>
    public sealed class CraftCreekLookout : MonoBehaviour
    {
        public static void Create(Transform parent)
        {
            if (parent.Find("CraftCreekLookout") != null) return;
            if (!Ground(10f, 20.5f, out var start) || !Ground(10f, 24.5f, out var top)
                || !Ground(10f, 26.5f, out var end)) return;
            top.y = Mathf.Max(top.y, end.y) + 0.65f;
            if (Mathf.Abs(top.y - start.y) > 1.35f) return;
            // Check the footprint before placing solid geometry near existing props.
            for (var x = 8.7f; x <= 11.3f; x += 1.3f)
            for (var z = 20.7f; z <= 26.5f; z += 1.45f)
            {
                if (!Ground(x, z, out var ground) || ground.y > top.y + .1f) return;
                foreach (var col in Physics.OverlapSphere(ground + Vector3.up * .65f, .35f,
                    ~0, QueryTriggerInteraction.Ignore))
                    if (!(col is MeshCollider) && col.GetComponentInParent<Terrain>() == null) return;
            }
            var root = new GameObject("CraftCreekLookout");
            root.transform.SetParent(parent, true);
            root.AddComponent<CraftCreekLookout>().Build(start, top, end);
        }

        private static bool Ground(float x, float z, out Vector3 point)
        {
            if (Physics.Raycast(new Vector3(x, 12f, z), Vector3.down, out var hit, 28f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore) && hit.normal.y >= .7f)
            {
                point = hit.point;
                return true;
            }
            point = default;
            return false;
        }

        private void Build(Vector3 start, Vector3 top, Vector3 end)
        {
            var ramp = top - start;
            var rotation = Quaternion.LookRotation(ramp.normalized, Vector3.up);
            var up = rotation * Vector3.up;
            Piece((start + top) * .5f - up * .12f, rotation,
                new Vector3(2.6f, .24f, ramp.magnitude + .12f), true, new Color(.51f,.29f,.15f));
            Piece((top + end + Vector3.up * (top.y - end.y)) * .5f - Vector3.up * .12f,
                Quaternion.identity, new Vector3(2.6f,.24f,2.1f), true, new Color(.51f,.29f,.15f));
            for (var i = 0; i < 6; i++)
            {
                var p = Vector3.Lerp(start, top, (i + .5f) / 6f);
                Piece(p + up * .012f, rotation, new Vector3(2.55f,.025f,ramp.magnitude / 6f - .04f),
                    false, i % 2 == 0 ? new Color(.8f,.52f,.25f) : new Color(.68f,.39f,.19f));
            }
            for (var i = 0; i < 4; i++)
                Piece(top + Vector3.forward * ((i + .5f) * .5f) + Vector3.up * .012f,
                    Quaternion.identity, new Vector3(2.55f,.025f,.46f), false,
                    i % 2 == 0 ? new Color(.25f,.77f,.68f) : new Color(.8f,.52f,.25f));
            for (var side = -1; side <= 1; side += 2)
            {
                for (var i = 0; i < 2; i++)
                {
                    var p = top + new Vector3(side * 1.15f, 0f, .15f + i * .8f);
                    if (Ground(p.x, p.z, out var ground) && p.y > ground.y)
                        Piece((p + ground) * .5f, Quaternion.identity,
                            new Vector3(.14f, p.y - ground.y, .14f), false, new Color(.49f,.26f,.13f));
                    Piece(p + Vector3.up * .36f, Quaternion.identity, new Vector3(.12f,.8f,.12f),
                        false, new Color(.49f,.26f,.13f));
                }
                Piece(top + new Vector3(side * 1.15f,.7f,.55f), Quaternion.identity,
                    new Vector3(.1f,.12f,1.05f), false, new Color(.25f,.77f,.68f));
            }
        }

        private void Piece(Vector3 position, Quaternion rotation, Vector3 size, bool solid, Color color)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.transform.SetParent(transform, true);
            obj.transform.SetPositionAndRotation(position, rotation);
            obj.transform.localScale = size;
            var collider = obj.GetComponent<Collider>();
            if (!solid) { collider.enabled = false; Destroy(collider); }
            var renderer = obj.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null) renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }
    }
}
