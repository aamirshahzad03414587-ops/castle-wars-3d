using System;

namespace CastleWars.Simulation
{
    /// <summary>
    /// M10c (t102u-t104u, spec/WORLD_GRID_SPEC.yaml CASTLE_INTERIOR): the castle grounds are a frame of 128 x 128 tiles of
    /// 4 m. A city starts with the centred 32 x 32 square and buys 16-tile rings of land up to the whole 128. Coordinates
    /// are always frame tiles (0..127); a hall's anchor is its footprint's min corner. A river crosses the frame south of
    /// the starting land; its tiles cannot be built on (the client draws it from <see cref="RiverCenter"/>).
    /// </summary>
    public static class CityGrid
    {
        public const int TileMeters = 4;
        public const int Frame = 128;
        public const int StartSize = 32;
        public const int MaxSize = 128;
        public const int UnlockStep = 16;
        /// <summary>The coordinate range (frame side). Kept as Size for old callers.</summary>
        public const int Size = Frame;
        /// <summary>The 6x6 main castle's anchor: tiles 61..66, centred on the frame.</summary>
        public const int CastleX = 61;
        public const int CastleY = 61;
        public const int LegacySize = 24;
        public const int Version = 2;
        public const int MaxRoads = 600;
        public const int MaxDecorations = 80;

        public static int ClampSize(int gridSize)
        {
            if (gridSize < StartSize) return StartSize;
            if (gridSize > MaxSize) return MaxSize;
            return gridSize - (gridSize - StartSize) % UnlockStep;
        }

        /// <summary>The first frame tile of the unlocked square.</summary>
        public static int Offset(int gridSize) => (Frame - ClampSize(gridSize)) / 2;

        public static bool InPlay(int gridSize, int x, int y, int w, int h)
        {
            int o = Offset(gridSize), e = o + ClampSize(gridSize);
            return x >= o && y >= o && x + w <= e && y + h <= e;
        }

        // ---------------- footprints ----------------

        public static (int w, int h) Footprint(FootprintClass c)
        {
            switch (c)
            {
                case FootprintClass.Road:
                case FootprintClass.Decoration:
                case FootprintClass.Small: return (1, 1);
                case FootprintClass.Large: return (3, 3);
                case FootprintClass.MainCastle: return (6, 6);
                default: return (2, 2);
            }
        }

        public static string ClassName(FootprintClass c)
        {
            switch (c)
            {
                case FootprintClass.Road: return "road";
                case FootprintClass.Decoration: return "decoration";
                case FootprintClass.Small: return "small";
                case FootprintClass.Large: return "large";
                case FootprintClass.MainCastle: return "main";
                default: return "standard";
            }
        }

        /// <summary>Which spec class each hall belongs to.</summary>
        public static FootprintClass ClassOf(BuildingId id)
        {
            switch (id)
            {
                case BuildingId.RoyalCastle: return FootprintClass.MainCastle;
                case BuildingId.Road: return FootprintClass.Road;
                case BuildingId.Decoration: return FootprintClass.Decoration;
                case BuildingId.House:
                case BuildingId.Well:
                case BuildingId.Watchtower:
                case BuildingId.DefensiveTowers: return FootprintClass.Small;
                case BuildingId.CityWalls:
                case BuildingId.TrainingGrounds:
                case BuildingId.Marketplace:
                case BuildingId.TradeCenter: return FootprintClass.Large;
                default: return FootprintClass.Standard;
            }
        }

        public static bool ValidRotation(int degrees) => degrees == 0 || degrees == 90 || degrees == 180 || degrees == 270;

        /// <summary>The footprint after a quarter-turn rotation: 90 and 270 swap width and height.</summary>
        public static (int w, int h) Rotated(int w, int h, int degrees) => degrees == 90 || degrees == 270 ? (h, w) : (w, h);

        // ---------------- terrain ----------------

        /// <summary>The river's centre line (in tiles, continuous) at frame column <paramref name="x"/> (also continuous).</summary>
        public static double RiverCenter(double x) => RiverMeanRow + Math.Sin(x * 0.085 + 0.6) * 1.2;

        /// <summary>The river's mean row: 3.5 tiles south of the starting land's edge (tile 48).</summary>
        public const double RiverMeanRow = 44.5;

        /// <summary>Half the river's width in tiles (banks included): a tile whose centre is closer than this is water.</summary>
        public const double RiverHalfWidth = 2.0;

        public static bool IsWater(int x, int y) => Math.Abs(y + 0.5 - RiverCenter(x + 0.5)) < RiverHalfWidth;

        public static string TerrainAt(int x, int y)
        {
            if (x < 0 || y < 0 || x >= Frame || y >= Frame) return "void";
            return IsWater(x, y) ? "water" : "grass";
        }

        public static bool Buildable(int x, int y, int w, int h)
        {
            for (int i = x; i < x + w; i++)
                for (int j = y; j < y + h; j++)
                    if (TerrainAt(i, j) != "grass") return false;
            return true;
        }

        // ---------------- land unlocks ----------------

        /// <summary>The keep level the ring that makes the land <paramref name="nextSize"/> wide needs: 48 at 5, 64 at 10 ... 128 at 30.</summary>
        public static int UnlockKeepLevel(int nextSize) => Math.Max(1, (nextSize - StartSize) / UnlockStep * 5);

        public static ResourceBag UnlockCost(int nextSize)
        {
            int ring = Math.Max(1, (nextSize - StartSize) / UnlockStep);
            double k = ring * ring;
            return ResourceBag.Of(
                (ResourceId.Lumber, (int)(6000 * k)),
                (ResourceId.Stone, (int)(5000 * k)),
                (ResourceId.Water, (int)(2500 * k)));
        }

        // ---------------- migration from the 24-tile grid ----------------

        /// <summary>An old 24-grid coordinate scaled into the starting 32 square of the frame.</summary>
        public static int FromLegacy(int v) => Offset(StartSize) + (int)Math.Round(v * 4.0 / 3.0, MidpointRounding.AwayFromZero);

        /// <summary>The reverse, for halls placed after the migration (rollback only).</summary>
        public static int ToLegacy(int v) => Math.Max(0, Math.Min(LegacySize - 1, (int)Math.Round((v - Offset(StartSize)) * 3.0 / 4.0, MidpointRounding.AwayFromZero)));

        /// <summary>
        /// Moves a version-1 city (24x24 grid) onto the frame: the keep to its 6x6 plot first, then every hall to its scaled
        /// spot or, when the bigger footprints collide, the nearest free one. The old tiles are kept for <see cref="Rollback"/>.
        /// Returns whether anything changed.
        /// </summary>
        public static bool Migrate(CityState city)
        {
            if (city.GridVersion >= Version)
            {
                int clamped = ClampSize(city.GridSize);
                if (clamped == city.GridSize) return false;
                city.GridSize = clamped;
                return true;
            }
            city.GridSize = StartSize;
            var placed = new System.Collections.Generic.List<PlacedBuilding>();
            var order = new System.Collections.Generic.List<PlacedBuilding>(city.Buildings);
            order.Sort((a, b) => a.Kind == BuildingId.RoyalCastle ? -1 : b.Kind == BuildingId.RoyalCastle ? 1 : 0);
            foreach (var b in order)
            {
                b.LegacyX = b.X; b.LegacyY = b.Y;
                b.Rotation = 0;
                var def = BuildingCatalog.Get(b.Kind);
                int tx = b.Kind == BuildingId.RoyalCastle ? CastleX : FromLegacy(b.X);
                int ty = b.Kind == BuildingId.RoyalCastle ? CastleY : FromLegacy(b.Y);
                if (!Free(placed, def, tx, ty, StartSize) && !NearestFree(placed, def, tx, ty, out tx, out ty))
                {
                    // nowhere in the starting land: widen the search to the whole frame (the land is granted with it)
                    if (!NearestFree(placed, def, tx, ty, out tx, out ty, MaxSize)) { tx = b.X; ty = b.Y; }
                    while (!InPlay(city.GridSize, tx, ty, def.Width, def.Height) && city.GridSize < MaxSize) city.GridSize += UnlockStep;
                }
                b.X = tx; b.Y = ty;
                placed.Add(b);
            }
            city.GridVersion = Version;
            return true;
        }

        /// <summary>Back to the 24-grid coordinates (what the down migration does).</summary>
        public static void Rollback(CityState city)
        {
            if (city.GridVersion < Version) return;
            foreach (var b in city.Buildings)
            {
                b.X = b.LegacyX ?? ToLegacy(b.X);
                b.Y = b.LegacyY ?? ToLegacy(b.Y);
                b.LegacyX = null; b.LegacyY = null; b.Rotation = 0;
            }
            city.GridVersion = 1;
            city.GridSize = StartSize;
        }

        private static bool Free(System.Collections.Generic.List<PlacedBuilding> placed, BuildingDefinition def, int x, int y, int gridSize)
        {
            if (!InPlay(gridSize, x, y, def.Width, def.Height) || !Buildable(x, y, def.Width, def.Height)) return false;
            foreach (var o in placed)
            {
                var t = CityEngine.TilesOf(o);
                if (CityEngine.FootprintsOverlap(x, y, def.Width, def.Height, t.x, t.y, t.w, t.h)) return false;
            }
            return true;
        }

        private static bool NearestFree(System.Collections.Generic.List<PlacedBuilding> placed, BuildingDefinition def, int x, int y, out int fx, out int fy, int gridSize = StartSize)
        {
            for (int r = 1; r < Frame; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        if (Free(placed, def, x + dx, y + dy, gridSize)) { fx = x + dx; fy = y + dy; return true; }
                    }
            fx = x; fy = y;
            return false;
        }
    }
}
