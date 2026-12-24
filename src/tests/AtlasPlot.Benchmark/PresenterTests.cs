// A figure inside another (FigurePresenter), at any scale: its controls take the mouse and the keys where they are seen.
// The exit code is the number of failures.
using System;
using System.Linq;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using SkiaSharp;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Benchmark
{
    internal static class PresenterTests
    {
        private static int failed;

        public static int Run()
        {
            Test("clicks at 100%, 150% and 75%, one after the other", Clicks);
            Test("a list opens and an option is chosen", List);
            Test("a drag goes on outside", Drag);
            Test("typing and Tab", Keys);
            Test("an animation asks for frames until it ends", Animation);
            Console.WriteLine(failed == 0 ? "presenter: all passed" : "presenter: " + failed + " failed");
            return failed;
        }

        private static void Test(string name, Action<Window> test)
        {
            try { test(new Window()); Console.WriteLine("ok    " + name); }
            catch (Exception ex) { failed++; Console.WriteLine("FAIL  " + name + ": " + ex); }
        }

        private static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

        // a 600 x 400 figure with a window in it, 20 pixels in, and a slider under it
        private sealed class Window
        {
            public readonly Figure Outer = new Figure(), Inner = new Figure();
            public readonly FigureHost Host;
            public readonly FigurePresenter Screen;
            public readonly Button Button = new Button("Count");
            public readonly ComboBox Box = new ComboBox("One", "Two", "Three") { SelectedIndex = 0 };
            public readonly Slider Slider = new Slider(null, 0, 100, 0);
            public readonly TextBox Text = new TextBox();
            public readonly ToggleSwitch Switch = new ToggleSwitch("On");
            public int Count, Frames;

            public Window()
            {
                var panel = Inner.Add(new StackPanel { Spacing = 6 }, new PixelPlacement(new PixelRect(10, 210, 240, 10)));
                foreach (FigureElement e in new FigureElement[] { Button, Box, Slider, Text, Switch }) panel.Children.Add(e);
                Button.Click += (s, e) => Count++;
                Screen = Outer.Add(new FigurePresenter(Inner), new PixelPlacement(new PixelRect(20, 580, 380, 20)));
                Host = new FigureHost(Outer);
                Host.SetSize(600, 400);
                Host.RedrawRequested += (s, e) => Frames++;
                Draw();
            }

            public void Draw()
            {
                Host.PrepareFrame();
                using (SKSurface surface = SKSurface.Create(new SKImageInfo(600, 400))) Skia.SkiaBackend.Render(Outer, surface.Canvas, 600, 400);
            }

            // where a pixel of the window's figure is seen
            public Pixel At(PixelRect r)
            {
                return new Pixel(Screen.LastRect.Left + (r.Left + r.Right) / 2 * Screen.DpiScale, Screen.LastRect.Top + (r.Top + r.Bottom) / 2 * Screen.DpiScale);
            }

            public void Click(PixelRect r)
            {
                Pixel p = At(r);
                Host.Send(new MouseMove(p));
                Host.Send(new LeftMouseDown(p));
                Host.Send(new LeftMouseUp(p));
                Draw();
            }
        }

        private static void Clicks(Window w)
        {
            int clicks = 0;
            foreach (float scale in new[] { 1, 1.5f, 0.75f })
            {
                w.Screen.DpiScale = scale;
                w.Draw();
                int before = w.Frames;
                w.Click(w.Button.LastRect);
                Check(w.Count == ++clicks, "at " + scale + " the button was clicked " + w.Count + " times, not " + clicks);
                Check(w.Frames > before, "no frame asked for at " + scale);
            }
        }

        private static void List(Window w)
        {
            w.Screen.DpiScale = 1.5f;
            w.Draw();
            w.Click(w.Box.LastRect);
            ContextMenu menu = w.Inner.Elements.OfType<ContextMenu>().FirstOrDefault();
            Check(menu != null, "not open");
            w.Click(menu.ItemRect("Three"));
            Check(w.Box.SelectedItem == "Three" && !w.Box.IsDropDownOpen, "chosen: " + w.Box.SelectedItem);
        }

        private static void Drag(Window w)
        {
            w.Screen.DpiScale = 1.5f;
            w.Draw();
            w.Host.Send(new LeftMouseDown(w.At(w.Slider.LastRect)));
            w.Host.Send(new MouseMove(new Pixel(598, 395)));
            w.Host.Send(new LeftMouseUp(new Pixel(598, 395)));
            Check(w.Slider.Value == 100, "slider at " + w.Slider.Value);
            w.Host.Send(new MouseMove(new Pixel(60, 60)));
            Check(w.Slider.Value == 100, "still dragged: " + w.Slider.Value);
        }

        private static void Keys(Window w)
        {
            w.Screen.DpiScale = 1.25f;
            w.Draw();
            w.Click(w.Text.LastRect);
            w.Host.Send(new KeyDown(new Key("A")));
            w.Host.Send(new TextInput("a"));
            Check(w.Text.Text == "a", "typed: " + w.Text.Text);
            w.Click(w.Button.LastRect);
            Check(w.Button.IsFocused && w.Screen.IsFocused, "the button has not the keyboard");
            w.Host.Send(new KeyDown(new Key("Tab")));
            Check(w.Box.IsFocused, "Tab did not go to the next control");
        }

        private static void Animation(Window w)
        {
            w.Click(w.Switch.LastRect);
            Check(w.Switch.IsChecked == true, "not on");
            int frames = 0;
            for (int i = 0; i < 200; i++)
            {
                int before = w.Frames;
                w.Host.Tick();
                if (w.Frames > before) { frames++; w.Draw(); }
                System.Threading.Thread.Sleep(5);
            }
            Check(frames > 3 && frames < 150, frames + " frames in a second");
        }
    }
}
