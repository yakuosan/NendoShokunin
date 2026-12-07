namespace Nendo.Core
{
    /// <summary>シードを固定できる乱数（xorshift32）。UnityEngine.Random は使わない（設計 10）。</summary>
    public sealed class Rng
    {
        uint state;

        public Rng(uint seed)
        {
            state = seed == 0 ? 0x9E3779B9u : seed;
        }

        public uint NextUInt()
        {
            uint x = state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            state = x;
            return x;
        }

        /// <summary>0 以上 1 未満。</summary>
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        /// <summary>min 以上 max 未満。</summary>
        public int Range(int min, int max) => max <= min ? min : min + (int)(NextUInt() % (uint)(max - min));

        public float Range(float min, float max) => min + (max - min) * NextFloat();
    }
}
