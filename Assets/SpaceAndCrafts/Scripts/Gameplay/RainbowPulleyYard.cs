using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Choose a pulley ratio and use water to lift a heavy parcel.</summary>
    public sealed class RainbowPulleyYard : MonoBehaviour, IWaterReactiveCraft
    {
        public const string RewardId = "rainbow_pulley_yard";
        public const string Title = "Pulley Yard";
        public bool IsComplete { get; private set; }
        public bool IsReplaying { get; private set; }
        public int Ratio { get; private set; } = 1;
        public float RopeTravel { get; private set; }
        public float Lift => Mathf.Min(2f, RopeTravel / Ratio);
        public Vector3 TargetPosition => transform.position + Vector3.back * 2f;
        public string Instruction => IsComplete && !IsReplaying ? "Parcel delivered · Select to experiment again" :
            Ratio == 1 ? "Heavy parcel: select 2:1 to gain lifting force" :
            $"Spray the wheel · lift {Lift:F1}/2 m";
        private Transform parcel, wheel, rope;
        private TextMesh label;
        private float nextShot;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find(nameof(RainbowPulleyYard)) != null) return;
            var p = new Vector3(-690f, 0f, -155f);
            if (!Physics.Raycast(p + Vector3.up * 25f, Vector3.down, out var hit, 55f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore) || hit.normal.y < .72f) return;
            var root = new GameObject(nameof(RainbowPulleyYard));
            root.transform.SetParent(parent, true);
            root.transform.position = hit.point;
            root.AddComponent<RainbowPulleyYard>().Build();
        }

        private Transform Piece(Transform parent, PrimitiveType shape, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Collider>().enabled = false;
            var r = go.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null) r.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var props = new MaterialPropertyBlock();
            props.SetColor("_BaseColor", color); props.SetColor("_Color", color);
            r.SetPropertyBlock(props);
            return go.transform;
        }

        private void Build()
        {
            var wood = new Color(.55f,.32f,.16f);
            var gold = new Color(1f,.74f,.25f);
            var blue = new Color(.22f,.72f,.92f);
            Piece(transform, PrimitiveType.Cube, Vector3.up * .06f, new Vector3(5f,.12f,3f), wood);
            Piece(transform, PrimitiveType.Cube, new Vector3(1.8f,1.65f,0), new Vector3(.25f,3.3f,.3f), wood);
            Piece(transform, PrimitiveType.Cube, new Vector3(.3f,3.2f,0), new Vector3(3.3f,.23f,.3f), wood);
            wheel = new GameObject("Water wheel").transform;
            wheel.SetParent(transform, false); wheel.localPosition = new Vector3(-1.3f,1.3f,-.35f);
            for (int i = 0; i < 6; i++)
            {
                var spoke = new GameObject("Spoke").transform;
                spoke.SetParent(wheel, false);
                spoke.localRotation = Quaternion.Euler(0,0,i * 60f);
                Piece(spoke, PrimitiveType.Cube, Vector3.up * .45f, new Vector3(.12f,.9f,.12f), gold);
                Piece(spoke, PrimitiveType.Cube, Vector3.up * .85f, new Vector3(.38f,.22f,.28f), blue);
            }
            var inlet = new GameObject("Wheel water target");
            inlet.transform.SetParent(transform, false); inlet.transform.localPosition = new Vector3(-1.3f,1.3f,-.5f);
            inlet.AddComponent<SphereCollider>().radius = .68f;
            inlet.AddComponent<RainbowPulleyInlet>().Owner = this;
            parcel = Piece(transform, PrimitiveType.Cube, new Vector3(1f,.5f,0), new Vector3(.85f,.85f,.85f), gold);
            rope = Piece(transform, PrimitiveType.Cube, new Vector3(1f,2f,0), new Vector3(.06f,1f,.06f), wood);
            var dial = new GameObject("Pulley ratio selector");
            dial.transform.SetParent(transform, false); dial.transform.localPosition = new Vector3(.1f,.6f,-1.1f);
            dial.AddComponent<RainbowPulleySelector>().Owner = this;
            dial.AddComponent<SphereCollider>().radius = .5f;
            Piece(dial.transform, PrimitiveType.Sphere, Vector3.zero, Vector3.one * .55f, blue);
            var sign = new GameObject("Pulley instructions");
            sign.transform.SetParent(transform, false); sign.transform.localPosition = new Vector3(0,3.9f,0);
            label = sign.AddComponent<TextMesh>();
            label.fontSize = 40; label.characterSize = .025f; label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center; label.color = gold;
            sign.AddComponent<TrialLabelFacing>();
            IsComplete = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            if (IsComplete) { Ratio = 2; RopeTravel = 4f; }
            Refresh();
        }

        public void SelectRatio()
        {
            if (IsComplete && !IsReplaying)
            {
                IsReplaying = true;
                Ratio = 1;
                RopeTravel = 0f;
                Refresh();
                GameplayFeedback.Toast("Experiment again · Try 1:1, then select 2:1 to lift the parcel.");
                return;
            }
            Ratio = Ratio == 1 ? 2 : 1;
            if (Ratio == 1) RopeTravel = 0f;
            Refresh();
            GameplayFeedback.Toast(Ratio == 2 ? "2:1 · More force, twice the rope travel." : "1:1 · Faster travel, less lifting force.");
        }

        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
        {
            if ((IsComplete && !IsReplaying) || Time.time < nextShot) return false;
            nextShot = Time.time + .35f;
            if (Ratio == 1)
            {
                wheel.Rotate(0,0,12);
                GameplayFeedback.Toast("The load is too heavy. Switch to 2:1 for more force.");
                return true;
            }
            RopeTravel = Mathf.Min(4f, RopeTravel + .5f);
            wheel.Rotate(0,0,35);
            if (RopeTravel >= 4f)
            {
                bool firstDelivery = !IsComplete;
                IsComplete = true;
                IsReplaying = false;
                if (firstDelivery)
                {
                    ProgressSaveBridge.Ensure();
                    SecretWonderRegistry.Ensure().TryClaim(RewardId);
                }
                GameplayFeedback.Toast(firstDelivery ? "Parcel lifted! Two rope sections share the load."
                    : "Experiment complete! Two rope sections share the load.");
            }
            Refresh();
            return true;
        }

        private void Refresh()
        {
            if (parcel != null) parcel.localPosition = new Vector3(1f,.5f + Lift,0);
            if (rope != null)
            {
                float length = Mathf.Max(.1f, 2.7f - Lift);
                rope.localPosition = new Vector3(1f, .925f + Lift + length * .5f, 0);
                rope.localScale = new Vector3(.06f,length,.06f);
            }
            if (label != null) label.text = IsComplete && !IsReplaying ? Title + " · Complete\nSelect to experiment again" :
                Title + $" · {Ratio}:1\nSelect ratio · Spray wheel\nLift {Lift:F1}/2 m";
        }
    }

    public sealed class RainbowPulleySelector : Interactable
    {
        public RainbowPulleyYard Owner;
        public override string DisplayPrompt => Owner != null && Owner.IsComplete && !Owner.IsReplaying
            ? "Experiment again" : "Switch pulley ratio";
        protected override void HandleInteract(GameObject interactor) { if (Owner != null) Owner.SelectRatio(); }
    }

    public sealed class RainbowPulleyInlet : MonoBehaviour, IWaterReactiveCraft
    {
        public RainbowPulleyYard Owner;
        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
            => Owner != null && Owner.ReceiveWaterShot(impactPoint, shotDirection, staggerSeconds);
    }
}
