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
