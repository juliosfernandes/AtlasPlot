using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq.Expressions;
using System.Reflection;
using AtlasPlot.Interactivity;
using Color = ScottPlot.Color;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A control tied to a property of an object of yours, made by <see cref="BindingExtensions"/>. The control shows the
    /// property and, when it can be written, changes it; when the object says that the property changed
    /// (<see cref="INotifyPropertyChanged"/>), the control follows. It lasts until <see cref="Dispose"/>, or as long as both
    /// objects do.
    /// </summary>
    public sealed class Binding : IDisposable
    {
        private readonly object source;
        private readonly PropertyInfo property;
        private readonly Func<object, object> toControl, toProperty;
        private readonly Action<object> show;
        private readonly Action changed;
        private readonly Action stop;
        private bool busy;

        /// <param name="source">The object that has the property.</param>
        /// <param name="property">The property.</param>
        /// <param name="show">Gives the control a value of the property (already converted).</param>
        /// <param name="toControl">The property's value, as the control takes it.</param>
        /// <param name="read">The control's value (null: the binding only shows).</param>
        /// <param name="toProperty">The control's value, as the property takes it.</param>
        /// <param name="listen">Calls its argument when the user changes the control; returns how to stop.</param>
        /// <param name="changed">Called after the control was given a value, to draw it again.</param>
        internal Binding(object source, PropertyInfo property, Action<object> show, Func<object, object> toControl,
            Func<object> read, Func<object, object> toProperty, Func<Action, Action> listen, Action changed)
        {
            this.source = source;
            this.property = property;
            this.show = show;
            this.toControl = toControl;
            this.toProperty = toProperty;
            this.changed = changed;
            Refresh();
            var notifier = source as INotifyPropertyChanged;
            if (notifier != null) notifier.PropertyChanged += OnPropertyChanged;
            if (read != null && property.CanWrite && property.GetSetMethod() != null)
                stop = listen(() =>
                {
                    if (busy) return;
                    busy = true;   // what the property says back is not news
                    try { property.SetValue(source, this.toProperty(read()), null); }
                    finally { busy = false; }
                    // the object may have kept another value (a limit of its own): the control shows that one
                    if (!Equals(this.toControl(property.GetValue(source, null)), read())) Refresh();
                });
        }

        /// <summary>Shows the property's value now: for an object that does not say when it changes.</summary>
        public void Refresh()
        {
            busy = true;
            try { show(toControl(property.GetValue(source, null))); }
            finally { busy = false; }
            changed();
        }

        private void OnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            // no name: any property may have changed
            if (!busy && (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == property.Name)) Refresh();
        }

        /// <summary>Unties them: the control keeps the value it shows.</summary>
        public void Dispose()
        {
            var notifier = source as INotifyPropertyChanged;
            if (notifier != null) notifier.PropertyChanged -= OnPropertyChanged;
            if (stop != null) stop();
        }
    }

    /// <summary>
    /// Ties controls to the properties of an object: <c>slider.Bind(model, m => m.Amplitude)</c>. The property is named in
    /// code, so the compiler checks it. The control shows the property at once, writes what the user chooses to it, and
    /// follows it when the object implements <see cref="INotifyPropertyChanged"/> (raised on the thread that shows the
    /// figure); without it, call <see cref="Binding.Refresh"/>. A property that cannot be written is only shown. Numbers of any type
    /// work with the controls that hold a number.
    /// </summary>
    public static class BindingExtensions
    {
        /// <summary>Ties the slider's <see cref="Slider.Value"/> to a number.</summary>
        public static Binding Bind<T>(this Slider slider, T source, Expression<Func<T, double>> property)
        {
            return Number(slider, source, property, v => slider.Value = v, () => slider.Value, h => slider.ValueChanged += h, h => slider.ValueChanged -= h);
        }

        /// <summary>Ties the knob's <see cref="Knob.Value"/> to a number.</summary>
        public static Binding Bind<T>(this Knob knob, T source, Expression<Func<T, double>> property)
        {
            return Number(knob, source, property, v => knob.Value = v, () => knob.Value, h => knob.ValueChanged += h, h => knob.ValueChanged -= h);
        }

        /// <summary>Ties the box's <see cref="NumericUpDown.Value"/> to a number.</summary>
        public static Binding Bind<T>(this NumericUpDown box, T source, Expression<Func<T, double>> property)
        {
            return Number(box, source, property, v => box.Value = v, () => box.Value, h => box.ValueChanged += h, h => box.ValueChanged -= h);
        }

        /// <summary>Shows a number in the bar's <see cref="ProgressBar.Value"/>.</summary>
        public static Binding Bind<T>(this ProgressBar bar, T source, Expression<Func<T, double>> property)
        {
            return Number(bar, source, property, v => bar.Value = v, null, null, null);
        }

        /// <summary>Shows a number in the gauge's <see cref="Gauge.Value"/>.</summary>
        public static Binding Bind<T>(this Gauge gauge, T source, Expression<Func<T, double>> property)
        {
            return Number(gauge, source, property, v => gauge.Value = v, null, null, null);
        }

        /// <summary>Ties the switch's <see cref="ToggleSwitch.IsChecked"/> to a true or false property.</summary>
        public static Binding Bind<T>(this ToggleSwitch toggle, T source, Expression<Func<T, bool>> property)
        {
            return Make(toggle, source, property, v => toggle.IsChecked = v, () => toggle.IsChecked == true, h => toggle.IsCheckedChanged += h, h => toggle.IsCheckedChanged -= h);
        }

        /// <summary>Ties the button's <see cref="RadioButton.IsChecked"/> to a true or false property.</summary>
        public static Binding Bind<T>(this RadioButton button, T source, Expression<Func<T, bool>> property)
        {
            return Make(button, source, property, v => button.IsChecked = v, () => button.IsChecked == true, h => button.IsCheckedChanged += h, h => button.IsCheckedChanged -= h);
        }

        /// <summary>Ties the field's <see cref="TextBox.Text"/> to a text, as it is typed.</summary>
        public static Binding Bind<T>(this TextBox field, T source, Expression<Func<T, string>> property)
        {
            return Make(field, source, property, v => field.Text = v ?? "", () => field.Text, h => field.TextChanged += h, h => field.TextChanged -= h);
        }

        /// <summary>Ties the area's <see cref="TextArea.Text"/> to a text, as it is typed.</summary>
        public static Binding Bind<T>(this TextArea area, T source, Expression<Func<T, string>> property)
        {
            return Make(area, source, property, v => area.Text = v ?? "", () => area.Text, h => area.TextChanged += h, h => area.TextChanged -= h);
        }

        /// <summary>Shows a text in the label's <see cref="TextBlock.Text"/>.</summary>
        public static Binding Bind<T>(this TextBlock label, T source, Expression<Func<T, string>> property)
        {
            return Make(label, source, property, v => label.Text = v ?? "", null, null, null);
        }

        /// <summary>Ties the picker's <see cref="ColorPicker.Color"/> to a color.</summary>
        public static Binding Bind<T>(this ColorPicker picker, T source, Expression<Func<T, Color>> property)
        {
            return Make(picker, source, property, v => picker.Color = v, () => picker.Color, h => picker.ColorChanged += h, h => picker.ColorChanged -= h);
        }

        /// <summary>Ties the picker's <see cref="CalendarDatePicker.SelectedDate"/> to a date.</summary>
        public static Binding Bind<T>(this CalendarDatePicker picker, T source, Expression<Func<T, DateTime>> property)
        {
            return Make(picker, source, property, v => picker.SelectedDate = v, () => picker.SelectedDate ?? default(DateTime), h => picker.SelectedDateChanged += h, h => picker.SelectedDateChanged -= h);
        }

        /// <summary>Ties the picker's <see cref="CalendarDatePicker.SelectedDate"/> to a date that may be null.</summary>
        public static Binding Bind<T>(this CalendarDatePicker picker, T source, Expression<Func<T, DateTime?>> property)
        {
            return Make(picker, source, property, v => picker.SelectedDate = v, () => picker.SelectedDate, h => picker.SelectedDateChanged += h, h => picker.SelectedDateChanged -= h);
        }

        /// <summary>Ties the box's <see cref="ComboBox.SelectedIndex"/> to a whole number.</summary>
        public static Binding Bind<T>(this ComboBox box, T source, Expression<Func<T, int>> property)
        {
            return Make(box, source, property, v => box.SelectedIndex = v, () => box.SelectedIndex, h => box.SelectionChanged += h, h => box.SelectionChanged -= h);
        }

        /// <summary>Ties the box's <see cref="ComboBox.SelectedItem"/> to a text.</summary>
        public static Binding Bind<T>(this ComboBox box, T source, Expression<Func<T, string>> property)
        {
            return Make(box, source, property, v => box.SelectedItem = v, () => box.SelectedItem, h => box.SelectionChanged += h, h => box.SelectionChanged -= h);
        }

        /// <summary>
        /// Ties the box to an enum property: its options are the enum's values, in order. A box with no options gets their
        /// names; give it your own to show other texts.
        /// </summary>
        public static Binding Bind<T>(this ComboBox box, T source, Expression<Func<T, Enum>> property)
        {
            return Choice(box, source, property, box.Items, i => box.SelectedIndex = i, () => box.SelectedIndex, h => box.SelectionChanged += h, h => box.SelectionChanged -= h);
        }

        /// <summary>Ties the control's <see cref="SegmentedControl.SelectedIndex"/> to a whole number.</summary>
        public static Binding Bind<T>(this SegmentedControl segments, T source, Expression<Func<T, int>> property)
        {
            return Make(segments, source, property, v => segments.SelectedIndex = v, () => segments.SelectedIndex, h => segments.SelectionChanged += h, h => segments.SelectionChanged -= h);
        }

        /// <summary>Ties the control to an enum property: a segment per value, in order (their names, when it has none).</summary>
        public static Binding Bind<T>(this SegmentedControl segments, T source, Expression<Func<T, Enum>> property)
        {
            return Choice(segments, source, property, segments.Items, i => segments.SelectedIndex = i, () => segments.SelectedIndex, h => segments.SelectionChanged += h, h => segments.SelectionChanged -= h);
        }

        /// <summary>Ties the group's <see cref="RadioGroup.SelectedIndex"/> to a whole number.</summary>
        public static Binding Bind<T>(this RadioGroup group, T source, Expression<Func<T, int>> property)
        {
            return Make(group, source, property, v => group.SelectedIndex = v, () => group.SelectedIndex, h => group.SelectionChanged += h, h => group.SelectionChanged -= h);
        }

        /// <summary>Ties the group to an enum property: an option per value, in order (their names, when it has none).</summary>
        public static Binding Bind<T>(this RadioGroup group, T source, Expression<Func<T, Enum>> property)
        {
            return Choice(group, source, property, group.Items, i => group.SelectedIndex = i, () => group.SelectedIndex, h => group.SelectionChanged += h, h => group.SelectionChanged -= h);
        }

        /// <summary>Enables <paramref name="control"/> while the property is true.</summary>
        public static Binding BindEnabled<T>(this Control control, T source, Expression<Func<T, bool>> property)
        {
            return Make(control, source, property, v => control.IsEnabled = v, null, null, null);
        }

        /// <summary>Shows <paramref name="element"/> while the property is true.</summary>
        public static Binding BindVisible<T>(this FigureElement element, T source, Expression<Func<T, bool>> property)
        {
            PropertyInfo p = PropertyOf(property);
            // what is around it may move: the whole figure is drawn again
            return new Binding(source, p, v => element.IsVisible = (bool)v, v => v, null, null, null,
                () => { if (element.Figure != null) element.Figure.Invalidate(); });
        }

        /// <summary>Lets <paramref name="command"/> run (<see cref="FigureCommand.CanExecute"/>) while the property is true.</summary>
        public static Binding BindCanExecute<T>(this FigureCommand command, T source, Expression<Func<T, bool>> property)
        {
            return new Binding(source, PropertyOf(property), v => command.CanExecute = (bool)v, v => v, null, null, null, () => { });
        }

        /// <summary>Ties the on/off state of <paramref name="command"/> (<see cref="FigureCommand.IsChecked"/>) to a true or false property.</summary>
        public static Binding BindIsChecked<T>(this FigureCommand command, T source, Expression<Func<T, bool>> property)
        {
            return new Binding(source, PropertyOf(property), v => command.IsChecked = (bool)v, v => v,
                () => command.IsChecked == true, v => v, Listener(h => command.Changed += h, h => command.Changed -= h), () => { });
        }

        private static Binding Make<T, V>(FigureElement element, T source, Expression<Func<T, V>> property, Action<V> show,
            Func<V> read, Action<EventHandler> add, Action<EventHandler> remove)
        {
            return new Binding(source, PropertyOf(property), v => show((V)v), v => v, read == null ? (Func<object>)null : () => read(), v => v,
                read == null ? null : Listener(add, remove), element.Invalidate);
        }

        private static Binding Number<T>(FigureElement element, T source, Expression<Func<T, double>> property, Action<double> show,
            Func<double> read, Action<EventHandler> add, Action<EventHandler> remove)
        {
            PropertyInfo p = PropertyOf(property);
            return new Binding(source, p, v => show((double)v), v => Convert.ToDouble(v), read == null ? (Func<object>)null : () => read(),
                v => Convert.ChangeType(v, p.PropertyType), read == null ? null : Listener(add, remove), element.Invalidate);
        }

        private static Binding Choice<T>(FigureElement element, T source, Expression<Func<T, Enum>> property, List<string> options,
            Action<int> show, Func<int> read, Action<EventHandler> add, Action<EventHandler> remove)
        {
            PropertyInfo p = PropertyOf(property);
            Array values = Enum.GetValues(p.PropertyType);
            if (options.Count == 0) options.AddRange(Enum.GetNames(p.PropertyType));
            return new Binding(source, p, v => show((int)v), v => Array.IndexOf(values, v), () => read(),
                v => values.GetValue(Math.Max(0, Math.Min(values.Length - 1, (int)v))), Listener(add, remove), element.Invalidate);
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
