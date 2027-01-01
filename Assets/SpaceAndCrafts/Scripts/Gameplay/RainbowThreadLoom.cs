using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Route a shuttle through the three guides, then run the loom.</summary>
    public sealed class RainbowThreadLoom : MonoBehaviour
    {
        public const string RewardId = "rainbow_spool_thread_loom";
        private readonly int[] directions = new int[3];
        private static readonly int[] wanted = { 1, 0, 2 };
        private static readonly string[] names = { "Straight", "Left", "Right" };
        private RainbowThreadLoomVisual visual;
        private TextMesh status;
        private bool running, validRoute;
        private float elapsed;
        public bool IsComplete { get; private set; }
        public bool IsRunning => running;
        public Vector3 TargetPosition
        {
            get
            {
                if (!IsComplete)
                    for (int i = 0; i < 3; i++)
                        if (directions[i] != wanted[i]) return Target(i);
                return TestTarget;
            }
        }
        public string Instruction => IsComplete ? "Thread loom recorded"
            : running ? "Watch the shuttle" : "Match the three guide signs, then launch the shuttle";
        public Vector3 Target(int i) => transform.TransformPoint(new Vector3((i - 1) * 2f, 0, -1.5f));
        public Vector3 TestTarget => transform.TransformPoint(new Vector3(3.8f, 0, -1.5f));
        public int GuideDirection(int i) => i >= 0 && i < 3 ? directions[i] : 0;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowThreadLoom") != null) return;
            var center = RainbowExpanseLandmarks.RegionCenter(1);
            // Search outward for a flat clearing with room for all four controls.
            for (int n = 0; n < 32; n++)
            {
                float angle = n * 2.39996f;
                float radius = 32f + (n / 8) * 7f;
                var p = center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
                if (!Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out var hit, 45f,
                        SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore) || hit.normal.y < .94f) continue;
                bool blocked = false;
                foreach (var obstacle in Physics.OverlapSphere(hit.point + Vector3.up * 1.1f, 5.5f, ~0, QueryTriggerInteraction.Collide))
                    if (obstacle != hit.collider) { blocked = true; break; }
                if (blocked) continue;
                var host = new GameObject("RainbowThreadLoom");
                host.transform.SetParent(parent, true);
                host.transform.position = hit.point + Vector3.up * .04f;
                host.AddComponent<RainbowThreadLoom>().Build();
                return;
            }
        }

        private void Build()
        {
            visual = RainbowThreadLoomVisual.Build(transform);
            for (int i = 0; i < 3; i++) MakeControl(Target(i), i);
            MakeControl(TestTarget, 3);
            var sign = new GameObject("Loom instructions");
            sign.transform.SetParent(transform, false);
            sign.transform.localPosition = new Vector3(0, 2.8f, 0);
            status = sign.AddComponent<TextMesh>();
            status.fontSize = 48; status.characterSize = .038f;
            status.anchor = TextAnchor.MiddleCenter; status.alignment = TextAlignment.Center;
            status.color = new Color(1f,.86f,.43f);
            sign.AddComponent<ScreenSafeWorldLabel>();
            IsComplete = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            if (IsComplete) System.Array.Copy(wanted, directions, 3);
            Refresh();
        }

        private void MakeControl(Vector3 position, int index)
        {
            var go = new GameObject(index == 3 ? "Shuttle test lever" : "Thread guide switch " + (index+1));
            go.transform.SetParent(transform, true);
            go.transform.position = position;
            var control = go.AddComponent<ThreadLoomControl>();
            control.Bind(this, index);
            var trigger = go.AddComponent<SphereCollider>();
            trigger.isTrigger = true; trigger.center = Vector3.up * .65f; trigger.radius = .8f;
            Piece(go.transform, PrimitiveType.Cylinder, Vector3.up * .1f, new Vector3(.65f,.1f,.65f), new Color(.48f,.27f,.13f));
            Piece(go.transform, PrimitiveType.Cylinder, Vector3.up * .43f, new Vector3(.13f,.36f,.13f), new Color(.9f,.61f,.22f));
            Piece(go.transform, PrimitiveType.Sphere, Vector3.up * .83f, Vector3.one * .27f,
                index == 3 ? new Color(.95f,.72f,.24f) : new Color(.23f,.78f,.73f));
            if (index < 3)
            {
                var sign = new GameObject("Guide target clue");
                sign.transform.SetParent(go.transform, false);
                sign.transform.localPosition = Vector3.up * 1.4f;
                var text = sign.AddComponent<TextMesh>();
                text.fontSize = 40; text.characterSize = .025f;
                text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center;
                text.color = new Color(1f,.9f,.54f);
                text.text = "Guide " + (index+1) + " · " + names[wanted[index]];
                sign.AddComponent<ScreenSafeWorldLabel>();
            }
        }

        private static void Piece(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false); go.transform.localPosition = pos; go.transform.localScale = scale;
            go.GetComponent<Collider>().enabled = false;
            var r = go.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null) r.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color); block.SetColor("_Color", color); r.SetPropertyBlock(block);
        }

        public string Prompt(int i) => i == 3 ? "Launch shuttle test" :
            "Guide " + (i+1) + " · " + names[directions[i]] + " · turn";
        public void InteractControl(int i)
        {
            if (running || IsComplete) return;
            if (i == 3) { TryLaunch(); return; }
            if (i < 0 || i >= 3) return;
            directions[i] = (directions[i] + 1) % 3;
            Refresh();
            GameplayFeedback.Toast("Guide " + (i+1) + " points " + names[directions[i]]);
        }

#if UNITY_EDITOR
        public void SetGuideForDiagnostics(int i, int value)
        {
            if (!running && !IsComplete && i >= 0 && i < 3 && value >= 0 && value < 3)
            { directions[i] = value; Refresh(); }
        }

#endif
        public bool TryLaunch()
        {
            if (running || IsComplete) return false;
            validRoute = true;
            for (int i = 0; i < 3; i++) if (directions[i] != wanted[i]) validRoute = false;
            running = true; elapsed = 0;
            Refresh();
            return true;
        }

        private void Update()
        {
            if (!running) return;
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / 3f);
            visual?.SetState(directions, true, progress);
            if (progress < 1f) return;
            running = false;
            if (validRoute)
            {
                IsComplete = true;
                SecretWonderRegistry.Ensure().TryClaim(RewardId);
                GameplayFeedback.Toast("Thread loom complete · shuttle reached the spool!");
            }
            else GameplayFeedback.Toast("Shuttle missed the spool. Match each guide to its sign and try again.");
            Refresh();
        }

        private void Refresh()
        {
            visual?.SetState(directions, running, IsComplete ? 1f : 0f);
            if (status != null) status.text = IsComplete ? "THREAD LOOM · Recorded" :
                running ? "THREAD LOOM · Shuttle running" : "THREAD LOOM\nMatch guide signs, then launch";
        }
    }

    public sealed class ThreadLoomControl : Interactable
    {
        private RainbowThreadLoom owner;
        private int index;
        public void Bind(RainbowThreadLoom loom, int i) { owner = loom; index = i; }
        public override bool CanInteract => base.CanInteract && owner != null && !owner.IsRunning && !owner.IsComplete;
        public override string DisplayPrompt => owner != null ? owner.Prompt(index) : "Turn guide";
        protected override void HandleInteract(GameObject interactor) => owner?.InteractControl(index);
    }
}
