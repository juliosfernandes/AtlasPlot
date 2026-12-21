using System;
using System.Collections.Generic;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot
{
    /// <summary>
    /// Anything that lives in a <see cref="Figure"/>: axes, overlays (such as the rectangle of a mouse drag), and
    /// widgets (such as buttons). Every element has a place (<see cref="Placement"/>), a drawing order
    /// (<see cref="ZOrder"/>) and a visibility, and can take part in mouse input.
    /// </summary>
    public abstract class FigureElement
    {
        private int? zOrder;

        /// <summary>The figure this element belongs to, or null before it is added to one.</summary>
        public Figure Figure { get; internal set; }

        /// <summary>Where the element sits: a grid cell, a rectangle of the figure, an inset of another element, or fixed pixels.</summary>
        public Placement Placement
        {
            get { return placement; }
            set
            {
                Placement before = placement;
                placement = value ?? FigureRect.Full;
                placement.OnAttached(this);
                if (before == null || !before.SameAs(placement)) Invalidate();
            }
        }

        private Placement placement = FigureRect.Full;

        /// <summary>
        /// Drawing order: an element with a higher z-order is drawn over the ones below and gets the mouse first. Unless
        /// set, an inset is one above the element it sits in, and other elements use <see cref="DefaultZOrder"/>.
        /// </summary>
        public int ZOrder
        {
            get
            {
                if (zOrder.HasValue) return zOrder.Value;
                FigureElement host = Placement != null ? Placement.Host : null;
                if (host == null || host == this) return DefaultZOrder;
                // an inset and a container's child sit just above their host; an element anchored in one (a view
                // cube in an axes) keeps its own z-order, raised above the host when the host is higher (in a dialog)
                if (Placement is InsetRect || Placement is ContainerSlot) return host.ZOrder + 1;
                return Math.Max(DefaultZOrder, host.ZOrder + 1);
            }
            set
            {
                if (zOrder == value) return;
                zOrder = value;
                Invalidate();
            }
        }

        /// <summary>Called when the element has been added to <see cref="Figure"/>.</summary>
        protected internal virtual void OnAdded() { }

        /// <summary>The z-order of this kind of element when none is set: 0 for axes, higher for widgets and overlays.</summary>
        protected virtual int DefaultZOrder { get { return 0; } }

        /// <summary>
        /// The element that opened this one, for a dropdown, a menu or a panel that belongs to a control: it is drawn
        /// (and takes the mouse) above that control, even when the control sits in a dialog.
        /// </summary>
        internal FigureElement Opener { get; set; }

        /// <summary>The elements it hosted that left the figure with it (see <see cref="AtlasPlot.Placement.Host"/>).</summary>
        internal List<FigureElement> Hosted { get; } = new List<FigureElement>();

        /// <summary>
        /// Adds <paramref name="element"/> at <paramref name="placement"/> (hosted by this one) to this element's figure,
        /// or, before this element is in a figure (an axes in a dialog not shown yet), when it joins one.
        /// </summary>
        internal T AddHosted<T>(T element, Placement placement) where T : FigureElement
        {
            element.Placement = placement;
            if (Figure != null) return Figure.Add(element, placement);
            if (!Hosted.Contains(element)) Hosted.Add(element);
            return element;
        }

        /// <summary>The z-order of a popup: 1000, or above its <see cref="Opener"/> when that one is higher (in a dialog).</summary>
        internal int PopupZOrder { get { return Opener == null || Opener == this ? 1000 : Math.Max(1000, Opener.ZOrder + 1); } }

        /// <summary>
        /// Pixels around the element's rectangle that its drawing may cover, such as a shadow or a focus ring: it is
        /// clipped to its rectangle grown by them (and still to the viewport of its containers). Input uses the rectangle.
        /// </summary>
        protected internal virtual float InkOverflow { get { return 0; } }

        /// <summary>
        /// Tells the figure that this element looks different (a label whose text you changed, a control of your own
        /// whose hover state changed): the controls draw a frame that redraws this element and what overlaps it, and keep
        /// the rest of the figure as it was. A change that is not followed by this call, a <see cref="AtlasPlot.Figure.Invalidate()"/>
        /// or a redraw the input asked for (an <see cref="Interactivity.InputResult"/> with
        /// <see cref="Interactivity.InputResult.NeedsRedraw"/>) is not seen until the next frame that draws everything.
        /// </summary>
        public void Invalidate()
        {
            Figure figure = Figure;
            if (figure != null) figure.Invalidate(this);
        }

        /// <summary>
        /// Sets the field of a property and, if the value changed, calls <see cref="Invalidate"/>: what the properties of
        /// the library's elements do, so a change made from code shows without a refresh. Returns true if it changed.
        /// Use it in the setters of your own elements; an object changed inside (a style's color, the items of a list)
        /// is not seen: call <see cref="Invalidate"/> after.
        /// </summary>
        protected bool SetProperty<T>(ref T field, T value)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            Invalidate();
            return true;
        }

        /// <summary>
        /// Raises <paramref name="handler"/> (when someone listens) after a change of this element, and asks for a frame:
        /// of the whole figure when there was a handler, since your code may change anything, else of this element.
        /// </summary>
        protected void RaiseChanged(EventHandler handler)
        {
            if (handler != null) handler(this, EventArgs.Empty);
            InvalidateAfter(handler);
        }

        /// <summary>After an event of this element: the whole figure when it had a handler, else this element.</summary>
        internal void InvalidateAfter(Delegate handler)
        {
            Figure figure = Figure;
            if (figure == null) return;
            if (handler != null) figure.Invalidate();
            else figure.Invalidate(this);
        }

        /// <summary>Hidden elements are neither drawn nor hit by the mouse.</summary>
        public bool IsVisible { get { return isVisible; } set { SetProperty(ref isVisible, value); } }
        private bool isVisible = true;

        /// <summary>
        /// False: the element is drawn on screen but left out of what is saved (PNG, JPEG, SVG and PDF files, the image
        /// copied to the clipboard) and of the frames of exported videos. The rest of the figure keeps its place, as on
        /// screen. The elements in a container that is not exported are not exported either. True by default; false for
        /// the animation player bar, tooltips, toasts and popup menus.
        /// </summary>
        public bool IsExported { get { return isExported; } set { SetProperty(ref isExported, value); } }
        private bool isExported = true;

        /// <summary>False when this element or a container it is in is not exported (<see cref="IsExported"/>).</summary>
        internal bool IsExportedWithContainers
        {
            get
            {
                for (FigureElement e = this; e != null; )
                {
                    if (!e.IsExported) return false;
                    var slot = e.Placement as ContainerSlot;
                    FigureElement next = slot != null ? slot.Container : null;
                    if (next == e) break;
                    e = next;
                }
                return true;
            }
        }

        #region Theme

        private HashSet<string> byHand;   // the themed properties the user set
        private bool applyingTheme;

        /// <summary>The theme it got its look from, or null.</summary>
        internal Theme AppliedTheme { get; set; }

        /// <summary>Called by a themed property (a style, a color) when it is set: from now on a theme leaves it alone.</summary>
        internal void SetByHand(string property)
        {
            if (applyingTheme) return;
            if (byHand == null) byHand = new HashSet<string>();
            byHand.Add(property);
        }

        internal bool IsSetByHand(string property) { return byHand != null && byHand.Contains(property); }

        /// <summary>What was set until now is the element's default look (a constructor's choice), which a theme may change.</summary>
        internal void LooksDefault() { byHand = null; }

        internal void WithTheme(Action set)
        {
            applyingTheme = true;
            try { set(); }
            finally { applyingTheme = false; }
        }

        #endregion

        #region Keyboard focus

        private bool? focusable;
        private bool focusRaised;

        /// <summary>True for the kinds of element that take the keyboard focus unless told otherwise (most controls).</summary>
        protected virtual bool FocusableByDefault { get { return false; } }

        /// <summary>
        /// True if the element can have the keyboard focus: Tab reaches it, a click gives it the focus, and the keys go
        /// to it wherever the mouse is. True for the controls the user can change; false for axes, labels and panels.
        /// </summary>
        public bool IsFocusable { get { return focusable ?? FocusableByDefault; } set { focusable = value; } }

        /// <summary>
        /// Its turn when Tab moves through its container (or the figure): lower first, and in the order the elements were
        /// added when equal (all 0 by default). Negative: Tab skips it, a click still gives it the focus.
        /// </summary>
        public int TabIndex { get; set; }

        /// <summary>True while it has the keyboard focus.</summary>
        public bool IsFocused { get { return Figure != null && Figure.Input.KeyboardFocus == this; } }

        /// <summary>Raised when it gets the keyboard focus.</summary>
        public event EventHandler GotFocus;

        /// <summary>Raised when it loses the keyboard focus.</summary>
        public event EventHandler LostFocus;

        /// <summary>Gives it the keyboard focus (nothing for an element that takes no input, or a disabled control).</summary>
        public void Focus()
        {
            var input = this as Interactivity.IInputElement;
            if (Figure == null || input == null || !CanTakeFocus) return;
            Figure.Input.KeyboardFocus = input;
        }

        /// <summary>Lets the keyboard focus go, if it has it.</summary>
        public void Unfocus()
        {
            if (IsFocused) Figure.Input.KeyboardFocus = null;
            RaiseLostFocus();
        }

        /// <summary>False while it cannot have the focus (a disabled control).</summary>
        internal virtual bool CanTakeFocus { get { return true; } }

        /// <summary>True for an element that wants every key while it has the focus (text being edited): no shortcut runs.</summary>
        internal virtual bool TakesAllKeys { get { return !IsFocusable; } }

        /// <summary>True for an element that uses Tab itself.</summary>
        internal virtual bool TakesTab { get { return false; } }

        /// <summary>How many stops Tab makes in it (a dialog: one per button).</summary>
        internal virtual int FocusParts { get { return 1; } }

        /// <summary>The stop Tab is at, of <see cref="FocusParts"/>.</summary>
        internal virtual int FocusPart { get { return 0; } set { } }

        /// <summary>What the focus ring goes around, for an element drawn in <paramref name="rect"/>; empty: it draws its own.</summary>
        internal virtual PixelRect FocusRing(PixelRect rect) { return rect; }

        internal void RaiseGotFocus()
        {
            if (focusRaised) return;
            focusRaised = true;
            OnFocusChanged(true);
            EventHandler handler = GotFocus;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        internal void RaiseLostFocus()
        {
            if (!focusRaised) return;
            focusRaised = false;
            OnFocusChanged(false);
            EventHandler handler = LostFocus;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        /// <summary>Called when it gets or loses the keyboard focus, before the events.</summary>
        internal virtual void OnFocusChanged(bool focused) { }

        #endregion

        /// <summary>False for elements the mouse goes through (overlays), so the element under them gets the input.</summary>
        public virtual bool IsHitTestVisible { get { return true; } }

        /// <summary>The rectangle the element occupied at the last layout of its figure, in figure pixels.</summary>
        public PixelRect LastRect { get; internal set; }

        /// <inheritdoc/>
        public override string ToString()
        {
            return GetType().Name + " (z " + ZOrder + ")";
        }
    }
}
