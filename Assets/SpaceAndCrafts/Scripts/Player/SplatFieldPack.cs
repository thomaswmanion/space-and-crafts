using SpaceAndCrafts.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Player
{
    /// <summary>A small ribbon and paper pack carried on the authored Splat rig.</summary>
    public sealed class SplatFieldPack : MonoBehaviour
    {
        private Material _material;
        private Mesh _soft;
        private Mesh _spool;
        private Mesh _wrap;
        private Mesh _star;
        private readonly Mesh[] _straps = new Mesh[2];
        private Transform _spoolPivot;
        private Transform _flap;
        private SplatMotor _motor;
        private SplatAbilityController _abilities;
        private float _spoolSpeed;
        private float _flapAngle;

        public static void CreateFor(Transform player)
        {
            var visual = SplatMeshyVisualMode.ResolveVisual(player);
            if (visual == null) return;
            var skin = visual.GetComponentInChildren<SkinnedMeshRenderer>();
            if (skin == null) return;
            foreach (var bone in skin.bones)
            {
                if (bone == null || bone.name != "Body" || bone.Find("ART_SplatFieldPack") != null) continue;
                var root = new GameObject("ART_SplatFieldPack");
                root.transform.SetParent(bone, false);
                root.AddComponent<SplatFieldPack>().Build();
                return;
            }
        }

        private void Build()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return;
            _material = new Material(shader) { name = "Mat_Splat_FieldPack" };
            if (_material.HasProperty("_Smoothness")) _material.SetFloat("_Smoothness", 0.22f);
            _soft = OrganicMeshFactory.SoftBlob(3, 0.5f, 1f, 0.012f);
            _spool = OrganicMeshFactory.LathedProfile(new[]
            {
                new Vector2(0f, -0.5f), new Vector2(0.48f, -0.5f), new Vector2(0.48f, -0.39f),
                new Vector2(0.25f, -0.32f), new Vector2(0.25f, 0.32f),
                new Vector2(0.48f, 0.39f), new Vector2(0.48f, 0.5f), new Vector2(0f, 0.5f)
            }, 24, "Splat_PaperSpool");
            _wrap = OrganicMeshFactory.Torus(0.45f, 0.10f, 24, 8);
            var navy = new Color(0.13f, 0.09f, 0.32f);
            var teal = new Color(0.08f, 0.53f, 0.56f);
            var mint = new Color(0.23f, 0.88f, 0.76f);
            var gold = new Color(1f, 0.68f, 0.24f);
            // The flat back sits against the body and the flap faces outward.
            Piece(_soft, new Vector3(0f, 0.25f, -0.49f), new Vector3(0.53f, 0.46f, 0.24f), navy);
            _flap = Piece(_soft, new Vector3(0f, 0.36f, -0.59f), new Vector3(0.44f, 0.24f, 0.11f), teal);
            _star = MakeStar();
            var badge = Piece(_star, new Vector3(0f, 0.36f, -0.66f), new Vector3(0.12f, 0.12f, 0.035f), gold);
            badge.SetParent(_flap, true);
            // Small stitch marks follow the flap as the pack responds to motion.
            for (var i = -3; i <= 3; i++)
            {
                var stitch = Piece(_soft, new Vector3(i * 0.075f, 0.42f + 0.025f * (1f - Mathf.Abs(i) / 3f), -0.641f),
                    new Vector3(0.035f, 0.014f, 0.018f), gold);
                stitch.SetParent(_flap, true);
            }
            var pivot = new GameObject("PaperSpoolPivot");
            _spoolPivot = pivot.transform;
            _spoolPivot.SetParent(transform, false);
            _spoolPivot.localPosition = new Vector3(0f, 0.13f, -0.65f);
            var spool = Piece(_spool, new Vector3(0f, 0.13f, -0.65f),
                new Vector3(0.15f, 0.34f, 0.15f), new Color(0.84f, 0.49f, 0.23f));
            spool.localRotation = Quaternion.Euler(0f, 0f, 90f);
            spool.SetParent(_spoolPivot, true);
            var spoolTab = Piece(_soft, new Vector3(0.12f, 0.13f, -0.72f),
                new Vector3(0.075f, 0.055f, 0.035f), gold);
            spoolTab.SetParent(_spoolPivot, true);
            for (var i = -1; i <= 1; i++)
            {
                var wrap = Piece(_wrap, new Vector3(i * 0.065f, 0.13f, -0.65f),
                    new Vector3(0.085f, 0.085f, 0.085f), mint);
                wrap.localRotation = Quaternion.Euler(0f, 0f, 90f);
                wrap.SetParent(_spoolPivot, true);
            }
            for (var i = 0; i < 2; i++)
            {
                var side = i == 0 ? -1f : 1f;
                _straps[i] = OrganicMeshFactory.TubeAlongPath(new[]
                {
                    new Vector3(side * 0.19f, 0.39f, -0.50f),
                    new Vector3(side * 0.30f, 0.45f, -0.29f),
                    new Vector3(side * 0.43f, 0.32f, -0.04f),
                    new Vector3(side * 0.40f, 0.15f, 0.15f)
                }, 0.024f, 8, "Splat_PackStrap");
                Piece(_straps[i], Vector3.zero, Vector3.one, teal);
            }
            _motor = GetComponentInParent<SplatMotor>();
            _abilities = GetComponentInParent<SplatAbilityController>();
        }

        // A raised five-point brass badge, facing away from the player's back.
        private static Mesh MakeStar()
        {
            var vertices = new Vector3[22];
            var triangles = new System.Collections.Generic.List<int>();
            vertices[0] = new Vector3(0f, 0f, -1f);
            vertices[11] = new Vector3(0f, 0f, 1f);
            for (int i = 0; i < 10; i++)
            {
                float angle = Mathf.PI * (0.5f + i * 0.2f);
                float radius = (i & 1) == 0 ? 1f : 0.44f;
                var point = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, -0.5f);
                vertices[i + 1] = point;
                point.z = 0.5f;
                vertices[i + 12] = point;
            }
            for (int i = 0; i < 10; i++)
            {
                int a = i + 1, b = (i + 1) % 10 + 1;
                triangles.AddRange(new[] { 0, b, a, 11, a + 11, b + 11,
                    a, b, a + 11, b, b + 11, a + 11 });
            }
            var mesh = new Mesh { name = "Splat_BrassStar" };
            mesh.vertices = vertices;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void LateUpdate()
        {
            if (_spoolPivot == null || _motor == null) return;
            var travel = Mathf.Clamp01(_motor.LastAppliedPlanarVelocity.magnitude / 6f);
            var ability = _abilities != null && (_abilities.IsInvisible || _abilities.IsPhased);
            var dt = Time.deltaTime;
            _spoolSpeed = Mathf.Lerp(_spoolSpeed, ability ? 300f : travel * 100f,
                1f - Mathf.Exp(-8f * dt));
            _spoolPivot.Rotate(Vector3.right, _spoolSpeed * dt, Space.Self);
            var targetFlap = !_motor.IsGrounded ? -4f : travel * 2f;
            _flapAngle = Mathf.Lerp(_flapAngle, targetFlap, 1f - Mathf.Exp(-10f * dt));
            if (_flap != null) _flap.localRotation = Quaternion.Euler(_flapAngle, 0f, 0f);
        }

        private Transform Piece(Mesh mesh, Vector3 position, Vector3 scale, Color color)
        {
            var part = new GameObject("PackDetail");
            part.transform.SetParent(transform, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
            renderer.SetPropertyBlock(block, 0);
            return part.transform;
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
            if (_soft != null) Destroy(_soft);
            if (_spool != null) Destroy(_spool);
            if (_wrap != null) Destroy(_wrap);
            if (_star != null) Destroy(_star);
            foreach (var strap in _straps) if (strap != null) Destroy(strap);
        }
    }
}
