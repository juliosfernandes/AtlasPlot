using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace AtlasPlot.Designer.Ui
{
    /// <summary>
    /// What the designer remembers between runs, in %APPDATA%\AtlasPlot\Designer\settings.txt (key=value lines). Several
    /// designers can share the file: a change reads it again and writes only its own key, one process at a time.
    /// </summary>
    public sealed class DesignerSettings
    {
        private readonly Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly string path;

        /// <summary>The settings in <paramref name="file"/> (null: the user's).</summary>
        public DesignerSettings(string file = null)
        {
            path = Path.GetFullPath(file ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AtlasPlot", "Designer", "settings.txt"));
            try { ReadInto(values); }
            catch (Exception) { }   // unreadable: the defaults
        }

        // the lines of the file into the dictionary (nothing when there is no file)
        private void ReadInto(Dictionary<string, string> into)
        {
            if (!File.Exists(path)) return;
            foreach (string line in File.ReadAllLines(path))
            {
                int eq = line.IndexOf('=');
                if (eq > 0) into[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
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

        /// <summary>The folder of the groups of controls saved in the toolbox (Snippets beside the file of settings).</summary>
        public string SnippetFolder { get { return Path.Combine(Path.GetDirectoryName(path), "Snippets"); } }

        /// <summary>The groups of controls saved in the toolbox: their name, the kind of node they are, the designer code copied.</summary>
        public List<string[]> Snippets()
        {
            var list = new List<string[]>();
            try
            {
                if (!Directory.Exists(SnippetFolder)) return list;
                foreach (string f in Directory.GetFiles(SnippetFolder, "*.txt"))
                {
                    string text = File.ReadAllText(f);
                    string kind = "Element";
                    if (text.StartsWith("kind: ", StringComparison.Ordinal))
                    {
                        int end = text.IndexOf('\n');
                        kind = text.Substring(6, (end < 0 ? text.Length : end) - 6).Trim();
                        text = end < 0 ? "" : text.Substring(end + 1);
                    }
                    list.Add(new[] { Path.GetFileNameWithoutExtension(f), kind, text });
                }
            }
            catch (Exception) { }
            return list;
        }

        /// <summary>Saves a group of controls in the toolbox under <paramref name="name"/> (replacing one of that name).</summary>
        public void SaveSnippet(string name, string kind, string code)
        {
            Directory.CreateDirectory(SnippetFolder);
            File.WriteAllText(Path.Combine(SnippetFolder, name + ".txt"), "kind: " + (kind ?? "Element") + "\n" + code);
        }

        /// <summary>Takes a group of controls out of the toolbox.</summary>
        public void DeleteSnippet(string name)
        {
            string file = Path.Combine(SnippetFolder, name + ".txt");
            if (File.Exists(file)) File.Delete(file);
        }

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
            Update("Recent", onDisk =>
            {
                // on the list as it is on disk: what another designer added stays
                var list = new List<string>();
                if (!string.IsNullOrEmpty(onDisk)) list.AddRange(onDisk.Split('|'));
                list.RemoveAll(f => string.Equals(f, file, StringComparison.OrdinalIgnoreCase));
                list.Insert(0, file);
                if (list.Count > 8) list.RemoveRange(8, list.Count - 8);
                return string.Join("|", list);
            });
        }

        private string Get(string key)
        {
            string v;
            return values.TryGetValue(key, out v) && v.Length > 0 ? v : null;
        }

        private void Set(string key, string value) { Update(key, onDisk => value ?? ""); }

        // the file read again, the key changed from its value there, the file written: one process at a time
        private void Update(string key, Func<string, string> change)
        {
            string old;
            values.TryGetValue(key, out old);
            string value = change(old);
            values[key] = value;
            Mutex mutex = null;
            bool owned = false;
            try
            {
                mutex = new Mutex(false, MutexName());
                try { owned = mutex.WaitOne(TimeSpan.FromSeconds(5)); }
                catch (AbandonedMutexException) { owned = true; }   // the other process ended while it had it: the file is ours
                var onDisk = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                ReadInto(onDisk);
                string there;
                onDisk.TryGetValue(key, out there);
                value = change(there);
                onDisk[key] = value;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var lines = new List<string>();
                foreach (KeyValuePair<string, string> kv in onDisk) lines.Add(kv.Key + "=" + kv.Value);
                File.WriteAllLines(path, lines);
                values.Clear();
                foreach (KeyValuePair<string, string> kv in onDisk) values[kv.Key] = kv.Value;   // what the others saved too
            }
            catch (Exception) { }   // not saved: remembered for this run only
            finally
            {
                if (mutex != null)
                {
                    if (owned) mutex.ReleaseMutex();
                    mutex.Dispose();
                }
            }
        }

        // a name of the mutex for this file, the same in every process (string.GetHashCode is not)
        private string MutexName()
        {
            uint hash = 2166136261;
            foreach (char c in path.ToLowerInvariant()) { hash ^= c; hash *= 16777619; }
            return "AtlasPlot.Designer.Settings." + hash.ToString("x8");
        }
    }
}
