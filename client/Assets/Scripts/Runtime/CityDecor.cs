using System.Collections.Generic;
using CastleWars.Simulation;
using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// t88u: dresses the open ground of the city so it is not bare grass between earth lanes. On every layout change it
    /// lays Blender-built props (tools/build_estate.py, CC0 textures) on the cells no hall stands on: lamp posts along the
    /// cobbled streets, timber fences along the lanes, flower beds, bushes and trees in the gardens, crates and sacks by the
    /// halls, benches round the castle square, and willows, reeds and benches along the river grounds south of the halls.
    /// Purely visual: it never blocks a plot, and a hall placed on a dressed cell clears it at the next rebuild.
    /// </summary>
    public sealed class CityDecor : MonoBehaviour
    {
        private const int MaxProps = 240;
        private int _count;

        public static CityDecor Build(Transform parent, IList<RectInt> footprints, RectInt castle)
        {
            var go = new GameObject("City decor");
            go.transform.SetParent(parent, false);
            var d = go.AddComponent<CityDecor>();
            d.Dress(footprints, castle);
            return d;
        }

        private void Dress(IList<RectInt> footprints, RectInt castle)
        {
            // M10c: arrays span the 128-tile frame; only the unlocked land [lo, hi) is dressed
            int n = CityGrid.Frame;
            int lo = CityTerrain.LandOffset, hi = lo + CityGrid.ClampSize(CityTerrain.LandSize);
            // a bigger estate keeps the same number of props, spread thinner (phone budget)
            float density = Mathf.Min(1f, 1024f / ((hi - lo) * (hi - lo)));
            float cell = CityTerrain.Cell;
            var used = new bool[n, n];
            var lane = new bool[n, n];
            foreach (var f in footprints) Mark(used, f, 0);
            Mark(used, castle, 0);
            int midX = castle.x + castle.width / 2 - 1;
            int midY = castle.y + castle.height / 2 - 1;
            for (int i = lo; i < hi; i++)
            {
                lane[midX, i] = true; lane[i, midY] = true;
                lane[i, lo] = true; lane[i, hi - 1] = true; lane[lo, i] = true; lane[hi - 1, i] = true;
            }
            foreach (var f in footprints)
            {
                if (f.Equals(castle)) continue;
                var door = BuildingVisuals.DoorCell("", f.x, f.y, f.width, f.height);
                float yaw = BuildingVisuals.YawFor("", f.x, f.y, f.width, f.height);
                bool across = yaw == 90f || yaw == 270f;
                int from = across ? door.x : door.y, to = across ? midX : midY;
                for (int k = Mathf.Min(from, to); k <= Mathf.Max(from, to); k++)
                {
                    int lx = across ? k : door.x, ly = across ? door.y : k;
                    if (lx >= 0 && lx < n && ly >= 0 && ly < n) lane[lx, ly] = true;
                }
            }
            // the castle square (cobbles in front of the keep) stays clear
            for (int x = castle.x - 1; x <= castle.x + castle.width; x++)
                for (int y = castle.y - 2; y <= castle.y + castle.height; y++)
                    if (x >= 0 && x < n && y >= 0 && y < n) used[x, y] = true;

            // lamp posts every few cells along both cobbled streets, alternating sides
            for (int i = lo + 1; i < hi - 1; i += 3)
            {
                if (i < castle.y - 2 || i > castle.y + castle.height)
                {
                    float side = (i / 3) % 2 == 0 ? -1f : 1f;
                    Spawn("Estate/Estate_LampPost", new Vector3((midX + 0.5f) * cell + side * (cell * 0.5f + 0.35f), 0f, (i + 0.5f) * cell), side > 0 ? 180f : 0f);
                }
                if (i < castle.x - 1 || i > castle.x + castle.width)
                {
                    float side = (i / 3) % 2 == 0 ? -1f : 1f;
                    Spawn("Estate/Estate_LampPost", new Vector3((i + 0.5f) * cell, 0f, (midY + 0.5f) * cell + side * (cell * 0.5f + 0.35f)), side > 0 ? 90f : 270f);
                }
            }
            // benches and flower beds framing the castle square
            Spawn("Estate/Estate_Bench", new Vector3((castle.x - 1.5f) * cell, 0f, (castle.y - 1.2f) * cell), 30f);
            Spawn("Estate/Estate_Bench", new Vector3((castle.x + castle.width + 0.5f) * cell, 0f, (castle.y - 1.2f) * cell), -30f);
            Spawn("Estate/Estate_FlowerBed", new Vector3((castle.x - 1.5f) * cell, 0f, (castle.y + 0.5f) * cell), 90f);
            Spawn("Estate/Estate_FlowerBed2", new Vector3((castle.x + castle.width + 0.5f) * cell, 0f, (castle.y + 0.5f) * cell), 90f);

            // every free cell: by a hall, goods; along a lane, a fence; elsewhere gardens, bushes and trees, some left as lawn
            for (int x = lo; x < hi; x++)
            {
                for (int y = lo; y < hi; y++)
                {
                    if (used[x, y] || lane[x, y]) continue;
                    int h = Hash(x * 131 + y * 7919);
                    if (density < 1f && (h >> 3) % 1000 >= density * 1000f) continue;
                    var c = new Vector3((x + 0.5f) * cell, 0f, (y + 0.5f) * cell);
                    var jitter = new Vector3(((h >> 4) % 100 - 50) * 0.01f, 0f, ((h >> 11) % 100 - 50) * 0.01f);
                    bool byHall = Near(used, x, y);
                    bool westLane = x > 0 && lane[x - 1, y], eastLane = x < n - 1 && lane[x + 1, y];
                    bool southLane = y > 0 && lane[x, y - 1], northLane = y < n - 1 && lane[x, y + 1];
                    int roll = h % 100;
                    if (byHall && roll < 22) { Spawn(roll % 2 == 0 ? "Estate/Estate_Goods" : "Estate/Estate_Goods2", c + jitter * 0.6f, (h >> 7) % 360); continue; }
                    if ((westLane || eastLane) && roll < 55)
                    {
                        Spawn("Estate/Estate_Fence", c + new Vector3(westLane ? -cell * 0.5f + 0.15f : cell * 0.5f - 0.15f, 0f, 0f), 90f);
                        if (roll < 18) Spawn(roll % 2 == 0 ? "Estate/Estate_FlowerBed" : "Estate/Estate_FlowerBed2", c + new Vector3(westLane ? 0.4f : -0.4f, 0f, 0f), 90f);
                        continue;
                    }
                    if ((southLane || northLane) && roll < 45)
                    {
                        Spawn("Estate/Estate_Fence", c + new Vector3(0f, 0f, southLane ? -cell * 0.5f + 0.15f : cell * 0.5f - 0.15f), 0f);
                        if (roll < 12) Spawn("Estate/Estate_Bush", c + jitter, (h >> 9) % 360);
                        continue;
                    }
                    if (roll < 30) Tree(c + jitter, h);
                    else if (roll < 44) Spawn(roll % 2 == 0 ? "Estate/Estate_Bush" : "Estate/Estate_Bush2", c + jitter, (h >> 9) % 360);
                    else if (roll < 54) Spawn(roll % 2 == 0 ? "Estate/Estate_FlowerBed" : "Estate/Estate_FlowerBed2", c + jitter * 0.5f, ((h >> 9) % 4) * 90f);
                    else if (roll < 58) Spawn("Estate/Estate_Bench", c + jitter * 0.5f, ((h >> 9) % 4) * 90f);
                }
            }
            RiverGrounds();
        }

        /// <summary>Willows and bushes along both banks, benches and lamps by the water, keeping the bridges and road clear.</summary>
        private void RiverGrounds()
        {
            float min = CityTerrain.LandMin - CityRampart.Margin + 2f, max = CityTerrain.LandMax + CityRampart.Margin - 2f;
            int k = 0;
            for (float x = min; x < max; x += 3.4f, k++)
            {
                if (Mathf.Abs(x - CityTerrain.BridgeX) < 5f || Mathf.Abs(x - (CityTerrain.Center.x + 23f)) < 3.5f || Mathf.Abs(x - (CityTerrain.Center.x - 19f)) < 3f) continue;
                float rz = CityTerrain.RiverCenterZ(x);
                int h = Hash(k * 977 + 13);
                // north bank: between the river and the halls
                float zn = rz + CityTerrain.RiverValley + 1.2f + (h % 30) * 0.03f;
                if (zn < CityTerrain.LandMin - 0.8f && CityGrid.TerrainAt(Mathf.FloorToInt(x / CityTerrain.Cell), Mathf.FloorToInt(zn / CityTerrain.Cell)) != "water")
                {
                    if (h % 5 == 0) Spawn("Estate/Estate_Bench", new Vector3(x, 0f, zn), 180f);
                    else if (h % 5 == 1) Spawn("Estate/Estate_LampPost", new Vector3(x, 0f, zn), 90f);
                    else if (h % 5 == 2) Spawn("Estate/Estate_Bush", new Vector3(x, 0f, zn + 0.6f), h % 360);
                    else Tree(new Vector3(x, 0f, zn + 0.8f), h);
                }
                // south bank: up to the wall
                float zs = rz - CityTerrain.RiverValley - 1.2f - (h % 40) * 0.04f;
                if (zs > CityTerrain.SouthWallZ + 3f)
                {
                    if (h % 4 == 0) Spawn("Estate/Estate_Bush2", new Vector3(x, 0f, zs), h % 360);
                    else Tree(new Vector3(x, 0f, zs), h);
                }
            }
        }

        private void Tree(Vector3 p, int h)
        {
            string[] trees = { "tree_single_A", "tree_single_B", "trees_A_small", "trees_B_small" };
            Spawn("Nature/" + trees[(h >> 3) % trees.Length], p, (h >> 5) % 360, 2.4f + ((h >> 13) % 10) * 0.08f, "KayKitAtlas");
        }

        private void Spawn(string model, Vector3 p, float yaw, float scale = 1f, string material = null)
        {
            if (_count >= MaxProps) return;
            if (CityTerrain.Instance != null) p.y = CityTerrain.Instance.HeightAt(p) - 0.02f;
            var go = ArtLibrary.Spawn(model, transform, p, scale, yaw, material);
            if (go == null) return;
            if (model.StartsWith("Estate/")) Spinner.Attach(go);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
                if (model.Contains("Flower") || model.Contains("Fence") || model.Contains("Goods")) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _count++;
        }

        private static void Mark(bool[,] grid, RectInt r, int pad)
        {
            int n = grid.GetLength(0);
            for (int x = r.x - pad; x < r.x + r.width + pad; x++)
                for (int y = r.y - pad; y < r.y + r.height + pad; y++)
                    if (x >= 0 && x < n && y >= 0 && y < n) grid[x, y] = true;
        }

        private static bool Near(bool[,] used, int x, int y)
        {
            int n = used.GetLength(0);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    int a = x + dx, b = y + dy;
                    if ((dx != 0 || dy != 0) && a >= 0 && a < n && b >= 0 && b < n && used[a, b]) return true;
                }
            return false;
        }

        private static int Hash(int v)
        {
            unchecked
            {
                v = (v ^ 61) ^ (v >> 16);
                v *= 9;
                v ^= v >> 4;
                v *= 0x27d4eb2d;
                v ^= v >> 15;
                return v & 0x7fffffff;
            }
        }
    }
}
