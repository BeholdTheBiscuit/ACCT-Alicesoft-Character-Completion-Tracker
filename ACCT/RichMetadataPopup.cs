
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker
{
    internal sealed class TooltipNote
    {
        public string Text { get; set; }
        public string Icon { get; set; }
    }

    internal sealed class TooltipBlock
    {
        public string Title { get; set; }
        public string Description { get; set; }
        public bool FormatDescription { get; set; }
        public List<TooltipNote> Notes { get; set; } = new List<TooltipNote>();
    }

    internal sealed class RichMetadataPopup : Form, IMessageFilter
    {
        private readonly Timer dismissTimer = new Timer { Interval = 120 };
        private readonly Control anchor;
        private readonly PrototypeFont.ProfileFont profileFont;
        private readonly Font bodyFont;
        private readonly Font titleFont;
        private readonly Func<Point, bool> isOverLinkedText;
        internal Control AnchorControl => anchor;
        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= 0x08000000 | 0x80; cp.Style |= 0x00040000; return cp; }
        }

        public RichMetadataPopup(Control anchor, IEnumerable<TooltipBlock> source, Func<Point, bool> isOverLinkedText, string preferredFontFamily, string fontFile)
        {
            this.anchor = anchor;
            this.isOverLinkedText = isOverLinkedText;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(247, 250, 253);
            Opacity = 0.90;
            Padding = new Padding(2);
            DoubleBuffered = true;
            ForeColor = Color.FromArgb(42, 53, 63);
            profileFont = PrototypeFont.ProfileFont.TryOpen(fontFile);
            bodyFont = profileFont?.Create(9f, FontStyle.Regular) ?? PrototypeFont.Create(9f, FontStyle.Regular, preferredFontFamily);
            titleFont = profileFont?.Create(10.5f, FontStyle.Bold) ?? PrototypeFont.Create(10.5f, FontStyle.Bold, preferredFontFamily);
            Font = bodyFont;
            var screen = Screen.FromControl(anchor).WorkingArea;
            var owner = anchor.FindForm();
            if (owner != null)
                screen = Rectangle.Intersect(screen, owner.RectangleToScreen(owner.ClientRectangle));
            int width = Math.Min(300, Math.Max(1, screen.Width - 8));
            var panel = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(8) };
            panel.BackColor = BackColor;
            Controls.Add(panel);
            int contentWidth = width - 44;
            int y = 5;
            var blocks = source.ToList();
            const int longTextThreshold = 1000;
            bool usesTextViewer = blocks.Any(block => (block.Title?.Length ?? 0) >= longTextThreshold ||
                (block.Description?.Length ?? 0) >= longTextThreshold ||
                block.Notes.Any(note => (note.Text?.Length ?? 0) >= longTextThreshold));
            if (usesTextViewer)
            {
                panel.AutoScroll = false;
                panel.Controls.Add(CreateTextViewer(blocks));
                y = 310;
            }
            else
            {
                PopulateLabelContent(panel, blocks, contentWidth, ref y);
                panel.AutoScrollMinSize = new Size(0, y + 2);
            }

            ClientSize = new Size(width, Math.Min(y + 6, Math.Max(1, screen.Height - 8)));
            Point below = anchor.PointToScreen(new Point(0, anchor.Height + 5));
            int top = below.Y + Height <= screen.Bottom ? below.Y : anchor.PointToScreen(Point.Empty).Y - Height - 5;
            Location = new Point(Math.Max(screen.Left + 4, Math.Min(below.X, screen.Right - Width - 4)),
                Math.Max(screen.Top + 4, Math.Min(top, screen.Bottom - Height - 4)));
            dismissTimer.Tick += (s, e) =>
            {
                if (anchor.IsDisposed || !anchor.Visible) { Close(); return; }
                if (Form.ActiveForm != anchor.FindForm() && Form.ActiveForm != this)
                    Close();
            };
            Shown += (s, e) =>
            {
                Application.AddMessageFilter(this);
                dismissTimer.Start();
            };
            Disposed += (s, e) =>
            {
                Application.RemoveMessageFilter(this);
                dismissTimer.Dispose();
                titleFont.Dispose();
                bodyFont.Dispose();
                profileFont?.Dispose();
            };
        }

        private void PopulateLabelContent(Panel panel, List<TooltipBlock> blocks, int contentWidth, ref int y)
        {
            foreach (var block in blocks)
            {
                AddText(panel, block.Title, true, false, contentWidth, ref y);
                if (!string.IsNullOrWhiteSpace(block.Description))
                {
                    y += 2;
                    AddText(panel, block.Description, false, false, contentWidth, ref y, allowEmphasis: block.FormatDescription);
                }
                foreach (var note in block.Notes)
                {
                    y += 2;
                    int noteY = y;
                    var icon = new TooltipIcon { Icon = note.Icon, Bounds = new Rectangle(10, noteY, 16, 16) };
                    panel.Controls.Add(icon);
                    AddText(panel, note.Text, false, true, contentWidth - 22, ref y, 32);
                }
                y += 4;
                if (!ReferenceEquals(block, blocks.Last()))
                {
                    panel.Controls.Add(new Panel { BackColor = Color.FromArgb(219, 227, 234), Bounds = new Rectangle(10, y, contentWidth, 1) });
                    y += 4;
                }
            }
        }

        private RichTextBox CreateTextViewer(IEnumerable<TooltipBlock> blocks)
        {
            var viewer = new RichTextBox
            {
                Name = "LongTooltipText", Dock = DockStyle.Fill, ReadOnly = true,
                BorderStyle = BorderStyle.None, DetectUrls = false, TabStop = false,
                WordWrap = true, ScrollBars = RichTextBoxScrollBars.Vertical,
                Font = bodyFont, ForeColor = ForeColor, BackColor = BackColor
            };

            void Add(string text, Font font, Color color, bool allowEmphasis = false)
            {
                if (string.IsNullOrWhiteSpace(text)) return;
                string paragraph = InlineEmphasis.NormalizeLineEndings(text) + "\n";
                var matches = allowEmphasis ? InlineEmphasis.Pattern.Matches(paragraph) : null;
                EmphasizedText.Append(viewer, paragraph, font, color, matches);
            }

            foreach (var block in blocks)
            {
                if (viewer.TextLength > 0) viewer.AppendText(Environment.NewLine);
                // Long metadata values can appear in the title slot. Read them as body text.
                Add(block.Title, (block.Title?.Length ?? 0) >= 1000 ? bodyFont : titleFont, ForeColor);
                Add(block.Description, bodyFont, ForeColor, block.FormatDescription);
                foreach (var note in block.Notes)
                    if (!string.IsNullOrWhiteSpace(note.Text))
                        Add("• " + note.Text, bodyFont, Color.FromArgb(108, 120, 131));
            }

            viewer.Select(0, 0);
            viewer.ScrollToCaret();
            return viewer;
        }

        public bool PreFilterMessage(ref Message message)
        {
            const int leftButtonDown = 0x0201;
            const int leftButtonUp = 0x0202;
            const int leftButtonDoubleClick = 0x0203;
            const int rightButtonUp = 0x0205;
            const int middleButtonUp = 0x0208;
            const int middleButtonDoubleClick = 0x0209;
            if (message.Msg < leftButtonDown || message.Msg > middleButtonDoubleClick)
                return false;

            var target = Control.FromChildHandle(message.HWnd);
            // Only consume client button messages. The native scrollbars use
            // non-client messages, and the mouse wheel has its own message.
            if (target == this || (target != null && Contains(target)))
                return true;
            if (message.Msg == leftButtonUp || message.Msg == rightButtonUp || message.Msg == middleButtonUp)
                return false;
            bool leftClick = message.Msg == leftButtonDown || message.Msg == leftButtonDoubleClick;
            if (!leftClick || target != anchor || !isOverLinkedText(Cursor.Position)) Close();
            return false;
        }

        private void AddText(Panel parent, string text, bool bold, bool secondary, int width, ref int y, int x = 10, bool allowEmphasis = false)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var font = bold ? titleFont : bodyFont;
            if (allowEmphasis)
            {
                string normalized = InlineEmphasis.NormalizeLineEndings(text);
                var matches = InlineEmphasis.Pattern.Matches(normalized);
                if (matches.Count > 0)
                {
                    var description = new EmphasizedText(normalized, matches, parent, font) { Location = new Point(x, y) };
                    parent.Controls.Add(description);
                    description.FitWidth(Math.Max(1, width));
                    y += description.Height;
                    return;
                }
            }
            int height = TextRenderer.MeasureText(text, font, new Size(width, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 1;
            parent.Controls.Add(new Label { Text = text, UseMnemonic = false, Font = font,
                ForeColor = secondary ? Color.FromArgb(108, 120, 131) : ForeColor,
                BackColor = BackColor, Bounds = new Rectangle(x, y, width, height) });
            y += height;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Let the compositor round the actual window with antialiased edges.
            // Regions use a binary pixel mask and produce stepped corners.
            try
            {
                int cornerPreference = 2;
                DwmSetWindowAttribute(Handle, 33, ref cornerPreference, sizeof(int));
                int borderColor = 183 | (199 << 8) | (214 << 16);
                DwmSetWindowAttribute(Handle, 34, ref borderColor, sizeof(int));
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }

        protected override void WndProc(ref Message message)
        {
            // A click should never activate the popup or repaint it as an active window.
            const int wmMouseActivate = 0x0021;
            const int maNoActivate = 3;
            if (message.Msg == wmMouseActivate)
            {
                message.Result = (IntPtr)maNoActivate;
                return;
            }

            // Keep the native frame for compositor rounding, while the entire
            // interior is client content. This avoids a separate white frame strip.
            if (message.Msg == 0x0083 && message.WParam != IntPtr.Zero)
            {
                message.Result = IntPtr.Zero;
                return;
            }
            if (message.Msg == 0x0084)
            {
                message.Result = new IntPtr(1);
                return;
            }
            base.WndProc(ref message);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Color.FromArgb(183, 199, 214)))
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        private sealed class TooltipIcon : Control
        {
            public string Icon { get; set; }
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (string.IsNullOrEmpty(Icon) || Icon == "none") return;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var pen = new Pen(Color.FromArgb(108, 120, 131), 1.15f))
                {
                    switch (Icon)
                    {
                        case "lock":
                            e.Graphics.DrawArc(pen, 5, 2, 6, 8, 180, 180);
                            e.Graphics.DrawRectangle(pen, 3, 7, 10, 7);
                            e.Graphics.DrawLine(pen, 8, 9, 8, 12);
                            break;
                        case "warning":
                            e.Graphics.DrawPolygon(pen, new[] { new Point(8, 2), new Point(14, 13), new Point(2, 13) });
                            e.Graphics.DrawLine(pen, 8, 6, 8, 9);
                            e.Graphics.DrawEllipse(pen, 7.6f, 11, .8f, .8f);
                            break;
                        case "star":
                            var points = Enumerable.Range(0, 10).Select(i => {
                                double angle = -Math.PI / 2 + i * Math.PI / 5;
                                double radius = i % 2 == 0 ? 6 : 3;
                                return new PointF(8 + (float)(Math.Cos(angle) * radius), 8 + (float)(Math.Sin(angle) * radius));
                            }).ToArray();
                            e.Graphics.DrawPolygon(pen, points);
                            break;
                        case "dungeon":
                            e.Graphics.DrawRectangle(pen, 2, 3, 12, 10);
                            e.Graphics.DrawLine(pen, 6, 3, 6, 13);
                            e.Graphics.DrawLine(pen, 10, 3, 10, 13);
                            break;
                        default:
                            e.Graphics.DrawEllipse(pen, 2, 2, 12, 12);
                            e.Graphics.DrawLine(pen, 8, 7, 8, 11);
                            e.Graphics.DrawEllipse(pen, 7.6f, 4.5f, .8f, .8f);
                            break;
                    }
                }
            }
        }
    }
}
