using System;
using System.Linq;
using System.Collections.Generic;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A one-line text field drawn in the figure. A click puts the caret in it (it takes the keyboard:
    /// <see cref="UserInputProcessor.KeyboardFocus"/>), and a click elsewhere or Escape leaves it. It handles typing,
    /// Backspace, Delete, the arrows, Home and End, Shift to select, Ctrl+A, undo and redo (Ctrl+Z, Ctrl+Y), and a drag to
    /// select with the mouse;
    /// Enter raises <see cref="Submitted"/> (in a <see cref="Dialog"/>, when nothing handles it, it presses the default button). <see cref="TextChanged"/> tells when the text changes. Its look is a
    /// <see cref="ControlStyle"/>, with a line in <see cref="FocusColor"/> along its bottom while it is edited.
    /// </summary>
    public class TextBox : Control, ISkiaRenderable, IInputElement, IHoverable, IPointerWatcher, IFrameOverlay, IBlinkingCaret, IDesiredSize
    {
        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                float w = 180;
                if (!string.IsNullOrEmpty(Label))
                    using (SKPaint p = ControlPainter.Text(Style.FontName, Style.FontSize, false, Style.TextColor)) w += p.MeasureText(Label) + 12;
                return new ScottPlot.PixelSize((float)Math.Ceiling(w), (float)Math.Ceiling(Style.FontSize + 2 * Style.PaddingY + 6));
            }
        }

        bool IBlinkingCaret.CaretVisible { get { return caretOn; } set { caretOn = value; } }

        private bool caretOn = true;
        private string text = "";
        private int caret, anchor;
        private float scroll;
        private bool selecting;

        // the text before a change of the user, to undo it
        private struct State
        {
            public string Text;
            public int Caret, Anchor;
        }

        private const int MaxUndo = 200;
        private readonly List<State> undo = new List<State>(), redo = new List<State>();
        private int typedTo = -1;   // where the caret was after a letter typed: the next one is undone with it

        /// <summary>A text box labeled <paramref name="label"/> holding <paramref name="text"/>.</summary>
        public TextBox(string label = null, string text = "")
        {
            Label = label;
            this.text = text ?? "";
            caret = anchor = this.text.Length;
        }

        /// <summary>The text before the box (null: none).</summary>
        public string Label { get { return labelValue; } set { SetProperty(ref labelValue, value); } }
        private string labelValue;

        /// <summary>Shown in gray while the box is empty.</summary>
        public string PlaceholderText { get { return placeholder; } set { SetProperty(ref placeholder, value); } }
        private string placeholder;

        /// <summary>The most characters it takes (0: no limit).</summary>
        public int MaxLength { get { return maxLength; } set { SetProperty(ref maxLength, value); } }

        #region Checks of the text

        private System.Text.RegularExpressions.Regex patternRegex;
        private readonly object ownChecks = new object();

        /// <summary>
        /// A regular expression the whole text must match (null: any): "\d{5}-\d{3}" for a postal code. An empty text passes
        /// (<see cref="IsRequired"/> asks for one). Checked when the user leaves the field, then at each letter once it showed an
        /// error; a check that takes too long gives up (and says so). An expression that is no regular expression throws.
        /// </summary>
        public string Pattern
        {
            get { return pattern; }
            set
            {
                string v = string.IsNullOrEmpty(value) ? null : value;
                if (v == pattern) return;
                patternRegex = v == null ? null : MakePattern(v);
                pattern = v;
                RaisePropertyChanged(nameof(Pattern));
                CheckOwn();
            }
        }
        private string pattern;

        /// <summary>The message of a text that does not match <see cref="Pattern"/> (null: "Not in the expected form").</summary>
        public string PatternMessage { get { return patternMessage; } set { if (patternMessage == value) return; patternMessage = value; RaisePropertyChanged(nameof(PatternMessage)); CheckOwn(); } }
        private string patternMessage;

        /// <summary>True: an empty text is an error ("Required"), shown once the user has been in the field and left it.</summary>
        public bool IsRequired { get { return isRequired; } set { if (isRequired == value) return; isRequired = value; RaisePropertyChanged(nameof(IsRequired)); CheckOwn(); } }
        private bool isRequired;

        /// <summary>
        /// The characters the user can type or paste (null: any): each one, and ranges as "0-9" or "a-z" ("0-9.,-": digits, a
        /// point, a comma and a minus, a "-" at either end being itself). Others are left out of what is typed or pasted; the
        /// accents composed with a dead key or a system box are judged once composed. The text set by the program is not filtered.
        /// </summary>
        public string AllowedCharacters { get { return allowedCharacters; } set { if (allowedCharacters == value) return; allowedCharacters = string.IsNullOrEmpty(value) ? null : value; allowed = null; RaisePropertyChanged(nameof(AllowedCharacters)); } }
        private string allowedCharacters;
        private Func<char, bool> allowed;

        /// <summary>The time a check of <see cref="Pattern"/> may take before it gives up.</summary>
        internal static readonly TimeSpan PatternTimeout = TimeSpan.FromMilliseconds(100);

        /// <summary>The regular expression of a pattern, the whole text to match; throws ArgumentException for one that is not valid.</summary>
        internal static System.Text.RegularExpressions.Regex MakePattern(string pattern)
        {
            try { return new System.Text.RegularExpressions.Regex(@"\A(?:" + pattern + @")\z", System.Text.RegularExpressions.RegexOptions.CultureInvariant, PatternTimeout); }
            catch (ArgumentException e) { throw new ArgumentException("Not a regular expression: " + e.Message, nameof(Pattern), e); }
        }

        /// <summary>The message of <paramref name="text"/> against a pattern, or null when it matches (or is empty).</summary>
        internal static string PatternError(System.Text.RegularExpressions.Regex regex, string text, string message)
        {
            if (regex == null || string.IsNullOrEmpty(text)) return null;
            try { return regex.IsMatch(text) ? null : message ?? Localization.Get("Not in the expected form"); }
            catch (System.Text.RegularExpressions.RegexMatchTimeoutException) { return Localization.Get("The pattern took too long to check this text"); }
        }

        /// <summary>A test of what a set of allowed characters ("0-9a-f") lets through.</summary>
        internal static Func<char, bool> AllowedTest(string set)
        {
            if (string.IsNullOrEmpty(set)) return c => true;
            var singles = new HashSet<char>();
            var ranges = new List<KeyValuePair<char, char>>();
            for (int i = 0; i < set.Length; i++)
            {
                if (i + 2 < set.Length && set[i + 1] == '-') { ranges.Add(new KeyValuePair<char, char>(set[i], set[i + 2])); i += 2; }
                else singles.Add(set[i]);
            }
            return c => singles.Contains(c) || ranges.Any(r => c >= r.Key && c <= r.Value);
        }

        /// <summary>What of <paramref name="typed"/> the field lets in (<see cref="AllowedCharacters"/>).</summary>
        internal string Allowed(string typed)
        {
            if (allowedCharacters == null || string.IsNullOrEmpty(typed)) return typed;
            if (allowed == null) allowed = AllowedTest(allowedCharacters);
            var kept = new System.Text.StringBuilder(typed.Length);
            foreach (char c in typed) if (allowed(c)) kept.Append(c);
            return kept.ToString();
        }

        internal override object OwnChecks { get { return pattern != null || isRequired ? ownChecks : null; } }

        internal override bool IsEmptyForValidation { get { return text.Length == 0; } }

        internal override string ErrorFontName { get { return Style.FontName; } }

        internal override float ErrorCornerRadius { get { return Style.CornerRadius; } }

        internal override void CheckOwn()
        {
            if (pattern == null && !isRequired && ValidationOrNull == null) return;
            var errors = new List<object>();
            if (isRequired && text.Trim().Length == 0) errors.Add(Localization.Get("Required"));
            string mismatch = PatternError(patternRegex, text, patternMessage);
            if (mismatch != null) errors.Add(mismatch);
            Validation.Set(ownChecks, errors);
            Validation.OwnChecked(errors.Count > 0);
        }

        #endregion
        private int maxLength;

        /// <summary>The look of the box.</summary>
        public ControlStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private ControlStyle style = ControlStyle.Light();
        /// <inheritdoc/>
        protected internal override float InkOverflow { get { return Math.Max(ControlPainter.ShadowRoom(Style), 3); } }

        /// <summary>The line along the bottom of the box while it is edited, and the caret.</summary>
        public Color FocusColor { get { return focusColor; } set { SetProperty(ref focusColor, value); SetByHand("FocusColor"); } }
        private Color focusColor = new Color(15, 108, 189);

        /// <summary>The selection highlight.</summary>
        public Color SelectionColor { get { return selectionColor; } set { SetProperty(ref selectionColor, value); SetByHand("SelectionColor"); } }
        private Color selectionColor = new Color(15, 108, 189, 60);

        /// <summary>Color of the label.</summary>
        public Color LabelColor { get { return labelColor; } set { SetProperty(ref labelColor, value); SetByHand("LabelColor"); } }
        private Color labelColor = new Color(36, 36, 36);


        /// <summary>True while the mouse is over it.</summary>
        public bool IsPointerOver { get; private set; }

        /// <summary>Raised when the text changes (typing or code).</summary>
        public event EventHandler TextChanged;

        /// <summary>Raised when Enter is pressed in it.</summary>
        public event EventHandler Submitted;

        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        internal override bool TakesAllKeys { get { return true; } }

        internal override PixelRect FocusRing(PixelRect rect) { return default(PixelRect); }   // the box draws its own

        internal override void OnFocusChanged(bool focused)
        {
            // with the keyboard, the whole text is selected, ready to be typed over; a click puts the caret instead
            if (focused && Figure != null && Figure.Input.ShowsFocusRing) Select(0, text.Length);
            else if (!focused) anchor = caret;
        }

        /// <summary>A key, before the field edits with it (also from a native box: ↑, ↓, Enter). Return true when handled.</summary>
        protected virtual bool HandleKey(Key key) { return false; }

        internal bool OnNativeKey(Key key) { return HandleKey(key); }

        /// <summary>Room left of the text, inside the box (for an icon a subclass draws).</summary>
        protected virtual float TextIndentLeft { get { return 0; } }

        /// <summary>Room right of the text, inside the box.</summary>
        protected virtual float TextIndentRight { get { return ShowsErrorIcon ? 22 : 0; } }

        // the icon of an error inside the box (errors in a tip): the text keeps clear of it
        internal bool ShowsErrorIcon { get { return ErrorDisplay == ErrorDisplay.Tip && ValidationOrNull != null && ValidationOrNull.Shown.Count > 0; } }

        /// <summary>False when the control the field is in draws the box (<see cref="InPlaceEditor"/>).</summary>
        internal virtual bool DrawsBox { get { return true; } }

        /// <summary>Draws what a subclass adds to the box (an icon), after the box and before the text.</summary>
        protected virtual void DrawAdornments(SKCanvas canvas, SKRect box, SkiaRenderOptions options) { }

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <summary>The text. Setting it forgets what could be undone.</summary>
        public string Text
        {
            get { return text; }
            set
            {
                string v = value ?? "";
                if (MaxLength > 0 && v.Length > MaxLength) v = v.Substring(0, MaxLength);
                if (v == text) return;
                text = v;
                undo.Clear();
                redo.Clear();
                typedTo = -1;
                caret = Math.Min(caret, text.Length);
                anchor = Math.Min(anchor, text.Length);
                RaiseChanged(TextChanged);
                CheckOwn();
                TellSession();
            }
        }

        // a change by the program while a box of the system edits it: the box shows it
        private void TellSession() { TextEditSession s = Session; if (s != null) s.OnFieldChanged(); }

        /// <summary>
        /// The character shown for each character of the text, for a password ('\0', the default: the text itself), as
        /// Avalonia's. While it is set, the text cannot be copied or cut, a screen reader is not told it, Ctrl with the arrows
        /// goes to the start or the end (it does not show where words end), and the box of the system that edits it hides it too.
        /// </summary>
        public char PasswordChar { get { return passwordChar; } set { SetProperty(ref passwordChar, value); TellSession(); } }
        private char passwordChar;

        /// <summary>True: a password (<see cref="PasswordChar"/>) is shown as it is, for an eye button; it still cannot be copied.</summary>
        public bool RevealPassword { get { return revealPassword; } set { SetProperty(ref revealPassword, value); TellSession(); } }
        private bool revealPassword;

        /// <summary>True for a password field (<see cref="PasswordChar"/> set), shown or not.</summary>
        internal bool IsPassword { get { return PasswordChar != '\0'; } }

        // the character that hides each one of the text now ('\0': none)
        internal char MaskChar { get { return IsPassword && !RevealPassword ? PasswordChar : '\0'; } }

        // the text as drawn and measured: one mask character for each character of the text
        private string Shown { get { char m = MaskChar; return m == '\0' ? text : new string(m, text.Length); } }

        /// <summary>Where the caret is, in characters.</summary>
        public int CaretIndex { get { return caret; } set { caret = anchor = Math.Max(0, Math.Min(text.Length, value)); Invalidate(); } }

        /// <summary>The selected text ("" when none).</summary>
        public string SelectedText { get { return text.Substring(Math.Min(caret, anchor), Math.Abs(caret - anchor)); } }

        /// <summary>Where the selection starts (the caret, when nothing is selected).</summary>
        public int SelectionStart { get { return Math.Min(caret, anchor); } set { int end = SelectionEnd; Select(value, Math.Max(0, end - value)); } }

        /// <summary>Where the selection ends.</summary>
        public int SelectionEnd { get { return Math.Max(caret, anchor); } set { int start = Math.Min(SelectionStart, value); Select(start, value - start); } }

        /// <summary>Selects all the text.</summary>
        public void SelectAll() { Select(0, text.Length); }

        /// <summary>Takes the text out.</summary>
        public void Clear() { Text = ""; }

        /// <summary>Selects characters <paramref name="start"/> to <paramref name="start"/> + <paramref name="length"/>.</summary>
        public void Select(int start, int length)
        {
            anchor = Math.Max(0, Math.Min(text.Length, start));
            caret = Math.Max(0, Math.Min(text.Length, start + length));
            TellSession();
        }

        /// <summary>True if there is something to undo.</summary>
        public bool CanUndo { get { return undo.Count > 0; } }

        /// <summary>True if there is something to redo.</summary>
        public bool CanRedo { get { return redo.Count > 0; } }

        /// <summary>Takes back the last change the user made.</summary>
        public void Undo() { Restore(undo, redo); }

        /// <summary>Makes the last change taken back again.</summary>
        public void Redo() { Restore(redo, undo); }

        private void Restore(List<State> from, List<State> to)
        {
            if (from.Count == 0) return;
            State state = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            to.Add(new State { Text = text, Caret = caret, Anchor = anchor });
            text = state.Text;
            caret = state.Caret;
            anchor = state.Anchor;
            typedTo = -1;
            RaiseChanged(TextChanged);
            CheckOwn();
        }

        /// <summary>The native editing in progress (null: the field edits itself).</summary>
        internal TextEditSession Session { get; set; }

        /// <summary>The other end of the selection.</summary>
        internal int SelectionAnchor { get { return anchor; } }

        /// <summary>Where the text is drawn, in figure pixels.</summary>
        internal PixelRect TextRect
        {
            get { SKRect a = TextArea(Box(LastRect)); return new PixelRect(a.Left, a.Right, a.Bottom, a.Top); }
        }

        internal void RaiseSubmitted()
        {
            bool handled = Submitted != null;
            RaiseChanged(Submitted);
            // in a dialog, Enter on a field that nothing else does with it presses its default button, as it does when no
            // field has the keyboard; a field whose Submitted is handled (a row typed in a list, a search) keeps it
            if (handled) return;
            for (var slot = Placement as ContainerSlot; slot != null; slot = slot.Container.Placement as ContainerSlot)
            {
                var dialog = slot.Container as Dialog;
                if (dialog == null) continue;
                if (dialog.IsOpen && dialog.Buttons.Count > 0) dialog.Close(dialog.Buttons[0]);
                return;
            }
        }

        #region Geometry

        internal override float ErrorLabelRoom { get { return LabelRoom(Label, Style.FontName, Style.FontSize); } }

        private SKRect Box(PixelRect rect)
        {
            float left = rect.Left;
            if (!string.IsNullOrEmpty(Label))
                using (SKPaint paint = ControlPainter.Text(Style.FontName, Style.FontSize, false, LabelColor))
                    left += paint.MeasureText(Label) + 12;
            return new SKRect(left, rect.Top, rect.Right, rect.Bottom);
        }

        private SKRect TextArea(SKRect box) { return new SKRect(box.Left + Style.PaddingX * 0.75f + TextIndentLeft, box.Top, box.Right - Style.PaddingX * 0.75f - TextIndentRight, box.Bottom); }

        private SKPaint Paint() { return ControlPainter.Text(Style.FontName, Style.FontSize, Style.Bold, Style.TextColor); }

        private float XOf(SKPaint paint, int index) { return paint.MeasureText(Shown.Substring(0, Math.Max(0, Math.Min(text.Length, index)))); }

        private int IndexAt(float x)
        {
            SKRect area = TextArea(Box(LastRect));
            float local = x - area.Left + scroll;
            using (SKPaint paint = Paint())
            {
                for (int i = 0, next; i < text.Length; i = next)
                {
                    next = CaretSteps.Next(text, i);
                    if (local < (XOf(paint, i) + XOf(paint, next)) / 2) return i;
                }
            }
            return text.Length;
        }

        /// <summary>Scrolls the text so that the caret is in view.</summary>
        private void KeepCaretVisible()
        {
            SKRect area = TextArea(Box(LastRect));
            using (SKPaint paint = Paint())
            {
                float x = XOf(paint, caret), width = paint.MeasureText(Shown);
                if (x - scroll > area.Width - 2) scroll = x - area.Width + 2;
                if (x - scroll < 0) scroll = x;
                scroll = Math.Max(0, Math.Min(scroll, Math.Max(0, width - area.Width + 2)));
            }
        }

        #endregion

        #region Input

        private void Insert(string s, bool typing = false)
        {
            string typed = s;
            s = Allowed(s);   // typed or pasted: only the characters the field lets in
            int start = Math.Min(caret, anchor), length = Math.Abs(caret - anchor);
            if (s.Length == 0 && (length == 0 || typed.Length > 0)) return;   // all of it left out: the selection stays
            string next = text.Remove(start, length).Insert(start, s);
            if (MaxLength > 0 && next.Length > MaxLength) return;
            if (next == text) { caret = anchor = start + s.Length; return; }
            // letters typed one after another are undone together, word by word
            bool goesOn = typing && length == 0 && caret == typedTo && undo.Count > 0 && s.Length > 0 && !char.IsWhiteSpace(s[0]);
            if (!goesOn) undo.Add(new State { Text = text, Caret = caret, Anchor = anchor });
            if (undo.Count > MaxUndo) undo.RemoveAt(0);
            redo.Clear();
            text = next;
            caret = anchor = start + s.Length;
            typedTo = typing ? caret : -1;
            if (ValidationOrNull != null) ValidationOrNull.Edited();   // typed: its pattern waits until it is left
            RaiseChanged(TextChanged);
            CheckOwn();
        }

        // takes out the selection, or without one the text from the caret to an index; undone, the caret is back alone
        private void Erase(int to)
        {
            bool selected = caret != anchor;
            int at = caret;
            if (!selected) anchor = to;
            if (caret == anchor) return;
            Insert("");
            if (!selected && undo.Count > 0) { State state = undo[undo.Count - 1]; state.Caret = state.Anchor = at; undo[undo.Count - 1] = state; }
        }

        private static bool IsWordChar(char c) { return char.IsLetterOrDigit(c) || c == '_'; }

        private int WordJump(int from, int direction)
        {
            // a password does not show where its words end: the start or the end
            if (IsPassword) return direction < 0 ? 0 : text.Length;
            int i = from;
            if (direction < 0)
            {
                while (i > 0 && !IsWordChar(text[i - 1])) i--;
                while (i > 0 && IsWordChar(text[i - 1])) i--;
            }
            else
            {
                while (i < text.Length && !IsWordChar(text[i])) i++;
                while (i < text.Length && IsWordChar(text[i])) i++;
            }
            return i;
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            if (!IsEnabled) return InputResult.None;
            var mouse = action as IMouseAction;
            var button = mouse as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left)
            {
                if (button.IsPressed)
                {
                    if (!Box(LastRect).Contains(button.Pixel.X, button.Pixel.Y)) { Focus(); return InputResult.Done; }   // the label
                    Focus();
                    caret = IndexAt(button.Pixel.X);
                    if ((input.Keys.Modifiers & Modifiers.Shift) == 0) anchor = caret;
                    selecting = true;
                    return InputResult.Primary;
                }
                selecting = false;
                return InputResult.Done;
            }
            if (selecting)
            {
                if (mouse is MouseMove) { caret = IndexAt(mouse.Pixel.X); KeepCaretVisible(); }
                return InputResult.Primary;
            }
            if (mouse is MouseMove) return InputResult.Consumed;
            if (!IsFocused) return InputResult.None;
            var pressedKey = action as KeyDown;
            if (pressedKey != null && HandleKey(pressedKey.Key)) return InputResult.Done;
            if (Session != null) return InputResult.Consumed;   // the native box edits; nothing typed reaches the figure

            var typed = action as TextInput;
            if (typed != null)
            {
                var clean = new System.Text.StringBuilder();
                foreach (char c in typed.Text) if (!char.IsControl(c)) clean.Append(c);
                if (clean.Length > 0) { Insert(clean.ToString(), true); KeepCaretVisible(); }
                return InputResult.Done;
            }
            var key = action as KeyDown;
            if (key == null) return action is IKeyboardAction ? InputResult.Consumed : InputResult.None;
            bool shift = (input.Keys.Modifiers & Modifiers.Shift) != 0, ctrl = (input.Keys.Modifiers & Modifiers.Control) != 0;
            Key k = key.Key;
            if (k.Equals(Key.Left) || k.Equals(Key.Right))
            {
                int dir = k.Equals(Key.Left) ? -1 : 1;
                if (!shift && caret != anchor) caret = dir < 0 ? Math.Min(caret, anchor) : Math.Max(caret, anchor);
                else caret = ctrl ? WordJump(caret, dir) : dir < 0 ? CaretSteps.Previous(text, caret) : CaretSteps.Next(text, caret);
                if (!shift) anchor = caret;
            }
            else if (k.Equals(Key.Home)) { caret = 0; if (!shift) anchor = caret; }
            else if (k.Equals(Key.End)) { caret = text.Length; if (!shift) anchor = caret; }
            else if (k.Equals(Key.Back))
            {
                Erase(ctrl ? WordJump(caret, -1) : CaretSteps.Previous(text, caret));
            }
            else if (k.Equals(Key.Delete))
            {
                Erase(ctrl ? WordJump(caret, 1) : CaretSteps.Next(text, caret));
            }
            else if (ctrl && k.Equals(Key.Character('A'))) Select(0, text.Length);
            else if (ctrl && k.Equals(Key.Character('Z'))) { if (shift) Redo(); else Undo(); }
            else if (ctrl && k.Equals(Key.Character('Y'))) Redo();
            else if (ctrl && (k.Equals(Key.Character('C')) || k.Equals(Key.Character('X'))))
            {
                if (caret == anchor || IsPassword) return InputResult.Consumed;   // a password is not copied
                input.Clipboard.SetText(SelectedText);
                if (k.Equals(Key.Character('X'))) Insert("");
            }
            else if (ctrl && k.Equals(Key.Character('V')))
                input.Clipboard.GetText(pasted => { Insert(pasted.Replace("\r", "").Replace('\n', ' ')); KeepCaretVisible(); });
            else if (k.Equals(Key.Enter))
            {
                RaiseSubmitted();
                if (Figure == null) return InputResult.Done;   // its dialog closed
            }
            else if (k.Equals(Key.Escape)) Unfocus();
            else return InputResult.Consumed;   // other keys are typing: no shortcut of the figure runs
            KeepCaretVisible();
            return InputResult.Done;
        }

        bool IPointerWatcher.Watch(UserInputProcessor input, IUserAction action)
        {
            // a press elsewhere ends the editing
            var button = action as IMouseButtonAction;
            if (button == null || !button.IsPressed || !IsFocused || KeepsFocusAt(button.Pixel)) return false;
            Unfocus();
            return true;
        }

        // where a press does not end the editing: the field, and what belongs to it (a search box's suggestions)
        internal virtual bool KeepsFocusAt(Pixel pixel) { return LastRect.Contains(pixel); }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { IsPointerOver = true; }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { IsPointerOver = false; }

        #endregion

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            ControlStyle s = Style;
            SKRect box = Box(rect);
            bool focused = IsFocused && !options.Vector;
            if (!string.IsNullOrEmpty(Label))
                using (SKPaint paint = ControlPainter.Text(s.FontName, s.FontSize, false, IsEnabled ? LabelColor : s.DisabledTextColor))
                    ControlPainter.DrawTextMiddle(canvas, Label, rect.Left, box.MidY, paint);

            // the text is typed, not pressed: no hover fill
            if (DrawsBox) ControlPainter.DrawField(canvas, new PixelRect(box.Left, box.Right, box.Bottom, box.Top), s,
                IsEnabled ? ControlState.Normal : ControlState.Disabled, focused ? FocusColor : (Color?)null);

            DrawAdornments(canvas, box, options);
            // with a native box editing it, the text is drawn too: the box covers it, and where a frame painted over the
            // box (with OpenGL) the text is still there; the caret is the box's
            SKRect area = TextArea(box);
            canvas.Save();
            canvas.ClipRect(area);
            using (SKPaint paint = Paint())
            {
                float x0 = area.Left - scroll;
                if (text.Length == 0 && !string.IsNullOrEmpty(PlaceholderText) && !focused)
                {
                    paint.Color = ControlPainter.Sk(s.DisabledTextColor);
                    ControlPainter.DrawTextMiddle(canvas, PlaceholderText, area.Left, area.MidY, paint);
                }
                else
                {
                    if (focused && caret != anchor)
                    {
                        float a = x0 + XOf(paint, Math.Min(caret, anchor)), b = x0 + XOf(paint, Math.Max(caret, anchor));
                        using (SKPaint sel = ControlPainter.Fill(SelectionColor))
                            canvas.DrawRect(new SKRect(a, area.MidY - s.FontSize * 0.75f, b, area.MidY + s.FontSize * 0.75f), sel);
                    }
                    paint.Color = ControlPainter.Sk(IsEnabled ? s.TextColor : s.DisabledTextColor);
                    ControlPainter.DrawTextMiddle(canvas, Shown, x0, area.MidY, paint);
                }
            }
            canvas.Restore();
            if (!options.SkipOverlays) DrawCaret(canvas, rect, options);
        }

        void IFrameOverlay.RenderOverlay(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options) { DrawCaret(canvas, rect, options); }

        /// <summary>The caret, while the field is edited and the blink is on: drawn alone over a kept frame when the control can.</summary>
        private void DrawCaret(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            if (!IsFocused || !caretOn || options.Vector || Session != null) return;
            ControlStyle s = Style;
            SKRect area = TextArea(Box(rect));
            canvas.Save();
            canvas.ClipRect(area);
            using (SKPaint paint = Paint())
            {
                float x = (float)Math.Round(area.Left - scroll + XOf(paint, caret)) + 0.5f;
                using (SKPaint bar = ControlPainter.Stroke(FocusColor, 1.5f))
                    canvas.DrawLine(x, area.MidY - s.FontSize * 0.7f, x, area.MidY + s.FontSize * 0.7f, bar);
            }
            canvas.Restore();
        }
    }
}
