using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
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
            { "Image", new[] { "Image", "PictureBox", "Picture" } },
            { "WrapPanel", new[] { "WrapPanel", "FlowLayoutPanel", "StackPanel" } },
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
            { "AxesPolar", new[] { "AxesPolar", "PolarChart", "Radar" } },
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

        private readonly Dictionary<string, byte[]> zipped = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// The icons of <paramref name="folder"/>: a folder, or the zip of the Visual Studio Image Library as downloaded (its
        /// zips inside it are read too). Null: only the designer's glyphs.
        /// </summary>
        public ToolboxIcons(string folder) { Folder = folder; }

        /// <summary>The folder or zip searched.</summary>
        public string Folder { get; private set; }

        /// <summary>
        /// A Visual Studio Image Library downloaded or extracted in the usual places (Downloads, Documents, Desktop): the
        /// newest folder or zip whose name has "Image Library", or null.
        /// </summary>
        public static string FindLibrary()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var places = new List<string>
            {
                Path.Combine(home, "Downloads"),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Icons"),
            };
            var found = new List<string>();
            foreach (string place in places.Where(p => !string.IsNullOrEmpty(p) && Directory.Exists(p)))
            {
                try
                {
                    found.AddRange(Directory.GetDirectories(place, "*Image Library*"));
                    found.AddRange(Directory.GetFiles(place, "*Image Library*.zip"));
                    if (place.EndsWith("Icons", StringComparison.Ordinal) && Directory.EnumerateFiles(place, "*.svg", SearchOption.AllDirectories).Any()) found.Add(place);
                }
                catch (Exception) { }
            }
            // the newest version first (2026 before 2022), then the one changed last
            return found.OrderByDescending(f => Version(f)).ThenByDescending(f => File.GetLastWriteTimeUtc(f)).FirstOrDefault();
        }

        private static int Version(string path)
        {
            Match m = Regex.Match(Path.GetFileName(path) ?? "", @"(20\d\d)");
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }

        /// <summary>How many icons the folder has.</summary>
        public int Count { get { Index(); return files.Count; } }

        private void Index()
        {
            if (files != null) return;
            files = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(Folder)) return;
            IEnumerable<string> all;
            if (File.Exists(Folder) && Folder.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    using (FileStream file = File.OpenRead(Folder)) ReadZip(file, "");
                }
                catch (Exception) { }
                all = zipped.Keys.ToList();
            }
            else
            {
                if (!Directory.Exists(Folder)) return;
                try { all = Directory.EnumerateFiles(Folder, "*.*", SearchOption.AllDirectories).Where(IsIcon).ToList(); }
                catch (Exception) { return; }
            }
            foreach (string f in all)
            {
                string key = Normalize(Path.GetFileNameWithoutExtension(f.Replace('/', Path.DirectorySeparatorChar)));
                List<string> list;
                if (!files.TryGetValue(key, out list)) files[key] = list = new List<string>();
                list.Add(f);
            }
        }

        private static bool IsIcon(string f) { return f.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".png", StringComparison.OrdinalIgnoreCase); }

        // the icons of a zip, and of the zips in it, kept in memory by their path in the zip
        private void ReadZip(Stream stream, string prefix)
        {
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, true))
                foreach (ZipArchiveEntry e in zip.Entries)
                {
                    if (e.FullName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        using (var inner = new MemoryStream())
                        {
                            using (Stream s = e.Open()) s.CopyTo(inner);
                            inner.Position = 0;
                            ReadZip(inner, prefix + e.FullName + "/");
                        }
                        continue;
                    }
                    if (!IsIcon(e.FullName) || e.Length > 512 * 1024) continue;
                    using (var bytes = new MemoryStream())
                    {
                        using (Stream s = e.Open()) s.CopyTo(bytes);
                        zipped[prefix + e.FullName] = bytes.ToArray();
                    }
                }
        }

        // Button_16x, Button.16.16, button-24, ButtonGrey → button
        private static string Normalize(string name)
        {
            string n = Regex.Replace(name, @"([_.\- ]?\d+x(\d+)?|[_.\-]\d+(\.\d+)?|[_.\-](grey|gray|inverse|dark|light|color|16x|24x|32x|48x)\b)+$", "", RegexOptions.IgnoreCase);
            return n.Replace("_", "").Replace("-", "").Replace(" ", "").ToLowerInvariant();
        }

        /// <summary>The icon of an entry of the toolbox.</summary>
        public IconSource For(ToolboxEntry entry)
        {
            if (entry.IconBytes != null)
            {
                // its own icon ([ToolboxIcon]), kept for the outline too
                IconSource own;
                string key = "own:" + (entry.FullName ?? entry.Name);
                if (cache.TryGetValue(key, out own)) return own;
                try { using (var st = new MemoryStream(entry.IconBytes)) own = IconSource.FromStream(st, entry.IconName); }
                catch (Exception) { own = null; }
                if (own != null) { cache[key] = own; return own; }
            }
            return For(entry.FullName ?? entry.Name, entry.Name, entry.Group, entry.IsProjectView);
        }

        /// <summary>The icon of a control known by name (of the project, from the preview): see <see cref="For(Type)"/>.</summary>
        public IconSource For(string fullName, string name, string group, bool isView)
        {
            IconSource icon;
            if (cache.TryGetValue("own:" + fullName, out icon)) return icon;   // its own, seen in the toolbox
            if (cache.TryGetValue(fullName, out icon)) return icon;
            icon = isView ? Fluent.AtlasView : FromFolder(name) ?? Fluent.ControlIcon(name) ?? Glyph(group);
            cache[fullName] = icon;
            return icon;
        }

        /// <summary>The icon of a control of <paramref name="type"/>: of the folder of icons, of the library, its own, or of its group.</summary>
        public IconSource For(Type type)
        {
            IconSource icon;
            if (cache.TryGetValue(type.FullName, out icon)) return icon;
            // a view of the project (a UserControl of its own) has the icon of the views of AtlasPlot
            bool view = typeof(AtlasPlot.Controls.UserControl).IsAssignableFrom(type) && type.Assembly != typeof(AtlasPlot.Controls.UserControl).Assembly;
            icon = view ? Fluent.AtlasView : FromFolder(type.Name) ?? Fluent.ControlIcon(type.Name) ?? Glyph(type);
            cache[type.FullName] = icon;
            return icon;
        }

        /// <summary>
        /// The icons of the library whose name has <paramref name="filter"/> (all for ""), one per name: its SVG if it has
        /// one, else its PNG closest to 16 pixels; by name, at most <paramref name="max"/>.
        /// </summary>
        public List<LibraryIcon> Search(string filter, int max = 300)
        {
            Index();
            var found = new List<LibraryIcon>();
            foreach (KeyValuePair<string, List<string>> kv in files.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase))
            {
                string best = kv.Value.OrderBy(f => f.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                    .ThenBy(f => Path.GetFileName(f).Contains("16") ? 0 : 1).ThenBy(f => f.Length).First();
                string name = Path.GetFileName(best.Replace('/', Path.DirectorySeparatorChar));
                if (filter.Length > 0 && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                found.Add(new LibraryIcon { Key = best, FileName = name });
                if (found.Count >= max) break;
            }
            return found;
        }

        /// <summary>The bytes of an icon of the library (a file, or an entry of the zip).</summary>
        public byte[] Read(string key)
        {
            byte[] bytes;
            if (zipped.TryGetValue(key, out bytes)) return bytes;
            return File.ReadAllBytes(key);
        }

        /// <summary>The icon of a file of the library, for a preview; null if it cannot be read.</summary>
        public IconSource Preview(LibraryIcon icon)
        {
            try
            {
                using (var m = new MemoryStream(Read(icon.Key))) return IconSource.FromStream(m, icon.FileName);
            }
            catch (Exception) { return null; }
        }

        /// <summary>Forgets the icons made, after the colors of the designer changed.</summary>
        public void Forget() { cache.Clear(); }

        /// <summary>The file of the first of <paramref name="names"/> the library has (SVG first), or null.</summary>
        public string FirstOf(params string[] names)
        {
            Index();
            foreach (string n in names)
            {
                List<string> list;
                if (!files.TryGetValue(Normalize(n), out list)) continue;
                return list.OrderBy(f => f.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                    .ThenBy(f => Path.GetFileName(f).Contains("16") ? 0 : 1)
                    .ThenBy(f => f.Length).First();
            }
            return null;
        }

        /// <summary>The icon of the first of <paramref name="names"/> the library has, or null.</summary>
        public IconSource IconOf(params string[] names)
        {
            string key = string.Join("|", names);
            IconSource icon;
            if (cache.TryGetValue("name:" + key, out icon)) return icon;
            string file = FirstOf(names);
            icon = file == null ? null : Preview(new LibraryIcon { Key = file, FileName = Path.GetFileName(file.Replace('/', Path.DirectorySeparatorChar)) });
            cache["name:" + key] = icon;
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
                byte[] bytes;
                if (zipped.TryGetValue(file, out bytes)) using (var m = new MemoryStream(bytes)) return IconSource.FromStream(m, file);
                using (Stream s = File.OpenRead(file)) return IconSource.FromStream(s, file);
            }
            catch (Exception) { return null; }
        }

        /// <summary>The designer's own glyph for a type: a layout, a control, a plot or a control of the project.</summary>
        public static IconSource Glyph(Type type) { return Glyph(DesignTypes.GroupOf(type)); }

        /// <summary>The glyph of a group of the toolbox.</summary>
        public static IconSource Glyph(string group)
        {
            string svg = group == "Layout" ? LayoutGlyph : group == "Controls" ? ControlGlyph : group == "Plots" ? PlotGlyph : ProjectGlyph;
            IconSource icon = IconSource.FromSvg(svg);
            icon.Monochrome = true;
            return icon;
        }
    }

    /// <summary>An icon of the library: where it is, and the name of its file.</summary>
    public sealed class LibraryIcon
    {
        /// <summary>Its path, or its path in the zip.</summary>
        public string Key { get; set; }

        /// <summary>The name of its file ("Save_16x.svg").</summary>
        public string FileName { get; set; }

        /// <inheritdoc/>
        public override string ToString() { return FileName; }
    }
}
