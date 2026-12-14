using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing.Design;
using System.Linq;
using System.Windows.Forms;
using AtlasPlot.WinForms;
using AtlasPlot.WinForms.Inspection;

namespace AtlasPlot.Demo
{
    internal static partial class Smoke
    {
        /// <summary>
        /// Opens every node of the property panel (three levels) and, for every property of every object, reads the
        /// value, its text, its parts, its list of values and its editor, as the grid does. Appends the counts and the
        /// failures to the report; returns the number of failures.
        /// </summary>
        private static int InspectorCheck(FigureInspector inspector, string path)
        {
            TreeView tree = Find<TreeView>(inspector);
            int objects = 0, properties = 0, failures = 0;
            var report = new List<string>();
            var queue = new Queue<KeyValuePair<TreeNode, int>>();
            foreach (TreeNode n in tree.Nodes) queue.Enqueue(new KeyValuePair<TreeNode, int>(n, 0));
            while (queue.Count > 0)
            {
                KeyValuePair<TreeNode, int> item = queue.Dequeue();
                TreeNode node = item.Key;
                tree.SelectedNode = node;   // the grid shows it
                Application.DoEvents();
                if (node.Tag != null && !(node.Tag is System.Collections.IEnumerable && !(node.Tag is Figure)))
                {
                    objects++;
                    foreach (PropertyDescriptor d in new InspectedObject(node.Tag).GetProperties())
                    {
                        properties++;
                        try
                        {
                            object value = d.GetValue(node.Tag);
                            TypeConverter c = d.Converter;
                            c.ConvertTo(null, null, value, typeof(string));
                            if (value != null && c.GetPropertiesSupported(null))
                                foreach (PropertyDescriptor part in c.GetProperties(null, value, null)) part.GetValue(value);
                            if (c.GetStandardValuesSupported(null)) c.GetStandardValues(null);
                            d.GetEditor(typeof(UITypeEditor));
                        }
                        catch (Exception ex)
                        {
                            failures++;
                            if (report.Count < 20) report.Add("  " + node.Text + " . " + d.Name + ": " + ex.GetType().Name + ": " + ex.Message);
                        }
                    }
                }
                if (item.Value < 3)
                {
                    node.Expand();
                    foreach (TreeNode child in node.Nodes) queue.Enqueue(new KeyValuePair<TreeNode, int>(child, item.Value + 1));
                }
            }
            System.IO.File.AppendAllText(System.IO.Path.ChangeExtension(path, ".txt"),
                "inspector: " + objects + " objects, " + properties + " properties, " + failures + " failures\r\n"
                + string.Join("\r\n", report) + (report.Count > 0 ? "\r\n" : ""));
            return failures;
        }

        private static T Find<T>(Control parent) where T : Control
        {
            foreach (Control c in parent.Controls)
            {
                var t = c as T ?? Find<T>(c);
                if (t != null) return t;
            }
            return null;
        }
    }
}
