using SpaceAndCrafts.Core;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Fold three meadow signs in order to reveal a paper map of the trail.</summary>
    public sealed class MeadowFoldTrail : MonoBehaviour
    {
        public const string RewardId = "arrival_meadow_fold_map";
        private readonly MeadowFoldSign[] _signs = new MeadowFoldSign[3];
        private int _next;
        public int FoldedCount => _next;

        public static void Create(Transform parent, Vector3 first, Vector3 second, Vector3 third)
        {
            if (parent.Find("MeadowFoldTrail") != null) return;
            var root = new GameObject("MeadowFoldTrail");
            root.transform.SetParent(parent, false);
            var trail = root.AddComponent<MeadowFoldTrail>();
            var positions = new[] { first, second, third };
            for (var i = 0; i < 3; i++)
            {
                var sign = new GameObject("FoldSign" + (i + 1));
                sign.SetActive(false);
                sign.transform.SetParent(root.transform, true);
                sign.transform.position = positions[i];
                var approach = i == 0 ? positions[0] - Vector3.forward * 3f : positions[i - 1];
                var facing = Vector3.ProjectOnPlane(positions[i] - approach, Vector3.up);
                if (facing.sqrMagnitude > 0.01f) sign.transform.rotation = Quaternion.LookRotation(facing);
                var component = sign.AddComponent<MeadowFoldSign>();
                component.Configure(trail, i);
                trail._signs[i] = component;
                sign.SetActive(true);
            }
            if (SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId))
                trail._next = 3;
            trail.Refresh();
        }

        public void Fold(int index)
        {
            if (index != _next || _next >= 3) return;
            _next++;
            if (_next < 3) LocalPlayClock.BeginOptionalActivity(RewardId, _signs[_next].transform.position);
            Refresh();
            if (_next == 3)
            {
                ProgressSaveBridge.Ensure();
                SecretWonderRegistry.Ensure().TryClaim(RewardId);
                LocalPlayClock.CompleteOptionalActivity(RewardId);
                GameplayFeedback.Toast("Meadow map unfolded! Discovery recorded.");
            }
            else GameplayFeedback.Toast("Fold complete! Follow the next gold sign.");
        }

        private void Refresh()
        {
            for (var i = 0; i < _signs.Length; i++)
                if (_signs[i] != null) _signs[i].SetState(i < _next ? 2 : i == _next ? 1 : 0);
        }
    }

    public sealed class MeadowFoldSign : Interactable
    {
        private MeadowFoldTrail _trail;
        private int _index, _state;
        private Transform _leaf;
        private Renderer _badge;
        private MaterialPropertyBlock _properties;
        public override bool CanInteract => base.CanInteract && _state != 2;
        public override string DisplayPrompt => _state == 2 ? "Folded" : _state == 1
            ? "Fold meadow sign " + (_index + 1) : "Fold sign " + _index + " first";

        public void Configure(MeadowFoldTrail trail, int index)
        {
            _trail = trail;
            _index = index;
            var col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.center = Vector3.up * 0.9f;
            col.radius = 1.1f;
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * 0.08f, new Vector3(.52f,.08f,.52f), new Color(.42f,.25f,.14f));
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .75f, new Vector3(.09f,.7f,.09f), new Color(.57f,.34f,.17f));
            var hinge = new GameObject("PaperHinge").transform;
            hinge.SetParent(transform, false);
            hinge.localPosition = Vector3.up * 1.48f;
            _leaf = hinge;
            _badge = Piece(hinge, PrimitiveType.Cube, Vector3.up * .32f, new Vector3(.8f,.62f,.09f), new Color(.95f,.68f,.28f));
            var label = new GameObject("FoldNumber").transform;
            label.SetParent(hinge, false);
            label.localPosition = new Vector3(0f,.32f,-.065f);
            var text = label.gameObject.AddComponent<TextMesh>();
            text.text = (index + 1).ToString();
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = .035f;
            text.fontSize = 48;
            text.color = new Color(.22f,.13f,.34f);
            _properties = new MaterialPropertyBlock();
        }

        public void SetState(int state)
        {
            _state = state;
            if (_leaf != null) _leaf.localRotation = Quaternion.Euler(state == 2 ? -65f : 0f, 0f, 0f);
            if (_badge == null || _properties == null) return;
            var color = state == 2 ? new Color(.32f,.82f,.61f) : state == 1
                ? new Color(1f,.75f,.23f) : new Color(.55f,.57f,.72f);
            _properties.SetColor("_BaseColor", color);
            _properties.SetColor("_Color", color);
            _badge.SetPropertyBlock(_properties);
        }

        protected override void HandleInteract(GameObject interactor)
        {
            if (_state == 1) _trail.Fold(_index);
            else GameplayFeedback.Toast(DisplayPrompt);
        }

        private static Renderer Piece(Transform parent, PrimitiveType type, Vector3 position, Vector3 size, Color color)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = size;
            var col = obj.GetComponent<Collider>();
            if (col != null) { col.enabled = false; Destroy(col); }
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color);
            properties.SetColor("_Color", color);
            var renderer = obj.GetComponent<Renderer>();
            if (SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate != null)
                renderer.sharedMaterial = SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate;
            renderer.SetPropertyBlock(properties);
            return renderer;
        }
    }
}
