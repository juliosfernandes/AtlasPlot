using System;
using System.IO;

namespace AtlasPlot.Designer.Code
{
    /// <summary>
    /// The designer's side of the preview: a <see cref="PreviewWorker"/> in an AppDomain of its own, where the build of the
    /// project is loaded; the domain is unloaded, with everything it loaded, when the project is built again. The designer's
    /// domain never loads an assembly of the project: it gets only copies of data. Where AppDomains are not (.NET Core, the
    /// tests on Linux), the worker runs in the designer's domain.
    /// </summary>
    public sealed class PreviewHost : IDisposable
    {
        private readonly bool isolated;
        private AppDomain domain;
        private PreviewWorker worker;

        /// <summary>A host of the preview: in an AppDomain of its own when <paramref name="isolated"/> and possible.</summary>
        public PreviewHost(bool isolated = true) { this.isolated = isolated && CanIsolate; }

        /// <summary>True where AppDomains can be made (.NET Framework).</summary>
        public static bool CanIsolate
        {
            get
            {
                try { return Type.GetType("Mono.Runtime") == null && Environment.Version.Major < 5; }
                catch (Exception) { return false; }
            }
        }

        /// <summary>True when the worker runs in an AppDomain of its own.</summary>
        public bool IsIsolated { get { return isolated; } }

        /// <summary>How many times a domain was made: one more after each build of the project.</summary>
        public int Generation { get; private set; }

        /// <summary>The build of the project the domain loaded, and when it was written (to tell a newer one).</summary>
        public string Build { get; private set; }

        private PreviewWorker Worker
        {
            get
            {
                if (worker != null) return worker;
                Generation++;
#if !NETCORE
                if (isolated)
                {
                    var setup = new AppDomainSetup
                    {
                        ApplicationBase = AppDomain.CurrentDomain.BaseDirectory,
                        ConfigurationFile = AppDomain.CurrentDomain.SetupInformation.ConfigurationFile,
                    };
                    domain = AppDomain.CreateDomain("AtlasPlot.Designer.Preview " + Generation, null, setup);
                    worker = (PreviewWorker)domain.CreateInstanceAndUnwrap(typeof(PreviewWorker).Assembly.FullName, typeof(PreviewWorker).FullName);
                }
                else
#endif
                    worker = new PreviewWorker();
                return worker;
            }
        }

        /// <summary>The page drawn and the node selected described; the domain is made again once if it was lost.</summary>
        public PreviewResult Render(PreviewRequest request)
        {
            PreviewResult result = Call(() => Worker.Render(request));
            if (result.Build != null && Build == null) Build = result.Build;
            return result;
        }

        /// <summary>Another node described, from the controls made last.</summary>
        public PreviewResult Describe(string selected, string designerPath)
        {
            return Call(() => Worker.Describe(selected, designerPath));
        }

        /// <summary>The classes of the build of the project a view can show the data of.</summary>
        public string[] DataTypes(string designerPath)
        {
            try { return Worker.DataTypes(designerPath); }
            catch (Exception) { Recycle(); return Worker.DataTypes(designerPath); }
        }

        /// <summary>The public properties of a type, "Name|Type|writable"; null when the type is not found.</summary>
        public string[] DataProperties(string typeName, string designerPath)
        {
            try { return Worker.DataProperties(typeName, designerPath); }
            catch (Exception) { Recycle(); return Worker.DataProperties(typeName, designerPath); }
        }

        /// <summary>The column each property of a type makes, "Name|kind|writable"; null when the type is not found.</summary>
        public string[] ColumnKinds(string typeName, string designerPath)
        {
            try { return Worker.ColumnKinds(typeName, designerPath); }
            catch (Exception) { Recycle(); return Worker.ColumnKinds(typeName, designerPath); }
        }

        /// <summary>The controls of the toolbox.</summary>
        public ToolboxEntry[] Toolbox(string designerText, string designerPath)
        {
            try { return Worker.Toolbox(designerText, designerPath); }
            catch (Exception) { Recycle(); return Worker.Toolbox(designerText, designerPath); }
        }

        private PreviewResult Call(Func<PreviewResult> call)
        {
            try { return call(); }
            catch (Exception e) when (e is AppDomainUnloadedException || e.GetType().Name == "RemotingException" || e is CannotUnloadAppDomainException)
            {
                Recycle();
                try { return call(); }
                catch (Exception again) { return new PreviewResult { Error = "the preview failed: " + LiveTree.Message(again) }; }
            }
        }

        private string signature;

        /// <summary>
        /// True when one of the files the preview loads (the build of the project, the DLLs it refers to, the builds of the
        /// projects it refers to) is new, gone or written again since the domain was made: it must then be made again.
        /// The first call only takes note of them.
        /// </summary>
        public bool IsStale(System.Collections.Generic.IEnumerable<string> buildFiles)
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (string f in buildFiles)
                if (File.Exists(f)) parts.Add(f.ToLowerInvariant() + "|" + File.GetLastWriteTimeUtc(f).Ticks);
            parts.Sort(StringComparer.Ordinal);
            string now = string.Join(";", parts);
            if (signature == null) { signature = now; return false; }
            if (now == signature) return false;
            signature = now;
            return true;
        }

        /// <summary>The view shown in a window, to be tried (see <see cref="PreviewWorker.Run"/>).</summary>
        public RunResult Run(PreviewRequest request)
        {
            try { return Worker.Run(request); }
            catch (Exception e) when (e is AppDomainUnloadedException || e.GetType().Name == "RemotingException")
            {
                Recycle();
                try { return Worker.Run(request); }
                catch (Exception again) { return new RunResult { Message = "the preview failed: " + LiveTree.Message(again) }; }
            }
        }

        /// <summary>How many windows of <see cref="Run"/> are open.</summary>
        public int RunWindows
        {
            get
            {
                try { return worker == null ? 0 : worker.RunWindows; }
                catch (Exception) { return 0; }
            }
        }

        /// <summary>Closes the windows of <see cref="Run"/>.</summary>
        public void CloseRunWindows()
        {
            try { if (worker != null) worker.CloseRunWindows(); }
            catch (Exception) { }
        }

        /// <summary>For the self-test: the last window of <see cref="Run"/> drawn into a PNG file.</summary>
        public bool SaveRunWindow(string path)
        {
            try { return worker != null && worker.SaveRunWindow(path); }
            catch (Exception) { return false; }
        }

        /// <summary>Unloads the domain and all it loaded; the next call makes a new one, which loads the newest build.</summary>
        public void Recycle()
        {
            // the windows of the views tried go first: they belong to the domain
            try { if (worker != null) worker.CloseRunWindows(); } catch (Exception) { }
            worker = null;
            Build = null;
            signature = null;   // the new domain notes the files it loads
            AppDomain old = domain;
            domain = null;
            if (old != null)
            {
                try { AppDomain.Unload(old); }
                catch (Exception) { }   // a thread of the project that does not stop: it goes with the process
            }
        }

        /// <inheritdoc/>
        public void Dispose() { Recycle(); }
    }
}
