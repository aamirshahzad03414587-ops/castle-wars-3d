using System;
using System.Collections.Generic;

namespace CastleWars.Simulation
{
    /// <summary>
    /// Box list for a temporary building. Unity instantiates these boxes.
    /// The preview renderer draws the same list. Y is the base, not the center.
    /// </summary>
    public readonly struct MeshBox
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;
        public readonly float Width;
        public readonly float Height;
        public readonly float Depth;
        public readonly float R;
        public readonly float G;
        public readonly float B;

        public MeshBox(float x, float y, float z, float width, float height, float depth, float r, float g, float b)
        {
            X = x;
            Y = y;
            Z = z;
            Width = width;
            Height = height;
            Depth = depth;
            R = r;
            G = g;
            B = b;
        }
    }

    public static class MeshRecipes
    {
        public const string Label = "TEMPORARY procedural boxes. Not gameplay.";

        public static IReadOnlyList<MeshBox> Boxes(string kind, int stage, int footprintWidth, int footprintHeight)
        {
            if (stage < 1) stage = 1;
            var list = new List<MeshBox>();
            switch (kind)
            {
                case "RoyalCastle": Castle(list, stage, footprintWidth, footprintHeight); break;
                case "Farm": Farm(list, stage, footprintWidth, footprintHeight); break;
                case "LumberMill": Mill(list, stage); break;
                case "StoneQuarry": Quarry(list, stage); break;
                case "IronMine": Mine(list, stage, false); break;
                case "GoldMine": Mine(list, stage, true); break;
                case "Warehouse": Warehouse(list, stage); break;
                default:
                    list.Add(new MeshBox(0f, 0f, 0f, Math.Max(1.2f, footprintWidth), 0.8f + stage * 0.15f, Math.Max(1.2f, footprintHeight), 0.33f, 0.30f, 0.28f));
                    break;
            }
            return list;
        }

        private static void Castle(List<MeshBox> list, int stage, int width, int height)
        {
            float h = 1.4f + stage * 0.45f;
            list.Add(new MeshBox(0f, 0f, 0f, width * 1.15f, h, height * 1.15f, 0.45f, 0.40f, 0.36f));
            float tower = h + 0.8f + stage * 0.25f;
            float cx = width * 0.42f;
            float cz = height * 0.42f;
            list.Add(new MeshBox(-cx, 0f, -cz, 0.7f, tower, 0.7f, 0.38f, 0.34f, 0.32f));
            list.Add(new MeshBox(cx, 0f, -cz, 0.7f, tower, 0.7f, 0.38f, 0.34f, 0.32f));
            list.Add(new MeshBox(-cx, 0f, cz, 0.7f, tower, 0.7f, 0.38f, 0.34f, 0.32f));
            list.Add(new MeshBox(cx, 0f, cz, 0.7f, tower, 0.7f, 0.38f, 0.34f, 0.32f));
            if (stage >= 3) list.Add(new MeshBox(0f, h, 0f, 1.1f, 0.9f + stage * 0.2f, 1.1f, 0.55f, 0.28f, 0.22f));
            if (stage >= 5) list.Add(new MeshBox(0f, tower + 0.2f, 0f, 0.5f, 0.7f, 0.5f, 0.78f, 0.64f, 0.32f));
        }

        private static void Farm(List<MeshBox> list, int stage, int width, int height)
        {
            list.Add(new MeshBox(0f, 0.05f, 0.4f, width * 1.3f, 0.12f, height * 0.9f, 0.45f, 0.55f, 0.22f));
            list.Add(new MeshBox(-0.6f, 0f, -0.5f, 1.4f, 1.1f + stage * 0.12f, 1.1f, 0.55f, 0.32f, 0.18f));
            list.Add(new MeshBox(0.7f, 0f, -0.2f, 0.7f, 1.6f + stage * 0.2f, 0.7f, 0.62f, 0.58f, 0.48f));
            if (stage >= 4) list.Add(new MeshBox(0.2f, 0f, 0.8f, 1.6f, 0.4f, 0.8f, 0.62f, 0.48f, 0.22f));
        }

        private static void Mill(List<MeshBox> list, int stage)
        {
            list.Add(new MeshBox(0f, 0f, 0f, 1.8f, 1.2f + stage * 0.1f, 1.3f, 0.48f, 0.36f, 0.24f));
            list.Add(new MeshBox(0f, 1.3f, 0f, 2.2f, 0.18f, 1.6f, 0.42f, 0.22f, 0.16f));
            for (int i = 0; i < stage; i++)
            {
                list.Add(new MeshBox(1.2f, 0.18f + i * 0.22f, 0.2f, 0.9f, 0.18f, 0.28f, 0.52f, 0.34f, 0.18f));
            }
        }

        private static void Quarry(List<MeshBox> list, int stage)
        {
            list.Add(new MeshBox(0f, -0.15f, 0f, 2.2f, 0.3f, 2.2f, 0.55f, 0.54f, 0.50f));
            list.Add(new MeshBox(-0.4f, 0.2f, 0.3f, 0.7f, 0.5f + stage * 0.08f, 0.6f, 0.62f, 0.62f, 0.58f));
            list.Add(new MeshBox(0.5f, 0.15f, -0.3f, 0.5f, 0.35f + stage * 0.06f, 0.5f, 0.48f, 0.48f, 0.46f));
            if (stage >= 3) list.Add(new MeshBox(0.8f, 0.4f, 0.5f, 0.4f, 0.5f, 0.4f, 0.70f, 0.70f, 0.66f));
        }

        private static void Mine(List<MeshBox> list, int stage, bool gold)
        {
            float rr = gold ? 0.42f : 0.28f;
            float rg = gold ? 0.36f : 0.30f;
            float rb = gold ? 0.22f : 0.33f;
            float or_ = gold ? 0.82f : 0.45f;
            float og = gold ? 0.66f : 0.38f;
            float ob = gold ? 0.22f : 0.36f;
            list.Add(new MeshBox(0f, 0.4f, 0.2f, 2.1f, 1.1f + stage * 0.08f, 1.6f, rr, rg, rb));
            list.Add(new MeshBox(0f, 0.35f, -0.7f, 0.8f, 0.7f, 0.4f, 0.08f, 0.08f, 0.08f));
            int nuggets = stage < 4 ? stage : 4;
            for (int i = 0; i < nuggets; i++)
            {
                list.Add(new MeshBox(-0.6f + i * 0.35f, 0.15f, 0.9f, 0.22f, 0.22f, 0.22f, or_, og, ob));
            }
        }

        private static void Warehouse(List<MeshBox> list, int stage)
        {
            float h = 1.3f + stage * 0.18f;
            list.Add(new MeshBox(0f, 0f, 0f, 2.4f, h, 1.8f, 0.40f, 0.36f, 0.32f));
            list.Add(new MeshBox(0f, h * 0.5f + 0.15f, 0f, 2.6f, 0.28f, 2.0f, 0.32f, 0.22f, 0.16f));
            list.Add(new MeshBox(0f, 0.4f, -0.9f, 0.6f, 0.9f, 0.08f, 0.25f, 0.18f, 0.12f));
            if (stage >= 4) list.Add(new MeshBox(0.9f, 0f, 0f, 0.5f, h * 0.7f, 1.2f, 0.36f, 0.33f, 0.30f));
        }
    }
}
