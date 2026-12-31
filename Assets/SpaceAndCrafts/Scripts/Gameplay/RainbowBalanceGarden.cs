using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>A water-weighted lever lifts a landing platform in the garden.</summary>
    public sealed class RainbowBalanceGarden : MonoBehaviour
    {
        public const string RewardId = "rainbow_balance_garden";
        public const string Title = "Balance Garden";
        public Vector3 TargetPosition => IsRaised
            ? jet != null ? LaunchPosition : RainbowMaterialWorkshop.Ground(-502f, 31f)
            : TargetPositionLeft;
        public string Instruction => IsComplete ? "Garden balanced" : IsRaised
            ? jet != null ? "Spray the Pressure Jet and land on the pad" : "Assemble the Pressure Jet at the field workshop"
            : "Fill the left bucket to lift the pad";
        public RainbowPressureJet Jet => jet;
        public float LeftFill { get; private set; }
        public float RightFill { get; private set; }
        public bool IsRaised => LeftFill - RightFill >= .9f;
        public bool IsComplete { get; private set; }
        public Vector3 TargetPositionLeft => beam != null ? beam.TransformPoint(new Vector3(-2.2f,.22f,0)) : transform.position;
        public Vector3 TargetPositionRight => beam != null ? beam.TransformPoint(new Vector3(2.2f,.22f,0)) : transform.position;
        public Vector3 LaunchPosition => transform.position + Vector3.back * 2f;
        public Vector3 LandingPosition => transform.position + Vector3.forward * 2.1f + Vector3.up * .28f;
        private Transform beam, pad, leftWater, rightWater;
        private Collider padCollider;
        private RainbowPressureJet jet;
        private SplatMotor motor;
        private float nextLeft, nextRight, nextJetCheck;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowBalanceGarden") != null) return;
            var p = new Vector3(-765f, 0f, 115f);
            p.y = RainbowExpanseTerrain.HeightAt(p.x, p.z);
            if (!Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out var hit, 35f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) return;
            var root = new GameObject("RainbowBalanceGarden");
            root.transform.SetParent(parent, true);
            root.transform.position = hit.point;
            var garden = root.AddComponent<RainbowBalanceGarden>();
            garden.Build();
        }

        private Transform Piece(Transform parent, PrimitiveType shape, Vector3 pos, Vector3 scale, Color color, bool solid = false)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Collider>().enabled = solid;
            var renderer = go.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null) renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var props = new MaterialPropertyBlock();
            props.SetColor("_BaseColor", color);
            props.SetColor("_Color", color);
            renderer.SetPropertyBlock(props);
            return go.transform;
        }

        private void Build()
        {
            var wood = new Color(.58f,.34f,.17f);
            var gold = new Color(1f,.72f,.24f);
            var water = new Color(.22f,.75f,.95f);
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .15f, new Vector3(.8f,.15f,.8f), wood);
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .65f, new Vector3(.23f,.5f,.23f), gold);
            beam = new GameObject("Counterweight beam").transform;
            beam.SetParent(transform, false); beam.localPosition = Vector3.up;
            Piece(beam, PrimitiveType.Cube, Vector3.zero, new Vector3(5f,.16f,.35f), wood);
            for (int side = -1; side <= 1; side += 2)
            {
                Piece(beam, PrimitiveType.Cylinder, new Vector3(side * 2.2f,.02f,0),
                    new Vector3(.76f,.18f,.76f), wood);
                Piece(beam, PrimitiveType.Cylinder, new Vector3(side * 2.2f,.17f,0),
                    new Vector3(.82f,.035f,.82f), gold);
            }
            leftWater = Piece(beam, PrimitiveType.Sphere, new Vector3(-2.2f,.22f,0), Vector3.one * .55f, water);
            rightWater = Piece(beam, PrimitiveType.Sphere, new Vector3(2.2f,.22f,0), Vector3.one * .55f, water);
            AddTarget(false);
            AddTarget(true);
            pad = Piece(transform, PrimitiveType.Cube, new Vector3(0,.08f,2.1f), new Vector3(2f,.16f,1.7f), gold, true);
            padCollider = pad.GetComponent<Collider>();
            var label = new GameObject("Balance instructions").transform;
            label.SetParent(transform, false); label.localPosition = new Vector3(-3.5f,1.8f,0);
            var text = label.gameObject.AddComponent<TextMesh>();
            text.text = "Fill left to lift\nRight lowers it\nJet onto the pad";
            text.fontSize = 44; text.characterSize = .025f;
            text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center;
            text.color = gold;
            label.gameObject.AddComponent<TrialLabelFacing>();
            IsComplete = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            if (IsComplete) LeftFill = 1f;
        }

        private void AddTarget(bool right)
        {
            var target = new GameObject(right ? "Lower bucket" : "Lift bucket");
            target.transform.SetParent(beam, false);
            target.transform.localPosition = new Vector3(right ? 2.2f : -2.2f,.22f,0);
            var collider = target.AddComponent<SphereCollider>();
            collider.isTrigger = true; collider.radius = .42f;
            var receiver = target.AddComponent<RainbowBalanceTarget>();
            receiver.Garden = this; receiver.Right = right;
        }

        public bool Fill(bool right)
        {
            if (IsComplete) return false;
            if (right)
            {
                if (Time.time < nextRight) return false;
                nextRight = Time.time + .65f;
                RightFill = Mathf.Min(1f, RightFill + .5f);
            }
            else
            {
                if (Time.time < nextLeft) return false;
                nextLeft = Time.time + .65f;
                LeftFill = Mathf.Min(1f, LeftFill + .5f);
                RightFill = Mathf.Max(0f, RightFill - .5f);
            }
            GameplayFeedback.Toast(right ? "Right weight lowers the pad." : "Left weight lifts the pad.");
            return true;
        }

        private void Update()
        {
            if (beam == null) return;
            float angle = (LeftFill - RightFill) * 9f;
            beam.localRotation = Quaternion.Lerp(beam.localRotation, Quaternion.Euler(0,0,angle), Time.deltaTime * 3f);
            leftWater.localScale = Vector3.one * (.32f + .3f * LeftFill);
            rightWater.localScale = Vector3.one * (.32f + .3f * RightFill);
            var pos = pad.localPosition;
            pos.y = Mathf.MoveTowards(pos.y, IsRaised ? .2f : .08f, Time.deltaTime * .4f);
            pad.localPosition = pos;
            if (Time.time >= nextJetCheck)
            {
                nextJetCheck = Time.time + .5f;
                var session = FindAnyObjectByType<LevelSession>();
                if (jet == null && session != null && session.HasInvention(RainbowFieldPairInventions.JetId))
                {
                    var go = new GameObject("Garden Pressure Jet");
                    go.SetActive(false);
                    go.transform.SetParent(transform, true);
                    go.transform.position = LaunchPosition;
                    go.AddComponent<RainbowPressureJet>();
                    go.SetActive(true);
                    jet = go.GetComponent<RainbowPressureJet>();
                }
                if (motor == null) motor = FindAnyObjectByType<SplatMotor>();
            }
            if (!IsRaised || IsComplete || motor == null || jet == null || !motor.IsGrounded
                || !motor.LastLandingFromCraftedLaunch || Time.time - motor.LastLandingTime > .35f
                || Time.time - jet.LastLaunchTimeForDiagnostics > 2.5f) return;
            var feet = motor.GetComponent<CharacterController>().bounds;
            var origin = feet.center; origin.y = feet.min.y + .2f;
            if (Physics.Raycast(origin, Vector3.down, out var hit, .5f, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider == padCollider)
            {
                IsComplete = true; LeftFill = 1f; RightFill = 0f;
                SecretWonderRegistry.Ensure().TryClaim(RewardId);
                GameplayFeedback.Toast("Balance garden complete! The heavier side moved the lever.");
            }
        }
    }

    public sealed class RainbowBalanceTarget : MonoBehaviour, IWaterReactiveCraft
    {
        public RainbowBalanceGarden Garden;
        public bool Right;
        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
            => Garden != null && Garden.Fill(Right);
    }
}
