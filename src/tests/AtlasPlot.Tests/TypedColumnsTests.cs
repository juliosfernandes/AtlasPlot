using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using Xunit;
using Pixel = ScottPlot.Pixel;
using Calendar = AtlasPlot.Controls.Calendar;

namespace AtlasPlot.Tests
{
    /// <summary>The typed columns: check boxes, lists, numbers and dates, in a grid, a list and a tree.</summary>
    public class TypedColumnsTests
    {
        public enum Speed { Slow, Medium, Fast }

        public sealed class Option { public string Name { get; set; } }

        // the invariant culture while a test lasts (dates and numbers written the same everywhere)
        private sealed class Invariant : IDisposable
        {
            private readonly CultureInfo was = CultureInfo.CurrentCulture;
            public Invariant() { CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; }
            public void Dispose() { CultureInfo.CurrentCulture = was; }
        }

        public sealed class Run
        {
            public string Name { get; set; }
            public bool Done { get; set; }
            public bool? Reviewed { get; set; }
            public Speed Speed { get; set; }
            public double Steps { get; set; }
            public DateTime Started { get; set; }
            public int Locked { get { return 7; } }
            public int Count { get; set; }
            public double? Quota { get; set; }
            public Option Choice { get; set; }
            public DateTimeOffset Stamp { get; set; }
            public List<Run> Children { get; } = new List<Run>();
        }

        private static List<Run> Runs()
        {
            return new List<Run>
            {
                new Run { Name = "b", Done = true, Speed = Speed.Fast, Steps = 10, Started = new DateTime(2026, 3, 2) },
                new Run { Name = "a", Done = false, Speed = Speed.Slow, Steps = 9, Started = new DateTime(2026, 1, 20) },
                new Run { Name = "c", Done = true, Speed = Speed.Medium, Steps = 120.5, Started = new DateTime(2025, 12, 1) },
            };
        }

        private static DataGrid Grid(object source)
        {
            var grid = new DataGrid(
                new DataGridTextColumn("Name", 80) { Binding = new Binding("Name") },
                new DataGridCheckBoxColumn("Done", 60) { Binding = new Binding("Done") },
                new DataGridComboBoxColumn("Speed", 90) { Binding = new Binding("Speed") },
                new DataGridNumericColumn("Steps", 90) { Binding = new Binding("Steps"), Minimum = 0, Maximum = 100, DecimalPlaces = 1, Unit = "st" },
                new DataGridDateColumn("Started", 110) { Binding = new Binding("Started") },
                new DataGridCheckBoxColumn("Reviewed", 60) { Binding = new Binding("Reviewed") });
            grid.ItemsSource = (System.Collections.IEnumerable)source;
            return grid;
        }

        private static Figure Laid(FigureElement content)
        {
            var figure = new Figure { Content = content };
            figure.Input.SetSize(700, 300);
            figure.Layout(700, 300);
            return figure;
        }

        private static void Click(Figure figure, Pixel at)
        {
            figure.Input.Process(new MouseMove(at));
            figure.Input.Process(new LeftMouseDown(at));
            figure.Input.Process(new LeftMouseUp(at));
        }

        private static Pixel Middle(ScottPlot.PixelRect r) { return new Pixel((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2); }

        [Fact]
        public void Each_type_writes_its_cells_as_its_value_says()
        {
            using (new Invariant())
            {
            List<Run> runs = Runs();
            DataGrid grid = Grid(runs);
            ViewItem first = grid.Items[0];
            Assert.Equal(new[] { "True", "Fast", "10.0 st", "03/02/2026", "" }, first.Values);
            }
        }

        [Fact]
        public void Each_type_sorts_and_filters_by_its_value()
        {
            using (new Invariant())
            {
            var steps = new DataGridNumericColumn("Steps") { Unit = "m" };
            var list = new ListBox();
            list.Columns.Add(new DataGridColumn("Name"));
            list.Columns.Add(steps);
            list.Columns.Add(new DataGridDateColumn("When"));
            list.Columns.Add(new DataGridCheckBoxColumn("Done"));
            list.Items.Add(new ListBoxItem("x", "10 m", "2026-01-02", "True"));
            list.Items.Add(new ListBoxItem("y", "9 m", "2025-12-31", "False"));
            list.Items.Add(new ListBoxItem("z", "12.00 m", "2026-01-01", ""));
            steps.SortDirection = System.ComponentModel.ListSortDirection.Ascending;
            Assert.Equal(new[] { "y", "x", "z" }, list.ShownItemsForTests().Select(i => i.Text));   // 9 < 10 < 12, not as texts
            steps.SortDirection = null;
            list.Columns[2].SortDirection = System.ComponentModel.ListSortDirection.Ascending;
            Assert.Equal(new[] { "y", "z", "x" }, list.ShownItemsForTests().Select(i => i.Text));   // by the date
            list.Columns[2].SortDirection = null;
            list.Columns[3].SortDirection = System.ComponentModel.ListSortDirection.Ascending;
            Assert.Equal(new[] { "z", "y", "x" }, list.ShownItemsForTests().Select(i => i.Text));   // neither, not checked, checked
            list.Columns[3].SortDirection = null;
            list.FilterText = "12 m";
            Assert.Equal(new[] { "z" }, list.ShownItemsForTests().Select(i => i.Text));             // 12 m finds 12.00 m
            list.FilterText = "true";
            Assert.Equal(new[] { "x" }, list.ShownItemsForTests().Select(i => i.Text));             // the checked box
            }
        }

        [Fact]
        public void A_list_column_sorts_by_its_options_and_an_enum_offers_its_values()
        {
            List<Run> runs = Runs();
            DataGrid grid = Grid(runs);
            var speed = (DataGridComboBoxColumn)grid.Columns[2];
            Assert.Equal(new object[] { Speed.Slow, Speed.Medium, Speed.Fast }, speed.Options(runs[0]).ToArray());
            speed.SortDirection = System.ComponentModel.ListSortDirection.Ascending;
            Assert.Equal(new[] { "a", "c", "b" }, grid.ShownItemsForTests().Select(i => i.Text));
            DataGrid other = Grid(runs);
            var own = (DataGridComboBoxColumn)other.Columns[2];
            own.ItemsSource = new[] { Speed.Fast, Speed.Slow, Speed.Medium };   // an order of its own
            own.SortDirection = System.ComponentModel.ListSortDirection.Ascending;
            Assert.Equal(new[] { "b", "a", "c" }, other.ShownItemsForTests().Select(i => i.Text));
        }

        [Fact]
        public void A_number_kept_is_read_limited_and_rounded_and_one_refused_changes_nothing()
        {
            using (new Invariant())
            {
            List<Run> runs = Runs();
            DataGrid grid = Grid(runs);
            ViewItem first = grid.Items[0];
            Assert.True(grid.CommitCell(first, 3, "42.26 st"));
            Assert.Equal(42.3, runs[0].Steps);
            Assert.True(grid.CommitCell(first, 3, "500"));
            Assert.Equal(100, runs[0].Steps);                     // the maximum
            Assert.False(grid.CommitCell(first, 3, "lots"));
            Assert.Equal(100, runs[0].Steps);
            Assert.Equal("100.0 st", grid.Items[0].Values[2]);
            }
        }

        [Fact]
        public void A_check_box_goes_round_its_states_and_a_bool_nullable_has_three()
        {
            List<Run> runs = Runs();
            DataGrid grid = Grid(runs);
            new Figure().Add(grid, new PixelPlacement(new ScottPlot.PixelRect(0, 600, 300, 0)));
            ViewItem first = grid.Items[0];
            grid.ToggleCheckCell(first, 1);
            Assert.False(runs[0].Done);
            grid.ToggleCheckCell(first, 1);
            Assert.True(runs[0].Done);
            grid.ToggleCheckCell(first, 5);                        // bool?: from neither
            Assert.Equal((bool?)false, runs[0].Reviewed);
            grid.ToggleCheckCell(first, 5);
            Assert.Equal((bool?)true, runs[0].Reviewed);
            grid.ToggleCheckCell(first, 5);
            Assert.Null(runs[0].Reviewed);                         // and back to neither
            grid.Columns[1].IsReadOnly = true;
            grid.ToggleCheckCell(first, 1);
            Assert.True(runs[0].Done);                             // read-only: as it was
        }

        [Fact]
        public void A_value_the_object_refuses_goes_back_to_what_it_has()
        {
            List<Run> runs = Runs();
            var grid = new DataGrid(new DataGridColumn("Name") { Binding = new Binding("Name") }, new DataGridNumericColumn("Locked") { Binding = new Binding("Locked") });
            grid.ItemsSource = runs;
            ViewItem first = grid.Items[0];
            Assert.Equal("7", first.Values[0]);
            grid.CommitCell(first, 1, "8");
            Assert.Equal("7", grid.Items[0].Values[0]);            // no setter: read again from the object
        }

        [Fact]
        public void In_a_tree_a_check_box_changes_its_row_alone()
        {
            List<Run> runs = Runs();
            runs[0].Children.Add(new Run { Name = "child", Done = false });
            var tree = new TreeView { ChildrenPath = "Children" };
            tree.Columns.Add(new DataGridColumn("Name") { Binding = new Binding("Name") });
            tree.Columns.Add(new DataGridCheckBoxColumn("Done") { Binding = new Binding("Done") });
            tree.ItemsSource = runs;
            tree.Items[0].IsExpanded = true;
            tree.ShownItemsForTests();
            tree.ToggleCheckCell(tree.Items[0], 1);
            Assert.False(runs[0].Done);
            Assert.False(runs[0].Children[0].Done);
            tree.ToggleCheckCell(tree.Items[0], 1);
            Assert.True(runs[0].Done);
            Assert.False(runs[0].Children[0].Done);                // its child keeps its own
        }

        [Fact]
        public void The_screen_reader_says_each_cell_s_kind_and_value()
        {
            using (new Invariant())
            {
            List<Run> runs = Runs();
            DataGrid grid = Grid(runs);
            string spoken = grid.SpokenRow(grid.Items[0]);
            Assert.Contains("Done: check box, checked", spoken);
            Assert.Contains("Steps: number, 10.0 st", spoken);
            Assert.Contains("Speed: list, Fast", spoken);
            Assert.Contains("Started: date, 03/02/2026", spoken);
            Assert.Contains("Reviewed: check box, neither", spoken);
            }
        }

        // --- the real path: the mouse and the keys (drawn: on the CI) ---

        [Fact]
        public void One_click_on_a_box_and_Space_change_it_and_Ctrl_C_copies_the_rows_as_text()
        {
            List<Run> runs = Runs();
            DataGrid grid = Grid(runs);
            Figure figure = Laid(grid);
            ViewItem first = grid.Items[0];
            Click(figure, Middle(grid.CellRectForTests(first, 1)));
            Assert.False(runs[0].Done);
            figure.Input.Process(new KeyDown(Key.Space));
            Assert.True(runs[0].Done);
            figure.Input.Process(new KeyDown(Key.Control));
            figure.Input.Process(new KeyDown(Key.Character('C')));
            figure.Input.Process(new KeyUp(Key.Control));
            string copied = null;
            figure.Input.Clipboard.GetText(t => copied = t);
            Assert.True(copied != null && copied.StartsWith("b\tTrue\tFast\t", StringComparison.Ordinal), copied);
        }

        [Fact]
        public void A_number_s_field_steps_with_the_arrows_and_Enter_keeps_it_and_Escape_does_not()
        {
            using (new Invariant())
            {
            List<Run> runs = Runs();
            DataGrid grid = Grid(runs);
            Figure figure = Laid(grid);
            grid.BeginEdit(grid.Items[0], 3);
            figure.Input.Process(new KeyDown(Key.Up));
            figure.Input.Process(new KeyDown(Key.Enter));
            Assert.Equal(11, runs[0].Steps);
            grid.BeginEdit(grid.Items[0], 3);
            figure.Input.Process(new KeyDown(Key.Up));
            figure.Input.Process(new KeyDown(Key.Escape));
            Assert.Equal(11, runs[0].Steps);
            }
        }

        [Fact]
        public void A_list_cell_offers_its_options_and_a_date_cell_its_calendar()
        {
            List<Run> runs = Runs();
            DataGrid grid = Grid(runs);
            Figure figure = Laid(grid);
            grid.BeginEdit(grid.Items[1], 2);
            ContextMenu menu = figure.Elements.OfType<ContextMenu>().Single();
            Assert.Equal(new[] { "Slow", "Medium", "Fast" }, menu.Items.Select(i => i.Header));
            Click(figure, Middle(menu.ItemRect(menu.Items[2])));
            Assert.Equal(Speed.Fast, runs[1].Speed);
            grid.BeginEdit(grid.Items[1], 4);
            Calendar calendar = figure.Elements.OfType<Calendar>().Single();
            calendar.SelectedDate = new DateTime(2026, 5, 4);
            figure.Input.Process(new KeyDown(Key.Enter));
            Assert.Equal(new DateTime(2026, 5, 4), runs[1].Started);
            Assert.Empty(figure.Elements.OfType<Calendar>());
            grid.BeginEdit(grid.Items[1], 4);
            figure.Elements.OfType<Calendar>().Single().SelectedDate = new DateTime(2020, 1, 1);
            figure.Input.Process(new KeyDown(Key.Escape));
            Assert.Equal(new DateTime(2026, 5, 4), runs[1].Started);   // Escape: the old date
        }
        [Fact]
        public void A_hundred_thousand_rows_of_every_type_open_scroll_and_sort_reading_only_those_drawn()
        {
            var runs = Enumerable.Range(0, 100000).Select(i => new Run { Name = "run " + i, Done = i % 3 == 0, Speed = (Speed)(i % 3), Steps = i % 977, Started = new DateTime(2026, 1, 1).AddDays(i % 400) }).ToList();
            var figure = new Figure();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            DataGrid grid = Grid(runs);
            figure.Add(grid, new PixelPlacement(new ScottPlot.PixelRect(0, 700, 300, 0)));
            figure.GetImage(700, 300, 1).Dispose();
            grid.ScrollOffset = 50000 * 24;
            figure.GetImage(700, 300, 1).Dispose();
            grid.SortBy(grid.Columns[3], System.ComponentModel.ListSortDirection.Descending);
            figure.GetImage(700, 300, 1).Dispose();
            watch.Stop();
            Assert.True(watch.ElapsedMilliseconds < 5000, "opened, scrolled and sorted in " + watch.ElapsedMilliseconds + " ms");
            int read = grid.Items.Count(i => !i.CellsStale);
            Assert.True(read < 200, read + " rows read: only those drawn");
        }
        [Fact]
        public void A_date_offset_property_and_a_whole_number_take_what_their_columns_read()
        {
            List<Run> runs = Runs();
            var grid = new DataGrid(new DataGridColumn("Name") { Binding = new Binding("Name") }, new DataGridDateColumn("Stamp") { Binding = new Binding("Stamp") }, new DataGridNumericColumn("Count") { Binding = new Binding("Count") });
            grid.ItemsSource = runs;
            using (new Invariant())
            {
                Assert.True(grid.CommitCell(grid.Items[0], 1, "2026-05-04"));
                Assert.Equal(new DateTime(2026, 5, 4), runs[0].Stamp.DateTime);
                Assert.True(grid.CommitCell(grid.Items[0], 2, "2.5"));
                Assert.Equal(3, runs[0].Count);        // rounded as the column rounds, not to even
            }
        }

        [Fact]
        public void A_first_column_of_check_boxes_changes_with_Space()
        {
            var runs = Runs();
            var list = new ListBox();
            list.Columns.Add(new DataGridCheckBoxColumn("Done") { Binding = new Binding("Done") });
            list.Columns.Add(new DataGridColumn("Name") { Binding = new Binding("Name") });
            list.ItemsSource = runs;
            Figure figure = Laid(list);
            list.SelectedItem = list.Items[1];
            list.Focus();
            figure.Input.Process(new KeyDown(Key.Space));
            Assert.True(runs[1].Done);
        }
        [Fact]
        public void An_empty_cell_is_written_where_the_property_takes_none_and_refused_where_it_does_not()
        {
            List<Run> runs = Runs();
            runs[0].Quota = 2.5;
            var grid = new DataGrid(new DataGridColumn("Name") { Binding = new Binding("Name") }, new DataGridNumericColumn("Quota") { Binding = new Binding("Quota") }, new DataGridNumericColumn("Steps") { Binding = new Binding("Steps") });
            grid.ItemsSource = runs;
            Assert.True(grid.CommitCell(grid.Items[0], 1, ""));
            Assert.Null(runs[0].Quota);                          // a double?: no number
            Assert.False(grid.CommitCell(grid.Items[0], 2, ""));
            Assert.Equal(10, runs[0].Steps);                     // a double: refused, as it was
            var own = new DataGrid(new DataGridColumn("Name"), new DataGridNumericColumn("Quota"));
            own.Items.Add(new ListBoxItem("x", "3"));
            Assert.True(own.CommitCell(own.Items[0], 1, ""));
            Assert.Equal("", own.Items[0].Values[0]);            // a row of your own: empty
        }

        [Fact]
        public void A_rounded_number_stays_within_the_range()
        {
            var column = new DataGridNumericColumn("Q") { Maximum = 2.55, Minimum = 0.05, DecimalPlaces = 1 };
            Assert.Equal(2.5, column.Limit(9));
            Assert.Equal(0.1, column.Limit(-3));
        }

        [Fact]
        public void Delete_empties_the_current_date_or_list_cell_that_can_be_empty()
        {
            var runs = new List<Run> { new Run { Name = "a", Started = new DateTime(2026, 3, 15), Choice = new Option { Name = "x" } } };
            var grid = new DataGrid(new DataGridColumn("Name") { Binding = new Binding("Name") }, new DataGridComboBoxColumn("Choice") { Binding = new Binding("Choice"), DisplayMemberBinding = new Binding("Name") }, new DataGridDateColumn("Started") { Binding = new Binding("Started") });
            grid.ItemsSource = runs;
            Figure figure = Laid(grid);
            grid.SelectedItem = grid.Items[0];
            grid.Focus();
            grid.currentColumn = 1;
            figure.Input.Process(new KeyDown(Key.Delete));
            Assert.Null(runs[0].Choice);                         // a class: none chosen
            grid.currentColumn = 2;
            figure.Input.Process(new KeyDown(Key.Delete));
            Assert.Equal(new DateTime(2026, 3, 15), runs[0].Started);   // a DateTime takes no empty value: as it was
        }

        [Fact]
        public void The_calendar_starts_from_the_object_s_date_and_a_day_chosen_keeps_its_time()
        {
            var runs = new List<Run> { new Run { Name = "a", Started = new DateTime(2026, 3, 15, 10, 30, 0) } };
            var grid = new DataGrid(new DataGridColumn("Name") { Binding = new Binding("Name") }, new DataGridDateColumn("Started") { Binding = new Binding("Started"), CustomDateFormatString = "MMM yyyy" });
            grid.ItemsSource = runs;
            Figure figure = Laid(grid);
            grid.BeginEdit(grid.Items[0], 1);
            Calendar calendar = figure.Elements.OfType<Calendar>().Single();
            Assert.Equal(new DateTime(2026, 3, 15, 10, 30, 0), calendar.SelectedDate);   // not the 1st, as "Mar 2026" reads
            calendar.SelectedDate = new DateTime(2026, 3, 1, 10, 30, 0);                // the day 1, the time kept (as a click does)
            figure.Input.Process(new KeyDown(Key.Enter));
            Assert.Equal(new DateTime(2026, 3, 1, 10, 30, 0), runs[0].Started);
        }

        [Fact]
        public void Two_options_with_the_same_text_are_told_apart_by_their_objects()
        {
            Option first = new Option { Name = "Same" }, second = new Option { Name = "Same" };
            var runs = new List<Run> { new Run { Name = "a", Choice = first } };
            var grid = new DataGrid(new DataGridColumn("Name") { Binding = new Binding("Name") }, new DataGridComboBoxColumn("Choice") { Binding = new Binding("Choice"), DisplayMemberBinding = new Binding("Name"), ItemsSource = new[] { first, second } });
            grid.ItemsSource = runs;
            Figure figure = Laid(grid);
            grid.BeginEdit(grid.Items[0], 1);
            ContextMenu menu = figure.Elements.OfType<ContextMenu>().Single();
            Assert.Equal(new[] { false, true, false }, menu.Items.Select(i => i.IsChecked == true));   // (none), first, second
            Click(figure, Middle(menu.ItemRect(menu.Items[2])));
            Assert.Same(second, runs[0].Choice);
        }
    }
}
