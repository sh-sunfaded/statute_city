using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using StatuteCity.Core;
using StatuteCity.Slm;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// The documents panel (left column, UI spec §5.3/§5.4): the statute input (Noto Sans JP, decision D5), the RIA preview
    /// (axis, direction and a confidence bar reduced by ambiguity, with the "may be unreliable" note), the remaining characters
    /// and valid statutes, and the vermilion seal that enacts the turn with the 1000 ms stamp.
    /// The preview uses Engine.Preview, which never changes the game state.
    /// </summary>
    public sealed class DocumentPanel
    {
        private readonly Engine _engine;
        private readonly Func<List<string>, string> _submit;   // returns null on success, otherwise a message for the player
        private readonly Func<int> _turn;

        public PaperPanel Paper { get; private set; }

        private TMP_InputField _input;
        private TextMeshProUGUI _counter, _ria, _message, _caption;
        private UnityEngine.UI.Button _seal;
        private RectTransform _sealFace, _imprint;
        private CanvasGroup _imprintGroup;
        private UnityEngine.UI.Image _dim;
        private string _previewedText;
        private int _previewedCaret = -1;
        private bool _runEnded;
        private Tween _stampTween;

        public DocumentPanel(Transform parent, Engine engine, Func<List<string>, string> submit, Func<int> turn)
        {
            _engine = engine;
            _submit = submit;
            _turn = turn;
            Build(parent);
        }

        private void Build(Transform parent)
        {
            Paper = UiFactory.Paper("Documents", parent, 18f, 14f);
            RectTransform c = UiFactory.ScrollContent(Paper);
            UiFactory.VStack(c, 6f);

            var title = UiFactory.Text("Title", c, UiFonts.SansRegular, UiTheme.PanelTitleSize, UiTheme.InkSoft, TextAlignmentOptions.TopLeft, 0.3f);
            title.text = "書類　条文の起草";
            var note = UiFactory.Text("Syntax", c, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft);
            note.text = "1行に1条。行頭にタグを書ける: [期限:n] [階層:1〜3] [曖昧:0〜1000] [ナッジ] [ナッジ+説明]";

            // --- the input (TMP_InputField, multi-line) ---
            var field = UiFactory.Image("Input", c, UiTheme.WithAlpha(UiTheme.Ink, 0.04f), PaperArt.Rounded, true);
            field.raycastTarget = true;
            UiFactory.Layout(field, 120f, 1f, 80f);
            var border = UiFactory.Image("Border", field.transform, UiTheme.InkFaint, PaperArt.Rounded, true);
            UiFactory.Stretch(border.rectTransform);
            border.fillCenter = false;
            border.pixelsPerUnitMultiplier = 4f;   // a 1-unit line from the 4px sprite border
            var viewport = UiFactory.Stretch(UiFactory.Rect("Viewport", field.transform), 10f, 8f, 10f, 8f);
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var text = UiFactory.Text("Text", viewport, UiFonts.SansRegular, UiTheme.StatuteInputSize, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0f, 1.7f);
            UiFactory.Stretch(text.rectTransform);
            text.richText = false;
            var placeholder = UiFactory.Text("Placeholder", viewport, UiFonts.SansRegular, UiTheme.StatuteInputSize, UiTheme.WithAlpha(UiTheme.Ink, 0.35f), TextAlignmentOptions.TopLeft, 0f, 1.7f);
            UiFactory.Stretch(placeholder.rectTransform);
            placeholder.text = "例: 財政の健全化のため、歳出の見直しを行う";
            _input = field.gameObject.AddComponent<TMP_InputField>();
            _input.textViewport = viewport;
            _input.textComponent = text;
            _input.placeholder = placeholder;
            _input.lineType = TMP_InputField.LineType.MultiLineNewline;
            _input.richText = false;
            _input.caretColor = UiTheme.Ink;
            _input.selectionColor = UiTheme.WithAlpha(UiTheme.Vermilion, 0.25f);
            _input.customCaretColor = true;
            _input.fontAsset = UiFonts.SansRegular;
            _input.pointSize = UiTheme.StatuteInputSize * UiSettings.TextScale;
            _input.onValueChanged.AddListener(_ => Refresh());

            _counter = UiFactory.Text("Counter", c, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft);

            UiFactory.Rule("Rule", c, UiTheme.InkFaint);
            var riaLabel = UiFactory.Text("RiaLabel", c, UiFonts.SansRegular, UiTheme.SectionLabelSize, UiTheme.InkSoft, TextAlignmentOptions.TopLeft, 0.2f);
            riaLabel.text = "影響の見込み (RIA)";
            _ria = UiFactory.Text("Ria", c, UiFonts.SansRegular, UiTheme.NoteSize, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0f, 1.5f);
            UiFactory.Layout(_ria, -1f, 1f, 40f);
            var caveat = UiFactory.Text("Caveat", c, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft);
            caveat.text = "※ 見込みは曖昧さの分だけ割り引いた値で、当てにならない場合がある";
            _message = UiFactory.Text("Message", c, UiFonts.SansRegular, UiTheme.NoteSize, UiTheme.Warning);

            // --- the seal row, pinned to the bottom of the paper outside the scroll view so it is always in reach ---
            const float sealRowH = DeskConstants.SealSize + 20f;   // the seal, its 4-unit rim and its soft shadow
            var row = UiFactory.Rect("SealRow", Paper.Content);
            row.anchorMin = new Vector2(0f, 0f);
            row.anchorMax = new Vector2(1f, 0f);
            row.pivot = new Vector2(0.5f, 0f);
            row.sizeDelta = new Vector2(0f, sealRowH);
            row.anchoredPosition = Vector2.zero;
            var scrollView = (RectTransform)c.parent;
            scrollView.offsetMin = new Vector2(scrollView.offsetMin.x, sealRowH + 4f);
            _caption = UiFactory.Text("Caption", row, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft, TextAlignmentOptions.Right);
            _caption.rectTransform.anchorMin = new Vector2(0f, 0f);
            _caption.rectTransform.anchorMax = new Vector2(1f, 1f);
            _caption.rectTransform.offsetMin = new Vector2(0f, 0f);
            _caption.rectTransform.offsetMax = new Vector2(-(DeskConstants.SealSize + 14f), 0f);
            _caption.alignment = TextAlignmentOptions.MidlineRight;
            BuildSeal(row);

            // --- the imprint left on the paper by the stamp (.seal-imprint) and the brief dimming of the sheet ---
            _dim = UiFactory.Image("Dim", Paper.Sheet, new Color(0f, 0f, 0f, 0f));
            UiFactory.Stretch(_dim.rectTransform);
            var imprint = UiFactory.Image("Imprint", Paper.Sheet, UiTheme.WithAlpha(UiTheme.Vermilion, 0f), PaperArt.Rounded, true);
            imprint.fillCenter = false;
            imprint.pixelsPerUnitMultiplier = 0.8f;   // a 5-unit border from the 4px sprite border
            _imprint = imprint.rectTransform;
            _imprint.anchorMin = _imprint.anchorMax = new Vector2(1f, 0f);
            _imprint.pivot = new Vector2(0.5f, 0.5f);
            _imprint.sizeDelta = new Vector2(96f, 96f);
            _imprint.anchoredPosition = new Vector2(-28f - 48f - DeskConstants.SealSize - 20f, 12f + 48f);
            _imprintGroup = _imprint.gameObject.AddComponent<CanvasGroup>();
            _imprintGroup.alpha = 0f;
            _imprintGroup.blocksRaycasts = false;
            imprint.color = UiTheme.Vermilion;
            var mark = UiFactory.Text("Mark", _imprint, UiFonts.SerifBold, 54f, UiTheme.Vermilion, TextAlignmentOptions.Center);
            UiFactory.Stretch(mark.rectTransform);
            mark.text = "令";

            Refresh();
        }

        private void BuildSeal(RectTransform row)
        {
            float s = DeskConstants.SealSize;
            var holder = UiFactory.Rect("Seal", row);
            holder.anchorMin = holder.anchorMax = new Vector2(1f, 0.5f);
            holder.pivot = new Vector2(1f, 0.5f);
            holder.sizeDelta = new Vector2(s, s + 4f);
            holder.anchoredPosition = new Vector2(-4f, 0f);

            // shadows: 0 8px 14px black 35% and the rim 0 4px 0 #5E1F18
            var soft = UiFactory.Image("SoftShadow", holder, new Color(0f, 0f, 0f, 0.35f), PaperArt.Circle);
            soft.rectTransform.anchorMin = soft.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            soft.rectTransform.pivot = new Vector2(0.5f, 1f);
            soft.rectTransform.sizeDelta = new Vector2(s + 10f, s + 10f);
            soft.rectTransform.anchoredPosition = new Vector2(0f, -8f + 5f);
            var rim = UiFactory.Image("Rim", holder, UiTheme.SealRim, PaperArt.Circle);
            rim.rectTransform.anchorMin = rim.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            rim.rectTransform.pivot = new Vector2(0.5f, 1f);
            rim.rectTransform.sizeDelta = new Vector2(s, s);
            rim.rectTransform.anchoredPosition = new Vector2(0f, -4f);

            var face = UiFactory.Image("Face", holder, Color.white, PaperArt.SealFace);
            face.raycastTarget = true;
            _sealFace = face.rectTransform;
            _sealFace.anchorMin = _sealFace.anchorMax = new Vector2(0.5f, 1f);
            _sealFace.pivot = new Vector2(0.5f, 0.5f);
            _sealFace.sizeDelta = new Vector2(s, s);
            _sealFace.anchoredPosition = new Vector2(0f, -s / 2f);
            var glyph = UiFactory.Text("Glyph", _sealFace, UiFonts.SerifBold, UiTheme.SealGlyphSize, UiTheme.Paper, TextAlignmentOptions.Center);
            UiFactory.Stretch(glyph.rectTransform);
            glyph.text = "令";

            _seal = face.gameObject.AddComponent<UnityEngine.UI.Button>();
            _seal.targetGraphic = face;
            var colors = _seal.colors;
            colors.disabledColor = new Color(0.62f, 0.6f, 0.58f, 1f);   // grayscale(0.7) brightness(0.85), roughly
            colors.pressedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
            _seal.colors = colors;
            _seal.onClick.AddListener(OnSeal);
            // the press sinks by 3 units (the rim shadow gets shallower): a small handler moves the face while it is held
            var press = face.gameObject.AddComponent<PressSink>();
            press.Target = _sealFace;
            press.Rest = _sealFace.anchoredPosition;
            press.Sink = 3f;
        }

        /// <summary>Called when the state changes (new turn, reset).</summary>
        public void OnState(GameState s)
        {
            _runEnded = s.RunEnded;
            Refresh();
        }

        public void ApplyTextScale()
        {
            if (_input != null) _input.pointSize = UiTheme.StatuteInputSize * UiSettings.TextScale;
        }

        private void OnSeal()
        {
            if (_runEnded) return;
            List<string> lines = Lines(_input.text);
            if (lines.Count == 0)
            {
                _message.text = "条文が空です。1行に1条を書いてから押印してください。";
                return;
            }
            int limit = UiSettings.StatuteCharLimit;
            for (int i = 0; i < lines.Count; i++)
            {
                if (SlmValidator.CodePointCount(lines[i]) > limit)
                {
                    _message.text = "第" + (i + 1) + "条が " + limit + " 字を超えています。短くしてください。";
                    return;
                }
            }
            string error = _submit(lines);
            if (error != null)
            {
                _message.text = "公布できませんでした: " + error;
                return;
            }
            _message.text = "";
            _input.text = "";
            PlayStamp();
        }

        /// <summary>
        /// The "don" of the seal (UI spec §5.4): the seal scales 1 -> 1.25 -> 1 over the stamp time, the imprint lands with an
        /// overshoot, and the sheet dims for a moment. 200 ms with reduced motion. Skippable from turn 5 (decision D4).
        /// Kept during a loophole event (decision D2).
        /// </summary>
        private void PlayStamp()
        {
            if (_stampTween != null) _stampTween.Complete();
            bool skippable = _turn() >= UiSettings.RepeatSkipFromTurn;
            _stampTween = Tweens.Run(UiSettings.StampSeconds, Ease.Linear, p =>
            {
                float up = p < 0.35f ? p / 0.35f : 1f - (p - 0.35f) / 0.65f;
                float scale = 1f + 0.25f * Mathf.Sin(Mathf.Clamp01(up) * Mathf.PI * 0.5f);
                _sealFace.localScale = new Vector3(scale, scale, 1f);
                float land = Ease.OutBack(Mathf.Clamp01((p - 0.3f) / 0.7f));
                float imprintScale = Mathf.LerpUnclamped(1.9f, 1f, land);
                _imprint.localScale = new Vector3(imprintScale, imprintScale, 1f);
                _imprint.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpUnclamped(-18f, -8f, land));
                _imprintGroup.alpha = 0.85f * Mathf.Clamp01((p - 0.3f) / 0.25f);
                float dim = p < 0.4f ? 0f : Mathf.Sin(Mathf.Clamp01((p - 0.4f) / 0.6f) * Mathf.PI) * 0.12f;
                _dim.color = new Color(0f, 0f, 0f, dim);
            }, () =>
            {
                _sealFace.localScale = Vector3.one;
                _dim.color = new Color(0f, 0f, 0f, 0f);
                // the imprint fades away with the next paper-fade so the next statute starts on a clean sheet
                Tweens.Run(UiSettings.FadeSeconds * 2f, Ease.OutCubic, q => _imprintGroup.alpha = 0.85f * (1f - q), null, skippable);
            }, skippable);
        }

        private void Refresh()
        {
            if (_input == null) return;
            string text = _input.text ?? "";
            int caret = _input.caretPosition;
            if (text == _previewedText && caret == _previewedCaret && _seal.interactable == !_runEnded) return;
            _previewedText = text;
            _previewedCaret = caret;

            _seal.interactable = !_runEnded;
            _caption.text = _runEnded ? "任期満了。押印できません" : "押印して公布";

            List<string> lines = Lines(text);
            int limit = UiSettings.StatuteCharLimit;
            int currentLen = SlmValidator.CodePointCount(CurrentLine(text, caret).Trim());
            int remaining = limit - currentLen;
            var sb = new StringBuilder();
            sb.Append("この条 残り ");
            if (remaining < 0) sb.Append("<color=").Append(UiTheme.Tag(UiTheme.Warning)).Append(">");
            sb.Append(remaining.ToString(CultureInfo.InvariantCulture)).Append(" 字");
            if (remaining < 0) sb.Append(" (超過)</color>");
            sb.Append("　·　今期の条文 ").Append(lines.Count).Append(" 条");
            _counter.text = sb.ToString();

            _ria.text = Ria(lines);
        }

        private string Ria(List<string> lines)
        {
            if (lines.Count == 0) return "<color=" + UiTheme.Tag(UiTheme.InkSoft) + ">条文を書くと、ここに分野と向きの見込みが出る</color>";
            var sb = new StringBuilder();
            for (int i = 0; i < lines.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append("第").Append(i + 1).Append("条　");
                var p = _engine.Preview(lines[i]);
                if (!p.IsOk)
                {
                    sb.Append("<color=").Append(UiTheme.Tag(UiTheme.Warning)).Append(">本文がない (タグだけの行)</color>");
                    continue;
                }
                if (p.Value.Axis < 0)
                {
                    sb.Append("<color=").Append(UiTheme.Tag(UiTheme.InkSoft)).Append(">対応する分野なし (効果なし)</color>");
                    continue;
                }
                string arrow = p.Value.Score > 0 ? "↑" : p.Value.Score < 0 ? "↓" : "→";
                sb.Append(SlmPrompts.AxisName(p.Value.Axis)).Append(' ').Append(arrow).Append("  ");
                // confidence = 1 - ambiguity, five blocks
                int confidence = Constants.Scale - p.Value.Ambiguity;
                int filled = Mathf.Clamp(Mathf.RoundToInt(confidence / 200f), 0, 5);
                sb.Append("<color=").Append(UiTheme.Tag(UiTheme.Vermilion)).Append('>').Append(new string('■', filled)).Append("</color>");
                sb.Append("<color=").Append(UiTheme.Tag(UiTheme.InkFaint)).Append('>').Append(new string('■', 5 - filled)).Append("</color>");
                sb.Append(" 信頼度 ").Append((confidence / 10).ToString(CultureInfo.InvariantCulture)).Append('%');
            }
            return sb.ToString();
        }

        private static string CurrentLine(string text, int caret)
        {
            if (string.IsNullOrEmpty(text)) return "";
            caret = Mathf.Clamp(caret, 0, text.Length);
            int start = text.LastIndexOf('\n', Math.Max(0, caret - 1));
            if (caret == 0) start = -1;
            int end = text.IndexOf('\n', caret);
            if (end < 0) end = text.Length;
            return text.Substring(start + 1, end - start - 1);
        }

        /// <summary>Non-blank lines, trimmed: one statute per line.</summary>
        public static List<string> Lines(string text)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(text)) return list;
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string t = raw.Trim();
                if (t.Length > 0) list.Add(t);
            }
            return list;
        }

        /// <summary>Called every frame by the desk: the caret moves without a value change.</summary>
        public void Tick()
        {
            if (_input != null && _input.isFocused && _input.caretPosition != _previewedCaret) Refresh();
        }
    }

    /// <summary>Moves a target down while the pointer holds it (the seal's :active state, translateY(3px)).</summary>
    public sealed class PressSink : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public RectTransform Target;
        public Vector2 Rest;
        public float Sink = 3f;

        public void OnPointerDown(PointerEventData e)
        {
            var b = GetComponent<UnityEngine.UI.Selectable>();
            if (b != null && !b.interactable) return;
            Target.anchoredPosition = Rest + new Vector2(0f, -Sink);
        }

        public void OnPointerUp(PointerEventData e)
        {
            Target.anchoredPosition = Rest;
        }

        public void OnPointerExit(PointerEventData e)
        {
            Target.anchoredPosition = Rest;
        }
    }
}
