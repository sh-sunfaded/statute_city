using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using StatuteCity.Core;

namespace StatuteCity.Testing
{
    public sealed class BatchOptions
    {
        public string ScenarioDirectory = Path.Combine("tests", "batch");
        /// <summary>Command that starts a bridge host; "{bridgeJson}" is substituted. Needed for separate-process scenarios.</summary>
        public List<string> Launch;
        /// <summary>Use an already running bridge (its bridge.json) as the primary process instead of launching one.</summary>
        public string AttachBridgeJson;
        public string WorkDirectory = Path.Combine(Path.GetTempPath(), "statute-city-batch");
        public TimeSpan StartupTimeout = TimeSpan.FromSeconds(120);
        /// <summary>When true, a 503 from /screenshot fails the batch; otherwise it is reported as skipped.</summary>
        public bool RequireScreenshot;
        public bool TakeScreenshot = true;
        /// <summary>After every turn, also call /narrate and /interpret and check that the state hash did not change.</summary>
        public bool WithSlm;
    }

    public sealed class ScenarioOutcome
    {
        public string File;
        public string Name;
        public string Process;
        public string StateHash;
        public List<string> StateHashes = new List<string>();
        public List<string> Errors = new List<string>();
        public bool Ok { get { return Errors.Count == 0; } }
    }

    public sealed class BatchReport
    {
        public List<ScenarioOutcome> Scenarios = new List<ScenarioOutcome>();
        public string ScreenshotStatus = "not_run"; // ok | unavailable | error | not_run
        public string ScreenshotDetail;
        public List<string> Errors = new List<string>();
        public bool ScreenshotRequired;

        public bool Ok
        {
            get
            {
                if (Errors.Count > 0 || Scenarios.Count == 0) return false;
                if (Scenarios.Any(s => !s.Ok)) return false;
                if (string.Equals(ScreenshotStatus, "error", StringComparison.Ordinal)) return false;
                if (ScreenshotRequired && !string.Equals(ScreenshotStatus, "ok", StringComparison.Ordinal)) return false;
                return true;
            }
        }

        public JsonValue ToJson()
        {
            var list = new List<JsonValue>();
            foreach (var s in Scenarios)
            {
                list.Add(new JsonObjectBuilder()
                    .Add("file", s.File).Add("name", s.Name).Add("process", s.Process).Add("ok", s.Ok)
                    .Add("stateHash", s.StateHash)
                    .Add("stateHashes", JsonValue.Arr(s.StateHashes.Select(JsonValue.Str).ToList()))
                    .Add("errors", JsonValue.Arr(s.Errors.Select(JsonValue.Str).ToList()))
                    .Build());
            }
            return new JsonObjectBuilder()
                .Add("ok", Ok)
                .Add("scenarios", JsonValue.Arr(list))
                .Add("screenshot", new JsonObjectBuilder().Add("status", ScreenshotStatus).Add("detail", ScreenshotDetail).Add("required", ScreenshotRequired).Build())
                .Add("errors", JsonValue.Arr(Errors.Select(JsonValue.Str).ToList()))
                .Build();
        }

        public string Summary()
        {
            var sb = new StringBuilder();
            foreach (var s in Scenarios)
            {
                sb.Append(s.Ok ? "PASS " : "FAIL ").Append(s.File).Append(" [").Append(s.Process).Append("] ").Append(s.StateHash).Append('\n');
                foreach (var e in s.Errors) sb.Append("     ").Append(e).Append('\n');
            }
            sb.Append("screenshot: ").Append(ScreenshotStatus);
            if (ScreenshotDetail != null) sb.Append(" (").Append(ScreenshotDetail).Append(')');
            sb.Append('\n');
            foreach (var e in Errors) sb.Append("ERROR ").Append(e).Append('\n');
            sb.Append(Ok ? "ALL GREEN" : "FAILED").Append('\n');
            return sb.ToString();
        }
    }

    /// <summary>
    /// Batch check through the bridge (design v0.6 6, batches 1-6). Scenarios run in order in the primary process;
    /// scenarios marked separateProcess are run again in a freshly launched second process and the hashes compared.
    /// </summary>
    public static class BatchRunner
    {
        public static async Task<BatchReport> Run(BatchOptions o)
        {
            var report = new BatchReport { ScreenshotRequired = o.RequireScreenshot };
            var scenarios = new List<(string file, Scenario sc)>();
            string[] files;
            try
            {
                files = Directory.GetFiles(o.ScenarioDirectory, "*.json").OrderBy(f => f, StringComparer.Ordinal).ToArray();
            }
            catch (Exception ex)
            {
                report.Errors.Add("cannot list scenarios: " + ex.Message);
                return report;
            }
            foreach (string f in files)
            {
                var sc = Scenario.Parse(File.ReadAllText(f, new UTF8Encoding(false)));
                if (!sc.IsOk)
                {
                    report.Errors.Add(Path.GetFileName(f) + ": " + sc.Error);
                    continue;
                }
                scenarios.Add((Path.GetFileName(f), sc.Value));
            }
            if (o.AttachBridgeJson == null && (o.Launch == null || o.Launch.Count == 0))
            {
                report.Errors.Add("either a launch command or --attach is required");
                return report;
            }
            bool anyMedieval = scenarios.Any(x => x.sc.IsMedieval);
            bool anyLegacy = scenarios.Any(x => !x.sc.IsMedieval);
            if (anyMedieval && anyLegacy)
            {
                report.Errors.Add("legacy and medieval scenarios must use separate scenario directories/processes");
                return report;
            }
            Directory.CreateDirectory(o.WorkDirectory);

            BridgeProcess primaryProcess = null;
            BridgeClient primary;
            if (o.AttachBridgeJson != null)
            {
                var c = BridgeClient.FromBridgeJson(o.AttachBridgeJson);
                if (!c.IsOk)
                {
                    report.Errors.Add(c.Error.ToString());
                    return report;
                }
                primary = c.Value;
            }
            else
            {
                var launch = WithRulesetArgs(o.Launch, scenarios);
                var p = await BridgeProcess.Launch(launch, Path.Combine(o.WorkDirectory, "bridge-a.json"), o.StartupTimeout);
                if (!p.IsOk)
                {
                    report.Errors.Add("process A: " + p.Error.Message);
                    return report;
                }
                primaryProcess = p.Value;
                primary = primaryProcess.Client;
            }

            try
            {
                foreach (var (file, sc) in scenarios)
                {
                    report.Scenarios.Add(await RunScenario(primary, file, sc, "A", o.WithSlm));
                }

                // Taken before the second process starts: on a device only one instance of the app can run at a time,
                // so launching process B ends process A.
                if (o.TakeScreenshot)
                {
                    var shot = await primary.Screenshot();
                    if (shot.Ok)
                    {
                        report.ScreenshotStatus = "ok";
                        report.ScreenshotDetail = shot.Body.Get("path").StringValue;
                    }
                    else if (shot.Status == 503)
                    {
                        report.ScreenshotStatus = "unavailable";
                        report.ScreenshotDetail = shot.ErrorCode;
                    }
                    else
                    {
                        report.ScreenshotStatus = "error";
                        report.ScreenshotDetail = shot.ToString();
                    }
                }

                foreach (var (file, sc) in scenarios.Where(x => x.sc.SeparateProcess))
                {
                    ScenarioOutcome a = report.Scenarios.First(x => string.Equals(x.File, file, StringComparison.Ordinal));
                    if (o.Launch == null || o.Launch.Count == 0)
                    {
                        a.Errors.Add("separate-process check needs a launch command (attach mode cannot start a second process)");
                        continue;
                    }
                    var p = await BridgeProcess.Launch(WithRulesetArgs(o.Launch, new List<(string, Scenario)> { (file, sc) }), Path.Combine(o.WorkDirectory, "bridge-b.json"), o.StartupTimeout);
                    if (!p.IsOk)
                    {
                        a.Errors.Add("process B: " + p.Error.Message);
                        continue;
                    }
                    using (p.Value)
                    {
                        if (primaryProcess != null && p.Value.Process.Id == primaryProcess.Process.Id) a.Errors.Add("process B has the same pid as process A");
                        ScenarioOutcome b = await RunScenario(p.Value.Client, file, sc, "B", o.WithSlm);
                        report.Scenarios.Add(b);
                        CompareStateHashSets(a, b);
                        if (!string.Equals(a.StateHash, b.StateHash, StringComparison.Ordinal))
                        {
                            b.Errors.Add("hash differs between processes: A=" + a.StateHash + " B=" + b.StateHash);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                report.Errors.Add(ex.GetType().Name + ": " + ex.Message);
            }
            finally
            {
                if (primaryProcess != null) primaryProcess.Dispose();
                else primary.Dispose();
            }
            return report;
        }

        private static void CompareStateHashSets(ScenarioOutcome a, ScenarioOutcome b)
        {
            if (a.StateHashes.Count != b.StateHashes.Count)
            {
                b.Errors.Add("stateHashes count differs between processes: A=" + a.StateHashes.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + " B=" + b.StateHashes.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
                return;
            }
            for (int i = 0; i < a.StateHashes.Count; i++)
            {
                if (!string.Equals(a.StateHashes[i], b.StateHashes[i], StringComparison.Ordinal))
                {
                    b.Errors.Add("stateHash differs between processes at turn " + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)
                        + ": A=" + a.StateHashes[i] + " B=" + b.StateHashes[i]);
                }
            }
        }

        private static List<string> WithRulesetArgs(List<string> launch, List<(string file, Scenario sc)> scenarios)
        {
            var list = new List<string>(launch);
            if (scenarios == null || scenarios.Count == 0 || !scenarios[0].sc.IsMedieval) return list;
            bool hostDll = list.Any(a => a.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || a.IndexOf("BridgeHost", StringComparison.OrdinalIgnoreCase) >= 0);
            string id = scenarios[0].sc.RulesetId;
            string ver = scenarios[0].sc.StateVersion.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (hostDll)
            {
                list.Add("--ruleset"); list.Add(id);
                list.Add("--state-version"); list.Add(ver);
            }
            else
            {
                list.Add("-ruleset"); list.Add(id);
                list.Add("-stateVersion"); list.Add(ver);
            }
            return list;
        }

        /// <summary>The SLM layer is advisory: its answers must be well formed and must leave the state untouched.</summary>
        private static async Task CheckSlm(BridgeClient client, IEnumerable<string> statutes, int turn, string lawHash, ScenarioOutcome o)
        {
            var n = await client.Narrate();
            string narration = n.Ok ? n.Body.Get("narration")?.StringValue : null;
            if (string.IsNullOrWhiteSpace(narration)) o.Errors.Add("/narrate turn " + turn + " gave no narration: " + n);
            foreach (string text in statutes)
            {
                var h = await client.Interpret(text);
                if (!h.Ok || h.Body.Get("hint") == null) o.Errors.Add("/interpret turn " + turn + " failed: " + h);
            }
            var st = await client.State();
            string after = st.Ok ? st.Body.Get("stateHash")?.StringValue : null;
            if (!string.Equals(after, lawHash, StringComparison.Ordinal)) o.Errors.Add("SLM calls changed the state at turn " + turn + ": " + lawHash + " -> " + after);
        }

        public static async Task<ScenarioOutcome> RunScenario(BridgeClient client, string file, Scenario sc, string process, bool withSlm = false)
        {
            var o = new ScenarioOutcome { File = file, Name = sc.Name, Process = process };
            var r = await client.Reset(sc.Seed);
            if (!r.Ok)
            {
                o.Errors.Add("/reset failed: " + r);
                return o;
            }
            if (sc.IsMedieval)
            {
                if (r.Body.Get("rulesetId") == null || !string.Equals(r.Body.Get("rulesetId").StringValue, sc.RulesetId, StringComparison.Ordinal))
                    o.Errors.Add("ruleset mismatch: expected " + sc.RulesetId + ", response " + r);
                if (r.Body.Get("stateVersion") == null || r.Body.Get("stateVersion").IntValue != sc.StateVersion)
                    o.Errors.Add("stateVersion mismatch: expected " + sc.StateVersion + ", response " + r);
            }
            for (int i = 0; i < sc.Turns.Count; i++)
            {
                var l = await client.Law(sc.Turns[i]);
                if (!l.Ok)
                {
                    o.Errors.Add("/law turn " + (i + 1) + " failed: " + l);
                    return o;
                }
                string turnHash = l.Body == null || l.Body.Get("stateHash") == null ? null : l.Body.Get("stateHash").StringValue;
                if (string.IsNullOrEmpty(turnHash))
                {
                    o.Errors.Add("/law turn " + (i + 1) + " returned an empty or missing stateHash");
                    turnHash = "";
                }
                o.StateHashes.Add(turnHash);
                if (withSlm) await CheckSlm(client, sc.Turns[i], i + 1, turnHash, o);
            }
            var st = await client.State();
            if (!st.Ok || st.Body == null)
            {
                o.Errors.Add("/state failed: " + st);
                return o;
            }
            JsonValue state = st.Body.Get("state");
            string reported = st.Body.Get("stateHash")?.StringValue;
            o.StateHash = reported;
            if (o.StateHashes.Count > 0 && !string.Equals(o.StateHashes[o.StateHashes.Count - 1], reported, StringComparison.Ordinal))
            {
                o.Errors.Add("final stateHash differs from the last turn /law stateHash: lastTurn=" + o.StateHashes[o.StateHashes.Count - 1] + " state=" + reported);
            }
            if (sc.IsMedieval)
            {
                if (state == null || state.Get("rulesetId") == null || !string.Equals(state.Get("rulesetId").StringValue, sc.RulesetId, StringComparison.Ordinal))
                    o.Errors.Add("returned medieval state ruleset does not match " + sc.RulesetId);
                if (state == null || state.Get("stateVersion") == null || state.Get("stateVersion").IntValue != sc.StateVersion)
                    o.Errors.Add("returned medieval state version does not match " + sc.StateVersion);
                JsonValue expectedHash = sc.Expect == null ? null : sc.Expect.Get("stateHash");
                if (expectedHash != null && expectedHash.Kind == JsonKind.String &&
                    !string.Equals(reported, expectedHash.StringValue, StringComparison.Ordinal))
                    o.Errors.Add("stateHash: expected " + expectedHash.StringValue + ", got " + reported);
            }
            else
            {
                // The hash the bridge reports must be the hash of the state it returned (end-to-end integrity).
                if (!string.Equals(reported, ScenarioChecker.Hash(state), StringComparison.Ordinal))
                {
                    o.Errors.Add("stateHash does not match the returned state");
                }
            }
            o.Errors.AddRange(ScenarioChecker.Check(sc.Expect, state));
            return o;
        }
    }
}
