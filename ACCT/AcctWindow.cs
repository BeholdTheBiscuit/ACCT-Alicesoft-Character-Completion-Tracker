using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker
{
    public class AcctWindow : Form
    {
        private const int NcCalcSize = 0x0083, NcHitTest = 0x0084, NcPaint = 0x0085, NcActivate = 0x0086;
        private const int HitClient = 1, HitCaption = 2, HitTransparent = -1;
        private readonly CaptionBar caption;
        private bool minimized, restoring;
        private bool darkFrame, compositorPaintsBorder;
        private Color FrameBorderColor => darkFrame ? Color.FromArgb(74, 84, 98) : Color.FromArgb(205, 213, 223);
        private bool compactFrameActive;

        private Color CompactFrameBorderColor
        {
            get
            {
                if (SystemInformation.HighContrast) return SystemColors.WindowText;
                if (darkFrame)
                    return compactFrameActive ? Color.FromArgb(51, 59, 70) : Color.FromArgb(69, 79, 92);
                return compactFrameActive ? FrameBorderColor : Color.FromArgb(218, 224, 231);
            }
        }

        protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
        {
            // WinForms adds the native frame to its cached client size during restore.
            // Keep the rectangle Windows just restored when that is the adjustment.
            if (restoring && IsHandleCreated && !IsZoomed(Handle) &&
                GetWindowRect(Handle, out var window) && GetClientRect(Handle, out var client))
            {
                var nativeSize = SizeFromClientSize(new Size(client.Right, client.Bottom));
                int restoredWidth = window.Right - window.Left;
                if (height == nativeSize.Height &&
                    (width == restoredWidth || (DrawCompactFrame && width == nativeSize.Width)))
                {
                    width = restoredWidth;
                    height = window.Bottom - window.Top;
                }
            }
            base.SetBoundsCore(x, y, width, height, specified);
        }

        public AcctWindow()
        {
            caption = new CaptionBar(this);
            Controls.Add(caption);
        }

        private bool HasCaption => TopLevel && FormBorderStyle != FormBorderStyle.None;
        internal int CaptionHeight => caption.Height;

        protected override CreateParams CreateParams
        {
            get
            {
                const int dialogFrame = 0x00400000;
                var parameters = base.CreateParams;
                // Removing the dialog-frame bit clears WS_CAPTION while retaining
                // WS_BORDER and, for sizable windows, the native sizing frame.
                if (HasCaption) parameters.Style &= ~dialogFrame;
                return parameters;
            }
        }

        internal void SetCaptionTheme(bool dark)
        {
            darkFrame = dark;
            caption.Dark = dark;
            ApplyFrameBorder();
            caption.Refresh();
        }

        internal void SetCaptionLabels(Func<string, string> translate) => caption.SetLabels(translate);

        protected override void OnControlAdded(ControlEventArgs e)
        {
            base.OnControlAdded(e);
            if (caption != null && e.Control != caption) caption.SendToBack();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            caption.Visible = HasCaption;
            caption.Sync();
            UpdateCompactFrameLayout();
            ApplyFrameBorder();
        }

        protected override void OnStyleChanged(EventArgs e)
        {
            base.OnStyleChanged(e);
            if (caption != null)
            {
                caption.Visible = HasCaption;
                caption.Sync();
                UpdateCompactFrameLayout();
                ApplyFrameBorder();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            caption?.Sync();
            UpdateCompactFrameLayout();
            if (UseCompactFrame && Padding != Padding.Empty)
            {
                Invalidate(new Rectangle(ClientSize.Width - 1, 0, 1, ClientSize.Height));
                Invalidate(new Rectangle(0, ClientSize.Height - 1, ClientSize.Width, 1));
            }
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            caption?.Invalidate();
        }

        protected virtual bool UseCompactFrame => false;
        private bool DrawCompactFrame => UseCompactFrame && HasCaption && !IsZoomed(Handle) && !IsIconic(Handle);

        private void UpdateCompactFrameLayout()
        {
            if (!UseCompactFrame || !IsHandleCreated) return;
            var padding = DrawCompactFrame ? new Padding(0, 1, 0, 0) : Padding.Empty;
            if (Padding != padding) Padding = padding;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (!UseCompactFrame || Padding == Padding.Empty || ClientSize.Width < 2 || ClientSize.Height < 2)
            {
                base.OnPaintBackground(e);
                return;
            }

            // The one-pixel frame belongs to the background pass. Keep the form's
            // background fill away from it during focus changes and partial paints.
            var interior = new Rectangle(0, 1, ClientSize.Width, ClientSize.Height - 1);
            if (e.ClipRectangle.IntersectsWith(interior))
            {
                var graphicsState = e.Graphics.Save();
                try
                {
                    e.Graphics.IntersectClip(interior);
                    base.OnPaintBackground(e);
                }
                finally { e.Graphics.Restore(graphicsState); }
            }

            using (var pen = new Pen(caption.BackColor))
                e.Graphics.DrawLine(pen, 0, 0, ClientSize.Width - 1, 0);
        }

        protected virtual bool BufferWindowFrame => false;
        protected virtual IDisposable CaptureZoomFrame() => null;
        private bool maximized, changingZoom;
        private IDisposable zoomFrame;

        private void EndZoomFrame()
        {
            if (!changingZoom) return;
            changingZoom = false;
            ReleaseRestoreFrame();
            var frame = zoomFrame;
            zoomFrame = null;
            frame?.Dispose();
        }

        internal static bool SetFrameCloaked(IntPtr window, bool hidden)
        {
            int cloak = hidden ? 1 : 0;
            return DwmSetWindowAttribute(window, DwmCloak, ref cloak, sizeof(int)) == 0;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr window);
        [DllImport("user32.dll")]
        private static extern int GetSystemMetricsForDpi(int index, uint dpi);
        private const int DwmCloak = 13, DwmBorderColor = 34;
        private IntPtr restoringFrame;

        private void ApplyFrameBorder()
        {
            if (!IsHandleCreated) return;
            if (UseCompactFrame)
            {
                const int ncRenderingPolicy = 2, useWindowStyle = 0;
                int policy = useWindowStyle;
                DwmSetWindowAttribute(Handle, ncRenderingPolicy, ref policy, sizeof(int));
                ApplyCompactCompositorBorder();
                Invalidate();
                return;
            }
            if (!HasCaption) return;
            bool highContrast = SystemInformation.HighContrast;
            int color = highContrast ? -1 : ColorTranslator.ToWin32(FrameBorderColor);
            compositorPaintsBorder = DwmSetWindowAttribute(Handle, DwmBorderColor, ref color, sizeof(int)) == 0;
            if (!compositorPaintsBorder && !highContrast && Visible)
            {
                const uint invalidate = 0x0001, updateNow = 0x0100, frame = 0x0400;
                RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, invalidate | updateNow | frame);
            }
        }

        private void ApplyCompactCompositorBorder()
        {
            if (!HasCaption || !IsHandleCreated) return;
            int color = SystemInformation.HighContrast ? -1 : ColorTranslator.ToWin32(CompactFrameBorderColor);
            DwmSetWindowAttribute(Handle, DwmBorderColor, ref color, sizeof(int));
        }

        private void BeginRestoreFrame()
        {
            if (HoldWindowFrame())
                BeginInvoke(new Action(ReleaseRestoreFrame)); // A restore can be cancelled.
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (HasCaption) HoldWindowFrame();
        }

        protected override void OnShown(EventArgs e)
        {
            try { base.OnShown(e); }
            finally
            {
                if (restoringFrame != IntPtr.Zero || (BufferWindowFrame && HasCaption))
                    FinishRestoreFrame();
            }
        }

        protected bool HoldWindowFrame()
        {
            if (restoringFrame != IntPtr.Zero || !BufferWindowFrame || !IsHandleCreated) return false;
            // Windows can present child windows individually before WM_SIZE.
            // Keep the window active but off screen until every child has painted.
            if (!SetFrameCloaked(Handle, true)) return false;
            restoringFrame = Handle;
            return true;
        }

        protected void ReleaseRestoreFrame()
        {
            if (restoringFrame == IntPtr.Zero) return;
            if (IsHandleCreated && Handle == restoringFrame)
                SetFrameCloaked(restoringFrame, false);
            restoringFrame = IntPtr.Zero;
        }

        protected virtual void FinishRestoreFrame() => caption?.Refresh();

        protected override void WndProc(ref Message message)
        {
            const int windowPosChanged = 0x0047, size = 0x0005;
            if (message.Msg == size)
            {
                if (message.WParam == (IntPtr)1) minimized = true;
                else maximized = message.WParam == (IntPtr)2;
            }
            if (message.Msg == NcCalcSize && BufferWindowFrame && !changingZoom && !restoring &&
                !minimized && HasCaption && Visible && !IsIconic(message.HWnd) &&
                maximized != IsZoomed(message.HWnd))
            {
                changingZoom = true;
                try
                {
                    zoomFrame = CaptureZoomFrame();
                    if (zoomFrame == null) changingZoom = false;
                    else
                    {
                        HoldWindowFrame();
                        // A cancelled size change may never send WM_WINDOWPOSCHANGED.
                        var pending = zoomFrame;
                        BeginInvoke(new Action(() => { if (zoomFrame == pending) EndZoomFrame(); }));
                    }
                }
                catch
                {
                    EndZoomFrame();
                    throw;
                }
            }
            if (message.Msg == NcCalcSize && minimized && HasCaption && !IsIconic(message.HWnd))
                BeginRestoreFrame();
            if (message.Msg == windowPosChanged && (minimized || changingZoom) &&
                !restoring && !IsIconic(message.HWnd) && HasCaption)
            {
                minimized = false;
                restoring = true;
                try { base.WndProc(ref message); }
                finally
                {
                    restoring = false;
                    try { FinishRestoreFrame(); }
                    finally { if (changingZoom) EndZoomFrame(); }
                }
                return;
            }

            if (UseCompactFrame && HasCaption && !IsIconic(message.HWnd))
            {
                if (message.Msg == NcCalcSize && message.WParam != IntPtr.Zero && !IsZoomed(message.HWnd))
                {
                    // Keep the native resize band outside the client on three
                    // sides. The compact caption starts at the top of the client.
                    const int sizeFrame = 32, paddedBorder = 92;
                    uint dpi = GetDpiForWindow(message.HWnd);
                    int edge = GetSystemMetricsForDpi(sizeFrame, dpi) + GetSystemMetricsForDpi(paddedBorder, dpi);
                    Marshal.WriteInt32(message.LParam, 0, Marshal.ReadInt32(message.LParam, 0) + edge);
                    Marshal.WriteInt32(message.LParam, 8, Marshal.ReadInt32(message.LParam, 8) - edge);
                    Marshal.WriteInt32(message.LParam, 12, Marshal.ReadInt32(message.LParam, 12) - edge);
                    message.Result = IntPtr.Zero;
                    return;
                }
                if (message.Msg == NcPaint)
                {
                    message.Result = IntPtr.Zero;
                    return;
                }
            }

            if ((message.Msg == NcActivate || message.Msg == NcPaint) &&
                HasCaption && !IsIconic(message.HWnd) && (UseCompactFrame || !IsZoomed(message.HWnd)))
            {
                if (message.Msg == NcActivate)
                {
                    // Update native activation without repainting over the client caption.
                    bool active = message.WParam != IntPtr.Zero;
                    if (UseCompactFrame && compactFrameActive != active)
                    {
                        compactFrameActive = active;
                        ApplyCompactCompositorBorder();
                        if (Padding != Padding.Empty)
                        {
                            int width = ClientSize.Width, height = ClientSize.Height;
                            Invalidate(new Rectangle(0, 0, width, 1));
                            Invalidate(new Rectangle(0, height - 1, width, 1));
                            Invalidate(new Rectangle(0, 0, 1, height));
                            Invalidate(new Rectangle(width - 1, 0, 1, height));
                        }
                    }
                    message.LParam = new IntPtr(-1);
                }
                else if (message.Msg == NcPaint && IsHandleCreated)
                {
                    PaintNativeFrame(ref message);
                    return;
                }
            }

            base.WndProc(ref message);
            if (message.Msg == NcHitTest && caption?.Visible == true && HasCaption)
            {
                Point point = PointToClient(ScreenPoint(message.LParam));
                if (caption.Bounds.Contains(point))
                {
                    point.Offset(-caption.Left, -caption.Top);
                    if (caption.HitsButton(point))
                        message.Result = (IntPtr)HitClient;
                    else if (FormBorderStyle == FormBorderStyle.Sizable && WindowState == FormWindowState.Normal &&
                        point.Y < LogicalToDeviceUnits(4))
                    {
                        const int hitTop = 12, hitTopLeft = 13, hitTopRight = 14;
                        int corner = LogicalToDeviceUnits(8);
                        message.Result = (IntPtr)(point.X < corner ? hitTopLeft :
                            point.X >= caption.Width - corner ? hitTopRight : hitTop);
                    }
                    else
                        message.Result = (IntPtr)HitCaption;
                }
                else if (DrawCompactFrame && ClientRectangle.Contains(point))
                {
                    message.Result = (IntPtr)HitClient;
                }
            }
        }
        private void PaintNativeFrame(ref Message message)
        {
            const int intersect = 1, subtract = 4;
            // The managed bounds can still refer to the minimized window here.
            if (!GetWindowRect(message.HWnd, out var window) ||
                !GetClientRect(message.HWnd, out var area))
            {
                message.Result = IntPtr.Zero;
                return;
            }
            Rectangle client = RectangleToScreen(Rectangle.FromLTRB(area.Left, area.Top, area.Right, area.Bottom));
            IntPtr frameRegion = CreateRectRgn(window.Left, window.Top, window.Right, window.Bottom);
            IntPtr clientRegion = CreateRectRgn(client.Left, client.Top, client.Right, client.Bottom);
            IntPtr updateRegion = message.WParam;
            try
            {
                // Windows' default frame can extend into the strip reclaimed by WM_NCCALCSIZE.
                bool partialUpdate = updateRegion != IntPtr.Zero && updateRegion != (IntPtr)1;
                if (CombineRgn(frameRegion, frameRegion, clientRegion, subtract) == 0 ||
                    (partialUpdate && CombineRgn(frameRegion, frameRegion, updateRegion, intersect) == 0))
                {
                    message.Result = IntPtr.Zero;
                    return;
                }

                message.WParam = frameRegion;
                base.WndProc(ref message);
                if (!compositorPaintsBorder && !SystemInformation.HighContrast)
                    DrawFrameBorder(message.HWnd, window, client, frameRegion);
            }
            finally
            {
                message.WParam = updateRegion;
                DeleteObject(clientRegion);
                DeleteObject(frameRegion);
            }
        }

        private void DrawFrameBorder(IntPtr handle, FrameRect window, Rectangle client, IntPtr frameRegion)
        {
            IntPtr dc = GetWindowDC(handle);
            if (dc == IntPtr.Zero) return;
            try
            {
                using (var graphics = Graphics.FromHdc(dc))
                using (var clip = Region.FromHrgn(frameRegion))
                using (var outline = new Pen(FrameBorderColor))
                {
                    clip.Translate(-window.Left, -window.Top);
                    graphics.SetClip(clip, System.Drawing.Drawing2D.CombineMode.Intersect);
                    client.Offset(-window.Left, -window.Top);
                    // The single visible line surrounds the client within the native sizing margins.
                    graphics.DrawRectangle(outline, client.Left - 1, client.Top - 1, client.Width + 1, client.Height + 1);
                }
            }
            finally { ReleaseDC(handle, dc); }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FrameRect { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr handle, out FrameRect rect);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr handle, out FrameRect rect);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowDC(IntPtr handle);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr handle, IntPtr dc);

        [DllImport("user32.dll")]
        private static extern bool RedrawWindow(IntPtr handle, IntPtr rectangle, IntPtr region, uint flags);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr handle);

        [DllImport("user32.dll")]
        private static extern bool IsZoomed(IntPtr handle);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);

        [DllImport("gdi32.dll")]
        private static extern int CombineRgn(IntPtr destination, IntPtr first, IntPtr second, int mode);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr handle);

        private static Point ScreenPoint(IntPtr parameter)
        {
            long location = parameter.ToInt64();
            return new Point(unchecked((short)location), unchecked((short)(location >> 16)));
        }

        private sealed class CaptionBar : Panel
        {
            private readonly AcctWindow owner;
            private readonly CaptionButton close;
            private readonly CaptionButton maximize;
            private readonly CaptionButton minimize;
            private Func<string, string> translate = text => text;
            private bool dark;

            public CaptionBar(AcctWindow owner)
            {
                this.owner = owner;
                Name = "AcctCaptionBar";
                Dock = DockStyle.Top;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                minimize = new CaptionButton("Minimize", 0xF020);
                maximize = new CaptionButton("Maximize", 0xF030);
                close = new CaptionButton("Close", 0xF060);
                Controls.AddRange(new Control[] { minimize, maximize, close });
                minimize.Click += (sender, args) => owner.WindowState = FormWindowState.Minimized;
                maximize.Click += (sender, args) => owner.WindowState = owner.WindowState == FormWindowState.Maximized
                    ? FormWindowState.Normal : FormWindowState.Maximized;
                close.Click += (sender, args) => owner.Close();
                Sync();
            }

            public bool Dark
            {
                set
                {
                    dark = value;
                    UpdateColors();
                }
            }

            private Color Surface => SystemInformation.HighContrast ? SystemColors.ActiveCaption :
                dark ? ThemePalette.Surface(SystemColors.Control) : Color.FromArgb(245, 248, 251);
            private Color Ink => SystemInformation.HighContrast ? SystemColors.ActiveCaptionText :
                dark ? Color.WhiteSmoke : SystemColors.ControlText;

            private void UpdateColors()
            {
                BackColor = Surface;
                ForeColor = Ink;
                foreach (CaptionButton button in Controls)
                {
                    button.BackColor = Surface;
                    button.ForeColor = Ink;
                    button.HoverColor = SystemInformation.HighContrast ? SystemColors.Highlight :
                        dark ? Color.FromArgb(65, 77, 94) : Color.FromArgb(220, 228, 237);
                    button.Invalidate();
                }
            }

            public void SetLabels(Func<string, string> localize)
            {
                translate = localize;
                Sync();
            }

            public void Sync()
            {
                if (close == null) return;
                Height = Math.Max(LogicalToDeviceUnits(21), Font.Height + LogicalToDeviceUnits(3));
                minimize.Visible = owner.ControlBox && owner.MinimizeBox;
                maximize.Visible = owner.ControlBox && owner.MaximizeBox;
                close.Visible = owner.ControlBox;
                maximize.Restore = owner.WindowState == FormWindowState.Maximized;
                maximize.AccessibleName = translate(maximize.Restore ? "Restore" : "Maximize");
                minimize.AccessibleName = translate("Minimize");
                close.AccessibleName = translate("Close");
                foreach (CaptionButton button in Controls)
                    button.Width = LogicalToDeviceUnits(36);
                UpdateColors();
                Invalidate();
            }

            public bool HitsButton(Point point)
            {
                foreach (Control button in Controls)
                    if (button.Visible && button.Bounds.Contains(point)) return true;
                return false;
            }

            protected override void OnFontChanged(EventArgs e)
            {
                base.OnFontChanged(e);
                Sync();
            }

            protected override void WndProc(ref Message message)
            {
                if (message.Msg == NcHitTest)
                    message.Result = (IntPtr)(HitsButton(PointToClient(ScreenPoint(message.LParam))) ? HitClient : HitTransparent);
                else
                    base.WndProc(ref message);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                int right = Width;
                foreach (Control button in Controls)
                    if (button.Visible) right = Math.Min(right, button.Left);
                int left = LogicalToDeviceUnits(8);
                TextRenderer.DrawText(e.Graphics, owner.Text, Font,
                    new Rectangle(left, 0, Math.Max(0, right - 2 * left), Height), Ink,
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
            }
        }

        private sealed class CaptionButton : Button
        {
            private bool hovered;
            public int Command { get; }
            public bool Restore { get; set; }
            public Color HoverColor { get; set; }

            public CaptionButton(string name, int command)
            {
                Name = "Caption" + name;
                Command = command;
                Dock = DockStyle.Right;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                TabStop = false;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                bool close = Command == 0xF060;
                bool highlight = hovered && Enabled;
                bool red = highlight && close && !SystemInformation.HighContrast;
                Color background = red ? Color.FromArgb(196, 43, 28) : highlight ? HoverColor : BackColor;
                Color ink = red ? Color.White : highlight && SystemInformation.HighContrast ? SystemColors.HighlightText : ForeColor;
                e.Graphics.Clear(background);
                int x = Width / 2, y = Height / 2;
                int half = LogicalToDeviceUnits(4);
                using (var pen = new Pen(ink, LogicalToDeviceUnits(1)))
                {
                    if (close)
                    {
                        e.Graphics.DrawLine(pen, x - half, y - half, x + half, y + half);
                        e.Graphics.DrawLine(pen, x - half, y + half, x + half, y - half);
                    }
                    else if (Command == 0xF020)
                        e.Graphics.DrawLine(pen, x - half, y + 1, x + half, y + 1);
                    else if (Restore)
                    {
                        e.Graphics.DrawLines(pen, new[] { new Point(x - half + 2, y - half), new Point(x + half, y - half),
                            new Point(x + half, y + half - 2) });
                        e.Graphics.DrawRectangle(pen, x - half, y - half + 2, 2 * half - 2, 2 * half - 2);
                    }
                    else
                        e.Graphics.DrawRectangle(pen, x - half, y - half, 2 * half, 2 * half);
                }
            }
        }
    }

    internal sealed class CaptionDialog : AcctWindow
    {
        internal Panel Body { get; } = new Panel { Dock = DockStyle.Fill };

        public CaptionDialog() => Controls.Add(Body);

        internal bool BufferFirstPaint { get; set; }
        protected override bool BufferWindowFrame => BufferFirstPaint;

        protected override void FinishRestoreFrame()
        {
            if (!BufferFirstPaint)
            {
                base.FinishRestoreFrame();
                return;
            }
            // Present the caption, prompt and native list together on the first frame.
            try
            {
                if (IsHandleCreated && Visible) Refresh();
            }
            finally { ReleaseRestoreFrame(); }
        }

        internal Size BodySize
        {
            set => ClientSize = new Size(value.Width, value.Height + CaptionHeight);
        }
    }
}
