using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Grounded signs at the central hub pointing toward the outer land and Castle.</summary>
    public sealed class RainbowJunctionSigns : MonoBehaviour
    {
        private Material material;
        private Material labelMaterial;
        private Font labelFont;
        private Mesh mesh;
        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowJunctionSigns") != null) return;
            var host = new GameObject("RainbowJunctionSigns");
            host.transform.SetParent(parent, true);
            host.AddComponent<RainbowJunctionSigns>().Build();
        }
        private void Build()
        {
            // The west connector and the Castle footbridge diverge here.
            var pos = new Vector3(-11f, 0f, 29.5f);
            if (!Physics.Raycast(pos + Vector3.up * 25f, Vector3.down, out var hit, 60f,
                SpaceAndCrafts.Player.SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                || hit.normal.y < .72f) return;
            transform.position = hit.point;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            material = new Material(shader);
            labelFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var textShader = Resources.Load<Shader>("Rendering/WorldSignText");
            if (labelFont != null && textShader != null)
            {
                labelMaterial = new Material(textShader);
                labelMaterial.mainTexture = labelFont.material.mainTexture;
                Font.textureRebuilt += RefreshFont;
            }
            var verts = new System.Collections.Generic.List<Vector3>();
            var colors = new System.Collections.Generic.List<Color>();
            var tris = new System.Collections.Generic.List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c, Color col)
            {
                int n = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                colors.Add(col); colors.Add(col); colors.Add(col);
                tris.Add(n); tris.Add(n+1); tris.Add(n+2);
            }
            void Board(float y, Vector3 direction, Color color, string name)
            {
                var center = Vector3.up * y;
                var normal = Vector3.Cross(direction, Vector3.up).normalized;
                var outline = new[] {
                    center - direction * .7f - Vector3.up * .19f,
                    center + direction * .48f - Vector3.up * .19f,
                    center + direction * .48f - Vector3.up * .29f,
                    center + direction * .88f,
                    center + direction * .48f + Vector3.up * .29f,
                    center + direction * .48f + Vector3.up * .19f,
                    center - direction * .7f + Vector3.up * .19f
                };
                for (int side = -1; side <= 1; side += 2)
                {
                    var offset = normal * (.055f * side);
                    Tri(outline[0]+offset, outline[1]+offset, outline[5]+offset, color);
                    Tri(outline[0]+offset, outline[5]+offset, outline[6]+offset, color);
                    Tri(outline[2]+offset, outline[3]+offset, outline[4]+offset, color);
                    var label = new GameObject(name + " label").transform;
                    label.SetParent(transform, false);
                    label.localPosition = center - direction * .10f + offset * 1.12f;
                    label.localRotation = Quaternion.LookRotation(-normal * side, Vector3.up);
                    var text = label.gameObject.AddComponent<TextMesh>();
                    text.text = name;
                    if (labelFont != null) text.font = labelFont;
                    text.fontSize = 48;
                    text.characterSize = .025f;
                    text.anchor = TextAnchor.MiddleCenter;
                    text.alignment = TextAlignment.Center;
                    text.color = new Color(.12f,.08f,.04f);
                    var labelRenderer = label.GetComponent<Renderer>();
                    if (labelMaterial != null) labelRenderer.sharedMaterial = labelMaterial;
                    // Keep lettering on the face of the arrow, clear of its tip.
                    var bounds = labelRenderer.bounds;
                    float width = Mathf.Abs(Vector3.Dot(bounds.size, new Vector3(
                        Mathf.Abs(direction.x), 0f, Mathf.Abs(direction.z))));
                    if (width > .95f || bounds.size.y > .30f)
                        label.localScale = Vector3.one * Mathf.Min(1f,
                            .95f / Mathf.Max(.001f, width), .30f / Mathf.Max(.001f, bounds.size.y));
                }
                for (int i = 0; i < outline.Length; i++)
                {
                    int j = (i + 1) % outline.Length;
                    var a = normal * .055f;
                    Tri(outline[i]-a, outline[j]-a, outline[j]+a, color);
                    Tri(outline[i]-a, outline[j]+a, outline[i]+a, color);
                }
            }
            var outer = new Vector3(-16f - pos.x,0,31f - pos.z).normalized;
            var castle = new Vector3(-7f - pos.x,0,36f - pos.z).normalized;
            Board(1.8f, outer, new Color(.98f,.68f,.24f), "Ribbon Landing");
            Board(1.35f, castle, new Color(.30f,.85f,.70f), "Castle");
            var wood = new Color(.44f,.25f,.13f);
            Tri(new Vector3(-.06f,0,0),new Vector3(.06f,0,0),new Vector3(.06f,1.9f,0),wood);
            Tri(new Vector3(-.06f,0,0),new Vector3(.06f,1.9f,0),new Vector3(-.06f,1.9f,0),wood);
            mesh = new Mesh { name = "Hub direction boards" };
            mesh.SetVertices(verts); mesh.SetColors(colors); mesh.SetTriangles(tris,0); mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
        private void RefreshFont(Font font)
        {
            if (font == labelFont && labelMaterial != null)
                labelMaterial.mainTexture = font.material.mainTexture;
        }
        private void OnDestroy()
        {
            Font.textureRebuilt -= RefreshFont;
            if (labelMaterial != null) Destroy(labelMaterial);
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }
    }
}
