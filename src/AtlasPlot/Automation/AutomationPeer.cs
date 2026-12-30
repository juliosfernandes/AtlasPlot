using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AtlasPlot.Animations;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Automation
{
    /// <summary>What an element is, for a screen reader.</summary>
    public enum AutomationControlType
    {
        /// <summary>Nothing of interest (a panel that only places others): left out, but not what is in it.</summary>
        None,
        /// <summary>A button.</summary>
        Button,
        /// <summary>A date.</summary>
        Calendar,
        /// <summary>On or off.</summary>
        CheckBox,
        /// <summary>One of a list that opens.</summary>
        ComboBox,
        /// <summary>A kind without a name here.</summary>
        Custom,
        /// <summary>Text that can be typed.</summary>
        Edit,
        /// <summary>Several elements with a title.</summary>
        Group,
        /// <summary>A picture: a chart.</summary>
        Image,
        /// <summary>A list.</summary>
        List,
        /// <summary>A menu.</summary>
        Menu,
        /// <summary>An entry of a menu.</summary>
        MenuItem,
        /// <summary>How far something is.</summary>
        ProgressBar,
        /// <summary>One of several options.</summary>
        RadioButton,
        /// <summary>A number chosen along a line.</summary>
        Slider,
        /// <summary>A number with buttons up and down.</summary>
        Spinner,
        /// <summary>A status bar.</summary>
        StatusBar,
        /// <summary>One of the tabs of a ribbon or a tab control.</summary>
        TabItem,
        /// <summary>Text.</summary>
        Text,
        /// <summary>The title bar of the window.</summary>
        TitleBar,
        /// <summary>A bar of buttons.</summary>
        ToolBar,
        /// <summary>A message that comes and goes.</summary>
        ToolTip,
        /// <summary>A tree.</summary>
        Tree,
        /// <summary>A dialog.</summary>
        Window,
        /// <summary>A link: opens an address.</summary>
        Hyperlink,
    }

    /// <summary>
    /// What a screen reader is told of an element, set from outside it, as Avalonia's class of the same name:
    /// <c>AutomationProperties.SetName(button, "Zoom in")</c> for a button that shows only an icon.
    /// </summary>
    public static class AutomationProperties
    {
        /// <summary>Names <paramref name="element"/> for a screen reader (null: by its own text or label).</summary>
        public static void SetName(FigureElement element, string name) { Checked(element).AutomationName = name; }

        /// <summary>The name set with <see cref="SetName"/>, or null.</summary>
        public static string GetName(FigureElement element) { return Checked(element).AutomationName; }

        /// <summary>Describes <paramref name="element"/> in a sentence (null: by its tip, or for axes by their limits and data).</summary>
        public static void SetHelpText(FigureElement element, string text) { Checked(element).AutomationHelpText = text; }

        /// <summary>The text set with <see cref="SetHelpText"/>, or null.</summary>
        public static string GetHelpText(FigureElement element) { return Checked(element).AutomationHelpText; }

        private static FigureElement Checked(FigureElement element)
        {
            if (element == null) throw new ArgumentNullException(nameof(element));
            return element;
        }
    }

    /// <summary>
    /// What a screen reader (Narrator, NVDA, the browser's) knows of an element of a figure and does with it: its kind,
    /// name, value and place, and its action. The controls that show a figure hand it to the system. The library's
    /// elements describe themselves; one of your own does by returning a class derived from this in
    /// <see cref="FigureElement.OnCreateAutomationPeer"/>, or is a <see cref="AutomationControlType.Custom"/> with the name set
    /// with <see cref="AutomationProperties.SetName"/>, and left out without one.
    /// </summary>
    public class AutomationPeer
    {
        /// <summary>Describes <paramref name="owner"/>.</summary>
        public AutomationPeer(FigureElement owner)
        {
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            Owner = owner;
        }

        /// <summary>The element described.</summary>
        public FigureElement Owner { get; private set; }

        /// <summary>What it is.</summary>
        public virtual AutomationControlType GetAutomationControlType()
        {
            FigureElement e = Owner;
            if (e is CheckBox || e is ToggleSwitch) return AutomationControlType.CheckBox;
            if (e is ComboBox) return AutomationControlType.ComboBox;
            if (e is HyperlinkButton) return AutomationControlType.Hyperlink;
            if (e is CalendarDatePicker || e is Controls.Calendar) return AutomationControlType.Calendar;
            if (e is Button || e is ColorPicker || e is Expander || e is HoverPanel) return AutomationControlType.Button;
            if (e is RadioButton) return AutomationControlType.RadioButton;
            if (e is Slider || e is Knob || e is RangeSlider || e is ColorRangeBar) return AutomationControlType.Slider;
            if (e is NumericUpDown) return AutomationControlType.Spinner;
            if (e is TextBox || e is TextArea) return AutomationControlType.Edit;
            if (e is TextBlock) return AutomationControlType.Text;
            if (e is ProgressBar || e is Gauge) return AutomationControlType.ProgressBar;
            if (e is TreeView) return AutomationControlType.Tree;
            if (e is ItemsControl) return AutomationControlType.List;
            if (e is Dialog) return AutomationControlType.Window;
            if (e is GroupBox || e is RadioGroup || e is SegmentedControl || e is ChipGroup || e is TabControl) return AutomationControlType.Group;
            if (e is Menu || e is ContextMenu) return AutomationControlType.Menu;
            if (e is Ribbon || e is AxesToolbar || e is PlayerOverlay || e is Controls.ShapeToolbar) return AutomationControlType.ToolBar;
            if (e is StatusBar) return AutomationControlType.StatusBar;
            if (e is TitleBar) return AutomationControlType.TitleBar;
            if (e is Toasts) return AutomationControlType.ToolTip;
            if (e is Axes || e is Controls.Image) return AutomationControlType.Image;
            return string.IsNullOrEmpty(Owner.AutomationName) ? AutomationControlType.None : AutomationControlType.Custom;
        }

        /// <summary>What it is called: the name set with <see cref="AutomationProperties.SetName"/>, or its own text or label; never null.</summary>
        public string GetName()
        {
            if (PartName != null) return PartName;
            string name = Owner.AutomationName;
            if (string.IsNullOrEmpty(name)) name = GetNameCore();
            var control = Owner as Control;
            if (string.IsNullOrEmpty(name) && control != null) name = control.ToolTip;
            return name ?? "";
        }

        /// <summary>The name of a part of the element, which does not take the element's.</summary>
        internal virtual string PartName { get { return null; } }

        /// <summary>Its own text or label, or null.</summary>
        protected virtual string GetNameCore()
        {
            FigureElement e = Owner;
            var date = e as CalendarDatePicker;
            if (date != null) return date.ToolTip ?? date.PlaceholderText;
            var combo = e as ComboBox;
            if (combo != null) return combo.ToolTip ?? combo.PlaceholderText;
            var button = e as Button;
            if (button != null) return button.ShownContent;
            var toggle = e as ToggleSwitch;
            if (toggle != null) return toggle.Content;
            var radio = e as RadioButton;
            if (radio != null) return radio.Content;
            var slider = e as Slider;
            if (slider != null) return slider.Label;
            var knob = e as Knob;
            if (knob != null) return knob.Label;
            var range = e as RangeSlider;
            if (range != null) return range.Label;
            var number = e as NumericUpDown;
            if (number != null) return number.Label;
            var box = e as TextBox;
            if (box != null) return string.IsNullOrEmpty(box.Label) ? box.PlaceholderText : box.Label;
            var area = e as TextArea;
            if (area != null) return area.PlaceholderText;
            var text = e as TextBlock;
            if (text != null) return text.PlainText;
            var progress = e as ProgressBar;
            if (progress != null) return progress.Label;
            var gauge = e as Gauge;
            if (gauge != null) return gauge.Label;
            var picker = e as ColorPicker;
            if (picker != null) return picker.Label;
            var dialog = e as Dialog;
            if (dialog != null) return dialog.Title;
            var group = e as GroupBox;
            if (group != null) return group.Header;
            var panel = e as HoverPanel;
            if (panel != null) return panel.Title;
            var title = e as TitleBar;
            if (title != null) return title.Title;
            var status = e as StatusBar;
            if (status != null) return string.Join(", ", status.Items.Concat(new[] { status.PointerStatus }).Where(s => !string.IsNullOrEmpty(s)));
            var toasts = e as Toasts;
            if (toasts != null) return string.Join(". ", toasts.Shown.Select(t => t.Message));
            var player = e as PlayerOverlay;
            if (player != null) return Localization.Get("Animation");
            var axes = e as Axes;
            return axes != null ? NameOf(axes) : null;
        }

        /// <summary>A sentence about it: the text set with <see cref="AutomationProperties.SetHelpText"/>, or its tip, or what an axes shows; never null.</summary>
        public string GetHelpText()
        {
            string text = PartName != null ? null : Owner.AutomationHelpText;
            if (string.IsNullOrEmpty(text)) text = GetHelpTextCore();
            // the errors of its value first: what a reader must hear
            string errors = PartName != null ? null : ErrorsOf(Owner);
            if (!string.IsNullOrEmpty(errors)) text = string.IsNullOrEmpty(text) ? errors : errors + ". " + text;
            return text ?? "";
        }

        /// <summary>"error: …" for the errors a control shows (a list: those of its current cell), or null.</summary>
        internal static string ErrorsOf(FigureElement element)
        {
            var control = element as Control;
            if (control == null) return null;
            var list = control as ItemsControl;
            List<string> shown = list != null ? list.FocusedCellErrors() : control.ValidationOrNull == null ? null : control.ValidationOrNull.Shown;
            return shown == null || shown.Count == 0 ? null : Localization.Get("error") + ": " + string.Join(". ", shown);
        }

        /// <summary>Its own description, or null.</summary>
        protected virtual string GetHelpTextCore()
        {
            var axes = Owner as Axes;
            if (axes != null) return Describe(axes);
            var dialog = Owner as Dialog;
            if (dialog != null) return dialog.Message;
            var control = Owner as Control;
            return control != null && control.ToolTip != GetName() ? control.ToolTip : null;
        }

        /// <summary>Its value as text (the number of a slider with its unit, the text typed, the option chosen), or null when it has none.</summary>
        public virtual string GetValue()
        {
            FigureElement e = Owner;
            var date = e as CalendarDatePicker;
            if (date != null) return date.SelectedDate.HasValue ? date.SelectedDate.Value.ToString(date.ShowTime ? "g" : "D", CultureInfo.CurrentCulture) : "";
            var calendar = e as Controls.Calendar;
            if (calendar != null) return calendar.SelectedDate.HasValue ? calendar.SelectedDate.Value.ToString(calendar.ShowTime ? "g" : "D", CultureInfo.CurrentCulture) : "";
            var combo = e as ComboBox;
            if (combo != null) return combo.ShownChoice ?? "";
            var slider = e as Slider;
            if (slider != null) return Text(slider.Value, slider.ValueFormat);
            var knob = e as Knob;
            if (knob != null) return Text(knob.Value, knob.ValueFormat, knob.Unit);
            var range = e as RangeSlider;
            if (range != null) return Text(range.LowerValue, range.ValueFormat) + " - " + Text(range.UpperValue, range.ValueFormat);
            var number = e as NumericUpDown;
            if (number != null) return Text(number.Value, number.FormatString, number.Unit);
            var box = e as TextBox;
            if (box != null) return box.IsPassword ? null : box.Text;   // a password is never told
            var area = e as TextArea;
            if (area != null) return area.Text;
            var progress = e as ProgressBar;
            if (progress != null)
                return progress.IsIndeterminate || !(progress.Maximum > progress.Minimum) ? null
                    : ((progress.Value - progress.Minimum) / (progress.Maximum - progress.Minimum)).ToString("P0", CultureInfo.CurrentCulture);
            var gauge = e as Gauge;
            if (gauge != null) return Text(gauge.Value, gauge.ValueFormat, gauge.Unit);
            var picker = e as ColorPicker;
            if (picker != null) return picker.Hex;
            var radios = e as RadioGroup;
            if (radios != null) return radios.SelectedItem ?? "";
            var segments = e as SegmentedControl;
            if (segments != null) return segments.SelectedItem ?? "";
            var tabs = e as TabControl;
            if (tabs != null) return tabs.SelectedItem == null ? "" : TabControl.HeaderOf(tabs.SelectedItem);
            var chips = e as ChipGroup;
            if (chips != null) return string.Join(", ", chips.SelectedChips.Select(c => c.Text));
            var items = e as ItemsControl;
            if (items != null) return ValueOf(items);
            var player = e as PlayerOverlay;
            if (player != null) return Localization.Format(player.Player.IsPlaying ? "playing, {0} of {1} s" : "paused, {0} of {1} s", Text(player.Player.Time, "0"), Text(player.Player.Duration, "0"));
            return null;
        }

        /// <summary>On, off, or null when it is neither.</summary>
        public virtual bool? GetIsChecked()
        {
            var toggle = Owner as ToggleSwitch;
            if (toggle != null) return toggle.IsChecked == true;
            var radio = Owner as RadioButton;
            if (radio != null) return radio.IsChecked == true;
            return null;
        }

        /// <summary>Open or closed, for what opens; null for anything else.</summary>
        public virtual bool? GetIsExpanded()
        {
            var expander = Owner as Expander;
            if (expander != null) return expander.IsExpanded;
            var menu = Owner as DropDownButton;
            if (menu != null) return menu.IsDropDownOpen;
            var date = Owner as CalendarDatePicker;
            if (date != null) return date.IsDropDownOpen;
            var color = Owner as ColorPicker;
            if (color != null) return color.IsDropDownOpen;
            var panel = Owner as HoverPanel;
            if (panel != null) return panel.IsOpen;
            return null;
        }

        /// <summary>The number it holds and its limits; false when it holds none.</summary>
        public virtual bool TryGetRange(out double value, out double minimum, out double maximum)
        {
            var slider = Owner as Slider;
            var knob = Owner as Knob;
            var number = Owner as NumericUpDown;
            var progress = Owner as ProgressBar;
            var gauge = Owner as Gauge;
            value = minimum = maximum = 0;
            if (slider != null) { value = slider.Value; minimum = slider.Minimum; maximum = slider.Maximum; }
            else if (knob != null) { value = knob.Value; minimum = knob.Minimum; maximum = knob.Maximum; }
            else if (number != null) { value = number.Value; minimum = number.Minimum; maximum = number.Maximum; }
            else if (progress != null && !progress.IsIndeterminate) { value = progress.Value; minimum = progress.Minimum; maximum = progress.Maximum; }
            else if (gauge != null) { value = gauge.Value; minimum = gauge.Minimum; maximum = gauge.Maximum; }
            else return false;
            return true;
        }

        /// <summary>True for a password field (<see cref="TextBox.PasswordChar"/>): its value is not told (<see cref="GetValue"/> is null).</summary>
        public virtual bool IsPassword { get { var box = Owner as TextBox; return box != null && box.IsPassword; } }

        /// <summary>True when <see cref="SetValue"/> does nothing.</summary>
        public virtual bool IsReadOnly
        {
            get
            {
                var area = Owner as TextArea;
                if (area != null) return area.IsReadOnly;
                return !(Owner is Slider || Owner is Knob || Owner is NumericUpDown || Owner is TextBox);
            }
        }

        /// <summary>Gives it a value written as text, as the user would; false when it takes none or cannot read it.</summary>
        public virtual bool SetValue(string text)
        {
            if (IsReadOnly || !IsEnabled()) return false;
            var box = Owner as TextBox;
            var area = Owner as TextArea;
            if (box != null) box.Text = text ?? "";
            else if (area != null) area.Text = text ?? "";
            else
            {
                double value;
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value) || double.IsNaN(value)) return false;
                var slider = Owner as Slider;
                var knob = Owner as Knob;
                var number = Owner as NumericUpDown;
                if (slider != null) slider.Value = value;
                else if (knob != null) knob.Value = value;
                else if (number != null) number.Value = value;
                else return false;
            }
            return true;
        }

        /// <summary>What <see cref="Invoke"/> does, in a word ("Press", "Open"), or null when it does nothing.</summary>
        public virtual string GetDefaultAction()
        {
            bool? expanded = GetIsExpanded(), on = GetIsChecked();
            if (expanded.HasValue) return Localization.Get(expanded.Value ? "Close" : "Open");
            if (on.HasValue) return Localization.Get(Owner is RadioButton ? "Select" : on.Value ? "Uncheck" : "Check");
            var player = Owner as PlayerOverlay;
            if (player != null) return Localization.Get(player.Player.IsPlaying ? "Pause" : "Play");
            if (Owner is HyperlinkButton) return Localization.Get("Open link");
            return Owner is Button ? Localization.Get("Press") : null;
        }

        /// <summary>Does what a click does: presses the button, flips the switch, opens the list. False when there is nothing to do.</summary>
        public virtual bool Invoke()
        {
            if (!IsEnabled()) return false;
            var date = Owner as CalendarDatePicker;
            var menu = Owner as DropDownButton;
            var button = Owner as Button;
            var toggle = Owner as ToggleSwitch;
            var radio = Owner as RadioButton;
            var color = Owner as ColorPicker;
            var expander = Owner as Expander;
            var player = Owner as PlayerOverlay;
            if (date != null) { if (date.IsDropDownOpen) date.Close(); else date.Open(); }
            else if (menu != null) menu.IsDropDownOpen = !menu.IsDropDownOpen;
            else if (button != null) button.PerformClick();
            else if (toggle != null) toggle.IsChecked = toggle.IsChecked != true;
            else if (radio != null) radio.IsChecked = true;
            else if (color != null) { if (color.IsDropDownOpen) color.Close(); else color.Open(); }
            else if (expander != null) expander.IsExpanded = !expander.IsExpanded;
            else if (player != null) player.Player.TogglePlay();
            else return false;
            return true;
        }

        /// <summary>False for a disabled control.</summary>
        public virtual bool IsEnabled()
        {
            var control = Owner as Control;
            return control == null || control.IsEnabled;
        }

        /// <summary>True if the keyboard can reach it.</summary>
        public virtual bool IsKeyboardFocusable() { return Owner.Focusable && Owner.CanTakeFocus && Owner is IInputElement; }

        /// <summary>True while it has the keyboard.</summary>
        public virtual bool HasKeyboardFocus() { return Owner.IsFocused; }

        /// <summary>Gives it the keyboard.</summary>
        public virtual void SetFocus() { Owner.Focus(); }

        /// <summary>Where it is, in figure pixels: what can be seen of it.</summary>
        public virtual PixelRect GetBoundingRectangle() { return Owner.LastRect; }

        /// <summary>Parts of it that are no elements of their own: the options of a group, the entries of a menu, the buttons of a ribbon.</summary>
        public virtual IReadOnlyList<AutomationPeer> GetChildren() { return AutomationParts.Of(Owner); }

        private static string Text(double value, string format, string unit = null)
        {
            string text;
            try { text = value.ToString(format, CultureInfo.CurrentCulture); }
            catch (FormatException) { text = value.ToString(CultureInfo.CurrentCulture); }
            return string.IsNullOrEmpty(unit) ? text : text + " " + unit.Trim();
        }

        private static string ValueOf(ItemsControl items)
        {
            List<ViewItem> selected = items.SelectedItems.Take(2).ToList();
            if (selected.Count == 0) return "";
            if (selected.Count > 1) return Localization.Format("{0} selected", items.SelectedItems.Count());
            ViewItem item = selected[0];
            // with columns, each cell with its title, its kind and its value ("Done: check box, checked")
            string text = items.SpokenRow(item) ?? string.Join(", ", new[] { item.Text }.Concat(item.Values ?? new string[0]).Where(s => !string.IsNullOrEmpty(s)));
            if (item.IsChecked.HasValue) text += ", " + Localization.Get(item.IsChecked.Value ? "checked" : "not checked");
            int index = items.Items.IndexOf(item);
            return index < 0 ? text : text + ", " + Localization.Format("{0} of {1}", index + 1, items.Items.Count);
        }

        private static string NameOf(Axes axes)
        {
            var flat = axes as Axes2D;
            if (flat != null)
            {
                string title = flat.Plot.Axes.Title.Label.Text;
                return string.IsNullOrEmpty(title) ? Localization.Get("Chart") : title;
            }
            var solid = axes as Axes3D;
            string name = solid != null ? solid.Plot.TitleText : null;
            return string.IsNullOrEmpty(name) ? Localization.Get(solid != null ? "3D chart" : "Chart") : name;
        }

        // "X, time [s]: 0 to 10. Y: -1 to 1. 2 data sets: a, b."
        private static string Describe(Axes axes)
        {
            var parts = new List<string>();
            IEnumerable<string> names;
            int count;
            var flat = axes as Axes2D;
            var solid = axes as Axes3D;
            if (flat != null)
            {
                if (flat.CoordinateSystem == CoordinateSystem.Cartesian2D)
                {
                    parts.Add(Range("X", flat.Plot.Axes.Bottom.Label.Text, flat.Plot.Axes.Bottom.Min, flat.Plot.Axes.Bottom.Max));
                    parts.Add(Range("Y", flat.Plot.Axes.Left.Label.Text, flat.Plot.Axes.Left.Min, flat.Plot.Axes.Left.Max));
                }
                List<ScottPlot.IPlottable> shown = flat.Plot.GetPlottables().Where(p => p.IsVisible).ToList();
                count = shown.Count;
                names = shown.SelectMany(p => p.LegendItems ?? new ScottPlot.LegendItem[0]).Select(i => i.LabelText);
            }
            else if (solid != null)
            {
                parts.Add(Range("X", solid.Plot.Axes.XAxis.Label.Text, solid.Plot.Axes.XAxis.Min, solid.Plot.Axes.XAxis.Max));
                parts.Add(Range("Y", solid.Plot.Axes.YAxis.Label.Text, solid.Plot.Axes.YAxis.Min, solid.Plot.Axes.YAxis.Max));
                parts.Add(Range("Z", solid.Plot.Axes.ZAxis.Label.Text, solid.Plot.Axes.ZAxis.Min, solid.Plot.Axes.ZAxis.Max));
                List<Plot3D.IPlottable3D> shown = solid.Plot.GetPlottables().Where(p => p.IsVisible).ToList();
                count = shown.Count;
                names = shown.SelectMany(p => p.LegendItems ?? new ScottPlot.LegendItem[0]).Select(i => i.LabelText);
            }
            else return null;
            string listed = string.Join(", ", names.Where(n => !string.IsNullOrEmpty(n)).Distinct().Take(8));
            parts.Add(count == 0 ? Localization.Get("no data") : Localization.Format(count == 1 ? "{0} data set" : "{0} data sets", count) + (listed.Length > 0 ? ": " + listed : ""));
            return string.Join(". ", parts) + ".";
        }

        private static string Range(string axis, string label, double min, double max)
        {
            return axis + (string.IsNullOrEmpty(label) || label == axis ? "" : ", " + label) + ": " + Localization.Format("{0} to {1}", min.ToString("G4", CultureInfo.CurrentCulture), max.ToString("G4", CultureInfo.CurrentCulture));
        }
    }
}
