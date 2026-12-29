using System;

namespace AtlasPlot.Cookbook
{
    /// <summary>
    /// Data shared by recipes. Recipes call these instead of generating data inline, so that each recipe body shows
    /// only how to use AtlasPlot. Everything here is deterministic: the same figure on every run.
    /// </summary>
    public static class SampleData
    {
        /// <summary>A data file of the cookbook (the Assets folder, embedded in the assembly), e.g. "interlagos.csv".</summary>
        public static System.IO.Stream Asset(string name)
        {
            System.IO.Stream stream = typeof(SampleData).Assembly.GetManifestResourceStream("AtlasPlot.Cookbook.Assets." + name);
            if (stream == null) throw new System.IO.FileNotFoundException("no cookbook asset " + name);
            return stream;
        }

        /// <summary>
        /// The path of a cookbook data file on disk, for recipes that show reading a file: the asset is copied to the
        /// temporary folder the first time.
        /// </summary>
        public static string AssetFile(string name)
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "AtlasPlot.Cookbook", name);
            if (!System.IO.File.Exists(path))
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                using (System.IO.Stream source = Asset(name))
                using (System.IO.FileStream target = System.IO.File.Create(path))
                    source.CopyTo(target);
            }
            return path;
        }

        /// <summary><paramref name="count"/> uniformly distributed random numbers between <paramref name="min"/> and <paramref name="max"/>.</summary>
        public static double[] RandomUniform(Random random, int count, double min, double max)
        {
            var values = new double[count];
            for (int i = 0; i < count; i++) values[i] = min + (max - min) * random.NextDouble();
            return values;
        }

        /// <summary>
        /// What the Save buttons and menu items of the recipes do: saves the figure in the temporary folder, as PNG, SVG or
        /// PDF, and says where in a toast.
        /// </summary>
        public static void Save(Figure figure, string format = "PNG", string name = "figure")
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), name + "." + format.ToLowerInvariant());
            if (format == "SVG") figure.SaveSvg(path, 1280, 720);
            else if (format == "PDF") figure.SavePdf(path, 1280, 720);
            else figure.SavePng(path, 1280, 720);
            Controls.FigureToastExtensions.Toasts(figure).Show("Saved as " + path, Controls.ToastKind.Success);
        }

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

        /// <summary>sin(r) / r with r = √(x² + y²): a central peak with decaying rings.</summary>
        public static double Sinc(double x, double y)
        {
            double r = Math.Sqrt(x * x + y * y);
            return r < 1e-9 ? 1.0 : Math.Sin(r) / r;
        }

        /// <summary>Normally distributed random numbers (Box-Muller) drawn from <paramref name="random"/>.</summary>
        public static double[] RandomNormal(Random random, int count, double mean = 0, double std = 1)
        {
            var values = new double[count];
            for (int i = 0; i < count; i++)
            {
                double u1 = 1 - random.NextDouble(), u2 = random.NextDouble();
                values[i] = mean + std * Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
            }
            return values;
        }

        /// <summary>The Lorenz system integrated with classic RK4.</summary>
        public static void Lorenz(int count, double dt, out double[] xs, out double[] ys, out double[] zs)
        {
            const double sigma = 10, rho = 28, beta = 8.0 / 3;
            xs = new double[count]; ys = new double[count]; zs = new double[count];
            double x = 1, y = 1, z = 1;
            Func<double, double, double, double[]> f = (a, b, c) => new[] { sigma * (b - a), a * (rho - c) - b, a * b - beta * c };
            for (int i = 0; i < count; i++)
            {
                var k1 = f(x, y, z);
                var k2 = f(x + dt / 2 * k1[0], y + dt / 2 * k1[1], z + dt / 2 * k1[2]);
                var k3 = f(x + dt / 2 * k2[0], y + dt / 2 * k2[1], z + dt / 2 * k2[2]);
                var k4 = f(x + dt * k3[0], y + dt * k3[1], z + dt * k3[2]);
                x += dt / 6 * (k1[0] + 2 * k2[0] + 2 * k3[0] + k4[0]);
                y += dt / 6 * (k1[1] + 2 * k2[1] + 2 * k3[1] + k4[1]);
                z += dt / 6 * (k1[2] + 2 * k2[2] + 2 * k3[2] + k4[2]);
                xs[i] = x; ys[i] = y; zs[i] = z;
            }
        }
    }
}
