namespace StatuteCity.Core
{
    /// <summary>Fixed design constants (spec 1). Tunable values live in balance.json instead.</summary>
    public static class Constants
    {
        public const int Scale = FixedPoint.Scale;
        public const int AxisCount = 16;
        public const int ZoneCount = 3;
        public const int Gamma = 900;
        public const int DeltaClip = 300;
        public const int WeightMin = -1000;
        public const int WeightMax = 1000;
        public const int HierarchyMin = 1;
        public const int HierarchyMax = 3;
        public const int HierarchyDefault = 1;
        public const int SunsetMin = 2;
        public const int SunsetMax = 10;
        public const int AmbiguityMin = 0;
        public const int AmbiguityMax = 1000;
        public const int AmbiguityDefault = 0;
        public const int FirstTurn = 1;
        public const int NoAxis = -1;
    }
}
