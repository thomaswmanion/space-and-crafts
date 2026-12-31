using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Fold and thread a giant paper kite at the meadow's eastern ridge.</summary>
    public sealed class MeadowKiteExcursion : MonoBehaviour
    {
        public const string RewardId = "arrival_meadow_kite";
        private readonly MeadowKiteStation[] _stations = new MeadowKiteStation[3];
        private Transform _kite;
        private LevelSession _session;
        private int _stage;
        private bool _ready;

        public static bool Create(Transform parent)
        {
            var existing = parent.Find("MeadowKiteExcursion");
            if (existing != null) return true;
            var samples = new[] { new Vector3(13, 0, 5), new Vector3(18, 0, 9),
                new Vector3(20, 0, 14), new Vector3(16, 0, 18) };
            for (var i = 0; i < samples.Length; i++)
                if (!Ground(ref samples[i])) return false;
            // Require a continuous walkable approach and return along the ridge.
            var previous = new Vector3(10, 0, 5);
            if (!Ground(ref previous)) return false;
            foreach (var point in samples)
            {
                var start = previous;
                var count = Mathf.CeilToInt(Vector3.Distance(start, point) / .7f);
                for (var j = 1; j <= count; j++)
                {
                    var p = Vector3.Lerp(start, point, j / (float)count);
                    if (!Ground(ref p) || Mathf.Abs(p.y - previous.y) > .65f) return false;
                    previous = p;
                }
            }
            var host = new GameObject("MeadowKiteExcursion");
            host.transform.SetParent(parent, true);
            var activity = host.AddComponent<MeadowKiteExcursion>();
            for (var i = 0; i < 3; i++)
            {
                var node = new GameObject("KiteWork" + (i + 1));
                node.SetActive(false);
                node.transform.SetParent(host.transform, true);
                node.transform.position = samples[i + 1];
                activity._stations[i] = node.AddComponent<MeadowKiteStation>();
                activity._stations[i].Configure(activity, i);
                node.SetActive(true);
            }
            activity._kite = new GameObject("FoldedMeadowKite").transform;
            activity._kite.SetParent(host.transform, true);
            activity._kite.position = samples[3] + Vector3.up * 1.65f;
            activity.BuildKite();
            activity._stage = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId) ? 3 : 0;
            if (activity._stage == 3) activity._kite.position += Vector3.up * 1.4f;
            activity.Refresh();
            return true;
        }

        private static bool Ground(ref Vector3 p)
        {
            if (!Physics.Raycast(new Vector3(p.x, 14, p.z), Vector3.down, out var hit, 32,
                    SpaceAndCrafts.Player.SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                || hit.normal.y < .75f) return false;
            p.y = hit.point.y;
            return true;
        }

        private void Start()
        {
            _session = FindAnyObjectByType<LevelSession>();
            _ready = true;
        }

        private void Update()
        {
            if (_session == null) _session = FindAnyObjectByType<LevelSession>();
            if (_stage == 3 && _kite != null)
                _kite.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * 1.7f) * 9f, 0);
        }

        public string Prompt(int index)
        {
            if (index < _stage) return "Kite step finished";
            if (index > _stage) return "Finish kite step " + (_stage + 1);
            return index == 0 ? "Fold kite paper" : index == 1 ? "Spin the pinwheel folds" : "Thread the ribbon bridge weave";
        }

        public bool IsFinished(int index) => index < _stage;

        public void Work(int index)
        {
            if (!_ready || index != _stage) return;
            if (index == 1 && (_session == null || !_session.HasInvention("craft_pinwheel_boost")))
            { GameplayFeedback.Toast("Craft the meadow pinwheel first."); return; }
            if (index == 2 && (_session == null || !_session.HasInvention("craft_ribbon_bridge")))
            { GameplayFeedback.Toast("Craft the ribbon bridge first."); return; }
            _stage++;
            if (_stage < 3) LocalPlayClock.BeginOptionalActivity(RewardId, _stations[_stage].transform.position);
            Refresh();
            if (_stage == 3)
            {
                ProgressSaveBridge.Ensure();
                SecretWonderRegistry.Ensure().TryClaim(RewardId);
                LocalPlayClock.CompleteOptionalActivity(RewardId);
                StartCoroutine(Launch());
                GameplayFeedback.Toast("Meadow kite woven! Discovery recorded. Return to the trail.");
            }
            else GameplayFeedback.Toast("Kite folded! Follow the next numbered workbench.");
        }

        private void Refresh()
        {
            for (var i = 0; i < _stations.Length; i++)
                if (_stations[i] != null) _stations[i].SetState(i < _stage ? 2 : i == _stage ? 1 : 0);
            if (_kite != null)
            {
                _kite.gameObject.SetActive(_stage > 0);
                _kite.localScale = Vector3.one * Mathf.Lerp(.35f, 1f, _stage / 3f);
            }
        }

        private IEnumerator Launch()
        {
            if (_kite == null) yield break;
            var start = _kite.position;
            for (var t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                _kite.position = start + Vector3.up * (Mathf.SmoothStep(0, 1, t / 1.2f) * 1.4f);
                yield return null;
            }
            if (_kite != null) _kite.position = start + Vector3.up * 1.4f;
        }

        private void BuildKite()
        {
            var colors = new[] { new Color(1,.38f,.3f), new Color(1,.76f,.24f),
                new Color(.27f,.82f,.68f), new Color(.55f,.45f,1) };
            for (var i = 0; i < 4; i++)
            {
                var rib = new GameObject("PaperFold").transform;
                rib.SetParent(_kite, false);
                rib.localRotation = Quaternion.Euler(0, 0, i * 90);
                Piece(rib, new Vector3(.44f,.44f,0), new Vector3(.83f,.83f,.065f),
                    colors[i], Quaternion.Euler(0,0,45));
            }
            for (var i = 0; i < 3; i++)
                Piece(_kite, new Vector3(0,-1.05f-i*.27f,0), new Vector3(.26f,.14f,.055f),
                    colors[i], Quaternion.Euler(0,0,20));
        }

        internal static Renderer Piece(Transform parent, Vector3 pos, Vector3 scale, Color color,
            Quaternion rotation)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = pos;
            obj.transform.localRotation = rotation;
            obj.transform.localScale = scale;
            var collider = obj.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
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

    public sealed class MeadowKiteStation : Interactable
    {
        private MeadowKiteExcursion _activity;
        private int _index;
        private int _state;
        private Renderer _badge;
        public override string DisplayPrompt => _activity != null ? _activity.Prompt(_index) : "Kite workbench";
        public override bool CanInteract => base.CanInteract && _state != 2;

        public void Configure(MeadowKiteExcursion activity, int index)
        {
            _activity = activity;
            _index = index;
            var col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.center = Vector3.up * .8f;
            col.radius = .9f;
            MeadowKiteExcursion.Piece(transform, Vector3.up * .32f, new Vector3(.18f,.64f,.18f),
                new Color(.52f,.29f,.14f), Quaternion.identity);
            _badge = MeadowKiteExcursion.Piece(transform, Vector3.up * .84f,
                new Vector3(.85f,.14f,.7f), new Color(1,.75f,.24f), Quaternion.identity);
            var label = new GameObject("StepNumber").transform;
            label.SetParent(transform, false);
            label.localPosition = Vector3.up * 1.4f;
            var text = label.gameObject.AddComponent<TextMesh>();
            text.text = "KITE " + (index + 1);
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 48;
            text.characterSize = .025f;
            text.color = new Color(1,.88f,.53f);
        }

        public void SetState(int state)
        {
            _state = state;
            if (_badge == null) return;
            var block = new MaterialPropertyBlock();
            var color = state == 2 ? new Color(.27f,.82f,.67f) : state == 1
                ? new Color(1,.75f,.24f) : new Color(.52f,.53f,.7f);
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            _badge.SetPropertyBlock(block);
        }

        protected override void HandleInteract(GameObject interactor) => _activity?.Work(_index);
    }
}
