using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AtlasPlot
{
    /// <summary>
    /// The language of the texts the library writes itself: its menus ("Autoscale", "Save image…"), tips, the titles of its
    /// dialogs, and what a screen reader says. They are written in English in the code, and a table for each language gives
    /// the text to show in place of each. Portuguese comes with the library; <see cref="Add"/> brings another language or
    /// other words for this one.
    /// </summary>
    public static class Localization
    {
        private static readonly object tablesLock = new object();
        private static readonly Dictionary<string, Dictionary<string, string>> tables = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
        {
            { "pt", PortugueseTexts.Table() },
        };

        /// <summary>
        /// The language, or null (the default) for the one of the program (<see cref="CultureInfo.CurrentUICulture"/>). A language with no
        /// table is shown in English: <c>new CultureInfo("en")</c> keeps English everywhere. Set it before the figures and
        /// controls are made: some texts are read then.
        /// </summary>
        public static CultureInfo Culture { get; set; }

        /// <summary>The English texts that can be translated.</summary>
        public static IReadOnlyList<string> Texts { get { return PortugueseTexts.Table().Keys.ToArray(); } }

        /// <summary>
        /// Adds translations for <paramref name="language"/> ("fr", or "fr-CA" for that country alone): the English text, and what
        /// to show in its place. A text already in the language's table is replaced; one left out stays in English. In a text with
        /// {0}, the translation has it too.
        /// </summary>
        public static void Add(string language, IEnumerable<KeyValuePair<string, string>> texts)
        {
            if (string.IsNullOrEmpty(language)) throw new ArgumentException("a language is needed: \"fr\"", nameof(language));
            if (texts == null) throw new ArgumentNullException(nameof(texts));
            lock (tablesLock)
            {
                Dictionary<string, string> table;
                if (!tables.TryGetValue(language, out table)) tables[language] = table = new Dictionary<string, string>();
                foreach (KeyValuePair<string, string> text in texts) table[text.Key] = text.Value;
            }
        }

        /// <summary>What to show for the English <paramref name="text"/> in the language in use; the text itself when it has no translation.</summary>
        public static string Get(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            lock (tablesLock)
                for (CultureInfo culture = Culture ?? CultureInfo.CurrentUICulture; !string.IsNullOrEmpty(culture.Name); culture = culture.Parent)
                {
                    Dictionary<string, string> table;
                    string shown;
                    if (tables.TryGetValue(culture.Name, out table) && table.TryGetValue(text, out shown)) return shown;
                }
            return text;
        }

        internal static string Format(string text, params object[] values) { return string.Format(CultureInfo.CurrentCulture, Get(text), values); }
    }
}
