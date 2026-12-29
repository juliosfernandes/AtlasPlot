using System.Linq;
using AtlasPlot.Automation;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using Xunit;
using Key = AtlasPlot.Interactivity.Key;

namespace AtlasPlot.Tests
{
    /// <summary>A password field: TextBox.PasswordChar and RevealPassword.</summary>
    public class PasswordTests
    {
        private sealed class Clipboard : IFigureClipboard
        {
            public string Text;

            public void SetText(string text) { Text = text; }

            public void GetText(System.Action<string> received) { if (Text != null) received(Text); }
        }

        private static void Press(Figure figure, Key key, bool ctrl = false)
        {
            if (ctrl) figure.Input.Process(new KeyDown(Key.Control));
            figure.Input.Process(new KeyDown(key));
            figure.Input.Process(new KeyUp(key));
            if (ctrl) figure.Input.Process(new KeyUp(Key.Control));
        }

        private static TextBox Field(Figure figure, string text)
        {
            var box = figure.Add(new TextBox(null, text) { PasswordChar = '*' }, new PixelPlacement(new ScottPlot.PixelRect(10, 210, 40, 10)));
            figure.Layout(400, 300);
            box.Focus();
            return box;
        }

        [Fact]
        public void A_password_is_not_copied_nor_cut_even_shown()
        {
            var figure = new Figure();
            var clipboard = new Clipboard();
            figure.Input.Clipboard = clipboard;
            var box = Field(figure, "my secret");
            foreach (bool shown in new[] { false, true })
            {
                box.RevealPassword = shown;
                Press(figure, Key.Character('A'), ctrl: true);
                Press(figure, Key.Character('C'), ctrl: true);
                Press(figure, Key.Character('X'), ctrl: true);
                Assert.Null(clipboard.Text);
                Assert.Equal("my secret", box.Text);
            }
            box.PasswordChar = '\0';   // a plain field again copies
            Press(figure, Key.Character('A'), ctrl: true);
            Press(figure, Key.Character('C'), ctrl: true);
            Assert.Equal("my secret", clipboard.Text);
        }

        [Fact]
        public void Ctrl_and_the_arrows_jump_to_the_ends_of_a_password()
        {
            var figure = new Figure();
            var box = Field(figure, "one two three");
            box.CaretIndex = 6;
            Press(figure, Key.Left, ctrl: true);
            Assert.Equal(0, box.CaretIndex);
            box.CaretIndex = 6;
            Press(figure, Key.Right, ctrl: true);
            Assert.Equal(13, box.CaretIndex);
            box.PasswordChar = '\0';
            box.CaretIndex = 6;
            Press(figure, Key.Right, ctrl: true);
            Assert.Equal(7, box.CaretIndex);   // a plain field: the end of the word
        }

        [Fact]
        public void A_screen_reader_is_not_told_a_password()
        {
            var figure = new Figure();
            var box = Field(figure, "my secret");
            var host = new FigureHost(figure);
            AutomationPeer peer = host.Automation.Peers().Single();
            Assert.True(peer.IsPassword);
            Assert.Null(peer.GetValue());
            box.RevealPassword = true;
            Assert.Null(peer.GetValue());
            box.PasswordChar = '\0';
            Assert.False(peer.IsPassword);
            Assert.Equal("my secret", peer.GetValue());
        }

        [Fact]
        public void The_native_editor_is_told_how_to_hide_the_text()
        {
            var figure = new Figure();
            var host = new FigureHost(figure);
            TextEditSession session = null;
            int changes = 0;
            host.TextEditStarted += (s, e) => { session = e; e.FieldChanged += (s2, e2) => changes++; };
            var box = Field(figure, "abc");
            host.SyncTextEditing();
            Assert.NotNull(session);
            Assert.True(session.IsPassword);
            Assert.Equal('*', session.MaskChar);
            box.RevealPassword = true;   // the eye: the native box shows the text, still a password
            Assert.True(session.IsPassword && session.RevealPassword);
            Assert.Equal('\0', session.MaskChar);
            Assert.Equal('*', session.PasswordChar);
            Assert.True(changes > 0);
            changes = 0;
            box.PasswordChar = '\0';   // no longer a password while it is edited: the box is told
            Assert.False(session.IsPassword);
            Assert.True(changes > 0);
        }
    }
}
