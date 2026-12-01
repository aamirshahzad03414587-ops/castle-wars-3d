using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace CastleWars.Client
{
    /// <summary>
    /// The dark-metal and gold interface kit. Panels and buttons are generated as 9-sliced sprites
    /// (brushed steel gradient, bevelled gold rim), text uses TextMeshPro with the OFL Cinzel and Fira Sans faces.
    /// </summary>
    public static class UiSkin
    {
        public static readonly Color Gold = new Color(0.93f, 0.76f, 0.38f);
        public static readonly Color GoldDark = new Color(0.55f, 0.40f, 0.16f);
        public static readonly Color Parchment = new Color(0.96f, 0.91f, 0.80f);
        public static readonly Color Muted = new Color(0.74f, 0.70f, 0.62f);
        public static readonly Color Good = new Color(0.55f, 0.86f, 0.45f);
        public static readonly Color Bad = new Color(0.95f, 0.42f, 0.35f);

        private static TMP_FontAsset _title;
        private static TMP_FontAsset _body;
        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

        public static TMP_FontAsset TitleFont => _title != null ? _title : (_title = Resources.Load<TMP_FontAsset>("Fonts/Cinzel SDF") ?? TMP_Settings.defaultFontAsset);
        public static TMP_FontAsset BodyFont => _body != null ? _body : (_body = Resources.Load<TMP_FontAsset>("Fonts/Fira SDF") ?? TMP_Settings.defaultFontAsset);

        public static Sprite Panel => Get("panel", () => Frame(96, 96, 22, 4,
            new Color(0.19f, 0.20f, 0.23f, 0.96f), new Color(0.09f, 0.10f, 0.12f, 0.97f), Gold, GoldDark));
        public static Sprite PanelSoft => Get("panelSoft", () => Frame(96, 96, 22, 2,
            new Color(0.13f, 0.14f, 0.16f, 0.88f), new Color(0.07f, 0.07f, 0.09f, 0.90f), new Color(0.75f, 0.60f, 0.30f), GoldDark));
        public static Sprite ButtonGold => Get("btnGold", () => Frame(96, 96, 22, 3,
            new Color(0.98f, 0.82f, 0.45f), new Color(0.70f, 0.48f, 0.17f), new Color(1f, 0.95f, 0.75f), new Color(0.35f, 0.22f, 0.06f)));
        public static Sprite ButtonSteel => Get("btnSteel", () => Frame(96, 96, 22, 3,
            new Color(0.34f, 0.36f, 0.40f), new Color(0.15f, 0.16f, 0.19f), Gold, GoldDark));
        public static Sprite ButtonDisabled => Get("btnOff", () => Frame(96, 96, 22, 3,
            new Color(0.28f, 0.28f, 0.29f), new Color(0.16f, 0.16f, 0.17f), new Color(0.45f, 0.42f, 0.38f), new Color(0.2f, 0.2f, 0.2f)));
        public static Sprite Circle => Get("circle", () => Disc(128, new Color(0.30f, 0.32f, 0.36f), new Color(0.11f, 0.12f, 0.14f), Gold, GoldDark));
        public static Sprite CircleGold => Get("circleGold", () => Disc(128, new Color(1f, 0.86f, 0.5f), new Color(0.66f, 0.44f, 0.14f), new Color(1f, 0.96f, 0.8f), new Color(0.35f, 0.22f, 0.06f)));
        public static Sprite Coin => Get("coin", () => Disc(96, new Color(1f, 0.9f, 0.45f), new Color(0.78f, 0.52f, 0.12f), new Color(1f, 0.97f, 0.75f), new Color(0.48f, 0.3f, 0.05f), true));
        public static Sprite Ticket => Get("ticket", () => Disc(96, new Color(0.65f, 0.52f, 0.95f), new Color(0.32f, 0.2f, 0.62f), new Color(0.95f, 0.88f, 1f), new Color(0.2f, 0.1f, 0.4f), true));
        public static Sprite Shade => Get("shade", () => Gradient(8, 64, new Color(0f, 0f, 0f, 0.0f), new Color(0f, 0f, 0f, 0.72f)));
        public static Sprite ShadeTop => Get("shadeTop", () => Gradient(8, 64, new Color(0f, 0f, 0f, 0.62f), new Color(0f, 0f, 0f, 0.0f)));
        public static Sprite Arrow => Get("arrow", ArrowUp);
        /// <summary>M10c placement buttons (spec/ref_placement.png): a red disc with an X, a green disc with a check, a steel disc with a turn arrow.</summary>
        public static Sprite CircleRed => Get("circleRed", () => Disc(128, new Color(0.78f, 0.2f, 0.16f), new Color(0.42f, 0.08f, 0.06f), Gold, GoldDark));
        public static Sprite CircleGreen => Get("circleGreen", () => Disc(128, new Color(0.3f, 0.72f, 0.26f), new Color(0.1f, 0.36f, 0.1f), Gold, GoldDark));
        public static Sprite GlyphCross => Get("glyphCross", () => Glyph(96, new[] { new Vector4(0.25f, 0.25f, 0.75f, 0.75f), new Vector4(0.25f, 0.75f, 0.75f, 0.25f) }, 0f));
        public static Sprite GlyphCheck => Get("glyphCheck", () => Glyph(96, new[] { new Vector4(0.2f, 0.52f, 0.42f, 0.3f), new Vector4(0.42f, 0.3f, 0.8f, 0.74f) }, 0f));
        public static Sprite GlyphTurn => Get("glyphTurn", () => Glyph(96, new[] { new Vector4(0.62f, 0.78f, 0.8f, 0.66f), new Vector4(0.62f, 0.78f, 0.56f, 0.58f) }, 0.3f));

        /// <summary>Thick cream strokes (x0, y0, x1, y1 in 0..1) with a dark outline; ring &gt; 0 adds a 3/4 circle of that radius.</summary>
        private static Sprite Glyph(int size, Vector4[] strokes, float ring)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            float w = 0.075f, edge = 0.03f;
            var fill = new Color(1f, 0.96f, 0.84f, 1f);
            var outline = new Color(0.16f, 0.1f, 0.05f, 1f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                    float d = 9f;
                    foreach (var st in strokes)
                    {
                        var a = new Vector2(st.x, st.y); var b = new Vector2(st.z, st.w);
                        var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
                        d = Mathf.Min(d, Vector2.Distance(p, a + ab * t));
                    }
                    if (ring > 0f)
                    {
                        var q = p - new Vector2(0.5f, 0.5f);
                        float ang = Mathf.Atan2(q.y, q.x) * Mathf.Rad2Deg;
                        if (ang < 0f) ang += 360f;
                        if (ang > 20f && ang < 290f) d = Mathf.Min(d, Mathf.Abs(q.magnitude - ring));
                    }
                    Color c = new Color(0f, 0f, 0f, 0f);
                    if (d < w) c = fill;
                    else if (d < w + edge) c = outline;
                    px[y * size + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite Get(string key, System.Func<Sprite> make)
        {
            if (Sprites.TryGetValue(key, out var s) && s != null) return s;
            s = make();
            Sprites[key] = s;
            return s;
        }

        /// <summary>A rounded steel slab with a bevelled rim.</summary>
        private static Sprite Frame(int w, int h, int radius, int rim, Color top, Color bottom, Color rimLight, Color rimDark)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float d = RoundedDistance(x + 0.5f, y + 0.5f, w, h, radius);
                    float alpha = Mathf.Clamp01(0.5f - d);
                    float t = y / (float)(h - 1);
                    var c = Color.Lerp(bottom, top, t);
                    float brushed = (Mathf.PerlinNoise(x * 0.9f, y * 0.05f) - 0.5f) * 0.04f;
                    c += new Color(brushed, brushed, brushed, 0f);
                    float inner = -d;
                    if (inner < rim)
                    {
                        var rc = Color.Lerp(rimDark, rimLight, Mathf.Clamp01(t * 1.2f));
                        float k = inner < rim * 0.35f ? 0.65f : 1f;
                        c = Color.Lerp(c, rc * k, Mathf.Clamp01(rim - inner));
                        c.a = Mathf.Max(c.a, 1f);
                    }
                    else if (inner < rim + 2f)
                    {
                        c = Color.Lerp(c, new Color(0f, 0f, 0f, c.a), 0.45f);
                    }
                    c.a *= alpha;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius + 2, radius + 2, radius + 2, radius + 2));
        }

        private static Sprite Disc(int size, Color top, Color bottom, Color rimLight, Color rimDark, bool emboss = false)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            float r = size * 0.5f - 1f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - size * 0.5f, dy = y + 0.5f - size * 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(r - d + 0.5f);
                    float t = y / (float)(size - 1);
                    var c = Color.Lerp(bottom, top, t);
                    float rim = size * 0.07f;
                    if (d > r - rim) c = Color.Lerp(rimDark, rimLight, t);
                    else if (d > r - rim - 2f) c *= 0.6f;
                    if (emboss && d < r * 0.55f && d > r * 0.45f) c = Color.Lerp(c, rimDark, 0.5f);
                    c.a = alpha;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite Gradient(int w, int h, Color top, Color bottom)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                var c = Color.Lerp(bottom, top, y / (float)(h - 1));
                for (int x = 0; x < w; x++) tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite ArrowUp()
        {
            int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float fx = Mathf.Abs(x - s * 0.5f + 0.5f);
                    bool head = y > s * 0.45f && fx < (s * 0.92f - y) * 0.95f;
                    bool shaft = y <= s * 0.5f && y > s * 0.08f && fx < s * 0.14f;
                    tex.SetPixel(x, y, head || shaft ? new Color(0.45f, 0.95f, 0.4f, 1f) : new Color(0f, 0f, 0f, 0f));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static float RoundedDistance(float x, float y, float w, float h, float r)
        {
            float qx = Mathf.Abs(x - w * 0.5f) - (w * 0.5f - r);
            float qy = Mathf.Abs(y - h * 0.5f) - (h * 0.5f - r);
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        // ---------- widgets ----------

        public static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Image(RectTransform rt, Sprite sprite, Color? tint = null)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null && sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.color = tint ?? Color.white;
            return img;
        }

        public static TextMeshProUGUI Text(Transform parent, string text, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Left, bool title = false)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = title ? TitleFont : BodyFont;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Ellipsis;
            if (title)
            {
                t.fontStyle = FontStyles.Bold;
                t.characterSpacing = 2f;
            }
            return t;
        }

        public static Button Button(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, System.Action click, bool gold = true, float fontSize = 34f)
        {
            var rt = Rect(parent, label, anchor, anchor, new Vector2(0.5f, 0.5f), pos, size);
            var img = Image(rt, gold ? ButtonGold : ButtonSteel);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.highlightedColor = new Color(1.06f, 1.06f, 1.06f);
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.9f);
            b.colors = colors;
            var t = Text(rt, label, fontSize, gold ? new Color(0.22f, 0.13f, 0.04f) : Parchment, TextAlignmentOptions.Center, true);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.margin = new Vector4(10, 0, 10, 0);
            b.onClick.AddListener(() => GameAudio.Play(Sfx.Click));
            if (click != null) b.onClick.AddListener(() => click());
            return b;
        }

        public static void Shadow(Graphic g, float distance = 3f)
        {
            var s = g.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, 0.6f);
            s.effectDistance = new Vector2(distance, -distance);
        }
    }

    /// <summary>
    /// Renders real in-engine thumbnails of KayKit models (buildings, resources) into sprites for the HUD.
    /// </summary>
    public static class IconFactory
    {
        private const int Layer = 31;
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static Sprite Model(string path, string material = "KayKitAtlas", float yaw = 215f, float pitch = 24f, int size = 192)
            => Model(path, material, yaw, pitch, size, 1f);

        /// <summary>
        /// Renders a model to a sprite. <paramref name="top"/> below 1 frames only that top fraction of the model's height
        /// (0.55 = a head-and-shoulders bust for dialogue portraits).
        /// </summary>
        public static Sprite Model(string path, string material, float yaw, float pitch, int size, float top)
        {
            var key = path + "|" + yaw + "|" + size + "|" + top;
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            var stage = new GameObject("Icon stage");
            stage.transform.position = new Vector3(0f, -500f, 0f);
            var model = ArtLibrary.Spawn(path, stage.transform, Vector3.zero, 1f, yaw, material);
            foreach (var t in stage.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            var b = ArtLibrary.LocalBounds(model);
            var camGo = new GameObject("Icon camera");
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.orthographic = true;
            float extent = Mathf.Max(b.size.x, b.size.y, b.size.z);
            cam.orthographicSize = top < 1f ? b.size.y * top * 0.5f : extent * 0.62f;
            var dir = Quaternion.Euler(pitch, 0f, 0f) * Vector3.forward;
            var aim = top < 1f ? new Vector3(b.center.x, b.max.y - b.size.y * top * 0.5f, b.center.z) : b.center;
            cam.transform.position = aim - dir * extent * 4f;
            cam.transform.rotation = Quaternion.LookRotation(dir);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = extent * 10f;
            var lightGo = new GameObject("Icon light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.cullingMask = 1 << Layer;
            light.intensity = 1.4f;
            light.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
            // URP lights the icon with its main light, so the icon light has to be the only directional
            // light during this render (otherwise the sun or moon wins and the icon comes out dark).
            var others = new List<Light>();
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l != light && l.enabled) { others.Add(l); l.enabled = false; }
            var oldSun = RenderSettings.sun;
            RenderSettings.sun = light;
            var rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 1;
            cam.targetTexture = rt;
            var oldAmbient = RenderSettings.ambientLight;
            var oldMode = RenderSettings.ambientMode;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.65f, 0.65f, 0.7f);
            var urpData = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (urpData == null) urpData = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            urpData.renderPostProcessing = false;
            urpData.renderShadows = false;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            RenderSettings.ambientLight = oldAmbient;
            RenderSettings.ambientMode = oldMode;
            RenderSettings.sun = oldSun;
            foreach (var l in others) if (l != null) l.enabled = true;
            Object.Destroy(camGo);
            Object.Destroy(lightGo);
            Object.DestroyImmediate(stage);
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            Cache[key] = s;
            return s;
        }

        public static Sprite Resource(string id)
        {
            switch (id)
            {
                case "food": return Model("Props/sack", "KayKitAtlas", 30f, 35f, 128);
                case "water": return Model("Props/bucket_water", "KayKitAtlas", 30f, 30f, 128);
                case "lumber": case "wood": return Model("Props/resource_lumber", "KayKitAtlas", 30f, 30f, 128);
                case "stone": return Model("Props/resource_stone", "KayKitAtlas", 30f, 30f, 128);
                case "ore": case "iron": return Model("Weapons/sword_1handed", "Knight", 60f, 10f, 128);
                case "gold": return UiSkin.Coin;
                case "tickets": return UiSkin.Ticket;
                default: return UiSkin.Coin;
            }
        }
    }
}
