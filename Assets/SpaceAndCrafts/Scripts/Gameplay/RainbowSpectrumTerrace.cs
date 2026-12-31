using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Use a portable lit prism to illuminate three separate color collectors.</summary>
    public sealed class RainbowSpectrumTerrace : MonoBehaviour
    {
        public const string RewardId = "rainbow_spectrum_terrace";
        private readonly Transform[] receivers = new Transform[3];
        private readonly Transform[] rays = new Transform[3];
        private readonly Color[] colors = {
            new(.98f,.36f,.24f), new(.98f,.78f,.24f), new(.34f,.61f,1f)
        };
        private int mask;
        private float nextScan;
        private Transform crown;
        private readonly Transform[] symbols = new Transform[3];
        private static readonly string[] Symbols = { "Circle", "Triangle", "Diamond" };
        private Camera view;
        public bool IsComplete => mask == 7;
        public int Progress => ((mask & 1) != 0 ? 1 : 0) + ((mask & 2) != 0 ? 1 : 0) + ((mask & 4) != 0 ? 1 : 0);
        public Vector3 TargetPosition
        {
            get
            {
                for (int i = 0; i < receivers.Length; i++)
                    if ((mask & (1 << i)) == 0 && receivers[i] != null) return receivers[i].position;
                return transform.position;
            }
        }
        public string Instruction => IsComplete ? "Spectrum restored" :
            $"{Progress}/3 · Place and spray a Prism Beacon · Resin + Petal";

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowSpectrumTerrace") != null) return;
            float x = -1030f, z = 165f;
            var p = new Vector3(x, RainbowExpanseTerrain.HeightAt(x,z), z);
            if (!Physics.Raycast(p + Vector3.up*15f, Vector3.down, out var hit, 35f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) return;
            var root = new GameObject("RainbowSpectrumTerrace");
            root.transform.SetParent(parent, true);
            root.transform.position = hit.point;
            root.AddComponent<RainbowSpectrumTerrace>().Build();
        }

        private Transform Piece(Transform parent, PrimitiveType shape, Vector3 pos, Vector3 size, Color color)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<Collider>().enabled = false;
            var r = go.GetComponent<Renderer>();
            if (SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate != null)
                r.sharedMaterial = SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color); block.SetColor("_Color", color);
            r.SetPropertyBlock(block);
            return go.transform;
        }

        private Vector3 Ground(Vector3 offset)
        {
            var p = transform.position + offset;
            if (Physics.Raycast(p + Vector3.up*8f, Vector3.down, out var hit, 20f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
            return p - transform.position;
        }

        // Shape and color both identify each collector. The symbols face the
        // player nearby so the three channels remain distinguishable in motion.
        private void MakeSymbol(Transform receiver, int index)
        {
            var marker = new GameObject(Symbols[index] + " channel").transform;
            marker.SetParent(receiver, false);
            marker.localPosition = Vector3.up * 1.55f;
            symbols[index] = marker;
            var line = marker.gameObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = true;
            line.widthMultiplier = .095f;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            var template = SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate;
            if (template != null) line.sharedMaterial = template;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", colors[index]); block.SetColor("_Color", colors[index]);
            line.SetPropertyBlock(block);
            int count = index == 0 ? 20 : index == 1 ? 3 : 4;
            line.positionCount = count;
            for (int n = 0; n < count; n++)
            {
                float a = Mathf.PI * 2f * n / count + Mathf.PI * .5f;
                line.SetPosition(n, new Vector3(Mathf.Cos(a) * .37f, Mathf.Sin(a) * .37f, 0));
            }
        }

        private void Build()
        {
            mask = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId) ? 7
                : PlayerProgressSave.ShouldRestoreSessionProgress
                    ? Mathf.Clamp(PlayerProgressSave.GetFieldQuestStage(RewardId), 0, 7) : 0;
            var wood = new Color(.52f,.30f,.16f);
            var gold = new Color(.96f,.68f,.24f);
            for (int i = 0; i < 3; i++)
            {
                var r = new GameObject("Spectrum collector " + (i+1)).transform;
                r.SetParent(transform, false);
                r.localPosition = Ground(new Vector3((i-1)*5f, 0, 0));
                receivers[i] = r;
                Piece(r, PrimitiveType.Cylinder, Vector3.up*.08f, new Vector3(1.6f,.08f,1.6f), wood);
                Piece(r, PrimitiveType.Cylinder, Vector3.up*.20f, new Vector3(1.2f,.08f,1.2f), gold);
                Piece(r, PrimitiveType.Sphere, Vector3.up*.53f, new Vector3(.6f,.65f,.6f),
                    (mask & (1<<i)) != 0 ? colors[i] : new Color(.32f,.36f,.39f));
                rays[i] = r.GetChild(2);
                MakeSymbol(r, i);
            }
            crown = new GameObject("Restored spectrum").transform;
            crown.SetParent(transform, false);
            crown.localPosition = Vector3.up * 2.8f;
            for (int i=0;i<9;i++)
            {
                float a = i*Mathf.PI*2f/9f;
                Piece(crown, PrimitiveType.Sphere, new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)),
                    Vector3.one*.30f, Color.HSVToRGB(i/9f,.7f,1f));
            }
            crown.gameObject.SetActive(IsComplete);
            var sign = new GameObject("Spectrum Terrace instructions").transform;
            sign.SetParent(transform, false);
            sign.localPosition = Ground(Vector3.back*3f) + Vector3.up*1.6f;
            var text = sign.gameObject.AddComponent<TextMesh>();
            text.text = "SPECTRUM TERRACE\nResin + Petal makes a Prism Beacon\nPlace and spray it at each symbol";
            text.fontSize=42; text.characterSize=.022f; text.anchor=TextAnchor.MiddleCenter;
            text.alignment=TextAlignment.Center; text.color=gold;
            sign.gameObject.AddComponent<TrialLabelFacing>();
        }

        private void Update()
        {
            if (IsComplete)
            {
                if (crown != null) crown.Rotate(Vector3.up, 30f*Time.deltaTime);
                return;
            }
            if (Time.time < nextScan) return;
            nextScan = Time.time + .25f;
            for (int i=0;i<3;i++)
            {
                if ((mask & (1<<i)) != 0 || receivers[i] == null) continue;
                if (!RainbowPlacedBeaconUtility.TryFindLit(receivers[i].position, 2.1f, out _)) continue;
                mask |= 1 << i;
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", colors[i]); block.SetColor("_Color", colors[i]);
                rays[i].GetComponent<Renderer>().SetPropertyBlock(block);
                PlayerProgressSave.RecordFieldQuestStage(RewardId, mask);
                SpaceAndCrafts.Audio.TempSfxPlayer.PlaySpectrumChannel(i, IsComplete);
                if (IsComplete)
                {
                    crown.gameObject.SetActive(true);
                    SecretWonderRegistry.Ensure().TryClaim(RewardId);
                    GameplayFeedback.Toast("Spectrum Terrace restored! Three colors make a rainbow.");
                }
                else GameplayFeedback.Toast($"{Symbols[i]} channel restored · {Progress}/3. Move your lit prism to another symbol.", 3.5f);
            }
        }

        private void LateUpdate()
        {
            if (view == null) view = Camera.main;
            if (view == null) return;
            for (int i = 0; i < symbols.Length; i++)
            {
                var symbol = symbols[i];
                if (symbol == null) continue;
                var direction = Vector3.ProjectOnPlane(view.transform.position - symbol.position, Vector3.up);
                if (direction.sqrMagnitude > .01f && direction.sqrMagnitude < 45f * 45f)
                    symbol.rotation = Quaternion.LookRotation(direction, Vector3.up);
            }
        }
    }
}
