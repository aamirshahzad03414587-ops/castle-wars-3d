using System;
using System.Collections.Generic;
using System.Globalization;

namespace CastleWars.Simulation
{
    /// <summary>World-map objects with a logical tile footprint (spec/WORLD_GRID_SPEC.yaml, t102u-t104u).</summary>
    public enum WorldObjectKind
    {
        PlayerCastle = 0,
        ResourceTile = 1,
        NormalMonster = 2,
        EliteMonster = 3,
        RebelCamp = 4,
        AllianceTower = 5,
        AllianceFortress = 6,
        RegionalCity = 7,
        StateCapital = 8
    }

    /// <summary>
    /// The state map grid (WORLD_MAP in spec/WORLD_GRID_SPEC.yaml): 1200 x 1200 tiles of 20 m, all four continents in
    /// one state, streamed in 32 x 32-tile chunks. Every object owns a LOGICAL footprint of whole tiles anchored at its
    /// minimum corner (x, y). Teleport, territory, collision and army pathfinding use only these footprints, never the
    /// size of a model (t104u). Pure rules shared by the server and the offline realm.
    /// </summary>
    public static class WorldGrid
    {
        public const int TileMeters = 20;
        public const int StateTiles = 1200;
        public const int ChunkTiles = 32;
        public static int Chunks => (StateTiles + ChunkTiles - 1) / ChunkTiles;

        public static (int w, int h) Footprint(WorldObjectKind kind)
        {
            switch (kind)
            {
                case WorldObjectKind.PlayerCastle: return (2, 2);
                case WorldObjectKind.ResourceTile: return (1, 1);
                case WorldObjectKind.NormalMonster: return (1, 1);
                case WorldObjectKind.EliteMonster: return (2, 2);
                case WorldObjectKind.RebelCamp: return (2, 2);
                case WorldObjectKind.AllianceTower: return (2, 2);
                case WorldObjectKind.AllianceFortress: return (4, 4);
                case WorldObjectKind.RegionalCity: return (6, 6);
                case WorldObjectKind.StateCapital: return (10, 10);
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        /// <summary>The state capital: 10 x 10 tiles at the exact centre of the state.</summary>
        public static TileRect Capital => new TileRect(StateTiles / 2 - 5, StateTiles / 2 - 5, 10, 10);

        public static TileRect Rect(WorldObjectKind kind, int x, int y)
        {
            var f = Footprint(kind);
            return new TileRect(x, y, f.w, f.h);
        }

        public static bool InBounds(TileRect r) => r.X >= 0 && r.Y >= 0 && r.X + r.W <= StateTiles && r.Y + r.H <= StateTiles;

        public static (int cx, int cy) ChunkOf(int x, int y) => (Math.Max(0, x) / ChunkTiles, Math.Max(0, y) / ChunkTiles);

        public static long ChunkKey(int cx, int cy) => (long)cx * 100000 + cy;

        /// <summary>Chunks within <paramref name="radius"/> chunks of the tile, clamped to the state.</summary>
        public static List<(int cx, int cy)> ChunksAround(int x, int y, int radius)
        {
            var (cx, cy) = ChunkOf(x, y);
            var list = new List<(int, int)>();
            for (int i = cx - radius; i <= cx + radius; i++)
                for (int j = cy - radius; j <= cy + radius; j++)
                    if (i >= 0 && j >= 0 && i < Chunks && j < Chunks) list.Add((i, j));
            return list;
        }

        /// <summary>Every chunk a footprint touches (a 6x6 city on a chunk edge belongs to both).</summary>
        public static List<(int cx, int cy)> ChunksOf(TileRect r)
        {
            var list = new List<(int, int)>();
            var a = ChunkOf(r.X, r.Y);
            var b = ChunkOf(r.X + r.W - 1, r.Y + r.H - 1);
            for (int i = a.cx; i <= b.cx; i++) for (int j = a.cy; j <= b.cy; j++) list.Add((i, j));
            return list;
        }

        /// <summary>Terrain under a tile: open water (the straits) cannot hold anything; bridges can.</summary>
        public static string TerrainAt(int x, int y) => Continents.At(x, y);

        public static bool Buildable(TileRect r)
        {
            for (int i = r.X; i < r.X + r.W; i++)
                for (int j = r.Y; j < r.Y + r.H; j++)
                    if (TerrainAt(i, j) == Continents.Water) return false;
            return true;
        }

        /// <summary>World metres of a tile's minimum corner and of a footprint's centre (y up, z = tile y).</summary>
        public static (float x, float z) CenterMeters(TileRect r) => ((r.X + r.W * 0.5f) * TileMeters, (r.Y + r.H * 0.5f) * TileMeters);

        /// <summary>Parses "X:123 Y:456", "123,456", "123 456" or "#123:456" into tile coordinates.</summary>
        public static bool TryParseCoords(string text, out int x, out int y)
        {
            x = y = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var nums = new List<int>();
            int cur = -1;
            foreach (char c in text + " ")
            {
                if (c >= '0' && c <= '9') cur = (cur < 0 ? 0 : cur * 10) + (c - '0');
                else if (cur >= 0) { nums.Add(cur); cur = -1; if (nums.Count > 2) return false; }
            }
            if (nums.Count != 2) return false;
            x = nums[0]; y = nums[1];
            return x >= 0 && y >= 0 && x < StateTiles && y < StateTiles;
        }

        public static string FormatCoords(int x, int y) => "X:" + x.ToString(CultureInfo.InvariantCulture) + " Y:" + y.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>A rectangle of whole tiles anchored at its minimum corner.</summary>
    public readonly struct TileRect : IEquatable<TileRect>
    {
        public readonly int X, Y, W, H;
        public TileRect(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; }
        public bool Overlaps(TileRect o) => X < o.X + o.W && X + W > o.X && Y < o.Y + o.H && Y + H > o.Y;
        public bool Contains(int x, int y) => x >= X && y >= Y && x < X + W && y < Y + H;
        public bool Equals(TileRect o) => X == o.X && Y == o.Y && W == o.W && H == o.H;
        public override bool Equals(object obj) => obj is TileRect o && Equals(o);
        public override int GetHashCode() => ((X * 397) ^ Y) * 397 ^ (W * 31 + H);
        public override string ToString() => X + "," + Y + " " + W + "x" + H;
    }

    /// <summary>
    /// Tile occupancy for the world map, indexed by chunk so a placement or a chunk read touches only nearby objects.
    /// Server-authoritative: the server builds one per state from WorldData; the offline realm uses the same class.
    /// </summary>
    public sealed class WorldOccupancy
    {
        public sealed class Entry { public string Id; public WorldObjectKind Kind; public TileRect Rect; }

        private readonly Dictionary<long, List<Entry>> _chunks = new Dictionary<long, List<Entry>>();
        private readonly Dictionary<string, Entry> _byId = new Dictionary<string, Entry>();

        public int Count => _byId.Count;

        public WorldOccupancy() { Add("capital", WorldObjectKind.StateCapital, WorldGrid.Capital.X, WorldGrid.Capital.Y, force: true); }

        /// <summary>Why the footprint cannot go here: "" when it can.</summary>
        public string Check(WorldObjectKind kind, int x, int y, string ignoreId = null)
        {
            var r = WorldGrid.Rect(kind, x, y);
            if (!WorldGrid.InBounds(r)) return "out_of_bounds";
            if (!WorldGrid.Buildable(r)) return "terrain";
            foreach (var c in WorldGrid.ChunksOf(r))
                if (_chunks.TryGetValue(WorldGrid.ChunkKey(c.cx, c.cy), out var list))
                    foreach (var e in list)
                        if (e.Id != ignoreId && e.Rect.Overlaps(r)) return "occupied";
            return "";
        }

        public bool Add(string id, WorldObjectKind kind, int x, int y, bool force = false)
        {
            if (!force && Check(kind, x, y, id).Length > 0) return false;
            Remove(id);
            var e = new Entry { Id = id, Kind = kind, Rect = WorldGrid.Rect(kind, x, y) };
            _byId[id] = e;
            foreach (var c in WorldGrid.ChunksOf(e.Rect))
            {
                long k = WorldGrid.ChunkKey(c.cx, c.cy);
                if (!_chunks.TryGetValue(k, out var list)) _chunks[k] = list = new List<Entry>();
                list.Add(e);
            }
            return true;
        }

        public void Remove(string id)
        {
            if (!_byId.TryGetValue(id, out var e)) return;
            _byId.Remove(id);
            foreach (var c in WorldGrid.ChunksOf(e.Rect))
                if (_chunks.TryGetValue(WorldGrid.ChunkKey(c.cx, c.cy), out var list)) list.Remove(e);
        }

        /// <summary>Moves (teleports) an object: checked against tiles only, with the object's own tiles ignored.</summary>
        public string Move(string id, int x, int y)
        {
            if (!_byId.TryGetValue(id, out var e)) return "not_found";
            string why = Check(e.Kind, x, y, id);
            if (why.Length > 0) return why;
            Add(id, e.Kind, x, y, force: true);
            return "";
        }

        public Entry Get(string id) => _byId.TryGetValue(id, out var e) ? e : null;

        /// <summary>Who stands on a tile (for taps and territory): uses the logical footprint only.</summary>
        public Entry At(int x, int y)
        {
            var c = WorldGrid.ChunkOf(x, y);
            if (_chunks.TryGetValue(WorldGrid.ChunkKey(c.cx, c.cy), out var list))
                foreach (var e in list) if (e.Rect.Contains(x, y)) return e;
            return null;
        }

        /// <summary>Objects in a set of chunks (what a client streams in), each once.</summary>
        public List<Entry> InChunks(IEnumerable<(int cx, int cy)> chunks)
        {
            var seen = new HashSet<string>();
            var list = new List<Entry>();
            foreach (var c in chunks)
                if (_chunks.TryGetValue(WorldGrid.ChunkKey(c.cx, c.cy), out var es))
                    foreach (var e in es) if (seen.Add(e.Id)) list.Add(e);
            return list;
        }

        /// <summary>The nearest free spot for a footprint, searching rings outward from (x, y).</summary>
        public bool Nearest(WorldObjectKind kind, int x, int y, int maxRing, out int fx, out int fy)
        {
            for (int ring = 0; ring <= maxRing; ring++)
                for (int dx = -ring; dx <= ring; dx++)
                    for (int dy = -ring; dy <= ring; dy++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring) continue;
                        if (Check(kind, x + dx, y + dy).Length == 0) { fx = x + dx; fy = y + dy; return true; }
                    }
            fx = fy = -1;
            return false;
        }
    }
}
