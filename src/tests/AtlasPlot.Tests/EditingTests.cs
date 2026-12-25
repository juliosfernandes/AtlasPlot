using System;
using System.Globalization;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using Xunit;
using Color = ScottPlot.Color;
using Key = AtlasPlot.Interactivity.Key;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Tests
{
    /// <summary>What is typed in the controls: the number of a NumericUpDown, undo in a TextBox, a cell of a grid.</summary>
    public class EditingTests
    {
        private static void Draw(Figure figure) { figure.GetImage(400, 300, 1).Dispose(); }

        private static void Type(Figure figure, string text)
        {
            foreach (char c in text)
            {
                figure.Input.Process(new KeyDown(Key.Character(c)));
                figure.Input.Process(new TextInput(c.ToString()));
                figure.Input.Process(new KeyUp(Key.Character(c)));
            }
        }

        private static void Press(Figure figure, Key key, bool ctrl = false, bool shift = false)
        {
            if (ctrl) figure.Input.Process(new KeyDown(Key.Control));
            if (shift) figure.Input.Process(new KeyDown(Key.Shift));
            figure.Input.Process(new KeyDown(key));
            figure.Input.Process(new KeyUp(key));
            if (shift) figure.Input.Process(new KeyUp(Key.Shift));
            if (ctrl) figure.Input.Process(new KeyUp(Key.Control));
        }

        private static NumericUpDown Number(Figure figure, double value = 1)
        {
            var box = figure.Add(new NumericUpDown(null, value, -100, 5000, 0.5), new PixelPlacement(new ScottPlot.PixelRect(10, 130, 40, 10)));
            Draw(figure);
            return box;
        }

        private static void In(string culture, Action action)
        {
            CultureInfo before = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            try { action(); }
            finally { CultureInfo.CurrentCulture = before; }
        }

        [Theory]
        [InlineData("pt-BR", "2,75", 2.75)]
        [InlineData("pt-BR", "2.75", 2.75)]
        [InlineData("pt-BR", "1.234,5", 1234.5)]
        [InlineData("en-US", "1,234.5", 1234.5)]
        [InlineData("en-US", "-3", -3)]
        [InlineData("en-US", "1e3", 1000)]
        [InlineData("en-US", "99999", 5000)]
        [InlineData("en-US", "2x", 1)]
        public void A_number_can_be_typed(string culture, string text, double expected)
        {
            In(culture, () =>
            {
                var figure = new Figure();
                NumericUpDown box = Number(figure);
                box.Focus();
                Type(figure, text);
                Assert.True(box.IsEditing);
                Assert.Equal(1, box.Value);   // not before Enter
                Press(figure, Key.Enter);
                Assert.False(box.IsEditing);
                Assert.Equal(expected, box.Value, 9);
                Assert.True(box.IsFocused);
                Draw(figure);
            });
        }

        [Fact]
        public void A_click_on_the_number_edits_it_and_a_drag_does_not()
        {
            var figure = new Figure();
            NumericUpDown box = Number(figure);
            var at = new Pixel(40, 25);
            figure.Input.Process(new LeftMouseDown(at));
            figure.Input.Process(new LeftMouseUp(at));
            Assert.True(box.IsEditing);
            Type(figure, "7");   // over the text selected
            Draw(figure);
            figure.Input.Process(new LeftMouseDown(new Pixel(300, 200)));   // elsewhere: kept
            figure.Input.Process(new LeftMouseUp(new Pixel(300, 200)));
            Assert.False(box.IsEditing);
            Assert.Equal(7, box.Value);
            Draw(figure);

            figure.Input.Process(new LeftMouseDown(at));
            figure.Input.Process(new MouseMove(new Pixel(64, 25)));
            figure.Input.Process(new LeftMouseUp(new Pixel(64, 25)));
            Assert.False(box.IsEditing);
            Assert.Equal(9, box.Value);
        }

        [Fact]
        public void An_arrow_takes_what_was_typed_and_steps_it()
        {
            var figure = new Figure();
            NumericUpDown box = Number(figure);
            box.Focus();
            Type(figure, "20");
            Draw(figure);
            var up = new Pixel(122, 17);
            figure.Input.Process(new LeftMouseDown(up));
            figure.Input.Process(new LeftMouseUp(up));
            Assert.Equal(20.5, box.Value);
            Assert.False(box.IsEditing);
            box.BeginEdit();
            Type(figure, "30");
            Press(figure, Key.Down);
            Assert.Equal(29.5, box.Value);
            Assert.True(box.IsEditing);
        }

        [Fact]
        public void Escape_and_no_change_leave_the_number()
        {
            var figure = new Figure();
            NumericUpDown box = Number(figure, 1.0 / 3);
            double value = box.Value;
            box.BeginEdit();
            Press(figure, Key.Enter);
            Assert.Equal(value, box.Value);
            box.BeginEdit();
            Type(figure, "8");
            Press(figure, Key.Escape);
            Assert.False(box.IsEditing);
            Assert.Equal(value, box.Value);
            box.BeginEdit();
            figure.Remove(box);
            Draw(figure);
        }

        [Fact]
        public void The_unit_and_a_percentage_are_understood()
        {
            var figure = new Figure();
            NumericUpDown box = Number(figure);
            box.Unit = " cm";
            box.Focus();
            Type(figure, "12 cm");
            Press(figure, Key.Enter);
            Assert.Equal(12, box.Value);
            box.Unit = null;
            box.Increment = 0.01;
            box.FormatString = "0%";
            Type(figure, "50");
            Press(figure, Key.Enter);
            Assert.Equal(0.5, box.Value, 9);
        }

        [Fact]
        public void A_text_box_undoes_and_redoes()
        {
            var figure = new Figure();
            var box = figure.Add(new TextBox(null, "one"));
            Draw(figure);
            box.Focus();
            Type(figure, " two three");
            Press(figure, Key.Character('Z'), ctrl: true);
            Assert.Equal("one two", box.Text);
            Press(figure, Key.Character('Z'), ctrl: true);
            Assert.Equal("one", box.Text);
            Assert.False(box.CanUndo);
            Press(figure, Key.Character('Y'), ctrl: true);
            Press(figure, Key.Character('Z'), ctrl: true, shift: true);
            Assert.Equal("one two three", box.Text);
            Press(figure, Key.Back, ctrl: true);
            Assert.Equal("one two ", box.Text);
            box.Undo();
            Assert.Equal("one two three", box.Text);
            Assert.Equal(13, box.CaretIndex);
            Assert.Equal("", box.SelectedText);
            Type(figure, "!");
            Assert.False(box.CanRedo);
            box.Text = "new";
            Assert.False(box.CanUndo);
        }

        [Fact]
        public void The_editor_of_a_grid_has_its_colors_and_Escape_keeps_the_old_text()
        {
            var figure = new Figure { Theme = Theme.Dark() };
            var grid = figure.Add(new DataGrid(new DataGridColumn("Name")));
            grid.Items.Add(new ListBoxItem("a"));
            Draw(figure);
            grid.BeginEdit(grid.Items[0], 0);
            var editor = (TextBox)figure.Input.KeyboardFocus;
            Assert.Equal(grid.Style.FillColor, editor.Style.FillColor);
            Assert.Equal(grid.Style.TextColor, editor.Style.TextColor);
            Type(figure, "b");
            Press(figure, Key.Escape);
            Assert.False(grid.IsEditing);
            Assert.Equal("a", grid.Items[0].Text);
            grid.BeginEdit(grid.Items[0], 0);
            Type(figure, "b");
            Press(figure, Key.Enter);
            Assert.Equal("b", grid.Items[0].Text);
        }

        [Fact]
        public void The_presets_follow_a_dark_theme_where_no_color_was_given()
        {
            Theme dark = Theme.Dark();
            foreach (SliderStyle s in new[] { SliderStyle.Modern(), SliderStyle.Material(), SliderStyle.Minimal(), SliderStyle.Bar() })
            {
                Assert.Equal(new Color(36, 36, 36), s.LabelColor);
                Assert.Equal(dark.Text, s.In(dark).LabelColor);
                Assert.Equal(dark.MutedText, s.In(dark).ValueColor);
            }
            Assert.Equal(dark.Text, SliderStyle.Minimal().In(dark).ThumbColor);
            var red = new Color(200, 0, 0);
            Assert.Equal(red, SliderStyle.Minimal(red).In(dark).FillColor);
            Assert.Equal(dark.MutedText, ProgressStyle.Ring().In(dark).TextColor);
            Assert.Equal(dark.Text, ToggleStyle.Ios().In(dark).LabelColor);
            Assert.Equal(dark.Text, RadioStyle.Light(red).In(dark).LabelColor);
            var own = new SliderStyle { LabelColor = red };
            Assert.Equal(red, own.In(dark).LabelColor);
            Assert.Same(own, own.In(null));
        }
    }
}
