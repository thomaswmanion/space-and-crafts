using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Survey the creek from the lookout to record a permanent discovery.</summary>
    public sealed class CreekSurveyStation : Interactable
    {
        public const string RewardId = "arrival_creek_survey";
        private bool _recorded;
        private Transform _dial;
        private Transform _needle;

        public override bool CanInteract => base.CanInteract && !_recorded;
        public override string DisplayPrompt => _recorded ? "Creek survey recorded" : "Survey the creek";

        public static void Create(Transform parent)
        {
            if (parent.Find("CreekSurveyStation") != null) return;
            var lookout = parent.Find("CraftCreekLookout");
            if (lookout == null || !Physics.Raycast(new Vector3(10f, 12f, 25.2f), Vector3.down,
                    out var hit, 28f, SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)
                || !hit.collider.transform.IsChildOf(lookout)) return;
            var root = new GameObject("CreekSurveyStation");
            root.SetActive(false);
            root.transform.SetParent(parent, true);
            root.transform.position = hit.point + Vector3.right * .65f;
            var station = root.AddComponent<CreekSurveyStation>();
            station.Build();
            root.SetActive(true);
        }

        private void Build()
        {
            var col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.center = Vector3.up * .85f;
            col.radius = .85f;
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .38f,
                new Vector3(.16f,.38f,.16f), new Color(.48f,.28f,.14f));
            _dial = new GameObject("SurveyDial").transform;
            _dial.SetParent(transform, false);
            _dial.localPosition = Vector3.up * .83f;
            Piece(_dial, PrimitiveType.Cylinder, Vector3.zero, new Vector3(.42f,.07f,.42f),
                new Color(.92f,.69f,.27f));
            _needle = new GameObject("CompassNeedle").transform;
            _needle.SetParent(_dial, false);
            _needle.localPosition = Vector3.up * .1f;
            Piece(_needle, PrimitiveType.Cube, Vector3.forward * .12f,
                new Vector3(.08f,.055f,.45f), new Color(.2f,.78f,.66f));
            _recorded = SecretWonderRegistry.Ensure().RestoreSavedClaim(RewardId);
            if (_recorded) _needle.localRotation = Quaternion.Euler(0, 65, 0);
        }

        protected override void HandleInteract(GameObject interactor)
        {
            if (_recorded) return;
            ProgressSaveBridge.Ensure();
            var registry = SecretWonderRegistry.Ensure();
            if (!registry.TryClaim(RewardId))
            {
                _recorded = registry.HasClaimed(RewardId);
                if (_recorded && _needle != null) _needle.localRotation = Quaternion.Euler(0, 65, 0);
                return;
            }
            _recorded = true;
            StartCoroutine(Sweep());
            GameplayFeedback.Toast("Creek surveyed! Lookout discovery recorded.");
        }

        private IEnumerator Sweep()
        {
            var elapsed = 0f;
            while (elapsed < 1.2f && _needle != null)
            {
                elapsed += Time.deltaTime;
                _needle.localRotation = Quaternion.Euler(0, 425f * Mathf.SmoothStep(0, 1, elapsed / 1.2f), 0);
                yield return null;
            }
            if (_needle != null) _needle.localRotation = Quaternion.Euler(0, 65, 0);
        }

        private static void Piece(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = pos;
            obj.transform.localScale = scale;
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
        }
    }
}
