using System;
using System.Globalization;
using System.Numerics;

namespace Plot3D
{
    /// <summary>
    /// RGBA color (8 bits per channel). Independent of System.Drawing and OpenTK.
    /// </summary>
    public struct Color : IEquatable<Color>
    {
        public readonly byte R;
        public readonly byte G;
        public readonly byte B;
        public readonly byte A;

        public Color(byte r, byte g, byte b, byte a = 255)
        {
            R = r; G = g; B = b; A = a;
        }

        public static Color FromRgb(int r, int g, int b, int a = 255)
        {
            return new Color(ClampByte(r), ClampByte(g), ClampByte(b), ClampByte(a));
        }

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

        public Color WithAlpha(byte alpha) { return new Color(R, G, B, alpha); }

        public Color WithAlpha(double alpha) { return new Color(R, G, B, ClampByte((int)Math.Round(alpha * 255))); }

        public Vector4 ToVector4() { return new Vector4(R / 255f, G / 255f, B / 255f, A / 255f); }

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

        public bool Equals(Color other) { return R == other.R && G == other.G && B == other.B && A == other.A; }
        public override bool Equals(object obj) { return obj is Color && Equals((Color)obj); }
        public override int GetHashCode() { return (R << 24) | (G << 16) | (B << 8) | A; }
        public static bool operator ==(Color a, Color b) { return a.Equals(b); }
        public static bool operator !=(Color a, Color b) { return !a.Equals(b); }
        public override string ToString() { return string.Format("#{0:X2}{1:X2}{2:X2}{3:X2}", R, G, B, A); }
    }

    public static class Colors
    {
        public static readonly Color White = new Color(255, 255, 255);
        public static readonly Color Black = new Color(0, 0, 0);
        public static readonly Color Gray = new Color(128, 128, 128);
        public static readonly Color LightGray = new Color(211, 211, 211);
        public static readonly Color Red = new Color(214, 39, 40);
        public static readonly Color Green = new Color(44, 160, 44);
        public static readonly Color Blue = new Color(31, 119, 180);
        public static readonly Color Orange = new Color(255, 127, 14);
        public static readonly Color Transparent = new Color(0, 0, 0, 0);
    }

    /// <summary>Default categorical palette (Category10), used by <see cref="PlottableAdder"/>.</summary>
    public static class Palette
    {
        public static readonly Color[] Category10 =
        {
            Color.FromHex("#1f77b4"), Color.FromHex("#ff7f0e"), Color.FromHex("#2ca02c"),
            Color.FromHex("#d62728"), Color.FromHex("#9467bd"), Color.FromHex("#8c564b"),
            Color.FromHex("#e377c2"), Color.FromHex("#7f7f7f"), Color.FromHex("#bcbd22"),
            Color.FromHex("#17becf"),
        };
    }
}
