// Drag and drop in the figure: lists and trees reordered, moved and copied, a drop refused, Esc, a finger, a drag of
// one's own, routed events bubbling up through containers. The exit code is the number of failures.
using System;
using System.Linq;
using System.Threading.Tasks;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Benchmark
{
    internal static class DragDropTests
    {
        private static int failed;

        public static int Run()
        {
            Test("reorder a list", Reorder);
            Test("copy to another list with Ctrl", CopyWithControl);
            Test("move from a list into a tree node", ListIntoTree);
            Test("a node cannot go into its child", NodeIntoItself);
            Test("Esc cancels", Escape);
            Test("a drop refused", Refused);
            Test("a finger scrolls, it does not drag", Finger);
            Test("a drag of one's own", OwnDrag);
            Test("routed events bubble", Bubbling);
            Console.WriteLine(failed == 0 ? "drag and drop: all passed" : "drag and drop: " + failed + " failed");
            return failed;
        }

        private static void Test(string name, Action test)
        {
            try { test(); Console.WriteLine("ok    " + name); }
            catch (Exception ex) { failed++; Console.WriteLine("FAIL  " + name + ": " + ex.Message); }
        }

        private static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

        private static Figure NewFigure()
        {
            var figure = new Figure();
            figure.Input.SetSize(800, 600);
            return figure;
        }

        private static string Texts(System.Collections.Generic.IEnumerable<ViewItem> items) { return string.Join(",", items.Select(i => i.Text)); }

        // press on from, move past the threshold and to the target, release (with a key held)
        private static void Drag(Figure figure, Pixel from, Pixel to, Key key = null)
        {
            UserInputProcessor input = figure.Input;
            input.Process(new MouseMove(from));
            if (key != null) input.Process(new KeyDown(key));
            input.Process(new LeftMouseDown(from));
            input.Process(new MouseMove(new Pixel(from.X + 10, from.Y + 10)));
            input.Process(new MouseMove(to));
            input.Process(new LeftMouseUp(to));
            if (key != null) input.Process(new KeyUp(key));
        }

        private static ListBox List(Figure figure, FigureRect where, params string[] texts)
        {
            var list = new ListBox { CanDragItems = true };
            foreach (string t in texts) list.Add(t);
            DragDrop.SetAllowDrop(list, true);
            figure.Add(list, where);
            return list;
        }

        private static void Layout(Figure figure) { figure.Input.Process(new MouseMove(new Pixel(1, 1))); }

        private static void Reorder()
        {
            Figure figure = NewFigure();
            ListBox list = List(figure, new FigureRect(0.1, 0.1, 0.4, 0.6), "A", "B", "C", "D", "E");
            ItemsDroppedEventArgs dropped = null;
            list.ItemsDropped += (s, e) => dropped = e;
            Layout(figure);
            ScottPlot.PixelRect d = list.ItemRect(list.Items[3]), b = list.ItemRect(list.Items[1]);
            Drag(figure, d.Center, new Pixel(b.Center.X, b.Top + 3));
            Check(Texts(list.Items) == "A,D,B,C,E", "order " + Texts(list.Items));
            Check(dropped != null && dropped.Effect == DragDropEffects.Move && dropped.Location.Index == 1, "ItemsDropped");
            Check(figure.Input.DragSession == null && !figure.Elements.Any(e => e.GetType().Name == "DragGhost"), "the drag ended");
        }

        private static void CopyWithControl()
        {
            Figure figure = NewFigure();
            ListBox a = List(figure, new FigureRect(0.05, 0.1, 0.4, 0.6), "A", "B");
            ListBox b = List(figure, new FigureRect(0.55, 0.1, 0.4, 0.6), "X");
            Layout(figure);
            ScottPlot.PixelRect x = b.ItemRect(b.Items[0]);
            Drag(figure, a.ItemRect(a.Items[0]).Center, new Pixel(x.Center.X, x.Bottom - 3), Key.Control);
            Check(Texts(a.Items) == "A,B", "the source kept its rows: " + Texts(a.Items));
            Check(Texts(b.Items) == "X,A" && b.Items[1] != a.Items[0], "a copy after X: " + Texts(b.Items));
        }

        private static void ListIntoTree()
        {
            Figure figure = NewFigure();
            ListBox files = List(figure, new FigureRect(0.05, 0.1, 0.4, 0.6), "Report", "Photo");
            var tree = new TreeView();
            ViewItem docs = tree.Add("Documents");
            docs.Add("Letter");
            tree.Add("Music");
            DragDrop.SetAllowDrop(tree, true);
            figure.Add(tree, new FigureRect(0.55, 0.1, 0.4, 0.6));
            Layout(figure);
            Drag(figure, files.ItemRect(files.Items[0]).Center, tree.ItemRect(docs).Center);
            Check(Texts(files.Items) == "Photo", "the source lost it: " + Texts(files.Items));
            Check(Texts(docs.Items) == "Letter,Report" && docs.IsExpanded, "inside the node: " + Texts(docs.Items));
        }

        private static void NodeIntoItself()
        {
            Figure figure = NewFigure();
            var tree = new TreeView { CanDragItems = true };
            ViewItem docs = tree.Add("Documents");
            ViewItem letters = docs.Add("Letters");
            docs.IsExpanded = true;
            DragDrop.SetAllowDrop(tree, true);
            figure.Add(tree, new FigureRect(0.1, 0.1, 0.5, 0.6));
            Layout(figure);
            Drag(figure, tree.ItemRect(docs).Center, tree.ItemRect(letters).Center);
            Check(tree.Items.Count == 1 && docs.Items.Count == 1 && letters.Items.Count == 0, "nothing moved");
        }

        private static void Escape()
        {
            Figure figure = NewFigure();
            ListBox list = List(figure, new FigureRect(0.1, 0.1, 0.4, 0.6), "A", "B", "C");
            Layout(figure);
            ScottPlot.PixelRect a = list.ItemRect(list.Items[0]), c = list.ItemRect(list.Items[2]);
            UserInputProcessor input = figure.Input;
            input.Process(new LeftMouseDown(a.Center));
            input.Process(new MouseMove(new Pixel(a.Center.X, a.Center.Y + 10)));
            input.Process(new MouseMove(new Pixel(c.Center.X, c.Bottom - 2)));
            Check(input.DragSession != null, "dragging");
            input.Process(new KeyDown(Key.Escape));
            input.Process(new LeftMouseUp(c.Center));
            Check(input.DragSession == null && Texts(list.Items) == "A,B,C", "cancelled: " + Texts(list.Items));
        }

        private static void Refused()
        {
            Figure figure = NewFigure();
            ListBox a = List(figure, new FigureRect(0.05, 0.1, 0.4, 0.6), "A", "B");
            ListBox b = List(figure, new FigureRect(0.55, 0.1, 0.4, 0.6), "X");
            b.AddHandler(DragDrop.DragOverEvent, (s, e) => { e.DragEffects = DragDropEffects.None; e.Handled = true; });
            Layout(figure);
            Drag(figure, a.ItemRect(a.Items[0]).Center, b.ItemRect(b.Items[0]).Center);
            Check(Texts(a.Items) == "A,B" && Texts(b.Items) == "X", "refused: " + Texts(a.Items) + " / " + Texts(b.Items));
        }

        private static void Finger()
        {
            Figure figure = NewFigure();
            ListBox list = List(figure, new FigureRect(0.1, 0.1, 0.4, 0.3), Enumerable.Range(1, 40).Select(i => "Row " + i).ToArray());
            Layout(figure);
            ScottPlot.PixelRect r = list.ItemRect(list.Items[2]);
            UserInputProcessor input = figure.Input;
            input.IsTouch = true;
            input.Process(new LeftMouseDown(r.Center));
            input.Process(new MouseMove(new Pixel(r.Center.X, r.Center.Y - 30)));
            input.Process(new MouseMove(new Pixel(r.Center.X, r.Center.Y - 60)));
            Check(input.DragSession == null, "no drag with a finger");
            input.Process(new LeftMouseUp(new Pixel(r.Center.X, r.Center.Y - 60)));
            input.IsTouch = false;
            Check(list.ScrollOffset > 0, "it scrolled");
        }

        private static void OwnDrag()
        {
            Figure figure = NewFigure();
            Axes2D axes = figure.AddAxes2D();
            string got = null;
            DragDrop.SetAllowDrop(axes, true);
            axes.AddHandler(DragDrop.DragOverEvent, (s, e) => e.DragEffects = e.Data.Contains(DataFormats.Text) ? DragDropEffects.Copy : DragDropEffects.None);
            axes.AddHandler(DragDrop.DropEvent, (s, e) => got = e.Data.GetText());
            var chip = new Button("chip");
            figure.Add(chip, new FigureRect(0.05, 0.05, 0.15, 0.08));
            Task<DragDropEffects> result = null;
            chip.PointerMoved += (s, e) =>
            {
                if (!e.GetCurrentPoint(chip).Properties.IsLeftButtonPressed || result != null) return;
                var data = new DataObject();
                data.Set(DataFormats.Text, "hello");
                result = DragDrop.DoDragDrop(e, data, DragDropEffects.Copy | DragDropEffects.Move);
            };
            Layout(figure);
            Drag(figure, chip.LastRect.Center, new Pixel(400, 350));
            Check(got == "hello", "dropped on the axes: " + got);
            Check(result != null && result.Wait(1000) && result.Result == DragDropEffects.Copy, "the task says Copy");
            Check(!chip.IsPressed, "the button let go");
        }

        private static void Bubbling()
        {
            Figure figure = NewFigure();
            var panel = new StackPanel();
            var button = new Button("in a panel");
            panel.Children.Add(button);
            figure.Add(panel, new FigureRect(0.1, 0.1, 0.4, 0.4));
            int heard = 0;
            FigureElement source = null;
            panel.PointerPressed += (s, e) => { heard++; source = e.Source; };
            Layout(figure);
            figure.Input.Process(new LeftMouseDown(button.LastRect.Center));
            figure.Input.Process(new LeftMouseUp(button.LastRect.Center));
            Check(heard == 1 && source == button, "the panel heard the press on its button (" + heard + ")");
        }
    }
}
