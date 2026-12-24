using System;
using System.Linq;
using AtlasPlot.Plot3D.TickGenerators;
using Xunit;
using CoordinateRange = ScottPlot.CoordinateRange;
using Tick = ScottPlot.Tick;

namespace AtlasPlot.Tests
{
    public class TickTests
    {
        private static Tick[] Major(AtlasPlot.Plot3D.ITickGenerator generator, double min, double max)
        {
            generator.Regenerate(new CoordinateRange(min, max));
            return generator.Ticks.Where(t => t.IsMajor).ToArray();
        }

        [Fact]
        public void Numeric_ticks_are_round_and_inside()
        {
            Tick[] ticks = Major(new NumericAutomatic(), -0.95, 1.05);
            Assert.Contains(ticks, t => t.Position == 0 && t.Label == "0");
            Assert.All(ticks, t => Assert.InRange(t.Position, -0.95, 1.05));
            Assert.InRange(ticks.Length, 3, 11);
        }

        [Fact]
        public void Numeric_ticks_of_a_bad_range_are_none()
        {
            Assert.Empty(Major(new NumericAutomatic(), 1, 1));
            Assert.Empty(Major(new NumericAutomatic(), double.NaN, 1));
        }

        [Fact]
        public void Log_ticks_are_the_powers_of_ten_with_nine_minor_steps()
        {
            var generator = new LogAutomatic();
            Tick[] ticks = Major(generator, 1, 10000);
            Assert.Equal(new[] { "1", "10", "100", "1000", "10000" }, ticks.Select(t => t.Label).ToArray());
            Assert.Equal(4 * 8, generator.Ticks.Count(t => !t.IsMajor));
        }

        [Fact]
        public void Log_ticks_skip_powers_when_there_are_many()
        {
            Tick[] ticks = Major(new LogAutomatic(), 1e-12, 1e12);
            Assert.InRange(ticks.Length, 3, 8);
            Assert.Contains(ticks, t => t.Position == 1);
        }

        [Fact]
        public void Log_ticks_within_a_decade_are_round_values()
        {
            Tick[] ticks = Major(new LogAutomatic(), 22, 38);
            Assert.True(ticks.Length >= 3);
            Assert.All(ticks, t => Assert.InRange(t.Position, 22, 38));
        }

        [Fact]
        public void Log_ticks_need_positive_limits()
        {
            Assert.Empty(Major(new LogAutomatic(), -1, 10));
        }

        [Theory]
        [InlineData("2026-01-01", "2026-12-31", "yyyy")]
        [InlineData("2026-03-02", "2026-03-20", "MMM d")]
        [InlineData("2026-03-02T06:00", "2026-03-02T18:00", "HH:mm")]
        [InlineData("2026-03-02T06:00:00", "2026-03-02T06:00:40", "HH:mm:ss")]
        [InlineData("1950-01-01", "2026-01-01", "yyyy")]
        [InlineData("0200-01-01", "9000-01-01", "yyyy")]
        public void Date_ticks_fall_on_whole_units(string from, string to, string format)
        {
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            DateTime start = DateTime.Parse(from, culture), end = DateTime.Parse(to, culture);
            Tick[] ticks = Major(new DateTimeAutomatic(), start.ToOADate(), end.ToOADate());
            Assert.InRange(ticks.Length, 2, 12);
            foreach (Tick t in ticks)
            {
                Assert.InRange(t.Position, start.ToOADate(), end.ToOADate());
                DateTime date = DateTime.FromOADate(t.Position);
                Assert.Contains(date.ToString(format, culture), t.Label);
                Assert.Equal(0, date.Millisecond);
                if (format == "yyyy") Assert.Equal(1, date.Day);
            }
        }

        [Fact]
        public void Date_ticks_below_a_second()
        {
            double start = new DateTime(2026, 3, 2, 6, 0, 0).ToOADate();
            Tick[] ticks = Major(new DateTimeAutomatic(), start, start + 0.5 / 86400);
            Assert.InRange(ticks.Length, 3, 12);
            Assert.Equal("06:00:00.1", ticks.First(t => t.Position > start + 0.05 / 86400).Label);
        }

        [Fact]
        public void Date_ticks_outside_the_calendar_are_none()
        {
            Assert.Empty(Major(new DateTimeAutomatic(), -1e9, 1e9));
        }
    }
}
