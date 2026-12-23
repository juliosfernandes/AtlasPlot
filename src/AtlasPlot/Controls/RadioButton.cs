using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using PixelRect = ScottPlot.PixelRect;
using AtlasPlot.Xml;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// One choice of several, as a control of its own: checking it unchecks the others of its group, those with the same
    /// <see cref="GroupName"/> in the figure, or, without a name, those in the same panel. A click or Space checks it. For a list of
    /// choices in one control there is <see cref="RadioGroup"/>.
    /// </summary>
    public class RadioButton : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        private bool isChecked, pressed;

        /// <summary>A choice showing <paramref name="content"/>.</summary>
        public RadioButton(string content = null) { Content = content; }

        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        /// <summary>The text beside it.</summary>
        [Content]
        public string Content { get { return contentValue; } set { SetProperty(ref contentValue, value); } }
        private string contentValue;

        /// <summary>The group it belongs to (null: the choices in the same panel).</summary>
        public string GroupName { get { return groupName; } set { SetProperty(ref groupName, value); } }
        private string groupName;

        /// <summary>The look.</summary>
        public RadioStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private RadioStyle style = RadioStyle.Light();

        /// <summary>True while the mouse is over it.</summary>
        public bool IsPointerOver { get; private set; }

        /// <summary>Raised when it is checked or unchecked (by the user, by another of its group, or from code).</summary>
        public event EventHandler IsCheckedChanged;

        /// <summary>True when it is the one chosen (null counts as false).</summary>
        public bool? IsChecked
        {
            get { return isChecked; }
            set
            {
                bool v = value == true;
                if (v == isChecked) return;
                isChecked = v;
                if (v) foreach (RadioButton other in Others().ToList()) other.IsChecked = false;
                RaiseChanged(IsCheckedChanged);
            }
        }

        private IEnumerable<RadioButton> Others()
        {
            var slot = Placement as ContainerSlot;
            IEnumerable<FigureElement> near = GroupName == null && slot != null ? slot.Container.Children
                : Figure != null ? Figure.Elements : slot != null ? slot.Container.Children : Enumerable.Empty<FigureElement>();
            return near.OfType<RadioButton>().Where(b => b != this && b.GroupName == GroupName && (GroupName != null || (b.Placement as ContainerSlot)?.Container == slot?.Container));
        }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                using (SKPaint p = ControlPainter.Text(Style.FontName, Style.FontSize, false, Style.LabelColor))
                    return new ScottPlot.PixelSize((float)Math.Ceiling(2 + Style.Size + Style.LabelGap + p.MeasureText(Content ?? "")), Style.RowHeight);
            }
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            if (!IsEnabled) return InputResult.None;
            var key = action as KeyDown;
            if (key != null)
            {
                if (!IsFocused || !key.Key.Equals(Key.Space)) return InputResult.None;
                IsChecked = true;
                return InputResult.Done;
            }
            var button = action as IMouseButtonAction;
            if (button == null || button.Button != MouseButton.Left) return pressed ? InputResult.Primary : InputResult.None;
            if (button.IsPressed) { pressed = true; return InputResult.Primary; }
            if (!pressed) return InputResult.None;
            pressed = false;
            if (LastRect.Contains(button.Pixel)) IsChecked = true;
            return InputResult.Done;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { IsPointerOver = true; }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { IsPointerOver = false; }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            if (!IsEnabled) canvas.SaveLayer(new SKPaint { Color = new SKColor(255, 255, 255, 115) });
            DrawChoice(canvas, Style, rect.Left + 2, (rect.Top + rect.Bottom) / 2, Content, isChecked, IsPointerOver && IsEnabled && !options.Vector);
            if (!IsEnabled) canvas.Restore();
        }

        /// <summary>Draws a choice, its circle starting at <paramref name="left"/>: also those of a <see cref="RadioGroup"/>.</summary>
        internal static void DrawChoice(SKCanvas canvas, RadioStyle s, float left, float cy, string text, bool chosen, bool hover)
        {
            float r = s.Size / 2, cx = left + r;
            if (hover) using (SKPaint halo = ControlPainter.Fill(s.HoverColor)) canvas.DrawCircle(cx, cy, r * 1.6f, halo);
            using (SKPaint fill = ControlPainter.Fill(s.FillColor)) canvas.DrawCircle(cx, cy, r, fill);
            using (SKPaint ring = ControlPainter.Stroke(chosen ? s.AccentColor : s.BorderColor, chosen ? 2 : 1.5f)) canvas.DrawCircle(cx, cy, r - 1, ring);
            if (chosen) using (SKPaint dot = ControlPainter.Fill(s.AccentColor)) canvas.DrawCircle(cx, cy, r * 0.45f, dot);
            if (string.IsNullOrEmpty(text)) return;
            using (SKPaint ink = ControlPainter.Text(s.FontName, s.FontSize, false, s.LabelColor))
                ControlPainter.DrawTextMiddle(canvas, text, left + s.Size + s.LabelGap, cy, ink);
        }
    }
}
