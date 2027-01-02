using System.Collections.Generic;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>A shallow creek crossing that recognizes a player-built portable span.</summary>
    public sealed class RainbowPortableCrossing : MonoBehaviour
    {
        public const string Title = "Creekside Span Crossing";
        public const string RewardId = "rainbow_creekside_portable_crossing";
        public const string SampleRewardId = "rainbow_creekside_bank_sample";
        public Vector3 Center => transform.position;
        public Vector3 Entry => transform.position + Vector3.back * 3.2f;
        public Vector3 Exit => transform.position + Vector3.forward * 3.2f;
        public Vector3 TargetPosition => SampleAvailable ? SampleTarget : transform.position + new Vector3(-4.3f, 0f, -3.7f);
        public bool IsComplete { get; private set; }
        public bool SampleCollected { get; private set; }
        public bool SampleAvailable => IsComplete && !SampleCollected;
        public Vector3 SampleTarget { get; private set; }
        private RainbowCreeksideSampleArt samplePresentation;

        private SplatMotor motor;
        private CharacterController controller;
        private RainbowPortableCraftKit kit;
        private CraftBridgeContraption crossing;
        private float entrySide;
        private GameObject pennants;
        private TextMesh label;
        private Material material;
        private readonly List<Mesh> meshes = new();
        private float nextLookup;

        public static RainbowPortableCrossing Create(Transform parent)
        {
            if (parent == null) return null;
            var old = parent.Find("RainbowPortableCrossing");
            if (old != null) return old.GetComponent<RainbowPortableCrossing>();
            var p = new Vector3(-480f, RainbowExpanseTerrain.HeightAt(-480f, 85f), 85f);
            if (!Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out var hit, 45f,
                    SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) return null;
            var go = new GameObject("RainbowPortableCrossing");
            go.transform.SetParent(parent, true);
            go.transform.position = hit.point;
            var site = go.AddComponent<RainbowPortableCrossing>();
            site.Build();
            return site;
        }

        private float GroundY(float x, float z)
        {
            var p = transform.position + new Vector3(x, 0, z);
            return Physics.Raycast(p + Vector3.up * 8f, Vector3.down, out var hit, 16f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore) ? hit.point.y - transform.position.y : 0f;
        }

        private void Build()
        {
            material = RuntimeSurfaceMaterials.CreateOpaque("Creekside pigments", Color.white);
            // Sample all ground before creating colliders, so bank ramps never sample each other.
            var banks = new Vector3[2][];
            for (int side = 0; side < 2; side++)
            {
                float bankSign = side == 0 ? -1f : 1f;
                var vertices = new Vector3[12];
                for (int row = 0; row < 3; row++)
                for (int col = 0; col < 4; col++)
                {
                    float x = -3.6f + col * 2.4f;
                    float z = bankSign * (2.25f + row * 1.65f);
                    float rise = row == 2 ? .015f : .56f;
                    vertices[row * 4 + col] = new Vector3(x, GroundY(x,z) + rise, z);
                }
                banks[side] = vertices;
            }
            var creek = new Vector3[15];
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < 5; col++)
            {
                float x = -8f + col * 4f;
                float z = (row - 1) * (1.65f + .18f * Mathf.Cos(x));
                creek[row * 5 + col] = new Vector3(x, GroundY(x,z) + .045f, z);
            }
            for (int i = 0; i < 2; i++)
                Surface("Raised bank", banks[i], 3, 4, i == 0, new Color(.59f,.40f,.23f), true);
            Surface("Shallow creek", creek, 3, 5, false, new Color(.18f,.67f,.78f), false);
            for (int i = -3; i <= 3; i++)
            {
                float x = i * 2.1f;
                Piece(PrimitiveType.Sphere, new Vector3(x, .06f + GroundY(x, 0), 0),
                    new Vector3(.36f,.08f,.14f), new Color(.57f,.89f,.88f));
            }
            AddCreekPaint();
            var sign = new GameObject("Crossing sign");
            sign.transform.SetParent(transform, false);
            sign.transform.localPosition = new Vector3(-4.3f, GroundY(-4.3f,-3.7f), -3.7f);
            Piece(PrimitiveType.Cylinder, sign.transform.localPosition + Vector3.up * .65f,
                new Vector3(.16f,.65f,.16f), new Color(.48f,.28f,.14f));
            var text = new GameObject("Instructions");
            text.transform.SetParent(sign.transform, false);
            text.transform.localPosition = Vector3.up * 1.55f;
            label = text.AddComponent<TextMesh>();
            label.fontSize = 48; label.characterSize = .022f;
            label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center;
            label.color = new Color(1f,.86f,.40f);
            text.AddComponent<TrialLabelFacing>();
            pennants = new GameObject("Restored crossing pennants");
            pennants.transform.SetParent(transform, false);
            for (int i = -2; i <= 2; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                p.transform.SetParent(pennants.transform, false);
                p.transform.localPosition = new Vector3(i * .53f, 1.5f + .16f * Mathf.Cos(i), 3.8f);
                p.transform.localScale = Vector3.one * .25f;
                p.GetComponent<Collider>().enabled = false;
                Tint(p.GetComponent<Renderer>(), Color.HSVToRGB((i + 2) / 6f,.7f,1f));
            }
            IsComplete = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            SampleCollected = SecretWonderRegistry.Ensure().RestoreSavedClaim(SampleRewardId);
            SampleTarget = transform.position + new Vector3(0f, GroundY(0f, 7.5f), 7.5f);
            samplePresentation = RainbowCreeksideSampleArt.Create(transform, Exit, SampleTarget);
            var sample = new GameObject("Far-bank material sample");
            sample.transform.SetParent(transform, true);
            sample.transform.position = SampleTarget;
            var trigger = sample.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.center = Vector3.up * .85f;
            trigger.radius = .9f;
            sample.AddComponent<CreeksideSampleInteraction>().Owner = this;
            Refresh();
        }

        // Painted ripples and stitched bank marks share one mesh and have no colliders.
        private void AddCreekPaint()
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            void Stroke(Vector3 a, Vector3 b, float width)
            {
                var side = Vector3.Cross(Vector3.up, b - a).normalized * width * .5f;
                int i = vertices.Count;
                vertices.Add(a - side); vertices.Add(a + side);
                vertices.Add(b - side); vertices.Add(b + side);
                triangles.AddRange(new[] { i, i + 2, i + 1, i + 2, i + 3, i + 1 });
            }
            for (int x = -7; x <= 7; x += 2)
            {
                if (Mathf.Abs(x) < 3) continue;
                float z = .45f * Mathf.Sin(x * 1.3f);
                var previous = new Vector3(x - .65f, GroundY(x - .65f, z) + .09f, z);
                for (int j = 1; j <= 4; j++)
                {
                    float px = x - .65f + j * .325f;
                    float pz = z + Mathf.Sin(j * Mathf.PI / 4f) * .19f;
                    var next = new Vector3(px, GroundY(px, pz) + .09f, pz);
                    Stroke(previous, next, .065f); previous = next;
                }
            }
            for (int bank = -1; bank <= 1; bank += 2)
            for (int x = -3; x <= 3; x++)
            {
                // Leave the center clear for the portable span.
                if (Mathf.Abs(x) < 2) continue;
                float z = bank * 3.05f;
                var a = new Vector3(x * .95f, GroundY(x * .95f, z) + .055f, z);
                float bx = x * .95f + .14f, bz = z + bank * .23f;
                var b = new Vector3(bx, GroundY(bx, bz) + .055f, bz);
                Stroke(a, b, .07f);
            }
            if (vertices.Count == 0) return;
            var mesh = new Mesh { name = "Creek painted ripples and bank stitching" };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); meshes.Add(mesh);
            var go = new GameObject(mesh.name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            Tint(go.AddComponent<MeshRenderer>(), new Color(.75f, .89f, .78f));
        }

        private void Tint(Renderer r, Color color)
        {
            if (material != null) r.sharedMaterial = material;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color); block.SetColor("_Color", color);
            r.SetPropertyBlock(block);
        }

        private void Piece(PrimitiveType shape, Vector3 p, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = p; go.transform.localScale = scale;
            go.GetComponent<Collider>().enabled = false;
            Tint(go.GetComponent<Renderer>(), color);
        }

        private void Surface(string name, Vector3[] vertices, int rows, int cols, bool reverse, Color color, bool solid)
        {
            var triangles = new List<int>();
            for (int z = 0; z < rows - 1; z++)
            for (int x = 0; x < cols - 1; x++)
            {
                int a = z * cols + x, b = a + cols;
                if (!reverse) triangles.AddRange(new[] { a,b,a+1, a+1,b,b+1 });
                else triangles.AddRange(new[] { a,a+1,b, a+1,b+1,b });
            }
            var mesh = new Mesh { name = name };
            mesh.vertices = vertices; mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); meshes.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            Tint(go.AddComponent<MeshRenderer>(), color);
            if (solid) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private void Refresh()
        {
            if (pennants != null) pennants.SetActive(IsComplete);
            if (label != null) label.text = SampleCollected ? "Creekside sample recorded!"
                : IsComplete ? "Far-bank sample ahead" : "Creekside crossing\nPlace a Spring Span and walk across";
            if (samplePresentation != null) samplePresentation.SetCollected(SampleCollected);
        }

        public bool CollectSample()
        {
            if (!SampleAvailable) return false;
            if (motor == null) motor = FindAnyObjectByType<SplatMotor>();
            if (motor == null || !motor.IsGrounded ||
                Vector3.Distance(motor.transform.position, SampleTarget) > 3f) return false;
            ProgressSaveBridge.Ensure();
            var registry = SecretWonderRegistry.Ensure();
            SampleCollected = registry.TryClaim(SampleRewardId) || registry.HasClaimed(SampleRewardId);
            if (!SampleCollected) return false;
            Refresh();
            GameplayFeedback.Toast("Creekside sample: woven fibers spread weight across the span. Follow the bank back to the crossing.");
            return true;
        }

        private void Update()
        {
            if (IsComplete) return;
            if (motor == null && Time.time >= nextLookup)
            {
                nextLookup = Time.time + 1f;
                motor = FindAnyObjectByType<SplatMotor>();
                if (motor != null) controller = motor.GetComponent<CharacterController>();
                kit = FindAnyObjectByType<RainbowPortableCraftKit>();
            }
            if (motor == null || controller == null || kit == null || !motor.IsGrounded)
            { crossing = null; return; }
            var feet = motor.transform.position;
            feet.y = controller.bounds.min.y;
            var local = transform.InverseTransformPoint(feet);
            if (Mathf.Abs(local.x) > 2f || Mathf.Abs(local.z) > 3.4f
                || !Physics.Raycast(feet + Vector3.up * .2f, Vector3.down, out var hit, .8f,
                    ~0, QueryTriggerInteraction.Ignore))
            { crossing = null; return; }
            var bridge = hit.transform.GetComponentInParent<CraftBridgeContraption>();
            if (bridge == null || !bridge.IsDeployed || !kit.OwnsPlacement(bridge.transform))
            { crossing = null; return; }
            if (crossing != bridge)
            {
                crossing = bridge;
                entrySide = local.z < -1.5f ? -1f : local.z > 1.5f ? 1f : 0f;
            }
            if (entrySide == 0f)
                entrySide = local.z < -1.5f ? -1f : local.z > 1.5f ? 1f : 0f;
            if (entrySide != 0f && local.z * entrySide < -1.5f)
            {
                ProgressSaveBridge.Ensure();
                IsComplete = true;
                SecretWonderRegistry.Ensure().TryClaim(RewardId);
                Refresh();
                GameplayFeedback.Toast("Crossing complete! Collect the material sample on the far bank.");
            }
        }

        private void OnDestroy()
        {
            foreach (var mesh in meshes) if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }
    }

    public sealed class CreeksideSampleInteraction : Interactable
    {
        public RainbowPortableCrossing Owner;
        public override bool CanInteract => base.CanInteract && Owner != null && Owner.SampleAvailable;
        public override string DisplayPrompt => "Collect creekside material sample";
        protected override void HandleInteract(GameObject interactor) => Owner.CollectSample();
    }
}
