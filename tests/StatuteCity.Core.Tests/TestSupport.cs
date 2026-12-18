using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using StatuteCity.Core;
using Xunit;

namespace StatuteCity.Core.Tests
{
    internal static class TestSupport
    {
        public static string RepoRoot
        {
            get
            {
                var dir = new DirectoryInfo(AppContext.BaseDirectory);
                while (dir != null && !File.Exists(Path.Combine(dir.FullName, "StatuteCity.sln"))) dir = dir.Parent;
                Assert.NotNull(dir);
                return dir.FullName;
            }
        }

        public static string ReadData(string file)
        {
            return File.ReadAllText(Path.Combine(RepoRoot, "data", file), new UTF8Encoding(false));
        }

        public static string MedievalFixture(string name)
        {
            return File.ReadAllText(Path.Combine(RepoRoot, "tests", "StatuteCity.Core.Tests", "Fixtures", name), new UTF8Encoding(false));
        }

        public static string MedievalGolden(string name)
        {
            return File.ReadAllText(Path.Combine(RepoRoot, "tests", "StatuteCity.Core.Tests", "Golden", name), new UTF8Encoding(false));
        }

        public static MedievalCoreData LoadMedievalData()
        {
            var r = MedievalCoreData.FromJson(
                MedievalFixture("medieval-balance.json"),
                MedievalFixture("medieval-districts.json"),
                MedievalFixture("medieval-keywords.json"),
                MedievalFixture("medieval-endings.json"));
            Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            return r.Value;
        }

        /// <summary>A-only fixed 20-turn statute sequence for the task A9 golden (not production content).</summary>
        public static string[] MedievalScenarioTexts()
        {
            return new[]
            {
                "道路封鎖を行う",
                "汚水放流を認める",
                "十分金を導入する",
                "市日開催を広げる",
                "井戸掘削を進める",
                "石畳舗装を進める",
                "清流復旧に着手する",
                "清流復旧を進める",
                "耐火建築を広める",
                "夜警強化を行う",
                "石畳舗装を広げる",
                "空家改修を進める",
                "年賦貸付を始める",
                "水車設置を進める",
                "寺子屋開設を行う",
                "関所撤廃を進める",
                "徒弟制度を整える",
                "施療院運営を広げる",
                "地割再編を行う",
                "石工技術を高める",
            };
        }

        public static Engine DefaultEngine()
        {
            var e = Engine.CreateDefault();
            Assert.True(e.IsOk, e.IsOk ? "" : e.Error.ToString());
            return e.Value;
        }

        /// <summary>Engine with the default balance/endings and a custom keyword dictionary.</summary>
        public static Engine EngineWithKeywords(params (string kw, int axis, int delta, int prio)[] keywords)
        {
            var sb = new StringBuilder("{\"keywords\":[");
            for (int i = 0; i < keywords.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append("{\"keyword\":\"").Append(keywords[i].kw).Append("\",\"axis\":").Append(keywords[i].axis)
                  .Append(",\"delta\":").Append(keywords[i].delta).Append(",\"priority\":").Append(keywords[i].prio).Append('}');
            }
            sb.Append("]}");
            var d = CoreData.FromJson(ReadData("balance.json"), sb.ToString(), ReadData("endings.json"));
            Assert.True(d.IsOk, d.IsOk ? "" : d.Error.ToString());
            return new Engine(d.Value);
        }

        public static TurnReport Submit(Engine e, GameState s, params string[] statutes)
        {
            var r = e.SubmitTurn(s, statutes);
            Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            return r.Value;
        }

        public static Statute Find(GameState s, string id)
        {
            foreach (var t in s.Statutes) if (string.Equals(t.Id, id, StringComparison.Ordinal)) return t;
            throw new Xunit.Sdk.XunitException("statute " + id + " not found");
        }

        /// <summary>Statutes that never match the default dictionary.</summary>
        public static string Filler(int i)
        {
            return "記念条例その" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        public static string[] Fillers(int start, int count)
        {
            var list = new List<string>();
            for (int i = 0; i < count; i++) list.Add(Filler(start + i));
            return list.ToArray();
        }
    }
}
