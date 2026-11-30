using System;
using System.Collections.Generic;
using CastleWars.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CastleWars.Client
{
    /// <summary>
    /// Landscape phone HUD in dark steel and gold. Reference 2400x1080, scaled by height, kept inside the safe area.
    /// Top: lord panel and the resource bar. Left: the selected hall card. Bottom: the build strip.
    /// Right: big thumb buttons for the field, collecting, time of day and graphics.
    /// </summary>
    public sealed class CityHud : MonoBehaviour
    {
        public TMP_InputField ServerField;
        public TMP_InputField NameField;
        public TMP_InputField EmailField;
        public TMP_InputField PasswordField;
        public TextMeshProUGUI Status;
        public TextMeshProUGUI Band;
        public TextMeshProUGUI Detail;
        public TextMeshProUGUI DetailTitle;
        public TextMeshProUGUI DetailCost;
        public Image DetailIcon;
        public GameObject LoginRoot;
        public GameObject CityRoot;
        public GameObject DetailRoot;
        public GameObject AdvancedRoot;
        public RectTransform BuildList;
        public GameObject BuildRoot;
        public Button UpgradeButton;
        public TextMeshProUGUI UpgradeLabel;
        public RectTransform SafeRoot;

        public Action OnPlay;
        /// <summary>"offline" (the kingdom saved on this phone) or "online" (the server address below).</summary>
        public string Realm = "offline";
        public Action<string> OnRealm;
        public Action OnTestServer;
        public Action OnSwitchRealm;
        public TextMeshProUGUI ServerNote;
        public TextMeshProUGUI RealmLine;
        private Button _realmPhone, _realmOnline;
        private TextMeshProUGUI _playNote;
        public Action OnGuest;
        public Action OnLogin;
        public Action OnRegister;
        public Action OnCollect;
        public Action OnField;
        public Action OnUpgrade;
        public Action<string> OnBuild;
        public Action<int> OnPreset;
        public Action OnToggleDay;
        public Action OnCloseDetail;
        public Action OnKingdom;
        public Action OnAlliance;
        public Action OnWorld;
        public Action OnShop;
        public Action OnChat;

        private TextMeshProUGUI _lordName;
        private TextMeshProUGUI _lordInfo;
        private TextMeshProUGUI _castleLevel;
        private readonly Dictionary<string, TextMeshProUGUI> _amounts = new Dictionary<string, TextMeshProUGUI>();
        private readonly Dictionary<string, TextMeshProUGUI> _rates = new Dictionary<string, TextMeshProUGUI>();
        private GameObject _settings;
        private float _statusUntil;
        private CanvasGroup _statusGroup;
        private Rect _lastSafe;

        public static CityHud Create()
        {
            var root = new GameObject("HUD");
            var hud = root.AddComponent<CityHud>();
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(2400f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            root.AddComponent<GraphicRaycaster>();
            hud.SafeRoot = UiSkin.Rect(root.transform, "Safe", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            hud.BuildCity();
            hud.BuildLogin();
            hud.BuildStatus();
            hud.ApplySafeArea();
            return hud;
        }

        private void Update()
        {
            if (Screen.safeArea != _lastSafe) ApplySafeArea();
            if (_statusGroup != null)
            {
                float target = Time.unscaledTime < _statusUntil ? 1f : 0f;
                _statusGroup.alpha = Mathf.MoveTowards(_statusGroup.alpha, target, Time.unscaledDeltaTime * 3f);
            }
        }

        private void ApplySafeArea()
        {
            _lastSafe = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            SafeRoot.anchorMin = new Vector2(_lastSafe.xMin / Screen.width, _lastSafe.yMin / Screen.height);
            SafeRoot.anchorMax = new Vector2(_lastSafe.xMax / Screen.width, _lastSafe.yMax / Screen.height);
            SafeRoot.offsetMin = Vector2.zero;
            SafeRoot.offsetMax = Vector2.zero;
        }

        // ---------------- login ----------------

        private void BuildLogin()
        {
            var rt = UiSkin.Rect(SafeRoot.parent, "Login", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            LoginRoot = rt.gameObject;
            var shade = UiSkin.Rect(rt, "Shade", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UiSkin.Image(shade, UiSkin.Shade, new Color(1f, 1f, 1f, 0.9f));
            var titleRt = UiSkin.Rect(rt, "Title", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(1800f, 200f));
            var title = UiSkin.Text(titleRt, "CASTLE WARS", 150f, UiSkin.Gold, TextAlignmentOptions.Center, true);
            title.overflowMode = TextOverflowModes.Overflow; // a 150 pt line is taller than the box; Ellipsis hid it entirely
            // drop shadow under the gold title
            var shadowRt = UiSkin.Rect(rt, "Title shadow", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(6f, -128f), new Vector2(1800f, 200f));
            UiSkin.Text(shadowRt, "CASTLE WARS", 150f, new Color(0.16f, 0.09f, 0.03f, 0.85f), TextAlignmentOptions.Center, true).overflowMode = TextOverflowModes.Overflow;
            shadowRt.SetSiblingIndex(titleRt.GetSiblingIndex());
            var subRt = UiSkin.Rect(rt, "Subtitle", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -320f), new Vector2(1600f, 70f));
            var sub = UiSkin.Text(subRt, "THRONES OF THE ETERNAL WAR", 46f, UiSkin.Parchment, TextAlignmentOptions.Center, true);
            sub.characterSpacing = 8f;

            var play = UiSkin.Button(rt, "PLAY", new Vector2(0.5f, 0f), new Vector2(0f, 300f), new Vector2(620f, 150f), () => OnPlay?.Invoke(), true, 64f);
            var note = UiSkin.Rect(rt, "Note", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 190f), new Vector2(1600f, 60f));
            _playNote = UiSkin.Text(note, "", 30f, UiSkin.Muted, TextAlignmentOptions.Center);
            // the realm switch: this phone (offline save) or an online server
            var realmLabel = UiSkin.Rect(rt, "Realm label", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-400f, 215f), new Vector2(600f, 50f));
            UiSkin.Text(realmLabel, "REALM", 28f, UiSkin.Gold, TextAlignmentOptions.Center, true);
            _realmPhone = UiSkin.Button(rt, "THIS PHONE", new Vector2(1f, 0f), new Vector2(-545f, 120f), new Vector2(280f, 100f), () => SetRealm("offline", true), true, 28f);
            _realmOnline = UiSkin.Button(rt, "ONLINE", new Vector2(1f, 0f), new Vector2(-255f, 120f), new Vector2(280f, 100f), () => SetRealm("online", true), false, 28f);

            var adv = UiSkin.Rect(rt, "Online", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1100f, 620f));
            AdvancedRoot = adv.gameObject;
            UiSkin.Image(adv, UiSkin.Panel);
            var head = UiSkin.Rect(adv, "Head", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(1000f, 70f));
            UiSkin.Text(head, "ONLINE REALM", 44f, UiSkin.Gold, TextAlignmentOptions.Center, true);
            ServerField = Field(adv, "Server address", GameBootstrap.LiveServer, new Vector2(0f, 150f));
            NameField = Field(adv, "Lord name", "Aamir", new Vector2(0f, 50f));
            EmailField = Field(adv, "Email", "", new Vector2(0f, -50f));
            PasswordField = Field(adv, "Password", "", new Vector2(0f, -150f));
            PasswordField.contentType = TMP_InputField.ContentType.Password;
            UiSkin.Button(adv, "X", new Vector2(1f, 1f), new Vector2(-50f, -50f), new Vector2(70f, 70f), () => AdvancedRoot.SetActive(false), false, 30f);
            UiSkin.Button(adv, "TEST", new Vector2(1f, 1f), new Vector2(-180f, -50f), new Vector2(150f, 64f), () => OnTestServer?.Invoke(), false, 26f);
            var sn = UiSkin.Rect(adv, "Server note", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(760f, 50f));
            ServerNote = UiSkin.Text(sn, "A free server sleeps when idle; the first call can take a minute.", 24f, UiSkin.Muted, TextAlignmentOptions.Center);
            ServerNote.richText = true;
            UiSkin.Button(adv, "GUEST", new Vector2(0.5f, 0f), new Vector2(-340f, 70f), new Vector2(300f, 90f), () => OnGuest?.Invoke(), true, 32f);
            UiSkin.Button(adv, "SIGN IN", new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(300f, 90f), () => OnLogin?.Invoke(), false, 32f);
            UiSkin.Button(adv, "REGISTER", new Vector2(0.5f, 0f), new Vector2(340f, 70f), new Vector2(300f, 90f), () => OnRegister?.Invoke(), false, 32f);
            AdvancedRoot.SetActive(false);
        }

        /// <summary>Highlights the chosen realm; choosing ONLINE opens the server panel.</summary>
        public void SetRealm(string realm, bool fromTap)
        {
            Realm = realm == "online" ? "online" : "offline";
            bool online = Realm == "online";
            _realmPhone.GetComponent<Image>().sprite = online ? UiSkin.ButtonSteel : UiSkin.ButtonGold;
            _realmOnline.GetComponent<Image>().sprite = online ? UiSkin.ButtonGold : UiSkin.ButtonSteel;
            _realmPhone.GetComponentInChildren<TextMeshProUGUI>().color = online ? UiSkin.Parchment : new Color(0.22f, 0.13f, 0.04f);
            _realmOnline.GetComponentInChildren<TextMeshProUGUI>().color = online ? new Color(0.22f, 0.13f, 0.04f) : UiSkin.Parchment;
            _playNote.text = online
                ? "PLAY joins " + (ServerField != null ? ServerField.text : "the server") + " as a guest. Sign in or register in the server panel."
                : "Your kingdom is saved on this phone. Bot lords fill the state, the alliances and the war.";
            if (fromTap) { AdvancedRoot.SetActive(online); OnRealm?.Invoke(Realm); }
        }

        private TMP_InputField Field(RectTransform parent, string label, string value, Vector2 pos)
        {
            var row = UiSkin.Rect(parent, label, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(960f, 80f));
            var labelRt = UiSkin.Rect(row, "Label", new Vector2(0f, 0f), new Vector2(0.3f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            UiSkin.Text(labelRt, label, 30f, UiSkin.Muted, TextAlignmentOptions.MidlineLeft);
            var box = UiSkin.Rect(row, "Box", new Vector2(0.32f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UiSkin.Image(box, UiSkin.PanelSoft);
            var area = UiSkin.Rect(box, "Text Area", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-40f, -16f));
            area.gameObject.AddComponent<RectMask2D>();
            var text = UiSkin.Text(area, "", 32f, UiSkin.Parchment, TextAlignmentOptions.MidlineLeft);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var input = box.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = text;
            input.fontAsset = UiSkin.BodyFont;
            input.pointSize = 32f;
            input.text = value;
            return input;
        }

        // ---------------- city ----------------

        private void BuildCity()
        {
            CityRoot = UiSkin.Rect(SafeRoot, "City", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).gameObject;
            var top = UiSkin.Rect(CityRoot.transform, "Top shade", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 40f), new Vector2(0f, 260f));
            UiSkin.Image(top, UiSkin.ShadeTop);
            top.GetComponent<Image>().raycastTarget = false;

            // Lord panel
            var lord = UiSkin.Rect(CityRoot.transform, "Lord", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -20f), new Vector2(560f, 150f));
            UiSkin.Image(lord, UiSkin.Panel);
            var crest = UiSkin.Rect(lord, "Crest", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(80f, 0f), new Vector2(150f, 150f));
            UiSkin.Image(crest, UiSkin.CircleGold);
            var crestIcon = UiSkin.Rect(crest, "Keep", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, -24f));
            var crestImg = UiSkin.Image(crestIcon, null);
            crestImg.preserveAspect = true;
            StartCoroutine(Later(() => crestImg.sprite = IconFactory.Model("Castle/Castle_Keep", null, 35f)));
            var lvRt = UiSkin.Rect(crest, "Level", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(110f, 48f));
            UiSkin.Image(lvRt, UiSkin.Panel);
            _castleLevel = UiSkin.Text(lvRt, "1", 30f, UiSkin.Gold, TextAlignmentOptions.Center, true);
            var nameRt = UiSkin.Rect(lord, "Name", new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(170f, 0f), new Vector2(-190f, 0f));
            _lordName = UiSkin.Text(nameRt, "Lord", 40f, UiSkin.Parchment, TextAlignmentOptions.BottomLeft, true);
            var infoRt = UiSkin.Rect(lord, "Info", new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(170f, 0f), new Vector2(-190f, 0f));
            _lordInfo = UiSkin.Text(infoRt, "", 28f, UiSkin.Muted, TextAlignmentOptions.TopLeft);

            // Resource bar
            var bar = UiSkin.Rect(CityRoot.transform, "Resources", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(1660f, 104f));
            UiSkin.Image(bar, UiSkin.Panel);
            var ids = new[] { "food", "lumber", "stone", "ore", "gold", "tickets" };
            float w = 1660f / ids.Length;
            for (int i = 0; i < ids.Length; i++)
            {
                var chip = UiSkin.Rect(bar, ids[i], new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f + i * w, 0f), new Vector2(w - 12f, 84f));
                var iconRt = UiSkin.Rect(chip, "Icon", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(80f, 80f));
                var icon = UiSkin.Image(iconRt, null);
                icon.preserveAspect = true;
                var id = ids[i];
                StartCoroutine(Later(() => icon.sprite = IconFactory.Resource(id)));
                var amountRt = UiSkin.Rect(chip, "Amount", new Vector2(0f, 0.42f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(88f, 0f), new Vector2(-92f, 0f));
                var amount = UiSkin.Text(amountRt, "0", 38f, UiSkin.Parchment, TextAlignmentOptions.BottomLeft, false);
                amount.fontStyle = FontStyles.Bold;
                amount.textWrappingMode = TextWrappingModes.NoWrap;
                // long purses shrink to fit the chip instead of being cut off (was "1,216/2,84")
                amount.enableAutoSizing = true;
                amount.fontSizeMin = 22f;
                amount.fontSizeMax = 38f;
                amount.overflowMode = TextOverflowModes.Overflow;
                var rateRt = UiSkin.Rect(chip, "Rate", new Vector2(0f, 0f), new Vector2(1f, 0.45f), new Vector2(0f, 0.5f), new Vector2(88f, 0f), new Vector2(-92f, 0f));
                var rate = UiSkin.Text(rateRt, "", 24f, UiSkin.Good, TextAlignmentOptions.TopLeft);
                rate.textWrappingMode = TextWrappingModes.NoWrap;
                _amounts[ids[i]] = amount;
                _rates[ids[i]] = rate;
            }
            var bandRt = UiSkin.Rect(CityRoot.transform, "Band", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -136f), new Vector2(700f, 44f));
            Band = UiSkin.Text(bandRt, "", 26f, UiSkin.Muted, TextAlignmentOptions.TopRight);

            // Right-hand thumb buttons
            Round(CityRoot.transform, "FIELD", "Props/flag_red", new Vector2(-120f, 400f), 190f, () => OnField?.Invoke());
            Round(CityRoot.transform, "KINGDOM", "Castle/Castle_Keep", new Vector2(-120f, 640f), 170f, () => OnKingdom?.Invoke());
            Round(CityRoot.transform, "ALLIANCE", "Props/flag_blue", new Vector2(-330f, 330f), 150f, () => OnAlliance?.Invoke());
            Round(CityRoot.transform, "STATE", "Castle/Castle_Tower", new Vector2(-330f, 540f), 150f, () => OnWorld?.Invoke());
            Round(CityRoot.transform, "SHOP", "Props/tent", new Vector2(-120f, 860f), 150f, () => OnShop?.Invoke());
            Round(CityRoot.transform, "CHAT", "Props/flag_yellow", new Vector2(-330f, 750f), 150f, () => OnChat?.Invoke());
            Round(CityRoot.transform, "COLLECT", "Props/wheelbarrow", new Vector2(-120f, 170f), 170f, () => OnCollect?.Invoke());
            Round(CityRoot.transform, "DAY", "Nature/cloud_small", new Vector2(-330f, 110f), 120f, () => OnToggleDay?.Invoke(), "Nature/cloud_small");
            Round(CityRoot.transform, "GFX", "Props/weaponrack", new Vector2(-490f, 110f), 120f, () => _settings.SetActive(!_settings.activeSelf));

            // Settings
            var settings = UiSkin.Rect(CityRoot.transform, "Graphics", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-260f, 220f), new Vector2(560f, 420f));
            _settings = settings.gameObject;
            UiSkin.Image(settings, UiSkin.Panel);
            var sh = UiSkin.Rect(settings, "Head", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(500f, 56f));
            UiSkin.Text(sh, "GRAPHICS", 34f, UiSkin.Gold, TextAlignmentOptions.Center, true);
            string[] names = { "LOW", "MED", "HIGH", "ULTRA" };
            for (int i = 0; i < 4; i++)
            {
                int p = i;
                UiSkin.Button(settings, names[i], new Vector2(0f, 0f), new Vector2(80f + i * 133f, 70f), new Vector2(124f, 84f), () => OnPreset?.Invoke(p), i == 1, 26f);
            }
            var rl = UiSkin.Rect(settings, "Realm", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(500f, 110f));
            RealmLine = UiSkin.Text(rl, "", 24f, UiSkin.Parchment, TextAlignmentOptions.Center);
            RealmLine.richText = true;
            UiSkin.Button(settings, "SWITCH REALM", new Vector2(0.5f, 0f), new Vector2(0f, 180f), new Vector2(400f, 84f), () => OnSwitchRealm?.Invoke(), false, 28f);
            _settings.SetActive(false);

            // Selected hall card
            var card = UiSkin.Rect(CityRoot.transform, "Hall", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(900f, 420f));
            DetailRoot = card.gameObject;
            UiSkin.Image(card, UiSkin.Panel);
            var iconBox = UiSkin.Rect(card, "Portrait", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(220f, 220f));
            UiSkin.Image(iconBox, UiSkin.PanelSoft);
            var iconRt2 = UiSkin.Rect(iconBox, "Icon", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-16f, -16f));
            DetailIcon = UiSkin.Image(iconRt2, null);
            DetailIcon.preserveAspect = true;
            var titleRt = UiSkin.Rect(card, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(264f, -22f), new Vector2(-340f, 66f));
            DetailTitle = UiSkin.Text(titleRt, "", 46f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true);
            DetailTitle.textWrappingMode = TextWrappingModes.NoWrap;
            var bodyRt = UiSkin.Rect(card, "Body", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(264f, -92f), new Vector2(-290f, -200f));
            bodyRt.offsetMin = new Vector2(264f, 130f);
            bodyRt.offsetMax = new Vector2(-26f, -92f);
            Detail = UiSkin.Text(bodyRt, "", 29f, UiSkin.Parchment, TextAlignmentOptions.TopLeft);
            var costRt = UiSkin.Rect(card, "Cost", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 26f), new Vector2(520f, 90f));
            DetailCost = UiSkin.Text(costRt, "", 30f, UiSkin.Parchment, TextAlignmentOptions.MidlineLeft);
            DetailCost.richText = true;
            UpgradeButton = UiSkin.Button(card, "UPGRADE", new Vector2(1f, 0f), new Vector2(-170f, 72f), new Vector2(300f, 104f), () => OnUpgrade?.Invoke(), true, 38f);
            UpgradeLabel = UpgradeButton.GetComponentInChildren<TextMeshProUGUI>();
            UiSkin.Button(card, "X", new Vector2(1f, 1f), new Vector2(-46f, -46f), new Vector2(64f, 64f), () => OnCloseDetail?.Invoke(), false, 30f);
            DetailRoot.SetActive(false);

            // Build strip
            var strip = UiSkin.Rect(CityRoot.transform, "Build", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(-180f, 24f), new Vector2(-460f, 330f));
            BuildRoot = strip.gameObject;
            UiSkin.Image(strip, UiSkin.Panel);
            var stripHead = UiSkin.Rect(strip, "Head", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(-60f, 50f));
            UiSkin.Text(stripHead, "RAISE A HALL ON THIS PLOT", 30f, UiSkin.Gold, TextAlignmentOptions.Left, true);
            BuildList = UiSkin.Rect(strip, "List", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            BuildList.offsetMin = new Vector2(24f, 18f);
            BuildList.offsetMax = new Vector2(-24f, -64f);
            var layout = BuildList.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 16f;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            layout.childControlWidth = false;
            layout.childControlHeight = true;
            BuildRoot.SetActive(false);
            CityRoot.SetActive(false);
        }

        private void Round(Transform parent, string label, string model, Vector2 pos, float size, Action click, string alt = null)
        {
            var rt = UiSkin.Rect(parent, label, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            var img = UiSkin.Image(rt, UiSkin.Circle);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(() => click());
            var iconRt = UiSkin.Rect(rt, "Icon", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(-size * 0.36f, -size * 0.36f));
            var icon = UiSkin.Image(iconRt, null);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            StartCoroutine(Later(() => icon.sprite = (model.StartsWith("Castle/") ? IconFactory.Model(model, null, 20f, 20f, 160) : IconFactory.Model(model, "KayKitAtlas", 200f, 20f, 160))));
            var tag = UiSkin.Rect(rt, "Label", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(size * 1.1f, 46f));
            UiSkin.Image(tag, UiSkin.Panel);
            UiSkin.Text(tag, label, size > 150f ? 28f : 22f, UiSkin.Gold, TextAlignmentOptions.Center, true);
        }

        private System.Collections.IEnumerator Later(Action a)
        {
            yield return null;
            a();
        }

        private void BuildStatus()
        {
            var rt = UiSkin.Rect(SafeRoot, "Status", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(1300f, 90f));
            UiSkin.Image(rt, UiSkin.PanelSoft).raycastTarget = false;
            Status = UiSkin.Text(rt, "", 32f, UiSkin.Parchment, TextAlignmentOptions.Center);
            Status.margin = new Vector4(24, 0, 24, 0);
            _statusGroup = rt.gameObject.AddComponent<CanvasGroup>();
            _statusGroup.alpha = 0f;
            _statusGroup.blocksRaycasts = false;
        }

        // ---------------- API ----------------

        public void ShowStatus(string message, float seconds = 3.5f)
        {
            if (Status == null) return;
            Status.text = message;
            _statusUntil = Time.unscaledTime + seconds;
        }

        public void ShowLogin()
        {
            LoginRoot.SetActive(true);
            CityRoot.SetActive(false);
        }

        public void ShowCity(CityPayloadDto city)
        {
            LoginRoot.SetActive(false);
            CityRoot.SetActive(true);
            _lordName.text = city.displayName;
            _lordInfo.text = city.stateName + "\nPower " + Format(city.power) + "   Masons " + city.queueUsed + "/" + city.queueSlots;
            _castleLevel.text = city.castleLevel.ToString();
            foreach (var pair in _amounts)
            {
                float amount = 0f, cap = 0f, rate = 0f;
                if (city.resources != null) foreach (var r in city.resources) if (r.id == pair.Key) amount = r.amount;
                if (city.storage != null) foreach (var s in city.storage) if (s.id == pair.Key) { cap = s.cap; rate = s.perHour; }
                pair.Value.text = Format(Mathf.FloorToInt(amount)) + (cap > 0f && pair.Key != "tickets" && pair.Key != "gold" ? "<size=62%><color=#A89F8C>/" + Short(Mathf.FloorToInt(cap)) + "</color></size>" : "");
                var rt = _rates[pair.Key];
                if (Mathf.Abs(rate) < 0.01f) rt.text = "";
                else
                {
                    rt.text = (rate > 0 ? "+" : "") + (Mathf.Abs(rate) >= 10f ? Format(Mathf.RoundToInt(rate)) : rate.ToString("0.0")) + "/h";
                    rt.color = rate > 0 ? UiSkin.Good : UiSkin.Bad;
                }
            }
        }

        public void ShowHall(string title, Sprite icon, string body, string cost, string button, bool canPress)
        {
            BuildRoot.SetActive(false);
            DetailRoot.SetActive(true);
            DetailTitle.text = title;
            DetailIcon.sprite = icon;
            Detail.text = body;
            DetailCost.text = cost;
            UpgradeLabel.text = button;
            UpgradeButton.gameObject.SetActive(!string.IsNullOrEmpty(button));
            UpgradeButton.interactable = canPress;
            UpgradeButton.GetComponent<Image>().sprite = canPress ? UiSkin.ButtonGold : UiSkin.ButtonDisabled;
        }

        public void HideHall()
        {
            DetailRoot.SetActive(false);
        }

        public void SetBuildChoices(BuildOptionDto[] options, Action<string> pick, Action<string> confirm)
        {
            for (int i = BuildList.childCount - 1; i >= 0; i--) Destroy(BuildList.GetChild(i).gameObject);
            if (options == null)
            {
                BuildRoot.SetActive(false);
                return;
            }
            DetailRoot.SetActive(false);
            BuildRoot.SetActive(true);
            var sorted = new List<BuildOptionDto>(options);
            sorted.Sort((a, b) => (b.available ? 1 : 0).CompareTo(a.available ? 1 : 0));
            int shown = 0;
            foreach (var option in sorted)
            {
                if (shown >= 7) break;
                if (!option.available && option.blockCode == RuleCodes.Duplicate) continue;
                shown++;
                var card = UiSkin.Rect(BuildList, option.kind, Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(232f, 0f));
                var img = UiSkin.Image(card, option.available ? UiSkin.ButtonSteel : UiSkin.ButtonDisabled);
                var b = card.gameObject.AddComponent<Button>();
                b.targetGraphic = img;
                var kind = option.kind;
                b.onClick.AddListener(() => pick(kind));
                var iconRt = UiSkin.Rect(card, "Icon", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(150f, 130f));
                var icon = UiSkin.Image(iconRt, BuildingIcon(option.kind));
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                if (!option.available) icon.color = new Color(0.6f, 0.6f, 0.6f, 0.8f);
                var nameRt = UiSkin.Rect(card, "Name", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(-12f, 44f));
                var n = UiSkin.Text(nameRt, option.name, 24f, option.available ? UiSkin.Parchment : UiSkin.Muted, TextAlignmentOptions.Center, true);
                n.textWrappingMode = TextWrappingModes.NoWrap;
                n.enableAutoSizing = true;
                n.fontSizeMin = 16f;
                n.fontSizeMax = 24f;
                var costRt = UiSkin.Rect(card, "Cost", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(-12f, 40f));
                var c = UiSkin.Text(costRt, option.available ? ShortCost(option.costs) : Short(option.blockMessage), 20f, option.available ? UiSkin.Gold : UiSkin.Bad, TextAlignmentOptions.Center);
                c.textWrappingMode = TextWrappingModes.NoWrap;
                c.enableAutoSizing = true;
                c.fontSizeMin = 14f;
                c.fontSizeMax = 20f;
                if (option.available)
                {
                    var go = UiSkin.Button(card, "BUILD", new Vector2(1f, 1f), new Vector2(-50f, -26f), new Vector2(92f, 44f), () => confirm(kind), true, 18f);
                }
            }
        }

        public static string ResourceName(string id)
        {
            switch (id)
            {
                case "food": return "Food"; case "lumber": return "Lumber"; case "stone": return "Stone"; case "ore": return "Iron ore";
                case "gold": return "Gold"; case "tickets": return "Tickets"; default: return id;
            }
        }

        /// <summary>Card/list icons rendered from the same models the city uses (estate halls, castle kit, village houses).</summary>
        public static Sprite BuildingIcon(string kind)
        {
            string m;
            switch (kind)
            {
                case "RoyalCastle": m = "Castle/Castle_Keep"; break;
                case "Barracks": m = "Estate/Estate_Barracks"; break;
                case "Farm": m = "Estate/Estate_Farm"; break;
                case "LumberMill": m = "Estate/Estate_Sawmill"; break;
                case "StoneQuarry": m = "Estate/Estate_Quarry"; break;
                case "IronMine": m = "Estate/Estate_Mine"; break;
                case "GoldMine": m = "Estate/Estate_GoldMine"; break;
                case "Blacksmith": m = "Estate/Estate_Smithy"; break;
                case "ArcheryRange": case "CavalryStables": case "Warehouse": m = "Village/LongHouse"; break;
                case "Marketplace": m = "Village/Townhouse"; break;
                case "TradeCenter": case "Embassy": case "HeroHall": m = "Village/Hall"; break;
                case "Academy": case "Treasury": m = "Village/Manor"; break;
                case "Hospital": m = "Village/Townhouse"; break;
                case "Tavern": m = "Village/House"; break;
                case "Watchtower": case "Prison": m = "Castle/Castle_WatchTower"; break;
                case "DefensiveTowers": case "AllianceCenter": case "TrainingGrounds": m = "Castle/Castle_Tower"; break;
                case "CityWalls": m = "Castle/Castle_Gate"; break;
                default: m = "Village/Cottage"; break;
            }
            return IconFactory.Model(m, null, 35f);
        }

        public static string CostLine(CostDto[] costs, CityPayloadDto city)
        {
            if (costs == null || costs.Length == 0) return "";
            var text = "";
            foreach (var c in costs)
            {
                float have = 0f;
                if (city != null && city.resources != null) foreach (var r in city.resources) if (r.id == c.id) have = r.amount;
                var color = have >= c.amount ? "#F2E6CC" : "#F07060";
                text += "<color=" + color + ">" + Cap(c.id) + " " + Format(c.amount) + "</color>   ";
            }
            return text;
        }

        private static string ShortCost(CostDto[] costs)
        {
            if (costs == null) return "";
            var parts = new List<string>();
            foreach (var c in costs) parts.Add(Format(c.amount) + " " + Cap(c.id).Substring(0, Mathf.Min(4, c.id.Length)));
            return string.Join(" · ", parts.ToArray());
        }

        private static string Short(string s)
        {
            if (string.IsNullOrEmpty(s)) return "Locked";
            return s.Length > 26 ? s.Substring(0, 24) + "…" : s;
        }

        public static string Cap(string id) => string.IsNullOrEmpty(id) ? id : char.ToUpperInvariant(id[0]) + id.Substring(1);

        /// <summary>Caps always in short form (2.8K, 41K, 1.2M) so a purse and its cap fit one chip.</summary>
        public static string Short(int n)
        {
            if (n >= 1000 && n < 10000) return (n / 1000f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "K";
            return Format(n);
        }

        public static string Format(int n)
        {
            if (n >= 1000000) return (n / 1000000f).ToString(n >= 10000000 ? "0" : "0.#", System.Globalization.CultureInfo.InvariantCulture) + "M";
            if (n >= 10000) return (n / 1000f).ToString(n >= 100000 ? "0" : "0.#", System.Globalization.CultureInfo.InvariantCulture) + "K";
            return n.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
