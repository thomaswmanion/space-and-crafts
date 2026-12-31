using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.VFX
{
    /// <summary>A brief workshop assembly flourish. All parts are visual only.</summary>
    public sealed class BoingAssemblyFlourish : MonoBehaviour
    {
        private const float Duration = 0.9f;
        private readonly Transform[] _tabs = new Transform[8];
        private LineRenderer _coil;
        private Material _material;
        private float _age;
        private Vector3 _origin;

        public static void Play(Vector3 position)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            var host = new GameObject("FX_BoingAssembly");
            var effect = host.AddComponent<BoingAssemblyFlourish>();
            effect._origin = position;
            effect._material = new Material(shader) { name = "Boing assembly paint" };
            effect._coil = host.AddComponent<LineRenderer>();
            effect._coil.useWorldSpace = true;
            effect._coil.positionCount = 81;
            effect._coil.widthMultiplier = 0.045f;
            effect._coil.sharedMaterial = effect._material;
            effect._coil.startColor = effect._coil.endColor = new Color(1f, 0.77f, 0.24f);
            effect._coil.shadowCastingMode = ShadowCastingMode.Off;
            effect._coil.receiveShadows = false;
            for (int i = 0; i < effect._tabs.Length; i++)
            {
                var tab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tab.name = "Paper fastening";
                var collider = tab.GetComponent<Collider>();
                if (collider != null) { collider.enabled = false; Destroy(collider); }
                tab.transform.SetParent(host.transform, false);
                var renderer = tab.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = effect._material;
                var tint = new MaterialPropertyBlock();
                tint.SetColor("_Color", i % 3 == 0 ? new Color(0.34f, 0.94f, 0.95f)
                    : i % 3 == 1 ? new Color(1f, 0.48f, 0.28f) : new Color(0.88f, 0.52f, 1f));
                renderer.SetPropertyBlock(tint);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                effect._tabs[i] = tab.transform;
            }
            effect.Draw(0f);
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_age >= Duration) { Destroy(gameObject); return; }
            Draw(_age / Duration);
        }

        private void Draw(float t)
        {
            var ease = Mathf.SmoothStep(0f, 1f, t);
            var radius = Mathf.Lerp(0.22f, 0.85f, ease);
            for (int i = 0; i < 81; i++)
            {
                var u = i / 80f;
                var angle = u * Mathf.PI * 8f + ease * Mathf.PI;
                _coil.SetPosition(i, _origin + new Vector3(Mathf.Cos(angle) * radius,
                    0.15f + u * 1.5f + ease * 0.45f, Mathf.Sin(angle) * radius));
            }
            _coil.widthMultiplier = 0.045f * (1f - t);
            for (int i = 0; i < _tabs.Length; i++)
            {
                var a = i * Mathf.PI * 2f / _tabs.Length + ease * 2f;
                var r = Mathf.Lerp(0.45f, 1.65f, ease);
                _tabs[i].position = _origin + new Vector3(Mathf.Cos(a) * r,
                    0.35f + Mathf.Sin(t * Mathf.PI) * 1.35f, Mathf.Sin(a) * r);
                _tabs[i].rotation = Quaternion.Euler(90f * t, a * Mathf.Rad2Deg, 140f * t);
                _tabs[i].localScale = new Vector3(0.12f, 0.035f, 0.18f) * (1f - t);
            }
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}

