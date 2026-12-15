namespace StatuteCity.Core
{
    /// <summary>The single PRNG of the core (spec 3). No other random source is allowed.</summary>
    public sealed class SplitMix64
    {
        private ulong _state;

        public SplitMix64(ulong seed)
        {
            _state = seed;
        }

        public ulong State
        {
            get { return _state; }
        }

        public ulong Next()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15UL;
                ulong z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>Uniform-ish integer in [0, bound). bound must be positive. Uses modulo (bias is accepted and fixed).</summary>
        public long NextBelow(long bound)
        {
            if (bound <= 0) return 0;
            return (long)(Next() % (ulong)bound);
        }
    }
}
