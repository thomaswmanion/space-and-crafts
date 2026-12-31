using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Three field turbines can be driven by water or a crafted landing.</summary>
    public sealed class RainbowTurbineSurvey : MonoBehaviour
    {
        public const string RewardId = "rainbow_turbine_survey";
        private readonly Transform[] wheels = new Transform[3];
        private readonly GameObject[] lamps = new GameObject[3];
        private readonly Vector3[] pads = new Vector3[3];
        private readonly bool[] active = new bool[3];
        private SplatMotor motor;
        public bool IsComplete { get; private set; }
        private float lastLandingTime = -1f;
        private static readonly Color Gold = new Color(1f,.72f,.24f);
        private static readonly Color Blue = new Color(.22f,.75f,.95f);
        private static readonly Color Wood = new Color(.53f,.31f,.16f);

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowTurbineSurvey") != null) return;
            var p = RainbowMaterialWorkshop.Ground(-650f, -90f);
            if (!Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out var hit, 35f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) return;
            var go = new GameObject("RainbowTurbineSurvey");
            go.transform.SetParent(parent, true);
            go.transform.position = hit.point;
            go.AddComponent<RainbowTurbineSurvey>().Build();
        }

        private static Transform Piece(Transform root, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Collider>().enabled = false;
            var r = go.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null) r.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color); block.SetColor("_Color", color);
            r.SetPropertyBlock(block);
            return go.transform;
        }

        private void Build()
        {
            int savedMask = PlayerProgressSave.ShouldRestoreSessionProgress
                ? PlayerProgressSave.GetFieldQuestStage(RewardId) : 0;
            IsComplete = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId) || savedMask == 7;
            motor = FindAnyObjectByType<SplatMotor>();
            for (int i = 0; i < 3; i++)
            {
                var p = transform.position + new Vector3((i-1)*7f, 0, 0);
                if (Physics.Raycast(p + Vector3.up * 12f, Vector3.down, out var hit, 26f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
                var unit = new GameObject("Survey turbine " + (i+1)).transform;
                unit.SetParent(transform, true); unit.position = p;
                Piece(unit, PrimitiveType.Cylinder, Vector3.up*.1f, new Vector3(1.25f,.1f,1.25f), Wood);
                Piece(unit, PrimitiveType.Cylinder, Vector3.up*.9f, new Vector3(.2f,.8f,.2f), Gold);
                wheels[i] = new GameObject("Rotor").transform;
                wheels[i].SetParent(unit, false); wheels[i].localPosition = Vector3.up*1.6f;
                for (int j = 0; j < 4; j++)
                {
                    float a = j*Mathf.PI*.5f;
                    var blade = Piece(wheels[i], PrimitiveType.Cube,
                        new Vector3(Mathf.Cos(a)*.45f,0,Mathf.Sin(a)*.45f),
                        new Vector3(.65f,.13f,.27f), Blue);
                    blade.localRotation = Quaternion.Euler(0,-a*Mathf.Rad2Deg,0);
                }
                var target = new GameObject("Water inlet");
                target.transform.SetParent(unit, false); target.transform.localPosition = Vector3.up*1.15f;
                var col = target.AddComponent<SphereCollider>(); col.radius = .48f; col.isTrigger = true;
                var receiver = target.AddComponent<RainbowTurbineInlet>(); receiver.Survey = this; receiver.Index = i;
                var pad = Piece(unit, PrimitiveType.Cylinder, new Vector3(0,.06f,2.4f),
                    new Vector3(1.5f,.06f,1.5f), Gold);
                // The pad is offset from the turbine on sloped land. Seat it on
                // its own ground sample so the visible pad matches the landing test.
                if (Physics.Raycast(pad.position + Vector3.up * 12f, Vector3.down, out var padHit, 26f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                {
                    var padPosition = pad.position;
                    padPosition.y = padHit.point.y + .06f;
                    pad.position = padPosition;
                }
                pads[i] = pad.position;
                lamps[i] = Piece(unit, PrimitiveType.Sphere, Vector3.up*2f, Vector3.one*.3f,
                    IsComplete || (savedMask & (1 << i)) != 0 ? Color.green : Gold).gameObject;
                active[i] = IsComplete || (savedMask & (1 << i)) != 0;
                if (active[i]) lamps[i].transform.localScale = Vector3.one*.43f;
            }
            var sign = new GameObject("Survey instructions");
            sign.transform.SetParent(transform, false); sign.transform.localPosition = new Vector3(0,2.8f,4.5f);
            var text = sign.AddComponent<TextMesh>();
            text.text = "TURBINE SURVEY\nSpray each inlet\nor land on each pad with a crafted launch";
            text.fontSize = 44; text.characterSize = .022f;
            text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center; text.color = Gold;
            sign.AddComponent<TrialLabelFacing>();
        }

        public bool Activate(int index)
        {
            if (index < 0 || index >= 3 || active[index]) return false;
            active[index] = true;
            // The save API only accepts increasing stages. A bit mask increases
            // whenever any previously inactive turbine is activated.
            int mask = 0;
            for (int i = 0; i < active.Length; i++) if (active[i]) mask |= 1 << i;
            ProgressSaveBridge.Ensure();
            PlayerProgressSave.RecordFieldQuestStage(RewardId, mask);
            if (lamps[index] != null) lamps[index].transform.localScale = Vector3.one*.43f;
            int count = 0; foreach (bool state in active) if (state) count++;
            GameplayFeedback.Toast("Turbine spinning · " + count + "/3");
            if (count == 3)
            {
                IsComplete = true;
                ProgressSaveBridge.Ensure();
                SecretWonderRegistry.Ensure().TryClaim(RewardId);
                GameplayFeedback.Toast("Survey complete! Water pressure and launch force both turn the rotors.");
            }
            return true;
        }

        private void Update()
        {
            if (motor == null) motor = FindAnyObjectByType<SplatMotor>();
            for (int i = 0; i < 3; i++)
            {
                if (wheels[i] != null) wheels[i].Rotate(0, (active[i]?130f:12f)*Time.deltaTime, 0);
            }
            // Motor sequence IDs reset on respawn. The landing time remains
            // unique across resets, including the first landing after a warp.
            if (motor == null || !motor.IsGrounded || motor.LastLandingTime < 0f
                || motor.LastLandingTime == lastLandingTime) return;
            lastLandingTime = motor.LastLandingTime;
            if (!motor.LastLandingFromCraftedLaunch || Time.time - motor.LastLandingTime > .35f) return;
            for (int i = 0; i < 3; i++)
            {
                var d = motor.LastLandingPosition - pads[i]; d.y = 0;
                if (d.sqrMagnitude < 1.4f && Mathf.Abs(motor.LastLandingFeetY - pads[i].y) < 1f) Activate(i);
            }
        }
    }

    public sealed class RainbowTurbineInlet : MonoBehaviour, IWaterReactiveCraft
    {
        public RainbowTurbineSurvey Survey;
        public int Index;
        public Vector3 TargetPosition => transform.position;
        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
            => Survey != null && Survey.Activate(Index);
    }
}

