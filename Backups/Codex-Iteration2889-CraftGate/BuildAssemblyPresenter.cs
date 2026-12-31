using System.Collections;
using System.Collections.Generic;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Audio;
using SpaceAndCrafts.Cameras;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Crafting
{
    /// <summary>
    /// Magical handmade craft assembly presentation: parts launch from Splat's pack,
    /// orbit and snap together with rising chimes/sparks, then pop the invention to life!
    /// Automatically synthesizes handmade craft pieces if pieceRoots is left unassigned.
    /// </summary>
    public sealed class BuildAssemblyPresenter : MonoBehaviour
    {
        [SerializeField] private Transform[] pieceRoots;
        [SerializeField] private GameObject inventionRoot;
        [SerializeField] private float pieceSnapDuration = 0.28f;
        [SerializeField] private float betweenPieces = 0.08f;
        [SerializeField] private float inventionPopDuration = 0.34f;

        private Vector3[] _startLocalPositions;
        private Vector3[] _startLocalScales;
        private Quaternion[] _startLocalRotations;
        private readonly List<GameObject> _ephemeralPieces = new();
        private readonly List<Material> _ephemeralMaterials = new();

        public bool IsAssembling { get; private set; }

        public void BindInventionRoot(GameObject root)
        {
            if (inventionRoot == null && root != null)
            {
                inventionRoot = root;
            }
        }

        private void OnDisable()
        {
            IsAssembling = false;
            CleanupEphemeralPieces();
        }

        private void Awake()
        {
            CacheStarts();
            if (inventionRoot != null)
            {
                inventionRoot.SetActive(false);
            }
        }

        public void PlayAssembly()
        {
            PlayAssembly(null, null);
        }

        public void PlayAssembly(BuildRecipe recipe, Transform builderTransform)
        {
            StopAllCoroutines();
            CleanupEphemeralPieces();
            IsAssembling = true;
            StartCoroutine(AssembleRoutine(recipe, builderTransform));
        }

        private void CacheStarts()
        {
            if (pieceRoots == null || pieceRoots.Length == 0)
            {
                return;
            }

            _startLocalPositions = new Vector3[pieceRoots.Length];
            _startLocalScales = new Vector3[pieceRoots.Length];
            _startLocalRotations = new Quaternion[pieceRoots.Length];
            for (var i = 0; i < pieceRoots.Length; i++)
            {
                if (pieceRoots[i] == null)
                {
                    continue;
                }

                _startLocalPositions[i] = pieceRoots[i].localPosition;
                _startLocalScales[i] = pieceRoots[i].localScale;
                _startLocalRotations[i] = pieceRoots[i].localRotation;
                pieceRoots[i].gameObject.SetActive(false);
            }
        }

        private IEnumerator AssembleRoutine(BuildRecipe recipe, Transform builderTransform)
        {
            var title = recipe != null && !string.IsNullOrWhiteSpace(recipe.displayName)
                ? recipe.displayName
                : "invention";
            GameplayFeedback.Toast($"Snip, snap, boing — building {title}!");

            var rest = transform.localPosition;
            var sputter = 0f;
            while (sputter < 0.18f)
            {
                sputter += Time.deltaTime;
                var kick = Random.insideUnitSphere * 0.035f;
                kick.y = 0f;
                transform.localPosition = rest + kick;
                yield return null;
            }

            transform.localPosition = rest;

            var hasAuthoredPieces = pieceRoots != null && pieceRoots.Length > 0;
            if (hasAuthoredPieces)
            {
                for (var i = 0; i < pieceRoots.Length; i++)
                {
                    if (pieceRoots[i] == null)
                    {
                        continue;
                    }

                    yield return SnapAuthoredPiece(i, builderTransform);
                    if (betweenPieces > 0f)
                    {
                        yield return new WaitForSeconds(betweenPieces);
                    }
                }

                yield return new WaitForSeconds(0.08f);
                for (var i = 0; i < pieceRoots.Length; i++)
                {
                    if (pieceRoots[i] != null)
                    {
                        pieceRoots[i].gameObject.SetActive(false);
                    }
                }
            }
            else
            {
                yield return PlayProceduralCraftParts(recipe, builderTransform);
            }

            yield return PopInvention();
            CleanupEphemeralPieces();
            IsAssembling = false;
        }

        private IEnumerator PlayProceduralCraftParts(BuildRecipe recipe, Transform builderTransform)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var targetCenter = inventionRoot != null
                ? inventionRoot.transform.position + Vector3.up * 0.65f
                : transform.position + Vector3.up * 0.9f;
            var launchOrigin = builderTransform != null
                ? builderTransform.position + Vector3.up * 0.85f
                : targetCenter + Vector3.up * 2.2f;

            var meshes = new[]
            {
                OrganicMeshFactory.SpringHelix(0.42f, 0.24f, 0.045f, 4, 24),
                OrganicMeshFactory.DishBowl(0.36f, 0.16f, 10, 28),
                OrganicMeshFactory.FacetedStar(0.28f, 0.13f, 0.08f, 6)
            };
            var colors = new[]
            {
                new Color(1f, 0.72f, 0.18f),
                new Color(0.74f, 0.84f, 0.94f),
                recipe != null && recipe.accentTint != Color.white
                    ? recipe.accentTint
                    : new Color(0.28f, 0.92f, 1f)
            };
            var offsets = new[]
            {
                new Vector3(0f, -0.18f, 0f),
                new Vector3(0f, 0.08f, 0f),
                new Vector3(0f, 0.34f, 0f)
            };

            for (var i = 0; i < meshes.Length; i++)
            {
                var part = new GameObject($"~CraftAssemblyPart_{i}");
                _ephemeralPieces.Add(part);
                part.AddComponent<MeshFilter>().sharedMesh = meshes[i];
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                if (shader != null)
                {
                    var mat = new Material(shader) { name = $"~CraftPartMat_{i}" };
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", colors[i]);
                    else mat.color = colors[i];
                    if (mat.HasProperty("_EmissionColor"))
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", colors[i] * 0.45f);
                    }
                    renderer.sharedMaterial = mat;
                    _ephemeralMaterials.Add(mat);
                }

                var endPos = targetCenter + offsets[i];
                var sideArc = (i - 1) * 0.85f;
                var startPos = launchOrigin + Vector3.right * (sideArc * 0.3f);
                var spinDir = i % 2 == 0 ? 1f : -1f;
                var elapsed = 0f;
                while (elapsed < pieceSnapDuration)
                {
                    elapsed += Time.deltaTime;
                    var t = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, pieceSnapDuration));
                    var ease = 1f - Mathf.Pow(1f - t, 3f);
                    var arcHeight = Mathf.Sin(t * Mathf.PI) * 1.45f;
                    var swirl = Mathf.Sin(t * Mathf.PI) * sideArc;
                    part.transform.position = Vector3.Lerp(startPos, endPos, ease)
                        + Vector3.up * arcHeight + Vector3.right * swirl;
                    var scale = t < 0.8f
                        ? Mathf.Lerp(0.2f, 1.18f, t / 0.8f)
                        : Mathf.Lerp(1.18f, 1f, (t - 0.8f) / 0.2f);
                    part.transform.localScale = Vector3.one * scale;
                    part.transform.rotation = Quaternion.Euler(
                        Mathf.Lerp(35f, 0f, ease),
                        360f * spinDir * ease,
                        Mathf.Lerp(-25f, 0f, ease));
                    yield return null;
                }

                part.transform.position = endPos;
                part.transform.localScale = Vector3.one;
                TempCraftSparkBurst.Spawn(endPos, 9, 0.38f);
                TempSfxPlayer.PlayWeldSnap(i);
                var cam = Object.FindAnyObjectByType<PlatformingCameraRig>();
                if (cam != null)
                {
                    cam.Punch(0.032f + i * 0.01f);
                }

                if (betweenPieces > 0f)
                {
                    yield return new WaitForSeconds(betweenPieces);
                }
            }

            // Quick jubilant spin-compress before the finished invention pops in!
            var spinElapsed = 0f;
            while (spinElapsed < 0.14f)
            {
                spinElapsed += Time.deltaTime;
                var t = spinElapsed / 0.14f;
                var shrink = Mathf.Lerp(1f, 0.25f, t * t);
                for (var i = 0; i < _ephemeralPieces.Count; i++)
                {
                    if (_ephemeralPieces[i] != null)
                    {
                        _ephemeralPieces[i].transform.localScale = Vector3.one * shrink;
                        _ephemeralPieces[i].transform.Rotate(0f, 540f * Time.deltaTime, 0f, Space.World);
                    }
                }
                yield return null;
            }
        }

        private IEnumerator SnapAuthoredPiece(int index, Transform builderTransform)
        {
            var piece = pieceRoots[index];
            var targetPos = _startLocalPositions[index];
            var targetScale = _startLocalScales[index];
            var targetRot = _startLocalRotations[index];
            var fromPos = builderTransform != null
                ? transform.InverseTransformPoint(builderTransform.position + Vector3.up * 0.9f)
                : targetPos + Vector3.up * 1.8f + Vector3.right * ((index - 1) * 0.55f);
            var spin = 320f * (index % 2 == 0 ? 1f : -1f);

            piece.gameObject.SetActive(true);
            piece.localPosition = fromPos;
            piece.localScale = targetScale * 0.15f;
            piece.localRotation = Quaternion.Euler(25f, 0f, -20f);

            var elapsed = 0f;
            while (elapsed < pieceSnapDuration)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, pieceSnapDuration));
                var ease = Mathf.SmoothStep(0f, 1f, t);
                var arc = Vector3.up * (Mathf.Sin(t * Mathf.PI) * 1.15f);
                piece.localPosition = Vector3.Lerp(fromPos, targetPos, ease) + arc;
                piece.localScale = Vector3.Lerp(targetScale * 0.15f, targetScale * 1.18f, ease);
                piece.localRotation = Quaternion.Euler(0f, spin * ease, Mathf.Lerp(-20f, 0f, ease));
                yield return null;
            }

            // Soft land / weld settle
            elapsed = 0f;
            const float settle = 0.1f;
            while (elapsed < settle)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.SmoothStep(0f, 1f, elapsed / settle);
                piece.localScale = Vector3.Lerp(targetScale * 1.18f, targetScale, t);
                piece.localPosition = targetPos;
                piece.localRotation = Quaternion.Slerp(piece.localRotation, targetRot, t);
                yield return null;
            }

            piece.localPosition = targetPos;
            piece.localScale = targetScale;
            piece.localRotation = targetRot;
            TempCraftSparkBurst.Spawn(piece.position, 9, 0.38f);
            TempSfxPlayer.PlayWeldSnap(index);
            var cam = Object.FindAnyObjectByType<PlatformingCameraRig>();
            if (cam != null)
            {
                cam.Punch(0.03f + index * 0.008f);
            }
        }

        private IEnumerator PopInvention()
        {
            if (inventionRoot == null)
            {
                TempCraftSparkBurst.Spawn(transform.position + Vector3.up * 0.7f, 18, 0.65f);
                yield break;
            }

            inventionRoot.SetActive(true);
            var root = inventionRoot.transform;
            var targetScale = root.localScale;
            if (targetScale.sqrMagnitude < 0.0001f)
            {
                targetScale = Vector3.one;
            }

            TempCraftSparkBurst.Spawn(root.position + Vector3.up * 0.5f, 18, 0.65f);
            root.localScale = targetScale * 0.15f;
            var elapsed = 0f;
            while (elapsed < inventionPopDuration)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, inventionPopDuration));
                var scale = t < 0.65f
                    ? Mathf.Lerp(0.15f, 1.24f, Mathf.SmoothStep(0f, 1f, t / 0.65f))
                    : Mathf.Lerp(1.24f, 1f, Mathf.SmoothStep(0f, 1f, (t - 0.65f) / 0.35f));
                root.localScale = targetScale * scale;
                yield return null;
            }

            root.localScale = targetScale;
        }

        private void CleanupEphemeralPieces()
        {
            for (var i = 0; i < _ephemeralPieces.Count; i++)
            {
                if (_ephemeralPieces[i] != null)
                {
                    Destroy(_ephemeralPieces[i]);
                }
            }
            _ephemeralPieces.Clear();

            for (var i = 0; i < _ephemeralMaterials.Count; i++)
            {
                if (_ephemeralMaterials[i] != null)
                {
                    Destroy(_ephemeralMaterials[i]);
                }
            }
            _ephemeralMaterials.Clear();
        }
    }
}
