using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Plot3D;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A legend as a list control, for a 2D or 3D axes: a row for each plottable with a legend text, its color, and a
    /// check box that shows and hides it. It follows the axes: plottables added, removed or renamed appear in it at the
    /// next frame. <see cref="PlottableHovered"/> tells which plottable the mouse is on, so the application can
    /// emphasize it; a row's Tag is its plottable.
    /// </summary>
    public class LegendView : ListBox, IDesiredSize
    {
        private string signature = "";

        /// <summary>A legend of <paramref name="axes"/>.</summary>
        public LegendView(Axes axes)
        {
            Axes = axes ?? throw new ArgumentNullException(nameof(axes));
            SelectionMode = SelectionMode.None;
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;   // a long name is cut, as in a drawn legend
            ItemChecked += (sender, e) => SetVisible(e.Item.Tag, e.Item.IsChecked == true);
            ItemHovered += (sender, e) =>
            {
                EventHandler<PlottableEventArgs> handler = PlottableHovered;
                if (handler != null) handler(this, new PlottableEventArgs(e.Item != null ? e.Item.Tag : null));
            };
            Refresh();
        }

        /// <summary>The axes it lists.</summary>
        public Axes Axes { get; private set; }

        /// <summary>Raised when the mouse comes over another plottable's row (null: it left the rows).</summary>
        public event EventHandler<PlottableEventArgs> PlottableHovered;

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get { return new ScottPlot.PixelSize(180, Math.Max(1, Items.Count) * Style.RowHeight + 2 * Style.Inset + 2); }
        }

        private static void SetVisible(object plottable, bool visible)
        {
            var p2 = plottable as ScottPlot.IPlottable;
            var p3 = plottable as IPlottable3D;
            if (p2 != null) p2.IsVisible = visible;
            if (p3 != null) p3.IsVisible = visible;
        }

        private IEnumerable<KeyValuePair<object, ScottPlot.LegendItem>> Entries()
        {
            var axes2 = Axes as Axes2D;
            var axes3 = Axes as Axes3D;
            if (axes2 != null)
                foreach (ScottPlot.IPlottable p in axes2.Plot.GetPlottables())
                {
                    ScottPlot.LegendItem item = p.LegendItems.FirstOrDefault(i => !string.IsNullOrEmpty(i.LabelText));
                    if (item != null) yield return new KeyValuePair<object, ScottPlot.LegendItem>(p, item);
                }
            if (axes3 != null)
                foreach (IPlottable3D p in axes3.Plot.GetPlottables())
                {
                    ScottPlot.LegendItem item = p.LegendItems.FirstOrDefault(i => !string.IsNullOrEmpty(i.LabelText));
                    if (item != null) yield return new KeyValuePair<object, ScottPlot.LegendItem>(p, item);
                }
        }

        private static Color ColorOf(ScottPlot.LegendItem item)
        {
            if (item.LineColor.A > 0 && item.LineWidth > 0) return item.LineColor;
            if (item.FillColor.A > 0) return item.FillColor;
            return item.MarkerFillColor;
        }

        private static bool IsShown(object plottable)
        {
            var p2 = plottable as ScottPlot.IPlottable;
            var p3 = plottable as IPlottable3D;
            return p2 != null ? p2.IsVisible : p3 == null || p3.IsVisible;
        }

        /// <summary>Rebuilds the rows from the axes (it does so by itself when the plottables change).</summary>
        public void Refresh()
        {
            var entries = Entries().ToList();
            signature = string.Join("|", entries.Select(e => e.Key.GetHashCode() + ":" + e.Value.LabelText));
            Items.Clear();
            foreach (var entry in entries)
            {
                ViewItem row = Add(entry.Value.LabelText);
                row.Swatch = ColorOf(entry.Value);
                row.IsChecked = IsShown(entry.Key);
                row.Tag = entry.Key;
            }
        }

        /// <inheritdoc/>
        public override void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            var entries = Entries().ToList();
            string now = string.Join("|", entries.Select(e => e.Key.GetHashCode() + ":" + e.Value.LabelText));
            if (now != signature) Refresh();
            else
            {
                // colors and visibility changed elsewhere show here too
                for (int i = 0; i < Items.Count && i < entries.Count; i++)
                {
                    Items[i].Swatch = ColorOf(entries[i].Value);
                    Items[i].IsChecked = IsShown(entries[i].Key);
                }
            }
            base.Render(canvas, rect, options);
        }
    }

    /// <summary>A plottable (2D or 3D), in an event.</summary>
    public class PlottableEventArgs : EventArgs
    {
        /// <summary>For <paramref name="plottable"/> (null: none).</summary>
        public PlottableEventArgs(object plottable) { Plottable = plottable; }

        /// <summary>The plottable: a ScottPlot.IPlottable or an IPlottable3D, or null.</summary>
        public object Plottable { get; private set; }
    }
}
