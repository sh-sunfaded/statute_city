using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using StatuteCity.Core;
using StatuteCity.Testing;
using Xunit;
using static StatuteCity.Core.Tests.TestSupport;

namespace StatuteCity.Core.Tests
{
    /// <summary>
    /// Runs tests/batch/*.json against the core in-process (S1). In S2 the same files are replayed through the bridge.
    /// </summary>
    public class BatchScenarioTests
    {
        public static IEnumerable<object[]> Files()
        {
            return Directory.GetFiles(Path.Combine(RepoRoot, "tests", "batch"), "*.json")
                .OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => new object[] { Path.GetFileName(f) });
        }

        private static Scenario Load(string file)
        {
            var sc = Scenario.Parse(File.ReadAllText(Path.Combine(RepoRoot, "tests", "batch", file), new UTF8Encoding(false)));
            Assert.True(sc.IsOk, sc.IsOk ? "" : sc.Error.ToString());
            return sc.Value;
        }

        [Fact]
        public void ThereAreEightScenarios()
        {
            Assert.Equal(8, Files().Count());
        }

        [Theory]
        [MemberData(nameof(Files))]
        public void ScenarioMatchesExpectation(string file)
        {
            Scenario sc = Load(file);
            var run = sc.Run(DefaultEngine());
            Assert.True(run.IsOk, run.IsOk ? "" : run.Error.ToString());
            var errors = ScenarioChecker.Check(sc.Expect, StateSerializer.ToJsonValue(run.Value));
            Assert.True(errors.Count == 0, file + ": " + string.Join("; ", errors));
            Assert.NotNull(sc.Expect.Get("stateHash"));
        }

        [Fact]
        public void Batch6_SeparateProcessesProduceTheSameHash()
        {
            string file = Path.Combine(RepoRoot, "tests", "batch", "06-reproducible.json");
            Scenario sc = Load("06-reproducible.json");
            Assert.True(sc.SeparateProcess);

            string first = RunInNewProcess(file);
            string second = RunInNewProcess(file);
            Assert.Equal(64, first.Length);
            Assert.Equal(first, second);
            Assert.Equal(sc.Expect.Get("stateHash").StringValue, first);

            // The in-process result must agree too.
            Assert.Equal(first, StateSerializer.Hash(sc.Run(DefaultEngine()).Value));
        }

        [Fact]
        public void AllScenariosAgreeAcrossProcesses()
        {
            foreach (var f in Files())
            {
                string path = Path.Combine(RepoRoot, "tests", "batch", (string)f[0]);
                Assert.Equal(Load((string)f[0]).Expect.Get("stateHash").StringValue, RunInNewProcess(path));
            }
        }

        private static string RunInNewProcess(string scenarioPath)
        {
            string runner = Path.Combine(AppContext.BaseDirectory, "StatuteCity.Runner.dll");
            Assert.True(File.Exists(runner), "runner not found: " + runner);
            var psi = new ProcessStartInfo("dotnet")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                StandardOutputEncoding = new UTF8Encoding(false),
            };
            psi.ArgumentList.Add(runner);
            psi.ArgumentList.Add(scenarioPath);
            using var p = Process.Start(psi);
            string stdout = p.StandardOutput.ReadToEnd();
            string stderr = p.StandardError.ReadToEnd();
            Assert.True(p.WaitForExit(60000), "runner timed out");
            Assert.True(p.ExitCode == 0, "runner failed: " + stderr);
            return stdout.Trim();
        }
    }
}
