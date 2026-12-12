using System;

namespace AtlasPlot.Cookbook
{
    /// <summary>
    /// Data shared by recipes. Recipes call these instead of generating data inline, so that each recipe body shows
    /// only how to use AtlasPlot. Everything here is deterministic: the same figure on every run.
    /// </summary>
    public static class SampleData
    {
        /// <summary>MATLAB's peaks function.</summary>
        public static double Peaks(double x, double y)
        {
            return 3 * (1 - x) * (1 - x) * Math.Exp(-x * x - (y + 1) * (y + 1))
                 - 10 * (x / 5 - x * x * x - Math.Pow(y, 5)) * Math.Exp(-x * x - y * y)
                 - 1.0 / 3 * Math.Exp(-(x + 1) * (x + 1) - y * y);
        }

        /// <summary><paramref name="count"/> evenly spaced values from <paramref name="start"/> to <paramref name="end"/>.</summary>
        public static double[] Linspace(double start, double end, int count)
        {
            var values = new double[count];
            for (int i = 0; i < count; i++) values[i] = count == 1 ? start : start + (end - start) * i / (count - 1);
            return values;
        }

        /// <summary>sin(x) over <paramref name="count"/> points of one period, scaled and shifted.</summary>
        public static double[] Sin(int count, double amplitude = 1, double phase = 0)
        {
            var values = new double[count];
            for (int i = 0; i < count; i++) values[i] = amplitude * Math.Sin(2 * Math.PI * i / (count - 1) + phase);
            return values;
        }

        /// <summary>Normally distributed random numbers (Box-Muller), deterministic for a seed.</summary>
        public static double[] RandomNormal(int seed, int count, double mean = 0, double std = 1)
        {
            var random = new Random(seed);
            var values = new double[count];
            for (int i = 0; i < count; i++)
            {
                double u1 = 1 - random.NextDouble(), u2 = random.NextDouble();
                values[i] = mean + std * Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
            }
            return values;
        }
    }
}
