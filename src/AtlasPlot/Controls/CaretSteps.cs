using System.Globalization;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// Where a caret may stand in a text: between two characters as they are seen, never inside one written with several
    /// UTF-16 units (an emoji, one with a skin color or joined to others, a flag, a letter with a combining accent).
    /// </summary>
    internal static class CaretSteps
    {
        /// <summary>The next place after <paramref name="index"/>, or the end.</summary>
        public static int Next(string text, int index)
        {
            if (index >= text.Length) return text.Length;
            index++;
            while (index < text.Length && IsInside(text, index)) index++;
            return index;
        }

        /// <summary>The place before <paramref name="index"/>, or 0.</summary>
        public static int Previous(string text, int index)
        {
            if (index <= 0) return 0;
            index--;
            while (index > 0 && IsInside(text, index)) index--;
            return index;
        }

        /// <summary><paramref name="index"/>, or the start of the character it is inside of.</summary>
        public static int Snap(string text, int index)
        {
            while (index > 0 && index < text.Length && IsInside(text, index)) index--;
            return index;
        }

        private const char Joiner = '\u200D';

        private static bool IsInside(string text, int i)
        {
            char c = text[i];
            if (char.IsLowSurrogate(c)) return char.IsHighSurrogate(text[i - 1]);
            if (c == Joiner || text[i - 1] == Joiner) return true;
            switch (CharUnicodeInfo.GetUnicodeCategory(text, i))
            {
                case UnicodeCategory.NonSpacingMark:
                case UnicodeCategory.SpacingCombiningMark:
                case UnicodeCategory.EnclosingMark:
                    return true;
            }
            int code = CodeAt(text, i);
            if (code >= 0x1F3FB && code <= 0x1F3FF) return true;   // the skin color of the emoji before
            if (!IsFlagLetter(code)) return false;
            int before = 0;   // a flag is a pair of letters
            for (int k = i - 2; k >= 0 && IsFlagLetter(CodeAt(text, k)); k -= 2) before++;
            return before % 2 == 1;
        }

        private static bool IsFlagLetter(int code) { return code >= 0x1F1E6 && code <= 0x1F1FF; }

        private static int CodeAt(string text, int i)
        {
            return char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]) ? char.ConvertToUtf32(text[i], text[i + 1]) : text[i];
        }
    }
}
