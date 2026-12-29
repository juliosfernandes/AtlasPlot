using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AtlasPlot.Controls;
using Xunit;
using Color = ScottPlot.Color;

namespace AtlasPlot.Tests
{
    /// <summary>The look the controls are made with is the light theme's: a theme changes only what still has it.</summary>
    public class ThemeTests
    {
        private static IEnumerable<FigureElement> Controls()
        {
            var axes = new Axes3D();
            return new FigureElement[]
            {
                new Button("a"), new DropDownButton("a"), new ComboBox("a", "b"), new CalendarDatePicker(), new TextBox("a"), new AutoCompleteBox(), new TextArea(),
                new NumericUpDown("a"), new ColorPicker(), new ColorView(), new Calendar(), new ToggleSwitch("a"), new CheckBox("a"), new Slider("a"), new RangeSlider("a"),
                new SegmentedControl("a", "b"), new RadioButton("a"), new RadioGroup("a", "b"), new ProgressBar("a"), new ListBox(), new TreeView(), new DataGrid(),
                new TabControl(new TabItem("a")), new TabItem("a"), new HoverPanel("a"), new Dialog("a"), new GroupBox("a"), new Expander("a"), new GridSplitter(), new TitleBar("a"), new Ribbon(), new Menu(), new ContextMenu(),
                new Toasts(), new Tooltips(), new TextBlock("a"), new Knob("a"), new Gauge("a"), new ChipGroup("a"), new StatusBar(), new NavigationPad(axes), 
            };
        }

        [Fact]
        public void A_control_is_made_with_the_look_of_the_light_theme()
        {
            MethodInfo slots = typeof(Theme).GetMethod("Slots", BindingFlags.Static | BindingFlags.NonPublic), same = typeof(Theme).GetMethod("Same", BindingFlags.Static | BindingFlags.NonPublic);
            var wrong = new List<string>();
            foreach (FigureElement e in Controls())
                foreach (object slot in (IEnumerable)slots.Invoke(null, new object[] { e }))
                {
                    Func<string, object> field = name => slot.GetType().GetField(name).GetValue(slot);
                    object now = ((Func<object>)field("Get"))(), initial = ((Func<object>)field("Initial"))(), light = ((Func<Theme, object>)field("Themed"))(Theme.Light());
                    if (!(bool)same.Invoke(null, new[] { now, initial })) wrong.Add(e.GetType().Name + "." + field("Name") + " is not the one the theme expects");
                    if (!(bool)same.Invoke(null, new[] { initial, light })) wrong.Add(e.GetType().Name + "." + field("Name") + " differs in the light theme");
                }
            if (wrong.Count > 0) throw new Exception(string.Join("; ", wrong));
        }

        [Fact]
        public void The_colors_of_a_theme_reach_the_controls()
        {
            var figure = new Figure { Theme = new Theme { Accent = new Color(200, 0, 100), Text = new Color(0, 60, 0), Border = new Color(1, 2, 3) } };
            Color accent = figure.Theme.Accent;
            var box = figure.Add(new CheckBox("a"));
            var toggle = figure.Add(new ToggleSwitch("a"));
            var slider = figure.Add(new Slider("a"));
            var button = figure.Add(new Button("a"));
            var ribbon = figure.Add(new Ribbon());
            Assert.Equal(accent, box.Style.TrackOnColor);
            Assert.Equal(accent, toggle.Style.TrackOnColor);
            Assert.Equal(accent, slider.Style.FillColor);
            Assert.Equal(accent, slider.Style.ThumbColor);
            Assert.Equal(accent, ribbon.Style.AccentColor);
            Assert.Equal(figure.Theme.Text, button.Style.TextColor);
            Assert.Equal(figure.Theme.Border, button.Style.BorderColor);
        }

        [Fact]
        public void A_colorbar_follows_the_theme_but_for_a_color_of_ones_own()
        {
            var figure = new Figure();
            Axes2D axes = figure.AddAxes2D();
            var heatmap = axes.Plot.Add.Heatmap(new double[,] { { 1, 2 }, { 3, 4 } });
            ScottPlot.Panels.ColorBar before = axes.Plot.Add.ColorBar(heatmap);
            before.Label = "value";
            figure.Theme = Theme.Dark();
            ScottPlot.Panels.ColorBar after = axes.Plot.Add.ColorBar(heatmap), own = axes.Plot.Add.ColorBar(heatmap);
            own.Axis.TickLabelStyle.ForeColor = ScottPlot.Colors.Red;
            foreach (Theme theme in new[] { figure.Theme, Theme.Light(), Theme.Dark() })
            {
                figure.Theme = theme;
                using (AtlasPlot.Skia.FigureExport.GetImage(figure, 600, 400, 1)) { }
                foreach (ScottPlot.Panels.ColorBar bar in new[] { before, after })
                {
                    Assert.Equal(theme.Text, bar.LabelStyle.ForeColor);
                    Assert.Equal(theme.Text, bar.Axis.TickLabelStyle.ForeColor);
                    Assert.Equal(theme.Text, bar.Axis.FrameLineStyle.Color);
                    Assert.Equal(theme.Text, bar.Axis.MajorTickStyle.Color);
                }
                Assert.Equal(ScottPlot.Colors.Red, own.Axis.TickLabelStyle.ForeColor);
            }
        }

        [Fact]
        public void Text_can_be_read_in_both_themes()
        {
            foreach (Theme theme in new[] { Theme.Light(), Theme.Dark() })
                foreach (Color text in new[] { theme.Text, theme.MutedText })
                    foreach (Color back in new[] { theme.Background, theme.Surface }) Assert.InRange(Contrast(text, back), 4.5, 21);
        }

        private static double Contrast(Color a, Color b)
        {
            Func<byte, double> linear = v => v / 255.0 <= 0.04045 ? v / 255.0 / 12.92 : Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4);
            Func<Color, double> light = c => 0.2126 * linear(c.R) + 0.7152 * linear(c.G) + 0.0722 * linear(c.B);
            double x = light(a), y = light(b);
            return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
        }
    }
}
