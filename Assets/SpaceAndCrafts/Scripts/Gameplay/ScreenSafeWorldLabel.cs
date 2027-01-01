using UnityEngine;
using SpaceAndCrafts.Player;
using System.Collections.Generic;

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
        private bool placedLastFrame;
        private Interactable owner;

        private static readonly List<ScreenSafeWorldLabel> Active = new();
        private static readonly List<Rect> Occupied = new();
        private static Interactable focusOwner;
        private static Renderer[] focusRenderers = System.Array.Empty<Renderer>();
        private static Rect focusBounds;
        private static float focusDepth;
        private static bool hasFocusBounds;
        private static int layoutFrame = -1;
        private static SplatInteractor interactor;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLayout()
        {
            Active.Clear(); Occupied.Clear(); layoutFrame = -1; interactor = null; focusOwner = null;
            focusRenderers = System.Array.Empty<Renderer>(); hasFocusBounds = false;
        }
        private void OnEnable() { if (!Active.Contains(this)) Active.Add(this); layoutFrame = -1; }
        private void OnDisable() { Active.Remove(this); SetVisible(true); layoutFrame = -1; }

        // Unity viewport coordinates have their origin at the bottom left.
        public static Rect SafeViewport => new Rect(.32f, .29f, .36f, .40f);
        public Vector3 ViewportPosition { get; private set; }
        public bool IsNearAdjusted { get; private set; }

        private void Awake()
        {
            owner = GetComponentInParent<Interactable>();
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

        private static void UpdateFocusBounds(Camera camera, Interactable focus)
        {
            hasFocusBounds = false;
            if (focus != focusOwner)
            {
                focusOwner = focus;
                focusRenderers = focus != null ? focus.GetComponentsInChildren<Renderer>(true) : System.Array.Empty<Renderer>();
            }
            if (focus == null) return;
            focusDepth = float.PositiveInfinity;
            foreach (var renderer in focusRenderers)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy
                    || renderer.GetComponentInParent<ScreenSafeWorldLabel>() != null) continue;
                Bounds world = renderer.bounds;
                float l = float.PositiveInfinity, b = float.PositiveInfinity;
                float r = float.NegativeInfinity, t = float.NegativeInfinity;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = world.center + Vector3.Scale(world.extents,
                        new Vector3((i&1)==0?-1:1, (i&2)==0?-1:1, (i&4)==0?-1:1));
                    Vector3 p = camera.WorldToViewportPoint(corner);
                    if (p.z <= 0f) continue;
                    focusDepth = Mathf.Min(focusDepth, p.z);
                    l = Mathf.Min(l,p.x); r = Mathf.Max(r,p.x);
                    b = Mathf.Min(b,p.y); t = Mathf.Max(t,p.y);
                }
                if (l > r || b > t) continue;
                var rect = Rect.MinMaxRect(l,b,r,t);
                if (!hasFocusBounds) { focusBounds = rect; hasFocusBounds = true; }
                else focusBounds = Rect.MinMaxRect(Mathf.Min(focusBounds.xMin,l),Mathf.Min(focusBounds.yMin,b),
                    Mathf.Max(focusBounds.xMax,r),Mathf.Max(focusBounds.yMax,t));
            }
        }

        private Vector3 Anchor => anchorParent != null ? anchorParent.TransformPoint(anchorLocal) : anchorLocal;
        private void LateUpdate()
        {
            if (layoutFrame == Time.frameCount) return;
            var camera = Camera.main;
            if (camera == null) return;
            if (interactor == null) interactor = FindAnyObjectByType<SplatInteractor>();
            var focus = interactor != null ? interactor.CurrentFocus : null;
            UpdateFocusBounds(camera, focus);
            layoutFrame = Time.frameCount;
            Occupied.Clear();
            Active.Sort((a,b) =>
            {
                bool af = focus != null && a.owner == focus, bf = focus != null && b.owner == focus;
                if (af != bf) return af ? -1 : 1;
                // Retain a small preference for the previous layout to limit flicker.
                float da = Vector3.Distance(a.Anchor, camera.transform.position) - (a.placedLastFrame ? .75f : 0f);
                float db = Vector3.Distance(b.Anchor, camera.transform.position) - (b.placedLastFrame ? .75f : 0f);
                int order = da.CompareTo(db);
                return order != 0 ? order : a.GetHashCode().CompareTo(b.GetHashCode());
            });
            foreach (var sign in Active)
                if (sign != null && sign.isActiveAndEnabled) sign.Layout(camera);
        }

        private void Layout(Camera camera)
        {
            placedLastFrame = false;
            view = camera;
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
            if (haveBounds)
            {
                Rect bounds = ProjectBounds(view);
                // Try a small vertical displacement before suppressing an occluded
                // sign. The depth stays fixed and every frame starts at its anchor.
                // Keep secondary labels from covering or clipping into the
                // focused object's visible geometry.
                if (near && owner != focusOwner && hasFocusBounds && projected.z > focusDepth
                    && bounds.Overlaps(focusBounds))
                {
                    ViewportPosition = placed;
                    IsNearAdjusted = false;
                    SetVisible(false);
                    return;
                }
                bool Fits(Rect r)
                {
                    if (r.xMin < 0f || r.xMax > 1f || r.yMin < 0f || r.yMax > 1f) return false;
                    r = Rect.MinMaxRect(r.xMin-.004f, r.yMin-.006f, r.xMax+.004f, r.yMax+.006f);
                    foreach (var other in Occupied) if (r.Overlaps(other)) return false;
                    return true;
                }
                if (!Fits(bounds))
                {
                    bool placedFree = false;
                    if (near)
                    {
                        for (int n = 1; n <= 4 && !placedFree; n++)
                        {
                            float shift = (bounds.height + .012f) * ((n+1)/2) * (n%2 == 1 ? 1f : -1f);
                            var candidate = new Rect(bounds.x, bounds.y+shift, bounds.width, bounds.height);
                            if (!Fits(candidate) || candidate.yMin < safe.yMin || candidate.yMax > safe.yMax) continue;
                            placed.y += shift;
                            transform.position = view.ViewportToWorldPoint(placed);
                            bounds = ProjectBounds(view);
                            placedFree = true;
                        }
                    }
                    if (!placedFree) { SetVisible(false); return; }
                }
                Occupied.Add(Rect.MinMaxRect(bounds.xMin-.004f, bounds.yMin-.006f, bounds.xMax+.004f, bounds.yMax+.006f));
            }
            placedLastFrame = true;
            IsNearAdjusted = near && (placed - projected).sqrMagnitude > .000001f;
            ViewportPosition = placed;
        }
    }
}
