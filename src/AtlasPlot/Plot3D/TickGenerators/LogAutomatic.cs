using System;
using System.Collections.Generic;
using System.Globalization;
using CoordinateRange = ScottPlot.CoordinateRange;
using Tick = ScottPlot.Tick;

namespace AtlasPlot.Plot3D.TickGenerators
{
    /// <summary>
    /// Ticks of a logarithmic axis (<see cref="IAxis3D.Scale"/>): the powers of ten, every second or third of them when there
    /// are many, with minor ticks at 2, 3, ... 9 times each. Limits within a decade or so get round values in between.
    /// </summary>
    public class LogAutomatic : ITickGenerator
    {
        /// <inheritdoc/>
        public Tick[] Ticks { get; set; } = new Tick[0];
        /// <inheritdoc/>
        public int TargetTickCount { get; set; } = 6;

        /// <summary>Makes the minor ticks between the powers of ten. True by default.</summary>
        public bool ShowMinorTicks { get; set; } = true;

        /// <summary>Converts a tick position to its label. By default up to six digits, 1E+06 from a million on.</summary>
        public Func<double, string> LabelFormatter { get; set; } = v => v.ToString(v >= 1e-4 && v < 1e6 ? "G6" : "0.######E+00", CultureInfo.InvariantCulture);

        /// <inheritdoc/>
        public void Regenerate(CoordinateRange range)
        {
            var ticks = new List<Tick>();
            if (range.IsReal() && range.Min > 0 && range.Max > range.Min)
            {
                double low = Math.Log10(range.Min), high = Math.Log10(range.Max), eps = 1e-9 * Math.Max(1, high - low);
                int first = (int)Math.Ceiling(low - eps), last = (int)Math.Floor(high + eps);
                if (last - first < 1) AddWithinDecade(ticks, range);
                else
                {
                    int step = Math.Max(1, (int)Math.Ceiling((last - first) / (double)Math.Max(1, TargetTickCount)));
                    for (int e = first - 1; e <= last; e++)
                    {
                        double power = Math.Pow(10, e);
                        // counted from 10^0, so they stay where they are while the limits move
                        if (e >= first) ticks.Add(e % step == 0 ? new Tick(power, LabelFormatter(power)) : new Tick(power, string.Empty, false));
                        if (!ShowMinorTicks || step > 1) continue;
                        for (int m = 2; m <= 9; m++)
                            if (m * power >= range.Min && m * power <= range.Max) ticks.Add(new Tick(m * power, string.Empty, false));
                    }
                }
            }
            Ticks = ticks.ToArray();
        }

        private void AddWithinDecade(List<Tick> ticks, CoordinateRange range)
        {
            // 1, 2 and 5 times the powers of ten if the limits hold a few of them, else evenly spaced round values
            for (int e = (int)Math.Floor(Math.Log10(range.Min)); e <= (int)Math.Ceiling(Math.Log10(range.Max)); e++)
                foreach (int m in new[] { 1, 2, 5 })
                {
                    double v = m * Math.Pow(10, e);
                    if (v >= range.Min && v <= range.Max) ticks.Add(new Tick(v, LabelFormatter(v)));
                }
            if (ticks.Count >= 3) return;
            ticks.Clear();
            ticks.AddRange(NumericAutomatic.Generate(range, TargetTickCount, LabelFormatter));
        }
    }
}
