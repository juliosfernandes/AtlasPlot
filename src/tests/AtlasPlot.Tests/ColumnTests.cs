using System.ComponentModel;
using System.Linq;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity.UserActions;
using Xunit;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Tests
{
    /// <summary>The columns of a list or a tree: sorted, put in another order, hidden, fitted to their content.</summary>
    public class ColumnTests
    {
        private static void Draw(Figure figure) { figure.GetImage(500, 300, 1).Dispose(); }

        private static ListBox List(Figure figure)
        {
            var list = new ListBox();
            list.Columns.Add(new DataGridColumn("Name", 150));
            list.Columns.Add(new DataGridColumn("Value", 90, alignRight: true));
            list.Columns.Add(new DataGridColumn("Unit", 80));
            list.Add("Pressure", "1013", "hPa");
            list.Add("Altitude", "9", "m");
            list.Add("Speed", "120", "km/h");
            figure.Add(list, new PixelPlacement(new ScottPlot.PixelRect(0, 480, 280, 0)));
            Draw(figure);
            return list;
        }

        private static float HeaderY(ListBox list) { return list.LastRect.Top + 10; }

        private static void Click(Figure figure, Pixel at)
        {
            figure.Input.Process(new LeftMouseDown(at));
            figure.Input.Process(new LeftMouseUp(at));
            Draw(figure);
        }

        // the texts of the first column, top to bottom
        private static string[] Shown(ItemsControl list)
        {
            return list.AllItems.Where(i => list.CellRect(i, 0).Height > 0).OrderBy(i => list.CellRect(i, 0).Top).Select(i => i.Text).ToArray();
        }

        [Fact]
        public void HeaderClickSortsNumbersAsNumbersThenBackAndOff()
        {
            var figure = new Figure();
            ListBox list = List(figure);
            var header = new Pixel(list.CellRect(list.Items[0], 1).Left + 20, HeaderY(list));

            Click(figure, header);
            Assert.Equal(ListSortDirection.Ascending, list.Columns[1].SortDirection);
            Assert.Equal(new[] { "Altitude", "Speed", "Pressure" }, Shown(list));   // 9 < 120 < 1013, not as texts
            Assert.Equal("Pressure", list.Items[0].Text);                         // Items keeps its order

            System.Threading.Thread.Sleep(500);   // not a double click
            Click(figure, header);
            Assert.Equal(new[] { "Pressure", "Speed", "Altitude" }, Shown(list));

            System.Threading.Thread.Sleep(500);
            Click(figure, header);
            Assert.Null(list.Columns[1].SortDirection);
            Assert.Equal(new[] { "Pressure", "Altitude", "Speed" }, Shown(list));
        }

        [Fact]
        public void TreeSortsEachLevelUnderItsParent()
        {
            var figure = new Figure();
            var tree = new TreeView();
            tree.Columns.Add(new DataGridColumn("Name", 200));
            ViewItem b = tree.Add("b"), a = tree.Add("a");
            b.Add("b2"); b.Add("b1");
            a.Add("a1");
            a.IsExpanded = b.IsExpanded = true;
            figure.Add(tree, new PixelPlacement(new ScottPlot.PixelRect(0, 300, 280, 0)));
            Draw(figure);

            tree.SortBy(tree.Columns[0], ListSortDirection.Ascending);
            Draw(figure);
            Assert.Equal(new[] { "a", "a1", "b", "b1", "b2" }, Shown(tree));
            Assert.Equal("b", tree.Items[0].Text);
            Assert.Equal("b2", b.Items[0].Text);
        }

        [Fact]
        public void SortingHandledLeavesTheOrderToTheApplication()
        {
            var figure = new Figure();
            ListBox list = List(figure);
            list.Sorting += (s, e) => e.Handled = true;
            Click(figure, new Pixel(list.CellRect(list.Items[0], 1).Left + 20, HeaderY(list)));
            Assert.Equal(ListSortDirection.Ascending, list.Columns[1].SortDirection);   // the arrow shows
            Assert.Equal(new[] { "Pressure", "Altitude", "Speed" }, Shown(list));
        }

        [Fact]
        public void DraggingAHeaderPutsTheColumnElsewhereAndTheFirstStaysFirst()
        {
            var figure = new Figure();
            ListBox list = List(figure);
            int reordered = 0;
            list.ColumnReordered += (s, e) => reordered++;
            ViewItem item = list.Items[0];
            float unitLeft = list.CellRect(item, 2).Left, valueLeft = list.CellRect(item, 1).Left;

            var from = new Pixel(list.CellRect(item, 2).Left + 30, HeaderY(list));
            figure.Input.Process(new LeftMouseDown(from));
            figure.Input.Process(new MouseMove(new Pixel(valueLeft + 30, from.Y)));
            figure.Input.Process(new MouseMove(new Pixel(valueLeft + 10, from.Y)));
            figure.Input.Process(new LeftMouseUp(new Pixel(valueLeft + 10, from.Y)));
            Draw(figure);

            Assert.Equal(1, reordered);
            Assert.True(list.CellRect(item, 2).Left < list.CellRect(item, 1).Left);
            Assert.Equal(valueLeft, list.CellRect(item, 2).Left, 1);
            Assert.Null(list.Columns[1].SortDirection);   // a drag does not sort

            // the first column cannot be dragged away
            float firstLeft = list.CellRect(item, 0).Left;
            from = new Pixel(list.CellRect(item, 0).Left + 30, HeaderY(list));
            figure.Input.Process(new LeftMouseDown(from));
            figure.Input.Process(new MouseMove(new Pixel(unitLeft + 60, from.Y)));
            figure.Input.Process(new LeftMouseUp(new Pixel(unitLeft + 60, from.Y)));
            Draw(figure);
            Assert.Equal(firstLeft, list.CellRect(item, 0).Left, 1);
            Assert.Equal(1, reordered);
        }

        [Fact]
        public void HeaderRectsFollowTheOrderShown()
        {
            var figure = new Figure();
            ListBox list = List(figure);
            var name = list.ColumnHeaderRect(list.Columns[0]);
            var value = list.ColumnHeaderRect(list.Columns[1]);
            Assert.Equal(150, name.Width, 1);
            Assert.Equal(name.Right, value.Left, 1);
            Assert.True(name.Height > 10 && name.Top <= list.LastRect.Top + 1);
            list.Columns[1].IsVisible = false;
            Draw(figure);
            Assert.Equal(0, list.ColumnHeaderRect(list.Columns[1]).Width);
            Assert.Equal(name.Right, list.ColumnHeaderRect(list.Columns[2]).Left, 1);
        }

        [Fact]
        public void HiddenColumnHasNoCellAndTheOthersCloseUp()
        {
            var figure = new Figure();
            ListBox list = List(figure);
            ViewItem item = list.Items[0];
            float valueLeft = list.CellRect(item, 1).Left;
            list.Columns[1].IsVisible = false;
            Draw(figure);
            Assert.Equal(0, list.CellRect(item, 1).Width);
            Assert.Equal(valueLeft, list.CellRect(item, 2).Left, 1);

            list.Columns[0].IsVisible = false;   // the first always shows
            Draw(figure);
            Assert.True(list.CellRect(item, 0).Width > 0);
        }

        [Fact]
        public void DoubleClickOnALineFitsTheColumnAndResetPutsItBack()
        {
            var figure = new Figure();
            ListBox list = List(figure);
            ViewItem item = list.Items[0];
            var line = new Pixel(list.CellRect(item, 1).Left, HeaderY(list));
            Click(figure, line);
            Click(figure, line);
            float fitted = list.Columns[0].Width;
            Assert.True(fitted < 150 && fitted > 50, "fitted to " + fitted);

            list.Columns[2].DisplayIndex = 1;
            list.Columns[1].IsVisible = false;
            list.SortBy(list.Columns[1], ListSortDirection.Descending);
            list.ResetColumns();
            Assert.Equal(150, list.Columns[0].Width);
            Assert.True(list.Columns.All(c => c.IsVisible && c.DisplayIndex == -1 && c.SortDirection == null));
        }
    }
}
