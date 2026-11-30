using System.Collections.Generic;
using CastleWars.Simulation;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CastleWars.Client
{
    /// <summary>
    /// Townsfolk: animated KayKit characters that walk real walk cycles between hall doors,
    /// pause to work, and carry on. Guards idle at the keep gate.
    /// </summary>
    public sealed class CitizenPool : MonoBehaviour
    {
        private readonly List<Walker> _walkers = new List<Walker>();
        private readonly List<CharacterRig> _guards = new List<CharacterRig>();
        private const int PoolSize = 14;

        public static CitizenPool Create()
        {
            var root = new GameObject("Citizens");
            var pool = root.AddComponent<CitizenPool>();
            for (int i = 0; i < PoolSize; i++)
            {
                var role = i % 4 == 3 ? CharacterRole.CitizenWorker : CharacterRole.Citizen;
                if (i % 5 == 4) role = CharacterRole.Swordsman;
                var rig = CharacterRig.Create(role, root.transform, Vector3.zero, 1.05f, i);
                var walker = rig.gameObject.AddComponent<Walker>();
                walker.Rig = rig;
                walker.Seed = i * 7919 + 13;
                rig.gameObject.SetActive(false);
                pool._walkers.Add(walker);
            }
            return pool;
        }

        public void Retarget(IList<Vector3> doors) => Retarget(doors, null);

        private readonly List<GameObject> _moods = new List<GameObject>();
        /// <summary>The mood shown over the villagers: "" content, "water", "food" or "both" (M10b, t101u).</summary>
        public string Mood { get; private set; } = "";

        /// <summary>
        /// M10b: unhappy villagers carry a small bubble over their heads (a water bucket when thirsty, a sack when hungry,
        /// red when both are empty). Content villagers show nothing.
        /// </summary>
        public void SetMood(string mood)
        {
            mood = mood ?? "";
            if (mood == Mood && _moods.Count == _walkers.Count) return;
            Mood = mood;
            foreach (var m in _moods) if (m != null) Destroy(m);
            _moods.Clear();
            for (int i = 0; i < _walkers.Count; i++)
            {
                if (mood.Length == 0) { _moods.Add(null); continue; }
                string res = mood == "food" ? "food" : mood == "water" ? "water" : (i % 2 == 0 ? "water" : "food");
                var go = new GameObject("Mood " + mood);
                go.transform.SetParent(_walkers[i].transform, false);
                go.transform.localPosition = new Vector3(0f, 2.6f / Mathf.Max(0.01f, _walkers[i].transform.localScale.y), 0f);
                var back = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(back.GetComponent<Collider>());
                back.name = "Bubble";
                back.transform.SetParent(go.transform, false);
                back.transform.localScale = Vector3.one * 1.1f / Mathf.Max(0.01f, _walkers[i].transform.localScale.y);
                var mat = new Material(ArtLibrary.Material("LitBase"));
                var col = mood == "both" ? new Color(0.85f, 0.2f, 0.16f) : new Color(0.95f, 0.72f, 0.25f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col); else mat.color = col;
                back.GetComponent<MeshRenderer>().sharedMaterial = mat;
                var icon = new GameObject("Icon").AddComponent<SpriteRenderer>();
                icon.transform.SetParent(go.transform, false);
                icon.transform.localPosition = new Vector3(0f, 0f, -0.02f);
                icon.sprite = IconFactory.Resource(res);
                float k = 0.9f / Mathf.Max(0.01f, _walkers[i].transform.localScale.y);
                if (icon.sprite != null) k /= Mathf.Max(0.01f, icon.sprite.bounds.size.x);
                icon.transform.localScale = Vector3.one * k;
                go.AddComponent<FaceCamera>();
                _moods.Add(go);
            }
        }

        /// <summary>
        /// t92u: villagers walk the streets. With footprints, each walker loops between two halls along their side streets,
        /// the high or cross street and the lane round the keep plaza, all square to the grid; never across a plot.
        /// </summary>
        public void Retarget(IList<Vector3> doors, IList<RectInt> halls)
        {
            if (doors == null || doors.Count == 0) doors = new List<Vector3> { CityTerrain.Center };
            for (int i = 0; i < _walkers.Count; i++)
            {
                var path = new List<Vector3>();
                if (halls != null && halls.Count >= 2)
                {
                    var a = halls[(i * 3) % halls.Count];
                    var b = halls[(i * 3 + 5 + i % 3) % halls.Count];
                    if (a.Equals(b)) b = halls[(i * 3 + 1) % halls.Count];
                    var go = StreetRoutes.Route(a, b);
                    var back = StreetRoutes.Route(b, a);
                    path.AddRange(go);
                    for (int k = 1; k < back.Count - 1; k++) path.Add(back[k]);
                    var offset = new Vector3(((i * 13) % 5 - 2) * 0.35f, 0f, ((i * 7) % 5 - 2) * 0.35f);
                    for (int k = 0; k < path.Count; k++) path[k] += offset;
                }
                else
                {
                    int stops = Mathf.Min(4, Mathf.Max(2, doors.Count));
                    for (int p = 0; p < stops; p++)
                    {
                        var d = doors[(i * 3 + p * 5) % doors.Count];
                        path.Add(d + new Vector3(((i * 13) % 7 - 3) * 0.35f, 0f, -2.4f + ((i * 5) % 3) * 0.3f));
                    }
                }
                _walkers[i].gameObject.SetActive(true);
                _walkers[i].SetPath(path.ToArray(), i * 0.37f);
            }
        }

        public void PlaceGuards(Vector3 gate, float yaw)
        {
            foreach (var g in _guards) if (g != null) Destroy(g.gameObject);
            _guards.Clear();
            for (int i = 0; i < 2; i++)
            {
                var side = Quaternion.Euler(0f, yaw, 0f) * new Vector3(i == 0 ? -1.4f : 1.4f, 0f, 0f);
                var g = CharacterRig.Create(CharacterRole.Spearman, transform, gate + side, 1.05f, i);
                g.transform.rotation = Quaternion.Euler(0f, yaw + 180f, 0f);
                g.Play("Idle", 0f, 1f, i * 0.4f);
                _guards.Add(g);
            }
        }

        public sealed class Walker : MonoBehaviour
        {
            public CharacterRig Rig;
            public int Seed;
            private Vector3[] _path = new Vector3[0];
            private int _index;
            private float _speed;
            private float _wait;

            public void SetPath(Vector3[] path, float phase)
            {
                _path = path;
                _index = 1 % Mathf.Max(1, path.Length);
                _speed = 1.25f + (Seed % 5) * 0.08f;
                if (_path.Length > 0)
                {
                    var a = _path[0];
                    var b = _path[_index];
                    transform.position = Ground(Vector3.Lerp(a, b, Mathf.Repeat(phase, 1f)));
                }
                Rig.Play("Walking_A", 0f, 1f, Mathf.Repeat(phase * 3f, 1f));
            }

            private void Update()
            {
                if (_path.Length == 0) return;
                if (_wait > 0f)
                {
                    _wait -= Time.deltaTime;
                    if (_wait <= 0f) Rig.Play("Walking_A", 0.25f);
                    return;
                }
                var target = Ground(_path[_index]);
                var next = Vector3.MoveTowards(transform.position, target, _speed * Time.deltaTime);
                var flat = target - transform.position;
                flat.y = 0f;
                if (flat.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), Time.deltaTime * 8f);
                transform.position = next;
                if ((transform.position - target).sqrMagnitude < 0.04f)
                {
                    _index = (_index + 1) % _path.Length;
                    _wait = 1.5f + (Seed + _index) % 4;
                    Rig.Play((Seed + _index) % 3 == 0 ? "Interact" : ((Seed + _index) % 3 == 1 ? "PickUp" : "Idle"), 0.25f);
                }
            }

            private static Vector3 Ground(Vector3 p)
            {
                p.y = CityTerrain.Instance != null ? CityTerrain.Instance.HeightAt(p) : 0f;
                return p;
            }
        }
    }

    /// <summary>
    /// Sun, sky, fog and ambient light over a day. Mornings are warm, nights are moonlit blue,
    /// and the HDR skybox (CC0 Poly Haven) dims with the sun.
    /// </summary>
    /// <summary>Turns a world-space marker to face the camera every frame.</summary>
    public sealed class FaceCamera : MonoBehaviour
    {
        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam != null) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
        }
    }

    public sealed class DayNightCycle : MonoBehaviour
    {
        public Light Sun;
        public Light Moon;
        public float DayLengthSeconds = 480f;
        public float Phase = 0.36f;
        public bool Frozen;
        private Material _sky;

        public void SetLength(float seconds)
        {
            DayLengthSeconds = Mathf.Max(8f, seconds);
        }

        private void Start()
        {
            var sky = Resources.Load<Material>("Materials/SkyDay");
            if (sky != null)
            {
                _sky = new Material(sky);
                RenderSettings.skybox = _sky;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            Apply();
        }

        private void Update()
        {
            if (!Frozen && DayLengthSeconds > 0f) Phase = Mathf.Repeat(Phase + Time.deltaTime / DayLengthSeconds, 1f);
            Apply();
        }

        /// <summary>Linear fog start/end; the region view pulls it in so the sea fades into haze, not a hard edge.</summary>
        public static readonly Vector2 CityFog = new Vector2(95f, 340f);
        public static Vector2 FogRange = CityFog;

        public void Apply()
        {
            if (Sun == null) return;
            var sample = DayNightMath.Evaluate(Phase);
            float day = Mathf.Clamp01(sample.SunIntensity);
            // t87u golden hour: the sun never climbs past a late-afternoon angle, so shadows stay long and the light stays warm
            float pitch = Mathf.Clamp(sample.SunPitchDegrees, 8f, 38f);
            float yaw = Mathf.Lerp(-70f, 250f, Phase);
            Sun.transform.rotation = Quaternion.Euler(sample.IsNight ? 40f : pitch, sample.IsNight ? 200f : yaw, 0f);
            var warm = new Color(1f, 0.74f, 0.48f);
            var noon = new Color(1f, 0.88f, 0.70f);
            var sunColor = Color.Lerp(warm, noon, Mathf.Clamp01((pitch - 10f) / 28f));
            Sun.color = sample.IsNight ? new Color(0.55f, 0.65f, 0.95f) : sunColor;
            Sun.intensity = sample.IsNight ? 1.05f : Mathf.Lerp(1.0f, 2.0f, day); // t83u: a bright moon, the city stays readable at night
            Sun.shadowStrength = sample.IsNight ? 0.5f : 0.72f; // soft, not ink-black
            float amb = sample.IsNight ? 0.85f : Mathf.Lerp(0.6f, 1f, day);
            RenderSettings.ambientSkyColor = (sample.IsNight ? new Color(0.62f, 0.72f, 0.88f) : new Color(0.66f, 0.72f, 0.86f)) * amb;
            RenderSettings.ambientEquatorColor = (sample.IsNight ? new Color(0.62f, 0.62f, 0.55f) : new Color(0.80f, 0.68f, 0.52f)) * amb;
            RenderSettings.ambientGroundColor = (sample.IsNight ? new Color(0.32f, 0.30f, 0.24f) : new Color(0.38f, 0.32f, 0.22f)) * amb;
            // a warm haze that swallows the far edges of the land
            var fog = sample.IsNight ? new Color(0.22f, 0.27f, 0.40f) : Color.Lerp(new Color(0.92f, 0.76f, 0.58f), new Color(0.88f, 0.82f, 0.74f), day);
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = FogRange.x;
            RenderSettings.fogEndDistance = FogRange.y;
            if (_sky != null)
            {
                _sky.SetFloat("_Exposure", sample.IsNight ? 0.38f : Mathf.Lerp(0.55f, 1.05f, day));
                _sky.SetColor("_Tint", sample.IsNight ? new Color(0.35f, 0.42f, 0.65f) : Color.Lerp(new Color(0.85f, 0.62f, 0.5f), new Color(0.5f, 0.5f, 0.5f), Mathf.Clamp01((pitch - 8f) / 30f)));
            }
        }
    }

    public static class GraphicsPresetApplier
    {
        public static void Apply(GraphicsPreset preset)
        {
            var spec = GraphicsPresets.Get(preset);
            QualitySettings.lodBias = spec.LodBias;
            QualitySettings.pixelLightCount = spec.PixelLights;
            QualitySettings.shadowDistance = spec.Shadows ? spec.ShadowDistance : 0f;
            QualitySettings.shadows = spec.Shadows ? UnityEngine.ShadowQuality.All : UnityEngine.ShadowQuality.Disable;
            QualitySettings.globalTextureMipmapLimit = spec.TextureLimit;
            Application.targetFrameRate = spec.TargetFps;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.shadowDistance = spec.Shadows ? Mathf.Max(60f, spec.ShadowDistance) : 0f;
                urp.msaaSampleCount = preset >= GraphicsPreset.High ? 2 : 1;
                urp.renderScale = preset == GraphicsPreset.Low ? 0.75f : preset == GraphicsPreset.Medium ? 0.85f : 1f;
            }
            var cam = Camera.main;
            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = preset != GraphicsPreset.Low;
                data.renderShadows = spec.Shadows;
            }
            PlayerPrefs.SetInt("castlewars.preset", (int)preset);
        }

        /// <summary>Phones start on Medium; desktops and the editor start on High.</summary>
        public static GraphicsPreset DefaultForDevice()
        {
            if (!Application.isMobilePlatform) return GraphicsPreset.High;
            int mem = SystemInfo.systemMemorySize;
            if (mem < 3500 || SystemInfo.graphicsMemorySize < 1024) return GraphicsPreset.Low;
            return mem >= 7000 ? GraphicsPreset.High : GraphicsPreset.Medium;
        }
    }

    /// <summary>t92u: orthogonal walking routes on the city streets (see BuildingVisuals.YawFor / DoorCell).</summary>
    public static class StreetRoutes
    {
        private static int RingMin => CastleWars.Simulation.CityGrid.CastleX - 1;
        private static int RingMax => CastleWars.Simulation.CityGrid.CastleX + 6; // M10c: round the 6x6 keep

        private static Vector3 W(int x, int y) => CityTerrain.CellCenter(x, y, 1, 1);

        private static Vector2Int Junction(RectInt f, Vector2Int door, string kind)
        {
            float yaw = BuildingVisuals.YawFor(kind, f.x, f.y, f.width, f.height);
            return yaw == 90f || yaw == 270f ? new Vector2Int(BuildingVisuals.StreetX, door.y) : new Vector2Int(door.x, BuildingVisuals.StreetY);
        }

        private static Vector2Int RingEntry(Vector2Int j)
        {
            int lo = RingMin, hi = RingMax;
            if (j.x == BuildingVisuals.StreetX && (j.y <= lo || j.y >= hi)) return new Vector2Int(j.x, j.y <= lo ? lo : hi);
            if (j.y == BuildingVisuals.StreetY && (j.x <= lo || j.x >= hi)) return new Vector2Int(j.x <= lo ? lo : hi, j.y);
            return new Vector2Int(Mathf.Clamp(j.x, lo, hi), j.y <= BuildingVisuals.StreetY ? lo : hi);
        }

        // position along the ring perimeter, counter-clockwise from the south-west corner
        private static float Along(Vector2Int p)
        {
            int lo = RingMin, hi = RingMax, s = hi - lo;
            if (p.y == lo) return p.x - lo;
            if (p.x == hi) return s + (p.y - lo);
            if (p.y == hi) return 2 * s + (hi - p.x);
            return 3 * s + (hi - p.y);
        }

        public static List<Vector3> Route(RectInt a, RectInt b, string kindA = "", string kindB = "")
        {
            var pts = new List<Vector2Int>();
            var da = BuildingVisuals.DoorCell(kindA, a.x, a.y, a.width, a.height);
            var db = BuildingVisuals.DoorCell(kindB, b.x, b.y, b.width, b.height);
            var ja = Junction(a, da, kindA); var jb = Junction(b, db, kindB);
            var ra = RingEntry(ja); var rb = RingEntry(jb);
            pts.Add(da); pts.Add(ja); pts.Add(ra);
            int lo = RingMin, hi = RingMax, side = hi - lo;
            float s0 = Along(ra), s1 = Along(rb), per = 4 * side;
            float fwd = Mathf.Repeat(s1 - s0, per);
            bool ccw = fwd <= per - fwd;
            var corners = new[] { new Vector2Int(lo, lo), new Vector2Int(hi, lo), new Vector2Int(hi, hi), new Vector2Int(lo, hi) };
            float[] at = { 0, side, 2 * side, 3 * side };
            float dist = ccw ? fwd : per - fwd;
            var passed = new List<(float, Vector2Int)>();
            for (int c = 0; c < 4; c++)
            {
                float d = ccw ? Mathf.Repeat(at[c] - s0, per) : Mathf.Repeat(s0 - at[c], per);
                if (d > 0.01f && d < dist - 0.01f) passed.Add((d, corners[c]));
            }
            passed.Sort((x, y) => x.Item1.CompareTo(y.Item1));
            foreach (var p in passed) pts.Add(p.Item2);
            pts.Add(rb); pts.Add(jb); pts.Add(db);
            var world = new List<Vector3>();
            foreach (var p in pts)
            {
                var w = W(p.x, p.y);
                if (world.Count == 0 || (world[world.Count - 1] - w).sqrMagnitude > 0.01f) world.Add(w);
            }
            return world;
        }
    }
}
