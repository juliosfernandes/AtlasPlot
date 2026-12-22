using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Interactivity
{
    /// <summary>What a drop does with the data dragged, as in Avalonia.</summary>
    [Flags]
    public enum DragDropEffects
    {
        /// <summary>Nothing: the drop is refused.</summary>
        None = 0,
        /// <summary>The data is copied.</summary>
        Copy = 1,
        /// <summary>The data is moved (the source removes it).</summary>
        Move = 2,
        /// <summary>A link to the data is made.</summary>
        Link = 4,
    }

    /// <summary>The names of the common kinds of data dragged or copied.</summary>
    public static class DataFormats
    {
        /// <summary>Text: a string.</summary>
        public const string Text = "Text";

        /// <summary>Files and folders: a sequence of <see cref="IStorageItem"/>.</summary>
        public const string Files = "Files";

        /// <summary>The paths of files and folders: a sequence of strings (<see cref="Files"/> is the newer form).</summary>
        public const string FileNames = "FileNames";
    }

    /// <summary>Data dragged or copied, in one or more formats (<see cref="DataFormats"/>, or names of your own).</summary>
    public interface IDataObject
    {
        /// <summary>The formats it holds.</summary>
        IEnumerable<string> GetDataFormats();

        /// <summary>True if it holds <paramref name="dataFormat"/>.</summary>
        bool Contains(string dataFormat);

        /// <summary>The data in <paramref name="dataFormat"/>, or null.</summary>
        object Get(string dataFormat);
    }

    /// <summary>An <see cref="IDataObject"/> to fill: <c>data.Set(DataFormats.Text, "hello")</c>.</summary>
    public class DataObject : IDataObject
    {
        private readonly Dictionary<string, object> items = new Dictionary<string, object>();

        /// <summary>Sets the data in <paramref name="dataFormat"/>.</summary>
        public void Set(string dataFormat, object value) { items[dataFormat] = value; }

        /// <inheritdoc/>
        public IEnumerable<string> GetDataFormats() { return items.Keys.ToArray(); }

        /// <inheritdoc/>
        public bool Contains(string dataFormat) { return dataFormat != null && items.ContainsKey(dataFormat); }

        /// <inheritdoc/>
        public object Get(string dataFormat)
        {
            object value;
            return dataFormat != null && items.TryGetValue(dataFormat, out value) ? value : null;
        }
    }

    /// <summary>A file or a folder of the system, as dropped from a file manager.</summary>
    public interface IStorageItem
    {
        /// <summary>Its name, without the folder.</summary>
        string Name { get; }

        /// <summary>Where it is: a file URI for a local file.</summary>
        Uri Path { get; }
    }

    /// <summary>A file that can be read.</summary>
    public interface IStorageFile : IStorageItem
    {
        /// <summary>Opens it for reading.</summary>
        Task<Stream> OpenReadAsync();
    }

    /// <summary>A folder.</summary>
    public interface IStorageFolder : IStorageItem { }

    /// <summary>Files and folders on the disk, and the helpers on <see cref="IStorageItem"/>.</summary>
    public static class StorageItems
    {
        private sealed class LocalFile : IStorageFile
        {
            private readonly string path;
            public LocalFile(string path) { this.path = path; }
            public string Name { get { return System.IO.Path.GetFileName(path); } }
            public Uri Path { get { return new Uri(path); } }
            public Task<Stream> OpenReadAsync() { return Task.FromResult<Stream>(File.OpenRead(path)); }
        }

        private sealed class LocalFolder : IStorageFolder
        {
            private readonly string path;
            public LocalFolder(string path) { this.path = path; }
            public string Name { get { return System.IO.Path.GetFileName(path.TrimEnd('\\', '/')); } }
            public Uri Path { get { return new Uri(path); } }
        }

        /// <summary>The file or folder at <paramref name="path"/> (a file if it is not a folder).</summary>
        public static IStorageItem FromPath(string path)
        {
            if (Directory.Exists(path)) return new LocalFolder(path);
            return new LocalFile(path);
        }

        /// <summary>The path on the disk of <paramref name="item"/>, or null when it has none (a file from a browser).</summary>
        public static string TryGetLocalPath(this IStorageItem item)
        {
            return item != null && item.Path != null && item.Path.IsFile ? item.Path.LocalPath : null;
        }
    }

    /// <summary>Reads the common formats of an <see cref="IDataObject"/>.</summary>
    public static class DataObjectExtensions
    {
        /// <summary>The text it holds, or null.</summary>
        public static string GetText(this IDataObject data)
        {
            return data == null ? null : data.Get(DataFormats.Text) as string;
        }

        /// <summary>The files and folders it holds (from <see cref="DataFormats.Files"/> or file names), or null.</summary>
        public static IEnumerable<IStorageItem> GetFiles(this IDataObject data)
        {
            if (data == null) return null;
            var items = data.Get(DataFormats.Files) as IEnumerable<IStorageItem>;
            if (items != null) return items;
            var names = data.Get(DataFormats.FileNames) as IEnumerable<string>;
            return names == null ? null : names.Select(StorageItems.FromPath).ToArray();
        }

        /// <summary>The paths of the files and folders it holds, or null.</summary>
        public static IEnumerable<string> GetFileNames(this IDataObject data)
        {
            if (data == null) return null;
            var names = data.Get(DataFormats.FileNames) as IEnumerable<string>;
            if (names != null) return names;
            var items = data.Get(DataFormats.Files) as IEnumerable<IStorageItem>;
            return items == null ? null : items.Select(i => i.TryGetLocalPath()).Where(p => p != null).ToArray();
        }
    }

    /// <summary>
    /// A drag over an element that takes drops (<see cref="DragDrop.SetAllowDrop"/>): in <see cref="DragDrop.DragOverEvent"/>,
    /// set <see cref="DragEffects"/> to what a drop here would do (<see cref="DragDropEffects.None"/> refuses it); in
    /// <see cref="DragDrop.DropEvent"/>, take <see cref="Data"/> and set what was done.
    /// </summary>
    public class DragEventArgs : RoutedEventArgs
    {
        private readonly Pixel pixel;

        /// <summary>A drag event of <paramref name="routedEvent"/>, at <paramref name="pixel"/> of the figure.</summary>
        public DragEventArgs(RoutedEvent<DragEventArgs> routedEvent, IDataObject data, FigureElement target, Pixel pixel, KeyModifiers keyModifiers)
            : base(routedEvent, target)
        {
            Data = data;
            this.pixel = pixel;
            KeyModifiers = keyModifiers;
        }

        /// <summary>What a drop does: set by the handlers, at first what the modifier keys ask for among what the source allows.</summary>
        public DragDropEffects DragEffects { get; set; }

        /// <summary>The data dragged.</summary>
        public IDataObject Data { get; private set; }

        /// <summary>The modifier keys held (Ctrl copies, Shift moves, Alt or Ctrl+Shift links, by convention).</summary>
        public KeyModifiers KeyModifiers { get; private set; }

        /// <summary>The pointer relative to the top left corner of <paramref name="relativeTo"/>, or of the figure when null.</summary>
        public Pixel GetPosition(FigureElement relativeTo)
        {
            if (relativeTo == null) return pixel;
            return new Pixel(pixel.X - relativeTo.LastRect.Left, pixel.Y - relativeTo.LastRect.Top);
        }
    }

    /// <summary>
    /// Drag and drop, as in Avalonia: <see cref="DoDragDrop"/> starts a drag from a pointer event; an element takes drops
    /// with <see cref="SetAllowDrop"/> and hears <see cref="DragEnterEvent"/>, <see cref="DragOverEvent"/>,
    /// <see cref="DragLeaveEvent"/> and <see cref="DropEvent"/> through <see cref="FigureElement.AddHandler{TEventArgs}"/>.
    /// In a control that has them, the system's drag and drop is used: data comes from other programs and goes to them.
    /// </summary>
    public static class DragDrop
    {
        /// <summary>A drag came over the element.</summary>
        public static readonly RoutedEvent<DragEventArgs> DragEnterEvent = new RoutedEvent<DragEventArgs>("DragEnter", typeof(DragDrop));

        /// <summary>A drag left the element, or was cancelled over it.</summary>
        public static readonly RoutedEvent<DragEventArgs> DragLeaveEvent = new RoutedEvent<DragEventArgs>("DragLeave", typeof(DragDrop));

        /// <summary>A drag moved over the element (and again a few times a second while it rests there).</summary>
        public static readonly RoutedEvent<DragEventArgs> DragOverEvent = new RoutedEvent<DragEventArgs>("DragOver", typeof(DragDrop));

        /// <summary>The data was dropped on the element.</summary>
        public static readonly RoutedEvent<DragEventArgs> DropEvent = new RoutedEvent<DragEventArgs>("Drop", typeof(DragDrop));

        /// <summary>True if <paramref name="element"/> takes drops.</summary>
        public static bool GetAllowDrop(FigureElement element) { return element != null && element.AllowDrop; }

        /// <summary>Lets <paramref name="element"/> take drops (or not): the drag events reach it and the containers above it.</summary>
        public static void SetAllowDrop(FigureElement element, bool value) { if (element != null) element.AllowDrop = value; }

        /// <summary>
        /// Starts dragging <paramref name="data"/> from the press or move of <paramref name="triggerEvent"/>; the task ends
        /// with what the drop did (<see cref="DragDropEffects.None"/> when refused or cancelled with Esc): with
        /// <see cref="DragDropEffects.Move"/>, the source removes what it gave.
        /// </summary>
        public static Task<DragDropEffects> DoDragDrop(PointerEventArgs triggerEvent, IDataObject data, DragDropEffects allowedEffects)
        {
            if (triggerEvent == null || triggerEvent.Input == null || data == null || allowedEffects == DragDropEffects.None)
                return Task.FromResult(DragDropEffects.None);
            return triggerEvent.Input.StartDrag(triggerEvent.Source, data, allowedEffects, triggerEvent.Pixel);
        }

        /// <summary>The effect a drag starts with over a target: what the keys ask for, if allowed, else move, copy or link.</summary>
        internal static DragDropEffects Preferred(DragDropEffects allowed, KeyModifiers keys)
        {
            bool control = (keys & KeyModifiers.Control) != 0, shift = (keys & KeyModifiers.Shift) != 0, alt = (keys & KeyModifiers.Alt) != 0;
            DragDropEffects wanted = control && shift || alt ? DragDropEffects.Link : control ? DragDropEffects.Copy : shift ? DragDropEffects.Move : DragDropEffects.None;
            if (wanted != DragDropEffects.None && (allowed & wanted) != 0) return wanted;
            return Single(allowed);
        }

        /// <summary>One effect of <paramref name="effects"/>: move, else copy, else link.</summary>
        internal static DragDropEffects Single(DragDropEffects effects)
        {
            if ((effects & DragDropEffects.Move) != 0) return DragDropEffects.Move;
            if ((effects & DragDropEffects.Copy) != 0) return DragDropEffects.Copy;
            if ((effects & DragDropEffects.Link) != 0) return DragDropEffects.Link;
            return DragDropEffects.None;
        }
    }
}
