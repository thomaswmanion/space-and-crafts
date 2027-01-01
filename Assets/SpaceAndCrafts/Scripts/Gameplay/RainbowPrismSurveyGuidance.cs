using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Ground markers pointing from the survey dial toward its reward.</summary>
    public sealed class RainbowPrismSurveyGuidance : MonoBehaviour
    {
        private Material surface;

        public static void Create(Transform parent, Vector3 rewardPosition)
        {
            if (parent == null || parent.Find("Survey trail") != null) return;
            var go = new GameObject("Survey trail");
            go.transform.SetParent(parent, true);
            go.AddComponent<RainbowPrismSurveyGuidance>().Build(parent.position, rewardPosition);
        }

        private void Build(Vector3 start, Vector3 end)
        {
            surface = RuntimeSurfaceMaterials.CreateOpaque("Survey trail pigments", Color.white);
            if (surface == null) return;
            var direction = Vector3.ProjectOnPlane(end - start, Vector3.up);
            float distance = direction.magnitude;
            if (distance < 3f) return;
            direction.Normalize();
            var side = Vector3.Cross(Vector3.up, direction);
            int count = Mathf.Clamp(Mathf.CeilToInt(distance / 15f), 1, 12);
            for (int i = 1; i <= count; i++)
            {
                float t = i / (count + 1f);
                var pos = Vector3.Lerp(start, end, t) + side * 2f;
                var ray = new Vector3(pos.x, Mathf.Max(start.y, end.y) + 40f, pos.z);
                if (!Physics.Raycast(ray, Vector3.down, out var hit, 100f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                    || Vector3.Angle(hit.normal, Vector3.up) > 35f) continue;
                var marker = new GameObject("Survey direction");
                marker.transform.SetParent(transform, true);
                marker.transform.SetPositionAndRotation(hit.point + hit.normal * .07f,
                    Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, hit.normal), hit.normal));
                for (int j = -1; j <= 1; j += 2)
                {
                    var arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    arm.transform.SetParent(marker.transform, false);
                    arm.transform.localPosition = new Vector3(j * .26f, 0, 0);
                    arm.transform.localRotation = Quaternion.Euler(0, j * 42f, 0);
                    arm.transform.localScale = new Vector3(.17f, .07f, .90f);
                    arm.GetComponent<Collider>().enabled = false;
                    var r = arm.GetComponent<Renderer>();
                    r.sharedMaterial = surface;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    var tint = new MaterialPropertyBlock();
                    tint.SetColor("_BaseColor", new Color(.72f,.48f,.94f));
                    tint.SetColor("_Color", new Color(.72f,.48f,.94f));
                    r.SetPropertyBlock(tint);
                }
            }
        }

        private void OnDestroy()
        {
            if (surface != null) Destroy(surface);
        }
    }
}
