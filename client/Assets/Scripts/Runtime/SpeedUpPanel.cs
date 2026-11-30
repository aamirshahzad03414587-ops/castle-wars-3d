using System;
using System.Collections.Generic;
using System.Globalization;
using CastleWars.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CastleWars.Client
{
    /// <summary>
    /// t87u part 2 (c): the speed-up picker for a running build or training timer. The time left counts down over a
    /// bar; rows for the 1m / 5m / 1h speed-ups (plus any timer-specific ones in the bag) show how many are owned and
    /// USE them, or BUY &amp; USE at the merchant's gold price; FINISH NOW pays SpeedUps.FinishGold. Every press is one
    /// real /api/progress desk action decided by the shared ProgressionDesk.
    /// </summary>
    public sealed class SpeedUpPanel : MonoBehaviour
    {
        private static readonly string[] Core = { "speed_any_1m", "speed_any_5m", "speed_any_60m" };
        private GameBootstrap _game;
        private RectTransform _root, _rows, _fill;
        private TextMeshProUGUI _head, _label, _left, _gold, _note;
        private Button _finish;
        private string _target = "build";
        private ProgressView _view;
        private float _viewAt;
        private int _total;
        private bool _busy;
        public bool IsOpen => _root != null && _root.gameObject.activeSelf;
        public string Target => _target;

        public static SpeedUpPanel Create(GameBootstrap game)
        {
            var p = new GameObject("Speed-ups").AddComponent<SpeedUpPanel>();
            p._game = game;
            p.Build();
            return p;
        }

        private void Build()
        {
            _root = UiSkin.Rect(_game.Hud.SafeRoot, "Speed-ups", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var dim = UiSkin.Image(_root, null, new Color(0f, 0f, 0f, 0.6f));
            dim.gameObject.AddComponent<Button>().onClick.AddListener(Close);
            var card = UiSkin.Rect(_root, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200f, 860f));
            UiSkin.Image(card, UiSkin.Panel);
            card.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
            var h = UiSkin.Rect(card, "Head", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(40f, -24f), new Vector2(-140f, 60f));
            _head = UiSkin.Text(h, "SPEED UP", 44f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true);
            _head.textWrappingMode = TextWrappingModes.NoWrap; _head.overflowMode = TextOverflowModes.Overflow; _head.characterSpacing = 6f;
            UiSkin.Button(card, "X", new Vector2(1f, 1f), new Vector2(-50f, -50f), new Vector2(70f, 70f), Close, false, 30f);
            var lb = UiSkin.Rect(card, "Label", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(40f, -90f), new Vector2(-80f, 44f));
            _label = UiSkin.Text(lb, "", 28f, UiSkin.Parchment, TextAlignmentOptions.TopLeft);
            var bar = UiSkin.Rect(card, "Bar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(40f, -146f), new Vector2(-80f, 50f));
            UiSkin.Image(bar, null, new Color(0f, 0f, 0f, 0.6f));
            _fill = UiSkin.Rect(bar, "Fill", Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            UiSkin.Image(_fill, null, new Color(1f, 0.78f, 0.3f));
            _left = UiSkin.Text(bar, "", 32f, Color.white, TextAlignmentOptions.Center, true);
            _left.outlineWidth = 0.2f; _left.outlineColor = new Color32(20, 12, 4, 255);
            _rows = UiSkin.Rect(card, "Rows", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(40f, -220f), new Vector2(-80f, 440f));
            var v = _rows.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 10f; v.childControlHeight = false; v.childForceExpandHeight = false; v.childControlWidth = true; v.childForceExpandWidth = true;
            var gd = UiSkin.Rect(card, "Gold", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 120f), new Vector2(500f, 50f));
            _gold = UiSkin.Text(gd, "", 30f, new Color(1f, 0.83f, 0.37f), TextAlignmentOptions.MidlineLeft, true);
            var nt = UiSkin.Rect(card, "Note", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 40f), new Vector2(640f, 70f));
            _note = UiSkin.Text(nt, "", 22f, UiSkin.Muted, TextAlignmentOptions.MidlineLeft);
            _note.textWrappingMode = TextWrappingModes.Normal;
            _finish = UiSkin.Button(card, "FINISH NOW", new Vector2(1f, 0f), new Vector2(-230f, 90f), new Vector2(400f, 120f), FinishNow, true, 34f);
            _finish.name = "FinishNow";
            _root.gameObject.SetActive(false);
        }

        /// <summary>Opens on "build" (the running construction) or "train" (the drill queue).</summary>
        public void Open(string target)
        {
            _target = target;
            _total = 0;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            _label.text = "Reading the timers...";
            Load();
        }

        public void Close() { _root.gameObject.SetActive(false); }

        private void Load()
        {
            _game.Api.Progress(reply => { if (reply.progress != null) Show(reply.progress); }, e => _game.Hud.ShowStatus(e));
        }

        private int Left()
        {
            if (_view == null) return 0;
            int raw = _target == "train" ? _view.trainSecondsLeft : _view.buildSecondsLeft;
            return Mathf.Max(0, raw - Mathf.FloorToInt(Time.unscaledTime - _viewAt));
        }

        private int Owned(string id)
        {
            if (_view?.items != null) foreach (var i in _view.items) if (i.id == id) return i.count;
            return 0;
        }

        private void Show(ProgressView view)
        {
            _view = view; _viewAt = Time.unscaledTime;
            int left = Left();
            if (left <= 0 && IsOpen) { _game.Hud.ShowStatus(_target == "train" ? "The drill is done." : "The masons are finished."); Close(); _game.Refresh(); return; }
            _total = Mathf.Max(_total, left);
            _head.text = _target == "train" ? "SPEED UP TRAINING" : "SPEED UP CONSTRUCTION";
            _label.text = (_target == "train" ? view.trainLabel : view.buildLabel);
            _gold.text = "Gold  " + view.gold.ToString("N0", CultureInfo.InvariantCulture);
            for (int i = _rows.childCount - 1; i >= 0; i--) Destroy(_rows.GetChild(i).gameObject);
            var ids = new List<string>(Core);
            if (view.items != null)
                foreach (var it in view.items)
                    if (it.count > 0 && !ids.Contains(it.id) && (it.kind == "any" || it.kind == _target)) ids.Add(it.id);
            ids.Sort((a, b) => Items.Get(a).Seconds.CompareTo(Items.Get(b).Seconds));
            int shown = 0;
            foreach (var id in ids)
            {
                if (shown++ >= 5) break;
                Row(id, Items.Get(id));
            }
            Tick();
        }

        private void Row(string id, ItemDef item)
        {
            int have = Owned(id);
            var row = UiSkin.Rect(_rows, "Speed_" + id, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(0f, 80f));
            UiSkin.Image(row, UiSkin.PanelSoft);
            var badge = UiSkin.Rect(row, "Badge", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(110f, 64f));
            UiSkin.Image(badge, UiSkin.ButtonGold);
            UiSkin.Text(badge, Short(item.Seconds), 30f, new Color(0.2f, 0.12f, 0.04f), TextAlignmentOptions.Center, true);
            var tx = UiSkin.Rect(row, "Name", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            tx.offsetMin = new Vector2(140f, 0f); tx.offsetMax = new Vector2(-300f, 0f);
            UiSkin.Text(tx, item.Name + "\n<size=75%><color=#C9BFA8>" + (have > 0 ? "Owned ×" + have : "None in the bag") + "</color></size>", 28f, UiSkin.Parchment, TextAlignmentOptions.MidlineLeft, true);
            var offer = Shop.Offers;
            ShopOffer buy = null;
            foreach (var o in offer) if (o.ItemId == id && o.Enabled) buy = o;
            Button b;
            if (have > 0) b = UiSkin.Button(row, "USE", new Vector2(1f, 0.5f), new Vector2(-140f, 0f), new Vector2(260f, 68f), () => Use(id), true, 30f);
            else if (buy != null)
            {
                var price = buy.Gold;
                b = UiSkin.Button(row, "BUY & USE · " + price + "g", new Vector2(1f, 0.5f), new Vector2(-140f, 0f), new Vector2(260f, 68f), () => BuyAndUse(buy.Id, id), false, 24f);
                b.interactable = _view.gold >= price;
            }
            else { b = UiSkin.Button(row, "NONE", new Vector2(1f, 0.5f), new Vector2(-140f, 0f), new Vector2(260f, 68f), null, false, 26f); b.interactable = false; }
            b.name = "SpeedUse_" + id;
        }

        private static string Short(int seconds) => seconds >= 3600 ? (seconds / 3600) + "h" : (seconds / 60) + "m";

        private void Act(DeskRequest req, string done, Action next = null)
        {
            if (_busy) return;
            _busy = true;
            _game.Api.ProgressAct(req, "speed-" + req.action + "-" + Guid.NewGuid().ToString("N"), reply =>
            {
                _busy = false;
                if (!string.IsNullOrEmpty(reply.error)) { _game.Hud.ShowStatus(string.IsNullOrEmpty(reply.message) ? reply.error : reply.message); Load(); return; }
                if (next != null) { next(); return; }
                if (reply.secondsSaved > 0) _game.Hud.ShowStatus(done + " " + GameBootstrap.FormatSpan(TimeSpan.FromSeconds(reply.secondsSaved)) + " saved.");
                _game.Refresh();
                if (_target == "train") _game.Field?.Refresh();
                if (reply.progress != null) Show(reply.progress); else Load();
            }, e => { _busy = false; _game.Hud.ShowStatus(e); Load(); });
        }

        private void Use(string itemId) => Act(new DeskRequest { action = "use_item", itemId = itemId, target = _target, count = 1 }, _target == "train" ? "The drill sergeants hurry." : "The masons hurry.");

        private void BuyAndUse(string offerId, string itemId) => Act(new DeskRequest { action = "buy", offerId = offerId, count = 1 }, "", () => Use(itemId));

        private void FinishNow() => Act(new DeskRequest { action = "finish_now", target = _target }, "Finished at once:");

        private void Tick()
        {
            if (_view == null) return;
            int left = Left();
            _left.text = left > 0 ? GameBootstrap.FormatSpan(TimeSpan.FromSeconds(left)) + " left" : "done";
            _fill.anchorMax = new Vector2(_total > 0 ? Mathf.Clamp01(1f - left / (float)_total) : 1f, 1f);
            int gold = SpeedUps.FinishGold(left);
            bool can = left > 0 && _view.gold >= gold && !_busy;
            _finish.GetComponentInChildren<TextMeshProUGUI>().text = "FINISH NOW\n<size=70%>" + gold + " gold</size>";
            _finish.interactable = can;
            _finish.GetComponent<Image>().sprite = can ? UiSkin.ButtonGold : UiSkin.ButtonDisabled;
            _note.text = left > 0 && _view.gold < gold ? "Not enough gold to finish now. Gold comes from quests, the daily reward and events." : "Finishing now costs " + SpeedUps.GoldPerMinute + " gold per minute left.";
        }

        private float _next;
        private void Update()
        {
            if (!IsOpen || _view == null) return;
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;
            if (Left() <= 0 && !_busy) { Close(); _game.Refresh(); return; }
            Tick();
        }
    }
}
