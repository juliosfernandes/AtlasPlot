using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Controls;
using AtlasPlot.Controls.Documents;
using AtlasPlot.Designer.Code;

namespace AtlasPlot.Designer.Ui
{
    /// <summary>
    /// A dialog that edits the formatted text of a TextBlock piece by piece: the pieces in a list (add, remove, up, down), the
    /// one selected edited below (its text, bold, italic, underlined, a color, a link or a line break), and the text as it
    /// will look beside them, live.
    /// </summary>
    public sealed class InlineEditor
    {
        private readonly List<InlinePiece> pieces;
        private readonly ListBox list = new ListBox { MinHeight = 200 };
        private readonly TextBox text = new TextBox("Text", "");
        private readonly CheckBox bold = new CheckBox("Bold"), italic = new CheckBox("Italic"), underline = new CheckBox("Underlined");
        private readonly CheckBox colored = new CheckBox("Color");
        private readonly ColorPicker color = new ColorPicker { Color = new ScottPlot.Color(196, 43, 28) };
        private readonly CheckBox linked = new CheckBox("Link");
        private readonly TextBox address = new TextBox("Address", "") { PlaceholderText = "https://example.org" };
        private readonly TextBlock result = new TextBlock { TextWrapping = TextWrapping.Wrap, MinHeight = 120, VerticalAlignment = VerticalAlignment.Top };
        private readonly TextBlock note = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = new ScottPlot.Color(196, 43, 28) };
        private bool updating;

        private InlineEditor(IEnumerable<InlinePiece> now, bool beyond)
        {
            pieces = now.Select(p => p.Clone()).ToList();
            note.Text = beyond ? "This text has formatting the editor does not show (a size, a background, a font…): it is written again without it." : null;
            note.IsVisible = beyond;
        }

        /// <summary>The dialog shown.</summary>
        public Dialog Dialog { get; private set; }

        /// <summary>The pieces as they are now.</summary>
        public List<InlinePiece> Pieces { get { return pieces.Select(p => p.Clone()).ToList(); } }

        /// <summary>Selects the piece at <paramref name="index"/> (THROWAWAY, for the pictures).</summary>
        internal void SelectAt(int index) { if (index < pieces.Count) list.SelectedIndex = index; }

        /// <summary>The text as it will look (for a test).</summary>
        internal TextBlock Result { get { return result; } }

        /// <summary>
        /// Shows the editor of <paramref name="now"/>; <paramref name="done"/> gets the pieces when it is closed with OK.
        /// <paramref name="beyond"/>: the text has formatting the editor does not edit, which it says.
        /// </summary>
        public static InlineEditor Show(Figure figure, IEnumerable<InlinePiece> now, bool beyond, Action<List<InlinePiece>> done)
        {
            var editor = new InlineEditor(now ?? new InlinePiece[0], beyond);
            editor.Build(done);
            editor.Dialog.Show(figure);
            return editor;
        }

        /// <summary>The editor of <paramref name="now"/> made but not shown (for a test).</summary>
        internal static InlineEditor Make(IEnumerable<InlinePiece> now)
        {
            var editor = new InlineEditor(now, false);
            editor.Build(p => { });
            return editor;
        }

        private void Build(Action<List<InlinePiece>> done)
        {
            var add = new Button("Add") { ToolTip = "A piece after the one selected" };
            var lineBreak = new Button("Line break") { ToolTip = "The text goes on in the next line" };
            var remove = new Button("Remove");
            var up = new Button("Up");
            var down = new Button("Down");
            add.Click += (s, e) => Insert(new InlinePiece { Text = "text" });
            lineBreak.Click += (s, e) => Insert(new InlinePiece { IsBreak = true });
            remove.Click += (s, e) => Remove();
            up.Click += (s, e) => Shift(-1);
            down.Click += (s, e) => Shift(1);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            buttons.Children.AddRange(new FigureElement[] { add, lineBreak, remove, up, down });

            var styles = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
            styles.Children.AddRange(new FigureElement[] { bold, italic, underline });
            var colorRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            colorRow.Children.AddRange(new FigureElement[] { colored, color });
            var linkRow = new DockPanel();
            DockPanel.SetDock(linked, Dock.Left);
            linkRow.Children.AddRange(new FigureElement[] { linked, address });

            var editing = new StackPanel { Spacing = 8 };
            editing.Children.AddRange(new FigureElement[] { buttons, list, text, styles, colorRow, linkRow });
            var preview = new StackPanel { Spacing = 6 };
            preview.Children.Add(new TextBlock("As it will look") { FontWeight = FontWeight.Bold });
            preview.Children.Add(Fluent.CardOf(result, new Thickness(0)));   // the colors of the designer, as the text
            preview.Children.Add(note);

            var both = new Grid();
            both.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            both.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(16)));
            both.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            Grid.SetColumn(editing, 0);
            Grid.SetColumn(preview, 2);
            both.Children.Add(editing);
            both.Children.Add(preview);

            list.SelectionChanged += (s, e) => ShowSelected();
            text.TextChanged += (s, e) => Edit(p => p.Text = text.Text ?? "");
            bold.IsCheckedChanged += (s, e) => Edit(p => p.Bold = bold.IsChecked == true);
            italic.IsCheckedChanged += (s, e) => Edit(p => p.Italic = italic.IsChecked == true);
            underline.IsCheckedChanged += (s, e) => Edit(p => p.Underline = underline.IsChecked == true);
            colored.IsCheckedChanged += (s, e) => Edit(p => p.Color = colored.IsChecked == true ? Bytes(color.Color) : null);
            color.ColorChanged += (s, e) => { if (colored.IsChecked == true) Edit(p => p.Color = Bytes(color.Color)); };
            linked.IsCheckedChanged += (s, e) => Edit(p => p.Link = linked.IsChecked == true ? (address.Text ?? "") : null);
            address.TextChanged += (s, e) => { if (linked.IsChecked == true) Edit(p => p.Link = address.Text ?? ""); };

            Dialog = new Dialog("Formatted text", "The pieces of the text, each with its look; a link opens an http, https or mailto address.", "OK", "Cancel") { PreferredWidth = 760, Content = both };
            Dialog.Closed += (s, e) => { if (Dialog.Result == "OK") done(Pieces); };
            Fill(0);
        }

        private static byte[] Bytes(ScottPlot.Color c) { return new[] { c.R, c.G, c.B, c.A }; }

        private InlinePiece Selected { get { int i = list.SelectedIndex; return i >= 0 && i < pieces.Count ? pieces[i] : null; } }

        private static string Shown(InlinePiece p)
        {
            if (p.IsBreak) return "(line break)";
            var marks = new List<string>();
            if (p.Bold) marks.Add("bold");
            if (p.Italic) marks.Add("italic");
            if (p.Underline) marks.Add("underlined");
            if (p.Color != null) marks.Add("color");
            if (p.Link != null) marks.Add("link");
            return "\"" + p.Text + "\"" + (marks.Count > 0 ? "  " + string.Join(", ", marks) : "");
        }

        // the list and the preview as the pieces are, the piece at index selected
        private void Fill(int index)
        {
            updating = true;
            try
            {
                list.Items.Clear();
                foreach (InlinePiece p in pieces) list.Items.Add(new ListBoxItem(Shown(p)));
                if (pieces.Count > 0) list.SelectedIndex = Math.Max(0, Math.Min(pieces.Count - 1, index));
            }
            finally { updating = false; }
            ShowSelected();
            ShowResult();
        }

        private void ShowSelected()
        {
            if (updating) return;
            InlinePiece p = Selected;
            updating = true;
            try
            {
                bool piece = p != null && !p.IsBreak;
                foreach (Control c in new Control[] { text, bold, italic, underline, colored, color, linked, address }) c.IsEnabled = piece;
                text.Text = piece ? p.Text : "";
                bold.IsChecked = piece && p.Bold;
                italic.IsChecked = piece && p.Italic;
                underline.IsChecked = piece && p.Underline;
                colored.IsChecked = piece && p.Color != null;
                if (piece && p.Color != null) color.Color = new ScottPlot.Color(p.Color[0], p.Color[1], p.Color[2], p.Color[3]);
                linked.IsChecked = piece && p.Link != null;
                address.Text = piece && p.Link != null ? p.Link : "";
                string wrong = piece && p.Link != null ? InlineCode.Wrong(p.Link) : null;
                DataValidationErrors.ClearErrors(address);
                if (wrong != null && p.Link.Length > 0) DataValidationErrors.SetError(address, new Exception(wrong));
            }
            finally { updating = false; }
        }

        private void Edit(Action<InlinePiece> change)
        {
            InlinePiece p = Selected;
            if (updating || p == null || p.IsBreak) return;
            change(p);
            int at = list.SelectedIndex;
            if (at >= 0 && at < list.Items.Count) { list.Items[at].Text = Shown(p); list.Invalidate(); }
            string wrong = p.Link != null && p.Link.Length > 0 ? InlineCode.Wrong(p.Link) : null;
            DataValidationErrors.ClearErrors(address);
            if (wrong != null) DataValidationErrors.SetError(address, new Exception(wrong));
            ShowResult();
        }

        private void Insert(InlinePiece p)
        {
            int at = list.SelectedIndex < 0 ? pieces.Count : list.SelectedIndex + 1;
            pieces.Insert(at, p);
            Fill(at);
        }

        private void Remove()
        {
            int at = list.SelectedIndex;
            if (at < 0 || at >= pieces.Count) return;
            pieces.RemoveAt(at);
            Fill(at);
        }

        private void Shift(int by)
        {
            int at = list.SelectedIndex, to = at + by;
            if (at < 0 || to < 0 || to >= pieces.Count) return;
            InlinePiece p = pieces[at];
            pieces.RemoveAt(at);
            pieces.Insert(to, p);
            Fill(to);
        }

        // the text as it will look: the pieces made into inlines, as the code written makes them
        private void ShowResult()
        {
            var made = new InlineCollection();
            Hyperlink open = null;
            foreach (InlinePiece p in pieces)
            {
                if (p.IsBreak) { made.Add(new LineBreak()); open = null; continue; }
                var run = new Run(p.Text);
                if (p.Bold) run.FontWeight = FontWeight.Bold;
                if (p.Italic) run.FontStyle = FontStyle.Italic;
                if (p.Underline && p.Link == null) run.TextDecorations = TextDecorations.Underline;
                if (p.Color != null) run.Foreground = new ScottPlot.Color(p.Color[0], p.Color[1], p.Color[2], p.Color[3]);
                if (p.Link == null) { made.Add(run); open = null; continue; }
                Uri uri;
                if (open == null || p.Link.Length == 0 || (open.NavigateUri == null ? "" : open.NavigateUri.OriginalString) != p.Link)
                {
                    open = new Hyperlink { NavigateUri = Uri.TryCreate(p.Link, UriKind.RelativeOrAbsolute, out uri) && p.Link.Length > 0 ? uri : null };
                    made.Add(open);
                }
                open.Inlines.Add(run);
            }
            result.Inlines = made;
        }
    }
}
