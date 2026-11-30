using System.Collections.Generic;
using System.Globalization;
using CastleWars.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CastleWars.Client
{
    /// <summary>
    /// t87u: the chapter widget at the bottom left (CHAPTER I · 3/9, a progress bar and the chapter chest) and its
    /// checklist: every step of the chapter, ticked when claimed, the current one with its progress and CLAIM.
    /// The chest opens when the whole chapter is claimed; its contents are the chapter's own step rewards (no extra grant).
    /// </summary>
    public sealed class ChapterPanel : MonoBehaviour
    {
        private GameBootstrap _game;
        private RectTransform _widget, _modal, _list;
        private TextMeshProUGUI _head, _title, _modalHead, _modalTitle, _chestNote;
        private RectTransform _fill;
        private Image _chest, _modalChest;
        private string _sig;
        public bool IsOpen => _modal != null && _modal.gameObject.activeSelf;

        public static ChapterPanel Create(GameBootstrap game)
        {
            var p = new GameObject("Chapter panel").AddComponent<ChapterPanel>();
            p._game = game;
            p.Build();
            return p;
        }

        private void Build()
        {
            var root = _game.Hud.CityRoot.transform;
            _widget = UiSkin.Rect(root, "Chapter", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 18f), new Vector2(390f, 150f));
            var bg = UiSkin.Image(_widget, UiSkin.Panel);
            var btn = _widget.gameObject.AddComponent<Button>(); btn.targetGraphic = bg; btn.onClick.AddListener(Open);
            var h = UiSkin.Rect(_widget, "Head", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(18f, -12f), new Vector2(-150f, 30f));
            _head = UiSkin.Text(h, "", 22f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true);
            var t = UiSkin.Rect(_widget, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(18f, -46f), new Vector2(-150f, 50f));
            _title = UiSkin.Text(t, "", 22f, UiSkin.Parchment, TextAlignmentOptions.TopLeft, true);
            _title.textWrappingMode = TextWrappingModes.Normal; _title.enableAutoSizing = true; _title.fontSizeMin = 15f; _title.fontSizeMax = 22f;
            var bar = UiSkin.Rect(_widget, "Bar", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(18f, 18f), new Vector2(-160f, 22f));
            UiSkin.Image(bar, null, new Color(0f, 0f, 0f, 0.55f));
            _fill = UiSkin.Rect(bar, "Fill", Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            UiSkin.Image(_fill, null, new Color(1f, 0.78f, 0.3f));
            var c = UiSkin.Rect(_widget, "Chest", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 4f), new Vector2(136f, 136f));
            _chest = UiSkin.Image(c, null); _chest.preserveAspect = true; _chest.raycastTarget = false;
            StartCoroutine(Later(() => _chest.sprite = IconFactory.Model("Estate/Estate_Chest", null, 35f)));

            _modal = UiSkin.Rect(_game.Hud.SafeRoot, "Chapter tasks", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var dim = UiSkin.Image(_modal, null, new Color(0f, 0f, 0f, 0.6f));
            dim.gameObject.AddComponent<Button>().onClick.AddListener(Close);
            var card = UiSkin.Rect(_modal, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 860f));
            UiSkin.Image(card, UiSkin.Panel);
            var mh = UiSkin.Rect(card, "Head", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(40f, -26f), new Vector2(-480f, 40f));
            _modalHead = UiSkin.Text(mh, "", 30f, UiSkin.Parchment, TextAlignmentOptions.TopLeft, true);
            _modalHead.characterSpacing = 8f;
            var mt = UiSkin.Rect(card, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(40f, -70f), new Vector2(-480f, 70f));
            _modalTitle = UiSkin.Text(mt, "", 58f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true);
            UiSkin.Button(card, "X", new Vector2(1f, 1f), new Vector2(-50f, -50f), new Vector2(70f, 70f), Close, false, 30f);
            var mc = UiSkin.Rect(card, "Chest", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-110f, -30f), new Vector2(300f, 300f));
            _modalChest = UiSkin.Image(mc, null); _modalChest.preserveAspect = true; _modalChest.raycastTarget = false;
            var cn = UiSkin.Rect(card, "Chest note", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-60f, -330f), new Vector2(400f, 120f));
            _chestNote = UiSkin.Text(cn, "", 22f, UiSkin.Parchment, TextAlignmentOptions.Top);
            _chestNote.textWrappingMode = TextWrappingModes.Normal;
            _list = UiSkin.Rect(card, "Steps", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            _list.offsetMin = new Vector2(40f, 36f); _list.offsetMax = new Vector2(-480f, -160f);
            var v = _list.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 8f; v.childControlHeight = false; v.childForceExpandHeight = false; v.childControlWidth = true; v.childForceExpandWidth = true;
            _modal.gameObject.SetActive(false);
            _widget.gameObject.SetActive(false);
        }

        private System.Collections.IEnumerator Later(System.Action a) { yield return null; a(); }

        public void Open() { _modal.gameObject.SetActive(true); _modal.SetAsLastSibling(); _sig = null; Fill(); }
        public void Close() { _modal.gameObject.SetActive(false); }

        private void Update()
        {
            var q = _game.Tracker != null ? _game.Tracker.Current : null;
            bool show = q != null && !q.finished && _game.Hud.CityRoot.activeInHierarchy && _game.City != null;
            bool menu = _game.Hud.BuildRoot.activeSelf || _game.Hud.DetailRoot.activeSelf;
            if (_widget.gameObject.activeSelf != (show && !menu)) _widget.gameObject.SetActive(show && !menu);
            if (!show) { if (IsOpen) Close(); return; }
            string sig = q.index + "|" + q.value + "|" + q.done;
            if (sig == _sig) return;
            _sig = sig;
            int n = Chapters.Number(q.band);
            var steps = Chapters.Steps(n);
            int first = Chapters.FirstIndex(n);
            int claimed = Mathf.Clamp(q.index - first, 0, steps.Count);
            _head.text = "CHAPTER " + Chapters.Numeral(n) + "  ·  " + claimed + "/" + steps.Count;
            _title.text = Chapters.Title(n);
            _fill.anchorMax = new Vector2(steps.Count > 0 ? claimed / (float)steps.Count : 0f, 1f);
            if (IsOpen) Fill();
        }

        private void Fill()
        {
            var q = _game.Tracker.Current;
            if (q == null) return;
            int n = Chapters.Number(q.band);
            var steps = Chapters.Steps(n);
            int first = Chapters.FirstIndex(n);
            int claimed = Mathf.Clamp(q.index - first, 0, steps.Count);
            _modalHead.text = "CHAPTER " + Chapters.Numeral(n) + "  ·  " + claimed + "/" + steps.Count + " DONE";
            _modalTitle.text = Chapters.Title(n);
            bool complete = claimed >= steps.Count;
            _modalChest.sprite = IconFactory.Model(complete ? "Estate/Estate_ChestOpen" : "Estate/Estate_Chest", null, 35f, 24f, 320);
            _chestNote.text = complete ? "<color=#EEC261>Chapter complete!</color>\nEvery reward in it is yours." : "Finish every task in the chapter to open the chest.\nIts last task pays " + Describe(steps[steps.Count - 1]) + ".";
            for (int i = _list.childCount - 1; i >= 0; i--) Destroy(_list.GetChild(i).gameObject);
            for (int i = 0; i < steps.Count; i++)
            {
                var s = steps[i];
                bool done = i < claimed, current = i == claimed;
                var row = UiSkin.Rect(_list, s.Id, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 64f));
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
                UiSkin.Image(row, current ? UiSkin.ButtonSteel : null, current ? Color.white : new Color(0f, 0f, 0f, done ? 0.25f : 0.4f));
                var mk = UiSkin.Rect(row, "Mark", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(42f, 42f));
                var mi = UiSkin.Image(mk, done ? CityHud.Mark(true) : null, done ? Color.white : new Color(1f, 1f, 1f, 0.15f)); mi.raycastTarget = false;
                var tt = UiSkin.Rect(row, "Text", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
                tt.offsetMin = new Vector2(70f, 0f); tt.offsetMax = new Vector2(current ? -220f : -20f, 0f);
                string line = s.Title + "  <size=80%><color=#A89F8C>" + s.Goal + "</color></size>";
                if (current) line += "  <color=#EEC261>" + q.value.ToString("N0", CultureInfo.InvariantCulture) + "/" + q.target.ToString("N0", CultureInfo.InvariantCulture) + "</color>";
                var tx = UiSkin.Text(tt, line, 26f, done ? UiSkin.Muted : current ? UiSkin.Parchment : new Color(0.6f, 0.57f, 0.5f), TextAlignmentOptions.MidlineLeft, false);
                tx.richText = true; tx.textWrappingMode = TextWrappingModes.NoWrap; tx.overflowMode = TextOverflowModes.Ellipsis;
                if (current)
                {
                    bool ready = q.done;
                    var b = UiSkin.Button(row, ready ? "CLAIM" : "GO", new Vector2(1f, 0.5f), new Vector2(-104f, 0f), new Vector2(190f, 54f), () =>
                    {
                        if (_game.Tracker.Current != null && _game.Tracker.Current.done) _game.Tracker.Claim(() => { _sig = null; _game.Tracker.Refresh(true); });
                        else Close(); // GO: back to the city, where the guide points at the task
                    }, ready, 24f);
                    b.name = ready ? "ChapterClaim" : "ChapterGo";
                }
            }
        }

        private static string Describe(CampaignStep s)
        {
            var parts = new List<string>();
            foreach (var id in new[] { ResourceId.Food, ResourceId.Water, ResourceId.Lumber, ResourceId.Stone, ResourceId.Ore, ResourceId.Gold })
                if (s.Reward != null && s.Reward[id] > 0) parts.Add(s.Reward[id].ToString("N0", CultureInfo.InvariantCulture) + " " + CityHud.ResourceName(ResourceIds.Key(id)).ToLowerInvariant());
            return parts.Count > 0 ? string.Join(", ", parts) : "its reward";
        }
    }
}
