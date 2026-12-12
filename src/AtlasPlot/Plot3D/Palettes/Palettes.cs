using System;
using System.Linq;

namespace AtlasPlot.Plot3D.Palettes
{
    /// <summary>Palette from a list of hex colors ("#RRGGBB").</summary>
    public abstract class HexPalette : IPalette
    {
        protected HexPalette(string name, string description, string[] hex)
        {
            Name = name;
            Description = description ?? "";
            Colors = hex.Select(Color.FromHex).ToArray();
        }

        public string Name { get; private set; }
        public string Description { get; private set; }
        public Color[] Colors { get; private set; }

        public Color GetColor(int index)
        {
            return Colors[((index % Colors.Length) + Colors.Length) % Colors.Length];
        }
    }

    /// <summary>Any list of colors as a palette.</summary>
    public class Custom : IPalette
    {
        public Custom(Color[] colors, string name = "Custom", string description = "")
        {
            if (colors == null || colors.Length == 0) throw new ArgumentException("At least one color is required");
            Colors = (Color[])colors.Clone();
            Name = name;
            Description = description ?? "";
        }

        public string Name { get; private set; }
        public string Description { get; private set; }
        public Color[] Colors { get; private set; }

        public Color GetColor(int index)
        {
            return Colors[((index % Colors.Length) + Colors.Length) % Colors.Length];
        }
    }

    /// <summary><see cref="ColorblindFriendly"/> with every color inverted, for dark backgrounds.</summary>
    public class ColorblindFriendlyDark : Custom
    {
        public ColorblindFriendlyDark()
            : base(new ColorblindFriendly().Colors.Select(c => new Color((byte)(255 - c.R), (byte)(255 - c.G), (byte)(255 - c.B), c.A)).ToArray(),
                   "Colorblind Friendly (inverted)", new ColorblindFriendly().Description)
        { }
    }
}
