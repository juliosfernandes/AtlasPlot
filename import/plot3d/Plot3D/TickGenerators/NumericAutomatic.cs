using System;
using System.Collections.Generic;
using System.Globalization;

namespace Plot3D.TickGenerators
{
    /// <summary>"Nice numbers" ticks: steps of 1, 2 or 5 times a power of ten.</summary>
    public class NumericAutomatic : ITickGenerator
    {
        public Tick[] Ticks { get; set; } = new Tick[0];
        public int TargetTickCount { get; set; } = 6;

        /// <summary>Converts a tick position to its label. Defaults to invariant "G6".</summary>
        public Func<double, string> LabelFormatter { get; set; } = DefaultLabelFormatter;

        public static string DefaultLabelFormatter(double value)
        {
            return value.ToString("G6", CultureInfo.InvariantCulture);
        }

        public void Regenerate(CoordinateRange range)
        {
            Ticks = Generate(range, TargetTickCount, LabelFormatter);
        }

        public static Tick[] Generate(CoordinateRange range, int targetCount, Func<double, string> formatter)
        {
            double min = range.Min, max = range.Max;
            if (!range.IsReal || !(max > min) || double.IsInfinity(max - min) || targetCount < 1)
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

        public static double NiceStep(double rawStep)
        {
            double magnitude = Math.Pow(10, Math.Floor(Math.Log10(rawStep)));
            double normalized = rawStep / magnitude;
            double nice = normalized < 1.5 ? 1 : normalized < 3 ? 2 : normalized < 7 ? 5 : 10;
            return nice * magnitude;
        }
    }
}
