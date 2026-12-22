using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using AtlasPlot.Interactivity;
using ComTypes = System.Runtime.InteropServices.ComTypes;
using FigureData = AtlasPlot.Interactivity.IDataObject;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Native
{
    // OLE drag and drop for the native window: the window is a drop target (other programs' drags reach the figure's
    // elements), and DragDrop.DoDragDrop in the figure runs OLE's DoDragDrop (other programs can take the data)
    public partial class FigureForm
    {
        private DropTarget dropTarget;

        // after the window exists: OLE on this thread, the window registered as a target, the figure's drags through OLE
        private void StartOleDragDrop()
        {
            int hr = Ole.OleInitialize(IntPtr.Zero);
            if (hr < 0) return;   // a thread of the wrong kind (not STA): drags stay in the figure
            dropTarget = new DropTarget(this);
            if (Ole.RegisterDragDrop(Handle, dropTarget) < 0) { dropTarget = null; return; }
            host.UseSystemDragDrop(StartOleDrag);
        }

        private void StopOleDragDrop()
        {
            if (dropTarget == null) return;
            Ole.RevokeDragDrop(Handle);
            dropTarget = null;
            host.UseSystemDragDrop(null);
        }

        private Task<DragDropEffects> StartOleDrag(FigureData data, DragDropEffects allowed)
        {
            var done = new TaskCompletionSource<DragDropEffects>();
            // after the input being processed: DoDragDrop runs its own loop until the drop
            NativeApplication.BeginInvoke(() =>
            {
                DragDropEffects effect = DragDropEffects.None;
                try
                {
                    Win32.ReleaseCapture();   // OLE follows the mouse itself until the drop
                    int got;
                    int hr = Ole.DoDragDrop(new FigureDataObject(data), new DropSource(), (int)allowed, out got);
                    if (hr == Ole.DRAGDROP_S_DROP) effect = DragDrop.Single((DragDropEffects)(got & 7));
                }
                catch (Exception ex) { System.Diagnostics.Trace.WriteLine("AtlasPlot: drag failed: " + ex.Message); }
                finally { done.SetResult(effect); }
            });
            return done.Task;
        }

        // the pixel of the figure under a point of the screen
        private Pixel FigurePixel(Ole.POINTL pt)
        {
            var p = new Win32.POINT { x = pt.x, y = pt.y };
            Win32.ScreenToClient(Handle, ref p);
            return new Pixel(p.x / scale, p.y / scale);
        }

        private static KeyModifiers KeysOf(int keyState)
        {
            KeyModifiers keys = KeyModifiers.None;
            if ((keyState & Ole.MK_SHIFT) != 0) keys |= KeyModifiers.Shift;
            if ((keyState & Ole.MK_CONTROL) != 0) keys |= KeyModifiers.Control;
            if ((keyState & Ole.MK_ALT) != 0) keys |= KeyModifiers.Alt;
            return keys;
        }

        /// <summary>The window as OLE's drop target: the figure says what a drop does; files go to FilesDropped otherwise.</summary>
        private sealed class DropTarget : Ole.IDropTarget
        {
            private readonly FigureForm form;
            private FigureData data;

            public DropTarget(FigureForm form) { this.form = form; }

            public int DragEnter(ComTypes.IDataObject dataObject, int keyState, Ole.POINTL pt, ref int effect)
            {
                data = OleData.From(dataObject);
                return DragOver(keyState, pt, ref effect);
            }

            public int DragOver(int keyState, Ole.POINTL pt, ref int effect)
            {
                DragDropEffects allowed = (DragDropEffects)(effect & 7);
                DragDropEffects result = data == null ? DragDropEffects.None : form.host.SystemDragOver(form.FigurePixel(pt), data, allowed, KeysOf(keyState));
                if (result == DragDropEffects.None && TakesFiles(allowed)) result = DragDropEffects.Copy;
                effect = (int)result;
                return 0;
            }

            public int DragLeave()
            {
                form.host.SystemDragLeave();
                data = null;
                return 0;
            }

            public int Drop(ComTypes.IDataObject dataObject, int keyState, Ole.POINTL pt, ref int effect)
            {
                FigureData dropped = OleData.From(dataObject);
                DragDropEffects allowed = (DragDropEffects)(effect & 7);
                Pixel pixel = form.FigurePixel(pt);
                DragDropEffects result = form.host.SystemDrop(pixel, dropped, allowed, KeysOf(keyState));
                data = null;
                // what no element took: files for FilesDropped, as before OLE
                if (result == DragDropEffects.None && form.allowFileDrop)
                {
                    string[] files = (DataObjectExtensions.GetFileNames(dropped) ?? new string[0]).ToArray();
                    EventHandler<NativeFilesEventArgs> handler = form.FilesDropped;
                    if (files.Length > 0 && handler != null) { handler(form, new NativeFilesEventArgs(files, pixel)); result = DragDropEffects.Copy; }
                }
                effect = (int)result;
                return 0;
            }

            private bool TakesFiles(DragDropEffects allowed)
            {
                return form.allowFileDrop && (allowed & DragDropEffects.Copy) != 0 && data != null && data.Contains(DataFormats.FileNames);
            }
        }

        /// <summary>The drag started by the figure: Esc cancels, releasing the button drops.</summary>
        private sealed class DropSource : Ole.IDropSource
        {
            public int QueryContinueDrag(int escapePressed, int keyState)
            {
                if (escapePressed != 0) return Ole.DRAGDROP_S_CANCEL;
                if ((keyState & Ole.MK_LBUTTON) == 0) return Ole.DRAGDROP_S_DROP;
                return 0;
            }

            public int GiveFeedback(int effect) { return Ole.DRAGDROP_S_USEDEFAULTCURSORS; }
        }

        /// <summary>
        /// The figure's data as an OLE data object: text (CF_UNICODETEXT) and files (CF_HDROP) for every program; the
        /// figure's other formats are read directly when the drop is in this program.
        /// </summary>
        private sealed class FigureDataObject : ComTypes.IDataObject
        {
            public FigureDataObject(FigureData data) { Data = data; }

            public FigureData Data { get; private set; }

            private string Text { get { return DataObjectExtensions.GetText(Data); } }

            private string[] Files { get { return (DataObjectExtensions.GetFileNames(Data) ?? new string[0]).ToArray(); } }

            private IEnumerable<short> Formats
            {
                get
                {
                    if (!string.IsNullOrEmpty(Text)) yield return Ole.CF_UNICODETEXT;
                    if (Files.Length > 0) yield return Ole.CF_HDROP;
                }
            }

            public void GetData(ref ComTypes.FORMATETC format, out ComTypes.STGMEDIUM medium)
            {
                medium = new ComTypes.STGMEDIUM();
                if ((format.tymed & ComTypes.TYMED.TYMED_HGLOBAL) == 0) throw new COMException("", Ole.DV_E_TYMED);
                IntPtr global;
                if (format.cfFormat == Ole.CF_UNICODETEXT && !string.IsNullOrEmpty(Text)) global = Ole.TextGlobal(Text);
                else if (format.cfFormat == Ole.CF_HDROP && Files.Length > 0) global = Ole.DropGlobal(Files);
                else throw new COMException("", Ole.DV_E_FORMATETC);
                medium.tymed = ComTypes.TYMED.TYMED_HGLOBAL;
                medium.unionmember = global;
                medium.pUnkForRelease = null;
            }

            public void GetDataHere(ref ComTypes.FORMATETC format, ref ComTypes.STGMEDIUM medium) { throw new COMException("", Ole.E_NOTIMPL); }

            public int QueryGetData(ref ComTypes.FORMATETC format)
            {
                if ((format.tymed & ComTypes.TYMED.TYMED_HGLOBAL) == 0) return Ole.DV_E_TYMED;
                short cf = format.cfFormat;
                return Formats.Contains(cf) ? 0 : Ole.DV_E_FORMATETC;
            }

            public int GetCanonicalFormatEtc(ref ComTypes.FORMATETC formatIn, out ComTypes.FORMATETC formatOut)
            {
                formatOut = formatIn;
                formatOut.ptd = IntPtr.Zero;
                return Ole.DATA_S_SAMEFORMATETC;
            }

            // the shell tells the source what it did (Performed DropEffect...): taken, and nothing kept
            public void SetData(ref ComTypes.FORMATETC format, ref ComTypes.STGMEDIUM medium, bool release)
            {
                if (release) Ole.ReleaseStgMedium(ref medium);
            }

            public ComTypes.IEnumFORMATETC EnumFormatEtc(ComTypes.DATADIR direction)
            {
                if (direction != ComTypes.DATADIR.DATADIR_GET) throw new COMException("", Ole.E_NOTIMPL);
                return new FormatEnumerator(Formats.Select(Ole.Format).ToArray(), 0);
            }

            public int DAdvise(ref ComTypes.FORMATETC format, ComTypes.ADVF advf, ComTypes.IAdviseSink sink, out int connection)
            {
                connection = 0;
                return Ole.OLE_E_ADVISENOTSUPPORTED;
            }

            public void DUnadvise(int connection) { throw new COMException("", Ole.OLE_E_ADVISENOTSUPPORTED); }

            public int EnumDAdvise(out ComTypes.IEnumSTATDATA enumAdvise)
            {
                enumAdvise = null;
                return Ole.OLE_E_ADVISENOTSUPPORTED;
            }
        }

        private sealed class FormatEnumerator : ComTypes.IEnumFORMATETC
        {
            private readonly ComTypes.FORMATETC[] formats;
            private int next;

            public FormatEnumerator(ComTypes.FORMATETC[] formats, int next)
            {
                this.formats = formats;
                this.next = next;
            }

            public int Next(int celt, ComTypes.FORMATETC[] rgelt, int[] pceltFetched)
            {
                int n = 0;
                while (n < celt && next < formats.Length) rgelt[n++] = formats[next++];
                if (pceltFetched != null && pceltFetched.Length > 0) pceltFetched[0] = n;
                return n == celt ? 0 : 1;   // S_OK, S_FALSE
            }

            public int Skip(int celt)
            {
                next += celt;
                return next <= formats.Length ? 0 : 1;
            }

            public int Reset()
            {
                next = 0;
                return 0;
            }

            public void Clone(out ComTypes.IEnumFORMATETC newEnum) { newEnum = new FormatEnumerator(formats, next); }
        }

        /// <summary>An OLE data object as the figure reads it: the figure's own data when it comes from this program, else text and files.</summary>
        private sealed class OleData : FigureData
        {
            private readonly ComTypes.IDataObject data;
            private string text;
            private string[] files;
            private bool read;

            private OleData(ComTypes.IDataObject data) { this.data = data; }

            public static FigureData From(ComTypes.IDataObject data)
            {
                if (data == null) return null;
                var own = data as FigureDataObject;   // a drag of this program: its objects as they are
                if (own != null) return own.Data;
                return new OleData(data);
            }

            private void Read()
            {
                if (read) return;
                read = true;
                text = Ole.ReadText(data);
                files = Ole.ReadFiles(data);
            }

            public IEnumerable<string> GetDataFormats()
            {
                Read();
                var formats = new List<string>();
                if (text != null) formats.Add(DataFormats.Text);
                if (files != null && files.Length > 0) { formats.Add(DataFormats.Files); formats.Add(DataFormats.FileNames); }
                return formats;
            }

            public bool Contains(string dataFormat) { return GetDataFormats().Contains(dataFormat); }

            public object Get(string dataFormat)
            {
                Read();
                if (dataFormat == DataFormats.Text) return text;
                if (dataFormat == DataFormats.FileNames) return files;
                if (dataFormat == DataFormats.Files) return files == null ? null : files.Select(StorageItems.FromPath).ToArray();
                return null;
            }
        }
    }

    /// <summary>What OLE drag and drop needs from ole32, kernel32 and shell32.</summary>
    internal static class Ole
    {
        public const short CF_UNICODETEXT = 13, CF_HDROP = 15;
        public const int MK_LBUTTON = 1, MK_SHIFT = 4, MK_CONTROL = 8, MK_ALT = 0x20;
        public const int DRAGDROP_S_DROP = 0x00040100, DRAGDROP_S_CANCEL = 0x00040101, DRAGDROP_S_USEDEFAULTCURSORS = 0x00040102;
        public const int DV_E_FORMATETC = unchecked((int)0x80040064), DV_E_TYMED = unchecked((int)0x80040069);
        public const int E_NOTIMPL = unchecked((int)0x80004001), OLE_E_ADVISENOTSUPPORTED = unchecked((int)0x80040003);
        public const int DATA_S_SAMEFORMATETC = 0x00040130;
        private const uint GMEM_MOVEABLE = 0x0002, GMEM_ZEROINIT = 0x0040;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINTL { public int x, y; }

        [ComImport, Guid("00000122-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IDropTarget
        {
            [PreserveSig] int DragEnter([In, MarshalAs(UnmanagedType.Interface)] ComTypes.IDataObject dataObject, int keyState, POINTL pt, ref int effect);
            [PreserveSig] int DragOver(int keyState, POINTL pt, ref int effect);
            [PreserveSig] int DragLeave();
            [PreserveSig] int Drop([In, MarshalAs(UnmanagedType.Interface)] ComTypes.IDataObject dataObject, int keyState, POINTL pt, ref int effect);
        }

        [ComImport, Guid("00000121-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IDropSource
        {
            [PreserveSig] int QueryContinueDrag(int escapePressed, int keyState);
            [PreserveSig] int GiveFeedback(int effect);
        }

        [DllImport("ole32.dll")] public static extern int OleInitialize(IntPtr reserved);
        [DllImport("ole32.dll")] public static extern int RegisterDragDrop(IntPtr hwnd, IDropTarget target);
        [DllImport("ole32.dll")] public static extern int RevokeDragDrop(IntPtr hwnd);
        [DllImport("ole32.dll")] public static extern int DoDragDrop(ComTypes.IDataObject data, IDropSource source, int okEffects, out int effect);
        [DllImport("ole32.dll")] public static extern void ReleaseStgMedium(ref ComTypes.STGMEDIUM medium);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr global);
        [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr global);

        public static ComTypes.FORMATETC Format(short cf)
        {
            return new ComTypes.FORMATETC { cfFormat = cf, dwAspect = ComTypes.DVASPECT.DVASPECT_CONTENT, lindex = -1, ptd = IntPtr.Zero, tymed = ComTypes.TYMED.TYMED_HGLOBAL };
        }

        // a global block holding bytes
        private static IntPtr Global(byte[] bytes)
        {
            IntPtr global = GlobalAlloc(GMEM_MOVEABLE | GMEM_ZEROINIT, new UIntPtr((uint)bytes.Length));
            IntPtr p = GlobalLock(global);
            Marshal.Copy(bytes, 0, p, bytes.Length);
            GlobalUnlock(global);
            return global;
        }

        public static IntPtr TextGlobal(string text)
        {
            return Global(System.Text.Encoding.Unicode.GetBytes(text + "\0"));
        }

        // DROPFILES (20 bytes: the offset of the names, a point, two flags, wide names), then the names, each ended by a
        // zero and all by another
        public static IntPtr DropGlobal(string[] files)
        {
            byte[] names = System.Text.Encoding.Unicode.GetBytes(string.Join("\0", files) + "\0\0");
            var bytes = new byte[20 + names.Length];
            BitConverter.GetBytes(20).CopyTo(bytes, 0);
            BitConverter.GetBytes(1).CopyTo(bytes, 16);   // fWide
            names.CopyTo(bytes, 20);
            return Global(bytes);
        }

        public static string ReadText(ComTypes.IDataObject data)
        {
            ComTypes.FORMATETC format = Format(CF_UNICODETEXT);
            if (data.QueryGetData(ref format) != 0) return null;
            ComTypes.STGMEDIUM medium;
            try { data.GetData(ref format, out medium); }
            catch (COMException) { return null; }
            try
            {
                IntPtr p = GlobalLock(medium.unionmember);
                try { return p == IntPtr.Zero ? null : Marshal.PtrToStringUni(p); }
                finally { GlobalUnlock(medium.unionmember); }
            }
            finally { ReleaseStgMedium(ref medium); }
        }

        public static string[] ReadFiles(ComTypes.IDataObject data)
        {
            ComTypes.FORMATETC format = Format(CF_HDROP);
            if (data.QueryGetData(ref format) != 0) return null;
            ComTypes.STGMEDIUM medium;
            try { data.GetData(ref format, out medium); }
            catch (COMException) { return null; }
            try { return NativeDialogs.DroppedFiles(medium.unionmember); }
            finally { ReleaseStgMedium(ref medium); }
        }
    }
}
