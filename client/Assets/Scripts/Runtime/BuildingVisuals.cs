using System.Collections.Generic;
using CastleWars.Simulation;
using TMPro;
using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// Real 3D halls built from the CC0 KayKit Medieval Hexagon models.
    /// Every hall has a main model plus stage pieces that appear as it levels:
    /// stage 1 (L1-5) bare hall, 2 (L6-10) yard props, 3 (L11-15) fences and banners,
    /// 4 (L16-20) an annex building, 5 (L21-25) towers and stone walls, 6 (L26-30) a grander hall with gold standards.
    /// A hall under construction is wrapped in scaffolding; a hall at level 0 shows the foundation stages.
    /// </summary>
    public static class BuildingVisuals
    {
        public const float ModelScale = 3.6f;
        /// <summary>The keep faces south down the high street to the gate.</summary>
        public const float FacingYaw = 180f;

        /// <summary>The high street's cell column and the cross street's cell row (they meet at the keep plaza).</summary>
        public const int StreetX = CityGrid.CastleX + 2, StreetY = CityGrid.CastleY + 2;

        /// <summary>
        /// t92u: every hall is square to the grid and faces its street (models face local +Z): halls nearer the high street
        /// turn east or west to it, the rest turn north or south to the cross street. Returns 0, 90, 180 or 270.
        /// </summary>
        public static float YawFor(string kind, int x, int y, int w, int h)
        {
            if (kind == "RoyalCastle" || kind == "CityWalls") return FacingYaw;
            float cx = x + w * 0.5f, cy = y + h * 0.5f;
            float sx = StreetX + 0.5f, sy = StreetY + 0.5f;
            float dx = cx - sx, dy = cy - sy;
            float toHigh = Mathf.Abs(dx) - w * 0.5f, toCross = Mathf.Abs(dy) - h * 0.5f;
            if (toHigh < toCross) return dx > 0f ? 270f : 90f;
            return dy > 0f ? 180f : 0f;
        }

        public static Vector3 FacingDir(string kind, int x, int y, int w, int h) => Quaternion.Euler(0f, YawFor(kind, x, y, w, h), 0f) * Vector3.forward;

        /// <summary>The cell in front of the door, on the side that faces the street.</summary>
        public static Vector2Int DoorCell(string kind, int x, int y, int w, int h)
        {
            float yaw = YawFor(kind, x, y, w, h);
            if (yaw == 0f) return new Vector2Int(x + w / 2, y + h);
            if (yaw == 90f) return new Vector2Int(x + w, y + h / 2);
            if (yaw == 270f) return new Vector2Int(x - 1, y + h / 2);
            return new Vector2Int(x + w / 2, y - 1);
        }

        private sealed class Recipe
        {
            public string Main;
            public string Annex;
            public string[] Yard;
            public bool Walls;
            public bool Towers;
            public Recipe(string main, string annex, string[] yard, bool walls = false, bool towers = false)
            {
                Main = main; Annex = annex; Yard = yard; Walls = walls; Towers = towers;
            }
        }

        private static readonly Dictionary<BuildingId, Recipe> Recipes = new Dictionary<BuildingId, Recipe>
        {
            { BuildingId.RoyalCastle, new Recipe("Castle/Castle_Keep", "Castle/Castle_Tower", new[] { "barrel", "crate_A_big", "flag_blue" }, true, true) },
            { BuildingId.Barracks, new Recipe("Estate/Estate_Barracks", "Castle/Castle_Tower", new[] { "weaponrack", "target", "barrel" }) },
            { BuildingId.ArcheryRange, new Recipe("Estate/Estate_Archery", "Estate/Low_AnnexFletcher", new[] { "target", "bucket_arrows", "target" }) },
            { BuildingId.CavalryStables, new Recipe("Estate/Estate_Stables", "Estate/Low_AnnexHayBarn", new[] { "sack", "wheelbarrow", "bucket_water" }) },
            { BuildingId.Academy, new Recipe("Estate/Estate_Academy", "Estate/Low_AnnexLibrary", new[] { "crate_open", "barrel", "sack" }) },
            { BuildingId.Hospital, new Recipe("Estate/Estate_Hospital", "Estate/Low_AnnexHerbShed", new[] { "tent", "bucket_water", "crate_B_small" }) },
            { BuildingId.Marketplace, new Recipe("Estate/Estate_Market", "Estate/Low_AnnexStalls", new[] { "crate_open", "sack", "barrel" }) },
            { BuildingId.Embassy, new Recipe("Estate/Estate_Embassy", "Castle/Castle_Tower", new[] { "flag_blue", "barrel", "crate_A_small" }) },
            { BuildingId.Blacksmith, new Recipe("Estate/Estate_Smithy", "Estate/Low_AnnexCoalStore", new[] { "weaponrack", "barrel", "crate_long_C" }) },
            { BuildingId.Watchtower, new Recipe("Estate/Estate_Watchtower", null, new[] { "flag_blue", "ladder" }) },
            { BuildingId.Warehouse, new Recipe("Estate/Estate_Warehouse", "Estate/Low_AnnexGranary", new[] { "crate_A_big", "crate_long_B", "pallet" }) },
            { BuildingId.Farm, new Recipe("Estate/Estate_Farm", "Estate/Estate_Windmill", new[] { "sack", "wheelbarrow", "barrel" }) },
            { BuildingId.LumberMill, new Recipe("Estate/Estate_Sawmill", "Estate/Low_AnnexLogStore", new[] { "resource_lumber", "trees_A_cut", "wheelbarrow" }) },
            { BuildingId.StoneQuarry, new Recipe("Estate/Estate_Quarry", "Estate/Low_AnnexStoneShed", new[] { "resource_stone", "resource_stone", "wheelbarrow" }) },
            { BuildingId.IronMine, new Recipe("Estate/Estate_Mine", "Estate/Estate_Smithy", new[] { "crate_long_C", "barrel", "wheelbarrow" }) },
            { BuildingId.GoldMine, new Recipe("Estate/Estate_GoldMine", "Castle/Castle_WatchTower", new[] { "crate_open", "crate_A_small", "wheelbarrow" }) },
            { BuildingId.TrainingGrounds, new Recipe("Estate/Estate_DrillGround", "Estate/Low_AnnexBunkhouse", new[] { "target", "weaponrack", "tent" }) },
            { BuildingId.HeroHall, new Recipe("Estate/Estate_HeroHall", "Castle/Castle_WatchTower", new[] { "flag_blue", "barrel", "crate_open" }) },
            { BuildingId.AllianceCenter, new Recipe("Estate/Estate_AllianceHall", "Estate/Low_AnnexBannerHall", new[] { "flag_blue", "flag_blue", "tent" }) },
            { BuildingId.Tavern, new Recipe("Estate/Estate_Tavern", "Estate/Low_AnnexBrewHouse", new[] { "barrel", "barrel", "crate_long_A" }) },
            { BuildingId.TradeCenter, new Recipe("Estate/Estate_TradePost", "Estate/Low_AnnexCaravan", new[] { "crate_long_B", "sack", "wheelbarrow" }) },
            { BuildingId.Prison, new Recipe("Estate/Estate_Prison", "Castle/Castle_Tower", new[] { "barrel", "crate_B_big" }) },
            { BuildingId.CityWalls, new Recipe("Estate/Estate_Gatehouse", "Castle/Castle_Tower", new[] { "flag_blue" }, true, true) },
            { BuildingId.DefensiveTowers, new Recipe("Estate/Estate_Battery", null, new[] { "projectile_catapult" }) },
            { BuildingId.House, new Recipe("Estate/Low_Cottage", null, new[] { "barrel" }) },
            { BuildingId.Well, new Recipe("Estate/Low_Well", null, new[] { "bucket_water" }) },
            { BuildingId.WaterTower, new Recipe("Estate/Low_WaterTower", "Estate/Low_Well", new[] { "bucket_water", "barrel" }) },
            { BuildingId.Treasury, new Recipe("Estate/Estate_Treasury", "Estate/Low_AnnexVault", new[] { "crate_open", "crate_A_big", "barrel" }) },
            // M10c: 1x1 interior tiles
            { BuildingId.Road, new Recipe("Estate/Low_RoadTile", null, null) },
            { BuildingId.Decoration, new Recipe("Estate/Low_Planter", null, null) }
        };

        /// <summary>
        /// t104u: the share of a footprint's side a model may use on the ground. The logical footprint (CityGrid) decides
        /// placement, overlap and pathing; the model is fitted inside it so its ground-plane bounds never spill onto a
        /// neighbour's tiles (checked by the EditMode test BuildingModelsFitTheirFootprints).
        /// </summary>
        public const float FootprintFill = 0.98f;
        /// <summary>How far CityFx.Scaffold's poles, planks and hoist reach past the bounds it is given (0.5 + the hoist block 0.9).</summary>
        public const float ScaffoldReach = 1.45f;

        /// <summary>Kinds that are a single flat tile (no badge, no yard).</summary>
        public static bool IsTile(string kind) => kind == "Road" || kind == "Decoration";

        /// <summary>The hall's own model (used for cards and icons too).</summary>
        public static string MainModel(string kind)
        {
            if (kind == "RoyalCastle") return "Castle/Castle_Keep";
            if (!System.Enum.TryParse(kind, out BuildingId id) || !Recipes.TryGetValue(id, out var r)) return "Village/Cottage";
            return r.Main;
        }

        public static BuildingView Create(Transform parent, string instanceId, string kind, int level, int x, int y, int width, int height, bool bespoke, bool busy = false, bool ghost = false, int rotation = 0)
        {
            var root = new GameObject(kind);
            root.transform.SetParent(parent, false);
            root.transform.position = CityTerrain.CellCenter(x, y, width, height);
            var view = root.AddComponent<BuildingView>();
            view.InstanceId = instanceId;
            view.Kind = kind;
            view.Level = level;
            view.CellX = x;
            view.CellY = y;
            int stage = BuildingCatalog.VisualStage(level);
            view.Stage = stage;

            float footprint = Mathf.Min(width, height) * CityTerrain.Cell;
            float wide = Mathf.Max(width, height) * CityTerrain.Cell;
            if (!System.Enum.TryParse(kind, out BuildingId id)) id = BuildingId.Warehouse;
            Recipes.TryGetValue(id, out var recipe);
            if (recipe == null) recipe = Recipes[BuildingId.Warehouse];
            var body = new GameObject("Model").transform;
            body.SetParent(root.transform, false);
            // M10c: the lord's quarter turn on top of the street-facing yaw (footprints are square, so only the look turns)
            body.localRotation = Quaternion.Euler(0f, (YawFor(kind, x, y, width, height) + rotation) % 360f, 0f);
            int seed = Hash(instanceId);

            if (IsTile(kind))
            {
                var tile = SpawnModel(recipe.Main, body, Vector3.zero);
                Fit(tile, footprint * (id == BuildingId.Road ? 1f : 0.62f), 99f);
            }
            else if (level <= 0 && id == BuildingId.RoyalCastle && !busy)
            {
                Ruin(body, footprint, seed);
            }
            else if (level <= 0 && !busy)
            {
                Damaged(body, recipe, footprint, seed);
            }
            else if (level <= 0)
            {
                string piece = "Neutral/building_stage_A";
                Fit(ArtLibrary.Spawn(piece, body, Vector3.zero), footprint * 0.7f, ModelScale);
            }
            else if (id == BuildingId.RoyalCastle)
            {
                Castle(body, level, footprint);
            }
            else if (id == BuildingId.CityWalls)
            {
                Walls(body, stage, wide, footprint);
            }
            else
            {
                float grand = stage >= 6 ? 1.12f : 1f;
                var main = SpawnModel(recipe.Main, body, Vector3.zero);
                float s = FitModel(recipe.Main, main, footprint * (recipe.Annex != null && stage >= 4 ? 0.72f : 0.86f) * (Metric(recipe.Main) ? grand : 1f), ModelScale * grand);
                if (recipe.Annex != null && stage >= 4)
                {
                    main.transform.localPosition = new Vector3(footprint * 0.12f, 0f, footprint * 0.1f);
                    var annex = SpawnModel(recipe.Annex, body, new Vector3(-footprint * 0.32f, 0f, -footprint * 0.28f), 90f);
                    FitModel(recipe.Annex, annex, footprint * 0.38f, ModelScale * 0.6f);
                }
                if (id == BuildingId.Farm)
                {
                    // Fields spread across the plot; the windmill (turning sails) appears from stage 2.
                    main.transform.localPosition = Vector3.zero;
                    Fit(main, footprint * 0.95f, 99f);
                    if (stage >= 2)
                    {
                        var mill = SpawnModel(recipe.Annex, body, new Vector3(-footprint * 0.36f, 0f, footprint * 0.36f), 30f);
                        Fit(mill, footprint * 0.34f, 99f);
                    }
                }
                Yard(body, recipe, stage, footprint, seed);
                if (stage >= 3) Fences(body, footprint, stage >= 5);
                if (stage >= 5 && recipe.Towers == false && id != BuildingId.Watchtower && id != BuildingId.DefensiveTowers)
                {
                    var tower = SpawnModel("Castle/Castle_WatchTower", body, new Vector3(footprint * 0.4f, 0f, -footprint * 0.4f));
                    Fit(tower, footprint * 0.2f, 99f);
                }
                if (stage >= 6) Standards(body, footprint);
            }

            FitFootprint(root.transform, body, width * CityTerrain.Cell, height * CityTerrain.Cell);

            if (busy && level > 0 && !ghost)
            {
                // t87u: timber scaffolding hugging the hall, with a hoist (was the cartoon KayKit scaffold)
                var wb = ArtLibrary.LocalBounds(body.gameObject);
                var lb = new Bounds(root.transform.InverseTransformPoint(wb.center), wb.size);
                // t104u: poles, planks and the hoist reach ScaffoldReach past these extents; keep all of it inside the plot
                float sx = width * CityTerrain.Cell * 0.5f * FootprintFill - ScaffoldReach, sz = height * CityTerrain.Cell * 0.5f * FootprintFill - ScaffoldReach;
                lb.center = new Vector3(0f, lb.center.y, 0f);
                lb.extents = new Vector3(Mathf.Clamp(lb.extents.x, 0.4f, Mathf.Max(0.4f, sx)), lb.extents.y, Mathf.Clamp(lb.extents.z, 0.4f, Mathf.Max(0.4f, sz)));
                CityFx.Scaffold(root.transform, lb);
            }

            if (ghost)
            {
                ArtLibrary.Paint(root, ArtLibrary.Material("KayKitAtlasGhost"), false);
            }
            else if (!IsTile(kind))
            {
                Badge(root.transform, level, Height(root) + 0.5f, busy);
            }

            var collider = root.AddComponent<BoxCollider>();
            var bounds = ArtLibrary.LocalBounds(root);
            collider.size = new Vector3(width * CityTerrain.Cell * 0.92f, Mathf.Max(1.2f, bounds.size.y), height * CityTerrain.Cell * 0.92f);
            collider.center = new Vector3(0f, collider.size.y * 0.5f, 0f);
            return view;
        }

        /// <summary>
        /// The Royal Castle grows every level (t75u, shared rule CastleExterior.Form): a small house behind a low fence at
        /// level 1, a townhouse and palisade with wooden watchtowers, a manor, then the stone keep (Resources/Art/Castle,
        /// tools/build_castle.py, CC0 textures) gaining stone towers, a curtain wall, a gatehouse and at 26+ the great keep.
        /// </summary>
        private static void Castle(Transform body, int level, float footprint)
        {
            var form = CastleExterior.Form(level);
            bool stone = form.Hall.StartsWith("Castle/");
            var hall = SpawnModel(form.Hall, body, stone ? Vector3.zero : new Vector3(0f, 0f, -footprint * 0.05f));
            float k = Fit(hall, footprint * form.HallSize, 99f);
            if (form.Hall == "Castle/Castle_GreatKeep") k *= 13.1f / 16.9f; // pieces round the great keep keep the keep's scale
            if (!stone) k = footprint * 0.5f / 16.9f * 0.9f; // stone-piece scale a keep would have on this plot
            float r = footprint * 0.43f;

            if (form.Ring == 1)
            {
                // a low garden fence, open at the front
                Ring(body, "Neutral/fence_wood_straight", r * 0.62f, 0.38f, 2);
            }
            else if (form.Ring == 2) Ring(body, "Neutral/fence_wood_straight", r, 0.6f + 0.02f * Mathf.Min(level, 10), 2);
            else if (form.Ring == 3) StoneRing(body, r, k, form.Gatehouse);

            // cottages and sheds in the yard
            var annexSpots = new[] { new Vector3(-r * 0.62f, 0f, -r * 0.55f), new Vector3(r * 0.62f, 0f, -r * 0.6f) };
            for (int i = 0; i < form.Annexes && i < annexSpots.Length; i++)
            {
                var annex = SpawnModel(i == 0 ? "Estate/Low_AnnexGranary" : "Estate/Low_AnnexBunkhouse", body, annexSpots[i], 90f * (i + 1));
                Fit(annex, footprint * (stone ? 0.16f : 0.18f), 99f);
            }

            // wooden watchtowers on the back corners, then stone towers on the corners
            var corners = new[] { new Vector3(-r, 0f, -r), new Vector3(r, 0f, -r), new Vector3(-r, 0f, r), new Vector3(r, 0f, r) };
            for (int i = 0; i < form.WatchTowers; i++)
            {
                var wt = SpawnModel("building_tower_A_blue", body, corners[form.StoneTowers > 0 ? 2 + i : i] * 0.92f);
                Fit(wt, footprint * 0.15f, ModelScale * 0.7f);
            }
            for (int i = 0; i < form.StoneTowers; i++) CastleTower(body, corners[i], k);

            if (level >= 3)
            {
                Prop(body, "Props/barrel", new Vector3(r * 0.55f, 0f, r * 0.62f));
                Prop(body, "Props/crate_A_big", new Vector3(r * 0.7f, 0f, r * 0.45f));
            }
            if (level >= 8) Prop(body, "Props/weaponrack", new Vector3(-r * 0.6f, 0f, r * 0.66f), 90f);
            if (level <= 2) Prop(body, "Props/wheelbarrow", new Vector3(r * 0.45f, 0f, r * 0.4f), 30f);
            if (form.Banners) Standards(body, footprint * (stone ? 0.8f : 0.7f));
            if (form.Gatehouse)
            {
                var gate = SpawnModel("Castle/Castle_Gate", body, new Vector3(0f, 0f, r));
                gate.transform.localScale = Vector3.one * k;
            }
        }

        private static void CastleTower(Transform body, Vector3 at, float k)
        {
            var t = SpawnModel("Castle/Castle_Tower", body, at);
            t.transform.localScale = Vector3.one * k;
        }

        /// <summary>Stone curtain wall round the keep: three pieces a side, the front middle left open for the gate.</summary>
        private static void StoneRing(Transform body, float r, float k, bool gate)
        {
            const int perSide = 3;
            float seg = 2f * r / perSide;
            for (int side = 0; side < 4; side++)
            {
                float yaw = side * 90f;
                var dir = Quaternion.Euler(0f, yaw, 0f);
                for (int i = 0; i < perSide; i++)
                {
                    if (side == 0 && i == perSide / 2) continue; // gateway (gatehouse from stage 5)
                    var pos = dir * new Vector3(-r + seg * (i + 0.5f), 0f, r);
                    var w = SpawnModel("Castle/Castle_Wall", body, pos, yaw);
                    // the wall piece is 6 m long; stretch its length to the segment, keep the castle's stone scale for height
                    w.transform.localScale = new Vector3(seg / 6f * 1.04f, k, k);
                }
            }
        }

        private static void Walls(Transform body, int stage, float wide, float deep)
        {
            int segments = 2 + Mathf.Min(2, stage / 2);
            float seg = wide / segments;
            float k = Mathf.Min(deep * 0.5f / 5.8f, seg / 6f);
            for (int i = 0; i < segments; i++)
            {
                float x = -wide * 0.5f + seg * (i + 0.5f);
                bool gate = i == segments / 2;
                // t88u: the gate segment is the twin-drum Estate_Gatehouse (17.4 m wide with its own wall stubs)
                var w = SpawnModel(gate ? "Estate/Estate_Gatehouse" : "Castle/Castle_Wall", body, new Vector3(x, 0f, 0f));
                w.transform.localScale = gate ? Vector3.one * Mathf.Min(k, seg / 17.4f * 1.8f) : new Vector3(seg / 6f * 1.02f, k, k);
            }
            if (stage >= 3)
            {
                CastleTower(body, new Vector3(-wide * 0.5f, 0f, 0f), k * 0.8f);
                CastleTower(body, new Vector3(wide * 0.5f, 0f, 0f), k * 0.8f);
            }
            if (stage >= 5) Standards(body, deep);
        }

        private static void Yard(Transform body, Recipe recipe, int stage, float footprint, int seed)
        {
            if (stage < 2 || recipe.Yard == null) return;
            int count = Mathf.Min(recipe.Yard.Length, stage - 1);
            var spots = new[]
            {
                new Vector3(footprint * 0.38f, 0f, footprint * 0.38f),
                new Vector3(-footprint * 0.4f, 0f, footprint * 0.36f),
                new Vector3(footprint * 0.4f, 0f, -footprint * 0.05f)
            };
            for (int i = 0; i < count; i++)
            {
                var name = recipe.Yard[i];
                string folder = name.StartsWith("fence") ? "Neutral/" : name.StartsWith("trees") ? "Nature/" : "Props/";
                Prop(body, folder + name, spots[(i + seed) % spots.Length], (seed + i * 47) % 360);
            }
        }

        private static void Fences(Transform body, float footprint, bool stone)
        {
            float r = footprint * 0.48f;
            var piece = stone ? "Neutral/fence_stone_straight" : "Neutral/fence_wood_straight";
            // Back and side fences only, so the front of the hall stays readable.
            for (int side = 0; side < 4; side++)
            {
                if (side == 0) continue;
                float yaw = side * 90f;
                var dir = Quaternion.Euler(0f, yaw, 0f);
                for (int k = -1; k <= 1; k += 2)
                {
                    var pos = dir * new Vector3(k * r * 0.5f, 0f, r);
                    var f = ArtLibrary.Spawn(piece, body, pos, ModelScale * 0.75f, yaw + 90f);
                    // KayKit fence pieces are authored one unit off their pivot.
                    f.transform.localPosition = pos - (Quaternion.Euler(0f, yaw + 90f, 0f) * new Vector3(1f, 0f, 0f)) * (ModelScale * 0.75f);
                }
            }
        }

        private static void Ring(Transform body, string piece, float r, float scale, int gaps)
        {
            for (int side = 0; side < 4; side++)
            {
                float yaw = side * 90f;
                var dir = Quaternion.Euler(0f, yaw, 0f);
                for (int k = -1; k <= 1; k += 2)
                {
                    if (side == 0 && gaps > 0 && k == 1) continue;
                    var pos = dir * new Vector3(k * r * 0.5f, 0f, r);
                    float s = ModelScale * scale;
                    var f = ArtLibrary.Spawn(piece, body, pos, s, yaw + 90f);
                    f.transform.localPosition = pos - (Quaternion.Euler(0f, yaw + 90f, 0f) * new Vector3(1f, 0f, 0f)) * s;
                }
            }
        }

        private static void Corner(Transform body, string piece, float r, int[] corners, float scale)
        {
            var spots = new[] { new Vector3(r, 0f, r), new Vector3(-r, 0f, r), new Vector3(r, 0f, -r), new Vector3(-r, 0f, -r) };
            foreach (var c in corners)
            {
                var t = ArtLibrary.Spawn(piece, body, spots[c], ModelScale * scale, 180f);
            }
        }

        private static void Standards(Transform body, float footprint)
        {
            var spots = new[] { new Vector3(footprint * 0.46f, 0f, footprint * 0.46f), new Vector3(-footprint * 0.46f, 0f, footprint * 0.46f) };
            foreach (var p in spots)
            {
                var flag = ArtLibrary.Spawn("Props/flag_blue", body, p, ModelScale * 2.2f, 90f);
            }
        }

        private static void Prop(Transform body, string path, Vector3 pos, float yaw = 0f)
        {
            ArtLibrary.Spawn(path, body, pos, ModelScale * 1.3f, yaw);
        }

        /// <summary>
        /// t104u: shrinks (never grows) the whole model about the plot centre until its ground-plane (XZ) bounds sit inside
        /// the footprint's <paramref name="sizeX"/> x <paramref name="sizeZ"/> metres times <see cref="FootprintFill"/>.
        /// </summary>
        public static void FitFootprint(Transform root, Transform body, float sizeX, float sizeZ)
        {
            var b = GroundBounds(root, body);
            if (b.size == Vector3.zero) return;
            float hx = sizeX * 0.5f * FootprintFill, hz = sizeZ * 0.5f * FootprintFill;
            float ex = Mathf.Max(Mathf.Abs(b.min.x), Mathf.Abs(b.max.x)), ez = Mathf.Max(Mathf.Abs(b.min.z), Mathf.Abs(b.max.z));
            float k = Mathf.Min(1f, Mathf.Min(ex > 0.0001f ? hx / ex : 1f, ez > 0.0001f ? hz / ez : 1f));
            if (k < 1f) body.localScale = body.localScale * k;
        }

        /// <summary>The XZ bounds (in the root's local space, y ignored) of every mesh under <paramref name="body"/>.</summary>
        public static Bounds GroundBounds(Transform root, Transform body)
        {
            bool any = false;
            var result = new Bounds();
            foreach (var mf in body.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.GetComponent<TMPro.TMP_Text>() != null) continue;
                var mb = mf.sharedMesh.bounds;
                var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                // a spinning part (sails, wheels, flags) sweeps a circle round its pivot: count the whole sweep
                Transform spin = mf.transform;
                while (spin != null && spin != body && !spin.name.StartsWith("Spin_")) spin = spin.parent;
                bool spins = spin != null && spin != body;
                Vector3 pivot = spins ? root.InverseTransformPoint(spin.position) : Vector3.zero;
                float sweep = 0f;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = m.MultiplyPoint3x4(c);
                    if (spins) sweep = Mathf.Max(sweep, Vector3.Distance(p, pivot));
                    if (!any) { result = new Bounds(p, Vector3.zero); any = true; }
                    else result.Encapsulate(p);
                }
                if (spins)
                {
                    result.Encapsulate(pivot + new Vector3(sweep, 0f, sweep));
                    result.Encapsulate(pivot - new Vector3(sweep, 0f, sweep));
                }
            }
            foreach (var sk in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var wb = sk.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = root.InverseTransformPoint(c);
                    if (!any) { result = new Bounds(p, Vector3.zero); any = true; }
                    else result.Encapsulate(p);
                }
            }
            return result;
        }

        /// <summary>Scales a model to the shared kit scale, shrinking it only when it would overflow its plot.</summary>
        private static float Fit(GameObject go, float maxExtent, float scale)
        {
            go.transform.localScale = Vector3.one;
            var b = ArtLibrary.LocalBounds(go);
            float extent = Mathf.Max(b.size.x, b.size.z);
            float s = extent > 0.001f ? Mathf.Min(scale, maxExtent / extent) : scale;
            go.transform.localScale = Vector3.one * s;
            return s;
        }

        private static float Height(GameObject root)
        {
            var b = ArtLibrary.LocalBounds(root);
            return b.max.y - root.transform.position.y;
        }

        /// <summary>A new lord's keep at level 0: broken wall stumps and a burned-down tower in a field of rubble,
        /// from the same stone castle kit the repaired keep uses (t68u: everyone starts at level 0).</summary>
        private static void Ruin(Transform body, float footprint, int seed)
        {
            var tower = SpawnModel("Castle/Castle_Tower", body, new Vector3(-footprint * 0.18f, 0f, footprint * 0.12f));
            Fit(tower, footprint * 0.3f, 99f);
            tower.transform.localScale = Vector3.Scale(tower.transform.localScale, new Vector3(1f, 0.42f, 1f));
            for (int i = 0; i < 3; i++)
            {
                float a = 35f + i * 105f;
                var wall = SpawnModel("Castle/Castle_Wall", body, Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, footprint * 0.3f), a + 90f);
                Fit(wall, footprint * (0.34f - i * 0.05f), 99f);
                wall.transform.localScale = Vector3.Scale(wall.transform.localScale, new Vector3(1f, 0.3f + 0.12f * (i % 2), 1f));
                wall.transform.localRotation *= Quaternion.Euler(0f, 0f, i == 1 ? 7f : -4f);
            }
            for (int i = 0; i < 6; i++)
            {
                float a = i * 61f + (seed % 40);
                var rubble = ArtLibrary.Spawn("Props/resource_stone", body, Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, footprint * (0.12f + 0.06f * (i % 3))), 1f, a);
                Fit(rubble, footprint * (0.09f + 0.02f * (i % 2)), 99f);
            }
            var logs = ArtLibrary.Spawn("Props/resource_lumber", body, new Vector3(footprint * 0.28f, 0f, -footprint * 0.22f), 1f, 20f);
            Fit(logs, footprint * 0.14f, 99f);
        }

        /// <summary>M11: a new city's burned farm or roofless cottage: the hall's own model, sagging, scorched and
        /// half sunk, with fallen stones and timber round it; repaired it becomes the normal level-1 hall.</summary>
        private static void Damaged(Transform body, Recipe recipe, float footprint, int seed)
        {
            var main = SpawnModel(recipe.Main, body, Vector3.zero);
            FitModel(recipe.Main, main, footprint * 0.8f, ModelScale);
            main.transform.localScale = Vector3.Scale(main.transform.localScale, new Vector3(1f, 0.62f, 1f));
            main.transform.localRotation *= Quaternion.Euler(4f, 0f, -6f);
            main.transform.localPosition = new Vector3(0f, -0.15f, 0f);
            // soot: darken every part through a property block (the shared materials stay untouched)
            var block = new MaterialPropertyBlock();
            foreach (var r in main.GetComponentsInChildren<Renderer>())
            {
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", new Color(0.42f, 0.38f, 0.34f, 1f));
                r.SetPropertyBlock(block);
            }
            for (int i = 0; i < 4; i++)
            {
                float a = i * 83f + (seed % 50);
                var rubble = ArtLibrary.Spawn("Props/resource_stone", body, Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, footprint * (0.32f + 0.05f * (i % 2))), 1f, a);
                Fit(rubble, footprint * 0.12f, 99f);
            }
            var logs = ArtLibrary.Spawn("Props/resource_lumber", body, new Vector3(-footprint * 0.3f, 0f, footprint * 0.28f), 1f, 64f);
            Fit(logs, footprint * 0.18f, 99f);
        }

        private static void Badge(Transform root, int level, float y, bool busy)
        {
            var badge = new GameObject("Level badge");
            badge.transform.SetParent(root, false);
            badge.transform.localPosition = new Vector3(0f, y, 0f);
            var text = badge.AddComponent<TextMeshPro>();
            text.font = UiSkin.TitleFont;
            text.text = busy ? "<color=#F4C766>Lv " + level + "</color> <size=60%>BUILDING</size>"
                : level == 0 ? "<color=#E8835A>DAMAGED</color>" : "Lv " + level;
            text.fontSize = 6f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(1f, 0.88f, 0.55f);
            text.outlineWidth = 0.25f;
            text.outlineColor = new Color32(30, 20, 10, 255);
            text.rectTransform.sizeDelta = new Vector2(8f, 2f);
            text.fontStyle = FontStyles.Bold;
            badge.AddComponent<Billboard>();
        }

        /// <summary>Quaternius Medieval Village houses are in metres and face -Z; the KayKit halls face the camera at FacingYaw.</summary>
        public static float VillageYaw = 180f;

        private static GameObject SpawnModel(string model, Transform parent, Vector3 pos, float yaw = 0f)
        {
            bool village = Metric(model);
            var go = ArtLibrary.Spawn(Path(model), parent, pos, 1f, yaw + (village ? VillageYaw : 0f), village ? null : "KayKitAtlas");
            if (model.StartsWith("Estate/")) Spinner.Attach(go);
            return go;
        }

        private static float FitModel(string model, GameObject go, float maxExtent, float scale)
        {
            // village houses are built in real metres, so only the plot size limits them
            return Fit(go, maxExtent, Metric(model) ? 99f : scale);
        }

        /// <summary>Models built in real metres in Blender (village houses, the castle kit, the estate halls).</summary>
        private static bool Metric(string model) => model.StartsWith("Village/") || model.StartsWith("Castle/") || model.StartsWith("Estate/");

        private static string Path(string model)
        {
            if (Metric(model)) return model;
            if (model.StartsWith("building_grain") || model.StartsWith("wall_") || model.StartsWith("fence_") || model.StartsWith("building_scaffolding")) return "Neutral/" + model;
            return "Buildings/" + model;
        }

        private static int Hash(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            int h = 17;
            for (int i = 0; i < s.Length; i++) h = h * 31 + s[i];
            return h & 0x7fffffff;
        }
    }

    /// <summary>Keeps world-space labels facing the camera.</summary>
    public sealed class Billboard : MonoBehaviour
    {
        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position, Vector3.up);
            float d = Vector3.Distance(transform.position, cam.transform.position);
            transform.localScale = Vector3.one * Mathf.Clamp(d / 40f, 0.6f, 2.2f) / Mathf.Max(0.0001f, transform.parent != null ? transform.parent.lossyScale.x : 1f);
        }
    }
}
