using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Automation;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using Xunit;

namespace AtlasPlot.Tests
{
    /// <summary>What a screen reader is told of a figure.</summary>
    public class AutomationTests
    {
        private static FigureHost Host(params FigureElement[] elements)
        {
            var figure = new Figure();
            for (int i = 0; i < elements.Length; i++) figure.Add(elements[i], new PixelPlacement(new ScottPlot.PixelRect(10, 210, 50 + 60 * i, 10 + 60 * i)));
            figure.Layout(600, 800);
            return new FigureHost(figure);
        }

        private static AutomationPeer Peer(FigureElement element) { return Host(element).Automation.Peers().Single(); }

        [Fact]
        public void Controls_say_what_they_are()
        {
            AutomationPeer slider = Peer(new Slider("Gain", 0, 10, 4) { ValueFormat = "0.0" });
            Assert.Equal(AutomationControlType.Slider, slider.GetAutomationControlType());
            Assert.Equal("Gain", slider.GetName());
            Assert.Equal(4.0.ToString("0.0"), slider.GetValue());
            Assert.Equal("Name", Peer(new TextBox("Name", "x")).GetName());
            Assert.Equal("2 cm", Peer(new NumericUpDown("Width", 2) { Unit = "cm" }).GetValue());
            Assert.Equal("Save the file", Peer(new Button { ToolTip = "Save the file" }).GetName());   // one that shows only an icon
            Assert.Equal("Grid, check box, on", AutomationTree.Read(Peer(new CheckBox("Grid", true))));
            Assert.Equal("Go, button, unavailable", AutomationTree.Read(Peer(new Button("Go") { IsEnabled = false })));
        }

        [Fact]
        public void A_name_given_goes_before_the_text()
        {
            var button = new Button("+");
            AutomationProperties.SetName(button, "Zoom in");
            AutomationProperties.SetHelpText(button, "Twice as large");
            Assert.Equal("Zoom in, button, Twice as large", AutomationTree.Read(Peer(button)));
        }

        [Fact]
        public void An_axes_tells_its_limits_and_data()
        {
            var axes = new Axes2D();
            axes.Plot.Title("Speed");
            axes.Plot.XLabel("time [s]");
            axes.Plot.Add.Scatter(new[] { 0.0, 10 }, new[] { 1.0, 2 }).LegendText = "car";
            axes.Plot.Axes.SetLimits(0, 10, 1, 2);
            AutomationPeer peer = Peer(axes);
            Assert.Equal("Speed", peer.GetName());
            Assert.Equal("X, time [s]: 0 to 10. Y: 1 to 2. 1 data set: car.", peer.GetHelpText());
            var solid = new Axes3D();
            Assert.Equal("3D chart", Peer(solid).GetName());
            Assert.Contains("no data", solid.AutomationPeer.GetHelpText());
        }

        [Fact]
        public void A_reader_can_press_flip_and_set()
        {
            int clicks = 0;
            var button = new Button("Go");
            button.Click += (s, e) => clicks++;
            var check = new CheckBox("Grid");
            var slider = new Slider("Gain", 0, 10, 4);
            var off = new Button("Off") { IsEnabled = false };
            FigureHost host = Host(button, check, slider, off);
            IReadOnlyList<AutomationPeer> peers = host.Automation.Peers();
            Assert.True(peers[0].Invoke() && peers[1].Invoke() && peers[2].SetValue("7"));
            Assert.False(peers[2].Invoke());
            Assert.False(peers[2].SetValue("much"));
            Assert.False(peers[3].Invoke());
            Assert.True(clicks == 1 && check.IsChecked == true && slider.Value == 7);
        }

        [Fact]
        public void The_options_and_buttons_inside_a_control_are_told_too()
        {
            var group = new RadioGroup("Red", "Green") { SelectedIndex = 0 };
            int ran = 0;
            var ribbon = new Ribbon();
            var tab = new RibbonTab("Home");
            ribbon.Tabs.Add(tab);
            tab.AddGroup("File").AddLarge(new FigureCommand("Open", () => ran++));
            FigureHost host = Host(group, ribbon);
            IReadOnlyList<AutomationPeer> options = host.Automation.Peers()[0].GetChildren();
            Assert.Equal("Red,Green", string.Join(",", options.Select(o => o.GetName())));
            Assert.True(options[1].Invoke() && group.SelectedIndex == 1 && options[1].GetIsChecked() == true && options[0].GetIsChecked() == false);
            AutomationPeer open = host.Automation.Flat().Single(p => p.GetName() == "Open");
            Assert.True(open.Invoke() && ran == 1);
        }

        [Fact]
        public void The_focus_values_and_messages_are_told_as_they_change()
        {
            var a = new Slider("A", 0, 10, 1);
            var b = new Button("B");
            FigureHost host = Host(a, b);
            var said = new List<string>();
            host.Automation.FocusChanged += p => said.Add("focus " + (p == null ? "none" : p.GetName()));
            host.Automation.ValueChanged += p => said.Add("value " + p.GetValue());
            host.Automation.Announced += said.Add;
            host.Automation.Watch();
            a.Focus();
            host.Automation.Watch();
            host.Automation.Watch();
            a.Value = 3;
            host.Automation.Watch();
            b.Focus();
            host.Automation.Watch();
            host.Figure.Toasts().Show("Saved");
            host.Automation.Watch();
            host.Automation.Watch();
            Assert.Equal("focus A|value " + a.AutomationPeer.GetValue() + "|focus B|Saved", string.Join("|", said));
        }

        private sealed class Lamp : FigureElement
        {
            private sealed class LampPeer : AutomationPeer
            {
                public LampPeer(FigureElement owner) : base(owner) { }
                public override AutomationControlType GetAutomationControlType() { return AutomationControlType.StatusBar; }
                protected override string GetNameCore() { return "Lamp"; }
                public override string GetValue() { return "green"; }
            }

            public bool Told = true;
            protected override AutomationPeer OnCreateAutomationPeer() { return Told ? new LampPeer(this) : base.OnCreateAutomationPeer(); }
        }

        [Fact]
        public void An_element_of_ones_own_is_told_when_it_says_what_it_is()
        {
            Assert.Equal("Lamp, status bar, green", AutomationTree.Read(Peer(new Lamp())));
            var silent = new Lamp { Told = false };
            Assert.Empty(Host(silent).Automation.Peers());
            AutomationProperties.SetName(silent, "Lamp");
            Assert.Equal("Lamp", new AutomationPeer(silent).GetName());
            Assert.Equal(AutomationControlType.Custom, new AutomationPeer(silent).GetAutomationControlType());
        }
    }
}
