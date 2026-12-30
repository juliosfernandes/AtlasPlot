using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using Xunit;

namespace AtlasPlot.Tests
{
    /// <summary>A combo box of several choices: its check boxes, the objects chosen in a collection of yours, the box's text.</summary>
    public class ComboBoxMultipleTests
    {
        public sealed class Station
        {
            public string Name { get; set; }
            public override string ToString() { return Name; }
        }

        private static ObservableCollection<Station> Stations()
        {
            return new ObservableCollection<Station> { new Station { Name = "North" }, new Station { Name = "South" }, new Station { Name = "East" } };
        }

        [Fact]
        public void The_objects_chosen_are_those_of_a_collection_of_yours_both_ways()
        {
            var figure = new Figure();
            ObservableCollection<Station> stations = Stations();
            var chosen = new ObservableCollection<Station>();
            var combo = new ComboBox { ItemsSource = stations, DisplayMemberBinding = new Binding("Name"), SelectionMode = SelectionMode.Multiple };
            figure.Add(combo, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 30, 0)));
            combo.SelectedValues = chosen;
            int changes = 0;
            combo.SelectionChanged += (s, e) => changes++;
            chosen.Add(stations[2]);                                   // from the code: the box follows
            chosen.Add(stations[0]);
            Assert.Equal(new[] { "North", "East" }, combo.SelectedItems.ToArray());   // in the order of the options
            Assert.Equal(2, changes);
            Station east = stations[2];
            stations.RemoveAt(2);                                      // gone from the source: no longer shown chosen, still in your list
            Assert.Equal(new[] { "North" }, combo.SelectedItems.ToArray());
            Assert.Equal(2, chosen.Count);
            stations.Add(east);                                        // back: chosen again
            Assert.Equal(new[] { "North", "East" }, combo.SelectedItems.ToArray());
            Assert.Throws<System.ArgumentException>(() => combo.SelectedValues = new object[] { "North" });   // an array cannot grow
            Assert.Equal(-1, combo.SelectedIndex);                     // a single choice is not touched
        }

        [Fact]
        public void One_choice_works_as_before()
        {
            var combo = new ComboBox("Thin", "Medium", "Thick");
            Assert.Equal(SelectionMode.Single, combo.SelectionMode);
            combo.SelectedItem = "Thick";
            Assert.Equal(2, combo.SelectedIndex);
            Assert.Empty(combo.SelectedItems);
        }

        [Fact]
        public void Changes_on_another_thread_are_shown_on_the_thread_of_the_figure()
        {
            SynchronizationContext was = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);   // see ValidationTests: xunit's context runs posts anywhere
            try
            {
                var figure = new Figure();
                var combo = new ComboBox("a", "b") { SelectionMode = SelectionMode.Multiple };
                figure.Add(combo, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 30, 0)));
                var host = new FigureHost(figure);
                host.Tick();
                int changes = 0, onThread = 0;
                int main = Thread.CurrentThread.ManagedThreadId;
                combo.SelectionChanged += (s, e) => { changes++; if (Thread.CurrentThread.ManagedThreadId == main) onThread++; };
                var t = new Thread(() => combo.SelectedValues.Add("b"));
                t.Start();
                t.Join();
                Assert.Equal(0, changes);
                host.Tick();
                Assert.Equal(1, onThread);
                Assert.Equal(new[] { "b" }, combo.SelectedItems.ToArray());
            }
            finally { SynchronizationContext.SetSynchronizationContext(was); }
        }

        [Fact]
        public void Its_list_has_check_boxes_that_stay_open_and_an_item_for_all()
        {
            var figure = new Figure();
            var combo = new ComboBox("North", "South", "East") { SelectionMode = SelectionMode.Multiple, ShowsSelectAll = true };
            figure.Add(combo, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 30, 0)));
            figure.Layout(400, 300);
            ContextMenu menu = combo.Open();
            menu.PointAtChecked();                                       // on the first: all
            Assert.True(combo.IsDropDownOpen);
            Assert.Equal(4, combo.MenuItems.Count);
            Assert.True(combo.MenuItems.All(i => i.ShowsCheckBox && i.StaysOpenOnClick));
            figure.Input.Process(new KeyDown(Key.Down));                 // on North
            figure.Input.Process(new KeyDown(Key.Space));
            Assert.True(combo.IsDropDownOpen);                           // still open
            Assert.Equal(new[] { "North" }, combo.SelectedItems.ToArray());
            Assert.True(combo.MenuItems[0].IsIndeterminate);             // some, not all
            figure.Input.Process(new KeyDown(Key.Up));
            figure.Input.Process(new KeyDown(Key.Space));                // all
            Assert.Equal(3, combo.SelectedItems.Count);
            Assert.True(combo.MenuItems[0].IsChecked == true);
            figure.Input.Process(new KeyDown(Key.Space));                // none
            Assert.Empty(combo.SelectedItems);
            figure.Input.Process(new KeyDown(Key.Escape));
            Assert.False(combo.IsDropDownOpen);
            Assert.Equal("", combo.ShownChoice);
        }
        // a box made and dropped while the application keeps the collection of what is chosen
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static List<System.WeakReference> CombosDropped(ObservableCollection<object> kept)
        {
            var refs = new List<System.WeakReference>();
            for (int i = 0; i < 20; i++)
            {
                var combo = new ComboBox("a", "b") { SelectionMode = SelectionMode.Multiple, SelectedValues = kept };
                refs.Add(new System.WeakReference(combo));
            }
            return refs;
        }

        [Fact]
        public void A_collection_of_the_application_does_not_keep_the_boxes_alive()
        {
            var kept = new ObservableCollection<object>();
            List<System.WeakReference> refs = CombosDropped(kept);
            for (int i = 0; i < 3; i++) { System.GC.Collect(); System.GC.WaitForPendingFinalizers(); }
            Assert.Equal(0, refs.Count(r => r.IsAlive));
            kept.Add("a");                                              // the relays of the boxes gone let go
        }

        [Fact]
        public void Ten_thousand_options_are_chosen_and_read_quickly()
        {
            var options = Enumerable.Range(0, 10000).Select(i => "Option " + i).ToArray();
            var combo = new ComboBox(options) { SelectionMode = SelectionMode.Multiple, ShowsSelectAll = true };
            var figure = new Figure();
            figure.Add(combo, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 30, 0)));
            figure.Layout(400, 300);
            combo.Open();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            combo.MenuItems[0].Invoke();                                // all
            long all = watch.ElapsedMilliseconds;
            Assert.Equal(10000, combo.SelectedValues.Count);
            watch.Restart();
            for (int i = 0; i < 20; i++) Assert.Equal(10000, combo.SelectedItems.Count);
            long read = watch.ElapsedMilliseconds / 20;
            Assert.True(all < 500, "all checked in " + all + " ms");
            Assert.True(read < 25, "the texts chosen read in " + read + " ms");
            watch.Restart();
            for (int i = 0; i < 20; i++) using (SkiaSharp.SKImage image = figure.GetImage(400, 300, 1)) { }
            Assert.True(watch.ElapsedMilliseconds / 20 < 100, "drawn in " + watch.ElapsedMilliseconds / 20 + " ms");
            watch.Restart();
            combo.MenuItems[0].Invoke();                                // none
            Assert.True(watch.ElapsedMilliseconds < 500, "none in " + watch.ElapsedMilliseconds + " ms");
            Assert.Empty(combo.SelectedValues.Cast<object>());
        }
    }
}
