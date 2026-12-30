using System;
using System.Collections;
using System.Collections.Concurrent;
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
        private static readonly Dictionary<Type, Dictionary<string, PropertyInfo[]>> found = new Dictionary<Type, Dictionary<string, PropertyInfo[]>>();

        // the properties along the path from type, or null when one is missing
        private static PropertyInfo[] Chain(Type type, string path)
        {
            lock (found)
            {
                Dictionary<string, PropertyInfo[]> ofType;
                if (!found.TryGetValue(type, out ofType)) found[type] = ofType = new Dictionary<string, PropertyInfo[]>();
                PropertyInfo[] chain;
                if (ofType.TryGetValue(path, out chain)) return chain;
                string[] parts = path.Split('.');
                chain = new PropertyInfo[parts.Length];
                Type t = type;
                for (int i = 0; i < parts.Length && chain != null; i++)
                {
                    PropertyInfo p = t.GetProperty(parts[i].Trim(), BindingFlags.Public | BindingFlags.Instance);
                    if (p == null || p.GetIndexParameters().Length > 0) chain = null;
                    else { chain[i] = p; t = p.PropertyType; }
                }
                ofType[path] = chain;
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
            string why;
            return TryWrite(source, path, value, culture, out why);
        }

        /// <summary>The same, with why it was refused (the message of the setter's exception; null: no setter, or no such path).</summary>
        public static bool TryWrite(object source, string path, object value, CultureInfo culture, out string why)
        {
            why = null;
            if (source == null || string.IsNullOrEmpty(path)) return false;
            int dot = path.LastIndexOf('.');
            object owner = source;
            if (dot > 0 && !TryRead(source, path.Substring(0, dot), out owner)) return false;
            if (owner == null) return false;
            PropertyInfo[] chain = Chain(owner.GetType(), path.Substring(dot + 1));
            if (chain == null || !chain[0].CanWrite || chain[0].GetSetMethod() == null) return false;
            object converted;
            if (!BindingOperations.TryConvert(value, chain[0].PropertyType, culture, out converted)) { why = DataValidationErrors.NotA(chain[0].PropertyType); return false; }
            try { chain[0].SetValue(owner, converted, null); return true; }
            catch (TargetInvocationException e) { why = (e.InnerException ?? e).Message; return false; }
            catch (ArgumentException e) { why = e.Message; return false; }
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
    /// Passes the events of a collection or an object on to a source that may be gone: a collection that lives longer than
    /// the window it was shown in does not keep the window, and lets go at its next event.
    /// </summary>
    internal sealed class WeakRelay
    {
        private readonly WeakReference<IItemsSourceListener> target;

        public WeakRelay(IItemsSourceListener listener) { target = new WeakReference<IItemsSourceListener>(listener); }

        public void OnCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            IItemsSourceListener t;
            if (target.TryGetTarget(out t)) t.CollectionChanged(sender, e);
            else { var c = sender as INotifyCollectionChanged; if (c != null) c.CollectionChanged -= OnCollectionChanged; }
        }

        public void OnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            IItemsSourceListener t;
            if (target.TryGetTarget(out t)) t.PropertyChanged(sender, e);
            else { var n = sender as INotifyPropertyChanged; if (n != null) n.PropertyChanged -= OnPropertyChanged; }
        }

        public void OnErrorsChanged(object sender, DataErrorsChangedEventArgs e)
        {
            IItemsSourceListener t;
            if (target.TryGetTarget(out t)) t.ErrorsChanged(sender, e);
            else { var n = sender as INotifyDataErrorInfo; if (n != null) n.ErrorsChanged -= OnErrorsChanged; }
        }
    }

    internal interface IItemsSourceListener
    {
        void CollectionChanged(object sender, NotifyCollectionChangedEventArgs e);
        void PropertyChanged(object sender, PropertyChangedEventArgs e);
        void ErrorsChanged(object sender, DataErrorsChangedEventArgs e);
    }

    /// <summary>
    /// The rows an <see cref="ItemsControl"/> makes of its <see cref="ItemsControl.ItemsSource"/>: an item per object, its
    /// texts read when it is first drawn and again when the object says a property changed; the rows inserted, removed,
    /// moved and replaced as the collection says; in a tree, the children of a node read when it opens. A change that comes on
    /// another thread is applied on the thread that shows the figure (that of the control hosting it, else the one that draws
    /// it, never one drawing it for an export), posted to its context, else at the host's next tick: the rows are made again
    /// from the collection as it is then, and the objects that changed are read again. The rows never change on another thread.
    /// </summary>
    internal sealed class ItemsSourceView : IItemsSourceListener
    {
        private readonly ItemsControl owner;
        private readonly IEnumerable source;
        private readonly WeakRelay relay;
        private readonly Dictionary<INotifyCollectionChanged, ViewItem> collections = new Dictionary<INotifyCollectionChanged, ViewItem>(new SameCollection());   // each with the node it holds the children of (null: the top)
        private readonly Dictionary<ViewItem, object> childrenOf = new Dictionary<ViewItem, object>();   // the collection each loaded node's children were read from
        private readonly Dictionary<object, List<ViewItem>> watched = new Dictionary<object, List<ViewItem>>(SameObject.Instance);
        private readonly ConcurrentQueue<Tuple<object, string>> changedElsewhere = new ConcurrentQueue<Tuple<object, string>>();
        private Figure figure;   // the figure it is in: the thread that shows it is the thread of the rows
        private bool attached;
        private int pending;   // 1: a change came on another thread and waits for ours

        private sealed class SameCollection : IEqualityComparer<INotifyCollectionChanged>
        {
            public bool Equals(INotifyCollectionChanged x, INotifyCollectionChanged y) { return ReferenceEquals(x, y); }
            public int GetHashCode(INotifyCollectionChanged o) { return RuntimeHelpers.GetHashCode(o); }
        }

        public ItemsSourceView(ItemsControl owner, IEnumerable source)
        {
            this.owner = owner;
            this.source = source;
            relay = new WeakRelay(this);
        }

        public IEnumerable Source { get { return source; } }

        // the thread that shows the list (any, while it is in no figure)
        private bool OnOwnThread { get { return !attached || figure.OnShowingThread; } }

        // this thread draws the list or makes its rows: true when it is the thread that shows it (it becomes it when no host says)
        private bool Claim() { return !attached || figure.ClaimShowingThread(); }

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
            figure = owner.Figure;
            if (figure == null) return;
            attached = true;
            figure.ClaimShowingThreadIfNone();   // the thread that built it, until one shows it
            Listen(source as INotifyCollectionChanged, null);
            if (!OnOwnThread)
            {
                // added on a thread that does not show the figure: the rows follow on the one that does
                foreach (KeyValuePair<ViewItem, object> c in childrenOf.ToList()) Listen(c.Value as INotifyCollectionChanged, c.Key);
                foreach (ViewItem item in owner.AllItemsMade()) item.CellsStale = true;
                Elsewhere(null, null);
                return;
            }
            Reconcile(owner.Items, source, null);   // what changed while nobody listened
            // the branches read before: listened to, and made to follow what changed meanwhile
            foreach (KeyValuePair<ViewItem, object> c in childrenOf.ToList())
            {
                if (!childrenOf.ContainsKey(c.Key)) continue;   // gone with a branch above it
                Listen(c.Value as INotifyCollectionChanged, c.Key);
                var children = c.Value as IEnumerable;
                if (children != null) Reconcile(c.Key.Items, children, c.Key);
            }
            foreach (ViewItem item in owner.AllItemsMade()) item.CellsStale = true;   // read again, and listened to, when shown
        }

        /// <summary>The control left its figure, or has another source: every event let go.</summary>
        public void Detach()
        {
            if (!attached && collections.Count == 0 && watched.Count == 0) return;
            attached = false;
            foreach (INotifyCollectionChanged c in collections.Keys) c.CollectionChanged -= relay.OnCollectionChanged;
            collections.Clear();
            foreach (object o in watched.Keys) Subscribe(o, false);
            watched.Clear();
            Tuple<object, string> ignored;
            while (changedElsewhere.TryDequeue(out ignored)) { }
            Interlocked.Exchange(ref pending, 0);
            foreach (ViewItem item in owner.AllItemsMade()) item.CellsStale = true;   // read again, listened again, when shown
        }

        private void Listen(INotifyCollectionChanged collection, ViewItem parent)
        {
            if (collection == null || !attached) return;
            ViewItem had;
            if (collections.TryGetValue(collection, out had))
            {
                if (had == parent) return;
                collections[collection] = parent;   // the same collection under another node now
                return;
            }
            collections[collection] = parent;
            collection.CollectionChanged += relay.OnCollectionChanged;
        }

        private void Unlisten(INotifyCollectionChanged collection)
        {
            if (collection == null || !collections.Remove(collection)) return;
            collection.CollectionChanged -= relay.OnCollectionChanged;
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

        // the collection of children of a node's object, or null (none, or its object is above it already)
        private object ChildrenCollection(ViewItem item)
        {
            string path = owner.ChildrenPathOrNull;
            if (string.IsNullOrEmpty(path) || item.DataItem == null || IsAncestor(item.ParentItem, item.DataItem)) return null;
            object value;
            if (!PathReader.TryRead(item.DataItem, path, out value) || !(value is IEnumerable) || value is string) return null;
            return value;
        }

        // a node of a tree may have children: its collection is not empty (counted when it is a collection, else read when it opens)
        private bool MayHaveChildren(ViewItem item)
        {
            object value = ChildrenCollection(item);
            if (value == null) return false;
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
            object o = item.DataItem;
            List<DataGridColumn> columns = owner.Columns;
            // each column's text as its type writes it (a number with its unit, a date, the option chosen, a check box's state)
            string text = columns.Count > 0 && columns[0].Binding != null ? columns[0].CellText(o) : PathReader.Text(owner.DisplayMemberBinding, o) ?? "";
            item.SetCells(text, columns.Skip(1).Select(c => c.Binding == null ? "" : c.CellText(o) ?? "").ToArray());
            item.CellsStale = false;   // read: what the errors below look at reads it no more
            if (o is INotifyDataErrorInfo || item.SourceErrors != null) ReadSourceErrors(item);
            if (Claim()) { Watch(item); WatchEmptyChildren(item); return; }
            // drawn on a thread that only draws (a render thread, an export): its object listened to on the thread that shows it
            Figure f = figure;
            if (f != null) f.PostToShowingThread(() => { if (attached && item.DataSource == this) { Watch(item); WatchEmptyChildren(item); } });
        }

        private void Watch(ViewItem item)
        {
            object o = item.DataItem;
            if (!(o is INotifyPropertyChanged || o is INotifyDataErrorInfo) || !attached) return;
            List<ViewItem> items;
            if (!watched.TryGetValue(o, out items))
            {
                watched[o] = items = new List<ViewItem>(1);
                Subscribe(o, true);
            }
            if (!items.Contains(item)) items.Add(item);
        }

        // an object's changes (INotifyPropertyChanged) and errors (INotifyDataErrorInfo), listened to or let go
        private void Subscribe(object o, bool on)
        {
            var n = o as INotifyPropertyChanged;
            if (n != null) { if (on) n.PropertyChanged += relay.OnPropertyChanged; else n.PropertyChanged -= relay.OnPropertyChanged; }
            var e = o as INotifyDataErrorInfo;
            if (e != null) { if (on) e.ErrorsChanged += relay.OnErrorsChanged; else e.ErrorsChanged -= relay.OnErrorsChanged; }
        }

        // a node with no children yet whose collection says when it gets some: listened to as it is drawn
        private void WatchEmptyChildren(ViewItem item)
        {
            if (!attached || item.ChildrenPending || childrenOf.ContainsKey(item) || string.IsNullOrEmpty(owner.ChildrenPathOrNull)) return;
            var collection = ChildrenCollection(item) as INotifyCollectionChanged;
            if (collection == null) return;
            childrenOf[item] = collection;
            Listen(collection, item);
        }

        // a row and the rows under it left the list: their objects and collections let go
        private void Unwatch(ViewItem item)
        {
            var gone = new HashSet<ViewItem>(Descendants(item));
            foreach (ViewItem i in gone)
            {
                childrenOf.Remove(i);
                List<ViewItem> items;
                if (i.DataItem == null || !watched.TryGetValue(i.DataItem, out items)) continue;
                items.Remove(i);
                if (items.Count > 0) continue;
                watched.Remove(i.DataItem);
                Subscribe(i.DataItem, false);
            }
            foreach (INotifyCollectionChanged c in collections.Where(c => c.Value != null && gone.Contains(c.Value)).Select(c => c.Key).ToList()) Unlisten(c);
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

        /// <summary>A cell edited (a text, or the value its column read): written to the object through its column's binding; false when it cannot be.</summary>
        public bool Write(ViewItem item, int column, object text)
        {
            string why;
            return Write(item, column, text, out why);
        }

        /// <summary>The same, with why it was refused (null: nothing could be written there, no message).</summary>
        public bool Write(ViewItem item, int column, object text, out string why)
        {
            why = null;
            List<DataGridColumn> columns = owner.Columns;
            Binding binding = column < columns.Count ? columns[column].Binding : null;
            item.CellsStale = true;   // shown again as the object has it (formatted, or refused)
            if (binding == null || binding.Mode == BindingMode.OneWay || binding.Mode == BindingMode.OneTime || binding.Converter != null) return false;
            CultureInfo culture = binding.ConverterCulture ?? CultureInfo.CurrentCulture;
            return PathReader.TryWrite(binding.Source ?? item.DataItem, binding.Path, text, culture, out why);
        }

        /// <summary>
        /// The rules of a cell's property after an edit: those the object tells itself (INotifyDataErrorInfo, read with its
        /// texts), else its data annotations; the message of the first broken, or null.
        /// </summary>
        public string RuleError(ViewItem item, int column)
        {
            List<DataGridColumn> columns = owner.Columns;
            Binding binding = column < columns.Count ? columns[column].Binding : null;
            object target = binding == null ? null : binding.Source ?? item.DataItem;
            if (target == null || string.IsNullOrEmpty(binding.Path) || target is INotifyDataErrorInfo) return null;
            int dot = binding.Path.LastIndexOf('.');
            object owner2 = target;
            if (dot > 0 && !PathReader.TryRead(target, binding.Path.Substring(0, dot), out owner2)) return null;
            if (owner2 == null) return null;
            PropertyInfo p = PathReader.Property(owner2.GetType(), binding.Path.Substring(dot + 1));
            if (p == null || !p.CanRead) return null;
            var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
            try
            {
                var context = new System.ComponentModel.DataAnnotations.ValidationContext(owner2, null, null) { MemberName = p.Name };
                System.ComponentModel.DataAnnotations.Validator.TryValidateProperty(p.GetValue(owner2, null), context, results);
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            return results.Select(r => r.ErrorMessage).FirstOrDefault(m => !string.IsNullOrEmpty(m));
        }

        /// <summary>
        /// Checks a row in <paramref name="columns"/>, for Validate: what its object tells (INotifyDataErrorInfo), else the data
        /// annotations of each property, as errors of its cells. A property with no rule costs nothing.
        /// </summary>
        internal void CheckRow(ViewItem item, List<int> columns)
        {
            if (item.DataItem is INotifyDataErrorInfo) { ReadSourceErrors(item); return; }
            foreach (int c in columns)
            {
                if (!HasRules(item, c)) continue;
                string message = RuleError(item, c);
                if (!string.IsNullOrEmpty(message)) owner.SetEditError(item, c, message);
                else if (item.EditErrors != null && item.EditErrors.ContainsKey(c)) owner.SetEditError(item, c, null);   // put right since
            }
        }

        private readonly Dictionary<KeyValuePair<Type, string>, bool> withRules = new Dictionary<KeyValuePair<Type, string>, bool>();

        // whether the property of a cell has a data annotation, known once for each type
        private bool HasRules(ViewItem item, int column)
        {
            Binding binding = column < owner.Columns.Count ? owner.Columns[column].Binding : null;
            object target = binding == null ? null : binding.Source ?? item.DataItem;
            if (target == null) return false;
            var key = new KeyValuePair<Type, string>(target.GetType(), binding.Path);
            bool has;
            if (withRules.TryGetValue(key, out has)) return has;
            has = true;   // a path through other objects: checked each time
            if (binding.Path.IndexOf('.') < 0)
            {
                PropertyInfo p = PathReader.Property(target.GetType(), binding.Path);
                has = p != null && (p.GetCustomAttributes(typeof(System.ComponentModel.DataAnnotations.ValidationAttribute), true).Length > 0
                    || System.ComponentModel.TypeDescriptor.GetProperties(target.GetType())[p.Name] is System.ComponentModel.PropertyDescriptor d
                       && d.Attributes.OfType<System.ComponentModel.DataAnnotations.ValidationAttribute>().Any());
            }
            withRules[key] = has;
            return has;
        }

        // the errors its object tells of its cells' properties (INotifyDataErrorInfo), read with its texts
        private void ReadSourceErrors(ViewItem item)
        {
            var errors = item.DataItem as INotifyDataErrorInfo;
            if (errors == null) { item.SourceErrors = null; return; }
            List<DataGridColumn> columns = owner.Columns;
            Dictionary<int, string> found = null;
            for (int c = 0; c < columns.Count; c++)
            {
                Binding b = columns[c].Binding;
                if (b == null || string.IsNullOrEmpty(b.Path) || b.Source != null) continue;
                string name = b.Path.Substring(b.Path.LastIndexOf('.') + 1);
                if (b.Path.IndexOf('.') >= 0) continue;   // a property of the object itself only
                IEnumerable list = null;
                try { list = errors.HasErrors ? errors.GetErrors(name) : null; }
                catch (Exception) { }
                string message = list == null ? null : string.Join("\n", list.Cast<object>().Select(DataValidationErrors.MessageOf).Where(m => !string.IsNullOrEmpty(m)));
                if (string.IsNullOrEmpty(message)) continue;
                if (found == null) found = new Dictionary<int, string>();
                found[c] = message;
            }
            Dictionary<int, string> before = item.SourceErrors;
            bool same = (before == null || before.Count == 0) ? found == null : found != null && before.Count == found.Count && before.All(kv => { string v; return found.TryGetValue(kv.Key, out v) && v == kv.Value; });
            item.SourceErrors = found;
            if (!same) owner.CellErrorsChanged(item);   // told only when they changed
        }

        /// <summary>The children of a node, read from its object when it opens (or when a filter looks into it).</summary>
        public void LoadChildren(ViewItem node)
        {
            if (!node.ChildrenPending) return;
            node.ChildrenPending = false;
            object value = ChildrenCollection(node);
            if (value == null) return;
            node.Items.Clear();
            foreach (object o in (IEnumerable)value) node.Items.Add(Make(o, node));
            childrenOf[node] = value;
            Listen(value as INotifyCollectionChanged, node);
            ViewItem.Changed();
        }

        /// <summary>Called as the rows are made: a change from another thread is applied first (on the list's own thread only).</summary>
        public void ApplyPending()
        {
            if (!attached || !Claim() || Interlocked.Exchange(ref pending, 0) == 0) return;
            var objects = new List<Tuple<object, string>>();
            Tuple<object, string> p;
            while (changedElsewhere.TryDequeue(out p)) objects.Add(p);
            Resync();
            foreach (Tuple<object, string> o in objects)
                if (ReferenceEquals(o.Item2, ErrorsOnly)) ObjectChanged(o.Item1, null, false); else ObjectChanged(o.Item1, o.Item2);
        }

        /// <summary>Everything read again: the collections (a list that changed without saying so) and the texts.</summary>
        public void Refresh()
        {
            if (Claim()) Resync();
            else Elsewhere(null, null);
            foreach (ViewItem item in owner.AllItemsMade()) item.CellsStale = true;
        }

        // everything again from the collections as they are: the same objects keep their rows (selection, open branches)
        private void Resync()
        {
            try
            {
                Reconcile(owner.Items, source, null);
                foreach (KeyValuePair<ViewItem, object> c in childrenOf.ToList())
                {
                    var children = c.Value as IEnumerable;
                    if (children != null && childrenOf.ContainsKey(c.Key) && c.Key.DataSource == this) Reconcile(c.Key.Items, children, c.Key);
                }
            }
            catch (Exception e) when (e is InvalidOperationException || e is ArgumentException || e is IndexOutOfRangeException)
            {
                // the other thread changed a collection while it was read: again on the next frame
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
            Changing();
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

        // the rows are about to change: the control notes the row it had the keyboard on
        private void Changing() { owner.SourceRowsChanging(); }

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

        // another thread: the change waits for the thread that shows the figure (posted to its context; without one, the host
        // is asked for a frame at its next tick, and the rows follow as it is drawn). Nothing that draws is called from here.
        private static readonly string ErrorsOnly = new string('\0', 1);   // a change of errors from another thread, not of a value

        private bool Elsewhere(object changedObject, string property)
        {
            if (OnOwnThread) return false;
            if (changedObject != null) changedElsewhere.Enqueue(Tuple.Create(changedObject, property));
            if (Interlocked.Exchange(ref pending, 1) == 1) return true;   // asked already
            Figure f = figure;
            if (f == null) return true;
            SynchronizationContext c = f.ShowingContext;
            Action apply = () => { if (attached && figure.OnShowingThread) { ApplyPending(); Redraw(); } };
            // without a context, at the host's next tick, on its thread (a frame drawn on a render thread does not apply it)
            if (c == null) { f.PostToShowingThread(apply); return true; }
            c.Post(_ =>
            {
                if (attached && figure.OnShowingThread) apply();
                else if (figure != null) figure.PostToShowingThread(apply);   // the context of another thread: at the host's tick
            }, null);
            return true;
        }

        void IItemsSourceListener.CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (!attached || Elsewhere(null, null)) return;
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
            IList added = e.NewItems, removed = e.OldItems;
            switch (e.Action)
            {
                case NotifyCollectionChangedAction.Add:
                {
                    int at = e.NewStartingIndex < 0 ? rows.Count : e.NewStartingIndex;
                    if (added == null || at > rows.Count) return false;
                    Changing();
                    rows.InsertRange(at, added.Cast<object>().Select(o => Make(o, parent)));
                    break;
                }
                case NotifyCollectionChangedAction.Remove:
                {
                    int at = e.OldStartingIndex;
                    if (removed == null || at < 0 || at + removed.Count > rows.Count) return false;
                    for (int i = 0; i < removed.Count; i++) if (!ReferenceEquals(rows[at + i].DataItem, removed[i])) return false;
                    Changing();
                    List<ViewItem> gone = rows.GetRange(at, removed.Count);
                    rows.RemoveRange(at, removed.Count);
                    Removed(gone);
                    break;
                }
                case NotifyCollectionChangedAction.Replace:
                {
                    int at = e.OldStartingIndex;
                    if (removed == null || added == null || removed.Count != added.Count || at < 0 || at + removed.Count > rows.Count) return false;
                    for (int i = 0; i < added.Count; i++) if (!ReferenceEquals(rows[at + i].DataItem, removed[i])) return false;
                    Changing();
                    var gone = new List<ViewItem>();
                    for (int i = 0; i < added.Count; i++)
                    {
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
                    Changing();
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

        void IItemsSourceListener.PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (!attached || Elsewhere(sender, e.PropertyName)) return;
            ObjectChanged(sender, e.PropertyName);
        }

        // an object's errors changed (from any thread: read again on the list's own, with its texts)
        void IItemsSourceListener.ErrorsChanged(object sender, DataErrorsChangedEventArgs e)
        {
            if (!attached || Elsewhere(sender, ErrorsOnly)) return;
            ObjectChanged(sender, null, false);
        }

        // an object said a property changed: its rows read again when drawn; in a tree, its children followed if they are another collection
        private void ObjectChanged(object sender, string property) { ObjectChanged(sender, property, true); }

        private void ObjectChanged(object sender, string property, bool valueChanged)
        {
            List<ViewItem> items;
            if (sender == null || !watched.TryGetValue(sender, out items)) return;
            // a value changed: the message of an edit refused ("it stays 1200") is no longer true
            if (valueChanged) foreach (ViewItem item in items) owner.ForgetEditErrors(item, property);
            string children = owner.ChildrenPathOrNull;
            bool aboutChildren = !string.IsNullOrEmpty(children) && (string.IsNullOrEmpty(property) || children.Split('.')[0] == property);
            foreach (ViewItem item in items.ToList())
            {
                item.CellsStale = true;   // only its texts, read again when drawn
                if (aboutChildren) ChildrenMayHaveChanged(item);
            }
            Redraw();
        }

        // the property of the children was set: nothing to do when it is the same collection (its own events tell), else
        // the rows follow the new one, those of the objects in both kept (their selection and open branches)
        private void ChildrenMayHaveChanged(ViewItem item)
        {
            object now = ChildrenCollection(item);
            if (item.ChildrenPending) { item.ChildrenPending = MayHaveChildren(item); ViewItem.Changed(); return; }   // not read yet
            object before;
            childrenOf.TryGetValue(item, out before);
            if (ReferenceEquals(now, before) && (now != null || item.Items.Count == 0)) return;
            Unlisten(before as INotifyCollectionChanged);
            childrenOf.Remove(item);
            if (now != null)
            {
                childrenOf[item] = now;
                Listen(now as INotifyCollectionChanged, item);
            }
            Reconcile(item.Items, (IEnumerable)now ?? new object[0], item);
            ViewItem.Changed();
        }
    }

    /// <summary>
    /// The texts a control of choices (a combo box, segments, radio buttons) makes of its ItemsSource, one per object, made
    /// again as the collection or an object changes; a change on another thread is applied on the thread of the control.
    /// </summary>
    internal sealed class ChoiceSource : IItemsSourceListener
    {
        private readonly Control owner;
        private readonly IEnumerable source;
        private readonly Func<Binding> display;
        private readonly Action<List<string>, int, bool> show;   // the new texts, the index to select (-1: none) and whether the object chosen is gone
        private readonly Func<int> selected;
        private readonly WeakRelay relay;
        private readonly List<object> objects = new List<object>();
        private readonly List<INotifyPropertyChanged> watched = new List<INotifyPropertyChanged>();
        private Figure figure;
        private bool attached;
        private int pendingElsewhere;
        private int shownCount = -1;

        public ChoiceSource(Control owner, IEnumerable source, Func<Binding> display, Func<int> selected, Action<List<string>, int, bool> show)
        {
            this.owner = owner;
            this.source = source;
            this.display = display;
            this.selected = selected;
            this.show = show;
            relay = new WeakRelay(this);
        }

        public IEnumerable Source { get { return source; } }

        /// <summary>The object behind each text.</summary>
        public IList<object> Objects { get { return objects; } }

        private bool OnOwnThread { get { return !attached || figure.OnShowingThread; } }

        /// <summary>Throws when the texts were changed by the application while the source makes them.</summary>
        public void Check(int count)
        {
            if (shownCount >= 0 && count != shownCount)
                throw new InvalidOperationException("Items has options of its own while ItemsSource is set: Items and ItemsSource do not go together");
        }

        /// <summary>The texts made again from the source, the object selected staying selected.</summary>
        public void Build()
        {
            if (attached && !figure.ClaimShowingThread()) { Later(); return; }   // made on the thread that shows the figure
            int at = selected();
            object was = at >= 0 && at < objects.Count ? objects[at] : null;
            List<object> now;
            try { now = source.Cast<object>().ToList(); }
            catch (Exception e) when (e is InvalidOperationException || e is ArgumentException || e is IndexOutOfRangeException)
            {
                Interlocked.Exchange(ref pendingElsewhere, 1);   // changed while read on another thread: again at the next frame
                return;
            }
            foreach (INotifyPropertyChanged n in watched) n.PropertyChanged -= relay.OnPropertyChanged;
            watched.Clear();
            objects.Clear();
            objects.AddRange(now);
            if (attached) foreach (INotifyPropertyChanged n in now.OfType<INotifyPropertyChanged>().Distinct()) { n.PropertyChanged += relay.OnPropertyChanged; watched.Add(n); }
            int index = was == null ? -1 : objects.FindIndex(o => ReferenceEquals(o, was));
            shownCount = -1;
            show(objects.Select(o => PathReader.Text(display(), o) ?? "").ToList(), index, was != null && index < 0);
            shownCount = objects.Count;
        }

        public void Attach()
        {
            if (attached) return;
            figure = owner.Figure;
            if (figure == null) return;
            attached = true;
            figure.ClaimShowingThreadIfNone();
            var c = source as INotifyCollectionChanged;
            if (c != null) c.CollectionChanged += relay.OnCollectionChanged;
            Build();
        }

        public void Detach()
        {
            if (!attached) return;
            attached = false;
            var c = source as INotifyCollectionChanged;
            if (c != null) c.CollectionChanged -= relay.OnCollectionChanged;
            foreach (INotifyPropertyChanged n in watched) n.PropertyChanged -= relay.OnPropertyChanged;
            watched.Clear();
            Interlocked.Exchange(ref pendingElsewhere, 0);
        }

        // a change: made now on the thread that shows the figure, else there (posted to its context, or at the host's next tick)
        private void Later()
        {
            if (OnOwnThread) { Build(); owner.Invalidate(); return; }
            if (Interlocked.Exchange(ref pendingElsewhere, 1) == 1) return;   // asked already
            Figure f = figure;
            if (f == null) return;
            SynchronizationContext c = f.ShowingContext;
            // nothing that would draw is called from here: the window's handlers belong to its own thread
            Action apply = () => { Figure now = figure; if (attached && now != null && now.OnShowingThread) { ApplyPending(); owner.Invalidate(); now.InvalidateFrame(); } };
            if (c == null) { f.PostToShowingThread(apply); return; }
            c.Post(_ =>
            {
                Figure now = figure;
                if (attached && now != null && now.OnShowingThread) apply();
                else if (now != null) now.PostToShowingThread(apply);
            }, null);
        }

        /// <summary>A change from another thread with no context to post to: applied when the control is drawn (on its own thread).</summary>
        public void ApplyPending()
        {
            if (attached && figure.ClaimShowingThread() && Interlocked.Exchange(ref pendingElsewhere, 0) == 1) Build();
        }

        void IItemsSourceListener.CollectionChanged(object sender, NotifyCollectionChangedEventArgs e) { if (attached) Later(); }

        void IItemsSourceListener.PropertyChanged(object sender, PropertyChangedEventArgs e) { if (attached) Later(); }

        void IItemsSourceListener.ErrorsChanged(object sender, DataErrorsChangedEventArgs e) { }
    }
}
