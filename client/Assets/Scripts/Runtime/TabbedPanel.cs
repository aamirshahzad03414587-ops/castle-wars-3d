using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CastleWars.Client
{
    /// <summary>
    /// The shared frame of the full-screen screens added in t74u (Shop, Chat): a dimmed backdrop, a parchment frame with a
    /// title, a purse line, a close button, a column of tabs and a scrolling list. Same look as the Kingdom and Alliance panels.
    /// </summary>
    public abstract class TabbedPanel : MonoBehaviour
    {
        public CityApi Api;
        public Action<string> Status;
        public Action Changed;
        public string Tab;
        public bool IsOpen => _root != null && _root.activeSelf;

        protected GameObject _root;
        protected RectTransform _content;
        protected RectTransform _frame;
        protected TextMeshProUGUI _title;
        protected TextMeshProUGUI _purse;
        protected readonly Dictionary<string, Button> _tabs = new Dictionary<string, Button>();
        protected int _keySeq;

        protected abstract string[] TabNames { get; }
        protected abstract void Draw();
        public abstract void Refresh();

        protected void Build(RectTransform safeRoot, string name, float bottomInset = 34f)
        {
            var dim = UiSkin.Rect(safeRoot, name, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _root = dim.gameObject;
            UiSkin.Image(dim, null, new Color(0f, 0f, 0f, 0.55f));
            _frame = UiSkin.Rect(dim, "Frame", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(2160f, 960f));
            UiSkin.Image(_frame, UiSkin.Panel);
            var head = UiSkin.Rect(_frame, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(40f, -22f), new Vector2(-1000f, 70f));
            _title = UiSkin.Text(head, name.ToUpperInvariant(), 48f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true);
            _title.textWrappingMode = TextWrappingModes.NoWrap;
            var purse = UiSkin.Rect(_frame, "Purse", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-130f, -30f), new Vector2(1100f, 60f));
            _purse = UiSkin.Text(purse, "", 30f, UiSkin.Parchment, TextAlignmentOptions.TopRight);
            _purse.richText = true;
            UiSkin.Button(_frame, "X", new Vector2(1f, 1f), new Vector2(-56f, -56f), new Vector2(76f, 76f), Close, false, 34f);
            for (int i = 0; i < TabNames.Length; i++)
            {
                string tab = TabNames[i];
                _tabs[tab] = UiSkin.Button(_frame, tab, new Vector2(0f, 1f), new Vector2(200f, -150f - i * 120f), new Vector2(330f, 104f), () => { Tab = tab; OnTab(); Redraw(); }, false, 30f);
            }
            if (string.IsNullOrEmpty(Tab)) Tab = TabNames[0];
            var viewport = UiSkin.Rect(_frame, "Viewport", Vector2.zero, Vector2.one, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            viewport.offsetMin = new Vector2(400f, bottomInset);
            viewport.offsetMax = new Vector2(-40f, -110f);
            UiSkin.Image(viewport, UiSkin.PanelSoft, new Color(1f, 1f, 1f, 0.55f));
            viewport.gameObject.AddComponent<RectMask2D>();
            _content = UiSkin.Rect(viewport, "Content", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            var layout = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(22, 22, 20, 20);
            layout.spacing = 14f;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            _content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = _content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            _scroll = scroll;
            _root.SetActive(false);
        }

        protected ScrollRect _scroll;

        protected virtual void OnTab() { }

        public virtual void Open(string tab = null)
        {
            if (!string.IsNullOrEmpty(tab)) Tab = tab;
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            Redraw();
            Refresh();
        }

        public virtual void Close() => _root.SetActive(false);

        public void Redraw()
        {
            if (_root == null) return;
            foreach (var pair in _tabs)
            {
                pair.Value.GetComponent<Image>().sprite = pair.Key == Tab ? UiSkin.ButtonGold : UiSkin.ButtonSteel;
                pair.Value.GetComponentInChildren<TextMeshProUGUI>().color = pair.Key == Tab ? new Color(0.22f, 0.13f, 0.04f) : UiSkin.Parchment;
            }
            // inactive first: Destroy is deferred and the layout group must not lay out last draw's rows next to the new ones
            for (int i = _content.childCount - 1; i >= 0; i--) { var old = _content.GetChild(i).gameObject; old.SetActive(false); old.transform.SetParent(null, false); Destroy(old); }
            Draw();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
        }

        protected string Key(string action) => action + "-" + DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture) + "-" + (++_keySeq);

        // ---------------- building blocks ----------------

        protected RectTransform Card(float height, Color tint)
        {
            var rt = UiSkin.Rect(_content, "Row", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, height));
            UiSkin.Image(rt, UiSkin.Panel, tint);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height; le.minHeight = height;
            return rt;
        }

        protected RectTransform Bar(float height)
        {
            var rt = UiSkin.Rect(_content, "Bar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, height));
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height; le.minHeight = height;
            return rt;
        }

        protected Button BarButton(RectTransform bar, string label, Action click, bool enabled, bool gold, float width = 360f)
        {
            float x = 0f;
            for (int i = 0; i < bar.childCount; i++) x += ((RectTransform)bar.GetChild(i)).sizeDelta.x + 20f;
            var b = UiSkin.Button(bar, label, new Vector2(0f, 0.5f), new Vector2(x + width / 2f, 0f), new Vector2(width, Mathf.Min(100f, bar.sizeDelta.y - 10f)), click, gold, 30f);
            b.interactable = enabled;
            return b;
        }

        protected Button RowButton(RectTransform row, string label, Action click, bool enabled, bool gold = true, float y = 0f, float width = 340f)
        {
            var b = UiSkin.Button(row, label, new Vector2(1f, 0.5f), new Vector2(-width / 2f - 24f, y), new Vector2(width, 84f), click, gold, 28f);
            b.interactable = enabled;
            return b;
        }

        protected void Note(string text, float size, Color color, bool title = false)
        {
            var rt = UiSkin.Rect(_content, "Note", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 40f));
            var t = UiSkin.Text(rt, text, size, color, TextAlignmentOptions.TopLeft, title);
            t.richText = true;
            t.overflowMode = TextOverflowModes.Overflow;
            var fit = rt.gameObject.AddComponent<LayoutElement>();
            fit.preferredHeight = Mathf.Max(size * 1.3f, t.GetPreferredValues(text, 1640f, 0f).y + 6f);
        }

        protected static void Label(RectTransform row, string title, string body, float right = 400f)
        {
            var t = UiSkin.Rect(row, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(28f, -12f), new Vector2(-right - 20f, 48f));
            var head = UiSkin.Text(t, title, 32f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true);
            head.richText = true; head.textWrappingMode = TextWrappingModes.NoWrap;
            var b = UiSkin.Rect(row, "Body", Vector2.zero, Vector2.one, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            b.offsetMin = new Vector2(28f, 8f); b.offsetMax = new Vector2(-right, -58f);
            var text = UiSkin.Text(b, body, 25f, UiSkin.Parchment, TextAlignmentOptions.TopLeft);
            text.richText = true;
        }

        protected static TMP_InputField Input(RectTransform parent, string placeholder, int limit, float rightInset)
        {
            var box = UiSkin.Rect(parent, "Input", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            box.offsetMax = new Vector2(-rightInset, 0f);
            UiSkin.Image(box, UiSkin.PanelSoft);
            var area = UiSkin.Rect(box, "Text Area", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-40f, -16f));
            area.gameObject.AddComponent<RectMask2D>();
            var hint = UiSkin.Text(area, placeholder, 28f, UiSkin.Muted, TextAlignmentOptions.MidlineLeft);
            var text = UiSkin.Text(area, "", 30f, UiSkin.Parchment, TextAlignmentOptions.MidlineLeft);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var field = box.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = area; field.textComponent = text; field.placeholder = hint; field.fontAsset = UiSkin.BodyFont; field.pointSize = 30f;
            field.characterLimit = limit;
            return field;
        }

        public static string Span(int seconds)
        {
            var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
            if (t.TotalHours >= 1) return (int)t.TotalHours + "h " + t.Minutes + "m";
            if (t.TotalMinutes >= 1) return t.Minutes + "m " + t.Seconds + "s";
            return t.Seconds + "s";
        }

        public static string Dubai(long unix) => DateTimeOffset.FromUnixTimeSeconds(unix).ToOffset(TimeSpan.FromHours(4)).ToString("HH:mm", CultureInfo.InvariantCulture);
    }
}
