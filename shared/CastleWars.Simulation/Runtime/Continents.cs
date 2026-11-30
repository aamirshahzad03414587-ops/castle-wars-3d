using System;
using System.Collections.Generic;

namespace CastleWars.Simulation
{
    /// <summary>
    /// One state = one world map holding all four continents (t75u/t76u): Snow (north-west), Desert (north-east),
    /// Marsh (south-west) and Jungle (south-east), split by two crossing straits with four bridges. A state holds up to
    /// 1,000 keeps in total (KingdomRules.DefaultCastleCap), about 250 per continent; a newcomer lands on a random one.
    /// </summary>
    public static class Continents
    {
        public const string Snow = "snow", Desert = "desert", Marsh = "marsh", Jungle = "jungle", Water = "water";
        /// <summary>M10c: the state capital's island where the straits cross (WorldGrid.Capital).</summary>
        public const string Capital = "capital";
        public static readonly string[] All = { Snow, Desert, Marsh, Jungle };
        /// <summary>Tiles either side of the centre lines that are open water.</summary>
        public const int StraitHalfWidth = 9;
        /// <summary>Bridges cross each strait at a quarter and three quarters of the map.</summary>
        public const int BridgeHalfWidth = 6;
        /// <summary>Spiral pitch on a continent: keeps stand about this far apart.</summary>
        public const double Pitch = 13.8;

        public static int Half => WorldDesk.MapSize / 2;

        public static string Name(string id)
        {
            switch (id)
            {
                case Snow: return "Frostmark";
                case Desert: return "Sunscorch";
                case Marsh: return "Mirelands";
                case Jungle: return "Verdant Wilds";
                default: return "the Straits";
            }
        }

        public static string Blurb(string id)
        {
            switch (id)
            {
                case Snow: return "Snowy winter peaks and pine forests.";
                case Desert: return "Dunes, mesas and oasis palms.";
                case Marsh: return "Rainy marsh, reeds and standing water.";
                case Jungle: return "Dense jungle, vines and broad-leaf trees.";
                default: return "Open water between the continents.";
            }
        }

        /// <summary>The battlefield terrain a fight on this continent uses.</summary>
        public static Terrain Battlefield(string id)
        {
            switch (id)
            {
                case Snow: return Terrain.Mountains;
                case Desert: return Terrain.Hills;
                case Marsh: return Terrain.Swamp;
                case Jungle: return Terrain.Forest;
                default: return Terrain.Plains;
            }
        }

        public static int Index(string id) => Array.IndexOf(All, id);

        /// <summary>Continent centre in map tiles.</summary>
        public static (int x, int y) Centre(int continent)
        {
            int q = Half / 2;
            int cx = continent % 2 == 0 ? q : Half + q;
            int cy = continent < 2 ? q : Half + q;
            return (cx, cy);
        }

        /// <summary>The continent at a map tile, or Water in the straits (bridges count as land of neither side: Water).</summary>
        public static string At(int x, int y)
        {
            int h = Half;
            if (x >= h - 5 && x < h + 5 && y >= h - 5 && y < h + 5) return Capital;
            if (Math.Abs(x - h) <= StraitHalfWidth || Math.Abs(y - h) <= StraitHalfWidth) return Water;
            int col = x < h ? 0 : 1, row = y < h ? 0 : 1;
            return All[row * 2 + col];
        }

        /// <summary>True on a bridge deck over a strait.</summary>
        public static bool Bridge(int x, int y)
        {
            int h = Half, q = h / 2;
            bool inV = Math.Abs(x - h) <= StraitHalfWidth, inH = Math.Abs(y - h) <= StraitHalfWidth;
            if (inV && !inH) return Math.Abs(y - q) <= BridgeHalfWidth || Math.Abs(y - (h + q)) <= BridgeHalfWidth;
            if (inH && !inV) return Math.Abs(x - q) <= BridgeHalfWidth || Math.Abs(x - (h + q)) <= BridgeHalfWidth;
            return false;
        }

        /// <summary>Spot <paramref name="local"/> of the sunflower spiral round one continent's centre.</summary>
        public static (int x, int y) Spot(int continent, int local)
        {
            var c = Centre(continent);
            double r = Pitch * Math.Sqrt(local + 1.5);
            double a = local * 2.399963229728653 + continent * 0.7;
            int x = (int)Math.Round(c.x + r * Math.Cos(a));
            int y = (int)Math.Round(c.y + r * Math.Sin(a));
            int lo = continent % 2 == 0 ? 1 : Half + StraitHalfWidth + 2, hi = continent % 2 == 0 ? Half - StraitHalfWidth - 2 : WorldDesk.MapSize - 2;
            int loY = continent < 2 ? 1 : Half + StraitHalfWidth + 2, hiY = continent < 2 ? Half - StraitHalfWidth - 2 : WorldDesk.MapSize - 2;
            return (Math.Max(lo, Math.Min(hi, x)), Math.Max(loY, Math.Min(hiY, y)));
        }

        /// <summary>Which continent a newcomer lands on: random, fixed by the account id so a retry lands in the same place.</summary>
        public static int LandingFor(string accountId) => (int)(Rng.HashString("landing:" + accountId) % 4);
    }
}
