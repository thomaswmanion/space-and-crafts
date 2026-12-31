using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Boing-powered ground presses unfurl the Castle's side-lane banners.</summary>
    public sealed class CastleBannerPress : MonoBehaviour
    {
        private static readonly Vector3[] Sites =
        {
            new Vector3(-6f, 0, 38f), new Vector3(-6f, 0, 40f),
            new Vector3(-6.1f, 0, 42.5f)
        };
        private readonly Transform[] _rings = new Transform[3];
        private readonly Renderer[] _lights = new Renderer[3];
        private readonly Transform[] _banners = new Transform[3];
        private readonly Vector3[] _points = new Vector3[3];
        private SplatMotor _motor;
        private LevelSession _session;
        private int _stage;
        public int CompletedStages => _stage;
        public int PoundLandingsForDiagnostics { get; private set; }
        public string LastRejectionForDiagnostics { get; private set; } = "No pound landing observed";
        public Vector3 SitePosition(int index) => _points[index];

        private static string Id(int index) => "arrival_castle_press_" + (index + 1);

        public static void Create(Transform parent)
        {
            if (parent.Find("CastleBannerPress") != null) return;
            var points = (Vector3[])Sites.Clone();
            for (var i = 0; i < points.Length; i++)
            {
                if (!TryPlacePress(points[i], out points[i]))
                {
                    Debug.LogWarning("[CastleBannerPress] No supported site near press " + (i + 1));
                    return;
                }
            }
            var root = new GameObject("CastleBannerPress");
            root.transform.SetParent(parent, true);
            var press = root.AddComponent<CastleBannerPress>();
            for (var i = 0; i < 3; i++)
            {
                press._points[i] = points[i];
                press.BuildSite(i, points[i]);
            }
            var registry = SecretWonderRegistry.Ensure();
            while (press._stage < 3 && registry.RestoreSavedClaim(Id(press._stage))) press._stage++;
            press.Refresh();
        }

        private static bool TryPlacePress(Vector3 preferred, out Vector3 point)
        {
            var offsets = new[] { Vector3.zero, Vector3.right * .7f, Vector3.left * .7f,
                Vector3.forward * .7f, Vector3.back * .7f, Vector3.right * 1.3f, Vector3.left * 1.3f };
            foreach (var offset in offsets)
            {
                if (Physics.Raycast(preferred + offset + Vector3.up * 12f, Vector3.down, out var hit,
                    24f, SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                    && hit.normal.y >= .75f)
                {
                    point = hit.point;
                    return true;
                }
            }
            point = preferred;
            return false;
        }

        private void Start()
        {
            _session = FindAnyObjectByType<LevelSession>();
            BindMotor();
        }

        private void Update()
        {
            if (_motor == null) BindMotor();
        }

        private void BindMotor()
        {
            _motor = FindAnyObjectByType<SplatMotor>();
            if (_motor != null) _motor.Landed += OnLanded;
        }

        private void OnDisable()
        {
            if (_motor != null) _motor.Landed -= OnLanded;
            _motor = null;
        }

        private void OnLanded()
        {
            if (_stage >= 3 || _motor == null || !_motor.IsGroundPounding) return;
            PoundLandingsForDiagnostics++;
            var offset = Vector3.ProjectOnPlane(_motor.transform.position - _points[_stage], Vector3.up);
            if (offset.sqrMagnitude > 1.15f * 1.15f
                || Mathf.Abs(_motor.transform.position.y - _points[_stage].y) > 1.4f)
            { LastRejectionForDiagnostics = "Outside press at " + _motor.transform.position; return; }
            if (_session == null) _session = FindAnyObjectByType<LevelSession>();
            if (_session == null || !_session.HasInvention("boing_o_matic"))
            {
                LastRejectionForDiagnostics = "Boing not found in active sessions";
                GameplayFeedback.Toast("Craft Boing at the workshop to power the banner presses.");
                return;
            }
            ProgressSaveBridge.Ensure();
            var registry = SecretWonderRegistry.Ensure();
            if (!registry.TryClaim(Id(_stage)) && !registry.HasClaimed(Id(_stage)))
            { LastRejectionForDiagnostics = "Could not record press"; return; }
            var completed = _stage++;
            Refresh();
            StartCoroutine(Stamp(completed));
            GameplayFeedback.Toast(_stage == 3 ? "Castle banners unfurled! The courtyard press is complete."
                : "Banner stamped! Ground-pound the next numbered press.");
        }

        private void BuildSite(int index, Vector3 point)
        {
            var root = new GameObject("BannerPress" + (index + 1)).transform;
            root.SetParent(transform, true);
            root.position = point;
            _rings[index] = new GameObject("PressFace").transform;
            _rings[index].SetParent(root, false);
            _rings[index].localPosition = Vector3.up * .055f;
            Piece(_rings[index], PrimitiveType.Cylinder, Vector3.zero,
                new Vector3(2.1f,.035f,2.1f), new Color(.48f,.29f,.16f));
            _lights[index] = Piece(_rings[index], PrimitiveType.Cylinder, Vector3.up * .035f,
                new Vector3(1.7f,.025f,1.7f), new Color(1,.74f,.25f));
            var label = new GameObject("PressNumber").transform;
            label.SetParent(root, false);
            label.localPosition = Vector3.up * 1.1f;
            var text = label.gameObject.AddComponent<TextMesh>();
            text.text = "BOING PRESS " + (index + 1);
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = .028f;
            text.fontSize = 48;
            text.color = new Color(1,.87f,.49f);
            _banners[index] = new GameObject("FoldedBanner").transform;
            _banners[index].SetParent(root, false);
            _banners[index].localPosition = new Vector3(0, 2f, .55f);
            Piece(_banners[index], PrimitiveType.Cube, Vector3.zero,
                new Vector3(1.5f,.1f,.1f), new Color(.54f,.3f,.15f));
            for (var j = 0; j < 3; j++)
                Piece(_banners[index], PrimitiveType.Cube, new Vector3((j-1)*.46f,-.42f,0),
                    new Vector3(.38f,.75f,.06f), Color.HSVToRGB((index*3+j)/9f, .72f, 1));
            Piece(root, PrimitiveType.Cylinder, new Vector3(0,1f,.55f),
                new Vector3(.08f,1f,.08f), new Color(.54f,.3f,.15f));
        }

        private void Refresh()
        {
            for (var i = 0; i < 3; i++)
            {
                if (_banners[i] != null) _banners[i].gameObject.SetActive(i < _stage);
                if (_lights[i] == null) continue;
                var block = new MaterialPropertyBlock();
                var c = i < _stage ? new Color(.27f,.82f,.68f) : i == _stage
                    ? new Color(1,.74f,.25f) : new Color(.49f,.52f,.69f);
                block.SetColor("_BaseColor", c);
                block.SetColor("_Color", c);
                _lights[i].SetPropertyBlock(block);
            }
        }

        private IEnumerator Stamp(int index)
        {
            var ring = _rings[index];
            var banner = _banners[index];
            if (ring == null || banner == null) yield break;
            for (var t = 0f; t < .65f; t += Time.deltaTime)
            {
                var a = Mathf.Clamp01(t / .65f);
                ring.localScale = new Vector3(1, 1 - .55f * Mathf.Sin(a * Mathf.PI), 1);
                banner.localScale = new Vector3(Mathf.Lerp(.1f, 1f, Mathf.SmoothStep(0,1,a)), 1, 1);
                yield return null;
            }
            ring.localScale = Vector3.one;
            banner.localScale = Vector3.one;
        }

        private static Renderer Piece(Transform parent, PrimitiveType type, Vector3 pos, Vector3 size, Color color)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = pos;
            obj.transform.localScale = size;
            var col = obj.GetComponent<Collider>();
            col.enabled = false;
            Destroy(col);
            var renderer = obj.GetComponent<Renderer>();
            if (RuntimeSurfaceMaterials.OpaqueTemplate != null)
                renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
            return renderer;
        }
    }
}
