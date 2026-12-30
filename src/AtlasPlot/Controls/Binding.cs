using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading;
using AtlasPlot.Interactivity;
using Color = ScottPlot.Color;

namespace AtlasPlot.Controls
{
    /// <summary>Which way a binding carries values, as in Avalonia.</summary>
    public enum BindingMode
    {
        /// <summary>Both ways for a value the user changes (a slider's value, a box's text), else to the control only.</summary>
        Default,
        /// <summary>From the source to the control.</summary>
        OneWay,
        /// <summary>Both ways.</summary>
        TwoWay,
        /// <summary>From the source to the control, once (and again when the data context changes).</summary>
        OneTime,
        /// <summary>From the control to the source.</summary>
        OneWayToSource,
    }

    /// <summary>When a binding writes the control's value to the source.</summary>
    public enum UpdateSourceTrigger
    {
        /// <summary>As it changes (<see cref="PropertyChanged"/>).</summary>
        Default,
        /// <summary>As it changes.</summary>
        PropertyChanged,
        /// <summary>When the control loses the keyboard (a text written once, not as it is typed).</summary>
        LostFocus,
        /// <summary>Only when <see cref="BindingExpression.UpdateSource"/> is called.</summary>
        Explicit,
    }

    /// <summary>Converts a value of the source for the control, and back, as Avalonia's IValueConverter.</summary>
    public interface IValueConverter
    {
        /// <summary>
        /// The source's <paramref name="value"/> as the control's property takes it (<paramref name="targetType"/>);
        /// <see cref="BindingOperations.DoNothing"/> leaves the control as it is.
        /// </summary>
        object Convert(object value, Type targetType, object parameter, CultureInfo culture);

        /// <summary>The control's <paramref name="value"/> as the source's property takes it.</summary>
        object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture);
    }

    /// <summary>A converter made of functions: <c>new FuncValueConverter&lt;double, string&gt;(v =&gt; v.ToString("F1"))</c>.</summary>
    public class FuncValueConverter<TIn, TOut> : IValueConverter
    {
        private readonly Func<TIn, TOut> convert;
        private readonly Func<TOut, TIn> back;

        /// <summary>Converts with <paramref name="convert"/>, and back with <paramref name="back"/> (none: one way).</summary>
        public FuncValueConverter(Func<TIn, TOut> convert, Func<TOut, TIn> back = null)
        {
            this.convert = convert ?? throw new ArgumentNullException(nameof(convert));
            this.back = back;
        }

        /// <inheritdoc/>
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is TIn || (value == null && default(TIn) == null)) return convert((TIn)value);
            object converted;
            return BindingOperations.TryConvert(value, typeof(TIn), culture, out converted) ? convert((TIn)converted) : BindingOperations.DoNothing;
        }

        /// <inheritdoc/>
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (back == null) return BindingOperations.DoNothing;
            object converted;
            return BindingOperations.TryConvert(value, typeof(TOut), culture, out converted) ? (object)back((TOut)converted) : BindingOperations.DoNothing;
        }
    }

    /// <summary>Where a binding finds its source, relative to the control (<see cref="Binding.RelativeSource"/>).</summary>
    public enum RelativeSourceMode
    {
        /// <summary>The control's data context (as with no relative source).</summary>
        DataContext,
        /// <summary>The control itself.</summary>
        Self,
        /// <summary>A container above the control, of <see cref="RelativeSource.AncestorType"/>.</summary>
        FindAncestor,
    }

    /// <summary>A source relative to the control, as in Avalonia: itself, or a container above it.</summary>
    public class RelativeSource
    {
        /// <summary>The data context.</summary>
        public RelativeSource() { }

        /// <summary>A source of <paramref name="mode"/>.</summary>
        public RelativeSource(RelativeSourceMode mode) { Mode = mode; }

        /// <summary>The control itself, or a container above it.</summary>
        public RelativeSourceMode Mode { get; set; }

        /// <summary>The type of the container looked for (any container when null).</summary>
        public Type AncestorType { get; set; }

        /// <summary>Which one of those, counting up from the control (1: the nearest).</summary>
        public int AncestorLevel { get; set; } = 1;
    }

    /// <summary>Values a converter or a binding uses, as in Avalonia.</summary>
    public static class BindingOperations
    {
        private sealed class Nothing { public override string ToString() { return "(do nothing)"; } }

        /// <summary>Returned by a converter: the binding leaves the control (or the source) as it is.</summary>
        public static readonly object DoNothing = new Nothing();

        /// <summary>
        /// <paramref name="value"/> as <paramref name="type"/>: itself when it is one; numbers and dates by their type;
        /// enums from their names or numbers; colors from "#RRGGBB"; anything as text; else the type's converter.
        /// </summary>
        public static bool TryConvert(object value, Type type, CultureInfo culture, out object result)
        {
            culture = culture ?? CultureInfo.CurrentCulture;
            result = null;
            Type plain = Nullable.GetUnderlyingType(type) ?? type;
            if (value == null)
            {
                result = type.IsValueType && Nullable.GetUnderlyingType(type) == null ? Activator.CreateInstance(type) : null;
                return true;
            }
            if (type.IsInstanceOfType(value)) { result = value; return true; }
            // a date and a date with its offset: one into the other (DateTimeOffset is no IConvertible)
            if (plain == typeof(DateTimeOffset) && value is DateTime) { result = new DateTimeOffset((DateTime)value); return true; }
            if (plain == typeof(DateTime) && value is DateTimeOffset) { result = ((DateTimeOffset)value).LocalDateTime; return true; }
            try
            {
                if (plain == typeof(string))
                {
                    var formattable = value as IFormattable;
                    result = formattable != null ? formattable.ToString(null, culture) : value.ToString();
                    return true;
                }
                var text = value as string;
                if (plain.IsEnum)
                {
                    result = text != null ? Enum.Parse(plain, text, true) : Enum.ToObject(plain, value);
                    return true;
                }
                if (plain == typeof(Color) && text != null)
                {
                    result = Color.FromHex(text.Trim());
                    return true;
                }
                if (text != null && text.Length == 0 && Nullable.GetUnderlyingType(type) != null) return true;   // empty text: no value
                if (value is IConvertible && typeof(IConvertible).IsAssignableFrom(plain))
                {
                    result = System.Convert.ChangeType(value, plain, culture);
                    return true;
                }
                TypeConverter converter = TypeDescriptor.GetConverter(plain);
                if (converter != null && converter.CanConvertFrom(value.GetType()))
                {
                    result = converter.ConvertFrom(null, culture, value);
                    return true;
                }
            }
            catch (Exception) { }   // text that is not a number: no value
            return false;
        }
    }

    /// <summary>
    /// What ties a property of a control to a property of a source, as Avalonia's Binding: <see cref="Path"/> names the
    /// source's property ("Name", "Address.Street", or empty for the source itself), read from the control's
    /// <see cref="FigureElement.DataContext"/> unless <see cref="Source"/>, <see cref="ElementName"/> or
    /// <see cref="RelativeSource"/> says otherwise. <c>label.Bind(l =&gt; l.Text, new Binding("Name"))</c> ties it.
    /// </summary>
    public class Binding
    {
        /// <summary>A binding to the source itself.</summary>
        public Binding() { }

        /// <summary>A binding to the property <paramref name="path"/> of the source.</summary>
        public Binding(string path) { Path = path; }

        /// <summary>A binding to <paramref name="path"/>, carried by <paramref name="mode"/>.</summary>
        public Binding(string path, BindingMode mode) { Path = path; Mode = mode; }

        /// <summary>The source's property: a name, or names joined by dots ("Address.Street"); empty for the source itself.</summary>
        public string Path { get; set; } = "";

        /// <summary>Which way values go (<see cref="BindingMode.Default"/>: both ways for what the user changes).</summary>
        public BindingMode Mode { get; set; }

        /// <summary>Converts the values both ways (none: they are converted by their types).</summary>
        public IValueConverter Converter { get; set; }

        /// <summary>Given to <see cref="Converter"/>.</summary>
        public object ConverterParameter { get; set; }

        /// <summary>The culture of the conversions and of <see cref="StringFormat"/> (the current one when null).</summary>
        public CultureInfo ConverterCulture { get; set; }

        /// <summary>For a text property: how the value is written, "{0:F2} m" or just "F2".</summary>
        public string StringFormat { get; set; }

        /// <summary>Shown when the path cannot be followed (no source yet, a property missing).</summary>
        public object FallbackValue { get; set; } = BindingOperations.DoNothing;

        /// <summary>Shown when the source's value is null.</summary>
        public object TargetNullValue { get; set; } = BindingOperations.DoNothing;

        /// <summary>The source, instead of the data context.</summary>
        public object Source { get; set; }

        /// <summary>The source is the element of the figure with this <see cref="FigureElement.Name"/>.</summary>
        public string ElementName { get; set; }

        /// <summary>The source is the control itself, or a container above it.</summary>
        public RelativeSource RelativeSource { get; set; }

        /// <summary>With the control's value written to the source as it changes: how long to wait after the last change, in milliseconds.</summary>
        public int Delay { get; set; }

        /// <summary>When the control's value is written to the source.</summary>
        public UpdateSourceTrigger UpdateSourceTrigger { get; set; }

        internal Binding Copy() { return (Binding)MemberwiseClone(); }
    }

    /// <summary>
    /// A binding at work between a control's property and its source, as Avalonia's BindingExpression: made by the
    /// <c>Bind</c> methods (<see cref="BindingExtensions"/>), it lasts until <see cref="Dispose"/>.
    /// </summary>
    public sealed class BindingExpression : IDisposable
    {
        private readonly FigureElement target;
        private readonly Binding binding;
        private readonly Type targetType;
        private readonly Func<object> readTarget;
        private readonly Action<object> writeTarget;
        private readonly Func<object, object> toTarget, toSource;
        private readonly BindingMode mode;
        private readonly Action stopTarget;
        private readonly SynchronizationContext context;
        private PathObserver path;
        private bool busy, dirty, disposed, removed;
        private Timer delay;
        private readonly Control control;   // the control whose errors its errors are (null: the target is no control)
        private INotifyDataErrorInfo errorSource;   // the owner of the property, when it tells its errors itself
        private readonly ErrorsRelay errorsRelay;     // heard through it: a source that lives long does not keep the window

        // passes the errors of a source on to a binding that may be gone (then lets go of the source at its next event)
        private sealed class ErrorsRelay
        {
            private readonly WeakReference<BindingExpression> to;
            public ErrorsRelay(BindingExpression b) { to = new WeakReference<BindingExpression>(b); }
            public void On(object sender, DataErrorsChangedEventArgs e)
            {
                BindingExpression b;
                if (to.TryGetTarget(out b)) b.OnSourceErrorsChanged(sender, e);
                else { var source = sender as INotifyDataErrorInfo; if (source != null) source.ErrorsChanged -= On; }
            }
        }
        private readonly object refusedSlot = new object();   // a text that did not convert, a setter that threw
        private readonly object rulesSlot = new object();     // the data annotations, or the INotifyDataErrorInfo, of the property

        internal BindingExpression(FigureElement target, Binding binding, Type targetType, Func<object> readTarget, Action<object> writeTarget,
                                   Func<Action, Action> listenTarget, Func<object, object> toTarget = null, Func<object, object> toSource = null)
        {
            this.target = target;
            this.binding = binding.Copy();
            this.targetType = targetType;
            this.readTarget = readTarget;
            this.writeTarget = writeTarget;
            this.toTarget = toTarget;
            this.toSource = toSource;
            context = SynchronizationContext.Current;
            mode = binding.Mode != BindingMode.Default ? binding.Mode : listenTarget != null && readTarget != null ? BindingMode.TwoWay : BindingMode.OneWay;
            if ((mode == BindingMode.TwoWay || mode == BindingMode.OneWayToSource) && listenTarget != null && readTarget != null)
                stopTarget = listenTarget(OnTargetChanged);
            if (this.binding.UpdateSourceTrigger == UpdateSourceTrigger.LostFocus && target != null) target.LostFocus += OnLostFocus;
            if (target != null)
            {
                target.DataContextChanged += OnRootChanged;
                target.AttachedChanged += OnAttachedChanged;
            }
            control = target as Control;
            if (control != null) control.Bindings.Add(this);
            errorsRelay = new ErrorsRelay(this);
            Rebind();
            if (mode == BindingMode.OneWayToSource) UpdateSource();
        }

        /// <summary>Which way it carries values (never <see cref="BindingMode.Default"/>).</summary>
        public BindingMode Mode { get { return mode; } }

        /// <summary>The object the path starts from now (the data context, the source, the element named...), or null.</summary>
        public object Root { get { return path == null ? null : path.Root; } }

        private CultureInfo Culture { get { return binding.ConverterCulture ?? CultureInfo.CurrentCulture; } }

        // the source, found again: the data context or the named element may have changed
        private void Rebind()
        {
            if (disposed) return;
            object root = FindRoot();
            if (path != null && ReferenceEquals(path.Root, root)) { if (mode != BindingMode.OneWayToSource) UpdateTarget(); return; }
            if (path != null) path.Dispose();
            path = new PathObserver(root, binding.Path, OnSourceChanged, target != null, !removed);
            if (mode != BindingMode.OneWayToSource) UpdateTarget();
            // the rules of the new source counted at once (an empty field shows them once it is touched)
            if (mode == BindingMode.TwoWay || mode == BindingMode.OneWayToSource) CheckRules();
        }

        private object FindRoot()
        {
            if (binding.Source != null) return binding.Source;
            if (!string.IsNullOrEmpty(binding.ElementName)) return target != null && target.Figure != null ? target.Figure.FindName(binding.ElementName) : null;
            RelativeSource relative = binding.RelativeSource;
            if (relative != null && relative.Mode == RelativeSourceMode.Self) return target;
            if (relative != null && relative.Mode == RelativeSourceMode.FindAncestor)
            {
                int left = Math.Max(1, relative.AncestorLevel);
                for (FigureElement e = target == null ? null : target.RoutingParent; e != null; e = e.RoutingParent)
                    if ((relative.AncestorType == null || relative.AncestorType.IsInstanceOfType(e)) && --left == 0) return e;
                return null;
            }
            return target == null ? null : target.DataContext;
        }

        private void OnRootChanged(object sender, EventArgs e) { Rebind(); }

        // a control taken out of its figure listens to its source no more, which would keep it in memory; back in a
        // figure, it shows what the source has by then
        private void OnAttachedChanged(object sender, EventArgs e)
        {
            if (disposed) return;
            removed = target.Figure == null;
            if (path != null) path.Listen(!removed);
            if (removed && errorSource != null) { errorSource.ErrorsChanged -= errorsRelay.On; errorSource = null; }   // listened to again when back
            if (!removed) Rebind();
        }

        private void OnSourceChanged()
        {
            if (busy || mode == BindingMode.OneTime || mode == BindingMode.OneWayToSource) return;
            UpdateTarget();
        }

        /// <summary>Gives the control the source's value now (for a source that does not say when it changes).</summary>
        public void UpdateTarget()
        {
            if (disposed || path == null || mode == BindingMode.OneWayToSource) return;
            FollowErrors();
            if (!busy && control != null && control.ValidationOrNull != null) control.ValidationOrNull.Set(refusedSlot, null);   // the source's own value: what was refused is gone
            object value;
            if (!path.TryGetValue(out value))
            {
                if (binding.FallbackValue == BindingOperations.DoNothing) return;
                value = binding.FallbackValue;
            }
            else if (value == null && binding.TargetNullValue != BindingOperations.DoNothing) value = binding.TargetNullValue;
            else
            {
                if (toTarget != null) value = toTarget(value);
                if (binding.Converter != null) value = binding.Converter.Convert(value, targetType, binding.ConverterParameter, Culture);
                if (value == BindingOperations.DoNothing) return;
                if (!string.IsNullOrEmpty(binding.StringFormat) && targetType == typeof(string)) value = Format(value);
            }
            object converted;
            if (!BindingOperations.TryConvert(value, targetType, Culture, out converted)) return;
            busy = true;
            try { writeTarget(converted); }
            finally { busy = false; }
        }

        /// <summary>The same as <see cref="UpdateTarget"/>.</summary>
        public void Refresh() { UpdateTarget(); }

        private string Format(object value)
        {
            string format = binding.StringFormat;
            if (!format.Contains("{")) format = "{0:" + format + "}";
            return string.Format(Culture, format, value);
        }

        private void OnTargetChanged()
        {
            if (busy || disposed) return;
            UpdateSourceTrigger trigger = binding.UpdateSourceTrigger;
            if (trigger == UpdateSourceTrigger.Explicit) return;
            if (trigger == UpdateSourceTrigger.LostFocus) { dirty = true; return; }
            if (binding.Delay > 0 && context != null)
            {
                // the last change after a pause: a search box asks once the typing stops
                if (delay != null) delay.Dispose();
                delay = new Timer(_ => context.Post(__ => UpdateSource(), null), null, binding.Delay, Timeout.Infinite);
                return;
            }
            UpdateSource();
        }

        /// <summary>What was typed and waits for the field to be left: written now (a shortcut runs a command meanwhile).</summary>
        internal void WritePending()
        {
            if (!dirty) return;
            dirty = false;
            UpdateSource();
        }

        private void OnLostFocus(object sender, EventArgs e)
        {
            if (!dirty) return;
            dirty = false;
            UpdateSource();
        }

        /// <summary>Writes the control's value to the source now (with <see cref="UpdateSourceTrigger.Explicit"/>, the only way).</summary>
        public void UpdateSource()
        {
            if (disposed || path == null || readTarget == null || mode == BindingMode.OneWay || mode == BindingMode.OneTime) return;
            object value = readTarget();
            Type sourceType = path.ValueType;
            if (sourceType == null) return;
            if (binding.Converter != null) value = binding.Converter.ConvertBack(value, sourceType, binding.ConverterParameter, Culture);
            else if (toSource != null) value = toSource(value);
            if (value == BindingOperations.DoNothing) return;
            object converted;
            if (!BindingOperations.TryConvert(value, sourceType, Culture, out converted))
            {
                // the text stays in the field, the source keeps its last value: an error that says so
                Refused(DataValidationErrors.NotA(sourceType));
                return;
            }
            busy = true;   // what the source says back is not news
            try { path.TrySetValue(converted); }
            catch (TargetInvocationException e)
            {
                Refused((e.InnerException ?? e).Message);   // the setter refused it
                return;
            }
            catch (ArgumentException e) { Refused(e.Message); return; }
            finally { busy = false; }
            if (control != null) control.Validation.Set(refusedSlot, null);
            CheckRules();
            // the source may have kept another value (a limit of its own): the control shows that one
            if (mode == BindingMode.TwoWay) UpdateTarget();
        }

        // a value refused: the message says why and what the source keeps
        private void Refused(string why)
        {
            if (control == null) return;
            control.Validation.Set(refusedSlot, new object[] { DataValidationErrors.Kept(why, ShownValue()) });
        }

        // the source's value as the control would show it
        private string ShownValue()
        {
            object value;
            if (path == null || !path.TryGetValue(out value) || value == null) return "";
            try
            {
                if (toTarget != null) value = toTarget(value);
                if (binding.Converter != null) value = binding.Converter.Convert(value, targetType, binding.ConverterParameter, Culture);
                if (value == null || value == BindingOperations.DoNothing) return "";
                if (!string.IsNullOrEmpty(binding.StringFormat)) return Format(value);
                var formattable = value as IFormattable;
                return formattable != null ? formattable.ToString(null, Culture) : value.ToString();
            }
            catch (Exception) { return ""; }
        }

        /// <summary>
        /// The rules of the source's property checked (the check of a whole form): what the control holds is written first if
        /// it waits (a trigger on leaving the field), then the data annotations, or the source's INotifyDataErrorInfo.
        /// </summary>
        internal void Validate()
        {
            if (disposed || path == null) return;
            if (dirty) { dirty = false; UpdateSource(); }
            CheckRules();
        }

        // the errors of the property: the source's own (INotifyDataErrorInfo) when it has them, else its data annotations
        private void CheckRules()
        {
            if (control == null || path == null) return;
            FollowErrors();
            PropertyInfo property = path.Property;
            object owner = path.Owner;
            if (owner == null || property == null) { control.Validation.Set(rulesSlot, null); return; }
            if (errorSource != null) { ReadSourceErrors(); return; }
            object value;
            if (!path.TryGetValue(out value)) return;
            var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
            try
            {
                var context = new System.ComponentModel.DataAnnotations.ValidationContext(owner, null, null) { MemberName = property.Name };
                System.ComponentModel.DataAnnotations.Validator.TryValidateProperty(value, context, results);
            }
            catch (ArgumentException) { }          // a property the validator does not know (an indexer, a value of another type)
            catch (InvalidOperationException) { }
            control.Validation.Set(rulesSlot, results.Where(r => r != System.ComponentModel.DataAnnotations.ValidationResult.Success).Select(r => (object)r.ErrorMessage));
        }

        // the owner of the property, when it tells its errors itself: listened to (a change of the path: the new owner)
        private void FollowErrors()
        {
            if (path == null) return;
            var now = path.Owner as INotifyDataErrorInfo;
            if (ReferenceEquals(now, errorSource)) return;
            if (errorSource != null) errorSource.ErrorsChanged -= errorsRelay.On;
            errorSource = now;
            if (errorSource != null && !removed) errorSource.ErrorsChanged += errorsRelay.On;
            if (control != null) ReadSourceErrors();
        }

        internal void OnSourceErrorsChanged(object sender, DataErrorsChangedEventArgs e)
        {
            if (disposed || control == null) return;
            PropertyInfo property = path == null ? null : path.Property;
            if (property != null && !string.IsNullOrEmpty(e.PropertyName) && e.PropertyName != property.Name) return;
            // from another thread (a check on a server): applied on the thread that shows the figure
            Figure figure = control.Figure;
            if (figure != null && !figure.OnShowingThread)
            {
                SynchronizationContext c = figure.ShowingContext;
                Action apply = () => { if (!disposed) ReadSourceErrors(); };
                if (c != null) c.Post(_ => { if (control.Figure != null && control.Figure.OnShowingThread) apply(); else if (control.Figure != null) control.Figure.PostToShowingThread(apply); }, null);
                else figure.PostToShowingThread(apply);
                return;
            }
            ReadSourceErrors();
        }

        private void ReadSourceErrors()
        {
            if (control == null) return;
            PropertyInfo property = path == null ? null : path.Property;
            INotifyDataErrorInfo source = errorSource;
            if (source == null || property == null) { control.Validation.Set(rulesSlot, null); return; }
            IEnumerable errors = null;
            try { errors = source.GetErrors(property.Name); }
            catch (Exception) { }
            control.Validation.Set(rulesSlot, errors == null ? null : errors.Cast<object>());
        }

        /// <summary>Unties them: the control keeps the value it shows.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (control != null)
            {
                control.Bindings.Remove(this);
                if (control.ValidationOrNull != null) { control.ValidationOrNull.Set(refusedSlot, null); control.ValidationOrNull.Set(rulesSlot, null); }
            }
            if (errorSource != null) { errorSource.ErrorsChanged -= errorsRelay.On; errorSource = null; }
            if (path != null) path.Dispose();
            if (stopTarget != null) stopTarget();
            if (delay != null) delay.Dispose();
            if (target != null)
            {
                target.DataContextChanged -= OnRootChanged;
                target.LostFocus -= OnLostFocus;
                target.AttachedChanged -= OnAttachedChanged;
            }
        }
    }

    /// <summary>
    /// Follows a path of properties from an object ("Address.Street"): reads and writes the last one, and calls back when
    /// any object on the way says that its property changed (<see cref="INotifyPropertyChanged"/>, or an event "NameChanged").
    /// </summary>
    internal sealed class PathObserver : IDisposable
    {
        private readonly string[] names;
        private readonly Action changed;
        private readonly object[] objects;
        private readonly PropertyInfo[] properties;
        private readonly Action[] stops, callbacks;
        private readonly bool weak;
        private bool listening;

        /// <summary>
        /// Follows <paramref name="path"/> from <paramref name="root"/>. <paramref name="weak"/>: what the objects keep to
        /// call back does not keep this observer in memory (someone else does: its control).
        /// </summary>
        public PathObserver(object root, string path, Action changed, bool weak = false, bool listening = true)
        {
            Root = root;
            this.weak = weak;
            this.listening = listening;
            this.changed = changed;
            names = string.IsNullOrEmpty(path) || path == "." ? new string[0] : path.Split('.');
            objects = new object[names.Length + 1];
            properties = new PropertyInfo[names.Length];
            stops = new Action[names.Length];
            callbacks = new Action[names.Length];
            Follow(0, root);
        }

        public object Root { get; private set; }

        /// <summary>Starts or stops hearing of the changes; not listening, the path is followed again at every read and write.</summary>
        public void Listen(bool on)
        {
            if (listening == on) return;
            listening = on;
            Follow(0, Root);
        }

        // from level i on: the objects, their properties, and what tells of a change
        private void Follow(int i, object value)
        {
            for (int k = i; k < names.Length; k++) { if (stops[k] != null) stops[k](); stops[k] = null; properties[k] = null; objects[k + 1] = null; }
            objects[i] = value;
            for (int k = i; k < names.Length; k++)
            {
                object o = objects[k];
                if (o == null) return;
                PropertyInfo p = o.GetType().GetProperty(names[k], BindingFlags.Public | BindingFlags.Instance);
                if (p == null || p.GetIndexParameters().Length > 0) return;
                properties[k] = p;
                int level = k;
                if (listening)
                {
                    callbacks[k] = () => OnChanged(level);
                    stops[k] = weak ? Observers.WatchWeakly(o, names[k], callbacks[k]) : Observers.Watch(o, names[k], callbacks[k]);
                }
                objects[k + 1] = p.CanRead ? p.GetValue(o, null) : null;
            }
        }

        private void OnChanged(int level)
        {
            // an object on the way changed: the rest of the path follows the new one
            if (level < names.Length - 1) Follow(level + 1, properties[level].GetValue(objects[level], null));
            changed();
        }

        /// <summary>The object that owns the last property of the path (the one written), or null.</summary>
        public object Owner
        {
            get
            {
                if (names.Length == 0) return null;
                if (!listening) Follow(0, Root);
                return objects[names.Length - 1];
            }
        }

        /// <summary>The last property of the path, or null.</summary>
        public PropertyInfo Property { get { return names.Length == 0 ? null : properties[names.Length - 1]; } }

        /// <summary>The type of the last property (or of the root, for an empty path); null when the path cannot be followed.</summary>
        public Type ValueType
        {
            get
            {
                if (names.Length == 0) return Root == null ? null : Root.GetType();
                PropertyInfo last = properties[names.Length - 1];
                return last == null ? null : last.PropertyType;
            }
        }

        public bool TryGetValue(out object value)
        {
            value = null;
            if (names.Length == 0) { value = Root; return Root != null; }
            if (!listening) Follow(0, Root);
            PropertyInfo last = properties[names.Length - 1];
            object owner = objects[names.Length - 1];
            if (last == null || owner == null || !last.CanRead) return false;
            value = last.GetValue(owner, null);
            return true;
        }

        public bool TrySetValue(object value)
        {
            if (names.Length == 0) return false;
            if (!listening) Follow(0, Root);
            PropertyInfo last = properties[names.Length - 1];
            object owner = objects[names.Length - 1];
            if (last == null || owner == null || !last.CanWrite || last.GetSetMethod() == null) return false;
            last.SetValue(owner, value, null);
            return true;
        }

        public void Dispose()
        {
            foreach (Action stop in stops) if (stop != null) stop();
        }
    }

    /// <summary>How a binding hears that a property changed.</summary>
    internal static class Observers
    {
        private sealed class Relay
        {
            public Action Callback;
            public void On(object sender, EventArgs e) { Callback(); }
        }

        private static readonly MethodInfo relayMethod = typeof(Relay).GetMethod("On");

        /// <summary>
        /// Calls <paramref name="callback"/> when <paramref name="name"/> of <paramref name="owner"/> changes: through
        /// <see cref="INotifyPropertyChanged"/>, and an event named "<paramref name="name"/>Changed" (SelectionChanged for
        /// a selection); returns how to stop.
        /// </summary>
        public static Action Watch(object owner, string name, Action callback)
        {
            var stops = new List<Action>();
            var notifier = owner as INotifyPropertyChanged;
            if (notifier != null)
            {
                PropertyChangedEventHandler handler = (s, e) => { if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == name) callback(); };
                notifier.PropertyChanged += handler;
                stops.Add(() => notifier.PropertyChanged -= handler);
            }
            EventInfo ev = ChangeEvent(owner.GetType(), name);
            if (ev != null)
            {
                Delegate d = Delegate.CreateDelegate(ev.EventHandlerType, new Relay { Callback = callback }, relayMethod, false);
                if (d != null)
                {
                    ev.AddEventHandler(owner, d);
                    stops.Add(() => ev.RemoveEventHandler(owner, d));
                }
            }
            return () => { foreach (Action stop in stops) stop(); };
        }

        /// <summary>
        /// As <see cref="Watch"/>, without keeping <paramref name="callback"/> in memory: when nothing else does, it stops by
        /// itself at the next change. An object that lives as long as the program does not hold every window it was shown in.
        /// </summary>
        public static Action WatchWeakly(object owner, string name, Action callback)
        {
            var weak = new WeakReference<Action>(callback);
            Action stop = null;
            stop = Watch(owner, name, () =>
            {
                Action alive;
                if (weak.TryGetTarget(out alive)) alive();
                else stop();
            });
            return stop;
        }

        /// <summary>The event that says the user (or code) changed <paramref name="name"/>: "NameChanged", else SelectionChanged for "Selected…".</summary>
        public static EventInfo ChangeEvent(Type type, string name)
        {
            EventInfo ev = type.GetEvent(name + "Changed", BindingFlags.Public | BindingFlags.Instance);
            if (ev == null && name.StartsWith("Selected", StringComparison.Ordinal)) ev = type.GetEvent("SelectionChanged", BindingFlags.Public | BindingFlags.Instance);
            return ev;
        }
    }

    /// <summary>
    /// Ties controls to the properties of an object: <c>slider.Bind(model, m => m.Amplitude)</c>. The property is named in
    /// code, so the compiler checks it. The control shows the property at once, writes what the user chooses to it, and
    /// follows it when the object implements <see cref="INotifyPropertyChanged"/> (raised on the thread that shows the
    /// figure); without it, call <see cref="BindingExpression.Refresh"/>. A property that cannot be written is only shown. Numbers of any type
    /// work with the controls that hold a number.
    /// </summary>
    public static class BindingExtensions
    {
        /// <summary>Ties the slider's <see cref="Slider.Value"/> to a number.</summary>
        public static BindingExpression Bind<T>(this Slider slider, T source, Expression<Func<T, double>> property)
        {
            return Number(slider, source, property, v => slider.Value = v, () => slider.Value, h => slider.ValueChanged += h, h => slider.ValueChanged -= h);
        }

        /// <summary>Ties the knob's <see cref="Knob.Value"/> to a number.</summary>
        public static BindingExpression Bind<T>(this Knob knob, T source, Expression<Func<T, double>> property)
        {
            return Number(knob, source, property, v => knob.Value = v, () => knob.Value, h => knob.ValueChanged += h, h => knob.ValueChanged -= h);
        }

        /// <summary>Ties the box's <see cref="NumericUpDown.Value"/> to a number.</summary>
        public static BindingExpression Bind<T>(this NumericUpDown box, T source, Expression<Func<T, double>> property)
        {
            return Number(box, source, property, v => box.Value = v, () => box.Value, h => box.ValueChanged += h, h => box.ValueChanged -= h);
        }

        /// <summary>Shows a number in the bar's <see cref="ProgressBar.Value"/>.</summary>
        public static BindingExpression Bind<T>(this ProgressBar bar, T source, Expression<Func<T, double>> property)
        {
            return Number(bar, source, property, v => bar.Value = v, null, null, null);
        }

        /// <summary>Shows a number in the gauge's <see cref="Gauge.Value"/>.</summary>
        public static BindingExpression Bind<T>(this Gauge gauge, T source, Expression<Func<T, double>> property)
        {
            return Number(gauge, source, property, v => gauge.Value = v, null, null, null);
        }

        /// <summary>Ties the switch's <see cref="ToggleSwitch.IsChecked"/> to a true or false property.</summary>
        public static BindingExpression Bind<T>(this ToggleSwitch toggle, T source, Expression<Func<T, bool>> property)
        {
            return Make(toggle, source, property, v => toggle.IsChecked = v, () => toggle.IsChecked == true, h => toggle.IsCheckedChanged += h, h => toggle.IsCheckedChanged -= h);
        }

        /// <summary>Ties the button's <see cref="RadioButton.IsChecked"/> to a true or false property.</summary>
        public static BindingExpression Bind<T>(this RadioButton button, T source, Expression<Func<T, bool>> property)
        {
            return Make(button, source, property, v => button.IsChecked = v, () => button.IsChecked == true, h => button.IsCheckedChanged += h, h => button.IsCheckedChanged -= h);
        }

        /// <summary>Ties the field's <see cref="TextBox.Text"/> to a text, as it is typed.</summary>
        public static BindingExpression Bind<T>(this TextBox field, T source, Expression<Func<T, string>> property)
        {
            return Make(field, source, property, v => field.Text = v ?? "", () => field.Text, h => field.TextChanged += h, h => field.TextChanged -= h);
        }

        /// <summary>Ties the area's <see cref="TextArea.Text"/> to a text, as it is typed.</summary>
        public static BindingExpression Bind<T>(this TextArea area, T source, Expression<Func<T, string>> property)
        {
            return Make(area, source, property, v => area.Text = v ?? "", () => area.Text, h => area.TextChanged += h, h => area.TextChanged -= h);
        }

        /// <summary>Shows a text in the label's <see cref="TextBlock.Text"/>.</summary>
        public static BindingExpression Bind<T>(this TextBlock label, T source, Expression<Func<T, string>> property)
        {
            return Make(label, source, property, v => label.Text = v ?? "", null, null, null);
        }

        /// <summary>Ties the picker's <see cref="ColorPicker.Color"/> to a color.</summary>
        public static BindingExpression Bind<T>(this ColorPicker picker, T source, Expression<Func<T, Color>> property)
        {
            return Make(picker, source, property, v => picker.Color = v, () => picker.Color, h => picker.ColorChanged += h, h => picker.ColorChanged -= h);
        }

        /// <summary>Ties the picker's <see cref="CalendarDatePicker.SelectedDate"/> to a date.</summary>
        public static BindingExpression Bind<T>(this CalendarDatePicker picker, T source, Expression<Func<T, DateTime>> property)
        {
            return Make(picker, source, property, v => picker.SelectedDate = v, () => picker.SelectedDate ?? default(DateTime), h => picker.SelectedDateChanged += h, h => picker.SelectedDateChanged -= h);
        }

        /// <summary>Ties the picker's <see cref="CalendarDatePicker.SelectedDate"/> to a date that may be null.</summary>
        public static BindingExpression Bind<T>(this CalendarDatePicker picker, T source, Expression<Func<T, DateTime?>> property)
        {
            return Make(picker, source, property, v => picker.SelectedDate = v, () => picker.SelectedDate, h => picker.SelectedDateChanged += h, h => picker.SelectedDateChanged -= h);
        }

        /// <summary>Ties the box's <see cref="ComboBox.SelectedIndex"/> to a whole number.</summary>
        public static BindingExpression Bind<T>(this ComboBox box, T source, Expression<Func<T, int>> property)
        {
            return Make(box, source, property, v => box.SelectedIndex = v, () => box.SelectedIndex, h => box.SelectionChanged += h, h => box.SelectionChanged -= h);
        }

        /// <summary>Ties the box's <see cref="ComboBox.SelectedItem"/> to a text.</summary>
        public static BindingExpression Bind<T>(this ComboBox box, T source, Expression<Func<T, string>> property)
        {
            return Make(box, source, property, v => box.SelectedItem = v, () => box.SelectedItem, h => box.SelectionChanged += h, h => box.SelectionChanged -= h);
        }

        /// <summary>
        /// Ties the box to an enum property: its options are the enum's values, in order. A box with no options gets their
        /// names; give it your own to show other texts.
        /// </summary>
        public static BindingExpression Bind<T>(this ComboBox box, T source, Expression<Func<T, Enum>> property)
        {
            return Choice(box, source, property, box.Items, i => box.SelectedIndex = i, () => box.SelectedIndex, h => box.SelectionChanged += h, h => box.SelectionChanged -= h);
        }

        /// <summary>Ties the control's <see cref="SegmentedControl.SelectedIndex"/> to a whole number.</summary>
        public static BindingExpression Bind<T>(this SegmentedControl segments, T source, Expression<Func<T, int>> property)
        {
            return Make(segments, source, property, v => segments.SelectedIndex = v, () => segments.SelectedIndex, h => segments.SelectionChanged += h, h => segments.SelectionChanged -= h);
        }

        /// <summary>Ties the control to an enum property: a segment per value, in order (their names, when it has none).</summary>
        public static BindingExpression Bind<T>(this SegmentedControl segments, T source, Expression<Func<T, Enum>> property)
        {
            return Choice(segments, source, property, segments.Items, i => segments.SelectedIndex = i, () => segments.SelectedIndex, h => segments.SelectionChanged += h, h => segments.SelectionChanged -= h);
        }

        /// <summary>Ties the group's <see cref="RadioGroup.SelectedIndex"/> to a whole number.</summary>
        public static BindingExpression Bind<T>(this RadioGroup group, T source, Expression<Func<T, int>> property)
        {
            return Make(group, source, property, v => group.SelectedIndex = v, () => group.SelectedIndex, h => group.SelectionChanged += h, h => group.SelectionChanged -= h);
        }

        /// <summary>Ties the group to an enum property: an option per value, in order (their names, when it has none).</summary>
        public static BindingExpression Bind<T>(this RadioGroup group, T source, Expression<Func<T, Enum>> property)
        {
            return Choice(group, source, property, group.Items, i => group.SelectedIndex = i, () => group.SelectedIndex, h => group.SelectionChanged += h, h => group.SelectionChanged -= h);
        }

        /// <summary>Enables <paramref name="control"/> while the property is true.</summary>
        public static BindingExpression BindEnabled<T>(this Control control, T source, Expression<Func<T, bool>> property)
        {
            return Make(control, source, property, v => control.IsEnabled = v, null, null, null);
        }

        /// <summary>Shows <paramref name="element"/> while the property is true.</summary>
        public static BindingExpression BindVisible<T>(this FigureElement element, T source, Expression<Func<T, bool>> property)
        {
            PropertyInfo p = PropertyOf(property);
            // what is around it may move: the whole figure is drawn again
            return Legacy(element, source, p, v => element.IsVisible = (bool)v, v => v, null, null, null,
                () => { if (element.Figure != null) element.Figure.Invalidate(); });
        }

        /// <summary>Lets <paramref name="command"/> run (<see cref="FigureCommand.CanExecute"/>) while the property is true.</summary>
        public static BindingExpression BindCanExecute<T>(this FigureCommand command, T source, Expression<Func<T, bool>> property)
        {
            return Legacy(null, source, PropertyOf(property), v => command.CanExecute = (bool)v, v => v, null, null, null, () => { });
        }

        /// <summary>Ties the on/off state of <paramref name="command"/> (<see cref="FigureCommand.IsChecked"/>) to a true or false property.</summary>
        public static BindingExpression BindIsChecked<T>(this FigureCommand command, T source, Expression<Func<T, bool>> property)
        {
            return Legacy(null, source, PropertyOf(property), v => command.IsChecked = (bool)v, v => v,
                () => command.IsChecked == true, v => v, Listener(h => command.Changed += h, h => command.Changed -= h), () => { });
        }

        private static BindingExpression Make<T, V>(FigureElement element, T source, Expression<Func<T, V>> property, Action<V> show,
            Func<V> read, Action<EventHandler> add, Action<EventHandler> remove)
        {
            return Legacy(element, source, PropertyOf(property), v => show((V)v), v => v, read == null ? (Func<object>)null : () => read(), v => v,
                read == null ? null : Listener(add, remove), element.Invalidate);
        }

        private static BindingExpression Number<T>(FigureElement element, T source, Expression<Func<T, double>> property, Action<double> show,
            Func<double> read, Action<EventHandler> add, Action<EventHandler> remove)
        {
            PropertyInfo p = PropertyOf(property);
            return Legacy(element, source, p, v => show((double)v), v => Convert.ToDouble(v), read == null ? (Func<object>)null : () => read(),
                v => Convert.ChangeType(v, p.PropertyType), read == null ? null : Listener(add, remove), element.Invalidate);
        }

        private static BindingExpression Choice<T>(FigureElement element, T source, Expression<Func<T, Enum>> property, List<string> options,
            Action<int> show, Func<int> read, Action<EventHandler> add, Action<EventHandler> remove)
        {
            PropertyInfo p = PropertyOf(property);
            Array values = Enum.GetValues(p.PropertyType);
            if (options.Count == 0) options.AddRange(Enum.GetNames(p.PropertyType));
            return Legacy(element, source, p, v => show((int)v), v => Array.IndexOf(values, v), () => read(),
                v => values.GetValue(Math.Max(0, Math.Min(values.Length - 1, (int)v))), Listener(add, remove), element.Invalidate);
        }

        // a control tied to a property named in code: the source is the object given, not the data context
        private static BindingExpression Legacy(FigureElement element, object source, PropertyInfo property, Action<object> show, Func<object, object> toControl,
            Func<object> read, Func<object, object> toProperty, Func<Action, Action> listen, Action changed)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var binding = new Binding(property.Name) { Source = source };
            return new BindingExpression(element, binding, typeof(object), read, v => { show(v); changed(); }, listen, toControl, toProperty);
        }

        /// <summary>
        /// Ties a property of the element, named in code, to a binding, as Avalonia's <c>Bind</c>:
        /// <c>label.Bind(l =&gt; l.Text, new Binding("Name"))</c> shows the data context's Name in the label. Without a
        /// <see cref="Binding.Mode"/>, a property the user changes (one with an event "…Changed": a slider's Value, a box's
        /// Text, a selection) goes both ways, any other only to the element.
        /// </summary>
        public static BindingExpression Bind<TElement, TValue>(this TElement element, Expression<Func<TElement, TValue>> property, Binding binding)
            where TElement : FigureElement
        {
            if (element == null) throw new ArgumentNullException(nameof(element));
            return Bind(element, PropertyOf(property), binding);
        }

        /// <summary>Ties the element's property called <paramref name="property"/> to a binding (as the one named in code).</summary>
        public static BindingExpression Bind(this FigureElement element, string property, Binding binding)
        {
            if (element == null) throw new ArgumentNullException(nameof(element));
            PropertyInfo p = element.GetType().GetProperty(property ?? "", BindingFlags.Public | BindingFlags.Instance);
            if (p == null) throw new ArgumentException(element.GetType().Name + " has no property " + property, nameof(property));
            return Bind(element, p, binding);
        }

        private static BindingExpression Bind(FigureElement element, PropertyInfo p, Binding binding)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            bool writable = p.CanWrite && p.GetSetMethod() != null;
            if (!writable && binding.Mode != BindingMode.OneWayToSource)
                throw new ArgumentException(p.Name + " cannot be written: only OneWayToSource reads it", nameof(binding));
            bool userChanges = Observers.ChangeEvent(element.GetType(), p.Name) != null;
            bool toSource = binding.Mode == BindingMode.TwoWay || binding.Mode == BindingMode.OneWayToSource
                            || (binding.Mode == BindingMode.Default && userChanges);
            Func<Action, Action> listen = null;
            if (toSource && p.CanRead) listen = changed => Observers.Watch(element, p.Name, changed);
            Func<object> read = p.CanRead ? () => p.GetValue(element, null) : (Func<object>)null;
            Action<object> write = v =>
            {
                if (!writable) return;
                p.SetValue(element, v, null);
                element.Invalidate();
            };
            return new BindingExpression(element, binding, p.PropertyType, read, write, listen);
        }

        private static Func<Action, Action> Listener(Action<EventHandler> add, Action<EventHandler> remove)
        {
            return changed =>
            {
                EventHandler handler = (sender, e) => changed();
                add(handler);
                return () => remove(handler);
            };
        }

        // the property a lambda names: m => m.Name, also through a conversion (an int as a double)
        private static PropertyInfo PropertyOf<T, V>(Expression<Func<T, V>> lambda)
        {
            if (lambda == null) throw new ArgumentNullException(nameof(lambda));
            Expression body = lambda.Body;
            while (body.NodeType == ExpressionType.Convert || body.NodeType == ExpressionType.ConvertChecked) body = ((UnaryExpression)body).Operand;
            var member = body as MemberExpression;
            var property = member == null ? null : member.Member as PropertyInfo;
            Expression owner = member == null ? null : member.Expression;
            while (owner != null && owner.NodeType == ExpressionType.Convert) owner = ((UnaryExpression)owner).Operand;
            if (property == null || !(owner is ParameterExpression))
                throw new ArgumentException("Name a property of the object itself, as in m => m.Amplitude: " + lambda, nameof(lambda));
            return property;
        }
    }
}
