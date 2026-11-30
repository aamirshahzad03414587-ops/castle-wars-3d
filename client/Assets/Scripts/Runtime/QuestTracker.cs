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

        private void Build(Transform cityRoot)
        {
            var rt = UiSkin.Rect(cityRoot, "Starter quests", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -186f), new Vector2(660f, 330f));
            _root = rt.gameObject;
            UiSkin.Image(rt, UiSkin.Panel);
            _head = Text(rt, new Vector2(24f, -14f), new Vector2(-48f, 40f), 24f, UiSkin.Gold, true);
            _title = Text(rt, new Vector2(24f, -50f), new Vector2(-48f, 46f), 34f, UiSkin.Parchment, true);
            _goal = Text(rt, new Vector2(24f, -98f), new Vector2(-48f, 36f), 26f, UiSkin.Parchment, false);
            var barBg = UiSkin.Rect(rt, "Bar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(24f, -142f), new Vector2(-48f, 30f));
            UiSkin.Image(barBg, null, new Color(0f, 0f, 0f, 0.45f));
            _fill = UiSkin.Rect(barBg, "Fill", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            UiSkin.Image(_fill, null, new Color(0.55f, 0.86f, 0.45f, 0.95f));
            _count = UiSkin.Text(barBg, "", 22f, Color.white, TextAlignmentOptions.Center, true);
            _reward = Text(rt, new Vector2(24f, -180f), new Vector2(-48f, 64f), 22f, UiSkin.Gold, false);
            _reward.textWrappingMode = TextWrappingModes.Normal;
            _next = Text(rt, new Vector2(24f, -246f), new Vector2(-300f, 70f), 20f, UiSkin.Muted, false);
            _next.textWrappingMode = TextWrappingModes.Normal;
            _claim = UiSkin.Button(rt, "CLAIM", new Vector2(1f, 0f), new Vector2(-136f, 50f), new Vector2(240f, 80f), Press, true, 32f);
            _claimLabel = _claim.GetComponentInChildren<TextMeshProUGUI>();
            _root.SetActive(false);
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
                _head.text = "STARTER QUESTS COMPLETE";
                _title.text = "The ruin is rebuilt";
                _goal.text = "Daily quests, events and the war await.";
                _fill.anchorMax = new Vector2(1f, 1f); _count.text = c.total + "/" + c.total;
                _reward.text = ""; _next.text = "";
                _claim.interactable = true; _claimLabel.text = "QUESTS";
                return;
            }
            _head.text = "STARTER QUEST " + (c.index + 1) + "/" + c.total + "  ·  KEEP " + c.band;
            _title.text = c.title;
            _goal.text = c.goal;
            float pct = c.target > 0 ? Mathf.Clamp01(c.value / (float)c.target) : 0f;
            _fill.anchorMax = new Vector2(pct, 1f);
            _count.text = c.value.ToString("N0", CultureInfo.InvariantCulture) + " / " + c.target.ToString("N0", CultureInfo.InvariantCulture);
            _reward.text = "Reward: " + c.reward;
            _next.text = c.next != null && c.next.Count > 0 ? "Next: " + string.Join(" · ", c.next.Take(2).Select(n => n.title)) : "";
            _claim.interactable = true;
            _claimLabel.text = c.done ? "CLAIM" : "DETAILS";
            _claim.GetComponent<Image>().sprite = c.done ? UiSkin.ButtonGold : UiSkin.ButtonSteel;
            _claimLabel.color = c.done ? new Color(0.22f, 0.13f, 0.04f) : UiSkin.Parchment;
        }

        private void Press()
        {
            if (Current == null || !Current.done || Current.finished) { OpenDetails?.Invoke(); return; }
            Claim();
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
                    Changed?.Invoke();
                }
                if (reply.progress != null) Show(reply.progress.campaign);
                after?.Invoke();
            }, e => { Status?.Invoke(e); after?.Invoke(); });
        }
    }
}
