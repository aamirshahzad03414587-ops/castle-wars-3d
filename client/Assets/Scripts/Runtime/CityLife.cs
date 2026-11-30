using System.Collections.Generic;
using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// t87u living city: carriers shuttle logs, stone, ore, gold and grain sacks from the halls that make them to the keep,
    /// farmers work the fields, sheep graze by the farms, smoke rises from the forge and the houses, and a hand cart
    /// trundles up the south road. Everything is real 3D (KayKit/Quaternius CC0 rigs, the Blender sheep, mesh smoke).
    /// </summary>
    public sealed class CityLife : MonoBehaviour
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private static Material _smoke, _forgeSmoke, _sack, _gold, _ore;

        public static CityLife Create() => new GameObject("City life").AddComponent<CityLife>();

        public static Vector3 Facing => Quaternion.Euler(0f, BuildingVisuals.FacingYaw, 0f) * Vector3.forward;

        public static Vector3 FacingOf(BuildingDto b) => BuildingVisuals.FacingDir(b.kind, b.x, b.y, b.width, b.height);

        public static Vector3 Door(BuildingDto b)
        {
            var f = FacingOf(b);
            float half = (Mathf.Abs(f.x) > 0.5f ? b.width : b.height) * CityTerrain.Cell * 0.5f;
            return CityTerrain.CellCenter(b.x, b.y, b.width, b.height) + f * (half + 1.2f);
        }

        public void Rebuild(CityPayloadDto city, IDictionary<string, BuildingView> views)
        {
            foreach (var g in _spawned) if (g != null) Destroy(g);
            _spawned.Clear();
            if (city == null || city.buildings == null) return;
            BuildingDto keep = null, store = null;
            foreach (var b in city.buildings) { if (b.kind == "RoyalCastle") keep = b; if (b.kind == "Warehouse" && b.level > 0) store = b; }
            if (keep == null) return;
            var drop = Door(store ?? keep);
            int carriers = 0, farms = 0, smokes = 0, seed = 0;
            foreach (var b in city.buildings)
            {
                seed++;
                if (b.level <= 0 || b.busy) continue;
                string cargo = b.kind == "Farm" ? "sack" : b.kind == "LumberMill" ? "log" : b.kind == "StoneQuarry" ? "stone" : b.kind == "IronMine" ? "ore" : b.kind == "GoldMine" ? "gold" : null;
                if (cargo != null && carriers < 6)
                {
                    // t100u/M10: carriers walk the streets (side street, high or cross street, plaza lane), not across plots
                    var dest = store ?? keep;
                    var route = StreetRoutes.Route(new RectInt(b.x, b.y, b.width, b.height), new RectInt(dest.x, dest.y, dest.width, dest.height), b.kind, dest.kind);
                    var side = new Vector3(((seed * 5) % 3 - 1) * 0.5f, 0f, ((seed * 3) % 3 - 1) * 0.5f);
                    for (int k = 0; k < route.Count; k++) route[k] += side;
                    Carrier(route.ToArray(), cargo, seed); carriers++;
                }
                if (b.kind == "Farm" && farms < 3)
                {
                    farms++;
                    var c = CityTerrain.CellCenter(b.x, b.y, b.width, b.height);
                    var fo = FacingOf(b);
                    var side = Quaternion.Euler(0f, 90f, 0f) * fo;
                    for (int i = 0; i < 2; i++) Farmer(c + side * (i == 0 ? -1.6f : 2.2f) + fo * (0.8f + i * 1.3f), seed * 3 + i);
                    var pen = c - side * (b.width * CityTerrain.Cell * 0.5f + 3.2f) + fo * 1.5f;
                    for (int i = 0; i < 3; i++) Sheep(pen, seed * 5 + i);
                }
                bool forge = b.kind == "Blacksmith";
                bool hearth = b.kind == "Tavern" || b.kind == "RoyalCastle" || b.kind == "Barracks" || b.kind == "Hospital" || b.kind == "Academy";
                if ((forge || hearth) && smokes < 6 && views != null && views.TryGetValue(b.id, out var v) && v != null)
                {
                    smokes++;
                    var wb = WorldBounds(v.gameObject);
                    var top = new Vector3(wb.center.x + wb.extents.x * 0.3f, wb.max.y + 0.2f, wb.center.z + wb.extents.z * 0.3f);
                    var em = new GameObject(forge ? "Forge smoke" : "Chimney smoke");
                    em.transform.SetParent(transform, false);
                    em.transform.position = top;
                    var s = em.AddComponent<SmokeEmitter>();
                    s.Dark = forge; s.Seed = seed;
                    _spawned.Add(em);
                }
            }
            if (carriers == 0) for (int i = 0; i < 2; i++) Sheep(Door(keep) + Facing * 10f + new Vector3(i * 3f, 0f, 2f), 90 + i); // a ruined start still has a few sheep on the green
            Cart();
        }

        private void Carrier(Vector3[] route, string cargo, int seed)
        {
            var rig = CharacterRig.Create(CharacterRole.CitizenWorker, transform, route[0], 1.05f, seed);
            rig.name = "Carrier (" + cargo + ")";
            var load = Cargo(cargo, rig.transform);
            var w = rig.gameObject.AddComponent<Shuttle>();
            w.Rig = rig; w.Route = route; w.A = route[0]; w.B = route[route.Length - 1]; w.Load = load; w.Phase = (seed * 0.137f) % 1f;
            _spawned.Add(rig.gameObject);
        }

        private void Farmer(Vector3 at, int seed)
        {
            var rig = CharacterRig.Create(seed % 2 == 0 ? CharacterRole.CitizenWorker : CharacterRole.Citizen, transform, Ground(at), 1.0f, seed);
            rig.name = "Farmer";
            var f = rig.gameObject.AddComponent<FieldWork>();
            f.Rig = rig; f.Home = Ground(at); f.Seed = seed;
            _spawned.Add(rig.gameObject);
        }

        private void Sheep(Vector3 at, int seed)
        {
            var rnd = new System.Random(seed);
            var p = Ground(at + new Vector3((float)rnd.NextDouble() * 3f - 1.5f, 0f, (float)rnd.NextDouble() * 3f - 1.5f));
            var go = ArtLibrary.Spawn("Estate/Estate_Sheep", transform, p, 1f, (float)rnd.NextDouble() * 360f, null);
            go.name = "Sheep";
            var g = go.AddComponent<Graze>(); g.Home = p; g.Seed = seed;
            _spawned.Add(go);
        }

        private void Cart()
        {
            var root = new GameObject("Road cart");
            root.transform.SetParent(transform, false);
            var cart = ArtLibrary.Spawn("Props2/HayCart", root.transform, Vector3.zero, 1.6f, 0f, null);
            IntroCinematic.PaintCart(cart);
            var puller = CharacterRig.Create(CharacterRole.CitizenWorker, root.transform, Vector3.zero, 1.05f, 7);
            var r = root.AddComponent<RoadCart>();
            r.Cart = cart.transform; r.Puller = puller;
            _spawned.Add(root);
        }

        private static GameObject Cargo(string kind, Transform carrier)
        {
            GameObject g;
            switch (kind)
            {
                case "log":
                    g = Prim(PrimitiveType.Cylinder, GroundMesh.Textured("Art/Castle/Textures/T_WoodTrim_BaseColor", new Color(0.78f, 0.62f, 0.46f)));
                    g.transform.localScale = new Vector3(0.28f, 0.9f, 0.28f);
                    g.transform.SetParent(carrier, false);
                    g.transform.localPosition = new Vector3(0.22f, 1.55f, 0.05f);
                    g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    return g;
                case "stone":
                    g = Prim(PrimitiveType.Cube, GroundMesh.Textured("Art/Castle/Textures/T_CastleBlocks_BaseColor", new Color(0.92f, 0.9f, 0.86f)));
                    g.transform.localScale = new Vector3(0.5f, 0.32f, 0.36f);
                    break;
                case "ore":
                    g = Prim(PrimitiveType.Cube, _ore != null ? _ore : (_ore = ArtLibrary.Tinted("LitBase", new Color(0.30f, 0.27f, 0.25f))));
                    g.transform.localScale = new Vector3(0.42f, 0.3f, 0.34f);
                    break;
                case "gold":
                    g = Prim(PrimitiveType.Cube, _gold != null ? _gold : (_gold = ArtLibrary.Tinted("LitBase", new Color(0.95f, 0.72f, 0.22f))));
                    g.transform.localScale = new Vector3(0.36f, 0.24f, 0.3f);
                    break;
                default:
                    g = Prim(PrimitiveType.Sphere, _sack != null ? _sack : (_sack = ArtLibrary.Tinted("LitBase", new Color(0.78f, 0.66f, 0.44f))));
                    g.transform.localScale = new Vector3(0.45f, 0.55f, 0.4f);
                    break;
            }
            g.transform.localScale *= 1.3f;
            g.transform.SetParent(carrier, false);
            g.transform.localPosition = new Vector3(0f, 1.05f, 0.42f);
            return g;
        }

        public static GameObject Prim(PrimitiveType type, Material m)
        {
            var g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m;
            return g;
        }

        public static Material SmokeMat(bool dark)
        {
            if (dark && _forgeSmoke != null) return _forgeSmoke;
            if (!dark && _smoke != null) return _smoke;
            var m = new Material(ArtLibrary.Material("PlotGold"));
            m.SetColor("_BaseColor", dark ? new Color(0.30f, 0.28f, 0.27f, 0.5f) : new Color(0.86f, 0.84f, 0.80f, 0.45f));
            if (dark) _forgeSmoke = m; else _smoke = m;
            return m;
        }

        public static Vector3 Ground(Vector3 p)
        {
            p.y = CityTerrain.Instance != null ? CityTerrain.Instance.HeightAt(p) : 0f;
            return p;
        }

        private static Bounds WorldBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Walks a load from a hall to the keep, sets it down, and walks back empty-handed.</summary>
        public sealed class Shuttle : MonoBehaviour
        {
            public CharacterRig Rig;
            public Vector3 A, B;
            /// <summary>Street corners from the hall to the store; walked forward loaded, back empty.</summary>
            public Vector3[] Route;
            public GameObject Load;
            public float Phase;
            private bool _toB = true;
            private float _wait;
            private int _next = 1;
            private const float Speed = 1.35f;

            private void Start()
            {
                if (Route == null || Route.Length < 2) Route = new[] { A, B };
                int start = Mathf.Clamp(Mathf.FloorToInt(Phase * (Route.Length - 1)), 0, Route.Length - 2);
                transform.position = Ground(Route[start]);
                _next = start + 1;
                Rig.Play("Walking_A", 0f, 1f, Phase);
                Rig.Face(Route[_next] - Route[start]);
            }

            private void Update()
            {
                if (_wait > 0f)
                {
                    _wait -= Time.deltaTime;
                    if (_wait <= 0f) { Rig.Play("Walking_A", 0.2f); }
                    return;
                }
                var target = Ground(Route[_next]);
                var d = target - transform.position; d.y = 0f;
                if (d.sqrMagnitude < 0.05f)
                {
                    bool end = _toB ? _next == Route.Length - 1 : _next == 0;
                    if (end)
                    {
                        _toB = !_toB;
                        _wait = 1.4f;
                        Rig.Play("PickUp", 0.2f);
                        if (Load != null) Load.SetActive(_toB);
                    }
                    _next += _toB ? 1 : -1;
                    _next = Mathf.Clamp(_next, 0, Route.Length - 1);
                    return;
                }
                Rig.Face(d);
                transform.position = Ground(Vector3.MoveTowards(transform.position, target, Speed * Time.deltaTime));
                if (Load != null) Load.SetActive(_toB);
            }
        }

        /// <summary>A farmer stooping over the rows, stepping along a little between bouts of work.</summary>
        public sealed class FieldWork : MonoBehaviour
        {
            public CharacterRig Rig;
            public Vector3 Home;
            public int Seed;
            private float _t;
            private Vector3 _to;
            private bool _walking;

            private void Start() { _to = Home; Rig.Play("Interact", 0f, 1f, (Seed % 7) / 7f); _t = 2f + Seed % 3; }

            private void Update()
            {
                _t -= Time.deltaTime;
                if (_walking)
                {
                    var d = _to - transform.position; d.y = 0f;
                    if (d.sqrMagnitude < 0.02f) { _walking = false; _t = 3f + (Seed++ % 3); Rig.Play(Seed % 2 == 0 ? "Interact" : "PickUp", 0.2f); return; }
                    Rig.Face(d);
                    transform.position = Ground(Vector3.MoveTowards(transform.position, _to, 0.8f * Time.deltaTime));
                    return;
                }
                if (_t <= 0f)
                {
                    float a = (Seed * 1.7f) % (Mathf.PI * 2f);
                    _to = Ground(Home + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.2f);
                    _walking = true; Seed++;
                    Rig.Play("Walking_A", 0.2f, 0.8f);
                }
            }
        }

        /// <summary>A sheep that ambles a step or two, then grazes with its head bobbing.</summary>
        public sealed class Graze : MonoBehaviour
        {
            public Vector3 Home;
            public int Seed;
            private Vector3 _to;
            private float _t;
            private float _baseY;

            private void Start() { _to = transform.position; _t = 1f + Seed % 4; }

            private void Update()
            {
                var d = _to - transform.position; d.y = 0f;
                if (d.sqrMagnitude > 0.01f)
                {
                    // the Blender sheep faces -Y in Blender, which imports facing -Z here
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(-d.normalized), Time.deltaTime * 3f);
                    var p = Vector3.MoveTowards(transform.position, _to, 0.45f * Time.deltaTime);
                    p = Ground(p); p.y += Mathf.Abs(Mathf.Sin(Time.time * 9f + Seed)) * 0.05f;
                    transform.position = p;
                    return;
                }
                transform.localRotation *= Quaternion.Euler(Mathf.Sin(Time.time * 2.4f + Seed) * 0.08f, 0f, 0f);
                _t -= Time.deltaTime;
                if (_t <= 0f)
                {
                    Seed = Seed * 1103515245 + 12345;
                    float a = (Seed & 0xffff) / 65535f * Mathf.PI * 2f;
                    float r = 0.6f + ((Seed >> 16) & 0xff) / 255f * 2.2f;
                    _to = Ground(Home + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r);
                    _t = 2.5f + ((Seed >> 8) & 3);
                    transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
                }
            }
        }

        /// <summary>Puffs of smoke that rise, drift with the wind, swell and thin out.</summary>
        public sealed class SmokeEmitter : MonoBehaviour
        {
            public bool Dark;
            public int Seed;
            private float _next;
            private readonly List<(Transform t, float age)> _puffs = new List<(Transform, float)>();
            private const float Life = 4.2f;

            private void Update()
            {
                _next -= Time.deltaTime;
                if (_next <= 0f && _puffs.Count < 12)
                {
                    _next = Dark ? 0.3f : 0.45f;
                    var p = Prim(PrimitiveType.Sphere, SmokeMat(Dark));
                    var r = p.GetComponent<Renderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                    p.transform.SetParent(transform, false);
                    p.transform.localPosition = new Vector3(Random.Range(-0.15f, 0.15f), 0f, Random.Range(-0.15f, 0.15f));
                    p.transform.localScale = Vector3.one * 0.35f;
                    _puffs.Add((p.transform, 0f));
                }
                for (int i = _puffs.Count - 1; i >= 0; i--)
                {
                    var (t, age) = _puffs[i];
                    age += Time.deltaTime;
                    if (age > Life || t == null) { if (t != null) Destroy(t.gameObject); _puffs.RemoveAt(i); continue; }
                    float k = age / Life;
                    t.localPosition += new Vector3(0.35f, 1.3f * (1f - k * 0.5f), 0.15f) * Time.deltaTime;
                    t.localScale = Vector3.one * Mathf.Lerp(0.35f, Dark ? 2.0f : 1.6f, Mathf.Sqrt(k));
                    _puffs[i] = (t, age);
                }
            }
        }

        /// <summary>A hand cart drawn up the south road to the keep gate and back.</summary>
        public sealed class RoadCart : MonoBehaviour
        {
            public Transform Cart;
            public CharacterRig Puller;
            private float _t;
            private int _dir = 1;
            private float _wait;

            private void Start() { _t = 0.15f; Puller.Play("Walking_A", 0f); }

            private void Update()
            {
                if (_wait > 0f) { _wait -= Time.deltaTime; if (_wait <= 0f) Puller.Play("Walking_A", 0.2f); return; }
                _t += _dir * Time.deltaTime / 60f; // outside the walls only: the grown city builds over the old track
                if (_t >= 0.42f || _t <= 0f) { _t = Mathf.Clamp(_t, 0f, 0.42f); _dir = -_dir; _wait = 3f; Puller.Play("Idle", 0.2f); }
                var a = IntroCinematic.RoadPoint(_t);
                var b = IntroCinematic.RoadPoint(Mathf.Clamp01(_t + 0.01f * _dir));
                var fwd = b - a; fwd.y = 0f;
                if (fwd.sqrMagnitude < 1e-6f) return;
                fwd.Normalize();
                Puller.transform.position = Ground(a + fwd * 1.6f);
                Puller.Face(fwd);
                Cart.position = Ground(a - fwd * 0.6f);
                Cart.rotation = Quaternion.LookRotation(fwd);
            }
        }
    }
}
