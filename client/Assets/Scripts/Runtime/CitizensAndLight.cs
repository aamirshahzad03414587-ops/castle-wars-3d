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

        public void Retarget(IList<Vector3> doors)
        {
            if (doors == null || doors.Count == 0) doors = new List<Vector3> { CityTerrain.Center };
            for (int i = 0; i < _walkers.Count; i++)
            {
                var path = new List<Vector3>();
                int stops = Mathf.Min(4, Mathf.Max(2, doors.Count));
                for (int p = 0; p < stops; p++)
                {
                    var d = doors[(i * 3 + p * 5) % doors.Count];
                    path.Add(d + new Vector3(((i * 13) % 7 - 3) * 0.35f, 0f, -2.4f + ((i * 5) % 3) * 0.3f));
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
}
