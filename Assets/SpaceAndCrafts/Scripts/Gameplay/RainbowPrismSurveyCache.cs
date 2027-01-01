using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>A grounded reward revealed by the prism survey.</summary>
    public sealed class RainbowPrismSurveyCache : MonoBehaviour
    {
        public const string RewardId = "rainbow_prism_survey_cache";
        public bool IsCollected { get; private set; }
        private GameObject contents;
        private SplatMotor player;
        private float nextCheck;

        public static RainbowPrismSurveyCache Create(Transform parent)
        {
            var ground = RainbowMaterialWorkshop.Ground(-660f, 120f);
            if (!Physics.Raycast(ground + Vector3.up * 15f, Vector3.down, out var hit, 35f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) return null;
            var go = new GameObject("Prism survey cache");
            go.transform.SetParent(parent, true);
            go.transform.position = hit.point;
            var cache = go.AddComponent<RainbowPrismSurveyCache>();
            cache.Build();
            return cache;
        }

        private static void Piece(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Collider>().enabled = false;
            var r = go.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null) r.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var props = new MaterialPropertyBlock();
            props.SetColor("_BaseColor", color); props.SetColor("_Color", color);
            r.SetPropertyBlock(props);
        }

        private void Build()
        {
            var wood = new Color(.43f,.25f,.13f);
            var brass = new Color(.98f,.7f,.25f);
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .08f, new Vector3(2f,.08f,2f), wood);
            contents = new GameObject("Prism samples");
            contents.transform.SetParent(transform, false);
            Piece(contents.transform, PrimitiveType.Cube, Vector3.up * .35f, new Vector3(1.15f,.45f,.8f), wood);
            Piece(contents.transform, PrimitiveType.Cube, Vector3.up * .59f, new Vector3(1.2f,.12f,.85f), brass);
            for (int i = 0; i < 5; i++)
                Piece(contents.transform, PrimitiveType.Sphere, new Vector3((i-2)*.21f,.78f,0),
                    new Vector3(.18f,.3f,.22f), Color.HSVToRGB(i/5f,.7f,1f));
            IsCollected = SpaceAndCrafts.Core.PlayerProgressSave.ShouldRestoreSessionProgress
                && SpaceAndCrafts.Core.PlayerProgressSave.Current.claimedWonderIds.Contains(RewardId);
            contents.SetActive(!IsCollected);
        }

        private void Update()
        {
            if (IsCollected || Time.time < nextCheck) return;
            nextCheck = Time.time + .2f;
            if (player == null) player = FindAnyObjectByType<SplatMotor>();
            if (player == null || Vector3.Distance(player.transform.position, transform.position) > 2f) return;
            if (!SecretWonderRegistry.Ensure().TryClaim(RewardId)) return;
            IsCollected = true;
            contents.SetActive(false);
            GameplayFeedback.Toast("Prism samples collected! Survey cache discovered.");
        }
    }
}
