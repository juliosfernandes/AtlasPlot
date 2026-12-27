using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using Xunit;

namespace AtlasPlot.Tests
{
    /// <summary>Texts: how they are sorted, where a caret stops in them, how long lines wrap, and the library's own in another language.</summary>
    public class TextTests
    {
        private static void Draw(Figure figure) { figure.GetImage(400, 300, 1).Dispose(); }

        private static string[] Sorted(params string[] cells) { return cells.OrderBy(c => new CellKey(c)).ToArray(); }

        private static void In(string culture, Action action)
        {
            CultureInfo before = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            try { action(); }
            finally { CultureInfo.CurrentCulture = before; }
        }

        [Fact]
        public void Numbers_and_texts_have_one_order_whatever_the_one_they_were_in()
        {
            var cells = new[] { "9", "10", "1a", "2", "1b", "100", "n/a", "", "3" };
            var random = new Random(1);
            for (int i = 0; i < 50; i++)
                Assert.Equal(new[] { "", "2", "3", "9", "10", "100", "1a", "1b", "n/a" }, Sorted(cells.OrderBy(c => random.Next()).ToArray()));
        }

        [Fact]
        public void Digits_in_groups_are_a_number()
        {
            In("pt-BR", () => Assert.Equal(new[] { "-1.500", "-2", "9", "10,5", "1.000", "1.234,5" }, Sorted("1.000", "10,5", "9", "-2", "1.234,5", "-1.500")));
            In("en-US", () => Assert.Equal(new[] { "9", "10.5", "1,000", "1,234,567", "1,2" }, Sorted("1,2", "1,000", "10.5", "1,234,567", "9")));   // 1,2 is no number there
            In("fr-FR", () => Assert.Equal(new[] { "9", "1 000", "2\u00A0000" }, Sorted("2\u00A0000", "1 000", "9")));
        }

        [Theory]
        [InlineData("a😀b", new[] { 0, 1, 3, 4 })]
        [InlineData("e\u0301x", new[] { 0, 2, 3 })]                // e and a combining accent
        [InlineData("👍🏽!", new[] { 0, 4, 5 })]                    // with a skin color
        [InlineData("👨‍👩‍👧.", new[] { 0, 8, 9 })]                  // three joined
        [InlineData("🇧🇷🇫🇷", new[] { 0, 4, 8 })]                    // two flags
        public void A_caret_stops_between_characters_as_they_are_seen(string text, int[] stops)
        {
            var forth = new List<int> { 0 };
            while (forth.Last() < text.Length) forth.Add(CaretSteps.Next(text, forth.Last()));
            Assert.Equal(stops.ToList(), forth);
            var back = new List<int> { text.Length };
            while (back.Last() > 0) back.Add(CaretSteps.Previous(text, back.Last()));
            Assert.Equal(stops.Reverse().ToList(), back);
            for (int i = 0; i <= text.Length; i++) Assert.Equal(stops.Last(s => s <= i), CaretSteps.Snap(text, i));
        }

        [Fact]
        public void Backspace_takes_the_whole_emoji()
        {
            var figure = new Figure();
            var box = new TextBox(null, "a😀");
            var area = new TextArea { Text = "a😀" };
            var stack = new StackPanel();
            stack.Children.Add(box);
            stack.Children.Add(area);
            figure.Content = stack;
            Draw(figure);
            box.Focus();
            figure.Input.Process(new KeyDown(Key.Back));
            Assert.Equal("a", box.Text);
            area.Focus();
            figure.Input.Process(new KeyDown(Key.End));
            figure.Input.Process(new KeyDown(Key.Back));
            Assert.Equal("a", area.Text);
        }

        [Fact]
        public void A_very_long_line_wraps_quickly_and_whole()
        {
            var figure = new Figure();
            var area = new TextArea { Text = new string('x', 100000) };
            figure.Content = area;
            Draw(figure);
            area.Focus();
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < 3; i++) { figure.Input.Process(new TextInput("a")); Draw(figure); }
            Assert.True(watch.Elapsed.TotalSeconds < 3, "three letters took " + watch.Elapsed);   // it was 2 s for each
            Assert.Equal(100003, area.Text.Length);
        }

        [Fact]
        public void The_texts_of_the_library_follow_the_language()
        {
            try
            {
                Localization.Culture = new CultureInfo("pt-BR");
                Assert.Equal("Ajustar escala", Localization.Get("Autoscale"));
                Assert.Equal("my own text", Localization.Get("my own text"));
                Assert.Equal("Escolher…", new ComboBox().PlaceholderText);
                Assert.Equal("Arquivo", new Ribbon().ApplicationMenuText);
                Localization.Culture = new CultureInfo("de");
                Assert.Equal("Autoscale", Localization.Get("Autoscale"));
                Localization.Add("de", new Dictionary<string, string> { { "Autoscale", "Autom. skalieren" } });
                Assert.Equal("Autom. skalieren", Localization.Get("Autoscale"));
                Localization.Culture = new CultureInfo("en");
                Assert.Equal("Autoscale", Localization.Get("Autoscale"));
            }
            finally { Localization.Culture = null; }
        }

        [Fact]
        public void Every_text_of_the_library_is_in_the_table_and_its_translation_has_the_same_blanks()
        {
            var known = new HashSet<string>(Localization.Texts);
            string source = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Here()), "..", ".."));
            var missing = new List<string>();
            foreach (string file in Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories))
            {
                string name = file.Substring(source.Length).Replace('\\', '/');
                if (!name.StartsWith("/AtlasPlot") || name.Contains("/obj") || name.Contains("/bin")) continue;
                foreach (string line in File.ReadAllLines(file).Where(l => !l.TrimStart().StartsWith("//")))
                    foreach (Match call in Regex.Matches(line, @"Localization\.(Get|Format)\(([^;]*)"))
                    {
                        // the texts of the call: up to the first parenthesis that closes it
                        Match text = Regex.Match(call.Groups[2].Value, "^(?:[^\"()]*\\? )?\"([^\"]+)\"(?: : \"([^\"]+)\")?");
                        if (!text.Success) continue;   // a variable
                        foreach (Group g in new[] { text.Groups[1], text.Groups[2] })
                            if (g.Success && !known.Contains(g.Value)) missing.Add(g.Value + " (" + name + ")");
                    }
            }
            Assert.True(missing.Count == 0, "without a translation: " + string.Join("; ", missing));
            try
            {
                Localization.Culture = new CultureInfo("pt");
                foreach (string text in known)
                    Assert.Equal(Regex.Matches(text, @"\{\d\}").Count, Regex.Matches(Localization.Get(text), @"\{\d\}").Count);
            }
            finally { Localization.Culture = null; }
        }

        private static string Here([CallerFilePath] string path = null) { return path; }
    }
}
