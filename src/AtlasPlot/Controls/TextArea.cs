using System;
using System.Collections.Generic;
using System.Text;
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
    /// A text box of many lines drawn in the figure: it wraps (<see cref="TextWrapping"/>) and scrolls, selects with the
    /// mouse and with Shift, copies, cuts and pastes (Ctrl+C, X, V), undoes and redoes (Ctrl+Z, Ctrl+Y). Enter starts a line;
    /// Tab goes to the next control unless <see cref="AcceptsTab"/>. With <see cref="IsReadOnly"/> it is a log: add to it with
    /// <see cref="AppendLine"/>, and it follows the end while it is scrolled there. Only the lines seen are drawn, so
    /// it may hold many thousands. Lines end in "\n" in <see cref="Text"/>, and a tab is kept as four spaces.
    /// </summary>
    public class TextArea : Control, ISkiaRenderable, IInputElement, IHoverable, IPointerWatcher, IFrameOverlay, IBlinkingCaret, IDesiredSize
    {
        private struct Position
        {
            public int Line, Column;
            public Position(int line, int column) { Line = line; Column = column; }
            public static int Compare(Position a, Position b) { return a.Line != b.Line ? a.Line.CompareTo(b.Line) : a.Column.CompareTo(b.Column); }
        }

        private sealed class Edit
        {
            public Position Start, CaretBefore, AnchorBefore;
            public string Removed, Inserted;
            public bool Typing;
        }

        private const int MaxUndo = 1000;
        private const float BarRoom = 10;

        private readonly List<string> lines = new List<string> { "" };
        private readonly List<int[]> wraps = new List<int[]> { null };   // where each row of a line starts (null: not measured)
        private readonly List<int> firstRow = new List<int> { 0, 0 };    // the first row of each line, and the count of rows
        private int measuredTo;                                           // lines whose first row is known
        private float measuredWidth = -1, measuredSize = -1;
        private string measuredFont;
        private bool measuredWrap;

        private string joined = "";
        private Position caret, anchor;
        private float wantedX = float.NaN;   // the column ↑ and ↓ keep to, in pixels
        private float offset, offsetX;
        private bool selecting, thumbHeld, caretOn = true;
        private float pressY, pressOffset;
        private DateTime lastClick;
        private readonly List<Edit> undo = new List<Edit>(), redo = new List<Edit>();

        /// <summary>A box holding <paramref name="text"/>.</summary>
        public TextArea(string text = "") { SetLines(text); }

        /// <summary>False (the default): the user types in it. True: the text is only read, selected and copied.</summary>
        public bool IsReadOnly { get { return isReadOnly; } set { SetProperty(ref isReadOnly, value); } }
        private bool isReadOnly;

        /// <summary>True (the default): long lines go on in the next row. False: they run to the right, and the box scrolls sideways.</summary>
        public TextWrapping TextWrapping { get { return wrapping; } set { SetProperty(ref wrapping, value); } }
        private TextWrapping wrapping = TextWrapping.Wrap;
        private bool WordWrap { get { return wrapping == TextWrapping.Wrap; } }

        /// <summary>True: Tab types four spaces. False (the default): it goes to the next control.</summary>
        public bool AcceptsTab { get { return acceptsTab; } set { SetProperty(ref acceptsTab, value); } }
        private bool acceptsTab;

        /// <summary>Shown in gray while it is empty.</summary>
        public string PlaceholderText { get { return placeholder; } set { SetProperty(ref placeholder, value); } }
        private string placeholder;

        /// <summary>The most lines kept: adding more with <see cref="AppendLine"/> drops the first ones (0: no limit).</summary>
        public int MaxLineCount { get { return maxLines; } set { SetProperty(ref maxLines, value); } }
        private int maxLines;

        /// <summary>The rows it is high when placed by its desired size (5 by default).</summary>
        public int MinLines { get { return preferredRows; } set { SetProperty(ref preferredRows, value); } }
        private int preferredRows = 5;

        /// <summary>The look of the box.</summary>
        public ControlStyle Style { get { return themedStyle; } set { SetProperty(ref themedStyle, value); SetByHand("Style"); } }
        private ControlStyle themedStyle = ControlStyle.Light();

        /// <summary>The ring around the box while it has the keyboard, and the caret.</summary>
        public Color FocusColor { get { return themedFocusColor; } set { SetProperty(ref themedFocusColor, value); SetByHand("FocusColor"); } }
        private Color themedFocusColor = new Color(37, 99, 235);

        /// <summary>The selection highlight.</summary>
        public Color SelectionColor { get { return themedSelectionColor; } set { SetProperty(ref themedSelectionColor, value); SetByHand("SelectionColor"); } }
        private Color themedSelectionColor = new Color(37, 99, 235, 60);

        /// <summary>True while the mouse is over it.</summary>
        public bool IsPointerOver { get; private set; }

        /// <summary>Raised when the text changes (typing or code).</summary>
        public event EventHandler TextChanged;

        /// <inheritdoc/>
        protected internal override float InkOverflow { get { return Math.Max(ControlPainter.ShadowRoom(Style), 3); } }

        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        internal override bool TakesAllKeys { get { return !IsReadOnly; } }

        internal override bool TakesTab { get { return AcceptsTab && !IsReadOnly; } }

        internal override PixelRect FocusRing(PixelRect rect) { return default(PixelRect); }   // the box draws its own

        bool IBlinkingCaret.CaretVisible { get { return caretOn; } set { caretOn = value; } }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get { return new ScottPlot.PixelSize(260, (float)Math.Ceiling(Math.Max(1, MinLines) * RowHeight + 2 * Pad)); }
        }

        #region Text

        /// <summary>The text, its lines separated by "\n". Setting it forgets what could be undone and goes to its start.</summary>
        public string Text
        {
            get { return joined ?? (joined = string.Join("\n", lines)); }
            set
            {
                string clean = Clean(value);
                if (clean == Text) return;
                SetLines(clean);
                undo.Clear();
                redo.Clear();
                offset = offsetX = 0;
                Changed();
            }
        }

        /// <summary>How many lines it has (1 when empty).</summary>
        public int LineCount { get { return lines.Count; } }

        /// <summary>The selected text ("" when none).</summary>
        public string SelectedText { get { return Between(First, Last); } }

        private Position First { get { return Position.Compare(caret, anchor) <= 0 ? caret : anchor; } }
        private Position Last { get { return Position.Compare(caret, anchor) <= 0 ? anchor : caret; } }
        private bool HasSelection { get { return Position.Compare(caret, anchor) != 0; } }
        private Position End { get { return new Position(lines.Count - 1, lines[lines.Count - 1].Length); } }

        private static string Clean(string s)
        {
            return (s ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Replace("\t", "    ");
        }

        private void SetLines(string text)
        {
            lines.Clear();
            lines.AddRange(Clean(text).Split('\n'));
            wraps.Clear();
            for (int i = 0; i < lines.Count; i++) wraps.Add(null);
            measuredTo = 0;
            joined = null;
            caret = anchor = new Position(0, 0);
        }

        /// <summary>
        /// Adds <paramref name="line"/> at the end (as a new line, unless it is empty) and scrolls to it if the end was in view. Call it on the
        /// thread that shows the figure.
        /// </summary>
        public void AppendLine(string line)
        {
            bool atEnd = AtEnd;
            string[] added = Clean(line).Split('\n');
            bool empty = lines.Count == 1 && lines[0].Length == 0;
            if (empty) { lines.Clear(); wraps.Clear(); measuredTo = 0; }
            foreach (string s in added) { lines.Add(s); wraps.Add(null); }
            int extra = MaxLineCount > 0 ? lines.Count - MaxLineCount : 0;
            if (extra > 0)
            {
                if (!atEnd)
                {
                    Rows();
                    offset = Math.Max(0, offset - firstRow[extra] * RowHeight);   // what is read stays where it is
                }
                lines.RemoveRange(0, extra);
                wraps.RemoveRange(0, extra);
                measuredTo = 0;
                caret = Shift(caret, extra);
                anchor = Shift(anchor, extra);
            }
            undo.Clear();
            redo.Clear();
            joined = null;
            if (atEnd) offset = float.MaxValue;   // clamped when drawn
            Changed();
        }

        private static Position Shift(Position p, int removed)
        {
            return p.Line < removed ? new Position(0, 0) : new Position(p.Line - removed, p.Column);
        }

        /// <summary>Removes all the text.</summary>
        public void Clear() { Text = ""; }

        /// <summary>Scrolls to the last line.</summary>
        public void ScrollToEnd()
        {
            offset = float.MaxValue;
            Invalidate();
        }

        /// <summary>Scrolls so that line <paramref name="line"/> (from 0) is at the top, as Avalonia's ScrollToLine.</summary>
        public void ScrollToLine(int line)
        {
            line = Math.Max(0, Math.Min(lines.Count - 1, line));
            if (Figure != null) Rows();
            offset = (line < firstRow.Count - 1 ? firstRow[line] : line) * RowHeight;
            Invalidate();
        }

        /// <summary>Selects all the text.</summary>
        public void SelectAll()
        {
            anchor = new Position(0, 0);
            caret = End;
            Invalidate();
        }

        /// <summary>True if there is something to undo.</summary>
        public bool CanUndo { get { return undo.Count > 0; } }

        /// <summary>True if there is something to redo.</summary>
        public bool CanRedo { get { return redo.Count > 0; } }

        /// <summary>Takes back the last change the user made.</summary>
        public void Undo()
        {
            if (undo.Count == 0) return;
            Edit e = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            Replace(e.Start, After(e.Start, e.Inserted), e.Removed);
            caret = e.CaretBefore;
            anchor = e.AnchorBefore;
            redo.Add(e);
            KeepCaretVisible();
            Changed();
        }

        /// <summary>Makes the last change taken back again.</summary>
        public void Redo()
        {
            if (redo.Count == 0) return;
            Edit e = redo[redo.Count - 1];
            redo.RemoveAt(redo.Count - 1);
            caret = anchor = Replace(e.Start, After(e.Start, e.Removed), e.Inserted);
            undo.Add(e);
            KeepCaretVisible();
            Changed();
        }

        private void Changed()
        {
            RaiseChanged(TextChanged);
        }

        private string Between(Position a, Position b)
        {
            if (a.Line == b.Line) return lines[a.Line].Substring(a.Column, b.Column - a.Column);
            var text = new StringBuilder(lines[a.Line].Substring(a.Column));
            for (int i = a.Line + 1; i < b.Line; i++) text.Append('\n').Append(lines[i]);
            return text.Append('\n').Append(lines[b.Line].Substring(0, b.Column)).ToString();
        }

        private static Position After(Position start, string text)
        {
            int breaks = 0, last = -1;
            for (int i = 0; i < text.Length; i++) if (text[i] == '\n') { breaks++; last = i; }
            return breaks == 0 ? new Position(start.Line, start.Column + text.Length) : new Position(start.Line + breaks, text.Length - last - 1);
        }

        // puts text in place of what is from a to b; returns where it ends
        private Position Replace(Position a, Position b, string text)
        {
            string[] now = (lines[a.Line].Substring(0, a.Column) + text + lines[b.Line].Substring(b.Column)).Split('\n');
            lines.RemoveRange(a.Line, b.Line - a.Line + 1);
            wraps.RemoveRange(a.Line, b.Line - a.Line + 1);
            lines.InsertRange(a.Line, now);
            wraps.InsertRange(a.Line, new int[now.Length][]);
            measuredTo = Math.Min(measuredTo, a.Line);
            joined = null;
            return After(a, text);
        }

        // a change by the user: the selection gives way to text
        private void Insert(string text, bool typing = false)
        {
            Position a = First, b = Last;
            string removed = Between(a, b);
            if (text.Length == 0 && removed.Length == 0) return;
            Edit last = undo.Count > 0 ? undo[undo.Count - 1] : null;
            // letters typed one after another are undone together, word by word
            if (typing && last != null && last.Typing && removed.Length == 0 && !char.IsWhiteSpace(text[0])
                && Position.Compare(After(last.Start, last.Inserted), a) == 0) last.Inserted += text;
            else undo.Add(new Edit { Start = a, Removed = removed, Inserted = text, CaretBefore = caret, AnchorBefore = anchor, Typing = typing });
            if (undo.Count > MaxUndo) undo.RemoveAt(0);
            redo.Clear();
            caret = anchor = Replace(a, b, text);
            wantedX = float.NaN;
            KeepCaretVisible();
            Changed();
        }

        #endregion

        #region Geometry

        private float RowHeight { get { return (float)Math.Ceiling(Style.FontSize * 1.45f); } }

        private float Pad { get { return Style.PaddingY + 1; } }

        private SKRect Area(PixelRect r)
        {
            float x = Style.PaddingX * 0.75f;
            return new SKRect(r.Left + x, r.Top + Pad, Math.Max(r.Left + x + 1, r.Right - x - BarRoom), Math.Max(r.Top + Pad + 1, r.Bottom - Pad));
        }

        private SKPaint Paint() { return ControlPainter.Text(Style.FontName, Style.FontSize, Style.Bold, Style.TextColor); }

        /// <summary>Measures the lines that changed (all, when the width or the font did); returns the count of rows.</summary>
        private int Rows()
        {
            float width = Area(LastRect).Width;
            if (width != measuredWidth || Style.FontSize != measuredSize || Style.FontName != measuredFont || WordWrap != measuredWrap)
            {
                for (int i = 0; i < wraps.Count; i++) wraps[i] = null;
                measuredTo = 0;
                measuredWidth = width;
                measuredSize = Style.FontSize;
                measuredFont = Style.FontName;
                measuredWrap = WordWrap;
            }
            if (measuredTo < lines.Count || firstRow.Count != lines.Count + 1)
            {
                if (firstRow.Count > measuredTo + 1) firstRow.RemoveRange(measuredTo + 1, firstRow.Count - measuredTo - 1);
                using (SKPaint paint = Paint())
                    for (int i = measuredTo; i < lines.Count; i++)
                    {
                        if (wraps[i] == null) wraps[i] = Wrap(lines[i], paint, width);
                        firstRow.Add(firstRow[i] + wraps[i].Length);
                    }
                measuredTo = lines.Count;
            }
            return firstRow[lines.Count];
        }

        private static readonly int[] OneRow = { 0 };

        private int[] Wrap(string line, SKPaint paint, float width)
        {
            if (!WordWrap || line.Length == 0 || paint.MeasureText(line) <= width) return OneRow;
            var starts = new List<int> { 0 };
            int start = 0;
            while (start < line.Length)
            {
                string rest = line.Substring(start);
                if (paint.MeasureText(rest) <= width) break;
                int fits = Math.Max(1, Fitting(rest, paint, width));
                // after the last space that fits; in the middle of a word only when it is longer than a row
                int space = fits < rest.Length ? rest.LastIndexOf(' ', fits) : -1;
                int next = space > 0 ? space + 1 : fits;
                if (next < rest.Length && char.IsLowSurrogate(rest[next])) next = Math.Max(1, next - 1);
                if (next >= rest.Length) break;
                start += next;
                starts.Add(start);
            }
            return starts.ToArray();
        }

        // how many characters fit in width
        private static int Fitting(string text, SKPaint paint, float width)
        {
            int low = 0, high = text.Length;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (paint.MeasureText(text.Substring(0, middle)) <= width) low = middle; else high = middle - 1;
            }
            return low;
        }

        private int LineOfRow(int row)
        {
            int low = 0, high = lines.Count - 1;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (firstRow[middle] <= row) low = middle; else high = middle - 1;
            }
            return low;
        }

        // the part of its line a row shows: from start to end
        private void RowSpan(int row, out int line, out int start, out int end)
        {
            line = LineOfRow(row);
            int[] w = wraps[line];
            int k = Math.Max(0, Math.Min(w.Length - 1, row - firstRow[line]));
            start = w[k];
            end = k + 1 < w.Length ? w[k + 1] : lines[line].Length;
        }

        private int RowOf(Position p)
        {
            int[] w = wraps[p.Line];
            int k = w.Length - 1;
            while (k > 0 && w[k] > p.Column) k--;
            return firstRow[p.Line] + k;
        }

        private float XOf(SKPaint paint, Position p)
        {
            int start = wraps[p.Line][RowOf(p) - firstRow[p.Line]];
            return paint.MeasureText(lines[p.Line].Substring(start, p.Column - start));
        }

        // the place in a row nearest to x (from the left of the text)
        private Position InRow(SKPaint paint, int row, float x)
        {
            int line, start, end;
            RowSpan(row, out line, out start, out end);
            bool wrapped = end < lines[line].Length;
            string text = lines[line].Substring(start, end - start);
            int at = Fitting(text, paint, Math.Max(0, x));
            if (at < text.Length)
            {
                float a = paint.MeasureText(text.Substring(0, at)), b = paint.MeasureText(text.Substring(0, at + 1));
                if (x > (a + b) / 2) at++;
            }
            if (wrapped && at >= text.Length) at = Math.Max(0, text.Length - 1);   // the end of a wrapped row belongs to the next one
            if (at > 0 && at < text.Length && char.IsLowSurrogate(text[at])) at--;
            return new Position(line, start + at);
        }

        private Position PositionAt(Pixel p)
        {
            int rows = Rows();
            SKRect area = Area(LastRect);
            int row = Math.Max(0, Math.Min(rows - 1, (int)Math.Floor((p.Y - area.Top + offset) / RowHeight)));
            using (SKPaint paint = Paint()) return InRow(paint, row, p.X - area.Left + offsetX);
        }

        private float MaxOffset { get { return Math.Max(0, Rows() * RowHeight - Area(LastRect).Height); } }

        // before it is first laid out there is no height to compare with: a log filled then starts at its end
        private bool AtEnd { get { return LastRect.Height < 1 ? IsReadOnly || offset > 0 : offset >= MaxOffset - RowHeight / 2; } }

        private void Clamp()
        {
            offset = Math.Max(0, Math.Min(MaxOffset, offset));
            if (WordWrap) offsetX = 0;
        }

        private void KeepCaretVisible()
        {
            if (Figure == null) return;
            Rows();
            SKRect area = Area(LastRect);
            float y = RowOf(caret) * RowHeight;
            if (y < offset) offset = y;
            if (y + RowHeight > offset + area.Height) offset = y + RowHeight - area.Height;
            if (!WordWrap)
                using (SKPaint paint = Paint())
                {
                    float x = XOf(paint, caret);
                    if (x < offsetX) offsetX = Math.Max(0, x - area.Width / 4);
                    if (x > offsetX + area.Width - 2) offsetX = x - area.Width + 2;
                }
            Clamp();
        }

        private SKRect Thumb(PixelRect rect)
        {
            SKRect area = Area(rect);
            float total = Rows() * RowHeight;
            if (total <= area.Height) return SKRect.Empty;
            float h = Math.Max(24, area.Height * area.Height / total);
            float top = area.Top + (area.Height - h) * offset / (total - area.Height);
            return new SKRect(rect.Right - 8, top, rect.Right - 3, top + h);
        }

        #endregion

        #region Input

        private static bool IsWordChar(char c) { return char.IsLetterOrDigit(c) || c == '_'; }

        private Position Step(Position p, int direction, bool word)
        {
            string line = lines[p.Line];
            if (direction < 0 && p.Column == 0) return p.Line == 0 ? p : new Position(p.Line - 1, lines[p.Line - 1].Length);
            if (direction > 0 && p.Column == line.Length) return p.Line == lines.Count - 1 ? p : new Position(p.Line + 1, 0);
            int i = p.Column;
            if (!word)
            {
                i += direction;
                if (i > 0 && i < line.Length && char.IsLowSurrogate(line[i])) i += direction;
            }
            else if (direction < 0)
            {
                while (i > 0 && !IsWordChar(line[i - 1])) i--;
                while (i > 0 && IsWordChar(line[i - 1])) i--;
            }
            else
            {
                while (i < line.Length && IsWordChar(line[i])) i++;
                while (i < line.Length && !IsWordChar(line[i])) i++;
            }
            return new Position(p.Line, i);
        }

        private void MoveRows(int by)
        {
            int rows = Rows(), row = RowOf(caret) + by;
            using (SKPaint paint = Paint())
            {
                if (float.IsNaN(wantedX)) wantedX = XOf(paint, caret);
                caret = row < 0 ? new Position(0, 0) : row >= rows ? End : InRow(paint, row, wantedX);
            }
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            if (!IsEnabled) return InputResult.None;
            var mouse = action as IMouseAction;
            if (mouse != null) return OnMouse(input, mouse);
            if (!IsFocused) return InputResult.None;
            var typed = action as TextInput;
            if (typed != null)
            {
                if (IsReadOnly) return InputResult.None;
                var clean = new StringBuilder();
                foreach (char c in typed.Text) if (!char.IsControl(c)) clean.Append(c);
                if (clean.Length > 0) Insert(clean.ToString(), true);
                return InputResult.Done;
            }
            var key = action as KeyDown;
            if (key != null && OnKey(input, key.Key)) return InputResult.Done;
            // while it is edited no key is a shortcut of the figure; a log leaves them alone
            return IsReadOnly ? InputResult.None : InputResult.Consumed;
        }

        private InputResult OnMouse(UserInputProcessor input, IMouseAction mouse)
        {
            Pixel p = mouse.Pixel;
            if (mouse is MouseWheelUp || mouse is MouseWheelDown)
            {
                float before = offset;
                offset += (mouse is MouseWheelUp ? -3 : 3) * RowHeight;
                Clamp();
                if (offset == before) return MaxOffset > 0 ? InputResult.Consumed : InputResult.None;   // nothing to scroll: the panel it is in may
                Invalidate();
                return InputResult.Consumed;
            }
            var button = mouse as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left)
            {
                if (!button.IsPressed)
                {
                    if (!selecting && !thumbHeld) return InputResult.None;
                    selecting = thumbHeld = false;
                    return InputResult.Done;
                }
                Focus();
                SKRect thumb = Thumb(LastRect);
                if (!thumb.IsEmpty && p.X >= thumb.Left - 3)
                {
                    thumbHeld = true;
                    pressY = p.Y;
                    pressOffset = offset;
                    return InputResult.Primary;
                }
                bool twice = (mouse.DateTime - lastClick).TotalMilliseconds < input.DoubleClickMilliseconds;
                lastClick = mouse.DateTime;
                Position at = PositionAt(p);
                wantedX = float.NaN;
                if (twice && Position.Compare(at, caret) == 0)
                {
                    // the word under the mouse
                    string line = lines[at.Line];
                    int a = at.Column, b = at.Column;
                    while (a > 0 && IsWordChar(line[a - 1])) a--;
                    while (b < line.Length && IsWordChar(line[b])) b++;
                    anchor = new Position(at.Line, a);
                    caret = new Position(at.Line, b);
                    return InputResult.Done;
                }
                caret = at;
                if ((input.Keys.Modifiers & Modifiers.Shift) == 0) anchor = caret;
                selecting = true;
                return InputResult.Primary;
            }
            if (thumbHeld)
            {
                SKRect area = Area(LastRect), thumb = Thumb(LastRect);
                offset = pressOffset + (p.Y - pressY) * MaxOffset / Math.Max(1, area.Height - thumb.Height);
                Clamp();
                return InputResult.Primary;
            }
            if (selecting)
            {
                if (mouse is MouseMove) { caret = PositionAt(p); KeepCaretVisible(); }
                return InputResult.Primary;
            }
            return mouse is MouseMove ? InputResult.Consumed : InputResult.None;
        }

        private bool OnKey(UserInputProcessor input, Key key)
        {
            bool shift = (input.Keys.Modifiers & Modifiers.Shift) != 0, ctrl = (input.Keys.Modifiers & Modifiers.Control) != 0;
            bool edits = !IsReadOnly;
            if (ctrl)
            {
                if (key.Equals(Key.Character('A'))) { SelectAll(); return true; }
                if (key.Equals(Key.Character('C'))) { if (HasSelection) input.Clipboard.SetText(SelectedText); return true; }
                if (edits && key.Equals(Key.Character('X')))
                {
                    if (HasSelection) { input.Clipboard.SetText(SelectedText); Insert(""); }
                    return true;
                }
                if (edits && key.Equals(Key.Character('V'))) { input.Clipboard.GetText(pasted => Insert(Clean(pasted))); return true; }
                if (edits && key.Equals(Key.Character('Z'))) { if (shift) Redo(); else Undo(); return true; }
                if (edits && key.Equals(Key.Character('Y'))) { Redo(); return true; }
            }
            Rows();
            bool vertical = true;
            int page = Math.Max(1, (int)(Area(LastRect).Height / RowHeight) - 1);
            string name = key.Name;
            if (key.Equals(Key.Up)) MoveRows(-1);
            else if (key.Equals(Key.Down)) MoveRows(1);
            else if (name == "PageUp" || name == "Prior") MoveRows(-page);
            else if (name == "PageDown" || name == "Next") MoveRows(page);
            else
            {
                vertical = false;
                if (key.Equals(Key.Left) || key.Equals(Key.Right))
                {
                    int direction = key.Equals(Key.Left) ? -1 : 1;
                    if (!shift && HasSelection && !ctrl) caret = direction < 0 ? First : Last;
                    else caret = Step(caret, direction, ctrl);
                }
                else if (key.Equals(Key.Home) || key.Equals(Key.End))
                {
                    bool home = key.Equals(Key.Home);
                    if (ctrl) caret = home ? new Position(0, 0) : End;
                    else
                    {
                        int line, start, end;
                        RowSpan(RowOf(caret), out line, out start, out end);
                        caret = new Position(line, home ? start : end < lines[line].Length ? Math.Max(start, end - 1) : end);
                    }
                }
                else if (!edits) return false;
                else if (key.Equals(Key.Back) || key.Equals(Key.Delete))
                {
                    if (!HasSelection) caret = Step(caret, key.Equals(Key.Back) ? -1 : 1, ctrl);
                    Insert("");
                    return true;
                }
                else if (key.Equals(Key.Enter)) { Insert("\n"); return true; }
                else if (name == "Tab" && AcceptsTab && !shift && !ctrl) { Insert("    "); return true; }
                else if (key.Equals(Key.Escape)) { Unfocus(); return true; }
                else return false;
            }
            if (!vertical) wantedX = float.NaN;
            if (!shift) anchor = caret;
            KeepCaretVisible();
            return true;
        }

        bool IPointerWatcher.Watch(UserInputProcessor input, IUserAction action)
        {
            // a press elsewhere ends the editing
            var button = action as IMouseButtonAction;
            if (button == null || !button.IsPressed || !IsFocused || LastRect.Contains(button.Pixel)) return false;
            Unfocus();
            return true;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { IsPointerOver = true; }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { IsPointerOver = false; }

        #endregion

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            Clamp();
            ControlStyle s = Style;
            bool focused = IsFocused && !options.Vector;
            ControlStyle look = s;
            if (focused)
            {
                look = s.Clone();
                look.BorderColor = look.HoverBorderColor = FocusColor;
                look.BorderWidth = Math.Max(1.5f, s.BorderWidth);
            }
            // the text is read, not pressed: no hover fill
            ControlPainter.Draw(canvas, rect, look, IsEnabled ? ControlState.Normal : ControlState.Disabled, null);
            if (focused)
                using (SKPaint ring = ControlPainter.Stroke(FocusColor.WithAlpha(50), 3))
                {
                    var r = new SKRect(rect.Left - 1.5f, rect.Top - 1.5f, rect.Right + 1.5f, rect.Bottom + 1.5f);
                    canvas.DrawRoundRect(r, s.CornerRadius + 1.5f, s.CornerRadius + 1.5f, ring);
                }

            SKRect area = Area(rect);
            float height = RowHeight;
            canvas.Save();
            canvas.ClipRect(new SKRect(area.Left - 1, area.Top, area.Right + 1, area.Bottom));
            using (SKPaint paint = Paint())
            using (SKPaint selection = ControlPainter.Fill(SelectionColor))
            {
                if (lines.Count == 1 && lines[0].Length == 0)
                {
                    paint.Color = ControlPainter.Sk(s.DisabledTextColor);
                    if (!string.IsNullOrEmpty(PlaceholderText)) ControlPainter.DrawTextMiddle(canvas, PlaceholderText, area.Left, area.Top + height / 2, paint);
                }
                else
                {
                    paint.Color = ControlPainter.Sk(IsEnabled ? s.TextColor : s.DisabledTextColor);
                    int rows = Rows();
                    int from = Math.Max(0, (int)Math.Floor(offset / height)), to = Math.Min(rows - 1, (int)Math.Floor((offset + area.Height) / height));
                    Position a = First, b = Last;
                    bool selected = HasSelection && !options.Vector;
                    for (int row = from; row <= to; row++)
                    {
                        int line, start, end;
                        RowSpan(row, out line, out start, out end);
                        float top = area.Top - offset + row * height, x = area.Left - offsetX;
                        string text = lines[line].Substring(start, end - start);
                        if (selected && line >= a.Line && line <= b.Line)
                        {
                            int c0 = line == a.Line ? Math.Max(start, a.Column) : start, c1 = line == b.Line ? Math.Min(end, b.Column) : end;
                            bool goesOn = line < b.Line && end == lines[line].Length;   // the end of the line is selected too
                            if (c1 > c0 || (goesOn && c1 == c0))
                            {
                                float x0 = x + paint.MeasureText(text.Substring(0, c0 - start)), x1 = x + paint.MeasureText(text.Substring(0, c1 - start));
                                canvas.DrawRect(new SKRect(x0, top, x1 + (goesOn ? 5 : 0), top + height), selection);
                            }
                        }
                        if (text.Length > 0) ControlPainter.DrawTextMiddle(canvas, text, x, top + height / 2, paint);
                    }
                }
            }
            canvas.Restore();
            SKRect thumb = Thumb(rect);
            if (!thumb.IsEmpty)
                using (SKPaint bar = ControlPainter.Fill(s.TextColor.WithAlpha(thumbHeld ? 130 : 70)))
                    canvas.DrawRoundRect(thumb, 2.5f, 2.5f, bar);
            if (!options.SkipOverlays) DrawCaret(canvas, rect, options);
        }

        void IFrameOverlay.RenderOverlay(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options) { DrawCaret(canvas, rect, options); }

        private void DrawCaret(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            if (!IsFocused || IsReadOnly || !caretOn || options.Vector) return;
            Rows();
            SKRect area = Area(rect);
            float height = RowHeight, top = area.Top - offset + RowOf(caret) * height;
            canvas.Save();
            canvas.ClipRect(new SKRect(area.Left - 1, area.Top, area.Right + 2, area.Bottom));
            using (SKPaint paint = Paint())
            using (SKPaint bar = ControlPainter.Stroke(FocusColor, 1.5f))
            {
                float x = (float)Math.Round(area.Left - offsetX + XOf(paint, caret)) + 0.5f;
                canvas.DrawLine(x, top + 2, x, top + height - 2, bar);
            }
            canvas.Restore();
        }
    }
}
