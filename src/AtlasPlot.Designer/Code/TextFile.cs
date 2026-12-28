using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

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
            return Decode(Retry(path, () => File.ReadAllBytes(path)), out encoding);
        }

        /// <summary>
        /// A file was tried again because another program held it for a moment: its path, the tries it took, and whether
        /// it gave up. For a log (the server writes it to its stderr).
        /// </summary>
        public static event Action<string, int, bool> Retried;

        /// <summary>How long a file held by another program is tried again before giving up.</summary>
        public const int BusyMilliseconds = 1000;

        /// <summary>
        /// Runs <paramref name="operation"/> on the file <paramref name="path"/>, again with short pauses for about a
        /// second while another program holds it (a sharing or lock violation); any other error at once.
        /// </summary>
        public static T Retry<T>(string path, Func<T> operation)
        {
            var clock = Stopwatch.StartNew();
            for (int tries = 1; ; tries++)
            {
                try
                {
                    T result = operation();
                    if (tries > 1 && Retried != null) Retried(path, tries, false);
                    return result;
                }
                catch (IOException e) when (IsBusy(e))
                {
                    if (clock.ElapsedMilliseconds >= BusyMilliseconds)
                    {
                        if (Retried != null) Retried(path, tries, true);
                        throw;
                    }
                    Thread.Sleep(Math.Min(10 * tries, 50));
                }
            }
        }

        /// <summary>Runs <paramref name="operation"/> as <see cref="Retry{T}"/> does.</summary>
        public static void Retry(string path, Action operation) { Retry(path, () => { operation(); return 0; }); }

        /// <summary>
        /// True for an error of a file held by another program: a sharing (0x80070020) or lock (0x80070021) violation on
        /// Windows; elsewhere (.NET on Linux and macOS, with a lock taken for FileShare.None) EWOULDBLOCK.
        /// </summary>
        public static bool IsBusy(IOException e)
        {
            return e.HResult == unchecked((int)0x80070020) || e.HResult == unchecked((int)0x80070021)
                || (Path.DirectorySeparatorChar == '/' && e.HResult == 11);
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
            byte[] bytes = encoding.GetPreamble().Concat(encoding.GetBytes(text)).ToArray();
            Retry(path, () => File.WriteAllBytes(path, bytes));
        }

        private static bool Starts(byte[] bytes, params byte[] mark)
        {
            if (bytes.Length < mark.Length) return false;
            for (int i = 0; i < mark.Length; i++) if (bytes[i] != mark[i]) return false;
            return true;
        }
    }
}
