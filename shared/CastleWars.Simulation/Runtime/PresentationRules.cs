using System;

namespace CastleWars.Simulation
{
    public enum ZoomBand
    {
        CloseUp = 0,
        City = 1,
        Region = 2,
        World = 3
    }

    /// <summary>
    /// Camera distances shared so the client and the tests agree on the four bands.
    /// The world band is an altitude. It does not load a map of other castles.
    /// </summary>
    public static class ZoomBands
    {
        public const float CloseUpDefault = 16f;
        public const float CityDefault = 42f;
        public const float RegionDefault = 110f;
        public const float WorldDefault = 280f;

        public static ZoomBand FromDistance(float distance)
        {
            if (distance < 24f) return ZoomBand.CloseUp;
            if (distance < 75f) return ZoomBand.City;
            if (distance < 190f) return ZoomBand.Region;
            return ZoomBand.World;
        }

        public static float DefaultDistance(ZoomBand band)
        {
            switch (band)
            {
                case ZoomBand.CloseUp: return CloseUpDefault;
                case ZoomBand.City: return CityDefault;
                case ZoomBand.Region: return RegionDefault;
                default: return WorldDefault;
            }
        }
    }

    public readonly struct DayNightSample
    {
        public readonly float Phase;
        public readonly float SunPitchDegrees;
        public readonly float SunIntensity;
        public readonly float AmbientR;
        public readonly float AmbientG;
        public readonly float AmbientB;
        public readonly bool IsNight;

        public DayNightSample(float phase, float sunPitchDegrees, float sunIntensity, float ambientR, float ambientG, float ambientB, bool isNight)
        {
            Phase = phase;
            SunPitchDegrees = sunPitchDegrees;
            SunIntensity = sunIntensity;
            AmbientR = ambientR;
            AmbientG = ambientG;
            AmbientB = ambientB;
            IsNight = isNight;
        }
    }

    /// <summary>
    /// Phase 0 and 1 are midnight. Phase 0.5 is noon.
    /// The client applies the sample to a directional light. This type has no Unity dependency.
    /// </summary>
    public static class DayNightMath
    {
        public static DayNightSample Evaluate(float phase)
        {
            float wrapped = phase - (float)Math.Floor(phase);
            if (wrapped < 0f) wrapped += 1f;
            double angle = wrapped * Math.PI * 2.0 - Math.PI / 2.0;
            float height = (float)Math.Sin(angle);
            float pitch = height * 80f;
            float intensity = Math.Max(0.04f, height);
            bool night = height < 0.05f;
            float day = Math.Max(0f, height);
            float r = 0.18f + day * 0.78f;
            float g = 0.20f + day * 0.62f;
            float b = 0.32f + day * 0.40f;
            if (wrapped > 0.20f && wrapped < 0.32f)
            {
                r += 0.15f;
                b *= 0.85f;
            }
            if (wrapped > 0.68f && wrapped < 0.80f)
            {
                r += 0.18f;
                g *= 0.75f;
            }
            return new DayNightSample(wrapped, pitch, intensity, Clamp01(r), Clamp01(g), Clamp01(b), night);
        }

        private static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }

    public enum GraphicsPreset
    {
        Low = 0,
        Medium = 1,
        High = 2,
        Ultra = 3
    }

    public sealed class GraphicsPresetSpec
    {
        public GraphicsPreset Preset { get; set; }
        public int TargetFps { get; set; }
        public float LodBias { get; set; }
        public bool Shadows { get; set; }
        public int PixelLights { get; set; }
        public float ShadowDistance { get; set; }
        public int AntiAliasing { get; set; }
        public int TextureLimit { get; set; }
    }

    public static class GraphicsPresets
    {
        public static GraphicsPresetSpec Get(GraphicsPreset preset)
        {
            switch (preset)
            {
                case GraphicsPreset.Low:
                    return Make(preset, 30, 0.65f, false, 1, 20f, 0, 2);
                case GraphicsPreset.Medium:
                    return Make(preset, 30, 1.00f, true, 2, 40f, 0, 1);
                case GraphicsPreset.High:
                    return Make(preset, 60, 1.40f, true, 3, 70f, 2, 0);
                default:
                    return Make(preset, 60, 2.00f, true, 4, 120f, 4, 0);
            }
        }

        private static GraphicsPresetSpec Make(GraphicsPreset preset, int fps, float lod, bool shadows, int lights, float shadowDistance, int aa, int textureLimit)
        {
            return new GraphicsPresetSpec
            {
                Preset = preset,
                TargetFps = fps,
                LodBias = lod,
                Shadows = shadows,
                PixelLights = lights,
                ShadowDistance = shadowDistance,
                AntiAliasing = aa,
                TextureLimit = textureLimit
            };
        }
    }

    /// <summary>
    /// Fixed market quotes. Temporary rates. There is no trade endpoint, so a player cannot exchange stock.
    /// </summary>
    public static class MarketQuotes
    {
        public const decimal Fee = 0.10m;

        public static bool TrySellForGold(ResourceId resource, decimal amount, out decimal goldOut, out string code)
        {
            goldOut = 0m;
            if (amount <= 0m)
            {
                code = "bad_amount";
                return false;
            }
            decimal rate;
            if (!Rate(resource, out rate))
            {
                code = "not_tradable";
                return false;
            }
            decimal gross = decimal.Round(amount * rate, 2, MidpointRounding.AwayFromZero);
            goldOut = decimal.Round(gross * (1m - Fee), 2, MidpointRounding.AwayFromZero);
            code = string.Empty;
            return true;
        }

        public static bool Rate(ResourceId resource, out decimal goldPerUnit)
        {
            switch (resource)
            {
                case ResourceId.Food: goldPerUnit = 0.25m; return true;
                case ResourceId.Lumber: goldPerUnit = 0.40m; return true;
                case ResourceId.Stone: goldPerUnit = 0.55m; return true;
                case ResourceId.Ore: goldPerUnit = 0.90m; return true;
                case ResourceId.Steel: goldPerUnit = 1.40m; return true;
                case ResourceId.Horses: goldPerUnit = 2.00m; return true;
                default:
                    goldPerUnit = 0m;
                    return false;
            }
        }
    }
}
