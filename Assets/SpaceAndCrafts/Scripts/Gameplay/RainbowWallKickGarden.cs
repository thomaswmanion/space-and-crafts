using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Optional wall-kick practice on a low, recoverable meadow terrace.</summary>
    public sealed class RainbowWallKickGarden : MonoBehaviour
    {
        public const string RewardId = "rainbow_wall_kick_garden";
        public bool IsComplete { get; private set; }
        public Vector3 SitePosition => transform.position;
        public Vector3 WallContactPosition => transform.TransformPoint(new Vector3(1.625f, 1.5f, 0));
        public Vector3 RewardPosition => transform.TransformPoint(new Vector3(0f, 2.55f, 0));
        public Vector3 EntryPosition => transform.TransformPoint(new Vector3(0, 0, -4));
        private GameObject reward;
        private SplatMotor player;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowWallKickGarden") != null) return;
            var p = RainbowMaterialWorkshop.Ground(-585f, 115f);
            if (!Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out var hit, 35f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) return;
            var go = new GameObject("RainbowWallKickGarden");
            go.transform.SetParent(parent, true);
            go.transform.position = hit.point;
            go.AddComponent<RainbowWallKickGarden>().Build();
        }

        private GameObject Piece(string title, Vector3 p, Vector3 size, Color color, bool solid = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = title;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = p;
            go.transform.localScale = size;
            if (!solid) go.GetComponent<Collider>().enabled = false;
            var r = go.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null) r.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color); block.SetColor("_Color", color);
            r.SetPropertyBlock(block);
            return go;
        }

        private void Build()
        {
            var wood = new Color(.48f,.28f,.14f);
            var gold = new Color(.98f,.69f,.22f);
            var mint = new Color(.24f,.78f,.65f);
            Piece("Practice mat", new Vector3(0,.04f,0), new Vector3(5.8f,.08f,6.5f), wood);
            foreach (int side in new[] { -1, 1 })
            {
                var wall = Piece("Woven rebound wall", new Vector3(side*1.9f,1.9f,0),
                    new Vector3(.55f,3.8f,4.5f), mint, true);
                wall.AddComponent<SplatWallKickSurface>();
                var fade = wall.AddComponent<SpaceAndCrafts.Cameras.CameraOcclusionFadeTarget>();
                for (int i = 0; i < 4; i++)
                {
                    var stripe = Piece("Stitch stripe", new Vector3(side*1.60f,.55f+i*.85f,0),
                        new Vector3(.06f,.10f,4.3f), gold);
                    stripe.transform.SetParent(wall.transform, true);
                }
                var cap = Piece("Wall cap", new Vector3(side*1.9f,3.82f,0), new Vector3(.7f,.15f,4.65f), gold);
                cap.transform.SetParent(wall.transform, true);
                fade.Configure(wall.transform);
            }
            var sign = new GameObject("Wall kick instructions");
            sign.transform.SetParent(transform, false);
            sign.transform.localPosition = new Vector3(0,1.5f,-4);
            var text = sign.AddComponent<TextMesh>();
            text.text = "WALL-KICK GARDEN\nJump at a stripe, then jump back to the ribbon";
            text.fontSize = 48; text.characterSize = .022f;
            text.color = gold; text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center;
            sign.AddComponent<TrialLabelFacing>();
            Piece("Ribbon support", new Vector3(0,3.72f,0), new Vector3(3.3f,.07f,.07f), gold);
            Piece("Ribbon thread", new Vector3(0,3.12f,0), new Vector3(.045f,1.15f,.045f), gold);
            reward = Piece("Ribbon sample", new Vector3(0,2.55f,0), new Vector3(.5f,.5f,.5f), gold);
            reward.transform.localRotation = Quaternion.Euler(0,45,25);
            IsComplete = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            reward.SetActive(!IsComplete);
        }

        private void Update()
        {
            if (IsComplete || reward == null) return;
            reward.transform.Rotate(0, 65f * Time.deltaTime, 0, Space.World);
            if (player == null) player = FindAnyObjectByType<SplatMotor>();
            if (player == null) return;
            var surface = player.LastWallKickSurfaceForDiagnostics;
            if (surface == null || !surface.transform.IsChildOf(transform)
                || Time.time - player.LastWallKickTimeForDiagnostics > 1.5f
                || Vector3.Distance(player.transform.position + Vector3.up * .7f, RewardPosition) > 1.25f) return;
            if (!SecretWonderRegistry.Ensure().TryClaim(RewardId)) return;
            IsComplete = true;
            reward.SetActive(false);
            GameplayFeedback.Toast("Wall-kick garden complete! Ribbon sample collected.");
        }
    }
}
