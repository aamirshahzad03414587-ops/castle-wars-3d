namespace CastleWars.Simulation
{
    /// <summary>
    /// Mulberry32 and FNV-1a, ported from the live game's shared/src/rng.ts.
    /// JavaScript bitwise operations are signed 32-bit; these helpers match them,
    /// including Math.imul, so a seed produces the same sequence everywhere.
    /// </summary>
    public static class Rng
    {
        public static int NextMulberryState(int state, out double value)
        {
            int a = unchecked(state + 0x6D2B79F5);
            int t = unchecked((a ^ (int)((uint)a >> 15)) * (1 | a));
            int mixed = unchecked((t ^ (int)((uint)t >> 7)) * (61 | t));
            int folded = unchecked((t + mixed) ^ t);
            uint bits = (uint)(folded ^ (int)((uint)folded >> 14));
            value = bits / 4294967296.0;
            return a;
        }

        public static double[] Sequence(int seed, int count)
        {
            var values = new double[count];
            int state = seed;
            for (int i = 0; i < count; i++)
            {
                double value;
                state = NextMulberryState(state, out value);
                values[i] = value;
            }
            return values;
        }

        /// <summary>The index-th value of the Mulberry32 stream for a seed, in [0, 1).</summary>
        public static double Unit(int seed, int index)
        {
            int state = unchecked(seed ^ (index * 0x5bd1e995));
            double value;
            NextMulberryState(state, out value);
            NextMulberryState(unchecked(state + 1), out double second);
            return (value + second) % 1.0;
        }

        /// <summary>FNV-1a, returned as a uint32 the way the live game's hashString does.</summary>
        public static uint HashString(string input)
        {
            int h = unchecked((int)2166136261);
            if (input == null)
            {
                input = string.Empty;
            }
            for (int i = 0; i < input.Length; i++)
            {
                h ^= input[i];
                h = unchecked(h * 16777619);
            }
            return unchecked((uint)h);
        }
    }
}
