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
        private RectTransform _sealColumn;
        private UnityEngine.UI.LayoutElement _fieldLayout;
        private bool _compact;
        private GameObject _caveat;
        private UnityEngine.UI.VerticalLayoutGroup _rows;
        private TextMeshProUGUI _counter, _ria, _message, _caption;
        private UnityEngine.UI.Button _seal;
        private RectTransform _sealFace, _sealShadow, _imprint, _bleed;
        private UnityEngine.UI.Image _bleedImage;
        private CanvasGroup _imprintGroup;
        private Tween _imprintFade;
        private Vector3 _sealRest;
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
            // The input scrolls in the upper part; the counter, the RIA preview and the seal are a footer pinned to the bottom,
            // so they stay in view on a short paper and with large text (device check findings 2 and 5).
            RectTransform c = UiFactory.ScrollWithFooter(Paper, 8f, out RectTransform footer);
            _rows = UiFactory.VStack(c, 6f);

            var title = UiFactory.Text("Title", c, UiFonts.SansRegular, UiTheme.PanelTitleSize, UiTheme.InkSoft, TextAlignmentOptions.TopLeft, 0.3f);
            title.text = "書類　条文の起草";
            var note = UiFactory.Text("Syntax", c, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft);
            note.text = "1行に1条。行頭にタグを書ける: [期限:n] [階層:1〜3] [曖昧:0〜1000] [ナッジ] [ナッジ+説明]";

            // --- the input (TMP_InputField, multi-line) ---
            var field = UiFactory.Image("Input", c, UiTheme.WithAlpha(UiTheme.Ink, 0.04f), PaperArt.Rounded, true);
            field.raycastTarget = true;
            _fieldLayout = UiFactory.Layout(field, 120f, 1f, 64f);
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

            // --- the footer: counter, RIA and notes on the left, the seal on the right ---
            var row = UiFactory.HStack(footer, 12f, TextAnchor.LowerLeft);
            row.childForceExpandHeight = false;
            var info = UiFactory.Rect("Info", footer);
            info.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().flexibleWidth = 1f;
            UiFactory.VStack(info, 3f);
            _counter = UiFactory.Text("Counter", info, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft);
            UiFactory.Rule("Rule", info, UiTheme.InkFaint);
            var riaLabel = UiFactory.Text("RiaLabel", info, UiFonts.SansRegular, UiTheme.SectionLabelSize, UiTheme.InkSoft, TextAlignmentOptions.TopLeft, 0.2f);
            riaLabel.text = "影響の見込み (RIA)";
            _ria = UiFactory.Text("Ria", info, UiFonts.SansRegular, UiTheme.NoteSize, UiTheme.Ink, TextAlignmentOptions.TopLeft, 0f, 1.5f);
            var caveat = UiFactory.Text("Caveat", info, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft);
            caveat.text = "※ 見込みは曖昧さの分だけ割り引いた値で、当てにならない場合がある";
            _caveat = caveat.gameObject;
            _message = UiFactory.Text("Message", info, UiFonts.SansRegular, UiTheme.NoteSize, UiTheme.Warning);
            _message.gameObject.SetActive(false);

            float s = DeskConstants.SealSize;
            var sealColumn = UiFactory.Rect("SealColumn", footer);
            _sealColumn = sealColumn;
            var sle = sealColumn.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            sle.preferredWidth = s + 16f;
            sle.minWidth = s + 16f;
            sle.preferredHeight = s + 34f;   // the seal, its rim and its caption
            _caption = UiFactory.Text("Caption", sealColumn, UiFonts.SansRegular, UiTheme.SmallNoteSize, UiTheme.InkSoft, TextAlignmentOptions.Bottom);
            _caption.rectTransform.anchorMin = new Vector2(0f, 0f);
            _caption.rectTransform.anchorMax = new Vector2(1f, 0f);
            _caption.rectTransform.pivot = new Vector2(0.5f, 0f);
            _caption.rectTransform.sizeDelta = new Vector2(24f, 22f);
            _caption.textWrappingMode = TextWrappingModes.NoWrap;
            BuildSeal(sealColumn);

            // --- the imprint the stamp leaves on the paper, the ink soaking around it, and the brief dimming of the sheet ---
            _dim = UiFactory.Image("Dim", Paper.Sheet, new Color(0f, 0f, 0f, 0f));
            UiFactory.Stretch(_dim.rectTransform);
            // the imprint lands on the draft itself (the emptied input), at its lower right, clear of the RIA text below
            _bleed = UiFactory.Image("InkBleed", field.transform, UiTheme.WithAlpha(UiTheme.Vermilion, 0f), PaperArt.InkBleed).rectTransform;
            _imprint = UiFactory.Image("Imprint", field.transform, UiTheme.Vermilion, PaperArt.InkRing).rectTransform;
            foreach (RectTransform rt in new[] { _bleed, _imprint })
            {
                rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(-62f, 58f);
            }
            _bleed.sizeDelta = new Vector2(132f, 132f);
            _imprint.sizeDelta = new Vector2(100f, 100f);
            _bleedImage = _bleed.GetComponent<UnityEngine.UI.Image>();
            _imprintGroup = _imprint.gameObject.AddComponent<CanvasGroup>();
            _imprintGroup.alpha = 0f;
            _imprintGroup.blocksRaycasts = false;
            var mark = UiFactory.Text("Mark", _imprint, UiFonts.SerifBold, 54f, UiTheme.Vermilion, TextAlignmentOptions.Center);
            UiFactory.Stretch(mark.rectTransform);
            mark.text = "令";

            Refresh();
        }

        private void BuildSeal(RectTransform column)
        {
            float s = DeskConstants.SealSize;
            var holder = UiFactory.Rect("Seal", column);
            holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 1f);
            holder.pivot = new Vector2(0.5f, 1f);
            holder.sizeDelta = new Vector2(s, s + 4f);
            holder.anchoredPosition = new Vector2(0f, -2f);

            // shadows: 0 8px 14px black 35% and the rim 0 4px 0 #5E1F18
            var soft = UiFactory.Image("SoftShadow", holder, new Color(0f, 0f, 0f, 0.35f), PaperArt.Circle);
            _sealShadow = soft.rectTransform;
            _sealShadow.anchorMin = _sealShadow.anchorMax = new Vector2(0.5f, 1f);
            _sealShadow.pivot = new Vector2(0.5f, 1f);
            _sealShadow.sizeDelta = new Vector2(s + 10f, s + 10f);
            _sealShadow.anchoredPosition = new Vector2(3f, -8f + 5f);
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
            _sealFace.anchoredPosition3D = new Vector3(0f, -s / 2f, -4f);   // the stamp stands a little above the paper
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
            // the press sinks the stamp by 3 units towards the paper (the rim shadow gets shallower) while it is held
            var press = face.gameObject.AddComponent<PressSink>();
            press.Target = _sealFace;
            _sealRest = _sealFace.anchoredPosition3D;
            press.Rest = _sealRest;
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
                SetMessage("条文が空です。1行に1条を書いてから押印してください。");
                return;
            }
            int limit = UiSettings.StatuteCharLimit;
            for (int i = 0; i < lines.Count; i++)
            {
                if (SlmValidator.CodePointCount(lines[i]) > limit)
                {
                    SetMessage("第" + (i + 1) + "条が " + limit + " 字を超えています。短くしてください。");
                    return;
                }
            }
            string error = _submit(lines);
            if (error != null)
            {
                SetMessage("公布できませんでした: " + error);
                return;
            }
            SetMessage("");
            _input.text = "";
            PlayStamp();
        }

        private void SetMessage(string text)
        {
            _message.text = text;
            _message.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        /// <summary>
        /// The "don" of the seal (UI spec §5.4, §11 D6 the physical stamp): the stamp rises off the paper (scale 1 -> 1.25 and
        /// towards the camera), comes down, squashes for a moment and settles; where it lands the imprint appears and the
        /// vermilion ink soaks into the paper around it, while the sheet dims for a moment. 1000 ms, 200 ms with reduced
        /// motion. Skippable from turn 5 (decision D4). Kept during a loophole event (decision D2). The imprint stays on the
        /// paper until the next statute is written.
        /// </summary>
        private void PlayStamp()
        {
            if (_stampTween != null) _stampTween.Complete();
            if (_imprintFade != null) _imprintFade.Kill();
            bool skippable = _turn() >= UiSettings.RepeatSkipFromTurn;
            const float landAt = 0.35f;
            DeskSounds.Stamp(UiSettings.StampSeconds * landAt);
            Vector3 rest = _sealRest;
            _stampTween = Tweens.Run(UiSettings.StampSeconds, Ease.Linear, p => ApplyStamp(p, rest), () =>
            {
                _sealFace.localScale = Vector3.one;
                _sealFace.anchoredPosition3D = rest;
                _sealShadow.localScale = Vector3.one;
                _dim.color = new Color(0f, 0f, 0f, 0f);
            }, skippable);
        }

        /// <summary>The stamp's picture at progress <paramref name="p"/> (0..1).</summary>
        private void ApplyStamp(float p, Vector3 rest)
        {
            const float landAt = 0.35f;
            // the stamp: up until it lands, a short squash, then back to rest
            float up = p < landAt ? Mathf.Sin(p / landAt * Mathf.PI) : 0f;
            float squash = p >= landAt && p < landAt + 0.12f ? Mathf.Sin((p - landAt) / 0.12f * Mathf.PI) : 0f;
            float scale = 1f + 0.25f * up - 0.04f * squash;
            _sealFace.localScale = new Vector3(scale, scale, 1f);
            _sealFace.anchoredPosition3D = new Vector3(rest.x, rest.y, rest.z - 18f * up + 3f * squash);
            float shadow = 1f + 0.35f * up;
            _sealShadow.localScale = new Vector3(shadow, shadow, 1f);

            // the imprint appears as the stamp lands and settles; the ink spreads into the paper a little longer
            float land = Mathf.Clamp01((p - landAt) / 0.1f);
            _imprintGroup.alpha = 0.9f * land;
            float settle = Mathf.Lerp(1.08f, 1f, Ease.OutCubic(Mathf.Clamp01((p - landAt) / 0.25f)));
            _imprint.localScale = new Vector3(settle, settle, 1f);
            _imprint.localRotation = Quaternion.Euler(0f, 0f, -8f);
            float soak = Ease.OutCubic(Mathf.Clamp01((p - landAt) / (1f - landAt)));
            float bleed = Mathf.Lerp(0.8f, 1.12f, soak);
            _bleed.localScale = new Vector3(bleed, bleed, 1f);
            _bleedImage.color = UiTheme.WithAlpha(UiTheme.Vermilion, 0.26f * land * (1f - 0.35f * soak));

            float dim = p < landAt ? 0f : Mathf.Sin(Mathf.Clamp01((p - landAt) / (1f - landAt)) * Mathf.PI) * 0.12f;
            _dim.color = new Color(0f, 0f, 0f, dim);
        }

        /// <summary>Shows the stamp frozen at progress <paramref name="p"/> (screenshot aid; submits nothing).</summary>
        public void PreviewStamp(float p)
        {
            ApplyStamp(p, _sealRest);
        }

        /// <summary>The next statute starts on a clean sheet: the last imprint fades when the player writes again.</summary>
        private void FadeImprint()
        {
            if (_imprintGroup.alpha <= 0f || (_imprintFade != null && !_imprintFade.Done)) return;
            float from = _imprintGroup.alpha;
            Color bleedFrom = _bleedImage.color;
            _imprintFade = Tweens.Run(UiSettings.FadeSeconds, Ease.OutCubic, q =>
            {
                _imprintGroup.alpha = from * (1f - q);
                _bleedImage.color = UiTheme.WithAlpha(bleedFrom, bleedFrom.a * (1f - q));
            });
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
            _caption.text = _runEnded ? "任期満了" : "押印して公布";   // short: the column is only as wide as the seal

            if (text.Length > 0) FadeImprint();
            List<string> lines = Lines(text);
            int limit = UiSettings.StatuteCharLimit;
            int currentLen = SlmValidator.CodePointCount(CurrentLine(text, caret).Trim());
            int remaining = limit - currentLen;
            var sb = new StringBuilder();
            sb.Append("この条 残り ");
            if (remaining < 0) sb.Append("<color=").Append(UiTheme.Tag(UiTheme.Warning)).Append(">");
            sb.Append(remaining.ToString(CultureInfo.InvariantCulture)).Append(" 字");
            if (remaining < 0) sb.Append(" (超過)</color>");
            sb.Append("　·　今期 ").Append(lines.Count).Append(" 条");
            _counter.text = sb.ToString();

            _ria.text = Ria(lines);
        }

        private string Ria(List<string> lines)
        {
            if (lines.Count == 0) return "<color=" + UiTheme.Tag(UiTheme.InkSoft) + ">条文を書くと、ここに分野と向きの見込みが出る</color>";
            var sb = new StringBuilder();
            const int shown = 4;   // the footer stays short: the first four statutes, then a count
            for (int i = 0; i < lines.Count && i < shown; i++)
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
                // the blocks and "信頼度 n%" wrap as one piece, never inside the word (PC play check F6)
                sb.Append("<nobr><color=").Append(UiTheme.Tag(UiTheme.Vermilion)).Append('>').Append(new string('■', filled)).Append("</color>");
                sb.Append("<color=").Append(UiTheme.Tag(UiTheme.InkFaint)).Append('>').Append(new string('■', 5 - filled)).Append("</color>");
                sb.Append(" 信頼度 ").Append((confidence / 10).ToString(CultureInfo.InvariantCulture)).Append("%</nobr>");
            }
            if (lines.Count > shown) sb.Append("\n<color=").Append(UiTheme.Tag(UiTheme.InkSoft)).Append(">ほか ").Append(lines.Count - shown).Append(" 条</color>");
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
        /// <summary>The draft has the focus (the phone's keyboard is up for it).</summary>
        public bool InputFocused
        {
            get { return _input != null && _input.isFocused && Paper.Root.gameObject.activeInHierarchy; }
        }

        /// <summary>
        /// While the phone's keyboard is up the draft keeps only its minimum height (64 units, about two lines) and the RIA's
        /// caveat is hidden, so that the footer with the seal follows right under the draft and both fit above the keyboard
        /// (device check finding 6; on the edge 40 neo 427 px stay above Gboard). Off again when the keyboard goes.
        /// </summary>
        public void SetCompact(bool on)
        {
            if (_compact == on || _fieldLayout == null) return;
            _compact = on;
            _fieldLayout.flexibleHeight = on ? 0f : 1f;
            _fieldLayout.preferredHeight = on ? _fieldLayout.minHeight : 120f;
            _caveat.SetActive(!on);   // the RIA's caveat steps aside too: it sets the footer's height in a narrow column
            // the rows sit at the bottom of the scroll view, so the draft lies right on top of the footer (seal)
            _rows.childAlignment = on ? TextAnchor.LowerLeft : TextAnchor.UpperLeft;
        }

        /// <summary>
        /// The world point that must clear the keyboard: the lower of the draft field's bottom and the seal's bottom edge (the
        /// stamp itself, at rest, not its caption). The desk is lifted until this point sits above the keyboard.
        /// </summary>
        public Vector3 KeyboardAnchor(System.Func<Vector3, float> screenY)
        {
            var corners = new Vector3[4];
            ((RectTransform)_input.transform).GetWorldCorners(corners);
            Vector3 lowest = screenY(corners[0]) < screenY(corners[1]) ? corners[0] : corners[1];
            // the seal column: the stamp (SealSize) at its top, the caption below it
            _sealColumn.GetWorldCorners(corners);
            Vector3 top = (corners[1] + corners[2]) * 0.5f, bottom = (corners[0] + corners[3]) * 0.5f;
            float height = _sealColumn.rect.height;
            Vector3 seal = height > 1f ? Vector3.Lerp(top, bottom, Mathf.Clamp01(DeskConstants.SealSize / height)) : bottom;
            return screenY(seal) < screenY(lowest) ? seal : lowest;
        }

        /// <summary>The draft field's highest corner (world): it must stay on screen when the desk is lifted.</summary>
        public Vector3 DraftTop(System.Func<Vector3, float> screenY)
        {
            var corners = new Vector3[4];
            ((RectTransform)_input.transform).GetWorldCorners(corners);
            Vector3 top = corners[0];
            foreach (Vector3 c in corners)
            {
                if (screenY(c) > screenY(top)) top = c;
            }
            return top;
        }

        public void Tick()
        {
            if (_input != null && _input.isFocused && _input.caretPosition != _previewedCaret) Refresh();
        }
    }

    /// <summary>Sinks a target while the pointer holds it (the seal's :active state, translateY(3px)): down on the paper and towards the desk.</summary>
    public sealed class PressSink : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public RectTransform Target;
        public Vector3 Rest;
        public float Sink = 3f;

        public void OnPointerDown(PointerEventData e)
        {
            var b = GetComponent<UnityEngine.UI.Selectable>();
            if (b != null && !b.interactable) return;
            Target.anchoredPosition3D = Rest + new Vector3(0f, -Sink, Sink);
            Target.localScale = new Vector3(0.97f, 0.97f, 1f);
        }

        public void OnPointerUp(PointerEventData e)
        {
            Release();
        }

        public void OnPointerExit(PointerEventData e)
        {
            Release();
        }

        private void Release()
        {
            Target.anchoredPosition3D = Rest;
            Target.localScale = Vector3.one;
        }
    }
}
