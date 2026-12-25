using System;
using System.IO;
using System.Linq;
using System.Text;

namespace AtlasPlot.Designer.Code
{
    /// <summary>
    /// A text file of the user read and written in its own encoding: a byte order mark, else UTF-8 when the bytes are
    /// valid UTF-8, else the ANSI code page of the system (Windows-1252 in the west). Written again as it was, the mark
    /// kept or left out.
    /// </summary>
    public static class TextFile
    {
        /// <summary>The ANSI code page of the system: what a file with no mark that is not UTF-8 is written in.</summary>
        public static Encoding Ansi
        {
            get
            {
#if NETCORE
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                return Encoding.GetEncoding(System.Globalization.CultureInfo.CurrentCulture.TextInfo.ANSICodePage);
#else
                return Encoding.Default;
#endif
            }
        }

        /// <summary>The text of a file.</summary>
        public static string Read(string path)
        {
            Encoding e;
            return Read(path, out e);
        }

        /// <summary>The text of a file, and the encoding it is in (with or without its mark, as the file has it).</summary>
        public static string Read(string path, out Encoding encoding)
        {
            return Decode(File.ReadAllBytes(path), out encoding);
        }

        /// <summary>The text of the bytes of a file, and their encoding.</summary>
        public static string Decode(byte[] bytes, out Encoding encoding)
        {
            if (Starts(bytes, 0xEF, 0xBB, 0xBF)) { encoding = new UTF8Encoding(true); return encoding.GetString(bytes, 3, bytes.Length - 3); }
            if (Starts(bytes, 0xFF, 0xFE, 0x00, 0x00)) { encoding = new UTF32Encoding(false, true); return encoding.GetString(bytes, 4, bytes.Length - 4); }
            if (Starts(bytes, 0xFF, 0xFE)) { encoding = new UnicodeEncoding(false, true); return encoding.GetString(bytes, 2, bytes.Length - 2); }
            if (Starts(bytes, 0xFE, 0xFF)) { encoding = new UnicodeEncoding(true, true); return encoding.GetString(bytes, 2, bytes.Length - 2); }
            try
            {
                string text = new UTF8Encoding(false, true).GetString(bytes);
                encoding = new UTF8Encoding(false);
                return text;
            }
            catch (DecoderFallbackException)
            {
                encoding = Ansi;
                return encoding.GetString(bytes);
            }
        }

        /// <summary>The encoding a file is in (a file that is not there: UTF-8 with its mark, as Visual Studio writes).</summary>
        public static Encoding EncodingOf(string path)
        {
            if (!File.Exists(path)) return new UTF8Encoding(true);
            Encoding e;
            Read(path, out e);
            return e;
        }

        /// <summary>Writes <paramref name="text"/> in <paramref name="encoding"/>, its mark first when it has one.</summary>
        public static void Write(string path, string text, Encoding encoding)
        {
            File.WriteAllBytes(path, encoding.GetPreamble().Concat(encoding.GetBytes(text)).ToArray());
        }

        private static bool Starts(byte[] bytes, params byte[] mark)
        {
            if (bytes.Length < mark.Length) return false;
            for (int i = 0; i < mark.Length; i++) if (bytes[i] != mark[i]) return false;
            return true;
        }
    }
}
