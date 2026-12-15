using StatuteCity.Core;
using Xunit;
using static StatuteCity.Core.Tests.TestSupport;

namespace StatuteCity.Core.Tests
{
    public class ParsingTests
    {
        [Fact]
        public void NfkcFoldsFullWidthAndHalfWidth()
        {
            Assert.Equal("[期限:3]インフラ", TextNormalizer.Nfkc("［期限：３］ｲﾝﾌﾗ").Value);
        }

        [Fact]
        public void FullWidthTagsAreParsedAfterNormalization()
        {
            var e = DefaultEngine();
            var r = e.ParseStatute("［期限：３］［階層：２］公共交通を整備する", 1, 1);
            Assert.True(r.IsOk);
            Assert.Equal(3, r.Value.SunsetTurns);
            Assert.Equal(2, r.Value.Hierarchy);
            Assert.Equal(4, r.Value.ExpiresTurn);
            Assert.Equal("[期限:3][階層:2]公共交通を整備する", r.Value.RawText);
        }

        [Theory]
        [InlineData("[期限:1]x", 2)]
        [InlineData("[期限:99]x", 10)]
        [InlineData("[期限:-4]x", 2)]
        [InlineData("[期限:5]x", 5)]
        public void SunsetIsClipped(string text, int expected)
        {
            Assert.Equal(expected, TagParser.Parse(text).SunsetTurns);
        }

        [Theory]
        [InlineData("[期限:無期限]x")]
        [InlineData("[期限:なし]x")]
        [InlineData("x")]
        [InlineData("[期限:abc]x")]
        public void SunsetCanBeUnlimited(string text)
        {
            Assert.Null(TagParser.Parse(text).SunsetTurns);
        }

        [Theory]
        [InlineData("[階層:0]x", 1)]
        [InlineData("[階層:3]x", 3)]
        [InlineData("[階層:7]x", 3)]
        [InlineData("x", 1)]
        public void HierarchyIsClipped(string text, int expected)
        {
            Assert.Equal(expected, TagParser.Parse(text).Hierarchy);
        }

        [Theory]
        [InlineData("[曖昧:300]x", 300)]
        [InlineData("[曖昧:0.3]x", 300)]
        [InlineData("[曖昧:0.25]x", 250)]
        [InlineData("[曖昧:0.1239]x", 123)]
        [InlineData("[曖昧:1.0]x", 1000)]
        [InlineData("[曖昧:2.5]x", 1000)]
        [InlineData("[曖昧:-0.5]x", 0)]
        [InlineData("[曖昧:5000]x", 1000)]
        [InlineData("x", 0)]
        public void AmbiguityIsFixedPointAndClipped(string text, int expected)
        {
            Assert.Equal(expected, TagParser.Parse(text).Ambiguity);
        }

        [Fact]
        public void TagsAreOnlyReadFromTheStart()
        {
            var t = TagParser.Parse(" [階層:2] [未知:1][期限:4]本文[階層:3]");
            Assert.Equal(2, t.Hierarchy);
            Assert.Equal(4, t.SunsetTurns);
            Assert.Equal("本文[階層:3]", t.Body);
        }

        [Fact]
        public void UnclosedTagIsBody()
        {
            var t = TagParser.Parse("[階層:2本文");
            Assert.Equal(1, t.Hierarchy);
            Assert.Equal("[階層:2本文", t.Body);
        }

        [Fact]
        public void LongestKeywordWins()
        {
            var e = DefaultEngine();
            Assert.Equal("医療保険", e.ParseStatute("医療保険を拡充する", 1, 1).Value.Keyword);
            Assert.Equal("研究開発", e.ParseStatute("大学の研究開発を支援する", 1, 1).Value.Keyword);
            Assert.Equal("規制緩和", e.ParseStatute("規制緩和を進める", 1, 1).Value.Keyword);
            Assert.Equal("関税", e.ParseStatute("関税を上げる", 1, 1).Value.Keyword);
        }

        [Fact]
        public void SameLengthUsesPriorityThenOrdinal()
        {
            var e = EngineWithKeywords(("あい", 1, 10, 0), ("かき", 2, 20, 5), ("さし", 3, 30, 5));
            Assert.Equal("かき", e.ParseStatute("さしかきあい", 1, 1).Value.Keyword); // priority 5 beats 0, then "かき" < "さし"
            Assert.Equal("あい", e.ParseStatute("あいだけ", 1, 1).Value.Keyword);
        }

        [Fact]
        public void DictionaryOrderInFileDoesNotMatter()
        {
            var a = EngineWithKeywords(("あい", 1, 10, 0), ("かき", 2, 20, 0), ("さし", 3, 30, 0));
            var b = EngineWithKeywords(("さし", 3, 30, 0), ("あい", 1, 10, 0), ("かき", 2, 20, 0));
            foreach (var text in new[] { "さしかきあい", "かきさし", "あいさし" })
            {
                Assert.Equal(a.ParseStatute(text, 1, 1).Value.Keyword, b.ParseStatute(text, 1, 1).Value.Keyword);
            }
            Assert.Equal("あい", a.ParseStatute("さしかきあい", 1, 1).Value.Keyword);
        }

        [Fact]
        public void KeywordsAreNormalizedAtLoad()
        {
            var e = EngineWithKeywords(("ｲﾝﾌﾗ", 4, 100, 0));
            Assert.Equal("インフラ", e.ParseStatute("インフラ整備", 1, 1).Value.Keyword);
        }

        [Fact]
        public void TagsDoNotTakePartInKeywordMatching()
        {
            var e = EngineWithKeywords(("期限", 4, 100, 0));
            Assert.Null(e.ParseStatute("[期限:3]何もしない", 1, 1).Value.Keyword);
        }

        [Fact]
        public void RiaPreviewScalesWithAmbiguity()
        {
            var e = DefaultEngine();
            Assert.Equal(250, e.Preview("公共交通を整備する").Value.Score);
            Assert.Equal(150, e.Preview("[曖昧:0.4]公共交通を整備する").Value.Score);
            Assert.Equal(0, e.Preview("[曖昧:1.0]公共交通を整備する").Value.Score);
            Assert.Equal(-175, e.Preview("[曖昧:300]減税する").Value.Score);
            Assert.Equal(Constants.NoAxis, e.Preview("市の花").Value.Axis);
        }

        [Fact]
        public void StatuteIdIsDeterministic()
        {
            var e = DefaultEngine();
            var s = e.Reset(1);
            Submit(e, s, "a", "b");
            Submit(e, s, "c");
            Assert.Equal(new[] { "s1-1", "s1-2", "s2-1" }, s.Statutes.ConvertAll(x => x.Id).ToArray());
        }
    }
}
