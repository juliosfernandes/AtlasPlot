using System;
using System.Collections.Generic;
using System.IO;

namespace AtlasPlot.Designer.Ui
{
    /// <summary>What the designer remembers between runs, in %APPDATA%\AtlasPlot\Designer\settings.txt (key=value lines).</summary>
    public sealed class DesignerSettings
    {
        private readonly Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly string path;

        /// <summary>The settings in <paramref name="file"/> (null: the user's).</summary>
        public DesignerSettings(string file = null)
        {
            path = file ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AtlasPlot", "Designer", "settings.txt");
            try
            {
                if (!File.Exists(path)) return;
                foreach (string line in File.ReadAllLines(path))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0) values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
            }
            catch (Exception) { }   // unreadable: the defaults
        }

        /// <summary>
        /// The folder of icons for the toolbox, such as the Visual Studio Image Library extracted from its zip: an icon is
        /// found there by the name of its control (Button.svg, StackPanel_16x.png). Null: the designer's own glyphs.
        /// </summary>
        public string IconFolder { get { return Get("IconFolder"); } set { Set("IconFolder", value); } }

        /// <summary>True for the light colors of the designer (dark by default).</summary>
        public bool LightDesigner { get { return Get("LightDesigner") == "true"; } set { Set("LightDesigner", value ? "true" : "false"); } }

        /// <summary>True to hide the dashed lines of the panels on the page (shown by default).</summary>
        public bool HideLayoutLines { get { return Get("HideLayoutLines") == "true"; } set { Set("HideLayoutLines", value ? "true" : "false"); } }

        /// <summary>True to preview the view in the dark theme.</summary>
        public bool DarkPreview { get { return Get("DarkPreview") == "true"; } set { Set("DarkPreview", value ? "true" : "false"); } }

        /// <summary>The files opened last, newest first.</summary>
        public List<string> RecentFiles
        {
            get
            {
                var list = new List<string>();
                string v = Get("Recent");
                if (!string.IsNullOrEmpty(v)) list.AddRange(v.Split('|'));
                return list;
            }
        }

        /// <summary>Puts <paramref name="file"/> first among the recent files.</summary>
        public void AddRecent(string file)
        {
            List<string> list = RecentFiles;
            list.RemoveAll(f => string.Equals(f, file, StringComparison.OrdinalIgnoreCase));
            list.Insert(0, file);
            if (list.Count > 8) list.RemoveRange(8, list.Count - 8);
            Set("Recent", string.Join("|", list));
        }

        private string Get(string key)
        {
            string v;
            return values.TryGetValue(key, out v) && v.Length > 0 ? v : null;
        }

        private void Set(string key, string value)
        {
            values[key] = value ?? "";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var lines = new List<string>();
                foreach (KeyValuePair<string, string> kv in values) lines.Add(kv.Key + "=" + kv.Value);
                File.WriteAllLines(path, lines);
            }
            catch (Exception) { }   // not saved: remembered for this run only
        }
    }
}
