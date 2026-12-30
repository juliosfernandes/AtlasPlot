using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>How a control shows the errors of its value (<see cref="Control.ErrorDisplay"/>).</summary>
    public enum ErrorDisplay
    {
        /// <summary>A border in the theme's color of errors, and the message below the control, which makes room for it.</summary>
        BelowField,
        /// <summary>A border and an icon in the control; the message in a tip, shown on pointing at it or while it has the keyboard.</summary>
        Tip,
    }

    /// <summary>
    /// The errors of a control's value, as Avalonia's DataValidationErrors: those of its bindings (a text that does not
    /// convert, a setter that throws, the data annotations of the property, an <see cref="INotifyDataErrorInfo"/> of the
    /// source), those the control finds itself (<see cref="TextBox.Pattern"/>, <see cref="TextBox.IsRequired"/>) and those set
    /// here. An error is any object: its text is the message of an exception, or its ToString().
    /// </summary>
    public static class DataValidationErrors
    {
        private static readonly object Own = new object();   // the slot of the errors set here

        /// <summary>The errors of <paramref name="control"/>, of every origin (none: empty).</summary>
        public static IEnumerable<object> GetErrors(Control control)
        {
            if (control == null) throw new ArgumentNullException(nameof(control));
            return control.ValidationOrNull == null ? Enumerable.Empty<object>() : control.ValidationOrNull.Errors.ToList();
        }

        /// <summary>True when <paramref name="control"/> has an error.</summary>
        public static bool GetHasErrors(Control control)
        {
            if (control == null) throw new ArgumentNullException(nameof(control));
            return control.ValidationOrNull != null && control.ValidationOrNull.HasErrors;
        }

        /// <summary>Gives <paramref name="control"/> an error of the application (null: takes it away), shown as the others.</summary>
        public static void SetError(Control control, Exception error)
        {
            SetErrors(control, error == null ? null : new object[] { error });
        }

        /// <summary>Gives <paramref name="control"/> the errors of the application (null or none: takes them away).</summary>
        public static void SetErrors(Control control, IEnumerable<object> errors)
        {
            if (control == null) throw new ArgumentNullException(nameof(control));
            control.Validation.Touched = true;   // given on purpose: shown at once
            control.Validation.Set(Own, errors);
        }

        /// <summary>Takes every error of <paramref name="control"/> away (those of its bindings and its own come back when they are checked again).</summary>
        public static void ClearErrors(Control control)
        {
            if (control == null) throw new ArgumentNullException(nameof(control));
            if (control.ValidationOrNull != null) control.ValidationOrNull.Clear();
        }

        /// <summary>The text of an error: an exception's message, a validation result's, or its ToString().</summary>
        internal static string MessageOf(object error)
        {
            var exception = error as Exception;
            if (exception != null) return exception.Message;
            var result = error as System.ComponentModel.DataAnnotations.ValidationResult;
            if (result != null) return result.ErrorMessage;
            return error == null ? "" : error.ToString();
        }

        /// <summary>The message of a value refused that says what stays: "Not a number: it stays 1200".</summary>
        internal static string Kept(string why, string kept)
        {
            return string.IsNullOrEmpty(kept) ? Localization.Format("{0}: it stays empty", why) : Localization.Format("{0}: it stays {1}", why, kept);
        }

        /// <summary>Why a text did not convert to <paramref name="type"/>: "Not a number", "Not a date"...</summary>
        internal static string NotA(Type type)
        {
            Type t = type == null ? null : Nullable.GetUnderlyingType(type) ?? type;
            if (t == null) return Localization.Get("Not a valid value");
            if (t == typeof(DateTime) || t == typeof(DateTimeOffset)) return Localization.Get("Not a date");
            if (t == typeof(TimeSpan)) return Localization.Get("Not a time");
            if (t == typeof(bool)) return Localization.Get("Not true or false");
            if (t.IsEnum) return Localization.Get("Not one of the options");
            switch (Type.GetTypeCode(t))
            {
                case TypeCode.Byte: case TypeCode.SByte: case TypeCode.Int16: case TypeCode.UInt16: case TypeCode.Int32: case TypeCode.UInt32:
                case TypeCode.Int64: case TypeCode.UInt64:
                    return Localization.Get("Not a whole number");
                case TypeCode.Single: case TypeCode.Double: case TypeCode.Decimal:
                    return Localization.Get("Not a number");
            }
            return Localization.Get("Not a valid value");
        }
    }

    /// <summary>The errors of a control, by origin: each binding, the control itself, the application.</summary>
    internal sealed class ValidationState
    {
        private readonly Control owner;
        private readonly List<KeyValuePair<object, List<object>>> slots = new List<KeyValuePair<object, List<object>>>();

        public ValidationState(Control owner) { this.owner = owner; }

        /// <summary>
        /// The user has been in the control and left it, or the whole form was checked: its errors show. Before, an empty
        /// field shows none, and the control's own checks (a pattern) wait.
        /// </summary>
        public bool Touched
        {
            get { return touched; }
            set { if (touched == value) return; touched = value; owner.OnErrorsChanged(); }
        }
        private bool touched;

        public IEnumerable<object> Errors { get { return slots.SelectMany(s => s.Value); } }

        // its own checks (a pattern) while it is typed: shown once it was left after the edit, or at each letter once one showed
        private bool editedSinceLeft, ownShownOnce;

        /// <summary>The text was edited in the control (its own checks wait until it is left, unless one already showed).</summary>
        public void Edited() { if (owner.IsFocused) editedSinceLeft = true; }

        /// <summary>The control was left: its own checks show.</summary>
        public void Left()
        {
            bool changed = editedSinceLeft || !touched;
            editedSinceLeft = false;
            touched = true;
            if (owner.OwnChecks != null && Of(owner.OwnChecks).Any()) ownShownOnce = true;   // shown: the next letters show theirs at once
            if (changed) owner.OnErrorsChanged();
        }

        private bool OwnShown { get { return touched && (!editedSinceLeft || ownShownOnce); } }

        public bool HasErrors { get { return slots.Any(s => s.Value.Count > 0); } }

        /// <summary>The errors of one origin, replaced (null or none: none).</summary>
        public void Set(object slot, IEnumerable<object> errors)
        {
            List<object> now = errors == null ? new List<object>() : errors.Where(e => e != null && !(e is string && ((string)e).Length == 0)).ToList();
            int at = slots.FindIndex(s => ReferenceEquals(s.Key, slot));
            if (at >= 0 && slots[at].Value.SequenceEqual(now)) return;
            if (at < 0 && now.Count == 0) return;
            if (at >= 0) slots.RemoveAt(at);
            if (now.Count > 0) slots.Insert(at >= 0 ? at : slots.Count, new KeyValuePair<object, List<object>>(slot, now));
            owner.OnErrorsChanged();
        }

        public IEnumerable<object> Of(object slot)
        {
            int at = slots.FindIndex(s => ReferenceEquals(s.Key, slot));
            return at < 0 ? Enumerable.Empty<object>() : slots[at].Value;
        }

        public void Clear()
        {
            if (slots.Count == 0) return;
            slots.Clear();
            owner.OnErrorsChanged();
        }

        /// <summary>The messages the control shows now: none for an empty field not touched, its own checks once touched.</summary>
        public List<string> Shown
        {
            get
            {
                if (!touched && owner.IsEmptyForValidation) return new List<string>();
                bool own = OwnShown;
                List<string> shown = slots.Where(s => own || !ReferenceEquals(s.Key, owner.OwnChecks)).SelectMany(s => s.Value)
                    .Select(DataValidationErrors.MessageOf).Where(m => !string.IsNullOrEmpty(m)).Distinct().ToList();
                return shown;
            }
        }

        /// <summary>Its own errors (a pattern) were set: once one shows, the next letters show theirs at once; valid again, they wait again.</summary>
        public void OwnChecked(bool any)
        {
            if (!any) ownShownOnce = false;
            else if (OwnShown) ownShownOnce = true;
        }
    }

    /// <summary>Draws the errors of controls and cells: the border, the message below, the icon and the tip.</summary>
    internal static class ValidationPainter
    {
        public const float MessageSize = 12;
        private const float Gap = 3;

        public static Color ErrorColor(Figure figure)
        {
            Theme theme = figure != null ? figure.Theme : null;
            return theme != null ? theme.Error : new Color(196, 43, 28);
        }

        /// <summary>The lines of <paramref name="text"/> within <paramref name="width"/> (a word too long is cut where it must be).</summary>
        public static List<string> Wrap(string text, SKPaint paint, float width)
        {
            var lines = new List<string>();
            foreach (string paragraph in (text ?? "").Replace("\r", "").Split('\n'))
            {
                string line = "";
                foreach (string word in paragraph.Split(' '))
                {
                    string tried = line.Length == 0 ? word : line + " " + word;
                    if (paint.MeasureText(tried) <= width || line.Length == 0 && paint.MeasureText(word) <= width) { line = tried; continue; }
                    if (line.Length > 0) lines.Add(line);
                    line = word;
                    // a word wider than the room: cut it
                    while (line.Length > 1 && paint.MeasureText(line) > width)
                    {
                        int n = line.Length - 1;
                        while (n > 1 && paint.MeasureText(line.Substring(0, n)) > width) n--;
                        lines.Add(line.Substring(0, n));
                        line = line.Substring(n);
                    }
                }
                lines.Add(line);
            }
            return lines;
        }

        private static SKPaint MessagePaint(Control control, Color color)
        {
            return ControlPainter.Text(control.ErrorFontName, MessageSize, false, color);
        }

        /// <summary>The height the messages of a control take below it, at its width (0: none shown below).</summary>
        public static float BandHeight(Control control, float width)
        {
            if (control.ErrorDisplay != ErrorDisplay.BelowField || control.ValidationOrNull == null || width < 4) return 0;
            List<string> shown = control.ValidationOrNull.Shown;
            if (shown.Count == 0) return 0;
            using (SKPaint paint = MessagePaint(control, new Color(0, 0, 0)))
            {
                SKFontMetrics m = paint.FontMetrics;
                float line = m.Descent - m.Ascent + 1;
                int lines = shown.Sum(s => Wrap(s, paint, width).Count);
                return (float)Math.Ceiling(Gap + lines * line + 2);
            }
        }

        /// <summary>The border of a control with errors, and its message below it or its icon (drawn after the control).</summary>
        public static void DrawField(SKCanvas canvas, Control control, PixelRect box, float band)
        {
            List<string> shown = control.ValidationOrNull == null ? null : control.ValidationOrNull.Shown;
            if (shown == null || shown.Count == 0) return;
            Color red = ErrorColor(control.Figure);
            float radius = control.ErrorCornerRadius;
            float label = Math.Min(control.ErrorLabelRoom, box.Width - 1);   // around the box only, as its own border: not its label
            box = new PixelRect(box.Left + label, box.Right, box.Bottom, box.Top);
            SKRect border = new SKRect(box.Left + 0.75f, box.Top + 0.75f, box.Right - 0.75f, box.Bottom - 0.75f);
            using (SKPaint line = ControlPainter.Stroke(red, 1.5f)) canvas.DrawRoundRect(border, radius, radius, line);
            if (control.ErrorsInTip)
            {
                DrawIcon(canvas, IconRect(box, control.ErrorIconAtLeft), red);
                return;
            }
            using (SKPaint paint = MessagePaint(control, red))
            {
                SKFontMetrics m = paint.FontMetrics;
                float y = box.Bottom + Gap - m.Ascent, line = m.Descent - m.Ascent + 1, end = box.Bottom + band + 0.5f;
                foreach (string message in shown)
                    foreach (string text in Wrap(message, paint, box.Width))
                    {
                        if (y + m.Descent > end) return;   // never past the room it was given
                        canvas.DrawText(text, box.Left, y, paint);
                        y += line;
                    }
            }
        }

        /// <summary>Where the icon of a field or a cell goes: at its left (its text at the right) or at its right.</summary>
        public static SKRect IconRect(PixelRect box, bool atLeft)
        {
            float size = Math.Min(14, Math.Max(8, box.Height - 8));
            float x = atLeft ? box.Left + 6 : box.Right - 6 - size;
            return SKRect.Create(x, (box.Top + box.Bottom) / 2 - size / 2, size, size);
        }

        /// <summary>The icon of an error: a red disc with an exclamation mark.</summary>
        public static void DrawIcon(SKCanvas canvas, SKRect r, Color red)
        {
            using (SKPaint fill = ControlPainter.Fill(red)) canvas.DrawOval(r, fill);
            float cx = r.MidX, w = Math.Max(1.4f, r.Width / 8);
            using (SKPaint white = ControlPainter.Fill(new Color(255, 255, 255)))
            {
                canvas.DrawRoundRect(SKRect.Create(cx - w / 2, r.Top + r.Height * 0.22f, w, r.Height * 0.38f), w / 2, w / 2, white);
                canvas.DrawOval(new SKPoint(cx, r.Top + r.Height * 0.75f), new SKSize(w * 0.65f, w * 0.65f), white);
            }
        }

        /// <summary>
        /// The tip to show now, if any: the control (or the cell of a list) with the keyboard first, else the one under the
        /// pointer, whose errors show as a tip. False when none.
        /// </summary>
        public static bool TipNow(Figure figure, out PixelRect target, out List<string> messages, out string font, out object key)
        {
            target = default(PixelRect);
            messages = null;
            font = null;
            key = null;
            if (figure == null || figure.ErrorElements.Count == 0) return false;
            ScottPlot.Pixel mouse = figure.Input.LastMousePixel;
            Control best = null;
            int rank = 0;
            foreach (Control c in figure.ErrorElements)
            {
                if (c.Figure != figure || !c.IsVisible) continue;
                // only those that show a tip: a list (its cells), or a field whose errors are in a tip
                bool tips = c is ItemsControl || (c.ErrorsInTip && c.ValidationOrNull != null && c.ValidationOrNull.Shown.Count > 0);
                if (!tips) continue;
                int r = c.IsFocused ? 2 : c.LastRect.Contains(mouse.X, mouse.Y) ? 1 : 0;
                if (r > rank) { rank = r; best = c; }
            }
            if (best == null) return false;
            var list = best as ItemsControl;
            if (list != null)
            {
                object cell;
                if (!list.CellErrorTip(best.IsFocused && !best.LastRect.Contains(mouse.X, mouse.Y), mouse, out target, out messages, out cell)) return false;
                font = list.ErrorFontName;
                key = cell;
                return true;
            }
            if (!best.ErrorsInTip || best.ValidationOrNull == null) return false;
            messages = best.ValidationOrNull.Shown;
            if (messages.Count == 0) return false;
            target = best.LastRect;
            font = best.ErrorFontName;
            key = best;
            return true;
        }

        /// <summary>The tip of the figure's errors over everything drawn (a host's frame, a region of it).</summary>
        public static void DrawTips(SKCanvas canvas, Figure figure)
        {
            PixelRect target;
            List<string> messages;
            string font;
            object key;
            if (!TipNow(figure, out target, out messages, out font, out key)) return;
            float width = figure.LastWidth > 0 ? figure.LastWidth : figure.Input.Width, height = figure.LastHeight > 0 ? figure.LastHeight : figure.Input.Height;
            DrawTip(canvas, figure, target, messages, font, width, height);
        }

        /// <summary>
        /// The tip of an error by <paramref name="target"/> (the field or the cell): below it, else above, inside the figure, never over it.
        /// </summary>
        public static void DrawTip(SKCanvas canvas, Figure figure, PixelRect target, IList<string> messages, string fontName, float width, float height)
        {
            if (messages == null || messages.Count == 0) return;
            Color red = ErrorColor(figure);
            bool dark = figure != null && figure.Theme != null && figure.Theme.IsDark;
            Color back = dark ? new Color(45, 45, 45) : new Color(255, 255, 255), ink = dark ? new Color(240, 240, 240) : new Color(27, 27, 27);
            using (SKPaint paint = ControlPainter.Text(fontName, MessageSize, false, ink))
            {
                float room = Math.Max(80, Math.Min(320, width - 16));
                var lines = messages.SelectMany(m => Wrap(m, paint, room - 20)).ToList();
                SKFontMetrics fm = paint.FontMetrics;
                float line = fm.Descent - fm.Ascent + 1;
                float w = Math.Min(room, lines.Max(l => paint.MeasureText(l)) + 20), h = lines.Count * line + 10;
                float x = Math.Max(4, Math.Min(target.Left, width - w - 4));
                float y = target.Bottom + 4;
                if (y + h > height - 4) y = target.Top - 4 - h;   // no room below: above, never over the field
                if (y < 4) y = Math.Max(4, Math.Min(height - h - 4, target.Bottom + 4));
                var r = SKRect.Create(x, y, w, h);
                using (var shadow = new SKPaint { Color = new SKColor(0, 0, 0, 40), IsAntialias = true, MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 3) })
                    canvas.DrawRoundRect(SKRect.Create(x + 1, y + 2, w, h), 5, 5, shadow);
                using (SKPaint fill = ControlPainter.Fill(back)) canvas.DrawRoundRect(r, 5, 5, fill);
                using (SKPaint edge = ControlPainter.Stroke(dark ? new Color(80, 80, 80) : new Color(214, 214, 214), 1)) canvas.DrawRoundRect(r, 5, 5, edge);
                using (SKPaint bar = ControlPainter.Fill(red)) canvas.DrawRoundRect(SKRect.Create(x, y, 3, h), 1.5f, 1.5f, bar);
                float ty = y + 5 - fm.Ascent;
                foreach (string l in lines) { canvas.DrawText(l, x + 12, ty, paint); ty += line; }
            }
        }
    }
}
