using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// t87u part 2 (d): state-map dressing built from mesh primitives and transparent copies of PlotGold (device safe):
    /// a pulsing shield dome over protected keeps, nameplates with a level badge, dashed march lines, and the
    /// level shields over bandit camps.
    /// </summary>
    public static class MapDecor
    {
        private static Material _dome, _domeRim, _plate, _dash;
        private static readonly Dictionary<Color, Material> Tints = new Dictionary<Color, Material>();

        private static Material Clear(Color c)
        {
            if (Tints.TryGetValue(c, out var m) && m != null) return m;
            m = new Material(ArtLibrary.Material("PlotGold")) { name = "Map tint" };
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            Tints[c] = m;
            return m;
        }

        private static GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        /// <summary>A soft blue dome with a bright rim over a keep that cannot be attacked right now.</summary>
        public static void Shield(Transform root, float radius)
        {
            _dome = _dome != null ? _dome : Clear(new Color(0.45f, 0.72f, 1f, 0.16f));
            _domeRim = _domeRim != null ? _domeRim : Clear(new Color(0.6f, 0.85f, 1f, 0.45f));
            var g = new GameObject("Shield").transform;
            g.SetParent(root, false);
            Prim(PrimitiveType.Sphere, g, Vector3.zero, new Vector3(radius * 2f, radius * 1.5f, radius * 2f), _dome).name = "Dome";
            Prim(PrimitiveType.Sphere, g, Vector3.zero, new Vector3(radius * 1.86f, radius * 1.38f, radius * 1.86f), _dome).name = "Dome inner";
            Prim(PrimitiveType.Cylinder, g, new Vector3(0f, 0.08f, 0f), new Vector3(radius * 2.04f, 0.06f, radius * 2.04f), _domeRim).name = "Rim";
            g.gameObject.AddComponent<Pulse>();
        }

        /// <summary>A billboard nameplate: dark plate, the name, and a coloured level badge on its left.</summary>
        public static Transform Plate(Transform root, string text, Color color, float y, int level, Color badge) => Plate(root, text, color, y, level, badge, text.StartsWith("YOU"));

        /// <summary>A plate; <paramref name="pinned"/> ones (your keep, your alliance, landmarks) are always drawn.</summary>
        public static Transform Plate(Transform root, string text, Color color, float y, int level, Color badge, bool pinned)
        {
            if (_plate == null) { _plate = new Material(Clear(new Color(0.06f, 0.045f, 0.03f, 0.8f))) { name = "Map plate", renderQueue = 2950 }; }
            var go = new GameObject("Nameplate");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            var label = new GameObject("Name");
            label.transform.SetParent(go.transform, false);
            var t = label.AddComponent<TextMeshPro>();
            t.font = UiSkin.TitleFont; t.text = text; t.fontSize = 5.2f; t.color = color;
            t.alignment = TextAlignmentOptions.MidlineLeft; t.fontStyle = FontStyles.Bold;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.outlineWidth = 0.2f; t.outlineColor = new Color32(10, 8, 4, 255);
            var size = t.GetPreferredValues(text, 60f, 4f);
            float h = 2.4f, w = Mathf.Max(3f, size.x) + 3.0f, cx = 1.4f, left = cx - w * 0.5f;
            t.rectTransform.sizeDelta = new Vector2(size.x + 0.4f, h);
            t.rectTransform.localPosition = new Vector3(left + 2.3f + (size.x + 0.4f) * 0.5f, 0f, -0.02f);
            var back = Prim(PrimitiveType.Quad, go.transform, new Vector3(cx, 0f, 0.02f), new Vector3(w, h, 1f), _plate);
            back.name = "Plate";
            // the badge: a coloured disc inside the plate's left end with the level in it
            float bx = left + 1.15f;
            var bm = new Material(Clear(new Color(badge.r, badge.g, badge.b, 0.95f))) { renderQueue = 2951 };
            var disc = Prim(PrimitiveType.Cylinder, go.transform, new Vector3(bx, 0f, 0f), new Vector3(2.1f, 0.05f, 2.1f), bm);
            disc.name = "Badge";
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var num = new GameObject("Level");
            num.transform.SetParent(go.transform, false);
            num.transform.localPosition = new Vector3(bx, 0f, -0.12f);
            var n = num.AddComponent<TextMeshPro>();
            n.font = UiSkin.TitleFont; n.text = level.ToString(); n.fontSize = 5f; n.color = new Color(0.12f, 0.07f, 0.02f);
            n.alignment = TextAlignmentOptions.Center; n.fontStyle = FontStyles.Bold;
            n.rectTransform.sizeDelta = new Vector2(3f, 3f);
            n.textWrappingMode = TextWrappingModes.NoWrap;
            go.AddComponent<Billboard>();
            // M10: plates never pile up; the lord's own keep and the bigger keeps win the space
            LabelDeclutter.Add(go, (text.StartsWith("YOU") ? 1000f : 0f) + level, w, h, cx, pinned);
            return go.transform;
        }

        /// <summary>A dashed line on the ground from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public static void Dashes(Transform parent, Vector3 from, Vector3 to, Color color)
        {
            var m = Clear(new Color(color.r, color.g, color.b, 0.75f));
            var d = to - from; d.y = 0f;
            float len = d.magnitude;
            if (len < 1f) return;
            var dir = d / len;
            var line = new GameObject("March line").transform;
            line.SetParent(parent, false);
            var rot = Quaternion.LookRotation(dir, Vector3.up);
            for (float s = 1.5f; s < len - 1f; s += 2.6f)
            {
                var dash = Prim(PrimitiveType.Cube, line, from + dir * s + Vector3.up * 0.35f, new Vector3(0.55f, 0.08f, 1.5f), m);
                dash.transform.rotation = rot;
            }
            // an arrow head at the target end
            var head = Prim(PrimitiveType.Cube, line, to - dir * 1.4f + Vector3.up * 0.35f, new Vector3(1.6f, 0.08f, 1.6f), m);
            head.transform.rotation = rot * Quaternion.Euler(0f, 45f, 0f);
        }

        /// <summary>M12: an alliance's territory on the state map, a translucent wash over the claimed tiles with a
        /// brighter border and corner posts so neighbouring claims read apart.</summary>
        public static Transform Territory(Transform parent, Vector3 centre, float sizeX, float sizeZ, Color color)
        {
            var root = new GameObject("Territory").transform;
            root.SetParent(parent, false);
            root.position = centre;
            Prim(PrimitiveType.Cube, root, Vector3.zero, new Vector3(sizeX, 0.05f, sizeZ), Clear(new Color(color.r, color.g, color.b, 0.24f)));
            var edge = Clear(new Color(color.r, color.g, color.b, 0.85f));
            float t = 0.6f;
            Prim(PrimitiveType.Cube, root, new Vector3(0f, 0.1f, sizeZ * 0.5f), new Vector3(sizeX, 0.12f, t), edge);
            Prim(PrimitiveType.Cube, root, new Vector3(0f, 0.1f, -sizeZ * 0.5f), new Vector3(sizeX, 0.12f, t), edge);
            Prim(PrimitiveType.Cube, root, new Vector3(sizeX * 0.5f, 0.1f, 0f), new Vector3(t, 0.12f, sizeZ), edge);
            Prim(PrimitiveType.Cube, root, new Vector3(-sizeX * 0.5f, 0.1f, 0f), new Vector3(t, 0.12f, sizeZ), edge);
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Cube, root, new Vector3((i % 2 == 0 ? 0.5f : -0.5f) * sizeX, 0.9f, (i < 2 ? 0.5f : -0.5f) * sizeZ), new Vector3(0.7f, 1.8f, 0.7f), edge);
            return root;
        }

        /// <summary>A slow breathing of a shield dome.</summary>
        public sealed class Pulse : MonoBehaviour
        {
            private Vector3 _base;
            private float _seed;
            private void Start() { _base = transform.localScale; _seed = Random.value * 6f; }
            private void Update()
            {
                float k = 1f + Mathf.Sin(Time.unscaledTime * 1.6f + _seed) * 0.025f;
                transform.localScale = _base * k;
            }
        }
    }
}
