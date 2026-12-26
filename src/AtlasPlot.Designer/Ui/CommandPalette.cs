using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Controls;

namespace AtlasPlot.Designer.Ui
{
    /// <summary>A command of the <see cref="CommandPalette"/>: where it is from, its name, its shortcut, what it does.</summary>
    public sealed class PaletteCommand
    {
        /// <summary>Where it is from: the tab of the ribbon, "Selection", "View"...</summary>
        public string Category { get; set; }

        /// <summary>Its name.</summary>
        public string Name { get; set; }

        /// <summary>Its keys, shown at the right (null: none).</summary>
        public string Shortcut { get; set; }

        /// <summary>What it does.</summary>
        public Action Run { get; set; }

        /// <summary>"Category: Name", as the list shows it and the search reads it.</summary>
        public string Title { get { return string.IsNullOrEmpty(Category) ? Name : Category + ": " + Name; } }
    }

    /// <summary>
    /// The palette of commands, as an editor of code has it (Ctrl+Shift+P): a box at the top of the window, the commands
    /// found as letters are typed (in order, not together: "alv" finds "Align: Left of the View"), those used last first,
    /// their shortcuts at the right; Up and Down choose, Enter runs, Escape closes.
    /// </summary>
    public sealed class CommandPalette
    {
        private static readonly List<string> recent = new List<string>();   // the titles run last, the last first
        private readonly List<PaletteCommand> all;
        private readonly TextBox box = new TextBox { PlaceholderText = "Type the name of a command" };
        private readonly ListBox list = new ListBox { HeadersVisibility = DataGridHeadersVisibility.None, Height = 360 };
        private List<PaletteCommand> shown = new List<PaletteCommand>();

        private CommandPalette(IEnumerable<PaletteCommand> commands)
        {
            all = commands.Where(c => c != null && c.Run != null && !string.IsNullOrEmpty(c.Name)).ToList();
            list.Columns.Add(new DataGridColumn("Command", 0));
            list.Columns.Add(new DataGridColumn("Keys", 120, alignRight: true));
            list.ShowsColumnMenu = false;
            list.CanUserSortColumns = false;
            list.CanUserReorderColumns = false;
            list.CanUserResizeColumns = false;
            Dialog = new Dialog("", null) { PreferredWidth = 620, BackdropColor = new ScottPlot.Color(0, 0, 0, 0) };
            Dialog.Buttons.Clear();   // a box, no button: Enter runs, Escape closes
            Dialog.Placement = new AtlasPlot.AnchorPlacement(AtlasPlot.AnchorEdges.Top, 620, float.NaN) { MarginTop = 8 };
            var panel = new StackPanel { Spacing = 6 };
            panel.Children.Add(box);
            panel.Children.Add(list);
            Dialog.Content = panel;
            box.TextChanged += (s, e) => Filter();
            box.Submitted += (s, e) => RunSelected();
            list.ItemActivated += (s, e) => RunSelected();
            Filter();
        }

        /// <summary>The window of the palette.</summary>
        public Dialog Dialog { get; private set; }

        /// <summary>True while it shows.</summary>
        public bool IsOpen { get { return Dialog.IsOpen; } }

        /// <summary>What is typed in its box (set it to search, as typing does).</summary>
        public string Text { get { return box.Text ?? ""; } set { box.Text = value ?? ""; Filter(); } }

        /// <summary>The commands found, in the order shown.</summary>
        public IReadOnlyList<PaletteCommand> Found { get { return shown; } }

        /// <summary>The command chosen (the first found, or the one Up and Down went to), or null.</summary>
        public PaletteCommand Selected
        {
            get
            {
                ViewItem item = list.Items.FirstOrDefault(i => i.IsSelected);
                return item == null ? null : item.Tag as PaletteCommand;
            }
        }

        /// <summary>Shows the palette over <paramref name="figure"/>, its box having the keyboard.</summary>
        public static CommandPalette Show(Figure figure, IEnumerable<PaletteCommand> commands)
        {
            var palette = new CommandPalette(commands);
            palette.Dialog.Show(figure);
            palette.box.Focus();
            return palette;
        }

        /// <summary>The command chosen one row down (<paramref name="step"/> 1) or up (-1), or a page (±10).</summary>
        public void Move(int step)
        {
            if (list.Items.Count == 0) return;
            int at = list.Items.FindIndex(i => i.IsSelected);
            int to = Math.Max(0, Math.Min(list.Items.Count - 1, (at < 0 ? 0 : at) + step));
            list.Select(list.Items[to]);
            list.ScrollIntoView(list.Items[to]);
            list.Invalidate();
        }

        /// <summary>Closes the palette and runs the command chosen; false when there was none.</summary>
        public bool RunSelected()
        {
            PaletteCommand c = Selected;
            Close();
            if (c == null) return false;
            recent.Remove(c.Title);
            recent.Insert(0, c.Title);
            c.Run();
            return true;
        }

        /// <summary>Closes it, running nothing.</summary>
        public void Close() { if (Dialog.IsOpen) Dialog.Close(null); }

        private void Filter()
        {
            string q = Text.Trim();
            var scored = new List<KeyValuePair<PaletteCommand, int>>();
            for (int i = 0; i < all.Count; i++)
            {
                int score = Score(all[i].Title, q);
                if (score < 0) continue;
                int r = recent.IndexOf(all[i].Title);
                if (r >= 0) score += 1000 - r;   // those used last first
                scored.Add(new KeyValuePair<PaletteCommand, int>(all[i], score * 10000 - i));
            }
            shown = scored.OrderByDescending(p => p.Value).Select(p => p.Key).ToList();
            list.Items.Clear();
            foreach (PaletteCommand c in shown) list.Items.Add(new ListBoxItem(c.Title, c.Shortcut ?? "") { Tag = c });
            if (list.Items.Count > 0) list.Select(list.Items[0]);
            list.Invalidate();
        }

        /// <summary>
        /// How well <paramref name="query"/> matches <paramref name="title"/>: -1 when its letters are not all in it in order
        /// (the case ignored); more for letters together and at the start of words, most for the title starting so.
        /// </summary>
        public static int Score(string title, string query)
        {
            if (string.IsNullOrEmpty(query)) return 0;
            string t = title.ToLowerInvariant(), q = query.ToLowerInvariant();
            int score = 0, at = 0, last = -2;
            foreach (char c in q)
            {
                if (c == ' ') continue;
                int found = t.IndexOf(c, at);
                if (found < 0) return -1;
                bool wordStart = found == 0 || !char.IsLetterOrDigit(t[found - 1]);
                score += 1 + (found == last + 1 ? 5 : 0) + (wordStart ? 8 : 0);
                last = found;
                at = found + 1;
            }
            if (t.Contains(q)) score += 20;
            if (t.StartsWith(q, StringComparison.Ordinal)) score += 10;
            return score;
        }
    }
}
