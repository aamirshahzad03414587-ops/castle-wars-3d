using System.Collections.Generic;
using CastleWars.Simulation;
using UnityEngine;

namespace CastleWars.Client
{
    public static class CityMaterials
    {
        private static readonly Dictionary<Color, Material> Cache = new Dictionary<Color, Material>();

        /// <summary>A lit URP material of one color, cloned from the LitBase asset so the shader ships in builds.</summary>
        public static Material Make(Color color)
        {
            if (Cache.TryGetValue(color, out var m) && m != null) return m;
            m = new Material(ArtLibrary.Material("LitBase"));
            m.SetColor("_BaseColor", color);
            Cache[color] = m;
            return m;
        }
    }

    /// <summary>
    /// The valley around the city: a Unity Terrain with CC0 Poly Haven grass, dirt and cobble layers,
    /// a flat plateau for the 24x24 building grid, rolling hills, a river with a water surface,
    /// KayKit trees, rocks and mountains, and drifting clouds.
    /// </summary>
    public sealed class CityTerrain : MonoBehaviour
    {
        /// <summary>M10c (spec CASTLE_INTERIOR): one interior tile is 4 m (CityGrid.TileMeters).</summary>
        public const float Cell = CityGrid.TileMeters;
        /// <summary>M10c: the side of the unlocked land in tiles (from the city payload); the valley is rebuilt when it grows.</summary>
        public static int LandSize = CityGrid.StartSize;
        /// <summary>The first frame tile of the land, and the land's edges in metres.</summary>
        public static int LandOffset => CityGrid.Offset(LandSize);
        public static float LandMin => LandOffset * Cell;
        public static float LandMax => (LandOffset + CityGrid.ClampSize(LandSize)) * Cell;
        /// <summary>Half the width of the unlocked land in metres.</summary>
        public static float Half => CityGrid.ClampSize(LandSize) * Cell * 0.5f;
        /// <summary>t88u: metres of castle grounds between the land's south edge and the south wall, where the river winds.</summary>
        public const float SouthBand = 36f;
        /// <summary>The south wall's line (the gate and the road out sit on it).</summary>
        public static float SouthWallZ => LandMin - (SouthBand - 2f);
        /// <summary>The river's mean line (the shared CityGrid river, so its water tiles match the sim's terrain rule).</summary>
        public static float RiverZ => (float)CityGrid.RiverMeanRow * Cell;
        /// <summary>Half-width of the river's valley (banks included); inside CityGrid.RiverHalfWidth tiles, so buildable tiles stay flat.</summary>
        public const float RiverValley = 6.5f;
        /// <summary>Where the high street crosses the river on the stone bridge.</summary>
        public static float BridgeX => (BuildingVisuals.StreetX + 0.5f) * Cell;
        /// <summary>The terrain square: the land plus hills all round.</summary>
        public static float Size => Mathf.Max(260f, CityGrid.ClampSize(LandSize) * Cell + 200f);
        public const float BaseDepth = 3f;
        public const float HeightRange = 34f;
        /// <summary>The middle of the 128-tile frame (the keep's centre), fixed for every land size.</summary>
        public static readonly Vector3 Center = new Vector3(CityGrid.Frame * Cell * 0.5f, 0f, CityGrid.Frame * Cell * 0.5f);
        public static CityTerrain Instance { get; private set; }

        private UnityEngine.Terrain _terrain;
        private static TerrainLayer PlainLayer() => new TerrainLayer { diffuseTexture = Texture2D.whiteTexture, tileSize = new Vector2(8f, 8f) };
        private TerrainData _data;
        private float[,,] _baseAlpha;
        private int _alphaRes;
        private Transform _clouds;

        /// <summary>M10c: rebuilds the valley for a new land size (a land unlock, or the first city payload).</summary>
        public static void SetLand(int size)
        {
            size = CityGrid.ClampSize(size);
            if (size == LandSize && Instance != null) return;
            LandSize = size;
            if (Instance == null) return;
            var parent = Instance.transform.parent;
            Destroy(Instance.gameObject);
            Instance = null;
            var fresh = Create();
            if (parent != null) fresh.transform.SetParent(parent, false);
            if (PlacementGrid.Instance != null) PlacementGrid.Instance.Refresh();
        }

        public static CityTerrain Create()
        {
            var root = new GameObject("Valley");
            var world = root.AddComponent<CityTerrain>();
            Instance = world;
            world.Build();
            return world;
        }

        /// <summary>The centre of the 6x6 keep plot (M10c).</summary>
        public static Vector3 KeepCenter => CellCenter(CityGrid.CastleX, CityGrid.CastleY, 6, 6);

        public static Vector3 CellCenter(int x, int y, int width, int height)
        {
            return new Vector3((x + width * 0.5f) * Cell, 0f, (y + height * 0.5f) * Cell);
        }

        public float HeightAt(Vector3 world)
        {
            return _terrain != null ? _terrain.SampleHeight(world) + _terrain.transform.position.y : 0f;
        }

        private void Build()
        {
            int res = 257;
            _alphaRes = 512;
            _data = new TerrainData();
            _data.heightmapResolution = res;
            _data.alphamapResolution = _alphaRes;
            _data.baseMapResolution = 512;
            _data.SetDetailResolution(32, 8);
            _data.size = new Vector3(Size, HeightRange, Size);
            // the terrain only carries heights (drawHeightmap is off; GroundMesh paints the flat palette), so its
            // layers are plain untextured ones made here (M10: the old photo terrain textures left the build)
            _data.terrainLayers = new[] { PlainLayer(), PlainLayer(), PlainLayer() };
            var heights = new float[res, res];
            float baseH = BaseDepth / HeightRange;
            var origin = new Vector3(Center.x - Size * 0.5f, -BaseDepth, Center.z - Size * 0.5f);
            for (int zi = 0; zi < res; zi++)
            {
                for (int xi = 0; xi < res; xi++)
                {
                    float wx = origin.x + xi / (float)(res - 1) * Size;
                    float wz = origin.z + zi / (float)(res - 1) * Size;
                    heights[zi, xi] = Mathf.Clamp01(baseH + Elevation(wx, wz) / HeightRange);
                }
            }
            _data.SetHeights(0, 0, heights);

            var go = UnityEngine.Terrain.CreateTerrainGameObject(_data);
            go.name = "Terrain";
            go.transform.SetParent(transform, false);
            go.transform.position = origin;
            int layer = LayerMask.NameToLayer("Terrain");
            if (layer >= 0) go.layer = layer;
            _terrain = go.GetComponent<UnityEngine.Terrain>();
            _terrain.materialTemplate = ArtLibrary.Material("TerrainLit");
            _terrain.heightmapPixelError = 6f;
            _terrain.basemapDistance = 400f;
            _terrain.drawInstanced = false; // t83u: instanced terrain variants can be stripped from a phone build; plain draw is safe
            _terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            PaintBase(origin);
            // t83u/t84u: the ground is drawn by plain meshes (see GroundMesh); the terrain keeps heights and the collider
            _terrain.drawHeightmap = false;
            GroundMesh.Base(transform, _terrain);
            Overlays(_baseAlpha);
            Water(origin);
            Scenery();
        }

        /// <summary>Metres from the land's edge out into the hills (0 or less on the land), as Elevation measures it.</summary>
        public static float Outside(float x, float z)
        {
            float dx = x - Center.x, dz = z - Center.z;
            if (dz < 0f) dz = -Mathf.Max(0f, -dz - SouthBand);
            float edge = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz));
            return Mathf.Max(edge - (Half + 6f), Mathf.Sqrt(dx * dx + dz * dz) - (Half + 16f));
        }

        /// <summary>Height in metres above the city plateau.</summary>
        public static float Elevation(float x, float z)
        {
            float dx = x - Center.x;
            float dz = z - Center.z;
            // t88u: the plateau runs on south of the grid to the south wall, so the river has flat grounds to wind through
            if (dz < 0f) dz = -Mathf.Max(0f, -dz - SouthBand);
            // Square-ish plateau for the grid, then hills.
            float edge = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz));
            float radial = Mathf.Sqrt(dx * dx + dz * dz);
            float plateau = Mathf.Max(edge - (Half + 6f), radial - (Half + 16f));
            float h = 0f;
            if (plateau > 0f)
            {
                // v0.13: a gentler first slope (over 64 m, was 50) so the land's rim reads as a meadow, not a bank
                float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(plateau / 64f));
                float noise = Mathf.PerlinNoise(x * 0.018f + 3.1f, z * 0.018f + 7.7f) * 9f + Mathf.PerlinNoise(x * 0.06f, z * 0.06f) * 2.2f;
                // ridges close the valley in so the camera never looks past the land into the void
                h = rise * noise * 1.5f + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((plateau - 45f) / 60f)) * 20f;
            }
            float river = RiverDistance(x, z);
            if (river < RiverValley)
            {
                float t = 1f - Mathf.Clamp01(river / RiverValley);
                h = Mathf.Lerp(h, -2.6f, Mathf.SmoothStep(0f, 1f, t));
            }
            return h;
        }

        /// <summary>
        /// t88u: the river comes in through a water gate in the west wall, winds through the castle grounds between the
        /// halls and the south wall (under the high street's stone bridge and a timber footbridge) and leaves through the
        /// east wall; beyond the walls it bends south round the hills.
        /// </summary>
        public static float RiverCenterZ(float x)
        {
            float dx = x - Center.x;
            // M10c: inside the walls the river follows the shared tile rule (CityGrid.RiverCenter), so the tiles the sim
            // refuses as water are the tiles drawn as water
            float z = (float)CityGrid.RiverCenter(x / Cell) * Cell;
            float outside = Mathf.Max(0f, Mathf.Abs(dx) - (Half + 10f));
            return z - outside * 0.5f;
        }

        public static float RiverDistance(float x, float z)
        {
            return Mathf.Abs(z - RiverCenterZ(x));
        }

        /// <summary>Ground height for walkers: the terrain, or the bridge deck where the high street crosses the river.</summary>
        public float WalkHeight(Vector3 p)
        {
            float h = HeightAt(p);
            if (Mathf.Abs(p.x - BridgeX) < 2.4f)
            {
                float t = Mathf.Clamp((p.z - RiverCenterZ(BridgeX)) / 9f, -1f, 1f);
                h = Mathf.Max(h, 0.25f + 1.2f * (1f - t * t));
            }
            return h;
        }

        private void PaintBase(Vector3 origin)
        {
            _baseAlpha = new float[_alphaRes, _alphaRes, 3];
            for (int zi = 0; zi < _alphaRes; zi++)
            {
                for (int xi = 0; xi < _alphaRes; xi++)
                {
                    float wx = origin.x + (xi + 0.5f) / _alphaRes * Size;
                    float wz = origin.z + (zi + 0.5f) / _alphaRes * Size;
                    float dirt = 0f;
                    float river = RiverDistance(wx, wz);
                    if (river < 7.5f) dirt = Mathf.Clamp01((7.5f - river) / 3f);
                    // A road from the castle gate to the river ford and on to the region.
                    float roadX = Center.x + Mathf.Sin(wz * 0.05f) * 3f;
                    if (wz < SouthWallZ && Mathf.Abs(wx - roadX) < 2.6f) dirt = Mathf.Max(dirt, 1f - Mathf.Abs(wx - roadX) / 2.2f);
                    float patch = Mathf.PerlinNoise(wx * 0.07f, wz * 0.07f);
                    dirt = Mathf.Max(dirt, Mathf.Clamp01((patch - 0.72f) * 2.5f) * 0.6f);
                    float h = Elevation(wx, wz);
                    // grassy hills with bare rocky crowns only on the high ridges
                    // v0.13: the pale trail texture on a crown right next to the land read as a bare hill over the halls;
                    // crowns now start well out (Outside > 70 m) and fade in over 10 m of height
                    if (h > 16f && Outside(wx, wz) > 70f) dirt = Mathf.Max(dirt, Mathf.Clamp01((h - 16f) / 10f) * Mathf.Clamp01((Mathf.PerlinNoise(wx * 0.045f + 11f, wz * 0.045f) - 0.4f) * 2.5f) * 0.8f);
                    _baseAlpha[zi, xi, 0] = 1f - dirt;
                    _baseAlpha[zi, xi, 1] = dirt;
                    _baseAlpha[zi, xi, 2] = 0f;
                }
            }
            _data.SetAlphamaps(0, 0, _baseAlpha);
        }

        private GameObject _dirt, _cobble;
        private string _paintSig = "";

        /// <summary>Dirt lanes (dirt + cobble weight, so streets sit on a dirt verge) and cobbled streets as meshes.</summary>
        private void Overlays(float[,,] alpha)
        {
            if (_dirt != null) Destroy(_dirt);
            if (_cobble != null) Destroy(_cobble);
            _dirt = GroundMesh.Overlay(transform, "Ground dirt", _terrain, (i, j) => alpha[j, i, 1] + alpha[j, i, 2], _alphaRes, 2, 0.42f, 0.035f, GroundMesh.DirtTile, GroundMesh.Dirt);
            _cobble = GroundMesh.Overlay(transform, "Ground cobble", _terrain, (i, j) => alpha[j, i, 2], _alphaRes, 1, 0.5f, 0.07f, GroundMesh.CobbleTile, GroundMesh.Cobble);
        }

        /// <summary>Paints packed earth under every hall and a cobbled square around the keep.</summary>
        public void PaintCity(IList<RectInt> footprints, RectInt castle)
        {
            if (_data == null) return;
            var alpha = (float[,,])_baseAlpha.Clone();
            var origin = _terrain.transform.position;
            // Cobbled streets: a high street from the south gate to the castle square, a cross street
            // through the square, and a lane from every hall's door to the nearest street.
            int midX = castle.x + castle.width / 2 - 1;
            int midY = castle.y + castle.height / 2 - 1;
            // streets are one cell (3 m) wide with soft edges; lanes to the halls are packed earth
            int south = Mathf.FloorToInt(SouthWallZ / Cell);
            int lo = LandOffset, n = CityGrid.ClampSize(LandSize), hi = lo + n;
            Stamp(alpha, origin, new RectInt(midX, south, 1, castle.y - south), 2, 0.9f, 0.35f);
            Stamp(alpha, origin, new RectInt(lo, midY, n, 1), 2, 0.85f, 0.35f);
            Stamp(alpha, origin, new RectInt(midX, castle.y + castle.height, 1, hi - castle.y - castle.height), 2, 0.8f, 0.35f);
            // a packed-earth ring lane just inside the walls
            Stamp(alpha, origin, new RectInt(lo, lo, n, 1), 1, 0.55f, 0.4f);
            Stamp(alpha, origin, new RectInt(lo, hi - 1, n, 1), 1, 0.55f, 0.4f);
            Stamp(alpha, origin, new RectInt(lo, lo, 1, n), 1, 0.55f, 0.4f);
            Stamp(alpha, origin, new RectInt(hi - 1, lo, 1, n), 1, 0.55f, 0.4f);
            foreach (var f in footprints)
            {
                if (f.Equals(castle)) continue;
                // t92u: a straight cobbled side street from the door, square to the grid, to the street the hall faces
                var door = BuildingVisuals.DoorCell("", f.x, f.y, f.width, f.height);
                float yaw = BuildingVisuals.YawFor("", f.x, f.y, f.width, f.height);
                if (yaw == 90f || yaw == 270f)
                {
                    int x0 = Mathf.Min(door.x, midX), x1 = Mathf.Max(door.x, midX);
                    Stamp(alpha, origin, new RectInt(x0, door.y, x1 - x0 + 1, 1), 2, 0.7f, 0.2f, 0.6f);
                }
                else
                {
                    int y0 = Mathf.Min(door.y, midY), y1 = Mathf.Max(door.y, midY);
                    Stamp(alpha, origin, new RectInt(door.x, y0, 1, y1 - y0 + 1), 2, 0.7f, 0.2f, 0.6f);
                }
            }
            // t88u: packed earth only under the hall itself, not the whole plot, so grass and props show round it
            foreach (var f in footprints) Stamp(alpha, origin, f, 1, 0.7f, 0.4f, 1.1f);
            Stamp(alpha, origin, new RectInt(castle.x, castle.y - 1, castle.width, castle.height + 1), 2, 0.9f, 0.5f);
            _data.SetAlphamaps(0, 0, alpha);
            var sig = castle.ToString() + string.Join(";", System.Linq.Enumerable.Select(footprints, f => f.ToString()));
            if (sig != _paintSig) { _paintSig = sig; Overlays(alpha); }
        }

        private void Stamp(float[,,] alpha, Vector3 origin, RectInt cells, int layer, float strength, float feather, float inset = 0f)
        {
            float x0 = cells.x * Cell - feather + inset, x1 = (cells.x + cells.width) * Cell + feather - inset;
            float z0 = cells.y * Cell - feather + inset, z1 = (cells.y + cells.height) * Cell + feather - inset;
            int i0 = Mathf.Clamp(Mathf.FloorToInt((x0 - origin.x) / Size * _alphaRes), 0, _alphaRes - 1);
            int i1 = Mathf.Clamp(Mathf.CeilToInt((x1 - origin.x) / Size * _alphaRes), 0, _alphaRes - 1);
            int j0 = Mathf.Clamp(Mathf.FloorToInt((z0 - origin.z) / Size * _alphaRes), 0, _alphaRes - 1);
            int j1 = Mathf.Clamp(Mathf.CeilToInt((z1 - origin.z) / Size * _alphaRes), 0, _alphaRes - 1);
            for (int j = j0; j <= j1; j++)
            {
                for (int i = i0; i <= i1; i++)
                {
                    float wx = origin.x + (i + 0.5f) / _alphaRes * Size;
                    float wz = origin.z + (j + 0.5f) / _alphaRes * Size;
                    float dx = Mathf.Max(0f, Mathf.Max(x0 + feather - wx, wx - (x1 - feather)));
                    float dz = Mathf.Max(0f, Mathf.Max(z0 + feather - wz, wz - (z1 - feather)));
                    float w = strength * (1f - Mathf.Clamp01(Mathf.Sqrt(dx * dx + dz * dz) / Mathf.Max(0.01f, feather)));
                    if (w <= 0f) continue;
                    if (RiverDistance(wx, wz) < RiverValley - 1f) continue; // the street crosses on the bridge, not through the water
                    for (int l = 0; l < 3; l++) alpha[j, i, l] *= 1f - w;
                    alpha[j, i, layer] += w;
                }
            }
        }

        private void Water(Vector3 origin)
        {
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "River";
            Destroy(water.GetComponent<Collider>());
            water.transform.SetParent(transform, false);
            // one wide sheet under the whole south of the valley; the ground hides it except in the river's bed
            water.transform.position = new Vector3(Center.x, -1.55f, RiverZ - 24f);
            water.transform.localScale = new Vector3(Size / 10f, 1f, 6.4f);
            var r = water.GetComponent<Renderer>();
            r.sharedMaterial = ArtLibrary.Material("Water");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            water.AddComponent<WaterRipple>().Flow = new Vector2(0.05f, 0.012f);
        }

        private void Scenery()
        {
            var root = new GameObject("Scenery").transform;
            root.SetParent(transform, false);
            var rng = new System.Random(1187);
            string[] groves = { "trees_A_medium", "trees_A_large", "trees_B_medium", "trees_B_large", "trees_A_small", "trees_B_small" };
            string[] singles = { "tree_single_A", "tree_single_B" };
            string[] rocks = { "rock_single_A", "rock_single_B", "rock_single_C", "rock_single_D", "rock_single_E" };
            int placed = 0;
            for (int attempt = 0; attempt < 2600 && placed < 260; attempt++)
            {
                float x = Center.x + (float)(rng.NextDouble() - 0.5) * Size * 0.92f;
                float z = Center.z + (float)(rng.NextDouble() - 0.5) * Size * 0.92f;
                float dx = Mathf.Abs(x - Center.x), dz = Mathf.Abs(z - Center.z);
                if (dx < Half + 9f && dz < Half + 9f) continue;
                if (dx < Half + 9f && z > SouthWallZ - 5f && z < Center.z) continue; // the grounds inside the south wall (see CityDecor)
                if (RiverDistance(x, z) < 10f) continue;
                float roadX = Center.x + Mathf.Sin(z * 0.05f) * 3f;
                if (z < Center.z && Mathf.Abs(x - roadX) < 5f) continue;
                float density = Mathf.PerlinNoise(x * 0.03f + 11f, z * 0.03f + 5f);
                if (density < 0.42f) continue;
                float y = Elevation(x, z);
                bool grove = rng.NextDouble() < 0.6;
                string name = grove ? groves[rng.Next(groves.Length)] : singles[rng.Next(singles.Length)];
                float s = (grove ? 3.3f : 3.6f) * (0.85f + (float)rng.NextDouble() * 0.4f);
                ArtLibrary.Spawn("Nature/" + name, root, new Vector3(x, y - 0.05f, z), s, (float)rng.NextDouble() * 360f);
                placed++;
            }
            // A few trees and rocks just inside the city edge so the plateau is not a bare board.
            for (int i = 0; i < 26; i++)
            {
                float a = i / 26f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.2f;
                float rad = Half + 7f + (float)rng.NextDouble() * 4f;
                float x = Center.x + Mathf.Cos(a) * rad;
                float z = Center.z + Mathf.Sin(a) * rad;
                if (z < Center.z - Half + 4f && Mathf.Abs(x - Center.x) < 6f) continue;
                if (z < Center.z - Half - 4f) continue; // the river grounds are dressed by CityDecor
                ArtLibrary.Spawn("Nature/" + singles[i % 2], root, new Vector3(x, Elevation(x, z), z), 3.2f, i * 37f);
            }
            for (int i = 0; i < 90; i++)
            {
                float x = Center.x + (float)(rng.NextDouble() - 0.5) * Size * 0.9f;
                float z = Center.z + (float)(rng.NextDouble() - 0.5) * Size * 0.9f;
                float out_ = Mathf.Max(Mathf.Abs(x - Center.x), Mathf.Abs(z - Center.z)) - Half;
                double roll = rng.NextDouble(), turn = rng.NextDouble();
                int pick = rng.Next(rocks.Length);
                // v0.13: no boulders on the land's rim (a big pale rock there read as a cliff over the halls); small
                // stones near the edge, the big ones only out on the ridges
                if (out_ < 18f) continue;
                if (z < Center.z && Mathf.Abs(x - (Center.x + Mathf.Sin(z * 0.05f) * 3f)) < 7f) continue;
                float rockScale = Mathf.Lerp(1.6f, 4f + (float)roll * 4f, Mathf.Clamp01((out_ - 18f) / 50f));
                ArtLibrary.Spawn("Nature/" + rocks[pick], root, new Vector3(x, Elevation(x, z) - 0.05f, z), rockScale, (float)turn * 360f);
            }
            // Reeds and lilies along the river.
            for (int i = 0; i < 40; i++)
            {
                float x = Center.x - 90f + i * 4.6f + (float)rng.NextDouble() * 2f;
                float riverZ = RiverCenterZ(x);
                if (Mathf.Abs(x - BridgeX) < 6f) continue;
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                float z = riverZ + side * (4.6f + (float)rng.NextDouble() * 1.2f);
                ArtLibrary.Spawn("Nature/" + (i % 3 == 0 ? "waterplant_B" : "waterplant_C"), root, new Vector3(x, Elevation(x, z) + 0.02f, z), 6f, i * 53f);
                if (i % 4 == 0) ArtLibrary.Spawn("Nature/waterlily_B", root, new Vector3(x + 1.5f, -1.5f, riverZ + side * 2.2f), 7f, i * 11f);
            }
            // t83u: the stacked-hex KayKit mountains that used to ring the valley are gone. Their grass tops sample the
            // kit atlas's lime swatch (#D3D945), which read as flat bright yellow on a phone; the valley is now framed
            // by the terrain itself rising into grass-and-rock ridges (Poly Haven CC0 terrain layers).
            // t88u: the high street's stone arch bridge, a timber footbridge downstream and a jetty with a rowing boat
            ArtLibrary.Spawn("Estate/Estate_Bridge", root, new Vector3(BridgeX, 0f, RiverCenterZ(BridgeX)), 1f, 0f, null);
            float fx = Center.x + 23f;
            ArtLibrary.Spawn("Estate/Estate_FootBridge", root, new Vector3(fx, 0f, RiverCenterZ(fx)), 1f, 8f, null);
            float jx = Center.x - 19f;
            var jetty = ArtLibrary.Spawn("Estate/Estate_Jetty", root, new Vector3(jx, 0f, RiverCenterZ(jx) + 4.8f), 1f, 0f, null);
            Spinner.Attach(jetty);


            _clouds = new GameObject("Clouds").transform;
            _clouds.SetParent(transform, false);
            // v0.13: clouds ride a ring over the hills, never over the land: from the zoomed-out view of a big city
            // a low cloud drifting across the plots read as a pale hill on the land's edge
            for (int i = 0; i < 9; i++)
            {
                float ang = i / 9f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.5f;
                float rad = Half + 70f + (float)rng.NextDouble() * Mathf.Max(10f, Size * 0.5f - Half - 70f);
                var c = ArtLibrary.Spawn("Nature/" + (i % 2 == 0 ? "cloud_big" : "cloud_small"), _clouds, CloudSpot(ang, rad, 46f + (float)rng.NextDouble() * 10f), 7f + (float)rng.NextDouble() * 4f, (float)rng.NextDouble() * 360f);
                foreach (var rr in c.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static Vector3 CloudSpot(float angle, float radius, float y) => new Vector3(Center.x + Mathf.Cos(angle) * radius, y, Center.z + Mathf.Sin(angle) * radius);

        private void Update()
        {
            if (_clouds == null) return;
            var cam = Camera.main;
            for (int i = 0; i < _clouds.childCount; i++)
            {
                var c = _clouds.GetChild(i);
                var p = c.localPosition;
                // a slow orbit round the valley
                float ang = Mathf.Atan2(p.z - Center.z, p.x - Center.x) + Time.deltaTime * (0.004f + i * 0.0004f);
                float rad = new Vector2(p.x - Center.x, p.z - Center.z).magnitude;
                c.localPosition = CloudSpot(ang, rad, p.y);
                // never a cloud right in front of the lens
                if (cam != null)
                {
                    bool near = (cam.transform.position - c.position).sqrMagnitude < 60f * 60f;
                    if (c.gameObject.activeSelf == near) c.gameObject.SetActive(!near);
                }
            }
        }
    }

    /// <summary>
    /// Slowly pulses the water's smoothness and tint; with a Flow set (the city river, t88u) it also lays a tileable ripple
    /// texture, made here at start-up, over the water and scrolls it downstream so the river visibly runs.
    /// </summary>
    public sealed class WaterRipple : MonoBehaviour
    {
        public Vector2 Flow;
        public Vector2 Tiling = new Vector2(30f, 8f);
        private Material _m;
        private Color _base;
        private Vector2 _offset;
        private static Texture2D _ripples;

        private void Start()
        {
            var r = GetComponent<Renderer>();
            _m = r.material;
            _base = _m.GetColor("_BaseColor");
            if (Flow != Vector2.zero)
            {
                _m.SetTexture("_BaseMap", Ripples());
                _m.SetTextureScale("_BaseMap", Tiling);
            }
        }

        private void Update()
        {
            if (_m == null) return;
            float t = Mathf.Sin(Time.time * 0.8f) * 0.5f + 0.5f;
            _m.SetFloat("_Smoothness", Mathf.Lerp(0.86f, 0.95f, t));
            _m.SetColor("_BaseColor", Color.Lerp(_base, _base * 1.08f, t));
            if (Flow != Vector2.zero)
            {
                _offset += Flow * Time.deltaTime;
                _offset.x = Mathf.Repeat(_offset.x, 1f); _offset.y = Mathf.Repeat(_offset.y + Mathf.Sin(Time.time * 0.5f) * 0.0004f, 1f);
                _m.SetTextureOffset("_BaseMap", _offset);
            }
        }

        /// <summary>A 128x128 tileable ripple sheet: soft light streaks along the flow with a few bright glints.</summary>
        public static Texture2D Ripples()
        {
            if (_ripples != null) return _ripples;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "RiverRipples" };
            var px = new Color32[n * n];
            float tau = Mathf.PI * 2f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, v = y / (float)n;
                    float w = Mathf.Sin(tau * (1f * u + 3f * v)) * 0.5f + Mathf.Sin(tau * (2f * u - 5f * v) + 1.3f) * 0.35f
                              + Mathf.Sin(tau * (3f * u + 7f * v) + 2.1f) * 0.22f + Mathf.Sin(tau * (5f * u - 2f * v) + 0.4f) * 0.18f;
                    float k = 0.84f + w * 0.1f;
                    float glint = Mathf.Sin(tau * (4f * u + 11f * v) + 0.7f) * Mathf.Sin(tau * (6f * u - 9f * v) + 2.3f);
                    if (glint > 0.8f) k += (glint - 0.8f) * 1.2f;
                    byte c = (byte)Mathf.Clamp(Mathf.RoundToInt(k * 255f), 0, 255);
                    px[y * n + x] = new Color32(c, c, (byte)Mathf.Clamp(c + 6, 0, 255), 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            _ripples = tex;
            return tex;
        }
    }

    /// <summary>
    /// Invisible click surface over the unlocked land (M10c: the centred square of the 128-tile frame, 4 m tiles). The grid
    /// lines show only while a plot is being chosen, with the placement overlay: a green (free) or red (blocked) footprint
    /// with four corner arrows, like spec/ref_placement.png; the X / check buttons are on the HUD (CityHud.ShowPlacement).
    /// </summary>
    public sealed class PlacementGrid : MonoBehaviour
    {
        public static PlacementGrid Instance { get; private set; }
        private MeshRenderer _lines;
        private MeshFilter _lineMesh;
        private BoxCollider _collider;
        private Transform _marker;
        private Renderer _markerRenderer;
        private Transform _overlay;
        private Renderer[] _overlayParts;
        private static Material _green, _red, _greenEdge, _redEdge;

        public static PlacementGrid Create()
        {
            var root = new GameObject("Placement Grid");
            var grid = root.AddComponent<PlacementGrid>();
            Instance = grid;
            grid._lineMesh = root.AddComponent<MeshFilter>();
            grid._lines = root.AddComponent<MeshRenderer>();
            grid._lines.sharedMaterial = ArtLibrary.Material("PlotGold");
            grid._lines.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            grid._lines.enabled = false;
            grid._collider = root.AddComponent<BoxCollider>();
            grid.Refresh();

            var marker = GameObject.CreatePrimitive(PrimitiveType.Quad);
            marker.name = "Plot marker";
            Destroy(marker.GetComponent<Collider>());
            marker.transform.SetParent(root.transform, false);
            marker.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            grid._marker = marker.transform;
            grid._markerRenderer = marker.GetComponent<Renderer>();
            grid._markerRenderer.sharedMaterial = ArtLibrary.Material("PlotGold");
            grid._markerRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            marker.SetActive(false);
            grid.BuildOverlay();
            return grid;
        }

        /// <summary>Lines and the click surface over the current land.</summary>
        public void Refresh()
        {
            var mesh = new Mesh { name = "Placement Grid" };
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float y = 0.06f, thin = 0.04f;
            float c = CityTerrain.Cell, lo = CityTerrain.LandMin, hi = CityTerrain.LandMax;
            int n = CityGrid.ClampSize(CityTerrain.LandSize);
            for (int i = 0; i <= n; i++)
            {
                AddLine(vertices, triangles, new Vector3(lo, y, lo + i * c), new Vector3(hi, y, lo + i * c), thin);
                AddLine(vertices, triangles, new Vector3(lo + i * c, y, lo), new Vector3(lo + i * c, y, hi), thin);
            }
            mesh.indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _lineMesh.sharedMesh = mesh;
            _collider.center = new Vector3((lo + hi) * 0.5f, 0f, (lo + hi) * 0.5f);
            _collider.size = new Vector3(hi - lo, 0.2f, hi - lo);
        }

        private static Material Tint(Color c)
        {
            var m = new Material(ArtLibrary.Material("PlotGold")) { name = "Placement " + c };
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            return m;
        }

        /// <summary>The footprint fill, its rim and four outward corner arrows (unit size; scaled to the footprint).</summary>
        private void BuildOverlay()
        {
            if (_green == null)
            {
                _green = Tint(new Color(0.35f, 1f, 0.3f, 0.42f)); _greenEdge = Tint(new Color(0.55f, 1f, 0.45f, 0.85f));
                _red = Tint(new Color(1f, 0.25f, 0.2f, 0.42f)); _redEdge = Tint(new Color(1f, 0.45f, 0.4f, 0.85f));
            }
            _overlay = new GameObject("Placement overlay").transform;
            _overlay.SetParent(transform, false);
            var parts = new List<Renderer>();
            var fill = new GameObject("Fill");
            fill.transform.SetParent(_overlay, false);
            fill.AddComponent<MeshFilter>().sharedMesh = Quad(new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) });
            parts.Add(fill.AddComponent<MeshRenderer>());
            var rim = new GameObject("Rim");
            rim.transform.SetParent(_overlay, false);
            var rv = new List<Vector3>(); var rt = new List<int>();
            var corners = new[] { new Vector3(-0.5f, 0.01f, -0.5f), new Vector3(-0.5f, 0.01f, 0.5f), new Vector3(0.5f, 0.01f, 0.5f), new Vector3(0.5f, 0.01f, -0.5f) };
            for (int i = 0; i < 4; i++) AddLine(rv, rt, corners[i], corners[(i + 1) % 4], 0.02f);
            var rimMesh = new Mesh { name = "Rim" }; rimMesh.SetVertices(rv); rimMesh.SetTriangles(rt, 0); rimMesh.RecalculateNormals();
            rim.AddComponent<MeshFilter>().sharedMesh = rimMesh;
            parts.Add(rim.AddComponent<MeshRenderer>());
            for (int i = 0; i < 4; i++)
            {
                // an arrow head just outside each corner, pointing away from the footprint (it can be dragged that way)
                var arrow = new GameObject("Arrow " + i);
                arrow.transform.SetParent(_overlay, false);
                var dir = new Vector3(corners[i].x, 0f, corners[i].z).normalized;
                var side = Vector3.Cross(dir, Vector3.up);
                var tip = dir * 0.95f; var b = dir * 0.72f;
                arrow.AddComponent<MeshFilter>().sharedMesh = Quad(new[] { b - side * 0.16f, tip, tip, b + side * 0.16f }, 0.02f);
                parts.Add(arrow.AddComponent<MeshRenderer>());
            }
            foreach (var r in parts) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _overlayParts = parts.ToArray();
            _overlay.gameObject.SetActive(false);
        }

        private static Mesh Quad(Vector3[] v, float lift = 0f)
        {
            var m = new Mesh { name = "Overlay quad" };
            var lifted = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) lifted[i] = v[i] + Vector3.up * lift;
            m.vertices = lifted;
            m.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        public void ShowPlot(int x, int y, int w, int h, bool ok)
        {
            _lines.enabled = true;
            _marker.gameObject.SetActive(true);
            _marker.localPosition = new Vector3((x + w * 0.5f) * CityTerrain.Cell, 0.08f, (y + h * 0.5f) * CityTerrain.Cell);
            _marker.localScale = new Vector3(w * CityTerrain.Cell * 0.96f, h * CityTerrain.Cell * 0.96f, 1f);
            _markerRenderer.sharedMaterial = ArtLibrary.Material(ok ? "PlotGold" : "PlotRed");
        }

        /// <summary>The placement overlay over a footprint (exactly its logical tiles): green when it may stand there, red when not.</summary>
        public void ShowPlacement(int x, int y, int w, int h, bool ok)
        {
            _lines.enabled = true;
            _marker.gameObject.SetActive(false);
            _overlay.gameObject.SetActive(true);
            float c = CityTerrain.Cell;
            float ground = CityTerrain.Instance != null ? CityTerrain.Instance.HeightAt(CityTerrain.CellCenter(x, y, w, h)) : 0f;
            _overlay.localPosition = new Vector3((x + w * 0.5f) * c, Mathf.Max(0.1f, ground + 0.1f), (y + h * 0.5f) * c);
            _overlay.localScale = new Vector3(w * c, 1f, h * c);
            for (int i = 0; i < _overlayParts.Length; i++) _overlayParts[i].sharedMaterial = i == 0 ? (ok ? _green : _red) : (ok ? _greenEdge : _redEdge);
        }

        /// <summary>World position of the overlay's near (south) edge, for the HUD buttons.</summary>
        public Vector3 OverlayAnchor => _overlay != null ? _overlay.position - new Vector3(0f, 0f, _overlay.localScale.z * 0.5f + 1f) : Vector3.zero;

        public bool OverlayVisible => _overlay != null && _overlay.gameObject.activeSelf;

        public void Hide()
        {
            if (_lines != null) _lines.enabled = false;
            if (_marker != null) _marker.gameObject.SetActive(false);
            if (_overlay != null) _overlay.gameObject.SetActive(false);
        }

        public bool TryCell(Vector3 world, out int x, out int y)
        {
            x = Mathf.FloorToInt(world.x / CityTerrain.Cell);
            y = Mathf.FloorToInt(world.z / CityTerrain.Cell);
            int lo = CityTerrain.LandOffset, hi = lo + CityGrid.ClampSize(CityTerrain.LandSize);
            return x >= lo && y >= lo && x < hi && y < hi;
        }

        private static void AddLine(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, float width)
        {
            var side = Vector3.Cross((b - a).normalized, Vector3.up) * width;
            int i = vertices.Count;
            vertices.Add(a - side);
            vertices.Add(a + side);
            vertices.Add(b + side);
            vertices.Add(b - side);
            triangles.Add(i);
            triangles.Add(i + 1);
            triangles.Add(i + 2);
            triangles.Add(i);
            triangles.Add(i + 2);
            triangles.Add(i + 3);
        }
    }

    public sealed class BuildingView : MonoBehaviour
    {
        public string InstanceId;
        public string Kind;
        public int Level;
        public int Stage;
        public int CellX;
        public int CellY;
        public int Rotation;
    }
}
