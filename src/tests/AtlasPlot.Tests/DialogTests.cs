using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using Xunit;

namespace AtlasPlot.Tests
{
    /// <summary>A dialog under the keyboard: Enter in one of its text fields presses its default button.</summary>
    public class DialogTests
    {
        private static void Draw(Figure figure) { figure.GetImage(400, 300, 1).Dispose(); }

        private static Dialog WithBox(Figure figure, out TextBox box)
        {
            box = new TextBox("name");
            var dialog = new Dialog("Name", null, "OK", "Cancel") { Content = box };
            dialog.Show(figure);
            Draw(figure);
            box.Focus();
            return dialog;
        }

        [Fact]
        public void Enter_in_a_text_field_presses_the_default_button()
        {
            var figure = new Figure();
            Dialog dialog = WithBox(figure, out TextBox box);
            figure.Input.Process(new KeyDown(Key.Enter));
            Assert.False(dialog.IsOpen);
            Assert.Equal("OK", dialog.Result);
        }

        [Fact]
        public void A_field_that_handles_Enter_keeps_the_dialog_open()
        {
            var figure = new Figure();
            Dialog dialog = WithBox(figure, out TextBox box);
            int submitted = 0;
            box.Submitted += (s, e) => submitted++;
            figure.Input.Process(new KeyDown(Key.Enter));
            Assert.Equal(1, submitted);
            Assert.True(dialog.IsOpen);
        }

        [Fact]
        public void Enter_from_the_native_box_presses_the_default_button()
        {
            var figure = new Figure();
            Dialog dialog = WithBox(figure, out TextBox box);
            box.RaiseSubmitted();   // what the text box of Windows does on Enter
            Assert.False(dialog.IsOpen);
            Assert.Equal("OK", dialog.Result);
        }

        [Fact]
        public void Enter_in_a_field_outside_a_dialog_only_submits()
        {
            var figure = new Figure();
            var box = new TextBox("a");
            figure.Content = box;
            Draw(figure);
            box.Focus();
            int submitted = 0;
            box.Submitted += (s, e) => submitted++;
            figure.Input.Process(new KeyDown(Key.Enter));
            Assert.Equal(1, submitted);
            Assert.NotNull(box.Figure);
        }
    }
}
