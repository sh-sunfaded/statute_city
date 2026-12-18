namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// Hash-deterministic random numbers for the terrain model layout (ported from the previous game's
    /// domain/Prng.ts: FNV-1a string hash and mulberry32). Presentation only: never read by the deterministic core.
    /// </summary>
    public static class DioramaPrng
    {
        private const uint Increment = 0x6d2b79f5u;
        private const uint FnvOffset = 0x811c9dc5u;
        private const uint FnvPrime = 0x01000193u;

        public static uint HashString(string text)
        {
            uint hash = FnvOffset;
            if (text != null)
            {
                for (int i = 0; i < text.Length; i++)
                {
                    hash ^= text[i];
                    hash = unchecked(hash * FnvPrime);
                }
            }
            return hash;
        }

        /// <summary>mulberry32: a uniform value in [0, 1) and the advanced state.</summary>
        public static double NextUnit(ref uint state)
        {
            uint next = unchecked(state + Increment);
            uint t = next;
            t = unchecked((t ^ (t >> 15)) * (t | 1u));
            t ^= unchecked(t + (t ^ (t >> 7)) * (t | 61u));
            double value = unchecked(t ^ (t >> 14)) / 4294967296.0;
            state = next;
            return value;
        }

        public static float NextFloat(ref uint state)
        {
            return (float)NextUnit(ref state);
        }

        /// <summary>An independent stream seeded from <paramref name="seed"/> and a salt.</summary>
        public static uint DeriveSeed(uint seed, int salt)
        {
            uint state = unchecked(seed ^ ((uint)(salt + 1) * Increment));
            double value = NextUnit(ref state);
            return (uint)System.Math.Floor(value * 4294967296.0);
        }

        public static float Range(ref uint state, float lo, float hi)
        {
            return lo + (hi - lo) * NextFloat(ref state);
        }

        public static uint SeedFor(string text)
        {
            return HashString(text);
        }
    }
}
