using System.Collections.Generic;
using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// M10 (t100u): world-space name plates and labels never overlap on screen. Every few frames the labels are
    /// projected, sorted by priority (your keep, marching columns, bigger keeps, then resource nodes) and placed
    /// greedily; a label whose rectangle hits one already placed hides until it has room. Far-away low-priority labels
    /// fade out first (LOD), so a zoomed-out state board shows only the headline keeps.
    /// </summary>
    public sealed class LabelDeclutter : MonoBehaviour
    {
        public float Priority, Width, Height, CenterX;
        /// <summary>v0.13: always drawn (your keep, your alliance, the capital and other landmarks); others make room for it.</summary>
        public bool Pinned;
        private Renderer[] _renderers;
        private bool _shown = true;
        private Vector3 _base;
        private bool _hasBase;
        private int _lift;

        private static readonly List<LabelDeclutter> All = new List<LabelDeclutter>();
        private static Driver _driver;

        public static void Add(GameObject go, float priority, float width, float height, float centerX) => Add(go, priority, width, height, centerX, false);

        public static void Add(GameObject go, float priority, float width, float height, float centerX, bool pinned)
        {
            var d = go.AddComponent<LabelDeclutter>();
            d.Priority = priority; d.Width = width; d.Height = height; d.CenterX = centerX; d.Pinned = pinned;
            if (_driver == null) _driver = new GameObject("Label declutter").AddComponent<Driver>();
        }

        private void OnEnable() { All.Add(this); _renderers = GetComponentsInChildren<Renderer>(true); }
        private void OnDisable() { All.Remove(this); }

        private void Show(bool on)
        {
            if (on == _shown) return;
            _shown = on;
            if (_renderers == null) _renderers = GetComponentsInChildren<Renderer>(true);
            foreach (var r in _renderers) if (r != null) r.enabled = on;
        }

        /// <summary>Raises the plate by whole plate heights (0 = its own spot) so a crowded label can sit above its neighbour.</summary>
        private void Lift(int steps)
        {
            if (!_hasBase) { _base = transform.localPosition; _hasBase = true; }
            if (steps == _lift) return;
            _lift = steps;
            var up = transform.parent != null ? transform.parent.InverseTransformVector(Vector3.up) : Vector3.up;
            transform.localPosition = _base + up.normalized * Height * 1.25f * steps;
        }

        public static int Visible { get; private set; }
        public static int PinnedVisible { get; private set; }
        public static int Registered => All.Count;

        private sealed class Driver : MonoBehaviour
        {
            private readonly List<Rect> _placed = new List<Rect>();
            private readonly List<(LabelDeclutter l, Rect r, float p)> _items = new List<(LabelDeclutter, Rect, float)>();
            private int _frame;

            private void LateUpdate()
            {
                if (++_frame % 4 != 0) return;
                var cam = Camera.main;
                if (cam == null) return;
                _items.Clear();
                float maxD = 0f;
                foreach (var l in All)
                {
                    if (l == null) continue;
                    var t = l.transform;
                    var right = t.right * t.lossyScale.x; var up = t.up * t.lossyScale.y;
                    var c = t.position + right * l.CenterX;
                    var sc = cam.WorldToScreenPoint(c);
                    if (sc.z <= 0f) { l.Show(false); continue; }
                    var a = cam.WorldToScreenPoint(c - right * l.Width * 0.5f - up * l.Height * 0.5f);
                    var b = cam.WorldToScreenPoint(c + right * l.Width * 0.5f + up * l.Height * 0.5f);
                    var rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
                    // a little margin so plates do not touch
                    rect.xMin -= 4f; rect.xMax += 4f; rect.yMin -= 3f; rect.yMax += 3f;
                    float dist = sc.z;
                    maxD = Mathf.Max(maxD, dist);
                    _items.Add((l, rect, l.Priority - dist * 0.02f));
                }
                // pinned labels first, then by priority (bigger keeps, nearer the middle of the view)
                var mid = new Vector2(cam.pixelWidth * 0.5f, cam.pixelHeight * 0.5f);
                for (int i = 0; i < _items.Count; i++)
                {
                    var it = _items[i];
                    float off = (it.r.center - mid).magnitude / Mathf.Max(1f, mid.magnitude);
                    _items[i] = (it.l, it.r, (it.l.Pinned ? 100000f : 0f) + it.p - off * 6f);
                }
                _items.Sort((x, y) => y.p.CompareTo(x.p));
                _placed.Clear();
                // the camera's own pixels (a shot camera may draw into a smaller target than the screen)
                var screen = new Rect(0f, 0f, cam.pixelWidth, cam.pixelHeight);
                int budget = Mathf.Clamp(cam.pixelWidth / 90, 8, 30);
                int shown = 0, pinned = 0;
                foreach (var it in _items)
                {
                    bool inView = it.r.Overlaps(screen);
                    if (it.l.Pinned)
                    {
                        // always drawn; lifted above an earlier pinned plate when two would cover each other
                        int lift = 0;
                        var r = it.r;
                        for (; lift < 3; lift++)
                        {
                            bool hit = false;
                            foreach (var p in _placed) if (p.Overlaps(r)) { hit = true; break; }
                            if (!hit) break;
                            r.y += it.r.height * 1.25f;
                        }
                        it.l.Lift(Mathf.Min(lift, 3));
                        it.l.Show(inView);
                        if (inView) { _placed.Add(r); pinned++; }
                        continue;
                    }
                    bool on = inView && shown < budget;
                    // LOD: far resource labels drop out first
                    if (on && it.l.Priority < 0f && it.r.width < 40f) on = false;
                    int up = 0;
                    if (on)
                    {
                        // smarter than hide-on-touch: try the label's own spot, then one plate height above it
                        var r = it.r;
                        for (up = 0; up < 2; up++)
                        {
                            bool hit = false;
                            foreach (var p in _placed) if (p.Overlaps(r)) { hit = true; break; }
                            if (!hit) break;
                            r.y += it.r.height * 1.25f;
                        }
                        if (up >= 2) on = false;
                        else { it.l.Lift(up); _placed.Add(r); shown++; }
                    }
                    it.l.Show(on);
                }
                PinnedVisible = pinned;
                Visible = shown + pinned;
            }
        }
    }
}
