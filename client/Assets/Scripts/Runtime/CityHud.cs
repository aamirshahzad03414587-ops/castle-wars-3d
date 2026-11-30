using System;
using UnityEngine;
using UnityEngine.UI;

namespace CastleWars.Client
{
    /// <summary>
    /// Dark metal and gold panels built in code. The font is Unity's built-in face.
    /// This is a temporary interface, not production UI art.
    /// </summary>
    public sealed class CityHud : MonoBehaviour
    {
        public InputField ServerField;
        public InputField NameField;
        public InputField EmailField;
        public InputField PasswordField;
        public Text Status;
        public Text Resources;
        public Text Band;
        public Text Detail;
        public GameObject LoginRoot;
        public GameObject CityRoot;
        public RectTransform BuildList;
        public Button UpgradeButton;
        public Text UpgradeLabel;

        public Action OnGuest;
        public Action OnLogin;
        public Action OnRegister;
        public Action OnCollect;
        public Action OnField;
        public Action OnUpgrade;
        public Action<string> OnBuild;
        public Action<int> OnPreset;
        public Action OnToggleDay;

        public static CityHud Create()
        {
            var root = new GameObject("HUD");
            var hud = root.AddComponent<CityHud>();
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();

            var font = UnityEngine.Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = UnityEngine.Resources.GetBuiltinResource<Font>("Arial.ttf");

            hud.LoginRoot = Panel(root.transform, new Vector2(0.5f, 0.5f), new Vector2(560f, 640f), new Color(0.10f, 0.08f, 0.06f, 0.94f));
            var login = hud.LoginRoot.GetComponent<RectTransform>();
            Label(login, font, "Castle Wars", 36, new Vector2(0f, 270f), new Color(0.86f, 0.72f, 0.38f));
            Label(login, font, "Thrones of the Eternal War", 18, new Vector2(0f, 230f), new Color(0.75f, 0.68f, 0.55f));
            Label(login, font, "TEMPORARY UI. Flat colors, no production art.", 14, new Vector2(0f, 200f), new Color(0.62f, 0.50f, 0.32f));
            hud.ServerField = Field(login, font, "Server", "http://127.0.0.1:5088", new Vector2(0f, 140f));
            hud.NameField = Field(login, font, "Name", "Aamir", new Vector2(0f, 70f));
            hud.EmailField = Field(login, font, "Email", "", new Vector2(0f, 0f));
            hud.PasswordField = Field(login, font, "Password", "", new Vector2(0f, -70f));
            hud.PasswordField.contentType = InputField.ContentType.Password;
            Button(login, font, "Enter as guest", new Vector2(0f, -150f), () => { if (hud.OnGuest != null) hud.OnGuest(); });
            Button(login, font, "Sign in", new Vector2(-120f, -220f), () => { if (hud.OnLogin != null) hud.OnLogin(); });
            Button(login, font, "Register", new Vector2(120f, -220f), () => { if (hud.OnRegister != null) hud.OnRegister(); });
            hud.Status = Label(login, font, "The hill is empty until the server answers.", 16, new Vector2(0f, -280f), new Color(0.85f, 0.82f, 0.74f));

            hud.CityRoot = new GameObject("CityChrome");
            hud.CityRoot.transform.SetParent(root.transform, false);
            var cityRect = hud.CityRoot.AddComponent<RectTransform>();
            cityRect.anchorMin = Vector2.zero;
            cityRect.anchorMax = Vector2.one;
            cityRect.offsetMin = Vector2.zero;
            cityRect.offsetMax = Vector2.zero;
            var top = Panel(hud.CityRoot.transform, new Vector2(0.5f, 1f), new Vector2(1400f, 92f), new Color(0.08f, 0.07f, 0.06f, 0.88f));
            var topRect = top.GetComponent<RectTransform>();
            topRect.anchoredPosition = new Vector2(0f, -50f);
            hud.Resources = Label(topRect, font, "Waiting for the server.", 22, Vector2.zero, new Color(0.90f, 0.84f, 0.62f));
            hud.Band = Label(root.transform, font, "City", 18, new Vector2(0f, 0f), new Color(0.86f, 0.72f, 0.38f));
            var bandRect = hud.Band.rectTransform;
            bandRect.anchorMin = new Vector2(0f, 1f);
            bandRect.anchorMax = new Vector2(0f, 1f);
            bandRect.pivot = new Vector2(0f, 1f);
            bandRect.anchoredPosition = new Vector2(24f, -110f);
            bandRect.sizeDelta = new Vector2(420f, 36f);

            var bottom = Panel(hud.CityRoot.transform, new Vector2(0.5f, 0f), new Vector2(920f, 280f), new Color(0.10f, 0.08f, 0.06f, 0.92f));
            var bottomRect = bottom.GetComponent<RectTransform>();
            bottomRect.anchoredPosition = new Vector2(0f, 150f);
            hud.Detail = Label(bottomRect, font, "Select a hall or an empty plot.", 18, new Vector2(0f, 90f), new Color(0.90f, 0.86f, 0.76f));
            hud.Detail.rectTransform.sizeDelta = new Vector2(860f, 80f);
            hud.UpgradeButton = Button(bottomRect, font, "Upgrade", new Vector2(-180f, -90f), () => { if (hud.OnUpgrade != null) hud.OnUpgrade(); });
            hud.UpgradeLabel = hud.UpgradeButton.GetComponentInChildren<Text>();
            Button(bottomRect, font, "Collect", new Vector2(0f, -90f), () => { if (hud.OnCollect != null) hud.OnCollect(); });
            Button(bottomRect, font, "Field", new Vector2(320f, -90f), () => { if (hud.OnField != null) hud.OnField(); });
            Button(bottomRect, font, "Day speed", new Vector2(180f, -90f), () => { if (hud.OnToggleDay != null) hud.OnToggleDay(); });

            var listGo = new GameObject("Builds");
            listGo.transform.SetParent(bottomRect, false);
            hud.BuildList = listGo.AddComponent<RectTransform>();
            hud.BuildList.anchorMin = new Vector2(0.5f, 0f);
            hud.BuildList.anchorMax = new Vector2(0.5f, 0f);
            hud.BuildList.pivot = new Vector2(0.5f, 0f);
            hud.BuildList.anchoredPosition = new Vector2(0f, 16f);
            hud.BuildList.sizeDelta = new Vector2(860f, 70f);
            var layout = listGo.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 8f;
            layout.childControlWidth = false;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;

            PresetButton(root.transform, font, "Low", new Vector2(24f, 24f), () => { if (hud.OnPreset != null) hud.OnPreset(0); });
            PresetButton(root.transform, font, "Med", new Vector2(110f, 24f), () => { if (hud.OnPreset != null) hud.OnPreset(1); });
            PresetButton(root.transform, font, "High", new Vector2(196f, 24f), () => { if (hud.OnPreset != null) hud.OnPreset(2); });
            PresetButton(root.transform, font, "Ultra", new Vector2(282f, 24f), () => { if (hud.OnPreset != null) hud.OnPreset(3); });

            hud.CityRoot.SetActive(false);
            return hud;
        }

        public void ShowStatus(string message)
        {
            if (Status != null) Status.text = message;
        }

        public void ShowCity(string resourceLine)
        {
            LoginRoot.SetActive(false);
            CityRoot.SetActive(true);
            Resources.text = resourceLine;
        }

        public void ShowLogin()
        {
            LoginRoot.SetActive(true);
            CityRoot.SetActive(false);
        }

        public void SetBuildChoices(BuildOptionDto[] options, Action<string> pick)
        {
            for (int i = BuildList.childCount - 1; i >= 0; i--) Destroy(BuildList.GetChild(i).gameObject);
            if (options == null) return;
            var font = UnityEngine.Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            int shown = 0;
            for (int i = 0; i < options.Length && shown < 6; i++)
            {
                var option = options[i];
                if (!option.available) continue;
                var captured = option.kind;
                var button = Button(BuildList, font, option.name, Vector2.zero, () => pick(captured));
                button.GetComponent<RectTransform>().sizeDelta = new Vector2(130f, 56f);
                shown++;
            }
        }

        private static GameObject Panel(Transform parent, Vector2 anchor, Vector2 size, Color color)
        {
            var go = new GameObject("Panel");
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            var image = go.AddComponent<Image>();
            image.color = color;
            return go;
        }

        private static Text Label(Transform parent, Font font, string value, int size, Vector2 position, Color color)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(520f, 40f);
            rect.anchoredPosition = position;
            var text = go.AddComponent<Text>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static InputField Field(Transform parent, Font font, string placeholder, string value, Vector2 position)
        {
            var go = new GameObject(placeholder);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(420f, 48f);
            rect.anchoredPosition = position;
            var image = go.AddComponent<Image>();
            image.color = new Color(0.16f, 0.13f, 0.10f, 1f);
            var textGo = new GameObject("Text");
            textGo.transform.SetParent(go.transform, false);
            var textRect = textGo.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(12f, 6f);
            textRect.offsetMax = new Vector2(-12f, -6f);
            var text = textGo.AddComponent<Text>();
            text.font = font;
            text.fontSize = 20;
            text.color = new Color(0.93f, 0.90f, 0.82f);
            text.alignment = TextAnchor.MiddleLeft;
            var field = go.AddComponent<InputField>();
            field.textComponent = text;
            field.text = value;
            var phGo = new GameObject("Placeholder");
            phGo.transform.SetParent(go.transform, false);
            var phRect = phGo.AddComponent<RectTransform>();
            phRect.anchorMin = Vector2.zero;
            phRect.anchorMax = Vector2.one;
            phRect.offsetMin = new Vector2(12f, 6f);
            phRect.offsetMax = new Vector2(-12f, -6f);
            var ph = phGo.AddComponent<Text>();
            ph.font = font;
            ph.fontSize = 20;
            ph.fontStyle = FontStyle.Italic;
            ph.color = new Color(0.55f, 0.48f, 0.36f);
            ph.text = placeholder;
            field.placeholder = ph;
            return field;
        }

        private static Button Button(Transform parent, Font font, string label, Vector2 position, UnityEngine.Events.UnityAction click)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(200f, 52f);
            rect.anchoredPosition = position;
            var image = go.AddComponent<Image>();
            image.color = new Color(0.45f, 0.34f, 0.14f, 1f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(click);
            var text = Label(go.transform, font, label, 18, Vector2.zero, new Color(0.96f, 0.92f, 0.82f));
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = Vector2.zero;
            text.rectTransform.offsetMax = Vector2.zero;
            text.rectTransform.sizeDelta = Vector2.zero;
            return button;
        }

        private static void PresetButton(Transform parent, Font font, string label, Vector2 corner, UnityEngine.Events.UnityAction click)
        {
            var button = Button(parent, font, label, Vector2.zero, click);
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 0f);
            rect.pivot = new Vector2(0f, 0f);
            rect.anchoredPosition = corner;
            rect.sizeDelta = new Vector2(78f, 44f);
        }
    }
}
