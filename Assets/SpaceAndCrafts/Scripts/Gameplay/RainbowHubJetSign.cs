using SpaceAndCrafts.Rendering;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Small optional experiment guide beside the starter materials.</summary>
    public sealed class RainbowHubJetSign : MonoBehaviour
    {
        public static void Create(Transform parent)
        {
            var p = new Vector3(-88f, 0f, 11f);
            if (!Physics.Raycast(p + Vector3.up * 40f, Vector3.down, out var hit, 80f,
                SpaceAndCrafts.Player.SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) return;
            var root = new GameObject("Pressure experiment guide").transform;
            root.SetParent(parent, true);
            root.position = hit.point;
            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.transform.SetParent(root, false);
            post.transform.localPosition = Vector3.up * .65f;
            post.transform.localScale = new Vector3(.09f, .65f, .09f);
            post.GetComponent<Collider>().enabled = false;
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null)
                post.GetComponent<Renderer>().sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var label = new GameObject("Experiment instructions");
            label.transform.SetParent(root, false);
            label.transform.localPosition = Vector3.up * 1.65f;
            var text = label.AddComponent<TextMesh>();
            text.text = "PRESSURE LAB · OPTIONAL\nB / Y: Resin + Coil → Jet\nPlace, spray wheel, land in gold";
            text.fontSize = 48;
            text.characterSize = .035f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = new Color(1f, .85f, .4f);
            label.AddComponent<TrialLabelFacing>();
        }
    }
}
