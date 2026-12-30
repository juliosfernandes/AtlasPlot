using System;
using System.Linq;
using System.Collections.Generic;
using AtlasPlot.Interactivity;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A drop-down choice drawn in the figure: a box showing the chosen option, which opens a menu of
    /// <see cref="Items"/> below it (the chosen one checked). <see cref="SelectionChanged"/> tells when the choice
    /// changes. The box looks the way <see cref="Button.Style"/> says, the menu the way <see cref="DropDownButton.MenuStyle"/> says.
    /// With <see cref="SelectionMode"/> Multiple, several are chosen: each option has a check box, the list stays open as they
    /// are checked, and the box shows the texts chosen, or how many where they do not fit (<see cref="SelectedValues"/>,
    /// <see cref="SelectedItems"/>, <see cref="ShowsSelectAll"/>).
    /// </summary>
    public class ComboBox : DropDownButton
    {
        private int selected = -1;

        /// <summary>A box of <paramref name="options"/>, the first one chosen (none when there are none).</summary>
        public ComboBox(params string[] options) : base("")
        {
            Items = new List<string>(options);
            selected = Items.Count > 0 ? 0 : -1;
            MenuMatchesWidth = true;
        }

        /// <summary>The options, in order.</summary>
        public List<string> Items { get; private set; }

        #region ItemsSource

        private ChoiceSource choices;
        private Binding displayMember;
        private bool listensToAttach;

        /// <summary>
        /// The objects it offers, as Avalonia's ItemsSource: an option per object, its text from <see cref="DisplayMemberBinding"/>
        /// (null: its ToString()). A live collection (<c>INotifyCollectionChanged</c>) and objects that say a property
        /// changed are followed, the object chosen staying chosen; a change on another thread is shown on the thread of the
        /// figure. The object chosen is <see cref="SelectedValue"/>. <see cref="Items"/> holds the texts made of it: options of
        /// your own and an ItemsSource do not go together.
        /// </summary>
        public System.Collections.IEnumerable ItemsSource
        {
            get { return choices != null ? choices.Source : null; }
            set
            {
                if (ReferenceEquals(value, ItemsSource)) return;
                if (value != null && choices == null && Items.Count > 0)
                    throw new InvalidOperationException("Items has options of its own: Items and ItemsSource do not go together (clear Items first)");
                if (!listensToAttach)
                {
                    listensToAttach = true;
                    AttachedChanged += (s, e) =>
                    {
                        if (choices == null) return;
                        if (Figure != null) choices.Attach(); else choices.Detach();
                    };
                }
                if (choices != null) choices.Detach();
                Items.Clear();
                choices = value == null ? null : new ChoiceSource(this, value, () => displayMember, () => SelectedIndex, ShowChoices);
                if (choices != null)
                {
                    choices.Build();
                    if (Figure != null) choices.Attach();
                }
                RaisePropertyChanged(nameof(ItemsSource));
                Invalidate();
            }
        }

        /// <summary>What an option shows of its object of <see cref="ItemsSource"/>, as Avalonia's DisplayMemberBinding (null: the object's ToString()).</summary>
        public Binding DisplayMemberBinding
        {
            get { return displayMember; }
            set { displayMember = value; if (choices != null) choices.Build(); RaisePropertyChanged(nameof(DisplayMemberBinding)); Invalidate(); }
        }

        /// <summary>The object of <see cref="ItemsSource"/> chosen (without one: the text chosen); setting it chooses that object. A binding to it goes both ways.</summary>
        public object SelectedValue
        {
            get
            {
                int i = SelectedIndex;
                if (choices == null) return SelectedItem;
                return i >= 0 && i < choices.Objects.Count ? choices.Objects[i] : null;
            }
            set
            {
                int i = IndexOfValue(value);
                SelectedIndex = i;
                wantedValue = i < 0 && value != null ? value : null;   // chosen when its object comes (a binding made before ItemsSource)
            }
        }

        // the texts of the source, the object chosen still chosen; when it is gone, SelectionChanged says what is chosen now
        private void ShowChoices(List<string> texts, int index, bool chosenGone)
        {
            Items.Clear();
            Items.AddRange(texts);
            if (ChoosesSeveral && IsDropDownOpen) IsDropDownOpen = false;   // its check boxes were of the options before
            if (index < 0 && wantedValue != null)
            {
                int w = IndexOfValue(wantedValue);
                if (w >= 0) { index = w; wantedValue = null; }
            }
            int target = index;
            applyingSource = true;
            try
            {
                if (target != selected) SelectedIndex = target;
                else if (chosenGone) RaiseChanged(SelectionChanged);
            }
            finally { applyingSource = false; }
            Invalidate();
        }

        // the index of an object of ItemsSource (without one: of a text), or -1
        private int IndexOfValue(object value)
        {
            if (value == null) return -1;
            if (choices == null) return Items.IndexOf(value as string);
            for (int k = 0; k < choices.Objects.Count; k++) if (Equals(choices.Objects[k], value)) return k;
            return -1;
        }

        private object wantedValue;

        internal void ItemsSourceApplyPendingForTests() { if (choices != null) choices.ApplyPending(); }
        private bool applyingSource;

        #endregion

        #region Several chosen

        private SelectionMode selectionMode = SelectionMode.Single;
        private System.Collections.IList selectedValues;
        private bool showsSelectAll;
        private List<MenuItem> openChoices;   // the check boxes of the open list, told of changes
        private bool hasSelectAll;            // the open list starts with the item of all
        private bool batch;                   // several changed at once (all): told once

        /// <summary>
        /// Single (the default): one option chosen, as always. Multiple (or Toggle): several, each with a check box in a list that
        /// stays open as they are checked; the box shows their texts, or how many where they do not fit.
        /// </summary>
        public SelectionMode SelectionMode
        {
            get { return selectionMode; }
            set { if (!SetProperty(ref selectionMode, value)) return; if (IsDropDownOpen) IsDropDownOpen = false; Invalidate(); }
        }

        /// <summary>True while several can be chosen (<see cref="SelectionMode"/> Multiple or Toggle).</summary>
        private bool ChoosesSeveral { get { return selectionMode == SelectionMode.Multiple || selectionMode == SelectionMode.Toggle; } }

        /// <summary>True: with several to choose, the list starts with an item that checks them all, or none when all are.</summary>
        public bool ShowsSelectAll { get { return showsSelectAll; } set { if (SetProperty(ref showsSelectAll, value) && IsDropDownOpen) IsDropDownOpen = false; } }

        /// <summary>
        /// What is chosen with several to choose: the objects of <see cref="ItemsSource"/> (without one, the texts), in the order
        /// they were checked. Give it a collection of yours (an ObservableCollection of your data, or bind it to one): the box
        /// adds and removes what is checked there, and follows what your code adds or removes (on any thread). A value whose
        /// option is not (or no longer) in the list stays in it, and its option shows checked again when it comes back.
        /// </summary>
        public System.Collections.IList SelectedValues
        {
            get
            {
                if (selectedValues == null) Follow(new System.Collections.ObjectModel.ObservableCollection<object>());
                return selectedValues;
            }
            set
            {
                if (ReferenceEquals(value, selectedValues)) return;
                if (value != null && (value.IsFixedSize || value.IsReadOnly)) throw new ArgumentException("SelectedValues takes a list that can grow and shrink (a List or an ObservableCollection), not an array nor a read-only list", nameof(value));
                Follow(value ?? new System.Collections.ObjectModel.ObservableCollection<object>());
                RaisePropertyChanged(nameof(SelectedValues));
                ChosenChanged();
            }
        }

        // listened to weakly: a collection of the application that outlives the box does not keep it
        private void Follow(System.Collections.IList list)
        {
            var before = selectedValues as System.Collections.Specialized.INotifyCollectionChanged;
            if (before != null && chosenRelay != null) before.CollectionChanged -= chosenRelay.OnCollectionChanged;
            selectedValues = list;
            var now = list as System.Collections.Specialized.INotifyCollectionChanged;
            if (now == null) return;
            if (chosenRelay == null) chosenRelay = new WeakRelay(chosenListener = new ChosenListener(this));
            now.CollectionChanged += chosenRelay.OnCollectionChanged;
        }

        private WeakRelay chosenRelay;
        private ChosenListener chosenListener;   // held here: the relay holds it weakly

        private sealed class ChosenListener : IItemsSourceListener
        {
            private readonly ComboBox owner;
            public ChosenListener(ComboBox owner) { this.owner = owner; }
            public void CollectionChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) { owner.OnSelectedValuesChanged(); }
            public void PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e) { }
            public void ErrorsChanged(object sender, System.ComponentModel.DataErrorsChangedEventArgs e) { }
        }

        /// <summary>The texts of the options chosen with several to choose, in the order of the options.</summary>
        public IReadOnlyList<string> SelectedItems
        {
            get
            {
                var texts = new List<string>();
                if (chosenSet.Count == 0) return texts;
                for (int i = 0; i < Items.Count; i++) if (IsChosen(i)) texts.Add(Items[i]);
                return texts;
            }
        }

        /// <summary>What the box shows as chosen, for a screen reader: the option, or the options chosen.</summary>
        internal string ShownChoice { get { return ChoosesSeveral ? string.Join(", ", SelectedItems) : SelectedItem; } }

        // the value of an option: its object, or its text
        private object ValueAt(int i) { return choices != null ? (i < choices.Objects.Count ? choices.Objects[i] : null) : Items[i]; }

        private bool IsChosen(int i)
        {
            if (i < 0 || i >= Items.Count) return false;
            object v = ValueAt(i);
            return v != null && chosenSet.Contains(v);
        }

        private HashSet<object> chosenSet = new HashSet<object>();   // what is chosen, copied on the figure's thread: read while drawing
        private int chosenStamp;                                     // changes with the choice: what the box shows is kept until then

        // the copy of what is chosen, made on the figure's thread (another thread may be changing the list itself)
        private void CopyChosen()
        {
            var copy = new HashSet<object>();
            if (selectedValues != null)
                for (int tries = 0; tries < 3; tries++)
                {
                    try { copy = new HashSet<object>(selectedValues.Cast<object>().Where(o => o != null)); break; }
                    catch (InvalidOperationException) { }   // changed while read: it says so again, read once more
                }
            chosenSet = copy;
            chosenStamp++;
        }

        // checks or unchecks an option (from its check box)
        private void SetChosen(int i, bool on)
        {
            if (IsChosen(i) == on) return;
            object v = ValueAt(i);
            if (v == null) return;
            System.Collections.IList list = SelectedValues;
            if (on) list.Add(v);
            else for (int k = list.Count - 1; k >= 0; k--) if (Equals(list[k], v)) list.RemoveAt(k);
            if (!(list is System.Collections.Specialized.INotifyCollectionChanged)) ChosenChanged();
        }

        // every option checked, or none: the list changed at once, told once
        private void ChooseAll(bool on)
        {
            System.Collections.IList list = SelectedValues;
            batch = true;
            try
            {
                if (on)
                {
                    for (int i = 0; i < Items.Count; i++)
                    {
                        object v = ValueAt(i);
                        if (v != null && !chosenSet.Contains(v)) { list.Add(v); chosenSet.Add(v); }
                    }
                }
                else
                {
                    var options = new HashSet<object>(Enumerable.Range(0, Items.Count).Select(ValueAt).Where(v => v != null));
                    for (int k = list.Count - 1; k >= 0; k--) if (list[k] != null && options.Contains(list[k])) list.RemoveAt(k);
                }
            }
            finally { batch = false; }
            ChosenChanged();
        }

        private void OnSelectedValuesChanged()
        {
            if (batch) return;
            Figure figure = Figure;
            if (figure != null && !figure.OnShowingThread) { figure.PostToShowingThread(ChosenChanged); return; }   // changed on another thread: shown on the figure's
            ChosenChanged();
        }

        private void ChosenChanged()
        {
            CopyChosen();
            RefreshOpenChoices();
            RaiseChanged(SelectionChanged);
            Invalidate();
        }

        // the check boxes of the open list as the choice is now, the item of all half checked when some are
        private void RefreshOpenChoices()
        {
            if (openChoices == null) return;
            int offset = hasSelectAll ? 1 : 0, n = 0;
            for (int i = 0; i < Items.Count && i + offset < openChoices.Count; i++)
            {
                bool on = IsChosen(i);
                if (on) n++;
                openChoices[i + offset].IsChecked = on;
            }
            if (offset == 1)
            {
                openChoices[0].IsChecked = n == Items.Count && n > 0;
                openChoices[0].IsIndeterminate = n > 0 && n < Items.Count;
            }
            if (IsDropDownOpen) Invalidate();
        }

        // the options of a list of several: check boxes that leave it open, after the item that checks them all
        private void OpenChoices()
        {
            MenuItems.Clear();
            openChoices = new List<MenuItem>();
            hasSelectAll = showsSelectAll && Items.Count > 0;
            if (hasSelectAll)
            {
                var all = new MenuItem(Localization.Get("Select all")) { IsChecked = false, ShowsCheckBox = true, StaysOpenOnClick = true };
                all.OnClick = () => ChooseAll(!Enumerable.Range(0, Items.Count).All(IsChosen));
                openChoices.Add(all);
            }
            for (int i = 0; i < Items.Count; i++)
            {
                int index = i;
                var item = new MenuItem(Items[i]) { IsChecked = false, ShowsCheckBox = true, StaysOpenOnClick = true };
                item.OnClick = () => { if (index < Items.Count) SetChosen(index, !IsChosen(index)); RefreshOpenChoices(); };
                openChoices.Add(item);
            }
            RefreshOpenChoices();
            MenuItems.AddRange(openChoices);
        }

        // what the box shows with several chosen, kept until the choice, the options or the room change
        private string shownText;
        private int shownStamp = -1;
        private float shownRoom = -1;
        private string[] shownOptions;

        // what the box shows with several chosen: their texts, or how many where they do not fit
        private string ChosenText(float room, SKPaint paint)
        {
            if (shownStamp == chosenStamp && shownRoom == room && SameOptions()) return shownText;
            IReadOnlyList<string> texts = SelectedItems;
            string text = null;
            if (texts.Count > 0)
            {
                string all = texts.Count > 200 ? null : string.Join(", ", texts);   // a long choice never fits: not measured
                text = all != null && (texts.Count == 1 || paint.MeasureText(all) <= room) ? all : Localization.Format("{0} chosen", texts.Count);
            }
            shownText = text;
            shownStamp = chosenStamp;
            shownRoom = room;
            shownOptions = Items.ToArray();
            return text;
        }

        // the options are those the text was made of (the same strings, in the same order)
        private bool SameOptions()
        {
            if (shownOptions == null || shownOptions.Length != Items.Count) return false;
            for (int i = 0; i < shownOptions.Length; i++) if (!ReferenceEquals(shownOptions[i], Items[i])) return false;
            return true;
        }

        #endregion

        /// <summary>Shown when nothing is chosen.</summary>
        public string PlaceholderText { get { return placeholder; } set { SetProperty(ref placeholder, value); } }
        private string placeholder = Localization.Get("Choose…");

        /// <summary>Raised when the choice changes (from the menu or from code).</summary>
        public event EventHandler SelectionChanged;

        /// <summary>The index of the chosen option (-1: none).</summary>
        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                int v = value < -1 || value >= Items.Count ? -1 : value;
                if (v == selected) return;
                if (!applyingSource) wantedValue = null;
                selected = v;
                RaiseChanged(SelectionChanged);
            }
        }

        /// <summary>The chosen option (null: none); setting it chooses that option.</summary>
        public string SelectedItem
        {
            get { return selected >= 0 && selected < Items.Count ? Items[selected] : null; }
            set { SelectedIndex = value == null ? -1 : Items.IndexOf(value); }
        }

        /// <inheritdoc/>
        public override ScottPlot.PixelSize DesiredSize
        {
            get
            {
                // the longest option, so the box does not change size with the choice
                float widest = 0;
                foreach (string o in Items) widest = Math.Max(widest, ControlPainter.Measure(o, Style).Width);
                widest = Math.Max(widest, ControlPainter.Measure(PlaceholderText, Style).Width);
                if (ChoosesSeveral) widest = Math.Max(widest, ControlPainter.Measure(Localization.Format("{0} chosen", Items.Count), Style).Width);   // how many, when the texts do not fit
                return new ScottPlot.PixelSize((float)Math.Ceiling(widest + 16), (float)Math.Ceiling(ControlPainter.Measure("Ag", Style).Height));
            }
        }

        /// <summary>Room before the text in the box, for a picture a subclass draws there.</summary>
        protected virtual float TextIndent { get { return 0; } }

        /// <inheritdoc/>
        protected override InputResult OnKey(Key key)
        {
            if (IsDropDownOpen || Items.Count == 0 || ChoosesSeveral || !(key.Equals(Key.Up) || key.Equals(Key.Down))) return base.OnKey(key);
            SelectedIndex = Math.Max(0, Math.Min(Items.Count - 1, selected + (key.Equals(Key.Down) ? 1 : -1)));
            return InputResult.Done;
        }

        /// <inheritdoc/>
        protected override void OnOpening()
        {
            if (ChoosesSeveral) { OpenChoices(); return; }
            openChoices = null;
            MenuItems.Clear();
            for (int i = 0; i < Items.Count; i++)
            {
                int index = i;
                MenuItems.Add(new MenuItem(Items[i], () => SelectedIndex = index) { IsChecked = i == selected });
            }
        }

        /// <inheritdoc/>
        public override void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            if (choices != null) { choices.ApplyPending(); choices.Check(Items.Count); }   // a change on another thread with nobody to post it to
            ControlState state = ControlPainter.StateOf(IsEnabled, IsPressed || IsDropDownOpen, IsPointerOver && !options.Vector);
            ControlPainter.DrawField(canvas, rect, Style, state);
            string chosen = SelectedItem;
            float midY = (rect.Top + rect.Bottom) / 2;
            using (SKPaint paint = ControlPainter.Text(Style.FontName, Style.FontSize, Style.Bold, Style.TextColor))
            {
                if (ChoosesSeveral) chosen = ChosenText(rect.Width - 2 * Style.PaddingX - 12 - TextIndent, paint);
                string text = chosen ?? PlaceholderText;
                paint.Color = ControlPainter.Sk(!IsEnabled || chosen == null ? Style.DisabledTextColor : Style.TextColor);
                canvas.Save();
                canvas.ClipRect(new SKRect(rect.Left, rect.Top, rect.Right - Style.PaddingX - 12, rect.Bottom));
                ControlPainter.DrawTextMiddle(canvas, text, rect.Left + Style.PaddingX + TextIndent, midY, paint);
                canvas.Restore();
            }
            float cx = rect.Right - Style.PaddingX + 2;
            using (SKPaint paint = ControlPainter.Stroke(IsEnabled ? Style.TextColor : Style.DisabledTextColor, 1.3f))
            using (var path = new SKPath())
            {
                bool up = IsDropDownOpen;
                path.MoveTo(cx - 4, up ? midY + 2 : midY - 2);
                path.LineTo(cx, up ? midY - 2 : midY + 2);
                path.LineTo(cx + 4, up ? midY + 2 : midY - 2);
                canvas.DrawPath(path, paint);
            }
        }
    }
}
