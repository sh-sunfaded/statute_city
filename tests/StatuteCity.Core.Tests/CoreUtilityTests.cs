using StatuteCity.Core;
using Xunit;
using static StatuteCity.Core.Tests.TestSupport;

namespace StatuteCity.Core.Tests
{
    public class PrngTests
    {
        [Fact]
        public void SplitMix64KnownValuesSeedZero()
        {
            var r = new SplitMix64(0);
            Assert.Equal(0xE220A8397B1DCDAFUL, r.Next());
            Assert.Equal(0x6E789E6AA1B965F4UL, r.Next());
        }

        [Fact]
        public void SplitMix64KnownValuesSeed1234567()
        {
            var r = new SplitMix64(1234567);
            Assert.Equal(6457827717110365317UL, r.Next());
            Assert.Equal(3203168211198807973UL, r.Next());
            Assert.Equal(9817491932198370423UL, r.Next());
            Assert.Equal(4593380528125082431UL, r.Next());
            Assert.Equal(16408922859458223821UL, r.Next());
        }

        [Fact]
        public void ResetIsSeedDependentAndRepeatable()
        {
            var e = DefaultEngine();
            Assert.Equal(StateSerializer.Hash(e.Reset(5)), StateSerializer.Hash(e.Reset(5)));
            Assert.NotEqual(StateSerializer.Hash(e.Reset(5)), StateSerializer.Hash(e.Reset(6)));
            var s = e.Reset(-1);
            foreach (var z in s.Zones)
            {
                var cfg = e.Data.Balance.Zones[z.ZoneId];
                Assert.InRange(z.Indicator, cfg.BaseIndicator - cfg.Jitter, cfg.BaseIndicator + cfg.Jitter);
            }
        }
    }

    public class JsonTests
    {
        [Fact]
        public void CanonicalJsonSortsKeysOrdinally()
        {
            var v = new JsonObjectBuilder().Add("b", 1).Add("a", "x").Add("B", true).Add("あ", JsonValue.Null).Build();
            Assert.Equal("{\"B\":true,\"a\":\"x\",\"b\":1,\"あ\":null}", CanonicalJson.Write(v));
        }

        [Fact]
        public void CanonicalJsonEscapes()
        {
            var v = JsonValue.Str("a\"b\\c\n\u0001日本");
            Assert.Equal("\"a\\\"b\\\\c\\n\\u0001日本\"", CanonicalJson.Write(v));
        }

        [Fact]
        public void ParserRoundTrip()
        {
            const string text = "{\"a\":[1,-2,9223372036854775807,-9223372036854775808],\"b\":{\"c\":\"\\u3042\\n\"},\"d\":null,\"e\":false}";
            var p = JsonParser.Parse(text);
            Assert.True(p.IsOk);
            Assert.Equal(text.Replace("\\u3042", "あ"), CanonicalJson.Write(p.Value));
        }

        [Theory]
        [InlineData("1.5")]
        [InlineData("1e3")]
        [InlineData("{\"a\":1,\"a\":2}")]
        [InlineData("[1,]")]
        [InlineData("01")]
        [InlineData("99999999999999999999")]
        [InlineData("{")]
        [InlineData("")]
        [InlineData("\"\u0001\"")]
        public void ParserRejectsInvalidInputWithoutThrowing(string text)
        {
            var p = JsonParser.Parse(text);
            Assert.False(p.IsOk);
            Assert.Equal(ErrorCodes.JsonParse, p.Error.Code);
        }
    }

    public class DataFileTests
    {
        [Fact]
        public void DefaultDataHasTwelveReferencesAndFourHidden()
        {
            var e = DefaultEngine();
            Assert.Equal(12, e.Data.Endings.References.Length);
            Assert.Equal(4, e.Data.Endings.Hidden.Length);
            Assert.Contains(e.Data.Endings.References, r => System.Array.TrueForAll(r.Point, x => x == 0)); // balanced type
        }

        [Fact]
        public void DefaultBalanceMatchesSpec()
        {
            var b = DefaultEngine().Data.Balance;
            Assert.Equal(800, b.EndThreshold);
            Assert.Equal(20, b.TurnLimit);
            Assert.Equal(15, b.LawLimit);
            Assert.Equal(4, b.LawRearm);
            Assert.Equal(1000, b.MapCoefficient);
            Assert.Equal(1200, b.EventCoefficient);
            Assert.Equal(1000, b.ZoneRateLimit);
            Assert.Equal(new[] { "industrial", "commercial", "residential" }, System.Array.ConvertAll(b.Zones, z => z.Role));
        }

        [Fact]
        public void EmbeddedDataEqualsFilesInDataFolder()
        {
            Assert.Equal(ReadData("balance.json"), CoreData.ReadResource(CoreData.BalanceResource).Value);
            Assert.Equal(ReadData("keywords.json"), CoreData.ReadResource(CoreData.KeywordsResource).Value);
            Assert.Equal(ReadData("endings.json"), CoreData.ReadResource(CoreData.EndingsResource).Value);
        }

        [Fact]
        public void HiddenWeightThresholdAtOrAboveEndThresholdIsRejected()
        {
            const string endings = "{\"references\":[{\"id\":1,\"name\":\"o\",\"point\":[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0]}]," +
                "\"hidden\":[{\"id\":2,\"name\":\"h\",\"all\":[{\"metric\":\"w\",\"axis\":0,\"op\":\">=\",\"value\":800}]}]}";
            var d = CoreData.FromJson(ReadData("balance.json"), ReadData("keywords.json"), endings);
            Assert.False(d.IsOk);
            Assert.Equal(ErrorCodes.InvalidData, d.Error.Code);
        }

        [Theory]
        [InlineData("{\"keywords\":[{\"keyword\":\"a\",\"axis\":16,\"delta\":1,\"priority\":0}]}")]
        [InlineData("{\"keywords\":[{\"keyword\":\"\",\"axis\":1,\"delta\":1,\"priority\":0}]}")]
        [InlineData("{\"keywords\":[{\"keyword\":\"Ａ\",\"axis\":1,\"delta\":1,\"priority\":0},{\"keyword\":\"A\",\"axis\":2,\"delta\":1,\"priority\":0}]}")]
        [InlineData("{\"keywords\":[{\"keyword\":\"a\",\"axis\":1,\"delta\":0.5,\"priority\":0}]}")]
        [InlineData("{}")]
        public void InvalidKeywordsAreRejected(string keywords)
        {
            var d = CoreData.FromJson(ReadData("balance.json"), keywords, ReadData("endings.json"));
            Assert.False(d.IsOk);
        }
    }

    public class ErrorHandlingTests
    {
        [Fact]
        public void EmptyTurnIsRejectedAndStateIsUnchanged()
        {
            var e = DefaultEngine();
            var s = e.Reset(1);
            string before = StateSerializer.Hash(s);
            Assert.Equal(ErrorCodes.InvalidInput, e.SubmitTurn(s, new string[0]).Error.Code);
            Assert.Equal(ErrorCodes.InvalidInput, e.SubmitTurn(s, null).Error.Code);
            Assert.Equal(ErrorCodes.InvalidInput, e.SubmitTurn(s, new[] { "   " }).Error.Code);
            Assert.Equal(ErrorCodes.InvalidInput, e.SubmitTurn(s, new[] { "警察", "[階層:3]" }).Error.Code);
            Assert.Equal(ErrorCodes.InvalidInput, e.SubmitTurn(s, new[] { "警察", null }).Error.Code);
            Assert.Equal(ErrorCodes.InvalidInput, e.SubmitTurn(s, new[] { "\ud800" }).Error.Code); // lone surrogate
            Assert.Equal(ErrorCodes.InvalidInput, e.SubmitTurn(null, new[] { "警察" }).Error.Code);
            Assert.Equal(before, StateSerializer.Hash(s));
        }

        [Fact]
        public void InvalidSnapshotIsRejected()
        {
            Assert.False(StateSerializer.FromJson("{}").IsOk);
            Assert.False(StateSerializer.FromJson("not json").IsOk);
            var e = DefaultEngine();
            string json = StateSerializer.ToCanonicalJson(e.Reset(1)).Replace("\"runEnded\":false", "\"runEnded\":true");
            Assert.False(StateSerializer.FromJson(json).IsOk); // runEnded without endingId
        }
    }
}
