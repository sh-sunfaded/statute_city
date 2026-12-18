using System.Collections.Generic;
using StatuteCity.Core;
using Xunit;

namespace StatuteCity.Core.Tests
{
    public class MedievalModelTests
    {
        [Fact]
        public void InitialConstants_MatchApprovedShape()
        {
            Assert.Equal("medieval-city-v1", MedievalConstants.RulesetId);
            Assert.Equal(2, MedievalConstants.StateVersion);
            Assert.Equal(16, MedievalConstants.AxisCount);
            Assert.Equal(8, MedievalConstants.DistrictCount);
            Assert.Equal(48, MedievalConstants.ParcelsPerDistrict);
            Assert.Equal(384, MedievalConstants.TotalParcels);
            Assert.Equal(20, MedievalConstants.TurnLimit);
            Assert.Equal(240, MedievalConstants.InitialBuildingCount);
            Assert.Equal(384, MedievalConstants.MaxBuildingCount);
            Assert.Equal(144, MedievalConstants.InitialEmptyParcels);
            // The legacy constants stay untouched.
            Assert.Equal(16, Constants.AxisCount);
            Assert.Equal(3, Constants.ZoneCount);

            var s = new MedievalState();
            Assert.Equal(MedievalConstants.RulesetId, s.RulesetId);
            Assert.Equal(MedievalConstants.StateVersion, s.StateVersion);
            Assert.Equal(MedievalConstants.AxisCount, s.W.Length);
        }

        [Fact]
        public void Clone_DoesNotShareMutableCollections()
        {
            var state = new MedievalState
            {
                Seed = 7,
                Turn = 3,
                W = new int[MedievalConstants.AxisCount],
                Treasury = 500,
            };
            state.W[2] = 123;
            state.Statutes.Add(new Statute { Id = "s1-1", RawText = "テスト", IsValid = true });
            var district = new MedievalDistrict
            {
                Id = "castle",
                Name = "城下",
                InitialRole = "administration",
                Role = "administration",
                Axis = 0,
                ParcelCount = 48,
            };
            district.BuildingTemplates.Add(new MedievalBuildingTemplate { Type = "barracks", Material = "stone", Use = "civic" });
            state.Districts.Add(district);
            state.Parcels.Add(new MedievalParcel { Id = "castle/p00-00", DistrictId = "castle", Col = 0, Row = 0, BuildingId = "b1" });
            state.Buildings.Add(new MedievalBuilding
            {
                Id = "castle/castle/p00-00/barracks",
                DistrictId = "castle",
                ParcelId = "castle/p00-00",
                Type = "barracks",
                Material = "stone",
                Use = "civic",
                BuiltTurn = 1,
                Condition = 1000,
            });
            state.Roads.Add(new MedievalRoadEdge { Id = "road/a/b", From = "a", To = "b", Distance = 10, Capacity = 100 });
            var water = new MedievalWaterNode { Id = "water/river/0", DistrictId = "castle", Kind = "channel" };
            water.Upstream.Add("water/well/0");
            state.WaterNodes.Add(water);
            var networkDistrict = new MedievalDistrictNetworkState { DistrictId = "castle", RoadConnected = true, RoadDistance = 5 };
            state.Network.Districts.Add(networkDistrict);
            state.Disasters.Add(new MedievalDisasterRecord { Turn = 2, Kind = "fire", DistrictId = "castle", ParcelId = "castle/p00-00", BuildingId = "b1" });
            state.Repairs.Add(new MedievalRepairRecord { Turn = 2, BuildingId = "b1", DistrictId = "castle", Cost = 10, RestoredTo = 800 });
            state.Causality.Add(new MedievalCausalRecord { Turn = 2, Kind = "network", Cause = "s1-1", Outcome = "roadBlocked:road/a/b", Axis = 4, Value = 1 });

            MedievalState clone = state.Clone();

            // Mutate every mutable thing in the clone.
            clone.W[2] = 999;
            clone.Statutes[0].RawText = "変更";
            clone.Districts[0].Name = "変更";
            clone.Districts[0].BuildingTemplates[0].Type = "changed";
            clone.Parcels[0].BuildingId = null;
            clone.Buildings[0].Condition = 1;
            clone.Roads[0].Blocked = true;
            clone.WaterNodes[0].Upstream.Add("extra");
            clone.WaterNodes[0].WaterAmount = 77;
            clone.Network.Districts[0].RoadDistance = 99;
            clone.Disasters[0].Kind = "flood";
            clone.Repairs[0].Cost = 99;
            clone.Causality[0].Outcome = "changed";
            clone.Treasury = 1;

            Assert.Equal(123, state.W[2]);
            Assert.Equal("テスト", state.Statutes[0].RawText);
            Assert.Equal("城下", state.Districts[0].Name);
            Assert.Equal("barracks", state.Districts[0].BuildingTemplates[0].Type);
            Assert.Equal("b1", state.Parcels[0].BuildingId);
            Assert.Equal(1000, state.Buildings[0].Condition);
            Assert.False(state.Roads[0].Blocked);
            Assert.Single(state.WaterNodes[0].Upstream);
            Assert.Equal(0, state.WaterNodes[0].WaterAmount);
            Assert.Equal(5, state.Network.Districts[0].RoadDistance);
            Assert.Equal("fire", state.Disasters[0].Kind);
            Assert.Equal(10, state.Repairs[0].Cost);
            Assert.Equal("roadBlocked:road/a/b", state.Causality[0].Outcome);
            Assert.Equal(500, state.Treasury);
        }
    }
}
