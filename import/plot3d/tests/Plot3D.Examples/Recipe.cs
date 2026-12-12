using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Plot3D.Examples
{
    /// <summary>Marks a class whose static <see cref="RecipeAttribute"/> methods form a cookbook page.</summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class CookbookCategoryAttribute : Attribute
    {
        public CookbookCategoryAttribute(int order, string slug, string title, string description)
        {
            Order = order; Slug = slug; Title = title; Description = description;
        }

        public int Order { get; private set; }
        public string Slug { get; private set; }
        public string Title { get; private set; }
        public string Description { get; private set; }
    }

    /// <summary>
    /// A cookbook recipe: a <c>static void Name(Plot plot)</c> method. Its body is copied verbatim into the docs
    /// (tools/make_docs.py), next to the figure the render tests produce, so docs and code never drift apart.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class RecipeAttribute : Attribute
    {
        public RecipeAttribute(string title, string description)
        {
            Title = title; Description = description;
        }

        public string Title { get; private set; }
        public string Description { get; private set; }

        /// <summary>Also export an SVG for the docs (keep it for light scenes: SVG size grows with the mesh).</summary>
        public bool Svg { get; set; }
    }

    public sealed class Recipe
    {
        internal Recipe(CookbookCategoryAttribute category, MethodInfo method, RecipeAttribute attribute)
        {
            Category = category;
            MethodName = method.Name;
            Title = attribute.Title;
            Description = attribute.Description;
            Svg = attribute.Svg;
            Build = (Action<Plot>)Delegate.CreateDelegate(typeof(Action<Plot>), method);
            Slug = category.Slug + "-" + Regex.Replace(method.Name, "(?<=[a-z0-9])([A-Z])", "-$1").ToLowerInvariant();
        }

        public CookbookCategoryAttribute Category { get; private set; }
        public string MethodName { get; private set; }

        /// <summary>Figure / anchor name, e.g. "surfaces-colormap".</summary>
        public string Slug { get; private set; }
        public string Title { get; private set; }
        public string Description { get; private set; }
        public bool Svg { get; private set; }
        public Action<Plot> Build { get; private set; }

        public Plot CreatePlot()
        {
            var plot = new Plot();
            Build(plot);
            plot.AutoZoom(); // fit the camera to the final axes (fill mode, equal scale...) keeping the recipe's view
            return plot;
        }

        public override string ToString() { return Category.Title + " / " + Title; }
    }

    /// <summary>All recipes, discovered by reflection, in page order and declaration order.</summary>
    public static class Cookbook
    {
        private static List<Recipe> all;

        public static IReadOnlyList<Recipe> All
        {
            get
            {
                if (all != null) return all;
                all = new List<Recipe>();
                var categories = typeof(Cookbook).Assembly.GetTypes()
                    .Select(t => new { Type = t, Category = t.GetCustomAttribute<CookbookCategoryAttribute>() })
                    .Where(x => x.Category != null)
                    .OrderBy(x => x.Category.Order);
                foreach (var c in categories)
                {
                    var methods = c.Type.GetMethods(BindingFlags.Public | BindingFlags.Static)
                        .Select(m => new { Method = m, Recipe = m.GetCustomAttribute<RecipeAttribute>() })
                        .Where(x => x.Recipe != null)
                        .OrderBy(x => x.Method.MetadataToken);
                    foreach (var m in methods) all.Add(new Recipe(c.Category, m.Method, m.Recipe));
                }
                return all;
            }
        }

        public static IEnumerable<CookbookCategoryAttribute> Categories
        {
            get { return All.Select(r => r.Category).Distinct(); }
        }

        public static Recipe Get(string slug) { return All.First(r => r.Slug == slug); }
    }

    /// <summary>Small helpers shared by recipes (kept out of recipe bodies when they are just data).</summary>
    public static class SampleData
    {
        /// <summary>MATLAB's peaks function.</summary>
        public static double Peaks(double x, double y)
        {
            return 3 * (1 - x) * (1 - x) * Math.Exp(-x * x - (y + 1) * (y + 1))
                 - 10 * (x / 5 - x * x * x - Math.Pow(y, 5)) * Math.Exp(-x * x - y * y)
                 - 1.0 / 3 * Math.Exp(-(x + 1) * (x + 1) - y * y);
        }

        public static double Sinc(double x, double y)
        {
            double r = Math.Sqrt(x * x + y * y);
            return r < 1e-9 ? 1.0 : Math.Sin(r) / r;
        }

        /// <summary>Normally distributed random numbers (Box-Muller), deterministic for a seed.</summary>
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

        /// <summary>Lorenz system integrated with classic RK4.</summary>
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
