using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.Core;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Ground-level route markers keep station order readable from land.</summary>
    public sealed class RainbowQuestGroundGuides : MonoBehaviour
    {
        private RainbowExpanseQuests quests;
        private readonly Renderer[,] rings = new Renderer[4, 3];
        private readonly Transform[,] arrows = new Transform[4, 3];
        private readonly int[] lastStage = { -1, -1, -1, -1 };
        private MaterialPropertyBlock colors;
        private Mesh ringMesh, arrowMesh;
        private SplatMotor player;
        private SplatInputReader input;
        private Camera view;
        private Texture2D signBackground;
        private GUIStyle signStyle;
        private float textScale = 1f, nextHintRefresh;
        private string cachedHint, cachedInstruction, cachedGroup;

        private void OnEnable()
        {
            textScale = AccessibilityPreferences.TextScale;
            AccessibilityPreferences.TextScaleChanged += OnTextScaleChanged;
        }

        private void OnDisable() => AccessibilityPreferences.TextScaleChanged -= OnTextScaleChanged;
        private void OnTextScaleChanged(float value) => textScale = value;

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowQuestGroundGuides") != null) return;
            var host = new GameObject("RainbowQuestGroundGuides");
            host.transform.SetParent(parent, true);
            host.AddComponent<RainbowQuestGroundGuides>().Build();
        }

        private void Build()
        {
            quests = FindAnyObjectByType<RainbowExpanseQuests>();
            if (quests == null) return;
            colors = new MaterialPropertyBlock();
            ringMesh = MakeRing();
            arrowMesh = MakeArrow();
            var material = RuntimeSurfaceMaterials.OpaqueTemplate;
            for (int r = 0; r < Mathf.Min(4, quests.RouteCount); r++)
            for (int i = 0; i < 3; i++)
            {
                var station = quests.RouteStation(r, i);
                if (station == null) continue;
                var root = new GameObject("Station ground guide").transform;
                root.SetParent(station.transform, false);
                root.localPosition = Vector3.up * .12f;
                var ring = new GameObject("Station guide ring");
                ring.transform.SetParent(root, false);
                if (Physics.Raycast(station.transform.position + Vector3.up * .18f, Vector3.down,
                        out var ground, 6f, ~0, QueryTriggerInteraction.Ignore))
                {
                    ring.transform.position = ground.point + ground.normal * .08f;
                    ring.transform.rotation = Quaternion.FromToRotation(Vector3.up, ground.normal);
                }
                ring.AddComponent<MeshFilter>().sharedMesh = ringMesh;
                rings[r,i] = ring.AddComponent<MeshRenderer>();
                if (material != null) rings[r,i].sharedMaterial = material;
                var arrow = new GameObject("Next station direction").transform;
                arrow.SetParent(root, false);
                arrows[r,i] = arrow;
                arrow.localPosition = Vector3.up * .10f;
                // A flat chevron beyond the station remains legible when approaching on foot.
                var mark = new GameObject("Ground direction chevron");
                mark.transform.SetParent(arrow, false);
                mark.AddComponent<MeshFilter>().sharedMesh = arrowMesh;
                var renderer = mark.AddComponent<MeshRenderer>();
                if (material != null) renderer.sharedMaterial = material;
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", new Color(1f,.85f,.38f));
                block.SetColor("_Color", new Color(1f,.85f,.38f));
                renderer.SetPropertyBlock(block);
            }
            Refresh();
        }

        private static Mesh MakeArrow()
        {
            // Two separate strokes form a broad, upward-facing arrow on the ground.
            var vertices = new Vector3[8];
            var triangles = new int[12];
            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? -1f : 1f;
                int v = side * 4;
                vertices[v] = new Vector3(sign * .72f, 0, -.35f);
                vertices[v+1] = new Vector3(0, 0, .38f);
                vertices[v+2] = new Vector3(0, 0, .08f);
                vertices[v+3] = new Vector3(sign * .72f, 0, -.65f);
                int t = side * 6;
                if (side == 0)
                {
                    triangles[t] = v; triangles[t+1] = v+1; triangles[t+2] = v+2;
                    triangles[t+3] = v; triangles[t+4] = v+2; triangles[t+5] = v+3;
                }
                else
                {
                    triangles[t] = v+2; triangles[t+1] = v+1; triangles[t+2] = v;
                    triangles[t+3] = v+3; triangles[t+4] = v+2; triangles[t+5] = v;
                }
            }
            var mesh = new Mesh { name = "Ground direction chevron" };
            mesh.vertices = vertices; mesh.triangles = triangles;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh MakeRing()
        {
            const int segments = 48;
            var vertices = new Vector3[segments * 2];
            var triangles = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                vertices[i*2] = d * 1.08f;
                vertices[i*2+1] = d * 1.28f;
                int n = (i+1) % segments;
                int t = i * 6;
                triangles[t] = i*2; triangles[t+1] = n*2; triangles[t+2] = i*2+1;
                triangles[t+3] = i*2+1; triangles[t+4] = n*2; triangles[t+5] = n*2+1;
            }
            var mesh = new Mesh { name = "Station guide ring" };
            mesh.vertices = vertices; mesh.triangles = triangles;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        private void OnDestroy()
        {
            if (ringMesh != null) Destroy(ringMesh);
            if (arrowMesh != null) Destroy(arrowMesh);
            if (signBackground != null) Destroy(signBackground);
        }

        private void OnGUI()
        {
            if (quests == null || Time.timeScale <= 0f) return;
            if (player == null)
            {
                player = FindAnyObjectByType<SplatMotor>();
                input = player != null ? player.GetComponent<SplatInputReader>() : null;
            }
            if (view == null) view = Camera.main;
            if (player == null || view == null) return;
            float best = 14f * 14f;
            int nearest = -1;
            Vector3 anchor = default;
            for (int r = 0; r < quests.RouteCount; r++)
            {
                int stage = quests.RouteStage(r);
                if (stage >= 3) continue;
                var station = quests.RouteStation(r, stage);
                if (station == null) continue;
                float distance = (station.transform.position - player.transform.position).sqrMagnitude;
                if (distance >= best) continue;
                var projected = view.WorldToViewportPoint(station.transform.position + Vector3.up * 3.5f);
                if (projected.z <= 0 || projected.x < 0 || projected.x > 1 || projected.y < 0 || projected.y > 1) continue;
                best = distance; nearest = r;
                anchor = projected;
            }
            if (nearest < 0) return;
            if (signBackground == null)
            {
                signBackground = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                signBackground.SetPixel(0, 0, new Color(.05f,.09f,.17f, .96f));
                signBackground.Apply();
                signStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, fontStyle = FontStyle.Bold };
                signStyle.normal.background = signBackground;
                signStyle.normal.textColor = new Color(1f,.85f,.45f);
            }
            float scale = Mathf.Min(Screen.width / 900f, Screen.height / 560f);
            if (scale <= 0) return;
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            string instruction = quests.RouteInstruction(nearest);
            string group = input != null ? input.ActiveBindingGroup : "Keyboard&Mouse";
            if (cachedHint == null || instruction != cachedInstruction || group != cachedGroup
                || Time.unscaledTime >= nextHintRefresh)
            {
                cachedInstruction = instruction; cachedGroup = group;
                cachedHint = RainbowActionPrompts.Hint(instruction, input);
                nextHintRefresh = Time.unscaledTime + .5f;
            }
            signStyle.fontSize = Mathf.RoundToInt(15f * textScale);
            float w = Screen.width / scale, h = Screen.height / scale;
            float width = Mathf.Min(360f * Mathf.Sqrt(textScale), w - 16f);
            float height = 44f * textScale;
            var rect = new Rect(Mathf.Clamp(anchor.x*w-width*.5f, 8f, w-width-8f),
                Mathf.Clamp((1f-anchor.y)*h-height-5f, 8f, h-height-8f), width, height);
            GUI.Label(rect, cachedHint, signStyle);
            GUI.matrix = old;
        }

        private void Update()
        {
            if (quests == null) return;
            for (int r = 0; r < Mathf.Min(4, quests.RouteCount); r++)
                if (lastStage[r] != quests.RouteStage(r)) { Refresh(); break; }
        }

        private void Refresh()
        {
            for (int r = 0; r < Mathf.Min(4, quests.RouteCount); r++)
            {
                int stage = quests.RouteStage(r);
                lastStage[r] = stage;
                for (int i = 0; i < 3; i++)
                {
                    if (rings[r,i] == null) continue;
                    var color = i == stage ? new Color(1f,.72f,.2f) :
                        i < stage ? new Color(.22f,.85f,.65f) : new Color(.38f,.43f,.56f);
                    colors.SetColor("_BaseColor", color);
                    colors.SetColor("_Color", color);
                    rings[r,i].SetPropertyBlock(colors);
                    var arrow = arrows[r,i];
                    if (arrow == null) continue;
                    arrow.gameObject.SetActive(i == stage && i < 2);
                    if (i == stage && i < 2)
                    {
                        var a = quests.RouteStation(r,i);
                        var b = quests.RouteStation(r,i+1);
                        if (a == null || b == null) continue;
                        var direction = b.transform.position - a.transform.position;
                        direction.y = 0;
                        if (direction.sqrMagnitude > .01f)
                        {
                            direction.Normalize();
                            var point = a.transform.position + direction * 2.25f;
                            if (Physics.Raycast(point + Vector3.up * 2f, Vector3.down,
                                    out var ground, 5f, ~0, QueryTriggerInteraction.Ignore))
                            {
                                arrow.position = ground.point + ground.normal * .10f;
                                arrow.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, ground.normal), ground.normal);
                            }
                            else
                            {
                                arrow.position = point + Vector3.up * .12f;
                                arrow.rotation = Quaternion.LookRotation(direction);
                            }
                        }
                    }
                }
            }
        }
    }
}
