using System.Collections.Generic;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity.UserActions;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Cookbook
{
    // THROWAWAY (branch controls-5-shots): pictures of a cell and of a field in tip mode with an error
    [CookbookPart(99, "shot", "lists")]
    public static class StageFiveShots
    {
        private static Pixel Center(ScottPlot.PixelRect r) { return new Pixel((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2); }

        [Recipe("Shot: a cell with an error", "A cell edit refused: the object keeps its value, the cell shows a border, an icon and the message in a tip under the pointer.")]
        public static void ShotCellError(Figure figure)
        {
            var runs = new List<SampleRun> { new SampleRun("coarse", 400, 0.08), new SampleRun("medium", 1200, 0.02), new SampleRun("fine", 3200, 0.004), new SampleRun("finest", 9000, 0.001) };
            var grid = new DataGrid(
                new DataGridTextColumn("Run", 120) { Binding = new Binding("Name"), IsReadOnly = true },
                new DataGridNumericColumn("Steps", 110) { Binding = new Binding("Steps"), Minimum = 0 },
                new DataGridNumericColumn("Error", 110) { Binding = new Binding("Error"), DecimalPlaces = 3 },
                new DataGridDateColumn("Started", 0) { Binding = new Binding("Started") });
            grid.ItemsSource = runs;
            figure.Add(grid, new FigureRect(0.02, 0.02, 0.96, 0.7));
            figure.Layout(640, 480);
            grid.BeginEdit(grid.Items[1], 1);
            foreach (char c in "lots") figure.Input.Process(new TextInput(c.ToString()));
            figure.Input.Process(new MouseMove(new Pixel(600, 460)));
            grid.SelectedItem = grid.Items[1];
            grid.Focus();   // left: the cell keeps 1200 and says so; with the keyboard, its tip
            figure.Layout(640, 480);
        }

        [Recipe("Shot: a field with its error in a tip", "ErrorDisplay.Tip: a border and an icon in the field, the message in a tip while it has the keyboard.")]
        public static void ShotFieldTip(Figure figure)
        {
            var name = new TextBox("Name") { Text = "Ana" };
            var postal = new TextBox("Postal code") { Pattern = @"\d{5}-\d{3}", PatternMessage = "Write it as 12345-678", ErrorDisplay = ErrorDisplay.Tip };
            var below = new TextBox("Phone") { Pattern = @"\(\d{2}\) \d{4,5}-\d{4}", PatternMessage = "Write it as (11) 91234-5678: a field narrower than its message wraps it at its width" };
            var form = new StackPanel { Spacing = 8, Margin = new Thickness(16), Width = 260, HorizontalAlignment = HorizontalAlignment.Left };
            form.Add(name);
            form.Add(below);
            form.Add(postal);
            figure.Content = form;
            figure.Layout(640, 480);
            below.Text = "11 912";
            below.Focus();
            postal.Text = "1234";
            postal.Focus();
            name.Focus();
            postal.Focus();
            figure.Layout(640, 480);
        }
    }
}
