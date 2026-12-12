using System;
using System.Globalization;
using System.Numerics;

namespace AtlasPlot
{
    /// <summary>
    /// RGBA color (8 bits per channel). Independent of System.Drawing and OpenTK.
    /// </summary>
    public partial struct Color : IEquatable<Color>
    {
        /// <summary>Red, 0 to 255.</summary>
        public readonly byte R;
        /// <summary>Green, 0 to 255.</summary>
        public readonly byte G;
        /// <summary>Blue, 0 to 255.</summary>
        public readonly byte B;
        /// <summary>Opacity, 0 (transparent) to 255 (opaque).</summary>
        public readonly byte A;

        /// <summary>A color from red, green, blue and opacity, 0 to 255.</summary>
        public Color(byte r, byte g, byte b, byte a = 255)
        {
            R = r; G = g; B = b; A = a;
        }

        /// <summary>A color from integer components, clamped to 0..255.</summary>
        public static Color FromRgb(int r, int g, int b, int a = 255)
        {
            return new Color(ClampByte(r), ClampByte(g), ClampByte(b), ClampByte(a));
        }

        /// <summary>A color from components between 0 and 1.</summary>
        public static Color FromFloats(double r, double g, double b, double a = 1.0)
        {
            return FromRgb((int)Math.Round(r * 255), (int)Math.Round(g * 255), (int)Math.Round(b * 255), (int)Math.Round(a * 255));
        }

        /// <summary>Parses "#RRGGBB" or "#RRGGBBAA".</summary>
        public static Color FromHex(string hex)
        {
            if (hex == null) throw new ArgumentNullException(nameof(hex));
            hex = hex.TrimStart('#');
            if (hex.Length != 6 && hex.Length != 8)
                throw new ArgumentException("Expected #RRGGBB or #RRGGBBAA", nameof(hex));

            byte r = byte.Parse(hex.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte g = byte.Parse(hex.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte b = byte.Parse(hex.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte a = hex.Length == 8
                ? byte.Parse(hex.Substring(6, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture)
                : (byte)255;
            return new Color(r, g, b, a);
        }

        /// <summary>The same color with opacity <paramref name="alpha"/> (0 to 255).</summary>
        public Color WithAlpha(byte alpha) { return new Color(R, G, B, alpha); }

        /// <summary>The same color with opacity <paramref name="alpha"/> (0 to 1).</summary>
        public Color WithAlpha(double alpha) { return new Color(R, G, B, ClampByte((int)Math.Round(alpha * 255))); }

        /// <summary>The components as floats between 0 and 1 (R, G, B, A).</summary>
        public Vector4 ToVector4() { return new Vector4(R / 255f, G / 255f, B / 255f, A / 255f); }

        /// <summary>The color a fraction <paramref name="t"/> of the way from <paramref name="a"/> (0) to <paramref name="b"/> (1).</summary>
        public static Color Lerp(Color a, Color b, double t)
        {
            t = t < 0 ? 0 : (t > 1 ? 1 : t);
            return FromRgb(
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t),
                (int)Math.Round(a.A + (b.A - a.A) * t));
        }

        private static byte ClampByte(int v) { return (byte)(v < 0 ? 0 : (v > 255 ? 255 : v)); }

        /// <inheritdoc/>
        public bool Equals(Color other) { return R == other.R && G == other.G && B == other.B && A == other.A; }
        /// <inheritdoc/>
        public override bool Equals(object obj) { return obj is Color && Equals((Color)obj); }
        /// <inheritdoc/>
        public override int GetHashCode() { return (R << 24) | (G << 16) | (B << 8) | A; }
        /// <summary>True if all components are equal.</summary>
        public static bool operator ==(Color a, Color b) { return a.Equals(b); }
        /// <summary>True if some component differs.</summary>
        public static bool operator !=(Color a, Color b) { return !a.Equals(b); }
        /// <inheritdoc/>
        public override string ToString() { return string.Format("#{0:X2}{1:X2}{2:X2}{3:X2}", R, G, B, A); }
    }

    /// <summary>Common colors; the reds, greens, blues and orange are matplotlib's.</summary>
    public static class Colors
    {
        /// <summary>White.</summary>
        public static readonly Color White = new Color(255, 255, 255);
        /// <summary>Black.</summary>
        public static readonly Color Black = new Color(0, 0, 0);
        /// <summary>Middle gray.</summary>
        public static readonly Color Gray = new Color(128, 128, 128);
        /// <summary>Light gray.</summary>
        public static readonly Color LightGray = new Color(211, 211, 211);
        /// <summary>matplotlib's red (#D62728).</summary>
        public static readonly Color Red = new Color(214, 39, 40);
        /// <summary>matplotlib's green (#2CA02C).</summary>
        public static readonly Color Green = new Color(44, 160, 44);
        /// <summary>matplotlib's blue (#1F77B4).</summary>
        public static readonly Color Blue = new Color(31, 119, 180);
        /// <summary>matplotlib's orange (#FF7F0E).</summary>
        public static readonly Color Orange = new Color(255, 127, 14);
        /// <summary>Fully transparent.</summary>
        public static readonly Color Transparent = new Color(0, 0, 0, 0);
    }
}
