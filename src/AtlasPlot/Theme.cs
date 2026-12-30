using System;
using System.Collections.Generic;
using System.Reflection;
using AtlasPlot.Controls;
using Color = ScottPlot.Color;

namespace AtlasPlot
{
    /// <summary>
    /// The look of a whole figure in a few values: set <see cref="Figure.Theme"/>, and its background, axes and controls
    /// take their colors and font from it, the ones added later too. What you styled yourself keeps your style. Start
    /// from <see cref="Light"/> or <see cref="Dark"/> and change the values before giving it to the figure:
    /// <c>figure.Theme = new Theme(true) { Accent = Colors.Orange };</c>. After changing a theme in use, set it again.
    /// </summary>
    public sealed class Theme
    {
        /// <summary>A theme with the values of <see cref="Light"/>, or of <see cref="Dark"/> when <paramref name="isDark"/>.</summary>
        public Theme(bool isDark = false)
        {
            IsDark = isDark;
            Background = isDark ? new Color(31, 31, 31) : new Color(255, 255, 255);
            Surface = DefaultSurface;
            Text = DefaultText;
            MutedText = DefaultMutedText;
            Border = DefaultBorder;
            Accent = DefaultAccent;
            Error = isDark ? new Color(255, 153, 164) : new Color(196, 43, 28);
            Link = HyperlinkButton.DefaultLink(isDark);
        }

        /// <summary>The default look: white, with dark gray text and blue accents.</summary>
        public static Theme Light() { return new Theme(false); }

        /// <summary>Dark blue gray, with light text.</summary>
        public static Theme Dark() { return new Theme(true); }

        /// <summary>True when it starts from the dark presets of the controls.</summary>
        public bool IsDark { get; private set; }

        /// <summary>The figure's background.</summary>
        public Color Background { get; set; }

        /// <summary>The background of buttons, boxes, panels and menus, and of the data area of the axes.</summary>
        public Color Surface { get; set; }

        /// <summary>The text of the controls, and the frame, ticks and labels of the axes.</summary>
        public Color Text { get; set; }

        /// <summary>Secondary text: labels, values, hints.</summary>
        public Color MutedText { get; set; }

        /// <summary>Borders, dividers, slider tracks and grid lines.</summary>
        public Color Border { get; set; }

        /// <summary>What is chosen, filled or focused.</summary>
        public Color Accent { get; set; }

        /// <summary>The color of errors: the border of a field whose value is wrong, its message, the icon of a cell.</summary>
        public Color Error { get; set; }

        /// <summary>The text of a link (<see cref="HyperlinkButton"/>); one already visited is drawn toward purple.</summary>
        public Color Link { get; set; }

        /// <summary>The font family of the controls (null: the default font).</summary>
        public string FontName { get; set; }

        /// <summary>The text size of the controls, in pixels (13 by default); titles and small texts keep their proportion to it.</summary>
        public float FontSize { get; set; } = 13;

        /// <summary>The corners of buttons, boxes, panels and menus, in pixels (NaN, the default: each control's own).</summary>
        public float CornerRadius { get; set; } = float.NaN;

        /// <summary>True (the default): the axes and the figure's background follow the theme too. False: only the controls.</summary>
        public bool StylesAxes { get; set; } = true;

        /// <summary>A copy to change without touching this one.</summary>
        public Theme Clone() { return (Theme)MemberwiseClone(); }

        #region From the presets to this theme's values

        private Color DefaultSurface { get { return IsDark ? new Color(41, 41, 41) : new Color(255, 255, 255); } }
        private Color DefaultText { get { return IsDark ? new Color(245, 245, 245) : new Color(36, 36, 36); } }
        private Color DefaultMutedText { get { return IsDark ? new Color(214, 214, 214) : new Color(66, 66, 66); } }
        private Color DefaultBorder { get { return IsDark ? new Color(61, 61, 61) : new Color(224, 224, 224); } }
        private Color DefaultAccent { get { return IsDark ? new Color(71, 158, 245) : new Color(15, 108, 189); } }

        /// <summary>A color of a preset, as this theme has it: the same until the value it stands for is changed. The opacity stays.</summary>
        internal Color Map(Color c)
        {
            if (c.A == 0) return c;
            int rgb = (c.R << 16) | (c.G << 8) | c.B;
            // the grays and blues the presets use for each value
            switch (rgb)
            {
                case 0xFFFFFF: return IsDark ? c : Swap(c, Surface, DefaultSurface);
                case 0x292929: return IsDark ? Swap(c, Surface, DefaultSurface) : c;
                case 0x242424: return IsDark ? c : Swap(c, Text, DefaultText);
                case 0xF5F5F5: return IsDark ? Swap(c, Text, DefaultText) : c;
                case 0x424242: return IsDark ? c : Swap(c, MutedText, DefaultMutedText);
                case 0xD6D6D6: case 0xADADAD: return IsDark ? Swap(c, MutedText, DefaultMutedText) : c;
                case 0x3D3D3D: case 0x666666: return IsDark ? Swap(c, Border, DefaultBorder) : c;
                case 0xD1D1D1: case 0xE0E0E0: return IsDark ? c : Swap(c, Border, DefaultBorder);
                case 0x0F6CBD: case 0x115EA3: case 0x479EF5: return Swap(c, Accent, DefaultAccent);
            }
            return c;
        }

        private static Color Swap(Color c, Color value, Color standard)
        {
            return value.Equals(standard) ? c : value.WithAlpha(c.A);
        }

        // a preset style (a fresh one) in this theme's colors, font and corners
        private T Styled<T>(T style) where T : class
        {
            foreach (PropertyInfo p in StyleProperties(style.GetType()))
            {
                if (!p.CanWrite) continue;
                if (p.PropertyType == typeof(Color)) p.SetValue(style, Map((Color)p.GetValue(style, null)), null);
                else if (p.PropertyType == typeof(Color?))
                {
                    var own = (Color?)p.GetValue(style, null);
                    if (own.HasValue) p.SetValue(style, (Color?)Map(own.Value), null);
                }
                else if (p.PropertyType == typeof(string) && p.Name == "FontName") { if (FontName != null) p.SetValue(style, FontName, null); }
                else if (p.PropertyType != typeof(float)) continue;
                else if (p.Name.EndsWith("FontSize", StringComparison.Ordinal))
                {
                    if (FontSize != 13) p.SetValue(style, (float)p.GetValue(style, null) * FontSize / 13, null);
                }
                else if (p.Name == "CornerRadius" && !float.IsNaN(CornerRadius) && (float)p.GetValue(style, null) > 0) p.SetValue(style, CornerRadius, null);
            }
            return style;
        }

        private static readonly Dictionary<Type, PropertyInfo[]> properties = new Dictionary<Type, PropertyInfo[]>();

        private static PropertyInfo[] StyleProperties(Type type)
        {
            lock (properties)
            {
                PropertyInfo[] found;
                if (!properties.TryGetValue(type, out found))
                    properties[type] = found = Array.FindAll(type.GetProperties(BindingFlags.Public | BindingFlags.Instance),
                        p => p.CanRead && p.GetIndexParameters().Length == 0);
                return found;
            }
        }

        // two styles look the same: every property is equal (a style changed in place no longer equals its preset)
        private static bool Same(object a, object b)
        {
            if (Equals(a, b)) return true;
            if (a == null || b == null || a.GetType() != b.GetType() || a is ValueType || a is string) return false;
            foreach (PropertyInfo p in StyleProperties(a.GetType()))
                if (!Equals(p.GetValue(a, null), p.GetValue(b, null))) return false;
            return true;
        }

        #endregion

        #region The controls

        /// <summary>A themed property of a control: how to read and set it, the value it is made with, and its value in a theme.</summary>
        private sealed class Slot
        {
            public string Name;
            public Func<object> Get;
            public Action<object> Set;
            public Func<object> Initial;
            public Func<Theme, object> Themed;
        }

        private ControlStyle Control() { return Styled(IsDark ? ControlStyle.Dark() : ControlStyle.Light()); }
        private MenuStyle Menu() { return Styled(IsDark ? MenuStyle.Dark() : MenuStyle.Light()); }
        private PanelStyle Panel() { return Styled(IsDark ? PanelStyle.Dark() : PanelStyle.Light()); }
        private ListStyle List() { return Styled(IsDark ? ListStyle.Dark() : ListStyle.Light()); }
        private ToggleStyle CheckBox()
        {
            // the box of the theme: its accent when checked, the dark switch's colors when dark
            ToggleStyle box = Styled(ToggleStyle.Checkbox());
            if (!IsDark) return box;
            box.TrackOffColor = new Color(41, 41, 41);
            box.BorderOffColor = new Color(173, 173, 173);
            box.LabelColor = Styled(ToggleStyle.Dark()).LabelColor;
            return box;
        }

        private SliderStyle Slide() { return Styled(IsDark ? SliderStyle.Dark() : SliderStyle.Light()); }

        private static PanelStyle ForDialog(PanelStyle s)
        {
            s.ShadowBlur = 30;
            s.ShadowColor = new Color(0, 0, 0, 70);
            s.CornerRadius = 8;
            return s;
        }

        private static ListStyle ForGrid(ListStyle s, bool dark)
        {
            s.GridLineColor = dark ? new Color(61, 61, 61) : new Color(240, 240, 240);
            return s;
        }

        private static ProgressStyle OfKind(ProgressStyle s, ProgressKind kind) { s.Kind = kind; return s; }

        /// <summary>
        /// Gives <paramref name="element"/> this theme's look, property by property, except where the property was set or
        /// changed by hand; with <paramref name="force"/>, those too.
        /// </summary>
        internal void ApplyTo(FigureElement element, bool force = false)
        {
            if (force) element.LooksDefault();
            foreach (Slot slot in Slots(element))
            {
                if (!force)
                {
                    if (element.IsSetByHand(slot.Name)) continue;
                    Theme last = element.AppliedTheme;
                    if (!Same(slot.Get(), last != null ? slot.Themed(last) : slot.Initial())) continue;   // changed in place
                }
                object value = slot.Themed(this);
                element.WithTheme(() => slot.Set(value));
            }
            element.AppliedTheme = Clone();
            var axes = element as Axes;
            if (axes != null && StylesAxes) axes.ApplyTheme(this);
        }

        internal MenuStyle ContextMenu() { return Menu(); }

        /// <summary>The major grid lines of the axes: lighter than a border on white, unless the border was changed.</summary>
        internal Color MajorGrid { get { return IsDark || !Border.Equals(DefaultBorder) ? Border : new Color(212, 212, 212); } }

        /// <summary>The minor grid lines of the axes.</summary>
        internal Color MinorGrid { get { return IsDark || !Border.Equals(DefaultBorder) ? Border.WithAlpha((byte)110) : new Color(239, 239, 239); } }

        private static Slot Of<T>(string name, Func<T> get, Action<T> set, Func<T> initial, Func<Theme, T> themed)
        {
            return new Slot { Name = name, Get = () => get(), Set = v => set((T)v), Initial = () => initial(), Themed = t => themed(t) };
        }

        private static Slot Ink(string name, Func<Color> get, Action<Color> set, Color light, Color dark)
        {
            return Of(name, get, set, () => light, t => t.Map(t.IsDark ? dark : light));
        }

        private static IEnumerable<Slot> Slots(FigureElement e)
        {
            Color ink = new Color(36, 36, 36), darkInk = new Color(245, 245, 245);        // text
            Color soft = new Color(66, 66, 66), darkSoft = new Color(214, 214, 214);      // muted text
            Color line = new Color(224, 224, 224), darkLine = new Color(61, 61, 61);      // borders and tracks
            Color accent = new Color(15, 108, 189), darkAccent = new Color(71, 158, 245);
            Color face = new Color(41, 41, 41), white = new Color(255, 255, 255);

            var button = e as Button;
            var link = e as HyperlinkButton;
            if (link != null) yield return Of("Style", () => link.Style, v => link.Style = v, () => HyperlinkButton.LinkStyle(false, null), t => t.Styled(HyperlinkButton.LinkStyle(t.IsDark, t.Link)));
            else if (button != null) yield return Of("Style", () => button.Style, v => button.Style = v, ControlStyle.Light, t => t.Control());
            var menuButton = e as DropDownButton;
            if (menuButton != null) yield return Of("MenuStyle", () => menuButton.MenuStyle, v => menuButton.MenuStyle = v, MenuStyle.Light, t => t.Menu());
            var date = e as CalendarDatePicker;
            if (date != null) yield return Of("PanelStyle", () => date.PanelStyle, v => date.PanelStyle = v, PanelStyle.Light, t => t.Panel());

            var field = e as TextBox;
            if (field != null)
            {
                yield return Of("Style", () => field.Style, v => field.Style = v, ControlStyle.Light, t => t.Control());
                yield return Ink("LabelColor", () => field.LabelColor, v => field.LabelColor = v, ink, darkInk);
                yield return Ink("FocusColor", () => field.FocusColor, v => field.FocusColor = v, accent, darkAccent);
                yield return Ink("SelectionColor", () => field.SelectionColor, v => field.SelectionColor = v, accent.WithAlpha((byte)60), darkAccent.WithAlpha((byte)90));
            }
            var search = e as AutoCompleteBox;
            if (search != null) yield return Of("ListStyle", () => search.ListStyle, v => search.ListStyle = v, MenuStyle.Light, t => t.Menu());
            var area = e as TextArea;
            if (area != null)
            {
                yield return Of("Style", () => area.Style, v => area.Style = v, ControlStyle.Light, t => t.Control());
                yield return Ink("FocusColor", () => area.FocusColor, v => area.FocusColor = v, accent, darkAccent);
                yield return Ink("SelectionColor", () => area.SelectionColor, v => area.SelectionColor = v, accent.WithAlpha((byte)60), darkAccent.WithAlpha((byte)90));
            }
            var number = e as NumericUpDown;
            if (number != null)
            {
                yield return Of("Style", () => number.Style, v => number.Style = v, ControlStyle.Light, t => t.Control());
                yield return Ink("LabelColor", () => number.LabelColor, v => number.LabelColor = v, ink, darkInk);
            }
            var color = e as ColorPicker;
            if (color != null)
            {
                yield return Of("Style", () => color.Style, v => color.Style = v, ControlStyle.Light, t => t.Control());
                yield return Of("PanelStyle", () => color.PanelStyle, v => color.PanelStyle = v, PanelStyle.Light, t => t.Panel());
                yield return Ink("LabelColor", () => color.LabelColor, v => color.LabelColor = v, ink, darkInk);
            }
            var colorPanel = e as ColorView;
            if (colorPanel != null) yield return Of("Style", () => colorPanel.Style, v => colorPanel.Style = v, PanelStyle.Light, t => t.Panel());
            var calendar = e as Calendar;
            if (calendar != null)
            {
                yield return Of("Style", () => calendar.Style, v => calendar.Style = v, PanelStyle.Light, t => t.Panel());
                yield return Ink("AccentColor", () => calendar.AccentColor, v => calendar.AccentColor = v, accent, accent);
            }
            var toggle = e as ToggleSwitch;
            if (toggle is CheckBox)
                yield return Of("Style", () => toggle.Style, v => toggle.Style = v, () => ToggleStyle.Checkbox(), t => t.CheckBox());
            else if (toggle != null) yield return Of("Style", () => toggle.Style, v => toggle.Style = v, ToggleStyle.Light, t => t.Styled(t.IsDark ? ToggleStyle.Dark() : ToggleStyle.Light()));
            var slider = e as Slider;
            if (slider != null) yield return Of("Style", () => slider.Style, v => slider.Style = v, SliderStyle.Light, t => t.Slide());
            var range = e as RangeSlider;
            if (range != null) yield return Of("Style", () => range.Style, v => range.Style = v, SliderStyle.Light, t => t.Slide());
            var segments = e as SegmentedControl;
            if (segments != null) yield return Of("Style", () => segments.Style, v => segments.Style = v, SegmentedStyle.Light, t => t.Styled(t.IsDark ? SegmentedStyle.Dark() : SegmentedStyle.Light()));
            var choice = e as RadioButton;
            if (choice != null) yield return Of("Style", () => choice.Style, v => choice.Style = v, () => RadioStyle.Light(), t => t.Styled(t.IsDark ? RadioStyle.Dark() : RadioStyle.Light()));
            var radio = e as RadioGroup;
            if (radio != null) yield return Of("Style", () => radio.Style, v => radio.Style = v, () => RadioStyle.Light(), t => t.Styled(t.IsDark ? RadioStyle.Dark() : RadioStyle.Light()));
            var progress = e as ProgressBar;
            if (progress != null)
            {
                ProgressKind kind = progress.Style.Kind;   // a ring stays a ring
                yield return Of("Style", () => progress.Style, v => progress.Style = v, () => OfKind(ProgressStyle.Light(), kind),
                    t => OfKind(t.Styled(t.IsDark ? ProgressStyle.Dark() : ProgressStyle.Light()), kind));
            }
            var grid = e as DataGrid;
            var items = e as ItemsControl;
            if (grid != null) yield return Of("Style", () => grid.Style, v => grid.Style = v, () => ForGrid(ListStyle.Light(), false), t => ForGrid(t.List(), t.IsDark));
            else if (items != null) yield return Of("Style", () => items.Style, v => items.Style = v, ListStyle.Light, t => t.List());
            var hover = e as HoverPanel;
            if (hover != null)
            {
                yield return Of("Style", () => hover.Style, v => hover.Style = v, PanelStyle.Light, t => t.Panel());
                yield return Of("ButtonStyle", () => hover.ButtonStyle, v => hover.ButtonStyle = v, ControlStyle.Light, t => t.Control());
            }
            var dialog = e as Dialog;
            var stack = e as StackContainer;
            if (dialog != null)
            {
                yield return Of("Style", () => dialog.Style, v => dialog.Style = v, () => ForDialog(PanelStyle.Light()), t => ForDialog(t.Panel()));
                yield return Of("ButtonStyle", () => dialog.ButtonStyle, v => dialog.ButtonStyle = v, ControlStyle.Light, t => t.Control());
                yield return Of("DefaultButtonStyle", () => dialog.DefaultButtonStyle, v => dialog.DefaultButtonStyle = v, () => ControlStyle.Accent(),
                    t => t.Accent.Equals(t.DefaultAccent) ? ControlStyle.Accent() : ControlStyle.Accent(t.Accent));
            }
            else if (stack != null) yield return Of("Style", () => stack.Style, v => stack.Style = v, PanelStyle.Light, t => t.Panel());
            var tabs = e as TabControl;
            if (tabs != null) yield return Of("Style", () => tabs.Style, v => tabs.Style = v, TabStyle.Light, t => t.Styled(t.IsDark ? TabStyle.Dark() : TabStyle.Light()));
            var splitter = e as GridSplitter;
            if (splitter != null) yield return Of("Style", () => splitter.Style, v => splitter.Style = v, SplitterStyle.Light, t => t.Styled(t.IsDark ? SplitterStyle.Dark() : SplitterStyle.Light()));
            var title = e as TitleBar;
            if (title != null) yield return Of("Style", () => title.Style, v => title.Style = v, TitleBarStyle.Light, t => t.Styled(t.IsDark ? TitleBarStyle.Dark() : TitleBarStyle.Light()));
            var ribbon = e as Ribbon;
            if (ribbon != null)
            {
                yield return Of("Style", () => ribbon.Style, v => ribbon.Style = v, RibbonStyle.Light, t => t.Styled(t.IsDark ? RibbonStyle.Dark() : RibbonStyle.Light()));
                yield return Of("MenuStyle", () => ribbon.MenuStyle, v => ribbon.MenuStyle = v, MenuStyle.Light, t => t.Menu());
            }
            var bar = e as Menu;
            if (bar != null) yield return Of("Style", () => bar.Style, v => bar.Style = v, MenuStyle.Light, t => t.Menu());
            var popup = e as ContextMenu;
            if (popup != null) yield return Of("Style", () => popup.Style, v => popup.Style = v, MenuStyle.Light, t => t.Menu());
            var toasts = e as Toasts;
            if (toasts != null) yield return Of("Style", () => toasts.Style, v => toasts.Style = v, ToastStyle.Light, t => t.Styled(t.IsDark ? ToastStyle.Dark() : ToastStyle.Light()));
            var tips = e as Tooltips;
            if (tips != null) yield return Of("Style", () => tips.Style, v => tips.Style = v, TooltipStyle.Light, t => t.Styled(t.IsDark ? TooltipStyle.Dark() : TooltipStyle.Light()));

            var label = e as TextBlock;
            if (label != null) yield return Ink("TextColor", () => label.Foreground, v => label.Foreground = v, soft, darkSoft);
            var knob = e as Knob;
            if (knob != null)
            {
                yield return Ink("TrackColor", () => knob.TrackColor, v => knob.TrackColor = v, line, darkLine);
                yield return Ink("FillColor", () => knob.FillColor, v => knob.FillColor = v, accent, accent);
                yield return Ink("KnobColor", () => knob.KnobColor, v => knob.KnobColor = v, white, face);
                yield return Ink("TextColor", () => knob.TextColor, v => knob.TextColor = v, ink, darkInk);
            }
            var gauge = e as Gauge;
            if (gauge != null)
            {
                yield return Ink("TrackColor", () => gauge.TrackColor, v => gauge.TrackColor = v, line, darkLine);
                yield return Ink("TextColor", () => gauge.TextColor, v => gauge.TextColor = v, soft, darkSoft);
                yield return Ink("NeedleColor", () => gauge.NeedleColor, v => gauge.NeedleColor = v, ink, darkInk);
            }
            var chips = e as ChipGroup;
            if (chips != null)
            {
                yield return Ink("FillColor", () => chips.FillColor, v => chips.FillColor = v, new Color(245, 245, 245), darkLine);
                yield return Ink("TextColor", () => chips.TextColor, v => chips.TextColor = v, soft, darkSoft);
                yield return Ink("BorderColor", () => chips.BorderColor, v => chips.BorderColor = v, line, darkLine);
                yield return Ink("SelectedFillColor", () => chips.SelectedFillColor, v => chips.SelectedFillColor = v, new Color(207, 228, 250), new Color(14, 71, 117));
                yield return Ink("SelectedTextColor", () => chips.SelectedTextColor, v => chips.SelectedTextColor = v, new Color(17, 94, 163), white);
                yield return Ink("SelectedBorderColor", () => chips.SelectedBorderColor, v => chips.SelectedBorderColor = v, new Color(180, 214, 250), new Color(17, 94, 163));
            }
            var status = e as StatusBar;
            if (status != null)
            {
                yield return Ink("FillColor", () => status.Background, v => status.Background = v, new Color(245, 245, 245), new Color(31, 31, 31));
                yield return Ink("TextColor", () => status.Foreground, v => status.Foreground = v, new Color(66, 66, 66), darkSoft);
                yield return Ink("LineColor", () => status.BorderBrush, v => status.BorderBrush = v, line, darkLine);
            }
            var pad = e as NavigationPad;
            if (pad != null)
            {
                yield return Ink("FillColor", () => pad.FillColor, v => pad.FillColor = v, white.WithAlpha((byte)220), face.WithAlpha((byte)220));
                yield return Ink("InkColor", () => pad.InkColor, v => pad.InkColor = v, soft, darkSoft);
                yield return Ink("KnobColor", () => pad.KnobColor, v => pad.KnobColor = v, accent, accent);
                yield return Ink("BorderColor", () => pad.BorderColor, v => pad.BorderColor = v, new Color(209, 209, 209), darkLine);
            }
            var cube = e as ViewCube;
            if (cube != null)
            {
                yield return Ink("FaceColor", () => cube.FaceColor, v => cube.FaceColor = v, new Color(245, 245, 245), darkLine);
                yield return Ink("EdgeColor", () => cube.EdgeColor, v => cube.EdgeColor = v, new Color(66, 66, 66), darkSoft);
                yield return Ink("InnerEdgeColor", () => cube.InnerEdgeColor, v => cube.InnerEdgeColor = v, new Color(66, 66, 66, 110), darkSoft.WithAlpha((byte)110));
            }
            var colors = e as ColorRangeBar;
            if (colors != null) yield return Ink("InkColor", () => colors.InkColor, v => colors.InkColor = v, soft, darkSoft);
        }

        #endregion
    }
}
