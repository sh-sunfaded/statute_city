namespace StatuteCity.Core
{
    /// <summary>
    /// Structural constants of the medieval-city core (design v1.0, plan A). These are fixed shape constants only;
    /// gameplay numbers live in MedievalCoreData (A-test fixtures until C1 approves production data).
    /// </summary>
    public static class MedievalConstants
    {
        public const string RulesetId = "medieval-city-v1";
        public const int StateVersion = 2;
        public const int AxisCount = 16;
        public const int DistrictCount = 8;
        public const int ParcelsPerDistrict = 48;
        public const int TotalParcels = DistrictCount * ParcelsPerDistrict;   // 384
        public const int TurnLimit = 20;
        public const int InitialBuildingCount = 240;
        public const int MaxBuildingCount = 384;
        public const int InitialEmptyParcels = TotalParcels - InitialBuildingCount;   // 144
        public const int FirstTurn = 1;
        public const int NoAxis = -1;

        public const int ParcelCols = 8;
        public const int ParcelRows = 6;
        public const int DistrictCols = 4;
        public const int DistrictRows = 2;
        public const int Levels = 3;

        public const int Scale = FixedPoint.Scale;
        public const int WeightMin = -1000;
        public const int WeightMax = 1000;
        public const int HierarchyMin = 1;
        public const int HierarchyMax = 3;
        public const int HierarchyDefault = 1;
        public const int SunsetMin = 2;
        public const int SunsetMax = 10;
        public const int AmbiguityMin = 0;
        public const int AmbiguityMax = 1000;
        public const int ConditionMax = 1000;
        public const int QualityMax = 1000;
        public const int MarketNodeId = 1;   // index into the approved district order (see fixture)
    }
}
