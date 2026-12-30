// The protocol between AtlasPlot.Designer.exe --vscode <pipe> and the code editor that shows it (an extension of VS Code).
//
// Connection
//   The editor creates a named pipe and starts AtlasPlot.Designer.exe --vscode <its name>; the exe connects to it as the
//   client. The exe writes nothing to stdout; its errors go to stderr. When the pipe closes the exe ends, closing the
//   windows of the views it tried. Both ends read and write at once: a pipe made by .NET is made overlapped
//   (PipeOptions.Asynchronous), or a read waiting holds every write back.
//
// Messages, both ways
//   4 bytes: the length of the JSON (unsigned, little-endian); 4 bytes: the length of the binary part (the same);
//   the JSON in UTF-8; the binary part. Only "frame" has a binary part. Every JSON has "type". A request has "id" (a
//   number or a string); its answer is {"type":"reply","id","ok","error"} (error: null when ok), with the fields of that
//   request when it has any. A JSON longer than 64 MB or a binary part longer than 64 MB ends the connection; a message
//   that is not valid JSON, has no type or an unknown one is answered with ok false when it has an id, else written to
//   stderr, and the exe goes on.
//
// From the editor to the exe
//   open {id, path, text?, width, height, scale}  opens the view (a designer file or its code-behind) in a figure of
//                                                 width x height pixels, scale device pixels each; with text, puts it in
//                                                 place of the file read (DesignSession.Restore). Reply: {path}, the
//                                                 designer file. One view a process: another path is refused.
//   resize {width, height, scale}                 a new size: the next frame is complete
//   refresh                                       the next frame is complete, drawn at once: a frame still waiting for
//                                                 its ack (the tab was hidden) is not waited for, and its ack, if it
//                                                 comes later, is left out
//   ack {frame}                                   the frame was shown: the next one may be drawn (an ack of another
//                                                 frame than the last sent is left out)
//   focus {focused}                               the view got or lost the keyboard; false resets the input (keys held,
//                                                 a press in progress), as a window losing the focus does
//   mouse {kind: move|down|up|leave, button, x, y, shift, ctrl, alt}
//                                                 leave: the mouse left the view (no x nor y needed)
//                                                 x and y in figure pixels (CSS pixels); button as in the browser: 0 left,
//                                                 1 middle, 2 right. Moves that follow each other in the queue: only the
//                                                 last is done.
//   wheel {x, y, delta, shift, ctrl, alt}         delta as the browser's deltaY: below 0 up, above 0 down
//   key {kind: down|up, key, shift, ctrl, alt}    key: the name of the browser's event.key ("a", "Enter", "ArrowUp",
//                                                 "F2"), turned into AtlasPlot's keys as AtlasPlot.Blazor's FigureView does;
//                                                 a key down goes to the designer's shortcuts first, then to the figure
//   text {text}                                   text typed (accents and all), for the field that has the keyboard
//   undo {id}, redo {id}                          done on the session; ok false when there is nothing to undo or redo
//   save {id}                                     the text being typed is kept first (an "edited" goes before the reply)
//   reload {id}                                   the designer file read again
//   getText {id, commit?}                         reply {text}: the designer file as it would be saved. The text being
//                                                 typed is left as it is, the field keeping the keyboard (a backup made
//                                                 while the user types); with commit true it is kept first (Save As)
//   palette                                       the palette of commands opened
//   look {theme}                                  the colors of the designer: dark or light (the editor's theme), else its own
//
// From the exe to the editor
//   hello {protocol: 1, version}                  the first message
//   frame {frame, x, y, width, height, figureWidth, figureHeight}
//                                                 in device pixels: the rectangle x, y, width, height of the whole image
//                                                 figureWidth x figureHeight that changed; the binary part is its pixels,
//                                                 RGBA (alpha premultiplied, opaque in practice) row after row, compressed
//                                                 with DeflateStream (raw deflate, fastest). One frame at a time: the next
//                                                 is drawn after its ack. A frame is sent only when pixels changed; the
//                                                 first, that of refresh and that of resize are complete.
//   state {cursor, typing, status, dirty, dialog} when one of them changes: the mouse cursor (a FigureCursor name),
//                                                 whether a field has the keyboard, the status bar, changes not saved, the
//                                                 title of the designer's dialog open on the page (null: none)
//   problems {path, problems: [{field, text, line}]}
//                                                 what the tab Problems lists, when it changes (once the view is open):
//                                                 each with its control and the line (from 1) of the designer file where
//                                                 the control is made
//   edited {what}                                 a change was made (as the history names it)
//   command {command, count}                      undo, redo or save asked by the designer (its ribbon, palette, shortcuts
//                                                 or the lists of undo and redo; count: the steps): the editor does it
//   openCode {path, line}                         a handler was made or asked for: show the code-behind at that line
//   openView {path}                               the designer asks to open another view
//   changedOnDisk                                 another program changed the designer file (once for each change)
//   refocus                                       a dialog or a window of F5 closed: the editor gives the keyboard back to the tab
//   beforeWrite {id, path}                        the code-behind or the project is about to be changed: the exe waits
//                                                 for the reply; ok false cancels the edit (as does the pipe closing)
using System;
using System.IO;
using System.Text;

namespace AtlasPlot.Designer.Server
{
    /// <summary>A message of the protocol: its JSON and its binary part (empty for all but a frame).</summary>
    internal sealed class Message
    {
        public string Json;
        public byte[] Binary;
    }

    /// <summary>The framing of the messages on a stream (see the protocol above).</summary>
    internal sealed class Channel
    {
        /// <summary>The longest JSON and binary part read: longer ends the connection.</summary>
        public const int MaxLength = 64 * 1024 * 1024;

        private readonly Stream stream;
        private readonly object writing = new object();

        public Channel(Stream stream) { this.stream = stream; }

        /// <summary>The next message; null when the stream ended. <see cref="InvalidDataException"/> for a length past the limit.</summary>
        public Message Read()
        {
            var header = new byte[8];
            if (!Fill(header, 8)) return null;
            long json = BitConverter.ToUInt32(header, 0), binary = BitConverter.ToUInt32(header, 4);
            if (!BitConverter.IsLittleEndian) throw new NotSupportedException("a big-endian machine");
            if (json > MaxLength || binary > MaxLength) throw new InvalidDataException("a message of " + json + " + " + binary + " bytes");
            var text = new byte[json];
            if (!Fill(text, (int)json)) return null;
            var bin = new byte[binary];
            if (!Fill(bin, (int)binary)) return null;
            return new Message { Json = new UTF8Encoding(false, true).GetString(text), Binary = bin };
        }

        private bool Fill(byte[] buffer, int count)
        {
            int got = 0;
            while (got < count)
            {
                int n = stream.Read(buffer, got, count - got);
                if (n <= 0) return false;
                got += n;
            }
            return true;
        }

        /// <summary>Writes a message (from any thread, one at a time).</summary>
        public void Write(string json, byte[] binary = null)
        {
            byte[] text = Encoding.UTF8.GetBytes(json);
            int bin = binary != null ? binary.Length : 0;
            var all = new byte[8 + text.Length + bin];
            BitConverter.GetBytes((uint)text.Length).CopyTo(all, 0);
            BitConverter.GetBytes((uint)bin).CopyTo(all, 4);
            text.CopyTo(all, 8);
            if (bin > 0) binary.CopyTo(all, 8 + text.Length);
            lock (writing)
            {
                stream.Write(all, 0, all.Length);
                stream.Flush();
            }
        }
    }
}
