using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq;
using System.Threading;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using Xunit;

namespace AtlasPlot.Tests
{
    /// <summary>Where the errors of a value come from: bindings, data annotations, INotifyDataErrorInfo, the field's own checks.</summary>
    public class ValidationTests
    {
        public sealed class Form
        {
            private double positive = 3;
            public double Steps { get; set; } = 3;
            public double Positive { get { return positive; } set { if (value <= 0) throw new ArgumentOutOfRangeException(nameof(value), "Must be more than zero"); positive = value; } }
            [Range(1, 10, ErrorMessage = "From 1 to 10")]
            public int Level { get; set; } = 5;
            [Required(ErrorMessage = "A name is needed")]
            public string Name { get; set; } = "x";
        }

        // a class that tells its errors itself: its rules are the only ones, whatever its attributes say
        public sealed class Told : INotifyDataErrorInfo
        {
            private readonly Dictionary<string, List<string>> errors = new Dictionary<string, List<string>>();
            [Range(1, 10, ErrorMessage = "never shown")]
            public int Level { get; set; } = 50;
            public bool HasErrors { get { return errors.Count > 0; } }
            public event EventHandler<DataErrorsChangedEventArgs> ErrorsChanged;
            public IEnumerable GetErrors(string propertyName) { List<string> list; return propertyName != null && errors.TryGetValue(propertyName, out list) ? list : new List<string>(); }
            public void Say(string property, string message)
            {
                if (message == null) errors.Remove(property); else errors[property] = new List<string> { message };
                EventHandler<DataErrorsChangedEventArgs> h = ErrorsChanged;
                if (h != null) h(this, new DataErrorsChangedEventArgs(property));
            }
        }

        private sealed class Invariant : IDisposable
        {
            private readonly CultureInfo was = CultureInfo.CurrentCulture;
            public Invariant() { CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; }
            public void Dispose() { CultureInfo.CurrentCulture = was; }
        }

        private static TextBox Bound(object source, string path, Figure figure = null)
        {
            var box = new TextBox();
            box.Bind("Text", new Binding(path) { Source = source });
            if (figure != null) figure.Add(box, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 30, 0)));
            return box;
        }

        private static string[] Errors(Control c) { return DataValidationErrors.GetErrors(c).Select(DataValidationErrors.MessageOf).ToArray(); }

        [Fact]
        public void A_text_that_does_not_convert_stays_and_says_what_the_source_keeps()
        {
            using (new Invariant())
            {
                var form = new Form();
                TextBox box = Bound(form, "Steps");
                box.Text = "12a";
                Assert.Equal(3, form.Steps);
                Assert.Equal("12a", box.Text);                     // the text typed stays in the field
                Assert.Equal(new[] { "Not a number: it stays 3" }, Errors(box));
                box.Text = "5";
                Assert.Equal(5, form.Steps);
                Assert.Empty(Errors(box));
            }
        }

        [Fact]
        public void A_setter_that_throws_is_an_error_and_the_source_keeps_its_value()
        {
            using (new Invariant())
            {
                var form = new Form();
                TextBox box = Bound(form, "Positive");
                box.Text = "-1";
                Assert.Equal(3, form.Positive);
                string error = Errors(box).Single();
                Assert.Contains("Must be more than zero", error);
                Assert.EndsWith("it stays 3", error);
            }
        }

        [Fact]
        public void The_data_annotations_of_the_property_are_checked_and_the_value_is_taken()
        {
            var form = new Form();
            TextBox level = Bound(form, "Level"), name = Bound(form, "Name");
            level.Text = "20";
            Assert.Equal(20, form.Level);
            Assert.Equal(new[] { "From 1 to 10" }, Errors(level));
            name.Text = "";
            Assert.Equal(new[] { "A name is needed" }, Errors(name));
            level.Text = "7";
            Assert.Empty(Errors(level));
        }

        [Fact]
        public void A_class_with_INotifyDataErrorInfo_has_only_its_own_rules()
        {
            var told = new Told();
            TextBox level = Bound(told, "Level", new Figure());
            level.Text = "60";
            Assert.Empty(Errors(level));                           // its Range attribute is not looked at
            told.Say("Level", "Too high for this run");
            Assert.Equal(new[] { "Too high for this run" }, Errors(level));
            told.Say("Level", null);
            Assert.Empty(Errors(level));
        }

        [Fact]
        public void Errors_told_on_another_thread_are_shown_on_the_thread_that_shows_the_figure()
        {
            // xunit's context runs what is posted to it on any thread, later: a window's runs it on its own thread. Without
            // one, the host's next tick applies the errors
            SynchronizationContext was = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            try { ErrorsFromAnotherThread(); }
            finally { SynchronizationContext.SetSynchronizationContext(was); }
        }

        private static void ErrorsFromAnotherThread()
        {
            var told = new Told();
            var figure = new Figure();
            TextBox level = Bound(told, "Level", figure);
            var host = new FigureHost(figure);
            host.Tick();
            var t = new Thread(() => told.Say("Level", "From the server"));
            t.Start();
            t.Join();
            Assert.Empty(Errors(level));                           // not on the worker
            host.Tick();
            Assert.Equal(new[] { "From the server" }, Errors(level));
        }

        [Fact]
        public void A_pattern_matches_the_whole_text_lets_an_empty_one_pass_and_shows_once_the_field_was_left()
        {
            var box = new TextBox { Pattern = @"\d{5}-\d{3}", PatternMessage = "A postal code: 12345-678" };
            var figure = new Figure();
            figure.Add(box, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 30, 0)));
            box.Text = "";
            Assert.False(DataValidationErrors.GetHasErrors(box));
            box.Text = "12345-6789";
            Assert.True(DataValidationErrors.GetHasErrors(box));       // the whole text, not a part of it
            Assert.Empty(box.ValidationOrNull.Shown);                  // not shown while it is typed the first time
            box.Focus();
            box.Unfocus();
            Assert.Equal(new[] { "A postal code: 12345-678" }, box.ValidationOrNull.Shown.ToArray());
            box.Text = "12345-678";
            Assert.Empty(box.ValidationOrNull.Shown);                  // once shown, checked at each letter
            Assert.Throws<ArgumentException>(() => box.Pattern = "(unclosed");
        }

        [Fact]
        public void A_pattern_that_takes_too_long_gives_up_and_says_so()
        {
            var box = new TextBox { Pattern = "(a+)+$" };
            box.Text = new string('a', 40) + "!";
            Assert.Contains("took too long", Errors(box).Single());
        }

        [Fact]
        public void A_required_field_shows_nothing_before_it_is_touched()
        {
            var box = new TextBox { IsRequired = true };
            var figure = new Figure();
            figure.Add(box, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 30, 0)));
            Assert.True(DataValidationErrors.GetHasErrors(box));
            Assert.Empty(box.ValidationOrNull.Shown);
            box.Focus();
            box.Unfocus();
            Assert.Equal(new[] { "Required" }, box.ValidationOrNull.Shown.ToArray());
            box.Text = "Ana";
            Assert.False(DataValidationErrors.GetHasErrors(box));
        }

        [Fact]
        public void Allowed_characters_leave_the_others_out_of_what_is_typed_or_pasted()
        {
            var box = new TextBox { AllowedCharacters = "0-9.-" };
            var figure = new Figure();
            figure.Add(box, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 30, 0)));
            box.Focus();
            figure.Input.Process(new TextInput("a1b2.5-c"));
            Assert.Equal("12.5-", box.Text);
            box.Text = "set by code";                                  // the program's text is not filtered
            Assert.Equal("set by code", box.Text);
        }

        [Fact]
        public void The_errors_of_the_application_are_set_read_and_cleared()
        {
            var box = new TextBox();
            DataValidationErrors.SetError(box, new InvalidOperationException("Taken by another user"));
            Assert.True(DataValidationErrors.GetHasErrors(box));
            Assert.Equal(new[] { "Taken by another user" }, Errors(box));
            DataValidationErrors.SetErrors(box, new object[] { "one", "two" });
            Assert.Equal(new[] { "one", "two" }, Errors(box));
            DataValidationErrors.ClearErrors(box);
            Assert.False(DataValidationErrors.GetHasErrors(box));
        }

        [Fact]
        public void A_panel_knows_it_has_errors_and_Validate_checks_everything_and_goes_to_the_first()
        {
            var form = new Form { Name = "" };
            var panel = new StackPanel();
            var name = new TextBox();
            name.Bind("Text", new Binding("Name") { Source = form });
            var code = new TextBox { IsRequired = true };
            panel.Children.Add(name);
            panel.Children.Add(code);
            var figure = new Figure { Content = panel };
            int changes = 0;
            panel.HasErrorsChanged += (s, e) => changes++;
            Assert.False(panel.HasErrors);                             // the errors not shown yet do not count: OK runs Validate
            Assert.False(panel.Validate());
            Assert.True(panel.HasErrors);
            Assert.Equal(new[] { "A name is needed" }, name.ValidationOrNull.Shown.ToArray());
            Assert.True(name.IsFocused);
            code.Text = "x";
            name.Text = "Ana";
            Assert.False(panel.HasErrors);
            Assert.True(changes >= 1);
            Assert.True(panel.Validate());
        }

        public sealed class Run : INotifyDataErrorInfo
        {
            public string Name { get; set; }
            [Range(0, 100, ErrorMessage = "From 0 to 100")]
            public double Steps { get; set; } = 10;
            public bool HasErrors { get { return Name == "bad"; } }
            public event EventHandler<DataErrorsChangedEventArgs> ErrorsChanged { add { } remove { } }
            public IEnumerable GetErrors(string propertyName) { return propertyName == "Name" && Name == "bad" ? new[] { "Not a good name" } : new string[0]; }
        }

        public sealed class Plain
        {
            [Range(0, 100, ErrorMessage = "From 0 to 100")]
            public double Steps { get; set; } = 10;
        }

        [Fact]
        public void A_cell_refused_keeps_its_value_and_says_so_and_a_rule_broken_says_why()
        {
            using (new Invariant())
            {
                var rows = new List<Plain> { new Plain() };
                var grid = new DataGrid(new DataGridColumn("Name"), new DataGridNumericColumn("Steps") { Binding = new Binding("Steps") });
                grid.Columns[0].Binding = new Binding("Steps");
                grid.ItemsSource = rows;
                Assert.False(grid.CommitCell(grid.Items[0], 1, "lots"));
                Assert.Equal("Not a number: it stays 10", grid.Items[0].CellError(1));
                Assert.True(grid.CommitCell(grid.Items[0], 1, "200"));
                Assert.Equal(200, rows[0].Steps);
                Assert.Equal("From 0 to 100", grid.Items[0].CellError(1));
                Assert.True(grid.CommitCell(grid.Items[0], 1, "50"));
                Assert.Null(grid.Items[0].CellError(1));
            }
        }

        [Fact]
        public void The_errors_a_row_object_tells_show_in_its_cells()
        {
            var rows = new List<Run> { new Run { Name = "bad" }, new Run { Name = "good" } };
            var grid = new DataGrid(new DataGridColumn("Name") { Binding = new Binding("Name") }, new DataGridNumericColumn("Steps") { Binding = new Binding("Steps") });
            grid.ItemsSource = rows;
            string read = grid.Items[0].Text + grid.Items[1].Text;   // drawn: read
            Assert.Equal("Not a good name", grid.Items[0].CellError(0));
            Assert.Null(grid.Items[1].CellError(0));
            Assert.True(grid.HasAnyErrors);
        }
        [Fact]
        public void The_panels_above_follow_a_control_in_error_that_goes()
        {
            var outer = new StackPanel();
            var inner = new StackPanel();
            var box = new TextBox();
            inner.Children.Add(box);
            outer.Children.Add(inner);
            var figure = new Figure { Content = outer };
            DataValidationErrors.SetError(box, new Exception("wrong"));
            Assert.True(outer.HasErrors);
            inner.Children.Remove(box);
            Assert.False(inner.HasErrors);
            Assert.False(outer.HasErrors);
        }

        [Fact]
        public void A_text_refused_in_a_row_of_your_own_is_told_and_not_counted()
        {
            var grid = new DataGrid(new DataGridColumn("Name"), new DataGridNumericColumn("Steps"));
            grid.Items.Add(new ListBoxItem("a", "3"));
            Assert.False(grid.CommitCell(grid.Items[0], 1, "abc"));
            Assert.Equal("Not a number: it stays 3", grid.Items[0].CellError(1));   // the cell is back to 3, and says so
            Assert.False(grid.HasShownErrors);
            Assert.True(grid.CommitCell(grid.Items[0], 1, "4"));
            Assert.Null(grid.Items[0].CellError(1));
            Assert.False(grid.CommitCell(grid.Items[0], 1, "abc"));
            grid.Items.Clear();
            grid.ShownItemsForTests();
            Assert.False(grid.HasShownErrors);
        }

        [Fact]
        public void A_paste_left_out_entirely_keeps_the_selection()
        {
            var box = new TextBox { AllowedCharacters = "0-9", Text = "123" };
            var figure = new Figure();
            figure.Add(box, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 30, 0)));
            box.Focus();
            box.SelectAll();
            figure.Input.Process(new TextInput("abc"));
            Assert.Equal("123", box.Text);
        }
        // ---- what Validate checks ----

        [Fact]
        public void Validate_checks_a_tab_not_chosen_and_opens_it_at_the_field()
        {
            var tabs = new TabControl();
            var first = new TabItem("First");
            first.Children.Add(new TextBox { Text = "fine" });
            var second = new TabItem("Second");
            var code = new TextBox { IsRequired = true };
            second.Children.Add(code);
            tabs.Children.Add(first);
            tabs.Children.Add(second);
            var expander = new Expander { IsExpanded = false };
            var folded = new TextBox { IsRequired = true };
            expander.Children.Add(folded);
            var panel = new StackPanel();
            panel.Children.Add(tabs);
            panel.Children.Add(expander);
            var figure = new Figure { Content = panel };
            tabs.SelectedItem = first;
            figure.Layout(400, 300);
            Assert.False(panel.Validate());
            Assert.Same(second, tabs.SelectedItem);                    // opened at the first error
            Assert.True(code.IsFocused);
            code.Text = "x";
            figure.Layout(400, 300);
            Assert.False(panel.Validate());                            // a collapsed expander is checked and opened too
            Assert.True(expander.IsExpanded);
            Assert.True(folded.IsFocused);
        }

        [Fact]
        public void Validate_leaves_out_a_hidden_field_and_scrolls_to_one_out_of_view()
        {
            var hidden = new StackPanel { IsVisible = false };
            hidden.Children.Add(new TextBox { IsRequired = true });
            var alone = new TextBox { IsRequired = true, IsVisible = false };
            var viewer = new ScrollViewer();
            for (int i = 0; i < 30; i++) viewer.Children.Add(new TextBox { Text = "fine " + i });
            var last = new TextBox { IsRequired = true };
            viewer.Children.Add(last);
            var panel = new StackPanel();
            panel.Children.Add(hidden);
            panel.Children.Add(alone);
            viewer.Height = 150;
            panel.Children.Add(viewer);
            var figure = new Figure { Content = panel };
            figure.Layout(300, 200);
            Assert.False(panel.Validate());
            Assert.True(last.IsFocused);                               // not the hidden ones, before it
            figure.Layout(300, 200);
            Assert.True(viewer.ScrollOffset > 0, "the view scrolled down to the field: " + last.LastRect + " in " + viewer.LastRect);
            Assert.True(last.LastRect.Height > 0 && last.LastRect.Top >= viewer.LastRect.Top - 1 && last.LastRect.Bottom <= viewer.LastRect.Bottom + 1,
                "the field is in view: " + last.LastRect + " in " + viewer.LastRect);
            last.Text = "x";
            Assert.True(panel.Validate());
        }

        [Fact]
        public void A_disabled_field_is_not_checked_and_counts_again_once_enabled()
        {
            var box = new TextBox { IsRequired = true, IsEnabled = false };
            var page = new TabItem("Off") { IsEnabled = false };
            var inner = new TextBox { IsRequired = true };
            page.Children.Add(inner);
            var tabs = new TabControl();
            tabs.Children.Add(new TabItem("On"));
            tabs.Children.Add(page);
            var panel = new StackPanel();
            panel.Children.Add(box);
            panel.Children.Add(tabs);
            var figure = new Figure { Content = panel };
            Assert.True(panel.Validate());                             // neither the field nor the one in a disabled tab
            DataValidationErrors.SetError(box, new Exception("wrong"));
            Assert.False(panel.HasErrors);
            box.IsEnabled = true;
            Assert.True(panel.HasErrors);                              // enabled again: it counts
            box.IsEnabled = false;
            Assert.False(panel.HasErrors);
            page.IsEnabled = true;
            Assert.False(panel.Validate());
        }

        [Fact]
        public void A_text_refused_in_a_cell_is_told_but_is_not_an_error_and_a_rule_broken_is()
        {
            using (new Invariant())
            {
                var rows = new List<Plain> { new Plain { Steps = 30 } };
                var grid = new DataGrid(new DataGridNumericColumn("Steps") { Binding = new Binding("Steps") });
                grid.ItemsSource = rows;
                var panel = new StackPanel();
                panel.Children.Add(grid);
                var figure = new Figure { Content = panel };
                Assert.False(grid.CommitCell(grid.Items[0], 0, "lots"));
                Assert.Equal("Not a number: it stays 30", grid.Items[0].CellError(0));
                Assert.Equal(30, rows[0].Steps);
                Assert.False(panel.HasErrors);                         // the cell is right: back to the object's value
                Assert.True(figure.ErrorElements.Contains(grid));      // its tip still shows on pointing at the cell
                Assert.True(panel.Validate());
                Assert.Null(grid.Items[0].CellError(0));               // the notice goes with Validate
                Assert.True(grid.CommitCell(grid.Items[0], 0, "500"));
                Assert.True(panel.HasErrors);                          // a rule broken counts
                Assert.False(panel.Validate());

                var form = new Form();
                var steps = new TextBox();
                steps.Bind("Text", new Binding("Steps") { Source = form, Mode = BindingMode.TwoWay });
                var fields = new StackPanel();
                fields.Children.Add(steps);
                var other = new Figure { Content = fields };
                steps.Text = "lots";                                   // a field keeps the wrong text: it counts
                Assert.False(fields.Validate());
            }
        }

        [Fact]
        public void Validate_checks_every_row_of_a_list_drawn_or_not_and_goes_to_the_first()
        {
            using (new Invariant())
            {
                var rows = new List<Plain>();
                for (int i = 0; i < 100000; i++) rows.Add(new Plain { Steps = i % 100 });
                rows[60000].Steps = 500;
                var grid = new DataGrid(new DataGridColumn("Index"), new DataGridNumericColumn("Steps") { Binding = new Binding("Steps") });
                grid.ItemsSource = rows;
                var panel = new StackPanel();
                panel.Add(grid, 200);
                var figure = new Figure { Content = panel };
                figure.Layout(400, 300);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Assert.False(panel.Validate());
                watch.Stop();
                Assert.True(watch.ElapsedMilliseconds < 3000, "a hundred thousand rows in " + watch.ElapsedMilliseconds + " ms");
                Assert.Equal(new[] { "From 0 to 100" }, grid.FocusedCellErrors().ToArray());   // the current cell is the one in error
                rows[60000].Steps = 5;
                Assert.True(panel.Validate());                         // put right since: the error goes

                var told = new List<Run>();
                for (int i = 0; i < 1000; i++) told.Add(new Run { Name = "n" + i });
                told[900].Name = "bad";
                var list = new DataGrid(new DataGridColumn("Name") { Binding = new Binding("Name") });
                list.ItemsSource = told;
                list.Filter = item => item.Text != "bad";               // hidden by the filter, still checked
                var other = new StackPanel();
                other.Children.Add(list);
                var figure2 = new Figure { Content = other };
                Assert.False(other.Validate());
            }
        }

        public sealed class Node
        {
            [Range(0, 100, ErrorMessage = "From 0 to 100")]
            public double Steps { get; set; }
            public int ChildrenRead { get; private set; }
            private readonly List<Node> children = new List<Node>();
            public List<Node> Children { get { ChildrenRead++; return children; } }
        }

        [Fact]
        public void Validate_reads_no_children_of_a_node_not_opened()
        {
            var root = new Node { Steps = 500 };
            root.Children.Add(new Node { Steps = 1 });
            int before = root.ChildrenRead;
            var tree = new TreeView { ChildrenPath = "Children" };
            tree.Columns.Add(new DataGridNumericColumn("Steps") { Binding = new Binding("Steps") });
            tree.ItemsSource = new[] { root };
            var panel = new StackPanel();
            panel.Children.Add(tree);
            var figure = new Figure { Content = panel };
            int opened = root.ChildrenRead;
            Assert.False(panel.Validate());
            Assert.Equal(opened, root.ChildrenRead);
            Assert.True(tree.Items[0].ChildrenPending);
        }

        [Fact]
        public void The_border_of_an_error_goes_around_the_box_and_not_its_label()
        {
            var box = new TextBox("Postal code", "1234");
            var panel = new StackPanel();
            panel.Children.Add(box);
            var figure = new Figure { Content = panel };
            DataValidationErrors.SetError(box, new Exception("Write it as 12345-678"));
            figure.Layout(320, 120);
            ScottPlot.PixelRect r = box.LastRect;   // read before the export, which lays the figure out again at the size of its window
            using (SkiaSharp.SKImage image = figure.GetImage(320, 120, 1))
            using (SkiaSharp.SKBitmap bitmap = SkiaSharp.SKBitmap.FromImage(image))
            {
                Func<float, float, float, float, bool> red = (left, right, top, bottom) =>
                {
                    for (int x = (int)left; x < (int)right; x++)
                        for (int y = (int)top; y < (int)bottom; y++)
                        {
                            SkiaSharp.SKColor c = bitmap.GetPixel(x, y);
                            if (c.Red > 150 && c.Green < 90 && c.Blue < 90) return true;
                        }
                    return false;
                };
                // where a border around the whole control would pass: its left edge, and its top edge above the label (the
                // letters of the label stay out of the way: their edges can be colored)
                Assert.False(red(r.Left, r.Left + 3, r.Top + 6, r.Bottom - 6), "the border passes at the left of the label: " + r);
                Assert.False(red(r.Left + 3, r.Left + 30, r.Top, r.Top + 3), "the border passes over the label: " + r);
                Assert.True(red(r.Left + 40, r.Right, r.Top - 1, r.Top + 3), "the box has a red border");
                Assert.True(red(r.Left + 40, r.Right, r.Bottom + 1, r.Bottom + 20), "the message is under the box");
                Assert.False(red(r.Left - 1, r.Left + 30, r.Bottom + 1, r.Bottom + 20), "the message starts with the box, not under the label");
            }
        }

        [Fact]
        public void A_pattern_takes_no_line_break_after_the_text()
        {
            var box = new TextBox { Pattern = @"\d{5}-\d{3}" };
            box.Text = "12345-678\n";
            Assert.True(DataValidationErrors.GetHasErrors(box));
            box.Text = "12345-678";
            Assert.False(DataValidationErrors.GetHasErrors(box));
        }
    }
}
