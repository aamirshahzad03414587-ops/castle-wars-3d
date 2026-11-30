using System;
using System.Collections;
using System.Collections.Generic;
using CastleWars.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CastleWars.Client
{
    /// <summary>
    /// t75u/t84u opening: a hay cart with a few refugees and a mounted escort comes up the river road to the ruined
    /// keep, with subtitles (the Ember March premise of chapter I), then the King's advisor takes over as the tutorial guide.
    /// About 16 seconds, SKIP at any time. Presentation only: it changes nothing in the city or the save, so skipping
    /// lands in exactly the same state as watching. Seen once per phone (PlayerPrefs), never replayed automatically.
    /// </summary>
    public sealed class IntroCinematic : MonoBehaviour
    {
        public const string SeenKey = "cw.intro.v1";
        public static bool Seen => PlayerPrefs.GetInt(SeenKey, 0) == 1;
        public bool Playing { get; private set; }
        public float Clock { get; private set; }
        public const float Length = 16f;

        private GameBootstrap _game;
        private Action _done;
        private RectTransform _ui;
        private TextMeshProUGUI _line, _speaker;
        private Transform _actors, _cart;
        private readonly List<CharacterRig> _walkers = new List<CharacterRig>();
        private CharacterRig _escort;
        private float _minPitch, _maxDistance;
        private bool _hudWas;

        private static readonly (float at, string who, string text)[] Lines =
        {
            (0.0f, "", "The Eternal Empire is gone. Its emperor fell at the Ember Gate, and the roads belong to bandits."),
            (5.0f, "MAERITH, THE KING'S ADVISOR", "Three days on the road, my lord. The burned keep of the Ember March is all we have left."),
            (10.5f, "MAERITH, THE KING'S ADVISOR", "The walls are broken, but they are still walls. Let us start with the keep."),
        };

        public static IntroCinematic Play(GameBootstrap game, Action done)
        {
            var go = new GameObject("Intro cinematic");
            var intro = go.AddComponent<IntroCinematic>();
            intro._game = game; intro._done = done;
            intro.Begin();
            return intro;
        }

        /// <summary>The road the cart takes: in through the south gate, over the river bridge and north to the keep (t88u).</summary>
        public static Vector3 RoadPoint(float t)
        {
            var gate = CityTerrain.CellCenter(CityGrid.CastleX, CityGrid.CastleY, 3, 3) + new Vector3(0f, 0f, -9f);
            float z = Mathf.Lerp(CityTerrain.SouthWallZ - 6f, gate.z, t);
            float road = z < CityTerrain.SouthWallZ ? CityTerrain.Center.x + Mathf.Sin(z * 0.05f) * 3f * Mathf.Clamp01((CityTerrain.SouthWallZ - z) / 6f) : CityTerrain.BridgeX;
            float x = Mathf.Lerp(road, gate.x, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.7f) / 0.3f)));
            var p = new Vector3(x, 0f, z);
            p.y = CityTerrain.Instance != null ? CityTerrain.Instance.WalkHeight(p) : 0f;
            return p;
        }

        private void Begin()
        {
            Playing = true;
            var cam = _game.Cam;
            _minPitch = cam.MinPitch; _maxDistance = cam.MaxDistance;
            cam.MinPitch = 8f; cam.MaxDistance = 200f; cam.InputEnabled = false;
            _hudWas = _game.Hud.CityRoot.activeSelf;
            _game.Hud.CityRoot.SetActive(false);

            _actors = new GameObject("Intro actors").transform;
            _actors.SetParent(transform, false);
            _cart = ArtLibrary.Spawn("Props2/HayCart", _actors, RoadPoint(0f), 1.6f, 0f, null).transform;
            PaintCart(_cart.gameObject);
            _escort = CharacterRig.Create(CharacterRole.Cavalry, _actors, RoadPoint(0f), 1.05f, 0);
            for (int i = 0; i < 4; i++)
            {
                var w = CharacterRig.Create(i % 2 == 0 ? CharacterRole.Citizen : CharacterRole.CitizenWorker, _actors, RoadPoint(0f), 1f, i);
                w.Play("Walking_A", 0f, 1f, i * 0.23f);
                _walkers.Add(w);
            }
            _escort.Play("Walking_A", 0f, 1f);
            BuildUi();
            Place(0f);
            Frame(0f, true);
        }

        private void BuildUi()
        {
            _ui = UiSkin.Rect(_game.Hud.SafeRoot.parent, "Intro", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var top = UiSkin.Rect(_ui, "Letterbox top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 120f));
            UiSkin.Image(top, null, new Color(0f, 0f, 0f, 0.92f));
            var bottom = UiSkin.Rect(_ui, "Letterbox bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 200f));
            UiSkin.Image(bottom, null, new Color(0f, 0f, 0f, 0.92f));
            var who = UiSkin.Rect(bottom, "Speaker", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(-400f, 44f));
            _speaker = UiSkin.Text(who, "", 28f, UiSkin.Gold, TextAlignmentOptions.Center, true);
            var line = UiSkin.Rect(bottom, "Line", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -18f), new Vector2(-500f, -70f));
            _line = UiSkin.Text(line, "", 38f, UiSkin.Parchment, TextAlignmentOptions.Center);
            _line.textWrappingMode = TextWrappingModes.Normal;
            UiSkin.Button(_ui, "SKIP", new Vector2(1f, 1f), new Vector2(-140f, -60f), new Vector2(200f, 76f), Finish, false, 30f);
            _ui.SetAsLastSibling();
        }

        private void Update()
        {
            if (Playing && _game.Hud.CityRoot.activeSelf) _game.Hud.CityRoot.SetActive(false); // a refresh must not bring the HUD back mid-scene
            if (!Playing) return;
            Clock += Time.deltaTime;
            Place(Clock);
            Frame(Clock, false);
            if (Clock >= Length) Finish();
        }

        /// <summary>Moves the column to where it is at time <paramref name="t"/> (seek-able, for the shots).</summary>
        public void Seek(float t) { Clock = t; Place(t); Frame(t, true); }

        private void Place(float t)
        {
            float u = Mathf.Clamp01(t / 13f);
            float eased = u < 1f ? u : 1f;
            var p = RoadPoint(eased); var ahead = RoadPoint(Mathf.Min(1f, eased + 0.02f));
            var dir = ahead - p; dir.y = 0f; if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            var rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            _cart.position = p; _cart.rotation = rot;
            _cart.position += Vector3.up * Mathf.Abs(Mathf.Sin(t * 9f)) * 0.04f * (u < 1f ? 1f : 0f);
            var side = rot * Vector3.right;
            _escort.transform.position = RoadPoint(Mathf.Min(1f, eased + 0.035f)) + side * 0.4f;
            _escort.transform.rotation = rot;
            for (int i = 0; i < _walkers.Count; i++)
            {
                float back = 0.02f + (i / 2) * 0.018f;
                var wp = RoadPoint(Mathf.Max(0f, eased - back)) + side * (i % 2 == 0 ? -1.3f : 1.3f);
                _walkers[i].transform.position = wp; _walkers[i].transform.rotation = rot;
                if (u >= 1f && _walkers[i].name != "arrived") { _walkers[i].Play("Idle", 0.3f); _walkers[i].name = "arrived"; }
            }
            if (u >= 1f && _escort.name != "arrived") { _escort.Play("Idle", 0.3f); _escort.name = "arrived"; }
            string who = "", text = "";
            foreach (var l in Lines) if (t >= l.at) { who = l.who; text = l.text; }
            if (_line != null) { _line.text = text; _speaker.text = who; }
        }

        /// <summary>The camera: low behind the cart on the road, alongside it, then a crane up over the ruined keep.</summary>
        private void Frame(float t, bool snap)
        {
            var cam = _game.Cam;
            var cart = _cart.position;
            var keep = CityTerrain.CellCenter(CityGrid.CastleX, CityGrid.CastleY, 3, 3);
            if (t < 5f) { cam.Focus = cart + Vector3.up * 1.2f; cam.Distance = 14f; cam.Pitch = 12f; cam.Yaw = 200f - t * 4f; }
            else if (t < 10.5f) { float k = (t - 5f) / 5.5f; cam.Focus = cart + Vector3.up; cam.Distance = 16f + k * 4f; cam.Pitch = 16f + k * 6f; cam.Yaw = 270f - k * 40f; }
            else { float k = Mathf.SmoothStep(0f, 1f, (t - 10.5f) / 5.5f); cam.Focus = Vector3.Lerp(cart, keep, k); cam.Distance = Mathf.Lerp(20f, 30f, k); cam.Pitch = Mathf.Lerp(22f, 50f, k); cam.Yaw = Mathf.Lerp(230f, 395f, k); }
            if (snap) cam.Snap();
        }

        /// <summary>The cart's FBX points at textures that were not shipped with it, so give it the castle's wood and plain straw/iron.</summary>
        public static void PaintCart(GameObject cart)
        {
            var wood = GroundMesh.Textured("Art/Castle/Textures/T_WoodTrim_BaseColor", new Color(0.95f, 0.88f, 0.80f));
            var dark = GroundMesh.Textured("Art/Castle/Textures/T_WoodTrim_BaseColor", new Color(0.58f, 0.50f, 0.44f));
            var hay = ArtLibrary.Tinted("LitBase", new Color(0.80f, 0.66f, 0.36f));
            var iron = ArtLibrary.Tinted("LitBase", new Color(0.24f, 0.24f, 0.26f));
            foreach (var r in cart.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] != null ? mats[i].name : "";
                    mats[i] = n.Contains("Hay") || n.Contains("Straw") ? hay : n.Contains("Iron") ? iron : n.Contains("Dark") ? dark : wood;
                }
                r.sharedMaterials = mats;
            }
        }

        public void Finish()
        {
            if (!Playing) return;
            Playing = false;
            PlayerPrefs.SetInt(SeenKey, 1);
            PlayerPrefs.Save();
            var cam = _game.Cam;
            cam.InputEnabled = true; cam.MinPitch = _minPitch; cam.MaxDistance = _maxDistance;
            if (_ui != null) Destroy(_ui.gameObject);
            _game.Hud.CityRoot.SetActive(_hudWas || true);
            _game.EnterCityCamera();
            cam.Snap();
            Destroy(gameObject);
            _done?.Invoke();
        }
    }
}
