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
        public void WithoutHeadersTheRowsStartAtTheTop()
        {
            var figure = new Figure();
            ListBox list = List(figure);
            float withHeader = list.CellRect(list.Items[0], 0).Top;
            list.HeadersVisibility = DataGridHeadersVisibility.None;
            Draw(figure);
            Assert.True(list.CellRect(list.Items[0], 0).Top < withHeader - 10);
            Assert.Equal(0, list.ColumnHeaderRect(list.Columns[0]).Height);
            Click(figure, new Pixel(list.CellRect(list.Items[1], 1).Left + 20, list.CellRect(list.Items[0], 0).Top + 5));
            Assert.Null(list.Columns[1].SortDirection);   // a click on the first row selects it, no header to sort
            Assert.True(list.Items[0].IsSelected);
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

        private static ListBox People(Figure figure)
        {
            var list = new ListBox();
            list.Columns.Add(new DataGridColumn("Name", 150));
            list.Columns.Add(new DataGridColumn("Team", 90));
            list.Columns.Add(new DataGridColumn("Age", 80, alignRight: true));
            list.Add("Ana", "B", "31");
            list.Add("Bia", "A", "40");
            list.Add("Caio", "B", "25");
            list.Add("Davi", "A", "22");
            figure.Add(list, new PixelPlacement(new ScottPlot.PixelRect(0, 480, 280, 0)));
            Draw(figure);
            return list;
        }

        private static void ShiftClick(Figure figure, Pixel at)
        {
            figure.Input.Process(new KeyDown(AtlasPlot.Interactivity.Key.Shift));
            Click(figure, at);
            figure.Input.Process(new KeyUp(AtlasPlot.Interactivity.Key.Shift));
        }

        [Fact]
        public void ShiftClickSortsByASecondColumn()
        {
            var figure = new Figure();
            ListBox list = People(figure);
            ViewItem first = list.Items[0];
            var team = new Pixel(list.CellRect(first, 1).Left + 20, HeaderY(list));
            var age = new Pixel(list.CellRect(first, 2).Left + 20, HeaderY(list));
            Click(figure, team);
            System.Threading.Thread.Sleep(500);
            ShiftClick(figure, age);
            Assert.Equal(new[] { list.Columns[1], list.Columns[2] }, list.SortColumns);
            Assert.Equal(new[] { "Davi", "Bia", "Caio", "Ana" }, Shown(list));   // by team, then by age

            System.Threading.Thread.Sleep(500);
            ShiftClick(figure, new Pixel(list.CellRect(first, 2).Left + 20, HeaderY(list)));   // the second one turns descending
            Assert.Equal(new[] { "Bia", "Davi", "Ana", "Caio" }, Shown(list));

            System.Threading.Thread.Sleep(500);
            Click(figure, new Pixel(list.CellRect(first, 2).Left + 20, HeaderY(list)));         // a click alone: only that one
            Assert.Equal(new[] { list.Columns[2] }, list.SortColumns);
            Assert.Null(list.Columns[1].SortDirection);
            Assert.Equal(new[] { "Davi", "Caio", "Ana", "Bia" }, Shown(list));
        }

        [Fact]
        public void FilterTextShowsTheMatchingRowsAndKeepsItems()
        {
            var figure = new Figure();
            ListBox list = People(figure);
            list.FilterText = "a";
            Draw(figure);
            Assert.Equal(new[] { "Ana", "Bia", "Caio", "Davi" }, Shown(list));   // every name has an a
            list.FilterText = "B";
            Draw(figure);
            Assert.Equal(new[] { "Ana", "Bia", "Caio" }, Shown(list));           // Bia, and the team B
            list.Filter = item => item.Values[1] == "22";
            Draw(figure);
            Assert.Equal(new[] { "Davi" }, Shown(list));
            Assert.Null(list.FilterText);
            list.FilterText = "";
            Draw(figure);
            Assert.Equal(4, Shown(list).Length);
            Assert.Equal(4, list.Items.Count);
        }

        [Fact]
        public void FilteredTreeOpensThePathToAMatch()
        {
            var figure = new Figure();
            var tree = new TreeView();
            tree.Columns.Add(new DataGridColumn("Name", 200));
            ViewItem src = tree.Add("src"), docs = tree.Add("docs");
            ViewItem controls = src.Add("Controls");
            controls.Add("ListBox.cs");
            controls.Add("Button.cs");
            docs.Add("list.md");
            figure.Add(tree, new PixelPlacement(new ScottPlot.PixelRect(0, 300, 280, 0)));
            Draw(figure);
            Assert.Equal(new[] { "src", "docs" }, Shown(tree));

            tree.FilterText = "button";
            Draw(figure);
            Assert.Equal(new[] { "src", "Controls", "Button.cs" }, Shown(tree));
            Assert.False(src.IsExpanded);   // opened only while filtered

            tree.FilterText = "controls";   // a node that matches: its children as usual (closed)
            Draw(figure);
            Assert.Equal(new[] { "src", "Controls" }, Shown(tree));
            tree.FilterText = null;
            Draw(figure);
            Assert.Equal(new[] { "src", "docs" }, Shown(tree));
        }

        [Fact]
        public void LayoutIsSavedAndRestoredByHeader()
        {
            var figure = new Figure();
            ListBox list = People(figure);
            int changed = 0;
            list.ColumnLayoutChanged += (s, e) => changed++;
            list.Columns[0].Width = 120;
            list.Columns[2].DisplayIndex = 1;
            list.Columns[1].IsVisible = false;
            list.SortBy(list.Columns[2], ListSortDirection.Descending);
            list.SortBy(list.Columns[0], ListSortDirection.Ascending, true);
            string saved = list.SaveColumnLayout();

            var figure2 = new Figure();
            ListBox other = People(figure2);
            other.Columns.Insert(1, new DataGridColumn("New", 50));   // a column added since: kept as it is
            Assert.True(other.RestoreColumnLayout(saved));
            Draw(figure2);
            Assert.Equal(120, other.Columns[0].Width);
            Assert.False(other.Columns[2].IsVisible);
            Assert.Equal(1, other.Columns[3].DisplayIndex);
            Assert.True(other.Columns[1].IsVisible);
            Assert.Equal(new[] { other.Columns[3], other.Columns[0] }, other.SortColumns);
            Assert.Equal(ListSortDirection.Descending, other.Columns[3].SortDirection);
            Assert.Equal(saved.Replace(";", ""), other.SaveColumnLayout().Replace("New:50:-1:1:;", "").Replace(";", ""));

            Assert.False(other.RestoreColumnLayout("nonsense"));
            Assert.Equal(120, other.Columns[0].Width);

            Click(figure, new Pixel(list.CellRect(list.Items[0], 0).Left + 20, HeaderY(list)));
            Assert.Equal(1, changed);   // a click on a header changed the sort
        }
    }
}
