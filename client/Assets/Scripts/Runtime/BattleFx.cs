using System.Collections;
using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// t87u part 2 (f): battle dressing built from mesh primitives (device safe): arrows that fly a real parabolic arc
    /// from an archer to the soldier it shoots and stick in the ground, and dust kicked up by a charge or a fall.
    /// Pure presentation: who falls and when still comes from the BattleResolver report.
    /// </summary>
    public static class BattleFx
    {
        private static Material _shaft, _head, _feather, _dust;

        private static GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static Transform MakeArrow(Transform parent)
        {
            _shaft = _shaft != null ? _shaft : ArtLibrary.Tinted("LitBase", new Color(0.55f, 0.38f, 0.2f));
            _head = _head != null ? _head : ArtLibrary.Tinted("LitBase", new Color(0.3f, 0.3f, 0.32f));
            _feather = _feather != null ? _feather : ArtLibrary.Tinted("LitBase", new Color(0.92f, 0.9f, 0.84f));
            var a = new GameObject("Arrow").transform;
            a.SetParent(parent, false);
            // the arrow points along +z, ~0.9 m long
            Prim(PrimitiveType.Cylinder, a, Vector3.zero, new Vector3(0.035f, 0.45f, 0.035f), _shaft).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var head = Prim(PrimitiveType.Cube, a, new Vector3(0f, 0f, 0.48f), new Vector3(0.07f, 0.07f, 0.14f), _head);
            head.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Prim(PrimitiveType.Cube, a, new Vector3(0f, 0f, -0.38f), new Vector3(0.012f, 0.12f, 0.16f), _feather);
            Prim(PrimitiveType.Cube, a, new Vector3(0f, 0f, -0.38f), new Vector3(0.12f, 0.012f, 0.16f), _feather);
            return a;
        }

        /// <summary>Looses an arrow from <paramref name="from"/> to <paramref name="to"/> along an arc; <paramref name="hit"/> runs on landing.</summary>
        public static void Arrow(MonoBehaviour host, Transform parent, Vector3 from, Vector3 to, System.Action hit = null)
        {
            if (host == null || !host.isActiveAndEnabled) return;
            host.StartCoroutine(Fly(MakeArrow(parent), from, to, hit));
        }

        private static IEnumerator Fly(Transform a, Vector3 from, Vector3 to, System.Action hit)
        {
            float dist = Vector3.Distance(from, to);
            float height = Mathf.Clamp(dist * 0.32f, 1.2f, 6f);
            float dur = Mathf.Clamp(dist / 14f, 0.45f, 1.2f);
            Vector3 prev = from;
            // the arrow lands a little short of the target's middle, as if into a shield or the ground at its feet
            to += (from - to).normalized * 0.25f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
            {
                if (a == null) yield break;
                var p = Vector3.Lerp(from, to, t) + Vector3.up * (4f * height * t * (1f - t));
                a.position = p;
                var d = p - prev;
                if (d.sqrMagnitude > 1e-6f) a.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
                prev = p;
                yield return null;
            }
            if (a == null) yield break;
            a.position = to;
            hit?.Invoke();
            // stuck for a moment, then gone
            yield return new WaitForSeconds(2.5f);
            if (a != null) Object.Destroy(a.gameObject);
        }

        /// <summary>A burst of tan dust puffs at <paramref name="at"/> that grow, rise and fade.</summary>
        public static void Dust(MonoBehaviour host, Transform parent, Vector3 at, float size = 1f, int puffs = 5)
        {
            if (host == null || !host.isActiveAndEnabled) return;
            if (_dust == null) { _dust = new Material(ArtLibrary.Material("PlotGold")) { name = "Battle dust" }; _dust.color = new Color(0.72f, 0.62f, 0.46f, 0.5f); if (_dust.HasProperty("_BaseColor")) _dust.SetColor("_BaseColor", _dust.color); }
            for (int i = 0; i < puffs; i++)
            {
                var off = Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * Random.Range(0.1f, 0.6f) * size;
                var m = new Material(_dust);
                var puff = Prim(PrimitiveType.Sphere, parent, Vector3.zero, Vector3.one * 0.3f * size, m);
                puff.name = "Dust";
                puff.transform.position = at + off + Vector3.up * 0.15f;
                host.StartCoroutine(Puff(puff.transform, m, size * Random.Range(0.8f, 1.3f), Random.Range(0.8f, 1.3f)));
            }
        }

        private static IEnumerator Puff(Transform p, Material m, float size, float life)
        {
            var start = p.position;
            var drift = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.4f, 0.9f), Random.Range(-0.4f, 0.4f));
            var c = m.color;
            for (float t = 0f; t < 1f; t += Time.deltaTime / life)
            {
                if (p == null) yield break;
                p.position = start + drift * t * size;
                p.localScale = Vector3.one * Mathf.Lerp(0.3f, 1.3f, Mathf.Sqrt(t)) * size;
                var k = new Color(c.r, c.g, c.b, c.a * (1f - t));
                m.color = k; if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", k);
                yield return null;
            }
            if (p != null) Object.Destroy(p.gameObject);
            Object.Destroy(m);
        }
    }
}
