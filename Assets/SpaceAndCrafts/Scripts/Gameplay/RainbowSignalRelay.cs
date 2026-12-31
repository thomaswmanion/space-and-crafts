using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Two ways to power a field signal. The chosen mechanism stays on display.</summary>
    public sealed class RainbowSignalRelay : MonoBehaviour
    {
        public const string RewardId = "rainbow_signal_relay";
        public const string Title = "Signal Meadow";
        public int Choice { get; private set; }
        public bool IsComplete { get; private set; }
        public Vector3 TargetPosition => transform.position + Vector3.left * 2.5f;
        public string Instruction => IsComplete ? "Signal restored" :
            "Place and spray a Prism Beacon by the ring, or use the jet";
        private Transform prism, rotor;
        private GameObject spectrum, stream;
        private SplatMotor motor;
        private RainbowPressureJet jet;
        private LevelSession session;
        private GameObject jetHost;
        private float nextBeaconCheck;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowSignalRelay") != null) return;
            var host = new GameObject("RainbowSignalRelay");
            host.transform.SetParent(parent, true);
            var p = RainbowMaterialWorkshop.Ground(-810f, 165f);
            if (Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out var hit, 35f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
            host.transform.position = p;
            host.AddComponent<RainbowSignalRelay>().Build();
        }

        private static Transform Piece(Transform parent, PrimitiveType shape, Vector3 p, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = p;
            go.transform.localScale = scale;
            go.GetComponent<Collider>().enabled = false;
            var renderer = go.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null)
                renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color); block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
            return go.transform;
        }

        private void Build()
        {
            var gold = new Color(1f,.72f,.24f);
            var wood = new Color(.53f,.31f,.16f);
            Piece(transform, PrimitiveType.Cylinder, Vector3.up*.08f, new Vector3(2,.08f,2), wood);
            Piece(transform, PrimitiveType.Cylinder, Vector3.up*1.1f, new Vector3(.24f,1,.24f), gold);
            prism = new GameObject("Prism receiver").transform;
            prism.SetParent(transform, false);
            prism.localPosition = Vector3.left * 2.5f;
            Piece(prism, PrimitiveType.Cylinder, Vector3.up*.4f, new Vector3(.9f,.4f,.9f), wood);
            // The receiver ring accepts a nearby lit portable beacon.
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                Piece(prism, PrimitiveType.Sphere,
                    new Vector3(Mathf.Cos(angle)*.65f,.48f,Mathf.Sin(angle)*.65f),
                    Vector3.one*.18f, new Color(.73f,.4f,.95f));
            }
            jetHost = new GameObject("Signal jet");
            jetHost.SetActive(false);
            jetHost.transform.SetParent(transform, false);
            jetHost.transform.localPosition = Vector3.right * 2.5f;
            jetHost.transform.localRotation = Quaternion.LookRotation(Vector3.forward);
            jet = jetHost.AddComponent<RainbowPressureJet>();
            // Enable the crafted mechanism once its blueprint is assembled.
            jetHost.SetActive(false);
            spectrum = new GameObject("Signal spectrum");
            spectrum.transform.SetParent(transform, false);
            spectrum.transform.localPosition = Vector3.up * 2.4f;
            rotor = spectrum.transform;
            for (int i=0;i<6;i++)
            {
                float a = i * Mathf.PI / 3f;
                Piece(rotor, PrimitiveType.Sphere, new Vector3(Mathf.Cos(a)*.75f,0,Mathf.Sin(a)*.75f),
                    Vector3.one*.32f, Color.HSVToRGB(i/6f,.75f,1f));
            }
            stream = new GameObject("Jet signal pennants");
            stream.transform.SetParent(transform, false);
            for (int i=0;i<3;i++)
                Piece(stream.transform, PrimitiveType.Cube, new Vector3(0,1.7f+i*.35f,0),
                    new Vector3(.8f,.18f,.22f), new Color(.25f,.75f,.95f));
            var landing = new GameObject("Jet landing target").transform;
            landing.SetParent(transform, false);
            landing.localPosition = Vector3.right * 2.5f + Vector3.forward * 4.1f;
            for (int i=0;i<8;i++)
            {
                float angle = i * Mathf.PI / 4f;
                Piece(landing, PrimitiveType.Sphere, new Vector3(Mathf.Cos(angle)*.8f,.08f,Mathf.Sin(angle)*.8f),
                    new Vector3(.25f,.12f,.25f), gold);
            }
            var sign = new GameObject("Signal instructions");
            sign.transform.SetParent(transform, false);
            sign.transform.localPosition = Vector3.back * 1.5f + Vector3.up * 1.3f;
            var text = sign.AddComponent<TextMesh>();
            text.text = "SIGNAL MEADOW\nPlace + spray beacon  |  Jet: launch";
            text.fontSize=44; text.characterSize=.022f;
            text.anchor=TextAnchor.MiddleCenter; text.alignment=TextAlignment.Center; text.color=gold;
            sign.AddComponent<TrialLabelFacing>();
            if (PlayerProgressSave.ShouldRestoreSessionProgress)
                Choice = Mathf.Clamp(PlayerProgressSave.GetFieldDialAngle(RewardId),0,2);
            IsComplete = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            Refresh();
        }

        private void Update()
        {
            if (IsComplete)
            {
                if (Choice == 1 && rotor != null) rotor.Rotate(0,45f*Time.deltaTime,0);
                return;
            }
            if (Time.time >= nextBeaconCheck)
            {
                nextBeaconCheck = Time.time + .25f;
                if (RainbowPlacedBeaconUtility.TryFindLit(TargetPosition, 3f, out _))
                {
                    Finish(1);
                    return;
                }
            }
            if (session == null) session = FindAnyObjectByType<LevelSession>();
            bool hasJet = session != null && session.HasInvention(RainbowFieldPairInventions.JetId);
            if (jetHost != null && jetHost.activeSelf != hasJet) jetHost.SetActive(hasJet);
            if (!hasJet || jet == null || Time.time - jet.LastLaunchTimeForDiagnostics > 2.5f) return;
            if (motor == null) motor = FindAnyObjectByType<SplatMotor>();
            if (motor != null && motor.IsGrounded && motor.LastLandingFromCraftedLaunch
                && Time.time - motor.LastLandingTime < .35f
                && Vector3.Distance(motor.transform.position, transform.position + Vector3.right*2.5f + Vector3.forward*4.1f) < 2f)
                Finish(2);
        }

        private void Finish(int choice)
        {
            if (IsComplete) return;
            Choice = choice; IsComplete = true;
            ProgressSaveBridge.Ensure();
            PlayerProgressSave.RecordFieldDial(RewardId, 2, Choice);
            SecretWonderRegistry.Ensure().TryClaim(RewardId);
            Refresh();
            GameplayFeedback.Toast(choice == 1 ? "Prism signal restored! Light spreads through the resin." :
                "Jet signal restored! Water pressure carried you to the receiver.");
        }

        private void Refresh()
        {
            if (spectrum != null) spectrum.SetActive(IsComplete && Choice == 1);
            if (stream != null) stream.SetActive(IsComplete && Choice == 2);
        }
    }

}
