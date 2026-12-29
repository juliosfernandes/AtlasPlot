using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace AtlasPlot.Cookbook
{
    /// <summary>
    /// Marks a class whose static <see cref="RecipeAttribute"/> methods form one cookbook page.
    /// <c>order</c> sorts the pages, <c>slug</c> names the page file (docs/cookbook/&lt;slug&gt;.md).
    /// </summary>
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

        /// <summary>The heading the page goes under in the index and the README. The pages of a section have consecutive orders.</summary>
        public string Section { get; set; }
    }

    /// <summary>
    /// Marks a class whose recipes go on the page <c>page</c>, after that page's own, in the <c>order</c> of the parts.
    /// <c>slug</c> starts the names of its figures.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class CookbookPartAttribute : Attribute
    {
        public CookbookPartAttribute(int order, string slug, string page) { Order = order; Slug = slug; Page = page; }

        public int Order { get; private set; }
        public string Slug { get; private set; }
        public string Page { get; private set; }
    }

    /// <summary>
    /// A cookbook recipe: a <c>public static void Name(Figure figure)</c> method. Its body is copied verbatim into the
    /// documentation by tools/make_docs.py, next to the figure that AtlasPlot.RenderTests renders from it, so the code
    /// on a page is always the code that drew its picture.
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

        /// <summary>Also export the figure as SVG for the docs (a link next to the PNG).</summary>
        public bool Svg { get; set; }

        /// <summary>The SVG for the docs has its text as outlines (ExportOptions.TextAsPaths).</summary>
        public bool SvgTextAsPaths { get; set; }

        /// <summary>
        /// Also export the recipe's animation as a GIF for the docs, shown instead of the PNG: the recipe adds a
        /// PlayerOverlay to the figure, and the GIF is its player's Export with the player bar drawn.
        /// </summary>
        public bool Gif { get; set; }

        /// <summary>
        /// The picture in the docs is the figure as saved, without the elements that are not exported; other recipes
        /// show the figure as it is on screen (ExportOptions.IncludeAllElements).
        /// </summary>
        public bool AsSaved { get; set; }

        /// <summary>The slug of the page that shows it, when it is not the one of its class.</summary>
        public string Page { get; set; }
    }

    /// <summary>One recipe, ready to run.</summary>
    public sealed class Recipe
    {
        internal Recipe(CookbookCategoryAttribute category, string prefix, MethodInfo method, RecipeAttribute attribute)
        {
            Category = category;
            ClassName = method.DeclaringType.Name;
            MethodName = method.Name;
            Title = attribute.Title;
            Description = attribute.Description;
            Svg = attribute.Svg;
            Gif = attribute.Gif;
            SvgTextAsPaths = attribute.SvgTextAsPaths;
            AsSaved = attribute.AsSaved;
            Build = (Action<Figure>)Delegate.CreateDelegate(typeof(Action<Figure>), method);
            Slug = prefix + "-" + Regex.Replace(method.Name, "(?<=[a-z0-9])([A-Z])", "-$1").ToLowerInvariant();
        }

        public CookbookCategoryAttribute Category { get; private set; }
        public string ClassName { get; private set; }
        public string MethodName { get; private set; }

        /// <summary>Figure file and anchor name: "&lt;slug of its class&gt;-&lt;method name in kebab-case&gt;".</summary>
        public string Slug { get; private set; }
        public string Title { get; private set; }
        public string Description { get; private set; }
        public bool Svg { get; private set; }
        public bool Gif { get; private set; }
        public bool SvgTextAsPaths { get; private set; }
        public bool AsSaved { get; private set; }
        public Action<Figure> Build { get; private set; }

        /// <summary>A new figure with the recipe applied, as the documentation shows it.</summary>
        public Figure CreateFigure()
        {
            var figure = new Figure();
            Build(figure);
            return figure;
        }

        public override string ToString() { return Category.Title + " / " + Title; }
    }

    /// <summary>All recipes, found by reflection, in page order: those of the class of the page, then those of other classes in their order.</summary>
    public static class Recipes
    {
        private static List<Recipe> all;

        public static IReadOnlyList<Recipe> All
        {
            get
            {
                if (all != null) return all;
                var classes = typeof(Recipes).Assembly.GetTypes()
                    .Select(c => new { Type = c, Category = c.GetCustomAttribute<CookbookCategoryAttribute>(), Part = c.GetCustomAttribute<CookbookPartAttribute>() })
                    .Where(c => c.Category != null || c.Part != null).ToArray();
                Dictionary<string, CookbookCategoryAttribute> pages = classes.Where(c => c.Category != null).ToDictionary(c => c.Category.Slug, c => c.Category);
                all = (from c in classes
                       let slug = c.Category != null ? c.Category.Slug : c.Part.Slug
                       let order = c.Category != null ? c.Category.Order : c.Part.Order
                       from m in c.Type.GetMethods(BindingFlags.Public | BindingFlags.Static)
                       let recipe = m.GetCustomAttribute<RecipeAttribute>()
                       where recipe != null
                       let page = pages[recipe.Page ?? (c.Category != null ? slug : c.Part.Page)]
                       orderby page.Order, page == c.Category ? 0 : 1, order, m.MetadataToken
                       select new Recipe(page, slug, m, recipe)).ToList();
                return all;
            }
        }

        public static Recipe Get(string slug) { return All.First(r => r.Slug == slug); }
    }
}
