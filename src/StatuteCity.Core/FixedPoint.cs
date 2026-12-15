namespace StatuteCity.Core
{
    /// <summary>Fixed-point helpers. All real values are integers scaled by SCALE = 1000.</summary>
    public static class FixedPoint
    {
        public const int Scale = 1000;

        public static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static long Clamp(long value, long min, long max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static int Abs(int value)
        {
            return value < 0 ? -value : value;
        }

        /// <summary>a * b / Scale with C# integer division (truncation toward zero, fixed by spec 6.5).</summary>
        public static int Mul(int a, int b)
        {
            return (int)(((long)a * b) / Scale);
        }
    }
}
