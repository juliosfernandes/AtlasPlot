using System;
using System.Collections.Generic;
using System.Globalization;
using CoordinateRange = ScottPlot.CoordinateRange;
using Tick = ScottPlot.Tick;

namespace AtlasPlot.Plot3D.TickGenerators
{
    /// <summary>
    /// Ticks of an axis of dates, whose values are days as <see cref="DateTime.ToOADate"/> gives them (as in ScottPlot's date
    /// axes): at whole seconds, minutes, hours, days, months or years, whichever fits the limits, labeled to match.
    /// </summary>
    public class DateTimeAutomatic : ITickGenerator
    {
        private enum Unit { Second, Minute, Hour, Day, Month, Year }

        private struct Step
        {
            public readonly Unit Unit;
            public readonly int Count;
            public readonly double Days;
            public Step(Unit unit, int count, double days) { Unit = unit; Count = count; Days = days; }
        }

        private static readonly Step[] Steps = MakeSteps();

        private static Step[] MakeSteps()
        {
            var steps = new List<Step>();
            foreach (int n in new[] { 1, 2, 5, 10, 15, 30 }) steps.Add(new Step(Unit.Second, n, n / 86400.0));
            foreach (int n in new[] { 1, 2, 5, 10, 15, 30 }) steps.Add(new Step(Unit.Minute, n, n / 1440.0));
            foreach (int n in new[] { 1, 2, 3, 6, 12 }) steps.Add(new Step(Unit.Hour, n, n / 24.0));
            foreach (int n in new[] { 1, 2, 7, 14 }) steps.Add(new Step(Unit.Day, n, n));
            foreach (int n in new[] { 1, 2, 3, 6 }) steps.Add(new Step(Unit.Month, n, n * 30.44));
            for (int power = 1; power <= 1000; power *= 10)
                foreach (int n in new[] { 1, 2, 5 }) steps.Add(new Step(Unit.Year, n * power, n * power * 365.25));
            return steps.ToArray();
        }

        /// <inheritdoc/>
        public Tick[] Ticks { get; set; } = new Tick[0];
        /// <inheritdoc/>
        public int TargetTickCount { get; set; } = 5;

        /// <summary>Converts the date of a tick to its label; null (the default) chooses a format that fits the distance between ticks.</summary>
        public Func<DateTime, string> LabelFormatter { get; set; }

        /// <summary>The language of the names of months in the labels: the invariant (English) one by default.</summary>
        public CultureInfo Culture { get; set; } = CultureInfo.InvariantCulture;

        /// <inheritdoc/>
        public void Regenerate(CoordinateRange range)
        {
            Ticks = new Tick[0];
            // the dates that DateTime.FromOADate takes: the years 100 to 9999
            if (!range.IsReal() || !(range.Max > range.Min) || range.Min < -657434 || range.Max > 2958465) return;
            double wanted = range.Span / Math.Max(1, TargetTickCount);
            if (wanted < 1.0 / 86400)
            {
                // less than a second between ticks: round fractions of a second from the start of the second
                double second = Math.Floor(range.Min * 86400);
                var seconds = new CoordinateRange(range.Min * 86400 - second, range.Max * 86400 - second);
                DateTime from = DateTime.FromOADate(second / 86400);
                var parts = new List<Tick>();
                foreach (Tick t in NumericAutomatic.Generate(seconds, TargetTickCount, v => string.Empty))
                    parts.Add(new Tick((second + t.Position) / 86400, Label(Round(from).AddTicks((long)Math.Round(t.Position * TimeSpan.TicksPerSecond)), "HH:mm:ss.FFFFFF")));
                Ticks = parts.ToArray();
                return;
            }

            Step step = Steps[Steps.Length - 1];
            foreach (Step s in Steps) if (s.Days >= wanted * 0.8) { step = s; break; }

            var ticks = new List<Tick>();
            string format = step.Unit == Unit.Second ? "HH:mm:ss" : step.Unit == Unit.Minute ? "HH:mm" : step.Unit == Unit.Hour ? "MMM d HH:mm"
                          : step.Unit == Unit.Day ? "MMM d" : step.Unit == Unit.Month ? "MMM yyyy" : "yyyy";
            DateTime t0 = First(Round(DateTime.FromOADate(range.Min)), step);
            for (int i = 0; i < 1000; i++)
            {
                DateTime t;
                try { t = Add(t0, step, i); }
                catch (ArgumentOutOfRangeException) { break; }   // past the year 9999
                if (t.Year < 100) continue;   // before the first date that has a number
                double position = t.ToOADate();
                if (position > range.Max) break;
                if (position >= range.Min) ticks.Add(new Tick(position, Label(t, format)));
            }
            Ticks = ticks.ToArray();
        }

        // FromOADate keeps milliseconds; the ends of a second it may have missed by one
        private static DateTime Round(DateTime t)
        {
            long half = TimeSpan.TicksPerMillisecond;
            long rest = t.Ticks % TimeSpan.TicksPerSecond;
            return rest >= TimeSpan.TicksPerSecond - half ? t.AddTicks(TimeSpan.TicksPerSecond - rest) : t;
        }

        private string Label(DateTime t, string format) { return LabelFormatter != null ? LabelFormatter(t) : t.ToString(format, Culture); }

        // the last multiple of the step before a date
        private static DateTime First(DateTime t, Step step)
        {
            switch (step.Unit)
            {
                case Unit.Year: return new DateTime(Math.Max(1, t.Year / step.Count * step.Count), 1, 1);
                case Unit.Month: return new DateTime(t.Year, (t.Month - 1) / step.Count * step.Count + 1, 1);
                // days from a Monday, so weeks start on one
                case Unit.Day: return new DateTime(1, 1, 1).AddDays((t.Date - new DateTime(1, 1, 1)).Days / step.Count * step.Count);
                default:
                    long length = (step.Unit == Unit.Hour ? TimeSpan.TicksPerHour : step.Unit == Unit.Minute ? TimeSpan.TicksPerMinute : TimeSpan.TicksPerSecond) * step.Count;
                    return new DateTime(t.Ticks / length * length);
            }
        }

        private static DateTime Add(DateTime t, Step step, int i)
        {
            switch (step.Unit)
            {
                case Unit.Year: return t.Year == 1 && step.Count > 1 && i > 0 ? new DateTime(step.Count * i, 1, 1) : t.AddYears(step.Count * i);
                case Unit.Month: return t.AddMonths(step.Count * i);
                case Unit.Day: return t.AddDays(step.Count * i);
                case Unit.Hour: return t.AddHours(step.Count * i);
                case Unit.Minute: return t.AddMinutes(step.Count * i);
                default: return t.AddSeconds(step.Count * i);
            }
        }
    }
}
