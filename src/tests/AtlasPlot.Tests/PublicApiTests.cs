using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit;

namespace AtlasPlot.Tests
{
    /// <summary>
    /// The public API is written down in PublicApi/*.txt: a type or member that goes or changes breaks programs, so this fails until
    /// the file changes with it, where a review sees it. To write the files again:
    /// <c>ATLASPLOT_UPDATE_API=1 dotnet test src/tests/AtlasPlot.Tests</c>.
    /// </summary>
    public class PublicApiTests
    {
        private static string Folder([CallerFilePath] string path = null) { return Path.Combine(Path.GetDirectoryName(path), "PublicApi"); }

        [Theory]
        [InlineData("AtlasPlot")]
        [InlineData("AtlasPlot.OpenGL")]
        [InlineData("AtlasPlot.Native")]
        [InlineData("AtlasPlot.Avalonia")]
        public void The_public_api_is_the_one_written_down(string name)
        {
            string now = PublicApi.Of(Assembly.Load(name)), file = Path.Combine(Folder(), name + ".txt");
            if (Environment.GetEnvironmentVariable("ATLASPLOT_UPDATE_API") == "1") { File.WriteAllText(file, now); return; }
            string before = File.Exists(file) ? File.ReadAllText(file).Replace("\r\n", "\n") : "";
            if (before == now) return;
            string[] a = before.Split('\n'), b = now.Split('\n');
            string gone = string.Join("\n", a.Except(b).Select(l => "- " + l)), added = string.Join("\n", b.Except(a).Select(l => "+ " + l));
            throw new Exception("The public API of " + name + " changed. " + (gone.Length > 0 ? "What went or changed breaks the programs that use it. " : "")
                + "If it is meant, write it down (ATLASPLOT_UPDATE_API=1) and in CHANGELOG.md.\n" + gone + "\n" + added);
        }
    }
}
