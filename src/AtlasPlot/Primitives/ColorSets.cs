using System;
using System.Linq;

namespace AtlasPlot
{
    /// <summary>Colormap helpers: the full list, a default, and colormaps from your own colors.</summary>
    public static class Colormap
    {
        /// <summary>The colormap new surfaces use (Viridis unless you change it).</summary>
        public static IColormap Default { get; set; } = new Colormaps.Viridis();

        /// <summary>One instance of every built-in colormap, sorted by name.</summary>
        public static IColormap[] GetColormaps()
        {
            return typeof(Colormap).Assembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && typeof(IColormap).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) != null)
                .Select(t => (IColormap)Activator.CreateInstance(t))
                .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        /// <summary>A colormap through the given colors, evenly spaced; smooth (interpolated) or with hard steps.</summary>
        public static IColormap FromColors(Color[] colors, bool smooth = true)
        {
            return new Colormaps.Custom(colors, smooth);
        }

        /// <summary>A colormap through the given hex colors ("#RRGGBB").</summary>
        public static IColormap FromColors(string[] hexColors, bool smooth = true)
        {
            return new Colormaps.Custom(hexColors.Select(Color.FromHex).ToArray(), smooth);
        }
    }

    /// <summary>Palette helpers: the full list, a default, and palettes from your own colors.</summary>
    public static class Palette
    {
        /// <summary>The palette <c>plot.Add</c> starts with (Category10 unless you change it).</summary>
        public static IPalette Default { get; set; } = new Palettes.Category10();

        /// <summary>One instance of every built-in palette, sorted by name.</summary>
        public static IPalette[] GetPalettes()
        {
            return typeof(Palette).Assembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && typeof(IPalette).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) != null)
                .Select(t => (IPalette)Activator.CreateInstance(t))
                .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        /// <summary>A palette of <paramref name="colors"/>.</summary>
        public static IPalette FromColors(Color[] colors)
        {
            return new Palettes.Custom(colors);
        }

        /// <summary>A palette of colors given as "#RRGGBB" strings.</summary>
        public static IPalette FromColors(string[] hexColors)
        {
            return new Palettes.Custom(hexColors.Select(Color.FromHex).ToArray());
        }
    }
}
