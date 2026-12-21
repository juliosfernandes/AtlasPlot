using System;

namespace AtlasPlot.Interactivity
{
    /// <summary>
    /// Where the text controls of a figure copy to and paste from. The controls that show figures set the system's
    /// clipboard on <see cref="UserInputProcessor.Clipboard"/>; without one the text stays inside the figure.
    /// </summary>
    public interface IFigureClipboard
    {
        /// <summary>Puts <paramref name="text"/> on the clipboard.</summary>
        void SetText(string text);

        /// <summary>Reads the clipboard's text and gives it to <paramref name="received"/>, now or later (a browser asks the user first); not called when there is none.</summary>
        void GetText(Action<string> received);
    }

    /// <summary>A clipboard of the figure's own, when no control gave one.</summary>
    internal sealed class MemoryClipboard : IFigureClipboard
    {
        private string text;

        public void SetText(string text) { this.text = text; }

        public void GetText(Action<string> received) { if (!string.IsNullOrEmpty(text)) received(text); }
    }

    /// <summary>
    /// The system's clipboard, given by a control as two functions. What is read arrives under the host's lock, and the
    /// figure is drawn again.
    /// </summary>
    internal sealed class HostClipboard : IFigureClipboard
    {
        private readonly FigureHost host;
        private readonly Action<string> copy;
        private readonly Action<Action<string>> paste;

        public HostClipboard(FigureHost host, Action<string> copy, Action<Action<string>> paste)
        {
            this.host = host;
            this.copy = copy;
            this.paste = paste;
        }

        public void SetText(string text) { copy(text ?? ""); }

        public void GetText(Action<string> received)
        {
            paste(text =>
            {
                if (string.IsNullOrEmpty(text)) return;
                lock (host.Sync) received(text);
                host.RequestRedraw();
            });
        }
    }
}
