using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Restore three water channels to wake the Starloom fountain.</summary>
    public sealed class RainbowExpanseDiscoveryQuest : MonoBehaviour
    {
        public const string QuestName = "Starloom Springs";
        public const string RewardId = "arrival_starloomsprings";
        private static readonly Vector2[] Sites = {
            new(-930, 40), new(-911, 55), new(-949, 58)
        };
        private readonly bool[] wet = new bool[3];
        private readonly Transform[] streams = new Transform[3];
        private readonly Transform[] handles = new Transform[3];
        private Transform crown;
        private Material surface;
        private StarloomSpringPresentation presentation;
        private float nextAimHintAt;
        public bool IsComplete { get; private set; }
        public bool IsReady => Progress == 3 && !IsComplete;
        public Vector3 ReceiverPosition => Ground(new Vector2(Sites[0].x + 5f, Sites[0].y)) + Vector3.up * 1.1f;
        public int Progress { get; private set; }
        public Vector3 ValvePosition(int index) => index >= 0 && index < Sites.Length
            ? Ground(Sites[index]) + Vector3.up * .9f : Vector3.zero;
        public Vector3 Target
        {
            get
            {
                for (int i = 0; i < 3; i++) if (!wet[i]) return Ground(Sites[i]);
                return ReceiverPosition;
            }
        }

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowExpanseDiscoveryQuest") != null) return;
            var go = new GameObject("RainbowExpanseDiscoveryQuest");
            go.transform.SetParent(parent, true);
            go.AddComponent<RainbowExpanseDiscoveryQuest>().Build();
        }

        private static Vector3 Ground(Vector2 p)
            => new Vector3(p.x, RainbowExpanseTerrain.HeightAt(p.x, p.y), p.y);

        private void Build()
        {
            var template = RuntimeSurfaceMaterials.OpaqueTemplate;
            if (template != null) surface = new Material(template);
            bool restored = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            IsComplete = restored;
            int mask = restored ? 7 : PlayerProgressSave.ShouldRestoreSessionProgress
                ? PlayerProgressSave.GetFieldQuestStage(RewardId) : 0;
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = Ground(Sites[i]);
                var valve = new GameObject("Spring valve " + (i + 1));
                valve.transform.SetParent(transform, true);
                valve.transform.position = p;
                var node = valve.AddComponent<StarloomSpringValve>();
                node.Owner = this; node.Index = i;
                var hit = valve.AddComponent<SphereCollider>();
                hit.isTrigger = true; hit.center = Vector3.up * .9f; hit.radius = .85f;
                Piece(valve.transform, PrimitiveType.Cylinder, Vector3.up*.13f,
                    new Vector3(1.7f,.13f,1.7f), new Color(.48f,.29f,.16f));
                Piece(valve.transform, PrimitiveType.Cylinder, Vector3.up*.48f,
                    new Vector3(.28f,.38f,.28f), new Color(.79f,.52f,.20f));
                Piece(valve.transform, PrimitiveType.Sphere, Vector3.up*.91f,
                    Vector3.one*.60f, new Color(.26f,.75f,.70f));
                var handle = new GameObject("Valve handle").transform;
                handle.SetParent(valve.transform, false);
                handle.localPosition = Vector3.up * 1.24f;
                handles[i] = handle;
                Piece(handle, PrimitiveType.Cube, Vector3.zero,
                    new Vector3(.95f,.13f,.16f), new Color(.95f,.64f,.22f));
                Piece(handle, PrimitiveType.Sphere, Vector3.right * .46f,
                    Vector3.one * .23f, new Color(.96f,.35f,.24f));
                var stream = new GameObject("Flowing water");
                stream.transform.SetParent(valve.transform, false);
                stream.transform.localPosition = Vector3.up * .55f;
                streams[i] = stream.transform;
                Piece(stream.transform, PrimitiveType.Cylinder, Vector3.up*.8f,
                    new Vector3(.13f,.8f,.13f), new Color(.25f,.80f,.94f));
                wet[i] = (mask & (1 << i)) != 0;
                stream.SetActive(wet[i]);
                if (wet[i]) Progress++;
            }
            var fountain = new GameObject("Starloom crown");
            crown = fountain.transform;
            crown.SetParent(transform, true);
            crown.position = Ground(Sites[0]) + Vector3.up * 2.2f;
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3;
                Piece(crown, PrimitiveType.Sphere, new Vector3(Mathf.Cos(a)*.65f,0,Mathf.Sin(a)*.65f),
                    new Vector3(.38f,.74f,.38f), Color.HSVToRGB(i/6f,.6f,.9f));
            }
            crown.gameObject.SetActive(IsComplete);
            var positions = new Vector3[Sites.Length];
            for (int i = 0; i < Sites.Length; i++) positions[i] = Ground(Sites[i]);
            presentation = StarloomSpringPresentation.Create(transform, ReceiverPosition - Vector3.up * 1.1f, positions);
            for (int i = 0; i < Sites.Length; i++) presentation.SetValve(i, wet[i]);
            presentation.SetReady(Progress == 3);
            presentation.SetComplete(IsComplete);
        }

        private void Piece(Transform parent, PrimitiveType type, Vector3 p, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = p; go.transform.localScale = scale;
            go.GetComponent<Collider>().enabled = false;
            var r = go.GetComponent<Renderer>();
            if (surface != null) r.sharedMaterial = surface;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color); block.SetColor("_Color", color);
            r.SetPropertyBlock(block);
        }

        public bool Water(int index)
        {
            if (index < 0 || index >= 3 || wet[index]) return false;
            wet[index] = true; Progress++;
            int mask = 0;
            for (int i = 0; i < wet.Length; i++) if (wet[i]) mask |= 1 << i;
            PlayerProgressSave.RecordFieldQuestStage(RewardId, mask);
            streams[index].gameObject.SetActive(true);
            if (presentation != null) presentation.SetValve(index, true);
            if (Progress == 3)
            {
                if (presentation != null) presentation.SetReady(true);
                GameplayFeedback.Toast("Channels flowing! Craft a Pressure Jet with Resin + Coil. Place it west of the receiver, aim east and spray its wheel.", 7f);
            }
            else
            {
                // Give a land-based bearing from the valve just restored so the
                // player can choose their own approach to the next spring.
                int nearest = -1;
                float distance = float.PositiveInfinity;
                for (int i = 0; i < wet.Length; i++)
                {
                    if (wet[i]) continue;
                    float d = Vector2.Distance(Sites[index], Sites[i]);
                    if (d < distance) { distance = d; nearest = i; }
                }
                if (nearest >= 0)
                {
                    Vector2 delta = Sites[nearest] - Sites[index];
                    string bearing = Mathf.Abs(delta.x) > Mathf.Abs(delta.y)
                        ? (delta.x > 0 ? "east" : "west")
                        : (delta.y > 0 ? "north" : "south");
                    GameplayFeedback.Toast($"Spring flowing! Next valve {bearing}, about {Mathf.RoundToInt(distance)} m. {Progress}/3 restored.", 4f);
                }
            }
            return true;
        }

        private void OnEnable() => RainbowPressureJet.Launched += OnJetLaunched;
        private void OnDisable() => RainbowPressureJet.Launched -= OnJetLaunched;

        private void OnJetLaunched(RainbowPressureJet jet)
        {
            if (!IsReady || jet == null || !jet.IsPortable) return;
            // Ignore unrelated launches elsewhere in the open world.
            if (Vector3.Distance(jet.TargetPosition, ReceiverPosition) > 18f) return;
            if (TryActivateJet(jet) || Time.time < nextAimHintAt) return;
            nextAimHintAt = Time.time + 4f;
            GameplayFeedback.Toast("Receiver missed. Place the jet 3-10 m west of the ring and aim east before spraying.", 4f);
        }

        // A placed jet must point at the receiver from nearby. The jet's launch
        // event is emitted only after the player sprays its wheel.
        public bool TryActivateJet(RainbowPressureJet jet)
        {
            if (IsComplete || Progress != 3 || jet == null || !jet.IsPortable) return false;
            Vector3 origin = jet.TargetPosition;
            Vector3 delta = ReceiverPosition - origin;
            float distance = delta.magnitude;
            if (distance < 2.5f || distance > 12f) return false;
            float along = Vector3.Dot(delta, jet.LaunchDirection);
            if (along <= 0f || Vector3.Distance(origin + jet.LaunchDirection * along, ReceiverPosition) > 1.5f)
                return false;
            IsComplete = true;
            if (crown != null) crown.gameObject.SetActive(true);
            if (presentation != null) presentation.SetComplete(true);
            ProgressSaveBridge.Ensure();
            SecretWonderRegistry.Ensure().TryClaim(RewardId);
            GameplayFeedback.Toast("Starloom Springs restored! Your jet awakened the fountain.");
            return true;
        }

        private void Update()
        {
            for (int i = 0; i < wet.Length; i++)
            {
                if (!wet[i] || streams[i] == null) continue;
                if (handles[i] != null) handles[i].Rotate(Vector3.up, 75f * Time.deltaTime, Space.Self);
                if (streams[i].childCount == 0) continue;
                var jet = streams[i].GetChild(0);
                float height = .8f + .10f * Mathf.Sin(Time.time * 5f + i * 2f);
                jet.localScale = new Vector3(.13f, height, .13f);
                jet.localPosition = Vector3.up * height;
            }
            if (crown != null && crown.gameObject.activeSelf)
                crown.Rotate(Vector3.up, 22f * Time.deltaTime, Space.Self);
        }
        private void OnDestroy() { if (surface != null) Destroy(surface); }
    }

    public sealed class StarloomSpringValve : MonoBehaviour, IWaterReactiveCraft
    {
        public RainbowExpanseDiscoveryQuest Owner;
        public int Index;
        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
            => Owner != null && Owner.Water(Index);
    }
}
