using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using StatuteCity.Core;
using Xunit;
using static StatuteCity.Core.Tests.TestSupport;

namespace StatuteCity.Core.Tests
{
    /// <summary>C1 production content and embedded loader checks.</summary>
    public class MedievalContentTests
    {
        private static MedievalCoreData Production()
        {
            var r = MedievalCoreData.LoadEmbedded();
            Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            return r.Value;
        }

        [Fact]
        public void Content_CoversAll16Axes()
        {
            var data = Production();
            var covered = new bool[MedievalConstants.AxisCount];
            var primary = new bool[MedievalConstants.AxisCount];
            foreach (var k in data.Keywords)
            {
                if (k.Axis < 0 || k.Axis >= covered.Length) continue;
                covered[k.Axis] = true;
                if (k.Delta > 0 && k.Priority == 20) primary[k.Axis] = true;
            }
            for (int a = 0; a < covered.Length; a++)
            {
                Assert.True(covered[a], "axis " + a + " has no keyword");
                Assert.True(primary[a], "axis " + a + " has no primary positive keyword");
            }
            Assert.Contains(data.Keywords, k => k.Keyword == "石畳舗装" && k.Axis == 4 && k.Delta == 250);
            Assert.DoesNotContain(data.Keywords, k => k.Keyword == "あ印" || k.Keyword == "い印" || k.Keyword == "う印" || k.Keyword == "え印");
        }

        [Fact]
        public void EndingPoints_AreLength16AndFinite()
        {
            var data = Production();
            Assert.Equal(6, data.Endings.References.Length);
            Assert.Equal(4, data.Endings.Hidden.Length);
            var ids = new HashSet<int>();
            foreach (var r in data.Endings.References)
            {
                Assert.True(ids.Add(r.Id));
                Assert.Equal(16, r.Point.Length);
                foreach (int v in r.Point) Assert.InRange(v, MedievalConstants.WeightMin, MedievalConstants.WeightMax);
                Assert.False(string.IsNullOrEmpty(r.Name));
            }
            foreach (var h in data.Endings.Hidden)
            {
                Assert.True(ids.Add(h.Id));
                Assert.NotEmpty(h.All);
                Assert.False(string.IsNullOrEmpty(h.Name));
            }
        }

        [Fact]
        public void HiddenConditions_ReferenceValidMetrics()
        {
            var data = Production();
            foreach (var h in data.Endings.Hidden)
            {
                foreach (var c in h.All)
                {
                    Assert.False(string.IsNullOrEmpty(c.Metric));
                    Assert.True(c.Op == ">=" || c.Op == "<=");
                    if (c.Metric == "w")
                    {
                        Assert.InRange(c.Axis, 0, MedievalConstants.AxisCount - 1);
                        Assert.True(Math.Abs(c.Value) < data.Balance.EndThreshold);
                    }
                }
            }
        }

        [Fact]
        public void BuildingCosts_AreNonNegativeFixedPoint()
        {
            var data = Production();
            Assert.Equal(30, data.BuildingSpecs.Length);
            var seen = new HashSet<string>();
            foreach (var b in data.BuildingSpecs)
            {
                Assert.True(seen.Add(b.Type), "duplicate " + b.Type);
                Assert.True(b.Cost >= 0);
                Assert.True(b.Upkeep >= 0);
                Assert.True(b.InitialAge >= 0);
                Assert.False(string.IsNullOrEmpty(b.Material));
                Assert.False(string.IsNullOrEmpty(b.Use));
                Assert.NotNull(b.Conditions);
            }
            foreach (var d in data.DistrictConfigs)
            {
                foreach (var t in d.BuildingTemplates)
                {
                    var spec = data.FindBuildingSpec(t.Type);
                    Assert.NotNull(spec);
                    Assert.Equal(t.Material, spec.Material);
                    Assert.Equal(t.Use, spec.Use);
                }
            }
        }

        [Fact]
        public void LoadEmbedded_LoadsApprovedMedievalData()
        {
            var data = Production();
            Assert.Equal("medieval-city-v1", MedievalConstants.RulesetId);
            Assert.Equal(2, MedievalConstants.StateVersion);
            Assert.Equal(850, data.Balance.EndThreshold);
            Assert.Equal(8, data.DistrictConfigs.Length);
            Assert.Equal(48, data.DistrictConfigs[0].ParcelCount);
            Assert.Equal(20, data.Keywords.Length);
            Assert.Equal(30, data.BuildingSpecs.Length);
            // The embedded resource must be the production data file, not an A-only test fixture.
            var embedded = MedievalCoreData.ReadResource(MedievalCoreData.BalanceResource);
            Assert.True(embedded.IsOk);
            Assert.Equal(File.ReadAllText(Path.Combine(RepoRoot, "data", "medieval-balance.json"), new UTF8Encoding(false)), embedded.Value);
            var missing = MedievalCoreData.ReadResource("StatuteCity.Data.missing.json");
            Assert.False(missing.IsOk);
            Assert.Equal(ErrorCodes.InvalidData, missing.Error.Code);
        }

        [Fact]
        public void InvalidVersion_IsRejected()
        {
            string balance = ReadFile("medieval-balance.json").Replace("\"version\": 1", "\"version\": 2");
            var r = MedievalCoreData.FromJson(balance, ReadFile("medieval-districts.json"));
            Assert.False(r.IsOk);
            Assert.Equal(ErrorCodes.InvalidData, r.Error.Code);
        }

        private static string ReadFile(string name)
        {
            return File.ReadAllText(Path.Combine(RepoRoot, "data", name), new UTF8Encoding(false));
        }
    }
}
