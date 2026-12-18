using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using StatuteCity.Bridge;
using StatuteCity.Core;
using StatuteCity.Game;
using StatuteCity.Game.Ui;
using StatuteCity.Slm;
using TMPro;
using UnityEngine;

namespace StatuteCity.EditorTools
{
    /// <summary>
    /// C4 integration self-check. Run with:
    ///   Unity -batchmode -quit -projectPath unity/StatuteCity -executeMethod StatuteCity.EditorTools.MedievalDeskSelfCheck.Run
    /// It verifies the explicit medieval bootstrap selection, one-turn submit/render through the desk, D12 ledger visibility,
    /// and matching en/ja strings. Implementer self-checks do not replace the independent visual review required by C4/C6.
    /// </summary>
    public static class MedievalDeskSelfCheck
    {
        private sealed class CheckResult
        {
            public string Name;
            public bool Passed;
            public string Detail;
        }

        private static readonly List<CheckResult> Results = new List<CheckResult>();

        private static string RepoRoot
        {
            get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..")); }
        }

        public static void Run()
        {
            Results.Clear();
            string savedLocale = UiSettings.Locale;
            int savedScale = UiSettings.TextScaleIndex;
            bool savedReduce = UiSettings.ReduceMotion;
            bool savedDev = UiSettings.DeveloperMode;
            try
            {
                RunCheck("Bootstrap_DefaultKeepsLegacyDesk", Bootstrap_DefaultKeepsLegacyDesk);
                RunCheck("MedievalDesk_SubmitsAndRendersOneTurn", MedievalDesk_SubmitsAndRendersOneTurn);
                RunCheck("DeveloperMode_ControlsMedievalLedger", DeveloperMode_ControlsMedievalLedger);
                RunCheck("Strings_HaveMatchingJaAndEnKeys", Strings_HaveMatchingJaAndEnKeys);
                RunCheck("MedievalDesk_LocalizedScreenshots", MedievalDesk_LocalizedScreenshots);
                RunCheck("MedievalDesk_D11LineRulesAndCounter", MedievalDesk_D11LineRulesAndCounter);
                RunCheck("MedievalDesk_SettingsAndProvider", MedievalDesk_SettingsAndProvider);
            }
            finally
            {
                UiSettings.Locale = savedLocale;
                UiSettings.TextScaleIndex = savedScale;
                UiSettings.ReduceMotion = savedReduce;
                UiSettings.DeveloperMode = savedDev;
            }
            int failures = 0;
            foreach (var r in Results) if (!r.Passed) failures++;
            WriteReport();
            if (failures > 0) throw new Exception("MedievalDeskSelfCheck failed: " + failures.ToString(CultureInfo.InvariantCulture) + " check(s) failed");
            Debug.Log("[StatuteCity] MedievalDeskSelfCheck: all " + Results.Count.ToString(CultureInfo.InvariantCulture) + " checks passed");
        }

        private static void RunCheck(string name, Action body)
        {
            try
            {
                body();
                Results.Add(new CheckResult { Name = name, Passed = true, Detail = "ok" });
                Debug.Log("[StatuteCity] PASS " + name);
            }
            catch (Exception ex)
            {
                Results.Add(new CheckResult { Name = name, Passed = false, Detail = ex.GetType().Name + ": " + ex.Message });
                Debug.LogError("[StatuteCity] FAIL " + name + ": " + ex);
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static MedievalCoreData LoadProductionData()
        {
            var r = MedievalCoreData.LoadEmbedded();
            Assert(r.IsOk, r.IsOk ? "" : r.Error.ToString());
            return r.Value;
        }

        private static void Bootstrap_DefaultKeepsLegacyDesk()
        {
            Assert(BridgeBootstrap.TryResolveSelection(new[] { "StatuteCity" }, out bool medieval, out string error) && !medieval && error == null,
                "no args must keep the legacy default");
            Assert(BridgeBootstrap.TryResolveSelection(new[] { "StatuteCity", "-ruleset", "medieval-city-v1", "-stateVersion", "2" }, out bool selected, out _) && selected,
                "explicit medieval pair must select medieval");
            Assert(!BridgeBootstrap.TryResolveSelection(new[] { "StatuteCity", "-ruleset", "medieval-city-v1" }, out _, out _), "missing version must be rejected");
            Assert(!BridgeBootstrap.TryResolveSelection(new[] { "StatuteCity", "-stateVersion", "2" }, out _, out _), "missing ruleset must be rejected");
            Assert(!BridgeBootstrap.TryResolveSelection(new[] { "StatuteCity", "-ruleset", "other", "-stateVersion", "2" }, out _, out _), "unknown ruleset must be rejected");
            Assert(!BridgeBootstrap.TryResolveSelection(new[] { "StatuteCity", "-ruleset", "medieval-city-v1", "-stateVersion", "1" }, out _, out _), "wrong version must be rejected");
            // T2: missing values must never fall back to the legacy default.
            Assert(!BridgeBootstrap.TryResolveSelection(new[] { "StatuteCity", "-ruleset" }, out _, out _), "trailing -ruleset without a value must be rejected");
            Assert(!BridgeBootstrap.TryResolveSelection(new[] { "StatuteCity", "-stateVersion" }, out _, out _), "trailing -stateVersion without a value must be rejected");
            Assert(!BridgeBootstrap.TryResolveSelection(new[] { "StatuteCity", "-ruleset", "medieval-city-v1", "-stateVersion", "2", "-ruleset" }, out _, out _),
                "valid pair followed by trailing -ruleset must be rejected");
            Assert(!BridgeBootstrap.TryResolveSelection(new[] { "StatuteCity", "-ruleset", "medieval-city-v1", "-stateVersion", "2", "-stateVersion" }, out _, out _),
                "valid pair followed by trailing -stateVersion must be rejected");
            Assert(!BridgeBootstrap.TryResolveSelection(new[] { "StatuteCity", "-ruleset", "-stateVersion", "2" }, out _, out _),
                "a flag immediately after -ruleset must not be consumed as its value");
            Assert(!BridgeBootstrap.TryResolveSelection(new[] { "StatuteCity", "-stateVersion", "-ruleset", "medieval-city-v1", "-stateVersion", "2" }, out _, out _),
                "a flag immediately after -stateVersion must not be consumed as its value");
            string desk = File.ReadAllText(Path.Combine(RepoRoot, "unity", "StatuteCity", "Assets", "StatuteCity", "Scripts", "Ui", "DeskView.cs"), new UTF8Encoding(false));
            Assert(desk.IndexOf("Medieval", StringComparison.Ordinal) < 0, "legacy DeskView was modified for medieval mode");
        }

        private static MedievalDeskView NewDesk(MedievalCoreData data, out MedievalBridgeSession session, out SlmService service)
        {
            var engine = new MedievalEngine(data);
            session = new MedievalBridgeSession(engine, 77, data);
            var template = new MedievalTemplateSlmProvider(data);
            service = new SlmService(template, template, 2000);
            var go = new GameObject("MedievalDeskSelfCheckView");
            var panelGo = new GameObject("MedievalSlmCheckPanel");
            var slmPanel = panelGo.AddComponent<MedievalSlmPanel>();
            var provider = new SwitchableGeminiProvider(() => "", null, null, template, 2000);
            slmPanel.Bind(session, service, provider);
            var view = go.AddComponent<MedievalDeskView>();
            view.Bind(session, slmPanel);
            return view;
        }

        private static void DestroyDesk(MedievalDeskView view)
        {
            if (view == null) return;
            if (view.Slm != null)
            {
                var p = view.Slm.gameObject;
                if (Application.isPlaying) UnityEngine.Object.Destroy(p); else UnityEngine.Object.DestroyImmediate(p);
            }
            if (Application.isPlaying) UnityEngine.Object.Destroy(view.gameObject); else UnityEngine.Object.DestroyImmediate(view.gameObject);
        }

        private static void MedievalDesk_SubmitsAndRendersOneTurn()
        {
            UiSettings.Locale = "ja";
            UiSettings.TextScaleIndex = 0;
            UiSettings.ReduceMotion = false;
            UiSettings.DeveloperMode = false;
            var data = LoadProductionData();
            MedievalDeskView view = NewDesk(data, out MedievalBridgeSession session, out _);
            try
            {
                Assert(view.MapView != null && view.MapView.Initialized, "medieval 3D map was not initialized");
                Assert(view.Documents != null && view.Newspaper != null && view.Ledger != null, "medieval panels missing");
                Assert(view.LastPublicState != null && view.LastPublicState.Get("rulesetId") != null, "public state not projected");
                Assert(view.LastPublicState.Get("w") == null && view.LastPublicState.Get("treasury") == null && view.LastPublicState.Get("seed") == null,
                    "raw hidden state leaked to the integrated desk");
                int revBefore = session.Revision;
                view.Documents.SetText("・" + new string('あ', 60));
                view.Documents.Submit();
                Assert(session.Revision == revBefore, "over-limit statute changed the state");
                Assert(!string.IsNullOrEmpty(view.Documents.LastMessage), "over-limit statute gave no message");
                view.Documents.SetText("井戸掘削を進める");
                Assert(view.Documents.CurrentText.StartsWith("・", StringComparison.Ordinal), "D11 leading dot missing");
                view.Documents.Submit();
                Assert(session.Revision == revBefore + 1, "submit did not advance one revision");
                Assert(session.State.Turn == 2, "turn did not advance after one submit");
                Assert(view.Documents.SubmittedTurns == 1, "document panel did not count submit");
                Assert(view.MapView.Snapshot != null && view.MapView.Snapshot.Turn == 2, "map snapshot was not refreshed");
                Assert(view.Newspaper.BodyText != null, "newspaper did not render");
                Assert(view.Documents.CurrentText == "・", "input was not reset after submit");
                Assert(view.Cameras != null && view.Cameras.Length >= 1 && view.Cameras[0] != null, "desk cameras missing");
                // Independent visual review is still required; this is only the implementer self-check.
            }
            finally
            {
                DestroyDesk(view);
            }
        }

        private static void DeveloperMode_ControlsMedievalLedger()
        {
            UiSettings.DeveloperMode = false;
            var data = LoadProductionData();
            MedievalDeskView view = NewDesk(data, out _, out _);
            try
            {
                Assert(!view.LedgerVisible, "ledger must be hidden by default (D12)");
                UiSettings.DeveloperMode = true;
                view.Ledger.RefreshVisibility();
                Assert(view.LedgerVisible, "ledger must appear in developer mode");
                UiSettings.DeveloperMode = false;
                view.Ledger.RefreshVisibility();
                Assert(!view.LedgerVisible, "ledger must hide again when developer mode is off");
            }
            finally
            {
                DestroyDesk(view);
            }
        }

        private static void Strings_HaveMatchingJaAndEnKeys()
        {
            string path = Path.Combine(RepoRoot, "unity", "StatuteCity", "Assets", "StatuteCity", "Resources", "Ui", "strings.json");
            var p = JsonParser.Parse(File.ReadAllText(path, new UTF8Encoding(false)));
            Assert(p.IsOk, "strings.json parse failed: " + p.Error);
            JsonValue locales = p.Value.Get("locales");
            Assert(locales != null && locales.Items.Count == 2, "expected two locales");
            var maps = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            foreach (JsonValue loc in locales.Items)
            {
                string code = loc.Get("code").StringValue;
                var map = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (JsonValue e in loc.Get("entries").Items) map[e.Get("key").StringValue] = e.Get("value").StringValue;
                maps[code] = map;
            }
            var en = maps["en"];
            var ja = maps["ja"];
            Assert(en.Count == ja.Count, "ja/en key count differs");
            foreach (var kv in en) Assert(ja.ContainsKey(kv.Key), "missing ja key: " + kv.Key);
            string[] required =
            {
                "medieval.doc.title", "medieval.doc.seal", "medieval.news.masthead", "medieval.news.headline",
                "medieval.ledger.title", "medieval.hud", "medieval.axis.0", "medieval.axis.15",
            };
            foreach (string k in required) Assert(en.ContainsKey(k) && ja.ContainsKey(k) && en[k].Length > 0 && ja[k].Length > 0, "missing medieval desk string: " + k);
        }

        private static TMP_InputField InputOf(MedievalDocumentPanel panel)
        {
            TMP_InputField input = panel.Paper.Root.GetComponentInChildren<TMP_InputField>(true);
            Assert(input != null, "medieval document input missing");
            return input;
        }

        private static TextMeshProUGUI TextOf(MedievalDocumentPanel panel, string name)
        {
            foreach (TextMeshProUGUI t in panel.Paper.Root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (string.Equals(t.gameObject.name, name, StringComparison.Ordinal)) return t;
            }
            throw new Exception("medieval document text not found: " + name);
        }

        private static void MedievalDesk_D11LineRulesAndCounter()
        {
            var data = LoadProductionData();
            string savedLocale = UiSettings.Locale;
            int savedScale = UiSettings.TextScaleIndex;
            try
            {
                // 1. Each line is within 50 code points; the total may exceed 50 and is still accepted.
                UiSettings.Locale = "ja";
                var root = new GameObject("D11DirectPanel");
                try
                {
                    var submitted = new List<List<string>>();
                    var panel = new MedievalDocumentPanel(root.transform, data, bodies => { submitted.Add(new List<string>(bodies)); return null; }, () => 1);
                    string twoLongLines = new string('あ', 49) + "\n" + new string('い', 49);
                    panel.SetText(twoLongLines);
                    panel.Submit();
                    Assert(submitted.Count == 1, "two lines each of 50 code points (total 100) must be accepted");
                    Assert(submitted[0].Count == 2, "two lines must submit two bodies");
                    Assert(submitted[0][0] == new string('あ', 49) && submitted[0][1] == new string('い', 49), "bodies must preserve lines/order without the leading dot");
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }

                // 2. A 51-code-point second line is rejected by line number in both languages.
                foreach (string locale in new[] { "ja", "en" })
                {
                    UiSettings.Locale = locale;
                    var root2 = new GameObject("D11OverPanel");
                    try
                    {
                        int calls = 0;
                        var panel = new MedievalDocumentPanel(root2.transform, data, bodies => { calls++; return null; }, () => 1);
                        panel.SetText("ok\n" + new string('あ', 50));
                        panel.Submit();
                        Assert(calls == 0, "51 code points on line 2 must not submit");
                        string expected = locale == "ja" ? "第2条" : "Article 2";
                        Assert(panel.LastMessage.Contains(expected), "over-limit message must identify line 2: " + panel.LastMessage);
                    }
                    finally { UnityEngine.Object.DestroyImmediate(root2); }
                }

                // 3. Counter follows SetText, live input and reset after a successful submit.
                UiSettings.Locale = "en";
                var root3 = new GameObject("D11CounterPanel");
                try
                {
                    var panel = new MedievalDocumentPanel(root3.transform, data, bodies => null, () => 3);
                    TextMeshProUGUI counter = TextOf(panel, "Counter");
                    string initial = counter.text;
                    Assert(initial.Contains("Turn 3") && initial.Contains("49 left") && initial.Contains("Within limit") && initial.Contains("lines 0"),
                        "initial counter must show turn, current-line remaining, state and line count: " + initial);
                    string l1 = new string('a', 10), l2 = new string('b', 20);
                    panel.SetText(l1 + "\n" + l2);
                    string afterSet = counter.text;
                    Assert(afterSet.Contains("29 left") && afterSet.Contains("lines 2"),
                        "SetText must update the current-line counter: " + afterSet);
                    TMP_InputField input = InputOf(panel);
                    input.text = l1 + "\n" + l2 + "c";
                    string afterInput = counter.text;
                    Assert(afterInput.Contains("28 left") && afterInput.Contains("lines 2"),
                        "live input change must update the counter: " + afterInput);
                    panel.Submit();
                    string afterReset = counter.text;
                    Assert(afterReset.Contains("49 left") && afterReset.Contains("lines 0"),
                        "successful submit reset must update the counter: " + afterReset);
                    Assert(panel.CurrentText == "・", "reset must leave one empty statute line");
                }
                finally { UnityEngine.Object.DestroyImmediate(root3); }

                // 4. Caret movement is observed by the desk's existing Update loop.
                UiSettings.Locale = "en";
                MedievalDeskView view = NewDesk(data, out _, out _);
                try
                {
                    view.Documents.SetText("a\n" + new string('b', 20));
                    TMP_InputField input = InputOf(view.Documents);
                    TextMeshProUGUI counter = TextOf(view.Documents, "Counter");
                    Assert(counter.text.Contains("29 left"), "caret starts at the end of line 2: " + counter.text);
                    input.stringPosition = 1;
                    input.selectionStringAnchorPosition = 1;
                    input.selectionStringFocusPosition = 1;
                    Assert(input.stringPosition == 1, "TMP stringPosition did not accept 1: " + input.stringPosition + " text=" + input.text);
                    MethodInfo update = typeof(MedievalDeskView).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
                    Assert(update != null, "MedievalDeskView.Update missing");
                    update.Invoke(view, null);
                    Assert(counter.text.Contains("48 left"), "desk Update must refresh the counter for the caret's line: " + counter.text);
                }
                finally { DestroyDesk(view); }

                // 5. Boundary, surrogate pairs and per-line message wording.
                UiSettings.Locale = "ja";
                var root5 = new GameObject("D11BoundaryPanel");
                try
                {
                    var submitted = new List<List<string>>();
                    var panel = new MedievalDocumentPanel(root5.transform, data, bodies => { submitted.Add(new List<string>(bodies)); return null; }, () => 1);
                    // 1 dot + 48 BMP + 1 surrogate-pair character = 50 code points (51 UTF-16 units).
                    string fifty = new string('あ', 48) + "😀";
                    panel.SetText(fifty);
                    panel.Submit();
                    Assert(submitted.Count == 1 && submitted[0][0] == fifty, "50 code points including a surrogate pair must be accepted");
                    submitted.Clear();
                    panel.SetText("ok\n" + new string('あ', 48) + "😀😀"); // dot + 50 body code points = 51
                    panel.Submit();
                    Assert(submitted.Count == 0, "51 code points must be rejected");
                    Assert(panel.LastMessage.Contains("第2条"), "line number must be reported in Japanese: " + panel.LastMessage);
                    panel.SetText(new string('x', 49));
                    panel.Submit();
                    Assert(submitted.Count == 1 && submitted[0][0] == new string('x', 49), "exactly 50 code points including the dot must be accepted");
                }
                finally { UnityEngine.Object.DestroyImmediate(root5); }
            }
            finally
            {
                UiSettings.Locale = savedLocale;
                UiSettings.TextScaleIndex = savedScale;
            }
        }

        private static UnityEngine.UI.Button FindButton(GameObject root, string name)
        {
            foreach (UnityEngine.UI.Button b in root.GetComponentsInChildren<UnityEngine.UI.Button>(true))
            {
                if (string.Equals(b.gameObject.name, name, StringComparison.Ordinal)) return b;
            }
            return null;
        }

        private static void MedievalDesk_SettingsAndProvider()
        {
            var data = LoadProductionData();
            var engine = new MedievalEngine(data);
            var session = new MedievalBridgeSession(engine, 77, data);
            var template = new MedievalTemplateSlmProvider(data);
            var service = new SlmService(template, template, 2000);
            string dummyKey = "";
            var dummy = new SwitchableGeminiProvider(() => dummyKey, null, null, template, 2000);
            var panelGo = new GameObject("T4Panel");
            var panel = panelGo.AddComponent<MedievalSlmPanel>();
            panel.Bind(session, service, dummy);
            Assert(!panel.HasKey, "empty dummy key must report key unset");
            dummyKey = "dummy-key-for-has-key-check";
            Assert(panel.HasKey, "non-empty dummy key must report key set");
            dummyKey = "";

            var viewGo = new GameObject("T4Desk");
            var view = viewGo.AddComponent<MedievalDeskView>();
            try
            {
                view.Bind(session, panel);
                FieldInfo providerField = typeof(MedievalSlmPanel).GetField("_provider", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert(providerField != null, "SlmPanel provider field missing");
                object bound = providerField.GetValue(panel);
                Assert(ReferenceEquals(bound, dummy), "desk Bind replaced the panel provider with null or another instance");
                UnityEngine.UI.Button settings = FindButton(view.gameObject, "MedievalSettingsButton");
                Assert(settings != null, "Settings button missing from the medieval desk hierarchy");
                Assert(!panel.SettingsOpen, "settings must start closed");
                settings.onClick.Invoke();
                Assert(panel.SettingsOpen, "Settings button did not open settings");
                Transform blocker = view.transform.Find("MedievalDeskCanvas/SafeArea/MedievalModalBlocker");
                Assert(blocker != null && blocker.gameObject.activeSelf, "modal blocker did not activate with settings");
                settings.onClick.Invoke();
                Assert(!panel.SettingsOpen, "Settings button did not close settings");
                Assert(blocker == null || !blocker.gameObject.activeSelf, "modal blocker did not deactivate with settings");
            }
            finally
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(viewGo); else UnityEngine.Object.DestroyImmediate(viewGo);
                if (Application.isPlaying) UnityEngine.Object.Destroy(panelGo); else UnityEngine.Object.DestroyImmediate(panelGo);
            }
        }

        private static void CaptureDesk(MedievalDeskView view, string path, int width, int height)
        {
            Camera[] cams = view.Cameras;
            Assert(cams != null && cams.Length > 0, "desk cameras missing");
            Assert(SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null, "no graphics device");
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            var resolved = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            RenderTexture prevActive = RenderTexture.active;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            var prevTargets = new RenderTexture[cams.Length];
            var prevRects = new Rect[cams.Length];
            try
            {
                for (int i = 0; i < cams.Length; i++)
                {
                    Camera cam = cams[i];
                    if (cam == null) continue;
                    prevTargets[i] = cam.targetTexture;
                    prevRects[i] = cam.rect;
                    cam.targetTexture = rt;
                    cam.rect = new Rect(0f, 0f, 1f, 1f);
                    cam.Render();
                }
                Graphics.Blit(rt, resolved);
                RenderTexture.active = resolved;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                byte[] png = tex.EncodeToPNG();
                File.WriteAllBytes(path, png);
            }
            finally
            {
                for (int i = 0; i < cams.Length; i++)
                {
                    Camera cam = cams[i];
                    if (cam == null) continue;
                    cam.targetTexture = prevTargets[i];
                    cam.rect = prevRects[i];
                }
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                RenderTexture.ReleaseTemporary(resolved);
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static int DistinctColors(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
            try
            {
                Assert(tex.LoadImage(bytes), "screenshot is not a PNG: " + path);
                Color32[] px = tex.GetPixels32();
                var seen = new HashSet<uint>();
                for (int i = 0; i < px.Length; i += 23) seen.Add(((uint)px[i].r << 16) | ((uint)px[i].g << 8) | px[i].b);
                return seen.Count;
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        private static void MedievalDesk_LocalizedScreenshots()
        {
            var data = LoadProductionData();
            string dir = Path.Combine(RepoRoot, "out", "medieval-desk");
            Directory.CreateDirectory(dir);
            UiSettings.TextScaleIndex = 0;
            UiSettings.DeveloperMode = false;
            foreach (string locale in new[] { "ja", "en" })
            {
                UiSettings.Locale = locale;
                MedievalDeskView view = NewDesk(data, out _, out _);
                try
                {
                    view.Documents.SetText("井戸掘削を進める");
                    view.Documents.Submit();
                    Assert(view.Session.State.Turn == 2, "screenshot desk submit failed");
                    string path = Path.Combine(dir, "desk_" + locale + ".png");
                    CaptureDesk(view, path, 1280, 720);
                    byte[] bytes = File.ReadAllBytes(path);
                    Assert(bytes.Length > 10000, "desk screenshot too small: " + path);
                    Assert(bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47, "desk screenshot is not PNG");
                    int w = (bytes[16] << 24) | (bytes[17] << 16) | (bytes[18] << 8) | bytes[19];
                    int h = (bytes[20] << 24) | (bytes[21] << 16) | (bytes[22] << 8) | bytes[23];
                    Assert(w == 1280 && h == 720, "desk screenshot dimensions changed");
                    Assert(DistinctColors(path) >= 12, "desk screenshot has too few colours");
                    Assert(view.Newspaper.HeadlineText.Length > 0, "newspaper headline missing");
                }
                finally
                {
                    DestroyDesk(view);
                }
            }
        }

        private static void WriteReport()
        {
            string dir = Path.Combine(RepoRoot, "out", "medieval-desk");
            Directory.CreateDirectory(dir);
            var sb = new StringBuilder();
            sb.Append("{\n  \"checks\": [\n");
            for (int i = 0; i < Results.Count; i++)
            {
                string d = Results[i].Detail.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n");
                sb.Append("    { \"name\": \"").Append(Results[i].Name).Append("\", \"passed\": ").Append(Results[i].Passed ? "true" : "false")
                  .Append(", \"detail\": \"").Append(d).Append("\" }").Append(i + 1 < Results.Count ? "," : "").Append("\n");
            }
            sb.Append("  ]\n}\n");
            File.WriteAllText(Path.Combine(dir, "selfcheck-report.json"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
