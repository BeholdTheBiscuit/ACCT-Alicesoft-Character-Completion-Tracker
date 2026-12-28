using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker
{
    // Cover only the native gutter. The viewport still owns the scroll range,
    // wheel settings, focus scrolling and the position of virtual rows.
    internal sealed class ProgressScrollBar : Control
    {
        private const uint RedrawInvalidate = 0x0001;
        private const uint RedrawNoErase = 0x0020;

        [DllImport("user32.dll")]
        private static extern bool RedrawWindow(IntPtr window, IntPtr rect, IntPtr region, uint flags);

        private enum Part { None, Up, Down, Before, After, Thumb }

        private readonly ScrollableControl page;
        private readonly ListBox list;
        private readonly RichTextBox report;
        private Control Target => (Control)page ?? (Control)list ?? report;
        private readonly Action<MouseEventArgs> forwardWheel;
        private readonly Action moved;
        private readonly Action<Point> setPageScrollPosition;
        private bool light;
        private readonly bool horizontal;
        private readonly Timer repeat = new Timer();
        private Part hover;
        private Part pressed;
        private int grabOffset;
        private int listWheelRemainder;
        private int maximum;
        private int reportPageSize;
        private Rectangle thumb;

        public ProgressScrollBar(ScrollableControl page, Action<MouseEventArgs> forwardWheel, bool light = false,
            Action moved = null, bool horizontal = false, Action<Point> setPageScrollPosition = null)
            : this(forwardWheel, light, moved, horizontal)
        {
            this.page = page;
            this.setPageScrollPosition = setPageScrollPosition ?? (position => page.AutoScrollPosition = position);
        }

        public ProgressScrollBar(ListBox list)
            : this(null, true, null, false)
        {
            this.list = list;
        }

        public ProgressScrollBar(RichTextBox report, bool light, bool horizontal)
            : this(null, light, null, horizontal)
        {
            this.report = report;
        }

        private ProgressScrollBar(Action<MouseEventArgs> forwardWheel, bool light, Action moved, bool horizontal)
        {
            this.forwardWheel = forwardWheel;
            this.light = light;
            this.horizontal = horizontal;
            this.moved = moved;
            Visible = false;
            TabStop = false;
            AccessibleRole = AccessibleRole.ScrollBar;
            AccessibleName = horizontal ? "Horizontal scroll" : "Vertical scroll";
            BackColor = light ? SystemColors.Control : Color.FromArgb(25, 30, 38);
            SetStyle(ControlStyles.Selectable, false);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            repeat.Tick += (sender, args) =>
            {
                repeat.Interval = 55;
                if (HitTest(PointToClient(MousePosition)) == pressed) Step(pressed);
            };
        }

        public void SetLightPalette(bool value)
        {
            if (light == value) return;
            light = value;
            BackColor = light ? SystemColors.Control : Color.FromArgb(25, 30, 38);
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) repeat.Dispose();
            base.Dispose(disposing);
        }

        // Geometry and painting use vertical coordinates. Swap axes for the bottom bar.
        private int Length => horizontal ? Width : Height;
        private int Thickness => horizontal ? Height : Width;
        private int Offset => report != null ? ReadReportScroll().Position
            : list != null ? list.TopIndex : horizontal ? -page.AutoScrollPosition.X : -page.AutoScrollPosition.Y;
        private Point Axis(Point p) => horizontal ? new Point(p.Y, p.X) : p;
        private Rectangle Axis(Rectangle r) => horizontal ? new Rectangle(r.Y, r.X, r.Height, r.Width) : r;
        private int ButtonHeight => Math.Min(Thickness + 2, Length / 3);
        private int TrackHeight => Length - 2 * ButtonHeight;
        private int Travel => TrackHeight - thumb.Height;

        public void Sync()
        {
            if (IsDisposed || Target.IsDisposed) return;
            if (!Target.Visible)
            {
                Visible = false;
                return;
            }
            if (list != null)
            {
                int width = list.Width - list.ClientSize.Width;
                maximum = Math.Max(0, list.Items.Count - VisibleItems);
                if (width <= 0 || maximum == 0)
                {
                    Visible = false;
                    return;
                }
                ShowAt(new Rectangle(list.Right - width, list.Top, width, list.ClientSize.Height));
                return;
            }
            if (report != null)
            {
                SyncReportScrollBar();
                return;
            }
            int gutter = horizontal ? page.Height - page.ClientSize.Height : page.Width - page.ClientSize.Width;
            bool visible = horizontal ? page.HorizontalScroll.Visible : page.VerticalScroll.Visible;
            if (!visible || gutter <= 0)
            {
                maximum = 0;
                Visible = false;
                return;
            }
            var display = page.DisplayRectangle;
            maximum = horizontal
                ? display.Width + page.Padding.Horizontal - page.ClientSize.Width
                : display.Height + page.Padding.Vertical - page.ClientSize.Height;
            var bounds = horizontal
                ? new Rectangle(page.Left, page.Bottom - gutter, page.ClientSize.Width, gutter)
                : new Rectangle(page.Right - gutter, page.Top, gutter, page.ClientSize.Height);
            if (maximum <= 0)
            {
                Visible = false;
                return;
            }
            ShowAt(bounds);
        }

        private struct ScrollInfo
        {
            public uint Size, Mask;
            public int Minimum, Maximum;
            public uint Page;
            public int Position, TrackPosition;
        }

        [DllImport("user32.dll")]
        private static extern bool GetScrollInfo(IntPtr window, int bar, ref ScrollInfo info);

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        private static extern IntPtr SendScrollPoint(IntPtr window, int message, IntPtr wParam, ref Point point);

        private ScrollInfo ReadReportScroll()
        {
            const uint scrollInfoMask = 7; // Range, page and position.
            var info = new ScrollInfo { Size = (uint)Marshal.SizeOf(typeof(ScrollInfo)), Mask = scrollInfoMask };
            GetScrollInfo(report.Handle, horizontal ? 0 : 1, ref info);
            return info;
        }

        private void SyncReportScrollBar()
        {
            Point start = report.Parent.PointToClient(report.PointToScreen(Point.Empty));
            int right = start.X + report.ClientSize.Width;
            int bottom = start.Y + report.ClientSize.Height;
            int gutter = horizontal ? report.Bottom - bottom - (start.Y - report.Top)
                                    : report.Right - right - (start.X - report.Left);
            if (gutter <= 0)
            {
                Visible = false;
                return;
            }

            var info = ReadReportScroll();
            reportPageSize = Math.Max(1, (int)info.Page);
            maximum = Math.Max(0, info.Maximum - info.Minimum - Math.Max(0, (int)info.Page - 1));
            // Rich Edit can publish a vertical range even for a short report with forced scrollbars.
            if (!horizontal && (report.GetLineFromCharIndex(report.TextLength) + 2) * report.Font.Height <= report.ClientSize.Height)
                maximum = 0;
            if (maximum == 0 && !thumb.IsEmpty)
            {
                thumb = Rectangle.Empty;
                Invalidate();
            }
            ShowAt(horizontal ? new Rectangle(start.X, bottom, report.ClientSize.Width, gutter)
                              : new Rectangle(right, start.Y, gutter, report.ClientSize.Height));
        }

        private void MoveReport(int offset)
        {
            const int getScrollPosition = 0x04DD, setScrollPosition = 0x04DE;
            var point = Point.Empty;
            SendScrollPoint(report.Handle, getScrollPosition, IntPtr.Zero, ref point);
            if (horizontal) point.X = offset;
            else point.Y = offset;
            SendScrollPoint(report.Handle, setScrollPosition, IntPtr.Zero, ref point);
        }

        private int VisibleItems => Math.Max(1, list.ClientSize.Height / list.ItemHeight);

        private void ShowAt(Rectangle bounds)
        {
            if (Bounds != bounds) Bounds = bounds;
            UpdateThumb();
            if (!Visible) Visible = true;
        }

        public void UpdateThumb()
        {
            if (IsDisposed || maximum <= 0 || TrackHeight <= 0) return;
            int viewport = report != null ? reportPageSize : list != null ? VisibleItems : Length;
            int length = Math.Min(TrackHeight, Math.Max(2 * Thickness,
                (int)Math.Round(TrackHeight * (double)viewport / (viewport + maximum))));
            int offset = Math.Min(maximum, Math.Max(0, Offset));
            int top = ButtonHeight + (int)Math.Round((TrackHeight - length) * (double)offset / maximum);
            var next = new Rectangle(0, top, Thickness, length);
            if (next != thumb)
            {
                thumb = next;
                Invalidate();
            }
        }

        private Part HitTest(Point point)
        {
            if (!ClientRectangle.Contains(point)) return Part.None;
            point = Axis(point);
            if (point.Y < ButtonHeight) return Part.Up;
            if (point.Y >= Length - ButtonHeight) return Part.Down;
            if (thumb.Contains(point)) return Part.Thumb;
            return point.Y < thumb.Top ? Part.Before : Part.After;
        }

        private void MoveTo(int offset)
        {
            offset = Math.Max(0, Math.Min(maximum, offset));
            if (offset != Offset)
            {
                if (report != null) MoveReport(offset);
                else if (list != null) list.TopIndex = offset;
                else setPageScrollPosition(horizontal
                    ? new Point(offset, -page.AutoScrollPosition.Y)
                    : new Point(-page.AutoScrollPosition.X, offset));
                moved?.Invoke();
                UpdateThumb();
            }
        }

        private void Step(Part part)
        {
            bool arrow = part == Part.Up || part == Part.Down;
            int distance = report != null ? (arrow ? report.Font.Height : reportPageSize)
                : list != null ? (arrow ? 1 : VisibleItems) : arrow
                ? Math.Max(page.Font.Height + 6, horizontal ? page.HorizontalScroll.SmallChange : page.VerticalScroll.SmallChange) : Length;
            int direction = part == Part.Up || part == Part.Before ? -1 : 1;
            MoveTo(Offset + direction * distance);
        }

        public void ScrollListWithWheel(int delta)
        {
            if (maximum <= 0)
            {
                listWheelRemainder = 0;
                return;
            }

            const int wheelStep = 120;
            int lines = SystemInformation.MouseWheelScrollLines;
            int units = listWheelRemainder + delta * (lines < 0 ? VisibleItems : lines);
            listWheelRemainder = units % wheelStep;
            int offset = Offset;
            int next = Math.Max(0, Math.Min(maximum, offset - units / wheelStep));
            if (next == offset) return;
            // Let the list repaint once at the new offset, without native scroll animation.
            list.BeginUpdate();
            try
            {
                MoveTo(next);
            }
            finally
            {
                list.EndUpdate();
                // Owner-drawn rows already fill their backgrounds.
                RedrawWindow(list.Handle, IntPtr.Zero, IntPtr.Zero, RedrawInvalidate | RedrawNoErase);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (list != null)
            {
                ScrollListWithWheel(e.Delta);
                if (e is HandledMouseEventArgs handledList) handledList.Handled = true;
                return;
            }
            if (report != null)
            {
                int lines = SystemInformation.MouseWheelScrollLines;
                MoveTo(Offset - e.Delta * (lines < 0 ? reportPageSize : lines * report.Font.Height) / 120);
                if (e is HandledMouseEventArgs handledReport) handledReport.Handled = true;
                return;
            }
            if (horizontal)
            {
                MoveTo(Offset - e.Delta);
                if (e is HandledMouseEventArgs handled) handled.Handled = true;
                return;
            }
            forwardWheel(e);
            Sync();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            pressed = HitTest(e.Location);
            Capture = true;
            if (pressed == Part.Thumb)
                grabOffset = Axis(e.Location).Y - thumb.Top;
            else if (pressed != Part.None)
            {
                Step(pressed);
                repeat.Interval = 375;
                repeat.Start();
            }
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (pressed == Part.Thumb && Travel > 0)
            {
                int pixels = Math.Max(0, Math.Min(Travel, Axis(e.Location).Y - grabOffset - ButtonHeight));
                MoveTo((int)Math.Round(maximum * (double)pixels / Travel));
            }
            Part next = HitTest(e.Location);
            if (next == hover) return;
            hover = next;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = Part.None;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) Capture = false;
            base.OnMouseUp(e);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) return;
            repeat.Stop();
            pressed = hover = Part.None;
            if (Capture) Capture = false;
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (Capture) return;
            repeat.Stop();
            pressed = Part.None;
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        internal bool DragSurfaceActive { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (DragSurfaceActive)
            {
                e.Graphics.Clear(BackColor);
                return;
            }
            PaintBar(e);
        }

        internal void PaintBar(PaintEventArgs e)
        {
            var graphics = e.Graphics;
            using (var background = new SolidBrush(BackColor))
                graphics.FillRectangle(background, e.ClipRectangle);
            var clip = Axis(e.ClipRectangle);
            if (horizontal)
            {
                using (var swap = new Matrix(0, 1, 1, 0, 0, 0)) graphics.Transform = swap;
            }
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (clip.Top < ButtonHeight)
                DrawArrow(graphics, Part.Up, ButtonHeight / 2, -1);
            if (clip.Bottom > Length - ButtonHeight)
                DrawArrow(graphics, Part.Down, Length - ButtonHeight / 2, 1);
            if (thumb.Height < 2 || !thumb.IntersectsWith(clip)) return;
            int diameter = Math.Min(thumb.Height, Math.Max(3, Thickness / 2));
            int left = (Thickness - diameter) / 2;
            Color color = pressed == Part.Thumb ? Color.FromArgb(110, 175, 237)
                : hover == Part.Thumb ? Color.FromArgb(155, 175, 198) : Color.FromArgb(103, 122, 145);
            if (light)
                color = pressed == Part.Thumb ? Color.FromArgb(41, 111, 180)
                    : hover == Part.Thumb ? Color.FromArgb(89, 112, 139) : Color.FromArgb(140, 155, 173);
            using (var brush = new SolidBrush(color))
            {
                graphics.FillEllipse(brush, left, thumb.Top, diameter, diameter);
                graphics.FillEllipse(brush, left, thumb.Bottom - diameter, diameter, diameter);
                graphics.FillRectangle(brush, left, thumb.Top + diameter / 2, diameter, thumb.Height - diameter);
            }
        }

        private void DrawArrow(Graphics graphics, Part part, int y, int direction)
        {
            int x = Thickness / 2;
            int radius = Math.Max(3, Thickness / 5);
            Color color = pressed == part ? Color.FromArgb(110, 175, 237)
                : hover == part ? Color.White : Color.FromArgb(165, 183, 204);
            if (light)
                color = pressed == part ? Color.FromArgb(41, 111, 180)
                    : hover == part ? Color.FromArgb(30, 53, 79) : Color.FromArgb(90, 108, 128);
            using (var pen = new Pen(color, Math.Max(1.5f, Thickness / 10f)))
                graphics.DrawLines(pen, new[] {
                    new Point(x - radius, y - direction),
                    new Point(x, y + direction * 2),
                    new Point(x + radius, y - direction)
                });
        }
    }
}
