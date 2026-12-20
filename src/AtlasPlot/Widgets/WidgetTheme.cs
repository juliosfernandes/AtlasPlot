using System.Linq;
using Color = ScottPlot.Color;

namespace AtlasPlot.Widgets
{
    /// <summary>A look for all the controls of a figure at once.</summary>
    public enum WidgetTheme
    {
        /// <summary>Light controls, for a light figure.</summary>
        Light,
        /// <summary>Dark controls, for a dark figure.</summary>
        Dark,
    }

    /// <summary>Applies a <see cref="WidgetTheme"/> to every control of a figure.</summary>
    public static class WidgetThemeExtensions
    {
        /// <summary>
        /// Gives every control of <paramref name="figure"/> (and its context menu, toasts and tooltips) the
        /// <see cref="WidgetTheme.Light"/> or <see cref="WidgetTheme.Dark"/> preset of its style. Styles changed by
        /// hand are replaced: apply the theme first, then change what you like. Controls added later keep their own
        /// look; apply it again after adding them.
        /// </summary>
        public static void ApplyWidgetTheme(this Figure figure, WidgetTheme theme)
        {
            bool dark = theme == WidgetTheme.Dark;
            Color text = dark ? new Color(243, 244, 246) : new Color(17, 24, 39);
            Color soft = dark ? new Color(209, 213, 219) : new Color(55, 65, 81);
            Color track = dark ? new Color(55, 65, 81) : new Color(229, 231, 235);
            Color face = dark ? new Color(31, 41, 55) : new Color(255, 255, 255);
            Color line = dark ? new Color(55, 65, 81) : new Color(229, 231, 235);
            ControlStyle Control() { return dark ? ControlStyle.Dark() : ControlStyle.Light(); }
            MenuStyle Menu() { return dark ? MenuStyle.Dark() : MenuStyle.Light(); }
            PanelStyle Panel() { return dark ? PanelStyle.Dark() : PanelStyle.Light(); }

            figure.Input.ContextMenuStyle = Menu();
            foreach (FigureElement e in figure.Elements.ToList())
            {
                // the most derived types first
                if (e is ColormapPicker || e is ComboBox || e is MenuButton) { var b = (MenuButton)e; b.Style = Control(); b.MenuStyle = Menu(); }
                else if (e is DatePicker) { var d = (DatePicker)e; d.Style = Control(); d.PanelStyle = Panel(); }
                else if (e is Button) ((Button)e).Style = Control();
                else if (e is SearchBox) { var s = (SearchBox)e; s.Style = Control(); s.LabelColor = text; s.ListStyle = Menu(); }
                else if (e is TextField) { var t = (TextField)e; t.Style = Control(); t.LabelColor = text; }
                else if (e is NumericBox) { var n = (NumericBox)e; n.Style = Control(); n.LabelColor = text; }
                else if (e is ColorPicker) { var c = (ColorPicker)e; c.Style = Control(); c.PanelStyle = Panel(); c.LabelColor = text; }
                else if (e is ColorPanel) ((ColorPanel)e).Style = Panel();
                else if (e is CalendarPanel) ((CalendarPanel)e).Style = Panel();
                else if (e is ToggleSwitch) ((ToggleSwitch)e).Style = dark ? ToggleStyle.Dark() : ToggleStyle.Light();
                else if (e is Slider) ((Slider)e).Style = dark ? SliderStyle.Dark() : SliderStyle.Light();
                else if (e is RangeSlider) ((RangeSlider)e).Style = dark ? SliderStyle.Dark() : SliderStyle.Light();
                else if (e is SegmentedControl) ((SegmentedControl)e).Style = dark ? SegmentedStyle.Dark() : SegmentedStyle.Light();
                else if (e is RadioGroup) ((RadioGroup)e).Style = dark ? RadioStyle.Dark() : RadioStyle.Light();
                else if (e is ProgressBar) { var p = (ProgressBar)e; ProgressKind kind = p.Style.Kind; p.Style = dark ? ProgressStyle.Dark() : ProgressStyle.Light(); p.Style.Kind = kind; }
                else if (e is ItemsView) ((ItemsView)e).Style = dark ? ListStyle.Dark() : ListStyle.Light();
                else if (e is HoverPanel) { var h = (HoverPanel)e; h.Style = Panel(); h.ButtonStyle = Control(); }
                else if (e is Dialog) { var d = (Dialog)e; d.Style = Panel(); d.ButtonStyle = Control(); }
                else if (e is StackContainer) ((StackContainer)e).Style = Panel();
                else if (e is TitleBar) ((TitleBar)e).Style = dark ? TitleBarStyle.Dark() : TitleBarStyle.Light();
                else if (e is Ribbon) { var r = (Ribbon)e; r.Style = dark ? RibbonStyle.Dark() : RibbonStyle.Light(); r.MenuStyle = Menu(); }
                else if (e is MenuBar) ((MenuBar)e).Style = Menu();
                else if (e is PopupMenu) ((PopupMenu)e).Style = Menu();
                else if (e is TextLabel) ((TextLabel)e).TextColor = soft;
                else if (e is Knob) { var k = (Knob)e; k.TrackColor = track; k.KnobColor = face; k.TextColor = text; }
                else if (e is Gauge) { var g = (Gauge)e; g.TrackColor = track; g.TextColor = soft; g.NeedleColor = text; }
                else if (e is ChipGroup)
                {
                    var c = (ChipGroup)e;
                    c.FillColor = dark ? new Color(55, 65, 81) : new Color(243, 244, 246);
                    c.TextColor = soft;
                    c.BorderColor = line;
                    c.SelectedFillColor = dark ? new Color(30, 58, 138) : new Color(219, 234, 254);
                    c.SelectedTextColor = dark ? new Color(255, 255, 255) : new Color(30, 64, 175);
                    c.SelectedBorderColor = dark ? new Color(59, 130, 246) : new Color(147, 197, 253);
                }
                else if (e is StatusBar) { var s = (StatusBar)e; s.FillColor = dark ? new Color(17, 24, 39) : new Color(249, 250, 251); s.TextColor = soft; s.LineColor = line; }
                else if (e is NavigationPad) { var n = (NavigationPad)e; n.FillColor = face.WithAlpha(220); n.InkColor = soft; n.BorderColor = line; }
                else if (e is ViewCube) { var v = (ViewCube)e; v.FaceColor = dark ? new Color(55, 65, 81) : new Color(243, 244, 246); v.EdgeColor = soft; v.InnerEdgeColor = soft.WithAlpha((byte)110); }
                else if (e is ColorRangeBar) ((ColorRangeBar)e).InkColor = soft;
                else if (e is Toasts) ((Toasts)e).Style = dark ? ToastStyle.Dark() : ToastStyle.Light();
                else if (e is Tooltips) ((Tooltips)e).Style = dark ? TooltipStyle.Light() : TooltipStyle.Dark();
            }
        }
    }
}
