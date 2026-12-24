using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Controls
{
    /// <summary>Where a drop goes, relative to the row under the pointer.</summary>
    public enum DropPosition
    {
        /// <summary>Before the row (above it).</summary>
        Before,
        /// <summary>After the row (below it).</summary>
        After,
        /// <summary>Inside the row's node, as its last child (a tree).</summary>
        Inside,
    }

    /// <summary>Where a drop on a list or a tree goes (<see cref="ItemsControl.GetDropLocation"/>).</summary>
    public sealed class ItemDropLocation
    {
        internal ItemDropLocation(ViewItem item, DropPosition position, ViewItem parent, int index)
        {
            Item = item;
            Position = position;
            Parent = parent;
            Index = index;
        }

        /// <summary>The row under the pointer (null below the last row: after it).</summary>
        public ViewItem Item { get; private set; }

        /// <summary>Before, after or inside <see cref="Item"/>.</summary>
        public DropPosition Position { get; private set; }

        /// <summary>The node the items go into (null: the top level, <see cref="ItemsControl.Items"/>).</summary>
        public ViewItem Parent { get; private set; }

        /// <summary>Their index in the parent's items (or the top level).</summary>
        public int Index { get; private set; }
    }

    /// <summary>The rows of a list or a tree being dragged (<see cref="ItemsControl.DraggedItemsFormat"/>).</summary>
    public sealed class DraggedItems
    {
        internal DraggedItems(ItemsControl source, IReadOnlyList<ViewItem> items)
        {
            Source = source;
            Items = items;
        }

        /// <summary>The list or tree they come from.</summary>
        public ItemsControl Source { get; private set; }

        /// <summary>The items, in the order of their rows.</summary>
        public IReadOnlyList<ViewItem> Items { get; private set; }

        /// <summary>True once a list moved them itself: the source then removes nothing.</summary>
        internal bool Moved { get; set; }
    }

    /// <summary>Items dropped on a list or a tree, and what it did with them (<see cref="ItemsControl.ItemsDropped"/>).</summary>
    public class ItemsDroppedEventArgs : EventArgs
    {
        internal ItemsDroppedEventArgs(IReadOnlyList<ViewItem> items, ItemsControl source, ItemDropLocation location, DragDropEffects effect)
        {
            Items = items;
            Source = source;
            Location = location;
            Effect = effect;
        }

        /// <summary>The items now in this list: those moved, or their copies.</summary>
        public IReadOnlyList<ViewItem> Items { get; private set; }

        /// <summary>The list or tree they came from (this one when reordered).</summary>
        public ItemsControl Source { get; private set; }

        /// <summary>Where they went.</summary>
        public ItemDropLocation Location { get; private set; }

        /// <summary><see cref="DragDropEffects.Move"/> or <see cref="DragDropEffects.Copy"/>.</summary>
        public DragDropEffects Effect { get; private set; }
    }

    public abstract partial class ItemsControl
    {
        /// <summary>The format of the rows dragged from a list or a tree: a <see cref="DraggedItems"/>.</summary>
        public const string DraggedItemsFormat = "AtlasPlot.DraggedItems";

        private int pressRow = -1;
        private int dropRow = -1;                   // where the drop line or box is drawn, or -1
        private DropPosition dropPosition;
        private ViewItem expandCandidate;
        private double expandSince;

        /// <summary>
        /// True to let the mouse drag rows out of it (the selected ones when the row pressed is selected): to another
        /// list or tree, back into this one to reorder them (with <see cref="DragDrop.SetAllowDrop"/>), or anywhere that
        /// takes their text. A finger still scrolls the rows.
        /// </summary>
        public bool CanDragItems { get { return canDragItems; } set { SetProperty(ref canDragItems, value); } }
        private bool canDragItems;

        /// <summary>What a drag of its rows allows: moving and copying (Ctrl) by default.</summary>
        public DragDropEffects ItemsDragEffects { get { return itemsDragEffects; } set { SetProperty(ref itemsDragEffects, value); } }
        private DragDropEffects itemsDragEffects = DragDropEffects.Move | DragDropEffects.Copy;

        /// <summary>
        /// Raised after rows dragged from a list or tree were dropped on this one (with <see cref="DragDrop.SetAllowDrop"/>)
        /// and placed: moved, or copied with Ctrl. A handler of <see cref="DragDrop.DropEvent"/> that sets Handled does it
        /// its own way instead.
        /// </summary>
        public event EventHandler<ItemsDroppedEventArgs> ItemsDropped;

        /// <summary>
        /// Where a drop at the pointer of <paramref name="e"/> goes: before or after the row under it, by its upper or lower
        /// half; in a tree, inside the node in the middle third of its row (the row's lower third, when the node is open,
        /// goes before its first child). Below the last row: after it.
        /// </summary>
        public ItemDropLocation GetDropLocation(DragEventArgs e)
        {
            return LocationAt(e.GetPosition(null));
        }

        private ItemDropLocation LocationAt(Pixel p)
        {
            EnsureRows();
            int i = RowAt(p);
            if (i < 0)
            {
                // below the rows: after the last top-level item
                if (Items.Count == 0) return new ItemDropLocation(null, DropPosition.After, null, 0);
                return new ItemDropLocation(Items[Items.Count - 1], DropPosition.After, null, Items.Count);
            }
            SKRect r = RowRect(Measure(LastRect).Content, i);
            float f = (p.Y - r.Top) / Math.Max(1, r.Height);
            ViewItem item = RowOf(i).Item;
            DropPosition position = !IsTree ? (f < 0.5f ? DropPosition.Before : DropPosition.After)
                : f < 1 / 3f ? DropPosition.Before : f > 2 / 3f ? DropPosition.After : DropPosition.Inside;
            // after an open node with children: before its first child
            if (position == DropPosition.After && IsTree && item.IsExpanded && item.Items.Count > 0)
                return new ItemDropLocation(item, DropPosition.Inside, item, 0);
            if (position == DropPosition.Inside) return new ItemDropLocation(item, position, item, item.Items.Count);
            int above = RowOf(i).Parent;
            ViewItem parent = above >= 0 ? rows[above].Item : null;
            List<ViewItem> siblings = parent == null ? Items : parent.Items;
            int index = siblings.IndexOf(item) + (position == DropPosition.After ? 1 : 0);
            return new ItemDropLocation(item, position, parent, index);
        }

        // ---- the source ----

        // a press on a row, then a move of the mouse past the drag threshold: the rows go
        private bool TryStartItemDrag(UserInputProcessor input, Pixel at)
        {
            if (!CanDragItems || input.IsTouch || pressRow < 0 || pressRow >= RowCount || ItemsDragEffects == DragDropEffects.None) return false;
            if (Math.Abs(at.X - pressPixel.X) < input.DragThreshold && Math.Abs(at.Y - pressPixel.Y) < input.DragThreshold) return false;
            ViewItem pressedItem = RowOf(pressRow).Item;
            if (!pressedItem.IsEnabled) return false;
            // the selection, when the row pressed is in it; else the row pressed (selected for the drag)
            List<ViewItem> items;
            if (pressedItem.IsSelected)
            {
                HashSet<ViewItem> chosen = Selection();
                items = Enumerable.Range(0, RowCount).Select(r => RowOf(r).Item).Where(chosen.Contains).ToList();
                // a node and its child both selected: the node carries the child
                items = items.Where(i => !items.Any(other => other != i && IsInside(i, other))).ToList();
            }
            else
            {
                items = new List<ViewItem> { pressedItem };
                SelectedItem = pressedItem;
            }
            pressed = false;
            scrolling = false;
            var dragged = new DraggedItems(this, items);
            var data = new DataObject();
            data.Set(DraggedItemsFormat, dragged);
            data.Set(DataFormats.Text, string.Join(Environment.NewLine, items.Select(i => i.Text)));
            input.StartDrag(this, data, ItemsDragEffects, at, effect =>
            {
                // moved somewhere that did not move them itself (another control, another program): they leave the list
                if (effect == DragDropEffects.Move && !dragged.Moved)
                {
                    foreach (ViewItem item in items) Detach(item);
                    Invalidate();
                }
            });
            return true;
        }

        // true if item is node or below it
        private static bool IsInside(ViewItem item, ViewItem node)
        {
            if (item == node) return true;
            foreach (ViewItem child in node.Items) if (IsInside(item, child)) return true;
            return false;
        }

        // takes item out of this list or tree; true if it was there
        private bool Detach(ViewItem item)
        {
            if (Items.Remove(item)) return true;
            List<ViewItem> path = PathTo(item);
            if (path.Count < 2 || path[path.Count - 1] != item) return false;
            return path[path.Count - 2].Items.Remove(item);
        }

        // ---- the target ----

        /// <inheritdoc/>
        protected internal override void OnDragOver(DragEventArgs e)
        {
            Pixel p = e.GetPosition(null);
            AutoScroll(p);
            ItemDropLocation location = LocationAt(p);
            var dragged = e.Data.Get(DraggedItemsFormat) as DraggedItems;
            if (dragged != null && !CanTake(dragged, location)) e.DragEffects = DragDropEffects.None;
            if (dragged != null && dragged.Source == this && e.DragEffects == DragDropEffects.Move && Unchanged(dragged, location))
                e.DragEffects = DragDropEffects.None;   // back where they were
            AutoExpand(location);
            ShowDrop(e.DragEffects == DragDropEffects.None ? null : location);
        }

        /// <inheritdoc/>
        protected internal override void OnDragLeave()
        {
            ShowDrop(null);
            expandCandidate = null;
        }

        /// <inheritdoc/>
        protected internal override void OnDrop(DragEventArgs e)
        {
            var dragged = e.Data.Get(DraggedItemsFormat) as DraggedItems;
            if (dragged == null) return;   // other data: your handlers of DragDrop.DropEvent take it (GetDropLocation says where)
            ItemDropLocation location = LocationAt(e.GetPosition(null));
            if (!CanTake(dragged, location)) { e.DragEffects = DragDropEffects.None; return; }
            bool copy = e.DragEffects == DragDropEffects.Copy;
            List<ViewItem> target = location.Parent == null ? Items : location.Parent.Items;
            int index = location.Index;
            var placed = new List<ViewItem>();
            foreach (ViewItem item in dragged.Items)
            {
                ViewItem moving = item;
                if (copy) moving = item.Clone();
                else
                {
                    // out of where it was; an item above the place in the same list moves the place up
                    int old = target.IndexOf(item);
                    if (old >= 0 && old < index) index--;
                    if (!dragged.Source.Detach(item)) Detach(item);
                }
                target.Insert(Math.Min(index, target.Count), moving);
                index++;
                placed.Add(moving);
            }
            if (!copy) dragged.Moved = true;
            if (location.Parent != null && !location.Parent.IsExpanded) { location.Parent.IsExpanded = true; OnExpandedChanged(location.Parent); }
            selectionStale = true;   // what was selected may have moved
            ClearSelection(null);
            foreach (ViewItem item in placed) Mark(item, true);
            if (dragged.Source != this) dragged.Source.Invalidate();
            e.DragEffects = copy ? DragDropEffects.Copy : DragDropEffects.Move;
            ShowDrop(null);
            Invalidate();
            EventHandler<ItemsDroppedEventArgs> handler = ItemsDropped;
            if (handler != null) handler(this, new ItemsDroppedEventArgs(placed, dragged.Source, location, e.DragEffects));
        }

        // a node cannot go into itself or below itself
        private static bool CanTake(DraggedItems dragged, ItemDropLocation location)
        {
            if (location.Parent == null) return true;
            return !dragged.Items.Any(item => IsInside(location.Parent, item));
        }

        // one item dropped just before or after itself
        private bool Unchanged(DraggedItems dragged, ItemDropLocation location)
        {
            if (dragged.Items.Count != 1 || location.Position == DropPosition.Inside) return false;
            ViewItem item = dragged.Items[0];
            List<ViewItem> siblings = location.Parent == null ? Items : location.Parent.Items;
            int at = siblings.IndexOf(item);
            return at >= 0 && (location.Index == at || location.Index == at + 1);
        }

        private void ShowDrop(ItemDropLocation location)
        {
            int row = -1;
            DropPosition position = DropPosition.Before;
            if (location != null)
            {
                EnsureRows();
                ViewItem item = location.Item;
                if (item == null)
                {
                    // an empty list, or below the rows: after the last row
                    row = RowCount - 1;
                    position = DropPosition.After;
                }
                else if (location.Parent == item && location.Index == 0 && item.IsExpanded && item.Items.Count > 0)
                {
                    // into an open node, first: before its first child
                    row = IndexOf(item.Items[0]);
                    position = DropPosition.Before;
                }
                else
                {
                    row = IndexOf(item);
                    position = location.Position;
                }
            }
            if (row == dropRow && position == dropPosition) return;
            dropRow = row;
            dropPosition = position;
            Redraw();
        }

        // by the top or the bottom edge of the rows, they scroll (half a row each time a drag event comes)
        private void AutoScroll(Pixel p)
        {
            SKRect content = Measure(LastRect).Content;
            float band = Style.RowHeight;
            double before = offset;
            if (p.Y < content.Top + band && p.Y >= content.Top - band) offset -= Style.RowHeight / 2;
            else if (p.Y > content.Bottom - band && p.Y <= content.Bottom + band) offset += Style.RowHeight / 2;
            Clamp();
            if (offset != before) Redraw();
        }

        // a closed node with children, under the pointer for 0.7 s, opens
        private void AutoExpand(ItemDropLocation location)
        {
            ViewItem node = location.Position == DropPosition.Inside ? location.Item : null;
            if (!IsTree || node == null || node.IsExpanded || node.Items.Count == 0) { expandCandidate = null; return; }
            double now = UserInputProcessor.Now();
            if (node != expandCandidate) { expandCandidate = node; expandSince = now; return; }
            if (now - expandSince < 0.7) return;
            node.IsExpanded = true;
            OnExpandedChanged(node);
            expandCandidate = null;
            Invalidate();
        }

        // the line where the rows would go, or the box of the node they would go into
        private void DrawDrop(SKCanvas canvas, SKRect content, ColumnLayout columns)
        {
            if (dropRow < 0 || dropRow >= RowCount) return;
            ListStyle s = Style;
            SKRect r = RowRect(content, dropRow);
            Color accent = s.SelectedFillColor.WithAlpha(255);
            if (dropPosition == DropPosition.Inside)
            {
                var box = new SKRect(r.Left + 1, r.Top + 1, r.Right - 1, r.Bottom - 1);
                using (SKPaint line = ControlPainter.Stroke(accent, 2)) canvas.DrawRoundRect(box, 4, 4, line);
                return;
            }
            float y = dropPosition == DropPosition.Before ? r.Top : r.Bottom;
            float x = Math.Max(r.Left, columns.Left(0)) + s.PaddingX + RowOf(dropRow).Depth * s.Indent;
            using (SKPaint line = ControlPainter.Stroke(accent, 2)) canvas.DrawLine(x, y, r.Right - 4, y, line);
            using (SKPaint dot = ControlPainter.Stroke(accent, 2)) canvas.DrawCircle(x, y, 3, dot);
        }
    }
}
