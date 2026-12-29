using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using Xunit;

namespace AtlasPlot.Tests
{
    /// <summary>ItemsSource: rows made of objects, kept in step with the collection and the objects.</summary>
    public class ItemsSourceTests
    {
        public sealed class Run : INotifyPropertyChanged
        {
            private int steps;
            public string Name { get; set; }
            public int Steps { get { return steps; } set { steps = value; Changed("Steps"); } }
            public ObservableCollection<Run> Children { get; } = new ObservableCollection<Run>();
            public event PropertyChangedEventHandler PropertyChanged;
            private void Changed(string name) { if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs(name)); }
            public override string ToString() { return "run " + Name; }
        }

        public sealed class Folder
        {
            public string Name { get; set; }
            public List<object> Children { get; } = new List<object>();
        }

        private static ObservableCollection<Run> Runs(int n)
        {
            return new ObservableCollection<Run>(Enumerable.Range(0, n).Select(i => new Run { Name = "r" + i, Steps = i * 10 }));
        }

        private static DataGrid Grid(object source, Figure figure = null)
        {
            var grid = new DataGrid(new DataGridColumn("Name") { Binding = new Binding("Name") }, new DataGridColumn("Steps") { Binding = new Binding("Steps") });
            grid.ItemsSource = (System.Collections.IEnumerable)source;
            if (figure != null) figure.Add(grid, new PixelPlacement(new ScottPlot.PixelRect(0, 300, 300, 0)));
            return grid;
        }

        [Fact]
        public void A_row_per_object_its_cells_from_the_bindings()
        {
            DataGrid grid = Grid(Runs(3));
            Assert.Equal(3, grid.Items.Count);
            Assert.Equal("r1", grid.Items[1].Text);
            Assert.Equal(new[] { "10" }, grid.Items[1].Values);
            var list = new ListBox { ItemsSource = Runs(2) };
            Assert.Equal("run r0", list.Items[0].Text);   // no column: ToString()
            list.DisplayMemberBinding = new Binding("Steps") { StringFormat = "{0} steps" };
            Assert.Equal("10 steps", list.Items[1].Text);
        }

        [Fact]
        public void A_live_collection_changes_only_its_rows_and_the_selection_stays()
        {
            var figure = new Figure();
            ObservableCollection<Run> runs = Runs(4);
            DataGrid grid = Grid(runs, figure);
            ViewItem second = grid.Items[1], third = grid.Items[2];
            grid.SelectedItem = third;
            runs.Insert(0, new Run { Name = "new" });
            Assert.Equal(5, grid.Items.Count);
            Assert.Same(second, grid.Items[2]);   // the same rows, moved down
            Assert.Same(third, grid.SelectedItem);
            Assert.Same(runs[3], grid.SelectedValue);
            runs.Move(3, 0);
            Assert.Same(third, grid.Items[0]);
            runs[1] = new Run { Name = "replaced" };
            Assert.Equal("replaced", grid.Items[1].Text);
            runs.RemoveAt(0);
            Assert.Null(grid.SelectedItem);   // its row went
            runs.Clear();
            Assert.Empty(grid.Items);
        }

        [Fact]
        public void A_property_changed_reads_its_row_again_and_an_edit_writes_the_object()
        {
            var figure = new Figure();
            ObservableCollection<Run> runs = Runs(2);
            DataGrid grid = Grid(runs, figure);
            Assert.Equal("10", grid.Items[1].Values[0]);
            runs[1].Steps = 99;
            Assert.Equal("99", grid.Items[1].Values[0]);
            Assert.True(grid.Items[1].DataSource.Write(grid.Items[1], 1, "123"));
            Assert.Equal(123, runs[1].Steps);
            Assert.False(grid.Items[1].DataSource.Write(grid.Items[1], 1, "not a number"));
            Assert.Equal(123, runs[1].Steps);
        }

        [Fact]
        public void SelectedValue_is_the_object_both_ways()
        {
            ObservableCollection<Run> runs = Runs(3);
            DataGrid grid = Grid(runs, new Figure());
            grid.SelectedValue = runs[2];
            Assert.Same(grid.Items[2], grid.SelectedItem);
            grid.SelectedItem = grid.Items[0];
            Assert.Same(runs[0], grid.SelectedValue);
            var model = new Holder { Chosen = runs[1] };
            grid.DataContext = model;
            grid.Bind("SelectedValue", new Binding("Chosen"));
            Assert.Same(grid.Items[1], grid.SelectedItem);
            grid.SelectedItem = grid.Items[2];
            Assert.Same(runs[2], model.Chosen);
        }

        public sealed class Holder : INotifyPropertyChanged
        {
            private object chosen;
            public object Chosen { get { return chosen; } set { chosen = value; if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs("Chosen")); } }
            public event PropertyChangedEventHandler PropertyChanged;
        }

        [Fact]
        public void The_choice_controls_offer_objects_and_keep_the_one_chosen()
        {
            var figure = new Figure();
            ObservableCollection<Run> runs = Runs(3);
            var combo = new ComboBox { ItemsSource = runs, DisplayMemberBinding = new Binding("Name") };
            var segments = new SegmentedControl { ItemsSource = runs, DisplayMemberBinding = new Binding("Name") };
            var radios = new RadioGroup { ItemsSource = runs, DisplayMemberBinding = new Binding("Name") };
            foreach (Control c in new Control[] { combo, segments, radios }) figure.Add(c, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 40, 0)));
            Assert.Equal(new[] { "r0", "r1", "r2" }, combo.Items.ToArray());
            combo.SelectedValue = runs[2];
            segments.SelectedValue = runs[2];
            radios.SelectedValue = runs[1];
            Assert.Equal(2, combo.SelectedIndex);
            runs.Insert(0, new Run { Name = "first" });
            Assert.Equal(3, combo.SelectedIndex);   // the same object, one place down
            Assert.Same(runs[3], combo.SelectedValue);
            Assert.Same(runs[3], segments.SelectedValue);
            Assert.Same(runs[2], radios.SelectedValue);
            runs[1].Name = "renamed";
            runs[1].Steps = 1;   // its row is read again when it says so
            Assert.Equal(4, combo.Items.Count);
            Assert.Throws<InvalidOperationException>(() => new ComboBox("mine") { ItemsSource = runs });
        }

        [Fact]
        public void A_hundred_thousand_rows_open_and_scroll_reading_only_those_drawn()
        {
            ObservableCollection<Run> runs = Runs(100000);
            var figure = new Figure();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            DataGrid grid = Grid(runs, figure);
            figure.GetImage(400, 300, 1).Dispose();
            grid.ScrollOffset = 50000 * 24;
            figure.GetImage(400, 300, 1).Dispose();
            grid.SortBy(grid.Columns[1], ListSortDirection.Descending);
            figure.GetImage(400, 300, 1).Dispose();
            watch.Stop();
            Assert.True(watch.ElapsedMilliseconds < 5000, "opened, scrolled and sorted in " + watch.ElapsedMilliseconds + " ms");
            int read = grid.Items.Count(i => !i.CellsStale);
            Assert.True(read < 200, read + " rows read: only those drawn");
        }

        [Fact]
        public void Items_and_ItemsSource_do_not_go_together()
        {
            var list = new ListBox();
            list.Items.Add(new ListBoxItem("mine"));
            InvalidOperationException e = Assert.Throws<InvalidOperationException>(() => list.ItemsSource = Runs(1));
            Assert.Contains("ItemsSource", e.Message);
            list.Items.Clear();
            list.ItemsSource = Runs(1);
            list.ItemsSource = null;
            Assert.Empty(list.Items);
        }

        [Fact]
        public void A_tree_reads_children_when_a_node_opens_and_a_cycle_stops()
        {
            var a = new Folder { Name = "a" };
            var b = new Folder { Name = "b" };
            a.Children.Add(b);
            b.Children.Add(a);   // a cycle
            b.Children.Add(new Run { Name = "leaf", Steps = 7 });
            var tree = new TreeView { ChildrenPath = "Children" };
            tree.Columns.Add(new DataGridColumn("Name") { Binding = new Binding("Name") });
            tree.Columns.Add(new DataGridColumn("Steps") { Binding = new Binding("Steps") });
            tree.ItemsSource = new[] { a };
            ViewItem root = tree.Items[0];
            Assert.Empty(root.Items);               // not read yet
            Assert.True(root.HasChildren);
            root.DataSource.LoadChildren(root);
            ViewItem nodeB = root.Items[0];
            nodeB.DataSource.LoadChildren(nodeB);
            Assert.Equal(2, nodeB.Items.Count);
            Assert.False(nodeB.Items[0].HasChildren);   // a again: no children there
            Assert.Equal("", nodeB.Items[0].Values[0]);   // a Folder has no Steps: an empty cell
            Assert.Equal("7", nodeB.Items[1].Values[0]);
            tree.ExpandAll();                         // ends
        }

        [Fact]
        public void Sorted_by_the_values_in_each_branch_and_a_filter_keeps_the_parents_of_what_it_finds()
        {
            var runs = new ObservableCollection<Run> { new Run { Name = "a", Steps = 9 }, new Run { Name = "b", Steps = 100 }, new Run { Name = "c", Steps = 20 } };
            DataGrid grid = Grid(runs, new Figure());
            grid.SortBy(grid.Columns[1], ListSortDirection.Ascending);
            Assert.Equal(new[] { "a", "c", "b" }, grid.ShownItemsForTests().Select(i => i.Text));   // 9 < 20 < 100, not as texts
            runs.Add(new Run { Name = "d", Steps = 15 });
            Assert.Equal(new[] { "a", "d", "c", "b" }, grid.ShownItemsForTests().Select(i => i.Text));   // still sorted

            var top = new Run { Name = "top", Steps = 1 };
            top.Children.Add(new Run { Name = "x", Steps = 30 });
            top.Children.Add(new Run { Name = "y", Steps = 3 });
            top.Children[0].Children.Add(new Run { Name = "deep", Steps = 5 });
            var other = new Run { Name = "other", Steps = 0 };
            var tree = new TreeView { ChildrenPath = "Children" };
            tree.Columns.Add(new DataGridColumn("Name") { Binding = new Binding("Name") });
            tree.Columns.Add(new DataGridColumn("Steps") { Binding = new Binding("Steps") });
            tree.ItemsSource = new[] { top, other };
            new Figure().Add(tree, new PixelPlacement(new ScottPlot.PixelRect(0, 300, 300, 0)));
            tree.Items[0].IsExpanded = true;
            tree.SortBy(tree.Columns[1], ListSortDirection.Ascending);
            Assert.Equal(new[] { "other", "top", "y", "x" }, tree.ShownItemsForTests().Select(i => i.Text));   // each branch by its values
            tree.FilterText = "deep";
            Assert.Equal(new[] { "top", "x", "deep" }, tree.ShownItemsForTests().Select(i => i.Text));   // found unread, under its parents
        }

        [Fact]
        public void Another_source_or_leaving_the_figure_lets_go_of_the_events()
        {
            var figure = new Figure();
            ObservableCollection<Run> runs = Runs(2);
            DataGrid grid = Grid(runs, figure);
            string unused = grid.Items[0].Text;   // read, so listened to
            Assert.Equal(1, Handlers(runs));
            figure.Remove(grid);
            Assert.Equal(0, Handlers(runs));
            Assert.Null(PropertyHandlers(runs[0]));
            figure.Add(grid, new PixelPlacement(new ScottPlot.PixelRect(0, 300, 300, 0)));
            Assert.Equal(1, Handlers(runs));
            grid.ItemsSource = Runs(1);
            Assert.Equal(0, Handlers(runs));
        }

        private static int Handlers(ObservableCollection<Run> c)
        {
            var field = typeof(ObservableCollection<Run>).GetField("CollectionChanged", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var d = (Delegate)field.GetValue(c);
            return d == null ? 0 : d.GetInvocationList().Length;
        }

        private static Delegate PropertyHandlers(Run r)
        {
            return (Delegate)typeof(Run).GetField("PropertyChanged", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(r);
        }

        [Fact]
        public void A_change_on_another_thread_is_applied_on_the_list_s_thread_and_never_tears_the_rows()
        {
            var figure = new Figure();
            ObservableCollection<Run> runs = Runs(10);
            DataGrid grid = Grid(runs, figure);
            object gate = new object();
            Task writer = Task.Run(() =>
            {
                for (int i = 0; i < 200; i++) lock (gate) { runs.Add(new Run { Name = "t" + i }); if (runs.Count > 50) runs.RemoveAt(0); }
            });
            while (!writer.IsCompleted)
            {
                grid.ItemsSourceApplyPendingForTests();   // the rows are made on this thread only, whatever the other does
                List<ViewItem> rows = grid.Items.ToList();
                Assert.All(rows, i => Assert.NotNull(i.DataItem));
                Assert.Equal(rows.Count, rows.Distinct().Count());
            }
            writer.Wait();
            grid.ItemsSourceApplyPendingForTests();
            Assert.Equal(runs.Count, grid.Items.Count);
            Assert.Equal(runs.Select(r => r.Name), grid.Items.Select(i => i.Text));
        }

        public sealed class Node : INotifyPropertyChanged
        {
            private ObservableCollection<Node> children = new ObservableCollection<Node>();
            public string Name { get; set; }
            public ObservableCollection<Node> Children { get { return children; } set { children = value; if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs("Children")); } }
            public event PropertyChangedEventHandler PropertyChanged;
        }

        private static TreeView Tree(object source, Figure figure)
        {
            var tree = new TreeView { ChildrenPath = "Children" };
            tree.Columns.Add(new DataGridColumn("Name") { Binding = new Binding("Name") });
            tree.ItemsSource = (System.Collections.IEnumerable)source;
            if (figure != null) figure.Add(tree, new PixelPlacement(new ScottPlot.PixelRect(0, 300, 300, 0)));
            return tree;
        }

        [Fact]
        public void An_object_changed_on_another_thread_is_read_again_on_the_list_s_thread()
        {
            ObservableCollection<Run> runs = Runs(3);
            DataGrid grid = Grid(runs, new Figure());
            Assert.Equal("10", grid.Items[1].Values[0]);   // read, so listened to
            Elsewhere(() => runs[1].Steps = 77);
            grid.ItemsSourceApplyPendingForTests();
            Assert.Equal("77", grid.Items[1].Values[0]);
        }

        [Fact]
        public void Children_set_to_another_collection_follow_it_and_the_old_one_is_let_go()
        {
            var top = new Node { Name = "top" };
            Node kept = new Node { Name = "kept" }, dropped = new Node { Name = "dropped" };
            top.Children.Add(kept);
            top.Children.Add(dropped);
            kept.Children.Add(new Node { Name = "under" });
            ObservableCollection<Node> old = top.Children;
            TreeView tree = Tree(new[] { top }, new Figure());
            tree.Items[0].IsExpanded = true;
            ViewItem keptRow = tree.ShownItemsForTests()[1];
            keptRow.IsExpanded = true;
            tree.SelectedItem = keptRow;
            string read = tree.Items[0].Text;
            top.Children = new ObservableCollection<Node> { kept, new Node { Name = "new" } };
            Assert.Equal(new[] { "top", "kept", "under", "new" }, tree.ShownItemsForTests().Select(i => i.Text));
            Assert.Same(keptRow, tree.SelectedItem);   // the same row, still open and selected
            old.Add(new Node { Name = "stale" });       // the old collection no longer speaks for the node
            Assert.Equal(new[] { "top", "kept", "under", "new" }, tree.ShownItemsForTests().Select(i => i.Text));
        }

        [Fact]
        public void Branches_read_before_stay_live_after_leaving_and_coming_back_and_an_empty_one_gets_children()
        {
            var figure = new Figure();
            var top = new Node { Name = "top" };
            top.Children.Add(new Node { Name = "leaf" });
            TreeView tree = Tree(new[] { top }, null);
            tree.Items[0].IsExpanded = true;
            tree.ShownItemsForTests();   // read before the tree is in a figure
            figure.Add(tree, new PixelPlacement(new ScottPlot.PixelRect(0, 300, 300, 0)));
            top.Children.Add(new Node { Name = "added" });
            Assert.Equal(new[] { "top", "leaf", "added" }, tree.ShownItemsForTests().Select(i => i.Text));
            figure.Remove(tree);
            figure.Add(tree, new PixelPlacement(new ScottPlot.PixelRect(0, 300, 300, 0)));
            top.Children.Add(new Node { Name = "again" });
            List<ViewItem> shown = tree.ShownItemsForTests();
            Assert.Equal(new[] { "top", "leaf", "added", "again" }, shown.Select(i => i.Text));
            ViewItem leaf = shown[1];
            Assert.False(leaf.HasChildren);
            ((Node)leaf.DataItem).Children.Add(new Node { Name = "first child" });   // drawn above, so listened to
            Assert.True(leaf.HasChildren);
        }

        [Fact]
        public void ExpandAll_reads_every_level()
        {
            var top = new Node { Name = "top" };
            var middle = new Node { Name = "middle" };
            top.Children.Add(middle);
            middle.Children.Add(new Node { Name = "bottom" });
            TreeView tree = Tree(new[] { top }, new Figure());
            tree.ExpandAll();
            Assert.Equal(new[] { "top", "middle", "bottom" }, tree.ShownItemsForTests().Select(i => i.Text));
        }

        [Fact]
        public void A_SelectedValue_set_before_its_object_is_there_is_selected_when_it_comes()
        {
            ObservableCollection<Run> runs = Runs(3);
            var grid = new DataGrid(new DataGridColumn("Name") { Binding = new Binding("Name") });
            grid.SelectedValue = runs[1];
            grid.ItemsSource = runs;
            Assert.Same(runs[1], grid.SelectedValue);
            var combo = new ComboBox { SelectedValue = runs[2] };
            combo.ItemsSource = runs;
            Assert.Same(runs[2], combo.SelectedValue);
            var late = new Run { Name = "late" };
            new Figure().Add(grid, new PixelPlacement(new ScottPlot.PixelRect(0, 300, 300, 0)));
            grid.SelectedValue = late;
            runs.Add(late);
            grid.ItemsSourceApplyPendingForTests();
            Assert.Same(late, grid.SelectedValue);
        }

        [Fact]
        public void A_choice_whose_object_goes_says_so()
        {
            var figure = new Figure();
            ObservableCollection<Run> runs = Runs(3);
            var combo = new ComboBox { ItemsSource = runs };
            var radios = new RadioGroup { ItemsSource = runs };
            foreach (Control c in new Control[] { combo, radios }) figure.Add(c, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 40, 0)));
            combo.SelectedValue = runs[2];
            radios.SelectedValue = runs[2];
            int comboEvents = 0, radioEvents = 0;
            combo.SelectionChanged += (s, e) => comboEvents++;
            radios.SelectionChanged += (s, e) => radioEvents++;
            runs.RemoveAt(2);
            Assert.Null(combo.SelectedValue);
            Assert.Equal(1, comboEvents);
            Assert.Same(runs[1], radios.SelectedValue);   // one is always chosen: the one now there, and said so
            Assert.Equal(1, radioEvents);
            radios.SelectedValue = new Run();               // not there: the choice stays
            Assert.Same(runs[1], radios.SelectedValue);
            runs.Clear();
            Assert.Equal(-1, combo.SelectedIndex);
        }
        // on a thread of its own (Task.Run(...).Wait() may run the task on the waiting thread itself)
        private static void Elsewhere(Action action)
        {
            Exception failed = null;
            var t = new Thread(() => { try { action(); } catch (Exception e) { failed = e; } });
            t.Start();
            t.Join();
            if (failed != null) throw new AggregateException(failed);
        }

        // a figure built on a thread of its own, as an application may do before handing it to a window
        private static T OnAnotherThread<T>(Func<T> make)
        {
            T made = default(T);
            var t = new Thread(() => made = make());
            t.Start();
            t.Join();
            return made;
        }

        [Fact]
        public void A_figure_built_on_one_thread_and_shown_on_another_follows_its_collection()
        {
            var names = new ObservableCollection<string> { "a", "b" };
            var list = OnAnotherThread(() =>
            {
                var l = new ListBox { ItemsSource = names };
                new Figure().Add(l, new PixelPlacement(new ScottPlot.PixelRect(0, 300, 300, 0)));
                return l;
            });
            names.Add("c");                          // on the thread that shows it
            list.ItemsSourceApplyPendingForTests();
            Assert.Equal(new[] { "a", "b", "c" }, list.Items.Select(i => i.Text));
            Elsewhere(() => names.Add("d"));  // from a worker now: shown on this thread
            list.ItemsSourceApplyPendingForTests();
            Assert.Equal(new[] { "a", "b", "c", "d" }, list.Items.Select(i => i.Text));
            var choices = new ObservableCollection<Run>(Runs(2));
            var combo = OnAnotherThread(() =>
            {
                var c = new ComboBox { ItemsSource = choices, DisplayMemberBinding = new Binding("Name") };
                new Figure().Add(c, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 40, 0)));
                return c;
            });
            choices.Add(new Run { Name = "third" });
            combo.ItemsSourceApplyPendingForTests();
            Assert.Equal(3, combo.Items.Count);
        }

        [Fact]
        public void The_host_s_thread_shows_the_figure_and_an_export_never_takes_it()
        {
            var names = new ObservableCollection<string> { "a" };
            var list = new ListBox { ItemsSource = names };
            var figure = new Figure();
            figure.Add(list, new PixelPlacement(new ScottPlot.PixelRect(0, 300, 300, 0)));
            var host = new FigureHost(figure);
            host.Tick();                             // the host's timer: this thread shows it
            Elsewhere(() =>
            {
                using (Figure.DrawingForExport()) Assert.False(figure.ClaimShowingThread());
                Assert.False(figure.ClaimShowingThread());   // nor any other thread once a host shows it
                names.Add("b");
            });
            Assert.Single(list.Items);       // nothing changed on the worker
            Assert.True(host.Tick());                // the change asked the host for a frame, on its own thread
            list.ItemsSourceApplyPendingForTests();
            Assert.Equal(new[] { "a", "b" }, list.Items.Select(i => i.Text));
        }
        [Fact]
        public void Rows_drawn_on_a_render_thread_are_read_once_and_listened_to_on_the_host_s_thread()
        {
            ObservableCollection<Run> runs = Runs(3);
            var figure = new Figure();
            DataGrid grid = Grid(runs, figure);
            var host = new FigureHost(figure);
            host.Tick();                                         // this thread shows the figure
            Elsewhere(() => { string drawn = grid.Items[1].Values[0]; });   // a render thread draws the row
            Assert.False(grid.Items[1].CellsStale);              // read once, not on every frame
            host.Tick();                                         // its object listened to here
            runs[1].Steps = 99;
            Assert.True(grid.Items[1].CellsStale);
            Assert.Equal("99", grid.Items[1].Values[0]);
        }
    }
}
