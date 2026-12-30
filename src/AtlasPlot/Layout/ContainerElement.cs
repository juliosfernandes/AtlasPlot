using System;
using System.Collections.Generic;
using System.Linq;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot
{
    /// <summary>
    /// An element that holds other elements and places them (a scroll panel, a group box, a floating window, a
    /// dialog). Its children are elements of the figure like any other, but their place comes from the container
    /// (<see cref="ContainerSlot"/>), they are clipped to its <see cref="Viewport"/>, drawn above it, and hidden with
    /// it (or while it is collapsed). Children added before the container is in a figure join it when it is added.
    /// </summary>
    public abstract class ContainerElement : FigureElement
    {
        private readonly Controls.ElementCollection children;
        private readonly Dictionary<FigureElement, float> heights = new Dictionary<FigureElement, float>();

        /// <summary>A container with no children.</summary>
        protected ContainerElement() { children = new Controls.ElementCollection(this); }

        // it draws a panel behind its children, which follow the views themselves
        internal override bool FollowsViews { get { return false; } }

        /// <summary>The children, in order: add to it, or take out of it.</summary>
        public Controls.ElementCollection Children { get { return children; } }

        /// <summary>Adds <paramref name="child"/>, <paramref name="height"/> pixels high (0: its desired height). Returns it.</summary>
        public T Add<T>(T child, float height = 0) where T : FigureElement
        {
            if (child == null) throw new ArgumentNullException(nameof(child));
            if (child.Parent != null && child.Parent != this) child.Parent.Remove(child);   // one parent at a time
            children.Append(child);
            if (height > 0) heights[child] = height; else heights.Remove(child);
            child.Placement = new ContainerSlot(this);
            if (Figure != null) Figure.Add(child, child.Placement);
            OnChildrenChanged();
            return child;
        }

        // a child was added, removed or moved
        internal virtual void OnChildrenChanged()
        {
            // a control in error came or went: this container and those above it
            for (FigureElement e = this; e != null; e = e.RoutingParent)
            {
                var container = e as ContainerElement;
                if (container != null) container.RefreshHasErrors();
            }
        }

        #region Errors of the controls in it

        /// <summary>
        /// True while a control in it (at any depth) shows an error (<see cref="Controls.DataValidationErrors"/>): bind a
        /// button's IsEnabled to its opposite, so OK waits for the errors shown to be put right. An error not shown yet (an
        /// empty required field not touched) does not count: OK then runs <see cref="Validate"/>, which shows it.
        /// </summary>
        public bool HasErrors { get { return hasErrors; } }
        private bool hasErrors;

        /// <summary>Raised when <see cref="HasErrors"/> changes.</summary>
        public event EventHandler HasErrorsChanged;

        /// <summary>The controls in it, at any depth, in the order they are laid out.</summary>
        internal IEnumerable<FigureElement> Descendants()
        {
            foreach (FigureElement child in children)
            {
                yield return child;
                var inner = child as ContainerElement;
                if (inner != null) foreach (FigureElement e in inner.Descendants()) yield return e;
            }
        }

        internal void RefreshHasErrors()
        {
            bool now = false;
            foreach (FigureElement e in Descendants())
            {
                var c = e as Controls.Control;
                if (c != null && c.HasShownErrors && c.IsCheckedForErrors) { now = true; break; }
            }
            if (now == hasErrors) return;
            hasErrors = now;
            EventHandler handler = HasErrorsChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        /// <summary>
        /// Checks every control in it now, as if the user had been in each one (their bindings, their data annotations, their
        /// patterns and required texts, the rows of lists), shows their errors, and gives the keyboard to the first control
        /// with one, opening the tab, the expander or the window it is in and scrolling to it. Those in tabs not chosen and
        /// out of view are checked; a control hidden (<see cref="FigureElement.IsVisible"/>) or disabled, or in a panel that
        /// is, is not. True when there is none: the form can be accepted.
        /// </summary>
        public bool Validate()
        {
            Controls.Control first = null;
            foreach (FigureElement e in Descendants().ToList())
            {
                var c = e as Controls.Control;
                if (c == null || !c.IsCheckedForErrors) continue;
                c.ValidateNow();
                if (first == null && c.HasAnyErrors) first = c;
            }
            RefreshHasErrors();
            if (first != null) Show(first);
            return first == null;
        }

        // the tabs, expanders and windows around it opened (from the top down), the keyboard given to it and the view scrolled
        private static void Show(Controls.Control control)
        {
            var path = new List<FigureElement>();
            for (FigureElement e = control; e != null; e = e.Parent) path.Insert(0, e);
            for (int i = 0; i + 1 < path.Count; i++)
            {
                var container = path[i] as ContainerElement;
                if (container != null) container.Reveal(path[i + 1]);
            }
            control.Focus();
            if (control.Figure != null) control.Figure.Input.BringIntoView(control);
        }

        /// <summary>Opens what hides <paramref name="child"/> (a tab not chosen, a collapsed expander), for Validate.</summary>
        internal virtual void Reveal(FigureElement child) { }

        #endregion

        /// <summary>
        /// Adds <paramref name="child"/> docked along <paramref name="side"/> of the container, <paramref name="size"/>
        /// pixels thick (0: its desired size), as <see cref="DockPlacement"/> does in a figure: a ribbon or a menu bar
        /// in a window. Containers that do not dock (a grid) place it as any other child. Returns it.
        /// </summary>
        public T Add<T>(T child, Controls.Dock side, float size = 0) where T : FigureElement
        {
            Add(child, size);
            ((ContainerSlot)child.Placement).Dock = side;
            return child;
        }

        /// <summary>The side <paramref name="child"/> is docked on, or null for an ordinary child.</summary>
        protected Controls.Dock? DockOf(FigureElement child)
        {
            var slot = child.Placement as ContainerSlot;
            return slot != null && slot.Container == this ? slot.Dock : null;
        }

        /// <summary>Removes <paramref name="child"/> (from the figure too).</summary>
        public bool Remove(FigureElement child)
        {
            if (!children.Drop(child)) return false;
            heights.Remove(child);
            if (child.Figure != null) child.Figure.Remove(child);
            if (child.Parent == this) child.Placement = FigureRect.Full;
            OnChildrenChanged();
            return true;
        }

        /// <summary>The height given to <paramref name="child"/>, or 0 (its desired height).</summary>
        protected float FixedHeight(FigureElement child)
        {
            float h;
            return heights.TryGetValue(child, out h) ? h : 0;
        }

        /// <summary>The children join <paramref name="figure"/> (the container was just added to it).</summary>
        internal void AttachChildren(Figure figure)
        {
            foreach (FigureElement child in new List<FigureElement>(children))
                if (child.Figure == null) figure.Add(child, child.Placement);
        }

        /// <summary>The rectangle of <paramref name="child"/>, given the container's <paramref name="rect"/>.</summary>
        protected internal abstract PixelRect ChildRect(FigureElement child, PixelRect rect);

        /// <summary>The part of <paramref name="rect"/> the children are seen in (they are clipped to it).</summary>
        protected internal virtual PixelRect Viewport(PixelRect rect) { return rect; }

        /// <summary>False while the children are hidden (a collapsed expander or window).</summary>
        protected internal virtual bool ShowsChildren { get { return true; } }

        /// <summary>False while <paramref name="child"/> is hidden by the container (a ribbon's other tabs).</summary>
        protected internal virtual bool ShowsChild(FigureElement child) { return true; }
    }

    /// <summary>The place of a child in a <see cref="ContainerElement"/>: the container decides it.</summary>
    public sealed class ContainerSlot : Placement
    {
        internal ContainerSlot(ContainerElement container) { Container = container; }

        /// <summary>The container.</summary>
        public ContainerElement Container { get; private set; }

        /// <summary>The side of the container the child is docked on, or null.</summary>
        public Controls.Dock? Dock { get; internal set; }

        /// <inheritdoc/>
        public override FigureElement Host { get { return Container; } }

        /// <inheritdoc/>
        public override PixelRect Resolve(PixelRect area, Func<FigureElement, PixelRect> rectOf) { return default(PixelRect); }

        /// <inheritdoc/>
        public override PixelRect ResolveFor(FigureElement element, PixelRect area, Func<FigureElement, PixelRect> rectOf)
        {
            return element.PlaceIn(Container.ChildRect(element, rectOf(Container)));
        }
    }
}
