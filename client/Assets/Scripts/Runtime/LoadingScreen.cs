using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CastleWars.Client
{
    /// <summary>
    /// t87u: the loading screen. Full-screen splash art (a clean render of the game's own living city, made by the
    /// shot pipeline), the title, a real progress bar and a tip. It covers the start-up warm-up of the heavy art and
    /// the trip into the kingdom (sign-in, then the first city payload). A failed trip shows the reason, RETRY and BACK.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        private static readonly string[] Warm =
        {
            "Art/Estate/Estate_Farm", "Art/Estate/Estate_Sawmill", "Art/Estate/Estate_Quarry", "Art/Estate/Estate_Mine",
            "Art/Estate/Estate_GoldMine", "Art/Estate/Estate_Barracks", "Art/Estate/Estate_Smithy", "Art/Estate/Estate_Windmill",
            "Art/Estate/Estate_Sheep", "Art/Estate/Estate_Chest", "Art/Estate/Estate_Gauntlet",
            "Art/Estate/Estate_Academy", "Art/Estate/Estate_Hospital", "Art/Estate/Estate_Tavern", "Art/Estate/Estate_Warehouse",
            "Art/Estate/Estate_Market", "Art/Estate/Estate_Embassy", "Art/Estate/Estate_Watchtower", "Art/Estate/Estate_Gatehouse",
        };
        private static readonly string[] Tips =
        {
            "Upgrade the keep to unlock new halls.",
            "Farms feed the troops: watch your food before you train.",
            "A shield keeps raiders away while you grow.",
            "Collect often - storehouses fill up.",
            "Chapter tasks pay out when you CLAIM them.",
        };

        private CanvasGroup _group;
        private RectTransform _fill, _error;
        private TextMeshProUGUI _stage, _pct, _tip, _errorText;
        private float _target, _shown;
        private bool _warmed, _busy, _waitingCity;
        private Action _retry, _back;
        public bool Visible => _group.gameObject.activeSelf;
        public float Progress => _shown;

        public static LoadingScreen Create(Transform canvas)
        {
            var l = new GameObject("Loading screen").AddComponent<LoadingScreen>();
            l.Build(canvas);
            return l;
        }

        private void Build(Transform canvas)
        {
            var root = UiSkin.Rect(canvas, "Loading", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _group = root.gameObject.AddComponent<CanvasGroup>();
            UiSkin.Image(root, null, new Color(0.06f, 0.05f, 0.04f, 1f));
            var art = UiSkin.Rect(root, "Splash art", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var raw = art.gameObject.AddComponent<RawImage>();
            raw.texture = Resources.Load<Texture2D>("Splash/Splash");
            raw.raycastTarget = false;
            var fit = art.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = 16f / 9f;
            // a dark band at the bottom and a soft vignette at the top keep the text readable
            var low = UiSkin.Rect(root, "Shade", Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 300f));
            UiSkin.Image(low, null, new Color(0f, 0f, 0f, 0.62f)).raycastTarget = false;
            var top = UiSkin.Rect(root, "Crown", new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 250f));
            UiSkin.Image(top, null, new Color(0f, 0f, 0f, 0.42f)).raycastTarget = false;
            var t = UiSkin.Rect(root, "Title", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1400f, 120f));
            var title = UiSkin.Text(t, "CASTLE WARS", 104f, UiSkin.Gold, TextAlignmentOptions.Center, true);
            title.characterSpacing = 14f; title.textWrappingMode = TextWrappingModes.NoWrap; title.overflowMode = TextOverflowModes.Overflow;
            title.outlineWidth = 0.18f; title.outlineColor = new Color32(30, 18, 6, 255);
            var s = UiSkin.Rect(root, "Subtitle", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(1400f, 50f));
            UiSkin.Text(s, "THE LAST BANNER", 34f, UiSkin.Parchment, TextAlignmentOptions.Center, true).characterSpacing = 18f;

            var st = UiSkin.Rect(root, "Stage", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-60f, 150f), new Vector2(1280f, 50f));
            _stage = UiSkin.Text(st, "", 32f, UiSkin.Parchment, TextAlignmentOptions.Left, true);
            var pc = UiSkin.Rect(root, "Percent", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(640f, 150f), new Vector2(160f, 50f));
            _pct = UiSkin.Text(pc, "", 32f, UiSkin.Gold, TextAlignmentOptions.Right, true);
            var bar = UiSkin.Rect(root, "Bar", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 108f), new Vector2(1440f, 34f));
            UiSkin.Image(bar, UiSkin.Panel);
            var inner = UiSkin.Rect(bar, "Track", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-12f, -12f));
            UiSkin.Image(inner, null, new Color(0f, 0f, 0f, 0.7f));
            _fill = UiSkin.Rect(inner, "Fill", Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            UiSkin.Image(_fill, null, new Color(1f, 0.78f, 0.3f));
            var tp = UiSkin.Rect(root, "Tip", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1440f, 50f));
            _tip = UiSkin.Text(tp, "", 26f, new Color(0.85f, 0.8f, 0.7f), TextAlignmentOptions.Center);

            _error = UiSkin.Rect(root, "Error", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(1000f, 330f));
            UiSkin.Image(_error, UiSkin.Panel);
            var eh = UiSkin.Rect(_error, "Head", new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(-60f, 50f));
            var head = UiSkin.Text(eh, "THE ROAD IS CLOSED", 40f, UiSkin.Gold, TextAlignmentOptions.Center, true);
            head.characterSpacing = 6f; head.textWrappingMode = TextWrappingModes.NoWrap; head.overflowMode = TextOverflowModes.Overflow;
            var et = UiSkin.Rect(_error, "Reason", new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(-80f, 110f));
            _errorText = UiSkin.Text(et, "", 28f, UiSkin.Parchment, TextAlignmentOptions.Center);
            _errorText.textWrappingMode = TextWrappingModes.Normal;
            UiSkin.Button(_error, "RETRY", new Vector2(0.5f, 0f), new Vector2(-170f, 70f), new Vector2(300f, 90f), () => { var r = _retry; _error.gameObject.SetActive(false); r?.Invoke(); }).name = "LoadingRetry";
            UiSkin.Button(_error, "BACK", new Vector2(0.5f, 0f), new Vector2(170f, 70f), new Vector2(300f, 90f), () => { Hide(true); _back?.Invoke(); }, false).name = "LoadingBack";
            _error.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
        }

        /// <summary>Start-up: warm the heavy estate art up while the splash shows, then reveal the title screen.</summary>
        public void Boot()
        {
            Show("Preparing the march");
            StartCoroutine(WarmUp(() => { _target = 1f; StartCoroutine(FadeOut(0.35f)); }));
        }

        /// <summary>The trip into a kingdom: shown until the first city arrives (Arrived) or the trip fails (Failed).</summary>
        public void Begin(string stage, Action retry, Action back)
        {
            if (ShotDirector.Enabled) return; // the shot fixtures photograph it with Pose instead
            _retry = retry; _back = back;
            Show(stage);
            _target = 0.15f;
            _waitingCity = true;
            if (!_warmed) StartCoroutine(WarmUp(null));
        }

        public void SignedIn() { if (!_waitingCity) return; _target = Mathf.Max(_target, 0.7f); _stage.text = "Raising the banners"; }

        public void Arrived()
        {
            if (!_waitingCity) return;
            _waitingCity = false;
            _target = 1f;
            _stage.text = "Welcome home";
            StartCoroutine(FadeOut(0.5f));
        }

        public void Failed(string message)
        {
            if (!_waitingCity || !Visible) return;
            _waitingCity = false;
            _stage.text = "The gates did not open";
            _errorText.text = string.IsNullOrEmpty(message) ? "No answer from the realm." : message;
            _error.gameObject.SetActive(true);
        }

        private void Show(string stage)
        {
            StopAllCoroutines();
            _group.gameObject.SetActive(true);
            _group.transform.SetAsLastSibling();
            _group.alpha = 1f;
            _group.blocksRaycasts = true;
            _error.gameObject.SetActive(false);
            _stage.text = stage;
            _tip.text = "Tip: " + Tips[UnityEngine.Random.Range(0, Tips.Length)];
            _shown = 0f; _target = 0.05f;
            _busy = true;
        }

        public void Hide(bool now = false)
        {
            _waitingCity = false;
            if (now) { _group.gameObject.SetActive(false); _busy = false; return; }
            StartCoroutine(FadeOut(0.3f));
        }

        private IEnumerator WarmUp(Action done)
        {
            for (int i = 0; i < Warm.Length; i++)
            {
                var req = Resources.LoadAsync<GameObject>(Warm[i]);
                while (!req.isDone)
                {
                    _target = Mathf.Max(_target, 0.6f * (i + req.progress) / Warm.Length);
                    yield return null;
                }
                _target = Mathf.Max(_target, 0.6f * (i + 1) / Warm.Length);
            }
            _warmed = true;
            done?.Invoke();
        }

        private IEnumerator FadeOut(float hold)
        {
            while (_shown < 0.995f) yield return null;
            yield return new WaitForSecondsRealtime(hold);
            _group.blocksRaycasts = false;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.4f) { _group.alpha = 1f - t; yield return null; }
            _group.gameObject.SetActive(false);
            _busy = false;
        }

        private void Update()
        {
            if (!_busy) return;
            // a slow creep while the server thinks, never past the next real milestone
            if (_waitingCity && _target < 0.92f) _target += Time.unscaledDeltaTime * 0.03f;
            _shown = Mathf.MoveTowards(_shown, _target, Time.unscaledDeltaTime * 1.4f);
            _fill.anchorMax = new Vector2(Mathf.Clamp01(_shown), 1f);
            _pct.text = Mathf.RoundToInt(_shown * 100f) + "%";
        }

        /// <summary>Shots: freeze the screen at a given progress to photograph it.</summary>
        public void Pose(string stage, float progress, string error = null)
        {
            Show(stage);
            _shown = _target = progress;
            _busy = true; _waitingCity = error == null;
            if (error != null) { _errorText.text = error; _error.gameObject.SetActive(true); _stage.text = "The gates did not open"; }
            Update();
            _busy = false;
        }
    }
}
