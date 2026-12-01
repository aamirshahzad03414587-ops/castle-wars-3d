using System.Collections.Generic;
using System;
using System.Globalization;
using System.Linq;
using CastleWars.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CastleWars.Client
{
    /// <summary>
    /// The starter-quest tracker on the city HUD (t74u): the current step of the chain, its live progress against the real
    /// city, the reward, and CLAIM. The step, the progress and the claim are all decided by the shared ProgressionDesk on
    /// the server or in the offline realm; this widget only reads /api/progress and posts claim_campaign.
    /// </summary>
    public sealed class QuestTracker : MonoBehaviour
    {
        public CityApi Api;
        public Action<string> Status;
        public Action Changed;
        public Action OpenDetails;
        public CampaignView Current;

        private GameObject _root;
        private TextMeshProUGUI _head, _title, _goal, _reward, _next, _count;
        private RectTransform _fill;
        private Button _claim;
        public Button ClaimButton => _claim;
        /// <summary>Raised after a successful claim: the quest title, resources granted and the items line.</summary>
        public Action<string, List<(string id, double amount)>, string> Rewarded;
        private TextMeshProUGUI _claimLabel;
        private float _lastRead = -99f;
        private int _keySeq;

        public static QuestTracker Create(Transform cityRoot, CityApi api)
        {
            var go = new GameObject("Quest tracker");
            go.transform.SetParent(cityRoot, false);
            var t = go.AddComponent<QuestTracker>();
            t.Api = api;
            t.Build(cityRoot);
            return t;
        }

        private RectTransform _rt;
        private TextMeshProUGUI _toggleLabel;
        private bool _expanded;
        private const float Collapsed = 118f, Expanded = 236f;

        /// <summary>t83u: a compact strip (quest line, progress bar, one button) that unfolds to show the reward and what
        /// comes next. It starts folded; the choice is remembered on the phone.</summary>
        private void Build(Transform cityRoot)
        {
            _rt = UiSkin.Rect(cityRoot, "Starter quests", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -186f), new Vector2(680f, Collapsed));
            var rt = _rt;
            _root = rt.gameObject;
            UiSkin.Image(rt, UiSkin.Panel);
            _head = Text(rt, new Vector2(70f, -10f), new Vector2(-250f, 30f), 20f, UiSkin.Gold, true);
            _title = Text(rt, new Vector2(70f, -36f), new Vector2(-250f, 38f), 28f, UiSkin.Parchment, true);
            _title.enableAutoSizing = true; _title.fontSizeMin = 18f; _title.fontSizeMax = 28f;
            var barBg = UiSkin.Rect(rt, "Bar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(18f, -80f), new Vector2(-200f, 28f));
            UiSkin.Image(barBg, null, new Color(0f, 0f, 0f, 0.45f));
            _fill = UiSkin.Rect(barBg, "Fill", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            UiSkin.Image(_fill, null, new Color(0.55f, 0.86f, 0.45f, 0.95f));
            _count = UiSkin.Text(barBg, "", 19f, Color.white, TextAlignmentOptions.Center, true);
            _count.textWrappingMode = TextWrappingModes.NoWrap; _count.enableAutoSizing = true; _count.fontSizeMin = 13f; _count.fontSizeMax = 19f;
            _goal = Text(rt, new Vector2(18f, -122f), new Vector2(-36f, 32f), 24f, UiSkin.Parchment, false);
            _reward = Text(rt, new Vector2(18f, -156f), new Vector2(-36f, 34f), 21f, UiSkin.Gold, false);
            _next = Text(rt, new Vector2(18f, -194f), new Vector2(-36f, 32f), 19f, UiSkin.Muted, false);
            _claim = UiSkin.Button(rt, "CLAIM", new Vector2(1f, 1f), new Vector2(-96f, -58f), new Vector2(170f, 84f), Press, true, 28f);
            _claimLabel = _claim.GetComponentInChildren<TextMeshProUGUI>();
            var toggle = UiSkin.Button(rt, "+", new Vector2(0f, 1f), new Vector2(38f, -34f), new Vector2(52f, 52f), Toggle, false, 30f);
            _toggleLabel = toggle.GetComponentInChildren<TextMeshProUGUI>();
            _expanded = PlayerPrefs.GetInt("cw.quest.expanded", 0) == 1;
            Layout();
            _root.SetActive(false);
        }

        private void Toggle()
        {
            _expanded = !_expanded;
            PlayerPrefs.SetInt("cw.quest.expanded", _expanded ? 1 : 0);
            Layout();
        }

        public void SetExpanded(bool expanded) { _expanded = expanded; Layout(); }

        private void Layout()
        {
            _rt.sizeDelta = new Vector2(_rt.sizeDelta.x, _expanded ? Expanded : Collapsed);
            _goal.gameObject.SetActive(_expanded); _reward.gameObject.SetActive(_expanded); _next.gameObject.SetActive(_expanded);
            if (_toggleLabel != null) _toggleLabel.text = _expanded ? "-" : "+";
        }

        private static TextMeshProUGUI Text(RectTransform parent, Vector2 pos, Vector2 size, float fontSize, Color color, bool bold)
        {
            var rt = UiSkin.Rect(parent, "Text", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), pos, size);
            var t = UiSkin.Text(rt, "", fontSize, color, TextAlignmentOptions.TopLeft, bold);
            t.richText = true;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        /// <summary>Re-reads the chain, at most once a second (the city refresh calls this after every action).</summary>
        public void Refresh(bool force = false)
        {
            if (!force && Time.unscaledTime - _lastRead < 1f) return;
            _lastRead = Time.unscaledTime;
            Api.Progress(reply => { if (reply.progress != null) Show(reply.progress.campaign); }, _ => { });
        }

        public void Show(CampaignView c)
        {
            Current = c;
            if (c == null) { _root.SetActive(false); return; }
            _root.SetActive(true);
            if (c.finished)
            {
                _head.text = "THE LAST BANNER";
                _title.text = "A crown of our own";
                _goal.text = "Daily quests, events and the war await.";
                _fill.anchorMax = new Vector2(1f, 1f); _count.text = c.total + "/" + c.total;
                _reward.text = ""; _next.text = "";
                _claim.interactable = true; _claimLabel.text = "QUESTS";
                return;
            }
            int chapter = c.chapterNo > 0 ? c.chapterNo : Chapters.Number(c.band);
            _head.text = (c.chapterSteps > 0 ? "STEP " + (c.chapterStep + 1) + "/" + c.chapterSteps : "QUEST " + (c.index + 1) + "/" + c.total) + "  ·  CHAPTER " + Chapters.Numeral(chapter);
            _title.text = c.title;
            _goal.text = c.goal;
            float pct = c.target > 0 ? Mathf.Clamp01(c.value / (float)c.target) : 0f;
            _fill.anchorMax = new Vector2(pct, 1f);
            _count.text = c.goal + "  " + c.value.ToString("N0", CultureInfo.InvariantCulture) + "/" + c.target.ToString("N0", CultureInfo.InvariantCulture);
            _reward.text = "Reward: " + c.reward;
            _next.text = c.next != null && c.next.Count > 0 ? "Next: " + string.Join(" · ", c.next.Take(2).Select(n => n.title)) : "";
            _claim.interactable = true;
            _claimLabel.text = c.done ? "CLAIM" : "QUESTS";
            _claim.GetComponent<Image>().sprite = c.done ? UiSkin.ButtonGold : UiSkin.ButtonSteel;
            _claimLabel.color = c.done ? new Color(0.22f, 0.13f, 0.04f) : UiSkin.Parchment;
        }

        private void Press()
        {
            if (Current == null || !Current.done || Current.finished) { OpenDetails?.Invoke(); return; }
            Claim();
        }

        /// <summary>M11: tells the server the lord has looked at what the current look-here step points to (the
        /// server checks it is the current step). Only sent while that step is current and not yet done.</summary>
        public void Mark(string stepId)
        {
            var c = Current;
            if (c == null || c.finished || !c.mark || c.done || c.stepId != stepId) return;
            c.done = true; // optimistic, so a double tap sends once; the reply restores the truth
            string key = "story-mark-" + stepId + "-" + DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture);
            Api.ProgressAct(new DeskRequest { action = "story_mark", stepId = stepId }, key, reply =>
            {
                if (reply.progress != null) Show(reply.progress.campaign);
            }, _ => Refresh(true));
        }

        public void Claim(Action after = null)
        {
            string key = "quest-claim-" + DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture) + "-" + (++_keySeq);
            Api.ProgressAct(new DeskRequest { action = "claim_campaign" }, key, reply =>
            {
                if (!string.IsNullOrEmpty(reply.error)) Status?.Invoke(string.IsNullOrEmpty(reply.message) ? reply.error : reply.message);
                else
                {
                    var got = reply.granted != null && reply.granted.Count > 0 ? string.Join(", ", reply.granted.Select(g => g.amount.ToString("N0", CultureInfo.InvariantCulture) + " " + g.id)) : "";
                    var items = reply.itemsGranted != null && reply.itemsGranted.Count > 0 ? Items.Describe(reply.itemsGranted) : "";
                    Status?.Invoke("Quest complete! " + string.Join(", ", new[] { got, items }.Where(s => s.Length > 0)) + ".");
                    var list = new List<(string, double)>();
                    if (reply.granted != null) foreach (var g in reply.granted) list.Add((g.id, (double)g.amount));
                    Rewarded?.Invoke(Current != null ? Current.title : "", list, items);
                    Changed?.Invoke();
                }
                if (reply.progress != null) Show(reply.progress.campaign);
                after?.Invoke();
            }, e => { Status?.Invoke(e); after?.Invoke(); });
        }
    }
}
