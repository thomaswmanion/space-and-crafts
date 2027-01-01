using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Faces an opt-in world sign toward the camera and keeps nearby signs clear of HUD corners.</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class ScreenSafeWorldLabel : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float adjustmentDistance = 18f;
        private Camera view;
        private Transform anchorParent;
        private Vector3 anchorLocal, originalScale;
        private Renderer[] signRenderers;
        private Bounds localSignBounds;
        private bool haveBounds;
        private bool visible = true;

        // Unity viewport coordinates have their origin at the bottom left.
        public static Rect SafeViewport => new Rect(.32f, .29f, .36f, .40f);
        public Vector3 ViewportPosition { get; private set; }
        public bool IsNearAdjusted { get; private set; }

        private void Awake()
        {
            anchorParent = transform.parent;
            anchorLocal = transform.localPosition;
            originalScale = transform.localScale;
        }

        private void Start()
        {
            // Children such as the backing may be created after AddComponent.
            signRenderers = GetComponentsInChildren<Renderer>(true);
            foreach (var renderer in signRenderers)
            {
                if (renderer == null) continue;
                var bounds = renderer.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = bounds.center + Vector3.Scale(bounds.extents,
                        new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f,
                            (i & 4) == 0 ? -1f : 1f));
                    Vector3 local = transform.InverseTransformPoint(corner);
                    if (!haveBounds) { localSignBounds = new Bounds(local, Vector3.zero); haveBounds = true; }
                    else localSignBounds.Encapsulate(local);
                }
            }
        }

        private Rect ProjectBounds(Camera camera)
        {
            float left = float.PositiveInfinity, bottom = float.PositiveInfinity;
            float right = float.NegativeInfinity, top = float.NegativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                Vector3 local = localSignBounds.center + Vector3.Scale(localSignBounds.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f,
                        (i & 4) == 0 ? -1f : 1f));
                Vector3 point = camera.WorldToViewportPoint(transform.TransformPoint(local));
                left = Mathf.Min(left, point.x); right = Mathf.Max(right, point.x);
                bottom = Mathf.Min(bottom, point.y); top = Mathf.Max(top, point.y);
            }
            return Rect.MinMaxRect(left, bottom, right, top);
        }

        private void SetVisible(bool value)
        {
            if (visible == value || signRenderers == null) return;
            visible = value;
            foreach (var renderer in signRenderers)
                if (renderer != null) renderer.enabled = value;
        }

        private void LateUpdate()
        {
            if (view == null) view = Camera.main;
            if (view == null) return;
            Vector3 anchor = anchorParent != null ? anchorParent.TransformPoint(anchorLocal) : anchorLocal;
            Vector3 projected = view.WorldToViewportPoint(anchor);
            if (projected.z <= 0f)
            {
                ViewportPosition = projected;
                IsNearAdjusted = false;
                SetVisible(false);
                return;
            }

            bool near = Vector3.Distance(view.transform.position, anchor) < adjustmentDistance;
            // Avoid pulling signs into view from outside the screen.
            if (projected.x < 0f || projected.x > 1f || projected.y < 0f || projected.y > 1f)
            {
                ViewportPosition = projected;
                IsNearAdjusted = false;
                SetVisible(false);
                return;
            }
            SetVisible(true);
            var safe = SafeViewport;
            Vector3 placed = projected;
            transform.position = anchor;
            transform.rotation = view.transform.rotation;
            float distance = Vector3.Distance(view.transform.position, anchor);
            transform.localScale = originalScale * (near ? Mathf.Clamp(distance / 10f, .35f, 1f) : 1f);
            if (near && haveBounds)
            {
                Rect bounds = ProjectBounds(view);
                // Fit oversized signs before translating. Reproject after scaling for perspective.
                float fit = Mathf.Min(1f, Mathf.Min(safe.width / Mathf.Max(.0001f, bounds.width),
                    safe.height / Mathf.Max(.0001f, bounds.height)));
                if (fit < 1f)
                {
                    transform.localScale *= fit * .98f;
                    bounds = ProjectBounds(view);
                }
                float dx = bounds.xMin < safe.xMin ? safe.xMin - bounds.xMin
                    : bounds.xMax > safe.xMax ? safe.xMax - bounds.xMax : 0f;
                float dy = bounds.yMin < safe.yMin ? safe.yMin - bounds.yMin
                    : bounds.yMax > safe.yMax ? safe.yMax - bounds.yMax : 0f;
                placed.x += dx; placed.y += dy;
                transform.position = view.ViewportToWorldPoint(placed);
            }
            IsNearAdjusted = near && (placed - projected).sqrMagnitude > .000001f;
            ViewportPosition = placed;
        }
    }
}
