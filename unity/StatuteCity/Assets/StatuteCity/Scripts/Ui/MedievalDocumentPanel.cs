using System;
using System.Collections.Generic;
using StatuteCity.Core;
using StatuteCity.Slm;
using TMPro;
using UnityEngine;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// Medieval statute input / RIA preview. D11 is inherited from the legacy desk: one line is one statute, the leading
    /// middle dot is inserted automatically, dots are stripped before submission, and each statute line is limited to 50
    /// Unicode code points including its leading dot. It uses only the production medieval core data for preview; it never
    /// changes the state.
    /// </summary>
    public sealed class MedievalDocumentPanel
    {
        private readonly MedievalCoreData _data;
        private readonly Func<List<string>, string> _submit;
        private readonly Func<int> _turn;

        public PaperPanel Paper { get; private set; }
        public string LastMessage { get; private set; } = "";
        public int SubmittedTurns { get; private set; }

        private TMP_InputField _input;
        private TextMeshProUGUI _title, _syntax, _placeholder, _counter, _preview, _message, _sealText;
        private UnityEngine.UI.Button _seal;
        private bool _fixing;
        private bool _runEnded;
        private int _lastValidCount;
        private int _counterCaret = 1;

        public MedievalDocumentPanel(Transform parent, MedievalCoreData data, Func<List<string>, string> submit, Func<int> turn)
        {
            _data = data;
            _submit = submit;
            _turn = turn;
            Build(parent);
        }

        public int MaxChars { get { return UiSettings.StatuteCharLimit; } }
        public string CurrentText { get { return _input == null ? "" : _input.text; } }
        public bool InputFocused { get { return _input != null && _input.isFocused; } }

        private void Build(Transform parent)
        {
            Paper = UiFactory.Paper("MedievalDocuments", parent, 18f, 14f);
            RectTransform c = Paper.Content;
            UiFactory.VStack(c, 6f);

            _title = UiFactory.Text("Title", c, UiFonts.SansMedium, UiTheme.PanelTitleSize, UiTheme.InkSoft, TextAlignmentOptions.TopLeft, 0.3f);
            _title.text = MedievalUiText.Loc("medieval.doc.title", UiSettings.Japanese ? "条文" : "Statutes");
            _syntax = UiFactory.Text("Syntax", c, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft);
            _syntax.text = MedievalUiText.Loc("medieval.doc.syntax", UiSettings.Japanese ? "1行に1条。点は自動で付き、提出時に除かれる。" : "One statute per line. Dots are added automatically and removed on submit.");

            var field = UiFactory.Image("Input", c, UiTheme.WithAlpha(UiTheme.Ink, 0.04f), PaperArt.Rounded, true);
            field.raycastTarget = true;
            UiFactory.Layout(field, 132f, 1f, 64f);
            var border = UiFactory.Image("Border", field.transform, UiTheme.InkFaint, PaperArt.Rounded, true);
            UiFactory.Stretch(border.rectTransform);
            border.fillCenter = false;
            border.pixelsPerUnitMultiplier = 4f;
            var viewport = UiFactory.Stretch(UiFactory.Rect("Viewport", field.transform), 10f, 8f, 10f, 8f);
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var text = UiFactory.Text("Text", viewport, UiFonts.SansRegular, UiTheme.StatuteInputSize, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0f, 1.7f);
            UiFactory.Stretch(text.rectTransform);
            text.richText = false;
            _placeholder = UiFactory.Text("Placeholder", viewport, UiFonts.SansRegular, UiTheme.StatuteInputSize, UiTheme.WithAlpha(UiTheme.Ink, 0.35f), TextAlignmentOptions.TopLeft, 0f, 1.7f);
            UiFactory.Stretch(_placeholder.rectTransform);
            _placeholder.text = MedievalUiText.Loc("medieval.doc.placeholder", UiSettings.Japanese ? "条文を入力" : "Enter a statute");
            _input = field.gameObject.AddComponent<TMP_InputField>();
            _input.textViewport = viewport;
            _input.textComponent = text;
            _input.placeholder = _placeholder;
            _input.lineType = TMP_InputField.LineType.MultiLineNewline;
            _input.richText = false;
            _input.caretColor = UiTheme.Ink;
            _input.selectionColor = UiTheme.WithAlpha(UiTheme.Vermilion, 0.25f);
            _input.customCaretColor = true;
            _input.fontAsset = UiFonts.SansRegular;
            _input.pointSize = UiTheme.StatuteInputSize * UiSettings.TextScale;
            _input.onValueChanged.AddListener(_ => OnInputChanged());
            _input.SetTextWithoutNotify("・");
            _input.stringPosition = 1;
            _input.caretPosition = 1;
            _counterCaret = 1;

            _counter = UiFactory.Text("Counter", c, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft);
            _counter.textWrappingMode = TextWrappingModes.Normal;
            _preview = UiFactory.Text("Preview", c, UiFonts.SansRegular, UiTheme.NoteSize, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0f, 1.4f);
            _message = UiFactory.Text("Message", c, UiFonts.SansRegular, UiTheme.NoteSize, UiTheme.Warning);
            _message.gameObject.SetActive(false);

            _seal = UiFactory.Button("MedievalSeal", c, "", UiFonts.SansMedium, 16f, UiTheme.Paper, UiTheme.Vermilion, OnSealClicked, out _sealText);
            _sealText.text = MedievalUiText.Loc("medieval.doc.seal", UiSettings.Japanese ? "提出" : "Enact");
            UiFactory.Layout(_seal, 48f, 0f, 48f);

            Refresh(null);
        }

        private void OnInputChanged()
        {
            if (_fixing) return;
            string text = _input.text ?? "";
            int caret = _input.isFocused ? _input.stringPosition : text.Length;
            string fixedText = DocumentPanel.EnsureDots(text, caret, out int newCaret);
            if (!string.Equals(fixedText, text, StringComparison.Ordinal))
            {
                _fixing = true;
                _input.SetTextWithoutNotify(fixedText);
                _input.stringPosition = Mathf.Clamp(newCaret, 0, fixedText.Length);
                _input.caretPosition = Mathf.Clamp(newCaret, 0, fixedText.Length);
                _fixing = false;
            }
            _counterCaret = Mathf.Clamp(caret, 0, fixedText.Length);
            Refresh(null);
        }

        public void SetText(string text)
        {
            if (_input == null) return;
            _fixing = true;
            _input.SetTextWithoutNotify(DocumentPanel.EnsureDots(text ?? "", (text ?? "").Length, out int caret));
            int clamped = Mathf.Clamp(caret, 0, _input.text.Length);
            _input.stringPosition = clamped;
            _input.caretPosition = Mathf.Clamp(caret, 0, _input.text.Length);
            _counterCaret = clamped;
            _fixing = false;
            Refresh(null);
        }

        public void Submit()
        {
            OnSealClicked();
        }

        private void OnSealClicked()
        {
            if (_runEnded)
            {
                Message(MedievalUiText.Loc("medieval.doc.ended", "This run has ended."));
                return;
            }
            string raw = _input.text ?? "";
            var bodies = DocumentPanel.Bodies(raw);
            if (bodies.Count == 0)
            {
                Message(MedievalUiText.Loc("medieval.doc.empty", "Enter at least one statute."));
                return;
            }
            var shown = DisplayLines(raw);
            for (int i = 0; i < shown.Count; i++)
            {
                if (SlmValidator.CodePointCount(shown[i]) > MaxChars)
                {
                    Message(MedievalUiText.FormatCount("medieval.doc.over", "Article {0}: at most {1} characters including the dot.", i + 1, MaxChars));
                    return;
                }
            }
            string error = _submit == null ? "no submit handler" : _submit(bodies);
            if (!string.IsNullOrEmpty(error))
            {
                Message(error);
                return;
            }
            SubmittedTurns++;
            Message("");
            SetText("・");
        }

        private void Message(string text)
        {
            LastMessage = text ?? "";
            if (_message != null)
            {
                _message.text = LastMessage;
                _message.gameObject.SetActive(LastMessage.Length > 0);
            }
        }

        public void OnPublicState(JsonValue pub, JsonValue report)
        {
            if (pub == null) return;
            _runEnded = BoolOf(pub.Get("runEnded"));
            _lastValidCount = IntOf(pub.Get("validCount"));
            Refresh(pub);
        }

        private void Refresh(JsonValue pub)
        {
            if (_input == null || _counter == null) return;
            string raw = _input.text ?? "";
            int caret = Mathf.Clamp(_counterCaret, 0, raw.Length);
            int lineChars = SlmValidator.CodePointCount(CurrentLine(raw, caret).Trim());
            int remaining = Mathf.Max(0, MaxChars - lineChars);
            int over = Mathf.Max(0, lineChars - MaxChars);
            string status = over > 0
                ? MedievalUiText.FormatCount("medieval.doc.counter.over", "Over by {0} characters", over)
                : MedievalUiText.Loc("medieval.doc.counter.within", "Within limit");
            int turn = _turn != null ? _turn() : 0;
            int inputLines = DocumentPanel.Bodies(raw).Count;
            _counter.text = MedievalUiText.FormatCount("medieval.doc.counter", "Turn {0} | This line: {1} left | {2} | valid {3} | lines {4}",
                turn, remaining, status, _lastValidCount, inputLines);
            if (_seal != null) _seal.interactable = !_runEnded;
            RefreshPreview();
        }

        /// <summary>Called every frame by the desk so caret movement across statute lines updates the counter.</summary>
        public void Tick()
        {
            if (_input == null) return;
            string t = _input.text ?? "";
            int c = Mathf.Clamp(_input.stringPosition, 0, t.Length);
            bool collapsed = _input.selectionStringAnchorPosition == _input.selectionStringFocusPosition;
            if (collapsed && c < t.Length && (c == 0 || t[c - 1] == '\n') && t[c] == '・')
            {
                c++;
                _input.stringPosition = c;
            }
            if (c != _counterCaret)
            {
                _counterCaret = c;
                Refresh(null);
            }
        }

        private static string CurrentLine(string text, int caret)
        {
            if (string.IsNullOrEmpty(text)) return "";
            caret = Mathf.Clamp(caret, 0, text.Length);
            int start = caret == 0 ? -1 : text.LastIndexOf('\n', caret - 1);
            int end = text.IndexOf('\n', caret);
            if (end < 0) end = text.Length;
            return text.Substring(start + 1, end - start - 1);
        }

        private static List<string> DisplayLines(string text)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(text)) return list;
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string t = raw.Trim();
                if (t.Length == 0) continue;
                string body = t[0] == '・' ? t.Substring(1).Trim() : t;
                if (body.Length > 0) list.Add(t);
            }
            return list;
        }

        private void RefreshPreview()
        {
            if (_preview == null) return;
            string raw = _input == null ? "" : _input.text;
            var bodies = DocumentPanel.Bodies(raw);
            if (bodies.Count == 0)
            {
                _preview.text = "";
                return;
            }
            var parsed = MedievalStatuteParser.ParseStatute(bodies[0], 1, 0, _data);
            if (!parsed.IsOk || parsed.Value.Axis == MedievalConstants.NoAxis || parsed.Value.Delta == 0)
            {
                _preview.text = MedievalUiText.Loc("medieval.doc.preview.none", "Preview: no axis effect");
                return;
            }
            Statute s = parsed.Value;
            string axis = MedievalUiText.AxisName(s.Axis);
            string dir = MedievalUiText.Loc(s.Delta > 0 ? "medieval.doc.preview.up" : "medieval.doc.preview.down", s.Delta > 0 ? "up" : "down");
            _preview.text = MedievalUiText.FormatCount("medieval.doc.preview", "Preview: {0} / {1}", axis, dir);
        }

        public void ApplyLocale()
        {
            if (_title == null) return;
            _title.text = MedievalUiText.Loc("medieval.doc.title", UiSettings.Japanese ? "条文" : "Statutes");
            _syntax.text = MedievalUiText.Loc("medieval.doc.syntax", UiSettings.Japanese ? "1行に1条。点は自動で付き、提出時に除かれる。" : "One statute per line. Dots are added automatically and removed on submit.");
            _placeholder.text = MedievalUiText.Loc("medieval.doc.placeholder", UiSettings.Japanese ? "条文を入力" : "Enter a statute");
            _sealText.text = MedievalUiText.Loc("medieval.doc.seal", UiSettings.Japanese ? "提出" : "Enact");
            Refresh(null);
        }

        public void ApplyTextScale()
        {
            if (_input != null) _input.pointSize = UiTheme.StatuteInputSize * UiSettings.TextScale;
        }

        private static bool BoolOf(JsonValue v) { return v != null && v.Kind == JsonKind.Bool && v.BoolValue; }
        private static int IntOf(JsonValue v) { return v != null && v.Kind == JsonKind.Integer ? (int)v.IntValue : 0; }
    }
}
