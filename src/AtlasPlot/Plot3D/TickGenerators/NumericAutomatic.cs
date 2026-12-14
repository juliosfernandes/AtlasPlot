using System;
using System.Collections.Generic;
using System.Globalization;
using CoordinateRange = ScottPlot.CoordinateRange;
using Tick = ScottPlot.Tick;

namespace AtlasPlot.Plot3D.TickGenerators
{
    /// <summary>"Nice numbers" ticks: steps of 1, 2 or 5 times a power of ten.</summary>
    public class NumericAutomatic : ITickGenerator
    {
        /// <inheritdoc/>
        public Tick[] Ticks { get; set; } = new Tick[0];
        /// <inheritdoc/>
        public int TargetTickCount { get; set; } = 6;

        /// <summary>
        /// Minor intervals per major interval (0 = no minor ticks; -1 = automatic: 4 when the major step is 2·10ⁿ,
        /// otherwise 5). Minor ticks have <see cref="Tick.IsMajor"/> false and an empty label.
        /// </summary>
        public int MinorTickDivisions { get; set; } = -1;

        /// <summary>Converts a tick position to its label. Defaults to invariant "G6".</summary>
        public Func<double, string> LabelFormatter { get; set; } = DefaultLabelFormatter;

        /// <summary>Formats a tick value: few digits, no trailing zeros.</summary>
        public static string DefaultLabelFormatter(double value)
        {
            return value.ToString("G6", CultureInfo.InvariantCulture);
        }

        /// <inheritdoc/>
        public void Regenerate(CoordinateRange range)
        {
            Tick[] major = Generate(range, TargetTickCount, LabelFormatter);
            Ticks = MinorTickDivisions == 0 || major.Length < 2 ? major : WithMinorTicks(major, range, MinorTickDivisions);
        }

        /// <summary>Adds minor ticks between (and beyond) the major ticks, inside the range.</summary>
        internal static Tick[] WithMinorTicks(Tick[] major, CoordinateRange range, int divisions)
        {
            double step = major[1].Position - major[0].Position;
            if (divisions < 0)
            {
                double mantissa = step / Math.Pow(10, Math.Floor(Math.Log10(step)));
                divisions = Math.Abs(mantissa - 2) < 1e-6 ? 4 : 5;
            }
            double minorStep = step / divisions;
            double eps = minorStep * 1e-6;

            var ticks = new List<Tick>(major);
            double start = major[0].Position - step;
            for (int i = 0; i <= (major.Length + 1) * divisions; i++)
            {
                double t = start + i * minorStep;
                if (t < range.Min - eps || t > range.Max + eps) continue;
                if (i % divisions == 0) continue; // a major tick
                ticks.Add(new Tick(t, string.Empty, false));
            }
            ticks.Sort((a, b) => a.Position.CompareTo(b.Position));
            return ticks.ToArray();
        }

        /// <summary>About <paramref name="targetCount"/> major ticks at nice steps over <paramref name="range"/>.</summary>
        internal static Tick[] Generate(CoordinateRange range, int targetCount, Func<double, string> formatter)
        {
            double min = range.Min, max = range.Max;
            if (!range.IsReal() || !(max > min) || double.IsInfinity(max - min) || targetCount < 1)
                return new Tick[0];

            double step = NiceStep((max - min) / targetCount);
            double first = Math.Ceiling(min / step) * step;
            double eps = step * 1e-9;

            var ticks = new List<Tick>();
            for (int i = 0; i < 1000; i++)
            {
                double t = first + i * step;
                if (t > max + eps) break;
                if (Math.Abs(t) < eps) t = 0; // avoid "-0" and 1e-17 labels
                ticks.Add(new Tick(t, formatter(t)));
            }
            return ticks.ToArray();
        }

        /// <summary>The nice step (1, 2 or 5 × 10^n) nearest above <paramref name="rawStep"/>.</summary>
        internal static double NiceStep(double rawStep)
        {
            double magnitude = Math.Pow(10, Math.Floor(Math.Log10(rawStep)));
            double normalized = rawStep / magnitude;
            double nice = normalized < 1.5 ? 1 : normalized < 3 ? 2 : normalized < 7 ? 5 : 10;
            return nice * magnitude;
        }
    }
}
