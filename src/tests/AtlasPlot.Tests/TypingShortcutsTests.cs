using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using Xunit;

namespace AtlasPlot.Tests
{
    /// <summary>The shortcuts of the commands while a field is typed in: which keys the field keeps, and what is written first.</summary>
    public class TypingShortcutsTests
    {
        public sealed class Note : INotifyPropertyChanged
        {
            private string title = "";
            public string Title { get { return title; } set { title = value; Changed(); } }
            public event PropertyChangedEventHandler PropertyChanged;
            private void Changed([CallerMemberName] string name = null) { if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs(name)); }
        }

        private sealed class Keyboard
        {
            private readonly Figure figure;
            public Keyboard(Figure figure) { this.figure = figure; }
            public void Press(Key key, params Key[] held)
            {
                foreach (Key h in held) figure.Input.Process(new KeyDown(h));
                figure.Input.Process(new KeyDown(key));
                figure.Input.Process(new KeyUp(key));
                for (int i = held.Length - 1; i >= 0; i--) figure.Input.Process(new KeyUp(held[i]));
            }
        }

        private static readonly Key S = Key.Character('S');

        [Fact]
        public void A_command_runs_from_a_field_being_typed_in_with_what_was_typed_written_first()
        {
            var note = new Note();
            var runs = new List<string>();
            var save = new FigureCommand("Save", () => runs.Add("save:" + note.Title)) { Shortcut = "Ctrl+S" };
            var copy = new FigureCommand("Copy", () => runs.Add("copy")) { Shortcut = "Ctrl+C" };
            var help = new FigureCommand("Help", () => runs.Add("help")) { Shortcut = "F1" };
            var euro = new FigureCommand("Euro", () => runs.Add("euro")) { Shortcut = "Ctrl+Alt+E" };
            var plain = new FigureCommand("Plain", () => runs.Add("plain")) { Shortcut = "S" };
            var figure = new Figure();
            float top = 0;
            foreach (FigureCommand c in new[] { save, copy, help, euro, plain })
            {
                figure.Add(new Button { Command = c }, new PixelPlacement(new ScottPlot.PixelRect(250, 350, top + 25, top)));
                top += 30;
            }
            var title = new TextBox();
            title.Bind("Text", new Binding("Title") { Source = note, Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus });
            figure.Add(title, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 30, 0)));
            figure.Layout(400, 300);
            title.Focus();
            figure.Input.Process(new TextInput("Draft"));
            Assert.Equal("", note.Title);                              // written on leaving the field, not yet
            var keys = new Keyboard(figure);
            keys.Press(S, Key.Control);
            Assert.Equal(new[] { "save:Draft" }, runs.ToArray());      // what is on the screen saved
            Assert.True(title.IsFocused);
            Assert.Equal(5, title.CaretIndex);                         // the field keeps the keyboard and the caret
            keys.Press(Key.Character('C'), Key.Control);               // the field's own key, even with nothing selected
            keys.Press(Key.Character('E'), Key.Control, Key.Alt);      // AltGr: a character
            keys.Press(S);                                             // no Ctrl nor Alt: text
            Assert.Equal(new[] { "save:Draft" }, runs.ToArray());
            keys.Press(new Key("F1"));
            Assert.Equal(new[] { "save:Draft", "help" }, runs.ToArray());
        }

        [Fact]
        public void A_ribbon_command_runs_from_a_field_too()
        {
            int saved = 0;
            var figure = new Figure();
            var ribbon = new Ribbon();
            ribbon.AddTab("Home").AddGroup("File").AddLarge(new FigureCommand("Save", () => saved++) { Shortcut = "Ctrl+S" });
            figure.Add(ribbon, DockPlacement.Top);
            var box = new TextBox();
            figure.Add(box, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 200, 170)));
            figure.Layout(640, 400);
            box.Focus();
            new Keyboard(figure).Press(S, Key.Control);
            Assert.Equal(1, saved);
        }

        public sealed class Row
        {
            public string Name { get; set; }
        }

        [Fact]
        public void A_cell_being_edited_gives_its_text_to_the_object_and_stays_open()
        {
            var rows = new List<Row> { new Row { Name = "old" } };
            string seen = null;
            var save = new FigureCommand("Save", () => seen = rows[0].Name) { Shortcut = "Ctrl+S" };
            var figure = new Figure();
            figure.Add(new Button { Command = save }, new PixelPlacement(new ScottPlot.PixelRect(300, 380, 30, 0)));
            var grid = new DataGrid(new DataGridColumn("Name") { Binding = new Binding("Name") });
            grid.ItemsSource = rows;
            figure.Add(grid, new PixelPlacement(new ScottPlot.PixelRect(0, 280, 200, 0)));
            figure.Layout(400, 300);
            grid.BeginEdit(grid.Items[0], 0);
            figure.Input.Process(new KeyDown(Key.End));
            figure.Input.Process(new TextInput("er"));
            new Keyboard(figure).Press(S, Key.Control);
            Assert.Equal("older", seen);
            Assert.True(grid.IsEditing);
        }

        [Fact]
        public void The_system_text_box_passes_the_shortcuts_it_does_not_keep()
        {
            int saved = 0, copied = 0;
            var note = new Note();
            var figure = new Figure();
            figure.Add(new Button { Command = new FigureCommand("Save", () => saved++) { Shortcut = "Ctrl+S" } }, new PixelPlacement(new ScottPlot.PixelRect(250, 350, 30, 0)));
            figure.Add(new Button { Command = new FigureCommand("Copy", () => copied++) { Shortcut = "Ctrl+C" } }, new PixelPlacement(new ScottPlot.PixelRect(250, 350, 70, 40)));
            var host = new FigureHost(figure);
            TextEditSession session = null;
            host.TextEditStarted += (s, e) => session = e;
            var box = figure.Add(new TextBox(), new PixelPlacement(new ScottPlot.PixelRect(10, 210, 40, 10)));
            box.Bind("Text", new Binding("Title") { Source = note, Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus });
            figure.Layout(400, 300);
            box.Focus();
            host.SyncTextEditing();
            Assert.NotNull(session);
            session.SetText("typed");
            MethodInfo shortcut = typeof(TextEditSession).GetMethod("Shortcut");
            Assert.NotNull(shortcut);                                  // the native boxes of Windows Forms, Avalonia and Blazor call it
            Assert.False((bool)shortcut.Invoke(session, new object[] { Key.Character('C'), Modifiers.Control }));   // the box keeps Ctrl+C
            Assert.True((bool)shortcut.Invoke(session, new object[] { S, Modifiers.Control }));
            Assert.Equal(1, saved);
            Assert.Equal(0, copied);
            Assert.Equal("typed", note.Title);
            Assert.True(session.IsActive);
        }
    }
}
