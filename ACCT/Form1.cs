using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using AliceSoftCharacterCompletionTracker.Gallery;
using AliceSoftCharacterCompletionTracker.Validation;
using static AliceSoftCharacterCompletionTracker.Gallery.CharacterCompletion;

namespace AliceSoftCharacterCompletionTracker
{
    internal sealed class ActivationAwareMenuStrip : MenuStrip
    {
        private const int WmMouseActivate = 0x0021;
        private const int MaActivate = 1;
        public event EventHandler MouseActivationRequested;

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == WmMouseActivate)
            {
                MouseActivationRequested?.Invoke(this, EventArgs.Empty);
                message.Result = (IntPtr)MaActivate;
                return;
            }

            base.WndProc(ref message);
        }
    }

    public partial class Form1 : Form
    {
        private class ScrollableFlowPanel : FlowLayoutPanel
        {
            protected override CreateParams CreateParams
            {
                get
                {
                    const int WS_CLIPSIBLINGS = 0x04000000;
                    var parameters = base.CreateParams;
                    // The custom scrollbar is a sibling covering the native gutter.
                    parameters.Style |= WS_CLIPSIBLINGS;
                    return parameters;
                }
            }

            private ProgressScrollBar bar;
            private ProgressScrollBar horizontalBar;
            private Control scrollAnchor;

            public void InstallScrollBar(Action moved = null)
            {
                if (SystemInformation.HighContrast) return;
                bar = new ProgressScrollBar(this, OnMouseWheel, light: true, moved: moved);
                Parent.Controls.Add(bar);
                bar.BringToFront();
                horizontalBar = new ProgressScrollBar(this, OnMouseWheel, light: true, moved: moved, horizontal: true);
                Parent.Controls.Add(horizontalBar);
                horizontalBar.BringToFront();
                Scroll += SyncBar;
                MouseWheel += SyncBar;
                LocationChanged += SyncBar;
                VisibleChanged += SyncBar;
                Layout += UpdateScrollAnchor;
                UpdateScrollAnchor(this, EventArgs.Empty);
            }

            private void SyncBar(object sender, EventArgs args)
            {
                bar.Sync();
                horizontalBar.Sync();
            }

            private void SyncPosition(object sender, EventArgs args)
            {
                bar.UpdateThumb();
                horizontalBar.UpdateThumb();
            }

            private void UpdateScrollAnchor(object sender, EventArgs args)
            {
                // AutoScrollPosition and keyboard focus can move the content without
                // raising Scroll. One child follows that movement for the entire panel.
                Control first = Controls.Count == 0 ? null : Controls[0];
                if (first != scrollAnchor)
                {
                    if (scrollAnchor != null) scrollAnchor.LocationChanged -= SyncPosition;
                    scrollAnchor = first;
                    if (scrollAnchor != null) scrollAnchor.LocationChanged += SyncPosition;
                }
                SyncBar(sender, args);
            }
        }

        private sealed class CompositedDetailsPanel : ScrollableFlowPanel
        {
            protected override CreateParams CreateParams
            {
                get
                {
                    const int WS_EX_COMPOSITED = 0x02000000;
                    CreateParams parameters = base.CreateParams;
                    // Paint the details and their child windows together during reflow.
                    parameters.ExStyle |= WS_EX_COMPOSITED;
                    return parameters;
                }
            }
        }

        private sealed class SkillTooltipLinkLabel : LinkLabel
        {
            private const int WmSetCursor = 0x0020;
            private const int WmLeftButtonDown = 0x0201;
            private const int WmLeftButtonDoubleClick = 0x0203;
            private bool mouseFocused;

            public SkillTooltipLinkLabel()
            {
                SetStyle(ControlStyles.StandardDoubleClick, false);
            }

            public bool IsOverLinkedText(Point point) => PointInLink(point.X, point.Y) != null;

            protected override bool ShowFocusCues => !mouseFocused && base.ShowFocusCues;

            protected override void OnLostFocus(EventArgs e)
            {
                mouseFocused = false;
                base.OnLostFocus(e);
            }

            protected override void WndProc(ref Message message)
            {
                if (message.Msg == WmLeftButtonDoubleClick)
                    message.Msg = WmLeftButtonDown;

                if (message.Msg == WmLeftButtonDown)
                {
                    mouseFocused = true;
                    Invalidate();
                }

                if (message.Msg == WmSetCursor)
                {
                    Cursor.Current = Cursors.Default;
                    message.Result = (IntPtr)1;
                    return;
                }

                base.WndProc(ref message);
            }
        }

        private sealed class CustomUiSettings
        {
            public Dictionary<string, string> GameName { get; set; }
            public object AlternateNameIconPath { get; set; }
            public object ShowSkillsOnCharacterCard { get; set; }
            public object TooltipFontFamily { get; set; }
            public object TooltipFontPath { get; set; }
            public object AffiliationFieldKey { get; set; }
            public Dictionary<string, Dictionary<string, string>> AffiliationFilterLabels { get; set; }
            public Dictionary<string, Dictionary<string, string>> SectionLabels { get; set; }
            public Dictionary<string, Dictionary<string, string>> CharacterFieldLabels { get; set; }
            public Dictionary<string, GalleryMarkerSetting> GalleryMarkers { get; set; }
            public Dictionary<string, GalleryMarkerSetting> OverlayMarkers { get; set; }
            public List<SkillMetadataFieldSetting> SkillMetadataFields { get; set; }
        }

        private readonly Dictionary<string, GalleryMarkerSetting> galleryMarkers = new Dictionary<string, GalleryMarkerSetting>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, GalleryMarkerSetting> overlayMarkers = new Dictionary<string, GalleryMarkerSetting>(StringComparer.OrdinalIgnoreCase);

        private sealed class SkillMetadataFieldSetting
        {
            public string Key { get; set; }
            public string Label { get; set; }
            public string Type { get; set; }
            public string Icon { get; set; } = "info";
            public string TrueTooltipText { get; set; }
            public string FalseTooltipText { get; set; }
            public bool ShowInTooltip { get; set; } = true;
            public bool ShowTrueValue { get; set; } = true;
        }

        private sealed class DarkerMenuColorTable : ProfessionalColorTable
        {
            public override Color MenuStripGradientBegin { get { return Color.FromArgb(216, 222, 228); } }
            public override Color MenuStripGradientEnd { get { return Color.FromArgb(216, 222, 228); } }
            public override Color MenuBorder { get { return Color.FromArgb(190, 198, 206); } }
        }

        private sealed class FilterPopupRenderer : ToolStripProfessionalRenderer
        {
            private readonly Color border;
            public FilterPopupRenderer(bool dark = false)
            {
                border = dark ? DarkControlBorder : Color.FromArgb(190, 198, 206);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                ControlPaint.DrawBorder(e.Graphics, e.ToolStrip.ClientRectangle,
                    border, ButtonBorderStyle.Solid);
            }
        }

        private sealed class RoundedTopMenuRenderer : ToolStripProfessionalRenderer
        {
            public RoundedTopMenuRenderer() : base(new DarkerMenuColorTable()) { }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                if (!(e.Item.Owner is MenuStrip))
                {
                    base.OnRenderMenuItemBackground(e);
                    return;
                }
                if (!e.Item.Selected && !e.Item.Pressed) return;

                Rectangle highlight = Rectangle.Inflate(new Rectangle(Point.Empty, e.Item.Size), -2, -2);
                if (highlight.Width <= 0 || highlight.Height <= 0) return;
                var oldSmoothingMode = e.Graphics.SmoothingMode;
                try
                {
                    e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using (var path = CreateMenuHighlightPath(highlight, 4))
                    using (var fill = new SolidBrush(Color.FromArgb(228, 234, 240)))
                        e.Graphics.FillPath(fill, path);
                }
                finally { e.Graphics.SmoothingMode = oldSmoothingMode; }
            }

            private static System.Drawing.Drawing2D.GraphicsPath CreateMenuHighlightPath(Rectangle bounds, int radius)
            {
                int diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
                var path = new System.Drawing.Drawing2D.GraphicsPath();
                path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
                path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
                path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
                path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
                path.CloseFigure();
                return path;
            }
        }

        // Paint a compact rounded indicator while retaining normal CheckBox input and accessibility.
        private sealed class ModernCheckBox : CheckBox
        {
            private bool isHovered;
            public Func<bool> UseDarkPalette { get; set; }
            private EmphasizedText emphasizedCaption;

            public ModernCheckBox()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Color.Transparent;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                MouseEnter += (sender, args) => { isHovered = true; if (UseDarkPalette?.Invoke() != true) Invalidate(); };
                MouseLeave += (sender, args) => { isHovered = false; if (UseDarkPalette?.Invoke() != true) Invalidate(); };
            }

            protected override void WndProc(ref Message message)
            {
                if (Text.Length == 0 && message.Msg == 0x0203) message.Msg = 0x0201;
                base.WndProc(ref message);
            }

            public void SetEmphasizedCaption(EmphasizedText caption)
            {
                emphasizedCaption = caption;
                Text = caption.Text;
                caption.Location = new Point(22, 1);
                caption.Cursor = Cursors.Default;
                caption.MouseClick += (sender, args) =>
                {
                    if (args.Button != MouseButtons.Left) return;
                    Focus();
                    Checked = !Checked;
                };
                Controls.Add(caption);
            }

            public void FitRequirement(int width, Font font)
            {
                Width = width;
                if (emphasizedCaption != null)
                {
                    emphasizedCaption.FitWidth(Math.Max(1, width - 24));
                    Height = emphasizedCaption.Bottom;
                    return;
                }
                int textWidth = Math.Max(50, width - 24);
                Height = Math.Max(22, TextRenderer.MeasureText(Text, font, new Size(textWidth, 10000), TextFormatFlags.WordBreak).Height + 4);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                OnPaintBackground(e);
                const int boxSize = 14;
                int boxTop = TextAlign == ContentAlignment.TopLeft
                    ? 0
                    : Math.Max(1, (Math.Min(Height, 24) - boxSize) / 2 - 1);
                var box = new Rectangle(2, boxTop, boxSize, boxSize);
                Color indicator = Color.FromArgb(57, 151, 105);
                bool dark = UseDarkPalette?.Invoke() == true;
                Color disabledFill = dark ? Color.FromArgb(40, 47, 57) : Color.FromArgb(241, 243, 245);
                Color disabledOutline = dark ? DarkControlBorder : Color.FromArgb(185, 192, 199);
                using (var path = CreateRoundedBox(box, 3))
                using (var fill = new SolidBrush(!Enabled ? disabledFill
                    : Checked ? indicator : isHovered && !dark ? Color.FromArgb(235, 246, 239) : BackColor))
                using (var outline = new Pen(!Enabled ? disabledOutline
                    : Checked ? indicator : Color.FromArgb(132, 143, 151), 1.5f))
                {
                    e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    e.Graphics.FillPath(fill, path);
                    e.Graphics.DrawPath(outline, path);
                }

                if (Checked)
                {
                    using (var tick = new Pen(Color.White, 2f))
                    {
                        tick.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                        tick.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                        e.Graphics.DrawLines(tick, new[]
                        {
                            new Point(5, boxTop + 7), new Point(8, boxTop + 10), new Point(13, boxTop + 4)
                        });
                    }
                }

                int textTop = TextAlign == ContentAlignment.TopLeft ? 1 : Math.Max(0, (Height - Font.Height) / 2);
                var textBounds = new Rectangle(22, textTop, Math.Max(0, Width - 24), Math.Max(Font.Height, Height - textTop));
                if (emphasizedCaption == null)
                    TextRenderer.DrawText(e.Graphics, Text, Font, textBounds, Enabled ? ForeColor : (BackColor.GetBrightness() < .35f ? Color.FromArgb(163, 177, 195) : SystemColors.GrayText),
                        TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(e.Graphics, Text.Length == 0 || emphasizedCaption != null
                        ? Rectangle.Inflate(box, 2, 2) : Rectangle.Inflate(textBounds, -1, -1));
            }

            public static System.Drawing.Drawing2D.GraphicsPath CreateRoundedBox(Rectangle rect, int radius)
            {
                int diameter = radius * 2;
                var path = new System.Drawing.Drawing2D.GraphicsPath();
                path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
                path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
                path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
                path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
                path.CloseFigure();
                return path;
            }
        }


        private sealed class SingleClickButton : Button
        {
            public bool SingleLineCaption { get; set; }
            public bool DrawDropDownArrow { get; set; }

            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0x0203) message.Msg = 0x0201;
                base.WndProc(ref message);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (!SingleLineCaption)
                {
                    base.OnPaint(e);
                    return;
                }

                bool hovered = Enabled && ClientRectangle.Contains(PointToClient(MousePosition));
                bool pressed = hovered && Capture && (MouseButtons & MouseButtons.Left) != 0;
                Color background = pressed ? ControlPaint.Dark(BackColor, 0.05f)
                    : hovered ? FlatAppearance.MouseOverBackColor : BackColor;
                using (var brush = new SolidBrush(background))
                    e.Graphics.FillRectangle(brush, ClientRectangle);
                using (var outline = new Pen(FlatAppearance.BorderColor))
                    e.Graphics.DrawRectangle(outline, 0, 0, Width - 1, Height - 1);

                var textBounds = Rectangle.Inflate(ClientRectangle, -4, -2);
                Color ink = Enabled ? ForeColor : (BackColor.GetBrightness() < .35f ? Color.FromArgb(163, 177, 195) : SystemColors.GrayText);
                if (DrawDropDownArrow)
                {
                    textBounds.Width = Math.Max(0, textBounds.Width - Padding.Right);
                    textBounds.Offset(0, -1);
                    DrawArrow(e.Graphics, ink);
                }
                TextRenderer.DrawText(e.Graphics, Text, Font, textBounds, ink,
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix |
                    (DrawDropDownArrow ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter) |
                    TextFormatFlags.VerticalCenter | TextFormatFlags.PreserveGraphicsClipping);

                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -3, -3),
                        ForeColor, background);
            }

            private void DrawArrow(Graphics graphics, Color color)
            {
                int x = Width - Padding.Right;
                int y = Height / 2;
                using (var brush = new SolidBrush(color))
                    // Draw both endpoints of each row. Filling the triangle omits pixels on the right edge.
                    for (int halfWidth = 3; halfWidth >= 0; halfWidth--)
                        graphics.FillRectangle(brush, x - halfWidth, y + 2 - halfWidth, 2 * halfWidth + 1, 1);
            }
        }

        private sealed class SingleClickStatusButton : RadioButton
        {
            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0x0203) message.Msg = 0x0201;
                base.WndProc(ref message);
            }
        }

        private sealed class SingleClickFilterListBox : ListBox
        {
            protected override CreateParams CreateParams
            {
                get
                {
                    const int WS_CLIPSIBLINGS = 0x04000000;
                    var parameters = base.CreateParams;
                    // The custom scrollbar is a sibling covering the native gutter.
                    parameters.Style |= WS_CLIPSIBLINGS;
                    return parameters;
                }
            }

            private ProgressScrollBar scrollBar;

            public void InstallScrollBar()
            {
                if (SystemInformation.HighContrast) return;
                scrollBar = new ProgressScrollBar(this);
                Parent.Controls.Add(scrollBar);
                scrollBar.BringToFront();
                SizeChanged += (sender, args) => SyncScrollBar();
                VisibleChanged += (sender, args) => SyncScrollBar();
            }

            public void SyncScrollBar() => scrollBar?.Sync();

            public void PaintInitialScrollState()
            {
                SyncScrollBar();
                Update();
                scrollBar?.Update();
            }

            protected override void WndProc(ref Message message)
            {
                const int mouseWheel = 0x020A;
                if (message.Msg == mouseWheel && scrollBar != null)
                {
                    // A first wheel event can arrive before the scrollbar has painted.
                    if (!scrollBar.Visible) SyncScrollBar();
                    // Use the same direct position update as dragging the thumb.
                    int delta = unchecked((short)(message.WParam.ToInt64() >> 16));
                    scrollBar.ScrollListWithWheel(delta);
                    Point point = PointToClient(Cursor.Position);
                    OnMouseWheel(new HandledMouseEventArgs(MouseButtons.None, 0, point.X, point.Y, delta, true));
                    message.Result = IntPtr.Zero;
                    return;
                }
                if (message.Msg == 0x0203) message.Msg = 0x0201;
                base.WndProc(ref message);
                switch (message.Msg)
                {
                    case 0x0115: // WM_VSCROLL
                    case mouseWheel:
                    case 0x0100: // WM_KEYDOWN
                    case 0x0201: // WM_LBUTTONDOWN
                    case 0x0197: // LB_SETTOPINDEX
                        scrollBar?.UpdateThumb();
                        break;
                }
            }
        }

        private sealed class JapaneseFlagButton : Control
        {
            private bool hovered;
            private bool pressed;

            public bool UseJapaneseFlag { get; set; }
            public Image CustomIcon { get; set; }
            public bool OverlapsTitle { get; set; }

            public JapaneseFlagButton()
            {
                Size = new Size(25, 19);
                Cursor = Cursors.Hand;
                TabStop = false;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                    ControlStyles.SupportsTransparentBackColor, true);
                SetStyle(ControlStyles.Selectable, false);
                BackColor = Color.Transparent;
                AccessibleName = "Show alternate name information";
                AccessibleRole = AccessibleRole.PushButton;
            }

            public void SetCustomIcon(Image icon)
            {
                CustomIcon = icon;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (!OverlapsTitle)
                {
                    DrawButton(e.Graphics);
                    return;
                }

                using (var artwork = new Bitmap(Width, Height))
                using (var graphics = Graphics.FromImage(artwork))
                using (var attributes = new System.Drawing.Imaging.ImageAttributes())
                {
                    DrawButton(graphics);
                    var opacity = new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0.4f };
                    attributes.SetColorMatrix(opacity);
                    e.Graphics.DrawImage(artwork, ClientRectangle, 0, 0, Width, Height, GraphicsUnit.Pixel, attributes);
                }
            }

            private void DrawButton(Graphics graphics)
            {
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Color surface = pressed ? Color.FromArgb(224, 234, 242)
                    : hovered ? Color.FromArgb(239, 245, 250) : Color.White;
                using (var surfaceBrush = new SolidBrush(surface)) graphics.FillRectangle(surfaceBrush, ClientRectangle);
                using (var outerBorder = new Pen(hovered ? Color.FromArgb(120, 151, 175) : Color.FromArgb(190, 198, 205)))
                    graphics.DrawRectangle(outerBorder, 0, 0, Width - 1, Height - 1);
                if (CustomIcon != null)
                {
                    var iconBounds = Rectangle.Inflate(ClientRectangle, -3, -2);
                    float scale = Math.Min(iconBounds.Width / (float)CustomIcon.Width,
                        iconBounds.Height / (float)CustomIcon.Height);
                    float iconWidth = CustomIcon.Width * scale;
                    float iconHeight = CustomIcon.Height * scale;
                    var destination = new RectangleF(iconBounds.Left + (iconBounds.Width - iconWidth) / 2f,
                        iconBounds.Top + (iconBounds.Height - iconHeight) / 2f, iconWidth, iconHeight);
                    graphics.DrawImage(CustomIcon, destination);
                }
                else if (UseJapaneseFlag)
                {
                    var flag = new Rectangle(5, 4, Math.Max(1, Width - 11), Math.Max(1, Height - 9));
                    using (var brush = new SolidBrush(Color.White)) graphics.FillRectangle(brush, flag);
                    using (var border = new Pen(Color.FromArgb(205, 210, 216))) graphics.DrawRectangle(border, flag);
                    float diameter = Math.Min(flag.Height - 3, flag.Width - 5);
                    if (diameter < 1) return;
                    var sun = new RectangleF(flag.X + (flag.Width - diameter) / 2f,
                        flag.Y + (flag.Height - diameter) / 2f, diameter, diameter);
                    using (var brush = new SolidBrush(Color.FromArgb(188, 35, 54))) graphics.FillEllipse(brush, sun);
                }
                else
                {
                    float diameter = Math.Min(Height - 4, Width - 8);
                    var circle = new RectangleF((Width - diameter) / 2f, (Height - diameter) / 2f, diameter, diameter);
                    using (var brush = new SolidBrush(Color.FromArgb(49, 112, 181))) graphics.FillEllipse(brush, circle);
                    using (var font = new Font(Font.FontFamily, 9f, FontStyle.Bold))
                        TextRenderer.DrawText(graphics, "i", font, Rectangle.Round(circle), Color.White,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
            }

            protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); }
                base.OnMouseDown(e);
            }
            protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        }

        private sealed class PopupButtonClickFilter : IMessageFilter
        {
            private const int WmLeftButtonDown = 0x0201;
            private const int WmLeftButtonDoubleClick = 0x0203;
            private readonly Func<Point, bool> isButtonAt;
            private readonly Action activateButton;

            public PopupButtonClickFilter(Func<Point, bool> isButtonAt, Action activateButton)
            {
                this.isButtonAt = isButtonAt;
                this.activateButton = activateButton;
            }

            public bool PreFilterMessage(ref Message message)
            {
                if (message.Msg != WmLeftButtonDown && message.Msg != WmLeftButtonDoubleClick)
                    return false;
                if (!isButtonAt(Control.MousePosition)) return false;

                // Handle both native down and double-click messages ourselves. This
                // makes every physical press one toggle, even inside the OS double-click interval.
                activateButton();
                return true;
            }
        }

        // Draw a monochrome state mark inside the details status badge.
        private sealed class StatusBadgeLabel : Label
        {
            public CompletionVisualState VisualState { get; set; }
            public int PreferredStatusWidth { get; set; }
            private bool Dark { get; set; }

            public StatusBadgeLabel()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            public void ApplyPalette(bool dark)
            {
                Dark = dark;
                switch (VisualState)
                {
                    case CompletionVisualState.Completed:
                        ForeColor = dark ? Color.FromArgb(44, 50, 55) : Color.FromArgb(62, 70, 77);
                        BackColor = dark ? Color.FromArgb(161, 169, 177) : Color.FromArgb(202, 209, 214);
                        break;
                    case CompletionVisualState.InProgress:
                        ForeColor = Color.FromArgb(44, 126, 78);
                        BackColor = Color.FromArgb(211, 235, 217);
                        break;
                    default:
                        ForeColor = dark ? Color.FromArgb(229, 235, 243) : Color.FromArgb(96, 106, 115);
                        BackColor = dark ? Color.FromArgb(39, 47, 58) : Color.White;
                        break;
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);

                if (VisualState == CompletionVisualState.NotStarted && Width > 1 && Height > 1)
                {
                    using (var border = new Pen(Dark ? DarkControlBorder : Color.FromArgb(219, 225, 230)))
                        e.Graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
                }

                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                const float iconSize = 10f;
                float x = 7f;
                float y = (Height - iconSize) / 2f;
                Color iconColor = Dark && VisualState != CompletionVisualState.InProgress
                    ? ForeColor : Color.FromArgb(55, 65, 75);
                using (var pen = new Pen(iconColor, 1.4f))
                {
                    e.Graphics.DrawEllipse(pen, x, y, iconSize, iconSize);

                    if (VisualState == CompletionVisualState.InProgress)
                    {
                        using (var dot = new SolidBrush(iconColor))
                            e.Graphics.FillEllipse(dot, x + 3.5f, y + 3.5f, 3f, 3f);
                    }
                    else if (VisualState == CompletionVisualState.Completed)
                    {
                        e.Graphics.DrawLines(pen, new[]
                        {
                            new PointF(x + 2.2f, y + 5.2f),
                            new PointF(x + 4.2f, y + 7.1f),
                            new PointF(x + 8.0f, y + 3.0f)
                        });
                    }
                }
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessageW")]
        private static extern IntPtr SendWindowMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        private static extern bool RedrawWindow(IntPtr hWnd, IntPtr updateRectangle, IntPtr updateRegion, uint flags);

        private const int WM_SETREDRAW = 0x000B;
        private const uint RDW_INVALIDATE = 0x0001, RDW_ERASE = 0x0004, RDW_ALLCHILDREN = 0x0080,
            RDW_UPDATENOW = 0x0100, RDW_FRAME = 0x0400;
        private const int EM_SETCUEBANNER = 0x1501;
        private List<Character> allCharacters = new List<Character>();
        private Character selectedCharacter = null;
        private readonly Dictionary<string, Bitmap> characterThumbnailCache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        private readonly object characterThumbnailCacheLock = new object();
        private int thumbnailCacheVersion;
        private readonly object thumbnailQueueLock = new object();
        private readonly Queue<ThumbnailLoadRequest> thumbnailLoadQueue = new Queue<ThumbnailLoadRequest>();
        private bool isThumbnailQueueRunning;
        private int thumbnailLoadGeneration;
        // Only the UI thread uses the portrait cache. Bound both count and decoded pixel memory.
        private const int AvatarCacheCapacity = 12;
        private const long AvatarCachePixelLimit = 4 * 1024 * 1024;
        private readonly Dictionary<string, Bitmap> characterAvatarCache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        private readonly LinkedList<string> avatarCacheUsage = new LinkedList<string>();
        private long avatarCachePixels;
        // Section keys are shared across characters and saved in the active game's profile.
        private readonly Dictionary<string, bool> expandedSections = new Dictionary<string, bool>();
        private readonly GalleryFilters galleryFilters = new GalleryFilters();
        private readonly HashSet<string> favoriteCharacterNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> sendToBottomCharacterNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Dictionary<string, string>> customAffiliationFilterLabels = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> customGameNameTranslations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Dictionary<string, string>> customSectionLabels = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Dictionary<string, string>> customCharacterFieldLabels = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        private readonly List<SkillMetadataFieldSetting> skillMetadataFields = new List<SkillMetadataFieldSetting>();
        private Image customAlternateNameIcon;
        private bool showSkillsOnCharacterCard = true;
        private string tooltipFontFamily;
        private string tooltipFontPath;
        private List<string> affiliationGroups = new List<string>();
        private List<string> availableRoutes = new List<string>();
        private Button routeFilterButton;
        private bool isRouteFilterPopup;
        private Label galleryCountLabel;
        private ToolStripDropDown affiliationDropDown;
        private System.Windows.Forms.Timer affiliationFocusMonitor;
        private ThemeSearchBox affiliationSearchTextBox;
        private SingleClickFilterListBox affiliationCheckedListBox;
        private Button affiliationSelectAllButton;
        private Button affiliationClearButton;
        private Button affiliationDoneButton;
        private bool isResizingFlowContent;
        private int lastDetailsContentWidth = -1;
        private FlowLayoutPanel PanelCompletionActions;
        private CompletionScope completionScope;
        private Button ButtonSetAsCompleted;
        private Button ButtonCompletionScope;
        private ContextMenuStrip completionScopeMenu;
        private Button ButtonSendToBottom;
        private Button ButtonFavorite;
        private ThemeToolTip uiToolTip;
        private List<TooltipBlock> alternateNameBlocks = new List<TooltipBlock>();
        private IMessageFilter alternateNameButtonClickFilter;
        private bool isApplyingBulkCompletion;
        private Panel PanelCharacterHeader;
        private PictureBox PictureBoxAvatar;
        private Label LabelCharacterName;
        private JapaneseFlagButton alternateNameButton;
        private StatusBadgeLabel LabelCompletionStatus;

        // Keep all writable user data beside the executable so the app remains portable.
        private readonly string applicationDataFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ProgressSaveFile");
        private readonly ThumbnailRenderer thumbnailRenderer = new ThumbnailRenderer(
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ProgressSaveFile", "ThumbnailCache"));
        private string saveFilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ProgressSaveFile", "progress.json");
        private string sectionStateFilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ProgressSaveFile", "section_state.json");
        private readonly string gameSelectionFilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ProgressSaveFile", "game_selection.json");
        private string charactersDatabasePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GameData", "DaiAkuji", "characters.json");
        private string customGameDatabasePath;
        private string activeGameId = "daiakuji";
        private string uiLanguage = "en";
        private bool alphabeticalGallerySort;
        private ToolStripMenuItem languageMenuItem;
        private ToolStripMenuItem sortingMenuItem;
        private ToolStripMenuItem markerLayoutMenu;
        private ToolStripMenuItem thumbnailCirclesItem;
        private ToolStripMenuItem badgesBelowItem;
        private ToolStripMenuItem badgesBesideItem;
        private ToolStripMenuItem noMarkersItem;
        private MarkerLayout galleryMarkerLayout;
        private ProgressOverlayScope progressOverlayScope;
        private ToolStripMenuItem progressOverlayMenu;
        private ToolStripMenuItem progressOverlayCombinationMenu;
        private ToolStripMenuItem hideProgressOverlaysItem;
        private bool hideProgressOverlays;
        private ToolStripMenuItem affiliationSortMenuItem;
        private ToolStripMenuItem alphabeticalSortMenuItem;
        private ToolStripMenuItem smartSortingMenuItem;
        private ToolStripMenuItem affiliationHeadersMenuItem;
        private bool smartSortingEnabled = true;
        private bool isSwitchingGame;
        private IMessageFilter affiliationOutsideClickFilter;
        private IMessageFilter searchFocusReleaseFilter;
        private IMessageFilter galleryKeyboardFilter;

        // A mouse click outside the main search releases its keyboard focus even when
        // the clicked surface (such as a label or panel) cannot receive focus itself.
        private sealed class SearchFocusReleaseMessageFilter : IMessageFilter
        {
            private const int WmLeftButtonDown = 0x0201;
            private const int WmLeftButtonDoubleClick = 0x0203;
            private const int WmRightButtonDown = 0x0204;
            private const int WmMiddleButtonDown = 0x0207;
            private readonly Func<bool> isSearchFocused;
            private readonly Func<Control> getSearchBox;
            private readonly Func<Control> getAffiliationSearchBox;
            private readonly Action focusGallery;

            public SearchFocusReleaseMessageFilter(Func<bool> isSearchFocused,
                Func<Control> getSearchBox, Func<Control> getAffiliationSearchBox, Action focusGallery)
            {
                this.isSearchFocused = isSearchFocused;
                this.getSearchBox = getSearchBox;
                this.getAffiliationSearchBox = getAffiliationSearchBox;
                this.focusGallery = focusGallery;
            }

            public bool PreFilterMessage(ref Message message)
            {
                if (!isSearchFocused() || (message.Msg != WmLeftButtonDown &&
                    message.Msg != WmRightButtonDown && message.Msg != WmMiddleButtonDown))
                    return false;

                Control target = Control.FromChildHandle(message.HWnd);
                if (IsWithin(target, getSearchBox()) || IsWithin(target, getAffiliationSearchBox()))
                    return false;

                focusGallery();
                return false;
            }

            private static bool IsWithin(Control control, Control ancestor)
            {
                for (Control current = control; current != null; current = current.Parent)
                    if (ReferenceEquals(current, ancestor))
                        return true;
                return false;
            }
        }

        // Process arrow keys before WinForms can reinterpret them as control-to-control
        // navigation. Text boxes and open menus keep their own native keyboard behavior.
        private sealed class GalleryKeyboardMessageFilter : IMessageFilter
        {
            private const int WmKeyDown = 0x0100;
            private readonly Func<bool> canNavigate;
            private readonly Action<Keys> navigate;

            public GalleryKeyboardMessageFilter(Func<bool> canNavigate, Action<Keys> navigate)
            {
                this.canNavigate = canNavigate;
                this.navigate = navigate;
            }

            public bool PreFilterMessage(ref Message message)
            {
                if (message.Msg != WmKeyDown || !canNavigate())
                    return false;

                Keys key = (Keys)(int)message.WParam;
                if (key != Keys.Left && key != Keys.Right && key != Keys.Up && key != Keys.Down)
                    return false;

                navigate(key);
                return true;
            }
        }
        private sealed class PopupOutsideClickMessageFilter : IMessageFilter
        {
            private const int WmLeftButtonDown = 0x0201;
            private const int WmLeftButtonDoubleClick = 0x0203;
            private const int WmRightButtonDown = 0x0204;
            private const int WmMiddleButtonDown = 0x0207;
            private const int WmMouseActivate = 0x0021;
            private readonly Func<bool> isPopupVisible;
            private readonly Func<Rectangle> getPopupBounds;
            private readonly Func<IntPtr, bool> isOwnerHit;
            private readonly Func<Rectangle> getMenuBarBounds;
            private readonly Action closePopup;
            private readonly Action<IntPtr> handleOwnerClick;

            public PopupOutsideClickMessageFilter(Func<bool> isPopupVisible,
                Func<Rectangle> getPopupBounds, Func<IntPtr, bool> isOwnerHit,
                Func<Rectangle> getMenuBarBounds, Action closePopup, Action<IntPtr> handleOwnerClick)
            {
                this.isPopupVisible = isPopupVisible;
                this.getPopupBounds = getPopupBounds;
                this.isOwnerHit = isOwnerHit;
                this.getMenuBarBounds = getMenuBarBounds;
                this.closePopup = closePopup;
                this.handleOwnerClick = handleOwnerClick;
            }

            public bool PreFilterMessage(ref Message message)
            {
                Point mousePosition = Control.MousePosition;
                if ((message.Msg == WmLeftButtonDown || message.Msg == WmLeftButtonDoubleClick) &&
                    isOwnerHit(message.HWnd))
                {
                    // Handle the owner button before WinForms can auto-close the dropdown
                    // and then deliver a second click that would open it again.
                    handleOwnerClick(message.HWnd);
                    return true;
                }

                if (!isPopupVisible()) return false;

                if ((message.Msg == WmMouseActivate || message.Msg == WmLeftButtonDown) &&
                    getMenuBarBounds().Contains(mousePosition) && !isOwnerHit(message.HWnd))
                {
                    closePopup();
                    return false;
                }

                if (message.Msg != WmLeftButtonDown && message.Msg != WmRightButtonDown && message.Msg != WmMiddleButtonDown)
                    return false;

                if (!getPopupBounds().Contains(mousePosition) && !isOwnerHit(message.HWnd))
                    closePopup();

                return false;
            }
        }

        private sealed class ThumbnailLoadRequest
        {
            public Character Character { get; set; }
            public Panel Tile { get; set; }
            public PictureBox Portrait { get; set; }
            public ThumbnailSource Source { get; set; }
            public int Generation { get; set; }
        }

        // Capture settings and progress on the UI thread; workers never enumerate live checklists.
        private sealed class ThumbnailSource
        {
            public readonly string DatabasePath, ImagePath, ThumbnailPath, ImageBackground, CacheKey;
            public readonly int CropOffsetX, CropOffsetY, CropSize;
            public readonly ThumbnailOverlay Overlay;

            public ThumbnailSource(Character character, string databasePath, ThumbnailOverlay overlay)
            {
                DatabasePath = databasePath;
                ImagePath = character.ImagePath;
                ThumbnailPath = character.ThumbnailPath;
                ImageBackground = character.ImageBackground ?? "";
                CropOffsetX = character.Thumbnail?.CropOffsetX ?? 0;
                CropOffsetY = character.Thumbnail?.CropOffsetY ?? 0;
                CropSize = character.Thumbnail?.CropSize ?? 0;
                Overlay = overlay;
                // No file access on a memory-cache hit. Game reloads invalidate these entries.
                CacheKey = databasePath + "\n" + ImagePath + "\n" + ThumbnailPath + "\n" + ImageBackground
                    + "\n" + CropOffsetX + "," + CropOffsetY + "," + CropSize + "," + (int)Overlay;
            }
        }

        private readonly GameDataValidator gameDataValidator;

        public Form1()
        {
            gameDataValidator = new GameDataValidator(T);
            InitializeComponent();
            InstallThemeMenu();
            MinimumSize = new Size(Width - ClientSize.Width + panel1.Width + 228, MinimumSize.Height);
            profileFieldsResizeTimer.Tick += (sender, args) =>
            {
                profileFieldsResizeTimer.Stop();
                if (isAnchorModeActive && richMetadataPopup?.Visible == true &&
                    richMetadataPopup.AnchorControl.Parent == profileFieldsHost)
                {
                    profileFieldsReflowPending = true;
                    return;
                }
                ReflowProfileFields();
            };
            Disposed += (sender, args) =>
            {
                profileFieldsResizeTimer.Dispose();
                profileFieldFont?.Dispose();
            };
            uiToolTip = new ThemeToolTip
            {
                AutoPopDelay = 12000,
                InitialDelay = 550,
                ReshowDelay = 120,
                ShowAlways = true
            };
            Deactivate += (sender, args) => CloseAlternateNamePopup();
            AppMenuStrip.MenuDeactivate += HideMenuToolTip;
            Disposed += (sender, args) =>
            {
                uiToolTip.Dispose();
                menuToolTip.Dispose();
            };
            alternateNameButtonClickFilter = new PopupButtonClickFilter(
                point => alternateNameButton?.Enabled == true && alternateNameButton.IsHandleCreated &&
                    alternateNameButton.RectangleToScreen(alternateNameButton.ClientRectangle).Contains(point),
                ShowAlternateNamePopup);
            Application.AddMessageFilter(alternateNameButtonClickFilter);
            InitializeAnchorMode();
            InitializeProgressReset();
            KeyPreview = true;
            KeyDown += Form1_KeyDown;
            FlowLayoutPanelCharacterGallery.TabStop = true;
            Panel2.Paint += Panel2_Paint;
            InitializeQuickFilterHint();
            StyleFilterControls();
            Panel searchRow = InstallGallerySearchRow();
            InstallRouteFilterBorder();
            InstallGalleryFilterHeader(searchRow);
            CreateLanguageMenu();
            CreateSortingMenu();
            CreateMarkerLayoutMenu();
            CreateProgressOverlayMenu();
            AttachAffiliationPopupDismissalHandlers(AppMenuStrip.Items);
            AppMenuStrip.MenuActivate += CloseAffiliationPopupOnMenuActivation;
            AppMenuStrip.MouseDown += CloseAffiliationPopupOnMenuStripMouseDown;
            CreateAffiliationFilterPopup();
            UpdateUiToolTips();
            searchFocusReleaseFilter = new SearchFocusReleaseMessageFilter(
                () => TextBoxSearch.ContainsFocus,
                () => TextBoxSearch,
                () => affiliationSearchTextBox,
                FocusCharacterGallery);
            Application.AddMessageFilter(searchFocusReleaseFilter);
            galleryKeyboardFilter = new GalleryKeyboardMessageFilter(
                () => ContainsFocus && !TextBoxSearch.ContainsFocus &&
                    affiliationSearchTextBox?.ContainsFocus != true &&
                    affiliationDropDown?.Visible != true && advancedCompletionPopup?.Visible != true &&
                    quickCompletionPopup?.Visible != true &&
                    !AppMenuStrip.ContainsFocus,
                NavigateCharacterGalleryKey);
            Application.AddMessageFilter(galleryKeyboardFilter);
            EnableDoubleBuffering(FlowLayoutPanelCharacterGallery);
            FlowLayoutPanelCharacterGallery.Paint += PaintGalleryGroupOutlines;
            FlowLayoutPanelCharacterGallery.Scroll += QueueGalleryOutlineRedraw;
            FlowLayoutPanelCharacterGallery.MouseWheel += QueueGalleryOutlineRedraw;
            EnableDoubleBuffering(FlowLayoutPanelDetails);
            FlowLayoutPanelCharacterGallery.InstallScrollBar(() => QueueGalleryOutlineRedraw(this, EventArgs.Empty));
            FlowLayoutPanelDetails.InstallScrollBar();
            MetadataFilterButton.Click += (sender, args) => OpenMetadataFilter();
            AffiliationFilterButton.KeyDown += AffiliationFilterButton_KeyDown;
            LocationChanged += Form1_LocationChanged;
            SizeChanged += Form1_SizeChanged;
            FlowLayoutPanelDetails.SizeChanged += FlowLayoutPanelDetails_SizeChanged;
            FormClosed += Form1_FormClosed;
        }

        private Panel InstallGallerySearchRow()
        {
            var searchRow = new Panel
            {
                Location = TextBoxSearch.Location,
                Size = new Size(TextBoxSearch.Width, 24),
                Anchor = TextBoxSearch.Anchor
            };
            galleryCountLabel = new Label
            {
                Dock = DockStyle.Right,
                TextAlign = ContentAlignment.MiddleRight,
                Text = "0/0",
                ForeColor = Color.FromArgb(94, 104, 113),
                Font = AppMenuStrip.Font,
                Padding = new Padding(6, 0, 2, 0)
            };
            var borderPanel = new Panel
            {
                Dock = DockStyle.Fill,
                // The borderless single-line TextBox renders its text too close to the top.
                // Keep its client height unchanged while shifting it down two pixels.
                Padding = new Padding(3, 5, 1, 0),
                BackColor = Color.White
            };
            panel1.Controls.Remove(TextBoxSearch);
            TextBoxSearch.BorderStyle = BorderStyle.None;
            TextBoxSearch.TextAlign = HorizontalAlignment.Left;
            TextBoxSearch.RightToLeft = RightToLeft.No;
            TextBoxSearch.Dock = DockStyle.Fill;
            borderPanel.Controls.Add(TextBoxSearch);
            borderPanel.Paint += (sender, args) =>
            {
                using (var border = new Pen(darkTheme ? DarkControlBorder : Color.FromArgb(213, 222, 226)))
                    args.Graphics.DrawRectangle(border, 0, 0, borderPanel.Width - 1, borderPanel.Height - 1);
            };
            searchRow.Controls.Add(borderPanel);
            searchRow.Controls.Add(galleryCountLabel);
            panel1.Controls.Add(searchRow);
            searchRow.BringToFront();
            return searchRow;
        }
        private sealed class CompositedPanel : Panel
        {
            protected override CreateParams CreateParams
            {
                get
                {
                    const int WS_EX_COMPOSITED = 0x02000000;
                    var parameters = base.CreateParams;
                    parameters.ExStyle |= WS_EX_COMPOSITED;
                    return parameters;
                }
            }
        }

        private void InstallGalleryFilterHeader(Panel searchRow)
        {
            // Present the adjacent filter buttons and search field in a single paint pass.
            var header = new CompositedPanel
            {
                Size = new Size(panel1.ClientSize.Width, FlowLayoutPanelCharacterGallery.Top),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                TabIndex = PanelStatusFilter.TabIndex
            };
            header.Paint += MainContentPanel_Paint;
            panel1.Controls.Add(header);
            header.Controls.AddRange(new Control[]
            {
                PanelStatusFilter, searchRow, AffiliationFilterButton, MetadataFilterButton, routeFilterButton
            });
            header.BringToFront();
        }

        private void InstallRouteFilterBorder()
        {
            panel1.Controls.Remove(RouteFilterComboBox);
            RouteFilterComboBox.Visible = false;
            routeFilterButton = new Button
            {
                Location = RouteFilterComboBox.Location,
                Size = new Size(RouteFilterComboBox.Width, MetadataFilterButton.Height),
                Name = "RouteFilterButton",
                Text = T("All Routes"),
                TabIndex = RouteFilterComboBox.TabIndex,
                Visible = false,
                TextAlign = ContentAlignment.MiddleLeft
            };
            routeFilterButton.TabStop = false;
            routeFilterButton.FlatStyle = FlatStyle.Flat;
            routeFilterButton.FlatAppearance.BorderSize = 1;
            routeFilterButton.FlatAppearance.BorderColor = Color.FromArgb(213, 222, 226);
            routeFilterButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(239, 248, 243);
            routeFilterButton.FlatAppearance.MouseDownBackColor = Color.FromArgb(221, 235, 228);
            routeFilterButton.BackColor = Color.White;
            routeFilterButton.ForeColor = Color.FromArgb(48, 60, 66);
            routeFilterButton.UseVisualStyleBackColor = false;
            routeFilterButton.KeyDown += RouteFilterButton_KeyDown;
            panel1.Controls.Add(routeFilterButton);
            routeFilterButton.BringToFront();
            UpdateGalleryFilterLayout();
        }

        private void UpdateGalleryCountLabel(int visibleCount)
        {
            if (galleryCountLabel == null) return;
            string total = allCharacters.Count.ToString();
            // Reserve the widest count for this profile so filtering does not resize the search box.
            string widest = new string('0', total.Length);
            galleryCountLabel.Width = TextRenderer.MeasureText(widest + "/" + widest, galleryCountLabel.Font).Width
                + galleryCountLabel.Padding.Horizontal + 4;
            galleryCountLabel.Text = visibleCount.ToString() + "/" + total;
        }

        private void StyleFilterControls()
        {
            // Prefer crisp native WinForms rendering over hand-drawn rounded borders.
            AppMenuStrip.Renderer = new RoundedTopMenuRenderer();
            AppMenuStrip.BackColor = Color.FromArgb(216, 222, 228);
            AppMenuStrip.ForeColor = Color.FromArgb(48, 60, 66);
            TextBoxSearch.BorderStyle = BorderStyle.FixedSingle;
            TextBoxSearch.BackColor = Color.White;
            TextBoxSearch.ForeColor = Color.FromArgb(48, 60, 66);

            CreateQuickCompletionFilters();

            advancedStatusFilterButton = new SingleClickButton
            {
                Name = "AdvancedStatusFilterButton",
                Text = "…",
                AccessibleName = T("Advanced completion filters"),
                TabIndex = 5,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = Color.FromArgb(48, 60, 66),
                UseVisualStyleBackColor = false
            };
            advancedStatusFilterButton.Click += (sender, args) => ToggleAdvancedCompletionPopup();
            PanelStatusFilter.Controls.Add(advancedStatusFilterButton);
            PanelStatusFilter.SizeChanged += (sender, args) => LayoutStatusFilters();
            UpdateStatusFilterAppearance();
            LayoutStatusFilters();

            AffiliationFilterButton.FlatStyle = FlatStyle.Flat;
            AffiliationFilterButton.FlatAppearance.BorderSize = 1;
            AffiliationFilterButton.FlatAppearance.BorderColor = Color.FromArgb(213, 222, 226);
            AffiliationFilterButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(239, 248, 243);
            AffiliationFilterButton.BackColor = Color.White;
            AffiliationFilterButton.ForeColor = Color.FromArgb(48, 60, 66);
            AffiliationFilterButton.TextAlign = ContentAlignment.MiddleLeft;
            AffiliationFilterButton.UseVisualStyleBackColor = false;

            MetadataFilterButton.FlatStyle = FlatStyle.Flat;
            MetadataFilterButton.FlatAppearance.BorderSize = 1;
            MetadataFilterButton.FlatAppearance.BorderColor = Color.FromArgb(213, 222, 226);
            MetadataFilterButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(239, 248, 243);
            MetadataFilterButton.FlatAppearance.MouseDownBackColor = Color.FromArgb(221, 235, 228);
            MetadataFilterButton.BackColor = Color.White;
            MetadataFilterButton.ForeColor = Color.FromArgb(48, 60, 66);
            MetadataFilterButton.TextAlign = ContentAlignment.MiddleLeft;
            MetadataFilterButton.UseVisualStyleBackColor = false;
        }

        private void Panel2_Paint(object sender, PaintEventArgs e)
        {
            using (var divider = new Pen(darkTheme ? Color.FromArgb(60, 69, 82) : Color.FromArgb(213, 222, 226), 1f))
            {
                e.Graphics.DrawLine(divider, 0, 0, 0, Panel2.ClientSize.Height);
                e.Graphics.DrawLine(divider, 0, 0, Panel2.ClientSize.Width, 0);
            }
        }

        private void MainContentPanel_Paint(object sender, PaintEventArgs e)
        {
            using (var divider = new Pen(darkTheme ? Color.FromArgb(60, 69, 82) : Color.FromArgb(213, 222, 226), 1f))
                e.Graphics.DrawLine(divider, 0, 0, panel1.ClientSize.Width, 0);
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            LoadGameSelection();
            ApplyTheme();
            ApplyUiLanguage();
            if (!gameDataValidator.TryReadCharacterDatabase(charactersDatabasePath, out List<Character> startupCharacters, out string startupError))
            {
                if (activeGameId == "custom")
                {
                    ShowErrorDialog(T("The saved custom game could not be loaded. DaiAkuji will open instead.") +
                        Environment.NewLine + Environment.NewLine + startupError,
                        T("Character data could not be loaded"), MessageBoxIcon.Warning);
                    activeGameId = "daiakuji";
                    customGameDatabasePath = null;
                    charactersDatabasePath = GetBuiltInDatabasePath(activeGameId);
                    if (!gameDataValidator.TryReadCharacterDatabase(charactersDatabasePath, out startupCharacters, out startupError))
                    {
                        ShowErrorDialog(startupError, T("Character data could not be loaded"));
                        Close();
                        return;
                    }
                }
                else
                {
                    ShowErrorDialog(startupError, T("Character data could not be loaded"));
                    Close();
                    return;
                }
            }
            allCharacters = startupCharacters;
            SetGameProgressPaths();

            // Load the route list for the game selected at startup before filling the filters.
            LoadRouteDefinitions();

            // 2. Populate the affiliation filter before filling the list.
            PopulateAffiliationFilter();

            // 3. Set the search box placeholder.
            TextBoxSearch.SetHint(T("Search..."), darkTheme);

            // 4. Load saved user progress from the portable data folder.
            LoadProgress();
            ApplyNoCharacterClearDefaults();
            LoadSectionStates();

            // 5. Connect filter and checkbox events.
            TextBoxSearch.TextChanged += TextBoxSearch_TextChanged;
            GameDaiAkujiMenuItem.Click += GameDaiAkujiMenuItem_Click;
            GameDaiBanchouMenuItem.Click += GameDaiBanchouMenuItem_Click;
            GameDaiTeikokuMenuItem.Click += GameDaiTeikokuMenuItem_Click;
            GameSengokuRanceMenuItem.Click += GameSengokuRanceMenuItem_Click;
            GameCustomMenuItem.Click += GameCustomMenuItem_Click;
            OpenDataFolderMenuItem.Click += OpenDataFolderMenuItem_Click;
            OpenProgressFolderMenuItem.Click += OpenProgressFolderMenuItem_Click;
            ValidateJsonFilesMenuItem.Click += ValidateJsonFilesMenuItem_Click;
            ThumbnailGuideMenuItem.Click += ThumbnailGuideMenuItem_Click;
            CustomGameGuideMenuItem.Click += CustomGameGuideMenuItem_Click;
            AboutMenuItem.Click += AboutMenuItem_Click;
            UpdateGameMenuState();

            // 6. Fill the gallery using the loaded data and active filters.
            RefreshCharacterGallery();
            ActiveControl = FlowLayoutPanelCharacterGallery;
        }

        #region Game selection and per-game storage

        private void LoadGameSelection()
        {
            if (!File.Exists(gameSelectionFilePath))
                return;

            try
            {
                var settings = (new JavaScriptSerializer { MaxJsonLength = int.MaxValue }).Deserialize<Dictionary<string, string>>(File.ReadAllText(gameSelectionFilePath));
                darkTheme = settings != null && settings.TryGetValue("Theme", out string theme) && theme == "Dark";
                if (settings != null && settings.TryGetValue("UiLanguage", out string savedLanguage)
                    && (savedLanguage == "en" || savedLanguage == "it" || savedLanguage == "es" || savedLanguage == "zh" || savedLanguage == "ja"))
                    uiLanguage = savedLanguage;
                if (settings != null && settings.TryGetValue("GallerySortMode", out string sortMode))
                    alphabeticalGallerySort = string.Equals(sortMode, "alphabetical", StringComparison.OrdinalIgnoreCase);
                if (settings != null && settings.TryGetValue("SmartSorting", out string savedSmartSorting)
                    && bool.TryParse(savedSmartSorting, out bool enabled))
                    smartSortingEnabled = enabled;
                if (settings != null && settings.TryGetValue("AffiliationHeaders", out string savedHeaders)
                    && bool.TryParse(savedHeaders, out bool headersEnabled))
                    affiliationHeadersEnabled = headersEnabled;
                if (settings != null && settings.TryGetValue("GalleryMarkerLayout", out string layout))
                {
                    switch (layout?.ToLowerInvariant())
                    {
                        case "below": galleryMarkerLayout = MarkerLayout.Below; break;
                        case "beside": galleryMarkerLayout = MarkerLayout.Beside; break;
                        case "none": galleryMarkerLayout = MarkerLayout.None; break;
                        default: galleryMarkerLayout = MarkerLayout.Overlay; break;
                    }
                }
                if (settings != null && settings.TryGetValue("ProgressOverlayScope", out string overlayScope)
                    && Enum.TryParse(overlayScope, true, out ProgressOverlayScope parsedScope)
                    && Enum.IsDefined(typeof(ProgressOverlayScope), parsedScope))
                    progressOverlayScope = parsedScope;
                if (settings != null && settings.TryGetValue("HideProgressOverlays", out string savedOverlayVisibility)
                    && bool.TryParse(savedOverlayVisibility, out bool hidden))
                    hideProgressOverlays = hidden;
                string savedGame = null;
                if (settings != null && settings.TryGetValue("ActiveGame", out savedGame)
                    && (savedGame == "daiakuji" || savedGame == "daibanchou" || savedGame == "daiteikoku" || savedGame == "sengokurance"))
                {
                    activeGameId = savedGame;
                    charactersDatabasePath = GetBuiltInDatabasePath(savedGame);
                }
                else if (settings != null && savedGame == "custom"
                    && settings.TryGetValue("CustomCharactersDatabasePath", out string savedDatabasePath)
                    && File.Exists(savedDatabasePath))
                {
                    activeGameId = "custom";
                    customGameDatabasePath = Path.GetFullPath(savedDatabasePath);
                    charactersDatabasePath = customGameDatabasePath;
                }
            }
            catch (Exception ex)
            {
                ShowErrorDialog("Could not load the saved game selection: " + ex.Message, "Game Selection", MessageBoxIcon.Warning);
            }
        }

        private void SetGameProgressPaths()
        {
            if (activeGameId != "custom")
            {
                // Preserve DaiAkuji's existing portable save paths; give each additional built-in game its own folder.
                string gameProgressFolder = activeGameId == "daiakuji"
                    ? applicationDataFolder
                    : Path.Combine(applicationDataFolder, activeGameId);
                saveFilePath = Path.Combine(gameProgressFolder, "progress.json");
                sectionStateFilePath = Path.Combine(gameProgressFolder, "section_state.json");
                return;
            }

            // The database path is the profile identity: different JSON files get isolated progress.
            string normalizedPath = Path.GetFullPath(customGameDatabasePath).ToLowerInvariant();
            byte[] hash;
            using (SHA256 sha = SHA256.Create())
                hash = sha.ComputeHash(Encoding.UTF8.GetBytes(normalizedPath));
            string fullProfileId = BitConverter.ToString(hash).Replace("-", string.Empty);
            string shortProfileId = fullProfileId.Substring(0, 10);
            string databaseFileName = Path.GetFileName(customGameDatabasePath);
            string profileName = string.Equals(databaseFileName, "characters.json", StringComparison.OrdinalIgnoreCase)
                ? Path.GetFileName(Path.GetDirectoryName(customGameDatabasePath))
                : Path.GetFileNameWithoutExtension(customGameDatabasePath);
            profileName = SanitizeProfileFolderName(profileName);

            string customProfilesFolder = Path.Combine(applicationDataFolder, "CustomGames");
            string legacyProgressFolder = Path.Combine(customProfilesFolder, fullProfileId);
            string customProgressFolder = Path.Combine(customProfilesFolder, profileName + "-" + shortProfileId);

            // Rename the earlier full-hash folder on first use; if that fails, keep reading it.
            if (Directory.Exists(legacyProgressFolder))
            {
                try
                {
                    if (!Directory.Exists(customProgressFolder))
                    {
                        Directory.CreateDirectory(customProfilesFolder);
                        Directory.Move(legacyProgressFolder, customProgressFolder);
                    }
                    else
                    {
                        CopyMissingProfileFiles(legacyProgressFolder, customProgressFolder);
                    }
                }
                catch (IOException)
                {
                    customProgressFolder = legacyProgressFolder;
                }
                catch (UnauthorizedAccessException)
                {
                    customProgressFolder = legacyProgressFolder;
                }
            }

            saveFilePath = Path.Combine(customProgressFolder, "progress.json");
            sectionStateFilePath = Path.Combine(customProgressFolder, "section_state.json");
        }

        private static string SanitizeProfileFolderName(string name)
        {
            // Keep the profile name recognizable while removing characters Windows forbids in paths.
            var safeName = new StringBuilder();
            bool previousWasSeparator = false;
            foreach (char character in name ?? string.Empty)
            {
                bool keepCharacter = char.IsLetterOrDigit(character) || character == '-' || character == '_';
                if (keepCharacter)
                {
                    safeName.Append(character);
                    previousWasSeparator = false;
                }
                else if (!previousWasSeparator && safeName.Length > 0)
                {
                    safeName.Append('_');
                    previousWasSeparator = true;
                }
            }

            string result = safeName.ToString().Trim('_');
            if (string.IsNullOrWhiteSpace(result))
                result = "Custom_Game";
            if (result.Length > 32)
                result = result.Substring(0, 32).TrimEnd('_');

            string[] reservedNames = { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };
            if (reservedNames.Contains(result, StringComparer.OrdinalIgnoreCase))
                result = "Game_" + result;

            return result;
        }

        private static void CopyMissingProfileFiles(string sourceFolder, string destinationFolder)
        {
            // Preserve files already written to the new location; never overwrite existing progress.
            foreach (string sourceFile in Directory.GetFiles(sourceFolder, "*", SearchOption.AllDirectories))
            {
                if (sourceFile.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                    continue;

                string relativePath = sourceFile.Substring(sourceFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Length)
                    .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string destinationFile = Path.Combine(destinationFolder, relativePath);
                if (File.Exists(destinationFile))
                    continue;

                Directory.CreateDirectory(Path.GetDirectoryName(destinationFile));
                File.Copy(sourceFile, destinationFile);
            }
        }

        #endregion

        #region Game switching and help commands

        private string T(string text) => Localization.Get(text, uiLanguage);

        private void CreateLanguageMenu()
        {
            languageMenuItem = new ToolStripMenuItem("Language");
            foreach (var option in new[] { new[] { "English", "en" }, new[] { "Italiano", "it" }, new[] { "Español", "es" }, new[] { "简体中文", "zh" }, new[] { "日本語", "ja" } })
            {
                var item = new ToolStripMenuItem(option[0]) { Tag = option[1], CheckOnClick = false };
                item.Click += (sender, e) =>
                {
                    uiLanguage = (string)((ToolStripMenuItem)sender).Tag;
                    ApplyUiLanguage();
                    SaveGameSelection();
                };
                languageMenuItem.DropDownItems.Add(item);
            }
            AppMenuStrip.Items.Insert(2, languageMenuItem);
        }

        private void CreateSortingMenu()
        {
            sortingMenuItem = new ToolStripMenuItem();
            affiliationSortMenuItem = new ToolStripMenuItem { CheckOnClick = false };
            alphabeticalSortMenuItem = new ToolStripMenuItem { CheckOnClick = false };
            affiliationSortMenuItem.Click += (sender, e) => SetGallerySortMode(false);
            alphabeticalSortMenuItem.Click += (sender, e) => SetGallerySortMode(true);
            sortingMenuItem.DropDownItems.Add(affiliationSortMenuItem);
            sortingMenuItem.DropDownItems.Add(alphabeticalSortMenuItem);
            smartSortingMenuItem = new ToolStripMenuItem();
            smartSortingMenuItem.Click += (sender, e) =>
            {
                smartSortingEnabled = !smartSortingEnabled;
                UpdateGallerySortingMenuText();
                UpdateCharacterGalleryAfterProgressChange(refreshTileImages: false);
                SaveGameSelection();
            };
            sortingMenuItem.DropDownItems.Add(new ToolStripSeparator());
            sortingMenuItem.DropDownItems.Add(smartSortingMenuItem);
            affiliationHeadersMenuItem = new ToolStripMenuItem();
            affiliationHeadersMenuItem.Click += (sender, e) =>
            {
                if (alphabeticalGallerySort) return;
                affiliationDropDown?.Close();
                affiliationHeadersEnabled = !affiliationHeadersEnabled;
                UpdateGallerySortingMenuText();
                RefreshCharacterGallery();
                SaveGameSelection();
            };
            sortingMenuItem.DropDownItems.Add(affiliationHeadersMenuItem);
            AppMenuStrip.Items.Insert(1, sortingMenuItem);
            UpdateGallerySortingMenuText();
        }

        private void CreateMarkerLayoutMenu()
        {
            markerLayoutMenu = new ToolStripMenuItem();
            thumbnailCirclesItem = new ToolStripMenuItem();
            badgesBelowItem = new ToolStripMenuItem();
            thumbnailCirclesItem.Click += (sender, args) => SetMarkerLayout(MarkerLayout.Overlay);
            badgesBelowItem.Click += (sender, args) => SetMarkerLayout(MarkerLayout.Below);
            badgesBesideItem = new ToolStripMenuItem();
            badgesBesideItem.Click += (sender, args) => SetMarkerLayout(MarkerLayout.Beside);
            noMarkersItem = new ToolStripMenuItem();
            noMarkersItem.Click += (sender, args) => SetMarkerLayout(MarkerLayout.None);
            markerLayoutMenu.DropDownItems.AddRange(new ToolStripItem[] { thumbnailCirclesItem, badgesBelowItem, badgesBesideItem, noMarkersItem });
            AppMenuStrip.Items.Insert(AppMenuStrip.Items.IndexOf(sortingMenuItem) + 1, markerLayoutMenu);
            UpdateMarkerLayoutMenu();
        }

        private void UpdateMarkerLayoutMenu()
        {
            if (markerLayoutMenu == null) return;
            markerLayoutMenu.Text = T("Markers");
            thumbnailCirclesItem.Text = T("Markers on thumbnails");
            badgesBelowItem.Text = T("Badges below thumbnails");
            badgesBesideItem.Text = T("Badges beside thumbnail");
            noMarkersItem.Text = T("No markers");
            thumbnailCirclesItem.Checked = galleryMarkerLayout == MarkerLayout.Overlay;
            badgesBelowItem.Checked = galleryMarkerLayout == MarkerLayout.Below;
            badgesBesideItem.Checked = galleryMarkerLayout == MarkerLayout.Beside;
            noMarkersItem.Checked = galleryMarkerLayout == MarkerLayout.None;
        }

        private void SetMarkerLayout(MarkerLayout layout)
        {
            if (galleryMarkerLayout == layout) return;
            galleryMarkerLayout = layout;
            UpdateMarkerLayoutMenu();
            RefreshCharacterGallery();
            SaveGameSelection();
        }

        private void CreateProgressOverlayMenu()
        {
            progressOverlayMenu = new ToolStripMenuItem();
            progressOverlayCombinationMenu = new ToolStripMenuItem();

            void AddScope(ToolStripMenuItem menu, ProgressOverlayScope scope)
            {
                var item = new ToolStripMenuItem { Tag = scope };
                item.Click += (sender, args) => SetProgressOverlayScope(scope);
                menu.DropDownItems.Add(item);
            }

            AddScope(progressOverlayMenu, ProgressOverlayScope.All);
            AddScope(progressOverlayMenu, ProgressOverlayScope.CG);
            AddScope(progressOverlayMenu, ProgressOverlayScope.CharacterClear);
            AddScope(progressOverlayMenu, ProgressOverlayScope.Recruitment);
            AddScope(progressOverlayCombinationMenu, ProgressOverlayScope.RecruitmentAndCharacterClear);
            AddScope(progressOverlayCombinationMenu, ProgressOverlayScope.RecruitmentAndCG);
            AddScope(progressOverlayCombinationMenu, ProgressOverlayScope.CharacterClearAndCG);
            progressOverlayMenu.DropDownItems.Add(progressOverlayCombinationMenu);

            hideProgressOverlaysItem = new ToolStripMenuItem();
            hideProgressOverlaysItem.Click += (sender, args) =>
            {
                hideProgressOverlays = !hideProgressOverlays;
                UpdateProgressOverlayMenu();
                UpdateCharacterGalleryAfterProgressChange(refreshAllTileImages: true);
                SaveGameSelection();
            };
            progressOverlayMenu.DropDownItems.Add(new ToolStripSeparator());
            progressOverlayMenu.DropDownItems.Add(hideProgressOverlaysItem);
            AppMenuStrip.Items.Insert(AppMenuStrip.Items.IndexOf(markerLayoutMenu) + 1, progressOverlayMenu);
            UpdateProgressOverlayMenu();
        }

        private void UpdateProgressOverlayMenu()
        {
            if (progressOverlayMenu == null) return;
            progressOverlayMenu.Text = T("Progress overlay");
            progressOverlayCombinationMenu.Text = T("Combination");
            hideProgressOverlaysItem.Text = T("Hide status overlays");
            hideProgressOverlaysItem.Checked = hideProgressOverlays;
            var combinations = progressOverlayCombinationMenu.DropDownItems.OfType<ToolStripMenuItem>();
            foreach (var item in progressOverlayMenu.DropDownItems.OfType<ToolStripMenuItem>().Concat(combinations))
            {
                if (!(item.Tag is ProgressOverlayScope scope)) continue;
                switch (scope)
                {
                    case ProgressOverlayScope.CG: item.Text = "CG"; break;
                    case ProgressOverlayScope.CharacterClear: item.Text = "CL — " + T("Character Clear"); break;
                    case ProgressOverlayScope.Recruitment: item.Text = "R — " + T("Recruitment"); break;
                    case ProgressOverlayScope.RecruitmentAndCharacterClear: item.Text = "R + CL"; break;
                    case ProgressOverlayScope.RecruitmentAndCG: item.Text = "R + CG"; break;
                    case ProgressOverlayScope.CharacterClearAndCG: item.Text = "CL + CG"; break;
                    default: item.Text = T("All"); break;
                }
                item.Checked = progressOverlayScope == scope;
            }
            progressOverlayCombinationMenu.Checked = combinations.Any(item => item.Checked);
        }

        private void SetProgressOverlayScope(ProgressOverlayScope scope)
        {
            if (progressOverlayScope == scope) return;
            progressOverlayScope = scope;
            UpdateProgressOverlayMenu();
            UpdateCharacterGalleryAfterProgressChange(refreshAllTileImages: true);
            SaveGameSelection();
        }

        private void SetGallerySortMode(bool alphabetical)
        {
            if (alphabeticalGallerySort == alphabetical) return;
            affiliationDropDown?.Close();
            alphabeticalGallerySort = alphabetical;
            UpdateGallerySortingMenuText();
            SaveGameSelection();
            RefreshCharacterGallery();
        }

        private void UpdateGallerySortingMenuText()
        {
            UpdateGalleryFilterLayout();
            if (sortingMenuItem == null) return;
            UpdateMarkerLayoutMenu();
            UpdateProgressOverlayMenu();
            sortingMenuItem.Text = T("Sorting");
            affiliationSortMenuItem.Text = T("Affiliation");
            alphabeticalSortMenuItem.Text = T("Alphabetical");
            sortingMenuItem.ToolTipText = T("Choose the gallery's base order. Favorites and filters still take priority.");
            affiliationSortMenuItem.ToolTipText = T("Keep the database's affiliation order.");
            alphabeticalSortMenuItem.ToolTipText = T("Sort characters alphabetically within the current filters.");
            affiliationSortMenuItem.Checked = !alphabeticalGallerySort;
            alphabeticalSortMenuItem.Checked = alphabeticalGallerySort;
            smartSortingMenuItem.Text = T("Smart sorting");
            smartSortingMenuItem.ToolTipText = T("Turning this off stops automatic reordering. Progress overlays, favorites and Send to bottom still work.");
            smartSortingMenuItem.Checked = smartSortingEnabled;
            affiliationHeadersMenuItem.Text = T("Show affiliation headers");
            affiliationHeadersMenuItem.Enabled = !alphabeticalGallerySort;
            affiliationHeadersMenuItem.Checked = ShowAffiliationHeaders;
        }

        private void UpdateUiToolTips()
        {
            if (uiToolTip == null) return;

            uiToolTip.SetToolTip(AffiliationFilterButton, T("Choose one or more affiliations to filter the gallery."));
            uiToolTip.SetToolTip(routeFilterButton, T("Choose one or more routes to filter the gallery."));
            uiToolTip.SetToolTip(TextBoxSearch, T("Type to find characters. Click outside the search box, then use the arrow keys to browse the gallery."));
            string galleryCountHint = T("Characters currently shown in the gallery / total.");
            galleryCountLabel.AccessibleName = galleryCountHint;
            uiToolTip.SetToolTip(galleryCountLabel, galleryCountHint);
            AppMenuStrip.ShowItemToolTips = !darkTheme;
            ValidateJsonFilesMenuItem.ToolTipText = T("Check the active character database and optional ui.json for problems.");
            UpdateGallerySortingMenuText();
        }

        private void ApplyUiLanguage()
        {
            GameMenuItem.Text = T("Game");
            GameDaiAkujiMenuItem.Text = T("DaiAkuji");
            GameDaiBanchouMenuItem.Text = T("DaiBanchou");
            GameDaiTeikokuMenuItem.Text = T("DaiTeikoku");
            GameSengokuRanceMenuItem.Text = T("Sengoku Rance");
            GameCustomMenuItem.Text = T("Custom Game...");
            OptionsMenuItem.Text = T("Options");
            UpdateProgressResetMenuText();
            UpdateAnchorModeMenuLabel();
            OpenDataFolderMenuItem.Text = T("Open Active Data Folder");
            OpenProgressFolderMenuItem.Text = T("Open Progress Folder");
            ValidateJsonFilesMenuItem.Text = T("Validate JSON Files");
            UpdateUiToolTips();
            HelpMenuItem.Text = T("Help");
            ThumbnailGuideMenuItem.Text = T("Thumbnail Settings Guide");
            CustomGameGuideMenuItem.Text = T("Custom Game Setup Guide");
            AboutMenuItem.Text = T("About ACCT");
            languageMenuItem.Text = T("Language");
            UpdateGallerySortingMenuText();
            foreach (ToolStripMenuItem item in languageMenuItem.DropDownItems)
                item.Checked = (string)item.Tag == uiLanguage;
            advancedStatusFilterButton.AccessibleName = T("Advanced completion filters");
            UpdateStatusFilterAppearance();
            LayoutStatusFilters();
            TextBoxSearch.SetHint(T("Search..."), darkTheme);
            UpdateGameMenuState();
            UpdateAffiliationPopupText();
            UpdateAffiliationFilterButtonText();
            UpdateRouteFilterButtonText();
            UpdateMetadataButtonText();
            if (selectedCharacter != null)
            {
                Character current = selectedCharacter;
                DisplayCharacterDetails(current);
                UpdateStatusBadge();
            }
        }

        private void SaveGameSelection()
        {
            try
            {
                var settings = new Dictionary<string, string>
                {
                    { "ActiveGame", activeGameId },
                    { "CustomCharactersDatabasePath", customGameDatabasePath ?? string.Empty },
                    { "UiLanguage", uiLanguage },
                    { "Theme", darkTheme ? "Dark" : "Light" },
                    { "GallerySortMode", alphabeticalGallerySort ? "alphabetical" : "affiliation" },
                    { "SmartSorting", smartSortingEnabled.ToString() },
                    { "AffiliationHeaders", affiliationHeadersEnabled.ToString() },
                    { "GalleryMarkerLayout", galleryMarkerLayout == MarkerLayout.Overlay ? "circles" : galleryMarkerLayout.ToString().ToLowerInvariant() },
                    { "ProgressOverlayScope", progressOverlayScope.ToString() },
                    { "HideProgressOverlays", hideProgressOverlays.ToString() }
                };
                WriteJsonAtomically(gameSelectionFilePath, settings);
            }
            catch (Exception ex)
            {
                ShowErrorDialog("Could not save the game selection: " + ex.Message, "Game Selection", MessageBoxIcon.Warning);
            }
        }

        private void GameDaiAkujiMenuItem_Click(object sender, EventArgs e)
        {
            SwitchBuiltInGame("daiakuji");
        }

        private void GameDaiBanchouMenuItem_Click(object sender, EventArgs e)
        {
            SwitchBuiltInGame("daibanchou");
        }

        private void GameDaiTeikokuMenuItem_Click(object sender, EventArgs e)
        {
            SwitchBuiltInGame("daiteikoku");
        }

        private void GameSengokuRanceMenuItem_Click(object sender, EventArgs e)
        {
            SwitchBuiltInGame("sengokurance");
        }

        private void SwitchBuiltInGame(string gameId)
        {
            if (activeGameId == gameId)
                return;


            activeGameId = gameId;
            customGameDatabasePath = null;
            charactersDatabasePath = GetBuiltInDatabasePath(gameId);
            SetGameProgressPaths();
            SaveGameSelection();
            ReloadActiveGame();
        }

        private static string GetBuiltInDatabasePath(string gameId)
        {
            string folderName = gameId == "daibanchou" ? "DaiBanchou"
                : gameId == "daiteikoku" ? "DaiTeikoku"
                : gameId == "sengokurance" ? "Sengoku Rance" : "DaiAkuji";
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GameData", folderName, "characters.json");
        }

        private void GameCustomMenuItem_Click(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog
            {
                Title = T("Select custom game JSON data"),
                Filter = T("JSON files (*.json)|*.json|Character database (characters.json)|characters.json"),
                FilterIndex = 1,
                CheckFileExists = true,
                Multiselect = false,
                InitialDirectory = GetCustomGameInitialDirectory()
            })
            {
                if (ShowWithAnchorOwner(owner => dialog.ShowDialog(owner)) != DialogResult.OK)
                    return;

                string databasePath = Path.GetFullPath(dialog.FileName);
                if (string.Equals(Path.GetFileName(databasePath), "ui.json", StringComparison.OrdinalIgnoreCase))
                {
                    string adjacentDatabasePath = Path.Combine(Path.GetDirectoryName(databasePath), "characters.json");
                    if (!File.Exists(adjacentDatabasePath))
                    {
                        ShowErrorDialog("The selected ui.json has no characters.json beside it.", T("Custom Game..."));
                        return;
                    }
                    databasePath = adjacentDatabasePath;
                }

                if (!gameDataValidator.TryReadCharacterDatabase(databasePath, out _, out string loadError))
                {
                    ShowErrorDialog(T("Loading was stopped because the character data has critical problems:") +
                        Environment.NewLine + Environment.NewLine + loadError + Environment.NewLine + Environment.NewLine +
                        T("Correct the critical issues and try again."),
                        T("Character data could not be loaded"), MessageBoxIcon.Error);
                    return;
                }

                activeGameId = "custom";
                customGameDatabasePath = databasePath;
                charactersDatabasePath = customGameDatabasePath;
                SetGameProgressPaths();
                SaveGameSelection();
                ReloadActiveGame();
            }
        }

        private string GetCustomGameInitialDirectory()
        {
            string applicationFolder = AppDomain.CurrentDomain.BaseDirectory;
            string customGamesFolder = Path.Combine(applicationFolder, "CustomGames");

            try
            {
                Directory.CreateDirectory(customGamesFolder);
                return customGamesFolder;
            }
            catch (UnauthorizedAccessException)
            {
                return applicationFolder;
            }
            catch (IOException)
            {
                return applicationFolder;
            }
        }

        private void ReloadActiveGame()
        {
            if (!gameDataValidator.TryReadCharacterDatabase(charactersDatabasePath, out List<Character> loadedCharacters, out string loadError))
            {
                ShowErrorDialog(T("Loading was stopped because the character data has critical problems:") +
                    Environment.NewLine + Environment.NewLine + loadError + Environment.NewLine + Environment.NewLine +
                    T("The currently open game was kept unchanged."),
                    T("Character data could not be loaded"), MessageBoxIcon.Error);
                return;
            }

            // Show a stable skeleton before the synchronous gallery rebuild starts.
            ShowDetailsLoadingPlaceholder();
            isSwitchingGame = true;
            IntPtr detailsHandle = FlowLayoutPanelDetails.IsHandleCreated && IsWindowVisible(FlowLayoutPanelDetails.Handle)
                ? FlowLayoutPanelDetails.Handle : IntPtr.Zero;
            if (detailsHandle != IntPtr.Zero)
                SendWindowMessage(detailsHandle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);

            FlowLayoutPanelDetails.SuspendLayout();
            try
            {
                // Clear the old scroll offset before any controls are removed or replaced.
                FlowLayoutPanelDetails.AutoScrollPosition = Point.Empty;
                selectedCharacter = null;
                ClearCharacterGallery();
                // A game switch resets both panels together; gallery refresh normally preserves its scroll position.
                FlowLayoutPanelCharacterGallery.AutoScrollPosition = Point.Empty;
                allCharacters.Clear();
                ClearThumbnailCache();
                ClearAvatarCache();

                allCharacters = loadedCharacters;
                LoadRouteDefinitions();
                PopulateAffiliationFilter();
                LoadProgress();
                ApplyNoCharacterClearDefaults();
                LoadSectionStates();
                advancedCompletionPopup?.Close();
                galleryFilters.AdvancedCompletionConditions.Clear();
                galleryFilters.MatchAnyAdvancedCondition = false;
                galleryFilters.QuickCompletionStatus = null;
                galleryFilters.QuickCompletionScope = CompletionScope.All;
                UpdateStatusFilterAppearance();
                TextBoxSearch.Clear();
                UpdateGameMenuState();
                RefreshCharacterGallery();
            }
            finally
            {
                try
                {
                    FlowLayoutPanelDetails.ResumeLayout(true);
                    FlowLayoutPanelDetails.AutoScrollPosition = Point.Empty;
                }
                finally
                {
                    isSwitchingGame = false;
                    if (detailsHandle != IntPtr.Zero && FlowLayoutPanelDetails.IsHandleCreated
                        && FlowLayoutPanelDetails.Handle == detailsHandle)
                    {
                        SendWindowMessage(detailsHandle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                        RedrawWindow(detailsHandle, IntPtr.Zero, IntPtr.Zero,
                            RDW_INVALIDATE | RDW_ERASE | RDW_FRAME | RDW_ALLCHILDREN | RDW_UPDATENOW);
                    }
                }
            }
        }

        private void UpdateGameMenuState()
        {
            GameDaiAkujiMenuItem.Checked = activeGameId == "daiakuji";
            GameDaiBanchouMenuItem.Checked = activeGameId == "daibanchou";
            GameDaiTeikokuMenuItem.Checked = activeGameId == "daiteikoku";
            GameSengokuRanceMenuItem.Checked = activeGameId == "sengokurance";
            GameCustomMenuItem.Checked = activeGameId == "custom";
            string gameName = activeGameId == "daiakuji" ? "DaiAkuji"
                : activeGameId == "daibanchou" ? "DaiBanchou"
                : activeGameId == "daiteikoku" ? "DaiTeikoku"
                : activeGameId == "sengokurance" ? "Sengoku Rance" : "Custom Game";
            string localizedGameName = activeGameId == "custom"
                ? ResolveCustomUiLabel(customGameNameTranslations, T(gameName))
                : T(gameName);
            Text = "ACCT — " + localizedGameName;
        }

        private void OpenDataFolderMenuItem_Click(object sender, EventArgs e)
        {
            OpenFolder(Path.GetDirectoryName(Path.GetFullPath(charactersDatabasePath)));
        }

        private void OpenProgressFolderMenuItem_Click(object sender, EventArgs e)
        {
            string folder = Path.GetDirectoryName(saveFilePath);
            Directory.CreateDirectory(folder);
            OpenFolder(folder);
        }

        private void ValidateJsonFilesMenuItem_Click(object sender, EventArgs e)
        {
            var results = gameDataValidator.ValidateProfile(charactersDatabasePath, out bool hasErrors);
            ShowJsonValidationResults(results, hasErrors);
        }

        private sealed class ValidationReportBox : RichTextBox
        {
            private ProgressScrollBar verticalBar;
            private ProgressScrollBar horizontalBar;
            private Panel corner;

            protected override CreateParams CreateParams
            {
                get
                {
                    var parameters = base.CreateParams;
                    const int clipSiblings = 0x04000000;
                    parameters.Style |= clipSiblings;
                    return parameters;
                }
            }

            public void InstallScrollBars(bool light)
            {
                if (SystemInformation.HighContrast) return;

                verticalBar = new ProgressScrollBar(this, light, horizontal: false);
                horizontalBar = new ProgressScrollBar(this, light, horizontal: true);
                corner = new Panel { BackColor = verticalBar.BackColor, TabStop = false };
                Parent.Controls.AddRange(new Control[] { verticalBar, horizontalBar, corner });
                corner.BringToFront();
                horizontalBar.BringToFront();
                verticalBar.BringToFront();
                SizeChanged += (sender, args) => SyncScrollBars();
                VisibleChanged += (sender, args) => SyncScrollBars();
            }

            private void SyncScrollBars()
            {
                if (verticalBar == null || verticalBar.IsDisposed) return;
                verticalBar.Sync();
                horizontalBar.Sync();
                if (horizontalBar.Visible && verticalBar.Visible)
                    corner.Bounds = new Rectangle(verticalBar.Left, horizontalBar.Top, verticalBar.Width, horizontalBar.Height);
                corner.Visible = horizontalBar.Visible && verticalBar.Visible;
            }

            protected override void WndProc(ref Message message)
            {
                base.WndProc(ref message);
                const int paint = 0x000F;
                if (message.Msg == paint) SyncScrollBars();
            }
        }

        private void ShowJsonValidationResults(List<string> results, bool hasErrors)
        {
            using (var dialog = new Form())
            using (var output = new ValidationReportBox())
            using (var closeButton = new SingleClickButton())
            {
                dialog.Text = T("Validate JSON Files");
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.FormBorderStyle = FormBorderStyle.Sizable;
                dialog.MinimizeBox = false;
                dialog.MaximizeBox = true;
                dialog.ShowInTaskbar = false;
                dialog.ClientSize = new Size(760, 480);
                dialog.MinimumSize = new Size(620, 420);
                dialog.BackColor = Color.FromArgb(244, 246, 248);

                output.Multiline = true;
                output.ReadOnly = true;
                output.WordWrap = false;
                output.ScrollBars = RichTextBoxScrollBars.ForcedBoth;
                output.DetectUrls = false;
                output.BorderStyle = BorderStyle.FixedSingle;
                output.Font = new Font("Consolas", 9F);
                output.Location = new Point(12, 12);
                output.Size = new Size(736, 410);
                output.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
                output.Text = (hasErrors ? T("JSON validation found problems:") : T("JSON validation passed:")) +
                    Environment.NewLine + Environment.NewLine + string.Join(Environment.NewLine, results);

                closeButton.Text = T("Done");
                closeButton.DialogResult = DialogResult.OK;
                closeButton.Size = new Size(90, 28);
                closeButton.Location = new Point(658, 440);
                closeButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                StyleAffiliationActionButton(closeButton, true);
                dialog.Controls.Add(output);
                dialog.Controls.Add(closeButton);
                dialog.AcceptButton = closeButton;
                ApplyReportDialogTheme(dialog, closeButton);
                output.InstallScrollBars(light: !darkTheme);
                ShowWithAnchorOwner(owner => dialog.ShowDialog(owner));
            }
        }

        private void OpenFolder(string folder)
        {
            try
            {
                if (!Directory.Exists(folder))
                    Directory.CreateDirectory(folder);
                Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShowErrorDialog("Could not open the folder: " + ex.Message, "ACCT");
            }
        }

        private void ThumbnailGuideMenuItem_Click(object sender, EventArgs e)
        {
            OpenGuide("THUMBNAILS.md", "The thumbnail guide could not be found next to the application.");
        }

        private void CustomGameGuideMenuItem_Click(object sender, EventArgs e)
        {
            OpenGuide("CUSTOM_GAMES.md", "The Custom Game setup guide could not be found next to the application.");
        }

        private void OpenGuide(string fileName, string missingMessage)
        {
            string localizedName = uiLanguage == "en" ? fileName : Path.GetFileNameWithoutExtension(fileName) + "." + uiLanguage + ".md";
            string localizedPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, localizedName);
            if (File.Exists(localizedPath)) fileName = localizedName;
            string guidePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, fileName);
            if (!File.Exists(guidePath))
            {
                ShowErrorDialog(missingMessage, "Help", MessageBoxIcon.Information);
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(guidePath) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShowErrorDialog("Could not open the guide: " + ex.Message, T("Help"));
            }
        }

        private void AboutMenuItem_Click(object sender, EventArgs e)
        {
            IWin32Window owner = isAnchorModeActive && anchorLeftWindow != null
                ? (IWin32Window)anchorLeftWindow
                : this;
            isAboutDialogOpen = isAnchorModeActive;
            try
            {
                if (isAnchorModeActive)
                    anchorLeftWindow.Activate();
                using (var aboutDialog = new Form
                {
                    Text = T("About ACCT") + " " + Application.ProductVersion,
                    FormBorderStyle = FormBorderStyle.FixedDialog,
                    StartPosition = FormStartPosition.CenterParent,
                    ClientSize = new Size(400, 142),
                    MinimizeBox = false,
                    MaximizeBox = false,
                    ShowInTaskbar = false,
                    ShowIcon = false
                })
                {
                    var productName = new Label
                    {
                        AutoSize = false,
                        Text = T("AliceSoft Character Completion Tracker (ACCT)"),
                        Font = new Font(Font, FontStyle.Bold),
                        Location = new Point(20, 22),
                        Size = new Size(360, 28),
                        TextAlign = ContentAlignment.MiddleLeft
                    };
                    var description = new Label
                    {
                        AutoSize = false,
                        Text = T("A local character and progress tracker for AliceSoft games."),
                        Location = new Point(20, 56),
                        Size = new Size(360, 36),
                        TextAlign = ContentAlignment.MiddleLeft
                    };
                    var closeButton = new Button
                    {
                        Text = T("OK"),
                        DialogResult = DialogResult.OK,
                        Size = new Size(86, 28),
                        Location = new Point(294, 101),
                        Anchor = AnchorStyles.Right | AnchorStyles.Bottom
                    };
                    aboutDialog.Controls.Add(productName);
                    aboutDialog.Controls.Add(description);
                    aboutDialog.Controls.Add(closeButton);
                    aboutDialog.AcceptButton = closeButton;
                    aboutDialog.CancelButton = closeButton;
                    ApplyReportDialogTheme(aboutDialog, closeButton);
                    aboutDialog.ShowDialog(owner);
                }
            }
            finally
            {
                isAboutDialogOpen = false;
            }
        }

        private void ShowErrorDialog(string message, string title, MessageBoxIcon icon = MessageBoxIcon.Error)
        {
            ShowMessageDialog(message, title, icon);
        }

        private DialogResult ShowMessageDialog(string message, string title, MessageBoxIcon icon, string confirmText = null)
        {
            using (var dialog = new Form())
            using (var output = new TextBox())
            using (var closeButton = new Button())
            using (var font = new Font("Consolas", 9F))
            {
                dialog.Text = title;
                dialog.StartPosition = FormStartPosition.CenterParent;
                switch (icon)
                {
                    case MessageBoxIcon.Information: dialog.Icon = SystemIcons.Information; break;
                    case MessageBoxIcon.Warning: dialog.Icon = SystemIcons.Warning; break;
                    default: dialog.Icon = SystemIcons.Error; break;
                }
                dialog.FormBorderStyle = FormBorderStyle.Sizable;
                dialog.MinimizeBox = false;
                dialog.MaximizeBox = true;
                dialog.ShowInTaskbar = false;
                Rectangle workArea = Screen.FromControl(this).WorkingArea;
                int width = Math.Min(message.Length > 220 ? 800 : 510, Math.Max(240, workArea.Width - 36));
                int outputHeight = TextRenderer.MeasureText(message, font, new Size(width - 52, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 22;
                int height = Math.Min(Math.Max(124, outputHeight + 64), Math.Min(520, Math.Max(124, workArea.Height - 70)));
                dialog.ClientSize = new Size(width, height);
                dialog.MinimumSize = new Size(260, 155);
                dialog.BackColor = Color.FromArgb(244, 246, 248);

                output.Multiline = true;
                output.ReadOnly = true;
                output.WordWrap = true;
                output.ScrollBars = ScrollBars.Vertical;
                output.BorderStyle = BorderStyle.FixedSingle;
                output.Font = font;
                output.Text = message;
                output.Location = new Point(12, 12);
                output.Size = new Size(dialog.ClientSize.Width - 24, dialog.ClientSize.Height - 64);
                output.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

                closeButton.Text = T(confirmText == null ? "Done" : "Cancel");
                closeButton.DialogResult = confirmText == null ? DialogResult.OK : DialogResult.Cancel;
                closeButton.Size = new Size(90, 30);
                closeButton.Location = new Point(dialog.ClientSize.Width - 102, dialog.ClientSize.Height - 42);
                closeButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;

                dialog.Controls.Add(output);
                dialog.Controls.Add(closeButton);
                if (confirmText != null)
                {
                    var confirmButton = new Button
                    {
                        Text = confirmText,
                        DialogResult = DialogResult.OK,
                        Size = closeButton.Size,
                        Location = new Point(closeButton.Left - 98, closeButton.Top),
                        Anchor = AnchorStyles.Bottom | AnchorStyles.Right
                    };
                    dialog.Controls.Add(confirmButton);
                }
                dialog.AcceptButton = closeButton;
                dialog.CancelButton = closeButton;
                dialog.ActiveControl = closeButton;
                return ShowWithAnchorOwner(owner => dialog.ShowDialog(owner));
            }
        }

        #endregion

        #region Gallery filtering and layout

        private void RefreshCharacterGallery()
        {
            // Reuse tiles while filters/search change; clearing the whole gallery
            // resets AutoScrollPosition and makes the scrollbar jump to the top.
            UpdateCharacterGalleryAfterProgressChange(refreshTileImages: false);
        }


        private List<Character> GetCharactersToDisplay()
        {
            var visibleCharacters = galleryFilters.Apply(allCharacters, TextBoxSearch.Text.Trim(), availableRoutes.Count, IsFavorite,
                useAffiliationFilter: !ShowAffiliationHeaders);
            return GallerySorting.Order(visibleCharacters, alphabeticalGallerySort, smartSortingEnabled,
                IsFavorite, IsSentToBottom, progressOverlayScope);
        }

        private ToolStripDropDown metadataDropDown;
        private Func<bool> isTagModeListOpen;

        private sealed class TagModeComboBox : ComboBox
        {
            private bool dark;
            public bool Dark
            {
                get => dark;
                set
                {
                    dark = value;
                    SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                        ControlStyles.OptimizedDoubleBuffer, value);
                }
            }
            private TagDropdownBorder dropdownBorder;

            private Color OpenBorderColor => Dark ? Color.FromArgb(86, 86, 86) : Color.FromArgb(195, 195, 195);


            protected override void OnDropDown(EventArgs e)
            {
                base.OnDropDown(e);
                var info = new ComboBoxInfo { Size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(ComboBoxInfo)) };
                if (GetComboBoxInfo(Handle, ref info) && info.List != IntPtr.Zero)
                {
                    if (dropdownBorder == null || dropdownBorder.Handle != info.List)
                    {
                        dropdownBorder?.ReleaseHandle();
                        SetWindowTheme(info.List, "", "");
                        dropdownBorder = new TagDropdownBorder(info.List, OpenBorderColor);
                    }
                    RedrawWindow(info.List, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_FRAME);
                }
                Invalidate();
            }

            protected override void OnDropDownClosed(EventArgs e)
            {
                base.OnDropDownClosed(e);
                Invalidate();
            }

            protected override void WndProc(ref Message message)
            {
                base.WndProc(ref message);
                const int WM_PAINT = 0x000F;
                if (Dark || message.Msg != WM_PAINT || !IsHandleCreated || !DroppedDown) return;
                using (var graphics = Graphics.FromHwnd(Handle))
                using (var outline = new Pen(BackColor))
                    graphics.DrawRectangle(outline, 0, 0, Width - 1, Height - 1);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (!Dark)
                {
                    base.OnPaint(e);
                    return;
                }
                var graphics = e.Graphics;
                using (var fill = new SolidBrush(BackColor))
                    graphics.FillRectangle(fill, ClientRectangle);
                var info = new ComboBoxInfo { Size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(ComboBoxInfo)) };
                // Win32 returns RECT coordinates (left, top, right, bottom).
                Rectangle button = GetComboBoxInfo(Handle, ref info)
                    ? Rectangle.FromLTRB(info.Button.Left, info.Button.Top, info.Button.Width, info.Button.Height)
                    : new Rectangle(Width - 18, 2, 16, Height - 4);
                button.Intersect(Rectangle.Inflate(ClientRectangle, -2, -2));
                using (var buttonFill = new SolidBrush(Color.FromArgb(49, 57, 68)))
                    graphics.FillRectangle(buttonFill, button);

                const int textInset = 7;
                TextRenderer.DrawText(graphics, GetItemText(SelectedItem), Font,
                    new Rectangle(textInset, 1, Math.Max(0, button.Left - textInset), Height), ForeColor,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                int x = button.Left + button.Width / 2, y = button.Top + button.Height / 2;
                using (var arrow = new SolidBrush(ForeColor))
                    graphics.FillPolygon(arrow, new[] { new Point(x - 3, y - 1), new Point(x + 3, y - 1), new Point(x, y + 2) });
            }

            protected override void OnHandleDestroyed(EventArgs e)
            {
                dropdownBorder?.ReleaseHandle();
                dropdownBorder = null;
                base.OnHandleDestroyed(e);
            }

            private sealed class TagDropdownBorder : NativeWindow
            {
                private readonly Color color;

                public TagDropdownBorder(IntPtr window, Color color)
                {
                    this.color = color;
                    AssignHandle(window);
                }

                protected override void WndProc(ref Message message)
                {
                    base.WndProc(ref message);
                    const int WM_NCPAINT = 0x0085;
                    if (message.Msg != WM_NCPAINT || !GetWindowRect(Handle, out Rectangle bounds)) return;
                    IntPtr dc = GetWindowDC(Handle);
                    if (dc == IntPtr.Zero) return;
                    try
                    {
                        // Win32 RECT stores right and bottom in the last two fields.
                        using (var graphics = Graphics.FromHdc(dc))
                        using (var pen = new Pen(color))
                            graphics.DrawRectangle(pen, 0, 0, bounds.Width - bounds.X - 1, bounds.Height - bounds.Y - 1);
                    }
                    finally { ReleaseDC(Handle, dc); }
                }

                [System.Runtime.InteropServices.DllImport("user32.dll")]
                private static extern bool GetWindowRect(IntPtr window, out Rectangle bounds);

                [System.Runtime.InteropServices.DllImport("user32.dll")]
                private static extern IntPtr GetWindowDC(IntPtr window);

                [System.Runtime.InteropServices.DllImport("user32.dll")]
                private static extern int ReleaseDC(IntPtr window, IntPtr dc);
            }

            [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
            private struct ComboBoxInfo
            {
                public int Size;
                public Rectangle Item, Button;
                public int ButtonState;
                public IntPtr Combo, Edit, List;
            }

            [System.Runtime.InteropServices.DllImport("user32.dll")]
            private static extern bool GetComboBoxInfo(IntPtr combo, ref ComboBoxInfo info);

            [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
            private static extern int SetWindowTheme(IntPtr window, string application, string id);
        }

        private void ShowMetadataFilterPopup()
        {
            var definitions = allCharacters.SelectMany(character => character.MetadataFields).Distinct().ToDictionary(field => field.Key);
            var groups = definitions.Values.Where(field => field.IncludeInFilters)
                .Select(field => string.IsNullOrEmpty(field.FilterGroup) ? field.Key : field.FilterGroup)
                .Distinct(StringComparer.Ordinal)
                .Select(field => new
                {
                    Field = field,
                    Label = definitions[field].DisplayName,
                    Values = allCharacters.SelectMany(c => GalleryFilters.GetMetadataTagValues(c, field))
                        .Where(value => !string.IsNullOrWhiteSpace(value))
                        .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(value => value).ToArray()
                }).Where(group => group.Values.Length > 0).ToArray();

            const int tagModeWidth = 134;
            var dialog = new Panel { Size = new Size(505, 474), BackColor = Color.White };
            var popup = CreateFilterPopup(dialog, darkTheme);
            metadataDropDown = popup;
            popup.Closed += (sender, args) =>
            {
                metadataDropDown = null;
                isTagModeListOpen = null;
                if (!isAnchorModeActive) StopFilterPopupMonitor();
                BeginInvoke(new Action(popup.Dispose));
            };
            {
                string searchHint = T("Search tags");
                var search = new ThemeSearchBox { Bounds = new Rectangle(12, 12, 481, 23), AccessibleName = searchHint };
                var help = new Label { Bounds = new Rectangle(12, 43, 481, 38),
                    Text = T("Click a tag once to include it, twice to exclude it, and a third time to clear it.") };
                var list = new SingleClickFilterListBox { Bounds = new Rectangle(12, 84, 481, 307), IntegralHeight = false, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 25, AccessibleName = T("Tags") };
                var reset = new SingleClickButton { Text = T("Reset"), SingleLineCaption = true, Bounds = new Rectangle(12, 401, 90, 28) };
                var done = new SingleClickButton { Text = T("Done"), Bounds = new Rectangle(403, 401, 90, 28) };
                var searchBorder = new Panel { Bounds = new Rectangle(8, 8, 487, 24),
                    Padding = new Padding(3, 5, 1, 0), BackColor = Color.White };
                search.BorderStyle = BorderStyle.None;
                search.BackColor = Color.White;
                search.ForeColor = Color.FromArgb(48, 60, 66);
                search.Dock = DockStyle.Fill;
                searchBorder.Controls.Add(search);
                searchBorder.Paint += (s, e) =>
                {
                    using (var border = new Pen(darkTheme ? DarkControlBorder : Color.FromArgb(213, 222, 226)))
                        e.Graphics.DrawRectangle(border, 0, 0, searchBorder.Width - 1, searchBorder.Height - 1);
                };
                list.BorderStyle = BorderStyle.None;
                list.BackColor = Color.White;
                list.ItemHeight = 26;
                StyleAffiliationActionButton(reset, false);
                StyleAffiliationActionButton(done, true);
                dialog.Controls.AddRange(new Control[] { searchBorder, help, list, reset, done });
                var inclusionLabel = new Label { Text = T("Must have"), BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft, Bounds = new Rectangle(12, 43, 85, 24) };
                var exclusionLabel = new Label { Text = T("Exclude if it has:"), BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft, Bounds = new Rectangle(242, 43, 115, 24) };
                var inclusionMode = new TagModeComboBox { Dark = darkTheme, AccessibleName = inclusionLabel.Text,
                    DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new Rectangle(99, 43, tagModeWidth, 24) };
                var exclusionMode = new TagModeComboBox { Dark = darkTheme, AccessibleName = exclusionLabel.Text,
                    DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new Rectangle(359, 43, tagModeWidth, 24) };
                foreach (var mode in new[] { inclusionMode, exclusionMode })
                {
                    mode.FlatStyle = FlatStyle.Flat;
                    mode.BackColor = Color.White;
                    mode.ForeColor = Color.FromArgb(48, 60, 66);
                    mode.DrawMode = DrawMode.OwnerDrawFixed;
                    mode.ItemHeight = 20;
                    mode.DrawItem += (sender, e) =>
                    {
                        if (e.Index < 0) return;
                        bool highlighted = (e.State & DrawItemState.Selected) != 0 &&
                            (e.State & DrawItemState.ComboBoxEdit) == 0;
                        using (var fill = new SolidBrush(ThemeSurface(highlighted ? Color.FromArgb(239, 248, 243) : Color.White)))
                            e.Graphics.FillRectangle(fill, e.Bounds);
                        var bounds = Rectangle.Inflate(e.Bounds, -4, 0);
                        TextRenderer.DrawText(e.Graphics, mode.Items[e.Index].ToString(), mode.Font, bounds,
                            mode.ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    };
                    var frame = new Panel
                    {
                        Bounds = Rectangle.Inflate(mode.Bounds, 1, 1),
                        Padding = new Padding(1),
                        BackColor = Color.FromArgb(213, 222, 226)
                    };
                    mode.Dock = DockStyle.Top;
                    frame.Controls.Add(mode);
                    dialog.Controls.Add(frame);
                }
                inclusionMode.Items.AddRange(new object[] { T("All tags"), T("At least one tag") });
                exclusionMode.Items.AddRange(new object[] { T("At least one tag"), T("All tags") });
                inclusionMode.SelectedIndex = galleryFilters.IncludeAllTags ? 0 : 1;
                exclusionMode.SelectedIndex = galleryFilters.ExcludeAllTags ? 1 : 0;
                isTagModeListOpen = () => inclusionMode.DroppedDown || exclusionMode.DroppedDown;
                foreach (Control control in new Control[] { help, list, reset, done }) control.Top += 34;
                dialog.Controls.AddRange(new Control[] { inclusionLabel, exclusionLabel });
                inclusionMode.TabIndex = 1;
                exclusionMode.TabIndex = 2;
                list.TabIndex = 3;
                list.InstallScrollBar();
                done.Click += (s, e) => popup.Close();
                foreach (Control control in new Control[] { search, list, inclusionMode, exclusionMode, reset, done })
                    control.KeyDown += (s, e) =>
                    {
                        if (e.KeyCode != Keys.Escape || isTagModeListOpen?.Invoke() == true) return;
                        e.SuppressKeyPress = true;
                        popup.Close();
                    };
                popup.Opened += (s, e) =>
                {
                    search.SetHint(searchHint, darkTheme);
                    search.Focus();
                };

                const int gap = 6;
                var rows = new List<(string Field, string[] Values, int[] Widths, bool[] Truncated)>();
                int activeColumn = 0;
                bool showTagKeyboardFocus = false;
                bool galleryRefreshQueued = false;

                int availableWidth = list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - gap;
                var measuredWidths = new Dictionary<string, int>(StringComparer.Ordinal);
                using (var graphics = list.CreateGraphics())
                {
                    var flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                    foreach (var value in groups.SelectMany(group => group.Values).Distinct())
                        measuredWidths[value] = new[] { "✓ ", "− ", "· " }
                            .Max(prefix => TextRenderer.MeasureText(graphics, prefix + value, list.Font, Size.Empty, flags).Width) + 10;
                }

                int HitTag(int index, Point point)
                {
                    if (index < 0 || rows[index].Field == null) return -1;
                    var bounds = list.GetItemRectangle(index);
                    int left = bounds.Left + 3;
                    var widths = rows[index].Widths;
                    for (int i = 0; i < widths.Length; i++)
                    {
                        if (new Rectangle(left, bounds.Top + 2, widths[i], bounds.Height - 4).Contains(point)) return i;
                        left += widths[i] + gap;
                    }
                    return -1;
                }

                string TagLabel(string field, string value)
                {
                    galleryFilters.MetadataSelections.TryGetValue(field, out var selection);
                    if (selection?.Contains("+" + value) == true) return "✓ " + value;
                    if (selection?.Contains("!" + value) == true) return "− " + value;
                    return "· " + value;
                }

                list.DrawItem += (s, e) =>
                {
                    if (e.Index < 0 || e.Index >= rows.Count) return;
                    var row = rows[e.Index];
                    var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
                    using (var fill = new SolidBrush(ThemeSurface(row.Field == null ? SystemColors.Control : SystemColors.Window)))
                        e.Graphics.FillRectangle(fill, e.Bounds);
                    if (row.Field == null)
                    {
                        TextRenderer.DrawText(e.Graphics, row.Values[0], e.Font, e.Bounds, ThemeInk(Color.DimGray), flags);
                        return;
                    }

                    int left = e.Bounds.Left + 3;
                    galleryFilters.MetadataSelections.TryGetValue(row.Field, out var selection);
                    for (int column = 0; column < row.Values.Length; column++)
                    {
                        string value = row.Values[column];
                        bool included = selection?.Contains("+" + value) == true;
                        bool excluded = selection?.Contains("!" + value) == true;
                        var bounds = new Rectangle(left, e.Bounds.Top + 2, row.Widths[column], e.Bounds.Height - 4);
                        using (var background = new SolidBrush(darkTheme ? (included ? Color.FromArgb(36, 74, 57) : excluded ? Color.FromArgb(86, 47, 54) : ThemeSurface(Color.WhiteSmoke))
                            : (included ? Color.Honeydew : excluded ? Color.MistyRose : Color.WhiteSmoke)))
                            e.Graphics.FillRectangle(background, bounds);
                        TextRenderer.DrawText(e.Graphics, TagLabel(row.Field, value), e.Font, bounds, ThemeInk(Color.FromArgb(48, 60, 66)), flags);
                        if (showTagKeyboardFocus && list.Focused && e.Index == list.SelectedIndex && column == activeColumn)
                            ControlPaint.DrawFocusRectangle(e.Graphics, bounds);
                        left += row.Widths[column] + gap;
                    }
                };

                void ToggleTag(int index)
                {
                    if (index < 0 || index >= rows.Count) return;
                    var row = rows[index];
                    if (row.Field == null || activeColumn >= row.Values.Length) return;
                    string value = row.Values[activeColumn];
                    if (!galleryFilters.MetadataSelections.TryGetValue(row.Field, out var selection))
                        galleryFilters.MetadataSelections[row.Field] = selection = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if (selection.Remove("+" + value)) selection.Add("!" + value);
                    else if (!selection.Remove("!" + value)) selection.Add("+" + value);
                    if (selection.Count == 0) galleryFilters.MetadataSelections.Remove(row.Field);
                    list.Invalidate(list.GetItemRectangle(index));
                    list.Update();
                    ApplyTagFilters();
                }

                void RenderTags()
                {
                    var query = search.Text.Trim();
                    list.BeginUpdate();
                    try
                    {
                        rows.Clear();
                        list.Items.Clear();
                        activeColumn = 0;
                        foreach (var group in groups)
                        {
                            bool matchingGroup = group.Label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                            var values = group.Values.Where(value => matchingGroup ||
                                value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
                            if (values.Length == 0) continue;
                            rows.Add((null, new[] { group.Label }, null, null));
                            list.Items.Add(group.Label);
                            for (int i = 0; i < values.Length;)
                            {
                                int start = i;
                                int used = 0;
                                var widths = new List<int>();
                                var truncated = new List<bool>();
                                while (i < values.Length)
                                {
                                    int measured = measuredWidths[values[i]];
                                    int width = Math.Min(measured, availableWidth);
                                    if (i > start && used + gap + width > availableWidth) break;
                                    used += (i == start ? 0 : gap) + width;
                                    widths.Add(width);
                                    truncated.Add(measured > availableWidth);
                                    i++;
                                }
                                var cells = new string[i - start];
                                Array.Copy(values, start, cells, 0, cells.Length);
                                rows.Add((group.Field, cells, widths.ToArray(), truncated.ToArray()));
                                list.Items.Add(string.Join(", ", cells));
                            }
                        }
                    }
                    finally
                    {
                        list.EndUpdate();
                        list.SyncScrollBar();
                    }
                }

                void InvalidateSelectedTagRow()
                {
                    if (list.SelectedIndex >= 0 && list.SelectedIndex < list.Items.Count)
                        list.Invalidate(list.GetItemRectangle(list.SelectedIndex));
                }

                list.SelectedIndexChanged += (s, e) =>
                {
                    if (list.SelectedIndex >= 0 && list.SelectedIndex < rows.Count)
                        activeColumn = Math.Min(activeColumn, rows[list.SelectedIndex].Values.Length - 1);
                    if (showTagKeyboardFocus) InvalidateSelectedTagRow();
                };
                list.MouseDown += (s, e) =>
                {
                    if (!showTagKeyboardFocus) return;
                    showTagKeyboardFocus = false;
                    InvalidateSelectedTagRow();
                };
                list.MouseClick += (s, e) =>
                {
                    if (e.Button != MouseButtons.Left) return;
                    int index = list.IndexFromPoint(e.Location);
                    int column = HitTag(index, e.Location);
                    if (column < 0) return;
                    activeColumn = column;
                    ToggleTag(index);
                };
                list.KeyDown += (s, e) =>
                {
                    if (!showTagKeyboardFocus)
                    {
                        showTagKeyboardFocus = true;
                        InvalidateSelectedTagRow();
                    }
                    int index = list.SelectedIndex;
                    if (index < 0 || rows[index].Field == null) return;
                    if (e.KeyCode == Keys.Space)
                        ToggleTag(index);
                    else if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)
                    {
                        activeColumn = Math.Max(0, Math.Min(rows[index].Values.Length - 1,
                            activeColumn + (e.KeyCode == Keys.Left ? -1 : 1)));
                        list.Invalidate(list.GetItemRectangle(index));
                    }
                    else return;
                    e.SuppressKeyPress = true;
                };

                var tooltip = new ThemeToolTip();
                tooltip.SetDarkPalette(darkTheme);
                dialog.Disposed += (s, e) => tooltip.Dispose();
                string hoverText = null;
                void SetHoverText(string value)
                {
                    if (value == hoverText) return;
                    hoverText = value;
                    tooltip.SetToolTip(list, value);
                }
                void UpdateHover(Point point)
                {
                    int row = list.IndexFromPoint(point);
                    int column = HitTag(row, point);
                    SetHoverText(column >= 0 && rows[row].Truncated[column] ? rows[row].Values[column] : null);
                }
                list.MouseMove += (s, e) => UpdateHover(e.Location);
                list.MouseLeave += (s, e) => SetHoverText(null);
                list.MouseWheel += (s, e) => SetHoverText(null);
                search.TextChanged += (s, e) => SetHoverText(null);

                search.TextChanged += (s, e) => RenderTags();
                void ApplyTagFilters()
                {
                    galleryFilters.IncludeAllTags = inclusionMode.SelectedIndex == 0;
                    galleryFilters.ExcludeAllTags = exclusionMode.SelectedIndex == 1;
                    UpdateMetadataButtonText();
                    if (galleryRefreshQueued) return;

                    // Apply consecutive clicks together, after their visual feedback.
                    galleryRefreshQueued = true;
                    List<Character> charactersAtClick = allCharacters;
                    BeginInvoke(new Action(() =>
                    {
                        galleryRefreshQueued = false;
                        if (!Disposing && !IsDisposed && ReferenceEquals(charactersAtClick, allCharacters))
                            RefreshCharacterGallery();
                    }));
                }

                inclusionMode.SelectedIndexChanged += (s, e) => ApplyTagFilters();
                exclusionMode.SelectedIndexChanged += (s, e) => ApplyTagFilters();
                reset.Click += (s, e) =>
                {
                    galleryFilters.MetadataSelections.Clear();
                    RenderTags();
                    ApplyTagFilters();
                };
                RenderTags();
                if (darkTheme) ThemeControlTree(popup);
                if (darkTheme) ThemeControlTree(dialog);
                ShowFilterPopup(popup, MetadataFilterButton);
                list.PaintInitialScrollState();
                StartFilterPopupMonitor();
            }
        }

        private void UpdateMetadataButtonText()
        {
            int count = galleryFilters.MetadataSelections.Sum(x => x.Value.Count);
            string label = T("Tags");
            MetadataFilterButton.Text = count == 0 ? label : $"{label} ({count})";
        }

        private void LoadRouteDefinitions()
        {
            availableRoutes.Clear();
            galleryFilters.SelectedRoutes.Clear();
            try
            {
                string folder = Path.GetDirectoryName(Path.GetFullPath(charactersDatabasePath));
                string routesPath = Path.Combine(folder, "routes.json");
                if (File.Exists(routesPath))
                {
                    var root = (new JavaScriptSerializer { MaxJsonLength = int.MaxValue }).DeserializeObject(File.ReadAllText(routesPath)) as Dictionary<string, object>;
                    if (root != null && root.TryGetValue("Routes", out object value))
                    {
                        var routeArray = value as System.Collections.IEnumerable;
                        if (routeArray != null)
                            foreach (object route in routeArray)
                                if (route is string name && !string.IsNullOrWhiteSpace(name) &&
                                    !availableRoutes.Contains(name, StringComparer.OrdinalIgnoreCase))
                                    availableRoutes.Add(name.Trim());
                    }
                }

                routeFilterButton.Visible = availableRoutes.Count > 0;
                UpdateRouteFilterButtonText();
            }
            catch
            {
                routeFilterButton.Visible = false;
                availableRoutes.Clear();
                galleryFilters.SelectedRoutes.Clear();
            }
        }

        private static bool HasCompletedCharacterClearStep(Character character)
        {
            return character.Requirements != null && character.Requirements.Any(requirement => requirement != null && requirement.IsDone);
        }

        private static bool AreAllCheckableRequirementsDone(Character character)
        {
            List<CharacterRequirement> requirements = GetAllCheckableRequirements(character);
            return requirements.Count > 0 && ApplicableSectionsComplete(character);
        }

        private static bool ApplicableSectionsComplete(Character character)
        {
            return (character.StartsRecruited || character.CaptureRequirements?.Any(r => r != null && r.IsCheckable) != true || IsRecruitmentComplete(character))
                && (!HasCharacterClear(character) || IsCharacterClearComplete(character))
                && (character.CGRequirements?.Any(r => r != null && r.IsCheckable) != true || IsCgListComplete(character));
        }

        private static bool IsRecruitmentComplete(Character character)
        {
            if (character == null) return false;
            if (character.StartsRecruited) return true;
            List<CharacterRequirement> requirements = (character.CaptureRequirements ?? new List<CharacterRequirement>())
                .Where(requirement => requirement != null && requirement.IsCheckable).ToList();
            return CharacterRequirement.SectionComplete(requirements);
        }

        private static bool IsCharacterClearComplete(Character character)
        {
            List<CharacterRequirement> requirements = GetCharacterClearRequirements(character);
            return CharacterRequirement.SectionComplete(requirements);
        }

        private static bool IsCgListComplete(Character character)
        {
            List<CharacterRequirement> requirements = (character?.CGRequirements ?? new List<CharacterRequirement>())
                .Where(requirement => requirement != null && requirement.IsCheckable).ToList();
            return CharacterRequirement.SectionComplete(requirements);
        }

        private bool IsSentToBottom(string characterName)
        {
            return !string.IsNullOrWhiteSpace(characterName) && sendToBottomCharacterNames.Contains(characterName.Trim());
        }

        private void Form1_KeyDown(object sender, KeyEventArgs e)
        {
            if (TextBoxSearch.ContainsFocus || affiliationSearchTextBox?.ContainsFocus == true ||
                affiliationDropDown?.Visible == true || advancedCompletionPopup?.Visible == true ||
                quickCompletionPopup?.Visible == true || AppMenuStrip.ContainsFocus)
                return;

            int delta;
            switch (e.KeyCode)
            {
                case Keys.Left: delta = -1; break;
                case Keys.Right: delta = 1; break;
                case Keys.Up: delta = -3; break;
                case Keys.Down: delta = 3; break;
                default: return;
            }

            NavigateCharacterGallery(delta);
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        private void NavigateCharacterGallery(int delta)
        {
            var visibleCharacters = FlowLayoutPanelCharacterGallery.Controls.OfType<GalleryTilePanel>()
                .Select(candidate => (Character)candidate.Tag).ToList();
            if (visibleCharacters.Count == 0)
                return;

            int currentIndex = visibleCharacters.IndexOf(selectedCharacter);
            if (currentIndex < 0)
                currentIndex = 0;

            int nextIndex = currentIndex + delta;
            if (nextIndex < 0 || nextIndex >= visibleCharacters.Count)
                return;

            Character nextCharacter = visibleCharacters[nextIndex];
            SelectCharacter(nextCharacter);
            FocusCharacterGallery();

            GalleryTilePanel tile = FlowLayoutPanelCharacterGallery.Controls
                .OfType<GalleryTilePanel>()
                .FirstOrDefault(candidate => ReferenceEquals(candidate.Tag, nextCharacter));
            if (tile != null)
                FlowLayoutPanelCharacterGallery.ScrollControlIntoView(tile);
        }

        private void NavigateCharacterGalleryKey(Keys key)
        {
            int delta = key == Keys.Left ? -1
                : key == Keys.Right ? 1
                : key == Keys.Up ? -3
                : 3;
            NavigateCharacterGallery(delta);
        }

        private void FocusCharacterGallery()
        {
            if (!IsDisposed && FlowLayoutPanelCharacterGallery != null && FlowLayoutPanelCharacterGallery.CanFocus)
                FlowLayoutPanelCharacterGallery.Focus();
        }
        private int LayoutGalleryColumns()
        {
            const int columns = 3;
            const int tileMargins = 4;
            const int outerSpace = 4;
            // Reserve the scrollbar gutter even when a filter shows too few tiles to scroll.
            int viewportWidth = FlowLayoutPanelCharacterGallery.Width - SystemInformation.VerticalScrollBarWidth;
            int tileWidth = Math.Max(68, (viewportWidth - outerSpace) / columns - tileMargins);
            int remainder = viewportWidth - columns * (tileWidth + tileMargins);
            if (remainder >= 3 && remainder % 2 != 0)
            {
                tileWidth++;
                remainder -= columns;
            }
            int inset = Math.Max(0, remainder / 2);
            FlowLayoutPanelCharacterGallery.Padding = new Padding(inset, 0, inset, 0);
            return tileWidth;
        }

        private void UpdateCharacterGalleryAfterProgressChange(bool refreshTileImages = true, bool refreshAllTileImages = false)
        {
            // Filters and progress changes share this update path. Reuse existing tiles and
            // restore the scroll offset so the gallery stays at the user's place.
            int scrollY = -FlowLayoutPanelCharacterGallery.AutoScrollPosition.Y;
            List<Character> charactersToDisplay = GetCharactersToDisplay();
            UpdateGalleryCountLabel(charactersToDisplay.Count);
            var visibleCharacters = new HashSet<Character>(charactersToDisplay);
            if (ShowAffiliationHeaders && loadedGalleryGroupStatePath != GalleryGroupStatePath)
                LoadGalleryGroupStates();
            var closedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (ShowAffiliationHeaders)
                foreach (var closedGroup in collapsedGalleryGroups)
                    closedNames.UnionWith(closedGroup);
            var groups = ShowAffiliationHeaders
                ? GetGalleryAffiliationRuns(charactersToDisplay, closedNames)
                : new List<List<Character>> { charactersToDisplay };
            var expandedCharacters = new HashSet<Character>(
                charactersToDisplay.Where(character => !closedNames.Contains(character.Name)));
            var tilesByCharacter = FlowLayoutPanelCharacterGallery.Controls
                .OfType<GalleryTilePanel>()
                .ToDictionary(tile => (Character)tile.Tag);

            // SuspendLayout delays positioning, but native child windows can still expose blank
            // backgrounds while tiles are removed/created. Keep the previous gallery on screen
            // until the new layout, images (or placeholders) and scroll position are all ready.
            // Only suspend an already-visible handle: WM_SETREDRAW(TRUE) makes it visible again.
            IntPtr galleryHandle = FlowLayoutPanelCharacterGallery.IsHandleCreated
                && IsWindowVisible(FlowLayoutPanelCharacterGallery.Handle)
                ? FlowLayoutPanelCharacterGallery.Handle : IntPtr.Zero;
            if (galleryHandle != IntPtr.Zero)
                SendWindowMessage(galleryHandle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);

            FlowLayoutPanelCharacterGallery.SuspendLayout();
            try
            {
                foreach (var entry in tilesByCharacter.ToList())
                {
                    if (expandedCharacters.Contains(entry.Key))
                        continue;

                    FlowLayoutPanelCharacterGallery.Controls.Remove(entry.Value);
                    foreach (PictureBox pictureBox in entry.Value.Controls.OfType<PictureBox>())
                    {
                        Image oldImage = pictureBox.Image;
                        pictureBox.Image = null;
                        oldImage?.Dispose();
                    }
                    entry.Value.Dispose();
                    tilesByCharacter.Remove(entry.Key);
                }

                foreach (var collapsed in FlowLayoutPanelCharacterGallery.Controls.OfType<CollapsedGalleryGroupButton>().ToList())
                    collapsed.Dispose();

                int tileWidth = LayoutGalleryColumns();
                var orderedControls = new List<Control>();
                for (int galleryGroupRunId = 0; galleryGroupRunId < groups.Count; galleryGroupRunId++)
                {
                    var group = groups[galleryGroupRunId];
                    if (group.Count == 0) continue;
                    string title = ShowAffiliationHeaders ? galleryFilters.GetCharacterAffiliations(group[0]).First() : null;
                    if (ShowAffiliationHeaders && string.IsNullOrWhiteSpace(title)) title = T("General");
                    if (closedNames.Contains(group[0].Name))
                    {
                        var button = new CollapsedGalleryGroupButton
                        {
                            Text = $"▸ {title}",
                            CharacterCount = group.Count,
                            AccessibleName = $"{title} ({group.Count})",
                            Size = new Size(tileWidth, 42),
                            Margin = new Padding(2),
                            FlatStyle = FlatStyle.Flat,
                            Cursor = Cursors.Hand
                        };
                        uiToolTip?.SetToolTip(button, button.AccessibleName);
                        button.Click += (sender, args) =>
                        {
                            foreach (var closedGroup in collapsedGalleryGroups)
                                closedGroup.ExceptWith(group.Select(member => member.Name));
                            collapsedGalleryGroups.RemoveAll(closedGroup => closedGroup.Count == 0);
                            SaveGalleryGroupStates();
                            RefreshCharacterGallery();
                        };
                        FlowLayoutPanelCharacterGallery.Controls.Add(button);
                        orderedControls.Add(button);
                        continue;
                    }

                    foreach (Character character in group)
                    {
                        if (!tilesByCharacter.TryGetValue(character, out GalleryTilePanel tile))
                        {
                            tile = (GalleryTilePanel)CreateCharacterTile(character, tileWidth, out bool needsThumbnail);
                            FlowLayoutPanelCharacterGallery.Controls.Add(tile);
                            tilesByCharacter[character] = tile;
                            if (needsThumbnail)
                                QueueCharacterThumbnailLoad(character, tile);
                        }
                        else
                        {
                            tile.IsFavoriteTile = IsFavorite(character.Name);
                            tile.IsCompletedTile = !hideProgressOverlays && character.IsCompleted;
                            PictureBox portrait = tile.Controls.OfType<PictureBox>().FirstOrDefault();
                            if (portrait is RoundedThumbnailPictureBox roundedPortrait)
                            {
                                if (roundedPortrait.LayoutMode != galleryMarkerLayout) ApplyMarkerLayout(tile, roundedPortrait);
                                roundedPortrait.IsRecruited = IsRecruitmentComplete(character);
                                roundedPortrait.IsCgComplete = IsCgListComplete(character);
                                roundedPortrait.IsCharacterClearComplete = IsCharacterClearComplete(character);
                                roundedPortrait.IsOverallComplete = character.IsCompleted;
                            }

                            if (refreshTileImages && portrait != null && (refreshAllTileImages || ReferenceEquals(character, selectedCharacter)))
                            {
                                if (TryGetCachedThumbnail(CaptureThumbnailSource(character), out Image cached))
                                {
                                    Image oldImage = portrait.Image;
                                    portrait.Image = cached;
                                    oldImage?.Dispose();
                                }
                                else
                                {
                                    // Keep the existing portrait while the new progress overlay is prepared.
                                    QueueCharacterThumbnailLoad(character, tile);
                                }
                            }

                            GalleryCharacterNameLabel nameLabel = tile.Controls.OfType<GalleryCharacterNameLabel>().FirstOrDefault();
                            if (nameLabel != null)
                            {
                                nameLabel.CharacterName = character.Name;
                                nameLabel.VisualState = GetGalleryCompletionVisualState(character);
                                nameLabel.Invalidate();
                            }
                        }
                        tile.GalleryGroupRunId = ShowAffiliationHeaders ? galleryGroupRunId : -1;
                        bool startsNewGroup = ShowAffiliationHeaders && ReferenceEquals(character, group[0]);
                        SetGalleryAffiliationHeader(tile, startsNewGroup ? title : null, startsNewGroup ? (Action)(() =>
                        {
                            collapsedGalleryGroups.Add(new HashSet<string>(group.Select(member => member.Name),
                                StringComparer.OrdinalIgnoreCase));
                            SaveGalleryGroupStates();
                            RefreshCharacterGallery();
                        }) : null);
                        orderedControls.Add(tile);
                    }
                }

                for (int index = 0; index < orderedControls.Count; index++)
                {
                    Control control = orderedControls[index];
                    if (FlowLayoutPanelCharacterGallery.Controls.GetChildIndex(control) != index)
                        FlowLayoutPanelCharacterGallery.Controls.SetChildIndex(control, index);
                }
                if (darkTheme) ThemeControlTree(FlowLayoutPanelCharacterGallery);
            }
            finally
            {
                try
                {
                    FlowLayoutPanelCharacterGallery.ResumeLayout(true);
                    FlowLayoutPanelCharacterGallery.AutoScrollPosition = new Point(0, scrollY);
                    lastGalleryOutlineScrollPosition = FlowLayoutPanelCharacterGallery.AutoScrollPosition;
                    FlowLayoutPanelCharacterGallery.Invalidate();
                }
                finally
                {
                    if (galleryHandle != IntPtr.Zero && FlowLayoutPanelCharacterGallery.IsHandleCreated
                        && FlowLayoutPanelCharacterGallery.Handle == galleryHandle)
                    {
                        // Always resume painting, including when rebuilding a tile fails.
                        SendWindowMessage(galleryHandle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                        RedrawWindow(galleryHandle, IntPtr.Zero, IntPtr.Zero,
                            RDW_INVALIDATE | RDW_ERASE | RDW_FRAME | RDW_ALLCHILDREN | RDW_UPDATENOW);
                    }
                    else
                    {
                        FlowLayoutPanelCharacterGallery.Refresh();
                    }
                }
            }

            if (charactersToDisplay.Count == 0)
            {
                ClearDetailsView();
            }
            else if (selectedCharacter == null || !visibleCharacters.Contains(selectedCharacter))
            {
                SelectCharacter(charactersToDisplay[0]);
            }
        }

        private static ToolStripDropDown CreateFilterPopup(Panel content, bool dark = false)
        {
            // Reserve one pixel for the renderer around the hosted panel.
            var popup = new ToolStripDropDown
            {
                Padding = new Padding(1),
                AutoClose = false,
                Renderer = new FilterPopupRenderer(dark)
            };
            popup.Items.Add(new ToolStripControlHost(content)
            {
                AutoSize = false,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                Size = content.Size
            });
            EnableDoubleBuffering(content);
            return popup;
        }

        private void CreateAffiliationFilterPopup()
        {
            const int popupWidth = 300;
            const int popupHeight = 288;
            var popupPanel = new Panel
            {
                Size = new Size(popupWidth - 2, popupHeight - 2),
                BackColor = Color.White
            };

            var affiliationSearchBorderPanel = new Panel
            {
                Location = new Point(8, 8),
                Size = new Size(popupWidth - 18, 24),
                Padding = new Padding(3, 5, 1, 0),
                BackColor = Color.White
            };

            affiliationSearchTextBox = new ThemeSearchBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Color.White,
                ForeColor = Color.FromArgb(48, 60, 66),
                TextAlign = HorizontalAlignment.Left,
                RightToLeft = RightToLeft.No,
                Dock = DockStyle.Fill,
                TabIndex = 0
            };
            affiliationSearchBorderPanel.Controls.Add(affiliationSearchTextBox);
            affiliationSearchBorderPanel.Paint += (sender, args) =>
            {
                using (var border = new Pen(darkTheme ? DarkControlBorder : Color.FromArgb(213, 222, 226)))
                    args.Graphics.DrawRectangle(border, 0, 0, affiliationSearchBorderPanel.Width - 1,
                        affiliationSearchBorderPanel.Height - 1);
            };
            affiliationSearchTextBox.TextChanged += (sender, e) => RefreshVisibleAffiliationChoices();

            affiliationCheckedListBox = new SingleClickFilterListBox
            {
                DrawMode = DrawMode.OwnerDrawFixed,
                SelectionMode = SelectionMode.One,
                ItemHeight = 26,
                IntegralHeight = false,
                Location = new Point(9, 38),
                Size = new Size(popupWidth - 20, 210),
                BorderStyle = BorderStyle.None,
                BackColor = Color.White,
                ForeColor = Color.FromArgb(48, 60, 66),
                TabIndex = 1
            };
            affiliationCheckedListBox.DrawItem += AffiliationCheckedListBox_DrawItem;
            affiliationCheckedListBox.MouseClick += AffiliationCheckedListBox_MouseClick;
            affiliationCheckedListBox.KeyDown += AffiliationCheckedListBox_KeyDown;

            affiliationSelectAllButton = new SingleClickButton
            {
                Location = new Point(8, 254),
                Size = new Size(88, 26),
                TabIndex = 2
            };
            affiliationSelectAllButton.Click += (sender, e) => SelectAllActiveFilterChoices();

            affiliationClearButton = new SingleClickButton
            {
                Location = new Point(104, 254),
                Size = new Size(88, 26),
                TabIndex = 3
            };
            affiliationClearButton.Click += (sender, e) => ClearActiveFilterChoices();

            affiliationDoneButton = new SingleClickButton
            {
                Location = new Point(200, 254),
                Size = new Size(88, 26),
                TabIndex = 4
            };
            StyleAffiliationActionButton(affiliationSelectAllButton, false);
            StyleAffiliationActionButton(affiliationClearButton, false);
            StyleAffiliationActionButton(affiliationDoneButton, true);
            affiliationDoneButton.Click += (sender, e) => affiliationDropDown.Close();

            popupPanel.Controls.Add(affiliationSearchBorderPanel);
            popupPanel.Controls.Add(affiliationCheckedListBox);
            popupPanel.Controls.Add(affiliationSelectAllButton);
            popupPanel.Controls.Add(affiliationClearButton);
            popupPanel.Controls.Add(affiliationDoneButton);

            // The button handler manages toggling, avoiding automatic close/reopen flicker.

            affiliationDropDown = CreateFilterPopup(popupPanel);
            affiliationOutsideClickFilter = new PopupOutsideClickMessageFilter(
                () => GetOpenManagedPopup() != null,
                () => GetOpenManagedPopup()?.Bounds ?? Rectangle.Empty,
                IsAnyFilterButtonAt,
                () => AppMenuStrip.RectangleToScreen(AppMenuStrip.ClientRectangle),
                CloseFilterPopups,
                ToggleFilterPopupAtPointer);
            Application.AddMessageFilter(affiliationOutsideClickFilter);
            affiliationFocusMonitor = new System.Windows.Forms.Timer { Interval = 150 };
            affiliationFocusMonitor.Tick += AffiliationFocusMonitor_Tick;
            affiliationDropDown.Closed += (sender, e) =>
            {
                if (!isAnchorModeActive) StopFilterPopupMonitor();
            };
            UpdateAffiliationPopupText();
        }

        private void PopulateAffiliationFilter()
        {
            LoadCustomUiSettings();
            affiliationGroups = allCharacters
                .SelectMany(galleryFilters.GetCharacterAffiliations)
                .Where(area => !string.IsNullOrWhiteSpace(area))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(area => area, StringComparer.OrdinalIgnoreCase)
                .ToList();
            ResizeAffiliationPopupToFit();
            galleryFilters.SelectedAffiliations.Clear();
            affiliationSearchTextBox.Clear();
            RefreshVisibleAffiliationChoices();
            UpdateAffiliationFilterButtonText();
        }

        private void AffiliationFilterButton_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Space) return;
            e.Handled = true;
            e.SuppressKeyPress = true;
            ToggleFilterPopup(false);
        }

        private void RouteFilterButton_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Space) return;
            e.Handled = true;
            e.SuppressKeyPress = true;
            ToggleFilterPopup(true);
        }

        private ToolStripDropDown GetOpenManagedPopup()
        {
            if (quickCompletionPopup?.Visible == true) return quickCompletionPopup;
            if (advancedCompletionPopup?.Visible == true) return advancedCompletionPopup;
            if (completionScopeMenu?.Visible == true) return completionScopeMenu;
            if (metadataDropDown?.Visible == true && isTagModeListOpen?.Invoke() != true) return metadataDropDown;
            return affiliationDropDown?.Visible == true ? affiliationDropDown : null;
        }

        private bool IsAnyFilterButtonAt(IntPtr handle)
        {
            Control target = Control.FromHandle(handle);
            return target == MetadataFilterButton || (!ShowAffiliationHeaders && target == AffiliationFilterButton) ||
                (routeFilterButton?.Visible == true && target == routeFilterButton) ||
                (ButtonCompletionScope?.Enabled == true && target == ButtonCompletionScope) ||
                target == advancedStatusFilterButton ||
                (quickStatusButton?.Enabled == true && target == quickStatusButton) ||
                (quickScopeButton?.Enabled == true && target == quickScopeButton);
        }

        private void OpenMetadataFilter()
        {
            quickCompletionPopup?.Close();
            advancedCompletionPopup?.Close();
            completionScopeMenu?.Close();
            affiliationDropDown?.Close();
            FocusCharacterGallery();
            if (metadataDropDown?.Visible == true) metadataDropDown.Close();
            else ShowMetadataFilterPopup();
        }

        private void ToggleFilterPopupAtPointer(IntPtr handle)
        {
            Control target = Control.FromHandle(handle);

            if (isAnchorModeActive && target?.FindForm() is AnchorSideWindow menuOwner &&
                GetForegroundWindow() != menuOwner.Handle)
            {
                anchorActivationDeadline = DateTime.MinValue;
                anchorMenuRequestsActivation = true;
                try { menuOwner.Activate(); }
                finally { anchorMenuRequestsActivation = false; }
            }
            if (target == quickStatusButton || target == quickScopeButton)
            {
                ToggleQuickCompletionPopup((Button)target);
                return;
            }
            if (target == advancedStatusFilterButton)
            {
                ToggleAdvancedCompletionPopup();
                return;
            }
            if (target == ButtonCompletionScope)
            {
                ToggleCompletionScopeMenu();
                return;
            }
            if (target == MetadataFilterButton)
            {
                OpenMetadataFilter();
                return;
            }

            ToggleFilterPopup(target == routeFilterButton);
        }

        private void ToggleFilterPopup(bool routes)
        {
            if (!routes && ShowAffiliationHeaders) return;
            quickCompletionPopup?.Close();
            advancedCompletionPopup?.Close();
            completionScopeMenu?.Close();
            metadataDropDown?.Close();
            if (affiliationDropDown.Visible && isRouteFilterPopup == routes)
            {
                affiliationDropDown.Close();
                return;
            }

            if (affiliationDropDown.Visible)
                affiliationDropDown.Close();

            isRouteFilterPopup = routes;
            UpdateAffiliationPopupText();
            ResizeAffiliationPopupToFit();
            RefreshVisibleAffiliationChoices();
            Button anchorButton = routes ? routeFilterButton : AffiliationFilterButton;
            ShowFilterPopup(affiliationDropDown, anchorButton);
            StartFilterPopupMonitor();
            affiliationSearchTextBox.Focus();
        }

        private List<string> GetActiveFilterChoices()
        {
            return isRouteFilterPopup ? availableRoutes : affiliationGroups;
        }

        private HashSet<string> GetActiveFilterSelection()
        {
            return isRouteFilterPopup ? galleryFilters.SelectedRoutes : galleryFilters.SelectedAffiliations;
        }

        private void SelectAllActiveFilterChoices()
        {
            HashSet<string> selection = GetActiveFilterSelection();
            selection.Clear();
            selection.UnionWith(GetActiveFilterChoices());
            RefreshVisibleAffiliationChoices();
            UpdateActiveFilterButtonText();
            RefreshCharacterGallery();
        }

        private void ClearActiveFilterChoices()
        {
            GetActiveFilterSelection().Clear();
            RefreshVisibleAffiliationChoices();
            UpdateActiveFilterButtonText();
            RefreshCharacterGallery();
        }

        private void UpdateActiveFilterButtonText()
        {
            if (isRouteFilterPopup)
                UpdateRouteFilterButtonText();
            else
                UpdateAffiliationFilterButtonText();
        }

        private OutsideMouseClickHook anchorFilterMouseHook;
        private bool restoreAnchorToolTips;

        private void StartFilterPopupMonitor()
        {
            if (isAnchorModeActive && anchorFilterMouseHook == null)
            {
                restoreAnchorToolTips = uiToolTip?.Active == true;
                if (restoreAnchorToolTips) uiToolTip.Active = false;
                HideQuickFilterHint();
                anchorFilterMouseHook = new OutsideMouseClickHook(HandleAnchoredMenuClick);

            }
            affiliationFocusMonitor.Start();
        }

        private void StopFilterPopupMonitor()
        {
            affiliationFocusMonitor?.Stop();
            anchorFilterMouseHook?.Dispose();
            anchorFilterMouseHook = null;
            if (restoreAnchorToolTips)
            {
                restoreAnchorToolTips = false;
                if (uiToolTip != null) uiToolTip.Active = true;
            }
        }

        private ToolStripDropDownItem GetOpenTopMenu()
        {
            return AppMenuStrip.Items.OfType<ToolStripDropDownItem>()
                .FirstOrDefault(item => item.HasDropDownItems && item.DropDown.Visible);
        }

        private bool HandleAnchoredMenuClick(Point point, int button)
        {
            if (!isAnchorModeActive) return false;
            const uint rootWindow = 2;
            const int leftButtonDown = 0x0201;
            IntPtr hitWindow = WindowFromPoint(point);
            var popup = GetOpenManagedPopup() ?? (metadataDropDown?.Visible == true ? metadataDropDown : null);
            var topMenu = GetOpenTopMenu();
            if (popup == null && topMenu == null) return false;
            if (button == leftButtonDown)
                hitWindow = ResolveAnchorMenuHit(hitWindow, point);


            if (button == leftButtonDown && IsAnyFilterButtonAt(hitWindow))
            {
                BeginInvoke(new Action(() =>
                {
                    if (!isAnchorModeActive || !IsAnyFilterButtonAt(hitWindow)) return;
                    GetOpenTopMenu()?.HideDropDown();
                    ToggleFilterPopupAtPointer(hitWindow);
                }));
                return true;
            }

            if (button == leftButtonDown && hitWindow == AppMenuStrip.Handle &&
                AppMenuStrip.GetItemAt(AppMenuStrip.PointToClient(point)) is ToolStripDropDownItem nextMenu &&
                nextMenu.HasDropDownItems)
            {
                BeginInvoke(new Action(() =>
                {
                    if (!isAnchorModeActive || !nextMenu.Available) return;
                    anchorActivationDeadline = DateTime.MinValue;
                    anchorMenuRequestsActivation = true;
                    try
                    {
                        var currentMenu = GetOpenTopMenu();
                        bool sameMenu = ReferenceEquals(currentMenu, nextMenu);
                        currentMenu?.HideDropDown();
                        CloseFilterPopups();
                        if (!sameMenu)
                        {
                            nextMenu.Select();
                            nextMenu.ShowDropDown();
                            StartFilterPopupMonitor();
                        }
                    }
                    finally { anchorMenuRequestsActivation = false; }
                }));
                return true;
            }

            if (GetAncestor(hitWindow, rootWindow) == anchoredGameWindow)
            {
                BeginInvoke(new Action(() =>
                {
                    if (popup?.IsDisposed == false && popup.Visible) popup.Close();
                    if (topMenu?.DropDown.Visible == true) topMenu.HideDropDown();
                }));
            }
            return false;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int GetClassName(IntPtr window, StringBuilder className, int capacity);

        private IntPtr ResolveAnchorMenuHit(IntPtr hitWindow, Point point)
        {
            if (hitWindow == IntPtr.Zero || IsAnyFilterButtonAt(hitWindow)) return hitWindow;
            var className = new StringBuilder(64);
            if (GetClassName(hitWindow, className, className.Capacity) == 0 ||
                !string.Equals(className.ToString(), "tooltips_class32", StringComparison.OrdinalIgnoreCase))
                return hitWindow;

            GetWindowThreadProcessId(hitWindow, out uint tooltipProcess);
            GetWindowThreadProcessId(anchorLeftWindow.Handle, out uint anchorProcess);
            if (tooltipProcess != anchorProcess) return hitWindow;


            foreach (var target in new Control[] { MetadataFilterButton, AffiliationFilterButton,
                routeFilterButton, advancedStatusFilterButton, quickStatusButton, quickScopeButton,
                ButtonCompletionScope, AppMenuStrip })
            {
                if (target?.IsHandleCreated == true && target.Visible && target.Enabled &&
                    (target == AppMenuStrip || IsAnyFilterButtonAt(target.Handle)) &&
                    target.RectangleToScreen(target.ClientRectangle).Contains(point))
                    return target.Handle;
            }
            return hitWindow;
        }

        private void AffiliationFocusMonitor_Tick(object sender, EventArgs e)
        {
            if (affiliationDropDown?.Visible != true && metadataDropDown?.Visible != true &&
                completionScopeMenu?.Visible != true && advancedCompletionPopup?.Visible != true &&
                quickCompletionPopup?.Visible != true && (!isAnchorModeActive || GetOpenTopMenu() == null))
            {
                StopFilterPopupMonitor();
                return;
            }

            IntPtr foregroundWindow = GetForegroundWindow();
            if (foregroundWindow == IntPtr.Zero ||
                (isAnchorModeActive && foregroundWindow == anchoredGameWindow)) return;

            uint foregroundProcessId;
            GetWindowThreadProcessId(foregroundWindow, out foregroundProcessId);
            using (Process currentProcess = Process.GetCurrentProcess())
            {
                if (foregroundProcessId != (uint)currentProcess.Id)
                {

                    CloseFilterPopups();
                }
            }
        }

        private void CloseAffiliationPopupBeforeMenuClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) CloseFilterPopups();
        }

        private void AttachAffiliationPopupDismissalHandlers(ToolStripItemCollection items)
        {
            foreach (ToolStripItem item in items)
            {
                item.MouseDown += CloseAffiliationPopupBeforeMenuClick;
                if (item is ToolStripDropDownItem dropDownItem)
                {
                    dropDownItem.DropDownOpening += CloseAffiliationPopupOnMenuActivation;
                    if (dropDownItem.DropDownItems.Count > 0)
                        AttachAffiliationPopupDismissalHandlers(dropDownItem.DropDownItems);
                }
            }
        }

        private void CloseAffiliationPopupOnMenuActivation(object sender, EventArgs e)
        {
            CloseFilterPopups();
            if (isAnchorModeActive) StartFilterPopupMonitor();
        }

        private void CloseAffiliationPopupOnMenuStripMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) CloseFilterPopups();
        }

        private void ResizeAffiliationPopupToFit()
        {
            if (affiliationDropDown == null || affiliationDropDown.Items.Count == 0) return;
            var host = affiliationDropDown.Items[0] as ToolStripControlHost;
            var popupPanel = host?.Control as Panel;
            if (popupPanel == null) return;

            const int maximumVisibleRows = 12;
            const int rowHeight = 26;
            const int listTop = 38;
            int visibleRows = Math.Min(Math.Max(GetActiveFilterChoices().Count, 1), maximumVisibleRows);
            int listHeight = visibleRows * rowHeight;
            int buttonsTop = listTop + listHeight + 6;
            int popupHeight = buttonsTop + 26 + 8;

            affiliationCheckedListBox.Size = new Size(280, listHeight);
            affiliationSelectAllButton.Location = new Point(8, buttonsTop);
            affiliationClearButton.Location = new Point(104, buttonsTop);
            affiliationDoneButton.Location = new Point(200, buttonsTop);
            popupPanel.Size = new Size(298, popupHeight - 2);
            host.Size = popupPanel.Size;
        }

        private void Form1_LocationChanged(object sender, EventArgs e)
        {
            PositionAffiliationPopup();
        }

        private void Form1_SizeChanged(object sender, EventArgs e)
        {
            PositionAffiliationPopup();
        }

        private void PositionAffiliationPopup()
        {
            Button anchorButton = isRouteFilterPopup ? routeFilterButton : AffiliationFilterButton;
            PositionFilterPopup(affiliationDropDown, anchorButton);
            PositionFilterPopup(metadataDropDown, MetadataFilterButton);
            PositionFilterPopup(completionScopeMenu, ButtonCompletionScope);
            PositionFilterPopup(advancedCompletionPopup, advancedStatusFilterButton);
            PositionFilterPopup(quickCompletionPopup, quickCompletionPopup?.SourceControl as Button);
        }

        private void CloseFilterPopups()
        {

            affiliationDropDown?.Close();
            metadataDropDown?.Close();
            completionScopeMenu?.Close();
            advancedCompletionPopup?.Close();
            quickCompletionPopup?.Close();
        }

        private void PositionFilterPopup(ToolStripDropDown popup, Button anchorButton)
        {
            if (popup?.Visible != true || anchorButton?.IsHandleCreated != true)
                return;

            Point location = GetFilterPopupLocation(anchorButton, popup.Size);
            if (popup.Location != location) popup.Location = location;
        }

        private void ShowFilterPopup(ToolStripDropDown popup, Button anchorButton)
        {
            foreach (var host in popup.Items.OfType<ToolStripControlHost>())
                host.Control.PerformLayout();
            popup.PerformLayout();
            Size size = popup.AutoSize ? popup.GetPreferredSize(Size.Empty) : popup.Size;
            Point location = GetFilterPopupLocation(anchorButton, size);
            popup.Show(anchorButton, anchorButton.PointToClient(location));
        }

        private Point GetFilterPopupLocation(Button anchorButton, Size popupSize)
        {
            Point anchor = anchorButton.PointToScreen(new Point(0, anchorButton.Height));
            Rectangle workArea = Screen.FromControl(anchorButton).WorkingArea;
            int x = Math.Max(workArea.Left, Math.Min(anchor.X, workArea.Right - popupSize.Width));
            int y = anchor.Y;
            if (isAnchorModeActive && anchorButton.FindForm() == anchorLeftWindow)
            {
                // Reserve the entire toolbar, including rows below the opening button.
                int toolbarTop = AppMenuStrip.PointToScreen(Point.Empty).Y;
                int toolbarBottom = FlowLayoutPanelCharacterGallery.PointToScreen(Point.Empty).Y;
                if (toolbarBottom + popupSize.Height <= workArea.Bottom)
                    y = toolbarBottom;
                else if (toolbarTop - popupSize.Height >= workArea.Top)
                    y = toolbarTop - popupSize.Height;
                else
                {
                    Rectangle gallery = anchorLeftWindow.Bounds;
                    if (gallery.Right + popupSize.Width <= workArea.Right)
                        x = gallery.Right;
                    else if (gallery.Left - popupSize.Width >= workArea.Left)
                        x = gallery.Left - popupSize.Width;
                }
            }
            else
            {
                int gap = anchorButton == advancedStatusFilterButton ? 4 : 0;
                y += gap;
                if (y + popupSize.Height > workArea.Bottom)
                    y = anchorButton.PointToScreen(Point.Empty).Y - popupSize.Height - gap;
            }
            y = Math.Max(workArea.Top, Math.Min(y, workArea.Bottom - popupSize.Height));
            if (anchorButton == advancedStatusFilterButton)
            {
                Rectangle button = anchorButton.RectangleToScreen(anchorButton.ClientRectangle);
                if (new Rectangle(new Point(x, y), popupSize).IntersectsWith(button))
                {
                    const int gap = 4;
                    if (button.Right + gap + popupSize.Width <= workArea.Right)
                        x = button.Right + gap;
                    else if (button.Left - gap - popupSize.Width >= workArea.Left)
                        x = button.Left - gap - popupSize.Width;
                }
            }
            return new Point(x, y);
        }

        private void RefreshVisibleAffiliationChoices()
        {
            if (affiliationCheckedListBox == null) return;

            string query = affiliationSearchTextBox.Text.Trim();
            try
            {
                affiliationCheckedListBox.BeginUpdate();
                affiliationCheckedListBox.Items.Clear();
                foreach (string group in GetActiveFilterChoices().Where(group =>
                    string.IsNullOrEmpty(query) || group.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    affiliationCheckedListBox.Items.Add(group);
                }
            }
            finally
            {
                affiliationCheckedListBox.EndUpdate();
                affiliationCheckedListBox.SyncScrollBar();
                affiliationCheckedListBox.Invalidate();
            }
        }

        private void AffiliationCheckedListBox_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;

            string group = affiliationCheckedListBox.Items[e.Index] as string;
            bool checkedItem = !string.IsNullOrEmpty(group) && GetActiveFilterSelection().Contains(group);
            bool hovered = (e.State & DrawItemState.Selected) != 0;
            var rowColor = hovered
                ? (darkTheme ? Color.FromArgb(54, 68, 87) : Color.FromArgb(235, 246, 239))
                : affiliationCheckedListBox.BackColor;
            using (var background = new SolidBrush(rowColor))
                e.Graphics.FillRectangle(background, e.Bounds);

            // Match ModernCheckBox in the details pane: 14px rounded square,
            // green fill, 1.5px outline, and the same rounded white tick.
            const int boxSize = 14;
            int boxTop = e.Bounds.Top + Math.Max(1, (Math.Min(e.Bounds.Height, 24) - boxSize) / 2 - 1);
            var box = new Rectangle(e.Bounds.Left + 2, boxTop, boxSize, boxSize);
            Color green = Color.FromArgb(57, 151, 105);
            Color border = checkedItem ? green : Color.FromArgb(132, 143, 151);
            using (var path = ModernCheckBox.CreateRoundedBox(box, 3))
            using (var fill = new SolidBrush(checkedItem ? green : rowColor))
            using (var outline = new Pen(border, 1.5f))
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(outline, path);
            }
            if (checkedItem)
            {
                using (var tick = new Pen(Color.White, 2f))
                {
                    tick.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                    tick.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    e.Graphics.DrawLines(tick, new[]
                    {
                        new Point(box.Left + 3, boxTop + 7), new Point(box.Left + 6, boxTop + 10), new Point(box.Left + 11, boxTop + 4)
                    });
                }
            }

            int textTop = e.Bounds.Top + Math.Max(0, (e.Bounds.Height - affiliationCheckedListBox.Font.Height) / 2);
            var textBounds = new Rectangle(e.Bounds.Left + 22, textTop,
                Math.Max(0, e.Bounds.Width - 24), Math.Max(affiliationCheckedListBox.Font.Height, e.Bounds.Height - textTop));
            TextRenderer.DrawText(e.Graphics, affiliationCheckedListBox.Items[e.Index].ToString(), affiliationCheckedListBox.Font,
                textBounds, affiliationCheckedListBox.ForeColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private static void StyleAffiliationActionButton(Button button, bool primary)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.BorderColor = Color.FromArgb(213, 222, 226);
            button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(42, 96, 154) : Color.FromArgb(239, 246, 255);
            button.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(33, 79, 128) : Color.FromArgb(221, 235, 250);
            button.BackColor = primary ? Color.FromArgb(49, 112, 181) : Color.White;
            button.ForeColor = primary ? Color.White : Color.FromArgb(49, 112, 181);
            button.UseVisualStyleBackColor = false;
            button.Font = new Font(button.Font, primary ? FontStyle.Bold : FontStyle.Regular);
            button.Cursor = Cursors.Hand;
        }

        private void AffiliationCheckedListBox_MouseClick(object sender, MouseEventArgs e)
        {
            int index = affiliationCheckedListBox.IndexFromPoint(e.Location);
            ToggleAffiliationChoiceAt(index);
        }

        private void AffiliationCheckedListBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Space) return;
            ToggleAffiliationChoiceAt(affiliationCheckedListBox.SelectedIndex);
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        private void ToggleAffiliationChoiceAt(int index)
        {
            if (index < 0 || index >= affiliationCheckedListBox.Items.Count) return;
            string group = affiliationCheckedListBox.Items[index] as string;
            if (string.IsNullOrEmpty(group)) return;

            HashSet<string> selection = GetActiveFilterSelection();
            if (!selection.Add(group))
                selection.Remove(group);

            affiliationCheckedListBox.Invalidate(affiliationCheckedListBox.GetItemRectangle(index));
            UpdateActiveFilterButtonText();
            if (!isSwitchingGame)
                BeginInvoke(new Action(RefreshCharacterGallery));
        }

        private void UpdateAffiliationFilterButtonText()
        {
            string allLabel = activeGameId == "daibanchou" ? "All Chapters" : "All Affiliations";
            if (galleryFilters.SelectedAffiliations.Count == 0)
            {
                AffiliationFilterButton.Text = GetAffiliationFilterLabel("all", T(allLabel));
                return;
            }

            string selectedLabel = GetAffiliationFilterLabel("selected", T("Affiliations") + " ({count})");
            AffiliationFilterButton.Text = selectedLabel.Replace("{count}", galleryFilters.SelectedAffiliations.Count.ToString());
        }

        private void UpdateRouteFilterButtonText()
        {
            if (routeFilterButton == null) return;
            if (galleryFilters.SelectedRoutes.Count == 0 || galleryFilters.SelectedRoutes.Count >= availableRoutes.Count)
            {
                routeFilterButton.Text = T("All Routes");
                return;
            }

            routeFilterButton.Text = T("Routes ({count})")
                .Replace("{count}", galleryFilters.SelectedRoutes.Count.ToString());
        }

        private static void ClearGalleryMarkers(Dictionary<string, GalleryMarkerSetting> markers)
        {
            foreach (var marker in markers.Values)
            {
                marker.LoadedImage?.Dispose();
                marker.LoadedDarkImage?.Dispose();
            }
            markers.Clear();
        }

        private static void LoadGalleryMarkerSettings(Dictionary<string, GalleryMarkerSetting> source,
            Dictionary<string, GalleryMarkerSetting> destination, string databaseFolder, bool allowDarkImage = false)
        {
            if (source == null) return;
            foreach (var pair in source)
            {
                var marker = pair.Value;
                if (marker == null) continue;
                marker.LoadedImage = LoadGalleryMarkerImage(databaseFolder, marker.ImagePath);
                marker.LoadedDarkImage = allowDarkImage ? LoadGalleryMarkerImage(databaseFolder, marker.DarkImagePath) : null;
                destination[pair.Key] = marker;
            }
        }

        private static Image LoadGalleryMarkerImage(string databaseFolder, string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            try
            {
                using (var image = Image.FromFile(Path.Combine(databaseFolder, path)))
                    return new Bitmap(image);
            }
            catch { return null; }
        }

        private void LoadCustomUiSettings()
        {
            showSkillsOnCharacterCard = true;
            tooltipFontFamily = null;
            tooltipFontPath = null;
            galleryFilters.AffiliationFieldKey = null;
            ClearGalleryMarkers(galleryMarkers);
            ClearGalleryMarkers(overlayMarkers);
            alternateNameButton?.SetCustomIcon(null);
            customAlternateNameIcon?.Dispose();
            customAlternateNameIcon = null;
            skillMetadataFields.Clear();
            customAffiliationFilterLabels.Clear();
            customGameNameTranslations.Clear();
            customSectionLabels.Clear();
            customCharacterFieldLabels.Clear();
            try
            {
                string databasePath = activeGameId == "custom" ? customGameDatabasePath : charactersDatabasePath;
                if (string.IsNullOrWhiteSpace(databasePath)) return;
                string databaseFolder = Path.GetDirectoryName(Path.GetFullPath(databasePath));
                string settingsPath = Path.Combine(databaseFolder, "ui.json");
                if (!File.Exists(settingsPath)) return;

                var settings = (new JavaScriptSerializer { MaxJsonLength = int.MaxValue }).Deserialize<CustomUiSettings>(File.ReadAllText(settingsPath));
                if (settings == null) return;
                showSkillsOnCharacterCard = !Equals(settings.ShowSkillsOnCharacterCard, false);
                tooltipFontFamily = (settings.TooltipFontFamily as string)?.Trim();
                tooltipFontPath = PrototypeFont.ResolveProfileFontPath(databasePath, (settings.TooltipFontPath as string)?.Trim());
                if (settings.AffiliationFieldKey is string affiliationKey && allCharacters.FirstOrDefault()?.MetadataFields
                    .Any(field => field.Key == affiliationKey) == true)
                    galleryFilters.AffiliationFieldKey = affiliationKey;
                LoadGalleryMarkerSettings(settings.GalleryMarkers, galleryMarkers, databaseFolder, allowDarkImage: true);
                LoadGalleryMarkerSettings(settings.OverlayMarkers, overlayMarkers, databaseFolder);
                if (settings.GameName != null)
                    foreach (var translation in settings.GameName)
                        customGameNameTranslations[translation.Key] = translation.Value;
                CopyCustomUiLabels(settings.AffiliationFilterLabels, customAffiliationFilterLabels);
                CopyCustomUiLabels(settings.SectionLabels, customSectionLabels);
                CopyCustomUiLabels(settings.CharacterFieldLabels, customCharacterFieldLabels);
                if (activeGameId == "custom" && settings.AlternateNameIconPath is string iconReference &&
                    !string.IsNullOrWhiteSpace(iconReference))
                {
                    try
                    {
                        string iconPath = Path.GetFullPath(Path.Combine(databaseFolder, iconReference));
                        if (File.Exists(iconPath))
                        {
                            using (var stream = File.OpenRead(iconPath))
                            using (var source = Image.FromStream(stream))
                                customAlternateNameIcon = new Bitmap(source);
                        }
                    }
                    catch (Exception)
                    {
                        customAlternateNameIcon = null;
                    }
                }
                if (settings.SkillMetadataFields != null)
                    skillMetadataFields.AddRange(settings.SkillMetadataFields.Where(field => field != null &&
                        !string.IsNullOrWhiteSpace(field.Key) && !string.IsNullOrWhiteSpace(field.Label)));
                UpdateGameMenuState();
            }
            catch (Exception)
            {
                // Optional UI settings must not prevent a custom character database from loading.
                customAffiliationFilterLabels.Clear();
                customGameNameTranslations.Clear();
                customSectionLabels.Clear();
                customCharacterFieldLabels.Clear();
                skillMetadataFields.Clear();
                customAlternateNameIcon?.Dispose();
                customAlternateNameIcon = null;
                UpdateGameMenuState();
            }
        }

        private static void CopyCustomUiLabels(
            Dictionary<string, Dictionary<string, string>> source,
            Dictionary<string, Dictionary<string, string>> destination)
        {
            if (source == null) return;
            foreach (var label in source)
                if (label.Value != null)
                    destination[label.Key] = label.Value;
        }

        private string ResolveCustomUiLabel(Dictionary<string, string> translations, string fallback)
        {
            if (activeGameId == "custom" && translations != null)
            {
                if (translations.TryGetValue(uiLanguage, out string localized) && !string.IsNullOrWhiteSpace(localized))
                    return localized;
                if (translations.TryGetValue("default", out string defaultText) && !string.IsNullOrWhiteSpace(defaultText))
                    return defaultText;
            }
            return fallback;
        }

        private string GetCustomSectionLabel(string key, string fallback)
        {
            customSectionLabels.TryGetValue(key, out Dictionary<string, string> translations);
            return ResolveCustomUiLabel(translations, fallback);
        }

        private string GetCustomCharacterFieldLabel(string key, string fallback)
        {
            customCharacterFieldLabels.TryGetValue(key, out Dictionary<string, string> translations);
            return ResolveCustomUiLabel(translations, fallback);
        }

        private string GetAffiliationFilterLabel(string state, string fallback)
        {
            customAffiliationFilterLabels.TryGetValue(state, out Dictionary<string, string> translations);
            return ResolveCustomUiLabel(translations, fallback);
        }

        private void UpdateAffiliationPopupText()
        {
            if (affiliationSelectAllButton == null) return;
            affiliationSelectAllButton.Text = T("Select all");
            affiliationClearButton.Text = T("Clear");
            affiliationDoneButton.Text = T("Done");
            affiliationSearchTextBox.SetHint(T(isRouteFilterPopup ? "Search routes..." : "Search affiliations..."), darkTheme);
        }

        #endregion

        #region Thumbnail creation and gallery controls

        private void Form1_FormClosed(object sender, FormClosedEventArgs e)
        {
            CloseAlternateNamePopup();
            customAlternateNameIcon?.Dispose();
            customAlternateNameIcon = null;
            if (alternateNameButtonClickFilter != null)
            {
                Application.RemoveMessageFilter(alternateNameButtonClickFilter);
                alternateNameButtonClickFilter = null;
            }
            if (galleryKeyboardFilter != null)
            {
                Application.RemoveMessageFilter(galleryKeyboardFilter);
                galleryKeyboardFilter = null;
            }
            if (searchFocusReleaseFilter != null)
            {
                Application.RemoveMessageFilter(searchFocusReleaseFilter);
                searchFocusReleaseFilter = null;
            }
            if (affiliationOutsideClickFilter != null)
            {
                Application.RemoveMessageFilter(affiliationOutsideClickFilter);
                affiliationOutsideClickFilter = null;
            }
            Interlocked.Increment(ref thumbnailLoadGeneration);
            ClearThumbnailCache();
            ClearAvatarCache();
            affiliationDropDown?.Dispose();
            StopFilterPopupMonitor();
            affiliationFocusMonitor?.Dispose();
        }

        private void ClearThumbnailCache()
        {
            lock (characterThumbnailCacheLock)
            {
                thumbnailCacheVersion++;
                foreach (Bitmap thumbnail in characterThumbnailCache.Values)
                    thumbnail.Dispose();
                characterThumbnailCache.Clear();
            }
        }

        private void ClearCharacterGallery()
        {
            UpdateGalleryCountLabel(0);
            Interlocked.Increment(ref thumbnailLoadGeneration);
            lock (thumbnailQueueLock)
                thumbnailLoadQueue.Clear();
            FlowLayoutPanelCharacterGallery.SuspendLayout();
            try
            {
                foreach (Control control in FlowLayoutPanelCharacterGallery.Controls.Cast<Control>().ToList())
                {
                    if (control is Panel tile)
                    {
                        foreach (PictureBox pictureBox in tile.Controls.OfType<PictureBox>())
                        {
                            Image oldImage = pictureBox.Image;
                            pictureBox.Image = null;
                            oldImage?.Dispose();
                        }
                    }
                    control.Dispose();
                }
                FlowLayoutPanelCharacterGallery.Controls.Clear();
            }
            finally
            {
                FlowLayoutPanelCharacterGallery.ResumeLayout();
            }
        }

        // Clip the thumbnail to a rounded frame so square image corners cannot cover
        // the rounded gallery card beneath it.
        private sealed class RoundedAvatarPictureBox : PictureBox
        {
            public RoundedAvatarPictureBox()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BorderStyle = BorderStyle.None;
                SizeMode = PictureBoxSizeMode.StretchImage;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (Image == null || Width < 10 || Height < 10) return;
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                var bounds = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using (var path = CreateRoundedPath(bounds, 5))
                {
                    var state = e.Graphics.Save();
                    try
                    {
                        e.Graphics.SetClip(path);
                        e.Graphics.DrawImage(Image, ClientRectangle);
                    }
                    finally { e.Graphics.Restore(state); }
                    using (var border = new Pen(Color.FromArgb(160, 170, 180), 1f))
                        e.Graphics.DrawPath(border, path);
                }
            }

            private static System.Drawing.Drawing2D.GraphicsPath CreateRoundedPath(RectangleF bounds, int radius)
            {
                int diameter = radius * 2;
                var path = new System.Drawing.Drawing2D.GraphicsPath();
                path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
                path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
                path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
                path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
                path.CloseFigure();
                return path;
            }
        }

        // Give the portrait and identity details a distinct white card surface.
        private sealed class RoundedCharacterHeaderPanel : Panel
        {
            public RoundedCharacterHeaderPanel()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Color.White;
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                if (Parent != null)
                    e.Graphics.Clear(Parent.BackColor);
                else
                    base.OnPaintBackground(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (Width < 12 || Height < 12) return;

                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var bounds = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using (var path = CreateRoundedPath(bounds, 9))
                using (var fill = new SolidBrush(BackColor))
                using (var border = new Pen(Color.FromArgb(220, 226, 232), 1f))
                {
                    e.Graphics.FillPath(fill, path);
                    e.Graphics.DrawPath(border, path);
                }
            }

            private static System.Drawing.Drawing2D.GraphicsPath CreateRoundedPath(RectangleF bounds, int radius)
            {
                int diameter = radius * 2;
                var path = new System.Drawing.Drawing2D.GraphicsPath();
                path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
                path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
                path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
                path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
                path.CloseFigure();
                return path;
            }
        }

        private string GetGalleryMarkerTooltip()
        {
            if (galleryMarkerLayout == MarkerLayout.None) return string.Empty;
            var markers = galleryMarkerLayout == MarkerLayout.Overlay ? overlayMarkers : galleryMarkers;
            Func<string, string, string> symbol = (key, fallback) =>
            {
                if (markers.TryGetValue(key, out GalleryMarkerSetting setting))
                {
                    if (setting.GetImage(darkTheme && galleryMarkerLayout != MarkerLayout.Overlay) != null) return T("Icon");
                    if (!string.IsNullOrWhiteSpace(setting.Text)) return setting.Text;
                }
                return fallback;
            };
            string recruitment = GetCustomSectionLabel("howToObtain", T("HOW TO OBTAIN"));
            string clear = GetCustomSectionLabel("characterClear", T("CHARACTER CLEAR"));
            string cg = GetCustomSectionLabel("cgList", activeGameId == "daiteikoku" ? T("EVENTS") : T("CG LIST"));
            return symbol("Recruitment", "R") + " — " + recruitment + "\n" +
                symbol("CharacterClear", "CL") + " — " + clear + "\n" +
                symbol("CG", "CG") + " — " + cg + "\n" +
                symbol("Complete", "✓") + " — " + T("All tracked items complete") + "\n" +
                T("A marker appears when its checklist is complete.");
        }

        private void ApplyMarkerLayout(Panel tile, RoundedThumbnailPictureBox portrait)
        {
            portrait.LayoutMode = galleryMarkerLayout;
            portrait.Markers = galleryMarkerLayout == MarkerLayout.Overlay ? overlayMarkers : galleryMarkers;
            bool below = galleryMarkerLayout == MarkerLayout.Below;
            int portraitSize = Math.Min(76, tile.Width - 8);
            int portraitWidth = portraitSize + (galleryMarkerLayout == MarkerLayout.Beside ? 4 : 0);
            // Keep both margins equal when the tile and portrait widths have different parity.
            int inset = (tile.Width - portraitWidth) % 2;
            portrait.SetBounds((tile.Width - portraitWidth + inset) / 2, portrait.Top, portraitWidth - inset,
                portraitSize - inset + (below ? RoundedThumbnailPictureBox.BadgeStripHeight : 0));
            var name = tile.Controls.OfType<GalleryCharacterNameLabel>().First();
            name.Top = portrait.Bottom + inset + (below ? -3 : 3);
            if (below) name.BringToFront();
            tile.Height = name.Bottom + 2;
            uiToolTip?.SetToolTip(portrait, GetGalleryMarkerTooltip());
            portrait.Invalidate();
        }

        private Control CreateCharacterTile(Character character, int tileWidth, out bool needsThumbnail)
        {
            needsThumbnail = !TryGetCachedThumbnail(CaptureThumbnailSource(character), out Image cachedThumbnail);
            int portraitSize = Math.Min(76, tileWidth - 8);
            int labelTop = portraitSize + 6;
            const int nameLabelHeight = 30;
            var tile = new GalleryTilePanel
            {
                IsFavoriteTile = IsFavorite(character.Name),
                IsCompletedTile = !hideProgressOverlays && character.IsCompleted,
                Name = "CharacterTile_" + character.Name.Replace(' ', '_'),
                Size = new Size(tileWidth, labelTop + nameLabelHeight + 2),
                Margin = new Padding(2),
                BackColor = SystemColors.Control,
                BorderStyle = BorderStyle.None,
                Tag = character,
                Cursor = Cursors.Hand
            };

            var portrait = new RoundedThumbnailPictureBox
            {
                Name = "Portrait_" + character.Name.Replace(' ', '_'),
                Top = 3,
                Size = new Size(portraitSize, portraitSize),
                Image = cachedThumbnail ?? CreateLoadingPlaceholderThumbnail(),
                Markers = galleryMarkers,
                IsRecruited = IsRecruitmentComplete(character),
                IsCgComplete = IsCgListComplete(character),
                IsCharacterClearComplete = IsCharacterClearComplete(character),
                IsOverallComplete = character.IsCompleted,
                Tag = character,
                Cursor = Cursors.Hand
            };

            var nameLabel = new GalleryCharacterNameLabel
            {
                Name = "Name_" + character.Name.Replace(' ', '_'),
                CharacterName = character.Name,
                VisualState = GetGalleryCompletionVisualState(character),
                Location = new Point(3, labelTop),
                Size = new Size(tileWidth - 6, nameLabelHeight),
                Tag = character,
                Cursor = Cursors.Hand
            };

            tile.Controls.Add(portrait);
            tile.Controls.Add(nameLabel);
            ApplyMarkerLayout(tile, portrait);
            tile.RefreshChildSurfaces();
            tile.Click += CharacterTile_Click;
            portrait.Click += CharacterTile_Click;
            nameLabel.Click += CharacterTile_Click;
            tile.MouseEnter += (sender, e) => tile.SetHovered(true);
            portrait.MouseEnter += (sender, e) => tile.SetHovered(true);
            nameLabel.MouseEnter += (sender, e) => tile.SetHovered(true);
            tile.MouseLeave += (sender, e) => tile.RefreshHoverState();
            portrait.MouseLeave += (sender, e) => tile.RefreshHoverState();
            nameLabel.MouseLeave += (sender, e) => tile.RefreshHoverState();
            return tile;
        }

        private static Image CreateLoadingPlaceholderThumbnail()
        {
            var placeholder = new Bitmap(100, 100);
            using (Graphics graphics = Graphics.FromImage(placeholder))
            using (var skeletonBrush = new SolidBrush(Color.FromArgb(222, 225, 229)))
            {
                graphics.Clear(Color.FromArgb(244, 245, 247));
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                graphics.FillEllipse(skeletonBrush, 36, 18, 28, 28);
                graphics.FillEllipse(skeletonBrush, 21, 55, 58, 52);
                graphics.FillRectangle(skeletonBrush, 21, 78, 58, 25);
            }
            return placeholder;
        }

        private void QueueCharacterThumbnailLoad(Character character, Panel tile)
        {
            PictureBox portrait = tile.Controls.OfType<PictureBox>().FirstOrDefault();
            if (portrait == null) return;

            lock (thumbnailQueueLock)
            {
                thumbnailLoadQueue.Enqueue(new ThumbnailLoadRequest
                {
                    Character = character,
                    Tile = tile,
                    Portrait = portrait,
                    Source = CaptureThumbnailSource(character),
                    Generation = Volatile.Read(ref thumbnailLoadGeneration)
                });

                if (isThumbnailQueueRunning) return;
                isThumbnailQueueRunning = true;
            }

            Task.Run(ProcessThumbnailLoadQueue);
        }

        private void ProcessThumbnailLoadQueue()
        {
            while (true)
            {
                ThumbnailLoadRequest request;
                lock (thumbnailQueueLock)
                {
                    if (thumbnailLoadQueue.Count == 0)
                    {
                        isThumbnailQueueRunning = false;
                        return;
                    }
                    request = thumbnailLoadQueue.Dequeue();
                }

                if (request.Generation != Volatile.Read(ref thumbnailLoadGeneration)
                    || request.Tile.IsDisposed || request.Portrait.IsDisposed)
                    continue;

                Image loadedThumbnail;
                try
                {
                    loadedThumbnail = CreateCharacterThumbnail(request.Source, request.Generation);
                }
                catch (Exception)
                {
                    // Keep the neutral placeholder visible if a character image is unavailable.
                    continue;
                }

                if (request.Generation != Volatile.Read(ref thumbnailLoadGeneration) || IsDisposed || !IsHandleCreated)
                {
                    loadedThumbnail.Dispose();
                    continue;
                }

                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        // A game switch or gallery refresh can invalidate this request while
                        // the callback waits for the UI thread. Check again before assigning the image.
                        if (request.Generation != Volatile.Read(ref thumbnailLoadGeneration)
                            || request.Tile.IsDisposed || request.Portrait.IsDisposed
                            || !ReferenceEquals(request.Portrait.Tag, request.Character))
                        {
                            loadedThumbnail.Dispose();
                            return;
                        }

                        if (request.Source.Overlay != GetThumbnailOverlay(request.Character))
                        {
                            loadedThumbnail.Dispose();
                            QueueCharacterThumbnailLoad(request.Character, request.Tile);
                            return;
                        }

                        Image oldImage = request.Portrait.Image;
                        request.Portrait.Image = loadedThumbnail;
                        oldImage?.Dispose();
                    }));
                }
                catch (InvalidOperationException)
                {
                    loadedThumbnail.Dispose();
                }
            }
        }

        private bool TryGetCachedThumbnail(ThumbnailSource source, out Image thumbnail)
        {
            lock (characterThumbnailCacheLock)
            {
                if (characterThumbnailCache.TryGetValue(source.CacheKey, out Bitmap cached))
                {
                    // Each PictureBox owns its copy, so disposing a filtered tile cannot damage the cache.
                    thumbnail = (Bitmap)cached.Clone();
                    return true;
                }
            }
            thumbnail = null;
            return false;
        }

        private Image CreateCharacterThumbnail(ThumbnailSource source, int generation)
        {
            int cacheVersion;
            lock (characterThumbnailCacheLock)
            {
                if (characterThumbnailCache.TryGetValue(source.CacheKey, out Bitmap cached))
                    return (Bitmap)cached.Clone();
                cacheVersion = thumbnailCacheVersion;
            }

            // File access, decoding and resizing must not block the UI's memory-cache lookups.
            string fullPath = ResolveCharacterImagePath(source.ImagePath, source.DatabasePath);
            string customThumbnailPath = ResolveCharacterThumbnailPath(source.ImagePath, source.ThumbnailPath, source.DatabasePath);
            bool hasCustomThumbnail = File.Exists(customThumbnailPath);
            string imageToLoad = hasCustomThumbnail ? customThumbnailPath : fullPath;
            bool fitInsideSquare = hasCustomThumbnail || string.Equals(Path.GetFileName(fullPath), "unknown_character.png", StringComparison.OrdinalIgnoreCase);
            Bitmap thumbnail = thumbnailRenderer.Create(imageToLoad, fitInsideSquare,
                source.CropOffsetX, source.CropOffsetY, source.CropSize, source.ImageBackground, source.Overlay);

            lock (characterThumbnailCacheLock)
            {
                // An old game's worker must not repopulate a cache cleared during a switch or close.
                if (cacheVersion != thumbnailCacheVersion || generation != Volatile.Read(ref thumbnailLoadGeneration))
                    return thumbnail;
                if (characterThumbnailCache.TryGetValue(source.CacheKey, out Bitmap cached))
                {
                    thumbnail.Dispose();
                    return (Bitmap)cached.Clone();
                }
                characterThumbnailCache[source.CacheKey] = thumbnail;
                return (Bitmap)thumbnail.Clone();
            }
        }

        private string ResolveCharacterImagePath(string relativePath)
        {
            return ResolveCharacterImagePath(relativePath, charactersDatabasePath);
        }

        private string ResolveCharacterImagePath(string relativePath, string databasePath)
        {
            string dataFolder = Path.GetDirectoryName(Path.GetFullPath(databasePath));
            string fullPath = string.IsNullOrWhiteSpace(relativePath)
                ? string.Empty
                : (Path.IsPathRooted(relativePath) ? relativePath : Path.Combine(dataFolder, relativePath));

            if (File.Exists(fullPath))
                return fullPath;

            string customFallback = Path.Combine(dataFolder, "images", "unknown_character.png");
            if (File.Exists(customFallback))
                return customFallback;

            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "images", "unknown_character.png");
        }

        private string ResolveCharacterThumbnailPath(string imagePath, string thumbnailPath, string databasePath)
        {
            string dataFolder = Path.GetDirectoryName(Path.GetFullPath(databasePath));
            if (!string.IsNullOrWhiteSpace(thumbnailPath))
            {
                return Path.IsPathRooted(thumbnailPath)
                    ? thumbnailPath
                    : Path.Combine(dataFolder, thumbnailPath);
            }

            if (string.IsNullOrWhiteSpace(imagePath))
                return string.Empty;

            string imageFileName = Path.GetFileName(imagePath);
            return Path.Combine(dataFolder, "thumbnails", imageFileName);
        }

        private ThumbnailSource CaptureThumbnailSource(Character character)
        {
            return new ThumbnailSource(character, charactersDatabasePath, GetThumbnailOverlay(character));
        }

        private ThumbnailOverlay GetThumbnailOverlay(Character character)
        {
            if (hideProgressOverlays) return ThumbnailOverlay.None;
            if (character.IsCompleted) return ThumbnailOverlay.Completed;
            return IsHighlightedInGallery(character, progressOverlayScope)
                ? ThumbnailOverlay.InProgress : ThumbnailOverlay.None;
        }

        private void CharacterTile_Click(object sender, EventArgs e)
        {
            if (sender is Control control)
            {
                Character character = control.Tag as Character;
                if (character == null && control.Parent != null)
                    character = control.Parent.Tag as Character;
                if (character != null)
                    SelectCharacter(character);
            }
        }

        private void SelectCharacter(Character character)
        {
            if (character == null)
            {
                ClearDetailsView();
                return;
            }

            bool sameCharacter = ReferenceEquals(selectedCharacter, character);
            selectedCharacter = character;
            UpdateCharacterTileSelection();

            if (!sameCharacter)
            {
                DisplayCharacterDetails(selectedCharacter);
            }

            UpdateCompletionButtonState(selectedCharacter);
            UpdateSendToBottomButtonState(selectedCharacter);
            UpdateFavoriteButtonState(selectedCharacter);

            UpdateStatusBadge();
        }

        private void UpdateCharacterTileSelection()
        {
            foreach (Control control in FlowLayoutPanelCharacterGallery.Controls)
            {
                if (control is GalleryTilePanel tile)
                    tile.IsSelected = ReferenceEquals(tile.Tag, selectedCharacter);
            }
        }

        #endregion

        #region Character details and collapsible sections

        private void DisplayCharacterDetails(Character character)
        {
            // Decode the next avatar before updating the details so it is ready
            // when the existing, stable avatar control receives it.
            string detailImagePath = string.IsNullOrWhiteSpace(character.DetailImagePath)
                ? character.ImagePath
                : character.DetailImagePath;
            Image nextAvatar = LoadCharacterAvatarImage(detailImagePath, character.ImageBackground);
            // Suspend native painting as well as layout. Otherwise child controls can paint
            // between ClearFlowContent and the creation of the next character's sections.
            IntPtr detailsHandle = !isSwitchingGame && FlowLayoutPanelDetails.IsHandleCreated
                && IsWindowVisible(FlowLayoutPanelDetails.Handle)
                ? FlowLayoutPanelDetails.Handle : IntPtr.Zero;
            if (detailsHandle != IntPtr.Zero)
                SendWindowMessage(detailsHandle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);

            FlowLayoutPanelDetails.SuspendLayout();
            try
            {
                ClearFlowContent(preserveCharacterHeader: true);
                // A new character starts at the top of the details panel, so the avatar
                // does not appear to slide as WinForms clamps the previous scroll offset.
                FlowLayoutPanelDetails.AutoScrollPosition = Point.Empty;
                if (PanelCharacterHeader == null)
                    CreateCharacterHeader(character, nextAvatar);
                else
                    UpdateCharacterHeader(character, nextAvatar);
                CreateCompletionActions(character);

                AddCollapsibleCaptureSection(character);

                List<CharacterRequirement> characterClearRequirements = (character.Requirements ?? new List<CharacterRequirement>())
                    .Where(requirement => requirement != null && (!requirement.IsAlternative || requirement.IsCheckable) &&
                        !string.Equals((requirement.Description ?? string.Empty).Trim(), "none", StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (characterClearRequirements.Count > 0)
                    AddCollapsibleRequirementsSection(characterClearRequirements);

                AddCollapsibleCgSection(character);
                AddCollapsibleStatisticsSection(character);

                if (!string.IsNullOrWhiteSpace(character.OtherEvents))
                {
                    if (!expandedSections.ContainsKey("otherEvents"))
                        expandedSections["otherEvents"] = false;
                    AddCollapsibleSection("otherEvents", GetCustomSectionLabel("otherEvents", T("OTHER EVENTS")),
                        new List<string> { character.OtherEvents });
                }

                if (!string.IsNullOrWhiteSpace(character.OtherNotes))
                {
                    var noteLines = character.OtherNotes
                        .Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(note => note.Trim())
                        .Where(note => !string.IsNullOrWhiteSpace(note) && note != "•")
                        .ToList();
                    // Keep a note list inside one label: separate labels add an extra vertical gap after every line.
                    string noteText = string.Join(Environment.NewLine, noteLines);
                    AddCollapsibleSection("notes", GetCustomSectionLabel("otherNotes", T("OTHER NOTES")), new List<string> { noteText }, emphasisIndex: 0);
                }
                AddCollapsibleBiographySection(character);
                if (darkTheme) ThemeControlTree(FlowLayoutPanelDetails);
            }
            finally
            {
                try
                {
                    FlowLayoutPanelDetails.ResumeLayout(true);
                    FlowLayoutPanelDetails.AutoScrollPosition = Point.Empty;
                }
                finally
                {
                    if (detailsHandle != IntPtr.Zero && FlowLayoutPanelDetails.IsHandleCreated
                        && FlowLayoutPanelDetails.Handle == detailsHandle)
                    {
                        // Repaint the new details and every child together once they are ready.
                        SendWindowMessage(detailsHandle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                        RedrawWindow(detailsHandle, IntPtr.Zero, IntPtr.Zero,
                            RDW_INVALIDATE | RDW_ERASE | RDW_FRAME | RDW_ALLCHILDREN | RDW_UPDATENOW);
                    }
                    else
                    {
                        FlowLayoutPanelDetails.Refresh();
                    }
                }
            }
        }

        private void CreateCharacterHeader(Character character, Image avatar)
        {
            int width = FlowContentWidth;
            PanelCharacterHeader = new RoundedCharacterHeaderPanel
            {
                Width = width,
                Height = 190,
                Margin = new Padding(2, 2, 6, 2)
            };

            PictureBoxAvatar = new RoundedAvatarPictureBox
            {
                Name = "PictureBoxAvatar",
                Location = new Point(6, 5),
                SizeMode = PictureBoxSizeMode.StretchImage,
                BorderStyle = BorderStyle.None,
                TabStop = false,
                Image = avatar
            };

            LabelCharacterName = new CharacterTitleLabel
            {
                Name = "LabelCharacterName",
                Text = character.Name,
                Location = new Point(126, 2),
                Size = new Size(Math.Max(100, width - 134), 36),
                Font = new Font(FlowLayoutPanelDetails.Font.FontFamily, 15, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };
            alternateNameButton = new JapaneseFlagButton
            {
                Name = "AlternateNameButton",
                UseJapaneseFlag = activeGameId != "custom",
                Visible = false
            };
            LabelCompletionStatus = new StatusBadgeLabel
            {
                Name = "LabelCompletionStatus",
                Location = new Point(126, 37),
                Size = new Size(Math.Max(100, width - 134), 22),
                Font = new Font(FlowLayoutPanelDetails.Font.FontFamily, 8.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(23, 0, 6, 0),
                AutoEllipsis = true
            };

            LabelCompletionStatus.PreferredStatusWidth = new[]
            {
                T("STATUS: NOT STARTED"), T("STATUS: IN PROGRESS"), T("STATUS: COMPLETED")
            }.Max(text => TextRenderer.MeasureText(text, LabelCompletionStatus.Font).Width)
                + LabelCompletionStatus.Padding.Horizontal + 4;

            PanelCharacterHeader.Controls.Add(PictureBoxAvatar);
            PanelCharacterHeader.Controls.Add(LabelCharacterName);
            LabelCharacterName.Controls.Add(alternateNameButton);
            PanelCharacterHeader.Controls.Add(LabelCompletionStatus);
            CreateProfileFieldsPager();
            FlowLayoutPanelDetails.Controls.Add(PanelCharacterHeader);
            UpdateCharacterHeader(character, avatar);
        }

        private void UpdateCharacterHeader(Character character, Image avatar)
        {
            CloseAlternateNamePopup();
            // Match the aspect ratio of the two DaiTeikoku wiki portraits in this trial.
            bool useNarrowPortrait = activeGameId == "daiteikoku" &&
                (character.Name == "Rasshara" || character.Name == "Mau Mau");
            PictureBoxAvatar.Size = new Size(useNarrowPortrait ? 102 : 110, 180);
            if (!ReferenceEquals(PictureBoxAvatar.Image, avatar))
            {
                Image previousAvatar = PictureBoxAvatar.Image;
                PictureBoxAvatar.Image = null;
                previousAvatar?.Dispose();
                PictureBoxAvatar.Image = avatar;
            }
            LabelCharacterName.Text = character.Name;
            var visibleFields = character.MetadataFields.Where(field => field.VisibleInProfile)
                .Select(field => new { Definition = field, Entry = character.Metadata.FirstOrDefault(entry => entry.Key == field.Key) })
                .Where(field => field.Entry != null).ToList();
            alternateNameBlocks = visibleFields.Where(field => IsAlternateNameField(field.Definition.DisplayName))
                .Select(field => new TooltipBlock { Title = field.Definition.DisplayName,
                    Description = string.Join(", ", field.Entry.Values.Select(value => value.Text)) })
                .Where(block => !string.IsNullOrWhiteSpace(block.Description)).ToList();
            bool hasAlternateNames = alternateNameBlocks.Count > 0;
            alternateNameButton.Visible = activeGameId == "daiteikoku" || hasAlternateNames;
            alternateNameButton.Enabled = hasAlternateNames;
            alternateNameButton.UseJapaneseFlag = activeGameId != "custom";
            alternateNameButton.SetCustomIcon(activeGameId == "custom" ? customAlternateNameIcon : null);

            PanelCharacterHeader.Width = FlowContentWidth;
            var fields = new List<ProfileField>();
            foreach (var field in visibleFields.Where(field => !IsAlternateNameField(field.Definition.DisplayName)))
            {
                string value = string.Join(", ", field.Entry.Values.Select(entry => entry.Text));
                if (FormatDetail(field.Definition.DisplayName, value) == null) continue;
                var details = field.Entry.Values.Any(entry => !string.IsNullOrWhiteSpace(entry.Description))
                    ? field.Entry.Values.Select(entry => new TooltipBlock
                    {
                        Title = entry.Text, Description = entry.Description, FormatDescription = true
                    }).ToList()
                    : null;
                fields.Add(new ProfileField(field.Definition.DisplayName, value, details));
            }
            string skillLabel = GetCustomCharacterFieldLabel("skill", T("Skill"));
            string skillName = showSkillsOnCharacterCard ? GetSkillDisplayName(character) : "";
            if (FormatDetail(skillLabel, skillName) != null)
                fields.Insert(Math.Min(2, fields.Count), new ProfileField(skillLabel, skillName, GetSkillTooltipBlocks(character)));

            if (!ReferenceEquals(profileFieldsCharacter, character)) firstVisibleProfileField = 0;
            profileFieldsCharacter = character;
            profileFields = fields;
            ResizeCharacterHeader(PanelCharacterHeader.Width);
            profileFieldsResizeTimer.Stop();
            ReflowProfileFields();
        }

        private void DisposeAvatarImage()
        {
            if (PictureBoxAvatar != null && PictureBoxAvatar.Image != null)
            {
                PictureBoxAvatar.Image.Dispose();
                PictureBoxAvatar.Image = null;
            }
        }

        private void ClearFlowContent(bool preserveCharacterHeader = false)
        {
            foreach (Control control in FlowLayoutPanelDetails.Controls.Cast<Control>().ToList())
            {
                if (preserveCharacterHeader && ReferenceEquals(control, PanelCharacterHeader))
                    continue;
                control.Dispose();
            }
            PanelCompletionActions = null;
            ButtonSetAsCompleted = null;
            ButtonCompletionScope = null;
            completionScopeMenu = null;
            ButtonSendToBottom = null;
            ButtonFavorite = null;
            if (!preserveCharacterHeader)
            {
                profileFieldsResizeTimer.Stop();
                profileFieldsReflowPending = false;
                profileFieldsCharacter = null;
                profileFields.Clear();
                profilePageStarts.Clear();
                firstVisibleProfileField = 0;
                PanelCharacterHeader = null;
                PictureBoxAvatar = null;
                LabelCharacterName = null;
                LabelCompletionStatus = null;
            }
        }

        private void CreateCompletionActions(Character character)
        {
            PanelCompletionActions = new FlowLayoutPanel
            {
                Name = "PanelCompletionActions",
                AutoSize = false,
                Height = 34,
                Width = FlowContentWidth,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(2, 1, 4, 1),
                Padding = Padding.Empty,
                TabIndex = 3
            };

            ButtonSetAsCompleted = CreateActionButton(T("Mark as completed"), singleLineCaption: true);
            ButtonSetAsCompleted.Name = "ButtonSetAsCompleted";
            ButtonSetAsCompleted.Margin = new Padding(0, 0, 2, 0);
            ButtonSetAsCompleted.Click += ButtonSetAsCompleted_Click;
            PanelCompletionActions.Controls.Add(ButtonSetAsCompleted);

            ButtonCompletionScope = CreateActionButton("", singleLineCaption: true);
            ButtonCompletionScope.Name = "ButtonCompletionScope";
            var scopeMenu = new ContextMenuStrip { AutoClose = false, Renderer = CreateAppMenuCheckRenderer() };
            completionScopeMenu = scopeMenu;
            foreach (CompletionScope scope in Enum.GetValues(typeof(CompletionScope)))
            {
                var item = new ToolStripMenuItem(GetCompletionScopeLabel(scope)) { Tag = scope };
                item.Click += (sender, args) =>
                {
                    scopeMenu.Close();
                    completionScope = scope;
                    UpdateCompletionButtonState(character);
                };
                scopeMenu.Items.Add(item);
            }
            if (darkTheme) ApplyMenuInk(scopeMenu.Items);
            scopeMenu.Opening += (sender, args) =>
            {
                foreach (ToolStripMenuItem item in scopeMenu.Items)
                    item.Checked = (CompletionScope)item.Tag == completionScope;
            };
            ButtonCompletionScope.Click += (sender, args) => ToggleCompletionScopeMenu();
            ButtonCompletionScope.Disposed += (sender, args) => scopeMenu.Dispose();
            PanelCompletionActions.Controls.Add(ButtonCompletionScope);
            UpdateCompletionButtonState(character);

            ButtonSendToBottom = CreateActionButton(T("Send to bottom"), singleLineCaption: true);
            ButtonSendToBottom.Name = "ButtonSendToBottom";
            uiToolTip?.SetToolTip(ButtonSendToBottom, T("Move this character to the bottom without changing its checklist progress. Click again to restore its normal position."));
            ButtonSendToBottom.Click += (sender, args) => ToggleSendToBottom(character);
            PanelCompletionActions.Controls.Add(ButtonSendToBottom);
            UpdateSendToBottomButtonState(character);

            ButtonFavorite = CreateActionButton("☆ " + T("Favorite"), singleLineCaption: true);
            ButtonFavorite.Name = "ButtonFavorite";
            ButtonFavorite.Margin = new Padding(2, 0, 0, 0);
            uiToolTip?.SetToolTip(ButtonFavorite, T("Keep this character at the top of the gallery, regardless of filters or completion."));
            ButtonFavorite.Click += (sender, args) => ToggleFavorite(character);
            PanelCompletionActions.Controls.Add(ButtonFavorite);
            UpdateFavoriteButtonState(character);
            FlowLayoutPanelDetails.Controls.Add(PanelCompletionActions);
            ResizeCompletionActions();
        }

        private void ToggleCompletionScopeMenu()
        {
            if (completionScopeMenu == null || ButtonCompletionScope?.Enabled != true) return;
            if (completionScopeMenu.Visible)
            {
                completionScopeMenu.Close();
                return;
            }

            CloseFilterPopups();
            ShowFilterPopup(completionScopeMenu, ButtonCompletionScope);
            StartFilterPopupMonitor();
        }

        private Button CreateActionButton(string label, bool singleLineCaption = false)
        {
            var button = new SingleClickButton
            {
                Text = label,
                SingleLineCaption = singleLineCaption,
                AutoSize = false,
                Height = 30,
                Margin = new Padding(2, 0, 2, 0),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(246, 248, 251),
                ForeColor = Color.FromArgb(55, 65, 81),
                UseVisualStyleBackColor = false,
                Font = FlowLayoutPanelDetails.Font,
                TextAlign = ContentAlignment.MiddleCenter
            };
            button.FlatAppearance.BorderColor = Color.FromArgb(205, 213, 223);
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 238, 246);
            return button;
        }

        private void ResizeCompletionActions()
        {
            if (PanelCompletionActions == null) return;
            int width = Math.Max(100, FlowContentWidth);
            PanelCompletionActions.Width = width;
            int scopeWidth = Math.Max(44, TextRenderer.MeasureText(T("All") + " ▾", ButtonCompletionScope.Font).Width + 8);
            int margins = ButtonSetAsCompleted.Margin.Horizontal + ButtonCompletionScope.Margin.Horizontal
                + ButtonSendToBottom.Margin.Horizontal + ButtonFavorite.Margin.Horizontal;
            int available = Math.Max(108, width - scopeWidth - margins);
            int buttonWidth = available / 3;
            int remainder = available % 3;
            ButtonSetAsCompleted.Width = buttonWidth + (remainder > 0 ? 1 : 0);
            ButtonCompletionScope.Width = scopeWidth;
            ButtonSendToBottom.Width = buttonWidth + (remainder > 1 ? 1 : 0);
            ButtonFavorite.Width = buttonWidth;
        }

        private string GetCompletionScopeLabel(CompletionScope scope)
        {
            switch (scope)
            {
                case CompletionScope.Recruitment: return T("Recruitment");
                case CompletionScope.CharacterClear: return T("Character Clear");
                case CompletionScope.CG: return activeGameId == "daiteikoku" ? T("EVENTS") : "CG";
                default: return T("All");
            }
        }

        private void UpdateCompletionButtonState(Character character)
        {
            if (ButtonSetAsCompleted == null || character == null) return;

            bool isLocked = character.StartsCompleted;
            bool all = completionScope == CompletionScope.All;
            var requirements = all ? null : GetCompletionScopeRequirements(character, completionScope);
            bool hasSteps = all || requirements.Count > 0;
            bool isCompleted = isLocked || (all ? character.IsCompleted : CharacterRequirement.SectionComplete(requirements));

            string shortScope = all ? T("All") : completionScope == CompletionScope.Recruitment ? "R" :
                completionScope == CompletionScope.CharacterClear ? "CL" : "CG";
            ButtonCompletionScope.Enabled = !isLocked;
            ButtonCompletionScope.Text = shortScope + " ▾";
            string scopeLabel = GetCompletionScopeLabel(completionScope);
            ButtonCompletionScope.AccessibleName = T("Completion scope") + ": " + scopeLabel;
            uiToolTip?.SetToolTip(ButtonCompletionScope, ButtonCompletionScope.AccessibleName);

            ButtonSetAsCompleted.Enabled = !isLocked && hasSteps;
            ButtonSetAsCompleted.Text = isCompleted ? "✓ " + T("Completed") : T("Mark as completed");
            uiToolTip?.SetToolTip(ButtonSetAsCompleted, isLocked
                ? T("This character starts completed and cannot be changed.")
                : hasSteps ? ButtonSetAsCompleted.Text + " — " + scopeLabel + Environment.NewLine +
                    T("Click again to clear the selected checklist items.")
                    : T("No checklist items in this section."));
            ButtonSetAsCompleted.ForeColor = isLocked
                ? Color.FromArgb(143, 151, 159)
                : Color.FromArgb(55, 65, 81);
            ButtonSetAsCompleted.BackColor = isLocked
                ? Color.FromArgb(232, 236, 240)
                : isCompleted ? Color.FromArgb(231, 236, 241) : Color.FromArgb(246, 248, 251);
            ButtonSetAsCompleted.FlatAppearance.BorderColor = isLocked
                ? Color.FromArgb(194, 202, 210)
                : isCompleted ? Color.FromArgb(179, 190, 202) : Color.FromArgb(205, 213, 223);
            ButtonSetAsCompleted.FlatAppearance.MouseOverBackColor = isLocked
                ? Color.FromArgb(232, 236, 240)
                : Color.FromArgb(232, 238, 246);
            if (darkTheme) ThemeControlTree(ButtonSetAsCompleted);
        }

        private void UpdateSendToBottomButtonState(Character character)
        {
            if (ButtonSendToBottom == null || character == null) return;
            bool isSentToBottom = IsSentToBottom(character.Name);
            bool blocked = IsFavorite(character.Name);
            ButtonSendToBottom.Enabled = !blocked;
            ButtonSendToBottom.Text = blocked ? T("Remove favorite first") : isSentToBottom ? T("Restore position") : T("Send to bottom");
            ButtonSendToBottom.BackColor = isSentToBottom
                ? Color.FromArgb(231, 236, 241)
                : Color.FromArgb(246, 248, 251);
            ButtonSendToBottom.FlatAppearance.BorderColor = isSentToBottom
                ? Color.FromArgb(179, 190, 202)
                : Color.FromArgb(205, 213, 223);
            if (darkTheme) ThemeControlTree(ButtonSendToBottom);
        }

        private void UpdateFavoriteButtonState(Character character)
        {
            if (ButtonFavorite == null || character == null) return;
            bool favorite = IsFavorite(character.Name);
            bool blocked = IsSentToBottom(character.Name) && !favorite;
            ButtonFavorite.Enabled = !blocked;
            ButtonFavorite.Text = blocked ? T("Restore position first") : (favorite ? "★ " : "☆ ") + T("Favorite");
            if (darkTheme)
            {
                ButtonFavorite.BackColor = favorite ? Color.FromArgb(63, 54, 35) : Color.FromArgb(25, 30, 37);
                ButtonFavorite.ForeColor = favorite ? Color.FromArgb(245, 220, 159) : Color.FromArgb(229, 235, 243);
                ButtonFavorite.FlatAppearance.BorderColor = favorite ? Color.FromArgb(174, 143, 75) : DarkControlBorder;
                ButtonFavorite.FlatAppearance.MouseOverBackColor = favorite ? Color.FromArgb(78, 66, 42) : Color.FromArgb(54, 68, 87);
            }
            else
            {
                ButtonFavorite.BackColor = favorite ? Color.FromArgb(255, 247, 224) : Color.FromArgb(246, 248, 251);
                ButtonFavorite.ForeColor = Color.FromArgb(55, 65, 81);
                ButtonFavorite.FlatAppearance.BorderColor = favorite ? Color.FromArgb(224, 192, 112) : Color.FromArgb(205, 213, 223);
                ButtonFavorite.FlatAppearance.MouseOverBackColor = favorite ? Color.FromArgb(255, 239, 196) : Color.FromArgb(232, 238, 246);
            }
            ButtonFavorite.AccessibleName = favorite ? T("Remove from favorites") : T("Add to favorites");
        }

        private void ButtonSetAsCompleted_Click(object sender, EventArgs e)
        {
            if (selectedCharacter == null || selectedCharacter.StartsCompleted) return;
            var requirements = GetCompletionScopeRequirements(selectedCharacter, completionScope);
            bool all = completionScope == CompletionScope.All;
            if (!all && requirements.Count == 0) return;
            bool isCompleted = all ? selectedCharacter.IsCompleted : CharacterRequirement.SectionComplete(requirements);
            SetCharacterCompletedState(requirements, !isCompleted);
        }

        private bool IsFavorite(string characterName)
        {
            return !string.IsNullOrWhiteSpace(characterName) && favoriteCharacterNames.Contains(characterName.Trim());
        }

        private void ToggleFavorite(Character character)
        {
            if (character == null) return;
            bool isFavorite = IsFavorite(character.Name);
            if (!isFavorite && IsSentToBottom(character.Name)) return;
            if (isFavorite)
                favoriteCharacterNames.Remove(character.Name.Trim());
            else
                favoriteCharacterNames.Add(character.Name.Trim());

            UpdateFavoriteButtonState(character);
            UpdateSendToBottomButtonState(character);
            SaveProgress();
            RefreshCharacterGallery();
        }

        private void ToggleSendToBottom(Character character)
        {
            if (character == null || IsFavorite(character.Name)) return;
            string name = (character.Name ?? string.Empty).Trim();
            if (name.Length == 0) return;

            if (!sendToBottomCharacterNames.Add(name))
                sendToBottomCharacterNames.Remove(name);

            UpdateSendToBottomButtonState(character);
            UpdateFavoriteButtonState(character);
            SaveProgress();
            UpdateCharacterGalleryAfterProgressChange(refreshTileImages: false);
        }

        private static bool HasCharacterClear(Character character)
        {
            return GetCharacterClearRequirements(character).Count > 0;
        }

        private void ApplyNoCharacterClearDefaults()
        {
            // Completion in this build covers every applicable checklist. Preserve the
            // explicitly saved state for characters that have no checklist at all.
            foreach (Character character in allCharacters)
            {
                if (character.StartsCompleted)
                {
                    character.IsCompleted = true;
                    continue;
                }
                List<CharacterRequirement> requirements = GetAllCheckableRequirements(character);
                if (requirements.Count > 0 || character.StartsRecruited)
                    character.IsCompleted = ApplicableSectionsComplete(character);
            }
        }

        private int FlowContentWidth
        {
            // Reserve the vertical-scrollbar gutter even while the bar is hidden.
            // AutoScroll can otherwise change ClientSize when switching between short
            // and long character pages, causing every statistics table to reflow.
            // Keep content width stable when AutoScroll shows or hides its vertical bar.
            get { return Math.Max(100, FlowLayoutPanelDetails.Width - SystemInformation.VerticalScrollBarWidth - 12); }
        }

        private bool detailsRangePending;

        private void FlowLayoutPanelDetails_SizeChanged(object sender, EventArgs e)
        {
            if (isResizingFlowContent) return;

            int width = FlowContentWidth;
            if (width == lastDetailsContentWidth) return;

            isResizingFlowContent = true;
            IntPtr detailsHandle = FlowLayoutPanelDetails.IsHandleCreated
                && IsWindowVisible(FlowLayoutPanelDetails.Handle)
                ? FlowLayoutPanelDetails.Handle : IntPtr.Zero;
            if (detailsHandle != IntPtr.Zero)
                SendWindowMessage(detailsHandle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);

            FlowLayoutPanelDetails.SuspendLayout();
            try
            {
                foreach (Control item in FlowLayoutPanelDetails.Controls)
                {
                    if (ReferenceEquals(item, PanelCompletionActions))
                    {
                        ResizeCompletionActions();
                        continue;
                    }
                    item.Width = width;
                    var itemPanel = item as Panel;
                    if (itemPanel == null) continue;

                    if (itemPanel.Controls.OfType<PictureBox>().Any())
                        ResizeCharacterHeader(width);
                    else
                        ResizeCollapsibleSection(itemPanel, width);
                }

                lastDetailsContentWidth = width;
            }
            finally
            {
                try
                {
                    FlowLayoutPanelDetails.ResumeLayout(true);
                }
                finally
                {
                    if (detailsHandle != IntPtr.Zero && FlowLayoutPanelDetails.IsHandleCreated
                        && FlowLayoutPanelDetails.Handle == detailsHandle)
                    {
                        SendWindowMessage(detailsHandle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                        RedrawWindow(detailsHandle, IntPtr.Zero, IntPtr.Zero,
                            RDW_INVALIDATE | RDW_ERASE | RDW_FRAME | RDW_ALLCHILDREN);
                    }
                    isResizingFlowContent = false;
                }
            }

            // WinForms can retain the previous width until the parent finishes docking.
            // Coalesce resize notifications without adding work to the scroll path.
            if (!detailsRangePending && FlowLayoutPanelDetails.IsHandleCreated)
            {
                detailsRangePending = true;
                FlowLayoutPanelDetails.BeginInvoke((Action)(() =>
                {
                    detailsRangePending = false;
                    if (!FlowLayoutPanelDetails.IsDisposed && FlowLayoutPanelDetails.HorizontalScroll.Visible)
                        FlowLayoutPanelDetails.PerformLayout();
                }));
            }
        }

        private void ResizeCharacterHeader(int width)
        {
            if (LabelCharacterName == null || LabelCompletionStatus == null) return;
            int rightWidth = LayoutCharacterHeaderTitle(LabelCharacterName, width);
            ResizeStatusBadge(LabelCompletionStatus, rightWidth);
            LabelCompletionStatus.Location = new Point(LabelCharacterName.Left, LabelCharacterName.Bottom + 2);
            alternateNameButton.BringToFront();
            LayoutProfileFieldsArea();
            profileFieldsResizeTimer.Stop();
            if (profileFields.Count > 0) profileFieldsResizeTimer.Start();
        }

        private int LayoutCharacterHeaderTitle(Label title, int headerWidth)
        {
            const int inset = 8;
            int textWidth = Math.Max(1, headerWidth - title.Left - inset);
            var characterTitle = (CharacterTitleLabel)title;
            characterTitle.FitTitle(textWidth);
            if (alternateNameButton?.Parent == title)
            {
                var buttonLocation = new Point(Math.Max(0, textWidth - alternateNameButton.Width), inset - title.Top);
                if (alternateNameButton.Location != buttonLocation)
                {
                    CloseAlternateNamePopup();
                    alternateNameButton.Location = buttonLocation;
                }
                alternateNameButton.OverlapsTitle = alternateNameButton.Visible &&
                    characterTitle.HasTextIn(alternateNameButton.Bounds);
                alternateNameButton.Invalidate();
            }

            uiToolTip?.SetToolTip(title, characterTitle.IsClipped ? title.Text : "");
            return textWidth;
        }

        private sealed class CharacterTitleLabel : Label
        {
            private const TextFormatFlags WrapFlags = TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;
            private int textHeight;
            public bool IsClipped { get; private set; }

            public void FitTitle(int width)
            {
                textHeight = TextRenderer.MeasureText(Text, Font,
                    new Size(Math.Max(1, width), 10000), WrapFlags).Height;
                int height = Math.Max(32, textHeight + 4);
                IsClipped = height > 72;
                Size = new Size(width, Math.Min(72, height));
                Invalidate();
            }

            public bool HasTextIn(Rectangle area)
            {
                // Check the part of the rendered title under the flag. A wrapped
                // line elsewhere in the title should leave the flag opaque.
                using (var sample = new Bitmap(area.Width, area.Height))
                using (var graphics = Graphics.FromImage(sample))
                {
                    graphics.Clear(Color.White);
                    graphics.TranslateTransform(-area.X, -area.Y);
                    DrawTitle(graphics);
                    for (int y = 0; y < sample.Height; y++)
                        for (int x = 0; x < sample.Width; x++)
                            if (sample.GetPixel(x, y).R < 240) return true;
                }
                return false;
            }

            protected override void OnPaint(PaintEventArgs e) => DrawTitle(e.Graphics);

            private void DrawTitle(Graphics graphics)
            {
                int top = Math.Max(0, (Height - textHeight) / 2);
                var bounds = new Rectangle(0, top, Width, Height - top);
                var ellipsis = IsClipped ? TextFormatFlags.EndEllipsis : TextFormatFlags.Default;
                // The transparent flag replays this paint with a translated origin.
                TextRenderer.DrawText(graphics, Text, Font, bounds, ForeColor,
                    WrapFlags | ellipsis | TextFormatFlags.PreserveGraphicsTranslateTransform |
                    TextFormatFlags.PreserveGraphicsClipping);
            }
        }

        private void ResizeCollapsibleSection(Panel section, int width)
        {
            Button header = section.Controls.OfType<Button>().FirstOrDefault();
            Panel body = section.Controls.OfType<Panel>().FirstOrDefault();
            if (header == null || body == null) return;

            // Visible is false while the section is being moved into a hidden anchor window.
            bool expanded = !(header.Tag is string key) ||
                !expandedSections.TryGetValue(key, out bool savedExpanded) || savedExpanded;
            header.Width = width;
            body.Width = width;
            body.Location = new Point(0, header.Bottom);

            var statisticsContentHost = body.Controls.OfType<StatisticsContentHost>().FirstOrDefault();
            if (statisticsContentHost != null)
            {
                ResizeStatisticsContentHost(statisticsContentHost, Math.Max(80, width - 16));
                statisticsContentHost.Location = new Point(8, 4);
                body.Height = statisticsContentHost.Bottom + 6;
                section.Height = header.Height + (expanded ? body.Height : 0);
                return;
            }

            int top = 4;
            foreach (Control row in body.Controls)
            {
                int rowWidth = width - row.Left - 4;
                int textSpacing = row.Margin == Padding.Empty ? 2 : 4;
                row.Top = top;
                if (row is Label label)
                {
                    ResizeWrappedLabel(label, rowWidth);
                    top += label.Height + textSpacing;
                }
                else if (row is EmphasizedText emphasized)
                {
                    emphasized.FitWidth(rowWidth);
                    top += emphasized.Height + textSpacing;
                }
                else if (row is ModernCheckBox checkBox)
                {
                    checkBox.FitRequirement(rowWidth, checkBox.Font);
                    top += checkBox.Height + 2;
                }
            }

            body.Height = top;
            section.Height = header.Height + (expanded ? body.Height : 0);
        }

        private sealed class StatisticsContentHost : Panel
        {
            public List<CharacterStatisticsBlock> Blocks { get; set; }
            public int ColumnCapacity { get; set; }
        }

        private void ResizeStatisticsContentHost(StatisticsContentHost host, int width)
        {
            host.Width = width;
            // Rebuild only when the number of columns that can fit changes.
            int capacity = Math.Max(2, width / 48);
            if (host.ColumnCapacity != capacity)
            {
                host.ColumnCapacity = capacity;
                host.SuspendLayout();
                try
                {
                    foreach (Control oldBlock in host.Controls.Cast<Control>().ToArray())
                        oldBlock.Dispose();

                    int top = 0;
                    foreach (var source in host.Blocks)
                    foreach (var block in LayoutStatisticsBlock(source, capacity))
                    {
                        Panel rendered = CreateStatisticsContentBlock(block, width);
                        if (rendered == null) continue;
                        EnableDoubleBuffering(rendered);
                        rendered.Location = new Point(0, top);
                        host.Controls.Add(rendered);
                        if (darkTheme && host.Parent != null)
                            ThemeControlTree(rendered);
                        top += rendered.Height + 8;
                    }
                    host.Height = Math.Max(0, top - 8);
                }
                finally
                {
                    host.ResumeLayout();
                }
                return;
            }
            int blockTop = 0;
            foreach (Panel block in host.Controls.OfType<Panel>().OrderBy(panel => panel.Top).ToList())
            {
                block.Width = width;
                TableLayoutPanel table = block.Controls.OfType<TableLayoutPanel>().FirstOrDefault();
                var textRows = block.Controls.Cast<Control>().Where(row => row is Label || row is EmphasizedText)
                    .OrderBy(row => row.Top).ToList();
                int contentTop = 0;
                if (table != null)
                {
                    if (textRows.FirstOrDefault() is Label title)
                    {
                        title.Location = new Point(0, contentTop);
                        ResizeWrappedLabel(title, width);
                        contentTop += title.Height + 3;
                    }
                    table.Location = new Point(0, contentTop);
                    ResizeStatisticsTable(table, width);
                    Panel bottomBorder = block.Controls.OfType<Panel>()
                        .FirstOrDefault(panel => string.Equals(panel.Tag as string, "StatisticsTableBottomBorder", StringComparison.Ordinal));
                    if (bottomBorder != null)
                    {
                        bottomBorder.Location = new Point(0, table.Bottom);
                        bottomBorder.Width = width;
                    }
                    contentTop += table.Height + (bottomBorder != null ? bottomBorder.Height : 0);
                }
                else
                {
                    foreach (Control row in textRows)
                    {
                        row.Location = new Point(0, contentTop);
                        if (row is EmphasizedText emphasized) emphasized.FitWidth(width);
                        else ResizeWrappedLabel((Label)row, width);
                        contentTop += row.Height + (textRows.Count > 1 ? 3 : 0);
                    }
                }

                block.Location = new Point(0, blockTop);
                block.Height = Math.Max(20, contentTop);
                blockTop += block.Height + 8;
            }
            host.Height = Math.Max(0, blockTop - 8);
        }

        private static void ResizeWrappedLabel(Label label, int width)
        {
            label.Width = width;
            label.Height = Math.Max(20, TextRenderer.MeasureText(label.Text, label.Font, new Size(Math.Max(50, width - 8), 10000), TextFormatFlags.WordBreak).Height + 4);
        }

        private static string FormatDetail(string label, string value)
        {
            return string.IsNullOrWhiteSpace(label) || string.IsNullOrWhiteSpace(value)
                ? null
                : label.Trim() + ": " + value.Trim();
        }

        private void AddCollapsibleBiographySection(Character character)
        {
            var fields = character.MetadataFields.Where(field => field.VisibleInBiography)
                .OrderBy(field => field.BiographyOrder)
                .Select(field =>
                {
                    var entry = character.Metadata.FirstOrDefault(item => item.Key == field.Key);
                    if (entry == null) return null;
                    string value = string.Join(", ", entry.Values.Select(item => item.Text)
                        .Where(text => !string.IsNullOrWhiteSpace(text)));
                    return FormatDetail(field.DisplayName, value);
                })
                .Where(text => text != null);
            string summary = string.Join(Environment.NewLine, fields);
            if (summary.Length == 0 && string.IsNullOrWhiteSpace(character.Biography)) return;

            const string key = "biography";
            if (!expandedSections.ContainsKey(key)) expandedSections[key] = false;
            AddCollapsibleSection(key, GetCustomSectionLabel(key, T("BIOGRAPHY")),
                new List<string> { summary, character.Biography }, emphasisIndex: 1);
        }

        private static bool IsAlternateNameField(string label)
        {
            return string.Equals(label?.Trim(), "Japanese name", StringComparison.OrdinalIgnoreCase)
                || string.Equals(label?.Trim(), "Romanization", StringComparison.OrdinalIgnoreCase);
        }

        private void ShowAlternateNamePopup()
        {
            if (alternateNameBlocks.Count == 0 || alternateNameButton == null) return;
            ShowRichMetadataPopup(alternateNameButton, alternateNameBlocks);
        }

        private void CloseAlternateNamePopup()
        {
            if (richMetadataPopup?.AnchorControl == alternateNameButton)
                HideRichMetadataPopup();
        }

        private void AddCollapsibleSection(string key, string title, List<string> content, int emphasisIndex = -1)
        {
            var section = CreateCollapsibleSectionPanel(key, title, content, FlowContentWidth, new Padding(2, 6, 2, 2), emphasisIndex);
            FlowLayoutPanelDetails.Controls.Add(section);
        }

        private sealed class DetailsSectionHeader : Button { }
        private sealed class DetailsSectionSurface : Panel { }

        private Button CreateDetailsSectionHeader(string key, string title, bool expanded, int width)
        {
            var header = new DetailsSectionHeader
            {
                Text = (expanded ? "▼ " : "▶ ") + title,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 0, 0),
                Font = new Font(FlowLayoutPanelDetails.Font.FontFamily, 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(43, 56, 67),
                BackColor = Color.FromArgb(245, 248, 251),
                FlatStyle = FlatStyle.Flat,
                Location = Point.Empty,
                Size = new Size(width, 30),
                AccessibleName = title,
                Tag = key,
                TabStop = false,
                UseVisualStyleBackColor = false
            };
            header.FlatAppearance.BorderSize = 1;
            header.FlatAppearance.BorderColor = Color.FromArgb(213, 222, 226);
            header.FlatAppearance.MouseOverBackColor = Color.FromArgb(245, 248, 251);
            header.FlatAppearance.MouseDownBackColor = Color.FromArgb(235, 243, 251);
            if (darkTheme) ThemeControlTree(header);
            return header;
        }

        private static void EnableDoubleBuffering(Control control)
        {
            if (control == null) return;
            PropertyInfo property = typeof(Control).GetProperty("DoubleBuffered",
                BindingFlags.Instance | BindingFlags.NonPublic);
            property?.SetValue(control, true, null);
        }

        private void AddCollapsibleCaptureSection(Character character)
        {
            const string key = "captureRequirements";
            string title = GetCustomSectionLabel("howToObtain", T("HOW TO OBTAIN"));
            int width = FlowContentWidth;
            bool expanded = !expandedSections.ContainsKey(key) || expandedSections[key];
            var section = new DetailsSectionSurface { Width = width, Margin = new Padding(2, 6, 2, 2) };
            EnableDoubleBuffering(section);
            var header = CreateDetailsSectionHeader(key, title, expanded, width);

            var body = new DetailsSectionSurface
            {
                Location = new Point(0, header.Bottom),
                Width = width,
                Visible = expanded
            };
            EnableDoubleBuffering(body);

            int y = 4;
            AddChecklistText(character.HowToObtain, width, body, ref y);

            List<CharacterRequirement> captureRequirements = character.CaptureRequirements ?? new List<CharacterRequirement>();
            foreach (var requirement in captureRequirements)
            {
                if (requirement == null) continue;

                if (character.StartsRecruited || !requirement.IsCheckable)
                {
                    AddChecklistText(requirement.Description, width, body, ref y);
                }
                else
                {
                    var checkBox = CreateRequirementCheckBox(requirement, width - 12, CaptureRequirementCheckBox_CheckedChanged);
                    checkBox.Location = new Point(8, y);
                    body.Controls.Add(checkBox);
                    y += checkBox.Height + 2;
                }
                AddChecklistSubNotes(requirement, width, body, ref y);
            }

            body.Height = y;
            section.Height = header.Height + (expanded ? body.Height : 0);
            section.Controls.Add(body);
            section.Controls.Add(header);
            header.Click += (sender, e) =>
            {
                expanded = !expanded;
                expandedSections[key] = expanded;
                SaveSectionStates();
                FlowLayoutPanelDetails.SuspendLayout();
                section.SuspendLayout();
                try
                {
                    body.Visible = expanded;
                    section.Height = header.Height + (expanded ? body.Height : 0);
                    header.Text = (expanded ? "▼ " : "▶ ") + title;
                }
                finally
                {
                    section.ResumeLayout(true);
                    FlowLayoutPanelDetails.ResumeLayout(true);
                }
                FlowLayoutPanelDetails.Focus();
            };

            FlowLayoutPanelDetails.Controls.Add(section);
        }

        private void AddChecklistText(string text, int sectionWidth, Panel body, ref int top, bool isSubNote = false)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            int left = isSubNote ? 38 : 8;
            Control row = AddSectionText(body, isSubNote ? "• " + text : text, sectionWidth - left - 4, new Point(left, top), allowEmphasis: true);
            if (isSubNote) row.Margin = Padding.Empty;
            top += row.Height + (isSubNote ? 2 : 4);
        }

        private void AddChecklistSubNotes(CharacterRequirement requirement, int width, Panel body, ref int top)
        {
            if (requirement.SubNotes == null) return;
            foreach (string note in requirement.SubNotes)
                AddChecklistText(note, width, body, ref top, isSubNote: true);
        }

        private EmphasizedText CreateEmphasizedText(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string normalized = InlineEmphasis.NormalizeLineEndings(text);
            var matches = InlineEmphasis.Pattern.Matches(normalized);
            return matches.Count == 0 ? null : new EmphasizedText(normalized, matches, FlowLayoutPanelDetails);
        }

        private Control AddSectionText(Panel body, string text, int width, Point location, bool allowEmphasis)
        {
            var emphasized = allowEmphasis ? CreateEmphasizedText(text) : null;
            Control row = (Control)emphasized ?? CreateFlowLabel(text, width);
            row.Location = location;
            body.Controls.Add(row);
            emphasized?.FitWidth(width);
            return row;
        }

        private Panel CreateCollapsibleSectionPanel(string key, string title, List<string> content, int width, Padding margin, int emphasisIndex)
        {
            if (content.All(string.IsNullOrWhiteSpace)) return new Panel { Width = width, Height = 0, Margin = margin };

            bool expanded = !expandedSections.ContainsKey(key) || expandedSections[key];
            var section = new DetailsSectionSurface
            {
                Width = width,
                Margin = margin
            };
            EnableDoubleBuffering(section);
            var header = CreateDetailsSectionHeader(key, title, expanded, width);

            var body = new DetailsSectionSurface
            {
                Location = new Point(0, header.Bottom),
                Width = width,
                Visible = expanded
            };
            EnableDoubleBuffering(body);

            int y = 4;
            for (int i = 0; i < content.Count; i++)
            {
                string text = content[i];
                if (string.IsNullOrWhiteSpace(text)) continue;
                Control row = AddSectionText(body, text, width - 12, new Point(8, y), allowEmphasis: i == emphasisIndex);
                y += row.Height + 4;
            }
            body.Height = y;
            section.Height = header.Height + (expanded ? body.Height : 0);
            section.Controls.Add(body);
            section.Controls.Add(header);

            header.Click += (sender, e) =>
            {
                expanded = !expanded;
                expandedSections[key] = expanded;
                SaveSectionStates();
                FlowLayoutPanelDetails.SuspendLayout();
                section.SuspendLayout();
                try
                {
                    body.Visible = expanded;
                    section.Height = header.Height + (expanded ? body.Height : 0);
                    header.Text = (expanded ? "▼ " : "▶ ") + title;
                }
                finally
                {
                    section.ResumeLayout(true);
                    FlowLayoutPanelDetails.ResumeLayout(true);
                }
                FlowLayoutPanelDetails.Focus();
            };

            return section;
        }

        private void AddCollapsibleRequirementsSection(List<CharacterRequirement> requirements)
        {
            const string key = "characterClear";
            string title = GetCustomSectionLabel("characterClear", T("CHARACTER CLEAR"));
            bool expanded = !expandedSections.ContainsKey(key) || expandedSections[key];
            int width = FlowContentWidth;

            var section = new DetailsSectionSurface
            {
                Width = width,
                Margin = new Padding(2, 6, 2, 2)
            };
            EnableDoubleBuffering(section);
            var header = CreateDetailsSectionHeader(key, title, expanded, width);

            var body = new DetailsSectionSurface
            {
                Location = new Point(0, header.Bottom),
                Width = width,
                Visible = expanded
            };
            EnableDoubleBuffering(body);

            int y = 4;
            foreach (var requirement in requirements)
            {
                if (!requirement.IsCheckable)
                {
                    AddChecklistText(requirement.Description, width, body, ref y);
                }
                else
                {
                    var checkBox = CreateRequirementCheckBox(requirement, width - 12, RequirementCheckBox_CheckedChanged);
                    checkBox.Location = new Point(8, y);
                    body.Controls.Add(checkBox);
                    y += checkBox.Height + 2;
                }
                AddChecklistSubNotes(requirement, width, body, ref y);
            }
            body.Height = y;
            section.Height = header.Height + (expanded ? body.Height : 0);
            section.Controls.Add(body);
            section.Controls.Add(header);

            header.Click += (sender, e) =>
            {
                expanded = !expanded;
                expandedSections[key] = expanded;
                SaveSectionStates();
                FlowLayoutPanelDetails.SuspendLayout();
                section.SuspendLayout();
                try
                {
                    body.Visible = expanded;
                    section.Height = header.Height + (expanded ? body.Height : 0);
                    header.Text = (expanded ? "▼ " : "▶ ") + title;
                }
                finally
                {
                    section.ResumeLayout(true);
                    FlowLayoutPanelDetails.ResumeLayout(true);
                }
                FlowLayoutPanelDetails.Focus();
            };

            FlowLayoutPanelDetails.Controls.Add(section);
        }

        private void AddCollapsibleCgSection(Character character)
        {
            List<CharacterRequirement> requirements = character.CGRequirements ?? new List<CharacterRequirement>();
            if (requirements.Count == 0) return;

            const string key = "cg";
            string defaultTitle = activeGameId == "daiteikoku" ? T("EVENTS") : "CG";
            string title = GetCustomSectionLabel("cgList", defaultTitle);
            bool expanded = !expandedSections.ContainsKey(key) || expandedSections[key];
            int width = FlowContentWidth;
            var section = new DetailsSectionSurface { Width = width, Margin = new Padding(2, 6, 2, 2) };
            EnableDoubleBuffering(section);
            var header = CreateDetailsSectionHeader(key, title, expanded, width);
            var body = new DetailsSectionSurface { Location = new Point(0, header.Bottom), Width = width, Visible = expanded };
            EnableDoubleBuffering(body);

            int y = 4;
            foreach (CharacterRequirement requirement in requirements)
            {
                if (requirement == null) continue;
                if (!requirement.IsCheckable)
                    AddChecklistText(requirement.Description, width, body, ref y);
                else
                {
                    CheckBox checkBox = CreateRequirementCheckBox(requirement, width - 12, null);
                    checkBox.CheckedChanged += CGRequirementCheckBox_CheckedChanged;
                    checkBox.Tag = new Tuple<Character, CharacterRequirement>(character, requirement);
                    checkBox.Location = new Point(8, y);
                    body.Controls.Add(checkBox);
                    y += checkBox.Height + 2;
                }
                AddChecklistSubNotes(requirement, width, body, ref y);
            }

            body.Height = y;
            section.Height = header.Height + (expanded ? body.Height : 0);
            section.Controls.Add(body);
            section.Controls.Add(header);
            header.Click += (sender, e) =>
            {
                expanded = !expanded;
                expandedSections[key] = expanded;
                SaveSectionStates();
                FlowLayoutPanelDetails.SuspendLayout();
                section.SuspendLayout();
                try
                {
                    body.Visible = expanded;
                    section.Height = header.Height + (expanded ? body.Height : 0);
                    header.Text = (expanded ? "▼ " : "▶ ") + title;
                }
                finally
                {
                    section.ResumeLayout(true);
                    FlowLayoutPanelDetails.ResumeLayout(true);
                }
                FlowLayoutPanelDetails.Focus();
            };

            FlowLayoutPanelDetails.Controls.Add(section);
        }

        private void AddCollapsibleStatisticsSection(Character character)
        {
            List<CharacterStatisticsBlock> content = character.StatisticsContent ?? new List<CharacterStatisticsBlock>();
            if (content.Any(block => block != null && !string.IsNullOrWhiteSpace(block.Type)))
                AddCollapsibleStatisticsContentSection(content);
        }

        private void AddCollapsibleStatisticsContentSection(List<CharacterStatisticsBlock> content)
        {
            const string key = "statistics";
            string title = GetCustomSectionLabel("statistics", T("STATISTICS"));
            bool expanded = !expandedSections.ContainsKey(key) || expandedSections[key];
            int width = FlowContentWidth;
            var section = new DetailsSectionSurface { Width = width, Margin = new Padding(2, 6, 2, 2) };
            EnableDoubleBuffering(section);
            var header = CreateDetailsSectionHeader(key, title, expanded, width);
            var body = new DetailsSectionSurface { Location = new Point(0, header.Bottom), Width = width, Visible = expanded,
                BackColor = Color.White };
            EnableDoubleBuffering(body);
            var host = new StatisticsContentHost
            {
                Location = new Point(8, 4),
                Blocks = content.Where(item => item != null).ToList()
            };
            EnableDoubleBuffering(host);
            ResizeStatisticsContentHost(host, Math.Max(80, width - 16));
            body.Controls.Add(host);
            body.Height = host.Bottom + 6;
            section.Height = header.Height + (expanded ? body.Height : 0);
            section.Controls.Add(body);
            section.Controls.Add(header);
            header.Click += (sender, e) =>
            {
                expanded = !expanded;
                expandedSections[key] = expanded;
                SaveSectionStates();
                IntPtr detailsHandle = FlowLayoutPanelDetails.IsHandleCreated
                    && IsWindowVisible(FlowLayoutPanelDetails.Handle)
                    ? FlowLayoutPanelDetails.Handle : IntPtr.Zero;
                if (detailsHandle != IntPtr.Zero)
                    SendWindowMessage(detailsHandle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);

                FlowLayoutPanelDetails.SuspendLayout();
                section.SuspendLayout();
                body.SuspendLayout();
                try
                {
                    if (expanded)
                    {
                        // Move following sections first; reveal the table only after the
                        // FlowLayoutPanel has the section's final height to lay out against.
                        section.Height = header.Height + body.Height;
                        body.Visible = true;
                    }
                    else
                    {
                        body.Visible = false;
                        section.Height = header.Height;
                    }
                    header.Text = (expanded ? "▼ " : "▶ ") + title;
                }
                finally
                {
                    body.ResumeLayout(true);
                    section.ResumeLayout(true);
                    FlowLayoutPanelDetails.ResumeLayout(true);
                    if (detailsHandle != IntPtr.Zero && FlowLayoutPanelDetails.IsHandleCreated
                        && FlowLayoutPanelDetails.Handle == detailsHandle)
                    {
                        SendWindowMessage(detailsHandle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                        RedrawWindow(detailsHandle, IntPtr.Zero, IntPtr.Zero,
                            RDW_INVALIDATE | RDW_ERASE | RDW_FRAME | RDW_ALLCHILDREN);
                    }
                }
                FlowLayoutPanelDetails.Focus();
            };

            FlowLayoutPanelDetails.Controls.Add(section);
        }

        private static IEnumerable<CharacterStatisticsBlock> LayoutStatisticsBlock(
            CharacterStatisticsBlock block, int capacity)
        {
            if (!string.Equals(block.Type, "table", StringComparison.OrdinalIgnoreCase) || block.Columns == null)
            {
                yield return block;
                yield break;
            }

            var columns = Enumerable.Range(0, block.Columns.Count).ToList();
            if (columns.Count <= capacity)
                yield return block;
            else
            {
                bool repeatKey = block.ShadeFirstColumn && columns[0] == 0;
                int key = columns[0];
                if (repeatKey) columns.RemoveAt(0);
                int capacityWithoutKey = capacity - (repeatKey ? 1 : 0);
                int groupCount = (columns.Count + capacityWithoutKey - 1) / capacityWithoutKey;
                int groupSize = (columns.Count + groupCount - 1) / groupCount;
                for (int offset = 0; offset < columns.Count; offset += groupSize)
                {
                    var indices = columns.Skip(offset).Take(groupSize).ToList();
                    if (repeatKey) indices.Insert(0, key);
                    yield return SelectStatisticsColumns(block, indices, offset == 0 ? block.Title : null);
                }
            }

        }

        private static CharacterStatisticsBlock SelectStatisticsColumns(
            CharacterStatisticsBlock source, List<int> indices, string title)
        {
            return new CharacterStatisticsBlock
            {
                Type = source.Type,
                Title = title,
                Columns = indices.Select(index => source.Columns[index]).ToList(),
                Rows = (source.Rows ?? new List<List<string>>()).Select(row => indices
                    .Select(index => row != null && index < row.Count ? row[index] : string.Empty).ToList()).ToList(),
                ShadeFirstColumn = source.ShadeFirstColumn && indices[0] == 0
            };
        }

        private Panel CreateStatisticsContentBlock(CharacterStatisticsBlock block, int width)
        {
            bool isTable = string.Equals(block.Type, "table", StringComparison.OrdinalIgnoreCase);
            bool isText = string.Equals(block.Type, "text", StringComparison.OrdinalIgnoreCase);
            if (!isTable && !isText) return null;

            var panel = new Panel { Width = width, BackColor = Color.White, Margin = Padding.Empty };
            int top = 0;
            string title = block.Title == "Territory control" ? T(block.Title) : block.Title;
            if (!string.IsNullOrWhiteSpace(title))
            {
                var heading = new Label
                {
                    Text = title,
                    Location = new Point(0, top),
                    Width = width,
                    Height = Math.Max(20, TextRenderer.MeasureText(title, FlowLayoutPanelDetails.Font,
                        new Size(Math.Max(50, width - 8), 1000), TextFormatFlags.WordBreak).Height + 2),
                    Font = new Font(FlowLayoutPanelDetails.Font, FontStyle.Bold),
                    ForeColor = Color.FromArgb(55, 67, 78),
                    AutoEllipsis = true
                };
                panel.Controls.Add(heading);
                top += heading.Height + 3;
            }

            if (isText)
            {
                if (string.IsNullOrWhiteSpace(block.Text)) return null;
                var emphasized = CreateEmphasizedText(block.Text);
                Control note = (Control)emphasized ?? CreateStatisticsNote(block.Text, width);
                note.Location = new Point(0, top);
                panel.Controls.Add(note);
                if (emphasized != null)
                {
                    emphasized.BackColor = panel.BackColor;
                    emphasized.ForeColor = Color.FromArgb(64, 72, 80);
                    emphasized.FitWidth(width);
                }
                top += note.Height;
            }
            else
            {
                List<string> columns = block.Columns ?? new List<string>();
                List<List<string>> rows = block.Rows ?? new List<List<string>>();
                if (columns.Count == 0 || rows.Count == 0) return null;
                int rowCount = rows.Count + 1;
                var table = new TableLayoutPanel
                {
                    Location = new Point(0, top),
                    Size = new Size(width, rowCount * 27),
                    ColumnCount = columns.Count,
                    RowCount = rowCount,
                    BackColor = Color.White,
                    CellBorderStyle = TableLayoutPanelCellBorderStyle.Single,
                    GrowStyle = TableLayoutPanelGrowStyle.FixedSize,
                    Margin = Padding.Empty,
                    Padding = Padding.Empty
                };
                float columnPercent = 100f / columns.Count;
                for (int column = 0; column < columns.Count; column++)
                    table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, columnPercent));
                for (int row = 0; row < rowCount; row++)
                    table.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));

                for (int column = 0; column < columns.Count; column++)
                {
                    var heading = CreateStatisticsCell(columns[column], isHeader: true);
                    table.Controls.Add(heading, column, 0);
                    string tooltip = GetStatisticsColumnTooltip(InlineEmphasis.PlainText(columns[column]));
                    uiToolTip?.SetToolTip(heading, tooltip);
                    foreach (Control child in heading.Controls) uiToolTip?.SetToolTip(child, tooltip);
                }
                for (int row = 0; row < rows.Count; row++)
                {
                    List<string> cells = rows[row] ?? new List<string>();
                    for (int column = 0; column < columns.Count && column < cells.Count; column++)
                        {
                        var cell = CreateStatisticsCell(cells[column], isHeader: false);
                        if (column == 0 && block.ShadeFirstColumn) cell.BackColor = table.GetControlFromPosition(0, 0).BackColor;
                        table.Controls.Add(cell, column, row + 1);
                    }
                }
                ResizeStatisticsTable(table, width);
                panel.Controls.Add(table);
                var bottomBorder = new Panel
                {
                    Location = new Point(0, table.Bottom),
                    Size = new Size(width, 1),
                    BackColor = SystemColors.ControlDark,
                    Tag = "StatisticsTableBottomBorder",
                    Margin = Padding.Empty
                };
                panel.Controls.Add(bottomBorder);
                top += table.Height + bottomBorder.Height;
            }

            panel.Height = Math.Max(20, top);
            return panel;
        }

        private Control CreateStatisticsCell(string text, bool isHeader)
        {
            text = InlineEmphasis.NormalizeLineEndings(text);
            var matches = InlineEmphasis.Pattern.Matches(text);
            var style = isHeader ? FontStyle.Bold : FontStyle.Regular;
            var backColor = isHeader ? Color.FromArgb(239, 244, 248) : Color.White;
            var foreColor = isHeader ? Color.FromArgb(58, 70, 82) : Color.FromArgb(40, 48, 56);
            var baseFont = SystemFonts.MessageBoxFont;
            if (matches.Count == 1 && matches[0].Length == text.Length)
            {
                style |= InlineEmphasis.GetStyle(matches[0]);
                text = InlineEmphasis.GetText(matches[0]);
            }
            else if (matches.Count > 0)
            {
                var cellFont = isHeader ? new Font(baseFont, style) : baseFont;
                var cell = new StatisticsTextCell(text, matches, FlowLayoutPanelDetails, cellFont)
                {
                    BackColor = backColor,
                    ForeColor = foreColor
                };
                if (isHeader) cell.Disposed += (sender, args) => cellFont.Dispose();
                return cell;
            }
            else if (text.Length >= 4 && text.StartsWith("**", StringComparison.Ordinal) && text.EndsWith("**", StringComparison.Ordinal))
            {
                // Preserve the original whole-cell bold syntax, including any literal asterisks inside it.
                style |= FontStyle.Bold;
                text = text.Substring(2, text.Length - 4);
            }
            var labelFont = style == FontStyle.Regular ? baseFont : new Font(baseFont, style);
            var label = new Label
            {
                Text = text,
                UseMnemonic = false,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = false,
                BackColor = backColor,
                ForeColor = foreColor,
                Font = labelFont,
                Padding = new Padding(4, 1, 2, 1),
                Margin = Padding.Empty
            };
            if (style != FontStyle.Regular) label.Disposed += (sender, args) => labelFont.Dispose();
            EnableDoubleBuffering(label);
            return label;
        }

        private static void ResizeStatisticsTable(TableLayoutPanel table, int width)
        {
            table.Width = width;
            int columnCount = Math.Max(1, table.ColumnCount);
            int cellWidth = Math.Max(24, width / columnCount - 8);
            int tableHeight = 0;
            for (int row = 0; row < table.RowCount; row++)
            {
                int rowHeight = 27;
                for (int column = 0; column < table.ColumnCount; column++)
                {
                    Control cell = table.GetControlFromPosition(column, row);
                    if (cell is StatisticsTextCell richCell)
                        rowHeight = Math.Max(rowHeight, richCell.MeasureRowHeight(Math.Max(1, width / columnCount - 8)));
                    else if (cell is Label label && !string.IsNullOrEmpty(label.Text))
                        rowHeight = Math.Max(rowHeight, TextRenderer.MeasureText(label.Text, label.Font,
                            new Size(cellWidth, 10000), TextFormatFlags.WordBreak).Height + 6);
                }
                if (row < table.RowStyles.Count)
                {
                    table.RowStyles[row].SizeType = SizeType.Absolute;
                    table.RowStyles[row].Height = rowHeight;
                }
                tableHeight += rowHeight;
            }
            // Include the table's single-pixel cell borders in its final bounds so the
            // bottom edge does not clip the last row or overlap the next content block.
            table.Height = tableHeight + table.RowCount + 1;
        }

        private string GetStatisticsColumnTooltip(string column)
        {
            switch ((column ?? "").Trim().ToUpperInvariant())
            {
                case "MOVE": return T("Stat Moves");
                case "ATK": return T("Stat Attack");
                case "DEF": return T("Stat Defense");
                case "INT": return T("Stat Intelligence");
                case "SPD": return T("Stat Speed");
                case "SRC": return T("Stat Search");
                case "NEG": return T("Stat Negotiation");
                case "CON": return T("Stat Construction");
                case "CST": return T("Stat NP Cost");
                case "LVL": return T("Stat Level");
                case "CAP": return T("Stat Level Cap");
                default: return column ?? "";
            }
        }

        private Label CreateStatisticsNote(string text, int width)
        {
            Font font = FlowLayoutPanelDetails.Font;
            int height = TextRenderer.MeasureText(text, font, new Size(Math.Max(50, width - 4), 1000), TextFormatFlags.WordBreak).Height + 4;
            return new Label
            {
                Text = text,
                UseMnemonic = false,
                AutoSize = false,
                Width = width,
                Height = height,
                Font = font,
                ForeColor = Color.FromArgb(64, 72, 80),
                TextAlign = ContentAlignment.TopLeft,
                Margin = Padding.Empty
            };
        }

        private static string GetSkillDisplayName(Character character)
        {
            var structuredSkills = (character?.Skills ?? new List<CharacterSkill>())
                .Where(skill => skill != null && !string.IsNullOrWhiteSpace(skill.Name))
                .Select(skill => skill.Name.Trim()).ToList();
            return string.Join(", ", structuredSkills);
        }


        private RichMetadataPopup richMetadataPopup;
        private bool profileFieldsReflowPending;

        private void HideRichMetadataPopup([System.Runtime.CompilerServices.CallerMemberName] string caller = null)
        {
            if (richMetadataPopup != null && !richMetadataPopup.IsDisposed) richMetadataPopup.Dismiss(caller);
        }

        private void ShowRichMetadataPopup(Control anchor, IEnumerable<TooltipBlock> blocks)
        {
            bool alreadyOpen = richMetadataPopup != null && !richMetadataPopup.IsDisposed &&
                richMetadataPopup.AnchorControl == anchor;
            RichMetadataPopup.TraceDetailsPopup(alreadyOpen ? "toggle existing popup" : "request open", anchor);
            HideRichMetadataPopup();
            if (alreadyOpen) return;
            Func<bool> keepOpenWhileGameHasFocus = null;
            if (isAnchorModeActive && anchor.FindForm() == anchorRightWindow)
                keepOpenWhileGameHasFocus = () =>
                {
                    IntPtr foreground = GetForegroundWindow();
                    return isAnchorModeActive && (foreground == anchoredGameWindow ||
                        foreground == anchorLeftWindow?.Handle || foreground == anchorRightWindow?.Handle);
                };
            richMetadataPopup = new RichMetadataPopup(anchor, blocks, point => anchor is SkillTooltipLinkLabel label
                ? label.IsOverLinkedText(label.PointToClient(point))
                : anchor.ClientRectangle.Contains(anchor.PointToClient(point)), tooltipFontFamily, tooltipFontPath,
                keepOpenWhileGameHasFocus, darkTheme);
            richMetadataPopup.FormClosed += (sender, args) =>
            {
                if (profileFieldsReflowPending && !Disposing && !IsDisposed)
                    profileFieldsResizeTimer.Start();
            };
            richMetadataPopup.ShowWithBackdrop(anchor.FindForm());
        }

        private List<TooltipBlock> GetSkillTooltipBlocks(Character character)
        {
            return (character.Skills ?? new List<CharacterSkill>())
                .Where(skill => skill != null && !string.IsNullOrWhiteSpace(skill.Name))
                .Select(skill => {
                    var block = new TooltipBlock { Title = skill.Name, Description = skill.Description, FormatDescription = true };
                    foreach (var field in skillMetadataFields.Where(f => f.ShowInTooltip))
                        if (TryGetSkillMetadataValue(skill, field.Key, out object value))
                        {
                            string text = FormatSkillMetadata(field, value);
                            if (!string.IsNullOrWhiteSpace(text))
                                block.Notes.Add(new TooltipNote { Text = text, Icon = field.Icon });
                        }
                    return block;
                }).ToList();
        }

        private static bool TryGetSkillMetadataValue(CharacterSkill skill, string key, out object value)
        {
            value = null;
            return skill?.Metadata != null && skill.Metadata.TryGetValue(key, out value);
        }

        private static string FormatSkillMetadata(SkillMetadataFieldSetting field, object value)
        {
            string label = (field.Label ?? "").Trim();
            if (string.Equals(field.Type, "Boolean", StringComparison.OrdinalIgnoreCase) && value is bool flag)
            {
                if (flag && !field.ShowTrueValue) return "";
                string customText = flag ? field.TrueTooltipText : field.FalseTooltipText;
                return string.IsNullOrWhiteSpace(customText) ? label + ": " + (flag ? "Yes" : "No") : customText.Trim();
            }
            string text = Convert.ToString(value)?.Trim() ?? "";
            return string.IsNullOrWhiteSpace(text) ? "" : (string.IsNullOrWhiteSpace(label) ? text : label + ": " + text);
        }

                private Label CreateFlowLabel(string text, int width)
        {
            return new Label
            {
                Text = text,
                UseMnemonic = false,
                AutoSize = false,
                Width = width,
                Height = Math.Max(20, TextRenderer.MeasureText(text, FlowLayoutPanelDetails.Font, new Size(Math.Max(50, width - 8), 10000), TextFormatFlags.WordBreak).Height + 4)
            };
        }

        private CheckBox CreateRequirementCheckBox(CharacterRequirement requirement, int width, EventHandler checkedChangedHandler)
        {
            var checkBox = new ModernCheckBox
            {
                UseDarkPalette = () => darkTheme,
                Text = requirement.Description,
                UseMnemonic = false,
                Checked = requirement.IsDone,
                AutoSize = false,
                CheckAlign = ContentAlignment.TopLeft,
                TextAlign = ContentAlignment.TopLeft,
                Tag = requirement,
                Margin = new Padding(2, 1, 2, 1)
            };
            var emphasized = CreateEmphasizedText(requirement.Description);
            if (emphasized != null) checkBox.SetEmphasizedCaption(emphasized);
            checkBox.FitRequirement(width, FlowLayoutPanelDetails.Font);
            checkBox.CheckedChanged += checkedChangedHandler;
            return checkBox;
        }

        private Image LoadCharacterAvatarImage(string relativePath, string imageBackground)
        {
            imageBackground = imageBackground ?? "";
            string cacheKey = charactersDatabasePath + "\n" + relativePath + "\n" + imageBackground;
            if (characterAvatarCache.TryGetValue(cacheKey, out Bitmap cached))
            {
                avatarCacheUsage.Remove(cacheKey);
                avatarCacheUsage.AddLast(cacheKey);
                return (Bitmap)cached.Clone();
            }

            string fullPath = ResolveCharacterImagePath(relativePath);
            Bitmap avatar = null;
            ProfileImageStatus status = ProfileImageFile.Read(fullPath, source =>
            {
                if (PortraitBackground.IsGenerated(imageBackground))
                {
                    avatar = new Bitmap(source.Width, source.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    using (Graphics graphics = Graphics.FromImage(avatar))
                    {
                        PortraitBackground.Draw(graphics, new Rectangle(0, 0, avatar.Width, avatar.Height), imageBackground);
                        graphics.DrawImageUnscaled(source, 0, 0);
                    }
                }
                else
                    avatar = new Bitmap(source);
            });
            if (status != ProfileImageStatus.Readable)
            {
                avatar?.Dispose();
                return null;
            }

            long pixels = (long)avatar.Width * avatar.Height;
            if (pixels > AvatarCachePixelLimit)
                return avatar;

            // Retain recent portraits without allowing large custom-game assets to fill RAM.
            while (characterAvatarCache.Count >= AvatarCacheCapacity || avatarCachePixels + pixels > AvatarCachePixelLimit)
            {
                string oldestKey = avatarCacheUsage.First.Value;
                Bitmap oldest = characterAvatarCache[oldestKey];
                characterAvatarCache.Remove(oldestKey);
                avatarCacheUsage.RemoveFirst();
                avatarCachePixels -= (long)oldest.Width * oldest.Height;
                oldest.Dispose();
            }
            characterAvatarCache.Add(cacheKey, avatar);
            avatarCacheUsage.AddLast(cacheKey);
            avatarCachePixels += pixels;
            return (Bitmap)avatar.Clone();
        }

        private void ClearAvatarCache()
        {
            foreach (Bitmap avatar in characterAvatarCache.Values)
                avatar.Dispose();
            characterAvatarCache.Clear();
            avatarCacheUsage.Clear();
            avatarCachePixels = 0;
        }

        private void TextBoxSearch_TextChanged(object sender, EventArgs e)
        {
            if (isSwitchingGame) return;
            RefreshCharacterGallery();
        }

        private void RequirementCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            if (isApplyingBulkCompletion) return;
            if (sender is CheckBox cb && cb.Tag is CharacterRequirement req)
            {
                req.IsDone = cb.Checked;
                UpdateCharacterCompletionFromRequirements(selectedCharacter);
                SaveProgress();
                UpdateCharacterGalleryAfterProgressChange();
            }
        }

        private void CaptureRequirementCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            if (isApplyingBulkCompletion) return;
            if (sender is CheckBox checkBox && checkBox.Tag is CharacterRequirement requirement)
            {
                requirement.IsDone = checkBox.Checked;
                UpdateCharacterCompletionFromRequirements(selectedCharacter);
                SaveProgress();
                UpdateCharacterGalleryAfterProgressChange();
            }
        }

        private void CGRequirementCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            if (isApplyingBulkCompletion) return;
            if (sender is CheckBox checkBox && checkBox.Tag is Tuple<Character, CharacterRequirement> item)
            {
                item.Item2.IsDone = checkBox.Checked;
                UpdateCharacterCompletionFromRequirements(item.Item1);
                SaveProgress();
                UpdateCharacterGalleryAfterProgressChange();
            }
        }

        private void UpdateCharacterCompletionFromRequirements(Character character)
        {
            if (character == null) return;
            List<CharacterRequirement> requirements = GetAllCheckableRequirements(character);
            if (character.StartsCompleted)
                character.IsCompleted = true;
            else if (requirements.Count > 0 || character.StartsRecruited)
                character.IsCompleted = ApplicableSectionsComplete(character);

            if (ReferenceEquals(character, selectedCharacter))
            {
                UpdateCompletionButtonState(character);
                UpdateSendToBottomButtonState(character);
                UpdateFavoriteButtonState(character);
                UpdateStatusBadge();
            }
        }

        private void SetCharacterCompletedState(List<CharacterRequirement> requirements, bool shouldBeCompleted)
        {
            isApplyingBulkCompletion = true;
            try
            {
                foreach (CharacterRequirement requirement in requirements)
                    requirement.IsDone = shouldBeCompleted;

                foreach (CheckBox checkBox in GetDetailCheckBoxes())
                {
                    CharacterRequirement requirement = checkBox.Tag as CharacterRequirement;
                    if (requirement == null && checkBox.Tag is Tuple<Character, CharacterRequirement> item &&
                        ReferenceEquals(item.Item1, selectedCharacter))
                        requirement = item.Item2;
                    if (requirement != null && requirements.Contains(requirement))
                        checkBox.Checked = shouldBeCompleted;
                }

                selectedCharacter.IsCompleted = requirements.Count == 0
                    ? shouldBeCompleted
                    : ApplicableSectionsComplete(selectedCharacter);
            }
            finally
            {
                isApplyingBulkCompletion = false;
            }

            UpdateCompletionButtonState(selectedCharacter);
            UpdateSendToBottomButtonState(selectedCharacter);
            UpdateStatusBadge();
            SaveProgress();
            UpdateCharacterGalleryAfterProgressChange();
        }

        private void UpdateStatusBadge()
        {
            if (selectedCharacter == null || LabelCompletionStatus == null) return;

            if (selectedCharacter.IsCompleted)
            {
                LabelCompletionStatus.Text = T("STATUS: COMPLETED");
                LabelCompletionStatus.VisualState = CompletionVisualState.Completed;
            }
            else if (HasAnyCompletedRequirement(selectedCharacter))
            {
                LabelCompletionStatus.Text = T("STATUS: IN PROGRESS");
                LabelCompletionStatus.VisualState = CompletionVisualState.InProgress;
            }
            else
            {
                LabelCompletionStatus.Text = T("STATUS: NOT STARTED");
                LabelCompletionStatus.VisualState = CompletionVisualState.NotStarted;
            }

            LabelCompletionStatus.ApplyPalette(darkTheme);
            ResizeStatusBadge(LabelCompletionStatus, Math.Max(1, PanelCharacterHeader.Width - LabelCompletionStatus.Left - 8));
            LabelCompletionStatus.Invalidate();
        }

        private static void ResizeStatusBadge(StatusBadgeLabel status, int maxWidth)
        {
            if (status == null) return;
            status.Width = Math.Min(maxWidth, Math.Max(82, status.PreferredStatusWidth));
        }

        private void ClearDetailsView()
        {
            selectedCharacter = null;
            IntPtr detailsHandle = !isSwitchingGame && FlowLayoutPanelDetails.IsHandleCreated
                && IsWindowVisible(FlowLayoutPanelDetails.Handle)
                ? FlowLayoutPanelDetails.Handle : IntPtr.Zero;
            if (detailsHandle != IntPtr.Zero)
                SendWindowMessage(detailsHandle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);

            FlowLayoutPanelDetails.SuspendLayout();
            try
            {
                DisposeAvatarImage();
                ClearFlowContent();
                FlowLayoutPanelDetails.AutoScrollPosition = Point.Empty;
            }
            finally
            {
                try
                {
                    FlowLayoutPanelDetails.ResumeLayout(true);
                }
                finally
                {
                    if (detailsHandle != IntPtr.Zero && FlowLayoutPanelDetails.IsHandleCreated
                        && FlowLayoutPanelDetails.Handle == detailsHandle)
                    {
                        SendWindowMessage(detailsHandle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                        RedrawWindow(detailsHandle, IntPtr.Zero, IntPtr.Zero,
                            RDW_INVALIDATE | RDW_ERASE | RDW_FRAME | RDW_ALLCHILDREN | RDW_UPDATENOW);
                    }
                    else
                    {
                        FlowLayoutPanelDetails.Refresh();
                    }
                }
            }
        }

        private void ShowDetailsLoadingPlaceholder()
        {
            IntPtr detailsHandle = FlowLayoutPanelDetails.IsHandleCreated && IsWindowVisible(FlowLayoutPanelDetails.Handle)
                ? FlowLayoutPanelDetails.Handle : IntPtr.Zero;
            if (detailsHandle != IntPtr.Zero)
                SendWindowMessage(detailsHandle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);

            FlowLayoutPanelDetails.SuspendLayout();
            try
            {
                // Remove the previous profile and its nested tables without exposing intermediate frames.
                ClearDetailsView();
                int width = FlowContentWidth;
                var header = new RoundedCharacterHeaderPanel
                {
                    Width = width,
                    Height = 190,
                    Margin = new Padding(2, 2, 6, 12),
                    Padding = new Padding(8)
                };
                var portrait = new Panel
                {
                    Location = new Point(8, 8),
                    Size = new Size(108, 174),
                    BackColor = Color.FromArgb(235, 239, 243)
                };
                header.Controls.Add(portrait);

                int textLeft = 126;
                int textWidth = Math.Max(70, width - textLeft - 16);
                AddPlaceholderBar(header, textLeft, 12, Math.Min(132, textWidth), 20, Color.FromArgb(220, 226, 232));
                AddPlaceholderBar(header, textLeft, 43, Math.Min(108, textWidth), 16, Color.FromArgb(232, 236, 240));
                AddPlaceholderBar(header, textLeft, 72, textWidth, 9, Color.FromArgb(232, 236, 240));
                AddPlaceholderBar(header, textLeft, 91, Math.Min(textWidth, 118), 9, Color.FromArgb(232, 236, 240));
                AddPlaceholderBar(header, textLeft, 110, Math.Min(textWidth, 96), 9, Color.FromArgb(232, 236, 240));
                AddPlaceholderBar(header, textLeft, 129, textWidth, 9, Color.FromArgb(232, 236, 240));
                FlowLayoutPanelDetails.Controls.Add(header);

                AddPlaceholderBar(FlowLayoutPanelDetails, 3, 0, width, 30, Color.FromArgb(239, 243, 247));
                AddPlaceholderBar(FlowLayoutPanelDetails, 3, 0, width, 30, Color.FromArgb(239, 243, 247));
                AddPlaceholderBar(FlowLayoutPanelDetails, 3, 0, width, 30, Color.FromArgb(239, 243, 247));
                FlowLayoutPanelDetails.AutoScrollPosition = Point.Empty;
            }
            finally
            {
                try
                {
                    FlowLayoutPanelDetails.ResumeLayout(true);
                }
                finally
                {
                    if (detailsHandle != IntPtr.Zero && FlowLayoutPanelDetails.IsHandleCreated
                        && FlowLayoutPanelDetails.Handle == detailsHandle)
                    {
                        SendWindowMessage(detailsHandle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                        RedrawWindow(detailsHandle, IntPtr.Zero, IntPtr.Zero,
                            RDW_INVALIDATE | RDW_ERASE | RDW_FRAME | RDW_ALLCHILDREN | RDW_UPDATENOW);
                    }
                }
            }

            // Ensure the completed placeholder is visible before the gallery rebuild begins.
            if (detailsHandle == IntPtr.Zero)
                FlowLayoutPanelDetails.Refresh();
        }

        private static void AddPlaceholderBar(Control parent, int x, int y, int width, int height, Color color)
        {
            parent.Controls.Add(new Panel
            {
                Location = new Point(x, y),
                Size = new Size(Math.Max(1, width), Math.Max(1, height)),
                BackColor = color,
                Margin = Padding.Empty
            });
        }

        #endregion

        #region Progress and section-state persistence
        private void SaveProgress()
        {
            try
            {
                WriteProgress();
            }
            catch (Exception ex)
            {
                ShowErrorDialog("Could not save progress: " + ex.Message, "Save Error");
            }
        }

        private void WriteProgress()
        {
            var progress = allCharacters.Select(c => new CharacterProgress
            {
                Name = c.Name,
                IsCompleted = c.IsCompleted,
                IsFavorite = IsFavorite(c.Name),
                IsSentToBottom = IsSentToBottom(c.Name),
                CaptureRequirements = (c.CaptureRequirements ?? new List<CharacterRequirement>()).Where(r => r != null).Select(r => new RequirementProgress { Description = r.Description, IsDone = r.IsDone }).ToList(),
                Requirements = (c.Requirements ?? new List<CharacterRequirement>()).Where(r => r != null).Select(r => new RequirementProgress { Description = r.Description, IsDone = r.IsDone }).ToList(),
                CGRequirements = (c.CGRequirements ?? new List<CharacterRequirement>()).Where(r => r != null).Select(r => new RequirementProgress { Description = r.Description, IsDone = r.IsDone }).ToList()
            }).ToList();
            WriteJsonAtomically(saveFilePath, progress);
        }

        private void LoadSectionStates()
        {
            expandedSections.Clear();
            if (!File.Exists(sectionStateFilePath)) return;

            try
            {
                string json = File.ReadAllText(sectionStateFilePath);
                var savedStates = (new JavaScriptSerializer { MaxJsonLength = int.MaxValue }).Deserialize<Dictionary<string, bool>>(json);
                if (savedStates == null) return;

                foreach (var state in savedStates)
                    expandedSections[state.Key] = state.Value;
            }
            catch (Exception ex)
            {
                ShowErrorDialog("Could not load section preferences: " + ex.Message, "Settings Error", MessageBoxIcon.Warning);
            }
        }

        private void SaveSectionStates()
        {
            try
            {
                WriteJsonAtomically(sectionStateFilePath, expandedSections);
            }
            catch (Exception ex)
            {
                ShowErrorDialog("Could not save section preferences: " + ex.Message, "Settings Error", MessageBoxIcon.Warning);
            }
        }

        // Write to a temporary file first so an interrupted save cannot leave half-written JSON.
        private static void WriteJsonAtomically(string filePath, object data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(filePath));
            string temporaryPath = filePath + ".tmp";
            string json = (new JavaScriptSerializer { MaxJsonLength = int.MaxValue }).Serialize(data);
            File.WriteAllText(temporaryPath, json);

            if (File.Exists(filePath))
                File.Replace(temporaryPath, filePath, null);
            else
                File.Move(temporaryPath, filePath);
        }

        private void LoadProgress()
        {
            favoriteCharacterNames.Clear();
            sendToBottomCharacterNames.Clear();
            if (!File.Exists(saveFilePath)) return;

            // The game JSON remains the content source; this file overlays only mutable completion state.
            try
            {
                string json = File.ReadAllText(saveFilePath);
                JavaScriptSerializer serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var loaded = serializer.Deserialize<List<CharacterProgress>>(json);

                if (loaded != null)
                {
                    const string combinedName = "Hasekura Haine and Momoyama Linda";
                    if (activeGameId == "daiakuji" && allCharacters.Any(c => c.Name == combinedName))
                        MergeHaineAndLindaProgress(loaded, combinedName);

                    if (activeGameId == "daiakuji")
                    {
                        if (allCharacters.Any(c => c.Name == "Condi Go"))
                            RenameSavedCharacterProgress(loaded, "Kondey Go", "Condi Go");
                        if (allCharacters.Any(c => c.Name == "Sharon Ruth"))
                            RenameSavedCharacterProgress(loaded, "Sharon Luth", "Sharon Ruth");
                        MigrateDaiAkujiCharacterNames(loaded);
                    }

                    foreach (var savedChar in loaded)
                    {
                        var targetChar = allCharacters.FirstOrDefault(c => string.Equals((c.Name ?? "").Trim(), (savedChar.Name ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
                        if (targetChar != null)
                        {
                            targetChar.IsCompleted = targetChar.StartsCompleted || savedChar.IsCompleted;
                            ApplyRequirementProgress(targetChar.Requirements, savedChar.Requirements);
                            ApplyRequirementProgress(targetChar.CaptureRequirements, savedChar.CaptureRequirements);
                            ApplyRequirementProgress(targetChar.CGRequirements, savedChar.CGRequirements);
                        }
                        if (savedChar.IsFavorite && !string.IsNullOrWhiteSpace(savedChar.Name))
                            favoriteCharacterNames.Add(savedChar.Name.Trim());
                        if (savedChar.IsSentToBottom && !string.IsNullOrWhiteSpace(savedChar.Name))
                            sendToBottomCharacterNames.Add(savedChar.Name.Trim());
                    }
                }
            }
            catch (Exception ex)
            {
                ShowErrorDialog("Could not load progress: " + ex.Message, "Load Error");
            }
        }

        private void MigrateDaiAkujiCharacterNames(List<CharacterProgress> saved)
        {
            var renames = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["Komiya Youko"] = "Komiya Yoko",
                ["Toki Haruka"] = "Touki Haruka",
                ["Yume's Manservant"] = "Yume's Servant",
                ["Seanel Brawn"] = "Seanel Braun",
                ["Llulakamui"] = "Ilulakamui",
                ["Shaa"] = "Char",
                ["Ootsugi Himeko"] = "Ootsuki Himeko",
                ["Pan'ichi"] = "Panichi",
                ["Calikoriruli"] = "Calicoliluri"
            };
            foreach (var rename in renames)
            {
                if (!allCharacters.Any(character => character.Name == rename.Value)) continue;
                RenameSavedCharacterProgress(saved, rename.Key, rename.Value);
                foreach (var progress in saved)
                {
                    if (progress == null) continue;
                    var steps = (progress.Requirements ?? Enumerable.Empty<RequirementProgress>())
                        .Concat(progress.CaptureRequirements ?? Enumerable.Empty<RequirementProgress>())
                        .Concat(progress.CGRequirements ?? Enumerable.Empty<RequirementProgress>());
                    foreach (var step in steps)
                        if (step?.Description != null)
                            step.Description = step.Description.Replace(rename.Key, rename.Value);
                }
            }
        }

        private static void RenameSavedCharacterProgress(List<CharacterProgress> saved, string previousName, string currentName)
        {
            if (saved.Any(character => string.Equals(character?.Name?.Trim(), currentName, StringComparison.OrdinalIgnoreCase)))
                return;

            var previous = saved.FirstOrDefault(character =>
                string.Equals(character?.Name?.Trim(), previousName, StringComparison.OrdinalIgnoreCase));
            if (previous != null)
                previous.Name = currentName;
        }

        private static void MergeHaineAndLindaProgress(List<CharacterProgress> saved, string combinedName)
        {
            var previous = saved.Where(character =>
                string.Equals(character.Name?.Trim(), "Hasekura Haine", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(character.Name?.Trim(), "Momoyama Linda", StringComparison.OrdinalIgnoreCase)).ToList();
            if (previous.Count == 0 ||
                saved.Any(character => string.Equals(character.Name?.Trim(), combinedName, StringComparison.OrdinalIgnoreCase)))
                return;

            bool favorite = previous.Any(character => character.IsFavorite);
            saved.Add(new CharacterProgress
            {
                Name = combinedName,
                IsCompleted = previous.Any(character => character.IsCompleted),
                IsFavorite = favorite,
                IsSentToBottom = !favorite && previous.Any(character => character.IsSentToBottom),
                CaptureRequirements = MergeRequirements(character => character.CaptureRequirements),
                Requirements = MergeRequirements(character => character.Requirements),
                CGRequirements = MergeRequirements(character => character.CGRequirements)
            });

            List<RequirementProgress> MergeRequirements(Func<CharacterProgress, List<RequirementProgress>> select)
            {
                return previous.SelectMany(character => select(character) ?? new List<RequirementProgress>())
                    .GroupBy(requirement => requirement.Description, StringComparer.OrdinalIgnoreCase)
                    .Select(group => group.OrderByDescending(requirement => requirement.IsDone).First())
                    .ToList();
            }
        }

        private static void ApplyRequirementProgress(List<CharacterRequirement> targetRequirements, List<RequirementProgress> savedRequirements)
        {
            if (targetRequirements == null || savedRequirements == null) return;

            // Formatting does not change a step's identity. Match by text so that
            // reordering and formatting can happen together.
            List<CharacterRequirement> legacyRequirements = targetRequirements
                .Where(requirement => requirement != null && !requirement.IsNote)
                .ToList();
            bool progressPredatesInformationalRows = targetRequirements.Any(requirement => requirement != null && requirement.IsNote)
                && savedRequirements.Count == legacyRequirements.Count;
            var candidates = progressPredatesInformationalRows ? legacyRequirements : targetRequirements;
            var byText = candidates.Where(requirement => requirement != null)
                .GroupBy(requirement => InlineEmphasis.PlainText(requirement.Description), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => new Queue<CharacterRequirement>(group), StringComparer.OrdinalIgnoreCase);
            var matched = new HashSet<CharacterRequirement>();
            var unmatched = new List<int>();

            for (int i = 0; i < savedRequirements.Count; i++)
            {
                var savedRequirement = savedRequirements[i];
                if (savedRequirement == null) continue;
                string text = InlineEmphasis.PlainText(savedRequirement.Description);
                if (byText.TryGetValue(text, out var remaining) && remaining.Count > 0)
                {
                    var requirement = remaining.Dequeue();
                    requirement.IsDone = savedRequirement.IsDone;
                    matched.Add(requirement);
                }
                else unmatched.Add(i);
            }

            // A single remaining pair can be a renamed step, even if it changed position.
            // With several unmatched steps, position can transfer a checkmark to the wrong one.
            if (unmatched.Count != 1 || savedRequirements.Count != candidates.Count) return;
            var remainingSteps = candidates.Where(requirement => requirement != null && !matched.Contains(requirement)).Take(2).ToArray();
            if (remainingSteps.Length == 1 && remainingSteps[0].IsCheckable)
                remainingSteps[0].IsDone = savedRequirements[unmatched[0]].IsDone;
        }

        #endregion
    }

    // Persist only mutable progress, leaving the game database as the source of character data.
    public class CharacterProgress
    {
        public string Name { get; set; }
        public bool IsCompleted { get; set; }
        public bool IsFavorite { get; set; }
        public bool IsSentToBottom { get; set; }
        public List<RequirementProgress> CaptureRequirements { get; set; } = new List<RequirementProgress>();
        public List<RequirementProgress> Requirements { get; set; } = new List<RequirementProgress>();
        public List<RequirementProgress> CGRequirements { get; set; } = new List<RequirementProgress>();
    }

    // Requirement descriptions provide a stable match when the game database changes order.
    public class RequirementProgress
    {
        public string Description { get; set; }
        public bool IsDone { get; set; }
    }
}


