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
        public Action OnTrain;
        /// <summary>M10c: buy the next ring of land (on the keep's card).</summary>
        public Action OnExpand;
        public Button ExpandButton;
        public Button TrainButton;
        private RectTransform _detailBody, _detailCard;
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
            var ids = new[] { "food", "water", "lumber", "stone", "ore", "gold", "tickets" };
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
            Round(CityRoot.transform, "MAIL", "Props/sack", new Vector2(-540f, 750f), 150f, () => OnMail?.Invoke());
            Round(CityRoot.transform, "COLLECT", "Props/wheelbarrow", new Vector2(-120f, 170f), 170f, () => OnCollect?.Invoke());
            Round(CityRoot.transform, "DAY", "Nature/cloud_small", new Vector2(-330f, 110f), 120f, () => OnToggleDay?.Invoke(), "Nature/cloud_small");
            Round(CityRoot.transform, "GFX", "Props/weaponrack", new Vector2(-490f, 110f), 120f, () => ShowSettings(!_settings.activeSelf));

            // Settings
            var settings = UiSkin.Rect(CityRoot.transform, "Graphics", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-260f, 220f), new Vector2(560f, 740f));
            _settings = settings.gameObject;
            UiSkin.Image(settings, UiSkin.Panel);
            // M14: music and sound-effect volume with on/off, saved on the phone
            var snd = UiSkin.Rect(settings, "SoundHead", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(500f, 56f));
            UiSkin.Text(snd, "SOUND", 34f, UiSkin.Gold, TextAlignmentOptions.Center, true);
            _musicRow = SoundRow(settings, "MUSIC", -110f, true);
            _sfxRow = SoundRow(settings, "EFFECTS", -205f, false);
            var sh = UiSkin.Rect(settings, "Head", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(500f, 56f));
            UiSkin.Text(sh, "GRAPHICS", 34f, UiSkin.Gold, TextAlignmentOptions.Center, true);
            string[] names = { "LOW", "MED", "HIGH", "ULTRA" };
            for (int i = 0; i < 4; i++)
            {
                int p = i;
                UiSkin.Button(settings, names[i], new Vector2(0f, 0f), new Vector2(80f + i * 133f, 70f), new Vector2(124f, 84f), () => OnPreset?.Invoke(p), i == 1, 26f);
            }
            var rl = UiSkin.Rect(settings, "Realm", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -368f), new Vector2(500f, 110f));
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
            // long cards (the keep: land, citizens, next level) shrink to fit instead of being cut off
            Detail.enableAutoSizing = true; Detail.fontSizeMin = 20f; Detail.fontSizeMax = 29f;
            Detail.overflowMode = TextOverflowModes.Overflow;
            var costRt = UiSkin.Rect(card, "Cost", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 26f), new Vector2(520f, 90f));
            DetailCost = UiSkin.Text(costRt, "", 30f, UiSkin.Parchment, TextAlignmentOptions.MidlineLeft);
            DetailCost.richText = true;
            UpgradeButton = UiSkin.Button(card, "UPGRADE", new Vector2(1f, 0f), new Vector2(-170f, 72f), new Vector2(300f, 104f), () => OnUpgrade?.Invoke(), true, 38f);
            UpgradeLabel = UpgradeButton.GetComponentInChildren<TextMeshProUGUI>();
            TrainButton = UiSkin.Button(card, "TRAIN", new Vector2(1f, 0f), new Vector2(-170f, 186f), new Vector2(300f, 96f), () => OnTrain?.Invoke(), false, 36f);
            TrainButton.name = "HallTrain";
            TrainButton.gameObject.SetActive(false);
            ExpandButton = UiSkin.Button(card, "EXPAND LAND", new Vector2(1f, 0f), new Vector2(-170f, 186f), new Vector2(300f, 96f), () => OnExpand?.Invoke(), false, 30f);
            ExpandButton.name = "HallExpand";
            ExpandButton.gameObject.SetActive(false);
            // M15: MOVE, DEMOLISH and CANCEL WORK in a row along the card's top edge
            var works = UiSkin.Rect(card, "Works", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(0f, 12f), new Vector2(760f, 84f));
            MoveButton = UiSkin.Button(works, "MOVE", new Vector2(0f, 0.5f), new Vector2(115f, 0f), new Vector2(230f, 80f), () => OnMove?.Invoke(), false, 28f);
            MoveButton.name = "HallMove";
            DemolishButton = UiSkin.Button(works, "DEMOLISH", new Vector2(0f, 0.5f), new Vector2(357f, 0f), new Vector2(230f, 80f), () => OnDemolish?.Invoke(), false, 28f);
            DemolishButton.name = "HallDemolish";
            CancelWorkButton = UiSkin.Button(works, "CANCEL WORK", new Vector2(0f, 0.5f), new Vector2(614f, 0f), new Vector2(260f, 80f), () => OnCancelWork?.Invoke(), false, 26f);
            CancelWorkButton.name = "HallCancelWork";
            _works = works.gameObject;
            _detailBody = bodyRt; _detailCard = card;
            UiSkin.Button(card, "X", new Vector2(1f, 1f), new Vector2(-46f, -46f), new Vector2(64f, 64f), () => OnCloseDetail?.Invoke(), false, 30f);
            DetailRoot.SetActive(false);

            // t87u build menu: the bottom half of the screen, tabs (Resources / Military / Other), a scrolling row of hall
            // cards and an info pane with a turning 3D preview, cost lines with checkmarks, the build time and BUILD.
            var strip = UiSkin.Rect(CityRoot.transform, "Build", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(-200f, 18f), new Vector2(-440f, 480f));
            BuildRoot = strip.gameObject;
            UiSkin.Image(strip, UiSkin.Panel);
            var stripHead = UiSkin.Rect(strip, "Head", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-110f, -14f), new Vector2(560f, 48f));
            UiSkin.Text(stripHead, "RAISE A HALL ON THIS PLOT", 26f, UiSkin.Gold, TextAlignmentOptions.Right, true);
            UiSkin.Button(strip, "X", new Vector2(1f, 1f), new Vector2(-48f, -40f), new Vector2(64f, 64f), () => OnCloseDetail?.Invoke(), false, 30f);
            for (int i = 0; i < Tabs.Length; i++)
            {
                var tab = Tabs[i];
                var tb = UiSkin.Button(strip, tab.ToUpperInvariant(), new Vector2(0f, 1f), new Vector2(130f + i * 236f, -40f), new Vector2(224f, 64f), () => { _tab = tab; FillBuild(); }, false, 24f);
                tb.name = "TAB_" + tab;
                _tabButtons[tab] = tb;
            }
            var viewport = UiSkin.Rect(strip, "Cards", new Vector2(0f, 0f), new Vector2(0.62f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            viewport.offsetMin = new Vector2(22f, 18f); viewport.offsetMax = new Vector2(-10f, -84f);
            viewport.gameObject.AddComponent<RectMask2D>();
            UiSkin.Image(viewport, null, new Color(0f, 0f, 0f, 0.001f));
            BuildList = UiSkin.Rect(viewport, "List", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            var layout = BuildList.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 14f;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            layout.childControlWidth = false;
            layout.childControlHeight = true;
            BuildList.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = BuildList; scroll.vertical = false; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 40f;

            var info = UiSkin.Rect(strip, "Info", new Vector2(0.62f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            info.offsetMin = new Vector2(6f, 18f); info.offsetMax = new Vector2(-20f, -84f);
            UiSkin.Image(info, UiSkin.Panel);
            _infoRoot = info.gameObject;
            var prev = UiSkin.Rect(info, "Preview", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, -6f), new Vector2(230f, 230f));
            _preview = prev.gameObject.AddComponent<Turntable>();
            _preview.Image = UiSkin.Image(prev, null); _preview.Image.preserveAspect = true; _preview.Image.raycastTarget = false;
            var nm = UiSkin.Rect(info, "Name", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(246f, -14f), new Vector2(-258f, 44f));
            _infoName = UiSkin.Text(nm, "", 30f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true);
            _infoName.enableAutoSizing = true; _infoName.fontSizeMin = 18f; _infoName.fontSizeMax = 30f;
            var sm = UiSkin.Rect(info, "Summary", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(246f, -60f), new Vector2(-258f, 80f));
            _infoSummary = UiSkin.Text(sm, "", 20f, UiSkin.Parchment, TextAlignmentOptions.TopLeft);
            _infoSummary.textWrappingMode = TextWrappingModes.Normal; _infoSummary.enableAutoSizing = true; _infoSummary.fontSizeMin = 14f; _infoSummary.fontSizeMax = 20f;
            var tm = UiSkin.Rect(info, "Time", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(246f, -146f), new Vector2(-258f, 34f));
            _infoTime = UiSkin.Text(tm, "", 22f, UiSkin.Muted, TextAlignmentOptions.TopLeft, true);
            _costRows = UiSkin.Rect(info, "Costs", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(12f, 12f), new Vector2(-224f, 108f));
            var grid = _costRows.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(150f, 50f); grid.spacing = new Vector2(6f, 4f);
            _buildButton = UiSkin.Button(info, "BUILD", new Vector2(1f, 0f), new Vector2(-104f, 52f), new Vector2(188f, 84f), () => { if (_selected != null) _confirm?.Invoke(_selected); }, true, 32f);
            _buildButton.name = "BuildConfirm";
            _infoRoot.SetActive(false);
            BuildRoot.SetActive(false);
            CityRoot.SetActive(false);
        }

        public event Action OnMail;
        private readonly Dictionary<string, RectTransform> _rounds = new Dictionary<string, RectTransform>();
        private readonly Dictionary<string, TextMeshProUGUI> _badges = new Dictionary<string, TextMeshProUGUI>();

        /// <summary>M13: a red count on a round button (unread mail); 0 hides it.</summary>
        public void Badge(string label, int count)
        {
            if (!_rounds.TryGetValue(label, out var rt)) return;
            if (!_badges.TryGetValue(label, out var t))
            {
                var b = UiSkin.Rect(rt, "Badge", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-14f, -14f), new Vector2(58f, 58f));
                var img = UiSkin.Image(b, UiSkin.Circle, new Color(0.85f, 0.2f, 0.15f));
                img.raycastTarget = false;
                t = UiSkin.Text(b, "", 28f, Color.white, TextAlignmentOptions.Center, true);
                _badges[label] = t;
            }
            t.text = count > 99 ? "99+" : count.ToString();
            t.transform.parent.gameObject.SetActive(count > 0);
        }

        private void Round(Transform parent, string label, string model, Vector2 pos, float size, Action click, string alt = null)
        {
            var rt = UiSkin.Rect(parent, label, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            _rounds[label] = rt;
            var img = UiSkin.Image(rt, UiSkin.Circle);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(() => { GameAudio.Play(Sfx.Click); click(); });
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
            _city = city;
            LoginRoot.SetActive(false);
            CityRoot.SetActive(true);
            _lordName.text = city.displayName;
            // M10b: population and happiness next to power (the mood line shows on the keep card)
            string mood = city.happiness >= 100 ? "<color=#8FD16A>Content</color>" : city.happiness >= 50 ? "<color=#E8B04A>Unhappy</color>" : "<color=#E0574A>Miserable</color>";
            _lordInfo.text = city.stateName + "\nPower " + Format(city.power) + "   Masons " + city.queueUsed + "/" + city.queueSlots + "\nPop " + city.citizens + "  " + mood;
            _lordInfo.richText = true;
            _lordInfo.enableAutoSizing = true; _lordInfo.fontSizeMin = 18f; _lordInfo.fontSizeMax = 28f;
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
            if (_works != null) _works.SetActive(false);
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
            ShowTrain(false);
        }

        /// <summary>The TRAIN button on a drill hall's card (barracks, archery range, stables).</summary>
        public void ShowExpand(bool on, bool canPress)
        {
            ExpandButton.gameObject.SetActive(on);
            ExpandButton.interactable = canPress;
            ExpandButton.GetComponent<Image>().sprite = canPress ? UiSkin.ButtonSteel : UiSkin.ButtonDisabled;
            if (on) _detailBody.offsetMax = new Vector2(-330f, -92f);
            // the keep's card carries land, citizens, output and the next level's needs: a wider, taller card
            _detailCard.sizeDelta = new Vector2(1060f, 560f);
        }

        public void ShowTrain(bool on)
        {
            TrainButton.gameObject.SetActive(on);
            if (ExpandButton != null) ExpandButton.gameObject.SetActive(false);
            _detailBody.offsetMax = new Vector2(on ? -330f : -26f, -92f);
            _detailCard.sizeDelta = new Vector2(900f, 420f);
        }

        // ---------------- M14: the SOUND rows in the settings popup ----------------

        private (Button toggle, TextMeshProUGUI toggleLabel, TextMeshProUGUI value) _musicRow, _sfxRow;
        public const float VolumeStep = 0.1f;

        private (Button, TextMeshProUGUI, TextMeshProUGUI) SoundRow(RectTransform parent, string label, float y, bool music)
        {
            var row = UiSkin.Rect(parent, label + " row", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(-30f, 84f));
            var lt = UiSkin.Rect(row, "Label", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(160f, 60f));
            UiSkin.Text(lt, label, 27f, UiSkin.Parchment, TextAlignmentOptions.MidlineLeft, true);
            var toggle = UiSkin.Button(row, "ON", new Vector2(0f, 0.5f), new Vector2(225f, 0f), new Vector2(110f, 76f), () => { if (music) SetSound(!GameAudio.MusicOn, null, null, null); else SetSound(null, !GameAudio.SfxOn, null, null); }, true, 26f);
            toggle.name = label + " toggle";
            UiSkin.Button(row, "-", new Vector2(0f, 0.5f), new Vector2(325f, 0f), new Vector2(76f, 76f), () => { if (music) SetSound(null, null, GameAudio.MusicVolume - VolumeStep, null); else SetSound(null, null, null, GameAudio.SfxVolume - VolumeStep); }, false, 36f).name = label + " down";
            var vt = UiSkin.Rect(row, "Value", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(412f, 0f), new Vector2(96f, 60f));
            var value = UiSkin.Text(vt, "", 28f, UiSkin.Gold, TextAlignmentOptions.Center, true);
            UiSkin.Button(row, "+", new Vector2(0f, 0.5f), new Vector2(498f, 0f), new Vector2(76f, 76f), () => { if (music) SetSound(null, null, GameAudio.MusicVolume + VolumeStep, null); else SetSound(null, null, null, GameAudio.SfxVolume + VolumeStep); }, false, 36f).name = label + " up";
            return (toggle, toggle.GetComponentInChildren<TextMeshProUGUI>(), value);
        }

        /// <summary>Change any of the four sound settings (null keeps it), save them and redraw the rows.</summary>
        public void SetSound(bool? musicOn, bool? sfxOn, float? music, float? sfx)
        {
            float m = Mathf.Round(Mathf.Clamp01(music ?? GameAudio.MusicVolume) * 10f) / 10f;
            float s = Mathf.Round(Mathf.Clamp01(sfx ?? GameAudio.SfxVolume) * 10f) / 10f;
            GameAudio.Set(m, s, musicOn ?? GameAudio.MusicOn, sfxOn ?? GameAudio.SfxOn);
            ShowSound();
        }

        public void ShowSound()
        {
            if (_musicRow.value == null) return;
            Paint(_musicRow, GameAudio.MusicOn, GameAudio.MusicVolume);
            Paint(_sfxRow, GameAudio.SfxOn, GameAudio.SfxVolume);
        }

        private static void Paint((Button toggle, TextMeshProUGUI toggleLabel, TextMeshProUGUI value) row, bool on, float volume)
        {
            row.toggleLabel.text = on ? "ON" : "OFF";
            row.toggle.GetComponent<Image>().sprite = on ? UiSkin.ButtonGold : UiSkin.ButtonSteel;
            row.toggleLabel.color = on ? new Color(0.22f, 0.13f, 0.04f) : UiSkin.Parchment;
            row.value.text = on ? Mathf.RoundToInt(volume * 100f) + "%" : "<color=#9A9284>" + Mathf.RoundToInt(volume * 100f) + "%</color>";
        }

        /// <summary>Opens the settings popup (GFX) for the shots.</summary>
        public void ShowSettings(bool on) { _settings.SetActive(on); if (on) ShowSound(); }

        public void HideHall()
        {
            DetailRoot.SetActive(false);
        }

        // ---------------- M15: move, demolish, cancel work, and a confirm dialog ----------------

        public Action OnMove, OnDemolish, OnCancelWork;
        public Button MoveButton, DemolishButton, CancelWorkButton;
        private GameObject _works;

        /// <summary>The work column beside the hall card. A protected hall shows DEMOLISH greyed (the card says why on press).</summary>
        public void ShowWorks(bool move, bool demolish, bool demolishOk, bool cancel)
        {
            _works.SetActive(move || demolish || cancel);
            MoveButton.gameObject.SetActive(move);
            DemolishButton.gameObject.SetActive(demolish);
            DemolishButton.GetComponent<Image>().sprite = demolishOk ? UiSkin.ButtonSteel : UiSkin.ButtonDisabled;
            CancelWorkButton.gameObject.SetActive(cancel);
        }

        private GameObject _dialog;
        private TextMeshProUGUI _confirmTitle, _confirmBody, _confirmOkLabel;
        private Action _confirmOk;
        public bool ConfirmShown => _dialog != null && _dialog.activeSelf;

        /// <summary>A modal yes/no over the city (demolish, cancel work). OK runs <paramref name="ok"/>; BACK closes it.</summary>
        public void Confirm(string title, string body, string okLabel, Action ok)
        {
            if (_dialog == null)
            {
                var dim = UiSkin.Rect(SafeRoot, "Confirm", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                UiSkin.Image(dim, null, new Color(0f, 0f, 0f, 0.55f));
                var box = UiSkin.Rect(dim, "Box", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 480f));
                UiSkin.Image(box, UiSkin.Panel);
                var t = UiSkin.Rect(box, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(-80f, 70f));
                _confirmTitle = UiSkin.Text(t, "", 46f, UiSkin.Gold, TextAlignmentOptions.Center, true);
                var b = UiSkin.Rect(box, "Body", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                b.offsetMin = new Vector2(50f, 150f); b.offsetMax = new Vector2(-50f, -110f);
                _confirmBody = UiSkin.Text(b, "", 31f, UiSkin.Parchment, TextAlignmentOptions.Center);
                _confirmBody.enableAutoSizing = true; _confirmBody.fontSizeMin = 22f; _confirmBody.fontSizeMax = 31f;
                UiSkin.Button(box, "BACK", new Vector2(0.5f, 0f), new Vector2(-210f, 80f), new Vector2(340f, 100f), () => _dialog.SetActive(false), false, 34f).name = "ConfirmBack";
                var okButton = UiSkin.Button(box, "OK", new Vector2(0.5f, 0f), new Vector2(210f, 80f), new Vector2(340f, 100f), () => { _dialog.SetActive(false); _confirmOk?.Invoke(); }, true, 34f);
                okButton.name = "ConfirmOk";
                _confirmOkLabel = okButton.GetComponentInChildren<TextMeshProUGUI>();
                _dialog = dim.gameObject;
            }
            _confirmTitle.text = title;
            _confirmBody.text = body;
            _confirmOkLabel.text = okLabel;
            _confirmOk = ok;
            _dialog.SetActive(true);
            _dialog.transform.SetAsLastSibling();
        }

        /// <summary>The screenshot director presses OK.</summary>
        public void ConfirmOkForShots() { if (ConfirmShown) { _dialog.SetActive(false); _confirmOk?.Invoke(); } }

        // ---------------- M10c placement buttons (spec/ref_placement.png) ----------------

        private RectTransform _placeRoot;
        private Image _placeOkImage;
        private TextMeshProUGUI _placeNote;
        private Action _placeConfirm, _placeCancel, _placeRotate;

        /// <summary>The red X, green check and turn buttons that follow the placement overlay (mobile sized: 120 px discs).</summary>
        public void ShowPlacement(bool on, Action confirm = null, Action cancel = null, Action rotate = null)
        {
            _placeConfirm = confirm; _placeCancel = cancel; _placeRotate = rotate;
            if (_placeRoot == null && on)
            {
                _placeRoot = UiSkin.Rect(CityRoot.transform, "Placement buttons", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(420f, 190f));
                Disc(_placeRoot, "Cancel", new Vector2(-140f, -60f), UiSkin.CircleRed, UiSkin.GlyphCross, () => _placeCancel?.Invoke());
                _placeOkImage = Disc(_placeRoot, "Confirm", new Vector2(0f, -60f), UiSkin.CircleGreen, UiSkin.GlyphCheck, () => _placeConfirm?.Invoke());
                Disc(_placeRoot, "Rotate", new Vector2(140f, -60f), UiSkin.Circle, UiSkin.GlyphTurn, () => _placeRotate?.Invoke());
                var noteRt = UiSkin.Rect(_placeRoot, "Note", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 6f), new Vector2(160f, 40f));
                _placeNote = UiSkin.Text(noteRt, "", 24f, UiSkin.Parchment, TextAlignmentOptions.Center, true);
                _placeNote.outlineWidth = 0.25f; _placeNote.raycastTarget = false;
            }
            if (_placeRoot != null) _placeRoot.gameObject.SetActive(on);
        }

        public bool PlacementShown => _placeRoot != null && _placeRoot.gameObject.activeSelf;

        /// <summary>Moves the buttons under the overlay (a screen point) and dims the check while the plot is blocked.</summary>
        public void PlacementAt(Vector2 screen, bool ok, string note)
        {
            if (_placeRoot == null) return;
            var parent = (RectTransform)_placeRoot.parent;
            // the canvas camera: none on the phone's overlay canvas, the render camera when the HUD is drawn by a camera
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, CityFx.UiCam(parent), out var local))
            {
                var half = parent.rect.size * 0.5f;
                // keep the three discs on screen and clear of the top bar and the side buttons
                local.x = Mathf.Clamp(local.x, -half.x + 240f, half.x - 360f);
                local.y = Mathf.Clamp(local.y, -half.y + 220f, half.y - 200f);
                _placeRoot.anchoredPosition = local;
            }
            _placeOkImage.color = ok ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.85f);
            _placeNote.text = note ?? "";
            _placeNote.color = ok ? UiSkin.Parchment : UiSkin.Bad;
        }

        private static Image Disc(RectTransform parent, string name, Vector2 pos, Sprite disc, Sprite glyph, Action click)
        {
            var rt = UiSkin.Rect(parent, name, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), pos, new Vector2(120f, 120f));
            var img = UiSkin.Image(rt, disc);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(() => { GameAudio.Play(Sfx.Click); click(); });
            var g = UiSkin.Rect(rt, "Glyph", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 84f));
            var gi = UiSkin.Image(g, glyph);
            gi.raycastTarget = false;
            return img;
        }

        public static readonly string[] Tabs = { "Resources", "Military", "Other" };
        private readonly Dictionary<string, Button> _tabButtons = new Dictionary<string, Button>();
        private string _tab = "Resources";
        private BuildOptionDto[] _options;
        private Action<string> _pick, _confirm;
        private string _selected;
        private CityPayloadDto _city;
        private GameObject _infoRoot;
        private Turntable _preview;
        private TextMeshProUGUI _infoName, _infoSummary, _infoTime;
        private RectTransform _costRows;
        private Button _buildButton;
        public string SelectedBuildKind => BuildRoot.activeSelf ? _selected : null;

        /// <summary>Which build-menu tab lists a hall.</summary>
        public static string TabFor(string kind)
        {
            switch (kind)
            {
                case "Farm": case "LumberMill": case "StoneQuarry": case "IronMine": case "GoldMine": case "Warehouse": case "Marketplace": case "TradeCenter":
                    return "Resources";
                case "Barracks": case "ArcheryRange": case "CavalryStables": case "TrainingGrounds": case "Watchtower": case "DefensiveTowers":
                case "CityWalls": case "Hospital": case "HeroHall": case "Blacksmith": case "Prison":
                    return "Military";
                default: return "Other";
            }
        }

        public void SetBuildChoices(BuildOptionDto[] options, Action<string> pick, Action<string> confirm)
        {
            _options = options; _pick = pick; _confirm = confirm; _selected = null;
            if (options == null)
            {
                for (int i = BuildList.childCount - 1; i >= 0; i--) Destroy(BuildList.GetChild(i).gameObject);
                BuildRoot.SetActive(false);
                return;
            }
            DetailRoot.SetActive(false);
            BuildRoot.SetActive(true);
            // open on the tab that has something to build, the current tab first
            bool any = false;
            foreach (var o in options) if (o.available && TabFor(o.kind) == _tab) any = true;
            if (!any) foreach (var t in Tabs) { foreach (var o in options) if (o.available && TabFor(o.kind) == t) { _tab = t; any = true; break; } if (any) break; }
            FillBuild();
        }

        private void FillBuild()
        {
            for (int i = BuildList.childCount - 1; i >= 0; i--) Destroy(BuildList.GetChild(i).gameObject);
            foreach (var pair in _tabButtons)
            {
                bool on = pair.Key == _tab;
                pair.Value.GetComponent<Image>().sprite = on ? UiSkin.ButtonGold : UiSkin.ButtonSteel;
            }
            if (_options == null) return;
            var sorted = new List<BuildOptionDto>();
            foreach (var o in _options) if (TabFor(o.kind) == _tab && !(!o.available && o.blockCode == RuleCodes.Duplicate)) sorted.Add(o);
            sorted.Sort((a, b) => (b.available ? 1 : 0).CompareTo(a.available ? 1 : 0));
            foreach (var option in sorted)
            {
                var card = UiSkin.Rect(BuildList, option.kind, Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(214f, 0f));
                var img = UiSkin.Image(card, option.kind == _selected ? UiSkin.ButtonGold : option.available ? UiSkin.ButtonSteel : UiSkin.ButtonDisabled);
                var b = card.gameObject.AddComponent<Button>();
                b.targetGraphic = img;
                var kind = option.kind;
                b.onClick.AddListener(() => { GameAudio.Play(Sfx.Click); SelectBuild(kind); });
                var iconRt = UiSkin.Rect(card, "Icon", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(170f, 170f));
                var icon = UiSkin.Image(iconRt, BuildingIcon(option.kind));
                icon.preserveAspect = true; icon.raycastTarget = false;
                if (!option.available) icon.color = new Color(0.6f, 0.6f, 0.6f, 0.8f);
                var nameRt = UiSkin.Rect(card, "Name", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(-12f, 44f));
                var n = UiSkin.Text(nameRt, option.name, 24f, option.available ? UiSkin.Parchment : UiSkin.Muted, TextAlignmentOptions.Center, true);
                n.textWrappingMode = TextWrappingModes.NoWrap; n.enableAutoSizing = true; n.fontSizeMin = 16f; n.fontSizeMax = 24f;
                var costRt = UiSkin.Rect(card, "Cost", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(-12f, 48f));
                var c = UiSkin.Text(costRt, option.available ? ShortCost(option.costs) : Short(option.blockMessage), 20f, option.available ? (Affordable(option) ? UiSkin.Gold : UiSkin.Bad) : UiSkin.Bad, TextAlignmentOptions.Center);
                c.textWrappingMode = TextWrappingModes.Normal; c.enableAutoSizing = true; c.fontSizeMin = 13f; c.fontSizeMax = 20f;
            }
            if (_selected != null && TabFor(_selected) != _tab) _selected = null;
            if (_selected == null && sorted.Count > 0 && sorted[0].available) ShowInfo(sorted[0]); // the first hall's details, not yet picked
            else if (_selected == null) _infoRoot.SetActive(false);
        }

        public void SelectBuild(string kind)
        {
            _selected = kind;
            _tab = TabFor(kind);
            _pick?.Invoke(kind);
            BuildOptionDto o = null;
            if (_options != null) foreach (var x in _options) if (x.kind == kind) o = x;
            FillBuild();
            if (o != null) ShowInfo(o);
        }

        private float Have(string id)
        {
            if (_city == null || _city.resources == null) return 0f;
            foreach (var r in _city.resources) if (r.id == id) return r.amount;
            return 0f;
        }

        private bool Affordable(BuildOptionDto o)
        {
            if (o.costs == null) return true;
            foreach (var c in o.costs) if (Have(c.id) + 0.001f < c.amount) return false;
            return true;
        }

        private void ShowInfo(BuildOptionDto o)
        {
            _infoRoot.SetActive(true);
            _infoName.text = o.name;
            string summary = "";
            if (Enum.TryParse<BuildingId>(o.kind, out var id) && BuildingCatalog.TryGet(o.kind, out var def)) summary = def.Summary;
            _infoSummary.text = o.available ? summary : "<color=#E07A5F>" + o.blockMessage + "</color>";
            _infoTime.text = o.seconds > 0 ? "BUILD TIME  " + GameBootstrap.FormatSpan(TimeSpan.FromSeconds(o.seconds)) : "";
            _preview.Show(ModelFor(o.kind));
            for (int i = _costRows.childCount - 1; i >= 0; i--) Destroy(_costRows.GetChild(i).gameObject);
            bool ok = o.available;
            if (o.costs != null)
                foreach (var c in o.costs)
                {
                    bool enough = Have(c.id) + 0.001f >= c.amount;
                    ok &= enough;
                    var row = UiSkin.Rect(_costRows, c.id, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                    var ic = UiSkin.Rect(row, "Icon", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(48f, 48f));
                    var ii = UiSkin.Image(ic, IconFactory.Resource(c.id)); ii.preserveAspect = true; ii.raycastTarget = false;
                    var tx = UiSkin.Rect(row, "Amount", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
                    tx.offsetMin = new Vector2(52f, 0f); tx.offsetMax = new Vector2(-40f, 0f);
                    var t = UiSkin.Text(tx, Short(Mathf.FloorToInt(Have(c.id))) + "<color=#A89F8C>/" + Short(c.amount) + "</color>", 22f, enough ? UiSkin.Parchment : UiSkin.Bad, TextAlignmentOptions.MidlineLeft, true);
                    t.enableAutoSizing = true; t.fontSizeMin = 14f; t.fontSizeMax = 22f;
                    var ck = UiSkin.Rect(row, "Check", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(36f, 36f));
                    UiSkin.Image(ck, Mark(enough)).raycastTarget = false;
                }
            bool chosen = _selected == o.kind;
            _buildButton.interactable = ok && chosen;
            _buildButton.GetComponent<Image>().sprite = ok && chosen ? UiSkin.ButtonGold : UiSkin.ButtonDisabled;
            _buildButton.GetComponentInChildren<TextMeshProUGUI>().text = chosen ? "BUILD" : "CHOOSE";
        }

        private static Sprite _tick, _cross;

        /// <summary>A drawn green tick or red cross for the cost lines.</summary>
        public static Sprite Mark(bool ok)
        {
            if (ok && _tick != null) return _tick;
            if (!ok && _cross != null) return _cross;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = ok ? "Tick" : "Cross" };
            var px = new Color32[n * n];
            var col = ok ? new Color32(110, 210, 90, 255) : new Color32(220, 80, 60, 255);
            void Seg(Vector2 a, Vector2 b, float w)
            {
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        var p = new Vector2(x, y); var ab = b - a;
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                        float d = Vector2.Distance(p, a + ab * t);
                        if (d < w) px[y * n + x] = d < w - 3f ? col : new Color32(30, 20, 10, 255);
                    }
            }
            if (ok) { Seg(new Vector2(10, 32), new Vector2(26, 14), 8f); Seg(new Vector2(26, 14), new Vector2(54, 50), 8f); }
            else { Seg(new Vector2(14, 14), new Vector2(50, 50), 8f); Seg(new Vector2(14, 50), new Vector2(50, 14), 8f); }
            tex.SetPixels32(px); tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            if (ok) _tick = sp; else _cross = sp;
            return sp;
        }

        public static string ResourceName(string id)
        {
            switch (id)
            {
                case "food": return "Food"; case "water": return "Water"; case "lumber": return "Lumber"; case "stone": return "Stone"; case "ore": return "Iron ore";
                case "gold": return "Gold"; case "tickets": return "Tickets"; default: return id;
            }
        }

        /// <summary>Card/list icons rendered from the same models the city uses (estate halls, castle kit, village houses).</summary>
        public static Sprite BuildingIcon(string kind) => IconFactory.Model(ModelFor(kind), null, 35f);

        public static string ModelFor(string kind) => BuildingVisuals.MainModel(kind);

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

namespace CastleWars.Client
{
    /// <summary>A turning 3D preview: the model rendered at 16 headings (one per frame, cached) and played as a turntable.</summary>
    public sealed class Turntable : MonoBehaviour
    {
        public Image Image;
        private readonly List<Sprite> _frames = new List<Sprite>();
        private string _model;
        private int _made;
        private float _t;
        private const int Frames = 16;

        public void Show(string model)
        {
            if (model == _model) return;
            _model = model; _frames.Clear(); _made = 0;
            Image.sprite = IconFactory.Model(model, null, 35f, 24f, 256);
        }

        private void Update()
        {
            if (_model == null) return;
            if (_made < Frames) { _frames.Add(IconFactory.Model(_model, null, 35f + _made * 360f / Frames, 24f, 256)); _made++; return; }
            _t += Time.unscaledDeltaTime;
            Image.sprite = _frames[(int)(_t * 6f) % Frames];
        }
    }
}
