using System.Collections;
using System.Collections.Generic;
using CastleWars.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CastleWars.Client
{
    /// <summary>
    /// t87u feel and polish, all built from meshes and UI on the materials already proven on phones (no particle
    /// shaders): a golden light beam, a burst of gold flecks and a floating "Power +X" when a hall finishes; resource
    /// icons that pop out of the producing halls and fly to their purse chip on COLLECT; progress bars over halls the
    /// masons are working on; timber scaffolding; and full-screen splashes (keep level-up with the halls it unlocks,
    /// quest rewards) over a turning light burst.
    /// </summary>
    public static class CityFx
    {
        private static Material _beam, _beamCore, _fleck;

        private static Material Beam()
        {
            if (_beam == null) { _beam = new Material(ArtLibrary.Material("PlotGold")) { name = "Fx beam" }; }
            return _beam;
        }

        private static Material BeamCore()
        {
            if (_beamCore == null) { _beamCore = new Material(ArtLibrary.Material("PlotGold")) { name = "Fx beam core" }; }
            return _beamCore;
        }

        private static Material Fleck() => _fleck != null ? _fleck : (_fleck = ArtLibrary.Tinted("LitBase", new Color(1f, 0.80f, 0.30f)));

        /// <summary>The finishing moment over a hall: beam, flecks, a floating line.</summary>
        public static void Celebrate(Vector3 at, float height, string line)
        {
            var root = new GameObject("Fx celebrate");
            root.transform.position = at;
            root.AddComponent<FxBeam>().Height = Mathf.Max(18f, height * 3f);
            for (int i = 0; i < 34; i++)
            {
                var f = GameObject.CreatePrimitive(i % 3 == 0 ? PrimitiveType.Sphere : PrimitiveType.Cube);
                Object.Destroy(f.GetComponent<Collider>());
                f.transform.SetParent(root.transform, false);
                f.transform.localPosition = new Vector3(0f, height * 0.6f, 0f);
                f.transform.localScale = Vector3.one * Random.Range(0.25f, 0.5f);
                var r = f.GetComponent<Renderer>(); r.sharedMaterial = Fleck(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var p = f.AddComponent<FxFleck>();
                float a = Random.value * Mathf.PI * 2f;
                p.Velocity = new Vector3(Mathf.Cos(a) * Random.Range(3f, 8f), Random.Range(7f, 15f), Mathf.Sin(a) * Random.Range(3f, 8f));
            }
            // beside the beam, not inside it: gold on gold does not read
            var side = Camera.main != null ? Camera.main.transform.right : Vector3.right;
            if (!string.IsNullOrEmpty(line)) FloatText(at + Vector3.up * (height + 1f) + side * 7f, line, new Color(1f, 0.88f, 0.45f), 12f, 2.6f);
            Object.Destroy(root, 3f);
        }

        /// <summary>A line of text that rises and fades over the world (Power +X, +1,200).</summary>
        public static void FloatText(Vector3 at, string text, Color color, float size = 7f, float seconds = 2f)
        {
            var go = new GameObject("Fx text");
            go.transform.position = at;
            var t = go.AddComponent<TextMeshPro>();
            t.font = UiSkin.TitleFont;
            t.text = text; t.fontSize = size; t.color = color; t.alignment = TextAlignmentOptions.Center;
            t.fontStyle = FontStyles.Bold; t.outlineWidth = 0.28f; t.outlineColor = new Color32(40, 22, 6, 255);
            t.rectTransform.sizeDelta = new Vector2(30f, 4f);
            // a dark copy just behind it stands in for an outline (the SDF outline pass is not reliable on device)
            var sh = new GameObject("Shadow");
            sh.transform.SetParent(go.transform, false);
            sh.transform.localPosition = new Vector3(size * 0.012f, -size * 0.012f, 0.04f);
            var s2 = sh.AddComponent<TextMeshPro>();
            s2.font = t.font; s2.text = text; s2.fontSize = size; s2.color = new Color(0.12f, 0.06f, 0.02f, 0.9f); s2.alignment = TextAlignmentOptions.Center; s2.fontStyle = FontStyles.Bold;
            s2.rectTransform.sizeDelta = t.rectTransform.sizeDelta;
            go.AddComponent<Billboard>();
            var f = go.AddComponent<FxRise>(); f.Seconds = seconds;
        }

        /// <summary>Timber scaffolding hugging a hall under construction: poles, ledgers and plank decks, and a hoist pole.</summary>
        public static void Scaffold(Transform parent, Bounds local)
        {
            var wood = GroundMesh.Textured("Art/Castle/Textures/T_WoodTrim_BaseColor", new Color(0.92f, 0.84f, 0.72f));
            var plank = GroundMesh.Textured("Art/Castle/Textures/T_WoodTrim_BaseColor", new Color(0.78f, 0.66f, 0.52f));
            var root = new GameObject("Scaffolding").transform;
            root.SetParent(parent, false);
            float hx = local.extents.x + 0.5f, hz = local.extents.z + 0.5f, h = Mathf.Max(3f, local.size.y * 0.85f);
            var c = local.center; c.y = 0f;
            int nx = Mathf.Max(2, Mathf.RoundToInt(hx * 2f / 2.4f)), nz = Mathf.Max(2, Mathf.RoundToInt(hz * 2f / 2.4f));
            void Pole(float x, float z) => Part(root, wood, c + new Vector3(x, h * 0.5f, z), new Vector3(0.14f, h, 0.14f));
            for (int i = 0; i <= nx; i++) { float x = -hx + i * 2f * hx / nx; Pole(x, -hz); Pole(x, hz); }
            for (int i = 1; i < nz; i++) { float z = -hz + i * 2f * hz / nz; Pole(-hx, z); Pole(hx, z); }
            for (float y = 1.6f; y < h; y += 1.7f)
            {
                Part(root, wood, c + new Vector3(0f, y, -hz), new Vector3(hx * 2f, 0.1f, 0.1f));
                Part(root, wood, c + new Vector3(0f, y, hz), new Vector3(hx * 2f, 0.1f, 0.1f));
                Part(root, wood, c + new Vector3(-hx, y, 0f), new Vector3(0.1f, 0.1f, hz * 2f));
                Part(root, wood, c + new Vector3(hx, y, 0f), new Vector3(0.1f, 0.1f, hz * 2f));
                Part(root, plank, c + new Vector3(0f, y + 0.08f, -hz - 0.35f), new Vector3(hx * 2f + 0.4f, 0.07f, 0.7f));
                Part(root, plank, c + new Vector3(hx + 0.35f, y + 0.08f, 0f), new Vector3(0.7f, 0.07f, hz * 2f));
            }
            // diagonal braces on the front
            for (int i = 0; i < nx; i++)
            {
                float x0 = -hx + i * 2f * hx / nx, x1 = -hx + (i + 1) * 2f * hx / nx;
                var a = c + new Vector3(x0, 0.2f, -hz - 0.05f); var b = c + new Vector3(x1, Mathf.Min(h, 3.3f), -hz - 0.05f);
                var brace = Part(root, wood, (a + b) * 0.5f, new Vector3(0.08f, 0.08f, Vector3.Distance(a, b)));
                brace.rotation = Quaternion.LookRotation(b - a);
            }
            // a hoist pole with a rope and a stone block that bobs
            var top = c + new Vector3(hx + 0.6f, h + 1.2f, -hz - 0.6f);
            Part(root, wood, top - Vector3.up * (h + 1.2f) * 0.5f, new Vector3(0.18f, h + 1.2f, 0.18f));
            Part(root, wood, top + new Vector3(-0.8f, 0f, 0f), new Vector3(1.8f, 0.14f, 0.14f));
            var block = Part(root, ArtLibrary.Material("KayKitAtlas"), top + new Vector3(-1.5f, -1.6f, 0f), new Vector3(0.6f, 0.45f, 0.6f));
            block.GetComponent<Renderer>().sharedMaterial = GroundMesh.Textured("Art/Castle/Textures/T_CastleBlocks_BaseColor", Color.white);
            block.gameObject.AddComponent<FxBob>();
        }

        private static Transform Part(Transform parent, Material m, Vector3 pos, Vector3 scale)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (Application.isPlaying) Object.Destroy(g.GetComponent<Collider>()); else Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g.transform;
        }

        // ---------------- UI ----------------

        private static Sprite _rays;

        /// <summary>A soft golden light burst (alternating rays fading out from the centre).</summary>
        /// <summary>The camera a canvas point conversion needs: none for an overlay canvas, the canvas camera otherwise.</summary>
        public static Camera UiCam(Transform ui)
        {
            var c = ui != null ? ui.GetComponentInParent<Canvas>() : null;
            if (c == null) return null;
            c = c.rootCanvas;
            return c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera;
        }

        public static Sprite Rays()
        {
            if (_rays != null) return _rays;
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Fx rays" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x - n / 2f) / (n / 2f), dy = (y - n / 2f) / (n / 2f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float ray = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 8f)), 6f);
                    float glow = Mathf.Clamp01(1f - r) ;
                    float a = Mathf.Clamp01((ray * 0.75f + 0.25f) * glow * glow + Mathf.Clamp01(1f - r * 2.6f) * 0.6f);
                    px[y * n + x] = new Color(1f, 0.86f, 0.46f, a * 0.7f);
                }
            tex.SetPixels32(px); tex.Apply();
            _rays = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            return _rays;
        }

        /// <summary>Resource icons pop out at a screen point and fly to the purse chip, which then pulses.</summary>
        public static void FlyIcons(MonoBehaviour host, RectTransform layer, Vector2 fromScreen, RectTransform chip, Sprite sprite, int count, float delay = 0f)
        {
            if (layer == null || chip == null || sprite == null) return;
            host.StartCoroutine(Fly(layer, fromScreen, chip, sprite, count, delay));
        }

        private static IEnumerator Fly(RectTransform layer, Vector2 fromScreen, RectTransform chip, Sprite sprite, int count, float delay)
        {
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, fromScreen, UiCam(layer), out var from);
            var icons = new List<(RectTransform rt, Vector2 pop, float t0)>();
            for (int i = 0; i < count; i++)
            {
                var rt = UiSkin.Rect(layer, "Fly", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), from, new Vector2(84f, 84f));
                var img = UiSkin.Image(rt, sprite); img.preserveAspect = true; img.raycastTarget = false;
                float a = (i / (float)count) * Mathf.PI * 2f + Random.value;
                icons.Add((rt, from + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.6f + 0.8f) * Random.Range(60f, 130f), i * 0.06f));
                rt.localScale = Vector3.zero;
            }
            float start = Time.unscaledTime;
            bool pulsed = false;
            while (icons.Count > 0)
            {
                float now = Time.unscaledTime - start;
                var corners = new Vector3[4]; chip.GetWorldCorners(corners);
                Vector2 to = layer.InverseTransformPoint((corners[0] + corners[2]) * 0.5f);
                for (int i = icons.Count - 1; i >= 0; i--)
                {
                    var (rt, pop, t0) = icons[i];
                    float t = now - t0;
                    if (t < 0f) continue;
                    if (t < 0.35f) { float k = t / 0.35f; rt.anchoredPosition = Vector2.Lerp(from, pop, 1f - (1f - k) * (1f - k)); rt.localScale = Vector3.one * (k < 0.7f ? k / 0.7f * 1.25f : 1.25f - (k - 0.7f) / 0.3f * 0.25f); }
                    else if (t < 1.25f)
                    {
                        float k = (t - 0.35f) / 0.9f; k = k * k;
                        var mid = (pop + to) * 0.5f + new Vector2(0f, 160f);
                        rt.anchoredPosition = (1 - k) * (1 - k) * pop + 2 * (1 - k) * k * mid + k * k * to;
                        rt.localScale = Vector3.one * Mathf.Lerp(1f, 0.55f, k);
                    }
                    else
                    {
                        Object.Destroy(rt.gameObject); icons.RemoveAt(i);
                        if (!pulsed) { pulsed = true; chip.gameObject.AddComponent<FxPulse>(); }
                    }
                }
                yield return null;
            }
        }

        /// <summary>A full-screen moment: a turning light burst, a title, a line, a row of cards, and CONTINUE.</summary>
        public static GameObject Splash(Transform parent, string kicker, string title, string line, IList<(Sprite icon, string name, string note)> cards, System.Action closed = null)
        {
            var root = UiSkin.Rect(parent, "Splash", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var dim = UiSkin.Image(root, null, new Color(0.03f, 0.02f, 0.01f, 0.72f));
            var rays = UiSkin.Rect(root, "Rays", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 168f), new Vector2(1300f, 1300f));
            UiSkin.Image(rays, Rays()).raycastTarget = false;
            rays.gameObject.AddComponent<FxTurn>();
            var k = UiSkin.Rect(root, "Kicker", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 262f), new Vector2(1400f, 50f));
            UiSkin.Text(k, kicker, 32f, UiSkin.Parchment, TextAlignmentOptions.Center, true).characterSpacing = 8f;
            var t = UiSkin.Rect(root, "Title", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 168f), new Vector2(980f, 120f));
            UiSkin.Image(t, UiSkin.Panel).raycastTarget = false; // a dark ribbon so the gold title reads over the rays
            var tt = UiSkin.Text(t, title, 84f, UiSkin.Gold, TextAlignmentOptions.Center, true);
            tt.enableAutoSizing = true; tt.fontSizeMin = 40f; tt.fontSizeMax = 84f;
            var l = UiSkin.Rect(root, "Line", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 76f), new Vector2(1500f, 50f));
            UiSkin.Text(l, line, 32f, UiSkin.Parchment, TextAlignmentOptions.Center);
            int n = cards != null ? Mathf.Min(cards.Count, 5) : 0;
            float cw = 300f, gap = 26f, x0 = -(n * cw + (n - 1) * gap) / 2f + cw / 2f;
            for (int i = 0; i < n; i++)
            {
                var card = UiSkin.Rect(root, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x0 + i * (cw + gap), -132f), new Vector2(cw, 330f));
                UiSkin.Image(card, UiSkin.Panel);
                var ic = UiSkin.Rect(card, "Icon", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(170f, 170f));
                var im = UiSkin.Image(ic, cards[i].icon); im.preserveAspect = true; if (cards[i].icon == null) im.enabled = false;
                var nm = UiSkin.Rect(card, "Name", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -196f), new Vector2(-24f, 44f));
                var nt = UiSkin.Text(nm, cards[i].name, 30f, UiSkin.Gold, TextAlignmentOptions.Center, true); nt.enableAutoSizing = true; nt.fontSizeMin = 18f; nt.fontSizeMax = 30f;
                var no = UiSkin.Rect(card, "Note", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                no.offsetMin = new Vector2(16f, 14f); no.offsetMax = new Vector2(-16f, -244f);
                var ntt = UiSkin.Text(no, cards[i].note, 22f, UiSkin.Parchment, TextAlignmentOptions.Top); ntt.textWrappingMode = TextWrappingModes.Normal;
                ntt.enableAutoSizing = true; ntt.fontSizeMin = 15f; ntt.fontSizeMax = 22f;
                card.gameObject.AddComponent<FxPopIn>().Delay = 0.25f + i * 0.09f;
            }
            System.Action close = () => { if (root != null) Object.Destroy(root.gameObject); closed?.Invoke(); };
            UiSkin.Button(root, "CONTINUE", new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(420f, 88f), close, true, 32f);
            t.gameObject.AddComponent<FxPopIn>();
            root.SetAsLastSibling();
            return root.gameObject;
        }
    }

    public sealed class FxBeam : MonoBehaviour
    {
        public float Height = 30f;
        private Transform _outer, _inner;
        private Material _mo, _mi;
        private float _t;

        private void Start()
        {
            _outer = Make("Beam", 3.2f, out _mo, new Color(1f, 0.85f, 0.45f, 0.35f));
            _inner = Make("Beam core", 1.1f, out _mi, new Color(1f, 0.96f, 0.80f, 0.7f));
        }

        private Transform Make(string name, float width, out Material m, Color c)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(g.GetComponent<Collider>());
            g.name = name;
            g.transform.SetParent(transform, false);
            g.transform.localPosition = new Vector3(0f, Height * 0.5f, 0f);
            g.transform.localScale = new Vector3(0.01f, Height * 0.5f, 0.01f);
            var r = g.GetComponent<Renderer>();
            m = new Material(ArtLibrary.Material("PlotGold"));
            m.SetColor("_BaseColor", c);
            r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            g.AddComponent<FxWidth>().Width = width;
            return g.transform;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            float grow = Mathf.Clamp01(_t / 0.25f), fade = 1f - Mathf.Clamp01((_t - 1.0f) / 1.6f);
            Set(_outer, _mo, 0.35f, grow, fade); Set(_inner, _mi, 0.7f, grow, fade);
        }

        private static void Set(Transform t, Material m, float alpha, float grow, float fade)
        {
            if (t == null) return;
            float w = t.GetComponent<FxWidth>().Width * grow * (0.8f + 0.2f * fade);
            t.localScale = new Vector3(w, t.localScale.y, w);
            var c = m.GetColor("_BaseColor"); c.a = alpha * fade; m.SetColor("_BaseColor", c);
        }

        private void OnDestroy() { if (_mo != null) Destroy(_mo); if (_mi != null) Destroy(_mi); }
    }

    public sealed class FxWidth : MonoBehaviour { public float Width; }

    public sealed class FxFleck : MonoBehaviour
    {
        public Vector3 Velocity;
        private float _t;
        private Vector3 _spin;
        private void Start() { _spin = Random.insideUnitSphere * 540f; }
        private void Update()
        {
            _t += Time.deltaTime;
            Velocity += Vector3.down * 18f * Time.deltaTime;
            transform.position += Velocity * Time.deltaTime;
            transform.Rotate(_spin * Time.deltaTime);
            transform.localScale *= 1f - Time.deltaTime * 0.6f;
            if (_t > 2.4f) Destroy(gameObject);
        }
    }

    public sealed class FxRise : MonoBehaviour
    {
        public float Seconds = 2f;
        private float _t;
        private TextMeshPro[] _text;
        private float[] _alpha;
        private void Start()
        {
            _text = GetComponentsInChildren<TextMeshPro>();
            _alpha = new float[_text.Length];
            for (int i = 0; i < _text.Length; i++) _alpha[i] = _text[i].color.a;
        }
        private void Update()
        {
            _t += Time.deltaTime;
            transform.position += Vector3.up * Time.deltaTime * 2.2f;
            float k = 1f - Mathf.Clamp01((_t - Seconds * 0.6f) / (Seconds * 0.4f));
            for (int i = 0; i < _text.Length; i++) { var c = _text[i].color; c.a = _alpha[i] * k; _text[i].color = c; }
            if (_t > Seconds) Destroy(gameObject);
        }
    }

    public sealed class FxBob : MonoBehaviour
    {
        private Vector3 _start;
        private void Start() { _start = transform.localPosition; }
        private void Update() { transform.localPosition = _start + Vector3.up * (Mathf.PingPong(Time.time * 0.6f, 1.4f)); }
    }

    public sealed class FxTurn : MonoBehaviour
    {
        private void Update() { transform.Rotate(0f, 0f, -14f * Time.unscaledDeltaTime); }
    }

    public sealed class FxPulse : MonoBehaviour
    {
        private float _t;
        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            transform.localScale = Vector3.one * (1f + Mathf.Sin(Mathf.Clamp01(_t / 0.35f) * Mathf.PI) * 0.18f);
            if (_t > 0.35f) { transform.localScale = Vector3.one; Destroy(this); }
        }
    }

    public sealed class FxPopIn : MonoBehaviour
    {
        public float Delay;
        private float _t;
        private void Start() { transform.localScale = Vector3.zero; }
        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01((_t - Delay) / 0.3f);
            float s = k < 0.7f ? k / 0.7f * 1.12f : 1.12f - (k - 0.7f) / 0.3f * 0.12f;
            transform.localScale = Vector3.one * s;
            if (k >= 1f) { transform.localScale = Vector3.one; Destroy(this); }
        }
    }

    /// <summary>A gold progress bar with the time left, kept over a hall the masons are working on.</summary>
    public sealed class BuildBar : MonoBehaviour
    {
        public Transform Target;
        public float Height;
        public System.DateTime FinishUtc;
        public float TotalSeconds;
        public System.Func<System.DateTime> Now;
        private RectTransform _rt, _fill;
        private TextMeshProUGUI _label;

        public static BuildBar Create(RectTransform layer, Transform target, float height, System.DateTime finishUtc, float totalSeconds, System.Func<System.DateTime> now)
        {
            var rt = UiSkin.Rect(layer, "Build bar", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(260f, 54f));
            var bar = rt.gameObject.AddComponent<BuildBar>();
            bar._rt = rt; bar.Target = target; bar.Height = height; bar.FinishUtc = finishUtc; bar.TotalSeconds = Mathf.Max(1f, totalSeconds); bar.Now = now;
            UiSkin.Image(rt, UiSkin.Panel).raycastTarget = false;
            var track = UiSkin.Rect(rt, "Track", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 9f), new Vector2(-26f, 14f));
            UiSkin.Image(track, null, new Color(0.08f, 0.06f, 0.04f, 0.9f)).raycastTarget = false;
            bar._fill = UiSkin.Rect(track, "Fill", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            UiSkin.Image(bar._fill, null, new Color(1f, 0.78f, 0.30f)).raycastTarget = false;
            var lab = UiSkin.Rect(rt, "Time", new Vector2(0f, 0.3f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            bar._label = UiSkin.Text(lab, "", 24f, UiSkin.Parchment, TextAlignmentOptions.Center, true);
            bar._label.raycastTarget = false;
            return bar;
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (Target == null || cam == null) { Destroy(gameObject); return; }
            var sp = cam.WorldToScreenPoint(Target.position + Vector3.up * Height);
            bool visible = sp.z > 0f;
            _rt.gameObject.GetComponent<Image>().enabled = visible;
            for (int i = 0; i < _rt.childCount; i++) _rt.GetChild(i).gameObject.SetActive(visible);
            if (!visible) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)_rt.parent, sp, CityFx.UiCam(_rt), out var local);
            _rt.anchoredPosition = local;
            var left = (float)(FinishUtc - Now()).TotalSeconds;
            float k = Mathf.Clamp01(1f - left / TotalSeconds);
            _fill.anchorMax = new Vector2(k, 1f);
            _label.text = left > 0f ? "<size=80%>BUILDING</size>  " + GameBootstrap.FormatSpan(System.TimeSpan.FromSeconds(left)) : "DONE";
        }
    }
}
