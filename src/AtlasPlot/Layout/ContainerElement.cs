using System;
using System.Collections.Generic;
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
        internal virtual void OnChildrenChanged() { }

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
