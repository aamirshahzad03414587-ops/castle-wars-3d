using System;
using System.Collections.Generic;

namespace CastleWars.Simulation
{
    /// <summary>
    /// M10b (t101u): citizens, thirst and hunger. Houses shelter citizens; citizens and troops eat food and drink water
    /// every hour. An empty food or water store makes the city unhappy (unhappy icons over the villagers, a production
    /// penalty). Troops desert only when food AND water have both stood at zero for longer than the grace period.
    /// Pure rules, used by CityEngine.Settle on the server and in the offline realm alike.
    /// </summary>
    public static class Population
    {
        public const int MaxHouses = 12;
        public const int MaxWells = 4;
        /// <summary>The keep shelters its own household even before any house stands.</summary>
        public const int KeepBase = 6;
        public const int KeepPerLevel = 2;
        public const int HouseBase = 6;
        public const int HousePerLevel = 4;
        public const decimal FoodPerCitizen = 0.30m;
        public const decimal WaterPerCitizen = 0.40m;
        /// <summary>Troops drink half as much water per hour as their food upkeep.</summary>
        public const decimal TroopWaterRatio = 0.5m;
        public const decimal OneEmptyFactor = 0.75m;
        public const decimal BothEmptyFactor = 0.5m;
        public static readonly TimeSpan DesertionGrace = TimeSpan.FromHours(2);
        /// <summary>Share of every troop stack that walks away per hour after the grace period.</summary>
        public const double DesertionPerHour = 0.05;

        /// <summary>Citizens the city shelters: the keep's household plus every finished house.</summary>
        public static int Citizens(CityState city)
        {
            int castle = 0, people = 0;
            for (int i = 0; i < city.Buildings.Count; i++)
            {
                var b = city.Buildings[i];
                if (b.Kind == BuildingId.RoyalCastle) castle = b.Level;
                else if (b.Kind == BuildingId.House && b.Level > 0) people += HouseBase + HousePerLevel * b.Level;
            }
            if (castle > 0) people += KeepBase + KeepPerLevel * castle;
            return people;
        }

        public static int TroopCount(IReadOnlyList<TroopStack> troops)
        {
            int n = 0;
            if (troops != null) for (int i = 0; i < troops.Count; i++) if (troops[i].Count > 0) n += troops[i].Count;
            return n;
        }

        public static decimal FoodPerHour(CityState city) => decimal.Round(Citizens(city) * FoodPerCitizen + CityEngine.FoodUpkeepPerHour(city.Troops), 4);

        public static decimal WaterPerHour(CityState city) => decimal.Round(Citizens(city) * WaterPerCitizen + CityEngine.FoodUpkeepPerHour(city.Troops) * TroopWaterRatio, 4);

        /// <summary>Production multiplier from the stores: 1 when fed and watered, lower when food or water is empty.</summary>
        public static decimal Factor(bool foodEmpty, bool waterEmpty) => foodEmpty && waterEmpty ? BothEmptyFactor : foodEmpty || waterEmpty ? OneEmptyFactor : 1m;

        /// <summary>Happiness 0-100 for the HUD and keep card.</summary>
        public static int Happiness(CityState city)
        {
            bool food = city.Resources[ResourceId.Food] <= 0m, water = city.Resources[ResourceId.Water] <= 0m;
            if (Citizens(city) == 0) return 100;
            return food && water ? 20 : food || water ? 60 : 100;
        }

        public static bool Unhappy(CityState city) => Happiness(city) < 100;

        /// <summary>Plain status line, e.g. "Thirsty: the wells are dry".</summary>
        public static string Mood(CityState city)
        {
            bool food = city.Resources[ResourceId.Food] <= 0m, water = city.Resources[ResourceId.Water] <= 0m;
            if (Citizens(city) == 0) return "No one lives here yet";
            if (food && water) return "Starving and thirsty: production halved" + (TroopCount(city.Troops) > 0 ? ", troops will desert" : "");
            if (water) return "Thirsty: build or raise a well (production -25%)";
            if (food) return "Hungry: raise the farm (production -25%)";
            return "Content";
        }

        /// <summary>Removes deserters from every stack; returns how many soldiers left.</summary>
        public static int Desert(List<TroopStack> troops, double fraction)
        {
            if (troops == null || fraction <= 0) return 0;
            if (fraction > 1) fraction = 1;
            int gone = 0;
            for (int i = 0; i < troops.Count; i++)
            {
                int leave = (int)Math.Floor(troops[i].Count * fraction);
                if (leave <= 0 && troops[i].Count > 0 && fraction >= 0.05) leave = 1;
                if (leave > troops[i].Count) leave = troops[i].Count;
                troops[i].Count -= leave;
                gone += leave;
            }
            return gone;
        }
    }
}
