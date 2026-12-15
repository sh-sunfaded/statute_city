using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;
using static StatuteCity.Core.Tests.TestSupport;

namespace StatuteCity.Core.Tests
{
    /// <summary>
    /// Static checks over the core sources for the deterministic implementation rules (spec 4, duet L8):
    /// no floating point, no culture-sensitive comparison, no GetHashCode, no other random source,
    /// no hash-ordered collections, no UnityEngine.
    /// </summary>
    public class DeterminismGuardTests
    {
        private static readonly (string pattern, string why)[] Forbidden =
        {
            (@"\b(float|double|decimal)\b", "floating point is not allowed in the core"),
            (@"\bMath\.(Floor|Ceiling|Round|Sqrt|Pow)\b", "floating point math is not allowed in the core"),
            (@"GetHashCode", "string.GetHashCode is randomized per process"),
            (@"\bnew\s+Random\b|System\.Random", "only SplitMix64 may produce random numbers"),
            (@"\b(Dictionary|HashSet|Hashtable)\s*<", "hash-ordered collections must not decide results"),
            (@"StringComparison\.(CurrentCulture|InvariantCulture)", "string comparison must be ordinal"),
            (@"\.(ToLower|ToUpper)\s*\(\s*\)", "culture-sensitive case mapping"),
            (@"\bstring\.Compare\s*\(", "use string.CompareOrdinal"),
            (@"\.(StartsWith|EndsWith|Contains)\s*\(\s*""", "string search must pass StringComparison.Ordinal"),
            (@"UnityEngine", "the core must not depend on UnityEngine"),
            (@"DateTime|Environment\.TickCount|Stopwatch", "time must not influence the core"),
        };

        [Fact]
        public void CoreSourcesFollowDeterminismRules()
        {
            string dir = Path.Combine(RepoRoot, "src", "StatuteCity.Core");
            var files = Directory.GetFiles(dir, "*.cs", SearchOption.TopDirectoryOnly);
            Assert.NotEmpty(files);
            foreach (string f in files)
            {
                string[] lines = File.ReadAllLines(f);
                for (int i = 0; i < lines.Length; i++)
                {
                    string code = StripComment(lines[i]);
                    foreach (var rule in Forbidden)
                    {
                        Assert.False(Regex.IsMatch(code, rule.pattern), Path.GetFileName(f) + ":" + (i + 1) + ": " + rule.why + ": " + lines[i].Trim());
                    }
                }
            }
        }

        [Fact]
        public void IndexOfWithStringArgumentIsOrdinal()
        {
            string dir = Path.Combine(RepoRoot, "src", "StatuteCity.Core");
            foreach (string f in Directory.GetFiles(dir, "*.cs"))
            {
                foreach (string line in File.ReadAllLines(f).Select(StripComment))
                {
                    // IndexOf(char) is ordinal by definition; IndexOf(string) must name StringComparison.Ordinal.
                    foreach (Match m in Regex.Matches(line, @"\.IndexOf\(([^)]*)\)"))
                    {
                        string args = m.Groups[1].Value;
                        bool charArg = Regex.IsMatch(args, @"^'.+?'(,|$)");
                        Assert.True(charArg || args.Contains("StringComparison.Ordinal", StringComparison.Ordinal), f + ": " + line.Trim());
                    }
                }
            }
        }

        [Fact]
        public void CoreProjectIsPinnedToNetStandard21AndCSharp9()
        {
            string proj = File.ReadAllText(Path.Combine(RepoRoot, "src", "StatuteCity.Core", "StatuteCity.Core.csproj"));
            Assert.Contains("<TargetFramework>netstandard2.1</TargetFramework>", proj, StringComparison.Ordinal);
            Assert.Contains("<LangVersion>9</LangVersion>", proj, StringComparison.Ordinal);
            Assert.DoesNotContain("PackageReference", proj, StringComparison.Ordinal);
            string asmdef = File.ReadAllText(Path.Combine(RepoRoot, "src", "StatuteCity.Core", "StatuteCity.Core.asmdef"));
            Assert.Contains("\"noEngineReferences\": true", asmdef, StringComparison.Ordinal);
        }

        private static string StripComment(string line)
        {
            int i = line.IndexOf("//", StringComparison.Ordinal);
            string code = i >= 0 ? line.Substring(0, i) : line;
            // Drop string literals so messages do not trigger the rules.
            return Regex.Replace(code, "\"(?:[^\"\\\\]|\\\\.)*\"", "\"\"");
        }
    }
}
