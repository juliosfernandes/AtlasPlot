using System;
using System.Globalization;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A month calendar as an element: the month and year with arrows to the months before and after, the days of the
    /// week, and the days; today is ringed, the chosen day filled. With <see cref="ShowTime"/>, a row of hours and
    /// minutes (− and +, or the wheel over them). A click on a day chooses it (<see cref="SelectedDatesChanged"/>, then
    /// <see cref="DayChosen"/>). A <see cref="CalendarDatePicker"/> opens one; it can also stay in a figure on its own.
    /// </summary>
    public class Calendar : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize, IBackdropBlur, IPopup
    {
        private const float Pad = 12, Cell = 32, HeaderH = 34, WeekH = 22, TimeH = 40;
        private DateTime value, shown;   // the chosen date and time; the month shown
        private bool hasValue;           // false: no date is chosen (value is where the keys start)
        private int hover = -1;          // a day 0..41, 100 prev, 101 next, 200+ time steppers

        /// <summary>A calendar showing <paramref name="value"/> (null: no date chosen, this month shown).</summary>
        public Calendar(DateTime? value = null)
        {
            hasValue = value.HasValue;
            this.value = value ?? DateTime.Today;
            shown = new DateTime(this.value.Year, this.value.Month, 1);
        }

        /// <summary>The chosen date and time (null: none).</summary>
        public DateTime? SelectedDate
        {
            get { return hasValue ? value : (DateTime?)null; }
            set
            {
                if (!value.HasValue)
                {
                    if (!hasValue) return;
                    hasValue = false;
                    RaiseChanged(SelectedDatesChanged);
                    return;
                }
                DateTime v = Clamp(value.Value);
                shown = new DateTime(v.Year, v.Month, 1);
                if (hasValue && v == this.value) return;
                hasValue = true;
                this.value = v;
                RaiseChanged(SelectedDatesChanged);
            }
        }

        /// <summary>The earliest date that can be chosen (null: none).</summary>
        public DateTime? DisplayDateStart { get { return minimum; } set { SetProperty(ref minimum, value); } }
        private DateTime? minimum;
        /// <summary>The latest date that can be chosen (null: none).</summary>
        public DateTime? DisplayDateEnd { get { return maximum; } set { SetProperty(ref maximum, value); } }
        private DateTime? maximum;
        /// <summary>Shows hours and minutes under the days.</summary>
        public bool ShowTime { get { return showTime; } set { SetProperty(ref showTime, value); } }
        private bool showTime;
        /// <summary>Minutes a click on the minutes' − or + moves.</summary>
        public int MinuteStep { get { return minuteStep; } set { SetProperty(ref minuteStep, value); } }
        private int minuteStep = 5;
        /// <summary>The culture of the names of the months and days and of the first day of the week (null: the current one).</summary>
        public CultureInfo Culture { get { return cultureValue; } set { SetProperty(ref cultureValue, value); } }
        private CultureInfo cultureValue;
        /// <summary>The look of the panel.</summary>
        public PanelStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private PanelStyle style = PanelStyle.Light();
        /// <inheritdoc/>
        protected internal override float InkOverflow { get { return ControlPainter.ShadowRoom(Style.ShadowColor, Style.ShadowBlur, Style.ShadowOffsetY); } }
        /// <summary>The chosen day's fill.</summary>
        public Color AccentColor { get { return accentColor; } set { SetProperty(ref accentColor, value); SetByHand("AccentColor"); } }
        private Color accentColor = new Color(15, 108, 189);

        /// <summary>Raised when the date or time changes.</summary>
        public event EventHandler SelectedDatesChanged;
        /// <summary>Raised when a day is clicked (after <see cref="SelectedDatesChanged"/>): whoever opened the panel may close it.</summary>
        public event EventHandler DayChosen;
        /// <summary>Raised when Escape is pressed over it.</summary>
        public event EventHandler CloseRequested;

        /// <summary>Closes the panel, set by the picker that opened it; null for one placed in a figure.</summary>
        internal Action Dismiss { get; set; }

        /// <summary>A key, for the element that opened the calendar first (a grid: Enter and Tab end the edit): true when it took it.</summary>
        internal Func<Key, bool> BeforeKey { get; set; }

        bool IPopup.IsPopup { get { return Dismiss != null; } }

        Pixel IPopup.PopupAnchor { get { PixelRect r = (Opener ?? this).LastRect; return new Pixel(r.Left, r.Top); } }

        SKRect IPopup.PopupBounds { get { return PopupPlacement.Bounds(LastRect, InkOverflow); } }

        void IPopup.Close() { if (Dismiss != null) Dismiss(); }

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return PopupZIndex; } }

        /// <summary>The size it wants.</summary>
        public ScottPlot.PixelSize DesiredSize { get { return new ScottPlot.PixelSize(2 * Pad + 7 * Cell, 2 * Pad + HeaderH + WeekH + 6 * Cell + (ShowTime ? TimeH : 0)); } }

        private CultureInfo C { get { return Culture ?? CultureInfo.CurrentCulture; } }

        private DateTime Clamp(DateTime v)
        {
            if (DisplayDateStart.HasValue && v < DisplayDateStart.Value) v = DisplayDateStart.Value;
            if (DisplayDateEnd.HasValue && v > DisplayDateEnd.Value) v = DisplayDateEnd.Value;
            return v;
        }

        private bool Allowed(DateTime day)
        {
            return (!DisplayDateStart.HasValue || day >= DisplayDateStart.Value.Date) && (!DisplayDateEnd.HasValue || day <= DisplayDateEnd.Value.Date);
        }

        private DateTime FirstCell
        {
            get
            {
                int offset = ((int)shown.DayOfWeek - (int)C.DateTimeFormat.FirstDayOfWeek + 7) % 7;
                return shown.AddDays(-offset);
            }
        }

        private SKRect DayRect(PixelRect r, int i)
        {
            float top = r.Top + Pad + HeaderH + WeekH;
            return SKRect.Create(r.Left + Pad + (i % 7) * Cell, top + (i / 7) * Cell, Cell, Cell);
        }

        private SKRect Arrow(PixelRect r, bool next)
        {
            return next ? SKRect.Create(r.Right - Pad - 28, r.Top + Pad + 3, 28, 28) : SKRect.Create(r.Right - Pad - 60, r.Top + Pad + 3, 28, 28);
        }

        private SKRect Stepper(PixelRect r, int which)   // 0 hour −, 1 hour +, 2 minute −, 3 minute +
        {
            float y = r.Bottom - Pad - TimeH + 8, mid = (r.Left + r.Right) / 2;
            float x = which < 2 ? mid - 112 + which * 74 : mid + 14 + (which - 2) * 74;
            return SKRect.Create(x, y, 24, 24);
        }

        private int PartAt(Pixel p)
        {
            PixelRect r = LastRect;
            if (Arrow(r, false).Contains(p.X, p.Y)) return 100;
            if (Arrow(r, true).Contains(p.X, p.Y)) return 101;
            for (int i = 0; i < 42; i++) if (DayRect(r, i).Contains(p.X, p.Y)) return i;
            if (ShowTime) for (int k = 0; k < 4; k++) if (Stepper(r, k).Contains(p.X, p.Y)) return 200 + k;
            return -1;
        }

        private void Step(int which, int sign)
        {
            if (which < 2) SelectedDate = value.AddHours(sign);
            else SelectedDate = value.AddMinutes(sign * MinuteStep);
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            var key = action as KeyDown;
            if (key != null)
            {
                if (BeforeKey != null && BeforeKey(key.Key)) return InputResult.Done;   // its opener's own keys first
                if (key.Key.Equals(Key.Escape)) { var h = CloseRequested; if (h != null) h(this, EventArgs.Empty); return InputResult.Done; }
                if (key.Key.Equals(Key.Left)) { SelectedDate = value.AddDays(-1); return InputResult.Done; }
                if (key.Key.Equals(Key.Right)) { SelectedDate = value.AddDays(1); return InputResult.Done; }
                if (key.Key.Equals(Key.Up)) { SelectedDate = value.AddDays(-7); return InputResult.Done; }
                if (key.Key.Equals(Key.Down)) { SelectedDate = value.AddDays(7); return InputResult.Done; }
                if (key.Key.Equals(Key.Enter)) { var h = DayChosen; if (h != null) h(this, EventArgs.Empty); return InputResult.Done; }
                return InputResult.Consumed;
            }
            var mouse = action as IMouseAction;
            if (mouse == null) return InputResult.None;
            int part = PartAt(mouse.Pixel);
            if (action is MouseWheelUp || action is MouseWheelDown)
            {
                int sign = action is MouseWheelUp ? 1 : -1;
                if (part >= 200) Step(part - 200, sign);
                else shown = shown.AddMonths(-sign);
                return InputResult.Done;
            }
            var button = mouse as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left)
            {
                if (button.IsPressed) return InputResult.Consumed;
                if (part == 100) shown = shown.AddMonths(-1);
                else if (part == 101) shown = shown.AddMonths(1);
                else if (part >= 200) Step(part - 200, (part - 200) % 2 == 0 ? -1 : 1);
                else if (part >= 0)
                {
                    DateTime day = FirstCell.AddDays(part);
                    if (!Allowed(day)) return InputResult.Consumed;
                    SelectedDate = day.Date + value.TimeOfDay;
                    var h = DayChosen;
                    if (h != null) h(this, EventArgs.Empty);
                }
                return InputResult.Done;
            }
            if (mouse is MouseMove)
            {
                if (part == hover) return InputResult.Consumed;
                hover = part;
                Invalidate();   // only its own look changed
                return InputResult.Consumed;
            }
            return InputResult.Consumed;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { hover = -1; }

        float IBackdropBlur.BackdropBlur { get { return Style.BackdropBlur; } }

        System.Collections.Generic.IEnumerable<SKRoundRect> IBackdropBlur.BackdropShapes
        {
            get { PixelRect r = LastRect; yield return new SKRoundRect(new SKRect(r.Left, r.Top, r.Right, r.Bottom), Style.CornerRadius); }
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            PanelStyle s = Style;
            var box = new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom);
            using (var shape = new SKRoundRect(box, s.CornerRadius))
            {
                ControlPainter.DrawShadow(canvas, shape, s.ShadowColor, s.ShadowBlur, s.ShadowOffsetY);
                using (SKPaint fill = ControlPainter.Fill(s.FillColor)) canvas.DrawRoundRect(shape, fill);
                if (s.BorderColor.A > 0) using (SKPaint border = ControlPainter.Stroke(s.BorderColor, s.BorderWidth)) canvas.DrawRoundRect(shape, border);
            }
            DateTimeFormatInfo f = C.DateTimeFormat;
            using (SKPaint title = ControlPainter.Text(s.FontName, s.TitleFontSize, true, s.TitleColor))
                ControlPainter.DrawTextMiddle(canvas, f.GetMonthName(shown.Month) + " " + shown.Year, rect.Left + Pad + 4, rect.Top + Pad + 17, title);
            for (int k = 0; k < 2; k++)
            {
                SKRect a = Arrow(rect, k == 1);
                if (hover == 100 + k && !options.Vector) using (SKPaint h = ControlPainter.Fill(s.TitleColor.WithAlpha(20))) canvas.DrawRoundRect(a, 6, 6, h);
                using (SKPaint ink = ControlPainter.Stroke(s.TitleColor, 1.7f))
                using (var path = new SKPath())
                {
                    float d = k == 1 ? 1 : -1;
                    path.MoveTo(a.MidX - 2.5f * d, a.MidY - 5); path.LineTo(a.MidX + 2.5f * d, a.MidY); path.LineTo(a.MidX - 2.5f * d, a.MidY + 5);
                    canvas.DrawPath(path, ink);
                }
            }
            using (SKPaint week = ControlPainter.Text(s.FontName, 11, true, s.TabTextColor, SKTextAlign.Center))
                for (int i = 0; i < 7; i++)
                {
                    string name = f.AbbreviatedDayNames[((int)f.FirstDayOfWeek + i) % 7];
                    ControlPainter.DrawTextMiddle(canvas, name.Length > 2 ? name.Substring(0, 2) : name, rect.Left + Pad + i * Cell + Cell / 2, rect.Top + Pad + HeaderH + WeekH / 2, week);
                }
            DateTime first = FirstCell, today = DateTime.Today;
            using (SKPaint day = ControlPainter.Text(s.FontName, 13, false, s.TitleColor, SKTextAlign.Center))
                for (int i = 0; i < 42; i++)
                {
                    DateTime d = first.AddDays(i);
                    SKRect cell = DayRect(rect, i);
                    SKRect dot = cell;
                    dot.Inflate(-3, -3);
                    bool chosen = hasValue && d == value.Date, inMonth = d.Month == shown.Month, allowed = Allowed(d);
                    if (chosen) using (SKPaint fill = ControlPainter.Fill(AccentColor)) canvas.DrawRoundRect(dot, dot.Height / 2, dot.Height / 2, fill);
                    else if (hover == i && allowed && !options.Vector) using (SKPaint h = ControlPainter.Fill(s.TitleColor.WithAlpha(18))) canvas.DrawRoundRect(dot, dot.Height / 2, dot.Height / 2, h);
                    if (d == today && !chosen) using (SKPaint ring = ControlPainter.Stroke(AccentColor, 1.5f)) canvas.DrawRoundRect(dot, dot.Height / 2, dot.Height / 2, ring);
                    Color ink = chosen ? new Color(255, 255, 255) : !allowed ? s.TabTextColor.WithAlpha(90) : inMonth ? s.TitleColor : s.TabTextColor.WithAlpha(150);
                    day.Color = ControlPainter.Sk(ink);
                    day.FakeBoldText = chosen;
                    ControlPainter.DrawTextMiddle(canvas, d.Day.ToString(C), cell.MidX, cell.MidY, day);
                }
            if (ShowTime)
            {
                float y = rect.Bottom - Pad - TimeH + 20, mid = (rect.Left + rect.Right) / 2;
                using (var line = new SKPaint { Color = ControlPainter.Sk(s.TabLineColor), StrokeWidth = 1 })
                    canvas.DrawLine(rect.Left + Pad, rect.Bottom - Pad - TimeH, rect.Right - Pad, rect.Bottom - Pad - TimeH, line);
                using (SKPaint text = ControlPainter.Text(s.FontName, 16, true, s.TitleColor, SKTextAlign.Center))
                {
                    ControlPainter.DrawTextMiddle(canvas, value.Hour.ToString("00"), mid - 63, y, text);
                    ControlPainter.DrawTextMiddle(canvas, ":", mid, y, text);
                    ControlPainter.DrawTextMiddle(canvas, value.Minute.ToString("00"), mid + 63, y, text);
                }
                for (int k = 0; k < 4; k++)
                {
                    SKRect b = Stepper(rect, k);
                    using (SKPaint fill = ControlPainter.Fill(hover == 200 + k && !options.Vector ? s.TitleColor.WithAlpha(30) : s.TitleColor.WithAlpha(12))) canvas.DrawRoundRect(b, 6, 6, fill);
                    using (SKPaint ink = ControlPainter.Stroke(s.TitleColor, 1.6f))
                    {
                        canvas.DrawLine(b.MidX - 5, b.MidY, b.MidX + 5, b.MidY, ink);
                        if (k % 2 == 1) canvas.DrawLine(b.MidX, b.MidY - 5, b.MidX, b.MidY + 5, ink);
                    }
                }
            }
        }
    }

    /// <summary>
    /// A date (and time) chooser: a box showing the date, which opens a <see cref="Calendar"/> below it; a click on a
    /// day chooses it and closes the panel. <see cref="SelectedDateChanged"/> tells when the date changes.
    /// </summary>
    public class CalendarDatePicker : Button, IPointerWatcher
    {
        private Calendar open;
        private DateTime? value;

        /// <summary>A picker showing <paramref name="value"/> (null: no date yet, the <see cref="PlaceholderText"/> shows).</summary>
        public CalendarDatePicker(DateTime? value = null) : base("")
        {
            this.value = value;
            Click += (sender, e) => { if (IsDropDownOpen) Close(); else Open(); };
        }

        /// <summary>The text shown while there is no date.</summary>
        public string PlaceholderText { get { return placeholder; } set { SetProperty(ref placeholder, value); } }
        private string placeholder = Localization.Get("Select a date");

        /// <summary>The date and time (null: none).</summary>
        public DateTime? SelectedDate
        {
            get { return value; }
            set
            {
                if (value == this.value) return;
                this.value = value;
                if (open != null) open.SelectedDate = value;
                RaiseChanged(SelectedDateChanged);
            }
        }

        /// <summary>Shows and sets hours and minutes too.</summary>
        public bool ShowTime { get { return showTime; } set { SetProperty(ref showTime, value); } }
        private bool showTime;
        /// <summary>How the date is shown (null: the culture's short date, and short time with <see cref="ShowTime"/>).</summary>
        public string CustomDateFormatString { get { return format; } set { SetProperty(ref format, value); } }
        private string format;
        /// <summary>The earliest date (null: none).</summary>
        public DateTime? DisplayDateStart { get { return minimum; } set { SetProperty(ref minimum, value); } }
        private DateTime? minimum;
        /// <summary>The latest date (null: none).</summary>
        public DateTime? DisplayDateEnd { get { return maximum; } set { SetProperty(ref maximum, value); } }
        private DateTime? maximum;
        /// <summary>The look of the calendar.</summary>
        public PanelStyle PanelStyle { get { return panelStyle; } set { SetProperty(ref panelStyle, value); SetByHand("PanelStyle"); } }
        private PanelStyle panelStyle = PanelStyle.Light();
        /// <summary>True while the calendar is open; setting it opens or closes it.</summary>
        public bool IsDropDownOpen
        {
            get { return open != null && open.Figure != null; }
            set { if (value == IsDropDownOpen) return; if (value) Open(); else Close(); }
        }

        /// <summary>Raised when the date changes.</summary>
        public event EventHandler SelectedDateChanged;

        /// <inheritdoc/>
        public override ScottPlot.PixelSize DesiredSize
        {
            get
            {
                SKSize s = ControlPainter.Measure(Display(new DateTime(2000, 12, 28, 23, 59, 0)), Style);
                if (!value.HasValue) s.Width = Math.Max(s.Width, ControlPainter.Measure(PlaceholderText, Style).Width);
                return new ScottPlot.PixelSize((float)Math.Ceiling(s.Width + 28), (float)Math.Ceiling(s.Height));
            }
        }

        private string Display(DateTime v)
        {
            if (CustomDateFormatString != null) return v.ToString(CustomDateFormatString, CultureInfo.CurrentCulture);
            return ShowTime ? v.ToString("g", CultureInfo.CurrentCulture) : v.ToString("d", CultureInfo.CurrentCulture);
        }

        /// <summary>Opens the calendar below the box (above when there is no room).</summary>
        public void Open()
        {
            if (Figure == null) return;
            Close();
            var panel = new Calendar(value) { ShowTime = ShowTime, DisplayDateStart = DisplayDateStart, DisplayDateEnd = DisplayDateEnd, Style = PanelStyle, Opener = this };
            panel.Dismiss = Close;
            panel.SelectedDatesChanged += (s, e) => SelectedDate = panel.SelectedDate;
            panel.DayChosen += (s, e) => { if (!ShowTime) Close(); };
            panel.CloseRequested += (s, e) => Close();
            open = panel;
            Figure.Add(panel, new PixelPlacement(PopupPlacement.Beside(Figure, LastRect, panel.DesiredSize, false)));
            Figure.Input.KeyboardFocus = panel;
            panel.LostFocus += (s, e) => Close();
            Figure.Layout(Figure.Input.Width, Figure.Input.Height);
            Figure.InvalidateFrame();
        }

        /// <summary>Closes the calendar.</summary>
        public void Close()
        {
            Calendar panel = open;
            open = null;
            if (panel == null || panel.Figure == null) return;
            if (panel.IsFocused) panel.Figure.Input.KeyboardFocus = Figure == panel.Figure && Focusable ? this : null;
            Figure figure = panel.Figure;
            figure.Remove(panel);
            figure.InvalidateFrame();
        }

        bool IPointerWatcher.Watch(UserInputProcessor input, IUserAction action)
        {
            var button = action as IMouseButtonAction;
            if (!IsDropDownOpen || button == null || !button.IsPressed) return false;
            if (open.LastRect.Contains(button.Pixel) || LastRect.Contains(button.Pixel)) return false;
            Close();
            return true;
        }

        /// <inheritdoc/>
        public override void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            ControlState state = ControlPainter.StateOf(IsEnabled, IsPressed || IsDropDownOpen, IsPointerOver && !options.Vector);
            ControlPainter.Draw(canvas, rect, Style, state, null);
            float mid = (rect.Top + rect.Bottom) / 2;
            using (SKPaint text = ControlPainter.Text(Style.FontName, Style.FontSize, Style.Bold, IsEnabled && value.HasValue ? Style.TextColor : Style.DisabledTextColor))
                ControlPainter.DrawTextMiddle(canvas, value.HasValue ? Display(value.Value) : PlaceholderText, rect.Left + Style.PaddingX, mid, text);
            // a small calendar icon at the right
            float x = rect.Right - Style.PaddingX - 12;
            using (SKPaint ink = ControlPainter.Stroke(IsEnabled ? Style.TextColor : Style.DisabledTextColor, 1.3f))
            {
                var r = SKRect.Create(x, mid - 6, 13, 12);
                canvas.DrawRoundRect(r, 2, 2, ink);
                canvas.DrawLine(r.Left, r.Top + 3.5f, r.Right, r.Top + 3.5f, ink);
                canvas.DrawLine(r.Left + 3.5f, r.Top - 2, r.Left + 3.5f, r.Top + 1.5f, ink);
                canvas.DrawLine(r.Right - 3.5f, r.Top - 2, r.Right - 3.5f, r.Top + 1.5f, ink);
            }
        }
    }
}
