using SpaceAndCrafts.Rendering;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Visual cues for the sample on the far bank. All geometry is non-interactive.</summary>
    public sealed class RainbowCreeksideSampleArt : MonoBehaviour
    {
        private GameObject parcel;

        private MaterialPropertyBlock block;

        public static RainbowCreeksideSampleArt Create(Transform parent, Vector3 exit, Vector3 sample)
        {
            var root = new GameObject("Creekside sample art");
            root.transform.SetParent(parent, true);
            var art = root.AddComponent<RainbowCreeksideSampleArt>();
            art.Build(exit, sample);
            return art;
        }

        private void Build(Vector3 exit, Vector3 sample)
        {
            block = new MaterialPropertyBlock();
            parcel = new GameObject("Woven seed parcel");
            parcel.transform.SetParent(transform, true);
            parcel.transform.position = sample;
            Piece(parcel.transform, PrimitiveType.Cylinder, Vector3.up * .09f,
                new Vector3(.8f,.09f,.8f), Quaternion.identity, new Color(.46f,.27f,.13f));
            Piece(parcel.transform, PrimitiveType.Cube, Vector3.up * .42f,
                new Vector3(.65f,.46f,.55f), Quaternion.Euler(0,20,0), new Color(.80f,.59f,.32f));
            Piece(parcel.transform, PrimitiveType.Cube, Vector3.up * .43f,
                new Vector3(.10f,.49f,.59f), Quaternion.Euler(0,20,0), new Color(.27f,.69f,.64f));
            Piece(parcel.transform, PrimitiveType.Sphere, Vector3.up * .81f,
                new Vector3(.23f,.37f,.23f), Quaternion.Euler(0,0,-18), new Color(.98f,.76f,.29f));

            for (int i = 1; i < 7; i++)
            {
                var p = Vector3.Lerp(exit, sample, i / 7f);
                if (!Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out var hit, 12f,
                        SpaceAndCrafts.Player.SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < .75f) continue;
                Piece(transform, PrimitiveType.Sphere, hit.point + Vector3.up * .035f,
                    new Vector3(.24f,.035f,.38f), Quaternion.LookRotation(
                        Vector3.ProjectOnPlane(sample - exit, Vector3.up).normalized, Vector3.up),
                    new Color(.81f,.70f,.43f));
            }
        }

        private void Piece(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale,
            Quaternion rotation, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            var collider = go.GetComponent<Collider>();
            if (collider != null) { collider.enabled = false; Destroy(collider); }
            var renderer = go.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null)
                renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            block.Clear();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }

        public void SetCollected(bool collected)
        {
            if (parcel != null) parcel.SetActive(!collected);
        }
    }
}
