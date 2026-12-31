using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Water three paper blooms in sequence to restore the meadow garden.</summary>
    public sealed class RainbowWaterGarden : MonoBehaviour
    {
        public const string WonderId = "arrival_water_garden";
        private readonly RainbowGardenBloom[] _blooms = new RainbowGardenBloom[3];
        private int _next;
        public int NextBloom => _next;

        public static RainbowWaterGarden Create(Transform parent, Vector3 first, Vector3 second, Vector3 third)
        {
            var existing = parent.Find("RainbowWaterGarden");
            if (existing != null) return existing.GetComponent<RainbowWaterGarden>();
            var root = new GameObject("RainbowWaterGarden");
            root.transform.SetParent(parent, true);
            var garden = root.AddComponent<RainbowWaterGarden>();
            var positions = new[] { first, second, third };
            for (var i = 0; i < 3; i++)
            {
                var go = new GameObject("GardenBloom" + (i + 1));
                go.transform.SetParent(root.transform, true);
                go.transform.position = positions[i];
                var bloom = go.AddComponent<RainbowGardenBloom>();
                bloom.Configure(garden, i);
                garden._blooms[i] = bloom;
            }
            if (SecretWonderRegistry.Ensure().RestoreSavedClaim(WonderId))
                garden._next = 3;
            garden.Refresh();
            return garden;
        }

        public bool Water(int index)
        {
            if (index != _next || _next >= 3) return false;
            _next++;
            if (_next < 3) LocalPlayClock.BeginOptionalActivity(WonderId, _blooms[_next].transform.position);
            Refresh();
            GameplayFeedback.Toast(_next == 3 ? "Rainbow garden restored!" : "Bloom watered! Follow the next gold bloom.");
            if (_next == 3)
            {
                ProgressSaveBridge.Ensure();
                SecretWonderRegistry.Ensure().TryClaim(WonderId);
                LocalPlayClock.CompleteOptionalActivity(WonderId);
            }
            return true;
        }

        private void Refresh()
        {
            for (var i = 0; i < 3; i++)
                if (_blooms[i] != null) _blooms[i].SetState(i < _next ? 2 : i == _next ? 1 : 0);
        }
    }

    public sealed class RainbowGardenBloom : MonoBehaviour, IWaterReactiveCraft
    {
        private RainbowWaterGarden _garden;
        private int _index, _state;
        private Transform _flower;
        private Renderer _center;
        private MaterialPropertyBlock _properties;
        private TextMesh _number;
        private Camera _camera;
        private float _nextHintAt;

        public void Configure(RainbowWaterGarden garden, int index)
        {
            _garden = garden;
            _index = index;
            var hit = gameObject.AddComponent<SphereCollider>();
            hit.center = Vector3.up * 1.2f;
            hit.radius = 0.5f;
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .08f, new Vector3(.58f,.08f,.58f), new Color(.45f,.27f,.15f));
            Piece(transform, PrimitiveType.Cylinder, Vector3.up * .59f, new Vector3(.08f,.53f,.08f), new Color(.24f,.64f,.31f));
            _flower = new GameObject("PaperPetals").transform;
            _flower.SetParent(transform, false);
            _flower.localPosition = Vector3.up * 1.25f;
            for (var i = 0; i < 6; i++)
            {
                var arm = new GameObject("Fold").transform;
                arm.SetParent(_flower, false);
                arm.localRotation = Quaternion.Euler(0, 0, i * 60);
                Piece(arm, PrimitiveType.Sphere, Vector3.up * .38f, new Vector3(.25f,.43f,.13f),
                    Color.HSVToRGB((i / 6f + index * .13f) % 1f, .68f, 1f));
            }
            _center = Piece(_flower, PrimitiveType.Sphere, Vector3.zero, Vector3.one * .3f, Color.yellow);
            _properties = new MaterialPropertyBlock();
            var marker = new GameObject("BloomNumber");
            marker.transform.SetParent(transform, false);
            marker.transform.localPosition = Vector3.up * 2.25f;
            _number = marker.AddComponent<TextMesh>();
            _number.text = (index + 1).ToString();
            _number.anchor = TextAnchor.MiddleCenter;
            _number.alignment = TextAlignment.Center;
            _number.fontSize = 48;
            _number.characterSize = 0.025f;
            _camera = Camera.main;
        }

        private static Renderer Piece(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = pos;
            obj.transform.localScale = scale;
            var col = obj.GetComponent<Collider>();
            if (col != null) { col.enabled = false; Destroy(col); }
            var renderer = obj.GetComponent<Renderer>();
            if (SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate != null)
                renderer.sharedMaterial = SpaceAndCrafts.Rendering.RuntimeSurfaceMaterials.OpaqueTemplate;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
            return renderer;
        }

        public void SetState(int state)
        {
            _state = state;
            if (_center == null) return;
            _center.GetPropertyBlock(_properties);
            var color = state == 2 ? Color.cyan : state == 1 ? Color.yellow : new Color(.35f,.3f,.25f);
            _properties.SetColor("_BaseColor", color);
            _properties.SetColor("_Color", color);
            _center.SetPropertyBlock(_properties);
            if (_number != null) _number.color = color;
        }

        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
        {
            if (_garden == null || _state == 2) return false;
            if (_state == 0 && Time.time >= _nextHintAt)
            {
                _nextHintAt = Time.time + 2f;
                GameplayFeedback.Toast("Water the gold bloom first.");
            }
            return _garden.Water(_index);
        }

        private void Update()
        {
            if (_flower == null) return;
            if (_camera == null) _camera = Camera.main;
            if (_number != null && _camera != null)
                _number.transform.rotation = Quaternion.LookRotation(_number.transform.position - _camera.transform.position);
            _flower.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * 1.7f + _index) * 12f,
                _state == 1 ? Mathf.Sin(Time.time * 3f) * 7f : 0f);
        }
    }
}
