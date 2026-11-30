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
        public const float Cell = 3f;
        /// <summary>Half the width of the building grid in metres.</summary>
        public static float Half => CityGrid.Size * Cell * 0.5f;
        public static float RiverZ => Center.z - (Half + 20f);
        public const float Size = 260f;
        public const float BaseDepth = 3f;
        public const float HeightRange = 34f;
        public static readonly Vector3 Center = new Vector3(CityGrid.Size * Cell * 0.5f, 0f, CityGrid.Size * Cell * 0.5f);
        public static CityTerrain Instance { get; private set; }

        private UnityEngine.Terrain _terrain;
        private TerrainData _data;
        private float[,,] _baseAlpha;
        private int _alphaRes;
        private Transform _clouds;

        public static CityTerrain Create()
        {
            var root = new GameObject("Valley");
            var world = root.AddComponent<CityTerrain>();
            Instance = world;
            world.Build();
            return world;
        }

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
            _data.terrainLayers = new[]
            {
                Resources.Load<TerrainLayer>("Art/Terrain/Grass"),
                Resources.Load<TerrainLayer>("Art/Terrain/Dirt"),
                Resources.Load<TerrainLayer>("Art/Terrain/Cobble")
            };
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

        /// <summary>Height in metres above the city plateau.</summary>
        public static float Elevation(float x, float z)
        {
            float dx = x - Center.x;
            float dz = z - Center.z;
            // Square-ish plateau for the grid, then hills.
            float edge = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz));
            float radial = Mathf.Sqrt(dx * dx + dz * dz);
            float plateau = Mathf.Max(edge - (Half + 6f), radial - (Half + 16f));
            float h = 0f;
            if (plateau > 0f)
            {
                float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(plateau / 50f));
                float noise = Mathf.PerlinNoise(x * 0.018f + 3.1f, z * 0.018f + 7.7f) * 9f + Mathf.PerlinNoise(x * 0.06f, z * 0.06f) * 2.2f;
                // ridges close the valley in so the camera never looks past the land into the void
                h = rise * noise * 1.5f + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((plateau - 35f) / 60f)) * 20f;
            }
            float river = RiverDistance(x, z);
            if (river < 9f)
            {
                float t = 1f - Mathf.Clamp01(river / 9f);
                h = Mathf.Lerp(h, -2.6f, Mathf.SmoothStep(0f, 1f, t));
            }
            return h;
        }

        /// <summary>The river runs south of the walls from west to east, curving around the city.</summary>
        public static float RiverDistance(float x, float z)
        {
            float riverZ =  RiverZ + Mathf.Sin((x - Center.x) * 0.028f) * 7f + Mathf.Max(0f, Mathf.Abs(x - Center.x) - 60f) * 0.45f;
            return Mathf.Abs(z - riverZ);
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
                    if (wz < -CityRampart.Margin && Mathf.Abs(wx - roadX) < 2.6f) dirt = Mathf.Max(dirt, 1f - Mathf.Abs(wx - roadX) / 2.2f);
                    float patch = Mathf.PerlinNoise(wx * 0.07f, wz * 0.07f);
                    dirt = Mathf.Max(dirt, Mathf.Clamp01((patch - 0.72f) * 2.5f) * 0.6f);
                    float h = Elevation(wx, wz);
                    // grassy hills with bare rocky crowns only on the high ridges
                    if (h > 15f) dirt = Mathf.Max(dirt, Mathf.Clamp01((h - 15f) / 5f) * Mathf.Clamp01((Mathf.PerlinNoise(wx * 0.045f + 11f, wz * 0.045f) - 0.35f) * 3f));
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
            Stamp(alpha, origin, new RectInt(midX, -1, 1, castle.y + 1), 2, 0.9f, 0.35f);
            Stamp(alpha, origin, new RectInt(0, midY, CityGrid.Size, 1), 2, 0.85f, 0.35f);
            Stamp(alpha, origin, new RectInt(midX, castle.y + castle.height, 1, CityGrid.Size - castle.y - castle.height), 2, 0.8f, 0.35f);
            // a packed-earth ring lane just inside the walls
            Stamp(alpha, origin, new RectInt(0, 0, CityGrid.Size, 1), 1, 0.55f, 0.4f);
            Stamp(alpha, origin, new RectInt(0, CityGrid.Size - 1, CityGrid.Size, 1), 1, 0.55f, 0.4f);
            Stamp(alpha, origin, new RectInt(0, 0, 1, CityGrid.Size), 1, 0.55f, 0.4f);
            Stamp(alpha, origin, new RectInt(CityGrid.Size - 1, 0, 1, CityGrid.Size), 1, 0.55f, 0.4f);
            foreach (var f in footprints)
            {
                if (f.Equals(castle)) continue;
                int doorX = f.x + f.width / 2;
                int doorY = f.y - 1; // halls face south
                int targetY = doorY < midY ? midY : midY + 1;
                int y0 = Mathf.Min(doorY, targetY), y1 = Mathf.Max(doorY, targetY);
                Stamp(alpha, origin, new RectInt(doorX, y0, 1, y1 - y0 + 1), 1, 0.6f, 0.25f);
            }
            foreach (var f in footprints) Stamp(alpha, origin, f, 1, 0.75f, 0.4f);
            Stamp(alpha, origin, new RectInt(castle.x, castle.y - 1, castle.width, castle.height + 1), 2, 0.9f, 0.5f);
            _data.SetAlphamaps(0, 0, alpha);
            var sig = castle.ToString() + string.Join(";", System.Linq.Enumerable.Select(footprints, f => f.ToString()));
            if (sig != _paintSig) { _paintSig = sig; Overlays(alpha); }
        }

        private void Stamp(float[,,] alpha, Vector3 origin, RectInt cells, int layer, float strength, float feather)
        {
            float x0 = cells.x * Cell - feather, x1 = (cells.x + cells.width) * Cell + feather;
            float z0 = cells.y * Cell - feather, z1 = (cells.y + cells.height) * Cell + feather;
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
            water.transform.position = new Vector3(Center.x, -1.55f,  RiverZ);
            water.transform.localScale = new Vector3(Size / 10f, 1f, 3.6f);
            var r = water.GetComponent<Renderer>();
            r.sharedMaterial = ArtLibrary.Material("Water");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            water.AddComponent<WaterRipple>();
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
                ArtLibrary.Spawn("Nature/" + singles[i % 2], root, new Vector3(x, Elevation(x, z), z), 3.2f, i * 37f);
            }
            for (int i = 0; i < 90; i++)
            {
                float x = Center.x + (float)(rng.NextDouble() - 0.5) * Size * 0.9f;
                float z = Center.z + (float)(rng.NextDouble() - 0.5) * Size * 0.9f;
                if (Mathf.Abs(x - Center.x) < Half + 6f && Mathf.Abs(z - Center.z) < Half + 6f) continue;
                if (z < Center.z && Mathf.Abs(x - (Center.x + Mathf.Sin(z * 0.05f) * 3f)) < 7f) continue;
                ArtLibrary.Spawn("Nature/" + rocks[rng.Next(rocks.Length)], root, new Vector3(x, Elevation(x, z) - 0.05f, z), 4f + (float)rng.NextDouble() * 4f, (float)rng.NextDouble() * 360f);
            }
            // Reeds and lilies along the river.
            for (int i = 0; i < 40; i++)
            {
                float x = Center.x - 90f + i * 4.6f + (float)rng.NextDouble() * 2f;
                float riverZ =  RiverZ + Mathf.Sin((x - Center.x) * 0.028f) * 7f + Mathf.Max(0f, Mathf.Abs(x - Center.x) - 60f) * 0.45f;
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                float z = riverZ + side * (5.5f + (float)rng.NextDouble() * 1.5f);
                ArtLibrary.Spawn("Nature/" + (i % 3 == 0 ? "waterplant_B" : "waterplant_C"), root, new Vector3(x, Elevation(x, z) + 0.02f, z), 6f, i * 53f);
                if (i % 4 == 0) ArtLibrary.Spawn("Nature/waterlily_B", root, new Vector3(x + 1.5f, -1.5f, riverZ + side * 2.8f), 7f, i * 11f);
            }
            // t83u: the stacked-hex KayKit mountains that used to ring the valley are gone. Their grass tops sample the
            // kit atlas's lime swatch (#D3D945), which read as flat bright yellow on a phone; the valley is now framed
            // by the terrain itself rising into grass-and-rock ridges (Poly Haven CC0 terrain layers).
            // A ford bridge where the road meets the river.
            float bx = Center.x + Mathf.Sin(( RiverZ) * 0.05f) * 3f;
            ArtLibrary.Spawn("Neutral/building_bridge_A", root, new Vector3(bx, -0.15f,  RiverZ + Mathf.Sin((bx - Center.x) * 0.028f) * 7f), 5.2f, 0f);


            _clouds = new GameObject("Clouds").transform;
            _clouds.SetParent(transform, false);
            for (int i = 0; i < 9; i++)
            {
                float x = Center.x + (float)(rng.NextDouble() - 0.5) * 220f;
                float z = Center.z + (float)(rng.NextDouble() - 0.5) * 220f;
                var c = ArtLibrary.Spawn("Nature/" + (i % 2 == 0 ? "cloud_big" : "cloud_small"), _clouds, new Vector3(x, 46f + (float)rng.NextDouble() * 10f, z), 7f + (float)rng.NextDouble() * 4f, (float)rng.NextDouble() * 360f);
                foreach (var rr in c.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void Update()
        {
            if (_clouds == null) return;
            for (int i = 0; i < _clouds.childCount; i++)
            {
                var c = _clouds.GetChild(i);
                var p = c.localPosition;
                p.x += Time.deltaTime * (0.6f + i * 0.05f);
                if (p.x > Center.x + 130f) p.x = Center.x - 130f;
                c.localPosition = p;
            }
        }
    }

    /// <summary>Slowly scrolls the water's smoothness and tint so the river reads as moving water.</summary>
    public sealed class WaterRipple : MonoBehaviour
    {
        private Material _m;
        private Color _base;

        private void Start()
        {
            var r = GetComponent<Renderer>();
            _m = r.material;
            _base = _m.GetColor("_BaseColor");
        }

        private void Update()
        {
            if (_m == null) return;
            float t = Mathf.Sin(Time.time * 0.8f) * 0.5f + 0.5f;
            _m.SetFloat("_Smoothness", Mathf.Lerp(0.86f, 0.95f, t));
            _m.SetColor("_BaseColor", Color.Lerp(_base, _base * 1.08f, t));
        }
    }

    /// <summary>
    /// Invisible click surface over the 24x24 building grid. The grid lines only show while the player
    /// is choosing a plot, together with a gold footprint marker.
    /// </summary>
    public sealed class PlacementGrid : MonoBehaviour
    {
        public static PlacementGrid Instance { get; private set; }
        private MeshRenderer _lines;
        private Transform _marker;
        private Renderer _markerRenderer;

        public static PlacementGrid Create()
        {
            var root = new GameObject("Placement Grid");
            var grid = root.AddComponent<PlacementGrid>();
            Instance = grid;
            var mesh = new Mesh { name = "Placement Grid" };
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float y = 0.06f;
            float thin = 0.035f;
            for (int i = 0; i <= CityGrid.Size; i++)
            {
                AddLine(vertices, triangles, new Vector3(0f, y, i * CityTerrain.Cell), new Vector3(CityGrid.Size * CityTerrain.Cell, y, i * CityTerrain.Cell), thin);
                AddLine(vertices, triangles, new Vector3(i * CityTerrain.Cell, y, 0f), new Vector3(i * CityTerrain.Cell, y, CityGrid.Size * CityTerrain.Cell), thin);
            }
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            grid._lines = root.AddComponent<MeshRenderer>();
            grid._lines.sharedMaterial = ArtLibrary.Material("PlotGold");
            grid._lines.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            grid._lines.enabled = false;
            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(CityGrid.Size * CityTerrain.Cell * 0.5f, 0f, CityGrid.Size * CityTerrain.Cell * 0.5f);
            collider.size = new Vector3(CityGrid.Size * CityTerrain.Cell, 0.2f, CityGrid.Size * CityTerrain.Cell);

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
            return grid;
        }

        public void ShowPlot(int x, int y, int w, int h, bool ok)
        {
            _lines.enabled = true;
            _marker.gameObject.SetActive(true);
            _marker.localPosition = new Vector3((x + w * 0.5f) * CityTerrain.Cell, 0.08f, (y + h * 0.5f) * CityTerrain.Cell);
            _marker.localScale = new Vector3(w * CityTerrain.Cell * 0.96f, h * CityTerrain.Cell * 0.96f, 1f);
            _markerRenderer.sharedMaterial = ArtLibrary.Material(ok ? "PlotGold" : "PlotRed");
        }

        public void Hide()
        {
            if (_lines != null) _lines.enabled = false;
            if (_marker != null) _marker.gameObject.SetActive(false);
        }

        public bool TryCell(Vector3 world, out int x, out int y)
        {
            x = Mathf.FloorToInt(world.x / CityTerrain.Cell);
            y = Mathf.FloorToInt(world.z / CityTerrain.Cell);
            return x >= 0 && y >= 0 && x < CityGrid.Size && y < CityGrid.Size;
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
    }
}
