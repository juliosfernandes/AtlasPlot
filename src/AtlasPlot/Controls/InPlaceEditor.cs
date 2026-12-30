using System;
using AtlasPlot.Interactivity;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// The field over a part of a control while it is edited there: a cell of a <see cref="DataGrid"/>, the number of a
    /// <see cref="NumericUpDown"/>. Enter and a click elsewhere keep what was typed, Escape does not.
    /// </summary>
    internal sealed class InPlaceEditor : TextBox
    {
        private readonly bool drawsBox;

        public InPlaceEditor(FigureElement owner, string text, bool drawsBox) : base(null, text)
        {
            this.drawsBox = drawsBox;
            Opener = owner;
            TabIndex = -1;
            ZIndex = owner.ZIndex + 10;
        }

        /// <summary>A shortcut runs a command while it edits: the owner writes the text where it goes, and the editing goes on.</summary>
        public Action Committing;

        internal override void CommitTyped()
        {
            base.CommitTyped();
            if (Committing != null) Committing();
        }

        /// <summary>Escape: what was typed is not wanted.</summary>
        public event EventHandler Cancelled;

        /// <summary>What ↑ (1) and ↓ (-1) do, or null.</summary>
        public Action<int> Step { get; set; }

        internal override bool DrawsBox { get { return drawsBox; } }

        /// <inheritdoc/>
        protected override bool HandleKey(Key key)
        {
            if (key.Equals(Key.Escape)) { if (Cancelled != null) Cancelled(this, EventArgs.Empty); return true; }
            if (Step == null || !(key.Equals(Key.Up) || key.Equals(Key.Down))) return false;
            Step(key.Equals(Key.Up) ? 1 : -1);
            return true;
        }

        /// <summary>The place of a part of an element, which goes with it.</summary>
        internal sealed class PartPlacement : Placement
        {
            private readonly FigureElement owner;
            private readonly Func<PixelRect, PixelRect> part;

            public PartPlacement(FigureElement owner, Func<PixelRect, PixelRect> part)
            {
                this.owner = owner;
                this.part = part;
            }

            public override FigureElement Host { get { return owner; } }

            public override PixelRect Resolve(PixelRect area, Func<FigureElement, PixelRect> rectOf) { return part(rectOf(owner)); }
        }
    }
}
