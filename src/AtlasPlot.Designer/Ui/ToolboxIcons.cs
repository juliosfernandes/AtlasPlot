using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AtlasPlot.Controls;
using AtlasPlot.Designer.Code;
using AtlasPlot.Icons;

namespace AtlasPlot.Designer.Ui
{
    /// <summary>
    /// The icons of the toolbox: found by the name of each control in a folder of icons the user chose (the Visual Studio
    /// Image Library extracted from its zip, which cannot be shipped with the designer), SVG first; else simple glyphs of
    /// the designer's own, one per kind of control.
    /// </summary>
    public sealed class ToolboxIcons
    {
        // names the Visual Studio library may use for controls it has under another name
        private static readonly Dictionary<string, string[]> Alternatives = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "TextBlock", new[] { "TextBlock", "Label", "Text" } },
            { "TextArea", new[] { "TextArea", "RichTextBox", "MultilineTextBox", "TextBox" } },
            { "NumericUpDown", new[] { "NumericUpDown", "NumericUpDownControl", "DomainUpDown", "SpinButton" } },
            { "ToggleSwitch", new[] { "ToggleSwitch", "ToggleButton", "CheckBox" } },
            { "Knob", new[] { "Knob", "Dial", "Gauge" } },
            { "AutoCompleteBox", new[] { "AutoCompleteBox", "AutoComplete", "ComboBox" } },
            { "CalendarDatePicker", new[] { "CalendarDatePicker", "DatePicker", "DateTimePicker", "Calendar" } },
            { "ColorPicker", new[] { "ColorPicker", "ColorDialog", "ColorPalette", "Color" } },
            { "ColorRangeBar", new[] { "ColorRangeBar", "ColorScale", "Gradient" } },
            { "DataGrid", new[] { "DataGrid", "DataGridView", "Table" } },
            { "Slider", new[] { "Slider", "TrackBar" } },
            { "RangeSlider", new[] { "RangeSlider", "Slider", "TrackBar" } },
            { "DropDownButton", new[] { "DropDownButton", "SplitButton", "DropDown" } },
            { "Menu", new[] { "Menu", "MenuBar", "MenuStrip" } },
            { "StatusBar", new[] { "StatusBar", "StatusStrip" } },
            { "ListBox", new[] { "ListBox", "ListView", "List" } },
            { "ScrollViewer", new[] { "ScrollViewer", "ScrollBox", "Panel" } },
            { "GroupBox", new[] { "GroupBox", "Group" } },
            { "Expander", new[] { "Expander", "Expand" } },
            { "GridSplitter", new[] { "GridSplitter", "Splitter", "SplitContainer" } },
            { "Ribbon", new[] { "Ribbon" } },
            { "TitleBar", new[] { "TitleBar", "Window", "Form" } },
            { "ChipGroup", new[] { "ChipGroup", "Tag", "Label" } },
            { "SegmentedControl", new[] { "SegmentedControl", "TabControl", "ToggleButton" } },
            { "RadioGroup", new[] { "RadioGroup", "RadioButtonList", "RadioButton" } },
            { "FigurePresenter", new[] { "FigurePresenter", "Chart", "Image" } },
            { "Axes2D", new[] { "Axes2D", "LineChart", "Chart" } },
            { "Axes3D", new[] { "Axes3D", "Chart3D", "3DChart", "Cube" } },
            { "AxesToolbar", new[] { "AxesToolbar", "ToolBar", "ToolStrip" } },
            { "ShapeToolbar", new[] { "ShapeToolbar", "ToolBar", "ToolStrip" } },
        };

        private const string LayoutGlyph = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16' fill='none' stroke='currentColor' stroke-width='1.2'><rect x='1.5' y='1.5' width='13' height='13' rx='1.5'/><path d='M1.5 6.5h13M7 6.5v8'/></svg>";
        private const string ControlGlyph = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16' fill='none' stroke='currentColor' stroke-width='1.2'><rect x='1.5' y='4.5' width='13' height='7' rx='2'/><path d='M5 8h6'/></svg>";
        private const string PlotGlyph = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16' fill='none' stroke='currentColor' stroke-width='1.2'><path d='M2 1.5v12.5h12.5'/><path d='M4 11l3-4 2.5 2 4-5.5'/></svg>";
        private const string ProjectGlyph = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16' fill='none' stroke='currentColor' stroke-width='1.2'><path d='M8 1.5l6 3.2v6.6l-6 3.2-6-3.2V4.7z'/><path d='M2 4.7l6 3.3 6-3.3M8 8v6.5'/></svg>";

        private readonly Dictionary<string, IconSource> cache = new Dictionary<string, IconSource>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, List<string>> files;   // a normalized name → its files

        /// <summary>The icons of <paramref name="folder"/> (null: only the designer's glyphs).</summary>
        public ToolboxIcons(string folder) { Folder = folder; }

        /// <summary>The folder searched.</summary>
        public string Folder { get; private set; }

        /// <summary>How many icons the folder has.</summary>
        public int Count { get { Index(); return files.Count; } }

        private void Index()
        {
            if (files != null) return;
            files = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(Folder) || !Directory.Exists(Folder)) return;
            IEnumerable<string> all;
            try { all = Directory.EnumerateFiles(Folder, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".png", StringComparison.OrdinalIgnoreCase)).ToList(); }
            catch (Exception) { return; }
            foreach (string f in all)
            {
                string key = Normalize(Path.GetFileNameWithoutExtension(f));
                List<string> list;
                if (!files.TryGetValue(key, out list)) files[key] = list = new List<string>();
                list.Add(f);
            }
        }

        // Button_16x, Button.16.16, button-24, ButtonGrey → button
        private static string Normalize(string name)
        {
            string n = Regex.Replace(name, @"([_.\- ]?\d+x(\d+)?|[_.\-]\d+(\.\d+)?|[_.\-](grey|gray|inverse|dark|light|color|16x|24x|32x|48x)\b)+$", "", RegexOptions.IgnoreCase);
            return n.Replace("_", "").Replace("-", "").Replace(" ", "").ToLowerInvariant();
        }

        /// <summary>The icon of a control type.</summary>
        public IconSource For(Type type)
        {
            IconSource icon;
            if (cache.TryGetValue(type.FullName, out icon)) return icon;
            icon = FromFolder(type.Name) ?? Glyph(type);
            cache[type.FullName] = icon;
            return icon;
        }

        /// <summary>The file of the icon of a control type in the folder, or null.</summary>
        public string FileFor(string typeName)
        {
            Index();
            string[] names;
            if (!Alternatives.TryGetValue(typeName, out names)) names = new[] { typeName };
            foreach (string n in names)
            {
                List<string> list;
                if (!files.TryGetValue(Normalize(n), out list)) continue;
                // SVG first, then the file whose size is closest to 16
                return list.OrderBy(f => f.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                    .ThenBy(f => Path.GetFileName(f).Contains("16") ? 0 : 1)
                    .ThenBy(f => f.Length).First();
            }
            return null;
        }

        private IconSource FromFolder(string typeName)
        {
            string file = FileFor(typeName);
            if (file == null) return null;
            try
            {
                using (Stream s = File.OpenRead(file)) return IconSource.FromStream(s, file);
            }
            catch (Exception) { return null; }
        }

        /// <summary>The designer's own glyph for a type: a layout, a control, a plot or a control of the project.</summary>
        public static IconSource Glyph(Type type)
        {
            string group = DesignTypes.GroupOf(type);
            string svg = group == "Layout" ? LayoutGlyph : group == "Controls" ? ControlGlyph : group == "Plots" ? PlotGlyph : ProjectGlyph;
            IconSource icon = IconSource.FromSvg(svg);
            icon.Monochrome = true;
            return icon;
        }
    }
}
