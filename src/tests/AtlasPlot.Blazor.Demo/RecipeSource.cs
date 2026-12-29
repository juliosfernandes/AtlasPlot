using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using AtlasPlot.Cookbook;

namespace AtlasPlot.Blazor.Demo
{
    /// <summary>
    /// The C# code of a recipe: the body of its method, cut from the sources embedded in the assembly as
    /// tools/make_docs.py cuts it for the documentation.
    /// </summary>
    internal static class RecipeSource
    {
        private const string Prefix = "AtlasPlot.Cookbook.Source.";
        private static string[] files;
        private static readonly Dictionary<string, string> found = new Dictionary<string, string>();

        private static readonly Regex tokens = new Regex(
            @"(?<c>//[^\n]*)|(?<s>""(?:[^""\\\n]|\\.)*""|'(?:[^'\\\n]|\\.)+')"
            + @"|(?<k>\b(?:as|async|await|bool|break|byte|case|char|const|continue|default|do|double|else|false|float|for|foreach|if|in|int|is|long|new|null|object|out|params|private|public|readonly|ref|return|static|string|switch|this|throw|true|try|typeof|using|var|void|while)\b)"
            + @"|(?<n>\b\d[\w.]*)|(?<t>(?<![.\w])[A-Z]\w*)", RegexOptions.CultureInvariant);

        /// <summary>The code of <paramref name="recipe"/>, without the indentation of its method.</summary>
        public static string Of(Recipe recipe)
        {
            string code;
            if (found.TryGetValue(recipe.Slug, out code)) return code;
            if (files == null)
            {
                Assembly assembly = typeof(RecipeSource).Assembly;
                files = assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)).Select(n =>
                {
                    using (var reader = new StreamReader(assembly.GetManifestResourceStream(n))) return reader.ReadToEnd().Replace("\r\n", "\n");
                }).ToArray();
            }
            var type = new Regex(@"^    public (?:static |sealed |partial )*class " + recipe.ClassName + @"\b", RegexOptions.Multiline);
            foreach (string text in files)
            {
                Match start = type.Match(text);
                if (!start.Success) continue;
                int method = text.IndexOf("public static void " + recipe.MethodName + "(Figure figure)", start.Index, StringComparison.Ordinal);
                Match next = Regex.Match(text.Substring(start.Index + start.Length), @"^    public [\w ]*class ", RegexOptions.Multiline);
                if (method < 0 || next.Success && method > start.Index + start.Length + next.Index) continue;   // a part in another file
                code = Unindented(Body(text, text.IndexOf('{', method) + 1));
                break;
            }
            return found[recipe.Slug] = code ?? "// the code is in the documentation";
        }

        // from after the opening brace to the one that closes it; braces in strings do not count
        private static string Body(string text, int start)
        {
            int depth = 1, i = start;
            for (; depth > 0; i++)
            {
                char c = text[i];
                if (c == '{') depth++;
                else if (c == '}') depth--;
                else if (c == '"')
                    for (i++; text[i] != '"'; i++)
                        if (text[i] == '\\') i++;
            }
            return text.Substring(start, i - 1 - start);
        }

        private static string Unindented(string body)
        {
            string[] lines = body.Trim('\n').TrimEnd().Split('\n');
            int indent = lines.Where(l => l.Trim().Length > 0).Select(l => l.Length - l.TrimStart(' ').Length).DefaultIfEmpty(0).Min();
            return string.Join("\n", lines.Select(l => l.Trim().Length == 0 ? "" : l.Substring(indent)));
        }

        /// <summary><paramref name="code"/> as HTML, its keywords, types, texts, numbers and comments each in a class.</summary>
        public static string Html(string code)
        {
            var html = new StringBuilder("<code>");
            int at = 0;
            foreach (Match m in tokens.Matches(code))
            {
                html.Append(WebUtility.HtmlEncode(code.Substring(at, m.Index - at)));
                string kind = new[] { "c", "s", "k", "n", "t" }.First(g => m.Groups[g].Success);
                html.Append("<span class=\"").Append(kind).Append("\">").Append(WebUtility.HtmlEncode(m.Value)).Append("</span>");
                at = m.Index + m.Length;
            }
            return html.Append(WebUtility.HtmlEncode(code.Substring(at))).Append("</code>").ToString();
        }
    }
}
