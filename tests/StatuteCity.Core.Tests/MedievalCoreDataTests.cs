using System;
using System.IO;
using System.Text;
using StatuteCity.Core;
using Xunit;

namespace StatuteCity.Core.Tests
{
    public class MedievalCoreDataTests
    {
        private static string Fixture(string name)
        {
            return File.ReadAllText(Path.Combine(TestSupport.RepoRoot, "tests", "StatuteCity.Core.Tests", "Fixtures", name), new UTF8Encoding(false));
        }

        private static Result<MedievalCoreData> Load()
        {
            return MedievalCoreData.FromJson(Fixture("medieval-balance.json"), Fixture("medieval-districts.json"));
        }

        [Fact]
        public void FromJson_ReturnsEightApprovedDistricts()
        {
            var data = Load();
            Assert.True(data.IsOk, data.IsOk ? "" : data.Error.ToString());
            MedievalCoreData d = data.Value;
            Assert.Equal(8, d.DistrictConfigs.Length);
            Assert.Equal(MedievalConstants.TotalParcels, 384);
            int total = 0;
            string[] expectedNames = { "城下", "市場", "職人町", "住宅町", "河岸", "寺町", "農地", "外町" };
            for (int i = 0; i < expectedNames.Length; i++)
            {
                Assert.Equal(expectedNames[i], d.DistrictConfigs[i].Name);
                Assert.Equal(MedievalConstants.ParcelsPerDistrict, d.DistrictConfigs[i].ParcelCount);
                Assert.False(string.IsNullOrEmpty(d.DistrictConfigs[i].InitialRole));
                Assert.NotEmpty(d.DistrictConfigs[i].BuildingTemplates);
                total += d.DistrictConfigs[i].ParcelCount;
            }
            Assert.Equal(384, total);
            Assert.Equal("行政と防衛", d.DistrictConfigs[0].InitialRole);
            Assert.Equal("商業と交易", d.DistrictConfigs[1].InitialRole);
            Assert.Equal("手工業", d.DistrictConfigs[2].InitialRole);
            Assert.Equal("居住", d.DistrictConfigs[3].InitialRole);
            Assert.Equal(20, d.Balance.TurnLimit);
            Assert.Equal(900, d.Balance.Gamma);
            Assert.Equal(0, d.Balance.FiscalAxis);

            // The legacy embedded data still loads unchanged.
            var legacy = CoreData.LoadEmbedded();
            Assert.True(legacy.IsOk, legacy.IsOk ? "" : legacy.Error.ToString());
            Assert.Equal(3, legacy.Value.Balance.Zones.Length);
            Assert.Equal(15, legacy.Value.Balance.LawLimit);
        }

        [Fact]
        public void FromJson_RejectsDuplicateDistrictIds()
        {
            string districts = Fixture("medieval-districts.json");
            string duplicate = districts.Replace("\"id\": \"market\"", "\"id\": \"castle\"");
            Assert.NotEqual(districts, duplicate);
            var data = MedievalCoreData.FromJson(Fixture("medieval-balance.json"), duplicate);
            Assert.False(data.IsOk);
            Assert.Contains("duplicate", data.Error.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void FromJson_RejectsNegativeCostsAndOutOfRangeAxis()
        {
            string balance = Fixture("medieval-balance.json");
            string badCost = balance.Replace("\"upkeepPerBuilding\": 2", "\"upkeepPerBuilding\": -2");
            Assert.NotEqual(balance, badCost);
            var r1 = MedievalCoreData.FromJson(badCost, Fixture("medieval-districts.json"));
            Assert.False(r1.IsOk);

            string districts = Fixture("medieval-districts.json");
            string badAxis = districts.Replace("\"axis\": 0", "\"axis\": 16");
            Assert.NotEqual(districts, badAxis);
            var r2 = MedievalCoreData.FromJson(balance, badAxis);
            Assert.False(r2.IsOk);
            Assert.Contains("axis", r2.Error.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void FromJson_RejectsMissingDistrictAndWrongParcelCount()
        {
            string districts = Fixture("medieval-districts.json");
            // Remove one district by replacing the last district id with an unknown name; the approved set is incomplete.
            string badName = districts.Replace("\"name\": \"外町\"", "\"name\": \"港町\"");
            var r1 = MedievalCoreData.FromJson(Fixture("medieval-balance.json"), badName);
            Assert.False(r1.IsOk);

            string badCount = districts.Replace("\"parcelCount\": 48", "\"parcelCount\": 47");
            var r2 = MedievalCoreData.FromJson(Fixture("medieval-balance.json"), badCount);
            Assert.False(r2.IsOk);
        }
    }
}
