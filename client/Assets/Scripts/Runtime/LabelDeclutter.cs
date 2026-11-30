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
        private Renderer[] _renderers;
        private bool _shown = true;

        private static readonly List<LabelDeclutter> All = new List<LabelDeclutter>();
        private static Driver _driver;

        public static void Add(GameObject go, float priority, float width, float height, float centerX)
        {
            var d = go.AddComponent<LabelDeclutter>();
            d.Priority = priority; d.Width = width; d.Height = height; d.CenterX = centerX;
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

        public static int Visible { get; private set; }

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
                _items.Sort((x, y) => y.p.CompareTo(x.p));
                _placed.Clear();
                var screen = new Rect(0f, 0f, Screen.width, Screen.height);
                int budget = Mathf.Clamp(Screen.width / 110, 8, 26);
                int shown = 0;
                foreach (var it in _items)
                {
                    bool on = it.r.Overlaps(screen) && shown < budget;
                    // LOD: far resource labels drop out first
                    if (on && it.l.Priority < 0f && it.r.width < 40f) on = false;
                    if (on) foreach (var p in _placed) if (p.Overlaps(it.r)) { on = false; break; }
                    it.l.Show(on);
                    if (on) { _placed.Add(it.r); shown++; }
                }
                Visible = shown;
            }
        }
    }
}
