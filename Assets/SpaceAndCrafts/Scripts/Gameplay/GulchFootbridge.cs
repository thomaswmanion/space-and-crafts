using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>A broad, permanent west crossing beside the optional center launch.</summary>
    public sealed class GulchFootbridge : MonoBehaviour
    {
        public static void Create(Transform parent)
        {
            if (parent.Find("GulchFootbridge") != null) return;
            if (!Ground(-7f, 27f, out var start) || !Ground(-7f, 37f, out var end)
                || Mathf.Abs(end.y - start.y) > 3.2f) return;
            var go = new GameObject("GulchFootbridge");
            go.transform.SetParent(parent, true);
            go.AddComponent<GulchFootbridge>().Build(start, end);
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

        private void Build(Vector3 start, Vector3 end)
        {
            var forward = (end - start).normalized;
            var rotation = Quaternion.LookRotation(forward, Vector3.up);
            var up = rotation * Vector3.up;
            var right = rotation * Vector3.right;
            var length = Vector3.Distance(start, end);
            // One continuous collider supports the decorative planks and both approaches.
            Piece("Walkable deck", (start + end) * .5f - up * .14f,
                rotation, new Vector3(2.8f, .28f, length + .3f), new Color(.51f,.29f,.15f), true);
            var count = Mathf.CeilToInt(length / .65f);
            for (var i = 0; i < count; i++)
            {
                var p = Vector3.Lerp(start, end, (i + .5f) / count);
                Piece("Folded plank", p + up * .012f, rotation,
                    new Vector3(2.76f, .025f, length / count - .035f),
                    i % 3 == 0 ? new Color(.86f,.57f,.26f) : new Color(.68f,.39f,.19f), false);
            }
            for (var side = -1; side <= 1; side += 2)
            {
                for (var i = 0; i <= 4; i++)
                {
                    var p = Vector3.Lerp(start, end, i / 4f) + right * (side * 1.32f);
                    Piece("Rail post", p + up * .41f, rotation, new Vector3(.12f,.9f,.12f),
                        new Color(.49f,.26f,.13f), false);
                }
                Piece("Ribbon rail", (start + end) * .5f + right * (side * 1.32f) + up * .76f,
                    rotation, new Vector3(.10f,.12f,length), new Color(.25f,.77f,.68f), false);
            }
        }

        private GameObject Piece(string name, Vector3 position, Quaternion rotation, Vector3 size,
            Color color, bool solid)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(transform, true);
            obj.transform.SetPositionAndRotation(position, rotation);
            obj.transform.localScale = size;
            var col = obj.GetComponent<Collider>();
            if (!solid && col != null) { col.enabled = false; Destroy(col); }
            var renderer = obj.GetComponent<Renderer>();
            var template = SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate;
            if (template != null) renderer.sharedMaterial = template;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
            renderer.shadowCastingMode = ShadowCastingMode.On;
            return obj;
        }
    }
}
