using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker
{
    internal sealed class EmphasizedText : RichTextBox
    {
        private const int RequestResize = 0x0441;
        private const int MouseWheelMessage = 0x020A;
        private readonly ScrollableControl scrollHost;
        private int contentHeight;

        internal EmphasizedText(string source, MatchCollection matches, ScrollableControl scrollHost, Font font = null)
        {
            this.scrollHost = scrollHost;
            BorderStyle = BorderStyle.None;
            DetectUrls = false;
            ScrollBars = RichTextBoxScrollBars.None;
            TabStop = false;
            Font = font ?? scrollHost.Font;
            BackColor = scrollHost.BackColor;
            ForeColor = scrollHost.ForeColor;

            Append(this, source, Font, ForeColor, matches);
            Select(0, 0);
            ReadOnly = true;
        }

        internal static void Append(RichTextBox viewer, string source, Font font, Color color, MatchCollection matches = null)
        {
            int offset = viewer.TextLength;
            viewer.Select(offset, 0);
            viewer.SelectionFont = font;
            viewer.SelectionColor = color;
            if (matches == null || matches.Count == 0)
            {
                viewer.SelectedText = source;
                return;
            }

            var text = new StringBuilder();
            int sourceIndex = 0;
            foreach (Match match in matches)
            {
                text.Append(source, sourceIndex, match.Index - sourceIndex);
                text.Append(InlineEmphasis.GetText(match));
                sourceIndex = match.Index + match.Length;
            }
            text.Append(source, sourceIndex, source.Length - sourceIndex);
            viewer.SelectedText = text.ToString();

            using (var bold = new Font(font, font.Style | FontStyle.Bold))
            using (var italic = new Font(font, font.Style | FontStyle.Italic))
            using (var both = new Font(font, font.Style | FontStyle.Bold | FontStyle.Italic))
            {
                sourceIndex = 0;
                foreach (Match match in matches)
                {
                    offset += match.Index - sourceIndex;
                    int length = InlineEmphasis.GetText(match).Length;
                    viewer.Select(offset, length);
                    var style = InlineEmphasis.GetStyle(match);
                    viewer.SelectionFont = style == FontStyle.Bold ? bold : style == FontStyle.Italic ? italic : both;
                    offset += length;
                    sourceIndex = match.Index + match.Length;
                }
            }
        }

        internal void FitWidth(int width)
        {
            Width = width;
            SendMessage(Handle, RequestResize, IntPtr.Zero, IntPtr.Zero);
            Height = Math.Max(20, contentHeight + 4);
        }

        protected override void OnContentsResized(ContentsResizedEventArgs e)
        {
            contentHeight = e.NewRectangle.Height;
            base.OnContentsResized(e);
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == MouseWheelMessage && scrollHost.IsHandleCreated)
            {
                message.Result = SendMessage(scrollHost.Handle, message.Msg, message.WParam, message.LParam);
                return;
            }
            base.WndProc(ref message);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
    }
}
