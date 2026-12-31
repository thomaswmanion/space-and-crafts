using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>A water-driven field dial. Aim at either side to turn the wheel.</summary>
    public sealed class RainbowWaterWheelLab : MonoBehaviour, IWaterReactiveCraft
    {
        public const string RewardId = "rainbow_water_wheel_lab";
        private static readonly int[] Targets = { 1, 3, 2 };
        private Transform wheel, crown;
        private TextMesh label;
        private int angle, stage;
        private float nextTurn;
        private float visualAngle;
        public int Stage => stage;
        public int Angle => angle;
        public int Target => stage < 3 ? Targets[stage] : -1;
        public Vector3 TargetPosition => transform.position;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowWaterWheelLab") != null) return;
            var go = new GameObject("RainbowWaterWheelLab");
            go.transform.SetParent(parent, true);
            go.transform.position = new Vector3(-700, RainbowExpanseTerrain.HeightAt(-700, 110), 110);
            go.AddComponent<RainbowWaterWheelLab>().Build();
        }

        private void Build()
        {
            bool complete = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            int saved = PlayerProgressSave.ShouldRestoreSessionProgress
                ? PlayerProgressSave.GetFieldQuestStage(RewardId) : 0;
            stage = complete ? 3 : Mathf.Clamp(saved, 0, 3);
            angle = PlayerProgressSave.ShouldRestoreSessionProgress ? PlayerProgressSave.GetFieldDialAngle(RewardId) : 0;
            visualAngle = -angle * 90;
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .1f, new Vector3(2.4f,.15f,2.4f), new Color(.42f,.27f,.16f));
            Piece(transform, PrimitiveType.Cube, Vector3.up * .9f, new Vector3(.36f,1.6f,.36f), new Color(.58f,.35f,.17f));
            wheel = new GameObject("Paddle wheel").transform;
            wheel.SetParent(transform, false);
            wheel.localPosition = Vector3.up * 1.7f;
            Piece(wheel, PrimitiveType.Sphere, Vector3.zero, Vector3.one * .4f, new Color(.95f,.67f,.22f));
            for (int i = 0; i < 4; i++)
            {
                var arm = new GameObject("Paddle").transform;
                arm.SetParent(wheel, false);
                arm.localRotation = Quaternion.Euler(0,0,i*90);
                Piece(arm, PrimitiveType.Cube, Vector3.up * .47f, new Vector3(.12f,.85f,.12f), new Color(.66f,.4f,.19f));
                Piece(arm, PrimitiveType.Cube, Vector3.up * .88f, new Vector3(.52f,.24f,.25f), Color.HSVToRGB(i / 4f,.62f,.92f));
                var number = new GameObject("Paddle number");
                number.transform.SetParent(arm, false);
                number.transform.localPosition = new Vector3(0, .83f, -.15f);
                number.transform.localRotation = Quaternion.Euler(0, 180, 0);
                var text = number.AddComponent<TextMesh>();
                text.text = (i + 1).ToString();
                text.fontSize = 48; text.characterSize = .018f;
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.color = Color.white;
            }
            // The stationary pointer indicates the numbered paddle at twelve o'clock.
            Piece(transform, PrimitiveType.Cube, new Vector3(0,2.78f,-.21f),
                new Vector3(.18f,.27f,.18f), new Color(1f,.88f,.30f));
            var hit = gameObject.AddComponent<SphereCollider>();
            hit.center = Vector3.up * 1.7f;
            hit.radius = 1.12f;
            crown = new GameObject("Completion pennant").transform;
            crown.SetParent(transform, false);
            crown.localPosition = Vector3.up * 3.2f;
            Piece(crown, PrimitiveType.Sphere, Vector3.zero, Vector3.one * .32f, Color.yellow);
            crown.gameObject.SetActive(stage == 3);
            var sign = new GameObject("Dial instructions");
            sign.transform.SetParent(transform, false);
            sign.transform.localPosition = Vector3.up * 3.05f;
            label = sign.AddComponent<TextMesh>();
            label.fontSize = 48;
            label.characterSize = .025f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = new Color(1f,.85f,.35f);
            sign.AddComponent<TrialLabelFacing>();
            Refresh();
        }

        private static void Piece(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Collider>().enabled = false;
            var renderer = go.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null)
                renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }

        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
        {
            if (stage >= 3 || Time.time < nextTurn) return false;
            float side = transform.InverseTransformPoint(impactPoint).x;
            if (Mathf.Abs(side) < .12f) return false;
            nextTurn = Time.time + .55f;
            angle = (angle + (side > 0 ? 1 : 3)) % 4;
            if (angle == Targets[stage]) stage++;
            PlayerProgressSave.RecordFieldDial(RewardId, stage, angle);
            if (stage == 3)
            {
                ProgressSaveBridge.Ensure();
                SecretWonderRegistry.Ensure().TryClaim(RewardId);
                crown.gameObject.SetActive(true);
                GameplayFeedback.Toast("Water dial calibrated! Water pressure turns the paddles.");
            }
            else GameplayFeedback.Toast("Wheel turned. Match the next dial number.");
            Refresh();
            return true;
        }

        private void Refresh()
        {
            if (label != null) label.text = stage >= 3 ? "Water wheel calibrated"
                : $"Water wheel {stage}/3\nSpray left or right · Top: {Targets[stage] + 1}";
        }

        private void Update()
        {
            if (wheel == null) return;
            float target = -angle * 90f;
            visualAngle = Mathf.MoveTowardsAngle(visualAngle, target, 300f * Time.deltaTime);
            wheel.localRotation = Quaternion.Euler(0, 0, visualAngle);
        }
    }
}
