using System.Collections.Generic;
using CastleWars.Simulation;
using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// Pooled walkers. They follow straight paths between building doors.
    /// There is no NavMesh bake. Replace them with authored citizens later.
    /// </summary>
    public sealed class CitizenPool : MonoBehaviour
    {
        private readonly List<Agent> _agents = new List<Agent>();
        private const int PoolSize = 12;

        public static CitizenPool Create()
        {
            var root = new GameObject("Citizens");
            var pool = root.AddComponent<CitizenPool>();
            for (int i = 0; i < PoolSize; i++)
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "TEMPORARY citizen " + (i + 1);
                body.transform.SetParent(root.transform, false);
                body.transform.localScale = new Vector3(0.28f, 0.38f, 0.28f);
                body.GetComponent<Renderer>().sharedMaterial = CityMaterials.Make(new Color(0.55f, 0.42f, 0.30f));
                var collider = body.GetComponent<Collider>();
                if (collider != null) Object.Destroy(collider);
                var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                head.transform.SetParent(body.transform, false);
                head.transform.localPosition = new Vector3(0f, 1.15f, 0f);
                head.transform.localScale = new Vector3(0.7f, 0.55f, 0.7f);
                head.GetComponent<Renderer>().sharedMaterial = CityMaterials.Make(new Color(0.72f, 0.58f, 0.46f));
                var headCollider = head.GetComponent<Collider>();
                if (headCollider != null) Object.Destroy(headCollider);
                body.AddComponent<TemporaryVisual>().ReplacementNote = "Replace this capsule citizen with an animated character.";
                var agent = body.AddComponent<Agent>();
                agent.Pool = pool;
                body.SetActive(false);
                pool._agents.Add(agent);
            }
            return pool;
        }

        public void Retarget(IList<Vector3> doors)
        {
            if (doors == null || doors.Count == 0)
            {
                doors = new List<Vector3> { new Vector3(24f, 0f, 24f), new Vector3(20f, 0f, 22f), new Vector3(28f, 0f, 26f) };
            }
            for (int i = 0; i < _agents.Count; i++)
            {
                var path = new Vector3[Mathf.Min(4, doors.Count)];
                for (int p = 0; p < path.Length; p++) path[p] = doors[(i + p) % doors.Count] + new Vector3((i % 3) * 0.3f, 0f, 0f);
                _agents[i].gameObject.SetActive(true);
                _agents[i].SetPath(path);
            }
        }

        private sealed class Agent : MonoBehaviour
        {
            public CitizenPool Pool;
            private Vector3[] _path = new Vector3[0];
            private int _index;
            private float _speed;

            public void SetPath(Vector3[] path)
            {
                _path = path;
                _index = 0;
                _speed = 0.7f + (GetInstanceID() & 7) * 0.08f;
                if (_path.Length > 0) transform.position = _path[0] + Vector3.up * 0.4f;
            }

            private void Update()
            {
                if (_path.Length == 0) return;
                var target = _path[_index] + Vector3.up * 0.4f;
                var next = Vector3.MoveTowards(transform.position, target, _speed * Time.deltaTime);
                var flat = next - transform.position;
                flat.y = 0f;
                if (flat.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(flat);
                transform.position = next;
                if ((transform.position - target).sqrMagnitude < 0.05f)
                {
                    _index = (_index + 1) % _path.Length;
                }
            }
        }
    }

    public sealed class DayNightCycle : MonoBehaviour
    {
        public Light Sun;
        public float DayLengthSeconds = 480f;
        private float _time;

        public void SetLength(float seconds)
        {
            DayLengthSeconds = Mathf.Max(8f, seconds);
        }

        private void Update()
        {
            if (Sun == null) return;
            _time += Time.deltaTime;
            float phase = DayLengthSeconds <= 0f ? 0.5f : (_time / DayLengthSeconds) % 1f;
            var sample = DayNightMath.Evaluate(phase);
            Sun.transform.rotation = Quaternion.Euler(sample.SunPitchDegrees, 35f, 0f);
            Sun.color = new Color(sample.AmbientR, sample.AmbientG * 0.95f, sample.AmbientB * 0.8f);
            Sun.intensity = sample.SunIntensity * 1.3f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(sample.AmbientR * 0.55f, sample.AmbientG * 0.55f, sample.AmbientB * 0.6f);
            var camera = Camera.main;
            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = sample.IsNight
                    ? new Color(0.05f, 0.06f, 0.10f)
                    : new Color(sample.AmbientR * 0.7f, sample.AmbientG * 0.75f, sample.AmbientB);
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
            QualitySettings.shadows = spec.Shadows ? ShadowQuality.All : ShadowQuality.Disable;
            QualitySettings.antiAliasing = spec.AntiAliasing;
            QualitySettings.globalTextureMipmapLimit = spec.TextureLimit;
            Application.targetFrameRate = spec.TargetFps;
            PlayerPrefs.SetInt("castlewars.preset", (int)preset);
        }
    }
}
