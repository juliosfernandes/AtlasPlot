using System;
using AtlasPlot.Icons;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A push button drawn in the figure, over the axes: <see cref="Click"/> is raised when it is pressed and
    /// released with the left button (or a finger). It lights up under the mouse and looks the way its
    /// <see cref="Style"/> says (<see cref="ControlStyle.Light"/> by default: rounded, a soft shadow). Place it like any
    /// element (a <see cref="FigureRect"/>, an inset of an axes, ...).
    /// </summary>
    public class Button : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        /// <inheritdoc/>
        public virtual ScottPlot.PixelSize DesiredSize
        {
            get
            {
                SKSize s = ControlPainter.Measure(ShownContent, Style, ShownIcon, IconSize, IconPlacement);
                return new ScottPlot.PixelSize((float)Math.Ceiling(s.Width), (float)Math.Ceiling(s.Height));
            }
        }

        /// <summary>A button with no text.</summary>
        public Button() { }

        /// <summary>A button showing <paramref name="text"/>.</summary>
        public Button(string text)
        {
            Content = text;
        }

        /// <summary>A button showing <paramref name="icon"/> and, if given, <paramref name="text"/>.</summary>
        public Button(IconSource icon, string text = "")
        {
            Icon = icon;
            Content = text ?? "";
        }

        /// <summary>The text on the button.</summary>
        public string Content { get { return textValue; } set { SetProperty(ref textValue, value); } }
        private string textValue = "";

        /// <summary>The text drawn: its own, else that of its <see cref="FigureCommand"/>.</summary>
        internal string ShownContent
        {
            get
            {
                var c = command as FigureCommand;
                return string.IsNullOrEmpty(textValue) && c != null && Icon == null ? c.Text ?? "" : textValue;
            }
        }

        /// <summary>The picture drawn: its own, else that of its <see cref="FigureCommand"/>.</summary>
        internal IconSource ShownIcon
        {
            get
            {
                var c = command as FigureCommand;
                return iconValue ?? (c != null && string.IsNullOrEmpty(textValue) ? c.Icon : null);
            }
        }

        /// <summary>
        /// A picture on the button, beside or instead of its text: an SVG (<see cref="IconSource.FromSvg"/>, a file or an
        /// embedded resource), an image or a drawing. It takes the text color where its SVG says <c>currentColor</c>.
        /// </summary>
        public IconSource Icon { get { return iconValue; } set { SetProperty(ref iconValue, value); } }
        private IconSource iconValue;

        /// <summary>Height of the <see cref="Icon"/>, in pixels (16 by default).</summary>
        public float IconSize { get { return iconSize; } set { SetProperty(ref iconSize, value); } }
        private float iconSize = 16;

        /// <summary>Where the <see cref="Icon"/> goes, next to the text (left by default).</summary>
        public IconPlacement IconPlacement { get { return iconPlacement; } set { SetProperty(ref iconPlacement, value); } }
        private IconPlacement iconPlacement = IconPlacement.Left;

        /// <summary>Pressed and released over the button (as <see cref="Plottables.Button2D.Clicked"/> and the 3D plottables' Clicked).</summary>
        public event EventHandler<ItemPointerEventArgs> Click;

        /// <summary>
        /// What a click runs, after <see cref="Click"/>: a <see cref="FigureCommand"/>, or any <c>ICommand</c> of yours (as in an
        /// MVVM view model). The button is disabled while it cannot run.
        /// </summary>
        public System.Windows.Input.ICommand Command
        {
            get { return command; }
            set
            {
                if (command == value) return;
                if (command != null) command.CanExecuteChanged -= OnCanExecuteChanged;
                command = value;
                if (command != null) command.CanExecuteChanged += OnCanExecuteChanged;
                Invalidate();
            }
        }
        private System.Windows.Input.ICommand command;

        /// <summary>What the <see cref="Command"/> is given.</summary>
        public object CommandParameter { get { return commandParameter; } set { SetProperty(ref commandParameter, value); } }
        private object commandParameter;

        private void OnCanExecuteChanged(object sender, EventArgs e) { Invalidate(); }

        /// <inheritdoc/>
        protected override bool IsEnabledCore { get { return command == null || command.CanExecute(CommandParameter); } }

        /// <summary>True while the left button is held down on it.</summary>
        public bool IsPressed { get; private set; }

        /// <summary>True while the mouse is over it.</summary>
        public bool IsPointerOver { get; private set; }


        /// <summary>The look: corners, colors of each state, border, shadow, font. Presets: <see cref="ControlStyle.Light"/>, Dark, Accent, Outline.</summary>
        public ControlStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private ControlStyle style = ControlStyle.Light();
        /// <inheritdoc/>
        protected internal override float InkOverflow { get { return ControlPainter.ShadowRoom(Style); } }

        /// <summary>Background color (<see cref="ControlStyle.FillColor"/> of <see cref="Style"/>).</summary>
        public Color Background { get { return Style.FillColor; } set { Style.FillColor = value; Invalidate(); } }

        /// <summary>Background color while pressed (<see cref="ControlStyle.PressedFillColor"/>).</summary>
        public Color PressedFillColor { get { return Style.PressedFillColor; } set { Style.PressedFillColor = value; Invalidate(); } }

        /// <summary>Border color (<see cref="ControlStyle.BorderColor"/>).</summary>
        public Color BorderBrush { get { return Style.BorderColor; } set { Style.BorderColor = value; Invalidate(); } }

        /// <summary>Text color (<see cref="ControlStyle.TextColor"/>).</summary>
        public Color Foreground { get { return Style.TextColor; } set { Style.TextColor = value; Invalidate(); } }

        /// <summary>Text size, in pixels (<see cref="ControlStyle.FontSize"/>).</summary>
        public float FontSize { get { return Style.FontSize; } set { Style.FontSize = value; Invalidate(); } }

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <summary>Clicks the button from code.</summary>
        public void PerformClick()
        {
            if (!IsEnabled) return;
            clickArgs = new ItemPointerEventArgs(LastRect.Center, null, Modifiers.None, true);
            OnClick();
        }

        private ItemPointerEventArgs clickArgs;

        /// <summary>A click (of the mouse, a finger, Enter, Space or <see cref="PerformClick"/>): raises <see cref="Click"/>, then runs the <see cref="Command"/>.</summary>
        protected virtual void OnClick()
        {
            Raise(Click, clickArgs ?? new ItemPointerEventArgs(LastRect.Center, null, Modifiers.None, true));
            RunCommand();
        }

        // the button takes the press before any gesture or response, so it keeps its own input path (not IClickable)
        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            var key = action as KeyDown;
            if (key != null) return IsFocused && IsEnabled ? OnKey(key.Key) : InputResult.None;
            var button = action as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left && IsEnabled)
            {
                Modifiers keys = input.Keys.Modifiers;
                if (button.IsPressed)
                {
                    IsPressed = true;
                    return InputResult.Primary;
                }
                if (!IsPressed) return InputResult.None;
                IsPressed = false;
                bool over = LastRect.Contains(button.Pixel);
                var e = new ItemPointerEventArgs(button.Pixel, null, keys, over);
                if (over) { clickArgs = e; OnClick(); }
                return InputResult.Done;
            }
            // while held, the button keeps the mouse; elsewhere it lets the gestures have it
            return IsPressed ? InputResult.Held : InputResult.None;
        }

        /// <summary>A key while it has the focus: Enter and Space click it.</summary>
        protected virtual InputResult OnKey(Key key)
        {
            if (!key.Equals(Key.Enter) && !key.Equals(Key.Space)) return InputResult.None;
            PerformClick();
            return InputResult.Done;
        }

        private void RunCommand()
        {
            if (command == null || !command.CanExecute(CommandParameter)) return;
            command.Execute(CommandParameter);
            if (Figure != null) Figure.Invalidate();   // it may have changed anything
        }

        private void Raise(EventHandler<ItemPointerEventArgs> handler, ItemPointerEventArgs e)
        {
            if (handler != null) handler(this, e);
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { IsPointerOver = true; }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { IsPointerOver = false; }

        /// <inheritdoc/>
        public virtual void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            ControlPainter.Draw(canvas, rect, Style, ControlPainter.StateOf(IsEnabled, IsPressed, IsPointerOver && !options.Vector), ShownContent,
                ShownIcon, IconSize, IconPlacement);
        }
    }
}
