using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker.Gallery
{
    internal sealed class RoundedThumbnailPictureBox : PictureBox
    {
        public const int BadgeStripHeight = 14;
        public bool Dark { get; set; }
        public ProfileFonts MarkerFonts { get; set; } = ProfileFonts.GalleryDefault;
        private const int BadgeWidth = 17;
        private const int BadgeHeight = 12;
        private const int SideBadgeWidth = 14;
        private const int SideBadgePadding = 1;
        private const int PhotoBadgeGap = 1;
        internal const int SideBadgeAreaWidth = SideBadgeWidth + 2 * SideBadgePadding + PhotoBadgeGap;
        private const int SideGap = 2;
        public MarkerLayout LayoutMode { get; set; }
        public Dictionary<string, GalleryMarkerSetting> Markers { get; set; }
        public string RecruitmentAcronym { get; set; } = "R";
        public string CharacterClearAcronym { get; set; } = "CL";
        public string CgAcronym { get; set; } = "CG";
        private const int OverlayMarkerWidth = 16;
        private const int OverlayMarkerHeight = 12;
        private bool isRecruited;
        private bool isCgComplete;
        private bool isCharacterClearComplete;
        private bool isOverallComplete;
        private bool dimmed;

        public bool Dimmed
        {
            get => dimmed;
            set { if (dimmed == value) return; dimmed = value; Invalidate(); }
        }

        public int CornerRadius { get; set; } = 8;
        public Color FrameColor { get; set; } = Color.FromArgb(38, 43, 47);
        public bool IsRecruited
        {
            get { return isRecruited; }
            set { if (isRecruited == value) return; isRecruited = value; Invalidate(); }
        }
        public bool IsCgComplete
        {
            get { return isCgComplete; }
            set { if (isCgComplete == value) return; isCgComplete = value; Invalidate(); }
        }
        public bool IsCharacterClearComplete
        {
            get { return isCharacterClearComplete; }
            set { if (isCharacterClearComplete == value) return; isCharacterClearComplete = value; Invalidate(); }
        }
        public bool IsOverallComplete
        {
            get { return isOverallComplete; }
            set { if (isOverallComplete == value) return; isOverallComplete = value; Invalidate(); }
        }

        public RoundedThumbnailPictureBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            BorderStyle = BorderStyle.None;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;

            bool beside = LayoutMode == MarkerLayout.Beside;
            int imageAreaWidth = Width - (beside ? SideBadgeAreaWidth : 0);
            int imageAreaHeight = Height - (LayoutMode == MarkerLayout.Below ? BadgeStripHeight : 0);
            RectangleF frame = new RectangleF(0.5f, 0.5f, Math.Max(0, imageAreaWidth - 1f), Math.Max(0, imageAreaHeight - 1f));
            using (var clip = CreateRoundedPath(frame, CornerRadius))
            {
                if (Dark && PortraitPlaceholder.IsPlaceholder(Image) && imageAreaWidth > 0 && imageAreaHeight > 0)
                {
                    var state = graphics.Save();
                    try
                    {
                        graphics.SetClip(clip, System.Drawing.Drawing2D.CombineMode.Intersect);
                        PortraitPlaceholder.DrawDark(graphics, new Rectangle(0, 0, imageAreaWidth, imageAreaHeight), Image);
                    }
                    finally { graphics.Restore(state); }
                }
                else if (Image != null && imageAreaWidth > 0 && imageAreaHeight > 0)
                {
                    float widthScale = imageAreaWidth / (float)Image.Width;
                    float heightScale = imageAreaHeight / (float)Image.Height;
                    float scale = beside ? Math.Max(widthScale, heightScale) : Math.Min(widthScale, heightScale);
                    float imageWidth = Image.Width * scale;
                    float imageHeight = Image.Height * scale;
                    var imageBounds = new RectangleF((imageAreaWidth - imageWidth) / 2f, (imageAreaHeight - imageHeight) / 2f, imageWidth, imageHeight);
                    var graphicsState = graphics.Save();
                    try
                    {
                        graphics.SetClip(clip, System.Drawing.Drawing2D.CombineMode.Intersect);
                        graphics.DrawImage(Image, imageBounds);
                        if (ThumbnailRenderer.HasCompletionOverlay(Image))
                            ThumbnailRenderer.DrawOverlay(graphics, imageBounds, ThumbnailOverlay.Completed, Dark);
                    }
                    finally
                    {
                        graphics.Restore(graphicsState);
                    }
                }

                if (dimmed)
                    using (var shade = new SolidBrush(Color.FromArgb(49, 12, 17, 25)))
                        graphics.FillPath(shade, clip);

                using (var framePen = new Pen(FrameColor, 1.25f))
                    graphics.DrawPath(framePen, clip);
            }

            if (LayoutMode == MarkerLayout.None) return;
            if (LayoutMode != MarkerLayout.Overlay)
            {
                int badgeX = imageAreaWidth + PhotoBadgeGap + SideBadgePadding;
                int badgeY = beside ? (Height - (3 * BadgeHeight + 2 * SideGap)) / 2 : Height - 13;
                int step = BadgeHeight + SideGap;
                if (isOverallComplete)
                {
                    DrawMarker(graphics, "Complete", "✓", new Point(beside ? badgeX : (Width - BadgeWidth) / 2, beside ? (Height - BadgeHeight) / 2 : badgeY), Color.FromArgb(91, 101, 111));
                    return;
                }
                if (isRecruited) DrawMarker(graphics, "Recruitment", RecruitmentAcronym, new Point(beside ? badgeX : 2, badgeY), Color.FromArgb(25, 90, 54));
                if (isCharacterClearComplete) DrawMarker(graphics, "CharacterClear", CharacterClearAcronym, new Point(beside ? badgeX : 21, badgeY + (beside ? step : 0)), Color.FromArgb(29, 74, 119));
                if (isCgComplete) DrawMarker(graphics, "CG", CgAcronym, new Point(beside ? badgeX : 40, badgeY + (beside ? 2 * step : 0)), Color.FromArgb(75, 43, 111));
                return;
            }

            int y = 4;
            var header = Parent?.Controls[GalleryTilePanel.AffiliationHeaderName];
            if (header != null && header.Right > Left + Width - OverlayMarkerWidth - 3)
                y = Math.Max(y, header.Bottom - Top + 2);
            if (isOverallComplete)
            {
                DrawOverlayMarker(graphics, "Complete", "✓", Color.FromArgb(91, 101, 111), ref y);
                return;
            }

            if (isRecruited) DrawOverlayMarker(graphics, "Recruitment", RecruitmentAcronym, Color.FromArgb(51, 133, 91), ref y);
            if (isCharacterClearComplete) DrawOverlayMarker(graphics, "CharacterClear", CharacterClearAcronym, Color.FromArgb(65, 116, 163), ref y);
            if (isCgComplete) DrawOverlayMarker(graphics, "CG", CgAcronym, Color.FromArgb(112, 83, 153), ref y);
        }

        private void DrawOverlayMarker(Graphics graphics, string key, string fallback, Color color, ref int y)
        {
            var bounds = new RectangleF(Width - OverlayMarkerWidth - 3, y, OverlayMarkerWidth, OverlayMarkerHeight);
            using (var path = CreateRoundedPath(bounds, 3))
            using (var fill = new SolidBrush(Color.FromArgb(204, color)))
            using (var border = new Pen(key == "Complete" ? Color.FromArgb(211, 218, 223) : Color.White, 1f))
            {
                graphics.FillPath(fill, path);
                graphics.DrawPath(border, path);
                DrawMarkerContent(graphics, key, fallback, Rectangle.Round(bounds), Color.White, MarkerFonts.Get(6.1f, FontStyle.Bold));

            }
            y += OverlayMarkerHeight + 2;
        }

        private void DrawMarker(Graphics graphics, string key, string fallback, Point location, Color color)
        {
            int width = LayoutMode == MarkerLayout.Beside ? SideBadgeWidth : BadgeWidth;
            var bounds = new Rectangle(location, new Size(width, BadgeHeight));
            if (Dark)
            {
                switch (key)
                {
                    case "Recruitment": color = Color.FromArgb(153, 226, 182); break;
                    case "CharacterClear": color = Color.FromArgb(157, 204, 249); break;
                    case "CG": color = Color.FromArgb(212, 181, 249); break;
                    default: color = Color.FromArgb(208, 221, 231); break;
                }
            }
            DrawMarkerContent(graphics, key, fallback, bounds, color, MarkerFonts.Get(10f, FontStyle.Bold, GraphicsUnit.Pixel));
        }

        private void DrawMarkerContent(Graphics graphics, string key, string fallback, Rectangle bounds, Color color, Font font)
        {
            GalleryMarkerSetting marker = null;
            Markers?.TryGetValue(key, out marker);
            var icon = marker?.GetImage(Dark && LayoutMode != MarkerLayout.Overlay);
            if (icon != null)
            {
                float scale = Math.Min(bounds.Width / (float)icon.Width, bounds.Height / (float)icon.Height);
                graphics.DrawImage(icon, bounds.X + (bounds.Width - icon.Width * scale) / 2f,
                    bounds.Y + (bounds.Height - icon.Height * scale) / 2f, icon.Width * scale, icon.Height * scale);
                return;
            }
            string text = string.IsNullOrWhiteSpace(marker?.Text) ? fallback : marker.Text;
            const TextFormatFlags textFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            if (LayoutMode != MarkerLayout.Overlay)
            {
                const int minimumBadgeFontSize = 7;
                var measureBounds = new Size(int.MaxValue, bounds.Height);
                for (int size = (int)font.Size; size > minimumBadgeFontSize &&
                    TextRenderer.MeasureText(graphics, text, font, measureBounds, textFlags).Width > bounds.Width; size--)
                    font = MarkerFonts.Get(size - 1, FontStyle.Bold, GraphicsUnit.Pixel);
            }

            TextRenderer.DrawText(graphics, text, font, bounds, color, textFlags |
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private static System.Drawing.Drawing2D.GraphicsPath CreateRoundedPath(RectangleF bounds, int radius)
        {
            var path = new System.Drawing.Drawing2D.GraphicsPath();
            float diameter = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
            if (diameter < 1f)
            {
                path.AddRectangle(bounds);
                return path;
            }

            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
