using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;

namespace AtlasPlot.Controls
{
    /// <summary>Reads and writes the path of a binding on an object of any type: the properties found once per type and path.</summary>
    internal static class PathReader
    {
        private static readonly Dictionary<string, PropertyInfo[]> found = new Dictionary<string, PropertyInfo[]>();

        // the properties along the path from type, or null when one is missing
        private static PropertyInfo[] Chain(Type type, string path)
        {
            string key = type.AssemblyQualifiedName + "|" + path;
            lock (found)
            {
                PropertyInfo[] chain;
                if (found.TryGetValue(key, out chain)) return chain;
                string[] parts = path.Split('.');
                chain = new PropertyInfo[parts.Length];
                Type t = type;
                for (int i = 0; i < parts.Length && chain != null; i++)
                {
                    PropertyInfo p = t.GetProperty(parts[i].Trim(), BindingFlags.Public | BindingFlags.Instance);
                    if (p == null || p.GetIndexParameters().Length > 0) chain = null;
                    else { chain[i] = p; t = p.PropertyType; }
                }
                found[key] = chain;
                return chain;
            }
        }

        /// <summary>The value at <paramref name="path"/> of <paramref name="source"/> (empty: the source); false when a property is missing.</summary>
        public static bool TryRead(object source, string path, out object value)
        {
            value = source;
            if (string.IsNullOrEmpty(path)) return true;
            string[] parts = path.Split('.');
            object at = source;
            for (int i = 0; i < parts.Length; i++)
            {
                if (at == null) { value = null; return true; }   // null on the way: an empty value
                PropertyInfo[] chain = Chain(at.GetType(), parts[i]);
                if (chain == null) { value = null; return false; }
                try { at = chain[0].GetValue(at, null); }
                catch (TargetInvocationException) { value = null; return false; }
            }
            value = at;
            return true;
        }

        /// <summary>Writes <paramref name="value"/> (converted to the property's type) at <paramref name="path"/>; false when it cannot.</summary>
        public static bool TryWrite(object source, string path, object value, CultureInfo culture)
        {
            if (source == null || string.IsNullOrEmpty(path)) return false;
            int dot = path.LastIndexOf('.');
            object owner = source;
            if (dot > 0 && !TryRead(source, path.Substring(0, dot), out owner)) return false;
            if (owner == null) return false;
            PropertyInfo[] chain = Chain(owner.GetType(), path.Substring(dot + 1));
            if (chain == null || !chain[0].CanWrite || chain[0].GetSetMethod() == null) return false;
            object converted;
            if (!BindingOperations.TryConvert(value, chain[0].PropertyType, culture, out converted)) return false;
            try { chain[0].SetValue(owner, converted, null); return true; }
            catch (TargetInvocationException) { return false; }
            catch (ArgumentException) { return false; }
        }

        /// <summary>The property at the end of <paramref name="path"/> of <paramref name="type"/>, or null.</summary>
        public static PropertyInfo Property(Type type, string path)
        {
            if (type == null || string.IsNullOrEmpty(path)) return null;
            PropertyInfo[] chain = Chain(type, path);
            if (chain != null) return chain[chain.Length - 1];
            // the parts one by one: the type of each is the declared type of the one before
            Type t = type;
            PropertyInfo last = null;
            foreach (string part in path.Split('.'))
            {
                last = t.GetProperty(part.Trim(), BindingFlags.Public | BindingFlags.Instance);
                if (last == null) return null;
                t = last.PropertyType;
            }
            return last;
        }

        /// <summary>The value a binding shows for <paramref name="item"/>; false when its path is not there (an empty cell).</summary>
        public static bool TryValue(Binding binding, object item, out object value)
        {
            if (binding == null) { value = item; return true; }
            object source = binding.Source ?? item;
            if (!TryRead(source, binding.Path, out value))
            {
                if (binding.FallbackValue != BindingOperations.DoNothing) { value = binding.FallbackValue; return true; }
                return false;
            }
            if (value == null && binding.TargetNullValue != BindingOperations.DoNothing) value = binding.TargetNullValue;
            return true;
        }

        /// <summary>The text a binding shows for <paramref name="item"/> (none: its ToString()); null for an empty cell.</summary>
        public static string Text(Binding binding, object item)
        {
            object value;
            if (!TryValue(binding, item, out value)) return null;
            CultureInfo culture = binding != null && binding.ConverterCulture != null ? binding.ConverterCulture : CultureInfo.CurrentCulture;
            if (binding != null && binding.Converter != null)
            {
                value = binding.Converter.Convert(value, typeof(string), binding.ConverterParameter, culture);
                if (value == BindingOperations.DoNothing) return null;
            }
            if (value == null) return "";
            if (binding != null && !string.IsNullOrEmpty(binding.StringFormat))
            {
                string format = binding.StringFormat.Contains("{") ? binding.StringFormat : "{0:" + binding.StringFormat + "}";
                try { return string.Format(culture, format, value); }
                catch (FormatException) { }
            }
            var formattable = value as IFormattable;
            return formattable != null ? formattable.ToString(null, culture) : value.ToString();
        }
    }

    /// <summary>Compares references only: the rows of a source are its objects, not objects equal to them.</summary>
    internal sealed class SameObject : IEqualityComparer<object>
    {
        public static readonly SameObject Instance = new SameObject();
        public new bool Equals(object x, object y) { return ReferenceEquals(x, y); }
        public int GetHashCode(object o) { return RuntimeHelpers.GetHashCode(o); }
    }

    /// <summary>
    /// The rows an <see cref="ItemsControl"/> makes of its <see cref="ItemsControl.ItemsSource"/>: an item per object, its
    /// texts read when it is first drawn and again when the object says a property changed; the rows inserted, removed,
    /// moved and replaced as the collection says; in a tree, the children of a node read when it opens. A change that comes on
    /// another thread is posted to the thread that shows the list, where the rows are made again from the collection as it
    /// is then: they never change on another thread.
    /// </summary>
    internal sealed class ItemsSourceView
    {
        private readonly ItemsControl owner;
        private readonly IEnumerable source;
        private readonly Dictionary<INotifyCollectionChanged, ViewItem> collections = new Dictionary<INotifyCollectionChanged, ViewItem>();   // each with the node it holds the children of (null: the top)
        private readonly Dictionary<object, List<ViewItem>> watched = new Dictionary<object, List<ViewItem>>(SameObject.Instance);
        private SynchronizationContext context;
        private int thread = -1;
        private bool attached;
        private int pending;   // 1: a change came on another thread and the rows are made again on ours

        public ItemsSourceView(ItemsControl owner, IEnumerable source)
        {
            this.owner = owner;
            this.source = source;
        }

        public IEnumerable Source { get { return source; } }

        /// <summary>The rows made of the top of the source, in its order.</summary>
        public void Build()
        {
            owner.Items.Clear();
            owner.Items.AddRange(Objects(source).Select(o => Make(o, null)));
        }

        /// <summary>The control is in a figure: the collections and the objects are listened to (from the thread that shows it).</summary>
        public void Attach()
        {
            if (attached) return;
            attached = true;
            context = SynchronizationContext.Current;
            thread = Thread.CurrentThread.ManagedThreadId;
            Listen(source as INotifyCollectionChanged, null);
            Reconcile(owner.Items, source, null);   // what changed while nobody listened
        }

        /// <summary>The control left its figure, or has another source: every event let go.</summary>
        public void Detach()
        {
            if (!attached && collections.Count == 0 && watched.Count == 0) return;
            attached = false;
            foreach (INotifyCollectionChanged c in collections.Keys) c.CollectionChanged -= OnCollectionChanged;
            collections.Clear();
            foreach (object o in watched.Keys) { var n = o as INotifyPropertyChanged; if (n != null) n.PropertyChanged -= OnPropertyChanged; }
            watched.Clear();
            foreach (ViewItem item in owner.AllItemsMade()) item.CellsStale = true;   // read again, listened again, when shown
        }

        private void Listen(INotifyCollectionChanged collection, ViewItem parent)
        {
            if (collection == null || !attached || collections.ContainsKey(collection)) return;
            collections[collection] = parent;
            collection.CollectionChanged += OnCollectionChanged;
        }

        private static List<object> Objects(IEnumerable e)
        {
            var list = new List<object>();
            if (e == null) return list;
            foreach (object o in e) list.Add(o);
            return list;
        }

        private ViewItem Make(object o, ViewItem parent)
        {
            ViewItem item = owner.MakeItem();
            item.DataItem = o;
            item.DataSource = this;
            item.ParentItem = parent;
            item.CellsStale = true;
            item.ChildrenPending = MayHaveChildren(item);
            return item;
        }

        // a node of a tree may have children: its collection is not empty (counted when it is a collection, else read when it opens)
        private bool MayHaveChildren(ViewItem item)
        {
            string path = owner.ChildrenPathOrNull;
            if (string.IsNullOrEmpty(path) || item.DataItem == null || IsAncestor(item.ParentItem, item.DataItem)) return false;
            object value;
            if (!PathReader.TryRead(item.DataItem, path, out value) || !(value is IEnumerable) || value is string) return false;
            var counted = value as ICollection;
            return counted == null || counted.Count > 0;
        }

        // the object is above the node already: its children would go on for ever
        private static bool IsAncestor(ViewItem node, object o)
        {
            for (ViewItem n = node; n != null; n = n.ParentItem) if (ReferenceEquals(n.DataItem, o)) return true;
            return false;
        }

        /// <summary>The texts of an item, read from its object (and the object listened to while the control is in a figure).</summary>
        public void Fill(ViewItem item)
        {
            item.CellsStale = false;
            object o = item.DataItem;
            List<DataGridColumn> columns = owner.Columns;
            Binding first = columns.Count > 0 ? columns[0].Binding ?? owner.DisplayMemberBinding : owner.DisplayMemberBinding;
            item.SetCells(PathReader.Text(first, o) ?? "", columns.Skip(1).Select(c => c.Binding == null ? "" : PathReader.Text(c.Binding, o) ?? "").ToArray());
            Watch(item);
        }

        private void Watch(ViewItem item)
        {
            var n = item.DataItem as INotifyPropertyChanged;
            if (n == null || !attached) return;
            List<ViewItem> items;
            if (!watched.TryGetValue(n, out items))
            {
                watched[n] = items = new List<ViewItem>(1);
                n.PropertyChanged += OnPropertyChanged;
            }
            if (!items.Contains(item)) items.Add(item);
        }

        private void Unwatch(ViewItem item)
        {
            foreach (ViewItem i in Descendants(item))
            {
                List<ViewItem> items;
                if (i.DataItem == null || !watched.TryGetValue(i.DataItem, out items)) continue;
                items.Remove(i);
                if (items.Count > 0) continue;
                watched.Remove(i.DataItem);
                ((INotifyPropertyChanged)i.DataItem).PropertyChanged -= OnPropertyChanged;
            }
            foreach (KeyValuePair<INotifyCollectionChanged, ViewItem> c in collections.Where(c => c.Value != null && Descendants(item).Contains(c.Value)).ToList())
            {
                c.Key.CollectionChanged -= OnCollectionChanged;
                collections.Remove(c.Key);
            }
        }

        private static IEnumerable<ViewItem> Descendants(ViewItem item)
        {
            yield return item;
            foreach (ViewItem child in item.Items)
                foreach (ViewItem d in Descendants(child)) yield return d;
        }

        /// <summary>The value of an item in a column (of Columns), for sorting: the property's own value.</summary>
        public object RawValue(ViewItem item, int column)
        {
            List<DataGridColumn> columns = owner.Columns;
            Binding binding = column < columns.Count ? columns[column].Binding : null;
            if (column == 0 && binding == null) binding = owner.DisplayMemberBinding;
            if (binding == null) return column == 0 ? item.Text : null;
            if (binding.Converter != null || !string.IsNullOrEmpty(binding.StringFormat)) return PathReader.Text(binding, item.DataItem);
            object value;
            return PathReader.TryValue(binding, item.DataItem, out value) ? value : null;
        }

        /// <summary>A cell edited in a grid: written to the object through its column's binding; false when it cannot be.</summary>
        public bool Write(ViewItem item, int column, string text)
        {
            List<DataGridColumn> columns = owner.Columns;
            Binding binding = column < columns.Count ? columns[column].Binding : null;
            item.CellsStale = true;   // shown again as the object has it (formatted, or refused)
            if (binding == null || binding.Mode == BindingMode.OneWay || binding.Mode == BindingMode.OneTime || binding.Converter != null) return false;
            CultureInfo culture = binding.ConverterCulture ?? CultureInfo.CurrentCulture;
            return PathReader.TryWrite(binding.Source ?? item.DataItem, binding.Path, text, culture);
        }

        /// <summary>The children of a node, read from its object when it opens (or when a filter looks into it).</summary>
        public void LoadChildren(ViewItem node)
        {
            if (!node.ChildrenPending) return;
            node.ChildrenPending = false;
            object value;
            string path = owner.ChildrenPathOrNull;
            if (string.IsNullOrEmpty(path) || !PathReader.TryRead(node.DataItem, path, out value)) return;
            var children = value as IEnumerable;
            if (children == null || value is string) return;
            node.Items.Clear();
            foreach (object o in children) node.Items.Add(Make(o, node));
            Listen(children as INotifyCollectionChanged, node);
            ViewItem.Changed();
        }

        /// <summary>Called as the rows are made: a change from another thread is applied first.</summary>
        public void ApplyPending()
        {
            if (Interlocked.Exchange(ref pending, 0) == 0) return;
            Resync();
        }

        // everything again from the collections as they are: the same objects keep their rows (selection, open branches)
        private void Resync()
        {
            try
            {
                Reconcile(owner.Items, source, null);
                foreach (KeyValuePair<INotifyCollectionChanged, ViewItem> c in collections.Where(c => c.Value != null).ToList())
                    if (c.Value.DataSource == this) Reconcile(c.Value.Items, (IEnumerable)c.Key, c.Value);
            }
            catch (InvalidOperationException)
            {
                // the other thread changed the collection while it was read: again on the next frame
                Interlocked.Exchange(ref pending, 1);
                Redraw();
            }
        }

        // the rows of a list made to follow the objects of a collection, the rows of the same objects kept
        private void Reconcile(List<ViewItem> rows, IEnumerable objects, ViewItem parent)
        {
            List<object> now = Objects(objects);   // read first: an exception here leaves the rows as they were
            var old = new Dictionary<object, Queue<ViewItem>>(SameObject.Instance);
            var nulls = new Queue<ViewItem>();
            foreach (ViewItem r in rows)
            {
                if (r.DataSource != this) continue;
                if (r.DataItem == null) { nulls.Enqueue(r); continue; }
                Queue<ViewItem> q;
                if (!old.TryGetValue(r.DataItem, out q)) old[r.DataItem] = q = new Queue<ViewItem>();
                q.Enqueue(r);
            }
            var made = new List<ViewItem>(now.Count);
            foreach (object o in now)
            {
                Queue<ViewItem> q;
                if (o == null ? nulls.Count > 0 : old.TryGetValue(o, out q) && q.Count > 0) made.Add(o == null ? nulls.Dequeue() : old[o].Dequeue());
                else made.Add(Make(o, parent));
            }
            var kept = new HashSet<ViewItem>(made);
            List<ViewItem> gone = rows.Where(r => !kept.Contains(r)).ToList();
            if (gone.Count == 0 && made.Count == rows.Count && made.SequenceEqual(rows)) return;
            rows.Clear();
            rows.AddRange(made);
            Removed(gone);
            Changed();
        }

        private void Removed(List<ViewItem> gone)
        {
            if (gone.Count == 0) return;
            foreach (ViewItem g in gone) Unwatch(g);
            owner.ItemsGone(gone);
        }

        private void Changed()
        {
            ViewItem.Changed();
            Redraw();
        }

        private void Redraw()
        {
            owner.Invalidate();
            Figure figure = owner.Figure;
            if (figure != null) figure.InvalidateFrame();
        }

        // another thread: the rows are made again on the thread of the list
        private bool Elsewhere()
        {
            if (Thread.CurrentThread.ManagedThreadId == thread) return false;
            Interlocked.Exchange(ref pending, 1);
            SynchronizationContext c = context;
            // on the list's thread (a context that runs elsewhere, as a pool's, leaves it to the next frame)
            if (c != null) c.Post(_ => { if (attached && Thread.CurrentThread.ManagedThreadId == thread) ApplyPending(); }, null);
            Figure figure = owner.Figure;
            if (figure != null) figure.InvalidateFrame();   // else applied as the next frame makes the rows
            return true;
        }

        private void OnCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (!attached || Elsewhere()) return;
            var collection = sender as INotifyCollectionChanged;
            ViewItem parent;
            if (collection == null || !collections.TryGetValue(collection, out parent)) return;
            List<ViewItem> rows = parent == null ? owner.Items : parent.Items;
            if (parent != null && parent.ChildrenPending) return;   // read when it opens
            if (!Apply(rows, e, parent)) Reconcile(rows, (IEnumerable)sender, parent);
        }

        // what the collection says changed, applied to the rows of it alone; false when they do not match (made again then)
        private bool Apply(List<ViewItem> rows, NotifyCollectionChangedEventArgs e, ViewItem parent)
        {
            if (rows.Any(r => r.DataSource != this)) return false;
            IList added = e.NewItems, removed = e.OldItems;
            switch (e.Action)
            {
                case NotifyCollectionChangedAction.Add:
                {
                    int at = e.NewStartingIndex < 0 ? rows.Count : e.NewStartingIndex;
                    if (added == null || at > rows.Count) return false;
                    rows.InsertRange(at, added.Cast<object>().Select(o => Make(o, parent)));
                    break;
                }
                case NotifyCollectionChangedAction.Remove:
                {
                    int at = e.OldStartingIndex;
                    if (removed == null || at < 0 || at + removed.Count > rows.Count) return false;
                    for (int i = 0; i < removed.Count; i++) if (!ReferenceEquals(rows[at + i].DataItem, removed[i])) return false;
                    List<ViewItem> gone = rows.GetRange(at, removed.Count);
                    rows.RemoveRange(at, removed.Count);
                    Removed(gone);
                    break;
                }
                case NotifyCollectionChangedAction.Replace:
                {
                    int at = e.OldStartingIndex;
                    if (removed == null || added == null || removed.Count != added.Count || at < 0 || at + removed.Count > rows.Count) return false;
                    var gone = new List<ViewItem>();
                    for (int i = 0; i < added.Count; i++)
                    {
                        if (!ReferenceEquals(rows[at + i].DataItem, removed[i])) return false;
                        gone.Add(rows[at + i]);
                        rows[at + i] = Make(added[i], parent);
                    }
                    Removed(gone);
                    break;
                }
                case NotifyCollectionChangedAction.Move:
                {
                    int from = e.OldStartingIndex, to = e.NewStartingIndex, n = removed == null ? 0 : removed.Count;
                    if (n == 0 || from < 0 || to < 0 || from + n > rows.Count || to + n > rows.Count) return false;
                    List<ViewItem> moving = rows.GetRange(from, n);
                    if (moving.Where((r, i) => !ReferenceEquals(r.DataItem, removed[i])).Any()) return false;
                    rows.RemoveRange(from, n);
                    rows.InsertRange(to, moving);
                    break;
                }
                default:
                    return false;   // Reset: made again
            }
            Changed();
            return true;
        }

        private void OnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (!attached || Elsewhere()) return;
            List<ViewItem> items;
            if (sender == null || !watched.TryGetValue(sender, out items)) return;
            string children = owner.ChildrenPathOrNull;
            foreach (ViewItem item in items.ToList())
            {
                item.CellsStale = true;   // only its texts, read again when drawn
                // its children are another collection now
                if (!string.IsNullOrEmpty(children) && (string.IsNullOrEmpty(e.PropertyName) || children.Split('.')[0] == e.PropertyName))
                {
                    foreach (ViewItem child in item.Items.ToList()) Unwatch(child);
                    List<ViewItem> before = item.Items.ToList();
                    item.Items.Clear();
                    owner.ItemsGone(before);
                    item.ChildrenPending = MayHaveChildren(item);
                    if (item.IsExpanded) LoadChildren(item);
                    ViewItem.Changed();
                }
            }
            Redraw();
        }
    }

    /// <summary>
    /// The texts a control of choices (a combo box, segments, radio buttons) makes of its ItemsSource, one per object, made
    /// again as the collection or an object changes; a change on another thread is applied on the thread of the control.
    /// </summary>
    internal sealed class ChoiceSource
    {
        private readonly Control owner;
        private readonly IEnumerable source;
        private readonly Func<Binding> display;
        private readonly Action<List<string>, int> show;   // the new texts and the index to select (-1: none)
        private readonly Func<int> selected;
        private readonly List<object> objects = new List<object>();
        private readonly List<INotifyPropertyChanged> watched = new List<INotifyPropertyChanged>();
        private SynchronizationContext context;
        private int thread = -1;
        private bool attached;

        public ChoiceSource(Control owner, IEnumerable source, Func<Binding> display, Func<int> selected, Action<List<string>, int> show)
        {
            this.owner = owner;
            this.source = source;
            this.display = display;
            this.selected = selected;
            this.show = show;
        }

        public IEnumerable Source { get { return source; } }

        /// <summary>The object behind each text.</summary>
        public IList<object> Objects { get { return objects; } }

        /// <summary>The texts made again from the source, the object selected staying selected.</summary>
        public void Build()
        {
            int at = selected();
            object was = at >= 0 && at < objects.Count ? objects[at] : null;
            List<object> now;
            try { now = source.Cast<object>().ToList(); }
            catch (InvalidOperationException) { return; }   // changed while read on another thread: its event comes next
            foreach (INotifyPropertyChanged n in watched) n.PropertyChanged -= OnPropertyChanged;
            watched.Clear();
            objects.Clear();
            objects.AddRange(now);
            if (attached) foreach (INotifyPropertyChanged n in now.OfType<INotifyPropertyChanged>().Distinct()) { n.PropertyChanged += OnPropertyChanged; watched.Add(n); }
            int index = was == null ? -1 : objects.FindIndex(o => ReferenceEquals(o, was));
            show(objects.Select(o => PathReader.Text(display(), o) ?? "").ToList(), index);
        }

        public void Attach()
        {
            if (attached) return;
            attached = true;
            context = SynchronizationContext.Current;
            thread = Thread.CurrentThread.ManagedThreadId;
            var c = source as INotifyCollectionChanged;
            if (c != null) c.CollectionChanged += OnCollectionChanged;
            Build();
        }

        public void Detach()
        {
            if (!attached) return;
            attached = false;
            var c = source as INotifyCollectionChanged;
            if (c != null) c.CollectionChanged -= OnCollectionChanged;
            foreach (INotifyPropertyChanged n in watched) n.PropertyChanged -= OnPropertyChanged;
            watched.Clear();
        }

        private void Later()
        {
            if (Thread.CurrentThread.ManagedThreadId == thread) { Build(); owner.Invalidate(); return; }
            SynchronizationContext c = context;
            pendingElsewhere = 1;
            if (c != null) c.Post(_ => { if (attached && Thread.CurrentThread.ManagedThreadId == thread) { ApplyPending(); owner.Invalidate(); } }, null);
            Figure figure = owner.Figure;
            if (figure != null) figure.InvalidateFrame();
        }

        private int pendingElsewhere;

        /// <summary>A change from another thread with no context to post to: applied when the control is drawn.</summary>
        public void ApplyPending()
        {
            if (Interlocked.Exchange(ref pendingElsewhere, 0) == 1) Build();
        }

        private void OnCollectionChanged(object sender, NotifyCollectionChangedEventArgs e) { if (attached) Later(); }

        private void OnPropertyChanged(object sender, PropertyChangedEventArgs e) { if (attached) Later(); }
    }
}
