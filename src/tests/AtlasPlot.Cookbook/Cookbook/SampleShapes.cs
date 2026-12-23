using System;
using System.Collections.Generic;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Shapes;
using SkiaSharp;
using Color = ScottPlot.Color;
using Coordinates = ScottPlot.Coordinates;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Cookbook
{
    /// <summary>
    /// A shape of the application's own: a dial whose needle is dragged by its handle. A click inside the dial turns the
    /// needle there, a double click on its handle rounds the value, and the keys + and − change it.
    /// </summary>
    public class DialShape : Shape2D
    {
        /// <summary>A dial, for JSON and copies.</summary>
        public DialShape()
        {
            FillStyle.Color = new Color(248, 250, 252);
            LineStyle.Color = new Color(71, 85, 105);
            LabelStyle.ForeColor = new Color(51, 65, 85);
        }

        /// <summary>A dial around <paramref name="center"/>.</summary>
        public DialShape(Coordinates center, double width, double height, double value) : this()
        {
            Center = center;
            Width = width;
            Height = height;
            Value = value;
        }

        // its name in JSON
        public override string Kind { get { return "Dial"; } }

        // ---- what it keeps of its own

        private double value;

        /// <summary>What the needle shows, from 0 to 100.</summary>
        public double Value { get { return value; } set { this.value = Math.Max(0, Math.Min(100, value)); } }

        /// <summary>The color of the needle and of the arc behind it.</summary>
        public Color NeedleColor { get; set; } = new Color(220, 38, 38);

        // the same values go to JSON, to copies (Ctrl + D) and to undo
        protected override void WriteData(ShapeData data)
        {
            data.Set("value", Value);
            data.Set("needle", NeedleColor);
        }

        protected override void ReadData(ShapeData data)
        {
            Value = data.GetDouble("value", 0);
            NeedleColor = data.GetColor("needle", new Color(220, 38, 38));
        }

        // ---- how it looks: local pixels, from the center of its box, before it is turned

        protected override void AddOutline(SKPath path, float hw, float hh) { path.AddOval(new SKRect(-hw, -hh, hw, hh)); }

        protected override void DrawDetails(SKCanvas canvas, float hw, float hh)
        {
            var arc = new SKRect(-0.8f * hw, -0.8f * hh, 0.8f * hw, 0.8f * hh);
            using (var line = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = 5, IsAntialias = true })
            {
                line.Color = new SKColor(203, 213, 225);
                canvas.DrawArc(arc, 135, 270, false, line);
                line.Color = new SKColor(NeedleColor.R, NeedleColor.G, NeedleColor.B);
                canvas.DrawArc(arc, 135, (float)(2.7 * Value), false, line);
                line.StrokeWidth = 3;
                Pixel tip = Tip(hw, hh);
                canvas.DrawLine(0, 0, tip.X, tip.Y, line);
                line.Style = SKPaintStyle.Fill;
                canvas.DrawCircle(0, 0, 5, line);
            }
        }

        protected override SKRect GetTextRect(float hw, float hh) { return new SKRect(-0.5f * hw, 0.4f * hh, 0.5f * hw, 0.9f * hh); }

        // ---- the mouse and the keys

        protected override IReadOnlyList<ShapeHandle> GetHandles(float hw, float hh)
        {
            return new[] { new ShapeHandle("needle", Tip(hw, hh)) { Look = ShapeHandleLook.Diamond } };
        }

        protected override void OnHandleDragged(ShapeGesture g) { PointAt(g); }

        // a press inside the dial is a gesture of its own; near its edge the drag moves the shape, as usual
        protected override bool OnPressed(ShapeGesture g)
        {
            double x = g.Position.X / g.HalfWidth, y = g.Position.Y / g.HalfHeight;
            return IsSelected && x * x + y * y < 0.7 * 0.7;
        }

        protected override void OnDragged(ShapeGesture g) { PointAt(g); }

        protected override void OnReleased(ShapeGesture g) { PointAt(g); }

        protected override bool OnDoubleClick(ShapeGesture g)
        {
            if (g.Handle == null) return false;   // on the dial: its text, as usual
            Value = 10 * Math.Round(Value / 10);
            return true;
        }

        protected override bool OnKey(Key key, Modifiers modifiers)
        {
            if (key.Equals(Key.Character('+'))) { Value += 5; return true; }
            if (key.Equals(Key.Character('-'))) { Value -= 5; return true; }
            return false;
        }

        protected override void AddMenuItems(IList<MenuItem> items, ShapeGesture g)
        {
            items.Add(new MenuItem("Back to Zero", () => Layer.Edit(() => Value = 0)));
        }

        /// <summary>It would no longer be a dial.</summary>
        public override bool CanEditPoints { get { return false; } }

        private Pixel Tip(float hw, float hh)
        {
            double a = (135 + 2.7 * Value) * Math.PI / 180;
            return new Pixel((float)(0.62 * hw * Math.Cos(a)), (float)(0.62 * hh * Math.Sin(a)));
        }

        private void PointAt(ShapeGesture g)
        {
            double angle = Math.Atan2(g.Position.Y / g.HalfHeight, g.Position.X / g.HalfWidth) * 180 / Math.PI;
            double turned = ((angle - 135) % 360 + 360) % 360;
            if (turned > 270) turned = turned > 315 ? 0 : 270;   // between the two ends: the nearer one
            Value = turned / 2.7;
        }
    }

    /// <summary>A line that says how long it is, in the units of the axes.</summary>
    public class MeasureShape : LineShape
    {
        /// <summary>A measure, for its tool, JSON and copies.</summary>
        public MeasureShape()
        {
            StartCap = EndCap = LineCap.Arrow;
            LabelStyle.ForeColor = new Color(30, 41, 59);
        }

        public override string Kind { get { return "Measure"; } }

        /// <summary>What follows the number.</summary>
        public string Unit { get; set; } = "";

        protected override void WriteData(ShapeData data) { data.Set("unit", Unit); }

        protected override void ReadData(ShapeData data) { Unit = data.GetString("unit", ""); }

        protected override void DrawDetails(SKCanvas canvas, float hw, float hh)
        {
            double dx = End.X - Start.X, dy = End.Y - Start.Y;
            string text = Math.Sqrt(dx * dx + dy * dy).ToString("0.00") + (Unit.Length > 0 ? " " + Unit : "");
            using (var paint = new SKPaint { TextSize = LabelStyle.FontSize, TextAlign = SKTextAlign.Center, IsAntialias = true })
            {
                paint.Color = new SKColor(LabelStyle.ForeColor.R, LabelStyle.ForeColor.G, LabelStyle.ForeColor.B);
                // the canvas is turned with the line: right to left, the text would be upside down
                if (canvas.TotalMatrix.ScaleX < 0) canvas.RotateDegrees(180);
                canvas.DrawText(text, 0, -6, paint);
            }
        }
    }
}
