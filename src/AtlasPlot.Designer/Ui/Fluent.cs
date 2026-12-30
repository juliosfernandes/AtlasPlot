using System;
using AtlasPlot.Controls;
using AtlasPlot.Icons;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;

namespace AtlasPlot.Designer.Ui
{
    /// <summary>
    /// The look of the designer, after Microsoft's Fluent design (Office, Windows 11): a light gray window, white cards with
    /// round corners and thin borders, Segoe UI, the blue of Office, and line icons drawn for the designer.
    /// </summary>
    public static class Fluent
    {
        /// <summary>True for the dark colors of Fluent (the default of the designer); the views keep their own theme.</summary>
        public static bool Dark { get; set; } = true;

        /// <summary>The blue of Office (lighter on dark).</summary>
        public static Color Brand { get { return Dark ? new Color(71, 158, 245) : new Color(15, 108, 189); } }

        /// <summary>The window behind the cards.</summary>
        public static Color Window { get { return Dark ? new Color(32, 32, 32) : new Color(240, 240, 240); } }

        /// <summary>The cards.</summary>
        public static Color Card { get { return Dark ? new Color(43, 43, 43) : new Color(255, 255, 255); } }

        /// <summary>The ground of the page under the view.</summary>
        public static Color Stage { get { return Dark ? new Color(28, 28, 28) : new Color(245, 245, 245); } }

        /// <summary>Thin borders.</summary>
        public static Color Stroke { get { return Dark ? new Color(61, 61, 61) : new Color(224, 224, 224); } }

        /// <summary>Text.</summary>
        public static Color Text { get { return Dark ? new Color(240, 240, 240) : new Color(36, 36, 36); } }

        /// <summary>Text less important.</summary>
        public static Color Muted { get { return Dark ? new Color(171, 171, 171) : new Color(97, 97, 97); } }

        /// <summary>A row under the pointer.</summary>
        public static Color Hover { get { return Dark ? new Color(56, 56, 56) : new Color(240, 240, 240); } }

        /// <summary>A row or a button pressed.</summary>
        public static Color Pressed { get { return Dark ? new Color(66, 66, 66) : new Color(224, 224, 224); } }

        /// <summary>What is selected or checked.</summary>
        public static Color Selected { get { return Dark ? new Color(25, 56, 87) : new Color(235, 243, 252); } }

        /// <summary>The text of what is selected.</summary>
        public static Color SelectedText { get { return Dark ? new Color(148, 196, 245) : new Color(17, 94, 163); } }

        /// <summary>Errors.</summary>
        public static Color Danger { get { return Dark ? new Color(255, 153, 164) : new Color(185, 28, 28); } }

        /// <summary>The theme of the designer's figure.</summary>
        public static Theme Theme()
        {
            Theme t = Dark ? AtlasPlot.Theme.Dark() : AtlasPlot.Theme.Light();
            t.Background = Window;
            t.Surface = Card;
            t.Text = Text;
            t.MutedText = Muted;
            t.Border = Stroke;
            t.Accent = Brand;
            t.FontName = "Segoe UI";
            t.FontSize = 12.5f;
            t.CornerRadius = 4;
            return t;
        }

        /// <summary>The ribbon: tabs on the window's gray, a white body, the brand blue for the selected tab.</summary>
        /// <summary>The title bar of the designer's window, of one piece with the row of tabs of its ribbon.</summary>
        public static TitleBarStyle TitleBar()
        {
            TitleBarStyle s = Dark ? TitleBarStyle.Dark() : TitleBarStyle.Light();
            s.FillColor = Window;
            s.TextColor = Text;
            s.InactiveTextColor = Muted;
            s.HoverColor = Hover;
            s.PressedColor = Pressed;
            s.BorderColor = Colors.Transparent;
            return s;
        }

        /// <summary>The look of the designer's ribbon.</summary>
        public static RibbonStyle Ribbon()
        {
            RibbonStyle s = Dark ? RibbonStyle.Dark() : RibbonStyle.Light();
            s.TabRowColor = Window;
            s.BodyColor = Card;
            s.BorderColor = Stroke;
            s.TabTextColor = Muted;
            s.SelectedTabTextColor = Brand;
            s.TextColor = Text;
            s.GroupHeaderColor = Muted;
            s.SeparatorColor = Stroke;
            s.HoverColor = Hover;
            s.PressedColor = Pressed;
            s.CheckedColor = Selected;
            s.AccentColor = Brand;
            s.FontName = "Segoe UI";
            s.FontSize = 12;
            s.CornerRadius = 4;
            s.LargeIconSize = 28;
            s.SmallIconSize = 16;
            return s;
        }

        /// <summary>A list or a tree inside a card: no frame of its own, rows in the colors of Fluent.</summary>
        public static ListStyle List()
        {
            ListStyle s = Dark ? ListStyle.Dark() : ListStyle.Light();
            s.FillColor = Card;
            s.BorderColor = new Color(0, 0, 0, 0);
            s.BorderWidth = 0;
            s.ShadowColor = new Color(0, 0, 0, 0);
            s.Inset = 0;
            s.FontName = "Segoe UI";
            s.FontSize = 12.5f;
            s.RowHeight = 26;
            s.TextColor = Text;
            s.SecondaryTextColor = Muted;
            s.HoverFillColor = Hover;
            s.SelectedFillColor = Selected;
            s.SelectedTextColor = SelectedText;
            s.ExpanderColor = Muted;
            s.TreeLineColor = Dark ? new Color(90, 90, 90) : new Color(200, 200, 200);
            return s;
        }

        /// <summary>A card: white, round corners, a thin border.</summary>
        public static Border CardOf(FigureElement content, Thickness margin)
        {
            return new Border { Child = content, Background = Card, BorderBrush = Stroke, BorderThickness = 1, CornerRadius = 8, Padding = new Thickness(8), Margin = margin };
        }

        // the colors of the icons in the dark theme, and the same in the light one
        private static readonly string[] DarkColors = { "#D6D6D6", "#479EF5", "#FF99A4" }, LightColors = { "#424242", "#0F6CBD", "#C42B1C" };

        /// <summary>
        /// An icon of the designer (made here, or with the colors of these icons) in the colors of the theme now: made in the
        /// other theme, its colors are swapped. Any other icon is given back as it is.
        /// </summary>
        public static IconSource ForTheme(IconSource icon)
        {
            var svg = icon as SvgIcon;
            if (svg == null || svg.Svg == null) return icon;
            string[] from = Dark ? LightColors : DarkColors, to = Dark ? DarkColors : LightColors;
            string text = svg.Svg;
            bool changed = false;
            for (int i = 0; i < from.Length; i++)
                if (text.IndexOf(from[i], StringComparison.OrdinalIgnoreCase) >= 0) { text = text.Replace(from[i], to[i]); changed = true; }
            return changed ? IconSource.FromSvg(text) : icon;
        }

        // the line icons: 20 × 20, strokes of 1.4 in the color of the text, the brand blue where it says what changes
        private static string Head { get { return "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 20 20' fill='none' stroke='" + (Dark ? "#D6D6D6" : "#424242") + "' stroke-width='1.4' stroke-linecap='round' stroke-linejoin='round'>"; } }

        private static string Blue { get { return Dark ? "#479EF5" : "#0F6CBD"; } }

        private static IconSource Icon(string body) { return IconSource.FromSvg(Head + body + "</svg>"); }

        /// <summary>A new view: a window and a plus.</summary>
        public static IconSource NewView { get { return Icon("<rect x='2.5' y='3.5' width='12' height='11' rx='1.5'/><path d='M2.5 6.5h12'/><path d='M15.5 12v6M12.5 15h6' stroke='" + Blue + "'/>"); } }

        /// <summary>Open: a folder.</summary>
        public static IconSource Open { get { return Icon("<path d='M2.5 5.5v9a1 1 0 0 0 1 1h12.5l2-6.5H6l-2 6.5'/><path d='M2.5 5.5v-1a1 1 0 0 1 1-1h3.5l1.5 1.5h6a1 1 0 0 1 1 1V9'/>"); } }

        /// <summary>A project: a box.</summary>
        public static IconSource Project { get { return Icon("<path d='M10 2.5l7 3.5v8l-7 3.5-7-3.5V6z'/><path d='M3 6l7 3.5L17 6M10 9.5v8' stroke='" + Blue + "'/>"); } }

        /// <summary>A command: a lightning bolt.</summary>
        public static IconSource Command { get { return Icon("<path d='M11 2.5L4.5 11h5l-1 6.5L15.5 9h-5z' stroke='" + Blue + "'/>"); } }

        /// <summary>Save: a disk.</summary>
        public static IconSource Save { get { return Icon("<path d='M3.5 3.5h10l3 3v10h-13z'/><path d='M6.5 3.5v4h6v-4'/><rect x='6' y='11' width='8' height='5.5' stroke='" + Blue + "'/>"); } }

        /// <summary>Undo.</summary>
        public static IconSource Undo { get { return Icon("<path d='M5 8h7.5a4 4 0 0 1 0 8H9'/><path d='M8 5L5 8l3 3' stroke='" + Blue + "'/>"); } }

        /// <summary>Redo.</summary>
        public static IconSource Redo { get { return Icon("<path d='M15 8H7.5a4 4 0 0 0 0 8H11'/><path d='M12 5l3 3-3 3' stroke='" + Blue + "'/>"); } }

        /// <summary>Delete: a bin.</summary>
        public static IconSource Delete { get { return Icon("<path d='M3.5 5.5h13M8 5.5V3.5h4v2'/><path d='M5 5.5l1 11h8l1-11'/><path d='M8.5 8.5v5M11.5 8.5v5' stroke='" + (Dark ? "#FF99A4" : "#C42B1C") + "'/>"); } }

        /// <summary>Move up among the siblings.</summary>
        public static IconSource MoveUp { get { return Icon("<path d='M10 16V5M5.5 9.5L10 5l4.5 4.5' stroke='" + Blue + "'/><path d='M4 2.5h12'/>"); } }

        /// <summary>Move down among the siblings.</summary>
        public static IconSource MoveDown { get { return Icon("<path d='M10 4v11M5.5 10.5L10 15l4.5-4.5' stroke='" + Blue + "'/><path d='M4 17.5h12'/>"); } }

        /// <summary>Select the panel above.</summary>
        public static IconSource SelectParent { get { return Icon("<rect x='2.5' y='2.5' width='15' height='15' rx='1.5'/><rect x='7' y='7' width='6.5' height='6.5' rx='1' stroke='" + Blue + "'/><path d='M7 7L4.5 4.5'/>"); } }

        /// <summary>The left panel shown or hidden.</summary>
        public static IconSource LeftPanel { get { return Icon("<rect x='2.5' y='3.5' width='15' height='13' rx='1.5'/><path d='M7.5 3.5v13'/><path d='M4.5 6.5h1.5M4.5 9h1.5M4.5 11.5h1.5' stroke='" + Blue + "'/>"); } }

        /// <summary>The right panel shown or hidden.</summary>
        public static IconSource RightPanel { get { return Icon("<rect x='2.5' y='3.5' width='15' height='13' rx='1.5'/><path d='M12.5 3.5v13'/><path d='M14 6.5h1.5M14 9h1.5M14 11.5h1.5' stroke='" + Blue + "'/>"); } }

        /// <summary>A light page.</summary>
        public static IconSource Light { get { return Icon("<circle cx='10' cy='10' r='3.5' stroke='" + Blue + "'/><path d='M10 2v2M10 16v2M2 10h2M16 10h2M4.3 4.3l1.4 1.4M14.3 14.3l1.4 1.4M4.3 15.7l1.4-1.4M14.3 5.7l1.4-1.4'/>"); } }

        /// <summary>Copy.</summary>
        public static IconSource Copy { get { return Icon("<rect x='6.5' y='6.5' width='10' height='11' rx='1.5'/><path d='M13.5 6.5V4a1.5 1.5 0 0 0-1.5-1.5H5A1.5 1.5 0 0 0 3.5 4v9A1.5 1.5 0 0 0 5 14.5h1.5' stroke='" + Blue + "'/>"); } }

        /// <summary>Paste.</summary>
        public static IconSource Paste { get { return Icon("<path d='M7 3.5H5a1.5 1.5 0 0 0-1.5 1.5v11A1.5 1.5 0 0 0 5 17.5h3.5'/><path d='M13 3.5h2A1.5 1.5 0 0 1 16.5 5v3'/><rect x='7' y='2.5' width='6' height='3' rx='1'/><rect x='10.5' y='10' width='7' height='7.5' rx='1' stroke='" + Blue + "'/>"); } }

        /// <summary>Cut.</summary>
        public static IconSource Cut { get { return Icon("<circle cx='6' cy='14.5' r='2.5'/><circle cx='14' cy='14.5' r='2.5'/><path d='M7.5 12.5L14.5 3M12.5 12.5L5.5 3' stroke='" + Blue + "'/>"); } }

        /// <summary>Duplicate.</summary>
        public static IconSource Duplicate { get { return Icon("<rect x='2.5' y='2.5' width='9' height='9' rx='1.5'/><rect x='8.5' y='8.5' width='9' height='9' rx='1.5' stroke='" + Blue + "'/><path d='M13 11.5v3M11.5 13h3' stroke='" + Blue + "'/>"); } }

        /// <summary>A dark page.</summary>
        public static IconSource Moon { get { return Icon("<path d='M15.5 12.5A6.5 6.5 0 0 1 7.5 4.5a6.5 6.5 0 1 0 8 8z' stroke='" + Blue + "'/>"); } }

        /// <summary>Icons: a picture.</summary>
        public static IconSource Library { get { return Icon("<rect x='2.5' y='3.5' width='15' height='13' rx='1.5'/><circle cx='7' cy='8' r='1.5' stroke='" + Blue + "'/><path d='M2.5 14l4-4 3 3 2.5-2.5 5.5 5'/>"); } }

        /// <summary>A folder of icons.</summary>
        public static IconSource Folder { get { return Icon("<path d='M2.5 5V15a1 1 0 0 0 1 1h13a1 1 0 0 0 1-1V7.5a1 1 0 0 0-1-1h-7L8 4.5H3.5a1 1 0 0 0-1 .5z'/><path d='M7.5 11.5h5' stroke='" + Blue + "'/>"); } }

        /// <summary>The designer's own glyphs.</summary>
        public static IconSource Glyphs { get { return Icon("<rect x='3' y='3' width='5.5' height='5.5' rx='1'/><rect x='11.5' y='3' width='5.5' height='5.5' rx='1' stroke='" + Blue + "'/><rect x='3' y='11.5' width='5.5' height='5.5' rx='1'/><rect x='11.5' y='11.5' width='5.5' height='5.5' rx='1'/>"); } }

        /// <summary>Load the build again.</summary>
        public static IconSource Reload { get { return Icon("<path d='M16 10a6 6 0 1 1-1.8-4.3'/><path d='M16 3.5v3.5h-3.5' stroke='" + Blue + "'/>"); } }

        /// <summary>The order of the keyboard (Tab).</summary>
        public static IconSource TabOrder { get { return Icon("<path d='M2.5 5.5h7M2.5 10h11M2.5 14.5h7'/><path d='M14 12l3 2.5-3 2.5' stroke='" + Blue + "'/>"); } }

        /// <summary>The lines of the layout: a grid in dashes.</summary>
        public static IconSource LayoutLines { get { return Icon("<rect x='2.5' y='2.5' width='15' height='15' rx='1' stroke-dasharray='2 2'/><path d='M10 2.5v15M2.5 10h15' stroke='" + Blue + "' stroke-dasharray='2 2'/>"); } }

        /// <summary>By group, as Visual Studio's grid of properties.</summary>
        public static IconSource Categorized { get { return Icon("<rect x='3' y='3' width='14' height='3' rx='0.5' stroke='" + Blue + "'/><path d='M6 9.5h10M6 13h10M6 16.5h10'/><path d='M3.5 9.5h0.5M3.5 13h0.5M3.5 16.5h0.5'/>"); } }

        /// <summary>By name, from A to Z.</summary>
        public static IconSource Alphabetical { get { return Icon("<path d='M3 9l2.5-6 2.5 6M3.8 7h3.4' stroke='" + Blue + "'/><path d='M3 11.5h5l-5 5.5h5'/><path d='M14 3v14M11.5 14.5L14 17l2.5-2.5'/>"); } }

        /// <summary>The properties, as Visual Studio's wrench.</summary>
        public static IconSource Wrench { get { return Icon("<path d='M12.5 3a4 4 0 0 0-3.8 5.3L3.5 13.5a1.4 1.4 0 0 0 2 2l5.2-5.2A4 4 0 0 0 16 6.6l-2.3 2.3-2.2-.4-.4-2.2L13.4 4A4 4 0 0 0 12.5 3z' stroke='" + Blue + "'/>"); } }

        /// <summary>The events, as Visual Studio's lightning.</summary>
        public static IconSource Lightning { get { return Icon("<path d='M11.5 2.5L5 11h4.5l-1 6.5L15 9h-4.5z' stroke='" + (Dark ? "#FFD966" : "#C58B00") + "'/>"); } }

        /// <summary>Only what is set.</summary>
        public static IconSource SetOnly { get { return Icon("<path d='M3 4h14l-5.5 6.5v5l-3 1.5v-6.5z' stroke='" + Blue + "'/>"); } }

        /// <summary>Try: the view in a window.</summary>
        public static IconSource Play { get { return Icon("<path d='M7 5v10l8-5z' stroke-width='1.1' stroke-linejoin='round'/>"); } }

        /// <summary>The page fitted to the window.</summary>
        public static IconSource Fit { get { return Icon("<path d='M3 7.5V3h4.5M17 7.5V3h-4.5M3 12.5V17h4.5M17 12.5V17h-4.5'/><rect x='7' y='7' width='6' height='6' rx='1' stroke='" + Blue + "'/>"); } }

        // the glyphs of the controls in the toolbox, 16 × 16: s a stroke in the color of the text, A one in the brand blue,
        // a a fill in the brand blue, o that fill paler, w a stroke in white
        private static readonly System.Collections.Generic.Dictionary<string, string> ControlGlyphs = new System.Collections.Generic.Dictionary<string, string>
        {
            { "Border", "<rect x='2' y='2.5' width='12' height='11' rx='2.5' s/>" },
            { "DockPanel", "<rect x='2' y='2.5' width='12' height='11' rx='1' s/><rect x='2.5' y='3' width='11' height='2.5' a/><rect x='2.5' y='5.5' width='3' height='7.5' a o/>" },
            { "Expander", "<rect x='2' y='2.5' width='12' height='11' rx='1' s/><path d='M2 6.5h12' s/><path d='M10 3.8l1.3 1.3 1.3-1.3' A/>" },
            { "Grid", "<rect x='2' y='2' width='12' height='12' rx='1' s/><path d='M2 8h12M8 2v12' A/>" },
            { "GridSplitter", "<rect x='1.5' y='3' width='5' height='10' rx='1' s/><rect x='9.5' y='3' width='5' height='10' rx='1' s/><path d='M8 4v8' A d/>" },
            { "GroupBox", "<path d='M5 3.5H2.5v10h11v-10H11' s/><path d='M6 3.5h4' A/>" },
            { "ScrollViewer", "<rect x='2' y='2' width='12' height='12' rx='1' s/><rect x='11' y='3.5' width='1.8' height='5' rx='.9' a/>" },
            { "WrapPanel", "<rect x='1.5' y='2.5' width='5' height='4' rx='.8' s/><rect x='7.5' y='2.5' width='7' height='4' rx='.8' A/><rect x='1.5' y='9.5' width='7' height='4' rx='.8' A/><path d='M10.5 11.5h3' s/>" },
            { "StackPanel", "<rect x='2.5' y='2' width='11' height='3' rx='.8' s/><rect x='2.5' y='6.5' width='11' height='3' rx='.8' A/><rect x='2.5' y='11' width='11' height='3' rx='.8' s/>" },
            { "AutoCompleteBox", "<rect x='1.5' y='2' width='13' height='4.5' rx='1' s/><rect x='1.5' y='7.5' width='13' height='6.5' rx='1' s/><path d='M3.5 10h6M3.5 12h4' A/>" },
            { "Button", "<rect x='1.5' y='4' width='13' height='8' rx='2' a/><path d='M5 8h6' w/>" },
            { "Image", "<rect x='1.5' y='2.5' width='13' height='11' rx='1.2' s/><circle cx='5.5' cy='6' r='1.3' A/><path d='M2.5 12.5l4-4 2.5 2.5 2-2 2.5 2.5' A/>" },
            { "Calendar", "<rect x='2' y='3' width='12' height='11' rx='1.2' s/><path d='M2 6h12' s/><path d='M5 1.8v2.4M11 1.8v2.4' s/><rect x='4' y='8' width='2' height='2' a/><path d='M8 9h1M11 9h1M5 12h1M8 12h1' s/>" },
            { "CalendarDatePicker", "<rect x='1.5' y='4' width='13' height='8' rx='1' s/><rect x='9' y='5.8' width='4' height='4.4' rx='.6' A/><path d='M9 7.2h4' A/>" },
            { "CheckBox", "<rect x='2.5' y='2.5' width='11' height='11' rx='2' a/><path d='M5 8.2l2 2 4-4.2' w/>" },
            { "ChipGroup", "<rect x='1' y='5' width='6.5' height='6' rx='3' a/><rect x='8.5' y='5' width='6.5' height='6' rx='3' s/>" },
            { "ColorPicker", "<circle cx='8' cy='8' r='5.8' s/><path d='M8 8V2.2A5.8 5.8 0 0 1 13.8 8z' fill='#E74856' stroke='none'/><path d='M8 8h5.8A5.8 5.8 0 0 1 8 13.8z' fill='#16C60C' stroke='none'/><path d='M8 8v5.8A5.8 5.8 0 0 1 2.2 8z' fill='#0078D4' stroke='none'/>" },
            { "ColorView", "<rect x='2' y='2' width='12' height='12' rx='1.5' fill='#0078D4' stroke='none'/><rect x='2' y='2' width='6' height='6' fill='#FFB900' stroke='none'/><rect x='8' y='8' width='6' height='6' fill='#E74856' stroke='none'/>" },
            { "ColormapPicker", "<defs><linearGradient id='g'><stop offset='0' stop-color='#440154'/><stop offset='.5' stop-color='#21918C'/><stop offset='1' stop-color='#FDE725'/></linearGradient></defs><rect x='1.5' y='5' width='13' height='6' rx='1' fill='url(#g)' stroke='none'/>" },
            { "ComboBox", "<rect x='1.5' y='4' width='13' height='8' rx='1' s/><path d='M10.5 7l1.5 1.5L13.5 7' A/><path d='M3.5 8h4.5' s/>" },
            { "DataGrid", "<rect x='1.5' y='2.5' width='13' height='11' rx='1' s/><rect x='2' y='3' width='12' height='2.5' a o/><path d='M1.5 8.5h13M1.5 11h13M6 5.5v8M10.5 5.5v8' s/>" },
            { "DropDownButton", "<rect x='1.5' y='4' width='13' height='8' rx='2' a/><path d='M4 8h3.5' w/><path d='M10 7l1.5 1.5L13 7' w/>" },
            { "Gauge", "<path d='M2.5 11.5a5.5 5.5 0 0 1 11 0' s/><path d='M8 11.5l3-4' A/><circle cx='8' cy='11.5' r='1' a/>" },
            { "Knob", "<circle cx='8' cy='8' r='5.5' s/><path d='M8 8L5 4.8' A/><path d='M2 13l1.5-1M14 13l-1.5-1' s/>" },
            { "ListBox", "<rect x='2' y='2' width='12' height='12' rx='1' s/><rect x='3' y='6.3' width='10' height='2.5' a o/><path d='M4 4.5h7M4 11h6' s/>" },
            { "Menu", "<rect x='1' y='2.5' width='14' height='3' rx='.6' s/><path d='M3 4h2M7 4h2' A/><rect x='6.5' y='5.5' width='7' height='8' rx='.8' s/><path d='M8 8h4M8 10.5h3' s/>" },
            { "NumericUpDown", "<rect x='1.5' y='4' width='13' height='8' rx='1' s/><path d='M3.5 8h3' s/><path d='M9.5 6.5l1.2-1.2 1.2 1.2M9.5 9.5l1.2 1.2 1.2-1.2' A/>" },
            { "ProgressBar", "<rect x='1.5' y='6' width='13' height='4' rx='2' s/><rect x='2' y='6.5' width='7.5' height='3' rx='1.5' a/>" },
            { "RadioButton", "<circle cx='8' cy='8' r='5.5' s/><circle cx='8' cy='8' r='2.8' a/>" },
            { "RadioGroup", "<circle cx='4.5' cy='5' r='2.5' s/><circle cx='4.5' cy='5' r='1.1' a/><circle cx='4.5' cy='11' r='2.5' s/><path d='M8.5 5h5M8.5 11h5' s/>" },
            { "RangeSlider", "<path d='M1.5 8h13' s/><path d='M5 8h6' A/><circle cx='5' cy='8' r='2' a/><circle cx='11' cy='8' r='2' a/>" },
            { "RibbonTab", "<path d='M1.5 13.5V5a1 1 0 0 1 1-1H7l1 2h5.5a1 1 0 0 1 1 1v6.5z' s/><path d='M2.5 4.5h4' A/>" },
            { "RibbonGroup", "<rect x='1.5' y='2.5' width='13' height='11' rx='1' s/><path d='M1.5 11h13' s/><rect x='3.5' y='4.5' width='4' height='4.5' rx='.5' A/><path d='M9.5 5.5h3M9.5 8h3' s/>" },
            { "RibbonButton", "<rect x='3' y='2' width='10' height='12' rx='1.5' s/><rect x='5.5' y='4' width='5' height='5' rx='.8' A/><path d='M5.5 11.5h5' s/>" },
            { "MenuItem", "<rect x='2' y='3' width='12' height='10' rx='1' s/><path d='M4 6h6M4 8.5h8M4 11h5' s/><path d='M11.5 5l1 1-1 1' A/>" },
            { "Ribbon", "<rect x='1' y='2' width='14' height='12' rx='1' s/><path d='M1 5h14M1 10.5h14' s/><rect x='3' y='6.3' width='3' height='3' rx='.5' a/><rect x='7.5' y='6.3' width='3' height='3' rx='.5' A/>" },
            { "TabControl", "<path d='M1.5 6V3.5a1 1 0 0 1 1-1h4a1 1 0 0 1 1 1V6' A/><path d='M1.5 6h13v7.5h-13z' s/><path d='M7.5 3.5H12a1 1 0 0 1 1 1V6' s/>" },
            { "TabItem", "<path d='M1.5 13.5V3.5a1 1 0 0 1 1-1h4a1 1 0 0 1 1 1V6h7v7.5z' s/><path d='M3.5 4.5h2' A/>" },
            { "SegmentedControl", "<rect x='1' y='4.5' width='14' height='7' rx='3.5' s/><rect x='1.8' y='5.3' width='5.2' height='5.4' rx='2.7' a/><path d='M10.5 6v4' s/>" },
            { "Slider", "<path d='M1.5 8h13' s/><path d='M1.5 8h6' A/><circle cx='8.5' cy='8' r='2.3' a/>" },
            { "StatusBar", "<rect x='1.5' y='2' width='13' height='12' rx='1' s/><rect x='2' y='10.5' width='12' height='3' a o/><path d='M3 12h4' A/>" },
            { "TextArea", "<rect x='1.5' y='2' width='13' height='12' rx='1' s/><path d='M3.5 5h9M3.5 7.5h9M3.5 10h6' s/><path d='M10.5 9v2.5' A/>" },
            { "TextBlock", "<path d='M3 13L6.5 3h1L11 13M4.4 9.5h5.2' s/><path d='M12 9v4' A/>" },
            { "TextBox", "<rect x='1.5' y='4' width='13' height='8' rx='1' s/><path d='M4.5 6v4M3.5 6h2M3.5 10h2' A/>" },
            { "TitleBar", "<rect x='1' y='2.5' width='14' height='11' rx='1' s/><rect x='1.5' y='3' width='13' height='2.8' a o/><path d='M10 4.4h1M12 4.4h1.2' A/>" },
            { "ToggleSwitch", "<rect x='1.5' y='4.5' width='13' height='7' rx='3.5' a/><circle cx='11' cy='8' r='2.2' w/>" },
            { "TreeView", "<path d='M3.5 3v9.5H7M3.5 7.5H7' s/><rect x='2' y='1.8' width='3' height='2.4' rx='.5' a/><rect x='7.5' y='6.3' width='6.5' height='2.4' rx='.5' s/><rect x='7.5' y='11.3' width='6.5' height='2.4' rx='.5' A/>" },
            { "Axes2D", "<path d='M2.5 1.5v12h12' s/><path d='M4 11l3-4 2.5 2 4.5-6' A/>" },
            { "AxesPolar", "<circle cx='8' cy='8' r='6' s/><circle cx='8' cy='8' r='3' s/><path d='M8 2v12M2 8h12' s/><path d='M8 8l4-3.5' A/>" },
            { "Axes3D", "<path d='M8 2.5l5.5 3v6L8 14.5l-5.5-3v-6z' s/><path d='M2.5 5.5L8 8.5l5.5-3M8 8.5v6' A/>" },
            { "FigurePresenter", "<rect x='1.5' y='2.5' width='13' height='11' rx='1' s/><path d='M4 11l2.5-3 2 1.5L12 5.5' A/>" },
        };

        /// <summary>The designer's own icon of a control of AtlasPlot (its kind drawn: a text box, a slider...), or null.</summary>
        public static IconSource ControlIcon(string typeName)
        {
            string body;
            if (!ControlGlyphs.TryGetValue(typeName, out body)) return null;
            string text = Dark ? "#D6D6D6" : "#424242";
            body = body.Replace(" s/>", " fill='none' stroke='" + text + "' stroke-width='1.1'/>")
                .Replace(" A d/>", " fill='none' stroke='" + Blue + "' stroke-width='1.4' stroke-dasharray='1.5 1.5'/>")
                .Replace(" A/>", " fill='none' stroke='" + Blue + "' stroke-width='1.3' stroke-linecap='round' stroke-linejoin='round'/>")
                .Replace(" a o/>", " fill='" + Blue + "' fill-opacity='0.35' stroke='none'/>")
                .Replace(" a/>", " fill='" + Blue + "' stroke='none'/>")
                .Replace(" w/>", " fill='none' stroke='#FFFFFF' stroke-width='1.4' stroke-linecap='round' stroke-linejoin='round'/>");
            body = body.Replace("<circle cx='11' cy='8' r='2.2' fill='none' stroke='#FFFFFF' stroke-width='1.4' stroke-linecap='round' stroke-linejoin='round'/>", "<circle cx='11' cy='8' r='2.2' fill='#FFFFFF' stroke='none'/>");
            return IconSource.FromSvg("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16'>" + body + "</svg>");
        }

        /// <summary>
        /// A view of AtlasPlot, for the tree of the project: a window holding a plot, in the colors of the library.
        /// </summary>
        public static IconSource AtlasView
        {
            get
            {
                return IconSource.FromSvg("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16'>" +
                    "<rect x='1' y='2' width='14' height='12' rx='1.5' fill='#FFFFFF' stroke='#0F6CBD'/>" +
                    "<path d='M1 4.5h14' stroke='#0F6CBD'/><rect x='1.5' y='2.5' width='13' height='2' fill='#0F6CBD'/>" +
                    "<path d='M3.5 12V6.5M3.5 12h9' stroke='#616161' stroke-width='0.9'/>" +
                    "<path d='M4.5 10.5l2-2.2 1.8 1.2 3.2-3.5' fill='none' stroke='#D83B01' stroke-width='1.3' stroke-linecap='round' stroke-linejoin='round'/></svg>");
            }
        }
    }
}
