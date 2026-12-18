using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using StatuteCity.Core;
using Xunit;

namespace StatuteCity.Core.Tests
{
    public class MedievalStatuteParserTests
    {
        private static string Fixture(string name)
        {
            return File.ReadAllText(Path.Combine(TestSupport.RepoRoot, "tests", "StatuteCity.Core.Tests", "Fixtures", name), new UTF8Encoding(false));
        }

        private static MedievalCoreData LoadData()
        {
            var r = MedievalCoreData.FromJson(Fixture("medieval-balance.json"), Fixture("medieval-districts.json"), Fixture("medieval-keywords.json"));
            Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            return r.Value;
        }

        private static Statute Parse(MedievalCoreData data, string text, int turn = 1, int index = 1)
        {
            var r = MedievalStatuteParser.ParseStatute(text, turn, index, data);
            Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            return r.Value;
        }

        [Fact]
        public void Parser_MapsEveryApprovedAxisId()
        {
            MedievalCoreData data = LoadData();
            Assert.NotNull(data.Keywords);
            Assert.True(data.Keywords.Length >= 16);
            bool[] seen = new bool[16];
            foreach (MedievalKeyword k in data.Keywords)
            {
                Assert.InRange(k.Axis, 0, 15);
                seen[k.Axis] = true;
            }
            for (int a = 0; a < 16; a++) Assert.True(seen[a], "axis " + a + " has no test keyword");

            string[] sample =
            {
                "十分金", "年賦貸付", "地割再編", "耐火建築", "石畳舗装", "夜警強化", "井戸掘削", "煤煙取締",
                "空家改修", "市日開催", "寺子屋開設", "関所撤廃", "徒弟制度", "施療院運営", "水車設置", "石工技術",
            };
            for (int a = 0; a < 16; a++)
            {
                Statute s = Parse(data, "本条例により" + sample[a] + "を行う");
                Assert.Equal(a, s.Axis);
                Assert.Equal(sample[a], s.Keyword);
                Assert.True(s.Delta > 0);
                Assert.True(s.IsValid);
                Assert.Equal(1, s.Hierarchy);
                Assert.Equal(0, s.Ambiguity);
                Assert.Equal(NudgeKinds.None, s.Nudge);
            }
            // A body without any medieval keyword is a no-effect statute (Axis -1, Delta 0).
            Statute none = Parse(data, "未知の文言だけの条例");
            Assert.Equal(-1, none.Axis);
            Assert.Equal(0, none.Delta);
            Assert.Null(none.Keyword);
        }

        [Fact]
        public void Parser_UsesPriorityThenOrdinal()
        {
            MedievalCoreData data = LoadData();
            // Both length 2; う印 has priority 30 over え印 priority 10.
            Assert.Equal("う印", Parse(data, "う印とえ印").Keyword);
            Assert.Equal(4, Parse(data, "う印とえ印").Axis);
            // Same length and priority: ordinal-smaller keyword あ印 wins.
            Assert.Equal("あ印", Parse(data, "い印とあ印").Keyword);
            // Longest match wins over priority (石畳舗装 length 4 beats 石畳 length 2 priority 50).
            Statute longest = Parse(data, "石畳舗装を進める");
            Assert.Equal("石畳舗装", longest.Keyword);
            Assert.Equal(250, longest.Delta);
            // Tags, ambiguity and nudge are parsed by the reused TextNormalizer.TagParser.
            Statute tagged = Parse(data, "[期限:4][階層:3][曖昧:0.3][ナッジ]年賦貸付");
            Assert.Equal(4, tagged.SunsetTurns);
            Assert.Equal(3, tagged.Hierarchy);
            Assert.Equal(300, tagged.Ambiguity);
            Assert.Equal(NudgeKinds.Nudge, tagged.Nudge);
            Assert.Equal(1, tagged.Axis);
            Assert.Equal("年賦貸付", tagged.Keyword);
            Assert.Equal("s1-1", tagged.Id);
            Assert.Equal(5, tagged.ExpiresTurn);
        }

        [Fact]
        public void Parser_AppliesHierarchyAndSunset()
        {
            MedievalCoreData data = LoadData();
            var fresh = new List<Statute>
            {
                Parse(data, "[階層:1]十分金", 1, 1),
                Parse(data, "[階層:3]十分金", 1, 2),
            };
            var existing = new List<Statute>();
            MedievalStatuteParser.ApplyHierarchy(existing, fresh, 1);
            Assert.False(fresh[0].IsValid);
            Assert.Equal(InvalidReasons.Preempted, fresh[0].InvalidReason);
            Assert.Equal(1, fresh[0].InvalidatedTurn);
            Assert.True(fresh[1].IsValid);
            existing.AddRange(fresh);

            // A lower-level new statute is preempted by an existing higher-level one on the same axis.
            var lower = new List<Statute> { Parse(data, "[階層:1]十分金", 2, 1) };
            MedievalStatuteParser.ApplyHierarchy(existing, lower, 2);
            Assert.False(lower[0].IsValid);
            Assert.Equal(InvalidReasons.Preempted, lower[0].InvalidReason);

            // A higher-level new statute preempts the existing lower-level one.
            var higher = new List<Statute> { Parse(data, "[階層:3]十分金", 2, 2) };
            MedievalStatuteParser.ApplyHierarchy(existing, higher, 2);
            Assert.True(higher[0].IsValid);
            Assert.False(existing[0].IsValid);
            Assert.Equal(InvalidReasons.Preempted, existing[0].InvalidReason);
            existing.AddRange(higher);

            // Sunset: [期限:2] created on turn 1 expires on turn 3.
            Statute sunset = Parse(data, "[期限:2]井戸掘削", 1, 9);
            var statutes = new List<Statute> { sunset };
            MedievalStatuteParser.ApplySunset(statutes, 2);
            Assert.True(sunset.IsValid);
            MedievalStatuteParser.ApplySunset(statutes, 3);
            Assert.False(sunset.IsValid);
            Assert.Equal(InvalidReasons.Expired, sunset.InvalidReason);
            Assert.Equal(3, sunset.InvalidatedTurn);
        }

        [Fact]
        public void Parser_DoesNotReuseLegacyKeywordValues()
        {
            string legacyRaw = File.ReadAllText(Path.Combine(TestSupport.RepoRoot, "data", "keywords.json"), new UTF8Encoding(false));
            Assert.Equal("f380450263c5e2950d61fd4e7f62f251bd5934aa7250eaea595e665dd0540e53", StateSerializer.Sha256Hex(legacyRaw));
            var legacy = CoreData.ParseKeywords(legacyRaw);
            Assert.True(legacy.IsOk);
            MedievalCoreData data = LoadData();
            foreach (MedievalKeyword m in data.Keywords)
            {
                foreach (KeywordEntry l in legacy.Value)
                {
                    Assert.NotEqual(l.Keyword, m.Keyword);
                }
            }
        }
    }
}
